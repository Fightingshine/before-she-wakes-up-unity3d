using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static class Assert
    {
        public static void IsTrue(bool condition, string message = "Expected true")
        {
            if (!condition) throw new Exception(message);
        }

        public static void IsFalse(bool condition, string message = "Expected false")
        {
            if (condition) throw new Exception(message);
        }

        public static void AreEqual<T>(T expected, T actual, string message = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception((message ?? "Values not equal") + $" | Expected: {expected}, Actual: {actual}");
            }
        }

        public static void CollectionEquals<T>(IList<T> expected, IList<T> actual, string message = null)
        {
            if (expected.Count != actual.Count || !expected.SequenceEqual(actual))
            {
                throw new Exception((message ?? "Collections not equal")
                    + $" | Expected: [{string.Join(", ", expected)}], Actual: [{string.Join(", ", actual)}]");
            }
        }
    }

    internal static class Program
    {
        private static int Main()
        {
            var tests = new List<(string Name, Action Test)>
            {
                ("DeckHasExact16CardsAndSum14", DeckHasExact16CardsAndSum14),
                ("Victory_Priority1_AlienImprisonedWinsOverAll", Victory_Priority1_AlienImprisonedWinsOverAll),
                ("Victory_Priority2_InfectedWinsOnPreservationFail", Victory_Priority2_InfectedWinsOnPreservationFail),
                ("Victory_Priority3_CriminalAndAccompliceWinWhenNotImprisoned", Victory_Priority3_CriminalAndAccompliceWinWhenNotImprisoned),
                ("Victory_Priority4_StudentsWinWhenCriminalImprisonedAndPreservationSuccess", Victory_Priority4_StudentsWinWhenCriminalImprisonedAndPreservationSuccess),
                ("Victory_DoubtTieMeansNoOneImprisoned", Victory_DoubtTieMeansNoOneImprisoned),
                ("Victory_Priority5_HomeGoerWinsWhenNoHigherPriorityWins", Victory_Priority5_HomeGoerWinsWhenNoHigherPriorityWins),
                ("Victory_NoOneWinsFallback", Victory_NoOneWinsFallback),
            };

            int passed = 0;
            int failed = 0;

            foreach (var (name, test) in tests)
            {
                try
                {
                    test();
                    Console.WriteLine($"[PASS] {name}");
                    passed++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[FAIL] {name}: {ex.Message}");
                    failed++;
                }
            }

            Console.WriteLine($"Summary: {passed}/{tests.Count} passed, {failed} failed.");
            return failed == 0 ? 0 : 1;
        }

        private static GameState CreateEndgameState(
            CardType[] finalHands,
            CardType[] preservationCards,
            CardType[][] doubtCards)
        {
            var state = GameState.CreateEmpty();
            int nextId = 1;
            for (int p = 0; p < 4; p++)
            {
                state.Players[p].Hand.Add(CardInstance.Create(nextId++, finalHands[p]));
                if (doubtCards != null && doubtCards[p] != null)
                {
                    foreach (var ct in doubtCards[p])
                    {
                        state.Players[p].DoubtCards.Add(CardInstance.Create(nextId++, ct));
                    }
                }
            }

            if (preservationCards != null)
            {
                foreach (var ct in preservationCards)
                {
                    state.PreservationZone.Add(CardInstance.Create(nextId++, ct));
                }
            }

            return state;
        }

        private static void DeckHasExact16CardsAndSum14()
        {
            var deck = CardSpec.CreateStandardDeck();
            Assert.AreEqual(16, deck.Count, "Standard 4-player deck must have 16 cards");
            Assert.AreEqual(14, deck.Sum(c => c.Value), "Total deck value must be 14");
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.President));
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.Prisoner));
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.Alien));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.News));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.Book));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.Discipline));
            Assert.AreEqual(16, deck.Select(c => c.InstanceId).Distinct().Count(), "InstanceIds must be unique");
        }

        private static void Victory_Priority1_AlienImprisonedWinsOverAll()
        {
            var state = CreateEndgameState(
                new[] { CardType.Alien, CardType.InfectedPerson, CardType.Prisoner, CardType.President },
                new[] { CardType.YoungLady }, // sum = 1 < 6 (preservation failed)
                new[]
                {
                    new[] { CardType.President }, // player 0 doubt = 3 (imprisoned!)
                    new[] { CardType.Book },      // doubt = 1
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var result = VictoryResolver.Resolve(state, 6);
            Assert.AreEqual(0, result.ImprisonedPlayerId);
            Assert.AreEqual(1, result.WinningPriority);
            Assert.AreEqual(EndgameOutcomeType.AlienWin, result.Outcome);
            Assert.CollectionEquals(new[] { 0 }, result.WinnerPlayerIds);
        }

        private static void Victory_Priority2_InfectedWinsOnPreservationFail()
        {
            var state = CreateEndgameState(
                new[] { CardType.Monitor, CardType.InfectedPerson, CardType.Prisoner, CardType.Accomplice },
                new[] { CardType.President, CardType.TopStudent }, // sum = 5 < 6
                new[]
                {
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var result = VictoryResolver.Resolve(state, 6);
            Assert.AreEqual(-1, result.ImprisonedPlayerId);
            Assert.IsFalse(result.IsPreservationSuccess);
            Assert.AreEqual(2, result.WinningPriority);
            Assert.AreEqual(EndgameOutcomeType.InfectedWin, result.Outcome);
            Assert.CollectionEquals(new[] { 1 }, result.WinnerPlayerIds);
        }

        private static void Victory_Priority3_CriminalAndAccompliceWinWhenNotImprisoned()
        {
            var state = CreateEndgameState(
                new[] { CardType.President, CardType.Prisoner, CardType.Accomplice, CardType.Monitor },
                new[] { CardType.TopStudent, CardType.YoungLady, CardType.News, CardType.Book, CardType.Discipline }, // sum = 6
                new[]
                {
                    new[] { CardType.HealthCare }, // doubt = 1 (player 0 imprisoned)
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var result = VictoryResolver.Resolve(state, 6);
            Assert.IsTrue(result.IsPreservationSuccess);
            Assert.AreEqual(0, result.ImprisonedPlayerId);
            Assert.AreEqual(3, result.WinningPriority);
            Assert.AreEqual(EndgameOutcomeType.CriminalWin, result.Outcome);
            Assert.CollectionEquals(new[] { 1, 2 }, result.WinnerPlayerIds);
        }

        private static void Victory_Priority4_StudentsWinWhenCriminalImprisonedAndPreservationSuccess()
        {
            var state = CreateEndgameState(
                new[] { CardType.President, CardType.Prisoner, CardType.Monitor, CardType.HomeGoer },
                new[] { CardType.TopStudent, CardType.YoungLady, CardType.News, CardType.Book, CardType.Discipline }, // sum = 6
                new[]
                {
                    Array.Empty<CardType>(),
                    new[] { CardType.HealthCare, CardType.Book }, // player 1 (Prisoner) doubt = 2 (imprisoned)
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var result = VictoryResolver.Resolve(state, 6);
            Assert.IsTrue(result.IsPreservationSuccess);
            Assert.AreEqual(1, result.ImprisonedPlayerId);
            Assert.AreEqual(4, result.WinningPriority);
            Assert.AreEqual(EndgameOutcomeType.StudentWin, result.Outcome);
            Assert.CollectionEquals(new[] { 0, 2 }, result.WinnerPlayerIds);
        }

        private static void Victory_DoubtTieMeansNoOneImprisoned()
        {
            var state = CreateEndgameState(
                new[] { CardType.Alien, CardType.Prisoner, CardType.President, CardType.Monitor },
                new[] { CardType.President, CardType.TopStudent, CardType.News }, // sum = 6
                new[]
                {
                    new[] { CardType.Monitor },    // doubt = 2
                    new[] { CardType.TopStudent }, // doubt = 2 (tie!)
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var result = VictoryResolver.Resolve(state, 6);
            Assert.AreEqual(-1, result.ImprisonedPlayerId, "Tied highest doubt must imprison nobody");
            Assert.AreEqual(3, result.WinningPriority, "Because Prisoner is not imprisoned, Prisoner wins");
            Assert.CollectionEquals(new[] { 1 }, result.WinnerPlayerIds);
        }

        private static void Victory_Priority5_HomeGoerWinsWhenNoHigherPriorityWins()
        {
            var state = CreateEndgameState(
                new[] { CardType.President, CardType.Prisoner, CardType.HomeGoer, CardType.Monitor },
                new[] { CardType.News, CardType.Book }, // sum = 2 < 6 (preservation failed, no Infected in hand)
                new[]
                {
                    Array.Empty<CardType>(),
                    new[] { CardType.TopStudent }, // Prisoner imprisoned!
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var result = VictoryResolver.Resolve(state, 6);
            Assert.AreEqual(5, result.WinningPriority);
            Assert.AreEqual(EndgameOutcomeType.HomeGoerWin, result.Outcome);
            Assert.CollectionEquals(new[] { 2 }, result.WinnerPlayerIds);
        }

        private static void Victory_NoOneWinsFallback()
        {
            var state = CreateEndgameState(
                new[] { CardType.President, CardType.Prisoner, CardType.Monitor, CardType.Accomplice },
                new[] { CardType.News }, // sum = 1 < 6 (no Infected, no HomeGoer, Prisoner imprisoned)
                new[]
                {
                    Array.Empty<CardType>(),
                    new[] { CardType.TopStudent }, // Prisoner imprisoned
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var result = VictoryResolver.Resolve(state, 6);
            Assert.AreEqual(0, result.WinningPriority);
            Assert.AreEqual(EndgameOutcomeType.NoWinner, result.Outcome);
            Assert.AreEqual(0, result.WinnerPlayerIds.Count);
        }
    }
}
