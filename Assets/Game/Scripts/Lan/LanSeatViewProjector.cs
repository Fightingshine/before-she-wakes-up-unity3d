using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace ColdHer.Lan
{
    [Serializable]
    public sealed class LanSeatView
    {
        public string RoundId;
        public int ViewerSeat;
        public GamePhase Phase;
        public int TurnCount;
        public int CurrentTurnSeat;
        public int PreservationThreshold;
        public LanSeatSnapshot[] Seats = Array.Empty<LanSeatSnapshot>();
        public LanCardSlot[] Preservation = Array.Empty<LanCardSlot>();
        public bool HasPublicEvent;
        public LanPublicEvent PublicEvent;
        public bool HasEndgame;
        public LanEndgameView Endgame;
    }

    [Serializable]
    public sealed class LanSeatSnapshot
    {
        public int SeatId;
        public string DisplayName;
        public string AvatarId;
        public bool IsHuman;
        public bool IsAiControlled;
        public int HandCount;
        public LanCardSlot[] Hand = Array.Empty<LanCardSlot>();
        public LanCardSlot[] FaceUp = Array.Empty<LanCardSlot>();
        public LanCardSlot[] Doubt = Array.Empty<LanCardSlot>();
    }

    [Serializable]
    public sealed class LanCardSlot
    {
        public int Zone = -1;
        public int OwnerSeat = -1;
        public int SlotIndex = -1;
        public int CardType = -1;
        public bool IsFaceUp;
        public bool HasTriggeredInfection;
    }

    public enum LanPublicEventKind
    {
        MatchStarted = 0,
        TurnStarted = 1,
        TurnSkipped = 2,
        CardPlayed = 3,
        SkillAnnounced = 4,
        SkillFizzled = 5,
        CardsSwapped = 6,
        YoungLadyDrawn = 7,
        YoungLadyReturned = 8,
        NewsPassed = 9,
        CardTransferred = 10,
        TopStudentResolved = 11,
        InfectionTriggered = 12,
        TurnCompleted = 13,
        MatchEnded = 14
    }

    [Serializable]
    public sealed class LanPublicEvent
    {
        public LanPublicEventKind Kind;
        public int ActorSeat = -1;
        public int TargetSeat = -1;
        public int SourceSeat = -1;
        public int CardType = -1;
        public int ActionType = -1;
        public int FromZone = -1;
        public int ToZone = -1;
        public string Message;

        internal LanPublicEvent Copy() => (LanPublicEvent)MemberwiseClone();
    }

    [Serializable]
    public sealed class LanPrivateInfo
    {
        public string RoundId;
        public int ViewerSeat;
        public PrivateRevealKind Kind;
        public int TargetSeat = -1;
        public string Title;
        public string Body;
        public LanCardSlot[] RevealedCards = Array.Empty<LanCardSlot>();
        public int[] ResponderSeats = Array.Empty<int>();
    }

    [Serializable]
    public sealed class LanEndgameView
    {
        public int PreservationSum;
        public int PreservationThreshold;
        public bool IsPreservationSuccess;
        public int[] DoubtSums = Array.Empty<int>();
        public int ImprisonedSeat = -1;
        public int[] ImprisonedSeats = Array.Empty<int>();
        public int[] FinalIdentities = Array.Empty<int>();
        public int WinningPriority;
        public EndgameOutcomeType Outcome;
        public int[] WinnerSeats = Array.Empty<int>();
        public string Headline;
        public string DetailReason;
    }

    internal static class LanSeatViewProjector
    {
        public static LanSeatView Project(string roundId, int viewer, GameState state, PlayerKnowledgeTracker knowledge,
            bool[] dropped, LanPublicEvent evt, EndgameResult result)
        {
            var view = new LanSeatView
            {
                RoundId = roundId,
                ViewerSeat = viewer,
                Phase = state.Phase,
                CurrentTurnSeat = result == null ? state.CurrentTurnPlayerId : -1,
                TurnCount = state.TurnCount,
                PreservationThreshold = state.PreservationThreshold,
                Seats = new LanSeatSnapshot[GameState.PlayerCount],
                Preservation = ProjectZone(state.PreservationZone, -1, CardZone.Preservation, viewer, knowledge, result != null),
                HasPublicEvent = evt != null,
                PublicEvent = evt?.Copy(),
                HasEndgame = result != null,
                Endgame = ProjectEndgame(result)
            };
            for (int seatId = 0; seatId < view.Seats.Length; seatId++)
            {
                var seat = state.Players[seatId];
                var hand = ProjectZone(seat.Hand, seatId, CardZone.Hand, viewer, knowledge, revealAll: false);
                // 达到回合上限时可能还有多张手牌，规则只公开第一张结算身份。
                if (result != null && hand.Length > 0)
                    hand[0].CardType = (int)result.FinalIdentities[seatId];
                view.Seats[seatId] = new LanSeatSnapshot
                {
                    SeatId = seatId,
                    DisplayName = seat.SeatName,
                    AvatarId = seat.AvatarId,
                    IsHuman = seat.IsHuman,
                    IsAiControlled = !seat.IsHuman || dropped[seatId],
                    HandCount = hand.Length,
                    Hand = hand,
                    FaceUp = ProjectZone(seat.FaceUpCards, seatId, CardZone.FaceUp, viewer, knowledge, revealAll: false),
                    Doubt = ProjectZone(seat.DoubtCards, seatId, CardZone.Doubt, viewer, knowledge, result != null)
                };
            }
            return view;
        }

        private static LanCardSlot[] ProjectZone(List<CardInstance> cards, int owner, CardZone zone,
            int viewer, PlayerKnowledgeTracker knowledge, bool revealAll)
        {
            var result = new LanCardSlot[cards.Count];
            for (int slot = 0; slot < cards.Count; slot++)
            {
                var card = cards[slot];
                bool isFaceUp = revealAll || zone == CardZone.FaceUp;
                int type = -1;
                if (isFaceUp || (zone == CardZone.Hand && owner == viewer))
                    type = (int)card.Type;
                else if (knowledge.TryGetLocatedKnownType(viewer, card.InstanceId, out var known))
                    type = (int)known;
                result[slot] = new LanCardSlot
                {
                    Zone = (int)zone,
                    OwnerSeat = owner,
                    SlotIndex = slot,
                    CardType = type,
                    IsFaceUp = isFaceUp,
                    HasTriggeredInfection = zone == CardZone.FaceUp && card.HasTriggeredInfection
                };
            }
            return result;
        }

        public static LanPublicEvent ProjectPublicEvent(GameEvent evt, GameState state)
        {
            string Name(int seat) => state.Players[seat].SeatName;
            string Skill(CardType type) => CardSpec.Get(type).DisplayName;

            switch (evt.EventType)
            {
                case GameEventType.MatchStarted:
                    return Public(LanPublicEventKind.MatchStarted,
                        $"牌局开始！{Name(evt.ActorPlayerId)} 持有【学生会长】，获得先手。", evt.ActorPlayerId);
                case GameEventType.TurnStarted:
                    return Public(LanPublicEventKind.TurnStarted, $"轮到 {Name(evt.ActorPlayerId)} 的回合。", evt.ActorPlayerId);
                case GameEventType.TurnSkipped:
                    return Public(LanPublicEventKind.TurnSkipped,
                        $"{Name(evt.ActorPlayerId)} 的手牌已锁定，本回合跳过。", evt.ActorPlayerId);
                case GameEventType.CardPlayed:
                    return ProjectPlayedCard(evt, state);
                case GameEventType.SkillAnnounced:
                    return Public(LanPublicEventKind.SkillAnnounced,
                        $"{Name(evt.ActorPlayerId)} 发动【{Skill(evt.CardType)}】。", evt.ActorPlayerId, cardType: (int)evt.CardType);
                case GameEventType.SkillFizzled:
                    return Public(LanPublicEventKind.SkillFizzled, $"{Name(evt.ActorPlayerId)} 的【{Skill(evt.CardType)}】未生效。",
                        evt.ActorPlayerId, cardType: (int)evt.CardType);
                case GameEventType.CardsSwapped:
                    if (evt.ToZone == CardZone.Preservation)
                        return Public(LanPublicEventKind.CardsSwapped, $"{Name(evt.ActorPlayerId)} 与调和区互换了 1 张牌。",
                            evt.ActorPlayerId, from: CardZone.Hand, to: CardZone.Preservation);
                    return Public(LanPublicEventKind.CardsSwapped,
                        $"{Name(evt.ActorPlayerId)} 与 {Name(evt.TargetPlayerId)} 互换了 1 张手牌。",
                        evt.ActorPlayerId, evt.TargetPlayerId, from: CardZone.Hand, to: CardZone.Hand);
                case GameEventType.YoungLadyDrawn:
                    return Public(LanPublicEventKind.YoungLadyDrawn,
                        $"{Name(evt.ActorPlayerId)} 从 {Name(evt.TargetPlayerId)} 随机抽走了 1 张手牌。",
                        evt.ActorPlayerId, evt.TargetPlayerId, from: CardZone.Hand, to: CardZone.Hand, source: evt.TargetPlayerId);
                case GameEventType.YoungLadyReturned:
                    return Public(LanPublicEventKind.YoungLadyReturned,
                        $"{Name(evt.ActorPlayerId)} 向 {Name(evt.TargetPlayerId)} 返还了 1 张手牌。",
                        evt.ActorPlayerId, evt.TargetPlayerId, from: CardZone.Hand, to: CardZone.Hand, source: evt.ActorPlayerId);
                case GameEventType.NewsPassed:
                    return Public(LanPublicEventKind.NewsPassed, "【新闻部】已完成手牌传递。",
                        cardType: (int)CardType.News, from: CardZone.Hand, to: CardZone.Hand);
                case GameEventType.CardTransferred:
                    return ProjectTransfer(evt, state);
                case GameEventType.TopStudentResolved:
                    return Public(LanPublicEventKind.TopStudentResolved, $"{Name(evt.ActorPlayerId)} 完成了【优等生】秘密查凶。",
                        evt.ActorPlayerId, cardType: (int)CardType.TopStudent);
                case GameEventType.InfectionTriggered:
                    return Public(LanPublicEventKind.InfectionTriggered,
                        $"{Name(evt.ActorPlayerId)} 通过【感染者】从调和区取回了 1 张牌。",
                        evt.ActorPlayerId, from: CardZone.Preservation, to: CardZone.Hand);
                case GameEventType.TurnCompleted:
                    return Public(LanPublicEventKind.TurnCompleted, $"第 {state.TurnCount} 回合结束。",
                        evt.ActorPlayerId, evt.TargetPlayerId);
                case GameEventType.MatchEnded:
                    return Public(LanPublicEventKind.MatchEnded, "牌局结束。");
                default:
                    return null;
            }
        }

        private static LanPublicEvent ProjectPlayedCard(GameEvent evt, GameState state)
        {
            string actor = state.Players[evt.ActorPlayerId].SeatName;
            switch (evt.ActionType)
            {
                case PlayActionType.FaceUpSkill:
                    return Public(LanPublicEventKind.CardPlayed, $"{actor} 正面打出了【{CardSpec.Get(evt.CardType).DisplayName}】。",
                        evt.ActorPlayerId, cardType: (int)evt.CardType, from: CardZone.Hand, to: CardZone.FaceUp, action: evt.ActionType);
                case PlayActionType.Preservation:
                    return Public(LanPublicEventKind.CardPlayed, $"{actor} 向调和区扣置了 1 张牌。",
                        evt.ActorPlayerId, from: CardZone.Hand, to: CardZone.Preservation, action: evt.ActionType);
                case PlayActionType.Doubt:
                    return Public(LanPublicEventKind.CardPlayed,
                        $"{actor} 向 {state.Players[evt.TargetPlayerId].SeatName} 扣置了 1 张怀疑牌。",
                        evt.ActorPlayerId, evt.TargetPlayerId, from: CardZone.Hand, to: CardZone.Doubt, action: evt.ActionType);
                default:
                    return null;
            }
        }

        private static LanPublicEvent ProjectTransfer(GameEvent evt, GameState state)
        {
            string actor = state.Players[evt.ActorPlayerId].SeatName;
            if (evt.FromZone == CardZone.FaceUp && evt.ToZone == CardZone.Hand)
                return Public(LanPublicEventKind.CardTransferred,
                    $"{actor} 取走了 {state.Players[evt.TargetPlayerId].SeatName} 正面区的【{CardSpec.Get(evt.CardType).DisplayName}】。",
                    evt.ActorPlayerId, evt.TargetPlayerId, cardType: (int)evt.CardType, from: CardZone.FaceUp,
                    to: CardZone.Hand, source: evt.TargetPlayerId);

            if (evt.FromZone == CardZone.Doubt && evt.ToZone == CardZone.Doubt
                && evt.IntPayload is { Count: 2 } && evt.IntPayload[1] == evt.TargetPlayerId)
            {
                int source = evt.IntPayload[0];
                if (source >= 0 && source < GameState.PlayerCount)
                    return Public(LanPublicEventKind.CardTransferred,
                        $"{actor} 将 {state.Players[source].SeatName} 的 1 张怀疑牌转给了 {state.Players[evt.TargetPlayerId].SeatName}。",
                        evt.ActorPlayerId, evt.TargetPlayerId, from: CardZone.Doubt, to: CardZone.Doubt, source: source);
            }
            return null;
        }

        private static LanPublicEvent Public(LanPublicEventKind kind, string message, int actor = -1,
            int target = -1, int cardType = -1, CardZone? from = null, CardZone? to = null,
            PlayActionType? action = null, int source = -1) => new LanPublicEvent
        {
            Kind = kind,
            ActorSeat = actor,
            TargetSeat = target,
            SourceSeat = source,
            CardType = cardType,
            FromZone = from.HasValue ? (int)from.Value : -1,
            ToZone = to.HasValue ? (int)to.Value : -1,
            ActionType = action.HasValue ? (int)action.Value : -1,
            Message = message
        };

        public static LanPrivateInfo ProjectPrivateInfo(string roundId, PrivateRevealInfo info, GameState state)
        {
            var result = new LanPrivateInfo
            {
                RoundId = roundId,
                ViewerSeat = info.ViewerPlayerId,
                Kind = info.Kind,
                TargetSeat = info.TargetPlayerId,
                Title = info.Title,
                Body = info.Body
            };
            switch (info.Kind)
            {
                case PrivateRevealKind.BookPreservationCards:
                case PrivateRevealKind.DisciplineTargetHand:
                case PrivateRevealKind.YoungLadyDrawnCard:
                    result.RevealedCards = info.RevealedCards.Select(card => ProjectRevealedCard(card, state)).ToArray();
                    break;
                case PrivateRevealKind.TopStudentResponders:
                    result.ResponderSeats = info.ResponderPlayerIds.ToArray();
                    break;
            }
            return result;
        }

        private static LanCardSlot ProjectRevealedCard(CardInstance card, GameState state)
        {
            var cards = card.Zone == CardZone.Preservation
                ? state.PreservationZone : state.Players[card.OwnerPlayerId].Hand;
            return new LanCardSlot
            {
                Zone = (int)card.Zone,
                OwnerSeat = card.OwnerPlayerId,
                SlotIndex = cards.FindIndex(current => current.InstanceId == card.InstanceId),
                CardType = (int)card.Type,
                IsFaceUp = card.IsFaceUp
            };
        }

        private static LanEndgameView ProjectEndgame(EndgameResult result)
        {
            if (result == null) return null;
            return new LanEndgameView
            {
                PreservationSum = result.PreservationSum,
                PreservationThreshold = result.PreservationThreshold,
                IsPreservationSuccess = result.IsPreservationSuccess,
                DoubtSums = result.DoubtSums.ToArray(),
                ImprisonedSeat = result.ImprisonedPlayerId,
                ImprisonedSeats = result.ImprisonedPlayerIds.ToArray(),
                FinalIdentities = result.FinalIdentities.Select(type => (int)type).ToArray(),
                WinningPriority = result.WinningPriority,
                Outcome = result.Outcome,
                WinnerSeats = result.WinnerPlayerIds.ToArray(),
                Headline = result.Headline,
                DetailReason = result.DetailReason
            };
        }
    }
}
