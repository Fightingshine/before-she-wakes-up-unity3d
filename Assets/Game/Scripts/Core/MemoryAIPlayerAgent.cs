using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class AIPersonalityProfile
    {
        public AIPersonality Personality;
        public string AvatarId;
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
                    return CreateForAvatar("lin-qian", AIPersonality.SteadyHarmonizer);

                case AIPersonality.AggressiveSuspector:
                    return CreateForAvatar("su-yan", AIPersonality.AggressiveSuspector);

                case AIPersonality.CunningDisruptor:
                default:
                    return CreateForAvatar("xia-mi", AIPersonality.CunningDisruptor);
            }
        }

        public static AIPersonalityProfile CreateForAvatar(string avatarId, AIPersonality? personalityOverride = null)
        {
            var bank = CharacterDialogueCatalog.Find(avatarId);
            AIPersonality personality = personalityOverride ?? (bank != null ? bank.DefaultPersonality : AIPersonality.SteadyHarmonizer);

            float preservationBias;
            float doubtBias;
            float skillBias;
            float alienBluffChance;
            string fallbackRoleTag;
            switch (personality)
            {
                case AIPersonality.SteadyHarmonizer:
                    preservationBias = 1.45f;
                    doubtBias = 0.85f;
                    skillBias = 1.15f;
                    alienBluffChance = 0.25f;
                    fallbackRoleTag = "稳健调和派";
                    break;

                case AIPersonality.AggressiveSuspector:
                    preservationBias = 0.90f;
                    doubtBias = 1.50f;
                    skillBias = 1.25f;
                    alienBluffChance = 0.45f;
                    fallbackRoleTag = "激进怀疑派";
                    break;

                case AIPersonality.CunningDisruptor:
                default:
                    preservationBias = 0.85f;
                    doubtBias = 1.10f;
                    skillBias = 1.45f;
                    alienBluffChance = 0.85f;
                    fallbackRoleTag = "狡猾搅局派";
                    break;
            }

            if (bank == null)
            {
                string fallbackId = personality == AIPersonality.SteadyHarmonizer ? "lin-qian"
                    : (personality == AIPersonality.AggressiveSuspector ? "su-yan" : "xia-mi");
                bank = CharacterDialogueCatalog.Find(fallbackId);
            }

            var doubtFallbackLines = new List<string>();
            if (bank != null)
            {
                for (int i = 0; i < bank.DoubtLines.Count; i++)
                {
                    if (!bank.DoubtLines[i].Contains("{target}"))
                        doubtFallbackLines.Add(bank.DoubtLines[i]);
                }
                if (doubtFallbackLines.Count == 0)
                {
                    for (int i = 0; i < bank.DoubtLines.Count; i++)
                        doubtFallbackLines.Add(bank.DoubtLines[i].Replace("{target}", "你"));
                }
            }

            var skillLines = new List<string>();
            if (bank != null)
            {
                skillLines.AddRange(bank.InvestigateSkillLines);
                skillLines.AddRange(bank.DisruptSkillLines);
                skillLines.AddRange(bank.GeneralSkillLines);
            }

            return new AIPersonalityProfile
            {
                Personality = personality,
                AvatarId = bank != null ? bank.AvatarId : (avatarId ?? string.Empty),
                DisplayName = bank != null ? bank.DisplayName : "旧校舍同席",
                RoleTag = bank != null ? bank.RoleTag : fallbackRoleTag,
                PreservationBias = preservationBias,
                DoubtBias = doubtBias,
                SkillBias = skillBias,
                AlienBluffChance = alienBluffChance,
                PreservationLines = bank != null ? new List<string>(bank.PreservationLines) : new List<string>(),
                DoubtLines = doubtFallbackLines,
                SkillLines = skillLines
            };
        }
    }

    public sealed class MemoryAIPlayerAgent : IPlayerAgent
    {
        public int PlayerId { get; }
        public AIPersonalityProfile Profile { get; }
        public string LastReasoningHint { get; private set; } = "思考中…";
        public int PolicyErrorCount { get; private set; }

        private readonly IAIPlayerPolicy _policy;
        private readonly int _dialogueSeedBase;
        private int _dialogueSequence;
        private string _lastSpokenDialogue;

        public MemoryAIPlayerAgent(int playerId, AIPersonalityProfile profile, int seed = -1, IAIPlayerPolicy policy = null,
            bool bonusStudentWins = false)
        {
            PlayerId = playerId;
            Profile = profile ?? AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            int actualSeed = seed >= 0 ? seed : Guid.NewGuid().GetHashCode();
            _dialogueSeedBase = actualSeed;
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
                string seatAvatarId = !string.IsNullOrEmpty(state.Players[PlayerId].AvatarId)
                    ? state.Players[PlayerId].AvatarId
                    : Profile.AvatarId;

                if (selected != null && Enum.IsDefined(typeof(PlayActionType), selected.ActionType)
                    && request.TryResolveCardToken(selected.CardToken, out int cardId)
                    && state.Players[PlayerId].FindHandCard(cardId) is CardInstance card
                    && card.Type != CardType.Prisoner
                    && (selected.ActionType != PlayActionType.Doubt
                        || AIStrategyRules.DoubtEvidence(request.Observation, request.Observation.Players
                            .FirstOrDefault(player => player.PlayerId == selected.TargetPlayerId)) > 0))
                {
                    LastReasoningHint = selected.ReasoningHint;
                    string targetName = selected.ActionType == PlayActionType.Doubt
                        && selected.TargetPlayerId >= 0 && selected.TargetPlayerId < state.SeatCount
                        ? state.Players[selected.TargetPlayerId].SeatName
                        : null;
                    // 仅正面明牌技能允许参考牌面类型；背面调和/怀疑绝不触碰牌面，防止泄露隐藏信息。
                    CardType? publicCardType = selected.ActionType == PlayActionType.FaceUpSkill ? card.Type : (CardType?)null;
                    string dialogue = CharacterDialogueCatalog.SelectTurnDialogue(
                        seatAvatarId,
                        Profile,
                        selected.ActionType,
                        publicCardType,
                        targetName,
                        NextDialogueSeed(state.TurnCount),
                        _lastSpokenDialogue);
                    if (string.IsNullOrEmpty(dialogue)) dialogue = selected.DialogueLine;
                    if (!string.IsNullOrEmpty(dialogue)) _lastSpokenDialogue = dialogue;

                    onChosen?.Invoke(new TurnActionChoice
                    {
                        CardInstanceId = cardId,
                        ActionType = selected.ActionType,
                        TargetPlayerId = selected.TargetPlayerId,
                        DialogueLine = dialogue,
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
                string fallbackLine = CharacterDialogueCatalog.SelectTurnDialogue(
                    seatAvatarId,
                    Profile,
                    PlayActionType.Preservation,
                    null,
                    null,
                    NextDialogueSeed(state.TurnCount),
                    _lastSpokenDialogue);
                if (string.IsNullOrEmpty(fallbackLine)) fallbackLine = PickLine(Profile.PreservationLines, "先向调和区投入一张牌。");
                _lastSpokenDialogue = fallbackLine;

                onChosen?.Invoke(new TurnActionChoice
                {
                    CardInstanceId = fallback.InstanceId,
                    ActionType = PlayActionType.Preservation,
                    DialogueLine = fallbackLine,
                    ReasoningHint = LastReasoningHint
                });
            });
        }

        private int NextDialogueSeed(int turnCount)
        {
            unchecked
            {
                int seq = ++_dialogueSequence;
                return (_dialogueSeedBase * 397) ^ (PlayerId * 7919) ^ (turnCount * 104729) ^ (seq * 265443576);
            }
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
