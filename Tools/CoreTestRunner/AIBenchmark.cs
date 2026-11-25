using System;
using System.Collections.Generic;
using System.Linq;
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
        public static void ReportInvestigation(int matchCount, bool bonusStudentWins = false)
        {
            int investigatedGames = 0, checkedCards = 0, earlyChecks = 0, prisonersFound = 0,
                prisonersLockedUp = 0, prisonerFinals = 0, totalFirstCheckTurn = 0;
            var outcomes = new Dictionary<EndgameOutcomeType, int>();
            for (int seed = 1; seed <= matchCount; seed++)
            {
                var engine = new GameRulesEngine();
                int firstCheckTurn = -1;
                bool prisonerLocated = false;
                engine.OnGameEvent += gameEvent =>
                {
                    if (gameEvent.EventType == GameEventType.CardPlayed
                        && gameEvent.ActionType == PlayActionType.FaceUpSkill
                        && (gameEvent.CardType == CardType.TopStudent || gameEvent.CardType == CardType.Discipline))
                    {
                        checkedCards++;
                        if (firstCheckTurn < 0) firstCheckTurn = engine.State.TurnCount;
                    }
                    if (gameEvent.EventType == GameEventType.PrivatePeek && gameEvent.CardType == CardType.Discipline)
                        prisonerLocated |= gameEvent.TargetPlayerId >= 0
                            && engine.State.Players[gameEvent.TargetPlayerId].HasHandCardType(CardType.Prisoner);
                };
                var agents = Enumerable.Range(0, GameState.PlayerCount).Select(seat =>
                    (IPlayerAgent)new MemoryAIPlayerAgent(seat, null, seed * 10 + seat + 1, bonusStudentWins: bonusStudentWins)).ToArray();
                engine.StartNewMatch(agents, seed: seed);
                var result = engine.LastEndgameResult ?? throw new InvalidOperationException($"第 {seed} 局未结算。");
                if (engine.State.TotalCardCount() != CardSpec.OfficialFourPlayerDeckSize
                    || agents.Cast<MemoryAIPlayerAgent>().Any(agent => agent.PolicyErrorCount != 0))
                    throw new InvalidOperationException($"第 {seed} 局牌数或策略合法性检查失败。");
                if (firstCheckTurn >= 0)
                {
                    investigatedGames++;
                    totalFirstCheckTurn += firstCheckTurn;
                    if (firstCheckTurn < 8) earlyChecks++;
                }
                if (prisonerLocated) prisonersFound++;
                int prisoner = Array.IndexOf(result.FinalIdentities, CardType.Prisoner);
                if (prisoner >= 0)
                {
                    prisonerFinals++;
                    if (result.IsImprisoned(prisoner)) prisonersLockedUp++;
                }
                outcomes[result.Outcome] = outcomes.TryGetValue(result.Outcome, out int count) ? count + 1 : 1;
            }
            double meanFirst = investigatedGames == 0 ? 0 : (double)totalFirstCheckTurn / investigatedGames;
            Console.WriteLine($"学生加分={(bonusStudentWins ? "开启" : "关闭")}，对局={matchCount}，有调查={investigatedGames}，调查次数={checkedCards}，前8行动调查={earlyChecks}，首查平均回合={meanFirst:F2}（从0计）");
            Console.WriteLine($"风纪委员亲眼看到犯人的对局={prisonersFound}，犯人留作底牌={prisonerFinals}，其中被监禁={prisonersLockedUp}");
            Console.WriteLine("终局分布：" + string.Join("，", outcomes.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}")));
        }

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
