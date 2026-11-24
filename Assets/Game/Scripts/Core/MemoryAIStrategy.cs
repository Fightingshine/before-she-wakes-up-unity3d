using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class MemoryAIStrategy : IAIPlayerPolicy
    {
        private readonly AIPersonalityProfile _profile;
        private readonly bool _enableOutcomeSearch;
        private int _plannerSeed;
        private long _decisionSequence;
        private ObservedChoiceOption _pendingZoneChoice;
        private ZonePickKind? _pendingZonePickKind;

        public MemoryAIStrategy(AIPersonalityProfile profile, int seed)
            : this(profile, seed, enableOutcomeSearch: true)
        {
        }

        public MemoryAIStrategy(AIPersonalityProfile profile, int seed, bool enableOutcomeSearch)
        {
            _profile = profile ?? AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            _plannerSeed = seed;
            _enableOutcomeSearch = enableOutcomeSearch;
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
                var searched = AIOutcomeSearch.ChooseTurnAction(observation, _profile, decisionRandom.Next());
                if (searched != null)
                {
                    onChosen(searched);
                    return;
                }
            }
            var candidates = observation.OwnHand.Where(card => card.SelectionToken >= 0 && card.Type != CardType.Prisoner).ToList();
            if (candidates.Count == 0) { onChosen(null); return; }

            Faction goal = DetermineGoal(observation);
            int target = SelectSuspiciousTarget(observation,
                observation.Players.Where(player => player.PlayerId != observation.ViewerPlayerId).Select(player => player.PlayerId).ToList(), goal);
            double bestScore = double.NegativeInfinity;
            ObservedTurnAction best = null;

            for (int i = 0; i < candidates.Count; i++)
            {
                var card = candidates[i];
                double keepPenalty = EvaluateKeepPenalty(card, candidates, goal);
                Consider(ref best, ref bestScore, card, PlayActionType.FaceUpSkill, -1,
                    EvaluateSkill(observation, card, goal) * _profile.SkillBias - keepPenalty,
                    PickLine(_profile.SkillLines, "先确认一下局面再决定。", decisionRandom), "观察已公开的局势后发动技能。", decisionRandom);

                Consider(ref best, ref bestScore, card, PlayActionType.Preservation, -1,
                    EvaluatePreservation(observation, card, goal) * _profile.PreservationBias - keepPenalty,
                    PickLine(_profile.PreservationLines, "先向调和区投入一张牌。", decisionRandom), "这一步有助于推进当前胜利条件。", decisionRandom);

                if (target >= 0)
                    Consider(ref best, ref bestScore, card, PlayActionType.Doubt, target,
                        EvaluateDoubt(observation, card, target, goal) * _profile.DoubtBias - keepPenalty,
                        PickLine(_profile.DoubtLines, "我会根据公开线索集中怀疑。", decisionRandom), "依据当前可见的玩家行为与怀疑点选择目标。", decisionRandom);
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
                    priorZoneChoice: priorChoice, priorZonePickKind: priorKind);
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
            int target = SelectSuspiciousTarget(observation, request.CandidatePlayerIds, DetermineGoal(observation));
            ClearPendingZoneChoice();
            onChosen?.Invoke(target);
        }

        public void RequestSelectHandCard(PlayerObservation observation, HandCardRequest request, Action<int> onChosen)
        {
            var decisionRandom = BeginDecisionRandom();
            bool isHomeGoerHand = request?.Prompt.StartsWith("【归宅部】请选择 1 张自己的手牌", StringComparison.Ordinal) == true;
            var priorChoice = isHomeGoerHand ? _pendingZoneChoice : null;
            var priorKind = isHomeGoerHand ? _pendingZonePickKind : null;
            if (_enableOutcomeSearch && observation != null && request != null)
            {
                var searched = AIOutcomeSearch.ChooseHandCard(observation, request, _profile, decisionRandom.Next(),
                    priorZoneChoice: priorChoice, priorZonePickKind: priorKind);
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
            if (request.AllowSkip && ShouldSkipHandChoice(observation, request))
            {
                ClearPendingZoneChoice();
                onChosen?.Invoke(-1);
                return;
            }
            Faction goal = DetermineGoal(observation);
            int chosen = request.CandidateTokens[0];
            double best = double.NegativeInfinity;
            for (int i = 0; i < request.CandidateTokens.Count; i++)
            {
                int token = request.CandidateTokens[i];
                var card = FindOwnCard(observation, token);
                if (card == null) continue;
                double score = EvaluateGiveCard(card, observation, goal);
                if (score > best) { best = score; chosen = token; }
            }
            ClearPendingZoneChoice();
            onChosen?.Invoke(chosen);
        }

        public void RequestSelectZoneCard(PlayerObservation observation, ZoneCardRequest request, Action<int> onChosen)
        {
            var decisionRandom = BeginDecisionRandom();
            if (_enableOutcomeSearch && observation != null && request != null)
            {
                var searched = AIOutcomeSearch.ChooseZoneCard(observation, request, _profile, decisionRandom.Next());
                if (searched.HasValue)
                {
                    RememberPendingZoneChoice(request, searched.Value);
                    onChosen?.Invoke(searched.Value);
                    return;
                }
            }
            if (request == null || request.Options.Count == 0)
            {
                ClearPendingZoneChoice();
                onChosen?.Invoke(-1);
                return;
            }
            Faction goal = DetermineGoal(observation);
            int chosen = request.Options[0].Token;
            double best = double.NegativeInfinity;
            for (int i = 0; i < request.Options.Count; i++)
            {
                var option = request.Options[i];
                double score = EvaluateZoneChoice(observation, request, option, goal);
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
                var searched = AIOutcomeSearch.ChooseAlienBluff(observation, request, _profile, decisionRandom.Next());
                if (searched.HasValue)
                {
                    onChosen?.Invoke(searched.Value);
                    return;
                }
            }
            Faction goal = DetermineGoal(observation);
            bool shouldBluff = goal == Faction.Alien && _profile.Personality == AIPersonality.CunningDisruptor;
            if (!shouldBluff && _profile.Personality == AIPersonality.CunningDisruptor)
                shouldBluff = decisionRandom.NextDouble() < _profile.AlienBluffChance;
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

        private Faction DetermineGoal(PlayerObservation observation)
        {
            var types = observation.OwnHand.Where(card => card.Type.HasValue).Select(card => card.Type.Value).ToList();
            if (types.Contains(CardType.Prisoner)) return Faction.Criminal;
            if (types.Contains(CardType.Alien) && _profile.Personality == AIPersonality.CunningDisruptor) return Faction.Alien;
            if (types.Contains(CardType.InfectedPerson) && (types.Count <= 2 || !types.Any(IsStudent))) return Faction.Infected;
            if (types.Any(IsStudent)) return Faction.Student;
            if (types.Contains(CardType.Accomplice)) return Faction.Accomplice;
            if (types.Contains(CardType.InfectedPerson)) return Faction.Infected;
            if (types.Contains(CardType.Alien)) return Faction.Alien;
            return Faction.HomeGoer;
        }

        private static bool IsStudent(CardType type) => CardSpec.Get(type).Faction == Faction.Student;

        private static double EvaluateKeepPenalty(ObservedCard card, IList<ObservedCard> hand, Faction goal)
        {
            if (!card.Type.HasValue || CardSpec.Get(card.Type.Value).Faction != goal) return 0;
            int sameFaction = hand.Count(item => item.Type.HasValue && CardSpec.Get(item.Type.Value).Faction == goal);
            if (sameFaction <= 1) return hand.Count <= 2 ? 5.0 : 2.8;
            return card.Value.GetValueOrDefault() <= 1 ? 1.2 : -0.6;
        }

        private double EvaluateSkill(PlayerObservation observation, ObservedCard card, Faction goal)
        {
            switch (card.Type.GetValueOrDefault())
            {
                case CardType.President:
                case CardType.Alien: return -3.0;
                case CardType.TopStudent: return 3.2 + (goal == Faction.Student || goal == Faction.Criminal ? 1.2 : 0);
                case CardType.Discipline: return 2.6 + (goal == Faction.Student ? 0.8 : 0);
                case CardType.Book: return observation.PreservationCards.Count > 0 ? 2.5 : -2.0;
                case CardType.Monitor: return 2.8 + (goal == Faction.Criminal ? 0.8 : 0);
                case CardType.YoungLady: return 2.2;
                case CardType.News: return 2.0;
                case CardType.HealthCare: return observation.Players.Any(player => player.PlayerId != observation.ViewerPlayerId && player.FaceUpCards.Count > 0) ? 2.6 : -2.0;
                case CardType.HomeGoer: return observation.PreservationCards.Count > 0 ? 2.8 : -1.5;
                case CardType.Accomplice: return observation.Players.Any(player => player.DoubtCount > 0) ? 3.2 : -2.0;
                case CardType.InfectedPerson: return 1.8;
                default: return 0;
            }
        }

        private double EvaluatePreservation(PlayerObservation observation, ObservedCard card, Faction goal)
        {
            int knownSum = observation.PreservationCards.Where(item => item.Value.HasValue).Sum(item => item.Value.Value);
            int unknownCount = observation.PreservationCards.Count - observation.PreservationCards.Count(item => item.Value.HasValue);
            int need = observation.PreservationThreshold - knownSum - unknownCount / 2;
            int value = card.Value.GetValueOrDefault();
            switch (goal)
            {
                case Faction.Student: return need > 0 ? (value >= Math.Min(need, 2) ? 4.5 : value == 1 ? 2.8 : -1.2) : (value <= 0 ? 1.5 : 0.3);
                case Faction.Infected: return value <= 0 ? 3.7 : -2.4;
                case Faction.Alien: return value <= 0 ? 1.7 : 0.4;
                default: return value <= 0 ? 2.2 : 0.8;
            }
        }

        private double EvaluateDoubt(PlayerObservation observation, ObservedCard card, int targetId, Faction goal)
        {
            var target = observation.Players.FirstOrDefault(player => player.PlayerId == targetId);
            if (target == null) return double.NegativeInfinity;
            double score = 1.2 + card.Value.GetValueOrDefault() * 0.9 + target.DoubtCount * 1.1;
            bool knownPrisoner = target.KnownCards.Any(item => item.Type == CardType.Prisoner);
            bool flagged = observation.TopStudentChecks.Any(check => check.ResponderPlayerIds.Contains(targetId));
            if (goal == Faction.Student && knownPrisoner) score += 7.0 + card.Value.GetValueOrDefault() * 1.5;
            else if (goal == Faction.Student && flagged) score += 4.0 + card.Value.GetValueOrDefault();
            if (goal == Faction.Alien && knownPrisoner) score -= 6;
            return score;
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
                if (observation.TopStudentChecks.Any(check => check.ResponderPlayerIds.Contains(id))) score += 4.0;
                if (player.KnownCards.Any(card => card.Type == CardType.Prisoner)) score += goal == Faction.Student ? 9.0 : -3.0;
                if (player.KnownCards.Any(card => card.Type == CardType.Alien)) score += goal == Faction.Student ? -8.0 : 0;
                if (_profile.Personality == AIPersonality.AggressiveSuspector) score += player.DoubtCount * 0.8;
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

        private double EvaluateZoneChoice(PlayerObservation observation, ZoneCardRequest request, ObservedChoiceOption option, Faction goal)
        {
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

        private bool ShouldSkipHandChoice(PlayerObservation observation, HandCardRequest request)
        {
            return request.AllowSkip && request.Prompt.Contains("归宅部") && DetermineGoal(observation) == Faction.Student;
        }

        private static ObservedCard FindOwnCard(PlayerObservation observation, int token)
            => observation.OwnHand.FirstOrDefault(card => card.SelectionToken == token);

        private void Consider(ref ObservedTurnAction best, ref double bestScore, ObservedCard card, PlayActionType type,
            int targetId, double score, string line, string hint, Random decisionRandom)
        {
            score += decisionRandom.NextDouble() * 0.08;
            if (score <= bestScore) return;
            bestScore = score;
            best = new ObservedTurnAction(card.SelectionToken, type, targetId, line, hint);
        }

        private static string PickLine(IReadOnlyList<string> lines, string fallback, Random decisionRandom)
            => lines == null || lines.Count == 0 ? fallback : lines[decisionRandom.Next(lines.Count)];
    }
}
