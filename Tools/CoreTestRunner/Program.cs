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
                ("Knowledge_SelfPlacedPreservationOrDoubtIsRemembered", Knowledge_SelfPlacedPreservationOrDoubtIsRemembered),
                ("Knowledge_BookAndDisciplineRecordKnownCards", Knowledge_BookAndDisciplineRecordKnownCards),
                ("Knowledge_CardMovedUnknownInvalidatesMemory", Knowledge_CardMovedUnknownInvalidatesMemory),
                ("Knowledge_DeepCopyAndRestoreMatchesOriginal", Knowledge_DeepCopyAndRestoreMatchesOriginal),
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

        private static void Knowledge_SelfPlacedPreservationOrDoubtIsRemembered()
        {
            var tracker = new PlayerKnowledgeTracker();
            var card = CardInstance.Create(10, CardType.President);
            tracker.ObserveCard(0, card);

            Assert.IsTrue(tracker.TryGetKnownType(0, 10, out var knownType));
            Assert.AreEqual(CardType.President, knownType);
            Assert.IsFalse(tracker.TryGetKnownType(1, 10, out _));
        }

        private static void Knowledge_BookAndDisciplineRecordKnownCards()
        {
            var tracker = new PlayerKnowledgeTracker();
            var cards = new List<CardInstance>
            {
                CardInstance.Create(1, CardType.Monitor),
                CardInstance.Create(2, CardType.Alien)
            };

            tracker.ObserveAll(2, cards);
            Assert.IsTrue(tracker.TryGetKnownType(2, 1, out var t1));
            Assert.AreEqual(CardType.Monitor, t1);
            Assert.IsTrue(tracker.TryGetKnownType(2, 2, out var t2));
            Assert.AreEqual(CardType.Alien, t2);
            Assert.IsFalse(tracker.TryGetKnownType(0, 1, out _));
        }

        private static void Knowledge_CardMovedUnknownInvalidatesMemory()
        {
            var tracker = new PlayerKnowledgeTracker();
            var c1 = CardInstance.Create(5, CardType.Prisoner);
            var c2 = CardInstance.Create(6, CardType.Book);
            tracker.ObserveCard(0, c1);
            tracker.ObserveCard(0, c2);
            tracker.ObserveCard(1, c1);

            tracker.ForgetCardForAllExcept(5, keepViewerId: 1);
            Assert.IsFalse(tracker.TryGetKnownType(0, 5, out _), "Viewer 0 memory must invalidate to unknown");
            Assert.IsTrue(tracker.TryGetKnownType(1, 5, out var t), "Kept viewer 1 retains memory");
            Assert.AreEqual(CardType.Prisoner, t);
            Assert.IsTrue(tracker.TryGetKnownType(0, 6, out _), "Unrelated card remains known");
        }

        private static void Knowledge_DeepCopyAndRestoreMatchesOriginal()
        {
            var tracker = new PlayerKnowledgeTracker();
            tracker.ObserveCard(0, CardInstance.Create(3, CardType.TopStudent));
            tracker.RecordTopStudentResponse(0, 2, true);

            var dto = tracker.ExportDto();
            var restored = new PlayerKnowledgeTracker();
            restored.ImportDto(dto);

            Assert.IsTrue(restored.TryGetKnownType(0, 3, out var ct));
            Assert.AreEqual(CardType.TopStudent, ct);
            Assert.IsTrue(restored.DidPlayerRespondToTopStudent(0, 2));
            Assert.IsFalse(restored.DidPlayerRespondToTopStudent(0, 1));
        }
    }
}
