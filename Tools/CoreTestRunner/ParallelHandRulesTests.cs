using System;
using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static partial class Program
    {
        private static void Rules_ParallelHandsSubmitInAnyOrder()
        {
            foreach (var skill in new[] { CardType.Monitor, CardType.News })
            {
                var (engine, agents) = CreateCustomEngine(new[]
                {
                    new[] { skill, CardType.Prisoner },
                    new[] { CardType.President, CardType.Book },
                    new[] { CardType.Discipline, CardType.Book },
                    new[] { CardType.Alien, CardType.HomeGoer }
                });
                int batchCalls = 0;
                engine.DispatchHandChoiceBatch = issue => { batchCalls++; issue(); };
                agents[0].OnTurnAction = (state, _) => new TurnActionChoice
                {
                    CardInstanceId = state.Players[0].Hand[0].InstanceId,
                    ActionType = PlayActionType.FaceUpSkill
                };
                agents[0].OnSelectTarget = (_, __) => 1;
                foreach (var agent in agents) agent.HoldHandSelection = true;
                engine.StepSingleTurn();
                Assert.AreEqual(1, batchCalls);
                Assert.IsTrue(engine.HasPendingHandChoiceBatch);
                int count = skill == CardType.Monitor ? 2 : 4;
                var sent = engine.State.Players.Take(count).Select(player => player.Hand[0].InstanceId).ToArray();
                var before = engine.State.Players.Select(player => player.Hand.Select(card => card.InstanceId).ToArray()).ToArray();
                for (int seat = count - 1; seat >= 0; seat--)
                {
                    Assert.IsTrue(agents[seat].PendingHandCallback != null, "各人应在同一批收到选牌请求。");
                    agents[seat].PendingHandCallback(sent[seat]);
                    agents[seat].PendingHandCallback(int.MaxValue);
                    if (seat > 0)
                        for (int player = 0; player < count; player++)
                            Assert.CollectionEquals(before[player], engine.State.Players[player].Hand.Select(card => card.InstanceId).ToArray());
                }
                Assert.IsFalse(engine.HasPendingHandChoiceBatch);
                Assert.AreEqual(1, engine.State.TurnCount);
                for (int seat = 0; seat < count; seat++)
                    Assert.IsTrue(engine.State.Players[(seat + 1) % count].Hand.Any(card => card.InstanceId == sent[seat]));
            }
        }
    }
}
