using System;
using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static partial class Program
    {
        private static void AI_EvidenceGateRejectsBlindOpeningDoubt(bool search)
        {
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector);
            var agents = Enumerable.Range(0, GameState.PlayerCount)
                .Select(id => (IPlayerAgent)new MemoryAIPlayerAgent(id, profile, 19,
                    new MemoryAIStrategy(profile, 19, search))).ToArray();
            var engine = new GameRulesEngine();
            engine.StartNewMatch(agents, seed: 0, autoRunFirstTurn: false);
            int actor = engine.State.CurrentTurnPlayerId;
            TurnActionChoice choice = null;
            agents[actor].RequestTurnAction(engine.State, engine.Knowledge, result => choice = result);
            Assert.IsTrue(engine.ValidateTurnAction(actor, choice, out _));
            Assert.IsFalse(choice.ActionType == PlayActionType.Doubt, "开局无线索，不得主动怀疑");
        }

        private static void AI_OnlyTargetsFreshPrivateEvidence()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book },
                new[] { CardType.News, CardType.Monitor, CardType.HealthCare },
                new[] { CardType.Prisoner, CardType.Discipline },
                new[] { CardType.Alien, CardType.InfectedPerson, CardType.HomeGoer }
            }, startTurnPlayerId: 1, preservation: new[] { CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.Discipline },
                doubts: new[] { null, new[] { CardType.Accomplice, CardType.News }, null, null });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            engine.Knowledge.RecordTopStudentCheck(0, 0, 0, new[] { 2 });
            var before = EvidenceFallbackTurn(engine, 0);
            Assert.AreEqual(PlayActionType.Doubt, before.ActionType, "调和已达标时应压住有证据的嫌疑人");
            Assert.AreEqual(2, before.TargetPlayerId, "已有怀疑牌并不是持犯人的证据");
            Assert.IsFalse(EvidenceFallbackTurn(engine, 3).ActionType == PlayActionType.Doubt, "其他座位不能读取这次查验");
            var restored = new PlayerKnowledgeTracker();
            var saved = engine.Knowledge.ExportDto();
            restored.ImportDto(saved);
            Assert.AreEqual(2, EvidenceFallbackTurn(engine, 0, restored).TargetPlayerId, "存档应保留有效的私密回应");
            saved.ActiveTopStudentResponders = null; // 旧版存档不会写入时效字段。
            restored.ImportDto(saved);
            Assert.IsFalse(EvidenceFallbackTurn(engine, 0, restored).ActionType == PlayActionType.Doubt,
                "旧存档中缺少时效的回应不能直接当成当前犯人线索");

            var news = engine.State.Players[1].Hand.Single(card => card.Type == CardType.News);
            agents[1].OnTurnAction = (_, _) => new TurnActionChoice { CardInstanceId = news.InstanceId, ActionType = PlayActionType.FaceUpSkill };
            engine.StepSingleTurn();
            Assert.IsFalse(EvidenceFallbackTurn(engine, 0).ActionType == PlayActionType.Doubt,
                "未知传牌后不能继续按过期的优等生回应打怀疑");
            restored.ImportDto(engine.Knowledge.ExportDto());
            Assert.IsFalse(EvidenceFallbackTurn(engine, 0, restored).ActionType == PlayActionType.Doubt,
                "存档还原不应恢复已过期的嫌疑");
        }

        private static void AI_PassedPrisonerRemainsKnownUntilOpaqueTransfer()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.News, CardType.Prisoner, CardType.President, CardType.Book },
                new[] { CardType.Discipline, CardType.HealthCare, CardType.Monitor },
                new[] { CardType.News, CardType.InfectedPerson },
                new[] { CardType.Alien, CardType.HomeGoer }
            }, preservation: new[] { CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.Discipline });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                ActionType = PlayActionType.FaceUpSkill,
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.News).InstanceId
            };
            agents[2].OnSelectHandCard = (state, candidates, _) => state.Players[2].Hand
                .Where(card => candidates.Contains(card.InstanceId) && card.Type != CardType.News)
                .Select(card => card.InstanceId).First();
            engine.StepSingleTurn();
            Assert.AreEqual(1, EvidenceFallbackTurn(engine, 0).TargetPlayerId, "传牌人知道犯人刚到哪一座");
            Assert.IsFalse(EvidenceFallbackTurn(engine, 3).ActionType == PlayActionType.Doubt, "旁观者不知道传了什么牌");

            engine.StepSingleTurn(); // 接收者普通扣牌，犯人不可能因此移动。
            var memory = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            Assert.IsTrue(memory.Players[1].KnownCards.Any(card => card.Type == CardType.Prisoner && card.Zone == CardZone.Hand),
                "普通扣牌应保留接收者手中已定位的犯人牌");
            var next = EvidenceFallbackTurn(engine, 0);
            Assert.AreEqual(PlayActionType.Doubt, next.ActionType);
            Assert.AreEqual(1, next.TargetPlayerId, "普通扣牌不应抹掉仍在手中的犯人信息");

            agents[2].OnTurnAction = (state, _) => new TurnActionChoice
            {
                ActionType = PlayActionType.FaceUpSkill,
                CardInstanceId = state.Players[2].Hand.Single(card => card.Type == CardType.News).InstanceId
            };
            engine.StepSingleTurn(); // 旁观者看不见犯人有没有从第一号座位传走。
            Assert.IsFalse(EvidenceFallbackTurn(engine, 0).ActionType == PlayActionType.Doubt,
                "未知传牌不应保留或泄漏犯人的新位置");
        }

        private static ObservedTurnAction EvidenceFallbackTurn(GameRulesEngine engine, int actor, PlayerKnowledgeTracker memory = null)
        {
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector);
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, memory ?? engine.Knowledge, actor).Observation;
            ObservedTurnAction choice = null;
            new MemoryAIStrategy(profile, 19, false).RequestTurnAction(obs, selected => choice = selected);
            Assert.IsTrue(choice != null);
            return choice;
        }

        private static void AI_SearchOmitsEffectlessFaceUpCandidates()
        {
            var effectless = new[] { CardType.President, CardType.Alien, CardType.Monitor, CardType.YoungLady,
                CardType.News, CardType.Book, CardType.HomeGoer, CardType.HealthCare, CardType.Accomplice, CardType.InfectedPerson };
            foreach (var type in effectless)
            {
                var (engine, _) = CreateCustomEngine(new[]
                {
                    new[] { type, CardType.Prisoner }, new[] { CardType.Book },
                    new[] { CardType.Discipline }, new[] { CardType.News }
                });
                FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
                var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
                AIOutcomeSearch.ResetDiagnostics();
                var action = AIOutcomeSearch.ChooseTurnAction(obs, null, 19, sampleCount: 1);
                Assert.IsTrue(action != null, type.ToString());
                Assert.AreEqual(PlayActionType.Preservation, action.ActionType, type + "：仍可合法扣入调和");
                Assert.AreEqual(1, AIOutcomeSearch.GetDiagnostics().SimulatedMatchCount,
                    type + "：无效的正面行动不应进入推演");
            }
        }

        private static void AI_FallbackDoesNotRevealEffectlessAlien()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Alien, CardType.Book }, new[] { CardType.Prisoner },
                new[] { CardType.Discipline }, new[] { CardType.News }
            }, preservation: new[] { CardType.President, CardType.Monitor, CardType.TopStudent, CardType.YoungLady });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var action = EvidenceFallbackTurn(engine, 0);
            Assert.AreEqual(PlayActionType.Preservation, action.ActionType, "即使扣置会降调和，也不能正面打无效果的外星人");
        }

        private static void AI_SearchKeepsInfectionWhenEffectCanTrigger()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.InfectedPerson, CardType.President, CardType.Prisoner }, new[] { CardType.Book },
                new[] { CardType.Discipline }, new[] { CardType.News }
            }, preservation: new[] { CardType.Monitor });
            FillOfficialDeckWithPublicCards(engine.State, recipient: 3);
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            AIOutcomeSearch.ResetDiagnostics();
            var action = AIOutcomeSearch.ChooseTurnAction(obs, null, 19, sampleCount: 1);
            Assert.IsTrue(action != null);
            Assert.AreEqual(3, AIOutcomeSearch.GetDiagnostics().SimulatedMatchCount,
                "感染者有下一回合及可取的调和牌时，应保留其正面候选；学生会长只考虑扣置");
        }

        private static void AI_CanStillUsePresidentAsDoubt()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book }, new[] { CardType.Prisoner },
                new[] { CardType.Alien }, new[] { CardType.Discipline }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.TopStudent },
                doubts: new[] { null, null, new[] { CardType.YoungLady, CardType.News }, null });
            FillOfficialDeckWithPublicCards(engine.State);
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            foreach (var seat in engine.State.Players)
            {
                engine.Knowledge.ObserveAll(0, seat.Hand);
                engine.Knowledge.ObserveAll(0, seat.DoubtCards);
            }
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var action = AIOutcomeSearch.ChooseTurnAction(obs, null, 19);
            Assert.IsTrue(action != null);
            Assert.AreEqual(PlayActionType.Doubt, action.ActionType);
            Assert.AreEqual(1, action.TargetPlayerId);
            Assert.AreEqual<CardType?>(CardType.President, obs.OwnHand.Single(card => card.SelectionToken == action.CardToken).Type,
                "会长正面无技能，但反面三分仍能把犯人推过外星人");
        }

        private static void AI_SearchPrefersStudentWinOverAlienWin()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.Alien, CardType.President }, new[] { CardType.Book },
                new[] { CardType.News }, new[] { CardType.Discipline }
            }, preservation: new[] { CardType.Prisoner, CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.News, CardType.News },
                doubts: new[] { new[] { CardType.HealthCare }, null, null, null },
                faceUps: new[] { null, new[] { CardType.Book, CardType.Discipline, CardType.Accomplice, CardType.InfectedPerson, CardType.HomeGoer }, null, null });
            engine.State.MaxTurnLimit = 1;
            FillOfficialDeckWithPublicCards(engine.State);
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            foreach (var seat in engine.State.Players)
            {
                engine.Knowledge.ObserveAll(0, seat.Hand);
                engine.Knowledge.ObserveAll(0, seat.DoubtCards);
            }
            Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, engine.State.TotalCardCount());
            var observation = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var profile = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var noBonus = AIOutcomeSearch.ChooseTurnAction(observation, profile, 19);
            Assert.IsTrue(noBonus != null);
            Assert.AreEqual<CardType?>(CardType.President,
                observation.OwnHand.Single(card => card.SelectionToken == noBonus.CardToken).Type,
                "默认关闭学生加分：已能用外星人稳胜时，不必为学生胜放弃该底牌");
            var chosen = AIOutcomeSearch.ChooseTurnAction(observation, profile, 19, bonusStudentWins: true);
            Assert.IsTrue(chosen != null);
            var played = observation.OwnHand.Single(card => card.SelectionToken == chosen.CardToken);
            Assert.AreEqual(CardType.Alien, played.Type.Value, "学生胜和外星人胜都可达时，应优先保留学生牌");
            Assert.AreEqual(PlayActionType.Preservation, chosen.ActionType, "调和有余量，可扣掉外星人而不破坏达标");
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == played.Type).InstanceId,
                ActionType = chosen.ActionType,
                TargetPlayerId = chosen.TargetPlayerId
            };
            engine.StepSingleTurn();
            Assert.AreEqual(EndgameOutcomeType.StudentWin, engine.LastEndgameResult.Outcome);
            Assert.IsTrue(engine.LastEndgameResult.IsWinner(0));
        }

        private static void AI_StudentFallbackKeepsStudentAndCanPassPrisoner()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Prisoner }, new[] { CardType.Book },
                new[] { CardType.News }, new[] { CardType.Discipline }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.TopStudent });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var hand = engine.State.Players[0].Hand;
            var request = PlayerObservationFactory.CreateHandCard(engine.State, engine.Knowledge, 0,
                "【新闻部】请选择 1 张手牌传给下家", hand.Select(card => card.InstanceId).ToArray(), false);
            var strategy = new MemoryAIStrategy(null, 19, false);
            int token = -1;
            strategy.RequestSelectHandCard(request.Observation, request.HandRequest, choice => token = choice);
            Assert.AreEqual(CardType.Prisoner, request.Observation.OwnHand.Single(card => card.SelectionToken == token).Type.Value,
                "有合法传牌机会时，默认传走犯人并留学生底牌");
        }

        private static void AI_SearchDoubtsKnownPrisonerToSecureStudentWin()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.Discipline }, new[] { CardType.Prisoner },
                new[] { CardType.Discipline }, new[] { CardType.News }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.News },
                doubts: new[] { null, null, new[] { CardType.HealthCare }, null },
                faceUps: new[] { null, new[] { CardType.Book, CardType.Discipline, CardType.Accomplice, CardType.InfectedPerson, CardType.HomeGoer, CardType.Alien }, null, null });
            engine.State.MaxTurnLimit = 1;
            FillOfficialDeckWithPublicCards(engine.State);
            Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, engine.State.TotalCardCount());
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            foreach (var seat in engine.State.Players)
            {
                engine.Knowledge.ObserveAll(0, seat.Hand);
                engine.Knowledge.ObserveAll(0, seat.DoubtCards);
            }
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var choice = AIOutcomeSearch.ChooseTurnAction(obs, null, 19);
            Assert.IsTrue(choice != null);
            Assert.AreEqual(PlayActionType.Doubt, choice.ActionType);
            Assert.AreEqual(1, choice.TargetPlayerId, "局部并列最高同样能监禁已确认的犯人");
            Assert.AreEqual(1, obs.OwnHand.Single(card => card.SelectionToken == choice.CardToken).Value.Value);
        }

        private static void AI_ActionDoesNotDependOnCharacterProfile()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.TopStudent, CardType.Book }, new[] { CardType.Prisoner },
                new[] { CardType.News }, new[] { CardType.Discipline }
            });
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var a = AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var b = AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor);
            a.PreservationBias = 100;
            b.SkillBias = 100;
            ObservedTurnAction Pick(AIPersonalityProfile profile)
            {
                ObservedTurnAction result = null;
                new MemoryAIStrategy(profile, 19, false).RequestTurnAction(obs, action => result = action);
                return result;
            }
            var first = Pick(a);
            var second = Pick(b);
            Assert.AreEqual(first.ActionType, second.ActionType, "性格不影响出牌方式");
            Assert.AreEqual(first.CardToken, second.CardToken, "性格不影响出哪张牌");
            Assert.AreEqual(first.TargetPlayerId, second.TargetPlayerId, "性格不影响选择谁");
        }

        private static void AI_CustomDeckAndSeatListDegradeToLegalPolicy()
        {
            var deck = new[] { CardType.Book, CardType.Book, CardType.Book, CardType.Book, CardType.Book, CardType.News };
            var observed = CreateConfigObservation(deck,
                new[] { new ObservedCard(0, CardType.Book, 0, 0, CardZone.Hand), new ObservedCard(1, CardType.News, 0, 1, CardZone.Hand) },
                new[] { 0, 2, 5, 7, 9 }.Select(id => new ObservedPlayer(id, id == 0 ? 2 : 1, 0, null, null)).ToArray(),
                threshold: 4, responders: new[] { 5 });
            deck[2] = CardType.Prisoner; // 修改调用者数组不得改变公开配置。
            var sampling = HiddenInformationSampler.Sample(observed, new Random(19), 3);
            Assert.IsTrue(sampling.Succeeded, sampling.Failure?.Reason);
            Assert.AreEqual(5, sampling.Worlds[0].Players.Count);
            Assert.AreEqual(5, sampling.Worlds[0].Players.SelectMany(player => player.Hand).Count(card => card == CardType.Book));
            Assert.IsTrue(AIOutcomeSearch.ChooseTurnAction(observed, null, 19) == null,
                "现有规则模拟器不应强行拿标准四座规则跑自定义牌局");
            ObservedTurnAction choice = null;
            new MemoryAIStrategy(null, 19).RequestTurnAction(observed, result => choice = result);
            Assert.IsTrue(choice != null && observed.OwnHand.Any(card => card.SelectionToken == choice.CardToken));
            Assert.IsFalse(choice.ActionType == PlayActionType.Doubt, "牌组不存在犯人时不应凭空指认");
        }

        private static void AI_CanPursueAnotherFactionWhenStudentWinIsImpossible()
        {
            var observed = CreateConfigObservation(new[] { CardType.President, CardType.InfectedPerson, CardType.Book },
                new[] { new ObservedCard(0, CardType.President, 0, 0, CardZone.Hand), new ObservedCard(1, CardType.InfectedPerson, 0, 1, CardZone.Hand) },
                new[] { new ObservedPlayer(0, 2, 0, null, null), new ObservedPlayer(1, 1, 0, null, null) }, threshold: 6);
            ObservedTurnAction choice = null;
            new MemoryAIStrategy(null, 19, false).RequestTurnAction(observed, result => choice = result);
            Assert.AreEqual(0, choice.CardToken, "即便所有正分牌都调和也无法达标时，应该保留感染者胜路");
        }

        private static void Sampler_UsesFreshPrivateResponsesWithoutIdentifyingPrisoner()
        {
            var observed = CreateConfigObservation(new[] { CardType.News, CardType.Book, CardType.Prisoner, CardType.Alien, CardType.Discipline, CardType.TopStudent },
                new[] { new ObservedCard(0, CardType.News, 0, 0, CardZone.Hand), new ObservedCard(1, CardType.Book, 0, 1, CardZone.Hand) },
                new[] { new ObservedPlayer(0, 2, 0, new[] { new ObservedCard(-1, CardType.TopStudent, 0, 0, CardZone.FaceUp) }, null),
                    new ObservedPlayer(1, 1, 0, null, null),
                    new ObservedPlayer(2, 1, 0, null, null), new ObservedPlayer(3, 1, 0, null, null) }, threshold: 6,
                responders: new[] { 1 });
            var result = HiddenInformationSampler.Sample(observed, new Random(19), 12);
            Assert.IsTrue(result.Succeeded, result.Failure?.Reason);
            var responses = result.Worlds.Select(world => world.Players.Single(player => player.PlayerId == 1).Hand[0]).ToList();
            Assert.IsTrue(responses.All(type => type == CardType.Prisoner || type == CardType.Alien));
            Assert.IsTrue(responses.Contains(CardType.Prisoner) && responses.Contains(CardType.Alien), "回应并不是犯人的确定身份");
        }

        private static PlayerObservation CreateConfigObservation(CardType[] deck, ObservedCard[] hand,
            ObservedPlayer[] players, int threshold, int[] responders = null)
        {
            return new PlayerObservation(0, 0, 0, threshold, AIDecisionStage.TurnAction, hand, players,
                null, null, null, null, false, activeTopStudentResponders: responders, deckTypes: deck);
        }

        private static void AI_ResponseAfterAlienPlay(PlayActionType mode)
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book }, new[] { CardType.Alien, CardType.Monitor },
                new[] { CardType.Prisoner, CardType.Discipline }, new[] { CardType.News, CardType.HomeGoer }
            }, startTurnPlayerId: 1, preservation: new[] { CardType.TopStudent, CardType.YoungLady, CardType.News },
                faceUps: new[] { new[] { CardType.Book, CardType.Discipline, CardType.HealthCare, CardType.Accomplice, CardType.InfectedPerson }, null, null, null });
            FillOfficialDeckWithPublicCards(engine.State);
            engine.State.TurnCount = 1;
            engine.Knowledge.RecordTopStudentCheck(0, 0, 0, new[] { 1, 2 });
            agents[1].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[1].Hand.Single(card => card.Type == CardType.Alien).InstanceId,
                ActionType = mode
            };
            engine.StepSingleTurn();
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            if (mode == PlayActionType.FaceUpSkill)
                Assert.AreEqual(0, AIStrategyRules.DoubtEvidence(obs, obs.Players[1]), "看见外星人公开离手后，不用旧回应给该座位加压");
            var sampled = HiddenInformationSampler.Sample(obs, new Random(19), 6);
            Assert.IsTrue(sampled.Succeeded, sampled.Failure?.Reason);
        }

        private static void AI_TwoRespondersDisambiguateLocatedAlien()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book }, new[] { CardType.Alien, CardType.Monitor },
                new[] { CardType.Prisoner, CardType.Discipline }, new[] { CardType.News, CardType.HomeGoer }
            });
            engine.Knowledge.RecordTopStudentCheck(0, 0, 0, new[] { 1, 2 });
            engine.Knowledge.ObserveCard(0, engine.State.Players[1].Hand.Single(card => card.Type == CardType.Alien));
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            Assert.AreEqual(0, AIStrategyRules.DoubtEvidence(obs, obs.Players[1]), "两个有效回应且已定位唯一外星人时，不能再怀疑该外星人座位");
            Assert.IsTrue(AIStrategyRules.DoubtEvidence(obs, obs.Players[2]) > 0);
        }

        private static void Knowledge_NewsReceiverKeepsKnownPrisonerWhenOtherCardPassed()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.News, CardType.President }, new[] { CardType.Monitor, CardType.Book },
                new[] { CardType.Discipline, CardType.HealthCare }, new[] { CardType.Book, CardType.Prisoner }
            });
            engine.Knowledge.ObserveAll(0, engine.State.Players[3].Hand);
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.News).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            engine.StepSingleTurn();
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            Assert.AreEqual(2, AIStrategyRules.DoubtEvidence(obs, obs.Players[3]), "接收者亲眼收到别的牌，仍可确认犯人没移走");
        }

        private static void Knowledge_PreservationPickHidesUnlocatedPrisoner()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book }, new[] { CardType.HomeGoer, CardType.Prisoner, CardType.Monitor },
                new[] { CardType.News, CardType.Discipline }, new[] { CardType.Alien, CardType.HealthCare }
            }, startTurnPlayerId: 1, preservation: new[] { CardType.YoungLady },
                faceUps: new[] { new[] { CardType.InfectedPerson }, null, null, null });
            var prisoner = engine.State.Players[1].Hand.Single(card => card.Type == CardType.Prisoner);
            engine.Knowledge.ObserveCard(0, prisoner);
            agents[1].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[1].Hand.Single(card => card.Type == CardType.HomeGoer).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            agents[1].OnSelectHandCard = (_, _, _) => prisoner.InstanceId;
            engine.StepSingleTurn();
            engine.State.CurrentTurnPlayerId = 0;
            int requests = 0;
            agents[0].OnSelectZoneCard = (state, context, _) =>
            {
                requests++;
                Assert.IsTrue(state.PreservationZone.Single().Type == CardType.Prisoner);
                Assert.IsFalse(context.Options.Single().KnownTypeForViewer.HasValue, "技能选项不能用真实实例编号找回暗牌位置");
                return -1;
            };
            engine.StepSingleTurn();
            Assert.AreEqual(1, requests);
        }

        private static void FillOfficialDeckWithPublicCards(GameState state, int recipient = 3)
        {
            var present = state.Players.SelectMany(seat => seat.Hand.Concat(seat.FaceUpCards).Concat(seat.DoubtCards))
                .Concat(state.PreservationZone).ToList();
            var remaining = CardSpec.StandardDeckTypes.ToList();
            foreach (var card in present)
                Assert.IsTrue(remaining.Remove(card.Type), "测试局面中的重复牌必须符合官方牌组");
            int nextId = present.Count == 0 ? 1 : present.Max(card => card.InstanceId) + 1;
            foreach (var type in remaining)
            {
                var card = CardInstance.Create(nextId++, type);
                card.OwnerPlayerId = recipient;
                card.Zone = CardZone.FaceUp;
                card.IsFaceUp = true;
                state.Players[recipient].FaceUpCards.Add(card);
            }
        }

        private static void AI_ProactivelyInvestigates(CardType investigator, bool search)
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, investigator, CardType.Book, CardType.Discipline },
                new[] { CardType.Prisoner }, new[] { CardType.Alien }, new[] { CardType.News }
            }, preservation: search
                ? new[] { CardType.Monitor, CardType.Monitor, CardType.YoungLady, CardType.News, CardType.HealthCare }
                : new[] { CardType.Monitor, CardType.Monitor, CardType.YoungLady });
            FillOfficialDeckWithPublicCards(engine.State);
            // 不看终局底牌。先调查后还有回合加压，并可用会长补足 8 点。
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            if (search)
            {
                // 先前已查清两个旁人，但还未看到最后一座的底牌。
                engine.Knowledge.ObserveAll(0, engine.State.Players[2].Hand);
                engine.Knowledge.ObserveAll(0, engine.State.Players[3].Hand);
            }
            var obs = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            ObservedTurnAction action = search ? AIOutcomeSearch.ChooseTurnAction(obs, null, 19) : EvidenceFallbackTurn(engine, 0);
            Assert.IsTrue(action != null, "搜索应直接返回候选，不能靠基础策略让用例通过");
            Assert.AreEqual(PlayActionType.FaceUpSkill, action.ActionType, "无线索且还有回合跟进，应该优先查案");
            var selected = obs.OwnHand.Single(card => card.SelectionToken == action.CardToken).Type;
            Assert.AreEqual<CardType?>(investigator, selected, "应使用有实际作用的调查牌而不是消耗高点数牌");
        }

        private static void AI_DisciplineTargetsUnknownLockedIdentity()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Book, CardType.News },
                new[] { CardType.Book }, new[] { CardType.Monitor, CardType.YoungLady }, new[] { CardType.Prisoner }
            }, doubts: new[] { null, new[] { CardType.Discipline, CardType.HealthCare }, null, null });
            engine.Knowledge.ObserveAll(0, engine.State.Players[1].Hand);
            var req = PlayerObservationFactory.CreateTargetPlayer(engine.State, engine.Knowledge, 0,
                "【风纪委员】请选择要查看手牌的玩家：", new[] { 1, 2, 3 });
            int chosen = -1;
            new MemoryAIStrategy(null, 19, false).RequestSelectTargetPlayer(req.Observation, req.TargetRequest, value => chosen = value);
            Assert.AreEqual(3, chosen, "不重复查已看清的人；锁定底牌查完就能确认最终身份");

            engine.Knowledge.RecordTopStudentCheck(0, 0, 0, new[] { 2 });
            req = PlayerObservationFactory.CreateTargetPlayer(engine.State, engine.Knowledge, 0, req.TargetRequest.Prompt, new[] { 1, 2, 3 });
            new MemoryAIStrategy(null, 19, false).RequestSelectTargetPlayer(req.Observation, req.TargetRequest, value => chosen = value);
            Assert.AreEqual(2, chosen, "没确认的优等生回应者应优先复核");
        }

        private static void AI_SearchDoesNotTradeAllWinningSamplesForInvestigation()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.TopStudent, CardType.President, CardType.Book },
                new[] { CardType.Book }, new[] { CardType.Discipline }, new[] { CardType.HealthCare }
            }, preservation: new[] { CardType.Monitor, CardType.News, CardType.Prisoner });
            FillOfficialDeckWithPublicCards(engine.State);
            engine.Knowledge.ObserveCard(0, engine.State.PreservationZone[0]);
            engine.Knowledge.ObserveCard(0, engine.State.PreservationZone[1]);
            var observation = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var action = AIOutcomeSearch.ChooseTurnAction(observation, null, seed: 6, sampleCount: 6);
            Assert.IsTrue(action != null);
            Assert.AreEqual(PlayActionType.Preservation, action.ActionType,
                "调查在全部样本中都不赢时，不能盖过仍有获胜样本的调和");
        }

        private static void AI_DoesNotSpendLastActionOnUselessInvestigation()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.TopStudent, CardType.Book }, new[] { CardType.Prisoner },
                new[] { CardType.Discipline }, new[] { CardType.News }
            }, preservation: new[] { CardType.President, CardType.Monitor, CardType.YoungLady });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var action = EvidenceFallbackTurn(engine, 0);
            Assert.AreEqual(PlayActionType.Preservation, action.ActionType, "只剩最后一次行动时先做有效调和");
        }

        private static void AI_NeedsPositiveFollowUpToPrioritizeInvestigation()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.Discipline, CardType.HomeGoer },
                new[] { CardType.Prisoner }, new[] { CardType.Book }, new[] { CardType.News }
            });
            var action = EvidenceFallbackTurn(engine, 0);
            Assert.AreEqual(PlayActionType.Preservation, action.ActionType,
                "查完若只剩零分牌和唯一学生底牌，不能把调查优先于有效行动");
        }

        private static void AI_DoesNotReinvestigateLocatedPrisoner()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.TopStudent, CardType.Book },
                new[] { CardType.Prisoner }, new[] { CardType.Discipline }, new[] { CardType.News }
            });
            engine.Knowledge.ObserveAll(0, engine.State.Players[1].Hand);
            var action = EvidenceFallbackTurn(engine, 0);
            Assert.AreEqual(PlayActionType.Doubt, action.ActionType, "犯人已定位时就使用证据，不再浪费回合复查");
            Assert.AreEqual(1, action.TargetPlayerId);
        }

        private static void AI_BreaksPrisonerAlienJailTie()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.Discipline }, new[] { CardType.Prisoner },
                new[] { CardType.Alien }, new[] { CardType.News }
            }, preservation: new[] { CardType.President, CardType.Monitor, CardType.TopStudent, CardType.News },
                doubts: new[] { null, new[] { CardType.YoungLady }, new[] { CardType.HealthCare }, null });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            foreach (var seat in engine.State.Players)
            {
                engine.Knowledge.ObserveAll(0, seat.Hand);
                engine.Knowledge.ObserveAll(0, seat.DoubtCards);
            }
            var action = EvidenceFallbackTurn(engine, 0);
            Assert.AreEqual(PlayActionType.Doubt, action.ActionType, "要把并列最高的外星人移出监禁名单");
            Assert.AreEqual(1, action.TargetPlayerId);
        }

        private static void AI_NoRecheckOfLockedNonresponders()
        {
            var (engine, agents) = CreateCustomEngine(new[]
            {
                new[] { CardType.TopStudent, CardType.Discipline, CardType.President, CardType.Monitor },
                new[] { CardType.News }, new[] { CardType.Book }, new[] { CardType.Discipline }
            }, preservation: new[] { CardType.Monitor, CardType.YoungLady, CardType.Prisoner });
            FillOfficialDeckWithPublicCards(engine.State);
            foreach (var card in engine.State.PreservationZone.Where(card => card.Type != CardType.Prisoner))
                engine.Knowledge.ObserveCard(0, card);
            agents[0].OnTurnAction = (state, _) => new TurnActionChoice
            {
                CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.TopStudent).InstanceId,
                ActionType = PlayActionType.FaceUpSkill
            };
            engine.StepSingleTurn();
            engine.State.CurrentTurnPlayerId = 0;
            var restored = new PlayerKnowledgeTracker();
            restored.ImportDto(engine.Knowledge.ExportDto());
            var action = EvidenceFallbackTurn(engine, 0, restored);
            Assert.AreEqual(PlayActionType.Preservation, action.ActionType, "已锁定且不回应的座位不可能后来持有犯人");
            var observation = PlayerObservationFactory.CreateTurnAction(engine.State, restored, 0).Observation;
            var sampled = HiddenInformationSampler.Sample(observation, new Random(12), 15);
            Assert.IsTrue(sampled.Succeeded, sampled.Failure?.Reason);
            Assert.IsTrue(sampled.Worlds.All(world => world.Preservation.Contains(CardType.Prisoner)),
                "锁定座位没有回应，推演不能再把犯人分配给他们");
        }

        private static void Knowledge_OpaquePartialNewsKeepsIdenticalSpectatorObservation()
        {
            CardType[] ObserveAfterPassing(CardType passed)
            {
                var (engine, agents) = CreateCustomEngine(new[]
                {
                    new[] { CardType.News, CardType.Book, CardType.Monitor }, new[] { CardType.President, CardType.Discipline },
                    new[] { CardType.YoungLady, CardType.HealthCare }, new[] { CardType.HomeGoer }
                });
                engine.Knowledge.ObserveAll(2, engine.State.Players[0].Hand);
                agents[0].OnTurnAction = (state, _) => new TurnActionChoice
                {
                    CardInstanceId = state.Players[0].Hand.Single(card => card.Type == CardType.News).InstanceId,
                    ActionType = PlayActionType.FaceUpSkill
                };
                agents[0].OnSelectHandCard = (state, _, _) => state.Players[0].Hand.Single(card => card.Type == passed).InstanceId;
                engine.StepSingleTurn();
                Assert.AreEqual(CardType.HomeGoer, engine.State.Players[3].Hand.Single().Type, "新闻部跳过锁定座位");
                return engine.Knowledge.GetUnlocatedKnownCardTypes(2).OrderBy(type => type).ToArray();
            }

            Assert.CollectionEquals(ObserveAfterPassing(CardType.Book), ObserveAfterPassing(CardType.Monitor),
                "未参与这次传递的旁观者不能通过哪条记忆被抹掉来识别传牌");
        }
    }
}
