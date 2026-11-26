using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Lan;
using ColdHer.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    /// <summary>客机牌桌只渲染席位投影，不实例化规则引擎。房主本机也使用同一视图。</summary>
    public sealed class LanTabletopSession : MonoBehaviour
    {
        private readonly struct CardInspectMeta
        {
            public readonly CardType Type;
            public readonly bool CanSee;
            public readonly bool IsFromMemory;

            public CardInspectMeta(CardType type, bool canSee, bool isFromMemory)
            {
                Type = type;
                CanSee = canSee;
                IsFromMemory = isFromMemory;
            }
        }

        private readonly Dictionary<int, CardView> _cards = new Dictionary<int, CardView>();
        private readonly Dictionary<int, int> _ownSlots = new Dictionary<int, int>();
        private readonly Dictionary<int, CardInspectMeta> _cardMeta = new Dictionary<int, CardInspectMeta>();
        private readonly HashSet<int> _rendered = new HashSet<int>();
        private readonly string[] _avatars = new string[GameState.MaxPlayerCount];
        private readonly string[] _lastSpokenLines = new string[GameState.MaxPlayerCount];
        private LanRoomConnection _session;
        private TabletopDirector _director;
        private TableSlotLayout _layout;
        private TableRaycastController _raycast;
        private SkillPromptModal _modal;
        private GameHUDController _gameHud;
        private EndgameOverlayController _ending;
        private ActionLogPanel _logs;
        private GameConfigSO _config;
        private GameObject _cardPrefab;
        private RectTransform _journal, _targetActions;
        private UIMotionJuice _journalJuice;
        private TMP_Text _journalText;
        private Button _cancelTarget;
        private DoubtZoneTarget[] _doubtZones;
        private LanDecision _targetDecision;
        private LanDecisionOption[] _targetOptions;
        private bool _targetIsDoubt;
        private string _targetPrompt;
        private LanSeatView _lastView;
        private LanDecision _lastDecision;
        private CardView _selectedCard;
        private int _selectedSlot = -1;
        private int _hoveredSeat = -1;
        private string _lastStatus;
        private GameState _names;
        private TableAtmosphereController _atmosphere;
        private TabletopReplayController _replay;
        private DebugPerspectiveOverlay _debugOverlay;
        private bool _debugModeActive;
        private int _debugViewSeat = -1;
        private Coroutine _skillBannerCoroutine;
        private bool _raycastSubscribed;
        private bool _viewSeatInitialized;
        private bool _seatIntroLogged;

        public void Bind(LanRoomConnection session, TabletopDirector director, GameConfigSO config,
            TableSlotLayout layout, TableRaycastController raycast, GameHUDController hud, SkillPromptModal modal,
            EndgameOverlayController ending, ActionLogPanel logs)
        {
            _session = session;
            _director = director;
            _config = config;
            _layout = layout;
            _raycast = raycast;
            _gameHud = hud;
            _modal = modal;
            _ending = ending;
            _logs = logs;
            _atmosphere = FindObjectOfType<TableAtmosphereController>();
            _doubtZones = FindObjectsOfType<DoubtZoneTarget>(true);
            _cardPrefab = ResourceLoader.LoadCardViewPrefab();
            Transform canvas = hud != null ? hud.transform : FindObjectOfType<Canvas>().transform;
            BuildHud(canvas);
            SubscribeRaycast();
            _session.TableChanged += Refresh;
            _session.Changed += Refresh;
            _session.ReplayAvailable += RefreshEndgameReplayButton;
            _session.NotifyTableReady();
            Refresh();
        }

        private void SubscribeRaycast()
        {
            if (_raycast == null || _raycastSubscribed) return;
            _raycastSubscribed = true;
            _raycast.OnCardClicked += SelectCard;
            _raycast.OnCardHovered += HoverCard;
            _raycast.OnStudentHovered += HoverStudent;
            _raycast.OnCancelRequested += ClearSelection;
            _raycast.OnDoubtZoneClicked += SelectDisplayTarget;
            _raycast.OnPlayerTargetClicked += SelectDisplayTarget;
        }

        private void UnsubscribeRaycast()
        {
            if (_raycast == null || !_raycastSubscribed) return;
            _raycastSubscribed = false;
            _raycast.OnCardClicked -= SelectCard;
            _raycast.OnCardHovered -= HoverCard;
            _raycast.OnStudentHovered -= HoverStudent;
            _raycast.OnCancelRequested -= ClearSelection;
            _raycast.OnDoubtZoneClicked -= SelectDisplayTarget;
            _raycast.OnPlayerTargetClicked -= SelectDisplayTarget;
        }

        private int SeatCount => _lastView?.Seats != null && _lastView.Seats.Length > 0
            ? _lastView.Seats.Length
            : (_session != null ? _session.ActiveSeatCount : GameState.DefaultPlayerCount);
        private int ActiveRoundSeat => _session.RoundSeat >= 0 ? _session.RoundSeat : _session.LocalSeat;
        private int ActiveViewSeat => _debugModeActive && _debugViewSeat >= 0 && _debugViewSeat < SeatCount ? _debugViewSeat : ActiveRoundSeat;
        private int DisplaySeat(int seat) => seat < 0 ? -1 : (seat - ActiveViewSeat + SeatCount) % SeatCount;
        private static int SlotKey(LanCardSlot card) => (card.Zone + 1) * 10000 + (card.OwnerSeat + 1) * 100 + card.SlotIndex + 1;

        private string GetCharacterName(int seatId)
        {
            if (_lastView?.Seats != null && seatId >= 0 && seatId < _lastView.Seats.Length)
            {
                var seat = _lastView.Seats[seatId];
                var avatar = MatchAvatarCatalog.Find(seat.AvatarId);
                if (avatar != null) return avatar.DisplayName;
                if (!string.IsNullOrEmpty(seat.DisplayName)) return seat.DisplayName;
            }
            if (_names != null && seatId >= 0 && seatId < _names.SeatCount)
                return _names.Players[seatId].SeatName;
            return $"{seatId + 1}号位";
        }

        private void BuildHud(Transform canvas)
        {
            // 统一复用单人模式同款三枚手绘复古印章坞、右侧高清检视框与底部自选胶囊
            _gameHud?.InitializeLan(
                ShowJournal,
                _session.ReturnToLobby,
                onFaceUp: () => Play(PlayActionType.FaceUpSkill),
                onPreservation: () => Play(PlayActionType.Preservation),
                onDoubt: () => Play(PlayActionType.Doubt),
                onPreviewZoneHover: PreviewActionZoneHover,
                onSelfTarget: () => SubmitTarget(ActiveRoundSeat));

            // 仅在 3D 选人/怀疑模式下轻巧浮现于右下角的暗铜辅助胶囊（不遮挡手牌）
            var mobileCanvas = MobileAdaptiveCanvas.EnsureOnCanvas(canvas);
            UiSafeInsets safe = mobileCanvas != null ? mobileCanvas.CurrentInsets : UiSafeInsets.Zero;
            float btnW = UIStyleHelper.Pick(114f, 174f, 144f);
            float btnH = UIStyleHelper.Pick(40f, 62f, 52f);
            _targetActions = UIStyleHelper.CreateRect("LanTargetActions", canvas);
            _targetActions.anchorMin = new Vector2(1f, 0f);
            _targetActions.anchorMax = new Vector2(1f, 0f);
            _targetActions.pivot = new Vector2(1f, 0f);
            _targetActions.anchoredPosition = new Vector2(-24f - safe.Right, 24f + safe.Bottom);
            _targetActions.sizeDelta = new Vector2(btnW * 2f + 24f, btnH + 2f);
            var hlg = _targetActions.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;

            var listBtn = UIStyleHelper.CreatePillButton("名单选人", _targetActions, "名单选人", 15f, Color.white, OpenTargetList);
            listBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(btnW, btnH);
            _cancelTarget = UIStyleHelper.CreatePillButton("取消怀疑", _targetActions, "取消怀疑", 15f, UIStyleHelper.ButtonAccentWine, ClearSelection, useBrassStyle: false);
            _cancelTarget.GetComponent<RectTransform>().sizeDelta = new Vector2(btnW, btnH);
            _targetActions.gameObject.SetActive(false);

            // 旧校舍暗黑曜石×天鹅绒托盘风格「私密查验手账」弹窗
            var journalBackdrop = UIStyleHelper.CreatePanel("LanPrivateJournal", canvas, new Color(0.02f, 0.015f, 0.012f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(journalBackdrop.rectTransform);
            _journal = journalBackdrop.rectTransform;

            var win = UIStyleHelper.CreateObsidianModal("JournalWindow", journalBackdrop.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            UIStyleHelper.FitModalWindow(win, canvas, UIStyleHelper.Pick(880f, 1280f, 1080f), UIStyleHelper.Pick(600f, 820f, 720f));
            _journalJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _journalJuice.HoverScale = 1f;

            var seal = UIStyleHelper.CreateIcon("JournalSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-36f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(50f, 50f);
            seal.color = new Color(1f, 1f, 1f, 0.86f);

            var title = UIStyleHelper.CreateText("JournalTitle", win, "私密查验手账", 26f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.10f, 0.845f);
            title.rectTransform.anchorMax = new Vector2(0.90f, 0.935f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var divider = UIStyleHelper.CreateGoldDivider("JournalDivider", win, 0.58f);
            divider.rectTransform.anchorMin = new Vector2(0.12f, 0.832f);
            divider.rectTransform.anchorMax = new Vector2(0.88f, 0.837f);
            divider.rectTransform.offsetMin = Vector2.zero;
            divider.rectTransform.offsetMax = Vector2.zero;

            var tray = UIStyleHelper.CreateVelvetTray("JournalTray", win, 0.96f);
            tray.rectTransform.anchorMin = new Vector2(0.06f, 0.165f);
            tray.rectTransform.anchorMax = new Vector2(0.94f, 0.805f);
            tray.rectTransform.offsetMin = Vector2.zero;
            tray.rectTransform.offsetMax = Vector2.zero;

            var scroll = tray.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = tray.rectTransform;
            scroll.horizontal = false;
            UIStyleHelper.ConfigureTouchScroll(scroll);
            tray.gameObject.AddComponent<RectMask2D>();

            var content = UIStyleHelper.CreateRect("JournalContent", tray.transform);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(24f, 0f);
            content.offsetMax = new Vector2(-24f, -18f);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 0, 18);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            scroll.content = content;

            _journalText = UIStyleHelper.CreateText("Entries", content, "", 18f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _journalText.lineSpacing = 6f;

            var closeBtn = UIStyleHelper.CreateButton("合上手账", win, "合上手账", 18f, new Color(0.30f, 0.24f, 0.19f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _journal.gameObject.SetActive(false);
            }, useSerif: true);
            var closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.5f, 0.048f);
            closeRt.anchorMax = new Vector2(0.5f, 0.048f);
            closeRt.pivot = new Vector2(0.5f, 0f);
            closeRt.sizeDelta = new Vector2(UIStyleHelper.Pick(220f, 306f, 264f), UIStyleHelper.Pick(48f, 68f, 58f));
            _journal.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_session == null) return;
            UpdateClock();
            if (Input.GetKeyDown(KeyCode.Escape) && (_replay == null || !_replay.IsActive))
            {
                if (_journal != null && _journal.gameObject.activeSelf)
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    _journal.gameObject.SetActive(false);
                }
                else if (_gameHud != null && _gameHud.TryConsumeBackKey()) { }
                else if (_logs != null && _logs.TryCloseJournalOnBack()) { }
                else ClearSelection();
            }
            if (_lastView != null && !_lastView.HasEndgame && (_replay == null || !_replay.IsActive))
            {
                DebugPerspectiveOverlay.HandleHotkeys(
                    ref _debugModeActive,
                    SeatCount,
                    ActiveRoundSeat,
                    ToggleDebugPerspectiveMode,
                    SetDebugPerspectiveSeat);
            }
        }

        private DebugPerspectiveOverlay EnsureDebugOverlay()
        {
            if (_debugOverlay != null) return _debugOverlay;
            Transform canvas = _gameHud != null ? _gameHud.transform : FindObjectOfType<Canvas>()?.transform;
            if (canvas == null) return null;
            _debugOverlay = DebugPerspectiveOverlay.Create(canvas, SetDebugPerspectiveSeat, () => ExitDebugPerspectiveMode(restoreVisuals: true));
            return _debugOverlay;
        }

        private string[] GetSeatDisplayNames()
        {
            int count = SeatCount;
            var names = new string[count];
            for (int i = 0; i < count; i++) names[i] = GetCharacterName(i);
            return names;
        }

        private void ToggleDebugPerspectiveMode()
        {
            if (_lastView == null || _lastView.HasEndgame || (_replay != null && _replay.IsActive)) return;
            AudioManager.EnsureInstance().PlayUiClick();
            if (_debugModeActive)
            {
                ExitDebugPerspectiveMode(restoreVisuals: true);
                return;
            }
            _debugModeActive = true;
            _debugViewSeat = ActiveRoundSeat;
            EnsureDebugOverlay()?.Show(GetSeatDisplayNames(), ActiveRoundSeat, ActiveViewSeat);
        }

        private void SetDebugPerspectiveSeat(int seatIndex)
        {
            if (!_debugModeActive || _lastView == null) return;
            int clamped = Mathf.Clamp(seatIndex, 0, SeatCount - 1);
            if (_debugViewSeat == clamped)
            {
                _debugOverlay?.UpdateState(GetSeatDisplayNames(), ActiveRoundSeat, ActiveViewSeat);
                return;
            }

            _debugViewSeat = clamped;
            if (ActiveViewSeat != ActiveRoundSeat)
            {
                if (_targetDecision != null && _targetIsDoubt) EndTargetSelection();
                _selectedSlot = -1;
                _selectedCard = null;
                foreach (var card in _cards.Values) card.SetSelected(false);
                _layout?.SetActionPreviewZone(0);
                _gameHud?.HideActionChoiceBar();
            }

            _gameHud?.HideStudentDossier();
            _gameHud?.HideCardInspector();
            _logs?.HideAllBubbles();
            ApplyActiveViewSeatVisuals(instantCamera: false);
            _debugOverlay?.UpdateState(GetSeatDisplayNames(), ActiveRoundSeat, ActiveViewSeat);

            if (ActiveViewSeat == ActiveRoundSeat && _session.CurrentDecision?.Kind == LanDecisionKind.TurnAction && _targetDecision == null)
            {
                _gameHud?.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
            }
        }

        private void ExitDebugPerspectiveMode(bool restoreVisuals)
        {
            if (!_debugModeActive) return;
            bool wasOtherSeat = ActiveViewSeat != ActiveRoundSeat;
            _debugModeActive = false;
            _debugViewSeat = -1;
            _debugOverlay?.Hide();
            if (!restoreVisuals) return;

            if (wasOtherSeat)
            {
                _gameHud?.HideStudentDossier();
                _gameHud?.HideCardInspector();
                ApplyActiveViewSeatVisuals(instantCamera: false);
                if (_session.CurrentDecision?.Kind == LanDecisionKind.TurnAction && _targetDecision == null)
                {
                    _gameHud?.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
                }
            }
        }

        private void ApplyActiveViewSeatVisuals(bool instantCamera)
        {
            int viewSeat = ActiveViewSeat;
            if (_layout != null) _layout.SetActiveViewSeat(viewSeat);
            if (_atmosphere != null) _atmosphere.SetViewSeat(viewSeat, instant: instantCamera);
            SeatedStudentController.BroadcastCameraSeat(viewSeat);
            if (_lastView != null) RenderCards(_lastView);
            SyncTurnActionBar();
        }

        private void Refresh()
        {
            if (_session == null || !isActiveAndEnabled) return;
            var view = _session.CurrentView;
            if (view != null && view != _lastView)
            {
                if (!view.HasEndgame && _replay != null && _replay.IsActive)
                {
                    _replay.ExitReplay(invokeCallback: false);
                    SubscribeRaycast();
                }
                _lastView = view;
                int mySeat = ActiveRoundSeat;
                if (view.HasEndgame) ExitDebugPerspectiveMode(restoreVisuals: true);
                int viewSeat = ActiveViewSeat;
                if (_layout != null) _layout.SetActiveViewSeat(viewSeat);
                if (_atmosphere != null) _atmosphere.SetViewSeat(viewSeat, instant: !_viewSeatInitialized);
                _viewSeatInitialized = true;
                SeatedStudentController.BroadcastCameraSeat(viewSeat);

                _names = GameState.CreateEmpty(view.PreservationThreshold, playerCount: view.Seats.Length);
                foreach (var seat in view.Seats)
                {
                    var avatar = MatchAvatarCatalog.Find(seat.AvatarId);
                    string characterName = avatar != null ? avatar.DisplayName : seat.DisplayName;
                    var player = _names.Players[seat.SeatId];
                    player.SeatName = characterName;
                    player.AvatarId = seat.AvatarId;
                    for (int i = 0; i < seat.HandCount; i++) player.Hand.Add(null);
                    for (int i = 0; i < seat.Doubt.Length; i++) player.DoubtCards.Add(null);
                    if (seat.SeatId >= 0 && seat.SeatId < _avatars.Length && _avatars[seat.SeatId] == seat.AvatarId) continue;
                    if (seat.SeatId >= 0 && seat.SeatId < _avatars.Length) _avatars[seat.SeatId] = seat.AvatarId;
                    MatchAvatarPresenter.ApplySeat(seat.SeatId, seat.AvatarId, characterName);
                }
                foreach (var zone in _doubtZones)
                {
                    if (zone.TargetPlayerId >= 0 && zone.TargetPlayerId < _names.SeatCount)
                        zone.SetOwnerDisplayName(_names.Players[zone.TargetPlayerId].SeatName);
                }
                if (!_seatIntroLogged && _logs != null && mySeat >= 0 && mySeat < _names.SeatCount)
                {
                    _seatIntroLogged = true;
                    var peers = new List<string>(SeatCount - 1);
                    for (int off = 1; off < SeatCount; off++)
                    {
                        int logical = (mySeat + off) % SeatCount;
                        peers.Add($"{_names.Players[logical].SeatName}({logical + 1}号位)");
                    }
                    _logs.AppendLog($"随机落座（{SeatCount}人局）：你扮演【{_names.Players[mySeat].SeatName}】位于 {mySeat + 1} 号位（顺时针：{string.Join(" → ", peers)}）");
                }
                if (view.HasPublicEvent)
                {
                    _logs?.AppendLog(view.PublicEvent.Message);
                    PlayGesture(view.PublicEvent);
                    ShowLanCharacterBubbles(view, view.PublicEvent);
                    if (view.PublicEvent.Kind == LanPublicEventKind.SkillAnnounced
                        || (view.PublicEvent.Kind == LanPublicEventKind.CardPlayed
                            && view.PublicEvent.ActionType == (int)PlayActionType.FaceUpSkill))
                    {
                        ShowSkillBannerTimed(view.PublicEvent.Message);
                    }
                }
                SeatedStudentController.BroadcastHoldingCards(-1, true);
                SeatedStudentController.BroadcastActiveSeat(view.CurrentTurnSeat);
                _gameHud?.RefreshLanProgress(view.Preservation.Length, view.PreservationThreshold,
                    view.Seats.Sum(seat => seat.HandCount), view.HasEndgame, view.Seats.Length);
                HoverStudent(_hoveredSeat);
                RenderCards(view);
                if (_debugModeActive) _debugOverlay?.UpdateState(GetSeatDisplayNames(), mySeat, ActiveViewSeat);
                if (view.HasEndgame && view.Endgame != null) ShowEnding(view.Endgame);
            }

            var current = _session.CurrentDecision;
            if (!ReferenceEquals(current, _lastDecision))
            {
                EndTargetSelection();
                _lastDecision = current;
                _selectedSlot = -1;
                _selectedCard = null;
                foreach (var card in _cards.Values) card.SetSelected(false);
                _layout?.SetActionPreviewZone(0);
                _gameHud?.HideActionChoiceBar();
                _gameHud?.HideToast();
                _modal?.Hide();
                if (current != null)
                {
                    _journal.gameObject.SetActive(false);
                    if (current.Kind == LanDecisionKind.TurnAction)
                    {
                        _gameHud?.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
                    }
                    else
                    {
                        PresentChoice(current);
                    }
                }
            }
            bool inReplay = _replay != null && _replay.IsActive;
            if (_raycast != null && !inReplay) _raycast.InputEnabled = current?.Kind == LanDecisionKind.TurnAction || _targetDecision != null;
            if (_lastView?.HasEndgame == true && _session.Lobby?.People != null)
                _ending?.SetRoomStandings("房间积分 · " + string.Join("　", _session.Lobby.People.Take(6)
                    .Select(person => $"{person.Nickname} {person.Points} 分" + (person.Champion ? "〔冠军〕" : ""))));
            if (!inReplay) SyncTurnActionBar();
            UpdateClock();
        }

        private void RenderCards(LanSeatView view)
        {
            if (_layout == null || _cardPrefab == null) return;
            _rendered.Clear();
            _ownSlots.Clear();
            _cardMeta.Clear();
            foreach (var seat in view.Seats)
            {
                RenderZone(seat.Hand, view.HasEndgame);
                RenderZone(seat.FaceUp, view.HasEndgame);
                RenderZone(seat.Doubt, view.HasEndgame);
            }
            RenderZone(view.Preservation, view.HasEndgame);
            foreach (var key in _cards.Keys.Where(key => !_rendered.Contains(key)).ToArray())
            {
                if (_selectedCard == _cards[key]) _selectedCard = null;
                Destroy(_cards[key].gameObject);
                _cards.Remove(key);
            }
        }

        private void RenderZone(LanCardSlot[] slots, bool endgame)
        {
            int mySeat = ActiveRoundSeat;
            foreach (var slot in slots)
            {
                int key = SlotKey(slot);
                int ownerSeat = (CardZone)slot.Zone == CardZone.Preservation ? -1 : slot.OwnerSeat;
                bool canSee = slot.CardType >= 0 && Enum.IsDefined(typeof(CardType), slot.CardType);
                var type = canSee ? (CardType)slot.CardType : CardType.HomeGoer;
                bool localHand = ownerSeat == mySeat && slot.Zone == (int)CardZone.Hand;
                bool faceUp = canSee && (slot.IsFaceUp || localHand || endgame);
                bool isFromMemory = canSee && !slot.IsFaceUp && !localHand && !endgame;
                _rendered.Add(key);
                _cardMeta[key] = new CardInspectMeta(type, canSee, isFromMemory);
                if (!_cards.TryGetValue(key, out var card) || card.CardType != type)
                {
                    if (card != null)
                    {
                        if (_selectedCard == card) _selectedCard = null;
                        Destroy(card.gameObject);
                    }
                    card = Instantiate(_cardPrefab, transform).GetComponent<CardView>();
                    var model = CardInstance.Create(key, type);
                    model.OwnerPlayerId = ownerSeat;
                    model.Zone = (CardZone)slot.Zone;
                    model.IsFaceUp = faceUp;
                    card.Initialize(model, _config);
                    _cards[key] = card;
                }
                card.CurrentZone = (CardZone)slot.Zone;
                card.OwnerPlayerId = ownerSeat;
                _layout.GetCardTransform((CardZone)slot.Zone, ownerSeat, slot.SlotIndex, slots.Length, faceUp, out var pos, out var rot);
                float targetScale = _layout.GetCardScale((CardZone)slot.Zone, ownerSeat, faceUp);
                card.SnapTo(pos, rot, faceUp, targetScale);
                card.IsInteractable = localHand && ActiveViewSeat == mySeat && canSee && !endgame;
                card.RefreshBackBadge(canSee ? (CardType?)type : null, false);
                if (localHand)
                {
                    _ownSlots[key] = slot.SlotIndex;
                    if (slot.SlotIndex == _selectedSlot) _selectedCard = card;
                }
            }
        }

        private void PlayGesture(LanPublicEvent evt)
        {
            if (evt.Kind == LanPublicEventKind.CardPlayed && _layout != null && evt.ActorSeat != ActiveRoundSeat)
            {
                int targetSeat = evt.TargetSeat >= 0 ? evt.TargetSeat : evt.ActorSeat;
                _layout.GetCardTransform((CardZone)evt.ToZone, (CardZone)evt.ToZone == CardZone.Preservation ? -1 : targetSeat,
                    0, 1, false, out var point, out _);
                SeatedStudentController.TriggerPlayCardGesture(evt.ActorSeat, point, .45f);
                if (evt.ActionType == (int)PlayActionType.Doubt)
                    SeatedStudentController.BroadcastDoubtEvent(evt.ActorSeat, evt.TargetSeat);
            }
        }

        private void ShowLanCharacterBubbles(LanSeatView view, LanPublicEvent evt)
        {
            if (_logs == null || view?.Seats == null || evt == null) return;
            int myView = ActiveViewSeat;

            if (evt.Kind == LanPublicEventKind.MatchStarted && view.Seats.Length > 1)
            {
                int speaker = evt.ActorSeat >= 0 && evt.ActorSeat < view.Seats.Length && evt.ActorSeat != myView
                    ? evt.ActorSeat
                    : (myView + 1) % view.Seats.Length;
                int slot = DisplaySeat(speaker);
                if (slot >= 1 && slot < view.Seats.Length)
                {
                    string openLine = CharacterDialogueCatalog.PickOpeningLine(
                        view.Seats[speaker].AvatarId, (view.RoundId?.GetHashCode() ?? 0) ^ (speaker * 97));
                    if (!string.IsNullOrEmpty(openLine))
                    {
                        _lastSpokenLines[speaker] = openLine;
                        _logs.ShowBubble(slot, GetCharacterName(speaker), openLine, speaker);
                    }
                }
                return;
            }

            if (evt.Kind != LanPublicEventKind.CardPlayed) return;

            if (evt.ActorSeat >= 0 && evt.ActorSeat < view.Seats.Length && evt.ActorSeat != myView)
            {
                var actorInfo = view.Seats[evt.ActorSeat];
                if (actorInfo.IsAiControlled)
                {
                    int actorSlot = DisplaySeat(evt.ActorSeat);
                    if (actorSlot >= 1 && actorSlot < view.Seats.Length)
                    {
                        var actionType = (PlayActionType)evt.ActionType;
                        CardType? publicCard = actionType == PlayActionType.FaceUpSkill && evt.CardType >= 0
                            && Enum.IsDefined(typeof(CardType), evt.CardType)
                            ? (CardType?)evt.CardType
                            : null;
                        string targetName = actionType == PlayActionType.Doubt && evt.TargetSeat >= 0 && evt.TargetSeat < view.Seats.Length
                            ? GetCharacterName(evt.TargetSeat)
                            : null;
                        int seed = unchecked((view.RoundId?.GetHashCode() ?? 0) ^ (view.TurnCount * 104729) ^ (evt.ActorSeat * 397) ^ (evt.ActionType * 17));
                        string line = CharacterDialogueCatalog.SelectTurnDialogue(
                            actorInfo.AvatarId, null, actionType, publicCard, targetName, seed, _lastSpokenLines[evt.ActorSeat]);
                        if (!string.IsNullOrEmpty(line))
                        {
                            _lastSpokenLines[evt.ActorSeat] = line;
                            _logs.ShowBubble(actorSlot, GetCharacterName(evt.ActorSeat), line, evt.ActorSeat);
                        }
                    }
                }
            }

            if (evt.ActionType == (int)PlayActionType.Doubt
                && evt.TargetSeat >= 0 && evt.TargetSeat < view.Seats.Length
                && evt.TargetSeat != myView && evt.TargetSeat != evt.ActorSeat)
            {
                int targetSlot = DisplaySeat(evt.TargetSeat);
                if (targetSlot >= 1 && targetSlot < view.Seats.Length)
                {
                    int reactSeed = unchecked((view.RoundId?.GetHashCode() ?? 0) ^ (view.TurnCount * 131) ^ (evt.TargetSeat * 37) ^ (evt.ActorSeat * 11));
                    string reactLine = CharacterDialogueCatalog.PickDoubtReaction(
                        view.Seats[evt.TargetSeat].AvatarId, reactSeed, _lastSpokenLines[evt.TargetSeat]);
                    if (!string.IsNullOrEmpty(reactLine))
                    {
                        _lastSpokenLines[evt.TargetSeat] = reactLine;
                        _logs.ShowBubble(targetSlot, GetCharacterName(evt.TargetSeat), reactLine, evt.TargetSeat);
                    }
                }
            }
        }

        private void ShowSkillBannerTimed(string message)
        {
            if (_gameHud == null || string.IsNullOrEmpty(message)) return;
            if (_skillBannerCoroutine != null) StopCoroutine(_skillBannerCoroutine);
            _skillBannerCoroutine = StartCoroutine(ShowSkillBannerRoutine(message));
        }

        private IEnumerator ShowSkillBannerRoutine(string message)
        {
            _gameHud.ShowSkillBanner(message);
            yield return new WaitForSeconds(1.85f);
            _gameHud?.HideSkillBanner();
            _skillBannerCoroutine = null;
        }

        private void SelectCard(CardView card)
        {
            if (card == null || _session.CurrentDecision?.Kind != LanDecisionKind.TurnAction
                || _targetDecision != null) return;
            if (ActiveViewSeat != ActiveRoundSeat)
            {
                _gameHud?.ShowToast($"当前处于调试视角（{GetCharacterName(ActiveViewSeat)}），按 0 或 F3 返回己方视角后可出牌");
                return;
            }
            if (!_ownSlots.TryGetValue(card.InstanceId, out int slot)) return;

            AudioManager.EnsureInstance().PlayUiClick();
            if (_selectedSlot == slot)
            {
                ClearSelection();
                return;
            }

            _selectedSlot = slot;
            _selectedCard = card;
            foreach (var view in _cards.Values) view.SetSelected(view == card);
            _gameHud?.HideToast();
            SyncTurnActionBar();
        }

        private void HoverCard(CardView hovered)
        {
            foreach (var card in _cards.Values) card.SetHovered(card == hovered && card.IsInteractable);
            if (_gameHud == null) return;
            if (hovered == null)
            {
                _gameHud.HideCardInspector();
                return;
            }
            _gameHud.HideStudentDossier();
            if (_cardMeta.TryGetValue(hovered.InstanceId, out var meta) && meta.CanSee)
            {
                _gameHud.ShowCardInspector(meta.Type, isFromMemory: meta.IsFromMemory);
            }
            else
            {
                _gameHud.ShowUnknownCardInspector(hovered.CurrentZone);
            }
        }

        private void PreviewActionZoneHover(int mode)
        {
            if (_targetDecision != null || _selectedSlot < 0 || _selectedCard == null) mode = 0;
            var prompt = _session.CurrentDecision;
            if (prompt == null || prompt.Kind != LanDecisionKind.TurnAction) mode = 0;

            if (mode == 1 && !HasSelectedOption(prompt, PlayActionType.FaceUpSkill)) mode = 0;
            if (mode == 2 && !HasSelectedOption(prompt, PlayActionType.Preservation)) mode = 0;
            if (mode == 3 && !HasSelectedOption(prompt, PlayActionType.Doubt)) mode = 0;

            _layout?.SetActionPreviewZone(mode == 3 ? 0 : mode);
            if (mode == 3)
            {
                var doubtTargets = prompt.Options
                    .Where(option => option.SlotIndex == _selectedSlot && option.ActionType == (int)PlayActionType.Doubt)
                    .Select(option => option.TargetSeat)
                    .Distinct()
                    .ToList();
                SeatedStudentController.BroadcastSelectableTargets(doubtTargets, isDoubtMode: true);
            }
            else
            {
                SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: true);
            }
        }

        private bool HasSelectedOption(LanDecision prompt, PlayActionType action)
        {
            if (prompt == null || _selectedSlot < 0) return false;
            return prompt.Options.Any(option => option.SlotIndex == _selectedSlot && option.ActionType == (int)action);
        }

        private void ClearSelection()
        {
            if (_targetDecision != null)
            {
                if (_targetIsDoubt)
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    EndTargetSelection();
                    _modal?.Hide();
                    SyncTurnActionBar();
                }
                return;
            }
            _selectedSlot = -1;
            _selectedCard = null;
            foreach (var card in _cards.Values) card.SetSelected(false);
            _layout?.SetActionPreviewZone(0);
            SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: false);
            _gameHud?.HideActionChoiceBar();
            if (_session.CurrentDecision?.Kind == LanDecisionKind.TurnAction)
            {
                _gameHud?.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
            }
        }

        private void HoverStudent(int logicalSeat)
        {
            _hoveredSeat = logicalSeat;
            if (_lastView == null || logicalSeat < 0 || logicalSeat >= SeatCount || logicalSeat == ActiveViewSeat
                || _lastView.HasEndgame || _targetDecision != null)
            {
                _gameHud?.HideStudentDossier();
                return;
            }
            int screenSlot = DisplaySeat(logicalSeat);
            var seat = _lastView.Seats[logicalSeat];
            string spoken = logicalSeat >= 0 && logicalSeat < _lastSpokenLines.Length ? _lastSpokenLines[logicalSeat] : null;
            _gameHud?.ShowStudentDossier(screenSlot, spoken, _lastView.CurrentTurnSeat == logicalSeat,
                seat.AvatarId, GetCharacterName(logicalSeat), seat.IsAiControlled, worldSeatId: logicalSeat);
        }

        private void SyncTurnActionBar()
        {
            var prompt = _session.CurrentDecision;
            if (prompt == null || prompt.Kind != LanDecisionKind.TurnAction || _targetDecision != null
                || ActiveViewSeat != ActiveRoundSeat
                || _selectedSlot < 0 || _selectedCard == null)
            {
                _gameHud?.HideActionChoiceBar();
                return;
            }
            var options = prompt.Options.Where(option => option.SlotIndex == _selectedSlot).ToArray();
            bool canFaceUp = options.Any(option => option.ActionType == (int)PlayActionType.FaceUpSkill);
            bool canPreservation = options.Any(option => option.ActionType == (int)PlayActionType.Preservation);
            bool canDoubt = options.Any(option => option.ActionType == (int)PlayActionType.Doubt);
            _gameHud?.ShowActionChoiceBar(_selectedCard.CardType, canFaceUp, canPreservation, canDoubt);
        }

        private void Play(PlayActionType action)
        {
            var prompt = _session.CurrentDecision;
            if (prompt?.Kind != LanDecisionKind.TurnAction || _selectedSlot < 0) return;
            var options = prompt.Options.Where(option => option.SlotIndex == _selectedSlot && option.ActionType == (int)action).ToArray();
            if (options.Length == 0) return;

            AudioManager.EnsureInstance().PlayUiClick();
            _layout?.SetActionPreviewZone(0);
            if (action == PlayActionType.Doubt)
            {
                _gameHud?.HideActionChoiceBar();
                BeginTargetSelection(prompt, options, "点击对手人物或通过名单选人进行怀疑", isDoubt: true);
            }
            else
            {
                _selectedSlot = -1;
                _selectedCard = null;
                foreach (var card in _cards.Values) card.SetSelected(false);
                SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: false);
                _gameHud?.HideActionChoiceBar();
                _gameHud?.HideToast();
                _session.SubmitChoice(options[0].OptionId);
            }
        }

        private void BeginTargetSelection(LanDecision decision, LanDecisionOption[] options, string prompt, bool isDoubt)
        {
            _targetDecision = decision;
            _targetOptions = options;
            _targetIsDoubt = isDoubt;
            _targetPrompt = prompt;
            var logicalSeats = options.Select(option => option.TargetSeat).Distinct().ToList();
            bool canSelectSelf = logicalSeats.Contains(ActiveRoundSeat);
            SeatedStudentController.BroadcastSelectableTargets(logicalSeats, isDoubt);
            foreach (var zone in _doubtZones) zone.SetSelectable(isDoubt && logicalSeats.Contains(zone.TargetPlayerId));
            if (_raycast != null)
            {
                _raycast.InputEnabled = true;
                _raycast.SetDoubtZoneSelectionMode(isDoubt);
                _raycast.SetPlayerTargetSelectionMode(!isDoubt);
            }
            _gameHud?.HideActionChoiceBar();
            _gameHud?.HideStudentDossier();
            _gameHud?.SetPlayerTargetSelectionMode(true, canSelectSelf ? new[] { 0 } : Array.Empty<int>(), isDoubtStyle: isDoubt);
            string toast = isDoubt
                ? prompt
                : (canSelectSelf ? prompt + "（直接点击人物，或点击下方按钮选择自己）" : prompt + "（请直接点击画面中的人物进行选择）");
            _gameHud?.ShowToast(toast);
            _cancelTarget.gameObject.SetActive(isDoubt);
            _targetActions.gameObject.SetActive(true);
            if (_raycast == null || logicalSeats.All(seat => seat == ActiveRoundSeat)) OpenTargetList();
        }

        private void OpenTargetList()
        {
            var decision = _targetDecision;
            if (decision == null || !ReferenceEquals(decision, _session.CurrentDecision)) return;
            AudioManager.EnsureInstance().PlayUiClick();
            _modal?.ShowSelectTarget(_names, _targetPrompt, _targetOptions.Select(option => option.TargetSeat).ToList(),
                seat => { if (ReferenceEquals(decision, _targetDecision)) SubmitTarget(seat); });
        }

        private void SelectDisplayTarget(int logicalSeat)
        {
            if (logicalSeat >= 0 && logicalSeat < SeatCount) SubmitTarget(logicalSeat);
        }

        private void SubmitTarget(int logicalSeat)
        {
            if (_targetDecision == null || !ReferenceEquals(_targetDecision, _session.CurrentDecision)) return;
            var option = _targetOptions.FirstOrDefault(item => item.TargetSeat == logicalSeat);
            if (option != null)
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _session.SubmitChoice(option.OptionId);
            }
        }

        private void EndTargetSelection()
        {
            if (_targetDecision == null) return;
            _targetDecision = null;
            _targetOptions = null;
            _targetActions.gameObject.SetActive(false);
            _gameHud?.SetPlayerTargetSelectionMode(false, null, isDoubtStyle: false);
            _gameHud?.HideToast();
            SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: false);
            foreach (var zone in _doubtZones) zone.SetSelectable(false);
            if (_raycast != null)
            {
                _raycast.SetDoubtZoneSelectionMode(false);
                _raycast.SetPlayerTargetSelectionMode(false);
            }
        }

        private void PresentChoice(LanDecision prompt)
        {
            if (_modal == null || _names == null) return;
            var options = prompt.Options.Where(o => !o.IsSkip).ToArray();
            var skip = prompt.Options.FirstOrDefault(o => o.IsSkip);
            switch (prompt.Kind)
            {
                case LanDecisionKind.TargetPlayer:
                    BeginTargetSelection(prompt, options, prompt.Prompt, isDoubt: false);
                    break;
                case LanDecisionKind.HandCard:
                    var state = GameState.CreateEmpty(playerCount: SeatCount);
                    foreach (var o in options) state.Players[ActiveRoundSeat].Hand.Add(CardInstance.Create(o.OptionId, (CardType)o.CardType));
                    _modal.ShowSelectHandCard(state, ActiveRoundSeat, prompt.Prompt, options.Select(o => o.OptionId).ToList(),
                        skip != null, cid => _session.SubmitChoice(cid < 0 && skip != null ? skip.OptionId : cid));
                    break;
                case LanDecisionKind.ZoneCard:
                    var zone = new ZonePickContext { Kind = (ZonePickKind)prompt.ZonePickKind, Prompt = prompt.Prompt,
                        Options = options.Select(o => new ZoneCardOption
                        {
                            CardInstanceId = o.OptionId, OwnerPlayerId = o.OwnerSeat, SlotIndex = o.SlotIndex,
                            KnownTypeForViewer = o.CardType < 0 ? (CardType?)null : (CardType)o.CardType,
                            IsFaceUp = o.Zone == (int)CardZone.FaceUp
                        }).ToList() };
                    _modal.ShowSelectZoneCard(_names, zone, skip != null,
                        cid => _session.SubmitChoice(cid < 0 && skip != null ? skip.OptionId : cid));
                    break;
                case LanDecisionKind.AlienBluff:
                    int user = options.Length == 0 ? -1 : options[0].TargetSeat;
                    _modal.ShowAlienBluffPrompt(user >= 0 ? _names.Players[user].SeatName : "优等生",
                        yes => _session.SubmitChoice(options.First(o => o.Bluff == (yes ? 1 : 0)).OptionId));
                    break;
            }
        }

        private void ShowJournal()
        {
            if (_session.CurrentDecision != null) return;
            AudioManager.EnsureInstance().PlayUiClick();
            var entries = _session.PrivateJournal;
            _journalText.text = entries.Count == 0
                ? "<color=#B8AB98>本局尚未收到私密查验结果。\n发动【图书委员 / 风纪委员 / 优等生 / 大小姐】后的私密线索都会自动归档于此。</color>"
                : string.Join("\n\n<color=#8C764D>────────────────────────────</color>\n\n",
                    entries.Select(info => $"<b><color=#F2D396>◆ {info.Title}</color></b>\n{info.Body}" + (info.RevealedCards.Length == 0 ? "" :
                        "\n<color=#8CC8E4>查验卡牌：" + string.Join("、", info.RevealedCards.Where(card => card.CardType >= 0).Select(card => CardSpec.Get((CardType)card.CardType).DisplayName)) + "</color>")));
            _journal.gameObject.SetActive(true);
            _journal.SetAsLastSibling();
            _journalJuice?.PlayPopIn(0.92f);
        }

        private void UpdateClock()
        {
            var choice = _session.CurrentDecision;
            string status = "联机牌局 · 等待发牌";
            if (_lastView?.HasEndgame == true)
            {
                status = "终局结案揭示";
            }
            else if (choice != null)
            {
                int mySeat = ActiveRoundSeat;
                string myName = GetCharacterName(mySeat);
                status = choice.Kind == LanDecisionKind.TurnAction && _lastView != null
                    ? $"第 {_lastView.TurnCount + 1} 回合 · {myName} ({mySeat + 1}号位) · {_session.SecondsRemaining}s"
                    : $"请回应 · {myName} ({mySeat + 1}号位) · {_session.SecondsRemaining}s";
            }
            else if (_lastView != null && _lastView.CurrentTurnSeat >= 0 && _lastView.CurrentTurnSeat < _lastView.Seats.Length)
            {
                int actingSeat = _lastView.CurrentTurnSeat;
                string actingName = GetCharacterName(actingSeat);
                status = $"第 {_lastView.TurnCount + 1} 回合 · {actingName} ({actingSeat + 1}号位)";
            }
            if (_lastStatus == status) return;
            _lastStatus = status;
            _gameHud?.RefreshLanStatus(status, choice != null);
        }

        private void ShowEnding(LanEndgameView result)
        {
            _gameHud?.HideActionChoiceBar();
            _gameHud?.HideCardInspector();
            _gameHud?.HideToast();
            Action reviewAction = _session.CurrentRoundReplay != null ? (Action)OpenLanReplay : null;
            _ending?.Show(_names, new EndgameResult
            {
                PreservationSum = result.PreservationSum, PreservationThreshold = result.PreservationThreshold,
                IsPreservationSuccess = result.IsPreservationSuccess, DoubtSums = result.DoubtSums,
                ImprisonedPlayerId = result.ImprisonedSeat, ImprisonedPlayerIds = result.ImprisonedSeats.ToList(),
                FinalIdentities = result.FinalIdentities.Select(x => (CardType)x).ToArray(),
                WinningPriority = result.WinningPriority, Outcome = result.Outcome, WinnerPlayerIds = result.WinnerSeats.ToList(),
                Headline = result.Headline, DetailReason = result.DetailReason
            }, _director, ActiveRoundSeat, isLan: true, onReviewClicked: reviewAction);
        }

        private void RefreshEndgameReplayButton()
        {
            if (_lastView?.HasEndgame == true && (_replay == null || !_replay.IsActive) && _ending != null)
            {
                _ending.SetReviewAction(_session.CurrentRoundReplay != null ? (Action)OpenLanReplay : null);
            }
        }

        private void OpenLanReplay()
        {
            if (_session.CurrentRoundReplay == null) return;
            ExitDebugPerspectiveMode(restoreVisuals: false);
            AudioManager.EnsureInstance().PlayUiClick();
            if (_ending != null) _ending.Hide();
            _gameHud?.HideActionChoiceBar();
            _gameHud?.HideCardInspector();
            if (_targetActions != null) _targetActions.gameObject.SetActive(false);
            if (_journal != null) _journal.gameObject.SetActive(false);
            UnsubscribeRaycast();
            if (_replay == null) _replay = GetComponent<TabletopReplayController>() ?? gameObject.AddComponent<TabletopReplayController>();
            _replay.BeginReplay(
                _session.CurrentRoundReplay,
                _config,
                _layout,
                _raycast,
                _gameHud,
                _logs,
                onExit: CloseLanReplay);
        }

        private void CloseLanReplay()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            SubscribeRaycast();
            if (_lastView?.HasEndgame == true && _lastView.Endgame != null)
            {
                ShowEnding(_lastView.Endgame);
                if (_session.Lobby?.People != null && _ending != null)
                    _ending.SetRoomStandings("房间积分 · " + string.Join("　", _session.Lobby.People.Take(6)
                        .Select(person => $"{person.Nickname} {person.Points} 分" + (person.Champion ? "〔冠军〕" : ""))));
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session != null)
            {
                _session.TableChanged -= Refresh;
                _session.Changed -= Refresh;
                _session.ReplayAvailable -= RefreshEndgameReplayButton;
            }
            UnsubscribeRaycast();
        }
    }
}
