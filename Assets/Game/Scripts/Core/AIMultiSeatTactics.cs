using System;
using System.Linq;

namespace ColdHer.Core
{
    internal static class AIMultiSeatTactics
    {
        internal static bool Applies(PlayerObservation observation) =>
            observation != null && (observation.PlayerCount == 3 || observation.PlayerCount == 5 || observation.PlayerCount == 6);

        internal static bool IsTransferSkill(CardType? type) =>
            type == CardType.Monitor || type == CardType.News || type == CardType.YoungLady;

        internal static bool HasExposedPrisoner(PlayerObservation observation) =>
            Applies(observation) && observation.OwnHand.Any(card => card.IsExposedPrisoner);

        internal static bool HasLikelyRecipientNextTurn(PlayerObservation observation) =>
            observation.Players.Any(seat => seat.PlayerId != observation.ViewerPlayerId && seat.HandCount >= 3);

        internal static bool InterchangeableStudentBottomsOnDoubt(PlayerObservation observation, AIBottomCardPlan plan) =>
            Applies(observation) && plan.Goal == Faction.Student && observation.OwnHand.Count == 2
            && observation.OwnHand.All(card => card.Type.HasValue && CardSpec.Get(card.Type.Value).Faction == Faction.Student);

        internal static bool ShouldTransferNow(PlayerObservation observation) =>
            HasExposedPrisoner(observation) && observation.OwnHand.Count > 1
            && observation.OwnHand.Any(card => card.SelectionToken >= 0 && IsTransferSkill(card.Type)
                && AIStrategyRules.CanUseFaceUpSkill(observation, card.Type.Value));

        internal static int? PreferredTransferToken(PlayerObservation observation, HandCardRequest request)
        {
            if (!HasExposedPrisoner(observation) || request == null
                || !(request.Prompt.StartsWith("【班长】", StringComparison.Ordinal)
                    || request.Prompt.StartsWith("【新闻部】", StringComparison.Ordinal)
                    || request.Prompt.StartsWith("【大小姐】", StringComparison.Ordinal))) return null;
            return observation.OwnHand.FirstOrDefault(card => card.IsExposedPrisoner && card.SelectionToken >= 0
                && request.CandidateTokens.Contains(card.SelectionToken))?.SelectionToken;
        }

        internal static bool CanPlanFaceUp(PlayerObservation observation, CardType type)
        {
            if (!AIStrategyRules.CanUseFaceUpSkill(observation, type)) return false;
            if (!Applies(observation)) return true;
            if (type != CardType.TopStudent && type != CardType.Discipline && type != CardType.Book) return true;
            return observation.OwnHand.Count > 2
                && AICardEvaluations.TurnsAvailable(observation, observation.ViewerPlayerId) > 1;
        }

        // 犯人不能投入怀疑区；需排除自己、所有调和槽及其他手牌，才算找到了唯一去向。
        internal static bool DeducesOnlyPrisonerSeat(PlayerObservation observation, ObservedPlayer target)
        {
            if (observation.PlayerCount != 3 || observation.DeckTypes.Count(type => type == CardType.Prisoner) != 1
                || observation.OwnHand.Any(card => card.Type == CardType.Prisoner)
                || AIStrategyRules.IsLockedNonResponder(observation, target)
                || observation.PreservationCards.Any(card => !card.Type.HasValue || card.Type == CardType.Prisoner))
                return false;
            int slots = observation.PreservationCards.Count;
            foreach (var seat in observation.Players)
            {
                slots += seat.HandCount + seat.DoubtCount + seat.FaceUpCards.Count;
                if (seat.FaceUpCards.Any(card => card.Type == CardType.Prisoner)) return false;
                if (seat.PlayerId == observation.ViewerPlayerId || seat.PlayerId == target.PlayerId) continue;
                int known = 0;
                foreach (var card in seat.KnownCards)
                {
                    if (card.Zone != CardZone.Hand || !card.Type.HasValue) continue;
                    if (card.Type == CardType.Prisoner) return false;
                    known++;
                }
                if (known != seat.HandCount && !AIStrategyRules.IsLockedNonResponder(observation, seat)) return false;
            }
            return slots == observation.DeckTypes.Count;
        }

        internal static double AdjustProjectedHarmony(PlayerObservation observation, double current, double forecast)
        {
            if (observation.PlayerCount != 5 && observation.PlayerCount != 6) return forecast;
            // 六人每人可出的牌更少，尚未发生的正投入只按一半计，不打折已入区的点。
            if (observation.PlayerCount == 6) return forecast - Math.Max(0, forecast - current) * .50;
            // 五人则仅对预期的未来投入预留最多一张一分牌的余地。
            return forecast - Math.Min(1, Math.Max(0, forecast - current) * .20);
        }

        internal static double DoubtBonus(PlayerObservation observation, ObservedPlayer target, int points,
            AIBottomCardPlan plan, double unknownValue)
        {
            if (plan.Goal != Faction.Student || !plan.HarmonyReady || points <= 0) return 0;
            if (!Applies(observation)) return .12;
            if (AIStrategyRules.DoubtEvidence(observation, target) < 2) return 0;

            double Estimate(ObservedPlayer seat)
            {
                int known = 0, value = 0;
                foreach (var card in seat.KnownCards)
                    if (card.Zone == CardZone.Doubt && card.Value.HasValue)
                    {
                        known++;
                        value += card.Value.Value;
                    }
                return value + Math.Max(0, seat.DoubtCount - known) * unknownValue;
            }

            double high = 0, low = double.PositiveInfinity;
            foreach (var seat in observation.Players)
            {
                if (seat.PlayerId == target.PlayerId) continue;
                double doubt = Math.Max(0, Estimate(seat));
                high = Math.Max(high, doubt);
                low = Math.Min(low, doubt);
            }
            double current = Estimate(target);
            double after = Math.Max(0, current + points);
            if (after < high || after <= low) return 0;
            bool alreadyJailed = Math.Max(0, current) >= high && Math.Max(0, current) > low;
            if (alreadyJailed) return 0;
            int needed = Math.Max(1, high == low ? (int)Math.Floor(high - current) + 1 : (int)Math.Ceiling(high - current));
            return .27 - Math.Min(.15, Math.Max(0, points - needed) * .06);
        }
    }
}
