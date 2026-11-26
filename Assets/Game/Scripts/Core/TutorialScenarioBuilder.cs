using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    public enum TutorialStage
    {
        RuleBriefing = 0,
        PracticeFaceUpSkill = 1,
        ExplainTopStudentReveal = 2,
        PracticePreservation = 3,
        PracticeDoubt = 4,
        ExplainEndgameLock = 5,
        FreePlayToEndgame = 6,
        Completed = 7
    }

    /// <summary>
    /// 逐条讲解官方规则的单页卡片数据结构（每条聚焦 1 个核心规则点，配范例卡面与 3D 桌面高光联动）。
    /// </summary>
    public readonly struct TutorialRuleSlide
    {
        public readonly string StepBadge;
        public readonly string Title;
        public readonly string Subtitle;
        public readonly string Body;
        public readonly string HighlightNote;
        public readonly CardType? SampleCardA;
        public readonly CardType? SampleCardB;
        /// <summary>0=无高光, 1=正面区光圈, 2=中央调和区光圈</summary>
        public readonly int TableHighlightZone;

        public TutorialRuleSlide(
            string stepBadge,
            string title,
            string subtitle,
            string body,
            string highlightNote,
            CardType? sampleCardA = null,
            CardType? sampleCardB = null,
            int tableHighlightZone = 0)
        {
            StepBadge = stepBadge;
            Title = title;
            Subtitle = subtitle;
            Body = body;
            HighlightNote = highlightNote;
            SampleCardA = sampleCardA;
            SampleCardB = sampleCardB;
            TableHighlightZone = tableHighlightZone;
        }
    }

    public readonly struct TutorialStepPrompt
    {
        public readonly TutorialStage Stage;
        public readonly string StepBadge;
        public readonly string Title;
        public readonly string Instruction;
        public readonly string Tip;
        public readonly CardType? RecommendedCard;
        public readonly PlayActionType? RequiredAction;
        /// <summary>0=无高光, 1=正面区光圈, 2=中央调和区光圈, 3=高亮所有对手人物</summary>
        public readonly int TableHighlightZone;

        public TutorialStepPrompt(
            TutorialStage stage,
            string stepBadge,
            string title,
            string instruction,
            string tip,
            CardType? recommendedCard = null,
            PlayActionType? requiredAction = null,
            int tableHighlightZone = 0)
        {
            Stage = stage;
            StepBadge = stepBadge;
            Title = title;
            Instruction = instruction;
            Tip = tip;
            RecommendedCard = recommendedCard;
            RequiredAction = requiredAction;
            TableHighlightZone = tableHighlightZone;
        }
    }

    /// <summary>
    /// 《冰冷的她醒来之前 · Embalming Girl》官方规则与背景文案中心 + 可交互 3D「新手教学关」固定剧本与状态机。
    /// 遵循原版官方背景（未知病毒席卷全球 → 圣莉莉女子学院旧校舍避难 → 同伴次日离奇死亡 → 防腐调和与揪出犯人）
    /// 与官方 4 人局 24 张牌库规则，先逐条讲清 5 条核心规则，再分步实操并在关键动作后即时解读结果。
    /// </summary>
    public static class TutorialScenarioBuilder
    {
        public const int TutorialSeed = 20261126;
        public const int HumanSeatId = 0;
        public const int PrisonerHolderSeatId = 1;

        public static readonly TutorialRuleSlide[] OfficialRuleSlides =
        {
            new TutorialRuleSlide(
                stepBadge: "官方规则导览 · 第 1 / 5 条",
                title: "官方故事背景 ·《冰冷的她醒来之前》",
                subtitle: "Embalming Girl · 圣莉莉女子学院旧校舍",
                body:
                    "　　使感染者突然狂暴化的<b>未知病毒</b>席卷全球，世界随之剧变。暴徒汹涌闯入<b>圣莉莉女子学院</b>，惊恐的学生们纷纷逃往荒废的<b>旧校舍</b>避难。\n" +
                    "　　虽然「那些家伙」暂时没有发现这里，少女们却只能在不安与死寂中屏住呼吸熬过一天。然而当第二天天亮后，众人赫然发现——<b>同伴中的一个人离奇死亡了</b>。\n" +
                    "　　不知救援何时会到来，更无法放任遗体发生异变。大家必须利用校内有限资源对遗体进行<b>防腐调和（Embalming）</b>，同时揪出潜藏在身边的冷酷<b>犯人</b>！",
                highlightNote: "你将作为小队领队向手下角色下达指令（打出手牌），在「冰冷的她醒来之前」完成调和并锁定真凶。",
                sampleCardA: CardType.President,
                sampleCardB: CardType.Prisoner,
                tableHighlightZone: 2),

            new TutorialRuleSlide(
                stepBadge: "官方规则导览 · 第 2 / 5 条",
                title: "最核心机制：一牌多用 & 最后 1 张底牌 = 真实身份",
                subtitle: "全游无淘汰制 · 身份会随手牌流动随时反转",
                body:
                    "· <b>每人开局手牌</b>：4 人标准局共 24 张牌，每人起手 <b>6 张</b>（全游无提前淘汰，所有人都会玩到终局）。\n" +
                    "· <b>底牌定真身</b>：你的最终阵营<b>不是开局固定的</b>，而是由游戏结束时<b>留在手里的最后 1 张手牌</b>决定！你中途打出去的牌并不代表你的最终身份。\n" +
                    "· <b>动态博弈</b>：因为技能可以互相换牌、抽牌、传牌，上一回合你还是好学生，下一回合也可能被迫接过烫手的【犯人】——所以全程都要边推理边经营自己的最后 1 张底牌！",
                highlightNote: "记住一句话：前 5 张牌用来「收集线索、做高调和、控怀疑票」，第 6 张（最后剩下的 1 张）决定你站哪一边赢！",
                sampleCardA: CardType.TopStudent,
                sampleCardB: CardType.HomeGoer,
                tableHighlightZone: 0),

            new TutorialRuleSlide(
                stepBadge: "官方规则导览 · 第 3 / 5 条",
                title: "3 秒看懂每张卡牌上的 3 个关键信息",
                subtitle: "悬停任意 3D 卡牌，右侧随时可放大阅读完整说明",
                body:
                    "1. <b>左上角【手掌点数】</b>（范围 <b>-1 ~ 3 点</b>）：把牌背面扣进「中央调和区」或对手的「怀疑区」时，终局都按这个手掌数字累加总分！\n" +
                    "2. <b>中间【正面技能】</b>：当你选择「正面打出」这张牌时立即触发的能力（如查凶、看手牌、看调和区、换牌、传牌、拿牌等）。\n" +
                    "3. <b>底部【优先顺序 1~5 与胜利条件】</b>：如果这张牌最终留在了你手里成为底牌，你就归属这一档，按优先顺序 1 → 5 结算胜负！",
                highlightNote: "看右侧示例：【学生会长】手掌高达 3 点、优先 4（学生阵营）；【外星人】手掌是 -1 点、优先 1（被监禁即截胡独胜）！",
                sampleCardA: CardType.President,
                sampleCardB: CardType.Alien,
                tableHighlightZone: 0),

            new TutorialRuleSlide(
                stepBadge: "官方规则导览 · 第 4 / 5 条",
                title: "轮到你时怎么出牌？—— 回合「三选一」与【犯人】铁律",
                subtitle: "持有【学生会长】者先手，之后按顺时针轮流行动",
                body:
                    "轮到你的回合时，点击下方 1 张<b>非【犯人】</b>手牌，从以下三种行动中任选其一：\n" +
                    "· <color=#7CC4D4><b>① 正面打出（发动能力）</b></color>：亮明放到自己面前正面区，立刻执行该卡牌技能；\n" +
                    "· <color=#7BE09C><b>② 注入调和区（背面暗扣）</b></color>：扣到桌中央的「她」身上，悄悄累加终局调和点数；\n" +
                    "· <color=#F0867E><b>③ 盖章怀疑（背面暗扣）</b></color>：扣到某位其他玩家面前，悄悄拉高对方的终局怀疑点数！\n" +
                    "<b>【铁律】</b>：<b>【犯人】无论正反面都绝对禁止主动打出</b>，只能借【班长】【大小姐】【新闻部】【归宅部】的移牌技能暗中转手！",
                highlightNote: "顶部防腐针筒显示「全员还剩多少步进入终局」与「调和区当前牌数」。本局你手握【学生会长】，由你先手！",
                sampleCardA: CardType.Monitor,
                sampleCardB: CardType.Prisoner,
                tableHighlightZone: 1),

            new TutorialRuleSlide(
                stepBadge: "官方规则导览 · 第 5 / 5 条",
                title: "终局怎么算谁赢？—— 双指标 + 1 → 5 优先顺序",
                subtitle: "当全员手牌均只剩 1 张底牌时，「她」苏醒并立即结算",
                body:
                    "<b>第一步 · 算两项终局指标</b>：\n" +
                    "· <b>调和成败</b>：翻开中央调和区全部暗牌求手掌点数之和；达到阈值（4 人局 <b>≥ 8 点</b>）为「调和成功」，否则「调和失败」。\n" +
                    "· <b>监禁归属</b>：翻开每人面前怀疑牌求和（<b>负分按 0 计</b>）；最高者被监禁，局部平票一并监禁；<b>仅全员同分时无人监禁</b>。\n" +
                    "<b>第二步 · 亮出最终底牌，按 1 → 5 顺序命中即停</b>（前档赢了后档直接判负）：\n" +
                    "<color=#C9A8F0>优先 1【外星人】</color>被监禁独胜  ＞  <color=#84D9A2>优先 2【感染者】</color>调和失败独胜  ＞  <color=#F08A82>优先 3【犯人&共犯】</color>犯人未被监禁同胜  ＞  <color=#88CBE0>优先 4【学生阵营】</color>调和成功同胜  ＞  <color=#E6C988>优先 5【归宅部】</color>前四档皆未胜时胜出！",
                highlightNote: "读完这 5 条，你已经掌握官方核心规则！点击下方按钮，立即在真实 3D 牌桌上亲手演练 3 步核心操作！",
                sampleCardA: CardType.InfectedPerson,
                sampleCardB: CardType.Accomplice,
                tableHighlightZone: 2)
        };

        public static void CreateTutorialState(out GameState state, out PlayerKnowledgeTracker knowledge)
        {
            var preset = MatchRulePreset.FourPlayer;
            state = GameState.CreateEmpty(preset.DefaultPreservationThreshold, preset.MaxTurnLimit, preset.PlayerCount);
            state.MatchSeed = TutorialSeed;
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = HumanSeatId;
            state.TurnCount = 0;

            (string avatarId, string name, bool isHuman, AIPersonality personality, CardType[] hand)[] seats =
            {
                (
                    "lin-qian", "林浅", true, AIPersonality.Human,
                    new[]
                    {
                        CardType.President,
                        CardType.TopStudent,
                        CardType.Monitor,
                        CardType.Discipline,
                        CardType.Book,
                        CardType.HealthCare
                    }
                ),
                (
                    "su-yan", "苏砚", false, AIPersonality.AggressiveSuspector,
                    new[]
                    {
                        CardType.Prisoner,
                        CardType.YoungLady,
                        CardType.News,
                        CardType.Discipline,
                        CardType.Monitor,
                        CardType.HomeGoer
                    }
                ),
                (
                    "xia-mi", "夏弥", false, AIPersonality.CunningDisruptor,
                    new[]
                    {
                        CardType.InfectedPerson,
                        CardType.YoungLady,
                        CardType.News,
                        CardType.Book,
                        CardType.HealthCare,
                        CardType.HomeGoer
                    }
                ),
                (
                    "alicia", "艾莉西亚", false, AIPersonality.SteadyHarmonizer,
                    new[]
                    {
                        CardType.Alien,
                        CardType.Accomplice,
                        CardType.TopStudent,
                        CardType.YoungLady,
                        CardType.News,
                        CardType.Discipline
                    }
                )
            };

            knowledge = new PlayerKnowledgeTracker(preset.PlayerCount);
            int nextInstanceId = 1;
            for (int s = 0; s < seats.Length; s++)
            {
                var def = seats[s];
                var seat = state.Players[s];
                seat.SeatName = def.name;
                seat.AvatarId = def.avatarId;
                seat.IsHuman = def.isHuman;
                seat.Personality = def.personality;
                seat.Hand.Clear();

                for (int c = 0; c < def.hand.Length; c++)
                {
                    var card = CardInstance.Create(nextInstanceId++, def.hand[c]);
                    card.Zone = CardZone.Hand;
                    card.OwnerPlayerId = s;
                    card.IsFaceUp = false;
                    seat.Hand.Add(card);
                    knowledge.ObserveCard(s, card);
                }
            }

            state.AddLog("【新手教学关】圣莉莉女子学院旧校舍 · 4 人标准局（24 张牌，调和目标 ≥ 8 点）。你持有【学生会长】先手。");
        }
    }

    /// <summary>
    /// 逐条教学关步骤状态机：
    /// 5 页官方规则逐条精讲（支持上一条/下一条翻阅）→ 实操①正面打出【优等生】→ 即时解读查凶与外星人伪装 →
    /// 实操②注入中央调和区 → 实操③盖章怀疑指控嫌疑人 → 讲解底牌锁定与感染者特例 → 自由收官至终局结案！
    /// </summary>
    public sealed class TutorialGuideSession
    {
        public TutorialStage Stage { get; private set; } = TutorialStage.RuleBriefing;
        public int BriefingSlideIndex { get; private set; }
        public int TotalBriefingSlides => TutorialScenarioBuilder.OfficialRuleSlides.Length;
        public bool FreeModeUnlocked { get; private set; }
        public bool IsWaitingMidExplanation =>
            Stage == TutorialStage.RuleBriefing
            || Stage == TutorialStage.ExplainTopStudentReveal
            || Stage == TutorialStage.ExplainEndgameLock;

        public bool IsActionGuided =>
            !FreeModeUnlocked && (Stage == TutorialStage.PracticeFaceUpSkill
                || Stage == TutorialStage.PracticePreservation
                || Stage == TutorialStage.PracticeDoubt);

        public TutorialRuleSlide CurrentBriefingSlide =>
            TutorialScenarioBuilder.OfficialRuleSlides[Math.Max(0, Math.Min(BriefingSlideIndex, TotalBriefingSlides - 1))];

        public bool NextBriefingSlide()
        {
            if (Stage != TutorialStage.RuleBriefing) return false;
            if (BriefingSlideIndex < TotalBriefingSlides - 1)
            {
                BriefingSlideIndex++;
                return true;
            }
            BeginLessons();
            return false;
        }

        public bool PrevBriefingSlide()
        {
            if (Stage != TutorialStage.RuleBriefing || BriefingSlideIndex <= 0) return false;
            BriefingSlideIndex--;
            return true;
        }

        public void BeginLessons()
        {
            if (Stage == TutorialStage.RuleBriefing)
            {
                Stage = TutorialStage.PracticeFaceUpSkill;
            }
        }

        public void AcknowledgeMidExplanation()
        {
            if (Stage == TutorialStage.ExplainTopStudentReveal)
            {
                Stage = TutorialStage.PracticePreservation;
            }
            else if (Stage == TutorialStage.ExplainEndgameLock)
            {
                Stage = TutorialStage.FreePlayToEndgame;
                FreeModeUnlocked = true;
            }
        }

        public void SkipToFreePlay()
        {
            FreeModeUnlocked = true;
            if (Stage != TutorialStage.Completed)
            {
                Stage = TutorialStage.FreePlayToEndgame;
            }
        }

        public void MarkMatchCompleted()
        {
            Stage = TutorialStage.Completed;
        }

        public bool ValidateHumanAction(
            GameState state,
            int humanSeat,
            CardType selectedCard,
            PlayActionType action,
            out string guidanceFeedback)
        {
            guidanceFeedback = null;
            if (IsWaitingMidExplanation)
            {
                guidanceFeedback = "请先阅读完当前规则说明卡片并点击「继续」。";
                return false;
            }
            if (FreeModeUnlocked || state == null) return true;

            var hand = state.Players[humanSeat].Hand;
            switch (Stage)
            {
                case TutorialStage.PracticeFaceUpSkill:
                {
                    bool hasTopStudent = HasCard(hand, CardType.TopStudent);
                    if (hasTopStudent && (selectedCard != CardType.TopStudent || action != PlayActionType.FaceUpSkill))
                    {
                        guidanceFeedback = "实战①练习【正面打出】：请点击手牌中的【优等生】（手掌 2 点），再点左侧「正面打出」秘密查凶！";
                        return false;
                    }
                    if (!hasTopStudent && action != PlayActionType.FaceUpSkill)
                    {
                        guidanceFeedback = "实战①练习【正面打出】：请任选 1 张非【犯人】手牌，点击左侧「正面打出」。";
                        return false;
                    }
                    return true;
                }

                case TutorialStage.PracticePreservation:
                    if (action != PlayActionType.Preservation)
                    {
                        guidanceFeedback = "实战②练习【背面调和】：请选中高点数手牌（推荐【学生会长】3点或【班长】2点），点中间「注入调和区」！";
                        return false;
                    }
                    return true;

                case TutorialStage.PracticeDoubt:
                    if (action != PlayActionType.Doubt)
                    {
                        guidanceFeedback = "实战③练习【背面怀疑】：请选 1 张手牌，点右侧「盖章怀疑」，再点击画面中你要指控的对手！";
                        return false;
                    }
                    return true;

                default:
                    return true;
            }
        }

        public void NotifyHumanActionCommitted(PlayActionType action)
        {
            if (FreeModeUnlocked) return;
            if (Stage == TutorialStage.PracticeFaceUpSkill && action == PlayActionType.FaceUpSkill)
            {
                Stage = TutorialStage.ExplainTopStudentReveal;
            }
            else if (Stage == TutorialStage.PracticePreservation && action == PlayActionType.Preservation)
            {
                Stage = TutorialStage.PracticeDoubt;
            }
            else if (Stage == TutorialStage.PracticeDoubt && action == PlayActionType.Doubt)
            {
                Stage = TutorialStage.ExplainEndgameLock;
            }
        }

        public TutorialRuleSlide? GetMidExplanationSlide()
        {
            if (Stage == TutorialStage.ExplainTopStudentReveal)
            {
                return new TutorialRuleSlide(
                    stepBadge: "实战解读 · 刚才发生了什么？",
                    title: "【优等生】秘密查凶 &【外星人】伪装机制",
                    subtitle: "第一步实操已完成！记下刚拿到的私密线索",
                    body:
                        "1. <b>为什么刚才会弹出「秘密回应」名单？</b>\n" +
                        "   正面打出【优等生】后，除你之外持有<b>【犯人】</b>的玩家必须秘密回应——所以刚作出回应的同学（如<b>苏砚</b>）手里大概率握着【犯人】！\n" +
                        "2. <b>为什么要提防【外星人】演戏？</b>\n" +
                        "   官方规则中，持有<b>【外星人】</b>的玩家被查凶时也可以「伪装成犯人回应」来骗大家给她投怀疑票；因为【外星人】只要被监禁就会<b>优先 1 截胡独胜</b>！\n" +
                        "3. <b>线索会记在哪里？</b>\n" +
                        "   所有公开出牌都会记录在左下角《调查手账》，接下来先观察三位同学的回合行动吧！",
                    highlightNote: "下一回合轮到你时，我们将演练第二步核心行动：【背面注入中央调和区】。",
                    sampleCardA: CardType.TopStudent,
                    sampleCardB: CardType.Alien,
                    tableHighlightZone: 0);
            }

            if (Stage == TutorialStage.ExplainEndgameLock)
            {
                return new TutorialRuleSlide(
                    stepBadge: "收官必读 · 最后两条官方特例",
                    title: "1 张底牌锁定 &【感染者】延迟回手",
                    subtitle: "全部三大行动已实操完毕！接下来自由打完终局",
                    body:
                        "1. <b>只剩 1 张手牌 = 自动锁定底牌</b>：\n" +
                        "   当你或其他玩家手牌减至 <b>1 张</b>时，该玩家立刻锁定最终身份并跳过后续回合。已锁定者<b>免疫</b>【班长】【大小姐】【新闻部】的换牌/抽牌/传牌，但<b>仍会被扣怀疑牌，且可被【风纪委员】看穿底牌</b>！\n" +
                        "2. <b>【感染者】下回合才能触发</b>：\n" +
                        "   【感染者】正面打出后当回合不拿牌；若下回合轮到自己时仍在场（未被【保健委员】偷走）且未锁定，可从调和区拿 1 张暗牌回手。\n" +
                        "3. <b>现在开始自由收官！</b>\n" +
                        "   善用【风纪委员】【图书委员】【班长】等技能，确保调和 ≥ 8 点、监禁【犯人】、并护住你手里最后 1 张学生底牌吧！",
                    highlightNote: "随时可点击右上角「档案规则」查阅 13 张完整卡牌与 1 → 5 官方胜负顺序。",
                    sampleCardA: CardType.Discipline,
                    sampleCardB: CardType.InfectedPerson,
                    tableHighlightZone: 0);
            }

            return null;
        }

        public TutorialStepPrompt GetCurrentPrompt(GameState state, int humanSeat)
        {
            switch (Stage)
            {
                case TutorialStage.RuleBriefing:
                    return new TutorialStepPrompt(
                        TutorialStage.RuleBriefing,
                        $"规则精讲 · {BriefingSlideIndex + 1} / {TotalBriefingSlides}",
                        CurrentBriefingSlide.Title,
                        "请逐条阅读中央的官方规则讲解卡片，点击「下一条」继续。",
                        "全部 5 条规则讲完后将立刻进入 3D 牌桌实操演练。");

                case TutorialStage.PracticeFaceUpSkill:
                {
                    bool hasTop = state != null && HasCard(state.Players[humanSeat].Hand, CardType.TopStudent);
                    return new TutorialStepPrompt(
                        TutorialStage.PracticeFaceUpSkill,
                        "实战 ① / ③ · 正面发动技能",
                        hasTop ? "选中【优等生】→ 正面打出" : "正面打出 1 张角色牌",
                        hasTop
                            ? "点击下方手牌中的【优等生】（手掌 2 点），再点左侧「正面打出」，私密查明谁握着【犯人】！"
                            : "点击下方任意非【犯人】手牌，再点左侧「正面打出」体验角色技能。",
                        "小贴士：悬停任意手牌可在右侧放大看完整能力说明；【学生会长】正面无效果，适合留着扣入调和区拿 3 点高分。",
                        hasTop ? CardType.TopStudent : (CardType?)null,
                        PlayActionType.FaceUpSkill,
                        tableHighlightZone: 1);
                }

                case TutorialStage.ExplainTopStudentReveal:
                    return new TutorialStepPrompt(
                        TutorialStage.ExplainTopStudentReveal,
                        "实战解读 · 秘密查凶",
                        "查凶线索已记入你的私人记忆",
                        "请阅读中央的「实战解读」卡片，了解查凶与【外星人】伪装的关系。",
                        "点击卡片底部按钮继续观看三位同学的回合行动。");

                case TutorialStage.PracticePreservation:
                {
                    CardType? rec = null;
                    if (state != null)
                    {
                        var hand = state.Players[humanSeat].Hand;
                        if (HasCard(hand, CardType.President)) rec = CardType.President;
                        else if (HasCard(hand, CardType.Monitor)) rec = CardType.Monitor;
                    }
                    bool isMyTurn = state != null && state.CurrentTurnPlayerId == humanSeat;
                    return new TutorialStepPrompt(
                        TutorialStage.PracticePreservation,
                        "实战 ② / ③ · 注入调和区",
                        isMyTurn ? "扣入高点数学生牌推进调和" : "观察三位同学的回合行动…",
                        isMyTurn
                            ? "选中高点数牌（推荐【学生会长】3点或【班长】2点），点击中间「注入调和区」暗扣到桌中央的「她」身上！"
                            : "等待其他同学出牌（可看上方对白与桌心落牌）；轮到你时将演练「注入调和区」。",
                        "规则提醒：4 人局调和区总手掌点数 ≥ 8 点即「调和成功」；只有你自己和用过【图书委员】的人知道暗牌是几点！",
                        rec,
                        PlayActionType.Preservation,
                        tableHighlightZone: isMyTurn ? 2 : 0);
                }

                case TutorialStage.PracticeDoubt:
                {
                    bool isMyTurn = state != null && state.CurrentTurnPlayerId == humanSeat;
                    return new TutorialStepPrompt(
                        TutorialStage.PracticeDoubt,
                        "实战 ③ / ③ · 盖章怀疑指控",
                        isMyTurn ? "选中手牌 → 盖章怀疑 → 点嫌疑人" : "观察三位同学的回合行动…",
                        isMyTurn
                            ? "选 1 张正点数手牌，点右侧「盖章怀疑」，再直接点击 3D 画面中的嫌疑人（如刚回应查凶的【苏砚】）！"
                            : "等待对手出牌中……下一回合轮到你时，我们用刚才的查凶线索给嫌疑人扣上怀疑牌！",
                        "规则提醒：终局怀疑点数最高者被监禁（局部平票同监禁，全员同分无人监禁）。小心别误把【外星人】送进监禁！",
                        null,
                        PlayActionType.Doubt,
                        tableHighlightZone: isMyTurn ? 3 : 0);
                }

                case TutorialStage.ExplainEndgameLock:
                    return new TutorialStepPrompt(
                        TutorialStage.ExplainEndgameLock,
                        "收官必读 · 特殊规则",
                        "1 张底牌锁定与感染者机制",
                        "请阅读中央的收官规则提示卡片，随后自由打完本局体验完整终局结算。",
                        "记住：你手里最后剩下的 1 张牌决定你的最终胜负阵营！");

                case TutorialStage.FreePlayToEndgame:
                    return new TutorialStepPrompt(
                        TutorialStage.FreePlayToEndgame,
                        "自由收官 · 迎接终局",
                        "保护最后 1 张底牌，赢下本局！",
                        "全部官方规则与三大行动已解锁！自由出牌直至全员只剩 1 张底牌锁定，体验 1 → 5 优先顺序翻牌结案。",
                        "目标核对：① 调和 ≥ 8 点 ② 监禁【犯人】且别监禁【外星人】 ③ 自己最后留下学生底牌！随时可点右上「档案规则」复习。");

                default:
                    return new TutorialStepPrompt(
                        TutorialStage.Completed,
                        "教学通关",
                        "恭喜掌握《冰冷的她醒来之前》全部规则！",
                        "你已经完整体验官方规则、三大行动、私密推理、底牌锁定与 1 → 5 终局优先裁决。",
                        "现在可点「再开一局」重练教学，或返回主菜单开启 3~6 人正式牌局与局域网联机！");
            }
        }

        private static bool HasCard(List<CardInstance> hand, CardType type)
        {
            if (hand == null) return false;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Type == type) return true;
            }
            return false;
        }
    }
}
