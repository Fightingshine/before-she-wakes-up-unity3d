using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;
using ColdHer.Lan;

namespace CoreTestRunner
{
    internal static class MultiPlayerRulesAndLanTests
    {
        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return (nameof(MultiPlayer_Presets_MatchOfficialDecksThresholdsAndScenes),
                MultiPlayer_Presets_MatchOfficialDecksThresholdsAndScenes);
            yield return (nameof(MultiPlayer_VictoryResolver_Handles3_5_6SeatsAndTies),
                MultiPlayer_VictoryResolver_Handles3_5_6SeatsAndTies);
        }

        private static void MultiPlayer_Presets_MatchOfficialDecksThresholdsAndScenes()
        {
            var p3 = MatchRulePreset.ForPlayerCount(3);
            Require(p3.DeckSize == 18 && p3.InitialHandSize == 6 && p3.DefaultPreservationThreshold == 6
                && p3.SceneName == "TabletopScene_3P", "3人局预设应为18张、各6张、调和6点、TabletopScene_3P。");
            Require(p3.DeckTypes.Count(t => t == CardType.Accomplice) == 0
                && p3.DeckTypes.Count(t => t == CardType.Book) == 2
                && p3.DeckTypes.Count(t => t == CardType.TopStudent) == 1
                && p3.DeckTypes.Count(t => t == CardType.HomeGoer) == 1
                && p3.DeckTypes.Count(t => t == CardType.Prisoner) == 1
                && p3.DeckTypes.Count(t => t == CardType.Alien) == 1, "3人局移出卡牌分布不符。");

            var p4 = MatchRulePreset.ForPlayerCount(4);
            Require(p4.DeckSize == 24 && p4.InitialHandSize == 6 && p4.DefaultPreservationThreshold == 8
                && p4.SceneName == "TabletopScene", "4人局预设应保持24张、各6张、调和8点、TabletopScene。");
            Require(p4.DeckTypes.Count(t => t == CardType.Book) == 2
                && p4.DeckTypes.Count(t => t == CardType.Accomplice) == 1, "4人局牌库分布不符。");

            var p5 = MatchRulePreset.ForPlayerCount(5);
            Require(p5.DeckSize == 25 && p5.InitialHandSize == 5 && p5.DefaultPreservationThreshold == 8
                && p5.SceneName == "TabletopScene_5P", "5人局预设应为全盒25张、各5张、调和8点、TabletopScene_5P。");
            Require(p5.DeckTypes.Count(t => t == CardType.Book) == 3, "5人局应启用全部3张图书委员。");

            var p6 = MatchRulePreset.ForPlayerCount(6);
            Require(p6.DeckSize == 24 && p6.InitialHandSize == 4 && p6.DefaultPreservationThreshold == 7
                && p6.SceneName == "TabletopScene_6P", "6人局预设应为24张、各4张、调和7点、TabletopScene_6P。");
            Require(p6.DeckTypes.Count(t => t == CardType.Book) == 2, "6人局应移出1张图书委员。");

            Require(MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene_3P") == 3
                && MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene") == 4
                && MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene_5P") == 5
                && MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene_6P") == 6,
                "场景名反推人数失败。");
        }

        private static void MultiPlayer_VictoryResolver_Handles3_5_6SeatsAndTies()
        {
            // 3人局：无共犯，犯人未被监禁时独胜；且调和达6点时若犯人被监禁则学生胜
            var s3 = GameState.CreateEmpty(preservationThreshold: 6, playerCount: 3);
            s3.Players[0].Hand.Add(CardInstance.Create(1, CardType.Prisoner));
            s3.Players[1].Hand.Add(CardInstance.Create(2, CardType.President));
            s3.Players[2].Hand.Add(CardInstance.Create(3, CardType.Book));
            s3.PreservationZone.Add(CardInstance.Create(4, CardType.President));
            s3.PreservationZone.Add(CardInstance.Create(5, CardType.President));
            s3.Players[0].DoubtCards.Add(CardInstance.Create(6, CardType.Monitor));
            var r3 = VictoryResolver.Resolve(s3, 6);
            Require(r3.DoubtSums.Length == 3 && r3.FinalIdentities.Length == 3
                && r3.ImprisonedPlayerId == 0 && r3.Outcome == EndgameOutcomeType.StudentWin
                && r3.WinnerPlayerIds.SequenceEqual(new[] { 1, 2 }), "3人局犯人被监禁且调和≥6时应判其余两名学生胜。");

            // 5人局：局部并列最高（座位 1 与 4 均为 2 点，其余为 0 点）应一并监禁；若其中一个是外星人则外星人优先1获胜
            var s5 = GameState.CreateEmpty(preservationThreshold: 8, playerCount: 5);
            CardType[] ids5 = { CardType.Prisoner, CardType.Alien, CardType.President, CardType.Book, CardType.Monitor };
            for (int i = 0; i < 5; i++) s5.Players[i].Hand.Add(CardInstance.Create(i + 1, ids5[i]));
            s5.Players[1].DoubtCards.Add(CardInstance.Create(10, CardType.Monitor));
            s5.Players[4].DoubtCards.Add(CardInstance.Create(11, CardType.TopStudent));
            var r5 = VictoryResolver.Resolve(s5, 8);
            Require(r5.DoubtSums.Length == 5 && r5.ImprisonedPlayerIds.SequenceEqual(new[] { 1, 4 })
                && r5.Outcome == EndgameOutcomeType.AlienWin && r5.WinnerPlayerIds.SequenceEqual(new[] { 1 }),
                "5人局局部并列最高应一并监禁并触发外星人优先1胜利。");

            // 6人局：全员同分（均 1 点）无人被监禁 -> 犯人与共犯共同获胜
            var s6 = GameState.CreateEmpty(preservationThreshold: 7, playerCount: 6);
            CardType[] ids6 = { CardType.Prisoner, CardType.Accomplice, CardType.President, CardType.Book, CardType.Monitor, CardType.News };
            for (int i = 0; i < 6; i++)
            {
                s6.Players[i].Hand.Add(CardInstance.Create(i + 1, ids6[i]));
                s6.Players[i].DoubtCards.Add(CardInstance.Create(20 + i, CardType.Book));
            }
            var r6 = VictoryResolver.Resolve(s6, 7);
            Require(r6.DoubtSums.Length == 6 && r6.ImprisonedPlayerId == -1 && r6.ImprisonedPlayerIds.Count == 0
                && r6.Outcome == EndgameOutcomeType.CriminalWin && r6.WinnerPlayerIds.SequenceEqual(new[] { 0, 1 }),
                "6人局全员同分应无人监禁并判犯人与共犯获胜。");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
