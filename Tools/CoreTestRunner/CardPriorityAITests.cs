using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static partial class Program
    {
        private static ObservedTurnAction PriorityTurn(PlayerObservation observation, bool search)
        {
            if (search)
            {
                var searched = AIOutcomeSearch.ChooseTurnAction(observation, null, 19, sampleCount: 4);
                Assert.IsTrue(searched != null, "标准牌组应通过搜索直接返回动作");
                return searched;
            }
            ObservedTurnAction action = null;
            new MemoryAIStrategy(null, 19, false).RequestTurnAction(observation, pick => action = pick);
            Assert.IsTrue(action != null, "回退策略必须给出动作");
            return action;
        }

        private static void AI_PrefersUsefulHealthCareSkill()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.HealthCare, CardType.President }, new[] { CardType.Book },
                new[] { CardType.News }, new[] { CardType.YoungLady }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.Prisoner },
                faceUps: new[] { null, new[] { CardType.TopStudent }, null, null });
            FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var observation = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            foreach (bool search in new[] { false, true })
            {
                var action = PriorityTurn(observation, search);
                Assert.AreEqual(PlayActionType.FaceUpSkill, action.ActionType, "可以拿技能牌且仍能凑够 8 分，应优先发动保健委员");
                Assert.AreEqual<CardType?>(CardType.HealthCare, observation.OwnHand.Single(card => card.SelectionToken == action.CardToken).Type);
            }
        }

        private static void AI_HealthCareTakesUsefulSkillOverBook()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.President, CardType.YoungLady }, new[] { CardType.News },
                new[] { CardType.YoungLady }, new[] { CardType.Monitor }
            }, preservation: new[] { CardType.Prisoner, CardType.Monitor, CardType.TopStudent, CardType.TopStudent, CardType.News, CardType.YoungLady },
                faceUps: new[] { new[] { CardType.HealthCare }, new[] { CardType.Book, CardType.Discipline }, null, null });
            FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
            engine.State.AddPublicAction(0, -1, PlayActionType.FaceUpSkill, CardType.HealthCare);
            // 其余调和牌已查明，图书委员无新信息；仍可查验其他人的未知底牌。
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var context = new ZonePickContext { Kind = ZonePickKind.OtherFaceUpNonHealthCare,
                Prompt = "【保健委员】请选择 1 张其他玩家正面已打出的非【保健委员】牌加入手牌：" };
            var faceUp = engine.State.Players[1].FaceUpCards;
            for (int i = 0; i < faceUp.Count; i++)
                context.Options.Add(new ZoneCardOption { CardInstanceId = faceUp[i].InstanceId, OwnerPlayerId = 1,
                    SlotIndex = i, IsFaceUp = true, KnownTypeForViewer = faceUp[i].Type });
            var view = PlayerObservationFactory.CreateZoneCard(engine.State, engine.Knowledge, 0, context, false);
            foreach (bool search in new[] { false, true })
            {
                int token = -1;
                if (search)
                {
                    var choice = AIOutcomeSearch.ChooseZoneCard(view.Observation, view.ZoneRequest, null, 19);
                    Assert.IsTrue(choice.HasValue, "应进入标准牌局的保健续选搜索");
                    token = choice.Value;
                }
                else new MemoryAIStrategy(null, 19, false).RequestSelectZoneCard(view.Observation, view.ZoneRequest, pick => token = pick);
                Assert.AreEqual<CardType?>(CardType.Discipline, view.ZoneRequest.Options.Single(option => option.Token == token).KnownType,
                    "同为 1 分，优先能查手牌的风纪委员");
            }
        }

        private static void AI_BookUsesPointsWhenReadingCannotHelp()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.Prisoner }, new[] { CardType.News },
                new[] { CardType.Discipline }, new[] { CardType.HealthCare }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.TopStudent, CardType.YoungLady });
            FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone.Take(4).ToList());
            var view = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            Assert.IsTrue(view.PreservationCards.Any(card => !card.Type.HasValue));
            foreach (bool search in new[] { false, true })
                Assert.AreEqual(PlayActionType.Preservation, PriorityTurn(view, search).ActionType,
                    "读到信息后已经没有行动机会时，图书委员应该用于点数");
        }

        private static void AI_NewsPassesLeastUsefulSpareCard()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.News, CardType.HealthCare, CardType.Book, CardType.President },
                new[] { CardType.Monitor, CardType.Book },
                new[] { CardType.Prisoner, CardType.Accomplice },
                new[] { CardType.Discipline }
            }, startTurnPlayerId: 1, faceUps: new[] { null, new[] { CardType.News, CardType.Monitor }, null, null });
            FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
            engine.State.AddPublicAction(1, -1, PlayActionType.FaceUpSkill, CardType.News);
            const string prompt = "【新闻部】请选择 1 张手牌传给左手边的 玩家2：";
            var handIds = engine.State.Players[0].Hand.Select(card => card.InstanceId).ToArray();
            var view = PlayerObservationFactory.CreateHandCard(engine.State, engine.Knowledge, 0, prompt, handIds, false);
            int expected = view.Observation.OwnHand.Single(card => card.Type == CardType.Book).SelectionToken;

            int selected = -1;
            new MemoryAIStrategy(null, 19, enableOutcomeSearch: false)
                .RequestSelectHandCard(view.Observation, view.HandRequest, token => selected = token);
            Assert.AreEqual(expected, selected, "保留预期底牌、能拿牌的保健委员和三点会长，传出只能提供一点的图书委员");

            int? searched = AIOutcomeSearch.ChooseHandCard(view.Observation, view.HandRequest, null, 19);
            Assert.AreEqual<int?>(expected, searched, "搜索也应优先传出最低价值的合法手牌");
        }

        private static void AI_InfectionIdentityDependsOnExpectedHarmony()
        {
            foreach (bool enough in new[] { false, true })
            {
                var (engine, _) = CreateCustomEngine(new[]
                {
                    new[] { CardType.InfectedPerson, CardType.Book }, new[] { CardType.News },
                    new[] { CardType.YoungLady }, new[] { CardType.HealthCare }
                }, preservation: enough ? new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.TopStudent, CardType.Prisoner }
                : new[] { CardType.Monitor, CardType.Prisoner });
                FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
                engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
                var view = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
                foreach (bool search in new[] { false, true })
                {
                    var action = PriorityTurn(view, search);
                    Assert.AreEqual<CardType?>(enough ? CardType.InfectedPerson : CardType.Book,
                        view.OwnHand.Single(card => card.SelectionToken == action.CardToken).Type,
                        enough ? "够分时留下学生底牌" : "当前及终局够不到阈值，保留感染者而非盲走学生线");
                    Assert.IsTrue(action.ActionType != PlayActionType.FaceUpSkill, "只剩两张手牌，不空放感染者");
                }
            }
        }

        private static void AI_InfectionForecastUsesFutureMovesAndClock()
        {
            PlayerObservation Build(int maxTurn)
            {
                var own = new[] { new ObservedCard(0, CardType.InfectedPerson, 0, 0, CardZone.Hand),
                    new ObservedCard(1, CardType.Book, 0, 1, CardZone.Hand) };
                var central = new[] { CardType.Monitor, CardType.TopStudent, CardType.News }
                    .Select((type, i) => new ObservedCard(-1, type, -1, i, CardZone.Preservation)).ToArray();
                var other = new[] { new ObservedCard(-1, CardType.President, 2, 0, CardZone.Hand),
                    new ObservedCard(-1, CardType.Monitor, 2, 1, CardZone.Hand) };
                var players = new[] { new ObservedPlayer(0, 2, 0, null, null),
                    new ObservedPlayer(2, 2, 0, null, other) };
                var history = new[] { 1, 3, 5 }.Select(turn =>
                    new ObservedPublicAction(turn, 2, -1, null, PlayActionType.Preservation));
                return new PlayerObservation(0, 0, 6, 6, AIDecisionStage.TurnAction, own, players,
                    central, history, null, null, false, maxTurnLimit: maxTurn,
                    deckTypes: own.Concat(central).Concat(other).Select(card => card.Type.Value));
            }
            Assert.AreEqual(0, PriorityTurn(Build(8), false).CardToken, "现在只有 5 分，但常投入的对手还有回合，应预测可能达标");
            Assert.AreEqual(1, PriorityTurn(Build(7), false).CardToken, "回合即将结束，不应虚构对手的后续投入");
        }

        private static void AI_InfectionSkillSkipsTakingTheDecisivePoint()
        {
            var own = new[] { new ObservedCard(0, CardType.Book, 0, 0, CardZone.Hand),
                new ObservedCard(1, CardType.Discipline, 0, 1, CardZone.Hand) };
            var central = new[] { CardType.Monitor, CardType.Prisoner }.Select((type, i) =>
                new ObservedCard(-1, type, -1, i, CardZone.Preservation)).ToArray();
            var option = new ObservedChoiceOption(4, CardType.Monitor, -1, 0, false);
            var request = new ZoneCardRequest("【感染者】可以取牌或跳过", ZonePickKind.PreservationSlot, new[] { option }, true);
            var observation = new PlayerObservation(0, 0, 0, 2, AIDecisionStage.ZoneCard, own,
                new[] { new ObservedPlayer(0, 2, 0, null, null), new ObservedPlayer(1, 1, 0, null, null) },
                central, null, null, request.Options, true, maxTurnLimit: 1,
                deckTypes: own.Concat(central).Select(card => card.Type.Value).Append(CardType.News));
            int selected = -99;
            new MemoryAIStrategy(null, 19, false).RequestSelectZoneCard(observation, request, token => selected = token);
            Assert.AreEqual(-1, selected, "已经够分的好人路线不拿会造成调和不足的牌");
        }

        private static void AI_BottomPlanAccountsForSpentTurnWhenExchanging()
        {
            var hand = new[] { new ObservedCard(0, CardType.InfectedPerson, 1, 0, CardZone.Hand),
                new ObservedCard(1, CardType.News, 1, 1, CardZone.Hand) };
            var other = new[] { new ObservedCard(-1, CardType.President, 0, 0, CardZone.Hand),
                new ObservedCard(-1, CardType.Book, 0, 1, CardZone.Hand) };
            var central = new[] { CardType.President, CardType.Monitor, CardType.TopStudent }.Select((type, i) =>
                new ObservedCard(-1, type, -1, i, CardZone.Preservation)).ToArray();
            var players = new[] { new ObservedPlayer(0, 2, 0, null, other), new ObservedPlayer(1, 2, 0, null, null) };
            var history = new[] { 0, 2, 4 }.Select(turn =>
                new ObservedPublicAction(turn, 0, -1, null, PlayActionType.Preservation));
            PlayerObservation Build(AIDecisionStage stage, bool spent) =>
                new PlayerObservation(1, 0, 6, 8, stage, hand, players, central,
                    spent ? history.Append(new ObservedPublicAction(6, 0, -1, CardType.Monitor, PlayActionType.FaceUpSkill)) : history,
                    null, null, false, maxTurnLimit: 8, deckTypes: hand.Concat(other).Concat(central).Select(card => card.Type.Value));
            var before = Build(AIDecisionStage.TurnAction, false);
            var after = Build(AIDecisionStage.HandCard, true);
            Assert.AreEqual(Faction.Student, AIBottomCardPlan.Create(before, false).Goal, "尚有未来投入，当前可预计留学生牌");
            Assert.AreEqual(CardType.InfectedPerson, AIBottomCardPlan.Create(after, false).Card.Type.Value,
                "班长已花费当前出牌，不可把同个回合重复投入调和");
            int given = -1;
            new MemoryAIStrategy(null, 19, false).RequestSelectHandCard(after,
                new HandCardRequest("【班长】请选择 1 张牌背面交出", new[] { 0, 1 }, false), token => given = token);
            Assert.AreEqual(1, given, "换牌时预留感染者而不是交底");
        }

        private static void AI_ExpectedStudentBottomHuntsAfterHarmony()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.TopStudent, CardType.President },
                new[] { CardType.Prisoner }, new[] { CardType.Alien }, new[] { CardType.Discipline }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.News });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var before = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var plan = AIBottomCardPlan.Create(before, false);
            Assert.AreEqual(CardType.Book, plan.Card.Type.Value, "预计留下技能收益最低的学生底牌");
            Assert.IsTrue(plan.HarmonyReady);
            var investigate = PriorityTurn(before, false);
            Assert.AreEqual(PlayActionType.FaceUpSkill, investigate.ActionType, "预计够分而犯人未知，应查犯人");
            Assert.AreEqual(CardType.TopStudent, before.OwnHand.Single(card => card.SelectionToken == investigate.CardToken).Type.Value);
            engine.Knowledge.ObserveAll(0, engine.State.Players[1].Hand);
            var after = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var arrest = PriorityTurn(after, false);
            Assert.AreEqual(PlayActionType.Doubt, arrest.ActionType, "已有可靠线索就做实怀疑");
            Assert.AreEqual(1, arrest.TargetPlayerId);
        }

        private static void AI_ExchangeProtectsExpectedStudentBottom()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.President, CardType.HealthCare },
                new[] { CardType.News }, new[] { CardType.YoungLady }, new[] { CardType.Discipline }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.TopStudent });
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var hand = engine.State.Players[0].Hand;
            var request = PlayerObservationFactory.CreateHandCard(engine.State, engine.Knowledge, 0,
                "【新闻部】请选择 1 张牌传给左手边", hand.Select(card => card.InstanceId).ToList(), false);
            var plan = AIBottomCardPlan.Create(request.Observation, false);
            Assert.AreEqual(CardType.Book, plan.Card.Type.Value);
            int given = -1;
            new MemoryAIStrategy(null, 19, false).RequestSelectHandCard(request.Observation, request.HandRequest, token => given = token);
            Assert.IsTrue(given >= 0 && given != plan.Card.SelectionToken, "有合法替代牌时不交预计底牌");
        }

        private static void AI_BookSkipsReadingAlreadyInferableHarmony()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.Book, CardType.Accomplice }, new[] { CardType.President },
                new[] { CardType.YoungLady }, new[] { CardType.Discipline }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.News });
            FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone.Take(3).ToList());
            foreach (var seat in engine.State.Players) engine.Knowledge.ObserveAll(0, seat.Hand);
            var view = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            var action = PriorityTurn(view, false);
            Assert.AreEqual(CardType.Book, view.OwnHand.Single(card => card.SelectionToken == action.CardToken).Type.Value);
            Assert.AreEqual(PlayActionType.Preservation, action.ActionType, "调和未知槽已由剩余牌推定，应贡献点数而不是再读");
        }

        private static void AI_HealthCareTakesPointsIfInvestigationCannotBeUsed()
        {
            var own = new[] { new ObservedCard(0, CardType.Book, 0, 0, CardZone.Hand) };
            var choices = new[] { new ObservedChoiceOption(20, CardType.Discipline, 1, 0, true),
                new ObservedChoiceOption(21, CardType.President, 1, 1, true) };
            var central = new[] { CardType.Monitor, CardType.Monitor, CardType.News, CardType.Prisoner }.Select((type, i) =>
                new ObservedCard(-1, type, -1, i, CardZone.Preservation)).ToArray();
            var request = new ZoneCardRequest("【保健委员】拾取 1 张牌", ZonePickKind.OtherFaceUpNonHealthCare, choices, false);
            var observation = new PlayerObservation(0, 0, 0, 8, AIDecisionStage.ZoneCard, own,
                new[] { new ObservedPlayer(0, 1, 0, null, null), new ObservedPlayer(1, 1, 0, null, null),
                    new ObservedPlayer(2, 1, 0, null, null), new ObservedPlayer(3, 1, 0, null, null) },
                central, new[] { new ObservedPublicAction(0, 0, -1, CardType.HealthCare, PlayActionType.FaceUpSkill) },
                null, choices, false);
            int selected = -1;
            new MemoryAIStrategy(null, 19, false).RequestSelectZoneCard(observation, request, token => selected = token);
            Assert.AreEqual(21, selected, "最后一次行动应拿能补到 8 分的会长，不拿无法兑现查验的风纪委员");
        }

        private static void AI_InfectionCanTakeAnInferredZero()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Book, CardType.Discipline }, new[] { CardType.Prisoner },
                new[] { CardType.News }, new[] { CardType.HealthCare }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.TopStudent, CardType.Accomplice },
                doubts: new[] { null, null, new[] { CardType.President }, null });
            FillOfficialDeckWithPublicCards(engine.State, recipient: 0);
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone.Take(4).ToList());
            foreach (var seat in engine.State.Players)
            {
                engine.Knowledge.ObserveAll(0, seat.Hand);
                engine.Knowledge.ObserveAll(0, seat.DoubtCards);
            }
            var context = new ZonePickContext { Kind = ZonePickKind.PreservationSlot,
                Prompt = "【感染者】发动！你可以从调和区选择 1 张扣置牌加入手牌（可跳过）：" };
            context.Options.Add(new ZoneCardOption { CardInstanceId = engine.State.PreservationZone[4].InstanceId,
                OwnerPlayerId = -1, SlotIndex = 4 });
            var view = PlayerObservationFactory.CreateZoneCard(engine.State, engine.Knowledge, 0, context, true);
            Assert.IsFalse(view.ZoneRequest.Options.Single().KnownType.HasValue);
            var allowed = AICardEvaluations.KeepHarmonyWhenPicking(view.Observation, view.ZoneRequest,
                AIBottomCardPlan.Create(view.Observation, false));
            Assert.AreEqual(1, allowed.Options.Count, "余牌可推知未翻的唯一调和牌为零分，不应当成可能掉 3 分而禁止取牌");
        }

        private static void AI_HealthCareUsesPointsOnTheLastTurn()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.HealthCare, CardType.President }, new[] { CardType.Book },
                new[] { CardType.News }, new[] { CardType.YoungLady }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.YoungLady, CardType.Prisoner },
                faceUps: new[] { null, new[] { CardType.TopStudent }, null, null });
            engine.State.MaxTurnLimit = 1;
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            var view = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            Assert.AreEqual(PlayActionType.Preservation, PriorityTurn(view, false).ActionType,
                "本回合后结算，不应为了用不出去的牌错过补足调和");
        }

        private static void AI_AlienPlansAnImmediateDoubtTransfer()
        {
            var (engine, _) = CreateCustomEngine(new[]
            {
                new[] { CardType.Alien, CardType.Accomplice }, new[] { CardType.Prisoner },
                new[] { CardType.News }, new[] { CardType.HealthCare }
            }, preservation: new[] { CardType.Monitor, CardType.Monitor, CardType.TopStudent, CardType.TopStudent },
                doubts: new[] { null, new[] { CardType.President }, null, null });
            engine.State.MaxTurnLimit = 1;
            engine.Knowledge.ObserveAll(0, engine.State.PreservationZone);
            engine.Knowledge.ObserveAll(0, engine.State.Players[1].DoubtCards);
            var view = PlayerObservationFactory.CreateTurnAction(engine.State, engine.Knowledge, 0).Observation;
            Assert.AreEqual(CardType.Alien, AIBottomCardPlan.Create(view, false).Card.Type.Value,
                "能用共犯把足够的怀疑搬给自己：应按外星人赢法规划");
            var action = PriorityTurn(view, false);
            Assert.AreEqual(PlayActionType.FaceUpSkill, action.ActionType);
            Assert.AreEqual(CardType.Accomplice, view.OwnHand.Single(card => card.SelectionToken == action.CardToken).Type.Value);
            int destination = -1;
            new MemoryAIStrategy(null, 19, false).RequestSelectTargetPlayer(view,
                new TargetPlayerRequest("【共犯】请选择将该怀疑牌从 玩家2 转移至哪位玩家面前：", new[] { 2, 0, 3 }),
                id => destination = id);
            Assert.AreEqual(0, destination, "外星人底牌路线应把怀疑搬到自己");
        }
    }
}
