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

        private static void CharacterDialogue_AllNineAvatarsHaveUniqueRichPersonaBanks()
        {
            Assert.AreEqual(9, MatchAvatarCatalog.All.Count);
            Assert.AreEqual(9, CharacterDialogueCatalog.All.Count);

            var globalLineOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var avatar in MatchAvatarCatalog.All)
            {
                var bank = CharacterDialogueCatalog.Find(avatar.Id);
                Assert.IsTrue(bank != null, $"Missing dialogue bank for {avatar.Id}");
                Assert.AreEqual(avatar.DisplayName, bank.DisplayName);
                Assert.IsFalse(string.IsNullOrWhiteSpace(bank.ThinkingWhisper), $"{avatar.Id} missing ThinkingWhisper");
                Assert.IsTrue(bank.OpeningLines.Count >= 2, $"{avatar.Id} needs opening lines");
                Assert.IsTrue(bank.PreservationLines.Count >= 5, $"{avatar.Id} needs preservation lines");
                Assert.IsTrue(bank.DoubtLines.Count >= 5, $"{avatar.Id} needs doubt lines");
                Assert.IsTrue(bank.InvestigateSkillLines.Count >= 4, $"{avatar.Id} needs investigate lines");
                Assert.IsTrue(bank.DisruptSkillLines.Count >= 4, $"{avatar.Id} needs disrupt lines");
                Assert.IsTrue(bank.GeneralSkillLines.Count >= 4, $"{avatar.Id} needs general skill lines");
                Assert.IsTrue(bank.ReactDoubtLines.Count >= 3, $"{avatar.Id} needs doubt reaction lines");
                Assert.IsTrue(bank.EndgameWinLines.Count >= 2, $"{avatar.Id} needs win lines");
                Assert.IsTrue(bank.EndgameImprisonedLines.Count >= 2, $"{avatar.Id} needs imprisoned lines");
                Assert.IsTrue(bank.EndgameLoseLines.Count >= 2, $"{avatar.Id} needs lose lines");

                var allLines = new List<string>();
                allLines.Add(bank.ThinkingWhisper);
                allLines.AddRange(bank.OpeningLines);
                allLines.AddRange(bank.PreservationLines);
                allLines.AddRange(bank.DoubtLines);
                allLines.AddRange(bank.InvestigateSkillLines);
                allLines.AddRange(bank.DisruptSkillLines);
                allLines.AddRange(bank.GeneralSkillLines);
                allLines.AddRange(bank.ReactDoubtLines);
                allLines.AddRange(bank.EndgameWinLines);
                allLines.AddRange(bank.EndgameImprisonedLines);
                allLines.AddRange(bank.EndgameLoseLines);

                foreach (var line in allLines)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line), $"{avatar.Id} has empty dialogue line");
                    Assert.IsFalse(globalLineOwners.TryGetValue(line, out var otherOwner) && otherOwner != avatar.Id,
                        $"Duplicate line across {otherOwner} and {avatar.Id}: {line}");
                    globalLineOwners[line] = avatar.Id;
                }

                // 验证 {target} 占位符在有/无目标名时均能干净渲染，绝不出现裸占位符
                for (int seed = 0; seed < 24; seed++)
                {
                    string withTarget = CharacterDialogueCatalog.SelectTurnDialogue(
                        avatar.Id, null, PlayActionType.Doubt, null, "顾言", seed);
                    Assert.IsFalse(string.IsNullOrEmpty(withTarget));
                    Assert.IsFalse(withTarget.Contains("{target}"), $"Unresolved placeholder in {withTarget}");

                    string noTarget = CharacterDialogueCatalog.SelectTurnDialogue(
                        avatar.Id, null, PlayActionType.Doubt, null, null, seed);
                    Assert.IsFalse(string.IsNullOrEmpty(noTarget));
                    Assert.IsFalse(noTarget.Contains("{target}"), $"Placeholder leaked without target in {noTarget}");
                }
            }
        }

        private static void CharacterDialogue_MemoryAIAgentUsesSeatAvatarAndAvoidsConsecutiveRepeats()
        {
            foreach (var avatar in MatchAvatarCatalog.All)
            {
                var bank = CharacterDialogueCatalog.Find(avatar.Id);
                var expectedPool = new HashSet<string>(bank.PreservationLines, StringComparer.Ordinal);
                expectedPool.UnionWith(bank.InvestigateSkillLines);
                expectedPool.UnionWith(bank.DisruptSkillLines);
                expectedPool.UnionWith(bank.GeneralSkillLines);
                foreach (var d in bank.DoubtLines)
                {
                    expectedPool.Add(d);
                    foreach (var other in MatchAvatarCatalog.All)
                        expectedPool.Add(d.Replace("{target}", other.DisplayName));
                }

                var (engine, _) = CreateCustomEngine(new[]
                {
                    new[] { CardType.President, CardType.Monitor, CardType.Book },
                    new[] { CardType.TopStudent, CardType.YoungLady, CardType.News },
                    new[] { CardType.Discipline, CardType.HealthCare, CardType.HomeGoer },
                    new[] { CardType.Prisoner, CardType.Accomplice, CardType.Alien }
                });
                engine.State.Players[1].AvatarId = avatar.Id;
                engine.State.Players[1].SeatName = avatar.DisplayName;
                for (int seat = 0; seat < 4; seat++)
                {
                    if (seat == 1) continue;
                    var peer = MatchAvatarCatalog.All[(seat + 2) % MatchAvatarCatalog.All.Count];
                    engine.State.Players[seat].AvatarId = peer.Id;
                    engine.State.Players[seat].SeatName = peer.DisplayName;
                }

                var profile = AIPersonalityProfile.CreateForAvatar(avatar.Id);
                var ai = new MemoryAIPlayerAgent(1, profile, seed: 42);
                string previous = null;
                for (int turn = 1; turn <= 6; turn++)
                {
                    engine.State.TurnCount = turn;
                    TurnActionChoice choice = null;
                    ai.RequestTurnAction(engine.State, engine.Knowledge, c => choice = c);
                    Assert.IsTrue(choice != null && !string.IsNullOrEmpty(choice.DialogueLine),
                        $"{avatar.Id} must emit character dialogue on turn {turn}");
                    Assert.IsTrue(expectedPool.Contains(choice.DialogueLine),
                        $"{avatar.Id} emitted line outside its own persona bank: {choice.DialogueLine}");
                    if (previous != null)
                        Assert.IsFalse(choice.DialogueLine == previous,
                            $"{avatar.Id} repeated identical line consecutively: {choice.DialogueLine}");
                    previous = choice.DialogueLine;
                }
            }
        }

        private static void CharacterDialogue_FaceDownDialogueDoesNotDependOnHiddenCardType()
        {
            foreach (var avatar in MatchAvatarCatalog.All)
            {
                for (int seed = 0; seed < 12; seed++)
                {
                    string presA = CharacterDialogueCatalog.SelectTurnDialogue(avatar.Id, null, PlayActionType.Preservation, CardType.President, null, seed);
                    string presB = CharacterDialogueCatalog.SelectTurnDialogue(avatar.Id, null, PlayActionType.Preservation, CardType.Alien, null, seed);
                    Assert.AreEqual(presA, presB, "Preservation dialogue must never depend on hidden card type");

                    string doubtA = CharacterDialogueCatalog.SelectTurnDialogue(avatar.Id, null, PlayActionType.Doubt, CardType.President, "苏砚", seed);
                    string doubtB = CharacterDialogueCatalog.SelectTurnDialogue(avatar.Id, null, PlayActionType.Doubt, CardType.Alien, "苏砚", seed);
                    Assert.AreEqual(doubtA, doubtB, "Doubt dialogue must never depend on hidden card type");
                }
            }
        }
    }
}
