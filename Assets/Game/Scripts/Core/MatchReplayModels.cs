using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    [Flags]
    public enum ReplayHighlightFlags
    {
        None = 0,
        PrisonerMoved = 1 << 0,
        TopStudentCheck = 1 << 1,
        AlienBluff = 1 << 2,
        InfectionTrigger = 1 << 3,
        EndgameReveal = 1 << 4
    }

    [Serializable]
    public sealed class ReplaySeatInfo
    {
        public int PlayerId;
        public string DisplayName;
        public string AvatarId;
        public bool IsHuman;

        public ReplaySeatInfo Clone()
        {
            return new ReplaySeatInfo
            {
                PlayerId = PlayerId,
                DisplayName = DisplayName,
                AvatarId = AvatarId,
                IsHuman = IsHuman
            };
        }
    }

    [Serializable]
    public sealed class ReplayCardSnapshot
    {
        public int InstanceId;
        public CardType Type;
        public CardZone Zone;
        public int OwnerSeat;
        public int SlotIndex;
        public bool IsFaceUp;

        public ReplayCardSnapshot Clone()
        {
            return new ReplayCardSnapshot
            {
                InstanceId = InstanceId,
                Type = Type,
                Zone = Zone,
                OwnerSeat = OwnerSeat,
                SlotIndex = SlotIndex,
                IsFaceUp = IsFaceUp
            };
        }
    }

    [Serializable]
    public sealed class ReplaySeatKnowledge
    {
        public int ViewerSeat;
        public int[] KnownCardIds = Array.Empty<int>();
        public int[] TopStudentResponders = Array.Empty<int>();
        public bool CanSeeCurrentStepSecret;

        public bool KnowsCard(int cardInstanceId)
        {
            if (KnownCardIds == null) return false;
            for (int i = 0; i < KnownCardIds.Length; i++)
                if (KnownCardIds[i] == cardInstanceId) return true;
            return false;
        }

        public ReplaySeatKnowledge Clone()
        {
            return new ReplaySeatKnowledge
            {
                ViewerSeat = ViewerSeat,
                KnownCardIds = KnownCardIds != null ? (int[])KnownCardIds.Clone() : Array.Empty<int>(),
                TopStudentResponders = TopStudentResponders != null ? (int[])TopStudentResponders.Clone() : Array.Empty<int>(),
                CanSeeCurrentStepSecret = CanSeeCurrentStepSecret
            };
        }
    }

    [Serializable]
    public sealed class MatchReplayFrame
    {
        public int FrameIndex;
        public int TurnNumber;
        public int ActiveSeat;
        public GameEventType EventType;
        public int ActorSeat = -1;
        public int TargetSeat = -1;
        public PlayActionType ActionType;
        public int FocusCardId = -1;
        public int SecondaryCardId = -1;
        public string OmniscientSummary = string.Empty;
        public string PublicSummary = string.Empty;
        public int HighlightFlags;
        public int PrisonerHolderSeat = -1;
        public CardZone PrisonerZone = CardZone.Hand;
        public ReplayCardSnapshot[] Cards = Array.Empty<ReplayCardSnapshot>();
        public ReplaySeatKnowledge[] SeatKnowledge = Array.Empty<ReplaySeatKnowledge>();

        public string GetSummaryForPerspective(int perspectiveSeat)
        {
            int seatLimit = SeatKnowledge != null && SeatKnowledge.Length > 0 ? SeatKnowledge.Length : GameState.DefaultPlayerCount;
            if (perspectiveSeat < 0 || perspectiveSeat >= seatLimit)
                return OmniscientSummary;
            if (SeatKnowledge != null && perspectiveSeat < SeatKnowledge.Length && SeatKnowledge[perspectiveSeat].CanSeeCurrentStepSecret)
                return OmniscientSummary;
            return string.IsNullOrEmpty(PublicSummary) ? OmniscientSummary : PublicSummary;
        }

        public MatchReplayFrame Clone()
        {
            var cards = new ReplayCardSnapshot[Cards != null ? Cards.Length : 0];
            for (int i = 0; i < cards.Length; i++) cards[i] = Cards[i].Clone();

            var knowledge = new ReplaySeatKnowledge[SeatKnowledge != null ? SeatKnowledge.Length : 0];
            for (int i = 0; i < knowledge.Length; i++) knowledge[i] = SeatKnowledge[i].Clone();

            return new MatchReplayFrame
            {
                FrameIndex = FrameIndex,
                TurnNumber = TurnNumber,
                ActiveSeat = ActiveSeat,
                EventType = EventType,
                ActorSeat = ActorSeat,
                TargetSeat = TargetSeat,
                ActionType = ActionType,
                FocusCardId = FocusCardId,
                SecondaryCardId = SecondaryCardId,
                OmniscientSummary = OmniscientSummary,
                PublicSummary = PublicSummary,
                HighlightFlags = HighlightFlags,
                PrisonerHolderSeat = PrisonerHolderSeat,
                PrisonerZone = PrisonerZone,
                Cards = cards,
                SeatKnowledge = knowledge
            };
        }
    }

    [Serializable]
    public sealed class MatchReplayRecord
    {
        public int FormatVersion = 1;
        public int PlayerCount = GameState.DefaultPlayerCount;
        public string ReplayId = string.Empty;
        public string RecordedAtUtc = string.Empty;
        public bool IsLanMatch;
        public string RoomName = string.Empty;
        public int LocalViewerSeat;
        public int PreservationThreshold = CardSpec.OfficialFourPlayerPreservationThreshold;
        public int TotalTurns;
        public ReplaySeatInfo[] Seats = Array.Empty<ReplaySeatInfo>();
        public EndgameResult Endgame;
        public List<MatchReplayFrame> Frames = new List<MatchReplayFrame>();

        public int EffectivePlayerCount => MatchRulePreset.IsSupported(PlayerCount)
            ? PlayerCount
            : (Seats != null && MatchRulePreset.IsSupported(Seats.Length) ? Seats.Length : GameState.DefaultPlayerCount);

        public ReplaySummaryInfo ToSummary()
        {
            var names = new string[Seats != null ? Seats.Length : 0];
            for (int i = 0; i < names.Length; i++)
                names[i] = Seats[i] != null ? Seats[i].DisplayName : $"座位 {i}";

            return new ReplaySummaryInfo
            {
                ReplayId = ReplayId,
                RecordedAtUtc = RecordedAtUtc,
                PlayerCount = EffectivePlayerCount,
                IsLanMatch = IsLanMatch,
                RoomName = RoomName,
                LocalViewerSeat = LocalViewerSeat,
                TotalTurns = TotalTurns,
                FrameCount = Frames != null ? Frames.Count : 0,
                SeatNames = names,
                LocalPlayerWon = Endgame != null && Endgame.IsWinner(LocalViewerSeat),
                Headline = Endgame != null ? Endgame.Headline : string.Empty,
                Outcome = Endgame != null ? Endgame.Outcome : EndgameOutcomeType.NoWinner
            };
        }
    }

    [Serializable]
    public sealed class ReplaySummaryInfo
    {
        public string ReplayId = string.Empty;
        public string RecordedAtUtc = string.Empty;
        public int PlayerCount = GameState.DefaultPlayerCount;
        public bool IsLanMatch;
        public string RoomName = string.Empty;
        public int LocalViewerSeat;
        public int TotalTurns;
        public int FrameCount;
        public string[] SeatNames = Array.Empty<string>();
        public bool LocalPlayerWon;
        public string Headline = string.Empty;
        public EndgameOutcomeType Outcome;
    }
}
