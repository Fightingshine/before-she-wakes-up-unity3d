using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static class DialogueAndTutorialTests
    {
        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return ("BubbleSolver_SixPlayerCrowdedTurn_ZeroOverlapAndClearsTopToast", BubbleSolver_SixPlayerCrowdedTurn_ZeroOverlapAndClearsTopToast);
            yield return ("BubbleSolver_ExtremeCrowding_RetiresOldestPreservingZeroOverlap", BubbleSolver_ExtremeCrowding_RetiresOldestPreservingZeroOverlap);
            yield return ("TutorialScenario_OfficialDeckPlayerStartsAndPlaysToEndgame", TutorialScenario_OfficialDeckPlayerStartsAndPlaysToEndgame);
            yield return ("TutorialGuideSession_ValidatesStepsAdvancesAndAllowsSkip", TutorialGuideSession_ValidatesStepsAdvancesAndAllowsSkip);
        }

        private static void BubbleSolver_SixPlayerCrowdedTurn_ZeroOverlapAndClearsTopToast()
        {
            // 复现 6 人局密集发言场景：中上方维琪、右后方苏砚、右前方夏弥（同时测试右侧放大检视框打开与关闭）
            foreach (bool inspectorOpen in new[] { false, true })
            {
                var cfg = DialogueBubbleLayoutSolver.LayoutConfig.CreateDefault(960f, 540f, rightInspectorVisible: inspectorOpen);
                var inputs = new[]
                {
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 0, HeadX = -520f, HeadY = 12f, Width = 290f, Height = 96f, Order = 1 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 1, HeadX = -265f, HeadY = 126f, Width = 300f, Height = 96f, Order = 2 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 2, HeadX = 0f, HeadY = 148f, Width = 310f, Height = 98f, Order = 3 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 3, HeadX = 265f, HeadY = 126f, Width = 310f, Height = 104f, Order = 4 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 4, HeadX = 520f, HeadY = 12f, Width = 300f, Height = 98f, Order = 5 }
                };

                var solved = DialogueBubbleLayoutSolver.Solve(inputs, cfg);
                var visible = solved.Where(p => !p.Hidden).ToArray();
                if (visible.Length < 3)
                    throw new Exception($"6人局至少应能稳妥同屏容纳 3 个以上不重叠气泡，当前仅可见 {visible.Length}（inspector={inspectorOpen}）。");

                // 任意两个可见气泡（含铭牌与尖尾）必须严格零重叠
                for (int i = 0; i < visible.Length; i++)
                {
                    for (int j = i + 1; j < visible.Length; j++)
                    {
                        float ov = visible[i].VisualBounds.OverlapArea(visible[j].VisualBounds, 0f, 0f);
                        if (ov > 0.5f)
                        {
                            throw new Exception($"气泡槽位 {visible[i].SlotIndex} 与 {visible[j].SlotIndex} 仍发生重叠（面积={ov:F1}，inspector={inspectorOpen}）！");
                        }
                    }

                    // 顶部中央针筒与引导条（ExclusionZones[0]）不得被遮挡
                    float toastOv = visible[i].VisualBounds.OverlapArea(cfg.ExclusionZones[0], 0f, 0f);
                    if (toastOv > 1f)
                    {
                        throw new Exception($"气泡槽位 {visible[i].SlotIndex} 遮挡了顶部中央引导条（面积={toastOv:F1}）！");
                    }
                }
            }
        }

        private static void BubbleSolver_ExtremeCrowding_RetiresOldestPreservingZeroOverlap()
        {
            var cfg = DialogueBubbleLayoutSolver.LayoutConfig.CreateDefault(640f, 380f, rightInspectorVisible: true);
            var inputs = new[]
            {
                new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 0, HeadX = 120f, HeadY = 100f, Width = 328f, Height = 126f, Order = 10 },
                new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 1, HeadX = 125f, HeadY = 102f, Width = 328f, Height = 126f, Order = 11 },
                new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 2, HeadX = 122f, HeadY = 98f, Width = 328f, Height = 126f, Order = 12 },
                new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 3, HeadX = 124f, HeadY = 100f, Width = 328f, Height = 126f, Order = 13 },
                new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 4, HeadX = 120f, HeadY = 101f, Width = 328f, Height = 126f, Order = 14 }
            };

            var solved = DialogueBubbleLayoutSolver.Solve(inputs, cfg);
            var newest = solved.First(p => p.SlotIndex == 4);
            if (newest.Hidden)
                throw new Exception("最新发言气泡绝不应被隐藏。");

            var visible = solved.Where(p => !p.Hidden).ToArray();
            for (int i = 0; i < visible.Length; i++)
            {
                for (int j = i + 1; j < visible.Length; j++)
                {
                    float ov = visible[i].VisualBounds.OverlapArea(visible[j].VisualBounds, 0f, 0f);
                    if (ov > 0.5f)
                        throw new Exception($"极端窄屏拥挤时仍出现气泡重叠（面积={ov:F1}）！");
                }
            }
        }

        private static void TutorialScenario_OfficialDeckPlayerStartsAndPlaysToEndgame()
        {
            TutorialScenarioBuilder.CreateTutorialState(out var state, out var knowledge);
            if (state.SeatCount != 4)
                throw new Exception($"教学关人数应为 4，实际为 {state.SeatCount}");
            if (state.CurrentTurnPlayerId != TutorialScenarioBuilder.HumanSeatId)
                throw new Exception("教学关应由玩家（0 号位）先手。");
            if (!state.Players[0].Hand.Any(c => c.Type == CardType.President) || !state.Players[0].Hand.Any(c => c.Type == CardType.TopStudent))
                throw new Exception("教学关玩家手牌必须包含【学生会长】与【优等生】。");
            if (!state.Players[TutorialScenarioBuilder.PrisonerHolderSeatId].Hand.Any(c => c.Type == CardType.Prisoner))
                throw new Exception("教学关 1 号位苏砚应持有【犯人】以配合第 1 课查凶演示。");

            // 校验 24 张牌分布与官方 4 人局完全一致
            var expected = MatchRulePreset.FourPlayer.DeckTypes.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
            var actual = state.Players.SelectMany(p => p.Hand).Select(c => c.Type).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
            if (actual.Values.Sum() != 24 || expected.Count != actual.Count || expected.Any(kv => !actual.TryGetValue(kv.Key, out int c) || c != kv.Value))
                throw new Exception("教学关发牌分布必须严格符合 4 人局官方 24 张牌库。");

            // 验证通过 GameRulesEngine.StartCustomMatch 可完整跑通至终局且无异常
            var agents = new IPlayerAgent[4];
            for (int s = 0; s < 4; s++)
            {
                var p = AIPersonalityProfile.CreateForAvatar(state.Players[s].AvatarId, s == 0 ? AIPersonality.SteadyHarmonizer : state.Players[s].Personality);
                agents[s] = new MemoryAIPlayerAgent(s, p);
            }
            var engine = new GameRulesEngine();
            engine.StartCustomMatch(state, knowledge, agents, TutorialScenarioBuilder.TutorialSeed, autoRunFirstTurn: true);
            if (engine.State.Phase != GamePhase.Endgame || engine.LastEndgameResult == null)
                throw new Exception("教学关牌局未能正常推进至终局结算。");
        }

        private static void TutorialGuideSession_ValidatesStepsAdvancesAndAllowsSkip()
        {
            TutorialScenarioBuilder.CreateTutorialState(out var state, out _);
            var guide = new TutorialGuideSession();
            if (guide.Stage != TutorialStage.RuleBriefing || guide.TotalBriefingSlides != 5)
                throw new Exception("教学会话初始应处于 5 条官方规则逐条导览阶段。");

            if (guide.ValidateHumanAction(state, 0, CardType.TopStudent, PlayActionType.FaceUpSkill, out _))
                throw new Exception("规则导览尚未读完前不应放行出牌。");

            // 校验逐条翻页（前进、后退、翻至末尾自动进入实操①）
            if (!guide.NextBriefingSlide() || guide.BriefingSlideIndex != 1)
                throw new Exception("NextBriefingSlide 应前进至第 2 条规则。");
            if (!guide.PrevBriefingSlide() || guide.BriefingSlideIndex != 0)
                throw new Exception("PrevBriefingSlide 应退回第 1 条规则。");

            for (int i = 0; i < 4; i++) guide.NextBriefingSlide();
            if (guide.BriefingSlideIndex != 4 || guide.Stage != TutorialStage.RuleBriefing)
                throw new Exception("翻至第 5 条时仍应停留于最后一条规则。");
            guide.NextBriefingSlide();
            if (guide.Stage != TutorialStage.PracticeFaceUpSkill)
                throw new Exception("读完第 5 条后应进入实战①（正面技能）。");

            if (guide.ValidateHumanAction(state, 0, CardType.President, PlayActionType.Preservation, out string fb1) || string.IsNullOrEmpty(fb1))
                throw new Exception("实战①误投调和区应被拦截并返回中文引导文案。");

            if (!guide.ValidateHumanAction(state, 0, CardType.TopStudent, PlayActionType.FaceUpSkill, out _))
                throw new Exception("实战①正面打出【优等生】应通过校验。");
            guide.NotifyHumanActionCommitted(PlayActionType.FaceUpSkill);
            if (guide.Stage != TutorialStage.ExplainTopStudentReveal || !guide.GetMidExplanationSlide().HasValue)
                throw new Exception("实战①完成后应进入查凶结果解读卡片。");

            guide.AcknowledgeMidExplanation();
            if (guide.Stage != TutorialStage.PracticePreservation)
                throw new Exception("阅读完查凶解读后应推进至实战②（注入调和区）。");

            if (guide.ValidateHumanAction(state, 0, CardType.Monitor, PlayActionType.FaceUpSkill, out _))
                throw new Exception("实战②应要求注入调和区。");
            if (!guide.ValidateHumanAction(state, 0, CardType.President, PlayActionType.Preservation, out _))
                throw new Exception("实战②注入调和区应通过校验。");
            guide.NotifyHumanActionCommitted(PlayActionType.Preservation);
            if (guide.Stage != TutorialStage.PracticeDoubt)
                throw new Exception("实战②完成后应推进至实战③（盖章怀疑）。");

            if (!guide.ValidateHumanAction(state, 0, CardType.Discipline, PlayActionType.Doubt, out _))
                throw new Exception("实战③盖章怀疑应通过校验。");
            guide.NotifyHumanActionCommitted(PlayActionType.Doubt);
            if (guide.Stage != TutorialStage.ExplainEndgameLock || !guide.GetMidExplanationSlide().HasValue)
                throw new Exception("实战③完成后应弹出底牌锁定与感染者收官解读卡。");

            guide.AcknowledgeMidExplanation();
            if (guide.Stage != TutorialStage.FreePlayToEndgame || !guide.FreeModeUnlocked)
                throw new Exception("阅读完收官解读后应解锁自由收官模式。");

            // 额外校验：任意教学步骤均可一键跳过指引进入自由模式
            var guideSkip = new TutorialGuideSession();
            guideSkip.BeginLessons();
            guideSkip.SkipToFreePlay();
            if (!guideSkip.FreeModeUnlocked || !guideSkip.ValidateHumanAction(state, 0, CardType.Book, PlayActionType.Doubt, out _))
                throw new Exception("SkipToFreePlay 后应允许任意合法操作。");
        }
    }
}
