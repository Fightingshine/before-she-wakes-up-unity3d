using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class AIOutcomeSearchDiagnostics
    {
        public int DecisionCount { get; }
        public int SimulatedMatchCount { get; }
        public int ReplayedPriorChoiceCount { get; }
        public double P50Milliseconds { get; }
        public double P95Milliseconds { get; }
        public double MaxMilliseconds { get; }

        internal AIOutcomeSearchDiagnostics(int decisionCount, int simulatedMatchCount, int replayedPriorChoiceCount,
            double p50Milliseconds, double p95Milliseconds, double maxMilliseconds)
        {
            DecisionCount = decisionCount;
            SimulatedMatchCount = simulatedMatchCount;
            ReplayedPriorChoiceCount = replayedPriorChoiceCount;
            P50Milliseconds = p50Milliseconds;
            P95Milliseconds = p95Milliseconds;
            MaxMilliseconds = maxMilliseconds;
        }
    }

    public static class AIOutcomeSearch
    {
        public const int DefaultSampleCount = 6;
        private static readonly object DiagnosticsLock = new object();
        private static readonly List<long> DecisionDurations = new List<long>();
        private static int _simulatedMatchCount;
        private static int _replayedPriorChoiceCount;

        private sealed class CandidateScore
        {
            public ObservedCard Card;
            public PlayActionType ActionType;
            public int TargetPlayerId;
            public int Reward;
            public int Samples;
            public double PreferenceBonus;
            public object Choice;
        }

        private sealed class RootActionOverridePolicy : IAIPlayerPolicy
        {
            private readonly int _rootPlayerId;
            private readonly ObservedTurnAction _forcedAction;
            private readonly MemoryAIStrategy _rolloutPolicy;
            private bool _hasUsedOverride;

            public RootActionOverridePolicy(int rootPlayerId, ObservedTurnAction forcedAction,
                AIPersonalityProfile profile, int seed, bool bonusStudentWins)
            {
                _rootPlayerId = rootPlayerId;
                _forcedAction = forcedAction;
                _rolloutPolicy = new MemoryAIStrategy(profile, seed, enableOutcomeSearch: false, bonusStudentWins: bonusStudentWins);
            }

            public void RequestTurnAction(PlayerObservation observation, Action<ObservedTurnAction> onChosen)
            {
                if (!_hasUsedOverride && observation != null && observation.CurrentTurnPlayerId == _rootPlayerId)
                {
                    _hasUsedOverride = true;
                    onChosen?.Invoke(_forcedAction);
                    return;
                }
                _rolloutPolicy.RequestTurnAction(observation, onChosen);
            }

            public void RequestSelectTargetPlayer(PlayerObservation observation, TargetPlayerRequest request, Action<int> onChosen)
                => _rolloutPolicy.RequestSelectTargetPlayer(observation, request, onChosen);

            public void RequestSelectHandCard(PlayerObservation observation, HandCardRequest request, Action<int> onChosen)
                => _rolloutPolicy.RequestSelectHandCard(observation, request, onChosen);

            public void RequestSelectZoneCard(PlayerObservation observation, ZoneCardRequest request, Action<int> onChosen)
                => _rolloutPolicy.RequestSelectZoneCard(observation, request, onChosen);

            public void RequestAlienBluff(PlayerObservation observation, AlienBluffRequest request, Action<bool> onChosen)
                => _rolloutPolicy.RequestAlienBluff(observation, request, onChosen);
        }

        private sealed class ReplayChoice
        {
            public int ViewerPlayerId;
            public AIDecisionStage Stage;
            public string Prompt;
            public int? IntegerValue;
            public bool? BooleanValue;
            public int? TopStudentUserId;
            public double CardPreference;
            public bool Applied;

            public ReplayChoice Clone() => new ReplayChoice
            {
                ViewerPlayerId = ViewerPlayerId,
                Stage = Stage,
                Prompt = Prompt,
                IntegerValue = IntegerValue,
                BooleanValue = BooleanValue,
                TopStudentUserId = TopStudentUserId
            };
        }

        private sealed class SkillReplayContext
        {
            public int SkillActorPlayerId;
            public CardType? SkillCardType;
            public bool IsInfectionPick;
            public CardType? YoungLadyDrawnType;
            public int YoungLadyTargetPlayerId = -1;
            public int ReplayTargetPlayerId = -1;
            public string ReplayTargetPrompt = string.Empty;
        }

        private sealed class SkillReplayPolicy : IAIPlayerPolicy
        {
            private readonly int _playerId;
            private readonly int _skillActorPlayerId;
            private readonly CardType? _skillCardType;
            private readonly ReplayChoice _choice;
            private readonly ObservedTurnAction _forcedTurnAction;
            private readonly MemoryAIStrategy _fallback;
            private readonly int _forcedTargetPlayerId;
            private readonly string _forcedTargetPrompt;
            private readonly ObservedChoiceOption _priorZoneChoice;
            private readonly ZonePickKind? _priorZonePickKind;
            private bool _skillActionUsed;

            public SkillReplayPolicy(int playerId, int skillActorPlayerId, CardType? skillCardType,
                ObservedTurnAction forcedTurnAction, ReplayChoice choice, AIPersonalityProfile profile, int seed,
                int forcedTargetPlayerId = -1, string forcedTargetPrompt = null,
                ObservedChoiceOption priorZoneChoice = null, ZonePickKind? priorZonePickKind = null, bool bonusStudentWins = false)
            {
                _playerId = playerId;
                _skillActorPlayerId = skillActorPlayerId;
                _skillCardType = skillCardType;
                _forcedTurnAction = forcedTurnAction;
                _choice = choice;
                _forcedTargetPlayerId = forcedTargetPlayerId;
                _forcedTargetPrompt = forcedTargetPrompt ?? string.Empty;
                _priorZoneChoice = priorZoneChoice;
                _priorZonePickKind = priorZonePickKind;
                _fallback = new MemoryAIStrategy(profile, seed, enableOutcomeSearch: false, bonusStudentWins: bonusStudentWins);
            }

            public void RequestTurnAction(PlayerObservation observation, Action<ObservedTurnAction> onChosen)
            {
                if (_forcedTurnAction != null && !_skillActionUsed && observation != null
                    && _playerId == _skillActorPlayerId && observation.CurrentTurnPlayerId == _skillActorPlayerId)
                {
                    _skillActionUsed = true;
                    onChosen?.Invoke(_forcedTurnAction);
                    return;
                }
                if (!_skillActionUsed && _skillCardType.HasValue && _playerId == _skillActorPlayerId
                    && observation != null && observation.CurrentTurnPlayerId == _skillActorPlayerId)
                {
                    var card = observation.OwnHand.FirstOrDefault(item => item.Type == _skillCardType && item.SelectionToken >= 0);
                    if (card != null)
                    {
                        _skillActionUsed = true;
                        onChosen?.Invoke(new ObservedTurnAction(card.SelectionToken, PlayActionType.FaceUpSkill,
                            -1, string.Empty, "模拟该技能后比较续选结果。"));
                        return;
                    }
                }
                _fallback.RequestTurnAction(observation, onChosen);
            }

            public void RequestSelectTargetPlayer(PlayerObservation observation, TargetPlayerRequest request, Action<int> onChosen)
            {
                if (_forcedTargetPlayerId >= 0
                    && string.Equals(request?.Prompt, _forcedTargetPrompt, StringComparison.Ordinal)
                    && request.CandidatePlayerIds.Contains(_forcedTargetPlayerId))
                {
                    onChosen?.Invoke(_forcedTargetPlayerId);
                    return;
                }
                if (Matches(observation, AIDecisionStage.TargetPlayer, request?.Prompt)
                    && _choice.IntegerValue.HasValue && request.CandidatePlayerIds.Contains(_choice.IntegerValue.Value))
                {
                    _choice.Applied = true;
                    onChosen?.Invoke(_choice.IntegerValue.Value);
                    return;
                }
                _fallback.RequestSelectTargetPlayer(observation, request, onChosen);
            }

            public void RequestSelectHandCard(PlayerObservation observation, HandCardRequest request, Action<int> onChosen)
            {
                if (Matches(observation, AIDecisionStage.HandCard, request?.Prompt) && _choice.IntegerValue.HasValue
                    && ((_choice.IntegerValue.Value == -1 && request.AllowSkip)
                        || request.CandidateTokens.Contains(_choice.IntegerValue.Value)))
                {
                    _choice.Applied = true;
                    onChosen?.Invoke(_choice.IntegerValue.Value);
                    return;
                }
                _fallback.RequestSelectHandCard(observation, request, onChosen);
            }

            public void RequestSelectZoneCard(PlayerObservation observation, ZoneCardRequest request, Action<int> onChosen)
            {
                if (Matches(observation, AIDecisionStage.ZoneCard, request?.Prompt) && _choice.IntegerValue.HasValue
                    && ((_choice.IntegerValue.Value == -1 && request.AllowSkip)
                        || request.Options.Any(option => option.Token == _choice.IntegerValue.Value)))
                {
                    _choice.Applied = true;
                    onChosen?.Invoke(_choice.IntegerValue.Value);
                    return;
                }
                if (request != null && _priorZoneChoice != null && _priorZonePickKind == request.Kind)
                {
                    var priorOption = request.Options.FirstOrDefault(option =>
                        option.OwnerPlayerId == _priorZoneChoice.OwnerPlayerId
                        && option.SlotIndex == _priorZoneChoice.SlotIndex
                        && option.IsFaceUp == _priorZoneChoice.IsFaceUp);
                    if (priorOption != null)
                    {
                        lock (DiagnosticsLock) _replayedPriorChoiceCount++;
                        onChosen?.Invoke(priorOption.Token);
                        return;
                    }
                }
                _fallback.RequestSelectZoneCard(observation, request, onChosen);
            }

            public void RequestAlienBluff(PlayerObservation observation, AlienBluffRequest request, Action<bool> onChosen)
            {
                if (Matches(observation, AIDecisionStage.AlienBluff, null)
                    && _choice.BooleanValue.HasValue
                    && (!_choice.TopStudentUserId.HasValue || request.TopStudentUserId == _choice.TopStudentUserId.Value))
                {
                    _choice.Applied = true;
                    onChosen?.Invoke(_choice.BooleanValue.Value);
                    return;
                }
                _fallback.RequestAlienBluff(observation, request, onChosen);
            }

            private bool Matches(PlayerObservation observation, AIDecisionStage stage, string prompt)
            {
                return _choice != null && observation != null && _playerId == _choice.ViewerPlayerId
                    && stage == _choice.Stage
                    && string.Equals(prompt ?? string.Empty, _choice.Prompt ?? string.Empty, StringComparison.Ordinal);
            }
        }

        private sealed class HoldingRootActionAgent : IPlayerAgent
        {
            private readonly MemoryAIPlayerAgent _inner;
            public int PlayerId => _inner.PlayerId;
            public TurnActionChoice PendingTurnAction { get; private set; }

            public HoldingRootActionAgent(MemoryAIPlayerAgent inner) { _inner = inner; }

            public void RequestTurnAction(GameState state, PlayerKnowledgeTracker knowledge, Action<TurnActionChoice> onChosen)
            {
                if (PendingTurnAction == null)
                    _inner.RequestTurnAction(state, knowledge, choice => PendingTurnAction = choice);
                else
                    _inner.RequestTurnAction(state, knowledge, onChosen);
            }

            public void RequestSelectTargetPlayer(GameState state, PlayerKnowledgeTracker knowledge, string prompt,
                List<int> candidatePlayerIds, Action<int> onChosen)
                => _inner.RequestSelectTargetPlayer(state, knowledge, prompt, candidatePlayerIds, onChosen);

            public void RequestSelectHandCard(GameState state, PlayerKnowledgeTracker knowledge, string prompt,
                List<int> candidateCardIds, bool allowSkip, Action<int> onChosen)
                => _inner.RequestSelectHandCard(state, knowledge, prompt, candidateCardIds, allowSkip, onChosen);

            public void RequestSelectZoneCard(GameState state, PlayerKnowledgeTracker knowledge,
                ZonePickContext context, bool allowSkip, Action<int> onChosen)
                => _inner.RequestSelectZoneCard(state, knowledge, context, allowSkip, onChosen);

            public void RequestAlienBluff(GameState state, PlayerKnowledgeTracker knowledge, int topStudentUserId,
                Action<bool> onChosen)
                => _inner.RequestAlienBluff(state, knowledge, topStudentUserId, onChosen);

            public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged)
                => _inner.NotifyPrivateInfo(info, onAcknowledged);
        }

        public static ObservedTurnAction ChooseTurnAction(PlayerObservation observation,
            AIPersonalityProfile profile, int seed, int sampleCount = DefaultSampleCount, bool bonusStudentWins = false)
        {
            long started = Stopwatch.GetTimestamp();
            try
            {
                return ChooseTurnActionCore(observation, profile, seed, sampleCount, bonusStudentWins);
            }
            finally
            {
                lock (DiagnosticsLock) DecisionDurations.Add(Stopwatch.GetTimestamp() - started);
            }
        }

        public static int? ChooseTargetPlayer(PlayerObservation observation, TargetPlayerRequest request,
            AIPersonalityProfile profile, int seed, int sampleCount = 4,
            ObservedChoiceOption priorZoneChoice = null, ZonePickKind? priorZonePickKind = null, bool bonusStudentWins = false)
        {
            if (observation == null || request == null || request.CandidatePlayerIds.Count == 0) return null;
            var plan = AIBottomCardPlan.Create(observation, bonusStudentWins);
            var choices = request.CandidatePlayerIds.Select(playerId => new ReplayChoice
            {
                ViewerPlayerId = observation?.ViewerPlayerId ?? -1,
                Stage = AIDecisionStage.TargetPlayer,
                Prompt = request.Prompt,
                IntegerValue = playerId,
                CardPreference = plan.TargetBonus(observation, observation.Players.FirstOrDefault(player => player.PlayerId == playerId),
                    request.Prompt)
            }).ToList();
            return ChooseSkillChoice(observation, AIDecisionStage.TargetPlayer, request.Prompt,
                null, null, choices, profile, seed, sampleCount, priorZoneChoice, priorZonePickKind, bonusStudentWins) as int?;
        }

        public static int? ChooseHandCard(PlayerObservation observation, HandCardRequest request,
            AIPersonalityProfile profile, int seed, int sampleCount = 4,
            ObservedChoiceOption priorZoneChoice = null, ZonePickKind? priorZonePickKind = null, bool bonusStudentWins = false)
        {
            if (request == null || request.CandidateTokens.Count == 0 && !request.AllowSkip) return null;
            int? transfer = AIMultiSeatTactics.PreferredTransferToken(observation, request);
            if (transfer.HasValue) return transfer;
            var plan = AIBottomCardPlan.Create(observation, bonusStudentWins);
            var eligible = AICardEvaluations.PreferLowValueNewsPass(observation, request, plan);
            if (eligible != request && !eligible.AllowSkip && eligible.CandidateTokens.Count == 1)
                return eligible.CandidateTokens[0];
            var tokens = eligible.CandidateTokens.ToList();
            if (request.AllowSkip) tokens.Add(-1);
            var choices = tokens.Select(token => new ReplayChoice
            {
                ViewerPlayerId = observation?.ViewerPlayerId ?? -1,
                Stage = AIDecisionStage.HandCard,
                Prompt = request.Prompt,
                IntegerValue = token,
                CardPreference = plan.HandChoiceBonus(token)
            }).ToList();
            return ChooseSkillChoice(observation, AIDecisionStage.HandCard, request.Prompt,
                null, null, choices, profile, seed, sampleCount, priorZoneChoice, priorZonePickKind, bonusStudentWins) as int?;
        }

        public static int? ChooseZoneCard(PlayerObservation observation, ZoneCardRequest request,
            AIPersonalityProfile profile, int seed, int sampleCount = 4, bool bonusStudentWins = false)
        {
            var plan = AIBottomCardPlan.Create(observation, bonusStudentWins);
            request = AICardEvaluations.KeepHarmonyWhenPicking(observation, request, plan);
            if (request == null || request.Options.Count == 0 && !request.AllowSkip) return null;
            bool healthCare = request.Kind == ZonePickKind.OtherFaceUpNonHealthCare && observation != null;
            var choices = request.Options.Select(option => new ReplayChoice
            {
                ViewerPlayerId = observation?.ViewerPlayerId ?? -1,
                Stage = AIDecisionStage.ZoneCard,
                Prompt = request.Prompt,
                IntegerValue = option.Token,
                CardPreference = healthCare ? .13 * AICardEvaluations.AcquiredCardValue(observation, option.KnownType, plan)
                    : observation == null ? 0 : plan.ZoneBonus(observation, request.Kind, option)
            }).ToList();
            if (request.AllowSkip)
                choices.Add(new ReplayChoice { ViewerPlayerId = observation?.ViewerPlayerId ?? -1,
                    Stage = AIDecisionStage.ZoneCard, Prompt = request.Prompt, IntegerValue = -1 });
            return ChooseSkillChoice(observation, AIDecisionStage.ZoneCard, request.Prompt,
                request.Kind, null, choices, profile, seed, sampleCount, bonusStudentWins: bonusStudentWins) as int?;
        }

        public static bool? ChooseAlienBluff(PlayerObservation observation, AlienBluffRequest request,
            AIPersonalityProfile profile, int seed, int sampleCount = 4, bool bonusStudentWins = false)
        {
            if (request == null) return null;
            var plan = AIBottomCardPlan.Create(observation, bonusStudentWins);
            var choices = new List<ReplayChoice>
            {
                new ReplayChoice
                {
                    ViewerPlayerId = observation?.ViewerPlayerId ?? -1,
                    Stage = AIDecisionStage.AlienBluff,
                    BooleanValue = false,
                    TopStudentUserId = request.TopStudentUserId
                },
                new ReplayChoice
                {
                    ViewerPlayerId = observation?.ViewerPlayerId ?? -1,
                    Stage = AIDecisionStage.AlienBluff,
                    BooleanValue = true,
                    TopStudentUserId = request.TopStudentUserId,
                    CardPreference = plan.Goal == Faction.Alien ? .14 : -.14
                }
            };
            return ChooseSkillChoice(observation, AIDecisionStage.AlienBluff, string.Empty,
                null, request.TopStudentUserId, choices, profile, seed, sampleCount, bonusStudentWins: bonusStudentWins) as bool?;
        }

        private static object ChooseSkillChoice(PlayerObservation observation, AIDecisionStage stage,
            string prompt, ZonePickKind? zonePickKind, int? topStudentUserId,
            IReadOnlyList<ReplayChoice> choices, AIPersonalityProfile profile, int seed, int sampleCount,
            ObservedChoiceOption priorZoneChoice = null, ZonePickKind? priorZonePickKind = null, bool bonusStudentWins = false)
        {
            long started = Stopwatch.GetTimestamp();
            try
            {
                if (!AIStrategyRules.SupportsStandardSimulation(observation) || choices == null || choices.Count == 0 || sampleCount <= 0
                    || !TryCreateSkillReplayContext(observation, stage, prompt, zonePickKind,
                        topStudentUserId, out var context)) return null;
                profile = profile ?? AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);

                var sampled = HiddenInformationSampler.Sample(observation, new Random(seed), sampleCount);
                if (!sampled.Succeeded || sampled.Worlds.Count == 0) return null;
                var scores = choices.Select(choice => new CandidateScore
                {
                    Choice = choice,
                    PreferenceBonus = choice.CardPreference
                }).ToList();

                for (int worldIndex = 0; worldIndex < sampled.Worlds.Count; worldIndex++)
                {
                    var world = sampled.Worlds[worldIndex];
                    int rulesSeed = unchecked((seed * 486187739) ^ (worldIndex * 16777619)) & int.MaxValue;
                    if (!TryRestoreYoungLadyPreDrawState(observation, context, world, out var replayWorld,
                        out int adjustedRulesSeed, rulesSeed)) continue;
                    rulesSeed = adjustedRulesSeed;

                    foreach (var score in scores)
                    {
                        var branch = ((ReplayChoice)score.Choice).Clone();
                        lock (DiagnosticsLock) _simulatedMatchCount++;
                        int? reward = Simulate(observation, replayWorld, null, profile, rulesSeed,
                            branch, context.SkillActorPlayerId, context.SkillCardType, context.IsInfectionPick,
                            context.ReplayTargetPlayerId, context.ReplayTargetPrompt,
                            priorZoneChoice, priorZonePickKind, bonusStudentWins);
                        if (!branch.Applied || !reward.HasValue) continue;
                        score.Samples++;
                        score.Reward += reward.Value;
                    }
                }

                CandidateScore best = null;
                foreach (var score in scores)
                {
                    if (score.Samples == 0) continue;
                    if (best == null || CompareReward(score, best, bonusStudentWins) > 0)
                        best = score;
                }
                if (best == null) return null;
                var result = (ReplayChoice)best.Choice;
                return result.BooleanValue.HasValue ? (object)result.BooleanValue.Value : result.IntegerValue;
            }
            finally
            {
                lock (DiagnosticsLock) DecisionDurations.Add(Stopwatch.GetTimestamp() - started);
            }
        }

        private static bool TryCreateSkillReplayContext(PlayerObservation observation, AIDecisionStage stage,
            string prompt, ZonePickKind? zonePickKind, int? topStudentUserId, out SkillReplayContext context)
        {
            context = null;
            if (stage == AIDecisionStage.ZoneCard && zonePickKind == ZonePickKind.PreservationSlot
                && (prompt ?? string.Empty).StartsWith("【感染者】", StringComparison.Ordinal))
            {
                context = new SkillReplayContext
                {
                    SkillActorPlayerId = observation.ViewerPlayerId,
                    IsInfectionPick = true
                };
                return true;
            }

            var activeAction = observation.PublicHistory.LastOrDefault(action =>
                action.TurnCount == observation.TurnCount
                && action.ActionType == PlayActionType.FaceUpSkill
                && action.PublicCardType.HasValue);
            if (activeAction == null) return false;

            context = new SkillReplayContext
            {
                SkillActorPlayerId = activeAction.ActorPlayerId,
                SkillCardType = activeAction.PublicCardType
            };
            if (context.SkillCardType == CardType.YoungLady && stage == AIDecisionStage.HandCard
                && TryGetYoungLadyDrawnType(prompt, out var drawnType)
                && TryGetYoungLadyTarget(observation, prompt, out int youngLadyTargetId))
            {
                context.YoungLadyDrawnType = drawnType;
                context.YoungLadyTargetPlayerId = youngLadyTargetId;
                context.ReplayTargetPlayerId = youngLadyTargetId;
                context.ReplayTargetPrompt = "【大小姐】请选择要随机抽牌的目标玩家：";
            }
            else if (context.SkillCardType == CardType.Monitor && stage == AIDecisionStage.HandCard)
            {
                if (observation.ViewerPlayerId == context.SkillActorPlayerId
                    && TryGetPlayerAfterMarker(observation, prompt, "交给 ", out int monitorTargetPlayerId))
                    context.ReplayTargetPlayerId = monitorTargetPlayerId;
                else if (observation.ViewerPlayerId != context.SkillActorPlayerId)
                    context.ReplayTargetPlayerId = observation.ViewerPlayerId;
                if (context.ReplayTargetPlayerId >= 0)
                    context.ReplayTargetPrompt = "【班长】请选择要与你交换手牌的玩家：";
            }
            if (stage == AIDecisionStage.AlienBluff && topStudentUserId.HasValue
                && activeAction.PublicCardType == CardType.TopStudent)
                return true;
            return true;
        }

        private static bool TryGetYoungLadyDrawnType(string prompt, out CardType cardType)
        {
            prompt = prompt ?? string.Empty;
            foreach (var spec in CardSpec.AllSpecs())
            {
                string marker = $"抽到了【{spec.DisplayName}（";
                if (prompt.IndexOf(marker, StringComparison.Ordinal) >= 0)
                {
                    cardType = spec.Type;
                    return true;
                }
            }
            cardType = default;
            return false;
        }

        private static bool TryGetYoungLadyTarget(PlayerObservation observation, string prompt, out int targetPlayerId)
        {
            return TryGetPlayerAfterMarker(observation, prompt, "返还给 ", out targetPlayerId);
        }

        private static bool TryGetPlayerAfterMarker(PlayerObservation observation, string prompt, string marker,
            out int targetPlayerId)
        {
            targetPlayerId = -1;
            int markerIndex = (prompt ?? string.Empty).IndexOf(marker ?? string.Empty, StringComparison.Ordinal);
            if (markerIndex < 0) return false;
            string targetText = prompt.Substring(markerIndex + marker.Length);
            var target = observation.Players.FirstOrDefault(player => player.PlayerId != observation.ViewerPlayerId
                && !string.IsNullOrEmpty(player.SeatName)
                && targetText.StartsWith(player.SeatName, StringComparison.Ordinal));
            if (target == null) return false;
            targetPlayerId = target.PlayerId;
            return true;
        }

        private static bool TryRestoreYoungLadyPreDrawState(PlayerObservation observation,
            SkillReplayContext context, SampledWorld sampledWorld, out SampledWorld replayWorld, out int rulesSeed,
            int baseRulesSeed)
        {
            replayWorld = sampledWorld;
            rulesSeed = baseRulesSeed;
            if (!context.YoungLadyDrawnType.HasValue) return true;

            var players = new List<SampledPlayerState>(sampledWorld.Players.Count);
            var handsByPlayer = new Dictionary<int, List<CardType>>();
            foreach (var player in sampledWorld.Players)
            {
                var hand = player.Hand.ToList();
                handsByPlayer[player.PlayerId] = hand;
                players.Add(new SampledPlayerState(player.PlayerId, hand, player.Doubt));
            }
            if (!handsByPlayer.TryGetValue(observation.ViewerPlayerId, out var actorHand)
                || !handsByPlayer.TryGetValue(context.YoungLadyTargetPlayerId, out var targetHand))
                return false;

            int drawnIndex = actorHand.FindLastIndex(type => type == context.YoungLadyDrawnType.Value);
            if (drawnIndex < 0) return false;
            actorHand.RemoveAt(drawnIndex);
            targetHand.Insert(0, context.YoungLadyDrawnType.Value);

            replayWorld = new SampledWorld(players.Select(player => new SampledPlayerState(
                player.PlayerId, handsByPlayer[player.PlayerId], player.Doubt)), sampledWorld.Preservation);
            rulesSeed = FindSeedSelectingFirstIndex(baseRulesSeed, targetHand.Count);
            return true;
        }

        private static int FindSeedSelectingFirstIndex(int seed, int count)
        {
            if (count <= 1) return seed;
            for (int attempt = 0; attempt < 10000; attempt++)
            {
                int candidate = unchecked(seed + attempt) & int.MaxValue;
                if (new Random(candidate).Next(count) == 0) return candidate;
            }
            return seed;
        }

        public static void ResetDiagnostics()
        {
            lock (DiagnosticsLock)
            {
                DecisionDurations.Clear();
                _simulatedMatchCount = 0;
                _replayedPriorChoiceCount = 0;
            }
        }

        public static AIOutcomeSearchDiagnostics GetDiagnostics()
        {
            lock (DiagnosticsLock)
            {
                var milliseconds = DecisionDurations.Select(ticks => ticks * 1000.0 / Stopwatch.Frequency)
                    .OrderBy(value => value).ToList();
                if (milliseconds.Count == 0)
                    return new AIOutcomeSearchDiagnostics(0, _simulatedMatchCount, _replayedPriorChoiceCount, 0, 0, 0);
                return new AIOutcomeSearchDiagnostics(milliseconds.Count, _simulatedMatchCount,
                    _replayedPriorChoiceCount,
                    Percentile(milliseconds, 0.50), Percentile(milliseconds, 0.95), milliseconds[milliseconds.Count - 1]);
            }
        }

        private static double Percentile(IReadOnlyList<double> values, double quantile)
        {
            int index = (int)Math.Ceiling(quantile * values.Count) - 1;
            return values[Math.Max(0, Math.Min(values.Count - 1, index))];
        }

        private static ObservedTurnAction ChooseTurnActionCore(PlayerObservation observation,
            AIPersonalityProfile profile, int seed, int sampleCount, bool bonusStudentWins)
        {
            if (!AIStrategyRules.SupportsStandardSimulation(observation) || observation.DecisionStage != AIDecisionStage.TurnAction
                || observation.ViewerPlayerId != observation.CurrentTurnPlayerId)
                return null;

            profile = profile ?? AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer);
            var cards = observation.OwnHand
                .Where(card => card.SelectionToken >= 0 && card.Type.HasValue && card.Type != CardType.Prisoner)
                .OrderBy(card => card.SelectionToken)
                .ToList();
            if (cards.Count == 0) return null;

            var plan = AIBottomCardPlan.Create(observation, bonusStudentWins);
            var investigation = AIMultiSeatTactics.PrioritizeSixSeatInvestigation(observation, plan);
            if (investigation != null) return investigation;

            var candidates = new List<CandidateScore>();
            var priorities = AICardEvaluations.ForTurn(observation, plan);
            bool transferNow = AIMultiSeatTactics.ShouldTransferNow(observation);
            bool interchangeableOnDoubt = AIMultiSeatTactics.InterchangeableStudentBottomsOnDoubt(observation, plan);
            double unknownValue = AIMultiSeatTactics.Applies(observation) && plan.Goal == Faction.Student && plan.HarmonyReady
                ? AIStrategyRules.EstimateUnknownCardValue(observation) : 0;
            foreach (var card in cards)
            {
                if (transferNow && !AIMultiSeatTactics.IsTransferSkill(card.Type)) continue;
                double discardCost = plan.Retains(card) ? .28 : 0;
                if (AIMultiSeatTactics.CanPlanFaceUp(observation, card.Type.Value))
                    candidates.Add(new CandidateScore
                    {
                        Card = card,
                        ActionType = PlayActionType.FaceUpSkill,
                        TargetPlayerId = -1,
                        PreferenceBonus = plan.InvestigationBonus(observation, card)
                            + priorities.Bonus(card, PlayActionType.FaceUpSkill) - discardCost
                    });
                if (transferNow) continue;
                candidates.Add(new CandidateScore { Card = card, ActionType = PlayActionType.Preservation, TargetPlayerId = -1,
                    PreferenceBonus = priorities.Bonus(card, PlayActionType.Preservation) - discardCost });
                foreach (var player in observation.Players)
                    if (AIStrategyRules.DoubtEvidence(observation, player) > 0)
                        candidates.Add(new CandidateScore { Card = card, ActionType = PlayActionType.Doubt, TargetPlayerId = player.PlayerId,
                            PreferenceBonus = priorities.Bonus(card, PlayActionType.Doubt)
                                - (interchangeableOnDoubt ? 0 : discardCost)
                                + AIMultiSeatTactics.DoubtBonus(observation, player, card.Value.GetValueOrDefault(), plan, unknownValue) });
            }

            var sampled = HiddenInformationSampler.Sample(observation, new Random(seed), sampleCount);
            if (!sampled.Succeeded || sampled.Worlds.Count == 0) return null;

            for (int worldIndex = 0; worldIndex < sampled.Worlds.Count; worldIndex++)
            {
                var world = sampled.Worlds[worldIndex];
                int rulesSeed = unchecked((seed * 486187739) ^ (worldIndex * 16777619)) & int.MaxValue;
                foreach (var candidate in candidates)
                {
                    var action = new ObservedTurnAction(candidate.Card.SelectionToken, candidate.ActionType,
                        candidate.TargetPlayerId, string.Empty, string.Empty);
                    lock (DiagnosticsLock) _simulatedMatchCount++;
                    int? reward = Simulate(observation, world, action, profile, rulesSeed, bonusStudentWins: bonusStudentWins);
                    if (!reward.HasValue) continue;
                    candidate.Samples++;
                    candidate.Reward += reward.Value;
                }
            }

            CandidateScore best = null;
            foreach (var candidate in candidates)
            {
                if (candidate.Samples == 0) continue;
                int comparison = best == null ? 1 : CompareReward(candidate, best, bonusStudentWins);
                if (comparison > 0 || comparison == 0 && CompareTieBreak(candidate, best, observation, plan) > 0)
                    best = candidate;
            }

            if (best == null) return null;
            return new ObservedTurnAction(best.Card.SelectionToken, best.ActionType, best.TargetPlayerId,
                SelectDialogue(profile, best.ActionType, seed), "比较可行行动的终局收益，并兼顾预计底牌和眼下牌效。");
        }

        private static int? Simulate(PlayerObservation observation, SampledWorld world,
            ObservedTurnAction rootAction, AIPersonalityProfile rootProfile, int seed,
            ReplayChoice replayChoice = null, int replaySkillActorId = -1,
            CardType? replaySkillCardType = null, bool replayInfectionPick = false,
            int replayTargetPlayerId = -1, string replayTargetPrompt = null,
            ObservedChoiceOption priorZoneChoice = null, ZonePickKind? priorZonePickKind = null, bool bonusStudentWins = false)
        {
            int seatCount = observation.PlayerCount;
            var state = GameState.CreateEmpty(observation.PreservationThreshold, observation.MaxTurnLimit, seatCount);
            if (seatCount != GameState.DefaultPlayerCount)
                state.ConfiguredDeckTypes = observation.DeckTypes.ToArray();
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = replayChoice != null && replaySkillActorId >= 0
                ? replaySkillActorId : observation.CurrentTurnPlayerId;
            state.TurnCount = observation.TurnCount;

            ObservedCard replayFaceUpCard = null;
            if (replayChoice != null && replaySkillCardType.HasValue)
            {
                replayFaceUpCard = observation.Players.FirstOrDefault(player => player.PlayerId == replaySkillActorId)?
                    .FaceUpCards.LastOrDefault(card => card.Type == replaySkillCardType.Value);
                if (replayFaceUpCard == null) return null;
            }
            int replayActionHistoryIndex = -1;
            if (replayFaceUpCard != null)
            {
                for (int i = 0; i < observation.PublicHistory.Count; i++)
                {
                    var action = observation.PublicHistory[i];
                    if (action.TurnCount == observation.TurnCount
                        && action.ActorPlayerId == replaySkillActorId
                        && action.ActionType == PlayActionType.FaceUpSkill
                        && action.PublicCardType == replaySkillCardType)
                        replayActionHistoryIndex = i;
                }
                if (replayActionHistoryIndex < 0) return null;
            }

            int nextCardId = 1;
            var hands = new List<CardInstance>[seatCount];
            var doubts = new List<CardInstance>[seatCount];
            var preservation = new List<CardInstance>();

            foreach (var sampledPlayer in world.Players)
            {
                var observedPlayer = observation.Players.First(item => item.PlayerId == sampledPlayer.PlayerId);
                var seat = state.Players[sampledPlayer.PlayerId];
                seat.SeatName = observedPlayer.SeatName;
                seat.IsHuman = false;
                seat.Personality = observedPlayer.Personality;
                hands[sampledPlayer.PlayerId] = new List<CardInstance>();
                doubts[sampledPlayer.PlayerId] = new List<CardInstance>();

                foreach (var type in sampledPlayer.Hand)
                {
                    var card = CreateCard(nextCardId++, type, CardZone.Hand, sampledPlayer.PlayerId, false);
                    seat.Hand.Add(card);
                    hands[sampledPlayer.PlayerId].Add(card);
                }
                foreach (var type in sampledPlayer.Doubt)
                {
                    var card = CreateCard(nextCardId++, type, CardZone.Doubt, sampledPlayer.PlayerId, false);
                    seat.DoubtCards.Add(card);
                    doubts[sampledPlayer.PlayerId].Add(card);
                }

                foreach (var observed in observedPlayer.FaceUpCards)
                {
                    bool isReplayedSkill = replayFaceUpCard != null
                        && sampledPlayer.PlayerId == replaySkillActorId
                        && observed.SlotIndex == replayFaceUpCard.SlotIndex
                        && observed.Type == replaySkillCardType;
                    bool isPendingInfection = replayInfectionPick
                        && sampledPlayer.PlayerId == replaySkillActorId
                        && observed.Type == CardType.InfectedPerson;
                    var card = CreateCard(nextCardId++, observed.Type.Value,
                        isReplayedSkill ? CardZone.Hand : CardZone.FaceUp,
                        sampledPlayer.PlayerId, isPendingInfection ? false : observed.HasTriggeredInfection);
                    if (isReplayedSkill)
                    {
                        card.IsFaceUp = false;
                        seat.Hand.Add(card);
                        hands[sampledPlayer.PlayerId].Add(card);
                    }
                    else seat.FaceUpCards.Add(card);
                }
            }

            for (int slot = 0; slot < world.Preservation.Count; slot++)
            {
                var card = CreateCard(nextCardId++, world.Preservation[slot], CardZone.Preservation, -1, false);
                state.PreservationZone.Add(card);
                preservation.Add(card);
            }

            for (int i = 0; i < observation.PublicHistory.Count; i++)
            {
                if (i == replayActionHistoryIndex) continue;
                var item = observation.PublicHistory[i];
                state.PublicActionHistory.Add(new PublicActionRecord
                {
                    TurnCount = item.TurnCount,
                    ActorPlayerId = item.ActorPlayerId,
                    TargetPlayerId = item.TargetPlayerId,
                    ActionType = item.ActionType.GetValueOrDefault(),
                    HasPublicCardType = item.PublicCardType.HasValue,
                    PublicCardType = item.PublicCardType.GetValueOrDefault()
                });
            }

            var knowledge = new PlayerKnowledgeTracker(seatCount);
            for (int playerId = 0; playerId < seatCount; playerId++)
            {
                knowledge.ObserveAll(playerId, hands[playerId]);
                foreach (var card in state.Players[playerId].FaceUpCards)
                    knowledge.ObserveByAll(card);
            }

            foreach (var observedPlayer in observation.Players)
                foreach (var known in observedPlayer.KnownCards)
                {
                    var card = FindSampledCard(known, hands, doubts, preservation);
                    if (card != null) knowledge.ObserveCard(observation.ViewerPlayerId, card);
                }
            foreach (var known in observation.PreservationCards)
                if (known.Type.HasValue && known.SlotIndex >= 0 && known.SlotIndex < preservation.Count)
                    knowledge.ObserveCard(observation.ViewerPlayerId, preservation[known.SlotIndex]);
            foreach (var own in observation.OwnHand)
            {
                var hand = hands[observation.ViewerPlayerId];
                if (own.IsExposedPrisoner && own.SlotIndex >= 0 && own.SlotIndex < hand.Count)
                    knowledge.MarkPrisonerExposed(observation.ViewerPlayerId, hand[own.SlotIndex]);
            }

            var rootObservedPlayer = observation.Players.First(item => item.PlayerId == observation.ViewerPlayerId);
            if (!AssignUnlocatedKnowledge(rootObservedPlayer.UnlocatedKnownTypes, observation.ViewerPlayerId,
                hands, doubts, preservation, knowledge, seed)) return null;

            foreach (var check in observation.TopStudentChecks)
                knowledge.RecordTopStudentCheck(observation.ViewerPlayerId, check.TurnCount,
                    check.UserPlayerId, check.ResponderPlayerIds.ToList(), check.LockedNonResponderPlayerIds);
            knowledge.RestoreActiveTopStudentResponders(observation.ViewerPlayerId, observation.ActiveTopStudentResponders);

            var agents = new IPlayerAgent[seatCount];
            int heldActionActorId = replayChoice == null ? observation.ViewerPlayerId : state.CurrentTurnPlayerId;
            HoldingRootActionAgent rootAgent = null;
            for (int playerId = 0; playerId < agents.Length; playerId++)
            {
                var player = observation.Players.First(item => item.PlayerId == playerId);
                var profile = playerId == observation.ViewerPlayerId
                    ? rootProfile
                    : AIPersonalityProfile.CreateDefault(player.Personality == AIPersonality.Human
                        ? AIPersonality.SteadyHarmonizer : player.Personality);
                int agentSeed = unchecked(seed + playerId * 104729);
                IAIPlayerPolicy policy = playerId == observation.ViewerPlayerId
                    ? replayChoice == null
                        ? (IAIPlayerPolicy)new RootActionOverridePolicy(playerId, rootAction, profile, agentSeed, bonusStudentWins)
                        : new SkillReplayPolicy(playerId, replaySkillActorId, replaySkillCardType,
                            null, replayChoice, profile, agentSeed,
                            replayTargetPlayerId, replayTargetPrompt, priorZoneChoice, priorZonePickKind, bonusStudentWins)
                    : replayChoice != null && playerId == replaySkillActorId
                        ? new SkillReplayPolicy(playerId, replaySkillActorId, replaySkillCardType,
                            rootAction, null, profile, agentSeed,
                            replayTargetPlayerId, replayTargetPrompt, priorZoneChoice, priorZonePickKind, bonusStudentWins)
                        : (IAIPlayerPolicy)new MemoryAIStrategy(profile, agentSeed, enableOutcomeSearch: false, bonusStudentWins: bonusStudentWins);
                var agent = new MemoryAIPlayerAgent(playerId, profile, agentSeed, policy);
                if (playerId == heldActionActorId)
                {
                    rootAgent = new HoldingRootActionAgent(agent);
                    agents[playerId] = rootAgent;
                }
                else agents[playerId] = agent;
            }

            var engine = new GameRulesEngine();
            engine.LoadCustomStateForTest(state, knowledge, agents, seed);
            engine.StepSingleTurn();
            string recoveryDetails = "根行动未能经由规则决策检查点恢复。"
                    + $" phase={state.Phase}, turn={state.TurnCount}/{state.MaxTurnLimit}, current={state.CurrentTurnPlayerId}, "
                    + $"root={observation.ViewerPlayerId}, replay={replayChoice?.Stage.ToString() ?? "TurnAction"}, "
                    + $"skillActor={replaySkillActorId}, skill={replaySkillCardType?.ToString() ?? "none"}, "
                    + $"pending={engine.PendingDecision?.DecisionKind.ToString() ?? "none"}, "
                    + $"capturedAction={rootAgent?.PendingTurnAction != null}, hands={string.Join(",", state.Players.Select(player => player.Hand.Count))}, "
                    + $"faceUp={string.Join(",", state.Players.Select(player => player.FaceUpCards.Count))}, "
                    + $"preservation={state.PreservationZone.Count}, doubts={string.Join(",", state.Players.Select(player => player.DoubtCards.Count))}.";
            if (rootAgent?.PendingTurnAction != null)
            {
                if (engine.PendingDecision == null
                    || engine.PendingDecision.DecisionKind != PendingDecisionKind.TurnAction
                    || !engine.ResumePendingTurnAction(rootAgent.PendingTurnAction))
                    throw new InvalidOperationException(recoveryDetails);
            }
            else if (engine.PendingDecision != null
                || state.Phase == GamePhase.InProgress && state.TurnCount == observation.TurnCount)
            {
                throw new InvalidOperationException(recoveryDetails);
            }
            engine.RunToCompletion();
            if (state.Phase != GamePhase.Endgame || engine.LastEndgameResult == null)
                throw new InvalidOperationException($"规则模拟未能到达真实终局：phase={state.Phase}, turn={state.TurnCount}/{state.MaxTurnLimit}, "
                    + $"root={observation.ViewerPlayerId}, current={state.CurrentTurnPlayerId}, pending={engine.PendingDecision?.DecisionKind.ToString() ?? "none"}。");
            return AIStrategyRules.OutcomeReward(engine.LastEndgameResult, observation.ViewerPlayerId, bonusStudentWins);
        }

        private static CardInstance FindSampledCard(ObservedCard known, List<CardInstance>[] hands,
            List<CardInstance>[] doubts, List<CardInstance> preservation)
        {
            if (known.OwnerPlayerId == -1 && known.Zone == CardZone.Preservation)
                return known.SlotIndex >= 0 && known.SlotIndex < preservation.Count ? preservation[known.SlotIndex] : null;
            if (known.OwnerPlayerId < 0 || known.OwnerPlayerId >= hands.Length) return null;
            if (known.Zone == CardZone.FaceUp)
                return null;
            var cards = known.Zone == CardZone.Hand ? hands[known.OwnerPlayerId]
                : known.Zone == CardZone.Doubt ? doubts[known.OwnerPlayerId] : null;
            return cards != null && known.SlotIndex >= 0 && known.SlotIndex < cards.Count
                ? cards[known.SlotIndex] : null;
        }

        private static CardInstance CreateCard(int id, CardType type, CardZone zone, int ownerId, bool infectionTriggered)
        {
            var card = CardInstance.Create(id, type);
            card.Zone = zone;
            card.OwnerPlayerId = ownerId;
            card.IsFaceUp = zone == CardZone.FaceUp;
            card.HasTriggeredInfection = infectionTriggered;
            return card;
        }

        private static bool AssignUnlocatedKnowledge(IReadOnlyList<CardType> unlocatedTypes, int viewerId,
            List<CardInstance>[] hands, List<CardInstance>[] doubts, List<CardInstance> preservation,
            PlayerKnowledgeTracker knowledge, int seed)
        {
            var random = new Random(seed ^ 0x2c9277b5);
            var available = new List<CardInstance>();
            for (int playerId = 0; playerId < hands.Length; playerId++)
            {
                if (playerId != viewerId)
                    available.AddRange(hands[playerId]);
                available.AddRange(doubts[playerId]);
            }
            available.AddRange(preservation);
            available.RemoveAll(card => knowledge.TryGetLocatedKnownType(viewerId, card.InstanceId, out _));

            foreach (var type in unlocatedTypes)
            {
                var candidates = available.Where(card => card.Type == type).ToList();
                if (candidates.Count == 0) return false;
                var selected = candidates[random.Next(candidates.Count)];
                available.Remove(selected);
                knowledge.ObserveUnlocatedCard(viewerId, selected);
            }
            return true;
        }

        private static int CompareReward(CandidateScore left, CandidateScore right, bool bonusStudentWins)
        {
            double leftReward = (double)left.Reward / left.Samples;
            double rightReward = (double)right.Reward / right.Samples;
            // 策略偏好不能把所有样本都输的候选推到仍有获胜样本的行动之前。
            if ((leftReward == 0) != (rightReward == 0)) return leftReward.CompareTo(rightReward);
            int maxReward = bonusStudentWins ? 2 : 1;
            // 每个样本都达到最高收益时，不为偏好牺牲已有的确定路线。
            if ((leftReward == maxReward) != (rightReward == maxReward)) return leftReward.CompareTo(rightReward);
            int comparison = Math.Min(maxReward, leftReward + left.PreferenceBonus)
                .CompareTo(Math.Min(maxReward, rightReward + right.PreferenceBonus));
            if (comparison != 0) return comparison;
            comparison = leftReward.CompareTo(rightReward);
            return comparison != 0 ? comparison : left.PreferenceBonus.CompareTo(right.PreferenceBonus);
        }

        private static int CompareTieBreak(CandidateScore left, CandidateScore right, PlayerObservation observation, AIBottomCardPlan plan)
        {
            bool needsPreservation = AIMultiSeatTactics.Applies(observation) ? !plan.HarmonyReady
                : observation.PreservationCards.Sum(card => card.Value.GetValueOrDefault()) < observation.PreservationThreshold;
            int leftPreference = GetActionPreference(left, observation, needsPreservation);
            int rightPreference = GetActionPreference(right, observation, needsPreservation);
            int comparison = leftPreference.CompareTo(rightPreference);
            if (comparison != 0) return comparison;

            int leftCardValue = left.Card.Value.GetValueOrDefault();
            int rightCardValue = right.Card.Value.GetValueOrDefault();
            if (left.ActionType == PlayActionType.Preservation && right.ActionType == PlayActionType.Preservation
                && needsPreservation && leftCardValue != rightCardValue)
                return leftCardValue.CompareTo(rightCardValue);
            if (left.Card.SelectionToken != right.Card.SelectionToken)
                return right.Card.SelectionToken.CompareTo(left.Card.SelectionToken);
            if (left.ActionType != right.ActionType)
                return right.ActionType.CompareTo(left.ActionType);
            return right.TargetPlayerId.CompareTo(left.TargetPlayerId);
        }

        private static int GetActionPreference(CandidateScore candidate, PlayerObservation observation, bool needsPreservation)
        {
            if (candidate.ActionType == PlayActionType.Doubt)
                return candidate.Card.Value.GetValueOrDefault() > 0
                    ? AIStrategyRules.DoubtEvidence(observation,
                        observation.Players.FirstOrDefault(player => player.PlayerId == candidate.TargetPlayerId))
                    : -1;
            if (needsPreservation && candidate.ActionType == PlayActionType.Preservation
                && candidate.Card.Value.GetValueOrDefault() > 0) return 3;
            return 1;
        }

        private static string SelectDialogue(AIPersonalityProfile profile, PlayActionType actionType, int seed)
        {
            string line = CharacterDialogueCatalog.SelectTurnDialogue(
                profile?.AvatarId, profile, actionType, null, null, seed);
            if (!string.IsNullOrEmpty(line)) return line;
            List<string> lines = actionType == PlayActionType.Preservation ? profile?.PreservationLines
                : actionType == PlayActionType.Doubt ? profile?.DoubtLines : profile?.SkillLines;
            if (lines == null || lines.Count == 0) return string.Empty;
            var random = new Random(seed ^ 0x5f3759df);
            return lines[random.Next(lines.Count)];
        }
    }
}
