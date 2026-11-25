using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    public enum AIDecisionStage
    {
        TurnAction = 0,
        TargetPlayer = 1,
        HandCard = 2,
        ZoneCard = 3,
        AlienBluff = 4,
    }

    public sealed class ObservedCard
    {
        public int SelectionToken { get; }
        public CardType? Type { get; }
        public int? Value => Type.HasValue ? CardSpec.Get(Type.Value).Value : (int?)null;
        public int OwnerPlayerId { get; }
        public int SlotIndex { get; }
        public CardZone Zone { get; }
        public bool IsFaceUp => Zone == CardZone.FaceUp;
        public bool HasTriggeredInfection { get; }
        public bool IsExposedPrisoner { get; }

        public ObservedCard(int selectionToken, CardType? type, int ownerPlayerId, int slotIndex, CardZone zone)
            : this(selectionToken, type, ownerPlayerId, slotIndex, zone, false)
        {
        }

        public ObservedCard(int selectionToken, CardType? type, int ownerPlayerId, int slotIndex, CardZone zone,
            bool hasTriggeredInfection, bool isExposedPrisoner = false)
        {
            SelectionToken = selectionToken;
            Type = type;
            OwnerPlayerId = ownerPlayerId;
            SlotIndex = slotIndex;
            Zone = zone;
            HasTriggeredInfection = zone == CardZone.FaceUp && hasTriggeredInfection;
            IsExposedPrisoner = zone == CardZone.Hand && type == CardType.Prisoner && isExposedPrisoner;
        }
    }

    public sealed class ObservedPlayer
    {
        public string SeatName { get; }
        public int PlayerId { get; }
        public int HandCount { get; }
        public int DoubtCount { get; }
        public AIPersonality Personality { get; }
        public IReadOnlyList<ObservedCard> FaceUpCards { get; }
        public IReadOnlyList<ObservedCard> KnownCards { get; }
        public IReadOnlyList<CardType> UnlocatedKnownTypes { get; }

        public ObservedPlayer(int playerId, int handCount, int doubtCount,
            IEnumerable<ObservedCard> faceUpCards, IEnumerable<ObservedCard> knownCards)
            : this(playerId, handCount, doubtCount, faceUpCards, knownCards, string.Empty)
        {
        }

        public ObservedPlayer(int playerId, int handCount, int doubtCount,
            IEnumerable<ObservedCard> faceUpCards, IEnumerable<ObservedCard> knownCards, string seatName,
            IEnumerable<CardType> unlocatedKnownTypes = null, AIPersonality personality = AIPersonality.Human)
        {
            SeatName = seatName ?? string.Empty;
            PlayerId = playerId;
            HandCount = handCount;
            DoubtCount = doubtCount;
            Personality = personality;
            FaceUpCards = CopyReadOnly(faceUpCards);
            KnownCards = CopyReadOnly(knownCards);
            UnlocatedKnownTypes = CopyReadOnly(unlocatedKnownTypes);
        }

        private static IReadOnlyList<T> CopyReadOnly<T>(IEnumerable<T> source)
        {
            return new List<T>(source ?? Array.Empty<T>()).AsReadOnly();
        }
    }

    public sealed class ObservedPublicAction
    {
        public int TurnCount { get; }
        public int ActorPlayerId { get; }
        public int TargetPlayerId { get; }
        public CardType? PublicCardType { get; }
        public PlayActionType? ActionType { get; }

        public ObservedPublicAction(int turnCount, int actorPlayerId, int targetPlayerId, CardType? publicCardType, PlayActionType? actionType)
        {
            TurnCount = turnCount;
            ActorPlayerId = actorPlayerId;
            TargetPlayerId = targetPlayerId;
            PublicCardType = publicCardType;
            ActionType = actionType;
        }
    }

    public sealed class ObservedChoiceOption
    {
        public int Token { get; }
        public CardType? KnownType { get; }
        public int OwnerPlayerId { get; }
        public int SlotIndex { get; }
        public bool IsFaceUp { get; }

        public ObservedChoiceOption(int token, CardType? knownType, int ownerPlayerId, int slotIndex, bool isFaceUp)
        {
            Token = token;
            KnownType = knownType;
            OwnerPlayerId = ownerPlayerId;
            SlotIndex = slotIndex;
            IsFaceUp = isFaceUp;
        }
    }

    public sealed class ObservedTopStudentCheck
    {
        public int TurnCount { get; }
        public int UserPlayerId { get; }
        public IReadOnlyList<int> ResponderPlayerIds { get; }
        public IReadOnlyList<int> NonResponderPlayerIds { get; }
        public IReadOnlyList<int> LockedNonResponderPlayerIds { get; }

        public ObservedTopStudentCheck(int turnCount, int userPlayerId, IEnumerable<int> responderPlayerIds,
            IEnumerable<int> nonResponderPlayerIds, IEnumerable<int> lockedNonResponderPlayerIds = null)
        {
            TurnCount = turnCount;
            UserPlayerId = userPlayerId;
            ResponderPlayerIds = CopyReadOnly(responderPlayerIds);
            NonResponderPlayerIds = CopyReadOnly(nonResponderPlayerIds);
            LockedNonResponderPlayerIds = CopyReadOnly(lockedNonResponderPlayerIds);
        }

        private static IReadOnlyList<T> CopyReadOnly<T>(IEnumerable<T> source)
        {
            return new List<T>(source ?? Array.Empty<T>()).AsReadOnly();
        }
    }

    public sealed class PlayerObservation
    {
        public int ViewerPlayerId { get; }
        public int CurrentTurnPlayerId { get; }
        public int TurnCount { get; }
        public int PreservationThreshold { get; }
        public int MaxTurnLimit { get; }
        public AIDecisionStage DecisionStage { get; }
        public IReadOnlyList<ObservedCard> OwnHand { get; }
        public IReadOnlyList<ObservedPlayer> Players { get; }
        public int PlayerCount => Players != null ? Players.Count : GameState.DefaultPlayerCount;
        public IReadOnlyList<ObservedCard> PreservationCards { get; }
        public IReadOnlyList<ObservedPublicAction> PublicHistory { get; }
        public IReadOnlyList<ObservedTopStudentCheck> TopStudentChecks { get; }
        public IReadOnlyList<int> ActiveTopStudentResponders { get; }
        public IReadOnlyList<CardType> DeckTypes { get; }
        public IReadOnlyList<ObservedChoiceOption> Candidates { get; }
        public bool AllowSkip { get; }

        public PlayerObservation(
            int viewerPlayerId,
            int currentTurnPlayerId,
            int turnCount,
            int preservationThreshold,
            AIDecisionStage decisionStage,
            IEnumerable<ObservedCard> ownHand,
            IEnumerable<ObservedPlayer> players,
            IEnumerable<ObservedCard> preservationCards,
            IEnumerable<ObservedPublicAction> publicHistory,
            IEnumerable<ObservedTopStudentCheck> topStudentChecks,
            IEnumerable<ObservedChoiceOption> candidates,
            bool allowSkip,
            int maxTurnLimit = 60,
            IEnumerable<int> activeTopStudentResponders = null,
            IEnumerable<CardType> deckTypes = null)
        {
            ViewerPlayerId = viewerPlayerId;
            CurrentTurnPlayerId = currentTurnPlayerId;
            TurnCount = turnCount;
            PreservationThreshold = preservationThreshold;
            MaxTurnLimit = maxTurnLimit;
            DecisionStage = decisionStage;
            OwnHand = CopyReadOnly(ownHand);
            Players = CopyReadOnly(players);
            PreservationCards = CopyReadOnly(preservationCards);
            PublicHistory = CopyReadOnly(publicHistory);
            TopStudentChecks = CopyReadOnly(topStudentChecks);
            ActiveTopStudentResponders = CopyReadOnly(activeTopStudentResponders);
            DeckTypes = deckTypes == null
                ? (MatchRulePreset.IsSupported(Players.Count) ? MatchRulePreset.ForPlayerCount(Players.Count).DeckTypes : CardSpec.StandardDeckTypes)
                : CopyReadOnly(deckTypes);
            Candidates = CopyReadOnly(candidates);
            AllowSkip = allowSkip;
        }

        private static IReadOnlyList<T> CopyReadOnly<T>(IEnumerable<T> source)
        {
            return new List<T>(source ?? Array.Empty<T>()).AsReadOnly();
        }
    }

    public sealed class TargetPlayerRequest
    {
        public string Prompt { get; }
        public IReadOnlyList<int> CandidatePlayerIds { get; }

        public TargetPlayerRequest(string prompt, IEnumerable<int> candidatePlayerIds)
        {
            Prompt = prompt ?? string.Empty;
            CandidatePlayerIds = CopyReadOnly(candidatePlayerIds);
        }

        private static IReadOnlyList<T> CopyReadOnly<T>(IEnumerable<T> source)
        {
            return new List<T>(source ?? Array.Empty<T>()).AsReadOnly();
        }
    }

    public sealed class HandCardRequest
    {
        public string Prompt { get; }
        public IReadOnlyList<int> CandidateTokens { get; }
        public bool AllowSkip { get; }

        public HandCardRequest(string prompt, IEnumerable<int> candidateTokens, bool allowSkip)
        {
            Prompt = prompt ?? string.Empty;
            CandidateTokens = CopyReadOnly(candidateTokens);
            AllowSkip = allowSkip;
        }

        private static IReadOnlyList<T> CopyReadOnly<T>(IEnumerable<T> source)
        {
            return new List<T>(source ?? Array.Empty<T>()).AsReadOnly();
        }
    }

    public sealed class ZoneCardRequest
    {
        public string Prompt { get; }
        public ZonePickKind Kind { get; }
        public IReadOnlyList<ObservedChoiceOption> Options { get; }
        public bool AllowSkip { get; }

        public ZoneCardRequest(string prompt, ZonePickKind kind, IEnumerable<ObservedChoiceOption> options, bool allowSkip)
        {
            Prompt = prompt ?? string.Empty;
            Kind = kind;
            Options = CopyReadOnly(options);
            AllowSkip = allowSkip;
        }

        private static IReadOnlyList<T> CopyReadOnly<T>(IEnumerable<T> source)
        {
            return new List<T>(source ?? Array.Empty<T>()).AsReadOnly();
        }
    }

    public sealed class AlienBluffRequest
    {
        public int TopStudentUserId { get; }

        public AlienBluffRequest(int topStudentUserId)
        {
            TopStudentUserId = topStudentUserId;
        }
    }

    public sealed class ObservedTurnAction
    {
        public int CardToken { get; }
        public PlayActionType ActionType { get; }
        public int TargetPlayerId { get; }
        public string DialogueLine { get; }
        public string ReasoningHint { get; }

        public ObservedTurnAction(int cardToken, PlayActionType actionType, int targetPlayerId, string dialogueLine, string reasoningHint)
        {
            CardToken = cardToken;
            ActionType = actionType;
            TargetPlayerId = targetPlayerId;
            DialogueLine = dialogueLine ?? string.Empty;
            ReasoningHint = reasoningHint ?? string.Empty;
        }
    }

    public interface IAIPlayerPolicy
    {
        void RequestTurnAction(PlayerObservation observation, Action<ObservedTurnAction> onChosen);
        void RequestSelectTargetPlayer(PlayerObservation observation, TargetPlayerRequest request, Action<int> onChosen);
        void RequestSelectHandCard(PlayerObservation observation, HandCardRequest request, Action<int> onChosen);
        void RequestSelectZoneCard(PlayerObservation observation, ZoneCardRequest request, Action<int> onChosen);
        void RequestAlienBluff(PlayerObservation observation, AlienBluffRequest request, Action<bool> onChosen);
    }
}
