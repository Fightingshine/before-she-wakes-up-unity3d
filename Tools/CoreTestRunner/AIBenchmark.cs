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
        public int NewStrategyWinnerEntries;
        public int LegacyStrategyWinnerEntries;
        public int[] NewStrategyWinnerSeats = new int[GameState.PlayerCount];
        public int[] LegacyStrategyWinnerSeats = new int[GameState.PlayerCount];
        public int NewStrategySoloWins;
        public int LegacyStrategySoloWins;
    }

    internal static class AIBenchmark
    {
        public static AIBenchmarkResult RunLegacy(int seedStart, int matchCount)
        {
            if (seedStart < 0) throw new ArgumentOutOfRangeException(nameof(seedStart));
            if (matchCount <= 0) throw new ArgumentOutOfRangeException(nameof(matchCount));
            var result = new AIBenchmarkResult { MatchCount = matchCount, CardCountPerMatch = CardSpec.OfficialFourPlayerDeckSize };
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
                engine.StartNewMatch(agents, seed: seed, preservationThreshold: CardSpec.OfficialFourPlayerPreservationThreshold, maxTurnLimit: 60, autoRunFirstTurn: true);
                if (engine.State.Phase != GamePhase.Endgame || engine.LastEndgameResult == null)
                    throw new InvalidOperationException($"Baseline match seed {seed} did not reach Endgame.");
                if (engine.State.TurnCount > 60 || engine.State.TotalCardCount() != result.CardCountPerMatch)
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

        public static AIBenchmarkResult RunMixedComparison(int seedStart, int pairedSeedCount)
        {
            if (seedStart < 0) throw new ArgumentOutOfRangeException(nameof(seedStart));
            if (pairedSeedCount <= 0) throw new ArgumentOutOfRangeException(nameof(pairedSeedCount));
            var result = new AIBenchmarkResult { MatchCount = pairedSeedCount * 2, CardCountPerMatch = CardSpec.OfficialFourPlayerDeckSize };
            AIOutcomeSearch.ResetDiagnostics();
            var personalities = new[]
            {
                AIPersonality.SteadyHarmonizer,
                AIPersonality.SteadyHarmonizer,
                AIPersonality.AggressiveSuspector,
                AIPersonality.CunningDisruptor
            };

            for (int pairIndex = 0; pairIndex < pairedSeedCount; pairIndex++)
            {
                int seed = seedStart + pairIndex;
                for (int leg = 0; leg < 2; leg++)
                {
                    var isNewStrategy = new bool[GameState.PlayerCount];
                    var agents = new IPlayerAgent[GameState.PlayerCount];
                    for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
                    {
                        int rotatedSeat = (playerId + pairIndex) % GameState.PlayerCount;
                        var profile = AIPersonalityProfile.CreateDefault(personalities[rotatedSeat]);
                        isNewStrategy[playerId] = leg == 0 ? playerId < 2 : playerId >= 2;
                        int agentSeed = seed * 10 + playerId + 1;
                        agents[playerId] = isNewStrategy[playerId]
                            ? (IPlayerAgent)new MemoryAIPlayerAgent(playerId, profile, agentSeed)
                            : new LegacyMemoryAIPlayerAgent(playerId, profile, agentSeed);
                    }

                    var engine = new GameRulesEngine();
                    engine.StartNewMatch(agents, seed: seed, preservationThreshold: CardSpec.OfficialFourPlayerPreservationThreshold, maxTurnLimit: 60, autoRunFirstTurn: true);
                    if (engine.State.Phase != GamePhase.Endgame || engine.LastEndgameResult == null)
                        throw new InvalidOperationException($"Mixed comparison match seed {seed}, leg {leg} did not reach Endgame.");
                    if (engine.State.TurnCount > 60 || engine.State.TotalCardCount() != result.CardCountPerMatch)
                        throw new InvalidOperationException($"Mixed comparison match seed {seed}, leg {leg} violated a rules invariant.");

                    result.TotalTurns += engine.State.TurnCount;
                    result.MaxTurns = Math.Max(result.MaxTurns, engine.State.TurnCount);
                    var outcome = engine.LastEndgameResult.Outcome;
                    result.OutcomeCounts.TryGetValue(outcome, out int count);
                    result.OutcomeCounts[outcome] = count + 1;
                    foreach (int winnerId in engine.LastEndgameResult.WinnerPlayerIds)
                    {
                        result.WinnerListCounts[winnerId]++;
                        if (isNewStrategy[winnerId])
                        {
                            result.NewStrategyWinnerEntries++;
                            result.NewStrategyWinnerSeats[winnerId]++;
                        }
                        else
                        {
                            result.LegacyStrategyWinnerEntries++;
                            result.LegacyStrategyWinnerSeats[winnerId]++;
                        }
                    }
                    if (engine.LastEndgameResult.WinnerPlayerIds.Count == 1)
                    {
                        int soleWinner = engine.LastEndgameResult.WinnerPlayerIds[0];
                        if (isNewStrategy[soleWinner]) result.NewStrategySoloWins++;
                        else result.LegacyStrategySoloWins++;
                    }
                }
            }

            int exposuresPerStrategy = result.MatchCount * (GameState.PlayerCount / 2);
            var diagnostics = AIOutcomeSearch.GetDiagnostics();
            Console.WriteLine($"{result.MatchCount}-match mixed comparison ({pairedSeedCount} paired seeds): "
                + $"new winner-list entries={result.NewStrategyWinnerEntries}/{exposuresPerStrategy}, "
                + $"legacy={result.LegacyStrategyWinnerEntries}/{exposuresPerStrategy}");
            Console.WriteLine($"Sole wins: new={result.NewStrategySoloWins}, legacy={result.LegacyStrategySoloWins}; "
                + $"search decisions={diagnostics.DecisionCount}, rollouts={diagnostics.SimulatedMatchCount}, "
                + $"latency ms p50={diagnostics.P50Milliseconds:F2}, p95={diagnostics.P95Milliseconds:F2}, max={diagnostics.MaxMilliseconds:F2}");
            Console.WriteLine("New strategy winner entries by seat: " + string.Join(", ", result.NewStrategyWinnerSeats));
            Console.WriteLine("Legacy strategy winner entries by seat: " + string.Join(", ", result.LegacyStrategyWinnerSeats));
            Console.WriteLine("Mixed outcome distribution: " + string.Join(", ", result.OutcomeCounts));
            return result;
        }
    }
}
