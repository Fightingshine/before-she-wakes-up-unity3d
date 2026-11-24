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

    internal sealed class CapturingPolicy : IAIPlayerPolicy
    {
        public PlayerObservation CapturedObservation;

        public void RequestTurnAction(PlayerObservation observation, Action<ObservedTurnAction> onChosen)
        {
            CapturedObservation = observation;
            var card = observation.OwnHand.First(item => item.SelectionToken >= 0);
            onChosen(new ObservedTurnAction(card.SelectionToken, PlayActionType.Preservation, -1, "", ""));
        }

        public void RequestSelectTargetPlayer(PlayerObservation observation, TargetPlayerRequest request, Action<int> onChosen)
        {
            CapturedObservation = observation;
            onChosen(request.CandidatePlayerIds[0]);
        }

        public void RequestSelectHandCard(PlayerObservation observation, HandCardRequest request, Action<int> onChosen)
        {
            CapturedObservation = observation;
            onChosen(request.CandidateTokens.Count > 0 ? request.CandidateTokens[0] : -1);
        }

        public void RequestSelectZoneCard(PlayerObservation observation, ZoneCardRequest request, Action<int> onChosen)
        {
            CapturedObservation = observation;
            onChosen(request.Options.Count > 0 ? request.Options[0].Token : -1);
        }

        public void RequestAlienBluff(PlayerObservation observation, AlienBluffRequest request, Action<bool> onChosen)
        {
            CapturedObservation = observation;
            onChosen(false);
        }}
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
                ("Knowledge_BlindMovementPreservesTypeAsUnlocatedKnowledge", Knowledge_BlindMovementPreservesTypeAsUnlocatedKnowledge),
                ("Knowledge_DeepCopyAndRestoreMatchesOriginal", Knowledge_DeepCopyAndRestoreMatchesOriginal),
                ("Knowledge_TopStudentCheckHistoryIsViewerScopedAndRoundTrips", Knowledge_TopStudentCheckHistoryIsViewerScopedAndRoundTrips),
                ("Knowledge_BlindFaceDownPlayInvalidatesOpponentHandIdentityMapping", Knowledge_BlindFaceDownPlayInvalidatesOpponentHandIdentityMapping),
                ("Knowledge_BlindDoubtPlayInvalidatesSpectatorButNotOwnerKnowledge", Knowledge_BlindDoubtPlayInvalidatesSpectatorButNotOwnerKnowledge),
                ("Knowledge_PublicFaceUpPlayPreservesUnmovedKnownHandCard", Knowledge_PublicFaceUpPlayPreservesUnmovedKnownHandCard),
                ("AI_ReasoningHintDoesNotLabelPrivateTopStudentCluePublic", AI_ReasoningHintDoesNotLabelPrivateTopStudentCluePublic),
                ("Rules_StartGame_Deals4EachAndPresidentStarts", Rules_StartGame_Deals4EachAndPresidentStarts),
                ("Rules_PrisonerCannotBePlayedInAnyMode", Rules_PrisonerCannotBePlayedInAnyMode),
                ("Rules_Monitor_SwapsChosenCardsBetweenTwoPlayers", Rules_Monitor_SwapsChosenCardsBetweenTwoPlayers),
                ("Rules_TopStudent_RevealsPrisonerAndOptionalAlienBluff", Rules_TopStudent_RevealsPrisonerAndOptionalAlienBluff),
                ("Rules_YoungLady_DrawsRandomCardAndReturnsChosenCard", Rules_YoungLady_DrawsRandomCardAndReturnsChosenCard),
                ("Rules_News_PassesOneCardClockwiseForAll4Players", Rules_News_PassesOneCardClockwiseForAll4Players),
                ("Rules_Book_RevealsPreservationCardsAndUpdatesKnowledge", Rules_Book_RevealsPreservationCardsAndUpdatesKnowledge),
                ("Rules_Discipline_RevealsTargetHandAndUpdatesKnowledge", Rules_Discipline_RevealsTargetHandAndUpdatesKnowledge),
                ("Rules_HealthCare_TakesOtherPlayersNonHealthCareFaceUpCard", Rules_HealthCare_TakesOtherPlayersNonHealthCareFaceUpCard),
                ("Rules_HealthCare_StealingInfectedCancelsOwnersDelayedTrigger", Rules_HealthCare_StealingInfectedCancelsOwnersDelayedTrigger),
                ("Rules_HomeGoer_SwapsHandWithPreservationSlotAndAllowsPrisoner", Rules_HomeGoer_SwapsHandWithPreservationSlotAndAllowsPrisoner),
                ("Rules_Accomplice_TransfersDoubtCardBetweenPlayers", Rules_Accomplice_TransfersDoubtCardBetweenPlayers),
                ("Rules_Infected_TriggersOnceOnNextTurnStartEvenFrom1CardHand", Rules_Infected_TriggersOnceOnNextTurnStartEvenFrom1CardHand),
                ("Rules_OneCardAutoSkipAndEndgameWhenAll4Have1Card", Rules_OneCardAutoSkipAndEndgameWhenAll4Have1Card),
                ("Rules_PublicActionHistoryDoesNotExposeFaceDownIdentity", Rules_PublicActionHistoryDoesNotExposeFaceDownIdentity),
                ("AI_ThreePersonalitiesHaveDistinctProfilesAndProduceDialogue", AI_ThreePersonalitiesHaveDistinctProfilesAndProduceDialogue),
                ("AI_AlienBluffRespectsPersonalityWeight", AI_AlienBluffRespectsPersonalityWeight),
                ("AI_Baseline_ReportsOutcomesAndPreservesDeckAcrossSeeds", AI_Baseline_ReportsOutcomesAndPreservesDeckAcrossSeeds),
                ("AIObservation_PolicyContractContainsNoAuthorityStateTypes", AIObservation_PolicyContractContainsNoAuthorityStateTypes),
                ("AI_MemoryAgentPassesOnlyObservationToPolicy", AI_MemoryAgentPassesOnlyObservationToPolicy),
                ("AIObservation_ObservedPlayerCopiesAndProtectsCollections", AIObservation_ObservedPlayerCopiesAndProtectsCollections),
                ("Observation_FactoryHidesUnknownCardsAndInternalIds", Observation_FactoryHidesUnknownCardsAndInternalIds),
                ("Sampler_RespectsDeckMultiplicityKnownTypesAndZoneCapacity", Sampler_RespectsDeckMultiplicityKnownTypesAndZoneCapacity),
                ("Sampler_RejectsImpossibleKnowledgeWithoutReadingTruth", Sampler_RejectsImpossibleKnowledgeWithoutReadingTruth),
                ("Sampler_DoesNotUseOtherPlayersPrivateMemoryValues", Sampler_DoesNotUseOtherPlayersPrivateMemoryValues),
                ("Snapshot_RoundTripMidMatchPreservesExactStateAndContinuesToEnd", Snapshot_RoundTripMidMatchPreservesExactStateAndContinuesToEnd),
                ("Snapshot_CloneSupportsLegacyNullPublicHistory", Snapshot_CloneSupportsLegacyNullPublicHistory),
                ("StressTest_100FullAIMatches_ZeroExceptionsZeroDeadlocks", StressTest_100FullAIMatches_ZeroExceptionsZeroDeadlocks),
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
            Assert.IsTrue(tracker.TryGetKnownType(0, 5, out var rememberedType), "Type memory survives while location becomes uncertain");
            Assert.AreEqual(CardType.Prisoner, rememberedType);
            var located = typeof(PlayerKnowledgeTracker).GetMethod("TryGetLocatedKnownType");
            Assert.IsTrue(located != null, "Located type query must exist");
            object[] viewerArgs = { 0, 5, null };
            Assert.IsFalse((bool)located.Invoke(tracker, viewerArgs), "Blindly moved card must not be bound to a zone");
            object[] ownerArgs = { 1, 5, null };
            Assert.IsTrue((bool)located.Invoke(tracker, ownerArgs), "Authorized viewer retains the card location");
            Assert.AreEqual(CardType.Prisoner, ownerArgs[2]);
            object[] unrelatedArgs = { 0, 6, null };
            Assert.IsTrue((bool)located.Invoke(tracker, unrelatedArgs), "Unrelated located card remains known");
        }

        private static void Knowledge_BlindMovementPreservesTypeAsUnlocatedKnowledge()
        {
            var tracker = new PlayerKnowledgeTracker();
            tracker.ObserveCard(0, CardInstance.Create(10, CardType.Monitor));
            tracker.ForgetCardForAllExcept(10, keepViewerId: 1);
            var method = typeof(PlayerKnowledgeTracker).GetMethod("GetUnlocatedKnownCardTypes");
            Assert.IsTrue(method != null, "Unlocated type knowledge API must exist");
            var values = (System.Collections.IList)method.Invoke(tracker, new object[] { 0 });
            Assert.AreEqual(1, values.Count);
            Assert.AreEqual(CardType.Monitor, values[0]);
            Assert.AreEqual(0, ((System.Collections.IList)method.Invoke(tracker, new object[] { 1 })).Count);
        }

        private static void Knowledge_TopStudentCheckHistoryIsViewerScopedAndRoundTrips()
        {
            var record = typeof(PlayerKnowledgeTracker).GetMethod("RecordTopStudentCheck");
            var getter = typeof(PlayerKnowledgeTracker).GetMethod("GetTopStudentChecks");
            Assert.IsTrue(record != null && getter != null, "TopStudent history API must exist");
            var tracker = new PlayerKnowledgeTracker();
            record.Invoke(tracker, new object[] { 0, 3, 1, new[] { 2 } });
            Assert.AreEqual(1, ((System.Collections.ICollection)getter.Invoke(tracker, new object[] { 0 })).Count);
            Assert.AreEqual(0, ((System.Collections.ICollection)getter.Invoke(tracker, new object[] { 1 })).Count);
            Assert.IsTrue(tracker.DidPlayerRespondToTopStudent(0, 2));

            var restored = new PlayerKnowledgeTracker();
            restored.ImportDto(tracker.ExportDto());
            var checks = (System.Collections.IList)getter.Invoke(restored, new object[] { 0 });
            Assert.AreEqual(1, checks.Count);
            Assert.AreEqual(1, (int)checks[0].GetType().GetProperty("UserPlayerId").GetValue(checks[0]));
        }
        private static void Knowledge_BlindFaceDownPlayInvalidatesOpponentHandIdentityMapping()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book },
                new[] { CardType.News, CardType.Discipline },
                new[] { CardType.Prisoner, CardType.HomeGoer },
                new[] { CardType.YoungLady, CardType.Alien }
            }, startTurnPlayerId: 1);
            var played = engine.State.Players[1].Hand[0];
            var remained = engine.State.Players[1].Hand[1];
            engine.Knowledge.ObserveAll(0, engine.State.Players[1].Hand);
            engine.StepSingleTurn();
            Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, played.InstanceId, out _));
            Assert.IsFalse(engine.Knowledge.TryGetLocatedKnownType(0, played.InstanceId, out _));
            Assert.IsFalse(engine.Knowledge.TryGetKnownType(0, remained.InstanceId, out _),
                "A spectator cannot identify which card remained after a face-down choice");
        }

        private static void Knowledge_BlindDoubtPlayInvalidatesSpectatorButNotOwnerKnowledge()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book },
                new[] { CardType.News, CardType.Discipline },
                new[] { CardType.Prisoner, CardType.HomeGoer },
                new[] { CardType.YoungLady, CardType.Alien }
            }, startTurnPlayerId: 1);
            var played = engine.State.Players[1].Hand[0];
            var remained = engine.State.Players[1].Hand[1];
            engine.Knowledge.ObserveAll(0, engine.State.Players[1].Hand);
            agents[1].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = played.InstanceId,
                ActionType = PlayActionType.Doubt,
                TargetPlayerId = 2
            };

            engine.StepSingleTurn();

            Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, played.InstanceId, out _));
            Assert.IsFalse(engine.Knowledge.TryGetLocatedKnownType(0, played.InstanceId, out _));
            Assert.IsFalse(engine.Knowledge.TryGetKnownType(0, remained.InstanceId, out _),
                "Observers cannot map the remaining hand after a blind doubt play");
            Assert.IsTrue(engine.Knowledge.TryGetKnownType(1, remained.InstanceId, out var ownerKnown));
            Assert.AreEqual(CardType.Discipline, ownerKnown);
        }
        private static void Knowledge_PublicFaceUpPlayPreservesUnmovedKnownHandCard()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book },
                new[] { CardType.President, CardType.Discipline },
                new[] { CardType.Prisoner, CardType.HomeGoer },
                new[] { CardType.YoungLady, CardType.Alien }
            }, startTurnPlayerId: 1);
            var played = engine.State.Players[1].Hand[0];
            var remained = engine.State.Players[1].Hand[1];
            engine.Knowledge.ObserveAll(0, engine.State.Players[1].Hand);
            agents[1].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = played.InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            engine.StepSingleTurn();
            Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, played.InstanceId, out var publicType));
            Assert.AreEqual(CardType.President, publicType);
            Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, remained.InstanceId, out var knownType));
            Assert.AreEqual(CardType.Discipline, knownType);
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

        private sealed class ScriptedAgent : IPlayerAgent
        {
            public int PlayerId { get; }
            public Func<GameState, PlayerKnowledgeTracker, TurnActionChoice> OnTurnAction;
            public Func<GameState, List<int>, int> OnSelectTarget;
            public Func<GameState, List<int>, bool, int> OnSelectHandCard;
            public Func<GameState, ZonePickContext, bool, int> OnSelectZoneCard;
            public Func<GameState, int, bool> OnAlienBluff;
            public List<PrivateRevealInfo> ReceivedPrivates = new List<PrivateRevealInfo>();

            public ScriptedAgent(int playerId)
            {
                PlayerId = playerId;
            }

            public void RequestTurnAction(GameState state, PlayerKnowledgeTracker knowledge, Action<TurnActionChoice> onChosen)
            {
                if (OnTurnAction != null)
                {
                    onChosen(OnTurnAction(state, knowledge));
                    return;
                }

                // Default fallback: play first non-Prisoner card to Preservation
                var hand = state.Players[PlayerId].Hand;
                var card = hand.First(c => c.Type != CardType.Prisoner);
                onChosen(new TurnActionChoice
                {
                    CardInstanceId = card.InstanceId,
                    ActionType = PlayActionType.Preservation
                });
            }

            public void RequestSelectTargetPlayer(GameState state, PlayerKnowledgeTracker knowledge, string prompt, List<int> candidatePlayerIds, Action<int> onChosen)
            {
                onChosen(OnSelectTarget != null ? OnSelectTarget(state, candidatePlayerIds) : candidatePlayerIds[0]);
            }

            public void RequestSelectHandCard(GameState state, PlayerKnowledgeTracker knowledge, string prompt, List<int> candidateCardIds, bool allowSkip, Action<int> onChosen)
            {
                onChosen(OnSelectHandCard != null ? OnSelectHandCard(state, candidateCardIds, allowSkip) : candidateCardIds[0]);
            }

            public void RequestSelectZoneCard(GameState state, PlayerKnowledgeTracker knowledge, ZonePickContext context, bool allowSkip, Action<int> onChosen)
            {
                onChosen(OnSelectZoneCard != null ? OnSelectZoneCard(state, context, allowSkip) : context.Options[0].CardInstanceId);
            }

            public void RequestAlienBluff(GameState state, PlayerKnowledgeTracker knowledge, int topStudentUserId, Action<bool> onChosen)
            {
                onChosen(OnAlienBluff != null && OnAlienBluff(state, topStudentUserId));
            }

            public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged)
            {
                ReceivedPrivates.Add(info);
                onAcknowledged();
            }
        }

        private static (GameRulesEngine Engine, ScriptedAgent[] Agents) CreateCustomEngine(
            CardType[][] hands,
            int startTurnPlayerId = 0,
            CardType[] preservation = null,
            CardType[][] doubts = null,
            CardType[][] faceUps = null)
        {
            var state = GameState.CreateEmpty();
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = startTurnPlayerId;
            var knowledge = new PlayerKnowledgeTracker();
            int nextId = 1;

            for (int p = 0; p < 4; p++)
            {
                foreach (var ct in hands[p])
                {
                    var card = CardInstance.Create(nextId++, ct);
                    card.Zone = CardZone.Hand;
                    card.OwnerPlayerId = p;
                    state.Players[p].Hand.Add(card);
                    knowledge.ObserveCard(p, card);
                }

                if (doubts != null && doubts[p] != null)
                {
                    foreach (var ct in doubts[p])
                    {
                        var card = CardInstance.Create(nextId++, ct);
                        card.Zone = CardZone.Doubt;
                        card.OwnerPlayerId = p;
                        state.Players[p].DoubtCards.Add(card);
                    }
                }

                if (faceUps != null && faceUps[p] != null)
                {
                    foreach (var ct in faceUps[p])
                    {
                        var card = CardInstance.Create(nextId++, ct);
                        card.Zone = CardZone.FaceUp;
                        card.OwnerPlayerId = p;
                        card.IsFaceUp = true;
                        state.Players[p].FaceUpCards.Add(card);
                        knowledge.ObserveByAll(card);
                    }
                }
            }

            if (preservation != null)
            {
                foreach (var ct in preservation)
                {
                    var card = CardInstance.Create(nextId++, ct);
                    card.Zone = CardZone.Preservation;
                    card.OwnerPlayerId = -1;
                    state.PreservationZone.Add(card);
                }
            }

            var agents = new ScriptedAgent[4];
            for (int p = 0; p < 4; p++) agents[p] = new ScriptedAgent(p);

            var engine = new GameRulesEngine();
            engine.LoadCustomStateForTest(state, knowledge, agents, seed: 42);
            return (engine, agents);
        }

        private static void Rules_StartGame_Deals4EachAndPresidentStarts()
        {
            var agents = new ScriptedAgent[4];
            for (int i = 0; i < 4; i++) agents[i] = new ScriptedAgent(i);
            var engine = new GameRulesEngine();
            engine.StartNewMatch(agents, seed: 123, autoRunFirstTurn: false);

            Assert.AreEqual(GamePhase.InProgress, engine.State.Phase);
            Assert.AreEqual(16, engine.State.TotalCardCount());
            int presidentOwner = -1;
            for (int p = 0; p < 4; p++)
            {
                Assert.AreEqual(4, engine.State.Players[p].Hand.Count);
                if (engine.State.Players[p].HasHandCardType(CardType.President))
                    presidentOwner = p;
            }
            Assert.IsTrue(presidentOwner >= 0);
            Assert.AreEqual(presidentOwner, engine.State.CurrentTurnPlayerId);
        }

        private static void Rules_PrisonerCannotBePlayedInAnyMode()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Prisoner, CardType.President },
                new[] { CardType.Monitor, CardType.Book },
                new[] { CardType.News, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });

            var prisoner = engine.State.Players[0].Hand.First(c => c.Type == CardType.Prisoner);
            Assert.IsFalse(engine.ValidateTurnAction(0, new TurnActionChoice { CardInstanceId = prisoner.InstanceId, ActionType = PlayActionType.FaceUpSkill }, out _));
            Assert.IsFalse(engine.ValidateTurnAction(0, new TurnActionChoice { CardInstanceId = prisoner.InstanceId, ActionType = PlayActionType.Preservation }, out _));
            Assert.IsFalse(engine.ValidateTurnAction(0, new TurnActionChoice { CardInstanceId = prisoner.InstanceId, ActionType = PlayActionType.Doubt, TargetPlayerId = 1 }, out _));

            var president = engine.State.Players[0].Hand.First(c => c.Type == CardType.President);
            Assert.IsTrue(engine.ValidateTurnAction(0, new TurnActionChoice { CardInstanceId = president.InstanceId, ActionType = PlayActionType.FaceUpSkill }, out _));
            Assert.IsFalse(engine.ValidateTurnAction(0, new TurnActionChoice { CardInstanceId = president.InstanceId, ActionType = PlayActionType.Doubt, TargetPlayerId = 0 }, out _), "Cannot doubt self");
        }

        private static void Rules_Monitor_SwapsChosenCardsBetweenTwoPlayers()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Monitor, CardType.Prisoner },
                new[] { CardType.President, CardType.Book },
                new[] { CardType.News, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });

            var monitor = engine.State.Players[0].Hand.First(c => c.Type == CardType.Monitor);
            var prisoner = engine.State.Players[0].Hand.First(c => c.Type == CardType.Prisoner);
            var president = engine.State.Players[1].Hand.First(c => c.Type == CardType.President);

            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = monitor.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectTarget = (s, cands) => 1;
            agents[0].OnSelectHandCard = (s, cands, _) => prisoner.InstanceId;
            agents[1].OnSelectHandCard = (s, cands, _) => president.InstanceId;

            engine.StepSingleTurn();

            Assert.IsTrue(engine.State.Players[0].HasHandCardType(CardType.President));
            Assert.IsFalse(engine.State.Players[0].HasHandCardType(CardType.Prisoner));
            Assert.IsTrue(engine.State.Players[1].HasHandCardType(CardType.Prisoner));
            Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, prisoner.InstanceId, out var t0) && t0 == CardType.Prisoner);
            Assert.IsTrue(engine.Knowledge.TryGetKnownType(1, president.InstanceId, out var t1) && t1 == CardType.President);
        }

        private static void Rules_TopStudent_RevealsPrisonerAndOptionalAlienBluff()
        {
            // Case 1: Alien chooses to bluff -> 2 responders (player 1 Prisoner, player 3 Alien)
            var (engine1, agents1) = CreateCustomEngine(new[]
            {
                new[] { CardType.TopStudent, CardType.Book },
                new[] { CardType.Prisoner, CardType.News },
                new[] { CardType.Monitor, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });

            var ts1 = engine1.State.Players[0].Hand.First(c => c.Type == CardType.TopStudent);
            agents1[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = ts1.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents1[3].OnAlienBluff = (s, user) => true;

            engine1.StepSingleTurn();
            Assert.AreEqual(1, agents1[0].ReceivedPrivates.Count);
            Assert.CollectionEquals(new[] { 1, 3 }, agents1[0].ReceivedPrivates[0].ResponderPlayerIds);

            // Case 2: Alien declines bluff -> 1 responder (player 1 Prisoner)
            var (engine2, agents2) = CreateCustomEngine(new[]
            {
                new[] { CardType.TopStudent, CardType.Book },
                new[] { CardType.Prisoner, CardType.News },
                new[] { CardType.Monitor, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });
            var ts2 = engine2.State.Players[0].Hand.First(c => c.Type == CardType.TopStudent);
            agents2[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = ts2.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents2[3].OnAlienBluff = (s, user) => false;

            engine2.StepSingleTurn();
            Assert.CollectionEquals(new[] { 1 }, agents2[0].ReceivedPrivates[0].ResponderPlayerIds);
        }

        private static void Rules_YoungLady_DrawsRandomCardAndReturnsChosenCard()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.YoungLady, CardType.Prisoner },
                new[] { CardType.President },
                new[] { CardType.News, CardType.Book },
                new[] { CardType.Alien, CardType.HomeGoer }
            });

            var yl = engine.State.Players[0].Hand.First(c => c.Type == CardType.YoungLady);
            var prisoner = engine.State.Players[0].Hand.First(c => c.Type == CardType.Prisoner);

            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = yl.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectTarget = (s, cands) => 1;
            agents[0].OnSelectHandCard = (s, cands, _) => prisoner.InstanceId; // return Prisoner to player 1!

            engine.StepSingleTurn();
            Assert.AreEqual(1, engine.State.Players[0].Hand.Count);
            Assert.AreEqual(CardType.President, engine.State.Players[0].Hand[0].Type);
            Assert.AreEqual(1, engine.State.Players[1].Hand.Count);
            Assert.AreEqual(CardType.Prisoner, engine.State.Players[1].Hand[0].Type);
        }

        private static void Rules_News_PassesOneCardClockwiseForAll4Players()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.News, CardType.Prisoner },
                new[] { CardType.President, CardType.Book },
                new[] { CardType.Monitor, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });

            var news = engine.State.Players[0].Hand.First(c => c.Type == CardType.News);
            var p0Pass = engine.State.Players[0].Hand.First(c => c.Type == CardType.Prisoner);
            var p1Pass = engine.State.Players[1].Hand.First(c => c.Type == CardType.President);
            var p2Pass = engine.State.Players[2].Hand.First(c => c.Type == CardType.Monitor);
            var p3Pass = engine.State.Players[3].Hand.First(c => c.Type == CardType.Alien);

            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = news.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectHandCard = (s, cands, _) => p0Pass.InstanceId;
            agents[1].OnSelectHandCard = (s, cands, _) => p1Pass.InstanceId;
            agents[2].OnSelectHandCard = (s, cands, _) => p2Pass.InstanceId;
            agents[3].OnSelectHandCard = (s, cands, _) => p3Pass.InstanceId;

            engine.StepSingleTurn();
            Assert.IsTrue(engine.State.Players[1].HasHandCardType(CardType.Prisoner));
            Assert.IsTrue(engine.State.Players[2].HasHandCardType(CardType.President));
            Assert.IsTrue(engine.State.Players[3].HasHandCardType(CardType.Monitor));
            Assert.IsTrue(engine.State.Players[0].HasHandCardType(CardType.Alien));
        }

        private static void Rules_Book_RevealsPreservationCardsAndUpdatesKnowledge()
        {
            var (engine, agents) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.Book, CardType.President },
                    new[] { CardType.Monitor, CardType.News },
                    new[] { CardType.Discipline, CardType.Alien },
                    new[] { CardType.HomeGoer, CardType.Prisoner }
                },
                preservation: new[] { CardType.TopStudent, CardType.YoungLady });

            var book = engine.State.Players[0].Hand.First(c => c.Type == CardType.Book);
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = book.InstanceId, ActionType = PlayActionType.FaceUpSkill };

            engine.StepSingleTurn();
            Assert.AreEqual(1, agents[0].ReceivedPrivates.Count);
            Assert.AreEqual(2, agents[0].ReceivedPrivates[0].RevealedCards.Count);
            foreach (var pc in engine.State.PreservationZone)
            {
                Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, pc.InstanceId, out var kt));
                Assert.AreEqual(pc.Type, kt);
            }
        }

        private static void Rules_Discipline_RevealsTargetHandAndUpdatesKnowledge()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Discipline, CardType.President },
                new[] { CardType.Prisoner, CardType.Alien },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.HomeGoer, CardType.Book }
            });

            var disc = engine.State.Players[0].Hand.First(c => c.Type == CardType.Discipline);
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = disc.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectTarget = (s, cands) => 1;

            engine.StepSingleTurn();
            Assert.AreEqual(1, agents[0].ReceivedPrivates.Count);
            Assert.AreEqual(2, agents[0].ReceivedPrivates[0].RevealedCards.Count);
            foreach (var c in engine.State.Players[1].Hand)
            {
                Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, c.InstanceId, out var kt));
                Assert.AreEqual(c.Type, kt);
            }
        }

        private static void Rules_HealthCare_TakesOtherPlayersNonHealthCareFaceUpCard()
        {
            var (engine, agents) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.HealthCare, CardType.President },
                    new[] { CardType.Monitor, CardType.News },
                    new[] { CardType.Discipline, CardType.Alien },
                    new[] { CardType.HomeGoer, CardType.Prisoner }
                },
                faceUps: new[]
                {
                    new[] { CardType.Book }, // own face-up should NOT be selectable
                    new[] { CardType.TopStudent },
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var hc = engine.State.Players[0].Hand.First(c => c.Type == CardType.HealthCare);
            var targetFaceUp = engine.State.Players[1].FaceUpCards[0];
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = hc.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectZoneCard = (s, ctx, _) =>
            {
                Assert.AreEqual(1, ctx.Options.Count, "Only other players' non-HealthCare face-up cards allowed");
                return targetFaceUp.InstanceId;
            };

            engine.StepSingleTurn();
            Assert.AreEqual(0, engine.State.Players[1].FaceUpCards.Count);
            Assert.IsTrue(engine.State.Players[0].HasHandCardType(CardType.TopStudent));
        }

        private static void Rules_HealthCare_StealingInfectedCancelsOwnersDelayedTrigger()
        {
            var (engine, agents) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.InfectedPerson, CardType.President, CardType.Book },
                    new[] { CardType.HealthCare, CardType.Monitor, CardType.News },
                    new[] { CardType.Discipline, CardType.Alien },
                    new[] { CardType.HomeGoer, CardType.Prisoner }
                },
                preservation: new[] { CardType.YoungLady });

            // Turn 0: Player 0 plays InfectedPerson face-up
            var inf = engine.State.Players[0].Hand.First(c => c.Type == CardType.InfectedPerson);
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = inf.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            engine.StepSingleTurn();
            Assert.AreEqual(1, engine.State.Players[0].FaceUpCards.Count);

            // Turn 1: Player 1 plays HealthCare to steal Player 0's face-up InfectedPerson
            var hc = engine.State.Players[1].Hand.First(c => c.Type == CardType.HealthCare);
            agents[1].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = hc.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[1].OnSelectZoneCard = (s, ctx, _) => inf.InstanceId;
            engine.StepSingleTurn();

            Assert.AreEqual(0, engine.State.Players[0].FaceUpCards.Count);
            Assert.IsTrue(engine.State.Players[1].HasHandCardType(CardType.InfectedPerson));

            // Turn 2 & 3: default plays; Turn 4 (Player 0 again): should NOT trigger Infection
            engine.StepSingleTurn();
            engine.StepSingleTurn();
            bool infectionPromptedForP0 = false;
            agents[0].OnSelectZoneCard = (s, ctx, _) => { infectionPromptedForP0 = true; return -1; };
            var p0Next = engine.State.Players[0].Hand.First(c => c.Type == CardType.Book);
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = p0Next.InstanceId, ActionType = PlayActionType.Preservation };
            engine.StepSingleTurn();
            Assert.IsFalse(infectionPromptedForP0, "Stolen InfectedPerson must not trigger for original owner");
        }

        private static void Rules_HomeGoer_SwapsHandWithPreservationSlotAndAllowsPrisoner()
        {
            var (engine, agents) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.HomeGoer, CardType.Prisoner },
                    new[] { CardType.President, CardType.Book },
                    new[] { CardType.Monitor, CardType.News },
                    new[] { CardType.Alien, CardType.Discipline }
                },
                preservation: new[] { CardType.TopStudent });

            var hg = engine.State.Players[0].Hand.First(c => c.Type == CardType.HomeGoer);
            var prisoner = engine.State.Players[0].Hand.First(c => c.Type == CardType.Prisoner);
            var presCard = engine.State.PreservationZone[0];

            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = hg.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectZoneCard = (s, ctx, _) => presCard.InstanceId;
            agents[0].OnSelectHandCard = (s, cands, _) => prisoner.InstanceId;

            engine.StepSingleTurn();
            Assert.AreEqual(CardType.TopStudent, engine.State.Players[0].Hand[0].Type);
            Assert.AreEqual(CardType.Prisoner, engine.State.PreservationZone[0].Type);
        }

        private static void Rules_Accomplice_TransfersDoubtCardBetweenPlayers()
        {
            var (engine, agents) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.Accomplice, CardType.President },
                    new[] { CardType.Monitor, CardType.News },
                    new[] { CardType.Discipline, CardType.Alien },
                    new[] { CardType.HomeGoer, CardType.Prisoner }
                },
                doubts: new[]
                {
                    Array.Empty<CardType>(),
                    new[] { CardType.TopStudent },
                    Array.Empty<CardType>(),
                    Array.Empty<CardType>()
                });

            var acc = engine.State.Players[0].Hand.First(c => c.Type == CardType.Accomplice);
            var doubtCard = engine.State.Players[1].DoubtCards[0];

            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = acc.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectZoneCard = (s, ctx, _) => doubtCard.InstanceId;
            agents[0].OnSelectTarget = (s, cands) =>
            {
                Assert.IsFalse(cands.Contains(1), "Must transfer to a DIFFERENT player");
                return 2;
            };

            engine.StepSingleTurn();
            Assert.AreEqual(0, engine.State.Players[1].DoubtCards.Count);
            Assert.AreEqual(1, engine.State.Players[2].DoubtCards.Count);
            Assert.AreEqual(doubtCard.InstanceId, engine.State.Players[2].DoubtCards[0].InstanceId);
        }

        private static void Rules_Infected_TriggersOnceOnNextTurnStartEvenFrom1CardHand()
        {
            var (engine, agents) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.InfectedPerson, CardType.President }, // drops to 1 card after playing Infected
                    new[] { CardType.Monitor, CardType.News, CardType.Book }, // still >1 card so game continues
                    new[] { CardType.Discipline },
                    new[] { CardType.HomeGoer }
                },
                preservation: new[] { CardType.TopStudent });

            var inf = engine.State.Players[0].Hand.First(c => c.Type == CardType.InfectedPerson);
            var pres = engine.State.PreservationZone[0];
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = inf.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            engine.StepSingleTurn(); // Turn 0: P0 plays Infected -> hand=1
            engine.StepSingleTurn(); // Turn 1: P1 plays -> hand=2
            engine.StepSingleTurn(); // Turn 2: P2 skipped (hand=1)
            engine.StepSingleTurn(); // Turn 3: P3 skipped (hand=1)

            // Now back to P0: P0 has 1 card, Infected triggers, takes pres card (now hand=2!), and must play 1 card!
            agents[0].OnSelectZoneCard = (s, ctx, _) => pres.InstanceId;
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = pres.InstanceId, ActionType = PlayActionType.Doubt, TargetPlayerId = 1 };
            engine.StepSingleTurn();

            Assert.IsTrue(inf.HasTriggeredInfection);
            Assert.AreEqual(1, engine.State.Players[0].Hand.Count);
            Assert.AreEqual(1, engine.State.Players[1].DoubtCards.Count);
        }

        private static void Rules_OneCardAutoSkipAndEndgameWhenAll4Have1Card()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President },
                new[] { CardType.Monitor, CardType.Book },
                new[] { CardType.Discipline },
                new[] { CardType.HomeGoer }
            });

            bool skippedP0 = false;
            bool ended = false;
            engine.OnGameEvent += evt =>
            {
                if (evt.EventType == GameEventType.TurnSkipped && evt.ActorPlayerId == 0) skippedP0 = true;
                if (evt.EventType == GameEventType.MatchEnded) ended = true;
            };

            engine.StepSingleTurn(); // P0 has 1 card -> auto skip
            Assert.IsTrue(skippedP0);
            Assert.AreEqual(GamePhase.InProgress, engine.State.Phase);

            engine.StepSingleTurn(); // P1 plays 1 card -> all 4 now have 1 card -> Endgame!
            Assert.IsTrue(ended);
            Assert.AreEqual(GamePhase.Endgame, engine.State.Phase);
        }

        private static void Rules_PublicActionHistoryDoesNotExposeFaceDownIdentity()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.Discipline, CardType.HealthCare },
                new[] { CardType.HomeGoer, CardType.Accomplice }
            });
            engine.StepSingleTurn();

            var historyField = typeof(GameState).GetField("PublicActionHistory");
            Assert.IsTrue(historyField != null, "GameState must keep structured public action history");
            var records = (System.Collections.IList)historyField.GetValue(engine.State);
            Assert.AreEqual(1, records.Count);
            var record = records[0];
            Assert.IsFalse((bool)record.GetType().GetField("HasPublicCardType").GetValue(record));
            Assert.IsTrue(record.GetType().GetField("CardInstanceId") == null);
        }
        private static void AI_ReasoningHintDoesNotLabelPrivateTopStudentCluePublic()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President },
                new[] { CardType.News, CardType.News },
                new[] { CardType.Prisoner },
                new[] { CardType.HomeGoer }
            });
            engine.Knowledge.RecordTopStudentCheck(1, 4, 0, new[] { 2 });
            var knownPrisoner = engine.State.Players[2].Hand.Single(card => card.Type == CardType.Prisoner);
            engine.Knowledge.ObserveCard(1, knownPrisoner);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector);
            profile.DoubtBias = 100.0f;
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 1);
            var agent = new MemoryAIPlayerAgent(1, profile, seed: 11);
            TurnActionChoice choice = null;
            agent.RequestTurnAction(engine.State, engine.Knowledge, selected => choice = selected);
            Assert.IsTrue(choice != null);
            Assert.AreEqual(PlayActionType.Doubt, choice.ActionType);
            Assert.IsFalse(choice.ReasoningHint.Contains("公开回应"), "TopStudent response history is private to its user");
            Assert.IsFalse(choice.ReasoningHint.Contains("犯人"));
            Assert.IsFalse(choice.ReasoningHint.Contains(engine.State.Players[2].SeatName));
        }
        private static void AI_ThreePersonalitiesHaveDistinctProfilesAndProduceDialogue()
        {
            var steady = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var aggressive = AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector);
            var cunning = AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor);

            Assert.IsTrue(steady.PreservationBias > aggressive.PreservationBias);
            Assert.IsTrue(aggressive.DoubtBias > steady.DoubtBias);
            Assert.IsTrue(cunning.AlienBluffChance > steady.AlienBluffChance);

            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Monitor, CardType.Book },
                new[] { CardType.TopStudent, CardType.YoungLady, CardType.News },
                new[] { CardType.Discipline, CardType.HealthCare, CardType.HomeGoer },
                new[] { CardType.Prisoner, CardType.Accomplice, CardType.Alien }
            });

            var ai = new MemoryAIPlayerAgent(1, steady, seed: 7);
            TurnActionChoice choice = null;
            ai.RequestTurnAction(engine.State, engine.Knowledge, c => choice = c);
            Assert.IsTrue(choice != null, "AI must produce an action");
            Assert.IsFalse(string.IsNullOrEmpty(choice.DialogueLine), "AI must output dialogue bubble text");
            Assert.IsFalse(string.IsNullOrEmpty(choice.ReasoningHint), "AI must output defense reasoning hint");
        }

        private static void AI_AlienBluffRespectsPersonalityWeight()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.TopStudent, CardType.Book },
                new[] { CardType.Prisoner, CardType.News },
                new[] { CardType.Monitor, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });

            var alwaysBluffProfile = AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor);
            alwaysBluffProfile.AlienBluffChance = 1.0f;
            var neverBluffProfile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            neverBluffProfile.AlienBluffChance = 0.0f;

            var aiYes = new MemoryAIPlayerAgent(3, alwaysBluffProfile, seed: 1);
            var aiNo = new MemoryAIPlayerAgent(3, neverBluffProfile, seed: 1);

            bool resYes = false;
            bool resNo = true;
            aiYes.RequestAlienBluff(engine.State, engine.Knowledge, 0, b => resYes = b);
            aiNo.RequestAlienBluff(engine.State, engine.Knowledge, 0, b => resNo = b);

            Assert.IsTrue(resYes, "1.0 bluff chance must bluff");
            Assert.IsFalse(resNo, "0.0 bluff chance must not bluff");
        }

        private static void AI_Baseline_ReportsOutcomesAndPreservesDeckAcrossSeeds()
        {
            var result = AIBenchmark.RunLegacy(seedStart: 1, matchCount: 100);
            Assert.AreEqual(100, result.MatchCount);
            Assert.AreEqual(100, result.OutcomeCounts.Values.Sum());
            Assert.AreEqual(16, result.CardCountPerMatch);
            Assert.IsTrue(result.MaxTurns <= 40, "All baseline matches must stay within the turn limit");
            Assert.IsTrue(result.OutcomeCounts.Count > 0, "Baseline must report at least one terminal outcome");
        }

        private static void AIObservation_PolicyContractContainsNoAuthorityStateTypes()
        {
            var policyType = Type.GetType("ColdHer.Core.IAIPlayerPolicy, CoreTestRunner");
            Assert.IsTrue(policyType != null, "The AI policy boundary must exist");

            var forbidden = new HashSet<Type>
            {
                typeof(GameState), typeof(PlayerSeatState), typeof(CardInstance),
                typeof(PlayerKnowledgeTracker), typeof(PrivateRevealInfo), typeof(GameEvent)
            };
            var visited = new HashSet<Type>();
            foreach (var method in policyType.GetMethods())
            {
                AssertAITypeGraphIsSafe(method.ReturnType, forbidden, visited);
                foreach (var parameter in method.GetParameters())
                    AssertAITypeGraphIsSafe(parameter.ParameterType, forbidden, visited);
            }

            var observationType = Type.GetType("ColdHer.Core.PlayerObservation, CoreTestRunner");
            Assert.IsTrue(observationType != null, "PlayerObservation must exist");
            AssertAITypeGraphIsSafe(observationType, forbidden, visited);
        }

        private static void AssertAITypeGraphIsSafe(Type type, HashSet<Type> forbidden, HashSet<Type> visited)
        {
            if (type == null) return;
            if (type.IsByRef) type = type.GetElementType();
            Assert.IsFalse(forbidden.Contains(type), "AI contract contains an authoritative game type: " + type.FullName);
            if (type.IsArray)
            {
                AssertAITypeGraphIsSafe(type.GetElementType(), forbidden, visited);
                return;
            }
            if (type.IsGenericType)
            {
                foreach (var argument in type.GetGenericArguments())
                    AssertAITypeGraphIsSafe(argument, forbidden, visited);
            }
            if (typeof(Delegate).IsAssignableFrom(type))
            {
                var invoke = type.GetMethod("Invoke");
                if (invoke != null)
                {
                    AssertAITypeGraphIsSafe(invoke.ReturnType, forbidden, visited);
                    foreach (var parameter in invoke.GetParameters())
                        AssertAITypeGraphIsSafe(parameter.ParameterType, forbidden, visited);
                }
                return;
            }
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type.Namespace != "ColdHer.Core") return;
            if (!visited.Add(type)) return;
            foreach (var field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                AssertAITypeGraphIsSafe(field.FieldType, forbidden, visited);
            foreach (var property in type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                Assert.IsFalse(property.SetMethod != null && property.SetMethod.IsPublic, "DTO property must not be publicly writable: " + type.Name + "." + property.Name);
                if (property.GetIndexParameters().Length == 0)
                    AssertAITypeGraphIsSafe(property.PropertyType, forbidden, visited);
            }
        }

        private static void Observation_FactoryHidesUnknownCardsAndInternalIds()
        {
            var factoryType = Type.GetType("ColdHer.Core.PlayerObservationFactory, CoreTestRunner");
            Assert.IsTrue(factoryType != null, "PlayerObservationFactory must exist");
            var buildMethod = factoryType.GetMethod("CreateTurnAction", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            Assert.IsTrue(buildMethod != null, "Factory must expose the turn-action observation builder");

            var stateA = CreateFactoryTestState(CardType.Prisoner, CardType.News);
            var stateB = CreateFactoryTestState(CardType.HomeGoer, CardType.Alien);
            var contextA = buildMethod.Invoke(null, new object[] { stateA.State, stateA.Knowledge, 0 });
            var contextB = buildMethod.Invoke(null, new object[] { stateB.State, stateB.Knowledge, 0 });
            var observationA = contextA.GetType().GetProperty("Observation").GetValue(contextA);
            var observationB = contextB.GetType().GetProperty("Observation").GetValue(contextB);

            Assert.AreEqual(BuildObservationSignature(observationA), BuildObservationSignature(observationB), "Unknown opponent hands must not affect the policy input");
            var players = (System.Collections.IEnumerable)observationA.GetType().GetProperty("Players").GetValue(observationA);
            foreach (var player in players)
            {
                if ((int)player.GetType().GetProperty("PlayerId").GetValue(player) != 1) continue;
                Assert.AreEqual(2, (int)player.GetType().GetProperty("HandCount").GetValue(player));
                Assert.AreEqual(0, ((System.Collections.ICollection)player.GetType().GetProperty("KnownCards").GetValue(player)).Count);
            }
            var observedCardType = Type.GetType("ColdHer.Core.ObservedCard, CoreTestRunner");
            Assert.IsTrue(observedCardType.GetProperty("InstanceId") == null, "Observed cards must not expose internal IDs");
            var ownHand = (System.Collections.IEnumerable)observationA.GetType().GetProperty("OwnHand").GetValue(observationA);
            foreach (var card in ownHand)
                Assert.IsFalse(new[] { 1001, 1002 }.Contains((int)card.GetType().GetProperty("SelectionToken").GetValue(card)), "Selection tokens must not reuse internal IDs");
        }

        private static void Sampler_RespectsDeckMultiplicityKnownTypesAndZoneCapacity()
        {
            var samplerType = Type.GetType("ColdHer.Core.HiddenInformationSampler, CoreTestRunner");
            Assert.IsTrue(samplerType != null, "HiddenInformationSampler must exist");
            var (state, knowledge) = CreateSamplerState(impossibleDuplicate: false);
            var observation = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            var sampleMethod = samplerType.GetMethod("Sample", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            Assert.IsTrue(sampleMethod != null, "Sampler must expose Sample");
            var result = sampleMethod.Invoke(null, new object[] { observation, new Random(7), 50 });
            Assert.IsTrue((bool)result.GetType().GetProperty("Succeeded").GetValue(result));
            var worlds = (System.Collections.IList)result.GetType().GetProperty("Worlds").GetValue(result);
            Assert.AreEqual(50, worlds.Count);
            var deck = CardSpec.CreateStandardDeck().GroupBy(card => card.Type).ToDictionary(group => group.Key, group => group.Count());
            foreach (var world in worlds)
            {
                var players = (System.Collections.IEnumerable)world.GetType().GetProperty("Players").GetValue(world);
                var allTypes = new List<CardType>();
                foreach (var player in players)
                {
                    var hand = (System.Collections.IEnumerable)player.GetType().GetProperty("Hand").GetValue(player);
                    var doubts = (System.Collections.IEnumerable)player.GetType().GetProperty("Doubt").GetValue(player);
                    foreach (CardType type in hand) allTypes.Add(type);
                    foreach (CardType type in doubts)
                    {
                        Assert.IsFalse(type == CardType.Prisoner, "Prisoner cannot occupy a sampled doubt slot");
                        allTypes.Add(type);
                    }
                }
                foreach (CardType type in (System.Collections.IEnumerable)world.GetType().GetProperty("Preservation").GetValue(world)) allTypes.Add(type);
                Assert.AreEqual(16, allTypes.Count);
                foreach (var pair in deck) Assert.AreEqual(pair.Value, allTypes.Count(type => type == pair.Key));
            }
        }

        private static void Sampler_RejectsImpossibleKnowledgeWithoutReadingTruth()
        {
            var samplerType = Type.GetType("ColdHer.Core.HiddenInformationSampler, CoreTestRunner");
            Assert.IsTrue(samplerType != null);
            var (state, knowledge) = CreateSamplerState(impossibleDuplicate: true);
            var observation = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            var sampleMethod = samplerType.GetMethod("Sample", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var result = sampleMethod.Invoke(null, new object[] { observation, new Random(3), 10 });
            Assert.IsFalse((bool)result.GetType().GetProperty("Succeeded").GetValue(result));
            Assert.IsTrue(result.GetType().GetProperty("Failure").GetValue(result) != null);
        }

        private static void Sampler_DoesNotUseOtherPlayersPrivateMemoryValues()
        {
            var samplerType = Type.GetType("ColdHer.Core.HiddenInformationSampler, CoreTestRunner");
            Assert.IsTrue(samplerType != null);
            var first = CreateSamplerState(impossibleDuplicate: false);
            var second = CreateSamplerState(impossibleDuplicate: false);
            second.Knowledge.ObserveCard(2, second.State.Players[1].Hand[1]);
            var observationA = PlayerObservationFactory.CreateTurnAction(first.State, first.Knowledge, 0).Observation;
            var observationB = PlayerObservationFactory.CreateTurnAction(second.State, second.Knowledge, 0).Observation;
            var sampleMethod = samplerType.GetMethod("Sample", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var resultA = sampleMethod.Invoke(null, new object[] { observationA, new Random(29), 8 });
            var resultB = sampleMethod.Invoke(null, new object[] { observationB, new Random(29), 8 });
            Assert.AreEqual(BuildSampleSignature(resultA), BuildSampleSignature(resultB));
        }

        private static (GameState State, PlayerKnowledgeTracker Knowledge) CreateSamplerState(bool impossibleDuplicate)
        {
            var state = GameState.CreateEmpty();
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = 0;
            var knowledge = new PlayerKnowledgeTracker();
            var deck = CardSpec.CreateStandardDeck();
            int index = 0;
            for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
            {
                int handCount = playerId == 1 ? 3 : 4;
                for (int slot = 0; slot < handCount; slot++)
                {
                    var card = deck[index++].Clone();
                    if (impossibleDuplicate && playerId == 2 && slot == 0) card.Type = CardType.President;
                    card.OwnerPlayerId = playerId;
                    card.Zone = CardZone.Hand;
                    state.Players[playerId].Hand.Add(card);
                    if (playerId == 0 || (playerId == 1 && slot == 0) || impossibleDuplicate && playerId == 2 && slot == 0)
                        knowledge.ObserveCard(0, card);
                }
            }
            var doubt = deck[index++].Clone();
            doubt.OwnerPlayerId = 1;
            doubt.Zone = CardZone.Doubt;
            state.Players[1].DoubtCards.Add(doubt);
            return (state, knowledge);
        }

        private static string BuildSampleSignature(object result)
        {
            var worlds = (System.Collections.IEnumerable)result.GetType().GetProperty("Worlds").GetValue(result);
            var parts = new List<string>();
            foreach (var world in worlds)
            {
                foreach (var player in (System.Collections.IEnumerable)world.GetType().GetProperty("Players").GetValue(world))
                {
                    parts.Add(string.Join(",", (System.Collections.IEnumerable)player.GetType().GetProperty("Hand").GetValue(player)));
                    parts.Add("/" + string.Join(",", (System.Collections.IEnumerable)player.GetType().GetProperty("Doubt").GetValue(player)));
                }
                parts.Add("|" + string.Join(",", (System.Collections.IEnumerable)world.GetType().GetProperty("Preservation").GetValue(world)));
            }
            return string.Join(";", parts);
        }
        private static (GameState State, PlayerKnowledgeTracker Knowledge) CreateFactoryTestState(CardType hiddenFirst, CardType hiddenSecond)
        {
            var state = GameState.CreateEmpty();
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = 0;
            var knowledge = new PlayerKnowledgeTracker();
            AddFactoryTestCard(state, knowledge, 0, 1001, CardType.President, observe: true);
            AddFactoryTestCard(state, knowledge, 0, 1002, CardType.Book, observe: true);
            AddFactoryTestCard(state, knowledge, 1, 2001, hiddenFirst, observe: false);
            AddFactoryTestCard(state, knowledge, 1, 2002, hiddenSecond, observe: false);
            AddFactoryTestCard(state, knowledge, 2, 3001, CardType.Monitor, observe: false);
            AddFactoryTestCard(state, knowledge, 3, 4001, CardType.News, observe: false);
            return (state, knowledge);
        }

        private static void AddFactoryTestCard(GameState state, PlayerKnowledgeTracker knowledge, int ownerId, int cardId, CardType type, bool observe)
        {
            var card = CardInstance.Create(cardId, type);
            card.OwnerPlayerId = ownerId;
            state.Players[ownerId].Hand.Add(card);
            if (observe) knowledge.ObserveCard(ownerId, card);
        }

        private static string BuildObservationSignature(object observation)
        {
            var values = new List<string>();
            var type = observation.GetType();
            values.Add((int)type.GetProperty("ViewerPlayerId").GetValue(observation) + ":" + (int)type.GetProperty("CurrentTurnPlayerId").GetValue(observation));
            foreach (var card in (System.Collections.IEnumerable)type.GetProperty("OwnHand").GetValue(observation))
                values.Add("hand:" + card.GetType().GetProperty("Type").GetValue(card) + ":" + card.GetType().GetProperty("SelectionToken").GetValue(card));
            foreach (var player in (System.Collections.IEnumerable)type.GetProperty("Players").GetValue(observation))
            {
                var playerType = player.GetType();
                values.Add("player:" + playerType.GetProperty("PlayerId").GetValue(player) + ":" + playerType.GetProperty("HandCount").GetValue(player) + ":" + playerType.GetProperty("DoubtCount").GetValue(player));
                foreach (var card in (System.Collections.IEnumerable)playerType.GetProperty("KnownCards").GetValue(player))
                    values.Add("known:" + card.GetType().GetProperty("Type").GetValue(card));
            }
            return string.Join("|", values);
        }
        private static void AIObservation_ObservedPlayerCopiesAndProtectsCollections()
        {
            var cardType = Type.GetType("ColdHer.Core.ObservedCard, CoreTestRunner");
            var playerType = Type.GetType("ColdHer.Core.ObservedPlayer, CoreTestRunner");
            Assert.IsTrue(cardType != null && playerType != null, "Observation DTO types must exist");

            var cardConstructor = cardType.GetConstructor(new[] { typeof(int), typeof(CardType?), typeof(int), typeof(int), typeof(CardZone) });
            var card = cardConstructor.Invoke(new object[] { 71, (CardType?)CardType.President, 0, 0, CardZone.FaceUp });
            var cardListType = typeof(List<>).MakeGenericType(cardType);
            var callerCards = (System.Collections.IList)Activator.CreateInstance(cardListType);
            callerCards.Add(card);
            var cardEnumerable = typeof(IEnumerable<>).MakeGenericType(cardType);
            var playerConstructor = playerType.GetConstructor(new[] { typeof(int), typeof(int), typeof(int), cardEnumerable, cardEnumerable });
            var emptyCards = Array.CreateInstance(cardType, 0);
            var player = playerConstructor.Invoke(new object[] { 1, 1, 0, callerCards, emptyCards });

            callerCards.Clear();
            var exposedCards = (System.Collections.IList)playerType.GetProperty("FaceUpCards").GetValue(player);
            Assert.AreEqual(1, exposedCards.Count, "DTO must copy caller-owned collections");
            bool rejectedWrite = false;
            try { exposedCards.Add(card); }
            catch (NotSupportedException) { rejectedWrite = true; }
            Assert.IsTrue(rejectedWrite, "DTO must not expose a mutable collection");
        }
        private static void AI_MemoryAgentPassesOnlyObservationToPolicy()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Prisoner, CardType.News },
                new[] { CardType.Alien, CardType.Book },
                new[] { CardType.Monitor, CardType.Discipline },
                new[] { CardType.HomeGoer, CardType.Accomplice }
            });
            var policy = new CapturingPolicy();
            var constructor = typeof(MemoryAIPlayerAgent).GetConstructor(new[]
            {
                typeof(int), typeof(AIPersonalityProfile), typeof(int), typeof(IAIPlayerPolicy)
            });
            Assert.IsTrue(constructor != null, "MemoryAIPlayerAgent must allow a policy implementation to be injected");
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var agent = (MemoryAIPlayerAgent)constructor.Invoke(new object[] { 0, profile, 7, policy });
            TurnActionChoice choice = null;
            agent.RequestTurnAction(engine.State, engine.Knowledge, result => choice = result);

            Assert.IsTrue(policy.CapturedObservation != null);
            Assert.IsTrue(choice != null);
            Assert.AreEqual(0, agent.PolicyErrorCount, "Valid per-request tokens must map back to the selected internal card");
            Assert.AreEqual(CardType.News, engine.State.Players[0].FindHandCard(choice.CardInstanceId).Type);
            var otherPlayer = policy.CapturedObservation.Players[1];
            Assert.AreEqual(2, otherPlayer.HandCount);
            Assert.AreEqual(0, otherPlayer.KnownCards.Count);
        }
        private static void Snapshot_RoundTripMidMatchPreservesExactStateAndContinuesToEnd()
        {
            var agents1 = new IPlayerAgent[]
            {
                new MemoryAIPlayerAgent(0, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), 101),
                new MemoryAIPlayerAgent(1, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), 102),
                new MemoryAIPlayerAgent(2, AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector), 103),
                new MemoryAIPlayerAgent(3, AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor), 104)
            };

            var engine1 = new GameRulesEngine();
            engine1.StartNewMatch(agents1, seed: 777, autoRunFirstTurn: false);

            for (int t = 0; t < 6 && engine1.State.Phase == GamePhase.InProgress; t++)
            {
                engine1.StepSingleTurn();
            }

            var snapshot = engine1.CreateSnapshot();
            Assert.AreEqual(16, snapshot.State.TotalCardCount());
            Assert.AreEqual(engine1.State.TurnCount, snapshot.State.TurnCount);

            var engine2 = new GameRulesEngine();
            engine2.RestoreFromSnapshot(snapshot, agents1, autoRun: false);
            Assert.AreEqual(engine1.State.TurnCount, engine2.State.TurnCount);
            Assert.AreEqual(engine1.State.CurrentTurnPlayerId, engine2.State.CurrentTurnPlayerId);
            Assert.AreEqual(16, engine2.State.TotalCardCount());

            engine2.RunToCompletion();
            Assert.AreEqual(GamePhase.Endgame, engine2.State.Phase);
            Assert.IsTrue(engine2.LastEndgameResult != null);
            Assert.AreEqual(16, engine2.State.TotalCardCount());
        }

        private static void Snapshot_CloneSupportsLegacyNullPublicHistory()
        {
            var legacyState = GameState.CreateEmpty();
            legacyState.PublicActionHistory = null;
            var clone = MatchSnapshot.CloneState(legacyState);
            Assert.IsTrue(clone.PublicActionHistory != null);
            Assert.AreEqual(0, clone.PublicActionHistory.Count);
        }
        private static void StressTest_100FullAIMatches_ZeroExceptionsZeroDeadlocks()
        {
            var outcomeCounts = new Dictionary<EndgameOutcomeType, int>();
            for (int seed = 1; seed <= 100; seed++)
            {
                var agents = new IPlayerAgent[]
                {
                    new MemoryAIPlayerAgent(0, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed * 10 + 1),
                    new MemoryAIPlayerAgent(1, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed * 10 + 2),
                    new MemoryAIPlayerAgent(2, AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector), seed * 10 + 3),
                    new MemoryAIPlayerAgent(3, AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor), seed * 10 + 4)
                };

                var engine = new GameRulesEngine();
                engine.StartNewMatch(agents, seed: seed, preservationThreshold: 6, maxTurnLimit: 40, autoRunFirstTurn: true);

                Assert.AreEqual(GamePhase.Endgame, engine.State.Phase, $"Match seed {seed} did not reach Endgame");
                Assert.IsTrue(engine.LastEndgameResult != null, $"Match seed {seed} missing EndgameResult");
                Assert.IsTrue(engine.State.TurnCount <= 40, $"Match seed {seed} exceeded max turns");
                Assert.AreEqual(16, engine.State.TotalCardCount(), $"Match seed {seed} card count drifted");

                var outcome = engine.LastEndgameResult.Outcome;
                outcomeCounts[outcome] = outcomeCounts.TryGetValue(outcome, out int c) ? c + 1 : 1;
            }

            Console.WriteLine("  100-match outcome distribution: " + string.Join(", ", outcomeCounts.Select(kv => $"{kv.Key}={kv.Value}")));
        }
    }
}
