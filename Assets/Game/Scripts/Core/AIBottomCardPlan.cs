using System;
using System.Linq;

namespace ColdHer.Core
{
    // 每次用自己的新观察重算。牌的引用、像哪个阵营都不传给其他座位或写入存档。
    internal readonly struct AIBottomCardPlan
    {
        internal readonly ObservedCard Card;
        internal readonly Faction Goal;
        internal readonly double HarmonyBeforeOwnInvestment;
        internal readonly bool HarmonyReady;

        private AIBottomCardPlan(ObservedCard card, double harmony, int threshold)
        {
            Card = card;
            Goal = card?.Type is CardType type ? CardSpec.Get(type).Faction : Faction.HomeGoer;
            HarmonyBeforeOwnInvestment = harmony;
            HarmonyReady = harmony >= threshold;
        }

        internal static AIBottomCardPlan Create(PlayerObservation observation, bool bonusStudentWins)
        {
            if (observation == null) return default;
            double unknown = AIStrategyRules.EstimateUnknownCardValue(observation);
            double harmony = AICardEvaluations.EstimateBeforeOwnInvestment(observation, unknown);
            int threshold = observation.PreservationThreshold;
            var hand = observation.OwnHand;
            if (hand.Count <= 1) return new AIBottomCardPlan(hand.FirstOrDefault(), harmony, threshold);
            var prisoner = hand.FirstOrDefault(card => card.Type == CardType.Prisoner);
            bool canTransferPrisoner = observation.DecisionStage == AIDecisionStage.HandCard && prisoner?.SelectionToken >= 0
                || hand.Any(card => card.Type.HasValue && (card.Type == CardType.Monitor || card.Type == CardType.YoungLady
                        || card.Type == CardType.News || card.Type == CardType.HomeGoer)
                    && AIStrategyRules.CanUseFaceUpSkill(observation, card.Type.Value));
            if (prisoner != null && !canTransferPrisoner) return new AIBottomCardPlan(prisoner, harmony, threshold);

            int infections = hand.Count(card => card.Type == CardType.InfectedPerson);
            bool studentReachable = harmony >= threshold || harmony + AICardEvaluations.OwnInvestment(observation, infections) >= threshold;
            double mine = 0, otherMax = 0, otherMin = double.PositiveInfinity;
            if (prisoner != null || hand.Any(card => card.Type == CardType.Alien))
                foreach (var seat in observation.Players)
                {
                    double doubt = DoubtTotal(seat, unknown);
                    if (seat.PlayerId == observation.ViewerPlayerId) mine = doubt;
                    else { otherMax = Math.Max(otherMax, doubt); otherMin = Math.Min(otherMin, doubt); }
                }
            bool likelyJailed = mine >= otherMax && mine > otherMin;
            bool canMoveDoubtToSelf = !likelyJailed && hand.Any(card => card.Type == CardType.Alien)
                && hand.Any(card => card.Type == CardType.Accomplice)
                && CanMoveKnownDoubtToSelf(observation, mine, unknown);
            ObservedCard intended = null;
            double best = double.NegativeInfinity, bestCost = double.PositiveInfinity;
            foreach (var card in hand)
            {
                if (!card.Type.HasValue) continue;
                double score = Score(CardSpec.Get(card.Type.Value).Faction);
                double cost = card.Value.GetValueOrDefault() + SkillSpentValue(card.Type.Value);
                if (score < best || score == best && (cost > bestCost
                    || cost == bestCost && card.SlotIndex >= intended.SlotIndex)) continue;
                intended = card;
                best = score;
                bestCost = cost;
            }
            return new AIBottomCardPlan(intended, harmony, threshold);

            double Score(Faction faction)
            {
                switch (faction)
                {
                    case Faction.Student:
                        // 加权只是评估选项，不是阵营硬锁。失分时仍保留只有学生的合法退路。
                        return (harmony >= threshold ? .84 : studentReachable ? .72 : .36) * (bonusStudentWins ? 2 : 1);
                    case Faction.Infected: return studentReachable ? .20 : .92;
                    case Faction.Alien: return likelyJailed || canMoveDoubtToSelf ? .97 : .22;
                    case Faction.Criminal: return likelyJailed ? .19 : .77;
                    case Faction.Accomplice: return .45;
                    default: return studentReachable ? .26 : .40;
                }
            }
        }

        internal bool Retains(ObservedCard card) => card != null && ReferenceEquals(card, Card);

        internal double HandChoiceBonus(int token) =>
            token >= 0 && Card?.SelectionToken == token ? -.40 : 0;

        internal double InvestigationBonus(PlayerObservation observation, ObservedCard card)
        {
            if (Goal != Faction.Student) return 0;
            double usefulness = AIStrategyRules.InvestigationPriority(observation, card);
            return usefulness * (HarmonyReady ? .58 : .35);
        }

        internal double TargetBonus(PlayerObservation observation, ObservedPlayer target, string prompt)
        {
            if (target == null) return 0;
            if (Goal == Faction.Alien && prompt.StartsWith("【共犯】", StringComparison.Ordinal))
                return target.PlayerId == observation.ViewerPlayerId ? .4 : -.15;
            if (target.PlayerId == observation.ViewerPlayerId) return 0;
            if (prompt.StartsWith("【风纪委员】", StringComparison.Ordinal))
                return Math.Min(.4, (Goal == Faction.Student ? .10 : .04)
                    * AIStrategyRules.DisciplineTargetValue(observation, target));
            int evidence = AIStrategyRules.DoubtEvidence(observation, target);
            return Goal == Faction.Student ? .08 * evidence
                : (Goal == Faction.Criminal || Goal == Faction.Accomplice) ? -.08 * evidence
                : Goal == Faction.Infected ? .025 * Math.Min(4, Math.Max(0, target.HandCount - 1)) : 0;
        }

        internal double ZoneBonus(PlayerObservation observation, ZonePickKind kind, ObservedChoiceOption option)
        {
            int points = option.KnownType is CardType type ? CardSpec.Get(type).Value : 0;
            if (kind == ZonePickKind.AnyDoubtCard && Goal == Faction.Alien)
                return option.OwnerPlayerId == observation.ViewerPlayerId ? -.30 : .10 * points;
            if (kind != ZonePickKind.PreservationSlot) return 0;
            return Goal == Faction.Student ? -.09 * points : Goal == Faction.Infected ? .09 * points : 0;
        }

        private static double DoubtTotal(ObservedPlayer seat, double unknown)
        {
            int known = 0, points = 0;
            foreach (var card in seat.KnownCards)
            {
                if (card.Zone != CardZone.Doubt || !card.Value.HasValue) continue;
                known++;
                points += card.Value.Value;
            }
            return Math.Max(0, points + Math.Max(0, seat.DoubtCount - known) * unknown);
        }

        private static bool CanMoveKnownDoubtToSelf(PlayerObservation observation, double ownDoubt, double unknown)
        {
            var others = observation.Players.Where(seat => seat.PlayerId != observation.ViewerPlayerId).ToArray();
            foreach (var source in others)
                foreach (var card in source.KnownCards)
                {
                    int points = card.Value.GetValueOrDefault();
                    if (card.Zone != CardZone.Doubt || points <= 0) continue;
                    double after = ownDoubt + points;
                    double high = 0, low = double.PositiveInfinity;
                    foreach (var seat in others)
                    {
                        double left = Math.Max(0, DoubtTotal(seat, unknown) - (seat == source ? points : 0));
                        high = Math.Max(high, left);
                        low = Math.Min(low, left);
                    }
                    if (after >= high && after > low) return true;
                }
            return false;
        }

        private static double SkillSpentValue(CardType type) =>
            type == CardType.HealthCare ? 2.5 : AIStrategyRules.IsInvestigationCard(type) ? 1.5
            : type == CardType.Monitor || type == CardType.YoungLady ? .8 : 0;
    }
}
