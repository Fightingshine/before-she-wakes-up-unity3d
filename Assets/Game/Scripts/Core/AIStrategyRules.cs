using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    internal static class AIStrategyRules
    {
        internal static int OutcomeReward(EndgameResult result, int playerId)
        {
            if (!result.IsWinner(playerId)) return 0;
            return result.Outcome == EndgameOutcomeType.StudentWin ? 2 : 1;
        }

        internal static int DoubtEvidence(PlayerObservation observation, ObservedPlayer player)
        {
            if (player == null || player.PlayerId == observation.ViewerPlayerId || player.HandCount <= 0)
                return 0;

            int prisonerCopies = observation.DeckTypes.Count(type => type == CardType.Prisoner);
            if (prisonerCopies == 0) return 0;
            var knownHand = player.KnownCards.Where(card => card.Zone == CardZone.Hand && card.Type.HasValue);
            if (knownHand.Any(card => card.Type == CardType.Prisoner)) return 2;
            if (knownHand.Count() >= player.HandCount || !observation.DeckTypes.Contains(CardType.TopStudent)
                || !observation.ActiveTopStudentResponders.Contains(player.PlayerId)) return 0;
            int checkTurn = LatestPrivateCheckTurn(observation);
            if (observation.PublicHistory.Any(action => action.TurnCount > checkTurn
                && action.ActorPlayerId == player.PlayerId && IsPublicAlienPlay(action))) return 0;
            int knownElsewhere = observation.OwnHand.Count(card => card.Type == CardType.Prisoner)
                + observation.PreservationCards.Count(card => card.Type == CardType.Prisoner)
                + observation.Players.Where(other => other.PlayerId != player.PlayerId)
                    .Sum(other => other.KnownCards.Count(card => card.Zone == CardZone.Hand && card.Type == CardType.Prisoner));
            if (knownElsewhere >= prisonerCopies) return 0;

            int alienCopies = observation.DeckTypes.Count(type => type == CardType.Alien);
            var currentResponders = ConstrainedTopStudentResponders(observation);
            if (currentResponders.Contains(player.PlayerId))
            {
                if (alienCopies == 0) return 2;
                if (prisonerCopies == 1 && alienCopies == 1 && currentResponders.Count == 2)
                {
                    if (HasLocatedAlien(player)) return 0;
                    if (observation.Players.Any(other => other.PlayerId != player.PlayerId
                        && currentResponders.Contains(other.PlayerId) && HasLocatedAlien(other))) return 2;
                }
            }
            return 1;
        }

        internal static IReadOnlyList<int> ConstrainedTopStudentResponders(PlayerObservation observation)
        {
            if (observation.ActiveTopStudentResponders.Count == 0
                || !observation.DeckTypes.Contains(CardType.TopStudent)) return Array.Empty<int>();
            int checkTurn = LatestPrivateCheckTurn(observation);
            // 暗打不会移走犯人，但是可能让当初伪装的外星人离手。此时只能保留弱嫌疑。
            var uncertain = new HashSet<int>(observation.PublicHistory.Where(action => action.TurnCount > checkTurn
                && (action.ActionType == PlayActionType.Preservation || action.ActionType == PlayActionType.Doubt
                    || IsPublicAlienPlay(action))).Select(action => action.ActorPlayerId));
            return observation.ActiveTopStudentResponders.Where(id => !uncertain.Contains(id)).ToList();
        }

        private static int LatestPrivateCheckTurn(PlayerObservation observation) =>
            observation.TopStudentChecks.LastOrDefault(check => check.UserPlayerId == observation.ViewerPlayerId)?.TurnCount
                ?? observation.TurnCount;

        private static bool IsPublicAlienPlay(ObservedPublicAction action) =>
            action.ActionType == PlayActionType.FaceUpSkill && action.PublicCardType == CardType.Alien;

        private static bool HasLocatedAlien(ObservedPlayer player) =>
            player.KnownCards.Any(card => card.Zone == CardZone.Hand && card.Type == CardType.Alien);

        internal static bool SupportsStandardSimulation(PlayerObservation observation)
        {
            if (observation == null || observation.Players.Count != GameState.PlayerCount
                || !observation.Players.Select(player => player.PlayerId).OrderBy(id => id)
                    .SequenceEqual(Enumerable.Range(0, GameState.PlayerCount))) return false;
            return ReferenceEquals(observation.DeckTypes, CardSpec.StandardDeckTypes)
                || observation.DeckTypes.OrderBy(type => type).SequenceEqual(CardSpec.StandardDeckTypes.OrderBy(type => type));
        }

        internal static bool CouldMeetPreservationThreshold(PlayerObservation observation)
        {
            int upperBound = observation.DeckTypes.Sum(type => Math.Max(0, CardSpec.Get(type).Value));
            upperBound -= observation.Players.SelectMany(player => player.KnownCards)
                .Where(card => card.Zone == CardZone.Doubt).Sum(card => Math.Max(0, card.Value.GetValueOrDefault()));
            return upperBound >= observation.PreservationThreshold;
        }

        internal static double EstimateUnknownCardValue(PlayerObservation observation)
        {
            int unknownCount = observation.DeckTypes.Count;
            int unknownValue = observation.DeckTypes.Sum(type => CardSpec.Get(type).Value);
            var knownCards = observation.OwnHand.Concat(observation.PreservationCards)
                .Concat(observation.Players.SelectMany(player => player.FaceUpCards.Concat(player.KnownCards)));
            foreach (var card in knownCards)
            {
                if (!card.Value.HasValue) continue;
                unknownCount--;
                unknownValue -= card.Value.Value;
            }
            return unknownCount > 0 ? (double)unknownValue / unknownCount : 0;
        }
    }
}
