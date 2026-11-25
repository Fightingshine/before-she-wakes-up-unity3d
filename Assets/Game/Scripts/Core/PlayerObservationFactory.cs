using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    public sealed class PlayerObservationContext
    {
        private readonly Dictionary<int, int> _internalCardIdsByToken;

        public PlayerObservation Observation { get; }
        public TargetPlayerRequest TargetRequest { get; internal set; }
        public HandCardRequest HandRequest { get; internal set; }
        public ZoneCardRequest ZoneRequest { get; internal set; }
        public AlienBluffRequest BluffRequest { get; internal set; }

        internal PlayerObservationContext(PlayerObservation observation, Dictionary<int, int> cardIdsByToken)
        {
            Observation = observation;
            _internalCardIdsByToken = new Dictionary<int, int>();
            if (cardIdsByToken != null)
                foreach (var pair in cardIdsByToken)
                    _internalCardIdsByToken[pair.Value] = pair.Key;
        }

        internal bool TryGetTokenForInstance(int cardInstanceId, out int token)
        {
            foreach (var pair in _internalCardIdsByToken)
                if (pair.Value == cardInstanceId) { token = pair.Key; return true; }
            token = -1;
            return false;
        }
        internal bool TryResolveCardToken(int token, out int cardInstanceId)
        {
            return _internalCardIdsByToken.TryGetValue(token, out cardInstanceId);
        }
    }

    public static class PlayerObservationFactory
    {
        public static PlayerObservationContext CreateTurnAction(GameState state, PlayerKnowledgeTracker knowledge, int viewerPlayerId)
        {
            var candidates = new List<int>();
            var hand = state.Players[viewerPlayerId].Hand;
            for (int i = 0; i < hand.Count; i++)
                if (hand[i].Type != CardType.Prisoner) candidates.Add(hand[i].InstanceId);
            return Build(state, knowledge, viewerPlayerId, AIDecisionStage.TurnAction, candidates, null, false);
        }

        public static PlayerObservationContext CreateTargetPlayer(
            GameState state, PlayerKnowledgeTracker knowledge, int viewerPlayerId, string prompt, IList<int> candidatePlayerIds)
        {
            var context = Build(state, knowledge, viewerPlayerId, AIDecisionStage.TargetPlayer, null, null, false);
            context.TargetRequest = new TargetPlayerRequest(prompt, candidatePlayerIds);
            return context;
        }

        public static PlayerObservationContext CreateHandCard(
            GameState state, PlayerKnowledgeTracker knowledge, int viewerPlayerId, string prompt, IList<int> candidateCardIds, bool allowSkip)
        {
            var context = Build(state, knowledge, viewerPlayerId, AIDecisionStage.HandCard, candidateCardIds, null, allowSkip);
            var tokens = new List<int>(candidateCardIds != null ? candidateCardIds.Count : 0);
            if (candidateCardIds != null)
                for (int i = 0; i < candidateCardIds.Count; i++)
                    if (context.TryGetTokenForInstance(candidateCardIds[i], out int token)) tokens.Add(token);
            context.HandRequest = new HandCardRequest(prompt, tokens, allowSkip);
            return context;
        }

        public static PlayerObservationContext CreateZoneCard(
            GameState state, PlayerKnowledgeTracker knowledge, int viewerPlayerId, ZonePickContext zoneContext, bool allowSkip)
        {
            var context = Build(state, knowledge, viewerPlayerId, AIDecisionStage.ZoneCard, null, zoneContext, allowSkip);
            var options = new List<ObservedChoiceOption>();
            if (zoneContext != null && zoneContext.Options != null)
            {
                for (int i = 0; i < zoneContext.Options.Count; i++)
                {
                    var option = zoneContext.Options[i];
                    if (!context.TryGetTokenForInstance(option.CardInstanceId, out int token)) continue;
                    options.Add(new ObservedChoiceOption(token, option.KnownTypeForViewer, option.OwnerPlayerId, option.SlotIndex, option.IsFaceUp));
                }
            }
            context.ZoneRequest = new ZoneCardRequest(zoneContext != null ? zoneContext.Prompt : string.Empty,
                zoneContext != null ? zoneContext.Kind : ZonePickKind.PreservationSlot, options, allowSkip);
            return context;
        }

        public static PlayerObservationContext CreateAlienBluff(
            GameState state, PlayerKnowledgeTracker knowledge, int viewerPlayerId, int topStudentUserId)
        {
            var context = Build(state, knowledge, viewerPlayerId, AIDecisionStage.AlienBluff, null, null, false);
            context.BluffRequest = new AlienBluffRequest(topStudentUserId);
            return context;
        }

        private static PlayerObservationContext Build(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            int viewerPlayerId,
            AIDecisionStage stage,
            IList<int> handCandidates,
            ZonePickContext zoneContext,
            bool allowSkip)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (knowledge == null) throw new ArgumentNullException(nameof(knowledge));
            int seatCount = state.SeatCount;
            if (viewerPlayerId < 0 || viewerPlayerId >= seatCount) throw new ArgumentOutOfRangeException(nameof(viewerPlayerId));

            var tokenMap = new Dictionary<int, int>();
            int nextToken = 1;
            int GetToken(int cardInstanceId)
            {
                if (tokenMap.TryGetValue(cardInstanceId, out int existing)) return existing;
                int token = nextToken++;
                tokenMap.Add(cardInstanceId, token);
                return token;
            }

            if (handCandidates != null)
                for (int i = 0; i < handCandidates.Count; i++) GetToken(handCandidates[i]);
            if (zoneContext != null && zoneContext.Options != null)
                for (int i = 0; i < zoneContext.Options.Count; i++) GetToken(zoneContext.Options[i].CardInstanceId);

            var ownHand = new List<ObservedCard>();
            var ownHandCards = state.Players[viewerPlayerId].Hand;
            for (int i = 0; i < ownHandCards.Count; i++)
            {
                var card = ownHandCards[i];
                int token = tokenMap.TryGetValue(card.InstanceId, out int candidateToken) ? candidateToken : -1;
                ownHand.Add(new ObservedCard(token, card.Type, viewerPlayerId, i, CardZone.Hand,
                    hasTriggeredInfection: false, isExposedPrisoner: knowledge.IsOwnPrisonerExposed(viewerPlayerId, card)));
            }

            var players = new List<ObservedPlayer>(seatCount);
            for (int playerId = 0; playerId < seatCount; playerId++)
            {
                var seat = state.Players[playerId];
                var faceUp = new List<ObservedCard>();
                for (int i = 0; i < seat.FaceUpCards.Count; i++)
                    faceUp.Add(new ObservedCard(-1, seat.FaceUpCards[i].Type, playerId, i, CardZone.FaceUp,
                        seat.FaceUpCards[i].HasTriggeredInfection));

                var known = new List<ObservedCard>();
                if (playerId != viewerPlayerId)
                    for (int i = 0; i < seat.Hand.Count; i++)
                        AddKnownCard(knowledge, viewerPlayerId, seat.Hand[i], playerId, i, CardZone.Hand, known);
                for (int i = 0; i < seat.DoubtCards.Count; i++)
                    AddKnownCard(knowledge, viewerPlayerId, seat.DoubtCards[i], playerId, i, CardZone.Doubt, known);

                var unlocated = playerId == viewerPlayerId ? knowledge.GetUnlocatedKnownCardTypes(viewerPlayerId) : Array.Empty<CardType>();
                players.Add(new ObservedPlayer(playerId, seat.Hand.Count, seat.DoubtCards.Count, faceUp, known,
                    seat.SeatName, unlocated, seat.Personality));
            }

            var preservation = new List<ObservedCard>();
            for (int i = 0; i < state.PreservationZone.Count; i++)
            {
                var card = state.PreservationZone[i];
                CardType? knownType = knowledge.TryGetLocatedKnownType(viewerPlayerId, card.InstanceId, out var type)
                    ? type : (CardType?)null;
                preservation.Add(new ObservedCard(-1, knownType, -1, i, CardZone.Preservation));
            }

            var history = new List<ObservedPublicAction>();
            if (state.PublicActionHistory != null)
                for (int i = 0; i < state.PublicActionHistory.Count; i++)
                {
                    var item = state.PublicActionHistory[i];
                    history.Add(new ObservedPublicAction(item.TurnCount, item.ActorPlayerId, item.TargetPlayerId,
                        item.HasPublicCardType ? (CardType?)item.PublicCardType : null, item.ActionType));
                }

            var checks = new List<ObservedTopStudentCheck>();
            foreach (var item in knowledge.GetTopStudentChecks(viewerPlayerId))
                checks.Add(new ObservedTopStudentCheck(item.TurnCount, item.UserPlayerId, item.RespondingPlayerIds,
                    item.NonRespondingPlayerIds, item.LockedNonRespondingPlayerIds));

            var choices = new List<ObservedChoiceOption>();
            if (zoneContext != null && zoneContext.Options != null)
            {
                for (int i = 0; i < zoneContext.Options.Count; i++)
                {
                    var option = zoneContext.Options[i];
                    choices.Add(new ObservedChoiceOption(GetToken(option.CardInstanceId), option.KnownTypeForViewer,
                        option.OwnerPlayerId, option.SlotIndex, option.IsFaceUp));
                }
            }
            else if (handCandidates != null)
            {
                for (int i = 0; i < handCandidates.Count; i++)
                {
                    var card = state.Players[viewerPlayerId].FindHandCard(handCandidates[i]);
                    if (card == null) continue;
                    int slotIndex = ownHandCards.IndexOf(card);
                    choices.Add(new ObservedChoiceOption(GetToken(card.InstanceId), card.Type, viewerPlayerId, slotIndex, false));
                }
            }

            var observation = new PlayerObservation(viewerPlayerId, state.CurrentTurnPlayerId, state.TurnCount,
                state.PreservationThreshold, stage, ownHand, players, preservation, history, checks, choices,
                allowSkip, state.MaxTurnLimit, knowledge.GetActiveTopStudentResponders(viewerPlayerId),
                state.ConfiguredDeckTypes?.Length > 0 ? state.ConfiguredDeckTypes : null);
            return new PlayerObservationContext(observation, tokenMap);
        }

        private static void AddKnownCard(
            PlayerKnowledgeTracker knowledge, int viewerPlayerId, CardInstance card, int ownerPlayerId, int slotIndex,
            CardZone zone, List<ObservedCard> destination)
        {
            if (knowledge.TryGetLocatedKnownType(viewerPlayerId, card.InstanceId, out var knownType))
                destination.Add(new ObservedCard(-1, knownType, ownerPlayerId, slotIndex, zone));
        }
    }
}
