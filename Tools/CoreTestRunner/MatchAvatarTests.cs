using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static partial class Program
    {
        private static void AvatarRoster_DrawsDistinctAndCoversPool()
        {
            var ids = MatchAvatarCatalog.All.Select(model => model.Id).ToArray();
            Assert.AreEqual(9, ids.Length);
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 128; seed++)
            {
                var draw = MatchAvatarCatalog.Draw(seed, ids, GameState.PlayerCount);
                Assert.AreEqual(4, draw.Distinct().Count());
                Assert.CollectionEquals(draw, MatchAvatarCatalog.Draw(seed, ids, 4));
                seen.UnionWith(draw);
            }
            Assert.AreEqual(9, seen.Count);
        }

        private static void AvatarRoster_PreservesDealAndRestore()
        {
            var ids = MatchAvatarCatalog.All.Select(model => model.Id).ToArray();
            var agents = Enumerable.Range(0, 4).Select(i => new ScriptedAgent(i)).ToArray();
            var original = new GameRulesEngine();
            original.StartNewMatch(agents, seed: 87, autoRunFirstTurn: false);
            var withAvatars = new GameRulesEngine();
            var draft = MatchAvatarCatalog.Draw(11, ids, 4);
            var identities = draft.Select((id, seat) => new MatchSeatIdentity(seat < 2, "玩家" + seat, id)).ToArray();
            withAvatars.StartNewMatch(agents, seed: 87, autoRunFirstTurn: false, identities: identities);
            for (int seat = 0; seat < 4; seat++)
                Assert.CollectionEquals(original.State.Players[seat].Hand.Select(card => card.Type).ToArray(),
                    withAvatars.State.Players[seat].Hand.Select(card => card.Type).ToArray());
            Assert.AreEqual(original.State.CurrentTurnPlayerId, withAvatars.State.CurrentTurnPlayerId);
            Assert.IsTrue(withAvatars.State.Players[1].IsHuman);
            var restored = new GameRulesEngine();
            restored.RestoreFromSnapshot(withAvatars.CreateSnapshot(), agents, autoRun: false);
            Assert.CollectionEquals(draft, restored.State.Players.Select(seat => seat.AvatarId).ToArray());
            Assert.AreEqual("玩家1", restored.State.Players[1].SeatName);
            Assert.IsTrue(original.State.Players.All(seat => string.IsNullOrEmpty(seat.AvatarId)));
        }

        private static void AvatarRoster_RejectsUnknownOrDuplicateIds()
        {
            var agents = Enumerable.Range(0, 4).Select(i => new ScriptedAgent(i)).ToArray();
            foreach (var badId in new[] { "lin-qian", "not-in-catalog" })
            {
                var engine = new GameRulesEngine();
                var identities = new[] { "lin-qian", "su-yan", "xia-mi", badId }
                    .Select(id => new MatchSeatIdentity(true, "测试", id)).ToArray();
                bool rejected = false;
                try { engine.StartNewMatch(agents, autoRunFirstTurn: false, identities: identities); }
                catch (ArgumentException) { rejected = true; }
                Assert.IsTrue(rejected);
                Assert.IsTrue(engine.State == null);
            }
        }
    }
}
