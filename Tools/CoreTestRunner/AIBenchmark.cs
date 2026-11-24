using System;
using System.Collections.Generic;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal sealed class AIBenchmarkResult
    {
        public int MatchCount;
        public int CardCountPerMatch;
        public int TotalTurns;
        public int MaxTurns;
        public Dictionary<EndgameOutcomeType, int> OutcomeCounts = new Dictionary<EndgameOutcomeType, int>();
        public int[] WinnerListCounts = new int[GameState.PlayerCount];
    }

    internal static class AIBenchmark
    {
        public static AIBenchmarkResult RunLegacy(int seedStart, int matchCount)
        {
            if (seedStart < 0) throw new ArgumentOutOfRangeException(nameof(seedStart));
            if (matchCount <= 0) throw new ArgumentOutOfRangeException(nameof(matchCount));
            var result = new AIBenchmarkResult { MatchCount = matchCount, CardCountPerMatch = 16 };
            for (int offset = 0; offset < matchCount; offset++)
            {
                int seed = seedStart + offset;
                var agents = new IPlayerAgent[]
                {
                    new LegacyMemoryAIPlayerAgent(0, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed * 10 + 1),
                    new LegacyMemoryAIPlayerAgent(1, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed * 10 + 2),
                    new LegacyMemoryAIPlayerAgent(2, AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector), seed * 10 + 3),
                    new LegacyMemoryAIPlayerAgent(3, AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor), seed * 10 + 4)
                };
                var engine = new GameRulesEngine();
                engine.StartNewMatch(agents, seed: seed, preservationThreshold: 6, maxTurnLimit: 40, autoRunFirstTurn: true);
                if (engine.State.Phase != GamePhase.Endgame || engine.LastEndgameResult == null)
                    throw new InvalidOperationException($"Baseline match seed {seed} did not reach Endgame.");
                if (engine.State.TurnCount > 40 || engine.State.TotalCardCount() != result.CardCountPerMatch)
                    throw new InvalidOperationException($"Baseline match seed {seed} violated a rules invariant.");
                result.TotalTurns += engine.State.TurnCount;
                result.MaxTurns = Math.Max(result.MaxTurns, engine.State.TurnCount);
                var outcome = engine.LastEndgameResult.Outcome;
                result.OutcomeCounts.TryGetValue(outcome, out int count);
                result.OutcomeCounts[outcome] = count + 1;
                for (int i = 0; i < engine.LastEndgameResult.WinnerPlayerIds.Count; i++)
                    result.WinnerListCounts[engine.LastEndgameResult.WinnerPlayerIds[i]]++;
            }
            Console.WriteLine($"{matchCount}-match legacy outcome distribution: " + string.Join(", ", result.OutcomeCounts));
            Console.WriteLine("Legacy winner-list counts by seat: " + string.Join(", ", result.WinnerListCounts));
            Console.WriteLine($"Legacy turns: total={result.TotalTurns}, max={result.MaxTurns}");
            return result;
        }
    }
}
