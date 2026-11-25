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
            var draw = MatchAvatarPresenter.DrawAvailable(Guid.NewGuid().GetHashCode());
            if (draw == null || !_room.TryStartRound(LanRoomSession.HostConnectionId, out var round)) return;
            ResetRoundState();
            var seats = _room.GetRoundSeats();
            var identities = seats.Select((seat, i) => new MatchSeatIdentity(!seat.IsAi,
                seat.IsAi ? MatchAvatarCatalog.Find(draw[i]).DisplayName : seat.Nickname, draw[i])).ToArray();
            _roundId = round;
            _expectTable = true;
            _hostMatch = new LanMatchHost(round, identities, () => _roundClock.ElapsedMilliseconds, PrepareAnimation,
                bonusStudentWins: ResourceLoader.LoadGameConfig().AiBonusStudentWins);
            _hostMatch.ViewSent += (seat, view) => DeliverRound(seat, "view", view, () => SetView(view));
            _hostMatch.DecisionSent += (seat, decision) => DeliverRound(seat, "decision", decision, () => SetDecision(decision));
            _hostMatch.PrivateInfoSent += (seat, info) => DeliverRound(seat, "private", info, () => AddPrivate(info));
            _hostMatch.Completed += result =>
            {
                if (_room?.TryCompleteRound(round, result) != true) return;
                CurrentDecision = null;
                Status = _room.Phase == LanRoomPhase.Finished ? "积分赛已达标，冠军已结算。" : "本局已结算，可以回到房间。";
                PublishLobby();
                TableChanged?.Invoke();
            };
            _hostMatch.ReplayReady += replay =>
            {
                replay.RoomName = Lobby != null ? Lobby.Name : string.Empty;
                replay.LocalViewerSeat = 0;
                CurrentRoundReplay = replay;
                ReplayStorage.Save(replay);
                string payload = MatchReplayCodec.EncodeBase64(replay);
                if (_room != null)
                {
                    for (int seat = 1; seat < GameState.PlayerCount; seat++)
                    {
                        if (_room.TryGetRoundConnection(_roundId, seat, out long peer))
                            Send(peer, new LanAppMessage { Kind = "replay", Payload = payload });
                    }
                }
                ReplayAvailable?.Invoke();
            };
            _waitForTableUntil = _roundClock.ElapsedMilliseconds + 8000;
            PublishLobby();
            foreach (long peer in _admittedPeers)
                Send(peer, new LanAppMessage { Kind = "round-start", Payload = round.ToString("D") });
            accepted = true;
            EnterTable();
        }

        private void DeliverRound<T>(int seat, string kind, T value, Action local)
        {
            if (seat == 0) local();
            else if (_room != null && _room.TryGetRoundConnection(_roundId, seat, out long peer))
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
            if (_nextScene != null)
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
            _tableReadySent = IsHost ? _readySeats.Add(0)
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
                if (!_hostMatch.Submit(0, _roundId, reply.DecisionId, optionId))
                { if (CurrentDecision == null) CurrentDecision = prompt; return false; }
            }
            else if (!Send(_upstream, new LanAppMessage { Kind = "choice", Payload = JsonUtility.ToJson(reply) }))
            { CurrentDecision = prompt; return false; }
            TableChanged?.Invoke();
            return true;
        }

        partial void ReceiveHostRound(long peer, LanAppMessage message)
        {
            if (_hostMatch == null || _room == null || !_room.TryGetRoundSeat(peer, _roundId, out int seat)) return;
            if (message.Kind == "table-ready" && Guid.TryParse(message.Payload, out var readyRound) && readyRound == _roundId)
                _readySeats.Add(seat);
            else if (message.Kind == "choice")
            {
                var reply = ParsePayload<ChoiceReply>(message.Payload);
                if (reply != null && Guid.TryParse(reply.RoundId, out var id))
                    _hostMatch.Submit(seat, id, reply.DecisionId, reply.OptionId);
            }
        }

        partial void ReceiveClientRound(LanAppMessage message)
        {
            if (LocalSeat <= 0) return;
            if (message.Kind == "round-start" && Guid.TryParse(message.Payload, out var round) && round != _roundId)
            {
                ResetRoundState();
                _roundId = round;
                _expectTable = true;
                EnterTable();
            }
            else if (_roundId != Guid.Empty && message.Kind == "view")
            {
                var view = ParsePayload<LanSeatView>(message.Payload);
                if (view != null && SameRound(view.RoundId) && view.ViewerSeat == LocalSeat) SetView(view);
            }
            else if (_roundId != Guid.Empty && message.Kind == "decision")
            {
                var prompt = ParsePayload<LanDecision>(message.Payload);
                if (prompt != null && SameRound(prompt.RoundId) && prompt.SeatId == LocalSeat) SetDecision(prompt);
            }
            else if (_roundId != Guid.Empty && message.Kind == "private")
            {
                var info = ParsePayload<LanPrivateInfo>(message.Payload);
                if (info != null && SameRound(info.RoundId) && info.ViewerSeat == LocalSeat) AddPrivate(info);
            }
            else if (_roundId != Guid.Empty && message.Kind == "replay")
            {
                var replay = MatchReplayCodec.DecodeBase64(message.Payload);
                if (replay != null && replay.Frames != null && replay.Frames.Count >= 2)
                {
                    replay.LocalViewerSeat = LocalSeat;
                    CurrentRoundReplay = replay;
                    ReplayStorage.Save(replay);
                    ReplayAvailable?.Invoke();
                }
            }
        }

        private bool SameRound(string id) => Guid.TryParse(id, out var round) && round == _roundId;
        private static T ParsePayload<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        partial void RoundPeerDisconnected(int seat)
        {
            _readySeats.Remove(seat);
            _hostMatch?.Drop(seat);
        }

        public void ReturnToLobby()
        {
            if (CurrentView?.HasEndgame != true && HasRoom) { LeaveRoom(); return; }
            _expectTable = false;
            ShowLobbyOnMain = true;
            _nextScene = "MainMenuScene";
        }

        private void EnterTable()
        {
            ShowLobbyOnMain = false;
            _nextScene = "TabletopScene";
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
