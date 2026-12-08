using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static partial class Program
    {
        private static (GameState State, PlayerKnowledgeTracker Knowledge) BuildAi356Fixture(
            int seats, CardType[][] hands, CardType[] central = null)
        {
            var preset = MatchRulePreset.ForPlayerCount(seats);
            var state = GameState.CreateEmpty(preset.DefaultPreservationThreshold, preset.MaxTurnLimit, seats);
            state.ConfiguredDeckTypes = preset.CopyDeckTypes();
            state.Phase = GamePhase.InProgress;
            var deck = preset.CreateDeck();
            var knowledge = new PlayerKnowledgeTracker(seats);
            CardInstance Take(CardType type, int owner, CardZone zone)
            {
                var card = deck.First(c => c.Type == type);
                deck.Remove(card);
                card.OwnerPlayerId = owner;
                card.Zone = zone;
                return card;
            }
            for (int seat = 0; seat < seats; seat++)
            {
                var requested = seat < hands.Length ? hands[seat] : new[] { deck[0].Type };
                foreach (var card in requested) state.Players[seat].Hand.Add(Take(card, seat, CardZone.Hand));
                knowledge.ObserveAll(seat, state.Players[seat].Hand);
            }
            foreach (var card in central ?? System.Array.Empty<CardType>())
                state.PreservationZone.Add(Take(card, -1, CardZone.Preservation));
            foreach (var card in deck)
            {
                card.OwnerPlayerId = 0;
                card.Zone = CardZone.FaceUp;
                card.IsFaceUp = true;
                card.HasTriggeredInfection = card.Type == CardType.InfectedPerson;
                state.Players[0].FaceUpCards.Add(card);
                knowledge.ObserveByAll(card);
            }
            return (state, knowledge);
        }

        private static void AI356_ExposedPrisonerIsTransferred()
        {
            var cases = new[]
            {
                (3, CardType.TopStudent, CardType.Monitor),
                (5, CardType.Discipline, CardType.YoungLady),
                (6, CardType.TopStudent, CardType.News)
            };
            foreach (var (count, examiner, escape) in cases)
            {
                var (state, knowledge) = BuildAi356Fixture(count, new[]
                {
                    new[] { examiner, CardType.President },
                    new[] { CardType.Prisoner, CardType.Book, escape },
                    new[] { CardType.Alien, CardType.Discipline }
                });
                var agents = Enumerable.Range(0, count).Select(s => (IPlayerAgent)new ScriptedAgent(s)).ToArray();
                var checker = (ScriptedAgent)agents[0];
                checker.OnTurnAction = (s, _) => new TurnActionChoice
                    { CardInstanceId = s.Players[0].Hand.First(c => c.Type == examiner).InstanceId, ActionType = PlayActionType.FaceUpSkill };
                checker.OnSelectTarget = (_, _) => 1;
                ((ScriptedAgent)agents[2]).OnAlienBluff = (_, _) => true;
                agents[1] = new MemoryAIPlayerAgent(1, null, 19, new MemoryAIStrategy(null, 19, enableOutcomeSearch: count != 5));
                var engine = new GameRulesEngine();
                engine.LoadCustomStateForTest(state, knowledge, agents, seed: 42);
                engine.StepSingleTurn();
                var own = PlayerObservationFactory.CreateTurnAction(state, knowledge, 1).Observation;
                Assert.IsTrue(own.OwnHand.Single(card => card.Type == CardType.Prisoner).IsExposedPrisoner,
                    $"{count} 人局：实际被验的持牌者才知道暴露");
                var bystander = PlayerObservationFactory.CreateTurnAction(state, knowledge, 2).Observation;
                Assert.IsFalse(bystander.OwnHand.Any(card => card.IsExposedPrisoner), "外星人冒充不等于犯人暴露");
                Assert.IsFalse(bystander.Players.SelectMany(seat => seat.KnownCards).Any(card => card.IsExposedPrisoner),
                    "暴露标记不得随其他席的已知牌传播");

                var snapshot = engine.CreateSnapshot();
                engine.RestoreFromSnapshot(snapshot, agents, autoRun: false);
                engine.StepSingleTurn();
                Assert.IsFalse(engine.State.Players[1].HasHandCardType(CardType.Prisoner),
                    $"{count} 人局：既要发动 {escape}，也必须真正转出犯人牌");
                Assert.IsTrue(engine.State.Players[2].HasHandCardType(CardType.Prisoner));
                var recipient = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 2).Observation;
                Assert.IsFalse(recipient.OwnHand.Single(card => card.Type == CardType.Prisoner).IsExposedPrisoner,
                    "新接牌人不继承前一持牌人的查验标记");
            }
        }

        private static void AI356_ThreeSeatsDeducesOnlyPossiblePrisoner()
        {
            var (state, knowledge) = BuildAi356Fixture(3, new[]
            {
                new[] { CardType.Book, CardType.President },
                new[] { CardType.Prisoner }, new[] { CardType.News }
            });
            var before = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            Assert.AreEqual(0, AIStrategyRules.DoubtEvidence(before, before.Players[1]), "有两个可能席时不能盲猜");
            knowledge.ObserveAll(0, state.Players[2].Hand);
            var after = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            Assert.AreEqual(2, AIStrategyRules.DoubtEvidence(after, after.Players[1]),
                "牌库余量和全部其他合法去向都被排除，才可确定犯人");
        }

        private static void AI356_LastPlayDoesNotWasteInvestigation()
        {
            foreach (int seats in new[] { 3, 5, 6 })
            {
                var (state, knowledge) = BuildAi356Fixture(seats, new[]
                {
                    new[] { CardType.TopStudent, CardType.Prisoner }, new[] { CardType.Alien },
                    new[] { CardType.News }
                });
                state.MaxTurnLimit = 1;
                var view = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
                foreach (bool search in new[] { false, true })
                {
                    var action = PriorityTurn(view, search);
                    Assert.AreEqual(PlayActionType.Preservation, action.ActionType,
                        $"{seats} 人局：最后一手不发动只给新线索、却已不能跟进的查验");
                }
            }
        }

        private static void AI356_ExposureDoesNotInventATransfer()
        {
            var (state, knowledge) = BuildAi356Fixture(3, new[]
            {
                new[] { CardType.Prisoner, CardType.Monitor }, new[] { CardType.News }, new[] { CardType.Book }
            });
            knowledge.MarkPrisonerExposed(0, state.Players[0].Hand.Single(card => card.Type == CardType.Prisoner));
            var view = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            foreach (bool search in new[] { false, true })
                Assert.AreEqual(PlayActionType.Preservation, PriorityTurn(view, search).ActionType,
                    "其他人全部锁牌时，不能假装班长仍能把犯人转走");
        }

        private static void AI356_TransferClearsExposureEvenIfCardReturns()
        {
            var knowledge = new PlayerKnowledgeTracker(5);
            var prisoner = CardInstance.Create(31, CardType.Prisoner);
            prisoner.Zone = CardZone.Hand;
            prisoner.OwnerPlayerId = 1;
            knowledge.MarkPrisonerExposed(1, prisoner);
            Assert.IsTrue(knowledge.IsOwnPrisonerExposed(1, prisoner));
            prisoner.OwnerPlayerId = 2;
            knowledge.ObserveCard(2, prisoner);
            prisoner.OwnerPlayerId = 1;
            knowledge.ObserveCard(1, prisoner);
            Assert.IsFalse(knowledge.IsOwnPrisonerExposed(1, prisoner), "新一轮持有不能继承上一次的查验");
        }

        private static void AI356_UsesEnoughPointsToImprisonButNotMore()
        {
            foreach (int count in new[] { 5, 6 })
            {
                var (state, knowledge) = BuildAi356Fixture(count, new[]
                {
                    new[] { CardType.President, CardType.Book, CardType.News }, new[] { CardType.Prisoner },
                    new[] { CardType.YoungLady }, new[] { CardType.Discipline },
                    new[] { CardType.HomeGoer }, new[] { CardType.Alien }
                }, central: new[] { CardType.Monitor, CardType.TopStudent, CardType.News,
                    CardType.HealthCare, CardType.Book, CardType.YoungLady });
                var doubt = state.Players[0].FaceUpCards.Single(card => card.Type == CardType.Monitor);
                state.Players[0].FaceUpCards.Remove(doubt);
                doubt.OwnerPlayerId = 2;
                doubt.Zone = CardZone.Doubt;
                doubt.IsFaceUp = false;
                state.Players[2].DoubtCards.Add(doubt);
                knowledge.ObserveAll(0, state.PreservationZone);
                knowledge.ObserveAll(0, state.Players[1].Hand);
                var view = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
                var plan = AIBottomCardPlan.Create(view, false);
                Assert.IsTrue(plan.HarmonyReady);
                double one = AIMultiSeatTactics.DoubtBonus(view, view.Players[1], 1, plan, 0);
                double two = AIMultiSeatTactics.DoubtBonus(view, view.Players[1], 2, plan, 0);
                double three = AIMultiSeatTactics.DoubtBonus(view, view.Players[1], 3, plan, 0);
                Assert.IsTrue(two > one && two > three,
                    $"{count} 人局：2 分足以构成局部并列监禁时，应强于无效的 1 分和多花的 3 分");
            }
        }

        private static void AI356_SixSeatsDoesNotTreatFutureInvestmentAsSecured()
        {
            var (state, knowledge) = BuildAi356Fixture(6, new[]
            {
                new[] { CardType.President, CardType.Book }, new[] { CardType.Prisoner },
                new[] { CardType.YoungLady }, new[] { CardType.Discipline },
                new[] { CardType.HomeGoer }, new[] { CardType.Alien }
            });
            var view = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            Assert.IsTrue(AIMultiSeatTactics.AdjustProjectedHarmony(view, 5, 8) < view.PreservationThreshold,
                "六人局不能把预测还有的 3 分几乎全部视为已入账");
            Assert.AreEqual(7d, AIMultiSeatTactics.AdjustProjectedHarmony(view, 7, 7),
                "已经到手的调和点不该被打折");
        }

        private static void AI356_SixSeatsUsesEarlyTopStudentWindow()
        {
            var own = new[] { CardType.News, CardType.TopStudent, CardType.News, CardType.HealthCare }
                .Select((type, index) => new ObservedCard(index + 1, type, 0, index, CardZone.Hand)).ToArray();
            var players = Enumerable.Range(0, 6)
                .Select(seat => new ObservedPlayer(seat, seat < 4 ? 4 : 3, 0, null, null)).ToArray();
            var center = Enumerable.Range(0, 2)
                .Select(index => new ObservedCard(-1, null, -1, index, CardZone.Preservation));
            var history = new[]
            {
                new ObservedPublicAction(0, 4, -1, null, PlayActionType.Preservation),
                new ObservedPublicAction(1, 5, -1, null, PlayActionType.Preservation)
            };
            var view = new PlayerObservation(0, 0, 2, 7, AIDecisionStage.TurnAction,
                own, players, center, history, null, null, false, MatchRulePreset.SixPlayer.MaxTurnLimit);
            var plan = AIBottomCardPlan.Create(view, false);
            Assert.IsFalse(plan.HarmonyReady, "复盘中的 AI 当时还看不到调和的实际点数");
            Assert.IsTrue(AIStrategyRules.InvestigationPriority(view, own[1]) > 0, "查完后仍有行动和可用点数");

            var searched = AIOutcomeSearch.ChooseTurnAction(view, null, 5);
            Assert.IsTrue(searched != null);
            Assert.AreEqual(PlayActionType.FaceUpSkill, searched.ActionType, "六人局应抓住首轮的有效查验窗口");
            Assert.AreEqual(own[1].SelectionToken, searched.CardToken);
            var fallback = PriorityTurn(view, false);
            Assert.AreEqual(PlayActionType.FaceUpSkill, fallback.ActionType);
            Assert.AreEqual(own[1].SelectionToken, fallback.CardToken);
        }

        private static void AI356_SixSeatsFollowsPrivateLeadAfterHarmony()
        {
            var own = new[] { CardType.News, CardType.Discipline }
                .Select((type, index) => new ObservedCard(index + 1, type, 0, index, CardZone.Hand)).ToArray();
            var players = Enumerable.Range(0, 6)
                .Select(seat => new ObservedPlayer(seat, seat == 0 ? 2 : 1, 0, null, null)).ToArray();
            var center = new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.Book }
                .Select((type, index) => new ObservedCard(-1, type, -1, index, CardZone.Preservation));
            var check = new ObservedTopStudentCheck(2, 0, new[] { 1 }, new[] { 2, 3, 4, 5 });
            var view = new PlayerObservation(0, 0, 14, 7, AIDecisionStage.TurnAction,
                own, players, center, null, new[] { check }, null, false, MatchRulePreset.SixPlayer.MaxTurnLimit,
                activeTopStudentResponders: new[] { 1 });
            var plan = AIBottomCardPlan.Create(view, false);
            Assert.IsTrue(plan.HarmonyReady);
            Assert.AreEqual(1, AIStrategyRules.DoubtEvidence(view, players[1]), "私密回应仍可能是外星人伪装");
            Assert.IsTrue(AIMultiSeatTactics.DoubtBonus(view, players[1], 1, plan, 0) > 0,
                "调和达标后，有实际私密线索的怀疑应获得加权");
            Assert.AreEqual(0d, AIMultiSeatTactics.DoubtBonus(view, players[2], 1, plan, 0),
                "不因调和达标而加权无证据的怀疑");
        }

        private static void AI356_ThreeSeatsUsesLockedNegativeEvidence()
        {
            var (state, knowledge) = BuildAi356Fixture(3, new[]
            {
                new[] { CardType.Book, CardType.President }, new[] { CardType.Prisoner }, new[] { CardType.News }
            });
            // 之前查验时，尚在调和区的犯人无人回应；第三席当时已锁牌。
            knowledge.RecordTopStudentCheck(0, 0, 0, new int[0], new[] { 2 });
            state.TurnCount = 4;
            var view = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            Assert.AreEqual(2, AIStrategyRules.DoubtEvidence(view, view.Players[1]), "第三席的未回应锁定底牌足以排除");
            Assert.AreEqual(0, AIStrategyRules.DoubtEvidence(view, view.Players[2]), "未回应的锁定席本身不能被列入");
        }

        private static void AI356_PickupDoesNotAssumeAnAboutToLockRecipient()
        {
            var (state, knowledge) = BuildAi356Fixture(5, new[]
            {
                new[] { CardType.Prisoner, CardType.Discipline }, new[] { CardType.President, CardType.Book },
                new[] { CardType.Book }, new[] { CardType.Discipline }, new[] { CardType.Alien }
            }, central: new[] { CardType.Monitor });
            knowledge.MarkPrisonerExposed(0, state.Players[0].Hand.First());
            knowledge.ObserveAll(0, state.Players[1].Hand);
            var view = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
            var plan = AIBottomCardPlan.Create(view, false);
            double news = AICardEvaluations.AcquiredCardValue(view, CardType.News, plan);
            double homeGoer = AICardEvaluations.AcquiredCardValue(view, CardType.HomeGoer, plan);
            Assert.IsTrue(news < homeGoer, "唯一接牌人下轮前就锁牌，不能按下轮可送犯人给新闻部加分");
        }

        private static void AI356_LastStudentAttackSpendsOnlyRequiredPoints()
        {
            foreach (int count in new[] { 5, 6 })
            {
                var (state, knowledge) = BuildAi356Fixture(count, new[]
                {
                    new[] { CardType.Monitor, CardType.President }, new[] { CardType.Prisoner },
                    new[] { CardType.Book }, new[] { CardType.Discipline }, new[] { CardType.HomeGoer }, new[] { CardType.Alien }
                }, central: new[] { CardType.TopStudent, CardType.Monitor, CardType.News,
                    CardType.HealthCare, CardType.Book, CardType.YoungLady });
                state.MaxTurnLimit = 1;
                var doubt = state.Players[0].FaceUpCards.Single(card => card.Type == CardType.TopStudent);
                state.Players[0].FaceUpCards.Remove(doubt);
                doubt.OwnerPlayerId = 2;
                doubt.Zone = CardZone.Doubt;
                doubt.IsFaceUp = false;
                state.Players[2].DoubtCards.Add(doubt);
                knowledge.ObserveAll(0, state.PreservationZone);
                foreach (var seat in state.Players) knowledge.ObserveAll(0, seat.Hand);
                var view = PlayerObservationFactory.CreateTurnAction(state, knowledge, 0).Observation;
                foreach (bool search in new[] { false, true })
                {
                    var action = PriorityTurn(view, search);
                    Assert.AreEqual(PlayActionType.Doubt, action.ActionType);
                    Assert.AreEqual(1, action.TargetPlayerId);
                    Assert.AreEqual(CardType.Monitor, view.OwnHand.Single(card => card.SelectionToken == action.CardToken).Type.Value,
                        "两张底牌同为学生时，最后一手不该为了保留指定的 2 分牌而多花 1 分");
                }
            }
        }
    }
}
