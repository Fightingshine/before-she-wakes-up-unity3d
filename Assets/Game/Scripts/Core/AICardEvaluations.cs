using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    // 只接收玩家观察。点数预测、技能偏好同时用于搜索和没有模拟器的回退策略。
    internal static class AICardEvaluations
    {
        internal enum InfectionPlan { None, Keep, BuildHarmony, Play }

        internal readonly struct TurnPriorities
        {
            internal readonly InfectionPlan Infection;
            internal readonly bool BookReadingUseful;
            private readonly double healthCareBonus;

            internal TurnPriorities(InfectionPlan infection, bool bookReadingUseful, double healthCareBonus)
            {
                Infection = infection;
                BookReadingUseful = bookReadingUseful;
                this.healthCareBonus = healthCareBonus;
            }

            internal double Bonus(ObservedCard card, PlayActionType action)
            {
                double score = 0;
                if (Infection == InfectionPlan.Keep && card.Type != CardType.InfectedPerson) score += .55;
                if (Infection == InfectionPlan.Play && card.Type == CardType.InfectedPerson
                    && action != PlayActionType.Doubt)
                    score += action == PlayActionType.FaceUpSkill ? .65 : .5;
                if (Infection == InfectionPlan.BuildHarmony && action == PlayActionType.Preservation
                    && card.Value.GetValueOrDefault() > 0) score += .28;
                if (card.Type == CardType.Book && !BookReadingUseful && action != PlayActionType.FaceUpSkill) score += .18;
                if (card.Type == CardType.HealthCare && action == PlayActionType.FaceUpSkill) score += healthCareBonus;
                return score;
            }
        }

        internal static TurnPriorities ForTurn(PlayerObservation observation, AIBottomCardPlan plan)
        {
            int infectionCount = 0;
            bool hasBook = false, hasHealthCare = false;
            foreach (var card in observation.OwnHand)
            {
                if (card.Type == CardType.InfectedPerson) infectionCount++;
                if (card.Type == CardType.Book) hasBook = true;
                if (card.Type == CardType.HealthCare) hasHealthCare = true;
            }

            double noMoreOwnPoints = plan.HarmonyBeforeOwnInvestment;

            var infection = InfectionPlan.None;
            if (infectionCount > 0)
            {
                double projected = noMoreOwnPoints + OwnInvestment(observation, reservedActions: infectionCount);
                infection = plan.Goal == Faction.Infected ? InfectionPlan.Keep
                    : noMoreOwnPoints >= observation.PreservationThreshold ? InfectionPlan.Play
                    : plan.Goal == Faction.Student && projected >= observation.PreservationThreshold
                        ? InfectionPlan.BuildHarmony : InfectionPlan.None;
            }

            bool read = hasBook && plan.Goal == Faction.Student && observation.OwnHand.Count > 2 && HasNextTurn(observation)
                && ReadingCouldChangeHarmony(observation, noMoreOwnPoints);
            double healthCare = 0;
            if (hasHealthCare && HasNextTurn(observation))
            {
                double value = BestHealthCarePickup(observation, plan);
                if (value >= 1.25) healthCare = Math.Min(.55, .21 + .13 * value);
            }
            return new TurnPriorities(infection, read, healthCare);
        }

        private static bool ReadingCouldChangeHarmony(PlayerObservation observation, double estimate)
        {
            int count = observation.PreservationCards.Count(card => !card.Type.HasValue);
            if (count == 0) return false;
            // 若余牌足以推定所有未知槽的合计，即使未翻明也不需要查阅。
            var remaining = UnseenTypes(observation);
            if (remaining.Count < count) return false;
            var values = remaining.Select(type => CardSpec.Get(type).Value).OrderBy(value => value).ToArray();
            int low = values.Take(count).Sum(), high = values.Skip(values.Length - count).Sum();
            double other = estimate - AIStrategyRules.EstimateUnknownCardValue(observation) * count;
            return low != high && other + low < observation.PreservationThreshold
                && other + high >= observation.PreservationThreshold;
        }

        private static List<CardType> UnseenTypes(PlayerObservation observation)
        {
            var remaining = observation.DeckTypes.ToList();
            foreach (var card in observation.OwnHand.Concat(observation.PreservationCards)
                .Concat(observation.Players.SelectMany(player => player.FaceUpCards.Concat(player.KnownCards))))
                if (card.Type.HasValue) remaining.Remove(card.Type.Value);
            return remaining;
        }

        internal static double EstimateBeforeOwnInvestment(PlayerObservation observation, double unknownValue)
        {
            double total = 0;
            foreach (var card in observation.PreservationCards) total += card.Value ?? unknownValue;
            double current = total;

            foreach (var seat in observation.Players)
            {
                if (seat.PlayerId == observation.ViewerPlayerId || seat.HandCount <= 1) continue;
                int remainingPlays = Math.Min(seat.HandCount - 1, TurnsAvailable(observation, seat.PlayerId));
                if (remainingPlays == 0) continue;
                int knownCount = 0, knownValue = 0;
                foreach (var card in seat.KnownCards)
                {
                    if (card.Zone != CardZone.Hand || !card.Value.HasValue) continue;
                    knownCount++;
                    knownValue += card.Value.Value;
                }

                // 别把剩余手牌都当成调和投入。用历史行动更新一个偏保守的先验。
                int actions = 0, placements = 0;
                foreach (var action in observation.PublicHistory)
                {
                    if (action.ActorPlayerId != seat.PlayerId || !action.ActionType.HasValue) continue;
                    actions++;
                    if (action.ActionType == PlayActionType.Preservation) placements++;
                }
                double chance = (placements + 1.4) / (actions + 4.0);
                double average = (knownValue + Math.Max(0, seat.HandCount - knownCount) * unknownValue) / seat.HandCount;
                total += remainingPlays * chance * average;
            }
            return AIMultiSeatTactics.AdjustProjectedHarmony(observation, current, total);
        }

        internal static double OwnInvestment(PlayerObservation observation, int reservedActions)
        {
            int plays = Math.Min(observation.OwnHand.Count - 1, TurnsAvailable(observation, observation.ViewerPlayerId)) - reservedActions;
            if (plays <= 0) return 0;
            var reserve = observation.OwnHand.Where(card => card.Type.HasValue && CardSpec.Get(card.Type.Value).Faction == Faction.Student)
                .OrderBy(card => card.Value.GetValueOrDefault()).FirstOrDefault();
            if (reserve == null) return 0; // 不把保留的底牌或不能打出的牌当成将来的点数。
            return observation.OwnHand.Where(card => card != reserve && card.Value.GetValueOrDefault() > 0)
                .Select(card => card.Value.Value).OrderByDescending(value => value).Take(plays).Sum();
        }

        internal static int TurnsAvailable(PlayerObservation observation, int playerId)
        {
            int count = observation.Players.Count;
            int current = -1, player = -1;
            for (int i = 0; i < count; i++)
            {
                if (observation.Players[i].PlayerId == observation.CurrentTurnPlayerId) current = i;
                if (observation.Players[i].PlayerId == playerId) player = i;
            }
            if (current < 0 || player < 0) return 0;
            int until = observation.MaxTurnLimit - observation.TurnCount - ((player - current + count) % count);
            int turns = until <= 0 ? 0 : 1 + (until - 1) / count;
            // 班长等牌的续选已用掉当前出牌机会。感染者回合初的取牌则没有。
            if (turns > 0 && player == current && observation.DecisionStage != AIDecisionStage.TurnAction
                && observation.PublicHistory.Any(action => action.TurnCount == observation.TurnCount
                    && action.ActorPlayerId == playerId && action.ActionType.HasValue)) turns--;
            return turns;
        }

        internal static bool HasNextTurn(PlayerObservation observation) =>
            observation.MaxTurnLimit - observation.TurnCount > observation.Players.Count;

        internal static double AcquiredCardValue(PlayerObservation observation, CardType? type, AIBottomCardPlan plan)
        {
            if (!type.HasValue) return 0;
            var spec = CardSpec.Get(type.Value);
            double points = spec.Value * (plan.Goal == Faction.Infected ? .35 : .65);
            int laterPlays = Math.Min((observation.DecisionStage == AIDecisionStage.TurnAction
                    ? observation.OwnHand.Count - 1 : observation.OwnHand.Count),
                (observation.MaxTurnLimit - observation.TurnCount - 1) / Math.Max(1, observation.Players.Count));
            if (plan.Goal == Faction.Student && !plan.HarmonyReady && laterPlays == 1
                && plan.HarmonyBeforeOwnInvestment + spec.Value >= observation.PreservationThreshold)
                points += 1.25;
            if (!HasNextTurn(observation) || !AIStrategyRules.CanUseFaceUpSkill(observation, type.Value)) return points;
            // 下一回合才可能发动；只余两张的对手通常会先行动并锁定，不能按现有目标预支该收益。
            if (AIMultiSeatTactics.HasExposedPrisoner(observation) && AIMultiSeatTactics.IsTransferSkill(type)
                && AIMultiSeatTactics.HasLikelyRecipientNextTurn(observation))
                return points + 4.0;
            if (laterPlays < 2 && (type == CardType.Discipline || type == CardType.TopStudent || type == CardType.Book))
                return points; // 最后一个行动拿查牌不能兑现结果。
            switch (type.Value)
            {
                case CardType.Discipline:
                    return points + 2.1;
                case CardType.TopStudent:
                    return points + 1.7;
                case CardType.Monitor:
                    return points + 1.25;
                case CardType.YoungLady:
                    return points + 1.6;
                case CardType.News:
                case CardType.Accomplice:
                    return points + 1.15;
                case CardType.HomeGoer:
                    return points + (observation.OwnHand.Any(card => card.Type == CardType.Prisoner) ? 2.2 : .85);
                case CardType.InfectedPerson:
                    return points + .85;
                case CardType.HealthCare:
                    return points + Math.Max(0, BestHealthCarePickup(observation, plan));
                case CardType.Book:
                    return points + .25;
                default:
                    return points;
            }
        }

        internal static HandCardRequest PreferLowValueNewsPass(PlayerObservation observation, HandCardRequest request,
            AIBottomCardPlan plan)
        {
            if (observation == null || request == null || request.CandidateTokens.Count <= 1
                || !request.Prompt.StartsWith("【新闻部】", StringComparison.Ordinal))
                return request;

            var spareCards = request.CandidateTokens
                .Select(token => observation.OwnHand.FirstOrDefault(card => card.SelectionToken == token))
                .Where(card => card != null && !plan.Retains(card)).ToList();
            if (spareCards.Count == 0) return request;

            bool canPlayAgain = TurnsAvailable(observation, observation.ViewerPlayerId) > 0;
            var scored = spareCards.Select(card => (card.SelectionToken,
                Value: canPlayAgain ? AcquiredCardValue(observation, card.Type, plan) : 0)).ToList();
            double lowest = scored.Min(item => item.Value);
            return new HandCardRequest(request.Prompt,
                scored.Where(item => item.Value == lowest).Select(item => item.SelectionToken), request.AllowSkip);
        }

        private static double BestHealthCarePickup(PlayerObservation observation, AIBottomCardPlan plan) =>
            observation.Players.Where(seat => seat.PlayerId != observation.ViewerPlayerId)
                .SelectMany(seat => seat.FaceUpCards)
                .Where(card => card.Type.HasValue && card.Type != CardType.HealthCare)
                .Select(card => AcquiredCardValue(observation, card.Type, plan))
                .DefaultIfEmpty(0).Max();

        internal static ZoneCardRequest KeepHarmonyWhenPicking(PlayerObservation observation, ZoneCardRequest request, AIBottomCardPlan plan)
        {
            if (observation == null || request == null || !request.AllowSkip || request.Kind != ZonePickKind.PreservationSlot
                || !request.Prompt.StartsWith("【感染者】", StringComparison.Ordinal)
                || plan.Goal != Faction.Student || observation.OwnHand.Any(card => card.Type == CardType.Prisoner))
                return request;
            double projected = plan.HarmonyBeforeOwnInvestment + OwnInvestment(observation, reservedActions: 0);
            if (projected < observation.PreservationThreshold) return request;
            var remaining = UnseenTypes(observation);
            var plausible = remaining.Count > 0 ? remaining : observation.DeckTypes;
            int unknownMax = plausible.Select(type => CardSpec.Get(type).Value).DefaultIfEmpty(0).Max();
            var safe = request.Options.Where(option => option.KnownType != CardType.Prisoner
                && projected - (option.KnownType.HasValue ? CardSpec.Get(option.KnownType.Value).Value : unknownMax)
                    >= observation.PreservationThreshold).ToList();
            return safe.Count == request.Options.Count ? request : new ZoneCardRequest(request.Prompt, request.Kind, safe, true);
        }
    }
}
