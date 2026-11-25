using System;
using System.Collections.Generic;
using System.Linq;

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
                            "只要数值够 8，主动权就在我们手里。"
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
        public int PolicyErrorCount { get; private set; }

        private readonly IAIPlayerPolicy _policy;

        public MemoryAIPlayerAgent(int playerId, AIPersonalityProfile profile, int seed = -1, IAIPlayerPolicy policy = null,
            bool bonusStudentWins = false)
        {
            PlayerId = playerId;
            Profile = profile ?? AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            int actualSeed = seed >= 0 ? seed : Guid.NewGuid().GetHashCode();
            _policy = policy ?? new MemoryAIStrategy(Profile, actualSeed, enableOutcomeSearch: true, bonusStudentWins: bonusStudentWins);
        }

        public AIPlannerState CapturePlannerState()
            => _policy is MemoryAIStrategy strategy ? strategy.ExportPlannerState(PlayerId) : null;

        public void RestorePlannerState(AIPlannerState state)
        {
            if (state == null || state.PlayerId != PlayerId) return;
            if (_policy is MemoryAIStrategy strategy) strategy.RestorePlannerState(state);
        }

        public void RequestTurnAction(GameState state, PlayerKnowledgeTracker knowledge, Action<TurnActionChoice> onChosen)
        {
            var request = PlayerObservationFactory.CreateTurnAction(state, knowledge, PlayerId);
            _policy.RequestTurnAction(request.Observation, selected =>
            {
                if (selected != null && Enum.IsDefined(typeof(PlayActionType), selected.ActionType)
                    && request.TryResolveCardToken(selected.CardToken, out int cardId)
                    && state.Players[PlayerId].FindHandCard(cardId) is CardInstance card
                    && card.Type != CardType.Prisoner
                    && (selected.ActionType != PlayActionType.Doubt
                        || AIStrategyRules.DoubtEvidence(request.Observation, request.Observation.Players
                            .FirstOrDefault(player => player.PlayerId == selected.TargetPlayerId)) > 0))
                {
                    LastReasoningHint = selected.ReasoningHint;
                    onChosen?.Invoke(new TurnActionChoice
                    {
                        CardInstanceId = cardId,
                        ActionType = selected.ActionType,
                        TargetPlayerId = selected.TargetPlayerId,
                        DialogueLine = selected.DialogueLine,
                        ReasoningHint = selected.ReasoningHint
                    });
                    return;
                }

                PolicyErrorCount++;
                var fallback = FirstPlayableCard(state.Players[PlayerId].Hand);
                if (fallback == null)
                {
                    onChosen?.Invoke(null);
                    return;
                }
                LastReasoningHint = "策略返回了无效选择，已执行合法回退。";
                onChosen?.Invoke(new TurnActionChoice
                {
                    CardInstanceId = fallback.InstanceId,
                    ActionType = PlayActionType.Preservation,
                    DialogueLine = PickLine(Profile.PreservationLines, "先向调和区投入一张牌。"),
                    ReasoningHint = LastReasoningHint
                });
            });
        }

        public void RequestSelectTargetPlayer(
            GameState state, PlayerKnowledgeTracker knowledge, string prompt, List<int> candidatePlayerIds, Action<int> onChosen)
        {
            var request = PlayerObservationFactory.CreateTargetPlayer(state, knowledge, PlayerId, prompt, candidatePlayerIds);
            _policy.RequestSelectTargetPlayer(request.Observation, request.TargetRequest, selected =>
            {
                if (candidatePlayerIds != null && candidatePlayerIds.Contains(selected))
                {
                    onChosen?.Invoke(selected);
                    return;
                }
                PolicyErrorCount++;
                onChosen?.Invoke(candidatePlayerIds != null && candidatePlayerIds.Count > 0 ? candidatePlayerIds[0] : -1);
            });
        }

        public void RequestSelectHandCard(
            GameState state, PlayerKnowledgeTracker knowledge, string prompt, List<int> candidateCardIds, bool allowSkip, Action<int> onChosen)
        {
            var request = PlayerObservationFactory.CreateHandCard(state, knowledge, PlayerId, prompt, candidateCardIds, allowSkip);
            _policy.RequestSelectHandCard(request.Observation, request.HandRequest, token =>
            {
                if (allowSkip && token == -1)
                {
                    onChosen?.Invoke(-1);
                    return;
                }
                if (request.TryResolveCardToken(token, out int cardId) && candidateCardIds.Contains(cardId))
                {
                    onChosen?.Invoke(cardId);
                    return;
                }
                PolicyErrorCount++;
                onChosen?.Invoke(candidateCardIds != null && candidateCardIds.Count > 0 ? candidateCardIds[0] : -1);
            });
        }

        public void RequestSelectZoneCard(
            GameState state, PlayerKnowledgeTracker knowledge, ZonePickContext context, bool allowSkip, Action<int> onChosen)
        {
            var request = PlayerObservationFactory.CreateZoneCard(state, knowledge, PlayerId, context, allowSkip);
            _policy.RequestSelectZoneCard(request.Observation, request.ZoneRequest, token =>
            {
                if (allowSkip && token == -1)
                {
                    onChosen?.Invoke(-1);
                    return;
                }
                if (request.TryResolveCardToken(token, out int cardId)
                    && context != null && context.Options.Exists(option => option.CardInstanceId == cardId))
                {
                    onChosen?.Invoke(cardId);
                    return;
                }
                PolicyErrorCount++;
                onChosen?.Invoke(context != null && context.Options.Count > 0 ? context.Options[0].CardInstanceId : -1);
            });
        }

        public void RequestAlienBluff(GameState state, PlayerKnowledgeTracker knowledge, int topStudentUserId, Action<bool> onChosen)
        {
            var request = PlayerObservationFactory.CreateAlienBluff(state, knowledge, PlayerId, topStudentUserId);
            _policy.RequestAlienBluff(request.Observation, request.BluffRequest, onChosen);
        }

        public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged)
        {
            onAcknowledged?.Invoke();
        }

        private string PickLine(List<string> lines, string fallback)
        {
            if (lines == null || lines.Count == 0) return fallback;
            int index = Math.Abs((PlayerId * 397 + PolicyErrorCount * 17) % lines.Count);
            return lines[index];
        }

        private static CardInstance FirstPlayableCard(List<CardInstance> hand)
        {
            if (hand == null) return null;
            for (int i = 0; i < hand.Count; i++)
                if (hand[i].Type != CardType.Prisoner) return hand[i];
            return null;
        }
    }
}
