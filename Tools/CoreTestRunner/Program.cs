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
    internal static partial class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--investigation-report"
                && int.TryParse(args[1], out int matchCount) && matchCount > 0)
            {
                AIBenchmark.ReportInvestigation(matchCount);
                return 0;
            }
            if (args.Length == 2 && args[0] == "--student-bonus-report"
                && int.TryParse(args[1], out int bonusMatchCount) && bonusMatchCount > 0)
            {
                AIBenchmark.ReportInvestigation(bonusMatchCount, bonusStudentWins: false);
                AIBenchmark.ReportInvestigation(bonusMatchCount, bonusStudentWins: true);
                return 0;
            }

            var tests = new List<(string Name, Action Test)>
            {
                ("TableTouchTap_RejectsUiDragAndInterruptedGestures", TableTouchTap_RejectsUiDragAndInterruptedGestures),
                ("DeckHasExact24CardsAndOfficialDistribution", DeckHasExact24CardsAndOfficialDistribution),
                ("Victory_Priority1_AlienImprisonedWinsOverAll", Victory_Priority1_AlienImprisonedWinsOverAll),
                ("Victory_Priority2_InfectedWinsOnPreservationFail", Victory_Priority2_InfectedWinsOnPreservationFail),
                ("Victory_Priority3_CriminalAndAccompliceWinWhenNotImprisoned", Victory_Priority3_CriminalAndAccompliceWinWhenNotImprisoned),
                ("Victory_Priority4_StudentsWinWhenCriminalImprisonedAndPreservationSuccess", Victory_Priority4_StudentsWinWhenCriminalImprisonedAndPreservationSuccess),
                ("Victory_PartialDoubtTieImprisonsAllTiedHighest", Victory_PartialDoubtTieImprisonsAllTiedHighest),
                ("Victory_AllFourDoubtTieImprisonsNobodyAndClampsNegative", Victory_AllFourDoubtTieImprisonsNobodyAndClampsNegative),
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
                ("AI_EvidenceGateRejectsOpeningDoubtInSearch", () => AI_EvidenceGateRejectsBlindOpeningDoubt(true)),
                ("AI_EvidenceGateRejectsOpeningDoubtInFallback", () => AI_EvidenceGateRejectsBlindOpeningDoubt(false)),
                ("AI_OnlyTargetsFreshPrivateEvidence", AI_OnlyTargetsFreshPrivateEvidence),
                ("AI_PassedPrisonerRemainsKnownUntilOpaqueTransfer", AI_PassedPrisonerRemainsKnownUntilOpaqueTransfer),
                ("AI_SearchPrefersStudentWinOverAlienWin", AI_SearchPrefersStudentWinOverAlienWin),
                ("AI_SearchOmitsEffectlessFaceUpCandidates", AI_SearchOmitsEffectlessFaceUpCandidates),
                ("AI_FallbackDoesNotRevealEffectlessAlien", AI_FallbackDoesNotRevealEffectlessAlien),
                ("AI_SearchKeepsInfectionWhenEffectCanTrigger", AI_SearchKeepsInfectionWhenEffectCanTrigger),
                ("AI_PrefersUsefulHealthCareSkill", AI_PrefersUsefulHealthCareSkill),
                ("AI_HealthCareTakesUsefulSkillOverBook", AI_HealthCareTakesUsefulSkillOverBook),
                ("AI_BookUsesPointsWhenReadingCannotHelp", AI_BookUsesPointsWhenReadingCannotHelp),
                ("AI_NewsPassesLeastUsefulSpareCard", AI_NewsPassesLeastUsefulSpareCard),
                ("AI_InfectionIdentityDependsOnExpectedHarmony", AI_InfectionIdentityDependsOnExpectedHarmony),
                ("AI_InfectionForecastUsesFutureMovesAndClock", AI_InfectionForecastUsesFutureMovesAndClock),
                ("AI_InfectionSkillSkipsTakingTheDecisivePoint", AI_InfectionSkillSkipsTakingTheDecisivePoint),
                ("AI_BottomPlanAccountsForSpentTurnWhenExchanging", AI_BottomPlanAccountsForSpentTurnWhenExchanging),
                ("AI_ExpectedStudentBottomHuntsAfterHarmony", AI_ExpectedStudentBottomHuntsAfterHarmony),
                ("AI_ExchangeProtectsExpectedStudentBottom", AI_ExchangeProtectsExpectedStudentBottom),
                ("AI_BookSkipsReadingAlreadyInferableHarmony", AI_BookSkipsReadingAlreadyInferableHarmony),
                ("AI_HealthCareTakesPointsIfInvestigationCannotBeUsed", AI_HealthCareTakesPointsIfInvestigationCannotBeUsed),
                ("AI_InfectionCanTakeAnInferredZero", AI_InfectionCanTakeAnInferredZero),
                ("AI_HealthCareUsesPointsOnTheLastTurn", AI_HealthCareUsesPointsOnTheLastTurn),
                ("AI_AlienPlansAnImmediateDoubtTransfer", AI_AlienPlansAnImmediateDoubtTransfer),
                ("AI356_ExposedPrisonerIsTransferred", AI356_ExposedPrisonerIsTransferred),
                ("AI356_ThreeSeatsDeducesOnlyPossiblePrisoner", AI356_ThreeSeatsDeducesOnlyPossiblePrisoner),
                ("AI356_LastPlayDoesNotWasteInvestigation", AI356_LastPlayDoesNotWasteInvestigation),
                ("AI356_ExposureDoesNotInventATransfer", AI356_ExposureDoesNotInventATransfer),
                ("AI356_TransferClearsExposureEvenIfCardReturns", AI356_TransferClearsExposureEvenIfCardReturns),
                ("AI356_UsesEnoughPointsToImprisonButNotMore", AI356_UsesEnoughPointsToImprisonButNotMore),
                ("AI356_SixSeatsDoesNotTreatFutureInvestmentAsSecured", AI356_SixSeatsDoesNotTreatFutureInvestmentAsSecured),
                ("AI356_SixSeatsUsesEarlyTopStudentWindow", AI356_SixSeatsUsesEarlyTopStudentWindow),
                ("AI356_SixSeatsFollowsPrivateLeadAfterHarmony", AI356_SixSeatsFollowsPrivateLeadAfterHarmony),
                ("AI356_ThreeSeatsUsesLockedNegativeEvidence", AI356_ThreeSeatsUsesLockedNegativeEvidence),
                ("AI356_PickupDoesNotAssumeAnAboutToLockRecipient", AI356_PickupDoesNotAssumeAnAboutToLockRecipient),
                ("AI356_LastStudentAttackSpendsOnlyRequiredPoints", AI356_LastStudentAttackSpendsOnlyRequiredPoints),
                ("AI_CanStillUsePresidentAsDoubt", AI_CanStillUsePresidentAsDoubt),
                ("AI_SearchDoubtsKnownPrisonerToSecureStudentWin", AI_SearchDoubtsKnownPrisonerToSecureStudentWin),
                ("AI_PrioritizesUsefulTopStudentCheck", () => AI_ProactivelyInvestigates(CardType.TopStudent, false)),
                ("AI_PrioritizesUsefulDisciplineCheck", () => AI_ProactivelyInvestigates(CardType.Discipline, false)),
                ("AI_SearchPrefersEarlyInvestigationWhenOutcomesTie", () => AI_ProactivelyInvestigates(CardType.TopStudent, true)),
                ("AI_SearchDoesNotTradeAllWinningSamplesForInvestigation", AI_SearchDoesNotTradeAllWinningSamplesForInvestigation),
                ("AI_DisciplineTargetsUnknownLockedIdentity", AI_DisciplineTargetsUnknownLockedIdentity),
                ("AI_DoesNotSpendLastActionOnUselessInvestigation", AI_DoesNotSpendLastActionOnUselessInvestigation),
                ("AI_NeedsPositiveFollowUpToPrioritizeInvestigation", AI_NeedsPositiveFollowUpToPrioritizeInvestigation),
                ("AI_DoesNotReinvestigateLocatedPrisoner", AI_DoesNotReinvestigateLocatedPrisoner),
                ("AI_BreaksPrisonerAlienJailTie", AI_BreaksPrisonerAlienJailTie),
                ("AI_NoRecheckOfLockedNonresponders", AI_NoRecheckOfLockedNonresponders),
                ("Knowledge_OpaquePartialNewsKeepsIdenticalSpectatorObservation", Knowledge_OpaquePartialNewsKeepsIdenticalSpectatorObservation),
                ("AI_StudentFallbackKeepsStudentAndCanPassPrisoner", AI_StudentFallbackKeepsStudentAndCanPassPrisoner),
                ("AI_ActionDoesNotDependOnCharacterProfile", AI_ActionDoesNotDependOnCharacterProfile),
                ("AI_CustomDeckAndSeatListDegradeToLegalPolicy", AI_CustomDeckAndSeatListDegradeToLegalPolicy),
                ("AI_CanPursueAnotherFactionWhenStudentWinIsImpossible", AI_CanPursueAnotherFactionWhenStudentWinIsImpossible),
                ("Sampler_UsesFreshPrivateResponsesWithoutIdentifyingPrisoner", Sampler_UsesFreshPrivateResponsesWithoutIdentifyingPrisoner),
                ("AI_PublicAlienPlayExcludesPriorBluff", () => AI_ResponseAfterAlienPlay(PlayActionType.FaceUpSkill)),
                ("Sampler_BlindAlienPlayDoesNotForceOldPosition", () => AI_ResponseAfterAlienPlay(PlayActionType.Preservation)),
                ("AI_TwoRespondersDisambiguateLocatedAlien", AI_TwoRespondersDisambiguateLocatedAlien),
                ("Knowledge_NewsReceiverKeepsKnownPrisonerWhenOtherCardPassed", Knowledge_NewsReceiverKeepsKnownPrisonerWhenOtherCardPassed),
                ("Knowledge_PreservationPickHidesUnlocatedPrisoner", Knowledge_PreservationPickHidesUnlocatedPrisoner),
                ("Rules_StartGame_Deals6EachAndPresidentStarts", Rules_StartGame_Deals6EachAndPresidentStarts),
                ("Rules_PrisonerCannotBePlayedInAnyMode", Rules_PrisonerCannotBePlayedInAnyMode),
                ("Rules_Monitor_SwapsChosenCardsBetweenTwoPlayers", Rules_Monitor_SwapsChosenCardsBetweenTwoPlayers),
                ("Simulation_MonitorCheckpointsEachStageAndCompletesOnce", Simulation_MonitorCheckpointsEachStageAndCompletesOnce),
                ("Simulation_InvalidSkillResponseFallsBackWithoutDeadlock", Simulation_InvalidSkillResponseFallsBackWithoutDeadlock),
                ("Rules_TopStudent_RevealsPrisonerAndOptionalAlienBluff", Rules_TopStudent_RevealsPrisonerAndOptionalAlienBluff),
                ("Simulation_TopStudentAlienResponseAndRevealResumeOnce", Simulation_TopStudentAlienResponseAndRevealResumeOnce),
                ("Rules_YoungLady_DrawsRandomCardAndReturnsChosenCard", Rules_YoungLady_DrawsRandomCardAndReturnsChosenCard),
                ("Simulation_YoungLadyCheckpointPreservesDrawnCard", Simulation_YoungLadyCheckpointPreservesDrawnCard),
                ("Rules_News_PassesOneCardClockwiseForAll4Players", Rules_News_PassesOneCardClockwiseForAll4Players),
                ("Simulation_NewsPicksRemainHiddenUntilAllSeatsChoose", Simulation_NewsPicksRemainHiddenUntilAllSeatsChoose),
                ("Rules_Book_RevealsPreservationCardsAndUpdatesKnowledge", Rules_Book_RevealsPreservationCardsAndUpdatesKnowledge),
                ("Simulation_BookAndDisciplinePrivateAcksResumeOnce", Simulation_BookAndDisciplinePrivateAcksResumeOnce),
                ("Rules_Discipline_RevealsTargetHandAndUpdatesKnowledge", Rules_Discipline_RevealsTargetHandAndUpdatesKnowledge),
                ("Rules_HealthCare_TakesOtherPlayersNonHealthCareFaceUpCard", Rules_HealthCare_TakesOtherPlayersNonHealthCareFaceUpCard),
                ("Simulation_HealthCarePickResumesOnce", Simulation_HealthCarePickResumesOnce),
                ("Rules_HealthCare_StealingInfectedCancelsOwnersDelayedTrigger", Rules_HealthCare_StealingInfectedCancelsOwnersDelayedTrigger),
                ("Rules_HomeGoer_SwapsHandWithPreservationSlotAndAllowsPrisoner", Rules_HomeGoer_SwapsHandWithPreservationSlotAndAllowsPrisoner),
                ("Simulation_HomeGoerResumesBetweenZoneAndHand", Simulation_HomeGoerResumesBetweenZoneAndHand),
                ("Rules_Accomplice_TransfersDoubtCardBetweenPlayers", Rules_Accomplice_TransfersDoubtCardBetweenPlayers),
                ("Simulation_AccompliceResumesBetweenSourceAndDestination", Simulation_AccompliceResumesBetweenSourceAndDestination),
                ("Rules_Infected_TriggersOnlyWhenNextTurnArrivesAndFizzlesFrom2CardHand", Rules_Infected_TriggersOnlyWhenNextTurnArrivesAndFizzlesFrom2CardHand),
                ("Rules_OneCardLockProtectsHandFromCardMovingSkills", Rules_OneCardLockProtectsHandFromCardMovingSkills),
                ("Simulation_InfectionPickCheckpointResumesOnce", Simulation_InfectionPickCheckpointResumesOnce),
                ("Rules_OneCardAutoSkipAndEndgameWhenAll4Have1Card", Rules_OneCardAutoSkipAndEndgameWhenAll4Have1Card),
                ("Rules_PublicActionHistoryDoesNotExposeFaceDownIdentity", Rules_PublicActionHistoryDoesNotExposeFaceDownIdentity),
                ("RulesDecisionCheckpoint_CloneCopiesCandidatesAndContinuationData", RulesDecisionCheckpoint_CloneCopiesCandidatesAndContinuationData),
                ("Simulation_TurnActionCheckpointResumesExactlyOnce", Simulation_TurnActionCheckpointResumesExactlyOnce),
                ("AI_ThreePersonalitiesHaveDistinctProfilesAndProduceDialogue", AI_ThreePersonalitiesHaveDistinctProfilesAndProduceDialogue),
                ("AI_AlienBluffDoesNotDependOnCharacterProfile", AI_AlienBluffDoesNotDependOnCharacterProfile),
                ("AI_Baseline_ReportsOutcomesAndPreservesDeckAcrossSeeds", AI_Baseline_ReportsOutcomesAndPreservesDeckAcrossSeeds),
                ("AI_Benchmark_MixedStrategiesRotateSeats", AI_Benchmark_MixedStrategiesRotateSeats),
                ("AIObservation_PolicyContractContainsNoAuthorityStateTypes", AIObservation_PolicyContractContainsNoAuthorityStateTypes),
                ("AI_MemoryAgentPassesOnlyObservationToPolicy", AI_MemoryAgentPassesOnlyObservationToPolicy),
                ("AIOutcomeSearch_ReturnsReproducibleLegalAction", AIOutcomeSearch_ReturnsReproducibleLegalAction),
                ("AIOutcomeSearch_SelectsSkillTargetFromLegalObservation", AIOutcomeSearch_SelectsSkillTargetFromLegalObservation),
                ("AIOutcomeSearch_SelectsDisciplineTargetFromLegalObservation", AIOutcomeSearch_SelectsDisciplineTargetFromLegalObservation),
                ("AIOutcomeSearch_ReplaysMonitorTargetForHandChoice", AIOutcomeSearch_ReplaysMonitorTargetForHandChoice),
                ("AIOutcomeSearch_ReplaysYoungLadyTargetAndDrawForReturnChoice", AIOutcomeSearch_ReplaysYoungLadyTargetAndDrawForReturnChoice),
                ("AIOutcomeSearch_SelectsNewsHandCardFromLegalObservation", AIOutcomeSearch_SelectsNewsHandCardFromLegalObservation),
                ("AIOutcomeSearch_SelectsHealthCareZoneCardFromLegalObservation", AIOutcomeSearch_SelectsHealthCareZoneCardFromLegalObservation),
                ("AIOutcomeSearch_SelectsHomeGoerZoneOrSkipFromLegalObservation", AIOutcomeSearch_SelectsHomeGoerZoneOrSkipFromLegalObservation),
                ("AIOutcomeSearch_SelectsAccompliceSourceAndDestinationFromLegalObservation", AIOutcomeSearch_SelectsAccompliceSourceAndDestinationFromLegalObservation),
                ("AIOutcomeSearch_SelectsInfectionPickOrSkipFromLegalObservation", AIOutcomeSearch_SelectsInfectionPickOrSkipFromLegalObservation),
                ("AIOutcomeSearch_SelectsAlienBluffFromLegalObservation", AIOutcomeSearch_SelectsAlienBluffFromLegalObservation),
                ("AIOutcomeSearch_IgnoresUnobservedTruth", AIOutcomeSearch_IgnoresUnobservedTruth),
                ("AIOutcomeSearch_PreservesKnownWinningIdentity", AIOutcomeSearch_PreservesKnownWinningIdentity),
                ("AIObservation_ObservedPlayerCopiesAndProtectsCollections", AIObservation_ObservedPlayerCopiesAndProtectsCollections),
                ("Observation_FactoryHidesUnknownCardsAndInternalIds", Observation_FactoryHidesUnknownCardsAndInternalIds),
                ("Sampler_RespectsDeckMultiplicityKnownTypesAndZoneCapacity", Sampler_RespectsDeckMultiplicityKnownTypesAndZoneCapacity),
                ("Sampler_RespectsUnlocatedKnownTypeMultiplicity", Sampler_RespectsUnlocatedKnownTypeMultiplicity),
                ("Sampler_UnlocatedPrisonerStaysOutOfDoubtZone", Sampler_UnlocatedPrisonerStaysOutOfDoubtZone),
                ("Sampler_RejectsImpossibleKnowledgeWithoutReadingTruth", Sampler_RejectsImpossibleKnowledgeWithoutReadingTruth),
                ("Sampler_DoesNotUseOtherPlayersPrivateMemoryValues", Sampler_DoesNotUseOtherPlayersPrivateMemoryValues),
                ("Snapshot_RoundTripMidMatchPreservesExactStateAndContinuesToEnd", Snapshot_RoundTripMidMatchPreservesExactStateAndContinuesToEnd),
                ("Snapshot_CloneSupportsLegacyNullPublicHistory", Snapshot_CloneSupportsLegacyNullPublicHistory),
                ("AvatarRoster_DrawsDistinctAndCoversPool", AvatarRoster_DrawsDistinctAndCoversPool),
                ("AvatarRoster_PreservesDealAndRestore", AvatarRoster_PreservesDealAndRestore),
                ("AvatarRoster_RejectsUnknownOrDuplicateIds", AvatarRoster_RejectsUnknownOrDuplicateIds),
                ("CharacterDialogue_AllNineAvatarsHaveUniqueRichPersonaBanks", CharacterDialogue_AllNineAvatarsHaveUniqueRichPersonaBanks),
                ("CharacterDialogue_MemoryAIAgentUsesSeatAvatarAndAvoidsConsecutiveRepeats", CharacterDialogue_MemoryAIAgentUsesSeatAvatarAndAvoidsConsecutiveRepeats),
                ("CharacterDialogue_FaceDownDialogueDoesNotDependOnHiddenCardType", CharacterDialogue_FaceDownDialogueDoesNotDependOnHiddenCardType),
                ("Rules_ParallelHandsSubmitInAnyOrder", Rules_ParallelHandsSubmitInAnyOrder),
                ("Snapshot_AIPlannerStateRoundTrips", Snapshot_AIPlannerStateRoundTrips),
                ("StressTest_1000FullAIMatches_ZeroExceptionsZeroDeadlocks", StressTest_1000FullAIMatches_ZeroExceptionsZeroDeadlocks),
            };

            tests.AddRange(LanRoomTests.Cases());
            tests.AddRange(LanTransportTests.Cases());
            tests.AddRange(LanMatchHostTests.Cases());
            tests.AddRange(ReplayTests.Cases());
            tests.AddRange(MultiPlayerRulesAndLanTests.Cases());
            tests.AddRange(DialogueAndTutorialTests.Cases());
            tests.AddRange(AndroidUiTests.Cases());
            if (args != null && args.Length > 0)
            {
                var requested = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);
                tests = tests.Where(test => requested.Contains(test.Name)).ToList();
                if (tests.Count == 0)
                {
                    Console.Error.WriteLine("No tests matched the requested names.");
                    return 2;
                }
            }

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

        private static void DeckHasExact24CardsAndOfficialDistribution()
        {
            var deck = CardSpec.CreateStandardDeck();
            Assert.AreEqual(24, deck.Count, "Official 4-player deck must have 24 cards (25 minus 1 Book)");
            Assert.AreEqual(23, deck.Sum(c => c.Value), "Total 4-player deck MP must be 23");
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.President));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.Monitor));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.TopStudent));
            Assert.AreEqual(3, deck.Count(c => c.Type == CardType.YoungLady));
            Assert.AreEqual(3, deck.Count(c => c.Type == CardType.News));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.Book));
            Assert.AreEqual(3, deck.Count(c => c.Type == CardType.Discipline));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.HealthCare));
            Assert.AreEqual(2, deck.Count(c => c.Type == CardType.HomeGoer));
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.Prisoner));
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.Accomplice));
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.InfectedPerson));
            Assert.AreEqual(1, deck.Count(c => c.Type == CardType.Alien));
            Assert.AreEqual(24, deck.Select(c => c.InstanceId).Distinct().Count(), "InstanceIds must be unique");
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

        private static void Victory_PartialDoubtTieImprisonsAllTiedHighest()
        {
            // 官方规则：局部平票时并列最高者一并监禁；外星人在其中则优先1外星人获胜，犯人在其中则犯人被监禁
            var state = CreateEndgameState(
                new[] { CardType.Alien, CardType.Prisoner, CardType.President, CardType.Monitor },
                new[] { CardType.President, CardType.TopStudent, CardType.Monitor, CardType.News }, // sum = 8
                new[]
                {
                    new[] { CardType.Monitor },    // doubt = 2 (tied highest -> imprisoned!)
                    new[] { CardType.TopStudent }, // doubt = 2 (tied highest -> imprisoned!)
                    Array.Empty<CardType>(),       // doubt = 0
                    Array.Empty<CardType>()        // doubt = 0
                });

            var result = VictoryResolver.Resolve(state, 8);
            Assert.CollectionEquals(new[] { 0, 1 }, result.ImprisonedPlayerIds, "Partial tie must imprison all tied highest players");
            Assert.IsTrue(result.IsImprisoned(0) && result.IsImprisoned(1));
            Assert.AreEqual(1, result.WinningPriority, "Because Alien is imprisoned in the partial tie, Alien wins Priority 1");
            Assert.CollectionEquals(new[] { 0 }, result.WinnerPlayerIds);
        }

        private static void Victory_AllFourDoubtTieImprisonsNobodyAndClampsNegative()
        {
            // 官方规则：怀疑总分 -1 按 0 计；仅当全员 4 人同分时无人被监禁
            var state = CreateEndgameState(
                new[] { CardType.Alien, CardType.Prisoner, CardType.President, CardType.Monitor },
                new[] { CardType.President, CardType.TopStudent, CardType.Monitor, CardType.News }, // sum = 8
                new[]
                {
                    new[] { CardType.Alien },      // raw -1 -> clamped 0
                    Array.Empty<CardType>(),       // 0
                    new[] { CardType.HomeGoer },   // 0
                    Array.Empty<CardType>()        // 0
                });

            var result = VictoryResolver.Resolve(state, 8);
            Assert.AreEqual(0, result.DoubtSums[0], "Negative doubt sum must be clamped to 0");
            Assert.AreEqual(0, result.ImprisonedPlayerIds.Count, "When all 4 players tie, nobody is imprisoned");
            Assert.AreEqual(-1, result.ImprisonedPlayerId);
            Assert.AreEqual(3, result.WinningPriority, "Prisoner not imprisoned -> Prisoner wins");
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
            var tracker = new PlayerKnowledgeTracker();
            tracker.RecordTopStudentCheck(0, 3, 1, new[] { 2 }, new[] { 2, 3 });
            Assert.AreEqual(1, tracker.GetTopStudentChecks(0).Count);
            Assert.AreEqual(0, tracker.GetTopStudentChecks(1).Count);
            Assert.IsTrue(tracker.DidPlayerRespondToTopStudent(0, 2));

            var restored = new PlayerKnowledgeTracker();
            restored.ImportDto(tracker.ExportDto());
            var checks = restored.GetTopStudentChecks(0);
            Assert.AreEqual(1, checks.Count);
            Assert.AreEqual(1, checks[0].UserPlayerId);
            Assert.CollectionEquals(new[] { 3 }, checks[0].LockedNonRespondingPlayerIds.ToArray());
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
            Assert.IsFalse(engine.Knowledge.TryGetLocatedKnownType(0, remained.InstanceId, out _),
                "A spectator cannot identify which card remained after a face-down choice");
            Assert.IsTrue(engine.Knowledge.TryGetKnownType(0, remained.InstanceId, out _),
                "Remember both types without leaking which one remained");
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
            Assert.IsFalse(engine.Knowledge.TryGetLocatedKnownType(0, remained.InstanceId, out _),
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
            public bool HoldTurnAction;
            public Action<TurnActionChoice> PendingTurnCallback;
            public bool HoldTargetSelection;
            public Action<int> PendingTargetCallback;
            public bool HoldHandSelection;
            public Action<int> PendingHandCallback;
            public bool HoldZoneSelection;
            public Action<int> PendingZoneCallback;
            public bool HoldAlienBluff;
            public Action<bool> PendingAlienBluffCallback;
            public bool HoldPrivateAcknowledgement;
            public Action PendingPrivateAcknowledgement;
            public List<PrivateRevealInfo> ReceivedPrivates = new List<PrivateRevealInfo>();

            public ScriptedAgent(int playerId)
            {
                PlayerId = playerId;
            }

            public void RequestTurnAction(GameState state, PlayerKnowledgeTracker knowledge, Action<TurnActionChoice> onChosen)
            {
                if (HoldTurnAction)
                {
                    PendingTurnCallback = onChosen;
                    return;
                }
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
                if (HoldTargetSelection)
                {
                    PendingTargetCallback = onChosen;
                    return;
                }
                onChosen(OnSelectTarget != null ? OnSelectTarget(state, candidatePlayerIds) : candidatePlayerIds[0]);
            }

            public void RequestSelectHandCard(GameState state, PlayerKnowledgeTracker knowledge, string prompt, List<int> candidateCardIds, bool allowSkip, Action<int> onChosen)
            {
                if (HoldHandSelection)
                {
                    PendingHandCallback = onChosen;
                    return;
                }
                onChosen(OnSelectHandCard != null ? OnSelectHandCard(state, candidateCardIds, allowSkip) : candidateCardIds[0]);
            }

            public void RequestSelectZoneCard(GameState state, PlayerKnowledgeTracker knowledge, ZonePickContext context, bool allowSkip, Action<int> onChosen)
            {
                if (HoldZoneSelection)
                {
                    PendingZoneCallback = onChosen;
                    return;
                }
                onChosen(OnSelectZoneCard != null ? OnSelectZoneCard(state, context, allowSkip) : context.Options[0].CardInstanceId);
            }

            public void RequestAlienBluff(GameState state, PlayerKnowledgeTracker knowledge, int topStudentUserId, Action<bool> onChosen)
            {
                if (HoldAlienBluff)
                {
                    PendingAlienBluffCallback = onChosen;
                    return;
                }
                onChosen(OnAlienBluff != null && OnAlienBluff(state, topStudentUserId));
            }

            public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged)
            {
                ReceivedPrivates.Add(info);
                if (HoldPrivateAcknowledgement)
                {
                    PendingPrivateAcknowledgement = onAcknowledged;
                    return;
                }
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

        private static void Rules_StartGame_Deals6EachAndPresidentStarts()
        {
            var agents = new ScriptedAgent[4];
            for (int i = 0; i < 4; i++) agents[i] = new ScriptedAgent(i);
            var engine = new GameRulesEngine();
            engine.StartNewMatch(agents, seed: 123, autoRunFirstTurn: false);

            Assert.AreEqual(GamePhase.InProgress, engine.State.Phase);
            Assert.AreEqual(24, engine.State.TotalCardCount());
            Assert.AreEqual(8, engine.State.PreservationThreshold);
            int presidentOwner = -1;
            for (int p = 0; p < 4; p++)
            {
                Assert.AreEqual(6, engine.State.Players[p].Hand.Count);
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

        private static void Simulation_MonitorCheckpointsEachStageAndCompletesOnce()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Monitor, CardType.Prisoner },
                new[] { CardType.President, CardType.Book },
                new[] { CardType.News, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });
            int actorCardId = engine.State.Players[0].Hand.Single(card => card.Type == CardType.Prisoner).InstanceId;
            int targetCardId = engine.State.Players[1].Hand.Single(card => card.Type == CardType.President).InstanceId;
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.Monitor).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[0].OnSelectTarget = (_, candidates) => candidates.Single(id => id == 1);
            agents[0].OnSelectHandCard = (_, candidates, _) => candidates.Single(id => id == actorCardId);
            agents[1].OnSelectHandCard = (_, candidates, _) => candidates.Single(id => id == targetCardId);
            agents[0].HoldTargetSelection = true;
            agents[0].HoldHandSelection = true;
            agents[1].HoldHandSelection = true;

            engine.StepSingleTurn();
            Assert.AreEqual("MonitorTarget", engine.PendingDecision?.Kind);
            Assert.IsTrue(InvokeResumePendingDecision(engine, 1));
            Assert.AreEqual("MonitorActorHand", engine.PendingDecision?.Kind);
            Assert.AreEqual(1, engine.PendingDecision.TargetPlayerId);
            Assert.IsTrue(InvokeResumePendingDecision(engine, actorCardId));
            Assert.AreEqual("MonitorTargetHand", engine.PendingDecision?.Kind);
            Assert.AreEqual(1, engine.PendingDecision.TargetPlayerId);
            Assert.AreEqual(actorCardId, engine.PendingDecision.CardInstanceId);
            Assert.IsTrue(InvokeResumePendingDecision(engine, targetCardId));
            Assert.IsFalse(InvokeResumePendingDecision(engine, targetCardId));

            Assert.IsTrue(engine.State.Players[0].HasHandCardType(CardType.President));
            Assert.IsTrue(engine.State.Players[1].HasHandCardType(CardType.Prisoner));
            Assert.AreEqual(1, engine.State.TurnCount);
        }

        private static void Simulation_InvalidSkillResponseFallsBackWithoutDeadlock()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Monitor, CardType.Prisoner },
                new[] { CardType.President, CardType.Book },
                new[] { CardType.News, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });
            var actorCard = engine.State.Players[0].Hand.Single(card => card.Type == CardType.Prisoner);
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.Monitor).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[0].OnSelectTarget = (_, _) => 99;
            agents[0].OnSelectHandCard = (_, candidates, _) => candidates[0];
            agents[1].OnSelectHandCard = (_, candidates, _) => candidates[0];

            engine.StepSingleTurn();

            Assert.IsTrue(engine.PendingDecision == null, "An invalid agent target must fall back to a legal target");
            Assert.AreEqual(1, engine.State.TurnCount);
            Assert.AreEqual(1, engine.State.Players[0].Hand.Count(card => card.InstanceId == actorCard.InstanceId)
                + engine.State.Players[1].Hand.Count(card => card.InstanceId == actorCard.InstanceId));
        }

        private static void Simulation_YoungLadyCheckpointPreservesDrawnCard()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.YoungLady, CardType.Prisoner },
                new[] { CardType.President, CardType.Book },
                new[] { CardType.News, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });
            var drawnEvents = 0;
            var returnedEvents = 0;
            engine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.YoungLadyDrawn) drawnEvents++;
                if (gameEvent.EventType == GameEventType.YoungLadyReturned) returnedEvents++;
            };
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.YoungLady).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[0].OnSelectTarget = (_, candidates) => candidates.Single(id => id == 1);
            agents[0].OnSelectHandCard = (_, candidates, _) => candidates[0];
            agents[0].HoldHandSelection = true;

            engine.StepSingleTurn();
            var checkpoint = engine.PendingDecision;
            Assert.AreEqual("YoungLadyReturnHand", checkpoint?.Kind);
            Assert.AreEqual(1, checkpoint.TargetPlayerId);
            Assert.IsTrue(checkpoint.CardInstanceId >= 0, "The random drawn card must be stored before asking for the return choice");
            Assert.AreEqual(1, drawnEvents);
            Assert.AreEqual(0, returnedEvents);
            var returnCardId = checkpoint.CandidateCardInstanceIds[0];
            Assert.IsTrue(InvokeResumePendingDecision(engine, returnCardId));
            Assert.IsFalse(InvokeResumePendingDecision(engine, returnCardId));
            Assert.AreEqual(1, drawnEvents);
            Assert.AreEqual(1, returnedEvents);
            Assert.AreEqual(1, engine.State.TurnCount);
        }

        private static bool InvokeResumePendingDecision(GameRulesEngine engine, object choice)
        {
            var method = typeof(GameRulesEngine).GetMethod("ResumePendingDecision");
            Assert.IsTrue(method != null, "GameRulesEngine must resume non-turn decisions through checkpoints");
            return (bool)method.Invoke(engine, new[] { choice });
        }

        private static void Simulation_InfectionPickCheckpointResumesOnce()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.Discipline, CardType.HealthCare },
                new[] { CardType.HomeGoer, CardType.Accomplice }
            }, faceUps: new[]
            {
                new[] { CardType.InfectedPerson }, Array.Empty<CardType>(),
                Array.Empty<CardType>(), Array.Empty<CardType>()
            }, preservation: new[] { CardType.News, CardType.Book });
            var infected = engine.State.Players[0].FaceUpCards.Single();
            int pickedId = engine.State.PreservationZone[0].InstanceId;
            var infectionEvents = 0;
            engine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.InfectionTriggered) infectionEvents++;
            };
            agents[0].HoldZoneSelection = true;

            engine.StepSingleTurn();
            Assert.AreEqual("InfectionPick", engine.PendingDecision?.Kind);
            Assert.IsTrue(infected.HasTriggeredInfection, "The delayed trigger must be marked before a choice can be resumed");
            Assert.IsTrue(InvokeResumePendingDecision(engine, pickedId));
            Assert.IsFalse(InvokeResumePendingDecision(engine, pickedId));
            Assert.AreEqual(1, infectionEvents);
            Assert.IsTrue(engine.State.Players[0].Hand.Any(card => card.InstanceId == pickedId));
            Assert.AreEqual(1, engine.State.TurnCount);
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

        private static void Simulation_TopStudentAlienResponseAndRevealResumeOnce()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.TopStudent, CardType.Book },
                new[] { CardType.Prisoner, CardType.News },
                new[] { CardType.Monitor, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });
            var resolvedEvents = 0;
            engine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.TopStudentResolved) resolvedEvents++;
            };
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.TopStudent).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[3].HoldAlienBluff = true;
            agents[0].HoldPrivateAcknowledgement = true;

            engine.StepSingleTurn();
            Assert.AreEqual("TopStudentAlienBluff", engine.PendingDecision?.Kind);
            Assert.IsTrue(engine.PendingDecision.SelectedPlayerIds.Contains(1));
            Assert.IsTrue(InvokeResumePendingDecision(engine, true));
            Assert.AreEqual("TopStudentRevealToUser", engine.PendingDecision?.Kind);
            Assert.AreEqual(1, agents[0].ReceivedPrivates.Count);
            Assert.CollectionEquals(new[] { 1, 3 }, agents[0].ReceivedPrivates[0].ResponderPlayerIds);
            Assert.IsTrue(engine.Knowledge.DidPlayerRespondToTopStudent(0, 3));
            Assert.IsFalse(engine.Knowledge.DidPlayerRespondToTopStudent(1, 3),
                "The response must remain private to the TopStudent user");
            Assert.AreEqual(0, resolvedEvents);

            Assert.IsTrue(InvokeResumePendingDecision(engine, true));
            Assert.IsFalse(InvokeResumePendingDecision(engine, true));
            agents[3].PendingAlienBluffCallback(false);
            agents[0].PendingPrivateAcknowledgement();
            Assert.AreEqual(1, agents[0].ReceivedPrivates.Count);
            Assert.AreEqual(1, resolvedEvents);
            Assert.AreEqual(1, engine.State.TurnCount);
        }

        private static void Rules_YoungLady_DrawsRandomCardAndReturnsChosenCard()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.YoungLady, CardType.Prisoner },
                new[] { CardType.President, CardType.Monitor },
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
            Assert.IsTrue(engine.State.Players[0].HasHandCardType(CardType.President) || engine.State.Players[0].HasHandCardType(CardType.Monitor));
            Assert.AreEqual(2, engine.State.Players[1].Hand.Count);
            Assert.IsTrue(engine.State.Players[1].HasHandCardType(CardType.Prisoner));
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

        private static void Simulation_NewsPicksRemainHiddenUntilAllSeatsChoose()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.News, CardType.Prisoner },
                new[] { CardType.President, CardType.Book },
                new[] { CardType.Monitor, CardType.Discipline },
                new[] { CardType.Alien, CardType.HomeGoer }
            });
            int[] passedIds = engine.State.Players
                .Select((seat, playerId) => seat.Hand[playerId == 0 ? 1 : 0].InstanceId).ToArray();
            int newsPassedEvents = 0;
            engine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.NewsPassed) newsPassedEvents++;
            };
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.News).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
                agents[playerId].HoldHandSelection = true;

            engine.StepSingleTurn();
            int[] countsBeforePass = engine.State.Players.Select(seat => seat.Hand.Count).ToArray();
            for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
            {
                Assert.AreEqual("NewsCollectChoice", engine.PendingDecision?.Kind);
                Assert.AreEqual(playerId, engine.PendingDecision.StepIndex);
                Assert.IsTrue(engine.PendingDecision.SelectedCardInstanceIds.SequenceEqual(passedIds.Take(playerId)));
                Assert.AreEqual(0, newsPassedEvents);
                for (int seat = 0; seat < GameState.PlayerCount; seat++)
                    Assert.AreEqual(countsBeforePass[seat], engine.State.Players[seat].Hand.Count,
                        "No hand may change until all four concealed picks are collected");
                Assert.IsTrue(InvokeResumePendingDecision(engine, passedIds[playerId]));
            }

            Assert.IsFalse(InvokeResumePendingDecision(engine, passedIds[3]));
            Assert.AreEqual(1, newsPassedEvents);
            for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
                Assert.IsTrue(engine.State.Players[(playerId + 1) % GameState.PlayerCount].Hand
                    .Any(card => card.InstanceId == passedIds[playerId]));
            Assert.AreEqual(1, engine.State.TurnCount);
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

        private static void Simulation_BookAndDisciplinePrivateAcksResumeOnce()
        {
            var (bookEngine, bookAgents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.President },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.Discipline, CardType.Alien },
                new[] { CardType.HomeGoer, CardType.Prisoner }
            }, preservation: new[] { CardType.TopStudent, CardType.YoungLady });
            bookAgents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.Book).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            bookAgents[0].HoldPrivateAcknowledgement = true;
            int bookPeeks = 0;
            bookEngine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.PrivatePeek && gameEvent.CardType == CardType.Book) bookPeeks++;
            };

            bookEngine.StepSingleTurn();
            Assert.AreEqual("BookPrivateAcknowledgement", bookEngine.PendingDecision?.Kind);
            Assert.AreEqual(1, bookAgents[0].ReceivedPrivates.Count);
            Assert.AreEqual(1, bookPeeks);
            Assert.IsTrue(InvokeResumePendingDecision(bookEngine, true));
            Assert.IsFalse(InvokeResumePendingDecision(bookEngine, true));
            bookAgents[0].PendingPrivateAcknowledgement();
            Assert.AreEqual(1, bookPeeks);
            Assert.AreEqual(1, bookEngine.State.TurnCount);

            var (disciplineEngine, disciplineAgents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Discipline, CardType.President },
                new[] { CardType.Prisoner, CardType.Alien },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.HomeGoer, CardType.Book }
            });
            var targetCards = disciplineEngine.State.Players[1].Hand.ToArray();
            disciplineAgents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.Discipline).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            disciplineAgents[0].OnSelectTarget = (_, candidates) => candidates.Single(id => id == 1);
            disciplineAgents[0].HoldTargetSelection = true;
            disciplineAgents[0].HoldPrivateAcknowledgement = true;
            int disciplinePeeks = 0;
            disciplineEngine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.PrivatePeek && gameEvent.CardType == CardType.Discipline) disciplinePeeks++;
            };

            disciplineEngine.StepSingleTurn();
            Assert.AreEqual("DisciplineTarget", disciplineEngine.PendingDecision?.Kind);
            Assert.IsTrue(InvokeResumePendingDecision(disciplineEngine, 1));
            Assert.AreEqual("DisciplinePrivateAcknowledgement", disciplineEngine.PendingDecision?.Kind);
            Assert.AreEqual(1, disciplineAgents[0].ReceivedPrivates.Count);
            Assert.AreEqual(1, disciplinePeeks);
            foreach (var card in targetCards)
                Assert.IsTrue(disciplineEngine.Knowledge.TryGetKnownType(0, card.InstanceId, out _));
            Assert.IsTrue(InvokeResumePendingDecision(disciplineEngine, true));
            Assert.IsFalse(InvokeResumePendingDecision(disciplineEngine, true));
            Assert.AreEqual(1, disciplinePeeks);
            Assert.AreEqual(1, disciplineEngine.State.TurnCount);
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

        private static void Simulation_HealthCarePickResumesOnce()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.HealthCare, CardType.President },
                new[] { CardType.Monitor },
                new[] { CardType.News },
                new[] { CardType.HomeGoer }
            }, faceUps: new[]
            {
                new[] { CardType.Book }, new[] { CardType.TopStudent },
                Array.Empty<CardType>(), Array.Empty<CardType>()
            });
            int targetId = engine.State.Players[1].FaceUpCards.Single().InstanceId;
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.HealthCare).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[0].HoldZoneSelection = true;
            int transferEvents = 0;
            engine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.CardTransferred && gameEvent.CardInstanceId == targetId) transferEvents++;
            };

            engine.StepSingleTurn();
            Assert.AreEqual("HealthCarePick", engine.PendingDecision?.Kind);
            Assert.IsTrue(engine.PendingDecision.ZoneContext.Options.Any(option => option.CardInstanceId == targetId));
            Assert.IsTrue(InvokeResumePendingDecision(engine, targetId));
            Assert.IsFalse(InvokeResumePendingDecision(engine, targetId));
            agents[0].PendingZoneCallback(targetId);
            Assert.AreEqual(1, transferEvents);
            Assert.IsTrue(engine.State.Players[0].Hand.Any(card => card.InstanceId == targetId));
            Assert.AreEqual(1, engine.State.TurnCount);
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

        private static void Simulation_HomeGoerResumesBetweenZoneAndHand()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.HomeGoer, CardType.Prisoner },
                new[] { CardType.President, CardType.Book },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.Alien, CardType.Discipline }
            }, preservation: new[] { CardType.TopStudent });
            int preservationId = engine.State.PreservationZone[0].InstanceId;
            int prisonerId = engine.State.Players[0].Hand.Single(card => card.Type == CardType.Prisoner).InstanceId;
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.HomeGoer).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[0].HoldZoneSelection = true;
            agents[0].HoldHandSelection = true;
            int swaps = 0;
            engine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.CardsSwapped) swaps++;
            };

            engine.StepSingleTurn();
            Assert.AreEqual("HomeGoerZone", engine.PendingDecision?.Kind);
            Assert.IsTrue(InvokeResumePendingDecision(engine, preservationId));
            Assert.AreEqual("HomeGoerHand", engine.PendingDecision?.Kind);
            Assert.AreEqual(preservationId, engine.PendingDecision.CardInstanceId);
            Assert.IsTrue(engine.PendingDecision.CandidateCardInstanceIds.Contains(prisonerId));
            Assert.IsTrue(InvokeResumePendingDecision(engine, prisonerId));
            Assert.IsFalse(InvokeResumePendingDecision(engine, prisonerId));
            Assert.AreEqual(1, swaps);
            Assert.AreEqual(CardType.TopStudent, engine.State.Players[0].Hand.Single().Type);
            Assert.AreEqual(CardType.Prisoner, engine.State.PreservationZone.Single().Type);
            Assert.AreEqual(1, engine.State.TurnCount);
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

        private static void Simulation_AccompliceResumesBetweenSourceAndDestination()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Accomplice, CardType.President },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.Discipline, CardType.Alien },
                new[] { CardType.HomeGoer, CardType.Prisoner }
            }, doubts: new[]
            {
                Array.Empty<CardType>(), new[] { CardType.TopStudent },
                Array.Empty<CardType>(), Array.Empty<CardType>()
            });
            int doubtId = engine.State.Players[1].DoubtCards[0].InstanceId;
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.Accomplice).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[0].HoldZoneSelection = true;
            agents[0].HoldTargetSelection = true;
            int transferEvents = 0;
            engine.OnGameEvent += gameEvent =>
            {
                if (gameEvent.EventType == GameEventType.CardTransferred && gameEvent.CardInstanceId == doubtId) transferEvents++;
            };

            engine.StepSingleTurn();
            Assert.AreEqual("AccompliceZone", engine.PendingDecision?.Kind);
            Assert.IsTrue(InvokeResumePendingDecision(engine, doubtId));
            Assert.AreEqual("AccompliceTarget", engine.PendingDecision?.Kind);
            Assert.AreEqual(1, engine.PendingDecision.SourcePlayerId);
            Assert.IsFalse(engine.PendingDecision.CandidatePlayerIds.Contains(1));
            Assert.IsTrue(InvokeResumePendingDecision(engine, 2));
            Assert.IsFalse(InvokeResumePendingDecision(engine, 2));
            Assert.AreEqual(1, transferEvents);
            Assert.AreEqual(0, engine.State.Players[1].DoubtCards.Count);
            Assert.AreEqual(doubtId, engine.State.Players[2].DoubtCards.Single().InstanceId);
            Assert.AreEqual(1, engine.State.TurnCount);
        }

        private static void Rules_Infected_TriggersOnlyWhenNextTurnArrivesAndFizzlesFrom2CardHand()
        {
            // Case 1: Playing Infected from a 3-card hand (drops to 2) -> next turn arrives -> triggers once!
            var (engine1, agents1) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.InfectedPerson, CardType.President, CardType.Book },
                    new[] { CardType.Monitor, CardType.News, CardType.YoungLady },
                    new[] { CardType.Discipline },
                    new[] { CardType.HomeGoer }
                },
                preservation: new[] { CardType.TopStudent });

            var inf1 = engine1.State.Players[0].Hand.First(c => c.Type == CardType.InfectedPerson);
            var pres1 = engine1.State.PreservationZone[0];
            agents1[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = inf1.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            engine1.StepSingleTurn(); // Turn 0: P0 plays Infected -> hand=2
            engine1.StepSingleTurn(); // Turn 1: P1 plays -> hand=2
            engine1.StepSingleTurn(); // Turn 2: P2 skipped (hand=1)
            engine1.StepSingleTurn(); // Turn 3: P3 skipped (hand=1)

            agents1[0].OnSelectZoneCard = (s, ctx, _) => pres1.InstanceId;
            agents1[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = pres1.InstanceId, ActionType = PlayActionType.Doubt, TargetPlayerId = 1 };
            engine1.StepSingleTurn();

            Assert.IsTrue(inf1.HasTriggeredInfection);
            Assert.AreEqual(2, engine1.State.Players[0].Hand.Count);
            Assert.AreEqual(1, engine1.State.Players[1].DoubtCards.Count);

            // Case 2: Official rule — playing Infected from a 2-card hand locks P0 at 1 card -> no next turn -> does NOT trigger!
            var (engine2, agents2) = CreateCustomEngine(
                new[]
                {
                    new[] { CardType.InfectedPerson, CardType.President },
                    new[] { CardType.Monitor, CardType.News, CardType.Book },
                    new[] { CardType.Discipline },
                    new[] { CardType.HomeGoer }
                },
                preservation: new[] { CardType.TopStudent });

            var inf2 = engine2.State.Players[0].Hand.First(c => c.Type == CardType.InfectedPerson);
            var origPres = engine2.State.PreservationZone[0];
            agents2[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = inf2.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            engine2.StepSingleTurn(); // Turn 0: P0 plays Infected -> hand=1 (locked!)
            engine2.StepSingleTurn(); // Turn 1: P1 plays -> hand=2
            engine2.StepSingleTurn(); // Turn 2: P2 skipped
            engine2.StepSingleTurn(); // Turn 3: P3 skipped

            bool prompted = false;
            agents2[0].OnSelectZoneCard = (s, ctx, _) => { prompted = true; return ctx.Options[0].CardInstanceId; };
            engine2.StepSingleTurn(); // Turn 4: P0 is locked -> skipped without triggering Infected
            Assert.IsFalse(prompted, "Locked 1-card player must NOT receive InfectedPerson trigger");
            Assert.IsFalse(inf2.HasTriggeredInfection);
            Assert.AreEqual(1, engine2.State.Players[0].Hand.Count);
            Assert.IsTrue(engine2.State.PreservationZone.Any(c => c.InstanceId == origPres.InstanceId));
        }

        private static void Rules_OneCardLockProtectsHandFromCardMovingSkills()
        {
            // Monitor & YoungLady skip locked 1-card players and fizzle if all others are locked
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Monitor, CardType.YoungLady, CardType.President },
                new[] { CardType.Book },      // locked (1 card)
                new[] { CardType.News },      // locked (1 card)
                new[] { CardType.HomeGoer, CardType.Discipline } // unlocked (2 cards)
            });

            List<int> seenCandidates = null;
            var monitor = engine.State.Players[0].Hand.First(c => c.Type == CardType.Monitor);
            agents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = monitor.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            agents[0].OnSelectTarget = (s, cands) => { seenCandidates = new List<int>(cands); return cands[0]; };
            engine.StepSingleTurn();

            Assert.CollectionEquals(new[] { 3 }, seenCandidates, "Monitor must exclude locked 1-card seats");

            // News skips locked 1-card players and passes to next unlocked seat clockwise
            var (newsEngine, newsAgents) = CreateCustomEngine(new[]
            {
                new[] { CardType.News, CardType.Prisoner }, // actor (drops to 1 during turn, still participates)
                new[] { CardType.President },               // locked -> skipped!
                new[] { CardType.Monitor, CardType.Book },  // unlocked -> receives from P0, passes to P0!
                new[] { CardType.Alien }                    // locked -> skipped!
            });
            var newsCard = newsEngine.State.Players[0].Hand.First(c => c.Type == CardType.News);
            var p0Card = newsEngine.State.Players[0].Hand.First(c => c.Type == CardType.Prisoner);
            var p2Card = newsEngine.State.Players[2].Hand.First(c => c.Type == CardType.Monitor);
            newsAgents[0].OnTurnAction = (s, k) => new TurnActionChoice { CardInstanceId = newsCard.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            newsAgents[0].OnSelectHandCard = (s, cands, _) => p0Card.InstanceId;
            newsAgents[2].OnSelectHandCard = (s, cands, _) => p2Card.InstanceId;
            newsEngine.StepSingleTurn();

            Assert.IsTrue(newsEngine.State.Players[1].HasHandCardType(CardType.President), "Locked seat 1 hand must stay untouched");
            Assert.IsTrue(newsEngine.State.Players[3].HasHandCardType(CardType.Alien), "Locked seat 3 hand must stay untouched");
            Assert.IsTrue(newsEngine.State.Players[2].HasHandCardType(CardType.Prisoner), "Seat 0 must pass over locked seat 1 to seat 2");
            Assert.IsTrue(newsEngine.State.Players[0].HasHandCardType(CardType.Monitor), "Seat 2 must pass over locked seat 3 to seat 0");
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
        private static void RulesDecisionCheckpoint_CloneCopiesCandidatesAndContinuationData()
        {
            var type = Type.GetType("ColdHer.Core.RulesDecisionCheckpoint, CoreTestRunner");
            Assert.IsTrue(type != null, "RulesDecisionCheckpoint must exist");
            var checkpoint = Activator.CreateInstance(type);
            type.GetField("Kind").SetValue(checkpoint, "TurnAction");
            var candidates = new List<int> { 1, 2 };
            type.GetField("CandidateCardInstanceIds").SetValue(checkpoint, candidates);
            var clone = type.GetMethod("Clone").Invoke(checkpoint, null);
            candidates.Add(3);
            var cloneCandidates = (System.Collections.IList)type.GetField("CandidateCardInstanceIds").GetValue(clone);
            Assert.AreEqual(2, cloneCandidates.Count);
            Assert.AreEqual("TurnAction", type.GetField("Kind").GetValue(clone));
        }

        private static void Simulation_TurnActionCheckpointResumesExactlyOnce()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Prisoner },
                new[] { CardType.Monitor, CardType.News },
                new[] { CardType.Discipline, CardType.HealthCare },
                new[] { CardType.HomeGoer, CardType.Accomplice }
            });
            agents[0].HoldTurnAction = true;
            engine.StepSingleTurn();
            var checkpoint = engine.PendingDecision;
            Assert.IsTrue(checkpoint != null, "A pending turn action must be captured before the agent responds");
            checkpoint.CandidateCardInstanceIds.Clear();
            var cardId = engine.State.Players[0].Hand[0].InstanceId;
            var prisonerId = engine.State.Players[0].Hand[1].InstanceId;
            Assert.IsFalse(engine.ResumePendingTurnAction(new TurnActionChoice
            {
                CardInstanceId = prisonerId,
                ActionType = PlayActionType.Preservation
            }));
            Assert.IsTrue(engine.PendingDecision?.CandidateCardInstanceIds.Contains(cardId) == true,
                "An invalid choice must leave the original checkpoint intact");
            var choice = new TurnActionChoice { CardInstanceId = cardId, ActionType = PlayActionType.Preservation };
            Assert.IsTrue(engine.ResumePendingTurnAction(choice));
            Assert.IsFalse(engine.ResumePendingTurnAction(choice));

            agents[1].HoldTurnAction = true;
            engine.StepSingleTurn();
            agents[0].PendingTurnCallback(choice);
            Assert.AreEqual(1, engine.PendingDecision.ActorPlayerId);
            Assert.AreEqual(1, engine.State.PreservationZone.Count);
            Assert.AreEqual(1, engine.State.TurnCount);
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

        private static void AI_AlienBluffDoesNotDependOnCharacterProfile()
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

            Assert.AreEqual(resYes, resNo, "同一局势下外星人的答复不应取决于角色性格");
        }

        private static void AI_Baseline_ReportsOutcomesAndPreservesDeckAcrossSeeds()
        {
            var result = AIBenchmark.RunLegacy(seedStart: 1, matchCount: 100);
            Assert.AreEqual(100, result.MatchCount);
            Assert.AreEqual(100, result.OutcomeCounts.Values.Sum());
            Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, result.CardCountPerMatch);
            Assert.IsTrue(result.MaxTurns <= 60, "All baseline matches must stay within the turn limit");
            Assert.IsTrue(result.OutcomeCounts.Count > 0, "Baseline must report at least one terminal outcome");
        }

        private static void AI_Benchmark_MixedStrategiesRotateSeats()
        {
            var result = AIBenchmark.RunMixedComparison(seedStart: 501, pairedSeedCount: 500);
            Assert.AreEqual(1000, result.MatchCount);
            Assert.AreEqual(1000, result.OutcomeCounts.Values.Sum());
            Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, result.CardCountPerMatch);
            Assert.AreEqual(result.NewStrategyWinnerEntries + result.LegacyStrategyWinnerEntries,
                result.WinnerListCounts.Sum(), "Every terminal winner must belong to exactly one benchmark group");
            Assert.IsTrue(result.NewStrategyWinnerEntries <= 2000 && result.LegacyStrategyWinnerEntries <= 2000,
                "Each strategy controls two seats per match and can appear at most twice in a winner list");
            Assert.AreEqual(result.NewStrategyWinnerEntries, result.NewStrategyWinnerSeats.Sum());
            Assert.AreEqual(result.LegacyStrategyWinnerEntries, result.LegacyStrategyWinnerSeats.Sum());
            Assert.IsTrue(result.MaxTurns <= 60);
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
                Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, allTypes.Count);
                foreach (var pair in deck) Assert.AreEqual(pair.Value, allTypes.Count(type => type == pair.Key));
            }
        }

        private static void Sampler_UnlocatedPrisonerStaysOutOfDoubtZone()
        {
            var (state, knowledge) = CreateSamplerState(impossibleDuplicate: false);
            var ownerHand = state.Players[3].Hand;
            var prisoner = ownerHand.First(card => card.Type == CardType.Prisoner);
            var homeGoer = ownerHand.First(card => card.Type == CardType.HomeGoer);
            knowledge.ObserveCard(0, prisoner);
            knowledge.ObserveCard(0, homeGoer);
            knowledge.ForgetCardForAllExcept(prisoner.InstanceId);
            knowledge.ForgetCardForAllExcept(homeGoer.InstanceId);

            var observation = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            var result = HiddenInformationSampler.Sample(observation, new Random(911), 80);
            Assert.IsTrue(result.Succeeded, result.Failure?.Reason);
            foreach (var world in result.Worlds)
            {
                Assert.IsTrue(world.Players.SelectMany(player => player.Hand).Contains(CardType.Prisoner));
                Assert.IsFalse(world.Players.SelectMany(player => player.Doubt).Contains(CardType.Prisoner));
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

        private static void Sampler_RespectsUnlocatedKnownTypeMultiplicity()
        {
            var (state, knowledge) = CreateSamplerState(impossibleDuplicate: false);
            var formerlyKnown = state.Players[1].Hand[0];
            knowledge.ForgetCardForAllExcept(formerlyKnown.InstanceId);
            var observation = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            var viewer = observation.Players.Single(player => player.PlayerId == observation.ViewerPlayerId);
            Assert.IsTrue(viewer.UnlocatedKnownTypes.Contains(formerlyKnown.Type));

            var result = HiddenInformationSampler.Sample(observation, new Random(73), 40);
            Assert.IsTrue(result.Succeeded, result.Failure?.Reason);
            foreach (var world in result.Worlds)
            {
                var types = world.Players.SelectMany(player => player.Hand.Concat(player.Doubt))
                    .Concat(world.Preservation).ToList();
                foreach (var type in viewer.UnlocatedKnownTypes)
                    Assert.IsTrue(types.Count(candidate => candidate == type) >= 1,
                        "A sampled world must preserve every unlocated known card type");
            }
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

        private static (GameState State, PlayerKnowledgeTracker Knowledge) CreateSkillSearchState(
            CardType skillType, CardType? otherFaceUpType = null, int skillActorId = 0)
        {
            var state = GameState.CreateEmpty(preservationThreshold: 5, maxTurnLimit: 1);
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = skillActorId;
            var deck = CardSpec.CreateStandardDeck();
            CardInstance Take(CardType type, int ownerId)
            {
                int index = deck.FindIndex(card => card.Type == type);
                Assert.IsTrue(index >= 0, "Skill-search fixture must use each standard card copy at most once");
                var card = deck[index];
                deck.RemoveAt(index);
                card.OwnerPlayerId = ownerId;
                card.Zone = CardZone.Hand;
                card.IsFaceUp = false;
                return card;
            }

            CardType[][] hands =
            {
                new[] { CardType.Monitor, CardType.News, CardType.HealthCare, CardType.TopStudent, CardType.YoungLady, CardType.Discipline },
                new[] { CardType.President, CardType.Prisoner, CardType.Book, CardType.Discipline, CardType.Monitor, CardType.News },
                new[] { CardType.Alien, CardType.News, CardType.HomeGoer, CardType.Accomplice, CardType.HealthCare, CardType.YoungLady },
                new[] { CardType.InfectedPerson, CardType.Book, CardType.Discipline, CardType.YoungLady, CardType.TopStudent, CardType.HomeGoer }
            };
            for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
            {
                state.Players[playerId].SeatName = $"玩家{playerId + 1}";
                foreach (var type in hands[playerId])
                    state.Players[playerId].Hand.Add(Take(type, playerId));
            }
            Assert.AreEqual(0, deck.Count);

            void PutFaceUp(int playerId, CardType type)
            {
                var card = state.Players[playerId].Hand.First(item => item.Type == type);
                state.Players[playerId].Hand.Remove(card);
                card.Zone = CardZone.FaceUp;
                card.IsFaceUp = true;
                state.Players[playerId].FaceUpCards.Add(card);
                state.AddPublicAction(playerId, -1, PlayActionType.FaceUpSkill, type);
            }

            if (otherFaceUpType.HasValue) PutFaceUp(1, otherFaceUpType.Value);
            PutFaceUp(skillActorId, skillType);

            var knowledge = new PlayerKnowledgeTracker();
            for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
                knowledge.ObserveAll(playerId, state.Players[playerId].Hand);
            foreach (var player in state.Players)
                foreach (var card in player.FaceUpCards)
                    knowledge.ObserveByAll(card);
            return (state, knowledge);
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
                int handCount = playerId == 1 ? 5 : 6;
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
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var agent = new MemoryAIPlayerAgent(0, profile, 7, policy);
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
        private static void AIOutcomeSearch_ReturnsReproducibleLegalAction()
        {
            var (state, knowledge) = CreateSamplerState(impossibleDuplicate: false);
            var observation = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var first = AIOutcomeSearch.ChooseTurnAction(observation, profile, 812, 4);
            var second = AIOutcomeSearch.ChooseTurnAction(observation, profile, 812, 4);
            Assert.IsTrue(first != null, "Search must return an action when valid determinization samples exist");
            Assert.AreEqual(first.CardToken, second.CardToken);
            Assert.AreEqual(first.ActionType, second.ActionType);
            Assert.AreEqual(first.TargetPlayerId, second.TargetPlayerId);
            Assert.IsTrue(observation.OwnHand.Any(card => card.SelectionToken == first.CardToken && card.Type != CardType.Prisoner));
            Assert.IsTrue(first.ActionType != PlayActionType.Doubt || first.TargetPlayerId != observation.ViewerPlayerId);
        }

        private static void AIOutcomeSearch_SelectsSkillTargetFromLegalObservation()
        {
            var (state, knowledge) = CreateSamplerState(impossibleDuplicate: false);
            var monitor = state.Players[0].Hand.First(card => card.Type == CardType.Monitor);
            state.Players[0].Hand.Remove(monitor);
            monitor.Zone = CardZone.FaceUp;
            monitor.OwnerPlayerId = 0;
            monitor.IsFaceUp = true;
            state.Players[0].FaceUpCards.Add(monitor);
            knowledge.ObserveByAll(monitor);
            state.CurrentTurnPlayerId = 0;
            state.AddPublicAction(0, -1, PlayActionType.FaceUpSkill, CardType.Monitor);
            var candidates = new List<int> { 1, 2, 3 };
            const string prompt = "【班长】请选择要与你交换手牌的玩家：";
            var request = PlayerObservationFactory.CreateTargetPlayer(state, knowledge, 0, prompt, candidates);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var first = AIOutcomeSearch.ChooseTargetPlayer(request.Observation, request.TargetRequest, profile, 207, 4);
            var second = AIOutcomeSearch.ChooseTargetPlayer(request.Observation, request.TargetRequest, profile, 207, 4);
            Assert.IsTrue(first.HasValue && candidates.Contains(first.Value));
            Assert.AreEqual(first, second);

            AIOutcomeSearch.ResetDiagnostics();
            int selected = -1;
            new MemoryAIStrategy(profile, 209).RequestSelectTargetPlayer(
                request.Observation, request.TargetRequest, choice => selected = choice);
            Assert.IsTrue(candidates.Contains(selected));
            var diagnostics = AIOutcomeSearch.GetDiagnostics();
            Assert.AreEqual(1, diagnostics.DecisionCount);
            Assert.IsTrue(diagnostics.SimulatedMatchCount > 0);
        }

        private static void AIOutcomeSearch_SelectsDisciplineTargetFromLegalObservation()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.Discipline, skillActorId: 3);
            var candidates = new List<int> { 0, 1, 2 };
            const string prompt = "【风纪委员】请选择要查看手牌的玩家：";
            var request = PlayerObservationFactory.CreateTargetPlayer(state, knowledge, 3, prompt, candidates);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            const int strategySeed = 821;
            int? expected = AIOutcomeSearch.ChooseTargetPlayer(request.Observation, request.TargetRequest,
                profile, new Random(strategySeed).Next());
            Assert.IsTrue(expected.HasValue && candidates.Contains(expected.Value),
                "Discipline target search must use only one of the rule-provided opponents");

            AIOutcomeSearch.ResetDiagnostics();
            int selected = -1;
            new MemoryAIStrategy(profile, strategySeed).RequestSelectTargetPlayer(
                request.Observation, request.TargetRequest, choice => selected = choice);
            Assert.AreEqual(expected.Value, selected);
            Assert.AreEqual(1, AIOutcomeSearch.GetDiagnostics().DecisionCount);
        }

        private static void AIOutcomeSearch_SelectsNewsHandCardFromLegalObservation()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.News);
            const string prompt = "【新闻部】请选择 1 张手牌传给左手边的 玩家2：";
            var handIds = state.Players[0].Hand.Select(card => card.InstanceId).ToList();
            var request = PlayerObservationFactory.CreateHandCard(state, knowledge, 0, prompt, handIds, allowSkip: false);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            const int strategySeed = 431;
            int? expected = AIOutcomeSearch.ChooseHandCard(request.Observation, request.HandRequest, profile,
                new Random(strategySeed).Next());
            Assert.IsTrue(expected.HasValue, "The news choice must be reached in the simulated rules flow");

            AIOutcomeSearch.ResetDiagnostics();
            int selected = -1;
            new MemoryAIStrategy(profile, strategySeed).RequestSelectHandCard(
                request.Observation, request.HandRequest, choice => selected = choice);
            Assert.AreEqual(expected.Value, selected);
            Assert.IsTrue(request.HandRequest.CandidateTokens.Contains(selected));
            Assert.AreEqual(1, AIOutcomeSearch.GetDiagnostics().DecisionCount);
        }

        private static void AIOutcomeSearch_ReplaysMonitorTargetForHandChoice()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.Monitor);
            const string prompt = "【班长】请选择 1 张手牌背面交给 玩家3：";
            var handIds = state.Players[0].Hand.Select(card => card.InstanceId).ToList();
            var request = PlayerObservationFactory.CreateHandCard(state, knowledge, 0, prompt, handIds, allowSkip: false);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            int? selected = AIOutcomeSearch.ChooseHandCard(request.Observation, request.HandRequest, profile, 461);
            Assert.IsTrue(selected.HasValue,
                "Replaying a hand-choice branch must preserve the previously selected monitor target");
            Assert.IsTrue(request.HandRequest.CandidateTokens.Contains(selected.Value));
        }

        private static void AIOutcomeSearch_ReplaysYoungLadyTargetAndDrawForReturnChoice()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.YoungLady, skillActorId: 3);
            var drawn = state.Players[1].Hand.Single(card => card.Type == CardType.Prisoner);
            state.Players[1].Hand.Remove(drawn);
            drawn.OwnerPlayerId = 3;
            state.Players[3].Hand.Add(drawn);
            knowledge.ObserveCard(3, drawn);

            const string prompt = "【大小姐】你抽到了【犯人（0）】！请选择 1 张手牌背面返还给 玩家2：";
            var handIds = state.Players[3].Hand.Select(card => card.InstanceId).ToList();
            var request = PlayerObservationFactory.CreateHandCard(state, knowledge, 3, prompt, handIds, allowSkip: false);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            int? selected = AIOutcomeSearch.ChooseHandCard(request.Observation, request.HandRequest, profile, 467);
            Assert.IsTrue(selected.HasValue,
                "The return-card branch must replay the requested target and the observed random draw");
            Assert.IsTrue(request.HandRequest.CandidateTokens.Contains(selected.Value));
        }

        private static void AIOutcomeSearch_SelectsHealthCareZoneCardFromLegalObservation()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.HealthCare, otherFaceUpType: CardType.President);
            var context = new ZonePickContext
            {
                Kind = ZonePickKind.OtherFaceUpNonHealthCare,
                Prompt = "【保健委员】请选择 1 张其他玩家正面已打出的非【保健委员】牌加入手牌："
            };
            foreach (var player in state.Players)
                foreach (var card in player.FaceUpCards)
                    if (player.PlayerId != 0 && card.Type != CardType.HealthCare)
                        context.Options.Add(new ZoneCardOption
                        {
                            CardInstanceId = card.InstanceId,
                            OwnerPlayerId = player.PlayerId,
                            SlotIndex = player.FaceUpCards.IndexOf(card),
                            IsFaceUp = true,
                            KnownTypeForViewer = card.Type
                        });
            var request = PlayerObservationFactory.CreateZoneCard(state, knowledge, 0, context, allowSkip: false);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            const int strategySeed = 439;
            int? expected = AIOutcomeSearch.ChooseZoneCard(request.Observation, request.ZoneRequest, profile,
                new Random(strategySeed).Next());
            Assert.IsTrue(expected.HasValue, "The health-care choice must be reached in the simulated rules flow");

            AIOutcomeSearch.ResetDiagnostics();
            int selected = -1;
            new MemoryAIStrategy(profile, strategySeed).RequestSelectZoneCard(
                request.Observation, request.ZoneRequest, choice => selected = choice);
            Assert.AreEqual(expected.Value, selected);
            Assert.IsTrue(request.ZoneRequest.Options.Any(option => option.Token == selected));
            Assert.AreEqual(1, AIOutcomeSearch.GetDiagnostics().DecisionCount);
        }

        private static void AIOutcomeSearch_SelectsHomeGoerZoneOrSkipFromLegalObservation()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.HomeGoer, skillActorId: 2);
            foreach (int ownerId in new[] { 1, 3 })
            {
                var card = state.Players[ownerId].Hand.Single(item => item.Type == CardType.Book);
                state.Players[ownerId].Hand.Remove(card);
                card.OwnerPlayerId = -1;
                card.Zone = CardZone.Preservation;
                card.IsFaceUp = false;
                state.PreservationZone.Add(card);
            }

            var context = new ZonePickContext
            {
                Kind = ZonePickKind.PreservationSlot,
                Prompt = "【归宅部】请选择调和区 1 张扣置牌进行交换（或点跳过放弃）："
            };
            for (int slot = 0; slot < state.PreservationZone.Count; slot++)
            {
                var card = state.PreservationZone[slot];
                context.Options.Add(new ZoneCardOption
                {
                    CardInstanceId = card.InstanceId,
                    OwnerPlayerId = -1,
                    SlotIndex = slot,
                    IsFaceUp = false,
                    KnownTypeForViewer = null
                });
            }
            var request = PlayerObservationFactory.CreateZoneCard(state, knowledge, 2, context, allowSkip: true);
            Assert.AreEqual(2, request.Observation.PreservationCards.Count,
                "Unknown preservation cards must remain as anonymous slots in the observation");
            Assert.IsTrue(request.Observation.PublicHistory.Any(action => action.TurnCount == state.TurnCount
                && action.ActorPlayerId == 2 && action.ActionType == PlayActionType.FaceUpSkill
                && action.PublicCardType == CardType.HomeGoer), "The active HomeGoer action must be visible in the observation");
            var sampleCheck = HiddenInformationSampler.Sample(request.Observation, new Random(31), 1);
            Assert.IsTrue(sampleCheck.Succeeded,
                $"{sampleCheck.Failure?.Reason}; own={request.Observation.OwnHand.Count}, face={request.Observation.Players.Sum(player => player.FaceUpCards.Count)}, "
                + $"hand={request.Observation.Players.Sum(player => player.HandCount)}, doubt={request.Observation.Players.Sum(player => player.DoubtCount)}, "
                + $"pres={request.Observation.PreservationCards.Count}, known={request.Observation.Players.Sum(player => player.KnownCards.Count)}, "
                + $"unlocated={request.Observation.Players.Single(player => player.PlayerId == 2).UnlocatedKnownTypes.Count}");
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            const int strategySeed = 449;
            int? expected = AIOutcomeSearch.ChooseZoneCard(request.Observation, request.ZoneRequest, profile,
                new Random(strategySeed).Next());
            Assert.IsTrue(expected.HasValue,
                $"The HomeGoer continuation must be available to the search; simulated={AIOutcomeSearch.GetDiagnostics().SimulatedMatchCount}");

            AIOutcomeSearch.ResetDiagnostics();
            int selected = int.MinValue;
            var strategy = new MemoryAIStrategy(profile, strategySeed);
            strategy.RequestSelectZoneCard(
                request.Observation, request.ZoneRequest, choice => selected = choice);
            Assert.AreEqual(expected.Value, selected);
            Assert.IsTrue(request.ZoneRequest.Options.Any(option => option.Token == selected),
                "The deterministic fixture must enter HomeGoer's hand-selection continuation");
            Assert.AreEqual(1, AIOutcomeSearch.GetDiagnostics().DecisionCount);

            var selectedOption = request.ZoneRequest.Options.Single(option => option.Token == selected);
            const string handPrompt = "【归宅部】请选择 1 张自己的手牌（含犯人）换入调和区：";
            var handIds = state.Players[2].Hand.Select(card => card.InstanceId).ToList();
            var handRequest = PlayerObservationFactory.CreateHandCard(state, knowledge, 2, handPrompt, handIds, allowSkip: true);
            var strategyRandom = new Random(strategySeed);
            strategyRandom.Next();
            int? expectedHand = AIOutcomeSearch.ChooseHandCard(handRequest.Observation, handRequest.HandRequest,
                profile, strategyRandom.Next(), 4, selectedOption, ZonePickKind.PreservationSlot);
            Assert.IsTrue(expectedHand.HasValue, "The HomeGoer hand-search branch must be replayable");

            AIOutcomeSearch.ResetDiagnostics();
            int selectedHand = int.MinValue;
            strategy.RequestSelectHandCard(handRequest.Observation, handRequest.HandRequest,
                choice => selectedHand = choice);
            Assert.AreEqual(expectedHand.Value, selectedHand);
            Assert.IsTrue(selectedHand == -1 || handRequest.HandRequest.CandidateTokens.Contains(selectedHand));
            Assert.IsTrue(AIOutcomeSearch.GetDiagnostics().ReplayedPriorChoiceCount > 0,
                "The hand rollout must reuse the same preservation slot selected in the prior callback");
        }

        private static void AIOutcomeSearch_SelectsAccompliceSourceAndDestinationFromLegalObservation()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.Accomplice, skillActorId: 2);
            foreach (var entry in new[] { (Owner: 1, Type: CardType.President), (Owner: 3, Type: CardType.InfectedPerson) })
            {
                var card = state.Players[entry.Owner].Hand.Single(item => item.Type == entry.Type);
                state.Players[entry.Owner].Hand.Remove(card);
                card.Zone = CardZone.Doubt;
                card.IsFaceUp = false;
                state.Players[entry.Owner].DoubtCards.Add(card);
            }

            var context = new ZonePickContext
            {
                Kind = ZonePickKind.AnyDoubtCard,
                Prompt = "【共犯】请选择任意玩家面前 1 张怀疑牌进行转移："
            };
            for (int ownerId = 0; ownerId < GameState.PlayerCount; ownerId++)
                for (int slot = 0; slot < state.Players[ownerId].DoubtCards.Count; slot++)
                    context.Options.Add(new ZoneCardOption
                    {
                        CardInstanceId = state.Players[ownerId].DoubtCards[slot].InstanceId,
                        OwnerPlayerId = ownerId,
                        SlotIndex = slot,
                        IsFaceUp = false,
                        KnownTypeForViewer = null
                    });
            var request = PlayerObservationFactory.CreateZoneCard(state, knowledge, 2, context, allowSkip: false);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            const int strategySeed = 457;
            int? expected = AIOutcomeSearch.ChooseZoneCard(request.Observation, request.ZoneRequest, profile,
                new Random(strategySeed).Next());
            Assert.IsTrue(expected.HasValue, "The Accomplice source choice must be reached in the simulated rules flow");

            AIOutcomeSearch.ResetDiagnostics();
            int selected = -1;
            new MemoryAIStrategy(profile, strategySeed).RequestSelectZoneCard(
                request.Observation, request.ZoneRequest, choice => selected = choice);
            Assert.AreEqual(expected.Value, selected);
            Assert.IsTrue(request.ZoneRequest.Options.Any(option => option.Token == selected));
            Assert.AreEqual(1, AIOutcomeSearch.GetDiagnostics().DecisionCount);

            var strategy = new MemoryAIStrategy(profile, strategySeed);
            strategy.RequestSelectZoneCard(request.Observation, request.ZoneRequest, choice => selected = choice);
            var source = request.ZoneRequest.Options.Single(option => option.Token == selected);
            var destinations = Enumerable.Range(0, GameState.PlayerCount).Where(playerId => playerId != source.OwnerPlayerId).ToList();
            string targetPrompt = $"【共犯】请选择将该怀疑牌从 {state.Players[source.OwnerPlayerId].SeatName} 转移至哪位玩家面前：";
            var targetRequest = PlayerObservationFactory.CreateTargetPlayer(
                state, knowledge, 2, targetPrompt, destinations);

            AIOutcomeSearch.ResetDiagnostics();
            int destination = -1;
            strategy.RequestSelectTargetPlayer(targetRequest.Observation, targetRequest.TargetRequest,
                choice => destination = choice);
            Assert.IsTrue(destinations.Contains(destination));
            var replayedChoiceProperty = typeof(AIOutcomeSearchDiagnostics).GetProperty("ReplayedPriorChoiceCount");
            Assert.IsTrue(replayedChoiceProperty != null,
                "Search diagnostics must report whether a prior hidden skill choice was replayed");
            Assert.IsTrue((int)replayedChoiceProperty.GetValue(AIOutcomeSearch.GetDiagnostics()) > 0,
                "The destination rollout must preserve the selected Accomplice source card");
        }

        private static void AIOutcomeSearch_SelectsInfectionPickOrSkipFromLegalObservation()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.InfectedPerson, skillActorId: 3);
            foreach (int ownerId in new[] { 1, 3 })
            {
                var card = state.Players[ownerId].Hand.Single(item => item.Type == CardType.Book);
                state.Players[ownerId].Hand.Remove(card);
                card.OwnerPlayerId = -1;
                card.Zone = CardZone.Preservation;
                card.IsFaceUp = false;
                state.PreservationZone.Add(card);
                if (ownerId == 3) knowledge.ObserveCard(3, card);
            }
            var lastHandCard = state.Players[3].Hand.Single(item => item.Type == CardType.Discipline);
            state.Players[3].Hand.Remove(lastHandCard);
            lastHandCard.Zone = CardZone.Doubt;
            lastHandCard.IsFaceUp = false;
            state.Players[3].DoubtCards.Add(lastHandCard);
            knowledge.ObserveCard(3, lastHandCard);

            var context = new ZonePickContext
            {
                Kind = ZonePickKind.PreservationSlot,
                Prompt = "【感染者】发动！你可以从调和区选择 1 张扣置牌加入手牌（可跳过）："
            };
            for (int slot = 0; slot < state.PreservationZone.Count; slot++)
            {
                var card = state.PreservationZone[slot];
                context.Options.Add(new ZoneCardOption
                {
                    CardInstanceId = card.InstanceId,
                    OwnerPlayerId = -1,
                    SlotIndex = slot,
                    IsFaceUp = false,
                    KnownTypeForViewer = knowledge.TryGetLocatedKnownType(3, card.InstanceId, out var knownType)
                        ? knownType : (CardType?)null
                });
            }
            var request = PlayerObservationFactory.CreateZoneCard(state, knowledge, 3, context, allowSkip: true);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            const int strategySeed = 463;
            int? expected = AIOutcomeSearch.ChooseZoneCard(request.Observation, request.ZoneRequest, profile,
                new Random(strategySeed).Next());
            Assert.IsTrue(expected.HasValue, "The infection start-of-turn branch must be reached in the simulated rules flow");

            AIOutcomeSearch.ResetDiagnostics();
            int selected = int.MinValue;
            int selectedRepeat = int.MinValue;
            new MemoryAIStrategy(profile, strategySeed).RequestSelectZoneCard(
                request.Observation, request.ZoneRequest, choice => selected = choice);
            new MemoryAIStrategy(profile, strategySeed).RequestSelectZoneCard(
                request.Observation, request.ZoneRequest, choice => selectedRepeat = choice);
            Assert.AreEqual(selected, selectedRepeat);
            Assert.IsTrue(selected == -1 || request.ZoneRequest.Options.Any(option => option.Token == selected));
            Assert.AreEqual(2, AIOutcomeSearch.GetDiagnostics().DecisionCount);

            var skipOnlyRequest = new ZoneCardRequest(request.ZoneRequest.Prompt, request.ZoneRequest.Kind,
                Array.Empty<ObservedChoiceOption>(), allowSkip: true);
            int? forcedSkip = AIOutcomeSearch.ChooseZoneCard(request.Observation, skipOnlyRequest, profile, 479);
            Assert.IsTrue(forcedSkip.HasValue);
            Assert.AreEqual(-1, forcedSkip.Value,
                "A legal infection skip with one remaining card must resolve through the real endgame path");
        }

        private static void AIOutcomeSearch_SelectsAlienBluffFromLegalObservation()
        {
            var (state, knowledge) = CreateSkillSearchState(CardType.TopStudent);
            var request = PlayerObservationFactory.CreateAlienBluff(state, knowledge, 2, 0);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor);
            const int strategySeed = 443;
            bool? expected = AIOutcomeSearch.ChooseAlienBluff(request.Observation, request.BluffRequest, profile,
                new Random(strategySeed).Next());
            Assert.IsTrue(expected.HasValue, "The alien response must be reached in the simulated rules flow");

            AIOutcomeSearch.ResetDiagnostics();
            bool selected = !expected.Value;
            new MemoryAIStrategy(profile, strategySeed).RequestAlienBluff(
                request.Observation, request.BluffRequest, choice => selected = choice);
            Assert.AreEqual(expected.Value, selected);
            Assert.AreEqual(1, AIOutcomeSearch.GetDiagnostics().DecisionCount);
        }

        private static void AIOutcomeSearch_IgnoresUnobservedTruth()
        {
            var first = CreateSamplerState(impossibleDuplicate: false);
            var second = CreateSamplerState(impossibleDuplicate: false);
            var firstCard = first.State.Players[1].Hand[1];
            var secondCard = second.State.Players[2].Hand[1];
            var swap = firstCard.Type;
            firstCard.Type = secondCard.Type;
            secondCard.Type = swap;
            var observationA = PlayerObservationFactory.CreateTurnAction(first.State, first.Knowledge, 0).Observation;
            var observationB = PlayerObservationFactory.CreateTurnAction(second.State, second.Knowledge, 0).Observation;
            Assert.AreEqual(BuildObservationSignature(observationA), BuildObservationSignature(observationB));

            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var actionA = AIOutcomeSearch.ChooseTurnAction(observationA, profile, 993, 8);
            var actionB = AIOutcomeSearch.ChooseTurnAction(observationB, profile, 993, 8);
            Assert.AreEqual(actionA.CardToken, actionB.CardToken);
            Assert.AreEqual(actionA.ActionType, actionB.ActionType);
            Assert.AreEqual(actionA.TargetPlayerId, actionB.TargetPlayerId);
        }

        private static void AIOutcomeSearch_PreservesKnownWinningIdentity()
        {
            var state = GameState.CreateEmpty(preservationThreshold: 5, maxTurnLimit: 1);
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = 0;
            var deck = CardSpec.CreateStandardDeck();
            int nextId = 100;
            CardInstance Take(CardType type, int ownerId, CardZone zone)
            {
                int index = deck.FindIndex(card => card.Type == type);
                Assert.IsTrue(index >= 0, "Tactical fixture must use each standard card copy at most once");
                var template = deck[index];
                deck.RemoveAt(index);
                var card = CardInstance.Create(nextId++, type);
                card.OwnerPlayerId = zone == CardZone.Preservation ? -1 : ownerId;
                card.Zone = zone;
                card.IsFaceUp = zone == CardZone.FaceUp;
                return card;
            }

            foreach (var type in new[] { CardType.President, CardType.Alien })
                state.Players[0].Hand.Add(Take(type, 0, CardZone.Hand));
            foreach (var type in new[] { CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.Discipline, CardType.Book, CardType.News })
                state.PreservationZone.Add(Take(type, -1, CardZone.Preservation));
            foreach (var type in new[] { CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.YoungLady, CardType.Discipline, CardType.News, CardType.HealthCare })
                state.Players[0].FaceUpCards.Add(Take(type, 0, CardZone.FaceUp));
            CardType[][] otherHands =
            {
                new[] { CardType.News, CardType.InfectedPerson, CardType.HomeGoer },
                new[] { CardType.Discipline, CardType.Prisoner, CardType.Book },
                new[] { CardType.HomeGoer, CardType.Accomplice, CardType.HealthCare }
            };
            for (int playerId = 1; playerId < GameState.PlayerCount; playerId++)
                foreach (var type in otherHands[playerId - 1])
                    state.Players[playerId].Hand.Add(Take(type, playerId, CardZone.Hand));
            Assert.AreEqual(0, deck.Count);

            var knowledge = new PlayerKnowledgeTracker();
            knowledge.ObserveAll(0, state.Players[0].Hand);
            knowledge.ObserveAll(0, state.PreservationZone);
            var observation = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            var action = AIOutcomeSearch.ChooseTurnAction(observation,
                AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), 1481, 32);

            Assert.IsTrue(action != null);
            Assert.IsTrue(action.ActionType != PlayActionType.FaceUpSkill || action.CardToken !=
                observation.OwnHand.Single(card => card.Type == CardType.President).SelectionToken,
                "With certain successful student preservation, the search must not discard its winning student identity");
            var finalHandType = observation.OwnHand.First(card => card.SelectionToken != action.CardToken).Type;
            Assert.AreEqual(Faction.Student, CardSpec.Get(finalHandType.Value).Faction,
                "The retained identity must actually win when the already-complete preservation succeeds");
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
            Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, snapshot.State.TotalCardCount());
            Assert.AreEqual(engine1.State.TurnCount, snapshot.State.TurnCount);

            var engine2 = new GameRulesEngine();
            engine2.RestoreFromSnapshot(snapshot, agents1, autoRun: false);
            Assert.AreEqual(engine1.State.TurnCount, engine2.State.TurnCount);
            Assert.AreEqual(engine1.State.CurrentTurnPlayerId, engine2.State.CurrentTurnPlayerId);
            Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, engine2.State.TotalCardCount());

            engine2.RunToCompletion();
            Assert.AreEqual(GamePhase.Endgame, engine2.State.Phase);
            Assert.IsTrue(engine2.LastEndgameResult != null);
            Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, engine2.State.TotalCardCount());
        }

        private static void Snapshot_CloneSupportsLegacyNullPublicHistory()
        {
            var legacyState = GameState.CreateEmpty();
            legacyState.PublicActionHistory = null;
            var clone = MatchSnapshot.CloneState(legacyState);
            Assert.IsTrue(clone.PublicActionHistory != null);
            Assert.AreEqual(0, clone.PublicActionHistory.Count);
        }

        private static void Snapshot_AIPlannerStateRoundTrips()
        {
            var stateAndKnowledge = CreateSamplerState(impossibleDuplicate: false);
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var originalAgent = new MemoryAIPlayerAgent(0, profile, seed: 1831);
            var agents = new IPlayerAgent[]
            {
                originalAgent,
                new MemoryAIPlayerAgent(1, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed: 1832),
                new MemoryAIPlayerAgent(2, AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector), seed: 1833),
                new MemoryAIPlayerAgent(3, AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor), seed: 1834)
            };
            var engineBeforeSave = new GameRulesEngine();
            engineBeforeSave.LoadCustomStateForTest(stateAndKnowledge.State, stateAndKnowledge.Knowledge, agents, seed: 211);
            TurnActionChoice discarded = null;
            originalAgent.RequestTurnAction(engineBeforeSave.State, engineBeforeSave.Knowledge, choice => discarded = choice);
            Assert.IsTrue(discarded != null);

            var snapshot = engineBeforeSave.CreateSnapshot();
            var plannerStates = typeof(MatchSnapshot).GetField("AIPlannerStates")?.GetValue(snapshot)
                as System.Collections.IEnumerable;
            Assert.IsTrue(plannerStates != null, "AI planner state must be stored in the snapshot");
            var savedPlannerState = plannerStates.Cast<AIPlannerState>().Single(item => item.PlayerId == 0);
            Assert.AreEqual(1831, savedPlannerState.Seed);
            Assert.AreEqual(1L, savedPlannerState.DecisionSequence);

            var agentsAfterRestore = new IPlayerAgent[]
            {
                new MemoryAIPlayerAgent(0, profile, seed: 987654),
                new MemoryAIPlayerAgent(1, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed: 987655),
                new MemoryAIPlayerAgent(2, AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector), seed: 987656),
                new MemoryAIPlayerAgent(3, AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor), seed: 987657)
            };
            var engineAfterRestore = new GameRulesEngine();
            engineAfterRestore.RestoreFromSnapshot(snapshot, agentsAfterRestore, autoRun: false);

            TurnActionChoice uninterruptedNext = null;
            TurnActionChoice restoredNext = null;
            originalAgent.RequestTurnAction(engineBeforeSave.State, engineBeforeSave.Knowledge,
                choice => uninterruptedNext = choice);
            ((MemoryAIPlayerAgent)agentsAfterRestore[0]).RequestTurnAction(engineAfterRestore.State, engineAfterRestore.Knowledge,
                choice => restoredNext = choice);
            Assert.AreEqual(uninterruptedNext.CardInstanceId, restoredNext.CardInstanceId);
            Assert.AreEqual(uninterruptedNext.ActionType, restoredNext.ActionType);
            Assert.AreEqual(uninterruptedNext.TargetPlayerId, restoredNext.TargetPlayerId);
            Assert.AreEqual(uninterruptedNext.DialogueLine, restoredNext.DialogueLine);
        }
        private static void StressTest_1000FullAIMatches_ZeroExceptionsZeroDeadlocks()
        {
            var outcomeCounts = new Dictionary<EndgameOutcomeType, int>();
            for (int seed = 1; seed <= 1000; seed++)
            {
                var agents = new IPlayerAgent[]
                {
                    new MemoryAIPlayerAgent(0, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed * 10 + 1),
                    new MemoryAIPlayerAgent(1, AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer), seed * 10 + 2),
                    new MemoryAIPlayerAgent(2, AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector), seed * 10 + 3),
                    new MemoryAIPlayerAgent(3, AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor), seed * 10 + 4)
                };

                var engine = new GameRulesEngine();
                engine.StartNewMatch(agents, seed: seed, preservationThreshold: CardSpec.OfficialFourPlayerPreservationThreshold, maxTurnLimit: 60, autoRunFirstTurn: true);

                Assert.AreEqual(GamePhase.Endgame, engine.State.Phase, $"Match seed {seed} did not reach Endgame");
                Assert.IsTrue(engine.LastEndgameResult != null, $"Match seed {seed} missing EndgameResult");
                Assert.IsTrue(engine.State.TurnCount <= 60, $"Match seed {seed} exceeded max turns");
                Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, engine.State.TotalCardCount(), $"Match seed {seed} card count drifted");
                Assert.IsTrue(agents.Cast<MemoryAIPlayerAgent>().All(agent => agent.PolicyErrorCount == 0),
                    $"Match seed {seed} took the invalid-policy fallback");

                var outcome = engine.LastEndgameResult.Outcome;
                outcomeCounts[outcome] = outcomeCounts.TryGetValue(outcome, out int c) ? c + 1 : 1;
            }

            Console.WriteLine("  1000-match outcome distribution: " + string.Join(", ", outcomeCounts.Select(kv => $"{kv.Key}={kv.Value}")));
        }
    }
}
