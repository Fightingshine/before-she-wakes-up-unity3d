using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    public enum TutorialStage
    {
        Welcome = 0,
        PracticeFaceUpSkill = 1,
        PracticePreservation = 2,
        PracticeDoubt = 3,
        FreePlayToEndgame = 4,
        Completed = 5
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

        public TutorialStepPrompt(
            TutorialStage stage,
            string stepBadge,
            string title,
            string instruction,
            string tip,
            CardType? recommendedCard = null,
            PlayActionType? requiredAction = null)
        {
            Stage = stage;
            StepBadge = stepBadge;
            Title = title;
            Instruction = instruction;
            Tip = tip;
            RecommendedCard = recommendedCard;
            RequiredAction = requiredAction;
        }
    }

    /// <summary>
    /// 可交互 3D「新手教学关」纯 C# 剧本与步骤状态机：
    /// 使用严格符合官方 4 人局 24 张牌库的固定开局发牌，确保玩家（1 号位林浅）持【学生会长】先手，
    /// 并依次亲手完成【正面技能查凶】→【注入调和区】→【盖章怀疑】→【收官锁定与 1→5 终局结案】。
    /// </summary>
    public static class TutorialScenarioBuilder
    {
        public const int TutorialSeed = 20261126;
        public const int HumanSeatId = 0;
        public const int PrisonerHolderSeatId = 1;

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

            state.AddLog("【新手教学关】欢迎来到圣莉莉旧校舍深夜自习室！你持有【学生会长】，获得本局先手。");
        }
    }

    /// <summary>
    /// 教学关步骤状态机：校验玩家当前回合操作是否契合本课目标，并支持随时跳过指引进入自由收官。
    /// </summary>
    public sealed class TutorialGuideSession
    {
        public TutorialStage Stage { get; private set; } = TutorialStage.Welcome;
        public bool FreeModeUnlocked { get; private set; }

        public bool IsActionGuided =>
            !FreeModeUnlocked && (Stage == TutorialStage.PracticeFaceUpSkill
                || Stage == TutorialStage.PracticePreservation
                || Stage == TutorialStage.PracticeDoubt);

        public void BeginLessons()
        {
            if (Stage == TutorialStage.Welcome)
            {
                Stage = TutorialStage.PracticeFaceUpSkill;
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
            if (FreeModeUnlocked || state == null) return true;

            var hand = state.Players[humanSeat].Hand;
            switch (Stage)
            {
                case TutorialStage.Welcome:
                    guidanceFeedback = "请先点击教学欢迎卡上的「开始实战教学」进入第 1 课。";
                    return false;

                case TutorialStage.PracticeFaceUpSkill:
                {
                    bool hasTopStudent = HasCard(hand, CardType.TopStudent);
                    if (hasTopStudent && (selectedCard != CardType.TopStudent || action != PlayActionType.FaceUpSkill))
                    {
                        guidanceFeedback = "第 1 课练习【正面技能】：请选中手牌中的【优等生】，点击左侧「正面打出」秘密查凶！";
                        return false;
                    }
                    if (!hasTopStudent && action != PlayActionType.FaceUpSkill)
                    {
                        guidanceFeedback = "第 1 课练习【正面技能】：请任选一张非【犯人】手牌，点击「正面打出」。";
                        return false;
                    }
                    return true;
                }

                case TutorialStage.PracticePreservation:
                    if (action != PlayActionType.Preservation)
                    {
                        guidanceFeedback = "第 2 课练习【注入调和区】：请选中一张高点数手牌（推荐【学生会长】3点或【班长】2点），点击中间「注入调和区」！";
                        return false;
                    }
                    return true;

                case TutorialStage.PracticeDoubt:
                    if (action != PlayActionType.Doubt)
                    {
                        guidanceFeedback = "第 3 课练习【盖章怀疑】：请选中一张手牌，点击右侧「盖章怀疑」，再点击画面中的嫌疑对手！";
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
                Stage = TutorialStage.PracticePreservation;
            }
            else if (Stage == TutorialStage.PracticePreservation && action == PlayActionType.Preservation)
            {
                Stage = TutorialStage.PracticeDoubt;
            }
            else if (Stage == TutorialStage.PracticeDoubt && action == PlayActionType.Doubt)
            {
                Stage = TutorialStage.FreePlayToEndgame;
                FreeModeUnlocked = true;
            }
        }

        public TutorialStepPrompt GetCurrentPrompt(GameState state, int humanSeat)
        {
            switch (Stage)
            {
                case TutorialStage.Welcome:
                    return new TutorialStepPrompt(
                        TutorialStage.Welcome,
                        "新手教学 · 序章",
                        "欢迎来到圣莉莉旧校舍",
                        "深夜实验台上，「冰冷的她」即将苏醒。你与 3 位同学每人持有 6 张身份牌，每回合打出一张；最终剩下的 1 张底牌就是你的真实身份。",
                        "顶部针筒显示剩余步数与调和目标（≥ 8 点），点击下方按钮开始 3 步核心实操！");

                case TutorialStage.PracticeFaceUpSkill:
                {
                    bool hasTop = state != null && HasCard(state.Players[humanSeat].Hand, CardType.TopStudent);
                    return new TutorialStepPrompt(
                        TutorialStage.PracticeFaceUpSkill,
                        "第 1 / 4 课 · 正面技能",
                        hasTop ? "打出【优等生】秘密查凶" : "正面打出角色发动技能",
                        hasTop
                            ? "点击下方手牌中的【优等生】（手掌 2 点），再点击「正面打出」，私密查明谁手里握着【犯人】！"
                            : "点击下方任意一张非【犯人】手牌，再点击「正面打出」发动其正面技能。",
                        "提示：把鼠标悬停在任意卡牌上可在右侧放大阅读完整技能；【外星人】也可能在查凶时伪装回应。",
                        hasTop ? CardType.TopStudent : (CardType?)null,
                        PlayActionType.FaceUpSkill);
                }

                case TutorialStage.PracticePreservation:
                {
                    CardType? rec = null;
                    if (state != null)
                    {
                        var hand = state.Players[humanSeat].Hand;
                        if (HasCard(hand, CardType.President)) rec = CardType.President;
                        else if (HasCard(hand, CardType.Monitor)) rec = CardType.Monitor;
                    }
                    return new TutorialStepPrompt(
                        TutorialStage.PracticePreservation,
                        "第 2 / 4 课 · 中央调和区",
                        "暗扣高点数牌注入调和区",
                        "选中高点数学生牌（推荐【学生会长】3点或【班长】2点），点击中间「注入调和区」暗扣到桌心。",
                        "规则：终局时调和区手掌点数总和 ≥ 8 点即为「调和成功」；只有调和成功，学生阵营才可能获胜！",
                        rec,
                        PlayActionType.Preservation);
                }

                case TutorialStage.PracticeDoubt:
                    return new TutorialStepPrompt(
                        TutorialStage.PracticeDoubt,
                        "第 3 / 4 课 · 怀疑与监禁",
                        "盖章怀疑指控嫌疑人",
                        "选中任意一张手牌，点击右侧「盖章怀疑」，再直接点击画面中的嫌疑人（如刚查出异常的【苏砚】）！",
                        "规则：终局怀疑点数最高者将被监禁（局部平票一并监禁，全员同分无人监禁）。必须监禁【犯人】才能阻止犯人逃脱！",
                        null,
                        PlayActionType.Doubt);

                case TutorialStage.FreePlayToEndgame:
                    return new TutorialStepPrompt(
                        TutorialStage.FreePlayToEndgame,
                        "第 4 / 4 课 · 自由收官",
                        "亲手留住底牌，迎接终局裁决",
                        "所有核心操作均已掌握！接下来自由打完剩余回合：手牌仅剩 1 张时自动锁定成为你的终局身份，留心保护好自己的学生底牌！",
                        "牢记 1 → 5 优先判定：外星人被监禁 > 感染者(调和失败) > 犯人未被监禁 > 学生(调和成功) > 归宅部。");

                default:
                    return new TutorialStepPrompt(
                        TutorialStage.Completed,
                        "教学通关",
                        "恭喜完成圣莉莉旧校舍新手教学",
                        "你已经完整掌握正面技能、调和区控点、怀疑监禁与 1 → 5 优先判定链！",
                        "现在可以返回主菜单开启 3~6 人正式牌局，或邀请好友局域网同桌推理。");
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
