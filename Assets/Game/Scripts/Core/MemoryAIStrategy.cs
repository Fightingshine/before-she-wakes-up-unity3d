using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class MemoryAIStrategy : IAIPlayerPolicy
    {
        private readonly AIPersonalityProfile _profile;
        private readonly bool _enableOutcomeSearch;
        private readonly bool _bonusStudentWins;
        private int _plannerSeed;
        private long _decisionSequence;
        private ObservedChoiceOption _pendingZoneChoice;
        private ZonePickKind? _pendingZonePickKind;

        public MemoryAIStrategy(AIPersonalityProfile profile, int seed)
            : this(profile, seed, enableOutcomeSearch: true)
        {
        }

        public MemoryAIStrategy(AIPersonalityProfile profile, int seed, bool enableOutcomeSearch, bool bonusStudentWins = false)
        {
            _profile = profile ?? AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            _plannerSeed = seed;
            _enableOutcomeSearch = enableOutcomeSearch;
            _bonusStudentWins = bonusStudentWins;
        }

        public AIPlannerState ExportPlannerState(int playerId)
        {
            return new AIPlannerState
            {
                PlayerId = playerId,
                Seed = _plannerSeed,
                DecisionSequence = _decisionSequence
            };
        }

        public void RestorePlannerState(AIPlannerState state)
        {
            if (state == null || state.DecisionSequence < 0) return;
            _plannerSeed = state.Seed;
            _decisionSequence = state.DecisionSequence;
            ClearPendingZoneChoice();
        }

        private Random BeginDecisionRandom()
        {
            long sequence = _decisionSequence++;
            unchecked
            {
                ulong mixed = (uint)_plannerSeed;
                mixed ^= (ulong)sequence + 0x9E3779B97F4A7C15UL + (mixed << 6) + (mixed >> 2);
                mixed ^= mixed >> 30;
                mixed *= 0xBF58476D1CE4E5B9UL;
                mixed ^= mixed >> 27;
                mixed *= 0x94D049BB133111EBUL;
                mixed ^= mixed >> 31;
                return new Random((int)(mixed & int.MaxValue));
            }
        }

        public void RequestTurnAction(PlayerObservation observation, Action<ObservedTurnAction> onChosen)
        {
            if (observation == null || onChosen == null) return;
            var decisionRandom = BeginDecisionRandom();
            ClearPendingZoneChoice();
            if (_enableOutcomeSearch)
            {
                var searched = AIOutcomeSearch.ChooseTurnAction(observation, _profile, decisionRandom.Next(),
                    bonusStudentWins: _bonusStudentWins);
                if (searched != null)
                {
                    onChosen(searched);
                    return;
                }
            }
            var candidates = observation.OwnHand.Where(card => card.SelectionToken >= 0 && card.Type.HasValue
                && card.Type != CardType.Prisoner).ToList();
            if (candidates.Count == 0) { onChosen(null); return; }

            var plan = AIBottomCardPlan.Create(observation, _bonusStudentWins);
            var investigation = AIMultiSeatTactics.PrioritizeSixSeatInvestigation(observation, plan);
            if (investigation != null)
            {
                onChosen(investigation);
                return;
            }
            var priorities = AICardEvaluations.ForTurn(observation, plan);
            bool transferNow = AIMultiSeatTactics.ShouldTransferNow(observation);
            bool multiSeat = AIMultiSeatTactics.Applies(observation);
            bool interchangeableOnDoubt = AIMultiSeatTactics.InterchangeableStudentBottomsOnDoubt(observation, plan);
            Faction goal = plan.Goal;
            var suspects = observation.Players.Where(player => AIStrategyRules.DoubtEvidence(observation, player) > 0).ToList();
            double estimatedUnknownValue = AIStrategyRules.EstimateUnknownCardValue(observation);
            double bestScore = double.NegativeInfinity;
            ObservedTurnAction best = null;

            for (int i = 0; i < candidates.Count; i++)
            {
                var card = candidates[i];
                if (transferNow && !AIMultiSeatTactics.IsTransferSkill(card.Type)) continue;
                double keepPenalty = EvaluateKeepPenalty(card, observation.OwnHand, goal);
                double bottomPenalty = plan.Retains(card) ? 2.0 : 0;
                keepPenalty += bottomPenalty;
                if (AIMultiSeatTactics.CanPlanFaceUp(observation, card.Type.Value))
                    Consider(ref best, ref bestScore, card, PlayActionType.FaceUpSkill, -1,
                        EvaluateSkill(observation, card, plan, priorities.BookReadingUseful) - keepPenalty
                            + 8 * priorities.Bonus(card, PlayActionType.FaceUpSkill),
                        PickLine(_profile.SkillLines, "先确认一下局面再决定。", decisionRandom), "观察已公开的局势后发动技能。");
                if (transferNow) continue;

                Consider(ref best, ref bestScore, card, PlayActionType.Preservation, -1,
                    EvaluatePreservation(observation, card, plan, estimatedUnknownValue) - keepPenalty
                        + 8 * priorities.Bonus(card, PlayActionType.Preservation),
                    PickLine(_profile.PreservationLines, "先向调和区投入一张牌。", decisionRandom), "这一步有助于推进当前胜利条件。");

                foreach (var target in suspects)
                    Consider(ref best, ref bestScore, card, PlayActionType.Doubt, target.PlayerId,
                        EvaluateDoubt(observation, card, target, goal, estimatedUnknownValue)
                            - (interchangeableOnDoubt ? keepPenalty - bottomPenalty : keepPenalty)
                            + 8 * priorities.Bonus(card, PlayActionType.Doubt)
                            + (multiSeat ? 12 * AIMultiSeatTactics.DoubtBonus(observation, target,
                                card.Value.GetValueOrDefault(), plan, estimatedUnknownValue) : 0),
                        PickLine(_profile.DoubtLines, "我会根据现有线索选择目标。", decisionRandom), "权衡可见局势与已有线索后选择目标。");
            }

            onChosen(best);
        }

        public void RequestSelectTargetPlayer(PlayerObservation observation, TargetPlayerRequest request, Action<int> onChosen)
        {
            var decisionRandom = BeginDecisionRandom();
            bool isAccompliceDestination = request?.Prompt.StartsWith("【共犯】请选择将该怀疑牌从 ", StringComparison.Ordinal) == true;
            var priorChoice = isAccompliceDestination ? _pendingZoneChoice : null;
            var priorKind = isAccompliceDestination ? _pendingZonePickKind : null;
            if (_enableOutcomeSearch && observation != null && request != null)
            {
                var searched = AIOutcomeSearch.ChooseTargetPlayer(observation, request, _profile, decisionRandom.Next(),
                    priorZoneChoice: priorChoice, priorZonePickKind: priorKind, bonusStudentWins: _bonusStudentWins);
                if (searched.HasValue)
                {
                    ClearPendingZoneChoice();
                    onChosen?.Invoke(searched.Value);
                    return;
                }
            }
            if (request == null || request.CandidatePlayerIds.Count == 0)
            {
                ClearPendingZoneChoice();
                onChosen?.Invoke(-1);
                return;
            }
            var plan = AIBottomCardPlan.Create(observation, _bonusStudentWins);
            bool usePlannedTarget = request.Prompt.StartsWith("【风纪委员】", StringComparison.Ordinal)
                || (plan.Goal == Faction.Alien && request.Prompt.StartsWith("【共犯】", StringComparison.Ordinal));
            int target = usePlannedTarget
                ? request.CandidatePlayerIds.OrderByDescending(id => plan.TargetBonus(observation,
                    observation.Players.FirstOrDefault(player => player.PlayerId == id), request.Prompt)).ThenBy(id => id).First()
                : SelectSuspiciousTarget(observation, request.CandidatePlayerIds, plan.Goal);
            ClearPendingZoneChoice();
            onChosen?.Invoke(target);
        }

        public void RequestSelectHandCard(PlayerObservation observation, HandCardRequest request, Action<int> onChosen)
        {
            var decisionRandom = BeginDecisionRandom();
            int? transfer = AIMultiSeatTactics.PreferredTransferToken(observation, request);
            if (transfer.HasValue)
            {
                ClearPendingZoneChoice();
                onChosen?.Invoke(transfer.Value);
                return;
            }
            bool isHomeGoerHand = request?.Prompt.StartsWith("【归宅部】请选择 1 张自己的手牌", StringComparison.Ordinal) == true;
            var priorChoice = isHomeGoerHand ? _pendingZoneChoice : null;
            var priorKind = isHomeGoerHand ? _pendingZonePickKind : null;
            if (_enableOutcomeSearch && observation != null && request != null)
            {
                var searched = AIOutcomeSearch.ChooseHandCard(observation, request, _profile, decisionRandom.Next(),
                    priorZoneChoice: priorChoice, priorZonePickKind: priorKind, bonusStudentWins: _bonusStudentWins);
                if (searched.HasValue)
                {
                    ClearPendingZoneChoice();
                    onChosen?.Invoke(searched.Value);
                    return;
                }
            }
            if (request == null || request.CandidateTokens.Count == 0)
            {
                ClearPendingZoneChoice();
                onChosen?.Invoke(-1);
                return;
            }
            var plan = AIBottomCardPlan.Create(observation, _bonusStudentWins);
            request = AICardEvaluations.PreferLowValueNewsPass(observation, request, plan);
            if (request.AllowSkip && ShouldSkipHandChoice(observation, request, plan.Goal))
            {
                ClearPendingZoneChoice();
                onChosen?.Invoke(-1);
                return;
            }
            Faction goal = plan.Goal;
            int chosen = request.CandidateTokens[0];
            double best = double.NegativeInfinity;
            for (int i = 0; i < request.CandidateTokens.Count; i++)
            {
                int token = request.CandidateTokens[i];
                var card = FindOwnCard(observation, token);
                if (card == null) continue;
                double score = EvaluateGiveCard(card, observation, goal) + 12 * plan.HandChoiceBonus(token);
                if (score > best) { best = score; chosen = token; }
            }
            if (request.AllowSkip && plan.HandChoiceBonus(chosen) < 0) chosen = -1;
            ClearPendingZoneChoice();
            onChosen?.Invoke(chosen);
        }

        public void RequestSelectZoneCard(PlayerObservation observation, ZoneCardRequest request, Action<int> onChosen)
        {
            var decisionRandom = BeginDecisionRandom();
            if (_enableOutcomeSearch && observation != null && request != null)
            {
                var searched = AIOutcomeSearch.ChooseZoneCard(observation, request, _profile, decisionRandom.Next(),
                    bonusStudentWins: _bonusStudentWins);
                if (searched.HasValue)
                {
                    RememberPendingZoneChoice(request, searched.Value);
                    onChosen?.Invoke(searched.Value);
                    return;
                }
            }
            var plan = AIBottomCardPlan.Create(observation, _bonusStudentWins);
            request = AICardEvaluations.KeepHarmonyWhenPicking(observation, request, plan);
            if (request == null || request.Options.Count == 0)
            {
                ClearPendingZoneChoice();
                onChosen?.Invoke(-1);
                return;
            }
            Faction goal = plan.Goal;
            int chosen = request.Options[0].Token;
            double best = double.NegativeInfinity;
            for (int i = 0; i < request.Options.Count; i++)
            {
                var option = request.Options[i];
                double score = EvaluateZoneChoice(observation, request, option, plan);
                if (score > best) { best = score; chosen = option.Token; }
            }
            if (request.AllowSkip && EvaluateSkip(observation, request, goal) > best) chosen = -1;
            RememberPendingZoneChoice(request, chosen);
            onChosen?.Invoke(chosen);
        }

        public void RequestAlienBluff(PlayerObservation observation, AlienBluffRequest request, Action<bool> onChosen)
        {
            var decisionRandom = BeginDecisionRandom();
            ClearPendingZoneChoice();
            bool ownsAlien = observation != null && observation.OwnHand.Any(card => card.Type == CardType.Alien);
            if (!ownsAlien) { onChosen?.Invoke(false); return; }
            if (_enableOutcomeSearch && request != null)
            {
                var searched = AIOutcomeSearch.ChooseAlienBluff(observation, request, _profile, decisionRandom.Next(),
                    bonusStudentWins: _bonusStudentWins);
                if (searched.HasValue)
                {
                    onChosen?.Invoke(searched.Value);
                    return;
                }
            }
            Faction goal = AIBottomCardPlan.Create(observation, _bonusStudentWins).Goal;
            var ownSeat = observation.Players.FirstOrDefault(player => player.PlayerId == observation.ViewerPlayerId);
            double unknownValue = AIStrategyRules.EstimateUnknownCardValue(observation);
            double ownDoubt = ownSeat == null ? 0 : EstimatedDoubt(ownSeat, unknownValue);
            double highestOther = observation.Players.Where(player => player.PlayerId != observation.ViewerPlayerId)
                .Select(player => EstimatedDoubt(player, unknownValue)).DefaultIfEmpty(0).Max();
            bool shouldBluff = goal == Faction.Alien && ownDoubt <= System.Math.Max(0, highestOther);
            onChosen?.Invoke(shouldBluff);
        }

        private void RememberPendingZoneChoice(ZoneCardRequest request, int token)
        {
            ClearPendingZoneChoice();
            if (request == null || token < 0
                || !request.Prompt.StartsWith("【归宅部】", StringComparison.Ordinal)
                    && !request.Prompt.StartsWith("【共犯】", StringComparison.Ordinal))
                return;
            var option = request.Options.FirstOrDefault(item => item.Token == token);
            if (option == null) return;
            _pendingZoneChoice = option;
            _pendingZonePickKind = request.Kind;
        }

        private void ClearPendingZoneChoice()
        {
            _pendingZoneChoice = null;
            _pendingZonePickKind = null;
        }

        private static double EvaluateKeepPenalty(ObservedCard card, IReadOnlyList<ObservedCard> hand, Faction goal)
        {
            if (!card.Type.HasValue || CardSpec.Get(card.Type.Value).Faction != goal) return 0;
            int sameFaction = hand.Count(item => item.Type.HasValue && CardSpec.Get(item.Type.Value).Faction == goal);
            if (sameFaction <= 1) return hand.Count <= 2 ? 8.0 : 5.0;
            return card.Value.GetValueOrDefault() <= 1 ? 1.2 : -0.6;
        }

        private double EvaluateSkill(PlayerObservation observation, ObservedCard card, AIBottomCardPlan plan, bool bookReadingUseful)
        {
            if (AIStrategyRules.IsInvestigationCard(card.Type))
            {
                double bonus = plan.InvestigationBonus(observation, card);
                return bonus > 0 ? 4.6 + bonus * 10 : 0.8;
            }

            switch (card.Type.GetValueOrDefault())
            {
                case CardType.Book: return bookReadingUseful ? 3.8 : 0.4;
                case CardType.Monitor: return 2.8 + (plan.Goal == Faction.Criminal ? 0.8 : 0);
                case CardType.YoungLady: return 2.2;
                case CardType.News: return 2.0;
                case CardType.HealthCare: return AICardEvaluations.HasNextTurn(observation) ? 2.6 : 0.4;
                case CardType.HomeGoer: return 2.8;
                case CardType.Accomplice: return 3.2;
                case CardType.InfectedPerson: return 1.8;
                default: return 0;
            }
        }

        private double EvaluatePreservation(PlayerObservation observation, ObservedCard card, AIBottomCardPlan plan, double unknownValue)
        {
            int knownSum = observation.PreservationCards.Where(item => item.Value.HasValue).Sum(item => item.Value.Value);
            int unknownCount = observation.PreservationCards.Count - observation.PreservationCards.Count(item => item.Value.HasValue);
            bool multiSeat = AIMultiSeatTactics.Applies(observation);
            double projected = multiSeat ? plan.HarmonyBeforeOwnInvestment : knownSum + unknownCount * unknownValue;
            double need = observation.PreservationThreshold - projected;
            int value = card.Value.GetValueOrDefault();
            switch (plan.Goal)
            {
                case Faction.Student: return need > 0 ? (value > 0 ? 2.5 + Math.Min(need, value) : -1.5)
                    : (value < 0 && (multiSeat ? projected : knownSum) + value < observation.PreservationThreshold ? -3.0 : 1.0);
                case Faction.Infected: return value <= 0 ? 3.7 : -2.4;
                case Faction.Alien: return value <= 0 ? 1.7 : 0.4;
                default: return value <= 0 ? 2.2 : 0.8;
            }
        }

        private double EvaluateDoubt(PlayerObservation observation, ObservedCard card, ObservedPlayer target, Faction goal, double unknownValue)
        {
            int evidence = AIStrategyRules.DoubtEvidence(observation, target);
            int value = card.Value.GetValueOrDefault();
            if (value <= 0) return -3;
            double targetRawDoubt = EstimatedDoubt(target, unknownValue);
            double targetDoubt = Math.Max(0, targetRawDoubt);
            var otherSeats = observation.Players.Where(player => player.PlayerId != target.PlayerId).ToList();
            var otherDoubts = otherSeats.Select(player => Math.Max(0, EstimatedDoubt(player, unknownValue))).ToList();
            double leadingDoubt = otherDoubts.DefaultIfEmpty(0).Max();
            double lowestOtherDoubt = otherDoubts.DefaultIfEmpty(0).Min();
            double projectedDoubt = Math.Max(0, targetRawDoubt + value);
            bool currentlyJailed = targetDoubt >= leadingDoubt && targetDoubt > lowestOtherDoubt;
            bool wouldBeJailed = projectedDoubt >= leadingDoubt && projectedDoubt > lowestOtherDoubt;
            double score = value * 0.5;
            if (goal == Faction.Student)
            {
                score += evidence == 2 ? 3 : 2;
                if (wouldBeJailed) score += currentlyJailed ? -2 : 3.8;
                for (int i = 0; i < otherSeats.Count; i++)
                {
                    if (!wouldBeJailed || otherSeats[i].HandCount != 1
                        || !otherSeats[i].KnownCards.Any(item => item.Zone == CardZone.Hand && item.Type == CardType.Alien)) continue;
                    double alienDoubt = otherDoubts[i];
                    if (alienDoubt >= projectedDoubt) score -= 4.5;
                    else if (alienDoubt >= Math.Max(targetDoubt, leadingDoubt)
                        && alienDoubt > Math.Min(targetDoubt, lowestOtherDoubt))
                        score += 6;
                }
                if (evidence == 1 && target.KnownCards.Any(item => item.Zone == CardZone.Hand && item.Type == CardType.Alien))
                    score -= 4;
            }
            else if (goal == Faction.Alien || goal == Faction.Criminal || goal == Faction.Accomplice) score -= 5;
            return score;
        }

        private static double EstimatedDoubt(ObservedPlayer player, double unknownValue)
        {
            var known = player.KnownCards.Where(card => card.Zone == CardZone.Doubt && card.Value.HasValue).ToList();
            return known.Sum(card => card.Value.Value) + Math.Max(0, player.DoubtCount - known.Count) * unknownValue;
        }

        private int SelectSuspiciousTarget(PlayerObservation observation, IReadOnlyList<int> candidateIds, Faction goal)
        {
            if (candidateIds == null || candidateIds.Count == 0) return -1;
            int bestId = candidateIds[0];
            double bestScore = double.NegativeInfinity;
            for (int i = 0; i < candidateIds.Count; i++)
            {
                int id = candidateIds[i];
                var player = observation.Players.FirstOrDefault(item => item.PlayerId == id);
                if (player == null) continue;
                double score = player.DoubtCount * 1.4;
                int evidence = AIStrategyRules.DoubtEvidence(observation, player);
                if (evidence == 1) score += 4.0;
                if (evidence == 2) score += goal == Faction.Student ? 9.0 : -3.0;
                if (player.KnownCards.Any(card => card.Type == CardType.Alien)) score += goal == Faction.Student ? -8.0 : 0;
                if (score > bestScore) { bestScore = score; bestId = id; }
            }
            return bestId;
        }

        private double EvaluateGiveCard(ObservedCard card, PlayerObservation observation, Faction goal)
        {
            double score = 0;
            if (card.Type == CardType.Prisoner) score += goal == Faction.Criminal ? -4 : 5;
            else if (card.Type.HasValue && CardSpec.Get(card.Type.Value).Faction == goal) score -= 2.5;
            else score += 1.0;
            if (card.Type == CardType.Alien && goal != Faction.Alien) score += 2.0;
            if (card.Type == CardType.Prisoner && observation.Players.FirstOrDefault(p => p.PlayerId == observation.ViewerPlayerId)?.DoubtCount > 1) score += 2;
            return score;
        }

        private double EvaluateZoneChoice(PlayerObservation observation, ZoneCardRequest request, ObservedChoiceOption option, AIBottomCardPlan plan)
        {
            Faction goal = plan.Goal;
            if (request.Kind == ZonePickKind.OtherFaceUpNonHealthCare)
                return AICardEvaluations.AcquiredCardValue(observation, option.KnownType, plan);
            if (request.Kind == ZonePickKind.PreservationSlot)
            {
                int value = option.KnownType.HasValue ? CardSpec.Get(option.KnownType.Value).Value : 0;
                if (goal == Faction.Infected) return value * 2.0;
                if (goal == Faction.Student) return -value * 1.5;
                return value * 0.1;
            }
            if (request.Kind == ZonePickKind.AnyDoubtCard)
            {
                double value = option.KnownType.HasValue ? CardSpec.Get(option.KnownType.Value).Value : 0;
                if (goal == Faction.Alien) return value - (option.OwnerPlayerId == observation.ViewerPlayerId ? 6 : 0);
                return (option.OwnerPlayerId == observation.ViewerPlayerId && goal != Faction.Alien ? 5 : 0) + value;
            }
            if (option.KnownType.HasValue)
                return CardSpec.Get(option.KnownType.Value).Value * 1.6 +
                       (option.KnownType == CardType.TopStudent || option.KnownType == CardType.Book || option.KnownType == CardType.Discipline ? 1.2 : 0);
            return 0;
        }

        private double EvaluateSkip(PlayerObservation observation, ZoneCardRequest request, Faction goal)
        {
            if (request.Kind == ZonePickKind.PreservationSlot && goal == Faction.Student) return 1.0;
            return -0.25;
        }

        private bool ShouldSkipHandChoice(PlayerObservation observation, HandCardRequest request, Faction goal)
        {
            return request.AllowSkip && request.Prompt.Contains("归宅部") && goal == Faction.Student
                && !observation.OwnHand.Any(card => card.Type == CardType.Prisoner);
        }

        private static ObservedCard FindOwnCard(PlayerObservation observation, int token)
            => observation.OwnHand.FirstOrDefault(card => card.SelectionToken == token);

        private void Consider(ref ObservedTurnAction best, ref double bestScore, ObservedCard card, PlayActionType type,
            int targetId, double score, string line, string hint)
        {
            if (score <= bestScore) return;
            bestScore = score;
            best = new ObservedTurnAction(card.SelectionToken, type, targetId, line, hint);
        }

        private static string PickLine(IReadOnlyList<string> lines, string fallback, Random decisionRandom)
            => lines == null || lines.Count == 0 ? fallback : lines[decisionRandom.Next(lines.Count)];
    }
}
