using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class AIPersonalityProfile
    {
        public AIPersonality Personality;
        public string DisplayName;
        public string RoleTag;
        public float PreservationBias = 1.0f;
        public float DoubtBias = 1.0f;
        public float SkillBias = 1.0f;
        public float AlienBluffChance = 0.5f;
        public List<string> PreservationLines = new List<string>();
        public List<string> DoubtLines = new List<string>();
        public List<string> SkillLines = new List<string>();

        public static AIPersonalityProfile CreateDefault(AIPersonality personality)
        {
            switch (personality)
            {
                case AIPersonality.SteadyHarmonizer:
                    return new AIPersonalityProfile
                    {
                        Personality = AIPersonality.SteadyHarmonizer,
                        DisplayName = "林浅",
                        RoleTag = "稳健调和派",
                        PreservationBias = 1.45f,
                        DoubtBias = 0.85f,
                        SkillBias = 1.15f,
                        AlienBluffChance = 0.25f,
                        PreservationLines = new List<string>
                        {
                            "先稳住调和值，别被慌乱带偏节奏。",
                            "这张牌放进调和区最稳妥。",
                            "只要数值够 6，主动权就在我们手里。"
                        },
                        DoubtLines = new List<string>
                        {
                            "你的举动前后对不上，我不得不留个心眼。",
                            "抱歉，目前你的嫌疑最大。",
                            "按已公开的信息推算，这张怀疑只能给你。"
                        },
                        SkillLines = new List<string>
                        {
                            "信息太少了，先确认一下局面再决定。",
                            "冷静，先核实线索再下结论。",
                            "让我先看看暗处到底藏着什么。"
                        }
                    };

                case AIPersonality.AggressiveSuspector:
                    return new AIPersonalityProfile
                    {
                        Personality = AIPersonality.AggressiveSuspector,
                        DisplayName = "苏砚",
                        RoleTag = "激进怀疑派",
                        PreservationBias = 0.90f,
                        DoubtBias = 1.50f,
                        SkillBias = 1.25f,
                        AlienBluffChance = 0.45f,
                        PreservationLines = new List<string>
                        {
                            "勉强补一点调和，别拖我后腿。",
                            "先丢一张进调和区，但别以为我放松警惕了。",
                            "哼，先撑住局面再揪出那个人。"
                        },
                        DoubtLines = new List<string>
                        {
                            "别装了，刚才我就觉得你不对劲！",
                            "这张怀疑牌你接好，别想蒙混过关。",
                            "越想藏着掖着的人，越值得怀疑！"
                        },
                        SkillLines = new List<string>
                        {
                            "藏不住的，现在就把底细翻出来！",
                            "直接摊牌试试看，谁在撒谎一试便知。",
                            "我可没耐心等终局，先查个清楚！"
                        }
                    };

                case AIPersonality.CunningDisruptor:
                default:
                    return new AIPersonalityProfile
                    {
                        Personality = AIPersonality.CunningDisruptor,
                        DisplayName = "夏弥",
                        RoleTag = "狡猾搅局派",
                        PreservationBias = 0.85f,
                        DoubtBias = 1.10f,
                        SkillBias = 1.45f,
                        AlienBluffChance = 0.85f,
                        PreservationLines = new List<string>
                        {
                            "猜猜我放进去的是高分，还是零分呀？",
                            "帮大家加一点“惊喜”进调和区吧～",
                            "表面上配合一下，总没错的。"
                        },
                        DoubtLines = new List<string>
                        {
                            "哎呀，总得有人背一下锅嘛。",
                            "笑得最无辜的人，往往最危险哦。",
                            "送你一份小小的怀疑礼物～"
                        },
                        SkillLines = new List<string>
                        {
                            "局面太安静了，不如搅一搅水？",
                            "牌换来换去才有趣，不是吗？",
                            "让我看看，谁的计划要被打乱了～"
                        }
                    };
            }
        }
    }

    public sealed class MemoryAIPlayerAgent : IPlayerAgent
    {
        public int PlayerId { get; }
        public AIPersonalityProfile Profile { get; }
        public string LastReasoningHint { get; private set; } = "思考中…";

        private readonly Random _rng;

        public MemoryAIPlayerAgent(int playerId, AIPersonalityProfile profile, int seed = -1)
        {
            PlayerId = playerId;
            Profile = profile ?? AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            int actualSeed = seed >= 0 ? seed : (Environment.TickCount ^ (playerId * 997 + 31));
            _rng = new Random(actualSeed);
        }

        public void RequestTurnAction(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            Action<TurnActionChoice> onChosen)
        {
            var hand = state.Players[PlayerId].Hand;
            var intendedFaction = DecideIntendedFinalFaction(hand);
            int knownPresSum = EstimateKnownPreservationSum(state, knowledge);
            int needPres = Math.Max(0, state.PreservationThreshold - knownPresSum);
            int primeSuspect = PickMostSuspiciousOpponent(state, knowledge, intendedFaction);

            TurnActionChoice bestChoice = null;
            float bestScore = float.MinValue;

            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand[i];
                if (card.Type == CardType.Prisoner) continue;

                // 模拟保留剩余手牌中最像底牌的价值
                float keepPenalty = EvaluateKeepCardValue(card, intendedFaction, hand);

                // 1) 正面技能评分
                float skillScore = EvaluateFaceUpSkill(state, knowledge, card, intendedFaction, needPres) * Profile.SkillBias - keepPenalty;
                skillScore += (float)(_rng.NextDouble() * 0.35);
                if (skillScore > bestScore)
                {
                    bestScore = skillScore;
                    bestChoice = new TurnActionChoice
                    {
                        CardInstanceId = card.InstanceId,
                        ActionType = PlayActionType.FaceUpSkill,
                        DialogueLine = PickLine(Profile.SkillLines, "让我先发动技能确认局面。"),
                        ReasoningHint = $"意图：{FormatFactionGoal(intendedFaction)} | 发动【{card.DisplayName}】获取信息/调牌"
                    };
                }

                // 2) 扣置调和评分
                float presScore = EvaluatePreservationPlay(card, intendedFaction, needPres, state.PreservationZone.Count) * Profile.PreservationBias - keepPenalty;
                presScore += (float)(_rng.NextDouble() * 0.35);
                if (presScore > bestScore)
                {
                    bestScore = presScore;
                    bestChoice = new TurnActionChoice
                    {
                        CardInstanceId = card.InstanceId,
                        ActionType = PlayActionType.Preservation,
                        DialogueLine = PickLine(Profile.PreservationLines, "先向调和区投入一张牌。"),
                        ReasoningHint = $"意图：{FormatFactionGoal(intendedFaction)} | 已知调和≈{knownPresSum}/{state.PreservationThreshold}，投入({card.Value}点)"
                    };
                }

                // 3) 扣置怀疑评分
                if (primeSuspect >= 0)
                {
                    float doubtScore = EvaluateDoubtPlay(state, knowledge, card, primeSuspect, intendedFaction) * Profile.DoubtBias - keepPenalty;
                    doubtScore += (float)(_rng.NextDouble() * 0.35);
                    if (doubtScore > bestScore)
                    {
                        bestScore = doubtScore;
                        bestChoice = new TurnActionChoice
                        {
                            CardInstanceId = card.InstanceId,
                            ActionType = PlayActionType.Doubt,
                            TargetPlayerId = primeSuspect,
                            DialogueLine = PickLine(Profile.DoubtLines, "我对你的身份很怀疑。"),
                            ReasoningHint = $"意图：{FormatFactionGoal(intendedFaction)} | 向 {state.Players[primeSuspect].SeatName} 施加怀疑({card.Value}点)"
                        };
                    }
                }
            }

            if (bestChoice == null)
            {
                // 终极兜底
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i].Type != CardType.Prisoner)
                    {
                        bestChoice = new TurnActionChoice
                        {
                            CardInstanceId = hand[i].InstanceId,
                            ActionType = PlayActionType.Preservation,
                            DialogueLine = "先放一张进调和区。",
                            ReasoningHint = "保底调和出牌"
                        };
                        break;
                    }
                }
            }

            LastReasoningHint = bestChoice != null ? bestChoice.ReasoningHint : "跳过回合";
            onChosen(bestChoice);
        }

        public void RequestSelectTargetPlayer(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            string prompt,
            List<int> candidatePlayerIds,
            Action<int> onChosen)
        {
            var intended = DecideIntendedFinalFaction(state.Players[PlayerId].Hand);
            int bestTarget = candidatePlayerIds[0];
            float bestScore = float.MinValue;

            for (int i = 0; i < candidatePlayerIds.Count; i++)
            {
                int pid = candidatePlayerIds[i];
                float s = (float)_rng.NextDouble() * 0.5f;
                if (knowledge.DidPlayerRespondToTopStudent(PlayerId, pid)) s += 2.5f;
                if (state.Players[pid].Hand.Count >= 2) s += 0.6f;

                // 若自己是外星人且提示涉及共犯转移怀疑，优先把怀疑转给自己！
                if (intended == Faction.Alien && prompt.Contains("怀疑") && pid == PlayerId)
                {
                    s += 10.0f;
                }
                else if (prompt.Contains("怀疑") && pid == PlayerId)
                {
                    s -= 8.0f;
                }

                if (s > bestScore)
                {
                    bestScore = s;
                    bestTarget = pid;
                }
            }

            onChosen(bestTarget);
        }

        public void RequestSelectHandCard(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            string prompt,
            List<int> candidateCardIds,
            bool allowSkip,
            Action<int> onChosen)
        {
            var hand = state.Players[PlayerId].Hand;
            var intended = DecideIntendedFinalFaction(hand);

            // 优先把不想留作底牌（或者犯人甩给别人！）的牌传出去
            int bestCardId = candidateCardIds[0];
            float bestGiveScore = float.MinValue;

            for (int i = 0; i < candidateCardIds.Count; i++)
            {
                var card = state.Players[PlayerId].FindHandCard(candidateCardIds[i]);
                if (card == null) continue;

                float giveScore = 0f;
                if (card.Type == CardType.Prisoner)
                {
                    // 如果已经被重度怀疑，赶紧甩掉犯人！否则犯人也可留着赢
                    int myDoubtCount = state.Players[PlayerId].DoubtCards.Count;
                    giveScore += myDoubtCount >= 2 ? 4.5f : -1.0f;
                }
                else if (card.Faction == intended)
                {
                    giveScore -= 2.5f; // 想留着当最终底牌
                }
                else
                {
                    giveScore += 1.5f;
                }

                if (card.Type == CardType.Alien && intended != Faction.Alien)
                    giveScore += 2.0f;

                giveScore += (float)_rng.NextDouble() * 0.4f;
                if (giveScore > bestGiveScore)
                {
                    bestGiveScore = giveScore;
                    bestCardId = card.InstanceId;
                }
            }

            onChosen(bestCardId);
        }

        public void RequestSelectZoneCard(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            ZonePickContext context,
            bool allowSkip,
            Action<int> onChosen)
        {
            if (context.Options == null || context.Options.Count == 0)
            {
                onChosen(-1);
                return;
            }

            var hand = state.Players[PlayerId].Hand;
            var intended = DecideIntendedFinalFaction(hand);

            if (context.Kind == ZonePickKind.PreservationSlot)
            {
                // 感染者或归宅部：若是感染者想拉低中央调和值，优先拿已知高分牌！
                int bestId = context.Options[0].CardInstanceId;
                float bestScore = float.MinValue;

                for (int i = 0; i < context.Options.Count; i++)
                {
                    var opt = context.Options[i];
                    float s = (float)_rng.NextDouble() * 0.5f;
                    if (opt.KnownTypeForViewer.HasValue)
                    {
                        int val = CardSpec.Get(opt.KnownTypeForViewer.Value).Value;
                        if (intended == Faction.Infected)
                            s += val * 2.0f; // 感染者想偷走高分破坏调和！
                        else if (intended == Faction.Student)
                            s -= val * 1.5f; // 好人不想拿走高分牌
                    }
                    if (s > bestScore)
                    {
                        bestScore = s;
                        bestId = opt.CardInstanceId;
                    }
                }

                // 如果允许跳过且学生不想破坏调和区，有一定概率放弃
                if (allowSkip && intended == Faction.Student && _rng.NextDouble() < 0.45)
                {
                    onChosen(-1);
                    return;
                }

                onChosen(bestId);
                return;
            }

            if (context.Kind == ZonePickKind.AnyDoubtCard)
            {
                // 共犯转移怀疑牌：优先移走自己或犯人面前的高价值怀疑牌
                int bestId = context.Options[0].CardInstanceId;
                float bestScore = float.MinValue;
                for (int i = 0; i < context.Options.Count; i++)
                {
                    var opt = context.Options[i];
                    float s = (float)_rng.NextDouble() * 0.4f;
                    if (opt.OwnerPlayerId == PlayerId && intended != Faction.Alien) s += 3.5f;
                    if (opt.KnownTypeForViewer.HasValue)
                        s += CardSpec.Get(opt.KnownTypeForViewer.Value).Value * 1.0f;
                    if (s > bestScore)
                    {
                        bestScore = s;
                        bestId = opt.CardInstanceId;
                    }
                }
                onChosen(bestId);
                return;
            }

            // 保健委员拿正面牌：优先拿高数值或强信息牌（会长/优等生/班长/风纪/图书）
            int bestFaceUpId = context.Options[0].CardInstanceId;
            float bestVal = float.MinValue;
            for (int i = 0; i < context.Options.Count; i++)
            {
                var opt = context.Options[i];
                float s = (float)_rng.NextDouble() * 0.4f;
                if (opt.KnownTypeForViewer.HasValue)
                {
                    var spec = CardSpec.Get(opt.KnownTypeForViewer.Value);
                    s += spec.Value * 1.6f;
                    if (spec.Type == CardType.TopStudent || spec.Type == CardType.Discipline || spec.Type == CardType.Book)
                        s += 1.2f;
                }
                if (s > bestVal)
                {
                    bestVal = s;
                    bestFaceUpId = opt.CardInstanceId;
                }
            }
            onChosen(bestFaceUpId);
        }

        public void RequestAlienBluff(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            int topStudentUserId,
            Action<bool> onChosen)
        {
            double roll = _rng.NextDouble();
            bool wantBluff = roll < Profile.AlienBluffChance;
            onChosen(wantBluff);
        }

        public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged)
        {
            onAcknowledged();
        }

        private Faction DecideIntendedFinalFaction(List<CardInstance> hand)
        {
            bool hasPrisoner = false;
            bool hasAlien = false;
            bool hasInfected = false;
            bool hasAccomplice = false;
            bool hasStudent = false;
            bool hasHomeGoer = false;

            for (int i = 0; i < hand.Count; i++)
            {
                switch (hand[i].Faction)
                {
                    case Faction.Criminal: hasPrisoner = true; break;
                    case Faction.Alien: hasAlien = true; break;
                    case Faction.Infected: hasInfected = true; break;
                    case Faction.Accomplice: hasAccomplice = true; break;
                    case Faction.Student: hasStudent = true; break;
                    case Faction.HomeGoer: hasHomeGoer = true; break;
                }
            }

            // 如果手上有犯人（不能主动打出），优先按犯人线规划
            if (hasPrisoner) return Faction.Criminal;
            if (hasAlien && Profile.Personality == AIPersonality.CunningDisruptor) return Faction.Alien;
            if (hasInfected && hand.Count <= 2) return Faction.Infected;
            if (hasStudent) return Faction.Student;
            if (hasAccomplice) return Faction.Accomplice;
            if (hasInfected) return Faction.Infected;
            if (hasAlien) return Faction.Alien;
            return hasHomeGoer ? Faction.HomeGoer : Faction.Student;
        }

        private float EvaluateKeepCardValue(CardInstance card, Faction intended, List<CardInstance> hand)
        {
            if (card.Faction != intended) return 0f;

            // 统计手中还有几张同阵营牌；如果只剩这 1 张目标阵营牌，强烈保留当底牌！
            int sameFactionCount = 0;
            int minSameFactionValue = int.MaxValue;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Faction == intended)
                {
                    sameFactionCount++;
                    if (hand[i].Value < minSameFactionValue)
                        minSameFactionValue = hand[i].Value;
                }
            }

            if (sameFactionCount <= 1)
            {
                return hand.Count <= 2 ? 5.0f : 2.8f;
            }

            // 如果有多张同阵营牌（例如学生同时拿会长3和新闻部1），保留低分牌当底牌、把高分牌打出去！
            return card.Value == minSameFactionValue ? 1.2f : -0.6f;
        }

        private float EvaluateFaceUpSkill(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            CardInstance card,
            Faction intended,
            int needPres)
        {
            // 学生阵营如果调和缺口较大，中后期减少正面消耗点数牌（总牌库仅 14 点）
            float studentPresPressure = (intended == Faction.Student && needPres >= 3 && state.TurnCount >= 4) ? -1.4f : 0f;

            switch (card.Type)
            {
                case CardType.President:
                case CardType.Alien:
                    return -3.0f; // 正面无效果，不如放调和或怀疑
                case CardType.TopStudent:
                    return 3.0f + studentPresPressure * 0.5f;
                case CardType.Discipline:
                    return 2.4f + studentPresPressure;
                case CardType.Book:
                    return state.PreservationZone.Count > 0 ? 2.2f + studentPresPressure : -1.5f;
                case CardType.Monitor:
                case CardType.YoungLady:
                case CardType.News:
                    return intended == Faction.Criminal ? 3.2f : 1.5f + studentPresPressure;
                case CardType.HealthCare:
                    return HasStealableFaceUp(state) ? 2.3f : -2.0f;
                case CardType.Accomplice:
                    return HasAnyDoubtCard(state) ? (intended == Faction.Criminal || intended == Faction.Accomplice ? 3.5f : 1.4f) : -2.0f;
                case CardType.HomeGoer:
                    return state.PreservationZone.Count > 0 ? (intended == Faction.Criminal ? 3.8f : 1.8f) : -1.8f;
                case CardType.InfectedPerson:
                    return state.PreservationZone.Count > 0 ? 2.4f : 0.6f;
                default:
                    return 0.5f;
            }
        }

        private float EvaluatePreservationPlay(CardInstance card, Faction intended, int needPres, int currentPresCount)
        {
            if (intended == Faction.Student)
            {
                if (needPres > 0)
                    return card.Value >= 2 ? 4.4f : (card.Value == 1 ? 2.9f : -1.0f);
                return card.Value <= 0 ? 1.5f : 0.4f;
            }
            if (intended == Faction.Infected)
            {
                // 感染者希望调和失败：把 0 或 -1 放进调和区伪装配合！
                return card.Value <= 0 ? 3.5f : -2.4f;
            }
            if (intended == Faction.Alien)
            {
                return card.Value <= 0 ? 1.6f : 0.4f;
            }
            // 犯人/共犯/归宅部：混入 0/-1 或适量配合隐藏身份
            return card.Value <= 0 ? 2.2f : 0.9f;
        }

        private float EvaluateDoubtPlay(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            CardInstance card,
            int targetId,
            Faction intended)
        {
            float score = 1.4f;
            bool confirmedPrisoner = HasKnownCardTypeInHand(state, knowledge, targetId, CardType.Prisoner);
            bool topStudentFlagged = knowledge.DidPlayerRespondToTopStudent(PlayerId, targetId);

            if (intended == Faction.Student && confirmedPrisoner)
            {
                score += card.Value * 2.2f + 3.6f;
            }
            else if (intended == Faction.Student && topStudentFlagged)
            {
                score += card.Value * 1.8f + 2.4f;
            }
            else
            {
                score += card.Value * 0.95f;
            }

            // 如果自己怀疑牌已经较多，给竞争对手补高分怀疑牌自保
            if (state.Players[PlayerId].DoubtCards.Count >= 1 && intended != Faction.Alien)
            {
                score += 1.1f;
            }

            // 外星人倾向把 -1 留着别轻易丢，或者把 0 分给别人减少竞争
            if (intended == Faction.Alien && card.Value >= 2)
            {
                score -= 2.0f;
            }

            return score;
        }

        private bool HasKnownCardTypeInHand(GameState state, PlayerKnowledgeTracker knowledge, int targetPlayerId, CardType cardType)
        {
            var hand = state.Players[targetPlayerId].Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (knowledge.TryGetKnownType(PlayerId, hand[i].InstanceId, out var kt) && kt == cardType)
                {
                    return true;
                }
            }
            return false;
        }

        private int EstimateKnownPreservationSum(GameState state, PlayerKnowledgeTracker knowledge)
        {
            int sum = 0;
            int unknownCount = 0;
            for (int i = 0; i < state.PreservationZone.Count; i++)
            {
                var c = state.PreservationZone[i];
                if (knowledge.TryGetKnownType(PlayerId, c.InstanceId, out var kt))
                    sum += CardSpec.Get(kt).Value;
                else
                    unknownCount++;
            }
            // 未知牌可能混有 0/-1，每 2 张未知牌谨慎折算为 1 点
            return sum + (unknownCount / 2);
        }

        private int PickMostSuspiciousOpponent(GameState state, PlayerKnowledgeTracker knowledge, Faction intended)
        {
            int bestId = -1;
            float bestScore = float.MinValue;

            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                if (p == PlayerId) continue;
                float s = (float)_rng.NextDouble() * 0.4f;

                if (knowledge.DidPlayerRespondToTopStudent(PlayerId, p))
                {
                    s += 5.0f;
                }

                // 如果通过风纪/换牌亲眼看到对方手里有犯人
                var hand = state.Players[p].Hand;
                for (int i = 0; i < hand.Count; i++)
                {
                    if (knowledge.TryGetKnownType(PlayerId, hand[i].InstanceId, out var kt))
                    {
                        if (kt == CardType.Prisoner && intended == Faction.Student) s += 8.0f;
                        if (kt == CardType.Alien && intended == Faction.Student) s -= 5.0f; // 别把外星人送去监禁！
                    }
                }

                // 观察公共桌面信号：跟投已被众人重点怀疑的目标，避免分散平票
                s += state.Players[p].DoubtCards.Count * 1.6f;

                if (s > bestScore)
                {
                    bestScore = s;
                    bestId = p;
                }
            }

            return bestId;
        }

        private bool HasStealableFaceUp(GameState state)
        {
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                if (p == PlayerId) continue;
                var list = state.Players[p].FaceUpCards;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Type != CardType.HealthCare) return true;
                }
            }
            return false;
        }

        private static bool HasAnyDoubtCard(GameState state)
        {
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                if (state.Players[p].DoubtCards.Count > 0) return true;
            }
            return false;
        }

        private string PickLine(List<string> lines, string fallback)
        {
            if (lines == null || lines.Count == 0) return fallback;
            return lines[_rng.Next(lines.Count)];
        }

        private static string FormatFactionGoal(Faction faction)
        {
            switch (faction)
            {
                case Faction.Student: return "冲刺调和（学生）";
                case Faction.Criminal: return "隐藏脱身（犯人）";
                case Faction.Accomplice: return "掩护犯人（共犯）";
                case Faction.Infected: return "压低调和（感染者）";
                case Faction.Alien: return "诱骗监禁（外星人）";
                case Faction.HomeGoer: return "伺机渔利（归宅部）";
                default: return "试探局势";
            }
        }
    }
}
