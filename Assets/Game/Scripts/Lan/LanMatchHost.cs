using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace ColdHer.Lan
{
    /// <summary>
    /// 单局权威会话。入口、订阅回调和准备续行均在同一主机线程运行。
    /// </summary>
    public sealed class LanMatchHost
    {
        public const long DecisionDurationMillis = 60_000;

        private readonly GameRulesEngine _engine = new GameRulesEngine();
        private readonly MatchSeatIdentity[] _identities;
        private readonly string _wireRoundId;
        private readonly Func<long> _nowMillis;
        private readonly Action<LanPublicEvent, Action> _prepare;
        private readonly bool _bonusStudentWins;
        private readonly int _hostSeat;
        private readonly bool[] _dropped;
        private readonly long[] _nextDecision;
        private readonly int[] _nextOption;
        private readonly Queue<Action> _work = new Queue<Action>();
        private WindowGroup _collecting;
        private WindowGroup _open;
        private bool _pumping;
        private bool _started;
        private bool _finished;
        private bool _cancelled;

        public Guid RoundId { get; }
        public int SeatCount => _identities.Length;
        public event Action<int, LanSeatView> ViewSent;
        public event Action<int, LanDecision> DecisionSent;
        public event Action<int, LanPrivateInfo> PrivateInfoSent;
        // 主机端用于计分。发给客户端的是 LanSeatView.Endgame。
        public event Action<EndgameResult> Completed;
        // 仅在终局结算后产出完整全知录像，供房主统一下发。
        public event Action<MatchReplayRecord> ReplayReady;

        public EndgameResult EndgameResult
        {
            get
            {
                var result = _engine.LastEndgameResult;
                if (result == null) return null;
                return new EndgameResult
                {
                    PreservationSum = result.PreservationSum,
                    PreservationThreshold = result.PreservationThreshold,
                    IsPreservationSuccess = result.IsPreservationSuccess,
                    DoubtSums = (int[])result.DoubtSums.Clone(),
                    ImprisonedPlayerId = result.ImprisonedPlayerId,
                    ImprisonedPlayerIds = new List<int>(result.ImprisonedPlayerIds),
                    FinalIdentities = (CardType[])result.FinalIdentities.Clone(),
                    WinningPriority = result.WinningPriority,
                    Outcome = result.Outcome,
                    WinnerPlayerIds = new List<int>(result.WinnerPlayerIds),
                    Headline = result.Headline,
                    DetailReason = result.DetailReason
                };
            }
        }

        /// <param name="roundId">每局唯一编号。</param>
        /// <param name="identities">按逻辑席 0 至 N-1（3 至 6 人）排列，包含房主和本局的角色分配。</param>
        /// <param name="nowMillis">单调递增的主机毫秒时钟。</param>
        /// <param name="prepare">公开视图发出后可暂缓规则推进。准备完毕时在主机线程调用续行。</param>
        /// <param name="bonusStudentWins">是否增加 AI 推演中的学生胜收益，与房间计分无关。</param>
        /// <param name="hostSeat">房主本局所在的逻辑席位（0 至 N-1，默认 0）。</param>
        public LanMatchHost(Guid roundId, IReadOnlyList<MatchSeatIdentity> identities,
            Func<long> nowMillis, Action<LanPublicEvent, Action> prepare = null, bool bonusStudentWins = false, int hostSeat = 0)
        {
            if (roundId == Guid.Empty) throw new ArgumentException("牌局编号不能为空。", nameof(roundId));
            if (identities == null) throw new ArgumentNullException(nameof(identities));
            _identities = identities.ToArray();
            if (!MatchRulePreset.IsSupported(_identities.Length) || _identities.Any(identity => identity == null)
                || hostSeat < 0 || hostSeat >= _identities.Length || !_identities[hostSeat].IsHuman
                || _identities.Count(identity => identity.IsHuman) < 2)
                throw new ArgumentException("牌局须包含 3 至 6 个逻辑席，房主席为真人且至少有两名真人。", nameof(identities));

            RoundId = roundId;
            _wireRoundId = roundId.ToString("D");
            _nowMillis = nowMillis ?? throw new ArgumentNullException(nameof(nowMillis));
            _prepare = prepare;
            _bonusStudentWins = bonusStudentWins;
            _hostSeat = hostSeat;
            _dropped = new bool[_identities.Length];
            _nextDecision = new long[_identities.Length];
            _nextOption = new int[_identities.Length];
            _engine.EnableReplayRecording(true);
            _engine.OnGameEventGate += OnGameEvent;
            _engine.DispatchHandChoiceBatch = CollectBatch;
        }

        public void Start(int seed)
        {
            if (_started || _cancelled) throw new InvalidOperationException("每个联机主机会话只能开启一局。");
            _started = true;
            Run(() =>
            {
                var aiSeeds = new Random(seed);
                int seatCount = _identities.Length;
                var agents = new IPlayerAgent[seatCount];
                for (int seat = 0; seat < seatCount; seat++)
                {
                    var fallbackPersonality = seat == 0
                        ? AIPersonality.SteadyHarmonizer
                        : (AIPersonality)(((seat - 1) % 3) + 1);
                    string avatarId = _identities[seat].AvatarId;
                    var personality = CharacterDialogueCatalog.GetDefaultPersonality(avatarId, fallbackPersonality);
                    var profile = AIPersonalityProfile.CreateForAvatar(avatarId, personality);
                    var ai = new MemoryAIPlayerAgent(seat, profile, aiSeeds.Next(),
                        bonusStudentWins: _bonusStudentWins);
                    agents[seat] = _identities[seat].IsHuman ? new LanRemotePlayerAgent(this, ai) : (IPlayerAgent)ai;
                }
                _engine.StartNewMatch(agents, seed, identities: _identities);
            });
        }

        /// <summary>seat 由主机的连接绑定决定。返回 true 表示本次选择已接受。</summary>
        public bool Submit(int seat, Guid roundId, long decisionId, int optionId)
        {
            var group = _open;
            if (group == null || !IsConnectedHuman(seat)) return false;
            var window = group.Find(seat);
            if (window == null || !window.TrySelect(roundId, decisionId, optionId, _nowMillis())) return false;
            Run(() => ApplyIfReady(group));
            return true;
        }

        /// <summary>远端真人从此由 AI 接管。房主席退出时中止本局。</summary>
        public void Drop(int seat)
        {
            if (seat == _hostSeat)
            {
                Cancel();
                return;
            }
            if (_cancelled || _finished || !IsConnectedHuman(seat)) return;
            _dropped[seat] = true;
            Run(() =>
            {
                if (_cancelled || _finished) return;
                var group = _open;
                group?.Find(seat)?.SelectAi();
                if (_engine.State != null) PublishViews(null);
                if (group != null) ApplyIfReady(group);
            });
        }

        public void Tick() => Run(() =>
        {
            var group = _open;
            if (group == null || _nowMillis() < group.DeadlineMillis) return;
            foreach (var window in group.Windows) window.SelectAi();
            ApplyIfReady(group);
        });

        public void Cancel()
        {
            if (_cancelled || _finished) return;
            _cancelled = true;
            _open = null;
            _work.Clear();
            Run(_engine.Cancel);
        }

        internal void RequestDecision(int seat, LanDecisionKind kind, string prompt,
            Action<LanDecisionWindow> addOptions, Action useAi, int zonePickKind = -1)
        {
            if (!IsConnectedHuman(seat))
            {
                useAi();
                return;
            }

            var group = _collecting ?? new WindowGroup(isBatch: false);
            // 每席各自递增，窗口与选项编号跨席互斥，也不会从编号空缺暴露他席操作。
            int stride = _identities.Length;
            long decisionId = ++_nextDecision[seat] * stride + seat;
            var window = new LanDecisionWindow(RoundId, decisionId, seat, kind, prompt, zonePickKind,
                () => ++_nextOption[seat] * stride + seat, useAi);
            addOptions(window);
            group.Windows.Add(window);
            if (!group.IsBatch) Open(group);
        }

        internal void DeliverPrivateInfo(int seat, PrivateRevealInfo info, Action acknowledge)
        {
            if (!_cancelled && IsConnectedHuman(seat) && info.ViewerPlayerId == seat)
                PrivateInfoSent?.Invoke(seat, LanSeatViewProjector.ProjectPrivateInfo(_wireRoundId, info, _engine.State));
            acknowledge();
        }

        private bool IsConnectedHuman(int seat) =>
            seat >= 0 && seat < _identities.Length && _identities[seat].IsHuman && !_dropped[seat];

        private void CollectBatch(Action issue)
        {
            var group = new WindowGroup(isBatch: true);
            _collecting = group;
            try
            {
                issue();
            }
            finally
            {
                _collecting = null;
            }
            if (group.Windows.Count > 0) Open(group);
        }

        private void Open(WindowGroup group)
        {
            _open = group;
            group.DeadlineMillis = _nowMillis() + DecisionDurationMillis;
            foreach (var window in group.Windows)
            {
                if (_cancelled) break;
                if (!IsConnectedHuman(window.SeatId)) continue;
                var decision = window.Publish(group.IsBatch, group.DeadlineMillis, _nowMillis());
                DecisionSent?.Invoke(window.SeatId, decision);
            }
        }

        private void ApplyIfReady(WindowGroup group)
        {
            if (!ReferenceEquals(_open, group) || group.Windows.Any(window => !window.IsReady)) return;
            _open = null;
            foreach (var window in group.Windows) window.Apply();
        }

        private void OnGameEvent(GameEvent evt, Action proceed)
        {
            if (_cancelled) return;
            var published = LanSeatViewProjector.ProjectPublicEvent(evt, _engine.State);
            if (published == null)
            {
                proceed();
                return;
            }

            _finished = evt.EventType == GameEventType.MatchEnded;
            PublishViews(published);
            if (_cancelled) return;
            if (_finished)
            {
                Completed?.Invoke(EndgameResult);
                if (!_cancelled)
                {
                    var replay = _engine.BuildReplayRecord(isLanMatch: true, roomName: "", localViewerSeat: _hostSeat);
                    if (replay != null) ReplayReady?.Invoke(replay);
                }
                return;
            }

            bool released = false;
            void Ready()
            {
                if (released || _cancelled) return;
                released = true;
                Run(proceed);
            }
            if (_prepare == null) Ready();
            else _prepare(published.Copy(), Ready);
        }

        private void PublishViews(LanPublicEvent evt)
        {
            var send = ViewSent;
            if (send == null) return;
            var droppedAtPublication = (bool[])_dropped.Clone();
            for (int seat = 0; seat < _identities.Length && !_cancelled; seat++)
                if (IsConnectedHuman(seat))
                    send(seat, LanSeatViewProjector.Project(_wireRoundId, seat, _engine.State, _engine.Knowledge,
                        droppedAtPublication, evt, _engine.LastEndgameResult));
        }

        // 出站回调允许同步提交。把推进排到出站回调之后，避免跨席发出交错状态。
        private void Run(Action step)
        {
            _work.Enqueue(step);
            if (_pumping) return;
            _pumping = true;
            try
            {
                while (_work.Count > 0)
                {
                    var next = _work.Dequeue();
                    next();
                }
            }
            finally
            {
                _pumping = false;
            }
        }

        private sealed class WindowGroup
        {
            public readonly bool IsBatch;
            public readonly List<LanDecisionWindow> Windows = new List<LanDecisionWindow>();
            public long DeadlineMillis;

            public WindowGroup(bool isBatch) => IsBatch = isBatch;

            public LanDecisionWindow Find(int seat) => Windows.Find(window => window.SeatId == seat);
        }
    }
}
