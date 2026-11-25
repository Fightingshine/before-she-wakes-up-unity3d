using System;
using System.Collections;
using System.Collections.Generic;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.UI;
using UnityEngine;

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
        public bool DemoXrayMode { get; private set; }
        public bool FastSpeedMode { get; private set; }
        public bool IsAnimating { get; private set; }

        private readonly Dictionary<int, CardView> _cardViews = new Dictionary<int, CardView>();
        private HumanPlayerAgent _humanAgent;
        private MemoryAIPlayerAgent[] _aiAgents = new MemoryAIPlayerAgent[3];
        private CardView _selectedHandCard;
        private bool _skipEndgameAnimRequested;
        private Action<int> _pendingPlayerTargetCallback;
        private List<int> _pendingPlayerTargetCandidates;
        private readonly string[] _lastSpokenLines = new string[4];
        private int _hoveredStudentSeat = -1;
        private MatchReplayRecord _lastCompletedReplay;
        private EndgameResult _lastEndgameResult;
        private TabletopReplayController _inPlaceReplay;
        private bool _raycastSubscribed;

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

            // F2 一键切换透视视角
            if (Input.GetKeyDown(KeyCode.F2))
            {
                ToggleDemoXrayMode();
            }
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

            _humanAgent = new HumanPlayerAgent(0, this, hudController, skillModal);

            for (int i = 0; i < 3; i++)
            {
                var aiProfile = Config.GetAIProfileForSeat(i + 1);
                _aiAgents[i] = new MemoryAIPlayerAgent(i + 1, aiProfile, bonusStudentWins: Config.AiBonusStudentWins);
            }

            IPlayerAgent[] agents = { _humanAgent, _aiAgents[0], _aiAgents[1], _aiAgents[2] };

            Engine = new GameRulesEngine();
            Engine.EnableReplayRecording(true);
            Engine.OnGameEventGate += HandleEngineEventWithGate;

            bool shouldContinue = SaveManager.LoadSavedMatchOnEnterTabletop && SaveManager.HasActiveMatchSnapshot();
            SaveManager.LoadSavedMatchOnEnterTabletop = false;

            if (shouldContinue)
            {
                var snap = SaveManager.LoadMatchSnapshot();
                if (snap != null)
                {
                    Engine.RestoreFromSnapshot(snap, agents, autoRun: true);
                    yield break;
                }
            }

            Engine.StartNewMatch(
                agents,
                seed: Config.FixedSeedOverride,
                preservationThreshold: Config.PreservationThreshold,
                maxTurnLimit: Config.MaxTurnLimit,
                autoRunFirstTurn: true,
                identities: MatchAvatarPresenter.CreateSoloIdentities());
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

        public void RequestSkipEndgameAnimation()
        {
            _skipEndgameAnimRequested = true;
        }

        public void RestartNewMatch()
        {
            if (LanRoomConnection.Existing is LanRoomConnection lan && lan.InLanTable)
            { lan.ReturnToLobby(); return; }
            AudioManager.EnsureInstance().PlayUiClick();
            SaveManager.ClearMatchSnapshot();
            SaveManager.LoadSavedMatchOnEnterTabletop = false;
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync("TabletopScene");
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
            int cardId = _selectedHandCard.InstanceId;
            ClearCardSelection();
            _humanAgent.SubmitTurnAction(new TurnActionChoice
            {
                CardInstanceId = cardId,
                ActionType = PlayActionType.FaceUpSkill
            });
        }

        public void OnHumanChoosePreservation()
        {
            if (_selectedHandCard == null || _humanAgent == null) return;
            int cardId = _selectedHandCard.InstanceId;
            ClearCardSelection();
            _humanAgent.SubmitTurnAction(new TurnActionChoice
            {
                CardInstanceId = cardId,
                ActionType = PlayActionType.Preservation
            });
        }

        public void OnHumanChooseDoubtMode()
        {
            if (_selectedHandCard == null) return;
            AudioManager.EnsureInstance().PlayUiClick();
            if (slotLayout != null) slotLayout.SetActionPreviewZone(0);
            if (raycastController != null) raycastController.SetDoubtZoneSelectionMode(true);
            SeatedStudentController.BroadcastSelectableTargets(new[] { 1, 2, 3 }, isDoubtMode: true);
            if (hudController != null)
            {
                hudController.HideActionChoiceBar();
                hudController.SetDoubtTargetSelectionMode(true);
                hudController.ShowToast("请直接点击画面中的对手人物进行怀疑（右键取消）");
            }
        }

        /// <summary>
        /// 开启 3D 人物直接点选模式（供风纪委员/大小姐/班长/共犯等选人技能使用，不弹全屏遮罩框）。
        /// </summary>
        public void BeginHumanPlayerTargetSelection(string prompt, List<int> candidatePlayerIds, Action<int> onChosen)
        {
            _pendingPlayerTargetCallback = onChosen;
            _pendingPlayerTargetCandidates = candidatePlayerIds != null ? new List<int>(candidatePlayerIds) : new List<int> { 1, 2, 3 };

            ClearCardSelection();

            if (raycastController != null)
            {
                raycastController.InputEnabled = true;
                raycastController.SetPlayerTargetSelectionMode(true);
            }

            SeatedStudentController.BroadcastSelectableTargets(_pendingPlayerTargetCandidates, isDoubtMode: false);

            if (hudController != null)
            {
                hudController.SetPlayerTargetSelectionMode(true, _pendingPlayerTargetCandidates, isDoubtStyle: false);
                bool canSelectSelf = _pendingPlayerTargetCandidates.Contains(0);
                string suffix = canSelectSelf ? "（直接点击人物，或点击下方按钮选择自己）" : "（请直接点击画面中的人物进行选择）";
                hudController.ShowToast(prompt + suffix);
            }
        }

        /// <summary>
        /// 兼容点击任意学生证铭牌提交目标（同时支持技能选人与怀疑选人）。
        /// </summary>
        public void OnHumanClickSeatBadge(int targetPlayerId)
        {
            if (_pendingPlayerTargetCallback != null)
            {
                HandlePlayerTargetClicked(targetPlayerId);
                return;
            }
            if (raycastController != null && raycastController.IsSelectingDoubtZone)
            {
                HandleDoubtZoneClicked(targetPlayerId);
            }
        }

        public void OnHumanClickOpponentBadgeForDoubt(int targetPlayerId)
        {
            OnHumanClickSeatBadge(targetPlayerId);
        }

        private void HandlePlayerTargetClicked(int targetPlayerId)
        {
            if (_pendingPlayerTargetCallback == null) return;
            if (_pendingPlayerTargetCandidates != null && !_pendingPlayerTargetCandidates.Contains(targetPlayerId)) return;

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

            cb.Invoke(targetPlayerId);
        }

        /// <summary>
        /// 供三枚行动印章悬停时联动点亮 3D 引导（0=无, 1=正面桌面光圈, 2=调和桌面光圈, 3=三位对手人物血红高亮）。
        /// </summary>
        public void PreviewActionZoneHover(int mode)
        {
            if (raycastController != null && (raycastController.IsSelectingDoubtZone || raycastController.IsSelectingPlayerTarget)) return;
            if (_selectedHandCard == null || _selectedHandCard.CardType == CardType.Prisoner) mode = 0;
            if (slotLayout != null) slotLayout.SetActionPreviewZone(mode == 3 ? 0 : mode);
            SeatedStudentController.BroadcastSelectableTargets(mode == 3 ? new[] { 1, 2, 3 } : null, isDoubtMode: true);
        }

        public void SetHumanTurnInteractive(bool interactive)
        {
            if (raycastController != null)
            {
                raycastController.InputEnabled = interactive && !IsAnimating;
                if (!interactive) raycastController.SetDoubtZoneSelectionMode(false);
            }
            if (!interactive)
            {
                ClearCardSelection();
            }
            RefreshAllCardVisualStates();
        }

        private void HandleStudentHovered(int seatId)
        {
            _hoveredStudentSeat = seatId;
            if (hudController == null) return;
            if (seatId < 1 || seatId > 3)
            {
                hudController.HideStudentDossier();
                return;
            }

            bool isActiveTurn = Engine != null
                && Engine.State.Phase == GamePhase.InProgress
                && Engine.State.CurrentTurnPlayerId == seatId;
            hudController.ShowStudentDossier(seatId, _lastSpokenLines[seatId], isActiveTurn);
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

            // 人类手牌、场上正面牌、或答辩透视开启时可查看完整卡面详情
            bool canReveal = card.IsFaceUp
                || (card.CurrentZone == CardZone.Hand && card.OwnerPlayerId == 0)
                || DemoXrayMode;

            if (canReveal)
            {
                hudController.ShowCardInspector(card.CardType, isFromMemory: false);
                return;
            }

            // 背面牌若在人类记忆追踪器中已知，则展示“记忆中已知的牌”
            if (Engine != null && Engine.Knowledge.TryGetLocatedKnownType(0, card.InstanceId, out var knownType))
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
            if (_humanAgent == null || !_humanAgent.IsAwaitingTurnAction) return;
            if (card == null || card.CurrentZone != CardZone.Hand || card.OwnerPlayerId != 0) return;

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

        private void HandleDoubtZoneClicked(int targetPlayerId)
        {
            if (_selectedHandCard == null || _humanAgent == null || !_humanAgent.IsAwaitingTurnAction) return;
            int cardId = _selectedHandCard.InstanceId;
            ClearCardSelection();
            _humanAgent.SubmitTurnAction(new TurnActionChoice
            {
                CardInstanceId = cardId,
                ActionType = PlayActionType.Doubt,
                TargetPlayerId = targetPlayerId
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
                    if (actionLogPanel != null) actionLogPanel.AppendLog(evt.Message);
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
                    if (evt.ActorPlayerId > 0)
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
                    if (evt.ActorPlayerId >= 1 && evt.ActorPlayerId <= 3)
                    {
                        _lastSpokenLines[evt.ActorPlayerId] = evt.Message;
                        if (_hoveredStudentSeat == evt.ActorPlayerId && hudController != null)
                        {
                            bool isTurn = Engine.State.Phase == GamePhase.InProgress && Engine.State.CurrentTurnPlayerId == evt.ActorPlayerId;
                            hudController.ShowStudentDossier(evt.ActorPlayerId, evt.Message, isTurn);
                        }
                    }
                    if (actionLogPanel != null && evt.ActorPlayerId > 0)
                    {
                        actionLogPanel.ShowBubble(evt.ActorPlayerId, Engine.State.Players[evt.ActorPlayerId].SeatName, evt.Message);
                    }
                    RefreshDemoReasoningOverlay();
                    yield return new WaitForSeconds(0.28f / SpeedDivisor);
                    break;

                case GameEventType.CardPlayed:
                    if (evt.ActorPlayerId > 0)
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
                    break;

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
                    // 原子回合边界自动存档（终局前每回合写一次快照）
                    SaveManager.SaveMatchSnapshot(Engine.CreateSnapshot());
                    SyncAllHUD();
                    break;

                case GameEventType.MatchEnded:
                    // 终局后清除断点续局存档、记录战绩并保存本局复盘档案
                    SaveManager.ClearMatchSnapshot();
                    SaveManager.RecordMatchResult(evt.EndgameResult, 0, Config);
                    _lastEndgameResult = evt.EndgameResult;
                    _lastCompletedReplay = Engine.BuildReplayRecord(isLanMatch: false, roomName: string.Empty, localViewerSeat: 0);
                    if (_lastCompletedReplay != null)
                    {
                        ReplayStorage.Save(_lastCompletedReplay);
                    }
                    if (atmosphereController != null) atmosphereController.SetEndgameFocus(true);
                    yield return PlayEndgameRevealRoutine(evt.EndgameResult);
                    break;
            }

            IsAnimating = false;
            if (raycastController != null && _humanAgent != null && _humanAgent.IsAwaitingTurnAction)
            {
                raycastController.InputEnabled = true;
            }

            onContinue?.Invoke();
        }

        private void ApplyMatchAvatars()
        {
            foreach (var seat in Engine.State.Players)
                MatchAvatarPresenter.ApplySeat(seat.PlayerId, seat.AvatarId, seat.SeatName);
            foreach (var target in FindObjectsOfType<DoubtZoneTarget>(true))
                if (target.TargetPlayerId >= 0 && target.TargetPlayerId < Engine.State.Players.Length)
                    target.SetOwnerDisplayName(Engine.State.Players[target.TargetPlayerId].SeatName);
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

            // 逐张发牌弧线动画（按实际最大开局手牌数动态发牌，官方 4 人局为每人 6 张共 24 张）
            int maxHandCount = 0;
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                maxHandCount = Mathf.Max(maxHandCount, Engine.State.Players[p].Hand.Count);
            }
            float dealDur = Config.CardDealDuration / SpeedDivisor;
            for (int round = 0; round < maxHandCount; round++)
            {
                for (int p = 0; p < GameState.PlayerCount; p++)
                {
                    var hand = Engine.State.Players[p].Hand;
                    if (round >= hand.Count) continue;
                    var card = hand[round];
                    if (!_cardViews.TryGetValue(card.InstanceId, out var view)) continue;

                    bool showFront = (p == 0);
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
                return new Vector3(0f, 0.02f, 0.06f);
            }

            if (evt.ActionType == PlayActionType.Preservation)
            {
                var list = Engine.State.PreservationZone;
                int idx = Mathf.Max(0, list.FindIndex(c => c.InstanceId == evt.CardInstanceId));
                slotLayout.GetCardTransform(CardZone.Preservation, -1, idx, Mathf.Max(1, list.Count), false, out var pos, out _);
                return pos;
            }

            if (evt.ActionType == PlayActionType.Doubt)
            {
                int targetSeat = evt.TargetPlayerId >= 0 && evt.TargetPlayerId < GameState.PlayerCount ? evt.TargetPlayerId : 0;
                var list = Engine.State.Players[targetSeat].DoubtCards;
                int idx = Mathf.Max(0, list.FindIndex(c => c.InstanceId == evt.CardInstanceId));
                slotLayout.GetCardTransform(CardZone.Doubt, targetSeat, idx, Mathf.Max(1, list.Count), false, out var pos, out _);
                return pos;
            }

            int actorSeat = evt.ActorPlayerId >= 0 && evt.ActorPlayerId < GameState.PlayerCount ? evt.ActorPlayerId : 0;
            var faceList = Engine.State.Players[actorSeat].FaceUpCards;
            int faceIdx = Mathf.Max(0, faceList.FindIndex(c => c.InstanceId == evt.CardInstanceId));
            slotLayout.GetCardTransform(CardZone.FaceUp, actorSeat, faceIdx, Mathf.Max(1, faceList.Count), true, out var facePos, out _);
            return facePos;
        }

        private IEnumerator SyncAllCardPositionsAnimatedRoutine()
        {
            float dur = Config.CardMoveDuration / SpeedDivisor;
            bool anyMoved = false;

            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var seat = Engine.State.Players[p];
                anyMoved |= AnimateCardList(seat.Hand, CardZone.Hand, p, faceUpOverride: p == 0, dur);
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

        private bool AnimateCardList(List<CardInstance> list, CardZone zone, int ownerId, bool faceUpOverride, float duration)
        {
            bool moved = false;
            for (int i = 0; i < list.Count; i++)
            {
                var card = list[i];
                if (!_cardViews.TryGetValue(card.InstanceId, out var view)) continue;

                view.CurrentZone = zone;
                view.OwnerPlayerId = ownerId;
                slotLayout.GetCardTransform(zone, ownerId, i, list.Count, faceUpOverride, out var targetPos, out var targetRot);
                float targetScale = slotLayout.GetCardScale(zone, ownerId, faceUpOverride);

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
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var seat = Engine.State.Players[p];
                SnapCardList(seat.Hand, CardZone.Hand, p, p == 0);
                SnapCardList(seat.FaceUpCards, CardZone.FaceUp, p, true);
                SnapCardList(seat.DoubtCards, CardZone.Doubt, p, false);
            }
            SnapCardList(Engine.State.PreservationZone, CardZone.Preservation, -1, false);
        }

        private void SnapCardList(List<CardInstance> list, CardZone zone, int ownerId, bool faceUp)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var card = list[i];
                if (!_cardViews.TryGetValue(card.InstanceId, out var view)) continue;
                view.CurrentZone = zone;
                view.OwnerPlayerId = ownerId;
                slotLayout.GetCardTransform(zone, ownerId, i, list.Count, faceUp, out var pos, out var rot);
                float targetScale = slotLayout.GetCardScale(zone, ownerId, faceUp);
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
            for (int p = 0; p < GameState.PlayerCount; p++)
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

            // 3. 翻开 3 位 AI 最终底牌（配合人物亲手把最后一张底牌摊放到桌面上的动作）
            for (int p = 1; p < GameState.PlayerCount; p++)
            {
                var hand = Engine.State.Players[p].Hand;
                for (int i = 0; i < hand.Count; i++)
                {
                    if (_cardViews.TryGetValue(hand[i].InstanceId, out var view))
                    {
                        slotLayout.GetCardTransform(CardZone.Hand, p, i, hand.Count, true, out var pos, out var rot);
                        float s = slotLayout.GetCardScale(CardZone.Hand, p, true);
                        SeatedStudentController.BroadcastHoldingCards(p, false);
                        if (_skipEndgameAnimRequested)
                        {
                            view.SnapTo(pos, rot, true, s);
                        }
                        else
                        {
                            SeatedStudentController.TriggerPlayCardGesture(p, pos, 0.86f / SpeedDivisor);
                            yield return WaitSkippable(0.20f / SpeedDivisor);
                            AudioManager.EnsureInstance().PlayReveal();
                            StartCoroutine(view.AnimateTo(pos, rot, true, flipDur, 0.22f, Config.MoveArcCurve, s));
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

            if (result.IsWinner(0)) AudioManager.EnsureInstance().PlayVictory();
            else AudioManager.EnsureInstance().PlayDefeat();

            if (endgameOverlay != null)
            {
                Action reviewAction = _lastCompletedReplay != null ? (Action)OpenInPlaceReplay : null;
                endgameOverlay.Show(Engine.State, result, this, onReviewClicked: reviewAction);
            }
        }

        private void OpenInPlaceReplay()
        {
            if (_lastCompletedReplay == null) return;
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
                endgameOverlay.Show(Engine.State, _lastEndgameResult, this, onReviewClicked: reviewAction);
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
            bool humanCanPlayNow = _humanAgent != null && _humanAgent.IsAwaitingTurnAction && !IsAnimating;

            foreach (var kv in _cardViews)
            {
                var view = kv.Value;
                if (view == null) continue;

                // 所有桌面牌均可悬停检视，但只有人类手牌在自己回合时呈现可操作态
                view.IsInteractable = true;
                bool isUnplayablePrisoner = humanCanPlayNow
                    && view.CurrentZone == CardZone.Hand
                    && view.OwnerPlayerId == 0
                    && view.CardType == CardType.Prisoner;
                view.SetDisabledVisual(isUnplayablePrisoner);

                CardType? known = Engine.Knowledge.TryGetLocatedKnownType(0, view.InstanceId, out var kt) ? kt : (CardType?)null;
                view.RefreshBackBadge(known, DemoXrayMode);
            }
        }

        private void SyncAllHUD()
        {
            if (hudController != null && Engine != null && Engine.State != null)
            {
                hudController.RefreshState(Engine.State);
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

            var lines = new List<string>(3);
            for (int i = 0; i < 3; i++)
            {
                if (_aiAgents[i] != null)
                {
                    lines.Add($"{Engine.State.Players[i + 1].SeatName}：{_aiAgents[i].LastReasoningHint}");
                }
            }
            actionLogPanel.ShowDemoReasoning(string.Join("\n", lines));
        }

        private List<CardInstance> CollectAllCardsFromState()
        {
            var list = new List<CardInstance>(16);
            for (int p = 0; p < GameState.PlayerCount; p++)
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
