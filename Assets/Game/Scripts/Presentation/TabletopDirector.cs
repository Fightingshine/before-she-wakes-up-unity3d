using System;
using System.Collections;
using System.Collections.Generic;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdHer.Presentation
{
    /// <summary>
    /// 3D 桌游导演总控：连接纯 C# GameRulesEngine 与 Unity 3D 实体卡牌、音频、UI 弹窗和原子存档。
    /// 通过事件门控队列保证每段动画完整播放后才继续规则推进，彻底杜绝状态竞态与输入穿透。
    /// </summary>
    public class TabletopDirector : MonoBehaviour
    {
        [Header("场景核心组件引用")]
        [SerializeField] private TableSlotLayout slotLayout;
        [SerializeField] private TableRaycastController raycastController;
        [SerializeField] private TableAtmosphereController atmosphereController;
        [SerializeField] private GameHUDController hudController;
        [SerializeField] private SkillPromptModal skillModal;
        [SerializeField] private ActionLogPanel actionLogPanel;
        [SerializeField] private EndgameOverlayController endgameOverlay;

        public GameRulesEngine Engine { get; private set; }
        public GameConfigSO Config { get; private set; }
        public int SeatCount { get; private set; } = GameState.DefaultPlayerCount;
        public int HumanSeat { get; private set; }
        public bool DemoXrayMode { get; private set; }
        public bool FastSpeedMode { get; private set; }
        public bool IsAnimating { get; private set; }
        public bool IsTutorialMatch { get; private set; }
        public bool DebugPerspectiveMode => _debugModeActive;
        public int ActiveViewSeat => _debugModeActive && _debugViewSeat >= 0 && _debugViewSeat < SeatCount ? _debugViewSeat : HumanSeat;
        private bool IsTutorialModalBlocking => IsTutorialMatch && _tutorialSession != null && _tutorialSession.IsWaitingMidExplanation;

        public int ToDisplaySeat(int logicalSeat) => logicalSeat < 0 ? -1 : (logicalSeat - HumanSeat + SeatCount) % SeatCount;
        public int ToLogicalSeat(int displaySeat) => (displaySeat + HumanSeat) % SeatCount;

        private readonly Dictionary<int, CardView> _cardViews = new Dictionary<int, CardView>();
        private HumanPlayerAgent _humanAgent;
        private readonly MemoryAIPlayerAgent[] _aiAgentsBySeat = new MemoryAIPlayerAgent[GameState.MaxPlayerCount];
        private CardView _selectedHandCard;
        private bool _skipEndgameAnimRequested;
        private Action<int> _pendingPlayerTargetCallback;
        private List<int> _pendingPlayerTargetCandidates;
        private readonly string[] _lastSpokenLines = new string[GameState.MaxPlayerCount];
        private int _hoveredStudentSeat = -1;
        private MatchReplayRecord _lastCompletedReplay;
        private EndgameResult _lastEndgameResult;
        private TabletopReplayController _inPlaceReplay;
        private DebugPerspectiveOverlay _debugOverlay;
        private bool _debugModeActive;
        private int _debugViewSeat = -1;
        private bool _raycastSubscribed;
        private TutorialGuideSession _tutorialSession;
        private TutorialOverlayController _tutorialOverlay;
        private Action _pendingTutorialContinue;

        private float SpeedDivisor => (FastSpeedMode && Config != null) ? Mathf.Max(1f, Config.DemoSpeedMultiplier) : 1f;

        public void BindReferences(
            TableSlotLayout layout,
            TableRaycastController raycast,
            TableAtmosphereController atmosphere,
            GameHUDController hud,
            SkillPromptModal modal,
            ActionLogPanel logPanel,
            EndgameOverlayController endgame)
        {
            slotLayout = layout;
            raycastController = raycast;
            atmosphereController = atmosphere;
            hudController = hud;
            skillModal = modal;
            actionLogPanel = logPanel;
            endgameOverlay = endgame;
        }

        private void Start()
        {
            Config = ResourceLoader.LoadGameConfig();
            AudioManager.EnsureInstance().PlayBgm();
            if (ReplayLaunchContext.HasPendingReplay)
            {
                var pendingRecord = ReplayLaunchContext.ConsumePending(out _);
                if (endgameOverlay != null) endgameOverlay.Hide();
                var replay = gameObject.AddComponent<TabletopReplayController>();
                replay.BeginReplay(
                    pendingRecord,
                    Config,
                    slotLayout,
                    raycastController,
                    hudController,
                    actionLogPanel,
                    onExit: () =>
                    {
                        AudioManager.EnsureInstance().PlayUiClick();
                        SceneTransitionOverlay.EnsureInstance().LoadSceneAsync("MainMenuScene");
                    });
                enabled = false;
                return;
            }
            if (LanRoomConnection.Existing is LanRoomConnection lan && lan.InLanTable)
            {
                gameObject.AddComponent<LanTabletopSession>().Bind(lan, this, Config, slotLayout, raycastController,
                    hudController, skillModal, endgameOverlay, actionLogPanel);
                enabled = false; // 联机只使用收到的视图，不启动本机单人规则或存档。
                return;
            }

            var profile = SaveManager.LoadProfile(Config);
            FastSpeedMode = profile.FastDemoSpeed;

            SubscribeRaycast();

            if (hudController != null)
            {
                hudController.Initialize(this);
                hudController.SetSpeedButtonState(FastSpeedMode);
                hudController.SetDemoXrayState(DemoXrayMode);
            }

            if (endgameOverlay != null)
            {
                endgameOverlay.Hide();
            }

            StartCoroutine(BootMatchRoutine());
        }

        private void SubscribeRaycast()
        {
            if (raycastController == null || _raycastSubscribed) return;
            _raycastSubscribed = true;
            raycastController.OnCardHovered += HandleCardHovered;
            raycastController.OnCardClicked += HandleCardClicked;
            raycastController.OnStudentHovered += HandleStudentHovered;
            raycastController.OnDoubtZoneClicked += HandleDoubtZoneClicked;
            raycastController.OnPlayerTargetClicked += HandlePlayerTargetClicked;
            raycastController.OnCancelRequested += HandleCancelSelection;
        }

        private void UnsubscribeRaycast()
        {
            if (raycastController == null || !_raycastSubscribed) return;
            _raycastSubscribed = false;
            raycastController.OnCardHovered -= HandleCardHovered;
            raycastController.OnCardClicked -= HandleCardClicked;
            raycastController.OnStudentHovered -= HandleStudentHovered;
            raycastController.OnDoubtZoneClicked -= HandleDoubtZoneClicked;
            raycastController.OnPlayerTargetClicked -= HandlePlayerTargetClicked;
            raycastController.OnCancelRequested -= HandleCancelSelection;
        }

        private void Update()
        {
            if (_inPlaceReplay != null && _inPlaceReplay.IsActive) return;

            // 安卓系统返回键 / ESC 逐级关闭浮层或取消选牌
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (hudController != null && hudController.TryConsumeBackKey())
                    return;
                if (actionLogPanel != null && actionLogPanel.TryCloseJournalOnBack())
                    return;
                if (_debugModeActive)
                {
                    ExitDebugPerspectiveMode(restoreVisuals: true);
                    return;
                }
                if (atmosphereController != null && atmosphereController.IsTouchPeekActive)
                {
                    atmosphereController.SetTouchPeek(false);
                    hudController?.SetTouchPeekState(false);
                    return;
                }
                if (_selectedHandCard != null || (raycastController != null && raycastController.IsSelectingDoubtZone))
                {
                    HandleCancelSelection();
                    return;
                }
            }

            // F2 一键切换透视视角
            if (Input.GetKeyDown(KeyCode.F2))
            {
                ToggleDemoXrayMode();
            }

            // F3 一键进入/退出调试视角模式；开启后按 1~N 切入任意人物视角，按 0 返回己方视角
            if (Engine != null && Engine.State != null && Engine.State.Phase == GamePhase.InProgress)
            {
                DebugPerspectiveOverlay.HandleHotkeys(
                    ref _debugModeActive,
                    SeatCount,
                    HumanSeat,
                    ToggleDebugPerspectiveMode,
                    SetDebugPerspectiveSeat);
            }
        }

        private DebugPerspectiveOverlay EnsureDebugOverlay()
        {
            if (_debugOverlay != null) return _debugOverlay;
            Transform canvas = hudController != null ? hudController.transform : FindObjectOfType<Canvas>()?.transform;
            if (canvas == null) return null;
            _debugOverlay = DebugPerspectiveOverlay.Create(canvas, SetDebugPerspectiveSeat, () => ExitDebugPerspectiveMode(restoreVisuals: true));
            return _debugOverlay;
        }

        private string[] GetSeatDisplayNames()
        {
            var names = new string[SeatCount];
            for (int i = 0; i < SeatCount; i++)
            {
                names[i] = Engine != null && Engine.State != null && i < Engine.State.Players.Length
                    ? Engine.State.Players[i].SeatName
                    : $"{i + 1}号位";
            }
            return names;
        }

        public void ToggleDebugPerspectiveMode()
        {
            if (Engine == null || Engine.State == null || Engine.State.Phase != GamePhase.InProgress) return;
            AudioManager.EnsureInstance().PlayUiClick();
            if (_debugModeActive)
            {
                ExitDebugPerspectiveMode(restoreVisuals: true);
                return;
            }
            _debugModeActive = true;
            _debugViewSeat = HumanSeat;
            EnsureDebugOverlay()?.Show(GetSeatDisplayNames(), HumanSeat, ActiveViewSeat);
        }

        public void SetDebugPerspectiveSeat(int seatIndex)
        {
            if (!_debugModeActive || Engine == null || Engine.State == null) return;
            int clamped = Mathf.Clamp(seatIndex, 0, SeatCount - 1);
            if (_debugViewSeat == clamped)
            {
                _debugOverlay?.UpdateState(GetSeatDisplayNames(), HumanSeat, ActiveViewSeat);
                return;
            }

            _debugViewSeat = clamped;
            if (ActiveViewSeat != HumanSeat)
            {
                ClearCardSelection();
            }

            hudController?.HideStudentDossier();
            hudController?.HideCardInspector();
            actionLogPanel?.HideAllBubbles();
            ApplyActiveViewSeatVisuals(instantCamera: false);
            _debugOverlay?.UpdateState(GetSeatDisplayNames(), HumanSeat, ActiveViewSeat);

            if (ActiveViewSeat == HumanSeat && _humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsAnimating)
            {
                hudController?.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
            }
        }

        private void ExitDebugPerspectiveMode(bool restoreVisuals)
        {
            if (!_debugModeActive) return;
            bool wasOtherSeat = ActiveViewSeat != HumanSeat;
            _debugModeActive = false;
            _debugViewSeat = -1;
            _debugOverlay?.Hide();
            if (!restoreVisuals) return;

            if (wasOtherSeat)
            {
                hudController?.HideStudentDossier();
                hudController?.HideCardInspector();
                actionLogPanel?.HideAllBubbles();
                ApplyActiveViewSeatVisuals(instantCamera: false);
                if (_humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsAnimating)
                {
                    hudController?.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
                }
            }
        }

        private void ApplyActiveViewSeatVisuals(bool instantCamera)
        {
            int viewSeat = ActiveViewSeat;
            if (slotLayout != null) slotLayout.SetActiveViewSeat(viewSeat);
            if (atmosphereController != null) atmosphereController.SetViewSeat(viewSeat, instant: instantCamera);
            SeatedStudentController.BroadcastCameraSeat(viewSeat);
            if (Engine != null && Engine.State != null && !IsAnimating)
            {
                SnapAllCardsToStatePositions();
            }
            RefreshAllCardVisualStates();
        }

        private void OnDestroy()
        {
            if (Engine != null) Engine.Cancel();
            UnsubscribeRaycast();
        }

        private IEnumerator BootMatchRoutine()
        {
            // 异步预热全部 15 张卡面贴图（覆盖 L11 Resources.LoadAsync）
            yield return ResourceLoader.PreloadAllCardTexturesAsync();

            Engine = new GameRulesEngine();
            IsTutorialMatch = TutorialMatchContext.ConsumePending();
            Engine.EnableReplayRecording(!IsTutorialMatch);
            Engine.OnGameEventGate += HandleEngineEventWithGate;

            if (IsTutorialMatch)
            {
                TutorialScenarioBuilder.CreateTutorialState(out var tutState, out var tutKnowledge);
                SeatCount = tutState.SeatCount;
                HumanSeat = TutorialScenarioBuilder.HumanSeatId;
                _tutorialSession = new TutorialGuideSession();
                Transform canvas = hudController != null ? hudController.transform : FindObjectOfType<Canvas>()?.transform;
                if (canvas != null)
                {
                    _tutorialOverlay = TutorialOverlayController.Create(
                        canvas,
                        onPrevSlide: OnTutorialPrevSlide,
                        onNextOrContinue: OnTutorialNextOrContinue,
                        onSkipBriefing: OnTutorialSkipBriefing,
                        onSkipGuidance: OnTutorialSkipGuidance,
                        onReviewRules: () => hudController?.OpenRulesGuide(RulesGuideModal.TabBackground),
                        onExitTutorial: ReturnToMainMenu);
                }
                var tutorialAgents = BuildAgentsForSeats(HumanSeat, tutState);
                Engine.StartCustomMatch(tutState, tutKnowledge, tutorialAgents, TutorialScenarioBuilder.TutorialSeed, autoRunFirstTurn: true);
                yield break;
            }

            bool shouldContinue = SaveManager.LoadSavedMatchOnEnterTabletop && SaveManager.HasActiveMatchSnapshot();
            SaveManager.LoadSavedMatchOnEnterTabletop = false;

            if (shouldContinue)
            {
                var snap = SaveManager.LoadMatchSnapshot();
                if (snap != null && snap.State != null && snap.State.Players != null && MatchRulePreset.IsSupported(snap.State.SeatCount))
                {
                    SeatCount = snap.State.SeatCount;
                    int restoredHuman = 0;
                    for (int s = 0; s < SeatCount; s++)
                    {
                        if (snap.State.Players[s] != null && snap.State.Players[s].IsHuman)
                        {
                            restoredHuman = s;
                            break;
                        }
                    }

                    HumanSeat = restoredHuman;
                    var restoredAgents = BuildAgentsForSeats(HumanSeat, snap.State);
                    Engine.RestoreFromSnapshot(snap, restoredAgents, autoRun: true);
                    yield break;
                }
            }

            // 按当前场景几何配置（或场景名）确定本局人数（3 / 4 / 5 / 6 人）
            if (slotLayout != null && MatchRulePreset.IsSupported(slotLayout.SeatCount))
                SeatCount = slotLayout.SeatCount;
            else
                SeatCount = MatchRulePreset.ResolvePlayerCountFromSceneName(SceneManager.GetActiveScene().name);

            // 进入新牌局时随机分配玩家逻辑座次（1~N 号位），先抽定 9 人池角色，再为每席 AI 匹配专属角色台词与人设
            HumanSeat = Config.FixedSeedOverride >= 0
                ? new System.Random(Config.FixedSeedOverride).Next(SeatCount)
                : UnityEngine.Random.Range(0, SeatCount);

            var soloIdentities = MatchAvatarPresenter.CreateSoloIdentities(HumanSeat, SeatCount);
            var profilesBySeat = new AIPersonalityProfile[SeatCount];
            var agents = BuildAgentsForSeats(HumanSeat, null, soloIdentities, profilesBySeat);

            Engine.StartNewMatch(
                agents,
                seed: Config.FixedSeedOverride,
                preservationThreshold: Config.GetPreservationThreshold(SeatCount),
                maxTurnLimit: Config.GetMaxTurnLimit(SeatCount),
                autoRunFirstTurn: true,
                identities: soloIdentities);

            if (Engine.State != null)
            {
                for (int s = 0; s < SeatCount; s++)
                {
                    if (s != HumanSeat && profilesBySeat[s] != null)
                        Engine.State.Players[s].Personality = profilesBySeat[s].Personality;
                }
            }
        }

        private IPlayerAgent[] BuildAgentsForSeats(
            int humanSeat,
            GameState restoredState,
            MatchSeatIdentity[] newIdentities = null,
            AIPersonalityProfile[] assignedProfiles = null)
        {
            Array.Clear(_aiAgentsBySeat, 0, _aiAgentsBySeat.Length);
            _humanAgent = new HumanPlayerAgent(humanSeat, this, hudController, skillModal);

            var personalityPool = new List<AIPersonality>
            {
                AIPersonality.SteadyHarmonizer,
                AIPersonality.AggressiveSuspector,
                AIPersonality.CunningDisruptor
            };

            if (restoredState == null)
            {
                for (int i = personalityPool.Count - 1; i > 0; i--)
                {
                    int j = Config.FixedSeedOverride >= 0
                        ? new System.Random(Config.FixedSeedOverride ^ (i * 197 + 31)).Next(i + 1)
                        : UnityEngine.Random.Range(0, i + 1);
                    (personalityPool[i], personalityPool[j]) = (personalityPool[j], personalityPool[i]);
                }
            }

            var agents = new IPlayerAgent[SeatCount];
            int poolCursor = 0;
            for (int s = 0; s < SeatCount; s++)
            {
                if (s == humanSeat)
                {
                    agents[s] = _humanAgent;
                    continue;
                }

                string avatarId = null;
                if (newIdentities != null && s < newIdentities.Length && newIdentities[s] != null)
                    avatarId = newIdentities[s].AvatarId;
                else if (restoredState != null && s < restoredState.Players.Length && restoredState.Players[s] != null)
                    avatarId = restoredState.Players[s].AvatarId;

                AIPersonality personality;
                if (restoredState != null && s < restoredState.Players.Length && restoredState.Players[s] != null
                    && restoredState.Players[s].Personality != AIPersonality.Human)
                {
                    personality = restoredState.Players[s].Personality;
                }
                else
                {
                    // 优先采用该角色设定对应的本命性格，保留角色独特气质与多席差异
                    personality = !string.IsNullOrEmpty(avatarId)
                        ? CharacterDialogueCatalog.GetDefaultPersonality(avatarId, personalityPool[poolCursor % personalityPool.Count])
                        : personalityPool[poolCursor % personalityPool.Count];
                }
                poolCursor++;

                var profile = !string.IsNullOrEmpty(avatarId)
                    ? AIPersonalityProfile.CreateForAvatar(avatarId, personality)
                    : AIPersonalityProfile.CreateDefault(personality);

                var ai = new MemoryAIPlayerAgent(s, profile, bonusStudentWins: Config.AiBonusStudentWins);
                _aiAgentsBySeat[s] = ai;
                if (assignedProfiles != null && s < assignedProfiles.Length) assignedProfiles[s] = profile;
                agents[s] = ai;
            }
            return agents;
        }

        public void ToggleFastSpeedMode()
        {
            FastSpeedMode = !FastSpeedMode;
            AudioManager.EnsureInstance().PlayUiClick();
            var profile = SaveManager.LoadProfile(Config);
            profile.FastDemoSpeed = FastSpeedMode;
            SaveManager.SaveProfile(profile);
            if (hudController != null) hudController.SetSpeedButtonState(FastSpeedMode);
        }

        public void ToggleDemoXrayMode()
        {
            DemoXrayMode = !DemoXrayMode;
            AudioManager.EnsureInstance().PlayUiClick();
            if (hudController != null) hudController.SetDemoXrayState(DemoXrayMode);
            RefreshAllCardVisualStates();
            RefreshDemoReasoningOverlay();
        }

        public void ToggleTouchPeek()
        {
            if (atmosphereController == null) return;
            atmosphereController.ToggleTouchPeek();
            AudioManager.EnsureInstance().PlayUiClick();
            hudController?.SetTouchPeekState(atmosphereController.IsTouchPeekActive);
        }

        public void RequestSkipEndgameAnimation()
        {
            _skipEndgameAnimRequested = true;
        }

        public void RestartNewMatch()
        {
            if (LanRoomConnection.Existing is LanRoomConnection lan && lan.InLanTable)
            { lan.ReturnToLobby(); return; }
            AudioManager.EnsureInstance().PlayUiClick();
            if (IsTutorialMatch)
            {
                TutorialMatchContext.LaunchTutorialMatch();
                return;
            }
            SaveManager.ClearMatchSnapshot();
            SaveManager.LoadSavedMatchOnEnterTabletop = false;
            SaveManager.SelectedPlayerCountForNewMatch = SeatCount;
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync(MatchRulePreset.GetSceneName(SeatCount));
        }

        private void OnTutorialPrevSlide()
        {
            if (!IsTutorialMatch || _tutorialSession == null) return;
            if (_tutorialSession.PrevBriefingSlide())
            {
                RefreshTutorialOverlay();
            }
        }

        private void OnTutorialNextOrContinue()
        {
            if (!IsTutorialMatch || _tutorialSession == null) return;
            if (_tutorialSession.Stage == TutorialStage.RuleBriefing)
            {
                bool stayedInBriefing = _tutorialSession.NextBriefingSlide();
                RefreshTutorialOverlay();
                if (!stayedInBriefing && _humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsAnimating)
                {
                    SetHumanTurnInteractive(true);
                }
                return;
            }

            if (_tutorialSession.Stage == TutorialStage.ExplainTopStudentReveal
                || _tutorialSession.Stage == TutorialStage.ExplainEndgameLock)
            {
                _tutorialSession.AcknowledgeMidExplanation();
                RefreshTutorialOverlay();
                var resume = _pendingTutorialContinue;
                _pendingTutorialContinue = null;
                resume?.Invoke();
            }
        }

        private void OnTutorialSkipBriefing()
        {
            if (!IsTutorialMatch || _tutorialSession == null) return;
            _tutorialSession.BeginLessons();
            RefreshTutorialOverlay();
            if (_humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsAnimating)
            {
                SetHumanTurnInteractive(true);
            }
        }

        private void OnTutorialSkipGuidance()
        {
            if (!IsTutorialMatch || _tutorialSession == null) return;
            _tutorialSession.SkipToFreePlay();
            RefreshTutorialOverlay();
            var resume = _pendingTutorialContinue;
            _pendingTutorialContinue = null;
            if (resume != null)
            {
                resume.Invoke();
            }
            else if (_humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsAnimating)
            {
                SetHumanTurnInteractive(true);
            }
        }

        private void RefreshTutorialOverlay()
        {
            if (!IsTutorialMatch || _tutorialSession == null || _tutorialOverlay == null || Engine == null) return;

            if (_tutorialSession.Stage == TutorialStage.RuleBriefing)
            {
                var slide = _tutorialSession.CurrentBriefingSlide;
                bool isLast = _tutorialSession.BriefingSlideIndex >= _tutorialSession.TotalBriefingSlides - 1;
                string btnLabel = isLast
                    ? "听懂了！开始实战演练 ① →"
                    : $"下一条规则（{_tutorialSession.BriefingSlideIndex + 2}/{_tutorialSession.TotalBriefingSlides}）→";
                _tutorialOverlay.ShowRuleSlide(
                    slide,
                    canGoPrev: _tutorialSession.BriefingSlideIndex > 0,
                    showSkipBriefing: !isLast,
                    primaryButtonLabel: btnLabel);
                if (slotLayout != null) slotLayout.SetActionPreviewZone(slide.TableHighlightZone);
                return;
            }

            var midSlide = _tutorialSession.GetMidExplanationSlide();
            if (midSlide.HasValue)
            {
                string label = _tutorialSession.Stage == TutorialStage.ExplainTopStudentReveal
                    ? "明白了！观察同学行动 →"
                    : "懂了！开始自由收官 →";
                _tutorialOverlay.ShowRuleSlide(
                    midSlide.Value,
                    canGoPrev: false,
                    showSkipBriefing: false,
                    primaryButtonLabel: label);
                if (slotLayout != null) slotLayout.SetActionPreviewZone(midSlide.Value.TableHighlightZone);
                return;
            }

            var prompt = _tutorialSession.GetCurrentPrompt(Engine.State, HumanSeat);
            _tutorialOverlay.ShowLesson(prompt, showSkipButton: _tutorialSession.IsActionGuided);

            // 仅在玩家未选牌且未进入怀疑选人时，用柔和桌面光圈指引当前课程对应的目标区域
            if (_selectedHandCard == null && (raycastController == null || (!raycastController.IsSelectingDoubtZone && !raycastController.IsSelectingPlayerTarget)))
            {
                int glow = (prompt.TableHighlightZone == 1 || prompt.TableHighlightZone == 2) ? prompt.TableHighlightZone : 0;
                if (slotLayout != null) slotLayout.SetActionPreviewZone(glow);
            }
        }

        private bool CheckTutorialActionAllowed(PlayActionType action)
        {
            if (!IsTutorialMatch || _tutorialSession == null || _selectedHandCard == null || Engine == null) return true;
            if (_tutorialSession.ValidateHumanAction(Engine.State, HumanSeat, _selectedHandCard.CardType, action, out string feedback))
            {
                _tutorialOverlay?.ClearFeedback();
                return true;
            }
            _tutorialOverlay?.ShowGuidanceFeedback(feedback);
            return false;
        }

        private void NotifyTutorialActionCommitted(PlayActionType action)
        {
            if (!IsTutorialMatch || _tutorialSession == null) return;
            _tutorialSession.NotifyHumanActionCommitted(action);
            // 若进入实战解读/收官说明阶段，等本回合完整动画与私密查验弹窗结束后在 TurnCompleted 边界再弹出解读卡
            if (!_tutorialSession.IsWaitingMidExplanation)
            {
                RefreshTutorialOverlay();
            }
        }

        public void ReturnToMainMenu()
        {
            if (LanRoomConnection.Existing is LanRoomConnection lan && lan.InLanTable)
            { lan.ReturnToLobby(); return; }
            AudioManager.EnsureInstance().PlayUiClick();
            if (Engine != null) Engine.Cancel();
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync("MainMenuScene");
        }

        public void OnHumanChooseFaceUp()
        {
            if (_selectedHandCard == null || _humanAgent == null) return;
            if (!CheckTutorialActionAllowed(PlayActionType.FaceUpSkill)) return;
            int cardId = _selectedHandCard.InstanceId;
            ClearCardSelection();
            NotifyTutorialActionCommitted(PlayActionType.FaceUpSkill);
            _humanAgent.SubmitTurnAction(new TurnActionChoice
            {
                CardInstanceId = cardId,
                ActionType = PlayActionType.FaceUpSkill
            });
        }

        public void OnHumanChoosePreservation()
        {
            if (_selectedHandCard == null || _humanAgent == null) return;
            if (!CheckTutorialActionAllowed(PlayActionType.Preservation)) return;
            int cardId = _selectedHandCard.InstanceId;
            ClearCardSelection();
            NotifyTutorialActionCommitted(PlayActionType.Preservation);
            _humanAgent.SubmitTurnAction(new TurnActionChoice
            {
                CardInstanceId = cardId,
                ActionType = PlayActionType.Preservation
            });
        }

        public void OnHumanChooseDoubtMode()
        {
            if (_selectedHandCard == null) return;
            if (!CheckTutorialActionAllowed(PlayActionType.Doubt)) return;
            AudioManager.EnsureInstance().PlayUiClick();
            if (slotLayout != null) slotLayout.SetActionPreviewZone(0);
            if (raycastController != null) raycastController.SetDoubtZoneSelectionMode(true);
            SeatedStudentController.BroadcastSelectableTargets(GetOpponentLogicalSeats(), isDoubtMode: true);
            if (hudController != null)
            {
                hudController.HideActionChoiceBar();
                hudController.SetDoubtTargetSelectionMode(true);
                hudController.ShowToast(Application.isMobilePlatform
                    ? "点击对手人物进行怀疑，点击空白处取消"
                    : "请直接点击画面中的对手人物进行怀疑（右键取消）");
            }
        }

        private List<int> GetOpponentLogicalSeats()
        {
            var list = new List<int>(SeatCount - 1);
            for (int s = 0; s < SeatCount; s++)
                if (s != HumanSeat) list.Add(s);
            return list;
        }

        /// <summary>
        /// 开启 3D 人物直接点选模式（供风纪委员/大小姐/班长/共犯等选人技能使用，不弹全屏遮罩框）。
        /// </summary>
        public void BeginHumanPlayerTargetSelection(string prompt, List<int> candidatePlayerIds, Action<int> onChosen)
        {
            _pendingPlayerTargetCallback = onChosen;
            _pendingPlayerTargetCandidates = candidatePlayerIds != null ? new List<int>(candidatePlayerIds) : GetOpponentLogicalSeats();

            ClearCardSelection();

            if (raycastController != null)
            {
                raycastController.InputEnabled = true;
                raycastController.SetPlayerTargetSelectionMode(true);
            }

            SeatedStudentController.BroadcastSelectableTargets(_pendingPlayerTargetCandidates, isDoubtMode: false);

            if (hudController != null)
            {
                bool canSelectSelf = _pendingPlayerTargetCandidates.Contains(HumanSeat);
                hudController.SetPlayerTargetSelectionMode(true, canSelectSelf ? new[] { 0 } : Array.Empty<int>(), isDoubtStyle: false);
                string suffix = canSelectSelf ? "（直接点击人物，或点击下方按钮选择自己）" : "（请直接点击画面中的人物进行选择）";
                hudController.ShowToast(prompt + suffix);
            }
        }

        /// <summary>
        /// 点击底部「选择自己」按钮时直接提交当前玩家真实逻辑席位。
        /// </summary>
        public void OnHumanClickSelfTarget()
        {
            OnHumanClickSeatBadge(HumanSeat);
        }

        /// <summary>
        /// 兼容点击任意学生证铭牌提交目标（参数为真实逻辑席位 0..3）。
        /// </summary>
        public void OnHumanClickSeatBadge(int logicalSeat)
        {
            if (_pendingPlayerTargetCallback != null)
            {
                HandlePlayerTargetClicked(logicalSeat);
                return;
            }
            if (raycastController != null && raycastController.IsSelectingDoubtZone)
            {
                HandleDoubtZoneClicked(logicalSeat);
            }
        }

        public void OnHumanClickOpponentBadgeForDoubt(int logicalSeat)
        {
            OnHumanClickSeatBadge(logicalSeat);
        }

        private void HandlePlayerTargetClicked(int logicalTarget)
        {
            if (_pendingPlayerTargetCallback == null) return;
            if (_pendingPlayerTargetCandidates != null && !_pendingPlayerTargetCandidates.Contains(logicalTarget)) return;

            AudioManager.EnsureInstance().PlayUiClick();
            var cb = _pendingPlayerTargetCallback;
            _pendingPlayerTargetCallback = null;
            _pendingPlayerTargetCandidates = null;

            if (raycastController != null)
            {
                raycastController.SetPlayerTargetSelectionMode(false);
                raycastController.InputEnabled = false;
            }

            SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: false);
            if (hudController != null)
            {
                hudController.SetPlayerTargetSelectionMode(false, null, isDoubtStyle: false);
                hudController.HideToast();
            }

            cb.Invoke(logicalTarget);
        }

        /// <summary>
        /// 供三枚行动印章悬停时联动点亮 3D 引导（0=无, 1=正面桌面光圈, 2=调和桌面光圈, 3=三位对手人物血红高亮）。
        /// </summary>
        public void PreviewActionZoneHover(int mode)
        {
            if (raycastController != null && (raycastController.IsSelectingDoubtZone || raycastController.IsSelectingPlayerTarget)) return;
            if (_selectedHandCard == null || _selectedHandCard.CardType == CardType.Prisoner) mode = 0;
            if (slotLayout != null) slotLayout.SetActionPreviewZone(mode == 3 ? 0 : mode);
            SeatedStudentController.BroadcastSelectableTargets(mode == 3 ? GetOpponentLogicalSeats() : null, isDoubtMode: true);
        }

        public void SetHumanTurnInteractive(bool interactive)
        {
            bool allowInput = interactive && !IsAnimating && !IsTutorialModalBlocking;
            if (raycastController != null)
            {
                raycastController.InputEnabled = allowInput;
                if (!allowInput) raycastController.SetDoubtZoneSelectionMode(false);
            }
            if (!allowInput)
            {
                ClearCardSelection();
            }
            else if (IsTutorialMatch)
            {
                RefreshTutorialOverlay();
            }
            RefreshAllCardVisualStates();
        }

        private void HandleStudentHovered(int logicalSeat)
        {
            _hoveredStudentSeat = logicalSeat;
            if (hudController == null) return;
            int viewSeat = ActiveViewSeat;
            if (logicalSeat < 0 || logicalSeat >= SeatCount || logicalSeat == viewSeat)
            {
                hudController.HideStudentDossier();
                return;
            }

            int screenSlot = (logicalSeat - viewSeat + SeatCount) % SeatCount;
            bool isActiveTurn = Engine != null
                && Engine.State.Phase == GamePhase.InProgress
                && Engine.State.CurrentTurnPlayerId == logicalSeat;
            string avatarId = Engine != null && Engine.State != null ? Engine.State.Players[logicalSeat].AvatarId : null;
            hudController.ShowStudentDossier(screenSlot, _lastSpokenLines[logicalSeat], isActiveTurn, avatarId, worldSeatId: logicalSeat);
        }

        private void HandleCardHovered(CardView card)
        {
            if (hudController == null) return;
            if (card == null)
            {
                hudController.HideCardInspector();
                return;
            }
            hudController.HideStudentDossier();

            int viewSeat = ActiveViewSeat;
            // 当前视角手牌、场上正面牌、或透视开启时可查看完整卡面详情
            bool canReveal = card.IsFaceUp
                || (card.CurrentZone == CardZone.Hand && card.OwnerPlayerId == viewSeat)
                || DemoXrayMode;

            if (canReveal)
            {
                hudController.ShowCardInspector(card.CardType, isFromMemory: false);
                return;
            }

            // 背面牌若在当前视角记忆追踪器中已知，则展示“记忆中已知的牌”
            if (Engine != null && Engine.Knowledge.TryGetLocatedKnownType(viewSeat, card.InstanceId, out var knownType))
            {
                hudController.ShowCardInspector(knownType, isFromMemory: true);
            }
            else
            {
                hudController.ShowUnknownCardInspector(card.CurrentZone);
            }
        }

        private void HandleCardClicked(CardView card)
        {
            if (_humanAgent == null || !_humanAgent.IsAwaitingTurnAction || IsTutorialModalBlocking) return;
            if (ActiveViewSeat != HumanSeat)
            {
                string viewName = Engine != null && Engine.State != null ? Engine.State.Players[ActiveViewSeat].SeatName : $"{ActiveViewSeat + 1}号位";
                hudController?.ShowToast(Application.isMobilePlatform
                    ? $"当前处于观察视角（{viewName}），请点顶部「返回己方视角」后出牌"
                    : $"当前处于调试视角（{viewName}），按 0 或 F3 返回己方视角后可出牌");
                return;
            }
            if (card == null || card.CurrentZone != CardZone.Hand || card.OwnerPlayerId != HumanSeat) return;

            AudioManager.EnsureInstance().PlayUiClick();

            if (_selectedHandCard == card)
            {
                ClearCardSelection();
                return;
            }

            if (_selectedHandCard != null) _selectedHandCard.SetSelected(false);
            _selectedHandCard = card;
            _selectedHandCard.SetSelected(true);

            bool isPrisoner = card.CardType == CardType.Prisoner;
            if (hudController != null)
            {
                hudController.ShowActionChoiceBar(card.CardType, canPlay: !isPrisoner);
            }
        }

        private void HandleDoubtZoneClicked(int logicalTarget)
        {
            if (_selectedHandCard == null || _humanAgent == null || !_humanAgent.IsAwaitingTurnAction) return;
            if (logicalTarget < 0 || logicalTarget >= SeatCount || logicalTarget == HumanSeat) return;
            int cardId = _selectedHandCard.InstanceId;
            ClearCardSelection();
            NotifyTutorialActionCommitted(PlayActionType.Doubt);
            _humanAgent.SubmitTurnAction(new TurnActionChoice
            {
                CardInstanceId = cardId,
                ActionType = PlayActionType.Doubt,
                TargetPlayerId = logicalTarget
            });
        }

        private void HandleCancelSelection()
        {
            if (raycastController != null && raycastController.IsSelectingDoubtZone)
            {
                raycastController.SetDoubtZoneSelectionMode(false);
                if (slotLayout != null) slotLayout.SetAllDoubtTargetsSelectable(false);
                SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: false);
                if (_selectedHandCard != null && hudController != null)
                {
                    hudController.SetDoubtTargetSelectionMode(false);
                    hudController.ShowActionChoiceBar(_selectedHandCard.CardType, _selectedHandCard.CardType != CardType.Prisoner);
                    hudController.HideToast();
                }
                return;
            }

            ClearCardSelection();
        }

        private void ClearCardSelection()
        {
            if (_selectedHandCard != null)
            {
                _selectedHandCard.SetSelected(false);
                _selectedHandCard = null;
            }
            if (slotLayout != null) slotLayout.SetActionPreviewZone(0);
            if (raycastController != null) raycastController.SetDoubtZoneSelectionMode(false);
            SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: false);
            if (hudController != null)
            {
                hudController.HideActionChoiceBar();
                hudController.SetDoubtTargetSelectionMode(false);
                hudController.HideToast();
            }
        }

        private void HandleEngineEventWithGate(GameEvent evt, Action onContinue)
        {
            StartCoroutine(ExecuteEventRoutine(evt, onContinue));
        }

        private IEnumerator ExecuteEventRoutine(GameEvent evt, Action onContinue)
        {
            IsAnimating = true;
            if (raycastController != null) raycastController.InputEnabled = false;

            switch (evt.EventType)
            {
                case GameEventType.MatchStarted:
                    ApplyMatchAvatars();
                    SeatedStudentController.BroadcastHoldingCards(-1, true);
                    yield return SpawnAndDealCardsRoutine(instant: false);
                    SyncAllHUD();
                    SeatedStudentController.BroadcastActiveSeat(Engine.State.CurrentTurnPlayerId);
                    if (actionLogPanel != null)
                    {
                        string selfName = Engine.State.Players[HumanSeat].SeatName;
                        if (SeatCount == 4)
                        {
                            actionLogPanel.AppendLog(
                                $"随机落座：你扮演【{selfName}】位于 {HumanSeat + 1} 号位（左：{Engine.State.Players[ToLogicalSeat(1)].SeatName} / 对面：{Engine.State.Players[ToLogicalSeat(2)].SeatName} / 右：{Engine.State.Players[ToLogicalSeat(3)].SeatName}）");
                        }
                        else
                        {
                            var peers = new List<string>(SeatCount - 1);
                            for (int off = 1; off < SeatCount; off++)
                                peers.Add(Engine.State.Players[ToLogicalSeat(off)].SeatName);
                            actionLogPanel.AppendLog(
                                $"随机落座（{SeatCount}人局）：你扮演【{selfName}】位于 {HumanSeat + 1} 号位（顺时针：{string.Join(" → ", peers)}）");
                        }
                        actionLogPanel.AppendLog(evt.Message);
                    }
                    // 开局落座后由先手 AI（若玩家先手则由左席 AI）说出一句贴合其人设的开场台词
                    if (actionLogPanel != null && SeatCount > 1)
                    {
                        int speakerSeat = Engine.State.CurrentTurnPlayerId != HumanSeat
                            ? Engine.State.CurrentTurnPlayerId
                            : ToLogicalSeat(1);
                        int openSlot = ToDisplaySeat(speakerSeat);
                        if (openSlot >= 1 && openSlot < SeatCount)
                        {
                            string openLine = CharacterDialogueCatalog.PickOpeningLine(
                                Engine.State.Players[speakerSeat].AvatarId,
                                Environment.TickCount ^ (speakerSeat * 97));
                            if (!string.IsNullOrEmpty(openLine))
                            {
                                _lastSpokenLines[speakerSeat] = openLine;
                                actionLogPanel.ShowBubble(openSlot, Engine.State.Players[speakerSeat].SeatName, openLine, speakerSeat);
                            }
                        }
                    }
                    if (IsTutorialMatch)
                    {
                        RefreshTutorialOverlay();
                    }
                    break;

                case GameEventType.MatchRestored:
                    ApplyMatchAvatars();
                    SeatedStudentController.BroadcastHoldingCards(-1, true);
                    yield return SpawnAndDealCardsRoutine(instant: true);
                    SyncAllHUD();
                    SeatedStudentController.BroadcastActiveSeat(Engine.State.CurrentTurnPlayerId);
                    if (actionLogPanel != null)
                    {
                        actionLogPanel.SetLogs(Engine.State.ActionLogs);
                        actionLogPanel.AppendLog(evt.Message);
                    }
                    break;

                case GameEventType.TurnStarted:
                    SyncAllHUD();
                    SeatedStudentController.BroadcastActiveSeat(evt.ActorPlayerId);
                    RefreshDemoReasoningOverlay();
                    if (IsTutorialMatch && !IsTutorialModalBlocking)
                    {
                        RefreshTutorialOverlay();
                    }
                    if (evt.ActorPlayerId != HumanSeat)
                    {
                        float thinkDelay = UnityEngine.Random.Range(Config.AIThinkDelayMin, Config.AIThinkDelayMax) / SpeedDivisor;
                        yield return new WaitForSeconds(thinkDelay);
                    }
                    break;

                case GameEventType.TurnSkipped:
                    if (actionLogPanel != null) actionLogPanel.AppendLog(evt.Message);
                    if (hudController != null) hudController.ShowToast(evt.Message);
                    yield return new WaitForSeconds(0.55f / SpeedDivisor);
                    if (hudController != null) hudController.HideToast();
                    break;

                case GameEventType.DialogueBubble:
                {
                    int bubbleScreenSlot = ToDisplaySeat(evt.ActorPlayerId);
                    if (evt.ActorPlayerId >= 0 && evt.ActorPlayerId < SeatCount && evt.ActorPlayerId != HumanSeat)
                    {
                        _lastSpokenLines[evt.ActorPlayerId] = evt.Message;
                        if (_hoveredStudentSeat == evt.ActorPlayerId && hudController != null)
                        {
                            bool isTurn = Engine.State.Phase == GamePhase.InProgress && Engine.State.CurrentTurnPlayerId == evt.ActorPlayerId;
                            hudController.ShowStudentDossier(bubbleScreenSlot, evt.Message, isTurn, Engine.State.Players[evt.ActorPlayerId].AvatarId, worldSeatId: evt.ActorPlayerId);
                        }
                    }
                    if (actionLogPanel != null && bubbleScreenSlot >= 1 && bubbleScreenSlot < SeatCount)
                    {
                        actionLogPanel.ShowBubble(bubbleScreenSlot, Engine.State.Players[evt.ActorPlayerId].SeatName, evt.Message, evt.ActorPlayerId);
                    }
                    RefreshDemoReasoningOverlay();
                    yield return new WaitForSeconds(0.28f / SpeedDivisor);
                    break;
                }

                case GameEventType.CardPlayed:
                {
                    if (evt.ActorPlayerId != HumanSeat)
                    {
                        Vector3 dropWorldPos = ResolvePlayedCardDropPosition(evt);
                        float gestureDur = 0.94f / SpeedDivisor;
                        SeatedStudentController.TriggerPlayCardGesture(evt.ActorPlayerId, dropWorldPos, gestureDur);
                        // 留出 0.22s 抽牌前置动作，让人物先抬右手去左手牌扇抽牌，随后牌随手势飞落桌面
                        yield return new WaitForSeconds(0.22f / SpeedDivisor);
                    }

                    if (evt.ActionType == PlayActionType.FaceUpSkill)
                        AudioManager.EnsureInstance().PlayCardFlip();
                    else
                        AudioManager.EnsureInstance().PlayCardPlace();

                    if (evt.ActionType == PlayActionType.Doubt)
                        SeatedStudentController.BroadcastDoubtEvent(evt.ActorPlayerId, evt.TargetPlayerId);
                    else
                        SeatedStudentController.BroadcastActiveSeat(evt.ActorPlayerId);

                    yield return SyncAllCardPositionsAnimatedRoutine();
                    SyncAllHUD();
                    if (actionLogPanel != null) actionLogPanel.AppendLog(evt.Message);

                    // 当某位在席 AI 角色被扣置怀疑牌时，弹出其性格专属的即时反击/反应台词
                    if (evt.ActionType == PlayActionType.Doubt
                        && evt.TargetPlayerId >= 0 && evt.TargetPlayerId < SeatCount
                        && evt.TargetPlayerId != HumanSeat
                        && evt.TargetPlayerId != evt.ActorPlayerId)
                    {
                        int targetSlot = ToDisplaySeat(evt.TargetPlayerId);
                        if (targetSlot >= 1 && targetSlot < SeatCount)
                        {
                            var targetSeat = Engine.State.Players[evt.TargetPlayerId];
                            int reactSeed = unchecked(Engine.State.TurnCount * 131 + evt.TargetPlayerId * 37 + evt.ActorPlayerId * 11);
                            string reactLine = CharacterDialogueCatalog.PickDoubtReaction(
                                targetSeat.AvatarId, reactSeed, _lastSpokenLines[evt.TargetPlayerId]);
                            if (!string.IsNullOrEmpty(reactLine))
                            {
                                _lastSpokenLines[evt.TargetPlayerId] = reactLine;
                                if (_hoveredStudentSeat == evt.TargetPlayerId && hudController != null)
                                {
                                    bool isTurn = Engine.State.Phase == GamePhase.InProgress && Engine.State.CurrentTurnPlayerId == evt.TargetPlayerId;
                                    hudController.ShowStudentDossier(targetSlot, reactLine, isTurn, targetSeat.AvatarId, worldSeatId: evt.TargetPlayerId);
                                }
                                actionLogPanel?.ShowBubble(targetSlot, targetSeat.SeatName, reactLine, evt.TargetPlayerId);
                            }
                        }
                    }
                    break;
                }

                case GameEventType.SkillAnnounced:
                    if (evt.CardType == CardType.TopStudent)
                        AudioManager.EnsureInstance().PlayHeartbeat();
                    else
                        AudioManager.EnsureInstance().PlayReveal();

                    if (hudController != null)
                    {
                        hudController.ShowSkillBanner(evt.Message);
                    }
                    yield return new WaitForSeconds(Config.SkillBannerDuration / SpeedDivisor);
                    if (hudController != null) hudController.HideSkillBanner();
                    break;

                case GameEventType.SkillFizzled:
                    if (actionLogPanel != null) actionLogPanel.AppendLog(evt.Message);
                    if (hudController != null) hudController.ShowToast(evt.Message);
                    yield return new WaitForSeconds(0.75f / SpeedDivisor);
                    if (hudController != null) hudController.HideToast();
                    break;

                case GameEventType.CardsSwapped:
                case GameEventType.YoungLadyDrawn:
                case GameEventType.YoungLadyReturned:
                case GameEventType.NewsPassed:
                case GameEventType.CardTransferred:
                case GameEventType.InfectionTriggered:
                    AudioManager.EnsureInstance().PlayCardDeal();
                    yield return SyncAllCardPositionsAnimatedRoutine();
                    SyncAllHUD();
                    if (actionLogPanel != null && !string.IsNullOrEmpty(evt.Message))
                    {
                        actionLogPanel.AppendLog(evt.Message);
                    }
                    break;

                case GameEventType.PrivatePeek:
                case GameEventType.TopStudentResolved:
                    AudioManager.EnsureInstance().PlayReveal();
                    RefreshAllCardVisualStates();
                    if (actionLogPanel != null) actionLogPanel.AppendLog(evt.Message);
                    break;

                case GameEventType.TurnCompleted:
                    // 原子回合边界自动存档（教学关不覆盖玩家正式对局快照）
                    if (!IsTutorialMatch)
                    {
                        SaveManager.SaveMatchSnapshot(Engine.CreateSnapshot());
                    }
                    SyncAllHUD();
                    // 教学关：在刚完成关键实操的回合边界暂停 AI 行动，展示「实战解读 / 收官必读」卡片
                    if (IsTutorialMatch && _tutorialSession != null && _tutorialSession.IsWaitingMidExplanation)
                    {
                        IsAnimating = false;
                        _pendingTutorialContinue = onContinue;
                        RefreshTutorialOverlay();
                        yield break;
                    }
                    break;

                case GameEventType.MatchEnded:
                    // 终局后退出调试视角；教学关与正式存档/战绩/复盘档案隔离
                    ExitDebugPerspectiveMode(restoreVisuals: true);
                    _lastEndgameResult = evt.EndgameResult;
                    if (IsTutorialMatch)
                    {
                        _tutorialSession?.MarkMatchCompleted();
                        RefreshTutorialOverlay();
                        _lastCompletedReplay = null;
                    }
                    else
                    {
                        SaveManager.ClearMatchSnapshot();
                        SaveManager.RecordMatchResult(evt.EndgameResult, HumanSeat, Config);
                        _lastCompletedReplay = Engine.BuildReplayRecord(isLanMatch: false, roomName: string.Empty, localViewerSeat: HumanSeat);
                        if (_lastCompletedReplay != null)
                        {
                            ReplayStorage.Save(_lastCompletedReplay);
                        }
                    }
                    if (atmosphereController != null) atmosphereController.SetEndgameFocus(true);
                    hudController?.SetTouchPeekState(false);
                    yield return PlayEndgameRevealRoutine(evt.EndgameResult);
                    break;
            }

            IsAnimating = false;
            if (raycastController != null && _humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsTutorialModalBlocking)
            {
                raycastController.InputEnabled = true;
            }

            onContinue?.Invoke();
        }

        private void ApplyMatchAvatars()
        {
            if (slotLayout != null) slotLayout.SetActiveViewSeat(HumanSeat);
            if (atmosphereController != null) atmosphereController.SetViewSeat(HumanSeat, instant: true);
            SeatedStudentController.BroadcastCameraSeat(HumanSeat);

            // 四席人物全部实体入座（含主视角人物，仅对当前第一人称相机隐身，切视角时立即现身）
            foreach (var seat in Engine.State.Players)
                MatchAvatarPresenter.ApplySeat(seat.PlayerId, seat.AvatarId, seat.SeatName);
            foreach (var target in FindObjectsOfType<DoubtZoneTarget>(true))
            {
                if (target.TargetPlayerId >= 0 && target.TargetPlayerId < Engine.State.Players.Length)
                    target.SetOwnerDisplayName(Engine.State.Players[target.TargetPlayerId].SeatName);
            }
        }

        private IEnumerator SpawnAndDealCardsRoutine(bool instant)
        {
            foreach (var kv in _cardViews)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _cardViews.Clear();

            var prefab = ResourceLoader.LoadCardViewPrefab();
            Vector3 spawnPos = slotLayout != null ? slotLayout.GetDeckSpawnPosition() : Vector3.up * 0.1f;

            var allCards = CollectAllCardsFromState();
            for (int i = 0; i < allCards.Count; i++)
            {
                var card = allCards[i];
                GameObject go = prefab != null
                    ? Instantiate(prefab, spawnPos, Quaternion.Euler(0f, 0f, 180f))
                    : CreateFallbackCardObject(spawnPos);
                var view = go.GetComponent<CardView>();
                view.Initialize(card, Config);
                _cardViews[card.InstanceId] = view;
            }

            if (instant)
            {
                SnapAllCardsToStatePositions();
                RefreshAllCardVisualStates();
                yield break;
            }

            // 逐张发牌弧线动画（按实际人数与手牌张数动态发牌）
            int seatCount = Engine.State.SeatCount;
            int maxHandCount = 0;
            for (int p = 0; p < seatCount; p++)
            {
                maxHandCount = Mathf.Max(maxHandCount, Engine.State.Players[p].Hand.Count);
            }
            float dealDur = Config.CardDealDuration / SpeedDivisor;
            for (int round = 0; round < maxHandCount; round++)
            {
                for (int p = 0; p < seatCount; p++)
                {
                    var hand = Engine.State.Players[p].Hand;
                    if (round >= hand.Count) continue;
                    var card = hand[round];
                    if (!_cardViews.TryGetValue(card.InstanceId, out var view)) continue;

                    bool showFront = (p == ActiveViewSeat);
                    view.CurrentZone = CardZone.Hand;
                    view.OwnerPlayerId = p;
                    slotLayout.GetCardTransform(CardZone.Hand, p, round, hand.Count, showFront, out var pos, out var rot);
                    float targetScale = slotLayout.GetCardScale(CardZone.Hand, p, showFront);
                    AudioManager.EnsureInstance().PlayCardDeal();
                    StartCoroutine(view.AnimateTo(pos, rot, showFront, dealDur, Config.MoveArcHeight * 0.7f, Config.MoveArcCurve, targetScale));
                    yield return new WaitForSeconds(0.048f / SpeedDivisor);
                }
            }

            yield return new WaitForSeconds(dealDur + 0.08f);
            RefreshAllCardVisualStates();
        }

        private Vector3 ResolvePlayedCardDropPosition(GameEvent evt)
        {
            if (slotLayout == null || Engine == null || Engine.State == null)
            {
                return new Vector3(0f, 0.02f, 0f);
            }

            if (evt.ActionType == PlayActionType.Preservation)
            {
                var list = Engine.State.PreservationZone;
                int idx = Mathf.Max(0, list.FindIndex(c => c.InstanceId == evt.CardInstanceId));
                slotLayout.GetCardTransform(CardZone.Preservation, -1, idx, Mathf.Max(1, list.Count), false, out var pos, out _);
                return pos;
            }

            int n = Engine.State.SeatCount;
            if (evt.ActionType == PlayActionType.Doubt)
            {
                int targetSeat = evt.TargetPlayerId >= 0 && evt.TargetPlayerId < n ? evt.TargetPlayerId : HumanSeat;
                var list = Engine.State.Players[targetSeat].DoubtCards;
                int idx = Mathf.Max(0, list.FindIndex(c => c.InstanceId == evt.CardInstanceId));
                slotLayout.GetCardTransform(CardZone.Doubt, targetSeat, idx, Mathf.Max(1, list.Count), false, out var pos, out _);
                return pos;
            }

            int actorSeat = evt.ActorPlayerId >= 0 && evt.ActorPlayerId < n ? evt.ActorPlayerId : HumanSeat;
            var faceList = Engine.State.Players[actorSeat].FaceUpCards;
            int faceIdx = Mathf.Max(0, faceList.FindIndex(c => c.InstanceId == evt.CardInstanceId));
            slotLayout.GetCardTransform(CardZone.FaceUp, actorSeat, faceIdx, Mathf.Max(1, faceList.Count), true, out var facePos, out _);
            return facePos;
        }

        private IEnumerator SyncAllCardPositionsAnimatedRoutine()
        {
            float dur = Config.CardMoveDuration / SpeedDivisor;
            bool anyMoved = false;

            for (int p = 0; p < Engine.State.SeatCount; p++)
            {
                var seat = Engine.State.Players[p];
                anyMoved |= AnimateCardList(seat.Hand, CardZone.Hand, p, faceUpOverride: p == ActiveViewSeat, dur);
                anyMoved |= AnimateCardList(seat.FaceUpCards, CardZone.FaceUp, p, faceUpOverride: true, dur);
                anyMoved |= AnimateCardList(seat.DoubtCards, CardZone.Doubt, p, faceUpOverride: false, dur);
            }

            anyMoved |= AnimateCardList(Engine.State.PreservationZone, CardZone.Preservation, -1, faceUpOverride: false, dur);

            if (anyMoved)
            {
                yield return new WaitForSeconds(dur + 0.04f);
            }
            RefreshAllCardVisualStates();
        }

        private bool AnimateCardList(List<CardInstance> list, CardZone zone, int ownerSeat, bool faceUpOverride, float duration)
        {
            bool moved = false;
            for (int i = 0; i < list.Count; i++)
            {
                var card = list[i];
                if (!_cardViews.TryGetValue(card.InstanceId, out var view)) continue;

                view.CurrentZone = zone;
                view.OwnerPlayerId = ownerSeat;
                slotLayout.GetCardTransform(zone, ownerSeat, i, list.Count, faceUpOverride, out var targetPos, out var targetRot);
                float targetScale = slotLayout.GetCardScale(zone, ownerSeat, faceUpOverride);

                if ((view.transform.position - targetPos).sqrMagnitude > 0.0004f
                    || view.IsFaceUp != faceUpOverride
                    || Mathf.Abs(view.transform.localScale.x - targetScale) > 0.01f)
                {
                    moved = true;
                    StartCoroutine(view.AnimateTo(targetPos, targetRot, faceUpOverride, duration, Config.MoveArcHeight, Config.MoveArcCurve, targetScale));
                }
            }
            return moved;
        }

        private void SnapAllCardsToStatePositions()
        {
            for (int p = 0; p < Engine.State.SeatCount; p++)
            {
                var seat = Engine.State.Players[p];
                SnapCardList(seat.Hand, CardZone.Hand, p, p == ActiveViewSeat);
                SnapCardList(seat.FaceUpCards, CardZone.FaceUp, p, true);
                SnapCardList(seat.DoubtCards, CardZone.Doubt, p, false);
            }
            SnapCardList(Engine.State.PreservationZone, CardZone.Preservation, -1, false);
        }

        private void SnapCardList(List<CardInstance> list, CardZone zone, int ownerSeat, bool faceUp)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var card = list[i];
                if (!_cardViews.TryGetValue(card.InstanceId, out var view)) continue;
                view.CurrentZone = zone;
                view.OwnerPlayerId = ownerSeat;
                slotLayout.GetCardTransform(zone, ownerSeat, i, list.Count, faceUp, out var pos, out var rot);
                float targetScale = slotLayout.GetCardScale(zone, ownerSeat, faceUp);
                view.SnapTo(pos, rot, faceUp, targetScale);
            }
        }

        private IEnumerator PlayEndgameRevealRoutine(EndgameResult result)
        {
            _skipEndgameAnimRequested = false;
            if (hudController != null)
            {
                hudController.HideActionChoiceBar();
                hudController.ShowEndgameSkipButton(true);
                hudController.ShowSkillBanner("全员底牌已定——正在揭晓调和区、怀疑区与最终身份！");
            }

            float flipDur = Config.CardFlipDuration / SpeedDivisor;
            yield return WaitSkippable(0.75f / SpeedDivisor);
            if (hudController != null) hudController.HideSkillBanner();

            // 1. 翻开中央调和区
            for (int i = 0; i < Engine.State.PreservationZone.Count; i++)
            {
                var c = Engine.State.PreservationZone[i];
                if (_cardViews.TryGetValue(c.InstanceId, out var view))
                {
                    slotLayout.GetCardTransform(CardZone.Preservation, -1, i, Engine.State.PreservationZone.Count, true, out var pos, out var rot);
                    float s = slotLayout.GetCardScale(CardZone.Preservation, -1, true);
                    if (_skipEndgameAnimRequested) view.SnapTo(pos, rot, true, s);
                    else
                    {
                        AudioManager.EnsureInstance().PlayCardFlip();
                        StartCoroutine(view.AnimateTo(pos, rot, true, flipDur, 0.14f, Config.MoveArcCurve, s));
                        yield return WaitSkippable(0.18f / SpeedDivisor);
                    }
                }
            }

            // 2. 翻开全部怀疑区
            for (int p = 0; p < Engine.State.SeatCount; p++)
            {
                var doubts = Engine.State.Players[p].DoubtCards;
                for (int i = 0; i < doubts.Count; i++)
                {
                    if (_cardViews.TryGetValue(doubts[i].InstanceId, out var view))
                    {
                        slotLayout.GetCardTransform(CardZone.Doubt, p, i, doubts.Count, true, out var pos, out var rot);
                        float s = slotLayout.GetCardScale(CardZone.Doubt, p, true);
                        if (_skipEndgameAnimRequested) view.SnapTo(pos, rot, true, s);
                        else
                        {
                            AudioManager.EnsureInstance().PlayCardFlip();
                            StartCoroutine(view.AnimateTo(pos, rot, true, flipDur, 0.12f, Config.MoveArcCurve, s));
                            yield return WaitSkippable(0.14f / SpeedDivisor);
                        }
                    }
                }
            }

            // 3. 按顺时针翻开其余所有 AI 最终底牌
            for (int offset = 1; offset < Engine.State.SeatCount; offset++)
            {
                int logicalSeat = ToLogicalSeat(offset);
                var hand = Engine.State.Players[logicalSeat].Hand;
                for (int i = 0; i < hand.Count; i++)
                {
                    if (_cardViews.TryGetValue(hand[i].InstanceId, out var view))
                    {
                        slotLayout.GetCardTransform(CardZone.Hand, logicalSeat, i, hand.Count, true, out var pos, out var rot);
                        float s = slotLayout.GetCardScale(CardZone.Hand, logicalSeat, true);
                        SeatedStudentController.BroadcastHoldingCards(logicalSeat, false);
                        if (_skipEndgameAnimRequested)
                        {
                            view.SnapTo(pos, rot, true, s);
                        }
                        else
                        {
                            SeatedStudentController.TriggerPlayCardGesture(logicalSeat, pos, 0.86f / SpeedDivisor);
                            yield return WaitSkippable(0.20f / SpeedDivisor);
                            AudioManager.EnsureInstance().PlayReveal();
                            StartCoroutine(view.AnimateTo(pos, rot, true, flipDur, 0.22f, Config.MoveArcCurve, s));
                            if (i == 0 && actionLogPanel != null)
                            {
                                var seatObj = Engine.State.Players[logicalSeat];
                                string endLine = CharacterDialogueCatalog.PickEndgameLine(
                                    seatObj.AvatarId,
                                    result.IsWinner(logicalSeat),
                                    result.IsImprisoned(logicalSeat),
                                    Engine.State.TurnCount * 19 + logicalSeat * 7);
                                if (!string.IsNullOrEmpty(endLine))
                                {
                                    _lastSpokenLines[logicalSeat] = endLine;
                                    actionLogPanel.ShowBubble(offset, seatObj.SeatName, endLine, logicalSeat);
                                }
                            }
                            yield return WaitSkippable(0.32f / SpeedDivisor);
                        }
                    }
                }
            }

            if (!_skipEndgameAnimRequested)
            {
                yield return WaitSkippable(0.55f / SpeedDivisor);
            }

            if (hudController != null) hudController.ShowEndgameSkipButton(false);

            if (result.IsWinner(HumanSeat)) AudioManager.EnsureInstance().PlayVictory();
            else AudioManager.EnsureInstance().PlayDefeat();

            if (endgameOverlay != null)
            {
                Action reviewAction = _lastCompletedReplay != null ? (Action)OpenInPlaceReplay : null;
                endgameOverlay.Show(Engine.State, result, this, viewerSeat: HumanSeat, isLan: false, onReviewClicked: reviewAction);
            }
        }

        private void OpenInPlaceReplay()
        {
            if (_lastCompletedReplay == null) return;
            ExitDebugPerspectiveMode(restoreVisuals: false);
            AudioManager.EnsureInstance().PlayUiClick();
            if (endgameOverlay != null) endgameOverlay.Hide();
            UnsubscribeRaycast();
            if (_inPlaceReplay == null) _inPlaceReplay = GetComponent<TabletopReplayController>() ?? gameObject.AddComponent<TabletopReplayController>();
            _inPlaceReplay.BeginReplay(
                _lastCompletedReplay,
                Config,
                slotLayout,
                raycastController,
                hudController,
                actionLogPanel,
                onExit: CloseInPlaceReplay);
        }

        private void CloseInPlaceReplay()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            SubscribeRaycast();
            if (raycastController != null) raycastController.InputEnabled = false;
            if (endgameOverlay != null && Engine != null && _lastEndgameResult != null)
            {
                Action reviewAction = _lastCompletedReplay != null ? (Action)OpenInPlaceReplay : null;
                endgameOverlay.Show(Engine.State, _lastEndgameResult, this, viewerSeat: HumanSeat, isLan: false, onReviewClicked: reviewAction);
            }
        }

        private IEnumerator WaitSkippable(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds && !_skipEndgameAnimRequested)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private void RefreshAllCardVisualStates()
        {
            if (Engine == null || Engine.State == null) return;
            int viewSeat = ActiveViewSeat;
            bool humanCanPlayNow = _humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsAnimating && viewSeat == HumanSeat;

            foreach (var kv in _cardViews)
            {
                var view = kv.Value;
                if (view == null) continue;

                // 所有桌面牌均可悬停检视，但只有人类手牌在自己回合且处于己方视角时呈现可操作态
                view.IsInteractable = true;
                bool isUnplayablePrisoner = humanCanPlayNow
                    && view.CurrentZone == CardZone.Hand
                    && view.OwnerPlayerId == HumanSeat
                    && view.CardType == CardType.Prisoner;
                view.SetDisabledVisual(isUnplayablePrisoner);

                CardType? known = Engine.Knowledge.TryGetLocatedKnownType(viewSeat, view.InstanceId, out var kt) ? kt : (CardType?)null;
                view.RefreshBackBadge(known, DemoXrayMode);
            }
        }

        private void SyncAllHUD()
        {
            if (hudController != null && Engine != null && Engine.State != null)
            {
                hudController.RefreshState(Engine.State, HumanSeat);
            }
        }

        private void RefreshDemoReasoningOverlay()
        {
            if (actionLogPanel == null) return;
            if (!DemoXrayMode)
            {
                actionLogPanel.HideDemoReasoning();
                return;
            }

            var lines = new List<string>(SeatCount - 1);
            for (int dSeat = 1; dSeat < SeatCount; dSeat++)
            {
                int logicalSeat = ToLogicalSeat(dSeat);
                if (_aiAgentsBySeat[logicalSeat] != null)
                {
                    lines.Add($"{Engine.State.Players[logicalSeat].SeatName}：{_aiAgentsBySeat[logicalSeat].LastReasoningHint}");
                }
            }
            actionLogPanel.ShowDemoReasoning(string.Join("\n", lines));
        }

        private List<CardInstance> CollectAllCardsFromState()
        {
            var list = new List<CardInstance>(25);
            for (int p = 0; p < Engine.State.SeatCount; p++)
            {
                list.AddRange(Engine.State.Players[p].Hand);
                list.AddRange(Engine.State.Players[p].FaceUpCards);
                list.AddRange(Engine.State.Players[p].DoubtCards);
            }
            list.AddRange(Engine.State.PreservationZone);
            return list;
        }

        private GameObject CreateFallbackCardObject(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.21f, 0.008f, 0.315f);
            go.AddComponent<CardView>();
            return go;
        }
    }
}
