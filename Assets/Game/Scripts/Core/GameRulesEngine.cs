using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class GameRulesEngine
    {
        public GameState State { get; private set; }
        public PlayerKnowledgeTracker Knowledge { get; private set; }
        public EndgameResult LastEndgameResult { get; private set; }

        public bool AutoAdvanceTurns { get; set; } = true;
        public bool IsReplayRecordingEnabled { get; private set; }
        public MatchReplayRecorder ReplayRecorder { get; private set; }

        public void EnableReplayRecording(bool enabled = true)
        {
            IsReplayRecordingEnabled = enabled;
            if (enabled && ReplayRecorder == null) ReplayRecorder = new MatchReplayRecorder();
            else if (!enabled) ReplayRecorder = null;
        }

        public MatchReplayRecord BuildReplayRecord(bool isLanMatch = false, string roomName = "", int localViewerSeat = 0)
        {
            if (ReplayRecorder == null || State == null) return null;
            return ReplayRecorder.BuildRecord(State, LastEndgameResult, isLanMatch, roomName, localViewerSeat);
        }

        /// <summary>
        /// 轻量事件通知（只读订阅，不阻塞规则步进）。
        /// </summary>
        public event Action<GameEvent> OnGameEvent;

        /// <summary>
        /// 带动画门控的事件分发：若被订阅（如 TabletopDirector），引擎将等待回调被调用后再继续下一步。
        /// </summary>
        public event Action<GameEvent, Action> OnGameEventGate;

        private IPlayerAgent[] _agents;
        private Random _rng;
        private readonly Queue<Action> _stepQueue = new Queue<Action>();
        private bool _isPumping;
        private bool _isCancelled;
        private RulesDecisionCheckpoint _pendingDecision;
        private Action<object> _pendingDecisionContinuation;
        private object _pendingHandChoiceBatch;
        public RulesDecisionCheckpoint PendingDecision => _pendingDecision?.Clone();
        public bool HasPendingHandChoiceBatch => _pendingHandChoiceBatch != null;
        /// <summary>联机层用该入口在同一个时间窗口内登记一批私人选牌请求；单人留空。</summary>
        public Action<Action> DispatchHandChoiceBatch { get; set; }

        public void Cancel()
        {
            _isCancelled = true;
            _stepQueue.Clear();
            _pendingDecision = null;
            _pendingDecisionContinuation = null;
            _pendingHandChoiceBatch = null;
        }

        public void StartNewMatch(
            IPlayerAgent[] agents,
            int seed = -1,
            int preservationThreshold = -1,
            int maxTurnLimit = -1,
            bool autoRunFirstTurn = true,
            IReadOnlyList<MatchSeatIdentity> identities = null)
        {
            if (agents == null || !MatchRulePreset.IsSupported(agents.Length))
                throw new ArgumentException("必须提供 3 至 6 名玩家代理。", nameof(agents));
            int seatCount = agents.Length;
            if (identities != null && (identities.Count != seatCount
                || identities.Any(identity => identity == null || string.IsNullOrWhiteSpace(identity.DisplayName)
                    || MatchAvatarCatalog.Find(identity.AvatarId) == null)
                || identities.Select(identity => identity.AvatarId).Distinct(StringComparer.Ordinal).Count() != seatCount))
                throw new ArgumentException("座位信息不完整，或包含无效、重复角色。", nameof(identities));

            var preset = MatchRulePreset.ForPlayerCount(seatCount);
            int resolvedThreshold = preservationThreshold > 0 ? preservationThreshold : preset.DefaultPreservationThreshold;
            int resolvedTurnLimit = maxTurnLimit > 0 ? maxTurnLimit : preset.MaxTurnLimit;

            _isCancelled = false;
            _stepQueue.Clear();
            _pendingDecision = null;
            _pendingDecisionContinuation = null;
            _agents = agents;
            AutoAdvanceTurns = autoRunFirstTurn;
            _pendingHandChoiceBatch = null;
            LastEndgameResult = null;
            if (IsReplayRecordingEnabled)
            {
                if (ReplayRecorder == null) ReplayRecorder = new MatchReplayRecorder();
                else ReplayRecorder.Reset();
            }

            int actualSeed = seed >= 0 ? seed : Environment.TickCount ^ Guid.NewGuid().GetHashCode();
            _rng = new Random(actualSeed);

            State = GameState.CreateEmpty(resolvedThreshold, resolvedTurnLimit, seatCount);
            if (seatCount != GameState.DefaultPlayerCount)
            {
                State.ConfiguredDeckTypes = preset.CopyDeckTypes();
            }
            if (identities != null)
                for (int i = 0; i < identities.Count; i++)
                {
                    var identity = identities[i];
                    var seat = State.Players[i];
                    seat.SeatName = identity.DisplayName;
                    seat.AvatarId = identity.AvatarId;
                    seat.IsHuman = identity.IsHuman;
                    if (identity.IsHuman) seat.Personality = AIPersonality.Human;
                    else if (seat.Personality == AIPersonality.Human) seat.Personality = AIPersonality.SteadyHarmonizer;
                }
            State.MatchSeed = actualSeed;
            State.Phase = GamePhase.InProgress;
            Knowledge = new PlayerKnowledgeTracker(seatCount);

            // 洗牌并发放对应人数官方牌堆（3人18张/4人24张/5人25张/6人24张）
            var deck = preset.CreateDeck();
            Shuffle(deck);

            int firstPlayer = 0;
            for (int i = 0; i < deck.Count; i++)
            {
                int seatId = i % seatCount;
                var card = deck[i];
                card.Zone = CardZone.Hand;
                card.OwnerPlayerId = seatId;
                card.IsFaceUp = false;
                State.Players[seatId].Hand.Add(card);
                Knowledge.ObserveCard(seatId, card);

                if (card.Type == CardType.President)
                {
                    firstPlayer = seatId;
                }
            }

            State.CurrentTurnPlayerId = firstPlayer;
            State.TurnCount = 0;
            string startMsg = $"牌局开始！{State.Players[firstPlayer].SeatName} 持有【学生会长】，获得先手。";
            State.AddLog(startMsg);

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.MatchStarted,
                ActorPlayerId = firstPlayer,
                Message = startMsg
            }, () =>
            {
                if (AutoAdvanceTurns)
                {
                    EnqueueStep(BeginCurrentTurn);
                }
            });
        }

        /// <summary>
        /// 以固定预置开局状态启动牌局（用于可交互新手教学关），正常派发 MatchStarted 动画事件并按标准规则推进。
        /// </summary>
        public void StartCustomMatch(
            GameState initialState,
            PlayerKnowledgeTracker initialKnowledge,
            IPlayerAgent[] agents,
            int seed = 1,
            bool autoRunFirstTurn = true)
        {
            if (initialState == null) throw new ArgumentNullException(nameof(initialState));
            int seatCount = initialState.SeatCount;
            if (agents == null || !MatchRulePreset.IsSupported(agents.Length) || agents.Length != seatCount)
                throw new ArgumentException($"必须提供与牌局人数一致的 {seatCount} 名玩家代理。", nameof(agents));

            _isCancelled = false;
            _stepQueue.Clear();
            _pendingDecision = null;
            _pendingDecisionContinuation = null;
            _pendingHandChoiceBatch = null;
            LastEndgameResult = null;
            _agents = agents;
            _rng = new Random(seed);
            AutoAdvanceTurns = autoRunFirstTurn;
            State = initialState;
            Knowledge = initialKnowledge ?? new PlayerKnowledgeTracker(seatCount);

            if (IsReplayRecordingEnabled)
            {
                if (ReplayRecorder == null) ReplayRecorder = new MatchReplayRecorder();
                else ReplayRecorder.Reset();
            }

            int firstPlayer = State.CurrentTurnPlayerId;
            string startMsg = $"牌局开始！{State.Players[firstPlayer].SeatName} 持有【学生会长】，获得先手。";
            State.AddLog(startMsg);

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.MatchStarted,
                ActorPlayerId = firstPlayer,
                Message = startMsg
            }, () =>
            {
                if (AutoAdvanceTurns && State.Phase == GamePhase.InProgress)
                {
                    EnqueueStep(BeginCurrentTurn);
                }
            });
        }

        public void LoadCustomStateForTest(
            GameState customState,
            PlayerKnowledgeTracker customKnowledge,
            IPlayerAgent[] agents,
            int seed = 1)
        {
            _isCancelled = false;
            _stepQueue.Clear();
            _pendingDecision = null;
            _pendingDecisionContinuation = null;
            State = customState;
            _pendingHandChoiceBatch = null;
            Knowledge = customKnowledge ?? new PlayerKnowledgeTracker(customState != null ? customState.SeatCount : GameState.DefaultPlayerCount);
            _agents = agents;
            _rng = new Random(seed);
            LastEndgameResult = null;
            AutoAdvanceTurns = false;
        }

        public MatchSnapshot CreateSnapshot()
        {
            return MatchSnapshot.Capture(State, Knowledge, _agents, ReplayRecorder?.ExportFrames());
        }

        public void RestoreFromSnapshot(MatchSnapshot snapshot, IPlayerAgent[] agents, bool autoRun = true)
        {
            if (snapshot == null || snapshot.State == null)
                throw new ArgumentException("无效的牌局快照。");

            if (IsReplayRecordingEnabled)
            {
                if (ReplayRecorder == null) ReplayRecorder = new MatchReplayRecorder();
                ReplayRecorder.ImportFrames(snapshot.ReplayFrames);
            }

            var clonedState = MatchSnapshot.CloneState(snapshot.State);
            var knowledge = new PlayerKnowledgeTracker(clonedState.SeatCount);
            knowledge.ImportDto(snapshot.Knowledge);
            RestoreAIPlannerStates(snapshot.AIPlannerStates, agents);
            RestoreState(clonedState, knowledge, agents, snapshot.RngSeed, autoRun);
        }

        private static void RestoreAIPlannerStates(AIPlannerState[] plannerStates, IPlayerAgent[] agents)
        {
            if (plannerStates == null || agents == null) return;
            foreach (var plannerState in plannerStates)
            {
                if (plannerState == null || plannerState.PlayerId < 0 || plannerState.PlayerId >= agents.Length)
                    continue;
                if (agents[plannerState.PlayerId] is MemoryAIPlayerAgent memoryAgent)
                    memoryAgent.RestorePlannerState(plannerState.Clone());
            }
        }

        public void RestoreState(
            GameState restoredState,
            PlayerKnowledgeTracker restoredKnowledge,
            IPlayerAgent[] agents,
            int rngSeed,
            bool autoRun = true)
        {
            int expectedSeats = restoredState != null ? restoredState.SeatCount : GameState.DefaultPlayerCount;
            if (agents == null || !MatchRulePreset.IsSupported(agents.Length) || agents.Length != expectedSeats)
                throw new ArgumentException($"必须提供与牌局人数一致的 {expectedSeats} 名玩家代理。");

            _isCancelled = false;
            _stepQueue.Clear();
            _pendingDecision = null;
            _pendingDecisionContinuation = null;
            State = restoredState;
            _pendingHandChoiceBatch = null;
            Knowledge = restoredKnowledge ?? new PlayerKnowledgeTracker(expectedSeats);
            _agents = agents;
            _rng = new Random(rngSeed);
            LastEndgameResult = null;
            AutoAdvanceTurns = autoRun;

            string msg = $"已恢复第 {State.TurnCount + 1} 回合对局，当前轮到 {State.Players[State.CurrentTurnPlayerId].SeatName}。";
            EmitEvent(new GameEvent
            {
                EventType = GameEventType.MatchRestored,
                ActorPlayerId = State.CurrentTurnPlayerId,
                Message = msg
            }, () =>
            {
                if (AutoAdvanceTurns && State.Phase == GamePhase.InProgress)
                {
                    EnqueueStep(BeginCurrentTurn);
                }
            });
        }

        public bool ResumePendingTurnAction(TurnActionChoice choice)
        {
            if (_pendingDecision == null || _pendingDecision.DecisionKind != PendingDecisionKind.TurnAction) return false;
            int actorId = _pendingDecision.ActorPlayerId;
            if (!ValidateTurnAction(actorId, choice, out _)) return false;
            _pendingDecision = null;
            _pendingDecisionContinuation = null;
            ExecuteTurnAction(actorId, choice);
            return true;
        }

        public bool ResumePendingDecision(object choice)
        {
            var pending = _pendingDecision;
            return pending != null && ResumePendingDecision(pending, choice);
        }

        private bool ResumePendingDecision(RulesDecisionCheckpoint expected, object choice)
        {
            if (expected == null || !ReferenceEquals(_pendingDecision, expected)
                || _pendingDecisionContinuation == null || !IsValidPendingDecisionChoice(expected, choice))
                return false;

            var continuation = _pendingDecisionContinuation;
            _pendingDecisionContinuation = null;
            _pendingDecision = null;
            continuation(choice);
            return true;
        }

        private static bool IsValidPendingDecisionChoice(RulesDecisionCheckpoint checkpoint, object choice)
        {
            if (checkpoint.DecisionKind == PendingDecisionKind.AlienBluff
                || checkpoint.DecisionKind == PendingDecisionKind.Acknowledgement)
                return choice is bool;
            if (checkpoint.DecisionKind == PendingDecisionKind.TurnAction)
                return choice is TurnActionChoice;
            if (!(choice is int selected)) return false;
            if (selected == -1 && checkpoint.AllowSkip) return true;

            if (checkpoint.DecisionKind == PendingDecisionKind.TargetPlayer)
                return checkpoint.CandidatePlayerIds != null && checkpoint.CandidatePlayerIds.Contains(selected);
            if (checkpoint.DecisionKind == PendingDecisionKind.HandCard
                || checkpoint.DecisionKind == PendingDecisionKind.ZoneCard)
                return checkpoint.CandidateCardInstanceIds != null && checkpoint.CandidateCardInstanceIds.Contains(selected);
            return false;
        }

        private void RequestPendingDecision<T>(RulesDecisionCheckpoint checkpoint,
            Action<Action<T>> request, Action<T> continuation)
        {
            if (checkpoint == null) throw new ArgumentNullException(nameof(checkpoint));
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (continuation == null) throw new ArgumentNullException(nameof(continuation));

            var activeCheckpoint = checkpoint.Clone();
            _pendingDecision = activeCheckpoint;
            _pendingDecisionContinuation = value => continuation((T)value);
            request(choice =>
            {
                if (ResumePendingDecision(activeCheckpoint, choice)) return;
                if (!ReferenceEquals(_pendingDecision, activeCheckpoint)) return;
                if (TryGetAgentFallback(activeCheckpoint, out object fallback))
                    ResumePendingDecision(activeCheckpoint, fallback);
            });
        }

        private static bool TryGetAgentFallback(RulesDecisionCheckpoint checkpoint, out object fallback)
        {
            fallback = null;
            if (checkpoint.DecisionKind == PendingDecisionKind.TargetPlayer
                && checkpoint.CandidatePlayerIds != null && checkpoint.CandidatePlayerIds.Count > 0)
            {
                fallback = checkpoint.CandidatePlayerIds[0];
                return true;
            }
            if (checkpoint.DecisionKind == PendingDecisionKind.HandCard
                || checkpoint.DecisionKind == PendingDecisionKind.ZoneCard)
            {
                if (checkpoint.CandidateCardInstanceIds != null && checkpoint.CandidateCardInstanceIds.Count > 0)
                {
                    fallback = checkpoint.CandidateCardInstanceIds[0];
                    return true;
                }
                if (checkpoint.AllowSkip)
                {
                    fallback = -1;
                    return true;
                }
            }
            return false;
        }

        public void StepSingleTurn()
        {
            if (State == null || State.Phase != GamePhase.InProgress || HasPendingHandChoiceBatch) return;
            bool prevAuto = AutoAdvanceTurns;
            AutoAdvanceTurns = false;
            EnqueueStep(BeginCurrentTurn);
            AutoAdvanceTurns = prevAuto;
        }

        public void RunToCompletion()
        {
            if (State == null || State.Phase != GamePhase.InProgress || HasPendingHandChoiceBatch) return;
            AutoAdvanceTurns = true;
            EnqueueStep(BeginCurrentTurn);
        }

        public bool ValidateTurnAction(int playerId, TurnActionChoice choice, out string reason)
        {
            if (State == null || State.Phase != GamePhase.InProgress)
            {
                reason = "当前不在对局进行阶段。";
                return false;
            }
            if (playerId != State.CurrentTurnPlayerId)
            {
                reason = "当前不是你的回合。";
                return false;
            }
            if (choice == null)
            {
                reason = "行动选择为空。";
                return false;
            }

            var seat = State.Players[playerId];
            if (seat.Hand.Count <= 1)
            {
                reason = "仅剩最后 1 张底牌，无法主动出牌。";
                return false;
            }

            var card = seat.FindHandCard(choice.CardInstanceId);
            if (card == null)
            {
                reason = "选中的卡牌不在你的手牌中。";
                return false;
            }

            if (card.Type == CardType.Prisoner)
            {
                reason = "【犯人】无论正反面都无法被主动打出。";
                return false;
            }

            if (choice.ActionType == PlayActionType.Doubt)
            {
                if (choice.TargetPlayerId < 0 || choice.TargetPlayerId >= State.SeatCount || choice.TargetPlayerId == playerId)
                {
                    reason = "怀疑对象必须是其他玩家。";
                    return false;
                }
            }

            reason = null;
            return true;
        }

        private void EnqueueStep(Action action)
        {
            if (_isCancelled) return;
            _stepQueue.Enqueue(action);
            if (_isPumping) return;

            _isPumping = true;
            try
            {
                while (!_isCancelled && _stepQueue.Count > 0)
                {
                    var next = _stepQueue.Dequeue();
                    next();
                }
            }
            finally
            {
                _isPumping = false;
            }
        }

        private void EmitEvent(GameEvent evt, Action onContinue)
        {
            if (_isCancelled) return;
            if (IsReplayRecordingEnabled && ReplayRecorder != null)
            {
                ReplayRecorder.Record(evt, State, Knowledge);
            }
            OnGameEvent?.Invoke(evt);

            if (OnGameEventGate != null)
            {
                OnGameEventGate.Invoke(evt, () =>
                {
                    if (!_isCancelled && onContinue != null)
                    {
                        EnqueueStep(onContinue);
                    }
                });
            }
            else if (onContinue != null)
            {
                EnqueueStep(onContinue);
            }
        }

        private void BeginCurrentTurn()
        {
            if (State.Phase != GamePhase.InProgress) return;

            if (CheckEndgameCondition())
            {
                TriggerEndgame();
                return;
            }

            int actorId = State.CurrentTurnPlayerId;
            var seat = State.Players[actorId];

            // 官方手牌锁定规则：仅剩最后 1 张底牌的玩家已暂时离场，不再轮到回合（也不触发感染者回合初技能）
            if (seat.Hand.Count <= 1)
            {
                string skipMsg = $"{seat.SeatName} 仅剩 1 张底牌（手牌已锁定），自动跳过本回合。";
                State.AddLog(skipMsg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.TurnSkipped,
                    ActorPlayerId = actorId,
                    Message = skipMsg
                }, FinishTurn);
                return;
            }

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.TurnStarted,
                ActorPlayerId = actorId,
                Message = $"轮到 {seat.SeatName} 的回合"
            }, () => CheckInfectedStartOfTurn(actorId));
        }

        private void CheckInfectedStartOfTurn(int actorId)
        {
            var seat = State.Players[actorId];
            CardInstance pendingInfection = null;
            for (int i = 0; i < seat.FaceUpCards.Count; i++)
            {
                var c = seat.FaceUpCards[i];
                if (c.Type == CardType.InfectedPerson && !c.HasTriggeredInfection)
                {
                    pendingInfection = c;
                    break;
                }
            }

            if (pendingInfection == null)
            {
                ProceedAfterStartEffects(actorId);
                return;
            }

            pendingInfection.HasTriggeredInfection = true;
            if (State.PreservationZone.Count == 0)
            {
                string fizzleMsg = $"{seat.SeatName} 的【感染者】触发时调和区为空，未能取回卡牌。";
                State.AddLog(fizzleMsg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardInstanceId = pendingInfection.InstanceId,
                    CardType = CardType.InfectedPerson,
                    Message = fizzleMsg
                }, () => ProceedAfterStartEffects(actorId));
                return;
            }

            var ctx = BuildPreservationPickContext(actorId, "【感染者】发动！你可以从调和区选择 1 张扣置牌加入手牌（可跳过）：");
            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = pendingInfection.InstanceId,
                CardType = CardType.InfectedPerson,
                Message = $"{seat.SeatName} 面前的【感染者】在回合初发动！"
            }, () =>
            {
                var checkpoint = new RulesDecisionCheckpoint
                {
                    Kind = "InfectionPick",
                    DecisionKind = PendingDecisionKind.ZoneCard,
                    ContinuationKind = RuleContinuationKind.InfectionPick,
                    ActorPlayerId = actorId,
                    CardInstanceId = pendingInfection.InstanceId,
                    AllowSkip = true,
                    Prompt = ctx.Prompt,
                    ZoneContext = ctx,
                    CandidateCardInstanceIds = ctx.Options.Select(option => option.CardInstanceId).ToList()
                };
                RequestPendingDecision<int>(checkpoint,
                    onChosen => _agents[actorId].RequestSelectZoneCard(State, Knowledge, ctx, allowSkip: true, onChosen),
                    chosenCardId =>
                    {
                    var picked = FindInList(State.PreservationZone, chosenCardId);
                    if (picked == null)
                    {
                        string skipMsg = $"{seat.SeatName} 选择不从调和区取回卡牌。";
                        State.AddLog(skipMsg);
                        EmitEvent(new GameEvent
                        {
                            EventType = GameEventType.SkillFizzled,
                            ActorPlayerId = actorId,
                            CardType = CardType.InfectedPerson,
                            Message = skipMsg
                        }, () => ProceedAfterStartEffects(actorId));
                        return;
                    }

                    State.PreservationZone.Remove(picked);
                    picked.Zone = CardZone.Hand;
                    picked.OwnerPlayerId = actorId;
                    picked.IsFaceUp = false;
                    seat.Hand.Add(picked);
                    Knowledge.ObserveCard(actorId, picked);
                    Knowledge.ForgetCardForAllExcept(picked.InstanceId, actorId);
                    Knowledge.ForgetCardsForAllExcept(State.PreservationZone, actorId);
                    Knowledge.InvalidateHandMemoriesForOthers(actorId, seat.Hand, mayHaveMovedPrisoner: false);

                    string logMsg = $"{seat.SeatName} 通过【感染者】从调和区取回了 1 张牌。";
                    State.AddLog(logMsg);
                    EmitEvent(new GameEvent
                    {
                        EventType = GameEventType.InfectionTriggered,
                        ActorPlayerId = actorId,
                        CardInstanceId = picked.InstanceId,
                        FromZone = CardZone.Preservation,
                        ToZone = CardZone.Hand,
                        Message = logMsg
                    }, () => ProceedAfterStartEffects(actorId));
                    });
            });
        }

        private void ProceedAfterStartEffects(int actorId)
        {
            var seat = State.Players[actorId];
            if (seat.Hand.Count <= 1)
            {
                string skipMsg = $"{seat.SeatName} 仅剩 1 张底牌，自动跳过本回合。";
                State.AddLog(skipMsg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.TurnSkipped,
                    ActorPlayerId = actorId,
                    Message = skipMsg
                }, FinishTurn);
                return;
            }

            RequestValidTurnAction(actorId);
        }

        private void RequestValidTurnAction(int actorId)
        {
            var pendingDecision = new RulesDecisionCheckpoint
            {
                Kind = "TurnAction",
                DecisionKind = PendingDecisionKind.TurnAction,
                ContinuationKind = RuleContinuationKind.TurnAction,
                ActorPlayerId = actorId,
                CandidateCardInstanceIds = GetHandIds(actorId)
            };
            _pendingDecision = pendingDecision;
            _agents[actorId].RequestTurnAction(State, Knowledge, choice =>
            {
                if (!ReferenceEquals(_pendingDecision, pendingDecision)) return;
                _pendingDecision = null;
                if (!ValidateTurnAction(actorId, choice, out string reason))
                {
                    // 防御性纠错：AI 或异常回调给出非法选择时自动回退至第一张非犯人牌放入调和区，永不卡死
                    var fallbackCard = FindFirstPlayableCard(State.Players[actorId].Hand);
                    if (fallbackCard == null)
                    {
                        FinishTurn();
                        return;
                    }
                    choice = new TurnActionChoice
                    {
                        CardInstanceId = fallbackCard.InstanceId,
                        ActionType = PlayActionType.Preservation,
                        ReasoningHint = "自动容错回退：" + reason
                    };
                }

                ExecuteTurnAction(actorId, choice);
            });
        }

        private void ExecuteTurnAction(int actorId, TurnActionChoice choice)
        {
            var seat = State.Players[actorId];
            var card = seat.FindHandCard(choice.CardInstanceId);

            if (!string.IsNullOrEmpty(choice.DialogueLine))
            {
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.DialogueBubble,
                    ActorPlayerId = actorId,
                    Message = choice.DialogueLine,
                    AIReasoningHint = choice.ReasoningHint
                }, () => ApplyTurnCardMove(actorId, card, choice));
            }
            else
            {
                ApplyTurnCardMove(actorId, card, choice);
            }
        }

        private void ApplyTurnCardMove(int actorId, CardInstance card, TurnActionChoice choice)
        {
            var seat = State.Players[actorId];
            seat.Hand.Remove(card);

            if (choice.ActionType == PlayActionType.Preservation)
            {
                card.Zone = CardZone.Preservation;
                card.OwnerPlayerId = -1;
                card.IsFaceUp = false;
                State.PreservationZone.Add(card);
                State.AddPublicAction(actorId, -1, PlayActionType.Preservation, null);

                Knowledge.ObserveCard(actorId, card);
                Knowledge.ForgetCardForAllExcept(card.InstanceId, actorId);
                Knowledge.InvalidateHandMemoriesForOthers(actorId, seat.Hand, mayHaveMovedPrisoner: false);

                string logMsg = $"{seat.SeatName} 向中央调和区扣置了 1 张牌。";
                State.AddLog(logMsg);

                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.CardPlayed,
                    ActorPlayerId = actorId,
                    CardInstanceId = card.InstanceId,
                    CardType = card.Type,
                    ActionType = PlayActionType.Preservation,
                    FromZone = CardZone.Hand,
                    ToZone = CardZone.Preservation,
                    Message = logMsg,
                    AIReasoningHint = choice.ReasoningHint
                }, FinishTurn);
                return;
            }

            if (choice.ActionType == PlayActionType.Doubt)
            {
                int targetId = choice.TargetPlayerId;
                var targetSeat = State.Players[targetId];
                card.Zone = CardZone.Doubt;
                card.OwnerPlayerId = targetId;
                card.IsFaceUp = false;
                targetSeat.DoubtCards.Add(card);
                State.AddPublicAction(actorId, targetId, PlayActionType.Doubt, null);

                Knowledge.ObserveCard(actorId, card);
                Knowledge.ForgetCardForAllExcept(card.InstanceId, actorId);
                Knowledge.InvalidateHandMemoriesForOthers(actorId, seat.Hand, mayHaveMovedPrisoner: false);

                string logMsg = $"{seat.SeatName} 向 {targetSeat.SeatName} 扣置了 1 张怀疑牌。";
                State.AddLog(logMsg);

                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.CardPlayed,
                    ActorPlayerId = actorId,
                    TargetPlayerId = targetId,
                    CardInstanceId = card.InstanceId,
                    CardType = card.Type,
                    ActionType = PlayActionType.Doubt,
                    FromZone = CardZone.Hand,
                    ToZone = CardZone.Doubt,
                    Message = logMsg,
                    AIReasoningHint = choice.ReasoningHint
                }, FinishTurn);
                return;
            }

            // FaceUpSkill 正面打出
            card.Zone = CardZone.FaceUp;
            card.OwnerPlayerId = actorId;
            card.IsFaceUp = true;
            card.HasTriggeredInfection = false;
            seat.FaceUpCards.Add(card);
            State.AddPublicAction(actorId, -1, PlayActionType.FaceUpSkill, card.Type);
            Knowledge.ObserveByAll(card);

            string playMsg = $"{seat.SeatName} 正面打出了【{card.DisplayName}】！";
            State.AddLog(playMsg);

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.CardPlayed,
                ActorPlayerId = actorId,
                CardInstanceId = card.InstanceId,
                CardType = card.Type,
                ActionType = PlayActionType.FaceUpSkill,
                FromZone = CardZone.Hand,
                ToZone = CardZone.FaceUp,
                Message = playMsg,
                AIReasoningHint = choice.ReasoningHint
            }, () => ResolveFaceUpSkill(actorId, card));
        }

        private void ResolveFaceUpSkill(int actorId, CardInstance playedCard)
        {
            switch (playedCard.Type)
            {
                case CardType.President:
                case CardType.Alien:
                case CardType.InfectedPerson:
                    FinishTurn();
                    break;
                case CardType.Monitor:
                    ResolveMonitor(actorId, playedCard);
                    break;
                case CardType.TopStudent:
                    ResolveTopStudent(actorId, playedCard);
                    break;
                case CardType.YoungLady:
                    ResolveYoungLady(actorId, playedCard);
                    break;
                case CardType.News:
                    ResolveNews(actorId, playedCard);
                    break;
                case CardType.Book:
                    ResolveBook(actorId, playedCard);
                    break;
                case CardType.Discipline:
                    ResolveDiscipline(actorId, playedCard);
                    break;
                case CardType.HealthCare:
                    ResolveHealthCare(actorId, playedCard);
                    break;
                case CardType.HomeGoer:
                    ResolveHomeGoer(actorId, playedCard);
                    break;
                case CardType.Accomplice:
                    ResolveAccomplice(actorId, playedCard);
                    break;
                default:
                    FinishTurn();
                    break;
            }
        }

        private void ResolveMonitor(int actorId, CardInstance playedCard)
        {
            var others = GetUnlockedOtherPlayerIds(actorId);
            if (others.Count == 0)
            {
                string fizzleMsg = $"{State.Players[actorId].SeatName} 发动【班长】，但其余玩家均已锁定最后 1 张底牌，技能落空。";
                State.AddLog(fizzleMsg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    CardType = CardType.Monitor,
                    Message = fizzleMsg
                }, FinishTurn);
                return;
            }

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.Monitor,
                Message = $"{State.Players[actorId].SeatName} 发动【班长】：选择 1 名玩家双方各选 1 张手牌互换！"
            }, () =>
            {
                var targetCheckpoint = new RulesDecisionCheckpoint
                {
                    Kind = "MonitorTarget",
                    DecisionKind = PendingDecisionKind.TargetPlayer,
                    ContinuationKind = RuleContinuationKind.MonitorTarget,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    Prompt = "【班长】请选择要与你交换手牌的玩家：",
                    CandidatePlayerIds = new List<int>(others)
                };
                RequestPendingDecision<int>(targetCheckpoint,
                    onChosen => _agents[actorId].RequestSelectTargetPlayer(State, Knowledge,
                        targetCheckpoint.Prompt, others, onChosen),
                    targetId =>
                    {
                    if (!others.Contains(targetId)) targetId = others[0];
                    var actorHandIds = GetHandIds(actorId);
                    var targetHandIds = GetHandIds(targetId);

                    string actorPrompt = $"【班长】请选择 1 张手牌背面交给 {State.Players[targetId].SeatName}：";
                    if (DispatchHandChoiceBatch != null)
                    {
                        string prompt = $"【班长】{State.Players[actorId].SeatName} 指定与你换牌，请选择 1 张手牌交给对方：";
                        RequestParallelHandChoices(new[] { actorId, targetId }, new[] { actorHandIds, targetHandIds },
                            new[] { actorPrompt, prompt }, picks => CompleteMonitorSwap(actorId, targetId, picks[0], picks[1]));
                        return;
                    }
                    var actorHandCheckpoint = new RulesDecisionCheckpoint
                    {
                        Kind = "MonitorActorHand",
                        DecisionKind = PendingDecisionKind.HandCard,
                        ContinuationKind = RuleContinuationKind.MonitorActorHand,
                        ActorPlayerId = actorId,
                        TargetPlayerId = targetId,
                        CardInstanceId = playedCard.InstanceId,
                        Prompt = actorPrompt,
                        CandidateCardInstanceIds = new List<int>(actorHandIds)
                    };
                    RequestPendingDecision<int>(actorHandCheckpoint,
                        onChosen => _agents[actorId].RequestSelectHandCard(State, Knowledge,
                            actorPrompt, actorHandIds, allowSkip: false, onChosen),
                        actorCardId =>
                        {
                            if (!actorHandIds.Contains(actorCardId)) actorCardId = actorHandIds[0];

                            Action askTarget = () =>
                            {
                                string targetPrompt = $"【班长】{State.Players[actorId].SeatName} 指定与你换牌，请选择 1 张手牌交给对方：";
                                var targetHandCheckpoint = new RulesDecisionCheckpoint
                                {
                                    Kind = "MonitorTargetHand",
                                    DecisionKind = PendingDecisionKind.HandCard,
                                    ContinuationKind = RuleContinuationKind.MonitorTargetHand,
                                    ActorPlayerId = actorId,
                                    TargetPlayerId = targetId,
                                    CardInstanceId = actorCardId,
                                    SecondaryCardInstanceId = playedCard.InstanceId,
                                    Prompt = targetPrompt,
                                    CandidateCardInstanceIds = new List<int>(targetHandIds)
                                };
                                RequestPendingDecision<int>(targetHandCheckpoint,
                                    onChosen => _agents[targetId].RequestSelectHandCard(State, Knowledge,
                                        targetPrompt, targetHandIds, allowSkip: false, onChosen),
                                    targetCardId =>
                                    {
                                        if (!targetHandIds.Contains(targetCardId)) targetCardId = targetHandIds[0];

                                        CompleteMonitorSwap(actorId, targetId, actorCardId, targetCardId);
                                    });
                            };

                            if (targetId == 0 && actorId != 0)
                            {
                                EmitEvent(new GameEvent
                                {
                                    EventType = GameEventType.SkillAnnounced,
                                    ActorPlayerId = actorId,
                                    TargetPlayerId = targetId,
                                    CardType = CardType.Monitor,
                                    Message = $"{State.Players[actorId].SeatName} 使用【班长】选中了你，请准备选牌互换！"
                                }, askTarget);
                            }
                            else
                            {
                                askTarget();
                            }
                        });
                    });
            });
        }

        private void CompleteMonitorSwap(int actorId, int targetId, int actorCardId, int targetCardId)
        {
            var cardFromActor = State.Players[actorId].FindHandCard(actorCardId);
            var cardFromTarget = State.Players[targetId].FindHandCard(targetCardId);
            State.Players[actorId].Hand.Remove(cardFromActor);
            State.Players[targetId].Hand.Remove(cardFromTarget);
            cardFromActor.OwnerPlayerId = targetId;
            cardFromTarget.OwnerPlayerId = actorId;
            State.Players[targetId].Hand.Add(cardFromActor);
            State.Players[actorId].Hand.Add(cardFromTarget);

            Knowledge.ObserveCard(actorId, cardFromTarget);
            Knowledge.ObserveCard(actorId, cardFromActor);
            Knowledge.ObserveCard(targetId, cardFromActor);
            Knowledge.ObserveCard(targetId, cardFromTarget);
            Knowledge.ForgetCardForAllExcept(cardFromActor.InstanceId, actorId, targetId);
            Knowledge.ForgetCardForAllExcept(cardFromTarget.InstanceId, actorId, targetId);
            Knowledge.RecordHiddenHandDeparture(actorId, cardFromActor.Type, targetId);
            Knowledge.RecordHiddenHandDeparture(targetId, cardFromTarget.Type, actorId);
            Knowledge.InvalidateHandMemoriesForOthers(actorId, State.Players[actorId].Hand, targetId);
            Knowledge.InvalidateHandMemoriesForOthers(targetId, State.Players[targetId].Hand, actorId);

            string message = $"{State.Players[actorId].SeatName} 与 {State.Players[targetId].SeatName} 背面互换了 1 张手牌。";
            State.AddLog(message);
            EmitEvent(new GameEvent
            {
                EventType = GameEventType.CardsSwapped,
                ActorPlayerId = actorId,
                TargetPlayerId = targetId,
                CardInstanceId = cardFromActor.InstanceId,
                SecondaryCardInstanceId = cardFromTarget.InstanceId,
                FromZone = CardZone.Hand,
                ToZone = CardZone.Hand,
                Message = message
            }, FinishTurn);
        }

        private void RequestParallelHandChoices(int[] seats, List<int>[] candidateCards, string[] prompts, Action<int[]> onPicked)
        {
            var batch = new object();
            _pendingHandChoiceBatch = batch;
            var choices = new int[seats.Length];
            var received = new bool[seats.Length];
            int remaining = seats.Length;
            bool dispatching = true;
            void Complete()
            {
                if (dispatching || remaining != 0 || !ReferenceEquals(batch, _pendingHandChoiceBatch)) return;
                _pendingHandChoiceBatch = null;
                onPicked(choices);
            }
            DispatchHandChoiceBatch(() =>
            {
                for (int i = 0; i < seats.Length; i++)
                {
                    int index = i;
                    var candidates = new List<int>(candidateCards[index]);
                    _agents[seats[index]].RequestSelectHandCard(State, Knowledge, prompts[index], candidates,
                        allowSkip: false, chosen =>
                        {
                            if (_isCancelled || !ReferenceEquals(batch, _pendingHandChoiceBatch) || received[index]) return;
                            choices[index] = candidateCards[index].Contains(chosen) ? chosen : candidateCards[index][0];
                            received[index] = true;
                            remaining--;
                            Complete();
                        });
                }
            });
            dispatching = false;
            Complete();
        }

        private void ResolveTopStudent(int actorId, CardInstance playedCard)
        {
            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.TopStudent,
                Message = $"{State.Players[actorId].SeatName} 发动【优等生】：众人闭眼，持有【犯人】者秘密回应……"
            }, () =>
            {
                var responders = new List<int>();
                int alienHolder = -1;

                for (int p = 0; p < State.SeatCount; p++)
                {
                    if (p == actorId) continue;
                    if (State.Players[p].HasHandCardType(CardType.Prisoner))
                    {
                        responders.Add(p);
                        foreach (var card in State.Players[p].Hand)
                            Knowledge.MarkPrisonerExposed(p, card);
                    }
                    else if (State.Players[p].HasHandCardType(CardType.Alien))
                    {
                        alienHolder = p;
                    }
                }

                Action finalizeTopStudent = () =>
                {
                    responders.Sort();
                    var locked = State.Players.Where(player => player.Hand.Count == 1).Select(player => player.PlayerId);
                    Knowledge.RecordTopStudentCheck(actorId, State.TurnCount, actorId, responders, locked);

                    string body;
                    if (responders.Count == 0)
                    {
                        body = "无人回应！（【犯人】不在其他玩家手中，可能在你的手牌或调和/怀疑区）";
                    }
                    else
                    {
                        var names = new List<string>();
                        for (int i = 0; i < responders.Count; i++)
                            names.Add(State.Players[responders[i]].SeatName);
                        body = $"以下玩家秘密回应了【优等生】：{string.Join("、", names)}（注意：外星人可能混入伪装！）";
                    }

                    var info = new PrivateRevealInfo
                    {
                        Kind = PrivateRevealKind.TopStudentResponders,
                        ViewerPlayerId = actorId,
                        Title = "【优等生】秘密查凶结果",
                        Body = body,
                        ResponderPlayerIds = new List<int>(responders)
                    };

                    string publicMsg = $"{State.Players[actorId].SeatName} 完成了【优等生】秘密查凶。";
                    State.AddLog(publicMsg);

                    var revealCheckpoint = new RulesDecisionCheckpoint
                    {
                        Kind = "TopStudentRevealToUser",
                        DecisionKind = PendingDecisionKind.Acknowledgement,
                        ContinuationKind = RuleContinuationKind.TopStudentRevealToUser,
                        ActorPlayerId = actorId,
                        TargetPlayerId = actorId,
                        CardInstanceId = playedCard.InstanceId,
                        SelectedPlayerIds = new List<int>(responders)
                    };
                    RequestPendingDecision<bool>(revealCheckpoint,
                        onAcknowledged => _agents[actorId].NotifyPrivateInfo(info, () => onAcknowledged(true)),
                        acknowledged =>
                        {
                            EmitEvent(new GameEvent
                            {
                                EventType = GameEventType.TopStudentResolved,
                                ActorPlayerId = actorId,
                                CardType = CardType.TopStudent,
                                IntPayload = new List<int>(responders),
                                Message = publicMsg
                            }, FinishTurn);
                        });
                };

                if (alienHolder != -1)
                {
                    var bluffCheckpoint = new RulesDecisionCheckpoint
                    {
                        Kind = "TopStudentAlienBluff",
                        DecisionKind = PendingDecisionKind.AlienBluff,
                        ContinuationKind = RuleContinuationKind.TopStudentAlienBluff,
                        ActorPlayerId = alienHolder,
                        TargetPlayerId = actorId,
                        CardInstanceId = playedCard.InstanceId,
                        SelectedPlayerIds = new List<int>(responders)
                    };
                    RequestPendingDecision<bool>(bluffCheckpoint,
                        onChosen => _agents[alienHolder].RequestAlienBluff(State, Knowledge, actorId, onChosen),
                        bluff =>
                        {
                            if (bluff) responders.Add(alienHolder);
                            finalizeTopStudent();
                        });
                }
                else
                {
                    finalizeTopStudent();
                }
            });
        }

        private void ResolveYoungLady(int actorId, CardInstance playedCard)
        {
            var others = GetUnlockedOtherPlayerIds(actorId);
            if (others.Count == 0)
            {
                string fizzleMsg = $"{State.Players[actorId].SeatName} 发动【大小姐】，但其余玩家均已锁定最后 1 张底牌，技能落空。";
                State.AddLog(fizzleMsg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    CardType = CardType.YoungLady,
                    Message = fizzleMsg
                }, FinishTurn);
                return;
            }

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.YoungLady,
                Message = $"{State.Players[actorId].SeatName} 发动【大小姐】：随机抽取他方 1 张手牌再返还 1 张！"
            }, () =>
            {
                const string targetPrompt = "【大小姐】请选择要随机抽牌的目标玩家：";
                var targetCheckpoint = new RulesDecisionCheckpoint
                {
                    Kind = "YoungLadyTarget",
                    DecisionKind = PendingDecisionKind.TargetPlayer,
                    ContinuationKind = RuleContinuationKind.YoungLadyTarget,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    Prompt = targetPrompt,
                    CandidatePlayerIds = new List<int>(others)
                };
                RequestPendingDecision<int>(targetCheckpoint,
                    onChosen => _agents[actorId].RequestSelectTargetPlayer(State, Knowledge, targetPrompt, others, onChosen),
                    targetId =>
                    {
                    if (!others.Contains(targetId)) targetId = others[0];
                    var targetHand = State.Players[targetId].Hand;
                    int drawIdx = _rng.Next(targetHand.Count);
                    var drawnCard = targetHand[drawIdx];

                    targetHand.RemoveAt(drawIdx);
                    drawnCard.OwnerPlayerId = actorId;
                    State.Players[actorId].Hand.Add(drawnCard);

                    Knowledge.ObserveCard(actorId, drawnCard);
                    Knowledge.ObserveCard(targetId, drawnCard); // 原持有人能从自己的手牌变化确认哪张被抽走。
                    Knowledge.ForgetCardForAllExcept(drawnCard.InstanceId, actorId, targetId);
                    Knowledge.RecordHiddenHandDeparture(targetId, drawnCard.Type, actorId);
                    Knowledge.InvalidateHandMemoriesForOthers(targetId, targetHand, actorId);

                    string drawMsg = $"{State.Players[actorId].SeatName} 从 {State.Players[targetId].SeatName} 随机抽走了 1 张牌。";
                    EmitEvent(new GameEvent
                    {
                        EventType = GameEventType.YoungLadyDrawn,
                        ActorPlayerId = actorId,
                        TargetPlayerId = targetId,
                        CardInstanceId = drawnCard.InstanceId,
                        CardType = drawnCard.Type,
                        FromZone = CardZone.Hand,
                        ToZone = CardZone.Hand,
                        Message = drawMsg
                    }, () =>
                    {
                        var actorHandIds = GetHandIds(actorId);
                        string returnPrompt = $"【大小姐】你抽到了【{drawnCard.DisplayName}（{drawnCard.Value}）】！请选择 1 张手牌背面返还给 {State.Players[targetId].SeatName}：";
                        var returnCheckpoint = new RulesDecisionCheckpoint
                        {
                            Kind = "YoungLadyReturnHand",
                            DecisionKind = PendingDecisionKind.HandCard,
                            ContinuationKind = RuleContinuationKind.YoungLadyReturnHand,
                            ActorPlayerId = actorId,
                            TargetPlayerId = targetId,
                            CardInstanceId = drawnCard.InstanceId,
                            SecondaryCardInstanceId = playedCard.InstanceId,
                            Prompt = returnPrompt,
                            CandidateCardInstanceIds = new List<int>(actorHandIds)
                        };
                        RequestPendingDecision<int>(returnCheckpoint,
                            onChosen => _agents[actorId].RequestSelectHandCard(State, Knowledge,
                                returnPrompt, actorHandIds, allowSkip: false, onChosen),
                            returnCardId =>
                        {
                            if (!actorHandIds.Contains(returnCardId)) returnCardId = actorHandIds[0];
                            var retCard = State.Players[actorId].FindHandCard(returnCardId);
                            State.Players[actorId].Hand.Remove(retCard);
                            retCard.OwnerPlayerId = targetId;
                            State.Players[targetId].Hand.Add(retCard);

                            Knowledge.ObserveCard(targetId, retCard);
                            Knowledge.ObserveCard(actorId, retCard);
                            Knowledge.ForgetCardForAllExcept(retCard.InstanceId, actorId, targetId);
                            Knowledge.RecordHiddenHandDeparture(actorId, retCard.Type, targetId);
                            Knowledge.InvalidateHandMemoriesForOthers(actorId, State.Players[actorId].Hand, targetId);

                            string retMsg = $"{State.Players[actorId].SeatName} 向 {State.Players[targetId].SeatName} 背面返还了 1 张牌。";
                            State.AddLog(retMsg);

                            EmitEvent(new GameEvent
                            {
                                EventType = GameEventType.YoungLadyReturned,
                                ActorPlayerId = actorId,
                                TargetPlayerId = targetId,
                                CardInstanceId = retCard.InstanceId,
                                FromZone = CardZone.Hand,
                                ToZone = CardZone.Hand,
                                Message = retMsg
                            }, FinishTurn);
                            });
                    });
                    });
            });
        }

        private void ResolveNews(int actorId, CardInstance playedCard)
        {
            // 官方规则：跳过已离场锁定（仅剩 1 张底牌）的其他玩家，将手牌传给左手边下一位未锁定玩家
            int seatCount = State.SeatCount;
            var participants = new List<int>(seatCount);
            for (int p = 0; p < seatCount; p++)
            {
                if (State.Players[p].Hand.Count == 0) continue;
                if (p == actorId || State.Players[p].Hand.Count > 1)
                {
                    participants.Add(p);
                }
            }

            if (participants.Count < 2)
            {
                string fizzleMsg = $"{State.Players[actorId].SeatName} 发动【新闻部】，但其余玩家均已锁定最后 1 张底牌，技能落空。";
                State.AddLog(fizzleMsg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    CardType = CardType.News,
                    Message = fizzleMsg
                }, FinishTurn);
                return;
            }

            string announceMsg = participants.Count == seatCount
                ? $"{State.Players[actorId].SeatName} 发动【新闻部】：全员同时选 1 张手牌传给左手边玩家！"
                : $"{State.Players[actorId].SeatName} 发动【新闻部】：未锁定底牌的玩家各选 1 张手牌传给左手边下一位未锁定玩家！";

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.News,
                Message = announceMsg
            }, () =>
            {
                if (DispatchHandChoiceBatch != null)
                {
                    var prompts = participants.Select((_, index) =>
                        $"【新闻部】请选择 1 张手牌传给左手边的 {State.Players[participants[(index + 1) % participants.Count]].SeatName}：").ToArray();
                    RequestParallelHandChoices(participants.ToArray(), participants.Select(GetHandIds).ToArray(), prompts,
                        picks => CollectNewsChoiceRecursive(actorId, playedCard, participants, participants.Count, picks));
                    return;
                }
                var chosenCardIds = new int[participants.Count];
                CollectNewsChoiceRecursive(actorId, playedCard, participants, 0, chosenCardIds);
            });
        }

        private void CollectNewsChoiceRecursive(int actorId, CardInstance playedCard, List<int> participants, int stepIndex, int[] chosenCardIds)
        {
            if (stepIndex >= participants.Count)
            {
                // 全部选完，同时按未锁定顺时针环传递
                var cardsToPass = new CardInstance[participants.Count];
                for (int i = 0; i < participants.Count; i++)
                {
                    int seatId = participants[i];
                    var card = State.Players[seatId].FindHandCard(chosenCardIds[i]) ?? State.Players[seatId].Hand[0];
                    cardsToPass[i] = card;
                    State.Players[seatId].Hand.Remove(card);
                }

                var payload = new List<int>(participants.Count);
                for (int i = 0; i < participants.Count; i++)
                {
                    int sender = participants[i];
                    int receiver = participants[(i + 1) % participants.Count];
                    var card = cardsToPass[i];
                    card.OwnerPlayerId = receiver;
                    State.Players[receiver].Hand.Add(card);
                    payload.Add(card.InstanceId);

                    Knowledge.ObserveCard(receiver, card);
                    Knowledge.ObserveCard(sender, card);
                    Knowledge.ForgetCardForAllExcept(card.InstanceId, sender, receiver);
                    Knowledge.RecordHiddenHandDeparture(sender, card.Type, receiver);
                }

                for (int i = 0; i < participants.Count; i++)
                {
                    int sender = participants[i];
                    int receiver = participants[(i + 1) % participants.Count];
                    Knowledge.InvalidateHandMemoriesForOthers(sender, State.Players[sender].Hand, receiver);
                }

                for (int i = 0; i < participants.Count; i++)
                {
                    int sender = participants[i];
                    int nextSeat = participants[(i + 1) % participants.Count];
                    // 所有旁观者的旧位置失效后，再写入双方亲自经手的牌。
                    Knowledge.ObserveCard(sender, cardsToPass[i]);
                    Knowledge.ObserveCard(nextSeat, cardsToPass[i]);
                }

                string passMsg = participants.Count == State.SeatCount
                    ? "【新闻部】全员已完成向左手边传递手牌！"
                    : "【新闻部】未锁定玩家已完成向左手边传递手牌（已跳过仅剩 1 张底牌的玩家）！";
                State.AddLog(passMsg);

                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.NewsPassed,
                    CardType = CardType.News,
                    IntPayload = payload,
                    Message = passMsg
                }, FinishTurn);
                return;
            }

            int currentSeat = participants[stepIndex];
            int leftNeighbor = participants[(stepIndex + 1) % participants.Count];
            var handIds = GetHandIds(currentSeat);
            string prompt = $"【新闻部】请选择 1 张手牌传给左手边的 {State.Players[leftNeighbor].SeatName}：";
            var checkpoint = new RulesDecisionCheckpoint
            {
                Kind = "NewsCollectChoice",
                DecisionKind = PendingDecisionKind.HandCard,
                ContinuationKind = RuleContinuationKind.NewsCollectChoice,
                ActorPlayerId = currentSeat,
                SourcePlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                StepIndex = stepIndex,
                Prompt = prompt,
                CandidateCardInstanceIds = new List<int>(handIds),
                SelectedCardInstanceIds = chosenCardIds.Take(stepIndex).ToList()
            };
            RequestPendingDecision<int>(checkpoint,
                onChosen => _agents[currentSeat].RequestSelectHandCard(State, Knowledge, prompt, handIds,
                    allowSkip: false, onChosen),
                chosenId =>
                {
                    chosenCardIds[stepIndex] = handIds.Contains(chosenId) ? chosenId : handIds[0];
                    CollectNewsChoiceRecursive(actorId, playedCard, participants, stepIndex + 1, chosenCardIds);
                });
        }

        private void ResolveBook(int actorId, CardInstance playedCard)
        {
            if (State.PreservationZone.Count == 0)
            {
                string msg = $"{State.Players[actorId].SeatName} 发动【图书委员】，但调和区目前为空。";
                State.AddLog(msg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardType = CardType.Book,
                    Message = msg
                }, FinishTurn);
                return;
            }

            Knowledge.ObserveAll(actorId, State.PreservationZone);
            string logMsg = $"{State.Players[actorId].SeatName} 通过【图书委员】秘密查看了调和区全部 {State.PreservationZone.Count} 张牌。";
            State.AddLog(logMsg);

            int sum = 0;
            var copies = new List<CardInstance>(State.PreservationZone.Count);
            for (int i = 0; i < State.PreservationZone.Count; i++)
            {
                sum += State.PreservationZone[i].Value;
                copies.Add(State.PreservationZone[i].Clone());
            }

            var info = new PrivateRevealInfo
            {
                Kind = PrivateRevealKind.BookPreservationCards,
                ViewerPlayerId = actorId,
                Title = "【图书委员】调和区秘密查验",
                Body = $"当前调和区共有 {copies.Count} 张牌，已知总调和值为 {sum}（目标 ≥ {State.PreservationThreshold}）。",
                RevealedCards = copies
            };

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.PrivatePeek,
                ActorPlayerId = actorId,
                CardType = CardType.Book,
                Message = logMsg
            }, () =>
            {
                var checkpoint = new RulesDecisionCheckpoint
                {
                    Kind = "BookPrivateAcknowledgement",
                    DecisionKind = PendingDecisionKind.Acknowledgement,
                    ContinuationKind = RuleContinuationKind.BookPrivateAcknowledgement,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId
                };
                RequestPendingDecision<bool>(checkpoint,
                    onAcknowledged => _agents[actorId].NotifyPrivateInfo(info, () => onAcknowledged(true)),
                    _ => FinishTurn());
            });
        }

        private void ResolveDiscipline(int actorId, CardInstance playedCard)
        {
            var others = GetOtherPlayerIds(actorId);
            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.Discipline,
                Message = $"{State.Players[actorId].SeatName} 发动【风纪委员】：选择 1 名玩家查看其全部手牌！"
            }, () =>
            {
                const string prompt = "【风纪委员】请选择要查看手牌的玩家：";
                var checkpoint = new RulesDecisionCheckpoint
                {
                    Kind = "DisciplineTarget",
                    DecisionKind = PendingDecisionKind.TargetPlayer,
                    ContinuationKind = RuleContinuationKind.DisciplineTarget,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    Prompt = prompt,
                    CandidatePlayerIds = new List<int>(others)
                };
                RequestPendingDecision<int>(checkpoint,
                    onChosen => _agents[actorId].RequestSelectTargetPlayer(State, Knowledge, prompt, others, onChosen),
                    targetId =>
                    {
                    if (!others.Contains(targetId)) targetId = others[0];
                    var targetHand = State.Players[targetId].Hand;
                    Knowledge.ObserveAll(actorId, targetHand);
                    foreach (var card in targetHand) Knowledge.MarkPrisonerExposed(targetId, card);

                    var copies = new List<CardInstance>(targetHand.Count);
                    for (int i = 0; i < targetHand.Count; i++) copies.Add(targetHand[i].Clone());

                    string logMsg = $"{State.Players[actorId].SeatName} 通过【风纪委员】查看了 {State.Players[targetId].SeatName} 的全部手牌。";
                    State.AddLog(logMsg);

                    var info = new PrivateRevealInfo
                    {
                        Kind = PrivateRevealKind.DisciplineTargetHand,
                        ViewerPlayerId = actorId,
                        TargetPlayerId = targetId,
                        Title = $"【风纪委员】{State.Players[targetId].SeatName} 的当前手牌",
                        Body = $"{State.Players[targetId].SeatName} 当前持有以下 {copies.Count} 张手牌：",
                        RevealedCards = copies
                    };

                    EmitEvent(new GameEvent
                    {
                        EventType = GameEventType.PrivatePeek,
                        ActorPlayerId = actorId,
                        TargetPlayerId = targetId,
                        CardType = CardType.Discipline,
                        Message = logMsg
                    }, () =>
                    {
                        var acknowledgement = new RulesDecisionCheckpoint
                        {
                            Kind = "DisciplinePrivateAcknowledgement",
                            DecisionKind = PendingDecisionKind.Acknowledgement,
                            ContinuationKind = RuleContinuationKind.DisciplinePrivateAcknowledgement,
                            ActorPlayerId = actorId,
                            TargetPlayerId = targetId,
                            CardInstanceId = playedCard.InstanceId
                        };
                        RequestPendingDecision<bool>(acknowledgement,
                            onAcknowledged => _agents[actorId].NotifyPrivateInfo(info, () => onAcknowledged(true)),
                            _ => FinishTurn());
                    });
                    });
            });
        }

        private void ResolveHealthCare(int actorId, CardInstance playedCard)
        {
            var ctx = new ZonePickContext
            {
                Kind = ZonePickKind.OtherFaceUpNonHealthCare,
                Prompt = "【保健委员】请选择 1 张其他玩家正面已打出的非【保健委员】牌加入手牌："
            };

            for (int p = 0; p < State.SeatCount; p++)
            {
                if (p == actorId) continue;
                var list = State.Players[p].FaceUpCards;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Type == CardType.HealthCare) continue;
                    ctx.Options.Add(new ZoneCardOption
                    {
                        CardInstanceId = list[i].InstanceId,
                        OwnerPlayerId = p,
                        SlotIndex = i,
                        IsFaceUp = true,
                        KnownTypeForViewer = list[i].Type
                    });
                }
            }

            if (ctx.Options.Count == 0)
            {
                string msg = $"{State.Players[actorId].SeatName} 发动【保健委员】，但场上无可拾取的目标牌。";
                State.AddLog(msg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardType = CardType.HealthCare,
                    Message = msg
                }, FinishTurn);
                return;
            }

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.HealthCare,
                Message = $"{State.Players[actorId].SeatName} 发动【保健委员】：从他方正面区拾取 1 张牌！"
            }, () =>
            {
                var checkpoint = new RulesDecisionCheckpoint
                {
                    Kind = "HealthCarePick",
                    DecisionKind = PendingDecisionKind.ZoneCard,
                    ContinuationKind = RuleContinuationKind.HealthCarePick,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    AllowSkip = false,
                    Prompt = ctx.Prompt,
                    ZoneContext = ctx,
                    CandidateCardInstanceIds = ctx.Options.Select(option => option.CardInstanceId).ToList()
                };
                RequestPendingDecision<int>(checkpoint,
                    onChosen => _agents[actorId].RequestSelectZoneCard(State, Knowledge, ctx, allowSkip: false, onChosen),
                    chosenId =>
                    {
                    var opt = FindOption(ctx.Options, chosenId) ?? ctx.Options[0];
                    var ownerSeat = State.Players[opt.OwnerPlayerId];
                    var card = FindInList(ownerSeat.FaceUpCards, opt.CardInstanceId);
                    if (card == null)
                    {
                        FinishTurn();
                        return;
                    }

                    ownerSeat.FaceUpCards.Remove(card);
                    card.Zone = CardZone.Hand;
                    card.OwnerPlayerId = actorId;
                    card.IsFaceUp = false;
                    card.HasTriggeredInfection = false;
                    State.Players[actorId].Hand.Add(card);
                    Knowledge.ObserveByAll(card);

                    string logMsg = $"{State.Players[actorId].SeatName} 通过【保健委员】拿走了 {ownerSeat.SeatName} 正面区的【{card.DisplayName}】。";
                    State.AddLog(logMsg);

                    EmitEvent(new GameEvent
                    {
                        EventType = GameEventType.CardTransferred,
                        ActorPlayerId = actorId,
                        TargetPlayerId = opt.OwnerPlayerId,
                        CardInstanceId = card.InstanceId,
                        CardType = card.Type,
                        FromZone = CardZone.FaceUp,
                        ToZone = CardZone.Hand,
                        Message = logMsg
                    }, FinishTurn);
                    });
            });
        }

        private void ResolveHomeGoer(int actorId, CardInstance playedCard)
        {
            if (State.PreservationZone.Count == 0)
            {
                string msg = $"{State.Players[actorId].SeatName} 发动【归宅部】，但调和区为空无法交换。";
                State.AddLog(msg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardType = CardType.HomeGoer,
                    Message = msg
                }, FinishTurn);
                return;
            }

            var ctx = BuildPreservationPickContext(actorId, "【归宅部】请选择调和区 1 张扣置牌进行交换（或点跳过放弃）：");
            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.HomeGoer,
                Message = $"{State.Players[actorId].SeatName} 发动【归宅部】：可与调和区交换 1 张牌！"
            }, () =>
            {
                var zoneCheckpoint = new RulesDecisionCheckpoint
                {
                    Kind = "HomeGoerZone",
                    DecisionKind = PendingDecisionKind.ZoneCard,
                    ContinuationKind = RuleContinuationKind.HomeGoerZone,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    AllowSkip = true,
                    Prompt = ctx.Prompt,
                    ZoneContext = ctx,
                    CandidateCardInstanceIds = ctx.Options.Select(option => option.CardInstanceId).ToList()
                };
                RequestPendingDecision<int>(zoneCheckpoint,
                    onChosen => _agents[actorId].RequestSelectZoneCard(State, Knowledge, ctx, allowSkip: true, onChosen),
                    presCardId =>
                    {
                    int presIdx = FindIndexInList(State.PreservationZone, presCardId);
                    if (presIdx < 0)
                    {
                        string skipMsg = $"{State.Players[actorId].SeatName} 选择放弃【归宅部】交换。";
                        State.AddLog(skipMsg);
                        EmitEvent(new GameEvent
                        {
                            EventType = GameEventType.SkillFizzled,
                            ActorPlayerId = actorId,
                            CardType = CardType.HomeGoer,
                            Message = skipMsg
                        }, FinishTurn);
                        return;
                    }

                    var handIds = GetHandIds(actorId);
                    const string handPrompt = "【归宅部】请选择 1 张自己的手牌（含犯人）换入调和区：";
                    var handCheckpoint = new RulesDecisionCheckpoint
                    {
                        Kind = "HomeGoerHand",
                        DecisionKind = PendingDecisionKind.HandCard,
                        ContinuationKind = RuleContinuationKind.HomeGoerHand,
                        ActorPlayerId = actorId,
                        CardInstanceId = presCardId,
                        SecondaryCardInstanceId = playedCard.InstanceId,
                        Prompt = handPrompt,
                        AllowSkip = true,
                        CandidateCardInstanceIds = new List<int>(handIds)
                    };
                    RequestPendingDecision<int>(handCheckpoint,
                        onChosen => _agents[actorId].RequestSelectHandCard(State, Knowledge, handPrompt, handIds,
                            allowSkip: true, onChosen),
                        handCardId =>
                        {
                        var handCard = State.Players[actorId].FindHandCard(handCardId);
                        if (handCard == null)
                        {
                            string skipMsg = $"{State.Players[actorId].SeatName} 取消了【归宅部】交换。";
                            State.AddLog(skipMsg);
                            EmitEvent(new GameEvent
                            {
                                EventType = GameEventType.SkillFizzled,
                                ActorPlayerId = actorId,
                                CardType = CardType.HomeGoer,
                                Message = skipMsg
                            }, FinishTurn);
                            return;
                        }

                        var presCard = State.PreservationZone[presIdx];
                        State.Players[actorId].Hand.Remove(handCard);

                        handCard.Zone = CardZone.Preservation;
                        handCard.OwnerPlayerId = -1;
                        handCard.IsFaceUp = false;
                        State.PreservationZone[presIdx] = handCard;

                        presCard.Zone = CardZone.Hand;
                        presCard.OwnerPlayerId = actorId;
                        presCard.IsFaceUp = false;
                        State.Players[actorId].Hand.Add(presCard);

                        Knowledge.ObserveCard(actorId, presCard);
                        Knowledge.ObserveCard(actorId, handCard);
                        Knowledge.ForgetCardForAllExcept(handCard.InstanceId, actorId);
                        Knowledge.RecordHiddenHandDeparture(actorId, handCard.Type);
                        Knowledge.ForgetCardForAllExcept(presCard.InstanceId, actorId);
                        Knowledge.ForgetCardsForAllExcept(State.PreservationZone, actorId);
                        Knowledge.InvalidateHandMemoriesForOthers(actorId, State.Players[actorId].Hand);

                        string swapMsg = $"{State.Players[actorId].SeatName} 通过【归宅部】将 1 张手牌与调和区第 {presIdx + 1} 张牌互换。";
                        State.AddLog(swapMsg);

                        EmitEvent(new GameEvent
                        {
                            EventType = GameEventType.CardsSwapped,
                            ActorPlayerId = actorId,
                            CardInstanceId = handCard.InstanceId,
                            SecondaryCardInstanceId = presCard.InstanceId,
                            FromZone = CardZone.Hand,
                            ToZone = CardZone.Preservation,
                            Message = swapMsg
                        }, FinishTurn);
                        });
                    });
            });
        }

        private void ResolveAccomplice(int actorId, CardInstance playedCard)
        {
            var ctx = new ZonePickContext
            {
                Kind = ZonePickKind.AnyDoubtCard,
                Prompt = "【共犯】请选择任意玩家面前 1 张怀疑牌进行转移："
            };

            for (int p = 0; p < State.SeatCount; p++)
            {
                var doubts = State.Players[p].DoubtCards;
                for (int i = 0; i < doubts.Count; i++)
                {
                    CardType? known = Knowledge.TryGetLocatedKnownType(actorId, doubts[i].InstanceId, out var kt) ? kt : (CardType?)null;
                    ctx.Options.Add(new ZoneCardOption
                    {
                        CardInstanceId = doubts[i].InstanceId,
                        OwnerPlayerId = p,
                        SlotIndex = i,
                        IsFaceUp = false,
                        KnownTypeForViewer = known
                    });
                }
            }

            if (ctx.Options.Count == 0)
            {
                string msg = $"{State.Players[actorId].SeatName} 发动【共犯】，但全场暂无怀疑牌可转移。";
                State.AddLog(msg);
                EmitEvent(new GameEvent
                {
                    EventType = GameEventType.SkillFizzled,
                    ActorPlayerId = actorId,
                    CardType = CardType.Accomplice,
                    Message = msg
                }, FinishTurn);
                return;
            }

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.SkillAnnounced,
                ActorPlayerId = actorId,
                CardInstanceId = playedCard.InstanceId,
                CardType = CardType.Accomplice,
                Message = $"{State.Players[actorId].SeatName} 发动【共犯】：转移 1 张怀疑牌！"
            }, () =>
            {
                var zoneCheckpoint = new RulesDecisionCheckpoint
                {
                    Kind = "AccompliceZone",
                    DecisionKind = PendingDecisionKind.ZoneCard,
                    ContinuationKind = RuleContinuationKind.AccompliceZone,
                    ActorPlayerId = actorId,
                    CardInstanceId = playedCard.InstanceId,
                    AllowSkip = false,
                    Prompt = ctx.Prompt,
                    ZoneContext = ctx,
                    CandidateCardInstanceIds = ctx.Options.Select(option => option.CardInstanceId).ToList()
                };
                RequestPendingDecision<int>(zoneCheckpoint,
                    onChosen => _agents[actorId].RequestSelectZoneCard(State, Knowledge, ctx, allowSkip: false, onChosen),
                    chosenCardId =>
                    {
                    var opt = FindOption(ctx.Options, chosenCardId) ?? ctx.Options[0];
                    int sourceOwner = opt.OwnerPlayerId;
                    var destCandidates = GetOtherPlayerIds(sourceOwner);

                    string targetPrompt = $"【共犯】请选择将该怀疑牌从 {State.Players[sourceOwner].SeatName} 转移至哪位玩家面前：";
                    var targetCheckpoint = new RulesDecisionCheckpoint
                    {
                        Kind = "AccompliceTarget",
                        DecisionKind = PendingDecisionKind.TargetPlayer,
                        ContinuationKind = RuleContinuationKind.AccompliceTarget,
                        ActorPlayerId = actorId,
                        SourcePlayerId = sourceOwner,
                        CardInstanceId = opt.CardInstanceId,
                        SecondaryCardInstanceId = playedCard.InstanceId,
                        Prompt = targetPrompt,
                        CandidatePlayerIds = new List<int>(destCandidates)
                    };
                    RequestPendingDecision<int>(targetCheckpoint,
                        onChosen => _agents[actorId].RequestSelectTargetPlayer(State, Knowledge,
                            targetPrompt, destCandidates, onChosen),
                        destPlayerId =>
                        {
                            if (!destCandidates.Contains(destPlayerId)) destPlayerId = destCandidates[0];
                            var doubtCard = FindInList(State.Players[sourceOwner].DoubtCards, opt.CardInstanceId);
                            if (doubtCard == null)
                            {
                                FinishTurn();
                                return;
                            }

                            State.Players[sourceOwner].DoubtCards.Remove(doubtCard);
                            doubtCard.OwnerPlayerId = destPlayerId;
                            State.Players[destPlayerId].DoubtCards.Add(doubtCard);

                            string msg = $"{State.Players[actorId].SeatName} 通过【共犯】将 {State.Players[sourceOwner].SeatName} 的 1 张怀疑牌转移到了 {State.Players[destPlayerId].SeatName} 面前。";
                            State.AddLog(msg);

                            EmitEvent(new GameEvent
                            {
                                EventType = GameEventType.CardTransferred,
                                ActorPlayerId = actorId,
                                TargetPlayerId = destPlayerId,
                                CardInstanceId = doubtCard.InstanceId,
                                FromZone = CardZone.Doubt,
                                ToZone = CardZone.Doubt,
                                IntPayload = new List<int> { sourceOwner, destPlayerId },
                                Message = msg
                            }, FinishTurn);
                        });
                    });
            });
        }

        private void FinishTurn()
        {
            int finishedActor = State.CurrentTurnPlayerId;
            State.TurnCount++;
            State.CurrentTurnPlayerId = (State.CurrentTurnPlayerId + 1) % State.SeatCount;

            if (CheckEndgameCondition())
            {
                TriggerEndgame();
                return;
            }

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.TurnCompleted,
                ActorPlayerId = finishedActor,
                TargetPlayerId = State.CurrentTurnPlayerId,
                Message = $"第 {State.TurnCount} 回合结束"
            }, () =>
            {
                if (AutoAdvanceTurns && State.Phase == GamePhase.InProgress)
                {
                    EnqueueStep(BeginCurrentTurn);
                }
            });
        }

        private bool CheckEndgameCondition()
        {
            return State.AllPlayersHaveOneCard() || State.TurnCount >= State.MaxTurnLimit;
        }

        private void TriggerEndgame()
        {
            State.Phase = GamePhase.Endgame;
            LastEndgameResult = VictoryResolver.Resolve(State, State.PreservationThreshold);
            State.AddLog($"终局结算：{LastEndgameResult.Headline} {LastEndgameResult.DetailReason}");

            EmitEvent(new GameEvent
            {
                EventType = GameEventType.MatchEnded,
                Message = LastEndgameResult.Headline,
                EndgameResult = LastEndgameResult
            }, null);
        }

        private ZonePickContext BuildPreservationPickContext(int viewerId, string prompt)
        {
            var ctx = new ZonePickContext
            {
                Kind = ZonePickKind.PreservationSlot,
                Prompt = prompt
            };
            for (int i = 0; i < State.PreservationZone.Count; i++)
            {
                var c = State.PreservationZone[i];
                CardType? known = Knowledge.TryGetLocatedKnownType(viewerId, c.InstanceId, out var kt) ? kt : (CardType?)null;
                ctx.Options.Add(new ZoneCardOption
                {
                    CardInstanceId = c.InstanceId,
                    OwnerPlayerId = -1,
                    SlotIndex = i,
                    IsFaceUp = false,
                    KnownTypeForViewer = known
                });
            }
            return ctx;
        }

        private List<int> GetOtherPlayerIds(int excludeId)
        {
            int seatCount = State.SeatCount;
            var list = new List<int>(seatCount - 1);
            for (int i = 0; i < seatCount; i++)
            {
                if (i != excludeId) list.Add(i);
            }
            return list;
        }

        private List<int> GetUnlockedOtherPlayerIds(int excludeId)
        {
            int seatCount = State.SeatCount;
            var list = new List<int>(seatCount - 1);
            for (int i = 0; i < seatCount; i++)
            {
                if (i != excludeId && State.Players[i].Hand.Count > 1) list.Add(i);
            }
            return list;
        }

        private List<int> GetHandIds(int playerId)
        {
            var hand = State.Players[playerId].Hand;
            var ids = new List<int>(hand.Count);
            for (int i = 0; i < hand.Count; i++) ids.Add(hand[i].InstanceId);
            return ids;
        }

        private static CardInstance FindFirstPlayableCard(List<CardInstance> hand)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Type != CardType.Prisoner) return hand[i];
            }
            return null;
        }

        private static CardInstance FindInList(List<CardInstance> list, int instanceId)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].InstanceId == instanceId) return list[i];
            return null;
        }

        private static int FindIndexInList(List<CardInstance> list, int instanceId)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].InstanceId == instanceId) return i;
            return -1;
        }

        private static ZoneCardOption FindOption(List<ZoneCardOption> options, int cardInstanceId)
        {
            for (int i = 0; i < options.Count; i++)
                if (options[i].CardInstanceId == cardInstanceId) return options[i];
            return null;
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
