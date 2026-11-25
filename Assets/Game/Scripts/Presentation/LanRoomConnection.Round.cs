using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Lan;
using ColdHer.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdHer.Presentation
{
    public sealed partial class LanRoomConnection
    {
        private readonly Stopwatch _roundClock = Stopwatch.StartNew();
        private readonly HashSet<int> _readySeats = new HashSet<int>();
        private readonly List<LanPrivateInfo> _privateJournal = new List<LanPrivateInfo>();
        private LanMatchHost _hostMatch;
        private Guid _roundId;
        private bool _expectTable, _hostStarted;
        private bool _tableBound, _tableReadySent;
        private string _nextScene;
        private long _waitForTableUntil, _resumeAt;
        private Action _resumeGame;
        private float _localDeadline;
        private int[] _lobbyToRoundSeat;
        private int[] _roundToLobbySeat;
        public int RoundSeat { get; private set; } = -1;
        public int ActiveSeatCount { get; private set; } = GameState.DefaultPlayerCount;
        public LanSeatView CurrentView { get; private set; }
        public LanDecision CurrentDecision { get; private set; }
        public MatchReplayRecord CurrentRoundReplay { get; private set; }
        public IReadOnlyList<LanPrivateInfo> PrivateJournal => _privateJournal;
        public bool InLanTable => _expectTable && _roundId != Guid.Empty;
        public bool ShowLobbyOnMain { get; private set; }
        public int SecondsRemaining => CurrentDecision == null ? 0
            : Mathf.Max(0, Mathf.CeilToInt(_localDeadline - Time.realtimeSinceStartup));
        public event Action TableChanged;
        public event Action ReplayAvailable;

        [Serializable]
        private sealed class ChoiceReply
        {
            public string RoundId;
            public long DecisionId;
            public int OptionId;
        }

        partial void StartHostRound(ref bool accepted)
        {
            int seatCount = _room != null ? _room.SeatCount : GameState.DefaultPlayerCount;
            var draw = MatchAvatarPresenter.DrawAvailable(Guid.NewGuid().GetHashCode(), seatCount);
            if (draw == null || !_room.TryStartRound(LanRoomSession.HostConnectionId, out var round)) return;
            ResetRoundState();
            ActiveSeatCount = seatCount;
            var lobbySeats = _room.GetRoundSeats();

            // 每局随机打乱 N 名玩家（房主/客机/AI）在牌桌上的顺时针逻辑座次
            _lobbyToRoundSeat = CreateRandomSeatPermutation(Guid.NewGuid().GetHashCode(), seatCount);
            _roundToLobbySeat = new int[seatCount];
            for (int lobby = 0; lobby < seatCount; lobby++)
                _roundToLobbySeat[_lobbyToRoundSeat[lobby]] = lobby;
            RoundSeat = _lobbyToRoundSeat[0];

            var identities = new MatchSeatIdentity[seatCount];
            for (int rSeat = 0; rSeat < seatCount; rSeat++)
            {
                var seat = lobbySeats[_roundToLobbySeat[rSeat]];
                var avatar = MatchAvatarCatalog.Find(draw[rSeat]);
                string characterName = avatar != null ? avatar.DisplayName : seat.Nickname;
                identities[rSeat] = new MatchSeatIdentity(
                    !seat.IsAi,
                    characterName,
                    draw[rSeat]);
            }

            _roundId = round;
            _expectTable = true;
            _hostMatch = new LanMatchHost(round, identities, () => _roundClock.ElapsedMilliseconds, PrepareAnimation,
                bonusStudentWins: ResourceLoader.LoadGameConfig().AiBonusStudentWins, hostSeat: RoundSeat);
            _hostMatch.ViewSent += (seat, view) => DeliverRound(seat, "view", view, () => SetView(view));
            _hostMatch.DecisionSent += (seat, decision) => DeliverRound(seat, "decision", decision, () => SetDecision(decision));
            _hostMatch.PrivateInfoSent += (seat, info) => DeliverRound(seat, "private", info, () => AddPrivate(info));
            _hostMatch.Completed += result =>
            {
                var lobbyMapped = MapEndgameWinnersToLobbySeats(result, _roundToLobbySeat);
                if (_room?.TryCompleteRound(round, lobbyMapped) != true) return;
                CurrentDecision = null;
                Status = _room.Phase == LanRoomPhase.Finished ? "积分赛已达标，冠军已结算。" : "本局已结算，可以回到房间。";
                PublishLobby();
                TableChanged?.Invoke();
            };
            _hostMatch.ReplayReady += replay =>
            {
                replay.RoomName = Lobby != null ? Lobby.Name : string.Empty;
                replay.LocalViewerSeat = RoundSeat;
                CurrentRoundReplay = replay;
                ReplayStorage.Save(replay);
                string payload = MatchReplayCodec.EncodeBase64(replay);
                if (_room != null)
                {
                    for (int lobbySeat = 1; lobbySeat < seatCount; lobbySeat++)
                    {
                        if (_room.TryGetRoundConnection(_roundId, lobbySeat, out long peer))
                            Send(peer, new LanAppMessage { Kind = "replay", Payload = payload });
                    }
                }
                ReplayAvailable?.Invoke();
            };
            _waitForTableUntil = _roundClock.ElapsedMilliseconds + 8000;
            PublishLobby();
            string startPayload = $"{round:D}|{string.Join(",", _lobbyToRoundSeat)}";
            foreach (long peer in _admittedPeers)
                Send(peer, new LanAppMessage { Kind = "round-start", Payload = startPayload });
            accepted = true;
            EnterTable(seatCount);
        }

        private static int[] CreateRandomSeatPermutation(int seed, int seatCount)
        {
            var perm = new int[seatCount];
            for (int i = 0; i < seatCount; i++) perm[i] = i;
            var rng = new System.Random(seed);
            for (int i = perm.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = perm[i];
                perm[i] = perm[j];
                perm[j] = tmp;
            }
            return perm;
        }

        private static EndgameResult MapEndgameWinnersToLobbySeats(EndgameResult result, int[] roundToLobby)
        {
            if (result == null || roundToLobby == null) return result;
            var mappedWinners = new List<int>(result.WinnerPlayerIds != null ? result.WinnerPlayerIds.Count : 0);
            if (result.WinnerPlayerIds != null)
            {
                for (int i = 0; i < result.WinnerPlayerIds.Count; i++)
                {
                    int rs = result.WinnerPlayerIds[i];
                    mappedWinners.Add(rs >= 0 && rs < roundToLobby.Length ? roundToLobby[rs] : rs);
                }
            }
            return new EndgameResult
            {
                PreservationSum = result.PreservationSum,
                PreservationThreshold = result.PreservationThreshold,
                IsPreservationSuccess = result.IsPreservationSuccess,
                DoubtSums = result.DoubtSums,
                ImprisonedPlayerId = result.ImprisonedPlayerId,
                ImprisonedPlayerIds = result.ImprisonedPlayerIds,
                FinalIdentities = result.FinalIdentities,
                WinningPriority = result.WinningPriority,
                Outcome = result.Outcome,
                WinnerPlayerIds = mappedWinners,
                Headline = result.Headline,
                DetailReason = result.DetailReason
            };
        }

        private void DeliverRound<T>(int roundSeat, string kind, T value, Action local)
        {
            int lobbySeat = _roundToLobbySeat != null && roundSeat >= 0 && roundSeat < _roundToLobbySeat.Length
                ? _roundToLobbySeat[roundSeat]
                : roundSeat;
            if (lobbySeat == 0) local();
            else if (_room != null && _room.TryGetRoundConnection(_roundId, lobbySeat, out long peer))
                Send(peer, new LanAppMessage { Kind = kind, Payload = JsonUtility.ToJson(value) });
        }

        private void PrepareAnimation(LanPublicEvent evt, Action next)
        {
            if (evt.Kind == LanPublicEventKind.CardPlayed || evt.Kind == LanPublicEventKind.CardsSwapped
                || evt.Kind == LanPublicEventKind.NewsPassed || evt.Kind == LanPublicEventKind.CardTransferred)
            {
                _resumeAt = _roundClock.ElapsedMilliseconds + 460;
                _resumeGame = next;
            }
            else next();
        }

        partial void UpdateRound()
        {
            UpdateSceneTransition();
            if (_hostMatch != null)
            {
                long now = _roundClock.ElapsedMilliseconds;
                if (!_hostStarted && (_readySeats.Count >= _room.HumanCount || now >= _waitForTableUntil))
                {
                    _hostStarted = true;
                    _hostMatch.Start(Guid.NewGuid().GetHashCode() & int.MaxValue);
                }
                if (_resumeGame != null && now >= _resumeAt)
                {
                    var next = _resumeGame; _resumeGame = null; next();
                }
                _hostMatch.Tick();
            }
            if (CurrentDecision != null && SecondsRemaining == 0)
            { CurrentDecision = null; TableChanged?.Invoke(); }
        }

        public void NotifyTableReady()
        {
            _tableBound = InLanTable;
        }

        private void UpdateSceneTransition()
        {
            if (SceneTransitionOverlay.Instance?.IsLoading == true) return;
            if (!string.IsNullOrWhiteSpace(_nextScene))
            {
                string scene = _nextScene;
                _nextScene = null;
                if (scene != "MainMenuScene" || SceneManager.GetActiveScene().name != scene)
                {
                    SceneTransitionOverlay.EnsureInstance().LoadSceneAsync(scene);
                    return;
                }
            }
            if (!_tableBound || _tableReadySent || !InLanTable) return;
            _tableReadySent = IsHost ? _readySeats.Add(RoundSeat >= 0 ? RoundSeat : 0)
                : Send(_upstream, new LanAppMessage { Kind = "table-ready", Payload = _roundId.ToString("D") });
        }

        public bool SubmitChoice(int optionId)
        {
            var prompt = CurrentDecision;
            if (prompt == null || SecondsRemaining <= 0 || !prompt.Options.Any(option => option.OptionId == optionId)) return false;
            var reply = new ChoiceReply { RoundId = prompt.RoundId, DecisionId = prompt.DecisionId, OptionId = optionId };
            CurrentDecision = null;
            if (_hostMatch != null)
            {
                int hostRoundSeat = RoundSeat >= 0 ? RoundSeat : 0;
                if (!_hostMatch.Submit(hostRoundSeat, _roundId, reply.DecisionId, optionId))
                { if (CurrentDecision == null) CurrentDecision = prompt; return false; }
            }
            else if (!Send(_upstream, new LanAppMessage { Kind = "choice", Payload = JsonUtility.ToJson(reply) }))
            { CurrentDecision = prompt; return false; }
            TableChanged?.Invoke();
            return true;
        }

        partial void ReceiveHostRound(long peer, LanAppMessage message)
        {
            if (_hostMatch == null || _room == null || !_room.TryGetRoundSeat(peer, _roundId, out int lobbySeat)) return;
            int roundSeat = _lobbyToRoundSeat != null && lobbySeat >= 0 && lobbySeat < _lobbyToRoundSeat.Length
                ? _lobbyToRoundSeat[lobbySeat]
                : lobbySeat;
            if (message.Kind == "table-ready" && Guid.TryParse(message.Payload, out var readyRound) && readyRound == _roundId)
                _readySeats.Add(roundSeat);
            else if (message.Kind == "choice")
            {
                var reply = ParsePayload<ChoiceReply>(message.Payload);
                if (reply != null && Guid.TryParse(reply.RoundId, out var id))
                    _hostMatch.Submit(roundSeat, id, reply.DecisionId, reply.OptionId);
            }
        }

        partial void ReceiveClientRound(LanAppMessage message)
        {
            if (LocalSeat <= 0) return;
            int fallbackSeats = Lobby != null && MatchRulePreset.IsSupported(Lobby.SeatCount)
                ? Lobby.SeatCount
                : GameState.DefaultPlayerCount;
            if (message.Kind == "round-start"
                && TryParseRoundStart(message.Payload, LocalSeat, fallbackSeats, out var round, out int assignedRoundSeat, out int parsedSeatCount)
                && round != _roundId)
            {
                ResetRoundState();
                _roundId = round;
                RoundSeat = assignedRoundSeat;
                ActiveSeatCount = parsedSeatCount;
                _expectTable = true;
                EnterTable(parsedSeatCount);
            }
            else if (_roundId != Guid.Empty && message.Kind == "view")
            {
                var view = ParsePayload<LanSeatView>(message.Payload);
                int mySeat = RoundSeat >= 0 ? RoundSeat : LocalSeat;
                if (view != null && SameRound(view.RoundId) && view.ViewerSeat == mySeat) SetView(view);
            }
            else if (_roundId != Guid.Empty && message.Kind == "decision")
            {
                var prompt = ParsePayload<LanDecision>(message.Payload);
                int mySeat = RoundSeat >= 0 ? RoundSeat : LocalSeat;
                if (prompt != null && SameRound(prompt.RoundId) && prompt.SeatId == mySeat) SetDecision(prompt);
            }
            else if (_roundId != Guid.Empty && message.Kind == "private")
            {
                var info = ParsePayload<LanPrivateInfo>(message.Payload);
                int mySeat = RoundSeat >= 0 ? RoundSeat : LocalSeat;
                if (info != null && SameRound(info.RoundId) && info.ViewerSeat == mySeat) AddPrivate(info);
            }
            else if (_roundId != Guid.Empty && message.Kind == "replay")
            {
                var replay = MatchReplayCodec.DecodeBase64(message.Payload);
                if (replay != null && replay.Frames != null && replay.Frames.Count >= 2)
                {
                    replay.LocalViewerSeat = RoundSeat >= 0 ? RoundSeat : LocalSeat;
                    CurrentRoundReplay = replay;
                    ReplayStorage.Save(replay);
                    ReplayAvailable?.Invoke();
                }
            }
        }

        private static bool TryParseRoundStart(string payload, int lobbySeat, int fallbackSeatCount,
            out Guid round, out int roundSeat, out int seatCount)
        {
            round = Guid.Empty;
            roundSeat = lobbySeat;
            seatCount = MatchRulePreset.IsSupported(fallbackSeatCount) ? fallbackSeatCount : GameState.DefaultPlayerCount;
            if (string.IsNullOrEmpty(payload)) return false;
            var parts = payload.Split('|');
            if (!Guid.TryParse(parts[0], out round)) return false;
            if (parts.Length >= 2)
            {
                var nums = parts[1].Split(',');
                if (MatchRulePreset.IsSupported(nums.Length))
                {
                    seatCount = nums.Length;
                    if (lobbySeat >= 0 && lobbySeat < nums.Length
                        && int.TryParse(nums[lobbySeat], out int parsed) && parsed >= 0 && parsed < seatCount)
                    {
                        roundSeat = parsed;
                    }
                }
            }
            return true;
        }

        private bool SameRound(string id) => Guid.TryParse(id, out var round) && round == _roundId;
        private static T ParsePayload<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        partial void RoundPeerDisconnected(int lobbySeat)
        {
            int roundSeat = _lobbyToRoundSeat != null && lobbySeat >= 0 && lobbySeat < _lobbyToRoundSeat.Length
                ? _lobbyToRoundSeat[lobbySeat]
                : lobbySeat;
            _readySeats.Remove(roundSeat);
            _hostMatch?.Drop(roundSeat);
        }

        public void ReturnToLobby()
        {
            if (CurrentView?.HasEndgame != true && HasRoom) { LeaveRoom(); return; }
            _expectTable = false;
            ShowLobbyOnMain = true;
            _nextScene = "MainMenuScene";
        }

        private void EnterTable(int seatCount)
        {
            ShowLobbyOnMain = false;
            _nextScene = MatchRulePreset.GetSceneName(seatCount);
        }

        partial void ResetRound()
        {
            bool wasAtTable = _expectTable || _nextScene == "MainMenuScene";
            ResetRoundState();
            if (wasAtTable && _instance == this)
            {
                ShowLobbyOnMain = true;
                _nextScene = "MainMenuScene";
            }
        }

        private void ResetRoundState()
        {
            _hostMatch?.Cancel(); _hostMatch = null;
            _roundId = Guid.Empty;
            _expectTable = _hostStarted = false;
            _tableBound = _tableReadySent = false;
            _nextScene = null;
            _readySeats.Clear(); _privateJournal.Clear();
            _lobbyToRoundSeat = null; _roundToLobbySeat = null; RoundSeat = -1;
            ActiveSeatCount = GameState.DefaultPlayerCount;
            CurrentView = null; CurrentDecision = null; CurrentRoundReplay = null;
            _resumeGame = null;
        }

        private void SetView(LanSeatView view)
        {
            CurrentView = view;
            if (view.HasEndgame) CurrentDecision = null;
            TableChanged?.Invoke();
        }

        private void SetDecision(LanDecision decision)
        {
            CurrentDecision = decision;
            _localDeadline = Time.realtimeSinceStartup + decision.RemainingMillis / 1000f;
            TableChanged?.Invoke();
        }

        private void AddPrivate(LanPrivateInfo info)
        {
            _privateJournal.Add(info);
            TableChanged?.Invoke();
        }
    }
}
