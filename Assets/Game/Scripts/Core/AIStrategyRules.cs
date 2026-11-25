using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    internal static class AIStrategyRules
    {
        internal static int OutcomeReward(EndgameResult result, int playerId, bool bonusStudentWins = false)
        {
            if (!result.IsWinner(playerId)) return 0;
            return bonusStudentWins && result.Outcome == EndgameOutcomeType.StudentWin ? 2 : 1;
        }

        internal static int DoubtEvidence(PlayerObservation observation, ObservedPlayer player)
        {
            if (player == null || player.PlayerId == observation.ViewerPlayerId || player.HandCount <= 0)
                return 0;

            int prisonerCopies = observation.DeckTypes.Count(type => type == CardType.Prisoner);
            if (prisonerCopies == 0) return 0;
            var knownHand = player.KnownCards.Where(card => card.Zone == CardZone.Hand && card.Type.HasValue);
            if (knownHand.Any(card => card.Type == CardType.Prisoner)) return 2;
            if (knownHand.Count() >= player.HandCount) return 0;
            if (AIMultiSeatTactics.DeducesOnlyPrisonerSeat(observation, player)) return 2;
            if (!observation.DeckTypes.Contains(CardType.TopStudent)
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

        internal static bool IsInvestigationCard(CardType? type) =>
            type == CardType.TopStudent || type == CardType.Discipline;

        internal static bool CanUseFaceUpSkill(PlayerObservation observation, CardType type)
        {
            // 这里只排除从当前观察就能确定无效的正面行动；不改变规则允许的动作。
            switch (type)
            {
                case CardType.President:
                case CardType.Alien:
                case CardType.Prisoner:
                    return false;
                case CardType.Monitor:
                case CardType.YoungLady:
                case CardType.News:
                    return observation.Players.Any(player => player.PlayerId != observation.ViewerPlayerId && player.HandCount > 1);
                case CardType.TopStudent:
                    return observation.Players.Any(player => player.PlayerId != observation.ViewerPlayerId && player.HandCount > 0)
                        && observation.DeckTypes.Any(card => card == CardType.Prisoner || card == CardType.Alien);
                case CardType.Book:
                    return observation.PreservationCards.Any(card => !card.Type.HasValue);
                case CardType.Discipline:
                    return observation.Players.Any(player => player.PlayerId != observation.ViewerPlayerId
                        && player.KnownCards.Count(card => card.Zone == CardZone.Hand && card.Type.HasValue) < player.HandCount);
                case CardType.HealthCare:
                    return observation.Players.Any(player => player.PlayerId != observation.ViewerPlayerId
                        && player.FaceUpCards.Any(card => card.Type.HasValue && card.Type != CardType.HealthCare));
                case CardType.HomeGoer:
                    return observation.PreservationCards.Count > 0;
                case CardType.Accomplice:
                    return observation.Players.Count > 1 && observation.Players.Any(player => player.DoubtCount > 0);
                case CardType.InfectedPerson:
                    // 只剩一张底牌后不再有回合；现在为空的调和区也可能在下回合前补牌。
                    return observation.OwnHand.Count > 2
                        && observation.TurnCount + observation.Players.Count < observation.MaxTurnLimit
                        && (observation.PreservationCards.Count > 0 || observation.Players.Any(player =>
                            player.PlayerId != observation.ViewerPlayerId && player.HandCount > 1));
                default:
                    return false;
            }
        }

        internal static bool IsLockedNonResponder(PlayerObservation observation, ObservedPlayer player) =>
            player.HandCount == 1 && observation.TopStudentChecks.Any(check => check.UserPlayerId == observation.ViewerPlayerId
                && check.LockedNonResponderPlayerIds.Contains(player.PlayerId));

        internal static double DisciplineTargetValue(PlayerObservation observation, ObservedPlayer player)
        {
            if (player == null || player.PlayerId == observation.ViewerPlayerId || player.HandCount == 0
                || IsLockedNonResponder(observation, player)) return 0;
            int knownHand = player.KnownCards.Count(card => card.Zone == CardZone.Hand && card.Type.HasValue);
            int unknown = player.HandCount - knownHand;
            if (unknown <= 0) return 0;

            // 锁定底牌没有后续主动换牌的风险，查到的信息更容易兑现。
            double stability = player.HandCount == 1 ? 1.3 : 0;
            double corroboration = DoubtEvidence(observation, player) == 1 ? 2.5 : 0;
            return 1 + Math.Min(1.0, unknown * 0.18) + stability + corroboration;
        }

        internal static double InvestigationPriority(PlayerObservation observation, ObservedCard played)
        {
            if (!IsInvestigationCard(played.Type) || observation.OwnHand.Count <= 2
                || observation.TurnCount + observation.Players.Count >= observation.MaxTurnLimit
                || !CouldMeetPreservationThreshold(observation)) return 0;

            int copies = observation.DeckTypes.Count(type => type == CardType.Prisoner);
            int inOwnHand = observation.OwnHand.Count(card => card.Type == CardType.Prisoner);
            int knownSafe = observation.PreservationCards.Count(card => card.Type == CardType.Prisoner);
            if (copies <= inOwnHand + knownSafe) return 0;
            // 查完至少还能留一张学生底牌，以及另打一张正点数牌去调和或指认。
            int remainingStudents = 0, remainingPositiveCards = 0;
            foreach (var card in observation.OwnHand)
            {
                if (card.SelectionToken == played.SelectionToken || !card.Type.HasValue) continue;
                if (CardSpec.Get(card.Type.Value).Faction == Faction.Student) remainingStudents++;
                if (card.Value.GetValueOrDefault() > 0) remainingPositiveCards++;
            }
            if (remainingStudents == 0 || remainingPositiveCards < 2) return 0;

            var others = observation.Players.Where(player => player.PlayerId != observation.ViewerPlayerId).ToList();
            int located = 0;
            bool hasWeakLead = false;
            foreach (var player in others)
            {
                int evidence = DoubtEvidence(observation, player);
                if (evidence == 2)
                    located += Math.Max(1, player.KnownCards.Count(card => card.Zone == CardZone.Hand && card.Type == CardType.Prisoner));
                if (evidence == 1) hasWeakLead = true;
            }
            if (copies <= inOwnHand + knownSafe + located) return 0;

            double bestTarget = others.Select(player => DisciplineTargetValue(observation, player)).DefaultIfEmpty(0).Max();
            if (bestTarget <= 0) return 0;
            if (played.Type == CardType.TopStudent) return hasWeakLead ? 0.20 : 1.0;
            return hasWeakLead ? 1.0 : Math.Min(0.94, 0.66 + bestTarget * 0.08);
        }

        internal static bool SupportsStandardSimulation(PlayerObservation observation)
        {
            if (observation == null || !MatchRulePreset.IsSupported(observation.Players.Count)) return false;
            int seatCount = observation.Players.Count;
            if (!observation.Players.Select(player => player.PlayerId).OrderBy(id => id)
                .SequenceEqual(Enumerable.Range(0, seatCount))) return false;
            var expectedDeck = MatchRulePreset.ForPlayerCount(seatCount).DeckTypes;
            return ReferenceEquals(observation.DeckTypes, expectedDeck)
                || observation.DeckTypes.OrderBy(type => type).SequenceEqual(expectedDeck.OrderBy(type => type));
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
