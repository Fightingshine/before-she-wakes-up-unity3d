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
        AlienBluff = 4
    }

    public enum ObservedPrivateInfoKind
    {
        CardsViewed = 0,
        TopStudentResponders = 1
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

        public ObservedCard(int selectionToken, CardType? type, int ownerPlayerId, int slotIndex, CardZone zone)
        {
            SelectionToken = selectionToken;
            Type = type;
            OwnerPlayerId = ownerPlayerId;
            SlotIndex = slotIndex;
            Zone = zone;
        }
    }

    public sealed class ObservedPlayer
    {
        public int PlayerId { get; }
        public int HandCount { get; }
        public int DoubtCount { get; }
        public IReadOnlyList<ObservedCard> FaceUpCards { get; }
        public IReadOnlyList<ObservedCard> KnownCards { get; }

        public ObservedPlayer(
            int playerId,
            int handCount,
            int doubtCount,
            IEnumerable<ObservedCard> faceUpCards,
            IEnumerable<ObservedCard> knownCards)
        {
            PlayerId = playerId;
            HandCount = handCount;
            DoubtCount = doubtCount;
            FaceUpCards = CopyReadOnly(faceUpCards);
            KnownCards = CopyReadOnly(knownCards);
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

        public ObservedTopStudentCheck(int turnCount, int userPlayerId, IEnumerable<int> responderPlayerIds)
        {
            TurnCount = turnCount;
            UserPlayerId = userPlayerId;
            ResponderPlayerIds = CopyReadOnly(responderPlayerIds);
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
        public AIDecisionStage DecisionStage { get; }
        public IReadOnlyList<ObservedCard> OwnHand { get; }
        public IReadOnlyList<ObservedPlayer> Players { get; }
        public IReadOnlyList<ObservedCard> PreservationCards { get; }
        public IReadOnlyList<ObservedPublicAction> PublicHistory { get; }
        public IReadOnlyList<ObservedTopStudentCheck> TopStudentChecks { get; }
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
            bool allowSkip)
        {
            ViewerPlayerId = viewerPlayerId;
            CurrentTurnPlayerId = currentTurnPlayerId;
            TurnCount = turnCount;
            PreservationThreshold = preservationThreshold;
            DecisionStage = decisionStage;
            OwnHand = CopyReadOnly(ownHand);
            Players = CopyReadOnly(players);
            PreservationCards = CopyReadOnly(preservationCards);
            PublicHistory = CopyReadOnly(publicHistory);
            TopStudentChecks = CopyReadOnly(topStudentChecks);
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

    public sealed class ObservedPrivateInfo
    {
        public ObservedPrivateInfoKind Kind { get; }
        public string Title { get; }
        public string Body { get; }
        public IReadOnlyList<ObservedCard> Cards { get; }
        public IReadOnlyList<int> ResponderPlayerIds { get; }

        public ObservedPrivateInfo(
            ObservedPrivateInfoKind kind,
            string title,
            string body,
            IEnumerable<ObservedCard> cards,
            IEnumerable<int> responderPlayerIds)
        {
            Kind = kind;
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            Cards = CopyReadOnly(cards);
            ResponderPlayerIds = CopyReadOnly(responderPlayerIds);
        }

        private static IReadOnlyList<T> CopyReadOnly<T>(IEnumerable<T> source)
        {
            return new List<T>(source ?? Array.Empty<T>()).AsReadOnly();
        }
    }

    public interface IAIPlayerPolicy
    {
        void RequestTurnAction(PlayerObservation observation, Action<ObservedTurnAction> onChosen);
        void RequestSelectTargetPlayer(PlayerObservation observation, TargetPlayerRequest request, Action<int> onChosen);
        void RequestSelectHandCard(PlayerObservation observation, HandCardRequest request, Action<int> onChosen);
        void RequestSelectZoneCard(PlayerObservation observation, ZoneCardRequest request, Action<int> onChosen);
        void RequestAlienBluff(PlayerObservation observation, AlienBluffRequest request, Action<bool> onChosen);
        void NotifyPrivateInfo(PlayerObservation observation, ObservedPrivateInfo info, Action onAcknowledged);
    }
}
