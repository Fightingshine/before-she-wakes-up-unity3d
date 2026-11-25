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
    /// 独立 3D 牌桌全知复盘控制器：
    /// 支持从主菜单独立进入或从单人/联机结算弹窗原地切入，复用 3D 木桌、卡面、9 名角色与悬停高清放大镜。
    /// </summary>
    public sealed class TabletopReplayController : MonoBehaviour
    {
        private MatchReplayRecord _record;
        private GameConfigSO _config;
        private TableSlotLayout _layout;
        private TableRaycastController _raycast;
        private GameHUDController _gameHud;
        private ActionLogPanel _actionLogPanel;
        private ReplayHUDController _replayHud;
        private Action _onExitCallback;

        private readonly Dictionary<int, CardView> _replayCards = new Dictionary<int, CardView>();
        private readonly List<GameObject> _hiddenExistingCards = new List<GameObject>();
        private TableAtmosphereController _atmosphere;
        private bool _previousEndgameFocus;
        private int _previousViewSeat;
        private bool _previousRaycastInputEnabled;

        private int _currentFrameIndex;
        private int _perspectiveSeat = -1; // -1 = 上帝全知视角, 0..3 = 逻辑席位
        private bool _isPlaying;
        private float _playbackSpeed = 1f;
        private float _autoPlayTimer;
        private CardView _hoveredCard;
        private bool _isActive;

        public bool IsActive => _isActive;

        public void BeginReplay(
            MatchReplayRecord record,
            GameConfigSO config,
            TableSlotLayout layout,
            TableRaycastController raycast,
            GameHUDController gameHud,
            ActionLogPanel actionLogPanel,
            Action onExit)
        {
            if (record == null || record.Frames == null || record.Frames.Count == 0)
            {
                onExit?.Invoke();
                return;
            }

            if (_isActive) ExitReplay(invokeCallback: false);

            _record = record;
            _config = config != null ? config : ResourceLoader.LoadGameConfig();
            _layout = layout;
            _raycast = raycast;
            _gameHud = gameHud;
            _actionLogPanel = actionLogPanel;
            _onExitCallback = onExit;

            _currentFrameIndex = 0;
            _perspectiveSeat = -1;
            _isPlaying = false;
            _playbackSpeed = 1f;
            _autoPlayTimer = 0f;
            _isActive = true;

            StartCoroutine(BootReplayRoutine());
        }

        private IEnumerator BootReplayRoutine()
        {
            yield return ResourceLoader.PreloadAllCardTexturesAsync();
            if (!_isActive) yield break;

            // 暂隐场上已有卡牌，独立构建 24 张复盘专属 CardView（退出时完整还原）
            _hiddenExistingCards.Clear();
            var existing = FindObjectsOfType<CardView>(includeInactive: false);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].gameObject.activeSelf)
                {
                    existing[i].gameObject.SetActive(false);
                    _hiddenExistingCards.Add(existing[i].gameObject);
                }
            }

            // 退出终局俯视焦距，对齐当前视角物理方位并允许按住 Tab 俯瞰全局
            _atmosphere = FindObjectOfType<TableAtmosphereController>();
            if (_atmosphere != null)
            {
                _previousEndgameFocus = _atmosphere.IsEndgameFocus;
                _previousViewSeat = _atmosphere.ActiveViewSeat;
                _atmosphere.SetEndgameFocus(false);
            }
            else if (_layout != null)
            {
                _previousViewSeat = _layout.ActiveViewSeat;
            }

            // 隐藏常规 HUD 与手账子元素（不关闭共享 Canvas），保留右侧悬停卡面放大镜
            if (_gameHud != null) _gameHud.SetReplayOverlayMode(true);
            if (_actionLogPanel != null) _actionLogPanel.SetReplayOverlayMode(true);

            // 四席实体角色全部落座到各自物理木椅，随后将镜头对准本局默认视角
            ApplyReplaySeatAvatars();
            ApplyCameraAnchorSeat(ActiveAnchorSeat, instant: true);

            // 创建 24 张复盘 3D 卡牌
            SpawnReplayCards();

            // 绑定悬停检视（支持卡牌放大镜 + 旋转后 3D 人物档案）
            if (_raycast != null)
            {
                _previousRaycastInputEnabled = _raycast.InputEnabled;
                _raycast.InputEnabled = true;
                _raycast.SetDoubtZoneSelectionMode(false);
                _raycast.SetPlayerTargetSelectionMode(false);
                _raycast.OnCardHovered += HandleCardHovered;
                _raycast.OnStudentHovered += HandleStudentHovered;
            }

            // 构建顶部暗夜雕金复盘控制栏
            Canvas fallbackCanvas = _gameHud == null ? FindObjectOfType<Canvas>() : null;
            Transform canvasTransform = _gameHud != null ? _gameHud.transform : (fallbackCanvas != null ? fallbackCanvas.transform : null);
            if (canvasTransform != null)
            {
                _replayHud = ReplayHUDController.Create(canvasTransform, _record);
                _replayHud.transform.SetAsLastSibling();
                _replayHud.OnSeekFrame += idx => SeekTo(idx, animate: false);
                _replayHud.OnStepPrev += StepPrev;
                _replayHud.OnStepNext += StepNext;
                _replayHud.OnTogglePlay += TogglePlay;
                _replayHud.OnToggleSpeed += ToggleSpeed;
                _replayHud.OnPerspectiveSelected += SwitchPerspective;
                _replayHud.OnExitRequested += () => ExitReplay(invokeCallback: true);
            }

            // 落帧至第 0 帧
            ApplyFrame(0, animate: false);
        }

        public void ExitReplay(bool invokeCallback = true, bool restoreSceneObjects = true)
        {
            if (!_isActive) return;
            _isActive = false;
            _isPlaying = false;
            StopAllCoroutines();

            if (_raycast != null)
            {
                _raycast.OnCardHovered -= HandleCardHovered;
                _raycast.OnStudentHovered -= HandleStudentHovered;
                if (restoreSceneObjects) _raycast.InputEnabled = _previousRaycastInputEnabled;
            }

            if (_replayHud != null)
            {
                if (restoreSceneObjects) Destroy(_replayHud.gameObject);
                _replayHud = null;
            }

            if (restoreSceneObjects)
            {
                foreach (var kv in _replayCards)
                {
                    if (kv.Value != null) Destroy(kv.Value.gameObject);
                }
            }
            _replayCards.Clear();

            if (restoreSceneObjects)
            {
                for (int i = 0; i < _hiddenExistingCards.Count; i++)
                {
                    if (_hiddenExistingCards[i] != null) _hiddenExistingCards[i].SetActive(true);
                }
                if (_layout != null) _layout.SetActiveViewSeat(_previousViewSeat);
                SeatedStudentController.BroadcastCameraSeat(_previousViewSeat);
            }
            _hiddenExistingCards.Clear();

            if (restoreSceneObjects)
            {
                if (_gameHud != null)
                {
                    _gameHud.HideCardInspector();
                    _gameHud.HideStudentDossier();
                    _gameHud.SetReplayOverlayMode(false);
                }
                if (_actionLogPanel != null) _actionLogPanel.SetReplayOverlayMode(false);
                if (_atmosphere != null)
                {
                    _atmosphere.SetViewSeat(_previousViewSeat, instant: false);
                    _atmosphere.SetEndgameFocus(_previousEndgameFocus);
                }
            }
            _atmosphere = null;

            var cb = _onExitCallback;
            _onExitCallback = null;
            if (invokeCallback) cb?.Invoke();
        }

        private void OnDestroy()
        {
            if (_isActive) ExitReplay(invokeCallback: false, restoreSceneObjects: false);
        }

        private void Update()
        {
            if (!_isActive || !_isPlaying || _record == null || _record.Frames == null) return;

            _autoPlayTimer += Time.deltaTime * _playbackSpeed;
            if (_autoPlayTimer >= 1.45f)
            {
                _autoPlayTimer = 0f;
                if (_currentFrameIndex < _record.Frames.Count - 1)
                {
                    SeekTo(_currentFrameIndex + 1, animate: true);
                }
                else
                {
                    _isPlaying = false;
                    RefreshHudOnly();
                }
            }
        }

        private int ActiveAnchorSeat => _perspectiveSeat >= 0 ? _perspectiveSeat : _record.LocalViewerSeat;

        private string ResolveAvatarId(int logicalSeat)
        {
            if (_record != null && _record.Seats != null && logicalSeat >= 0 && logicalSeat < _record.Seats.Length)
            {
                string id = _record.Seats[logicalSeat].AvatarId;
                if (!string.IsNullOrEmpty(id)) return id;
            }

            var used = new HashSet<string>(StringComparer.Ordinal);
            if (_record != null && _record.Seats != null)
            {
                for (int i = 0; i < _record.Seats.Length; i++)
                    if (!string.IsNullOrEmpty(_record.Seats[i].AvatarId)) used.Add(_record.Seats[i].AvatarId);
            }
            for (int i = 0; i < MatchAvatarCatalog.All.Count; i++)
            {
                string cand = MatchAvatarCatalog.All[i].Id;
                if (!used.Contains(cand)) return cand;
            }
            return MatchAvatarCatalog.All[0].Id;
        }

        private void ApplyReplaySeatAvatars()
        {
            if (_record == null || _record.Seats == null) return;
            int seatCount = _record.EffectivePlayerCount;
            for (int logical = 0; logical < seatCount && logical < _record.Seats.Length; logical++)
            {
                var s = _record.Seats[logical];
                string avatarId = ResolveAvatarId(logical);
                if (!string.IsNullOrEmpty(avatarId))
                {
                    MatchAvatarPresenter.ApplySeat(logical, avatarId, s.DisplayName);
                }
            }
            var doubtZones = FindObjectsOfType<DoubtZoneTarget>(true);
            for (int i = 0; i < doubtZones.Length; i++)
            {
                int logicalSeat = doubtZones[i].TargetPlayerId;
                if (logicalSeat >= 0 && logicalSeat < _record.Seats.Length)
                {
                    doubtZones[i].SetOwnerDisplayName(_record.Seats[logicalSeat].DisplayName);
                }
            }
            SeatedStudentController.BroadcastSelectableTargets(null, false);
        }

        private void ApplyCameraAnchorSeat(int anchorSeat, bool instant)
        {
            if (_layout != null) _layout.SetActiveViewSeat(anchorSeat);
            if (_atmosphere != null) _atmosphere.SetViewSeat(anchorSeat, instant);
            SeatedStudentController.BroadcastCameraSeat(anchorSeat);
        }

        private void SpawnReplayCards()
        {
            var prefab = ResourceLoader.LoadCardViewPrefab();
            if (prefab == null || _record.Frames.Count == 0) return;

            var firstCards = _record.Frames[0].Cards;
            if (firstCards == null) return;

            Vector3 spawnPos = _layout != null ? _layout.GetDeckSpawnPosition() : Vector3.zero;
            for (int i = 0; i < firstCards.Length; i++)
            {
                var snap = firstCards[i];
                var go = Instantiate(prefab, spawnPos, Quaternion.identity);
                go.name = $"ReplayCard_{snap.InstanceId}_{snap.Type}";
                var view = go.GetComponent<CardView>();
                var cardInst = CardInstance.Create(snap.InstanceId, snap.Type);
                view.Initialize(cardInst, _config);
                view.IsInteractable = true;
                _replayCards[snap.InstanceId] = view;
            }
        }

        private void SeekTo(int frameIndex, bool animate)
        {
            if (!_isActive || _record == null || _record.Frames == null || _record.Frames.Count == 0) return;
            int clamped = Mathf.Clamp(frameIndex, 0, _record.Frames.Count - 1);
            if (!animate && _isPlaying && clamped == _record.Frames.Count - 1) _isPlaying = false;
            ApplyFrame(clamped, animate);
        }

        private void StepPrev()
        {
            _isPlaying = false;
            AudioManager.EnsureInstance().PlayUiClick();
            SeekTo(_currentFrameIndex - 1, animate: false);
        }

        private void StepNext()
        {
            _isPlaying = false;
            AudioManager.EnsureInstance().PlayUiClick();
            SeekTo(_currentFrameIndex + 1, animate: true);
        }

        private void TogglePlay()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            if (!_isPlaying && _currentFrameIndex >= _record.Frames.Count - 1)
            {
                _currentFrameIndex = 0;
                ApplyFrame(0, animate: false);
            }
            _isPlaying = !_isPlaying;
            _autoPlayTimer = 0f;
            RefreshHudOnly();
        }

        private void ToggleSpeed()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            _playbackSpeed = _playbackSpeed < 1.5f ? 2f : 1f;
            RefreshHudOnly();
        }

        private void SwitchPerspective(int seat)
        {
            AudioManager.EnsureInstance().PlayUiClick();
            _perspectiveSeat = seat;
            if (_gameHud != null) _gameHud.HideStudentDossier();
            // 镜头围绕 360° 实景房间平滑旋转到对应人物物理座位，原主视角人物同步在原位现身
            ApplyCameraAnchorSeat(ActiveAnchorSeat, instant: false);
            ApplyFrame(_currentFrameIndex, animate: false);
        }

        private void ApplyFrame(int frameIndex, bool animate)
        {
            _currentFrameIndex = frameIndex;
            var frame = _record.Frames[frameIndex];
            bool isOmniscient = _perspectiveSeat < 0;
            bool isEndgameFrame = frame.EventType == GameEventType.MatchEnded;
            int anchorSeat = ActiveAnchorSeat;

            // 上帝视角或终局帧时全员亮牌铺桌；单人主视角时其他席位角色在各自木椅上持牌扇
            bool openOtherHands = isOmniscient || isEndgameFrame;
            int seatCount = _record.EffectivePlayerCount;
            for (int seat = 0; seat < seatCount; seat++)
            {
                bool seatHandOpen = openOtherHands || seat == anchorSeat;
                SeatedStudentController.BroadcastHoldingCards(seat, !seatHandOpen);
            }
            SeatedStudentController.BroadcastActiveSeat(frame.ActiveSeat);

            // 预统计每个 (zone, logicalSeat) 的卡牌总数
            var zoneCounts = new Dictionary<(CardZone, int), int>();
            for (int i = 0; i < frame.Cards.Length; i++)
            {
                var c = frame.Cards[i];
                int ownerSeat = c.Zone == CardZone.Preservation ? -1 : c.OwnerSeat;
                var key = (c.Zone, ownerSeat);
                zoneCounts[key] = zoneCounts.TryGetValue(key, out int cur) ? cur + 1 : 1;
            }

            float dur = animate ? Mathf.Max(0.18f, 0.36f / _playbackSpeed) : 0f;
            bool anyMoved = false;

            for (int i = 0; i < frame.Cards.Length; i++)
            {
                var c = frame.Cards[i];
                if (!_replayCards.TryGetValue(c.InstanceId, out var view) || view == null) continue;

                int ownerSeat = c.Zone == CardZone.Preservation ? -1 : c.OwnerSeat;
                int totalInZone = zoneCounts[(c.Zone, ownerSeat)];
                bool showFront = ShouldShowCardFront(c, isOmniscient, isEndgameFrame);

                view.CurrentZone = c.Zone;
                view.OwnerPlayerId = ownerSeat;

                Vector3 targetPos;
                Quaternion targetRot;
                float targetScale;

                if (c.Zone == CardZone.Hand && showFront && ownerSeat != anchorSeat)
                {
                    _layout.GetReplayOpenHandTransform(ownerSeat, c.SlotIndex, totalInZone, out targetPos, out targetRot);
                    targetScale = _layout.GetReplayOpenHandScale(ownerSeat);
                }
                else
                {
                    _layout.GetCardTransform(c.Zone, ownerSeat, c.SlotIndex, totalInZone, showFront, out targetPos, out targetRot);
                    targetScale = _layout.GetCardScale(c.Zone, ownerSeat, showFront);
                }

                bool moved = (view.transform.position - targetPos).sqrMagnitude > 0.0004f
                    || view.IsFaceUp != showFront
                    || Mathf.Abs(view.transform.localScale.x - targetScale) > 0.01f;

                view.StopMoveAnimation();
                if (animate && moved)
                {
                    anyMoved = true;
                    StartCoroutine(view.AnimateTo(targetPos, targetRot, showFront, dur, _config.MoveArcHeight, _config.MoveArcCurve, targetScale));
                }
                else
                {
                    view.SnapTo(targetPos, targetRot, showFront, targetScale);
                }

                // 席位视角下的已知角标
                CardType? knownByPerspective = null;
                if (!showFront && !isOmniscient && _perspectiveSeat >= 0 && frame.SeatKnowledge != null
                    && _perspectiveSeat < frame.SeatKnowledge.Length && frame.SeatKnowledge[_perspectiveSeat].KnowsCard(c.InstanceId))
                {
                    knownByPerspective = c.Type;
                }
                view.RefreshBackBadge(knownByPerspective, demoXrayActive: false);

                // 复盘高亮：焦点牌暖金边 + 犯人暗红边（仅上帝视角、终局帧或当前席位合法已知时亮红边）
                bool isFocus = c.InstanceId == frame.FocusCardId || c.InstanceId == frame.SecondaryCardId;
                bool revealPrisoner = c.Type == CardType.Prisoner && (isOmniscient || isEndgameFrame || knownByPerspective.HasValue
                    || (c.Zone == CardZone.Hand && c.OwnerSeat == _perspectiveSeat));
                view.SetReplayHighlight(isFocus, revealPrisoner);
            }

            // 顺序播放时播放角色出牌手势与轻量音效
            if (animate && anyMoved)
            {
                AudioManager.EnsureInstance().PlayCardPlace();
                if (frame.ActorSeat >= 0 && frame.ActorSeat < seatCount && frame.ActorSeat != anchorSeat
                    && frame.FocusCardId >= 0 && _replayCards.TryGetValue(frame.FocusCardId, out var focusView))
                {
                    SeatedStudentController.TriggerPlayCardGesture(frame.ActorSeat, focusView.transform.position, 0.72f / _playbackSpeed);
                }
            }

            RefreshHudOnly();
            if (_hoveredCard != null) HandleCardHovered(_hoveredCard);
        }

        private bool ShouldShowCardFront(ReplayCardSnapshot card, bool isOmniscient, bool isEndgameFrame)
        {
            if (isOmniscient || isEndgameFrame || card.IsFaceUp) return true;
            if (card.Zone == CardZone.Hand && card.OwnerSeat == _perspectiveSeat) return true;
            return false;
        }

        private void RefreshHudOnly()
        {
            if (_replayHud == null || _record == null || _currentFrameIndex < 0 || _currentFrameIndex >= _record.Frames.Count) return;
            _replayHud.RefreshFrameUI(_record, _record.Frames[_currentFrameIndex], _currentFrameIndex, _perspectiveSeat, _isPlaying, _playbackSpeed);
        }

        private void HandleStudentHovered(int logicalSeat)
        {
            if (_gameHud == null || !_isActive || _record == null || _record.Seats == null) return;
            int seatCount = _record.EffectivePlayerCount;
            if (logicalSeat < 0 || logicalSeat >= _record.Seats.Length || logicalSeat == ActiveAnchorSeat)
            {
                _gameHud.HideStudentDossier();
                return;
            }
            int screenSlot = (logicalSeat - ActiveAnchorSeat + seatCount) % seatCount;
            var seat = _record.Seats[logicalSeat];
            var frame = _record.Frames[_currentFrameIndex];
            _gameHud.ShowStudentDossier(screenSlot, null, frame.ActiveSeat == logicalSeat, ResolveAvatarId(logicalSeat), seat.DisplayName, !seat.IsHuman, worldSeatId: logicalSeat);
        }

        private void HandleCardHovered(CardView view)
        {
            _hoveredCard = view;
            if (_gameHud == null || !_isActive) return;

            if (view == null)
            {
                _gameHud.HideCardInspector();
                return;
            }

            var frame = _record.Frames[_currentFrameIndex];
            bool isOmniscient = _perspectiveSeat < 0 || frame.EventType == GameEventType.MatchEnded;
            if (isOmniscient || view.IsFaceUp)
            {
                _gameHud.ShowCardInspector(view.CardType, isFromMemory: false);
                return;
            }

            bool known = _perspectiveSeat >= 0 && frame.SeatKnowledge != null && _perspectiveSeat < frame.SeatKnowledge.Length
                && frame.SeatKnowledge[_perspectiveSeat].KnowsCard(view.InstanceId);
            if (known)
            {
                _gameHud.ShowCardInspector(view.CardType, isFromMemory: true);
            }
            else
            {
                _gameHud.ShowUnknownCardInspector(view.CurrentZone);
            }
        }
    }
}
