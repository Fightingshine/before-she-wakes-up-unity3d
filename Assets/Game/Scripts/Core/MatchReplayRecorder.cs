using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class MatchReplayRecorder
    {
        private readonly List<MatchReplayFrame> _frames = new List<MatchReplayFrame>();
        private int _lastPrisonerSeat = -2;
        private CardZone _lastPrisonerZone = CardZone.Hand;

        public IReadOnlyList<MatchReplayFrame> Frames => _frames;

        public void Reset()
        {
            _frames.Clear();
            _lastPrisonerSeat = -2;
            _lastPrisonerZone = CardZone.Hand;
        }

        public List<MatchReplayFrame> ExportFrames()
        {
            var list = new List<MatchReplayFrame>(_frames.Count);
            for (int i = 0; i < _frames.Count; i++) list.Add(_frames[i].Clone());
            return list;
        }

        public void ImportFrames(List<MatchReplayFrame> frames)
        {
            Reset();
            if (frames == null || frames.Count == 0) return;
            for (int i = 0; i < frames.Count; i++)
            {
                var copy = frames[i].Clone();
                copy.FrameIndex = i;
                _frames.Add(copy);
            }
            var tail = _frames[_frames.Count - 1];
            _lastPrisonerSeat = tail.PrisonerHolderSeat;
            _lastPrisonerZone = tail.PrisonerZone;
        }

        public static bool ShouldRecord(GameEventType eventType)
        {
            switch (eventType)
            {
                case GameEventType.MatchStarted:
                case GameEventType.CardPlayed:
                case GameEventType.CardsSwapped:
                case GameEventType.YoungLadyDrawn:
                case GameEventType.YoungLadyReturned:
                case GameEventType.NewsPassed:
                case GameEventType.CardTransferred:
                case GameEventType.PrivatePeek:
                case GameEventType.TopStudentResolved:
                case GameEventType.InfectionTriggered:
                case GameEventType.SkillFizzled:
                case GameEventType.MatchEnded:
                    return true;
                default:
                    return false;
            }
        }

        public void Record(GameEvent evt, GameState state, PlayerKnowledgeTracker knowledge)
        {
            if (evt == null || state == null || !ShouldRecord(evt.EventType)) return;

            var cardSnapshots = CaptureCards(state, out int prisonerSeat, out CardZone prisonerZone);
            int highlights = (int)ReplayHighlightFlags.None;

            if (_frames.Count > 0 && (prisonerSeat != _lastPrisonerSeat || prisonerZone != _lastPrisonerZone))
            {
                highlights |= (int)ReplayHighlightFlags.PrisonerMoved;
            }
            _lastPrisonerSeat = prisonerSeat;
            _lastPrisonerZone = prisonerZone;

            if (evt.EventType == GameEventType.TopStudentResolved)
            {
                highlights |= (int)ReplayHighlightFlags.TopStudentCheck;
                if (HasAlienResponder(evt.IntPayload, state))
                {
                    highlights |= (int)ReplayHighlightFlags.AlienBluff;
                }
            }
            else if (evt.EventType == GameEventType.InfectionTriggered)
            {
                highlights |= (int)ReplayHighlightFlags.InfectionTrigger;
            }
            else if (evt.EventType == GameEventType.MatchEnded)
            {
                highlights |= (int)ReplayHighlightFlags.EndgameReveal;
            }

            string publicSummary = BuildPublicSummary(evt, state);
            string omniscientSummary = BuildOmniscientSummary(evt, state, cardSnapshots, publicSummary);
            var seatKnowledge = CaptureSeatKnowledge(evt, state, knowledge, cardSnapshots);

            var frame = new MatchReplayFrame
            {
                FrameIndex = _frames.Count,
                TurnNumber = state.TurnCount,
                ActiveSeat = state.CurrentTurnPlayerId,
                EventType = evt.EventType,
                ActorSeat = evt.ActorPlayerId,
                TargetSeat = evt.TargetPlayerId,
                ActionType = evt.ActionType,
                FocusCardId = evt.CardInstanceId,
                SecondaryCardId = evt.SecondaryCardInstanceId,
                OmniscientSummary = omniscientSummary,
                PublicSummary = publicSummary,
                HighlightFlags = highlights,
                PrisonerHolderSeat = prisonerSeat,
                PrisonerZone = prisonerZone,
                Cards = cardSnapshots,
                SeatKnowledge = seatKnowledge
            };
            _frames.Add(frame);
        }

        public MatchReplayRecord BuildRecord(GameState state, EndgameResult endgame, bool isLanMatch, string roomName, int localViewerSeat)
        {
            int seatCount = state.SeatCount;
            var seats = new ReplaySeatInfo[seatCount];
            for (int p = 0; p < seatCount; p++)
            {
                var src = state.Players[p];
                seats[p] = new ReplaySeatInfo
                {
                    PlayerId = src.PlayerId,
                    DisplayName = src.SeatName,
                    AvatarId = src.AvatarId ?? string.Empty,
                    IsHuman = src.IsHuman
                };
            }

            return new MatchReplayRecord
            {
                FormatVersion = 1,
                PlayerCount = seatCount,
                ReplayId = Guid.NewGuid().ToString("N"),
                RecordedAtUtc = DateTime.UtcNow.ToString("O"),
                IsLanMatch = isLanMatch,
                RoomName = roomName ?? string.Empty,
                LocalViewerSeat = localViewerSeat,
                PreservationThreshold = state.PreservationThreshold,
                TotalTurns = state.TurnCount,
                Seats = seats,
                Endgame = CloneEndgame(endgame, seatCount),
                Frames = ExportFrames()
            };
        }

        private static ReplayCardSnapshot[] CaptureCards(GameState state, out int prisonerSeat, out CardZone prisonerZone)
        {
            prisonerSeat = -1;
            prisonerZone = CardZone.Hand;
            int seatCount = state.SeatCount;
            var list = new List<ReplayCardSnapshot>(CardSpec.OfficialFullBoxDeckSize);

            for (int p = 0; p < seatCount; p++)
            {
                var seat = state.Players[p];
                AddList(list, seat.Hand, CardZone.Hand, p, ref prisonerSeat, ref prisonerZone);
                AddList(list, seat.FaceUpCards, CardZone.FaceUp, p, ref prisonerSeat, ref prisonerZone);
                AddList(list, seat.DoubtCards, CardZone.Doubt, p, ref prisonerSeat, ref prisonerZone);
            }
            AddList(list, state.PreservationZone, CardZone.Preservation, -1, ref prisonerSeat, ref prisonerZone);
            return list.ToArray();
        }

        private static void AddList(
            List<ReplayCardSnapshot> dst,
            List<CardInstance> cards,
            CardZone zone,
            int ownerSeat,
            ref int prisonerSeat,
            ref CardZone prisonerZone)
        {
            if (cards == null) return;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                if (c == null) continue;
                dst.Add(new ReplayCardSnapshot
                {
                    InstanceId = c.InstanceId,
                    Type = c.Type,
                    Zone = zone,
                    OwnerSeat = ownerSeat,
                    SlotIndex = i,
                    IsFaceUp = c.IsFaceUp
                });
                if (c.Type == CardType.Prisoner)
                {
                    prisonerSeat = zone == CardZone.Hand ? ownerSeat : -1;
                    prisonerZone = zone;
                }
            }
        }

        private static ReplaySeatKnowledge[] CaptureSeatKnowledge(
            GameEvent evt,
            GameState state,
            PlayerKnowledgeTracker knowledge,
            ReplayCardSnapshot[] cards)
        {
            int seatCount = state.SeatCount;
            var result = new ReplaySeatKnowledge[seatCount];
            for (int viewer = 0; viewer < seatCount; viewer++)
            {
                var knownIds = new List<int>(12);
                for (int i = 0; i < cards.Length; i++)
                {
                    var card = cards[i];
                    bool ownsHand = card.Zone == CardZone.Hand && card.OwnerSeat == viewer;
                    bool locatedKnown = knowledge != null && knowledge.TryGetLocatedKnownType(viewer, card.InstanceId, out _);
                    if (ownsHand || card.IsFaceUp || locatedKnown)
                    {
                        knownIds.Add(card.InstanceId);
                    }
                }

                int[] responders = knowledge != null
                    ? knowledge.GetActiveTopStudentResponders(viewer).ToArray()
                    : Array.Empty<int>();

                result[viewer] = new ReplaySeatKnowledge
                {
                    ViewerSeat = viewer,
                    KnownCardIds = knownIds.ToArray(),
                    TopStudentResponders = responders,
                    CanSeeCurrentStepSecret = CanViewerSeeEventSecret(evt, viewer)
                };
            }
            return result;
        }

        private static bool CanViewerSeeEventSecret(GameEvent evt, int viewer)
        {
            switch (evt.EventType)
            {
                case GameEventType.MatchStarted:
                case GameEventType.MatchEnded:
                case GameEventType.SkillFizzled:
                    return true;
                case GameEventType.CardPlayed:
                    return evt.ActionType == PlayActionType.FaceUpSkill || evt.ActorPlayerId == viewer;
                case GameEventType.CardsSwapped:
                    return evt.ActorPlayerId == viewer || evt.TargetPlayerId == viewer;
                case GameEventType.YoungLadyDrawn:
                case GameEventType.YoungLadyReturned:
                case GameEventType.PrivatePeek:
                case GameEventType.TopStudentResolved:
                case GameEventType.InfectionTriggered:
                    return evt.ActorPlayerId == viewer;
                case GameEventType.CardTransferred:
                    return evt.ToZone == CardZone.Hand || evt.ActorPlayerId == viewer;
                case GameEventType.NewsPassed:
                    return false;
                default:
                    return true;
            }
        }

        private static bool HasAlienResponder(List<int> responders, GameState state)
        {
            if (responders == null || state == null) return false;
            for (int i = 0; i < responders.Count; i++)
            {
                int seat = responders[i];
                if (seat >= 0 && seat < state.SeatCount &&
                    state.Players[seat].HasHandCardType(CardType.Alien) &&
                    !state.Players[seat].HasHandCardType(CardType.Prisoner))
                {
                    return true;
                }
            }
            return false;
        }

        private static string BuildPublicSummary(GameEvent evt, GameState state)
        {
            if (!string.IsNullOrWhiteSpace(evt.Message)) return evt.Message;
            return evt.EventType.ToString();
        }

        private static string BuildOmniscientSummary(
            GameEvent evt,
            GameState state,
            ReplayCardSnapshot[] cards,
            string fallback)
        {
            string actor = SeatLabel(state, evt.ActorPlayerId);
            string target = SeatLabel(state, evt.TargetPlayerId);

            switch (evt.EventType)
            {
                case GameEventType.MatchStarted:
                {
                    var prisoner = FindCardByType(cards, CardType.Prisoner);
                    var alien = FindCardByType(cards, CardType.Alien);
                    string pInfo = prisoner != null ? $"【犯人】初始在 {SeatLabel(state, prisoner.OwnerSeat)} 手中" : "";
                    string aInfo = alien != null ? $"，【外星人】在 {SeatLabel(state, alien.OwnerSeat)} 手中" : "";
                    return $"{fallback}（{pInfo}{aInfo}）";
                }
                case GameEventType.CardPlayed:
                {
                    var spec = CardSpec.Get(evt.CardType);
                    if (evt.ActionType == PlayActionType.Preservation)
                        return $"{actor} 向中央调和区扣置了【{spec.DisplayName} ({spec.Value}点)】。";
                    if (evt.ActionType == PlayActionType.Doubt)
                        return $"{actor} 向 {target} 扣置了【{spec.DisplayName} ({spec.Value}点)】怀疑牌。";
                    return $"{actor} 正面打出了【{spec.DisplayName}】发动技能。";
                }
                case GameEventType.CardsSwapped:
                {
                    var c1 = FindCardById(cards, evt.CardInstanceId);
                    var c2 = FindCardById(cards, evt.SecondaryCardInstanceId);
                    string s1 = c1 != null ? CardSpec.Get(c1.Type).DisplayName : "暗牌";
                    string s2 = c2 != null ? CardSpec.Get(c2.Type).DisplayName : "暗牌";
                    if (evt.ToZone == CardZone.Preservation || evt.FromZone == CardZone.Preservation || evt.TargetPlayerId < 0)
                        return $"{actor} 通过【归宅部】将【{s1}】换入调和区，换出【{s2}】。";
                    return $"{actor} 与 {target} 互换手牌：{actor} 送出【{s1}】，换得【{s2}】。";
                }
                case GameEventType.YoungLadyDrawn:
                {
                    var c = FindCardById(cards, evt.CardInstanceId);
                    string name = c != null ? CardSpec.Get(c.Type).DisplayName : "1 张牌";
                    return $"{actor} 从 {target} 手中随机抽走了【{name}】。";
                }
                case GameEventType.YoungLadyReturned:
                {
                    var c = FindCardById(cards, evt.CardInstanceId);
                    string name = c != null ? CardSpec.Get(c.Type).DisplayName : "1 张牌";
                    return $"{actor} 将【{name}】背面返还给了 {target}。";
                }
                case GameEventType.NewsPassed:
                {
                    if (evt.IntPayload != null && evt.IntPayload.Count > 0)
                    {
                        var parts = new List<string>(evt.IntPayload.Count);
                        for (int i = 0; i < evt.IntPayload.Count; i++)
                        {
                            var c = FindCardById(cards, evt.IntPayload[i]);
                            if (c != null)
                                parts.Add($"【{CardSpec.Get(c.Type).DisplayName}】→{SeatLabel(state, c.OwnerSeat)}");
                        }
                        if (parts.Count > 0)
                            return $"【新闻部】顺时针传牌：{string.Join("，", parts)}。";
                    }
                    return fallback;
                }
                case GameEventType.CardTransferred:
                {
                    var c = FindCardById(cards, evt.CardInstanceId);
                    string name = c != null ? $"{CardSpec.Get(c.Type).DisplayName} ({CardSpec.Get(c.Type).Value}点)" : "1 张牌";
                    if (evt.ToZone == CardZone.Doubt)
                        return $"{actor} 通过【共犯】将怀疑牌【{name}】转移至 {target} 面前。";
                    return $"{actor} 通过【保健委员】拾取了 {target} 正面区的【{name}】。";
                }
                case GameEventType.PrivatePeek:
                {
                    if (evt.CardType == CardType.Book)
                    {
                        int sum = 0;
                        var names = new List<string>(state.PreservationZone.Count);
                        for (int i = 0; i < state.PreservationZone.Count; i++)
                        {
                            sum += state.PreservationZone[i].Value;
                            names.Add($"{state.PreservationZone[i].DisplayName}({state.PreservationZone[i].Value})");
                        }
                        return $"{actor} 用【图书委员】查验调和区：[{string.Join("、", names)}]，共 {sum} 点。";
                    }
                    if (evt.CardType == CardType.Discipline && evt.TargetPlayerId >= 0)
                    {
                        var hand = state.Players[evt.TargetPlayerId].Hand;
                        var names = new List<string>(hand.Count);
                        for (int i = 0; i < hand.Count; i++) names.Add(hand[i].DisplayName);
                        return $"{actor} 用【风纪委员】查验 {target} 手牌：[{string.Join("、", names)}]。";
                    }
                    return fallback;
                }
                case GameEventType.TopStudentResolved:
                {
                    if (evt.IntPayload == null || evt.IntPayload.Count == 0)
                        return $"{actor} 发动【优等生】秘密查凶：全场无人回应。";
                    var tags = new List<string>(evt.IntPayload.Count);
                    for (int i = 0; i < evt.IntPayload.Count; i++)
                    {
                        int seat = evt.IntPayload[i];
                        bool hasPrisoner = seat >= 0 && seat < state.SeatCount && state.Players[seat].HasHandCardType(CardType.Prisoner);
                        bool hasAlien = seat >= 0 && seat < state.SeatCount && state.Players[seat].HasHandCardType(CardType.Alien);
                        string roleTag = hasPrisoner ? "犯人" : (hasAlien ? "外星人伪装" : "回应");
                        tags.Add($"{SeatLabel(state, seat)}（{roleTag}）");
                    }
                    return $"{actor} 发动【优等生】秘密查凶：{string.Join("、", tags)} 作出回应！";
                }
                case GameEventType.InfectionTriggered:
                {
                    var c = FindCardById(cards, evt.CardInstanceId);
                    string name = c != null ? $"{CardSpec.Get(c.Type).DisplayName} ({CardSpec.Get(c.Type).Value}点)" : "1 张牌";
                    return $"{actor} 的【感染者】回合初触发，从调和区取回了【{name}】！";
                }
                case GameEventType.MatchEnded:
                {
                    if (evt.EndgameResult != null)
                        return $"终局揭晓：{evt.EndgameResult.Headline} {evt.EndgameResult.DetailReason}";
                    return fallback;
                }
                default:
                    return fallback;
            }
        }

        private static ReplayCardSnapshot FindCardById(ReplayCardSnapshot[] cards, int id)
        {
            if (cards == null || id < 0) return null;
            for (int i = 0; i < cards.Length; i++)
                if (cards[i].InstanceId == id) return cards[i];
            return null;
        }

        private static ReplayCardSnapshot FindCardByType(ReplayCardSnapshot[] cards, CardType type)
        {
            if (cards == null) return null;
            for (int i = 0; i < cards.Length; i++)
                if (cards[i].Type == type) return cards[i];
            return null;
        }

        private static string SeatLabel(GameState state, int seatId)
        {
            if (state != null && seatId >= 0 && seatId < state.SeatCount)
                return state.Players[seatId].SeatName;
            return "未知席位";
        }

        private static EndgameResult CloneEndgame(EndgameResult src, int seatCount)
        {
            if (src == null) return null;
            return new EndgameResult
            {
                PreservationSum = src.PreservationSum,
                PreservationThreshold = src.PreservationThreshold,
                IsPreservationSuccess = src.IsPreservationSuccess,
                DoubtSums = src.DoubtSums != null ? (int[])src.DoubtSums.Clone() : new int[seatCount],
                ImprisonedPlayerId = src.ImprisonedPlayerId,
                ImprisonedPlayerIds = src.ImprisonedPlayerIds != null ? new List<int>(src.ImprisonedPlayerIds) : new List<int>(),
                FinalIdentities = src.FinalIdentities != null ? (CardType[])src.FinalIdentities.Clone() : new CardType[seatCount],
                WinningPriority = src.WinningPriority,
                Outcome = src.Outcome,
                WinnerPlayerIds = src.WinnerPlayerIds != null ? new List<int>(src.WinnerPlayerIds) : new List<int>(),
                Headline = src.Headline ?? string.Empty,
                DetailReason = src.DetailReason ?? string.Empty
            };
        }
    }
}
