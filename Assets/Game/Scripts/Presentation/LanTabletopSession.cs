using System;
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
        private readonly Dictionary<int, CardView> _cards = new Dictionary<int, CardView>();
        private readonly Dictionary<int, int> _ownSlots = new Dictionary<int, int>();
        private readonly HashSet<int> _rendered = new HashSet<int>();
        private readonly string[] _avatars = new string[GameState.MaxPlayerCount];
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
        private RectTransform _hud, _journal, _targetActions;
        private TMP_Text _journalText;
        private Button _face, _preserve, _doubt, _cancelTarget;
        private DoubtZoneTarget[] _doubtZones;
        private LanDecision _targetDecision;
        private LanDecisionOption[] _targetOptions;
        private bool _targetIsDoubt;
        private string _targetPrompt;
        private LanSeatView _lastView;
        private LanDecision _lastDecision;
        private int _selectedSlot = -1;
        private int _hoveredSeat = -1;
        private string _lastStatus;
        private GameState _names;
        private TableAtmosphereController _atmosphere;
        private TabletopReplayController _replay;
        private bool _raycastSubscribed;
        private bool _viewSeatInitialized;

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
        private int DisplaySeat(int seat) => seat < 0 ? -1 : (seat - ActiveRoundSeat + SeatCount) % SeatCount;
        private static int SlotKey(LanCardSlot card) => (card.Zone + 1) * 10000 + (card.OwnerSeat + 1) * 100 + card.SlotIndex + 1;

        private void BuildHud(Transform canvas)
        {
            _gameHud?.InitializeLan(ShowJournal, _session.ReturnToLobby);
            _hud = UIStyleHelper.CreateRect("LanActions", canvas);
            Span(_hud, .56f, .035f, .98f, .112f);
            _face = Button("正面技能", _hud, 0f, .06f, .32f, .94f, () => Play(PlayActionType.FaceUpSkill));
            _preserve = Button("投入调和", _hud, .34f, .06f, .66f, .94f, () => Play(PlayActionType.Preservation));
            _doubt = Button("扣置怀疑", _hud, .68f, .06f, 1f, .94f, () => Play(PlayActionType.Doubt));
            _targetActions = UIStyleHelper.CreateRect("LanTargetActions", canvas);
            Span(_targetActions, .69f, .035f, .98f, .112f);
            Button("名单选人", _targetActions, .0f, .06f, .48f, .94f, OpenTargetList);
            _cancelTarget = Button("取消怀疑", _targetActions, .52f, .06f, 1f, .94f, ClearSelection);
            _targetActions.gameObject.SetActive(false);
            _journal = UIStyleHelper.CreateObsidianModal("LanPrivateJournal", canvas, 1f).rectTransform;
            Span(_journal, .18f, .20f, .82f, .81f);
            _journalText = Text("Entries", _journal, "", .07f, .18f, .93f, .93f);
            _journalText.alignment = TextAlignmentOptions.TopLeft;
            _journalText.fontSize = 19;
            Button("合上手账", _journal, .68f, .04f, .93f, .15f, () => _journal.gameObject.SetActive(false));
            _journal.gameObject.SetActive(false);
        }

        private void Update() { if (_session != null) UpdateClock(); }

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
                if (_layout != null) _layout.SetActiveViewSeat(mySeat);
                if (_atmosphere != null) _atmosphere.SetViewSeat(mySeat, instant: !_viewSeatInitialized);
                _viewSeatInitialized = true;
                SeatedStudentController.BroadcastCameraSeat(mySeat);

                _names = GameState.CreateEmpty(view.PreservationThreshold, playerCount: view.Seats.Length);
                foreach (var seat in view.Seats)
                {
                    var avatar = MatchAvatarCatalog.Find(seat.AvatarId);
                    _names.Players[seat.SeatId].SeatName = avatar != null && avatar.DisplayName != seat.DisplayName
                        ? $"{seat.DisplayName} · {avatar.DisplayName}" : seat.DisplayName;
                    var player = _names.Players[seat.SeatId];
                    player.AvatarId = seat.AvatarId;
                    for (int i = 0; i < seat.HandCount; i++) player.Hand.Add(null);
                    for (int i = 0; i < seat.Doubt.Length; i++) player.DoubtCards.Add(null);
                    if (seat.SeatId >= 0 && seat.SeatId < _avatars.Length && _avatars[seat.SeatId] == seat.AvatarId) continue;
                    if (seat.SeatId >= 0 && seat.SeatId < _avatars.Length) _avatars[seat.SeatId] = seat.AvatarId;
                    MatchAvatarPresenter.ApplySeat(seat.SeatId, seat.AvatarId, _names.Players[seat.SeatId].SeatName);
                }
                foreach (var zone in _doubtZones)
                {
                    if (zone.TargetPlayerId >= 0 && zone.TargetPlayerId < _names.SeatCount)
                        zone.SetOwnerDisplayName(_names.Players[zone.TargetPlayerId].SeatName);
                }
                if (view.HasPublicEvent)
                {
                    _logs?.AppendLog(view.PublicEvent.Message);
                    PlayGesture(view.PublicEvent);
                }
                SeatedStudentController.BroadcastHoldingCards(-1, true);
                SeatedStudentController.BroadcastActiveSeat(view.CurrentTurnSeat);
                _gameHud?.RefreshLanProgress(view.Preservation.Length, view.PreservationThreshold,
                    view.Seats.Sum(seat => seat.HandCount), view.HasEndgame, view.Seats.Length);
                HoverStudent(_hoveredSeat);
                RenderCards(view);
                if (view.HasEndgame && view.Endgame != null) ShowEnding(view.Endgame);
            }

            var current = _session.CurrentDecision;
            if (!ReferenceEquals(current, _lastDecision))
            {
                EndTargetSelection();
                _lastDecision = current;
                _selectedSlot = -1;
                foreach (var card in _cards.Values) card.SetSelected(false);
                _modal?.Hide();
                if (current != null)
                {
                    _journal.gameObject.SetActive(false);
                    if (current.Kind != LanDecisionKind.TurnAction) PresentChoice(current);
                }
            }
            bool inReplay = _replay != null && _replay.IsActive;
            if (_raycast != null && !inReplay) _raycast.InputEnabled = current?.Kind == LanDecisionKind.TurnAction || _targetDecision != null;
            if (_lastView?.HasEndgame == true && _session.Lobby?.People != null)
                _ending?.SetRoomStandings("房间积分 · " + string.Join("　", _session.Lobby.People.Take(6)
                    .Select(person => $"{person.Nickname} {person.Points} 分" + (person.Champion ? "〔冠军〕" : ""))));
            if (!inReplay) UpdateButtons();
            UpdateClock();
        }

        private void RenderCards(LanSeatView view)
        {
            if (_layout == null || _cardPrefab == null) return;
            _rendered.Clear(); _ownSlots.Clear();
            foreach (var seat in view.Seats)
            {
                RenderZone(seat.Hand, view.HasEndgame);
                RenderZone(seat.FaceUp, view.HasEndgame);
                RenderZone(seat.Doubt, view.HasEndgame);
            }
            RenderZone(view.Preservation, view.HasEndgame);
            foreach (var key in _cards.Keys.Where(key => !_rendered.Contains(key)).ToArray())
            {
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
                _rendered.Add(key);
                if (!_cards.TryGetValue(key, out var card) || card.CardType != type)
                {
                    if (card != null) Destroy(card.gameObject);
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
                card.IsInteractable = localHand && canSee && !endgame;
                card.RefreshBackBadge(canSee ? (CardType?)type : null, false);
                if (localHand) _ownSlots[key] = slot.SlotIndex;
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

        private void SelectCard(CardView card)
        {
            if (card == null || _session.CurrentDecision?.Kind != LanDecisionKind.TurnAction
                || !_ownSlots.TryGetValue(card.InstanceId, out int slot)) return;
            _selectedSlot = slot;
            foreach (var view in _cards.Values) view.SetSelected(view == card);
            UpdateButtons();
        }

        private void HoverCard(CardView hovered)
        {
            foreach (var card in _cards.Values) card.SetHovered(card == hovered && card.IsInteractable);
        }

        private void ClearSelection()
        {
            if (_targetDecision != null)
            {
                if (_targetIsDoubt)
                {
                    EndTargetSelection();
                    _modal?.Hide();
                    UpdateButtons();
                }
                return;
            }
            _selectedSlot = -1;
            foreach (var card in _cards.Values) card.SetSelected(false);
            UpdateButtons();
        }

        private void HoverStudent(int logicalSeat)
        {
            _hoveredSeat = logicalSeat;
            if (_lastView == null || logicalSeat < 0 || logicalSeat >= SeatCount || logicalSeat == ActiveRoundSeat
                || _lastView.HasEndgame || _targetDecision != null)
            {
                _gameHud?.HideStudentDossier();
                return;
            }
            int screenSlot = DisplaySeat(logicalSeat);
            var seat = _lastView.Seats[logicalSeat];
            _gameHud?.ShowStudentDossier(screenSlot, null, _lastView.CurrentTurnSeat == logicalSeat,
                seat.AvatarId, seat.DisplayName, seat.IsAiControlled, worldSeatId: logicalSeat);
        }

        private void UpdateButtons()
        {
            var prompt = _session.CurrentDecision;
            var options = prompt?.Kind == LanDecisionKind.TurnAction
                ? prompt.Options.Where(option => option.SlotIndex == _selectedSlot).ToArray() : Array.Empty<LanDecisionOption>();
            _hud.gameObject.SetActive(prompt?.Kind == LanDecisionKind.TurnAction && _targetDecision == null);
            _face.interactable = options.Any(option => option.ActionType == (int)PlayActionType.FaceUpSkill);
            _preserve.interactable = options.Any(option => option.ActionType == (int)PlayActionType.Preservation);
            _doubt.interactable = options.Any(option => option.ActionType == (int)PlayActionType.Doubt);
        }

        private void Play(PlayActionType action)
        {
            var prompt = _session.CurrentDecision;
            if (prompt?.Kind != LanDecisionKind.TurnAction) return;
            var options = prompt.Options.Where(option => option.SlotIndex == _selectedSlot && option.ActionType == (int)action).ToArray();
            if (options.Length == 0) return;
            if (action == PlayActionType.Doubt)
                BeginTargetSelection(prompt, options, "请选择怀疑的对象：", isDoubt: true);
            else _session.SubmitChoice(options[0].OptionId);
        }

        private void BeginTargetSelection(LanDecision decision, LanDecisionOption[] options, string prompt, bool isDoubt)
        {
            _targetDecision = decision;
            _targetOptions = options;
            _targetIsDoubt = isDoubt;
            _targetPrompt = prompt;
            var logicalSeats = options.Select(option => option.TargetSeat).ToList();
            SeatedStudentController.BroadcastSelectableTargets(logicalSeats, isDoubt);
            foreach (var zone in _doubtZones) zone.SetSelectable(isDoubt && logicalSeats.Contains(zone.TargetPlayerId));
            if (_raycast != null)
            {
                _raycast.InputEnabled = true;
                _raycast.SetDoubtZoneSelectionMode(isDoubt);
                _raycast.SetPlayerTargetSelectionMode(!isDoubt);
            }
            _gameHud?.HideStudentDossier();
            _gameHud?.ShowToast(prompt);
            _cancelTarget.gameObject.SetActive(isDoubt);
            _targetActions.gameObject.SetActive(true);
            UpdateButtons();
            if (_raycast == null || logicalSeats.All(seat => seat == ActiveRoundSeat)) OpenTargetList();
        }

        private void OpenTargetList()
        {
            var decision = _targetDecision;
            if (decision == null || !ReferenceEquals(decision, _session.CurrentDecision)) return;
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
            if (option != null) _session.SubmitChoice(option.OptionId);
        }

        private void EndTargetSelection()
        {
            if (_targetDecision == null) return;
            _targetDecision = null;
            _targetOptions = null;
            _targetActions.gameObject.SetActive(false);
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
            var entries = _session.PrivateJournal;
            _journalText.text = entries.Count == 0 ? "本局尚未收到私密查验结果。" : string.Join("\n\n",
                entries.Select(info => info.Title + "\n" + info.Body + (info.RevealedCards.Length == 0 ? "" :
                    "\n" + string.Join("、", info.RevealedCards.Where(card => card.CardType >= 0).Select(card => CardSpec.Get((CardType)card.CardType).DisplayName)))));
            _journal.gameObject.SetActive(true);
            _journal.SetAsLastSibling();
        }

        private void UpdateClock()
        {
            var choice = _session.CurrentDecision;
            string status = "联机牌局 · 等待发牌";
            if (_lastView?.HasEndgame == true) status = "本局已结算";
            else if (choice != null) status = $"请操作 · {_session.SecondsRemaining} 秒";
            else if (_lastView != null && _lastView.CurrentTurnSeat >= 0)
                status = $"第 {_lastView.TurnCount + 1} 回合 · {_lastView.Seats[_lastView.CurrentTurnSeat].DisplayName} ({ActiveRoundSeat + 1}号位)";
            if (_lastStatus == status) return;
            _lastStatus = status;
            _gameHud?.RefreshLanStatus(status, choice != null);
        }

        private void ShowEnding(LanEndgameView result)
        {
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
            AudioManager.EnsureInstance().PlayUiClick();
            if (_ending != null) _ending.Hide();
            if (_hud != null) _hud.gameObject.SetActive(false);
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

        private static Button Button(string label, Transform parent, float x1, float y1, float x2, float y2,
            UnityEngine.Events.UnityAction action)
        {
            var button = UIStyleHelper.CreateButton(label, parent, label, 17, UIStyleHelper.ButtonAccentJade, action);
            Span(button.GetComponent<RectTransform>(), x1, y1, x2, y2);
            return button;
        }

        private static TMP_Text Text(string name, Transform parent, string content, float x1, float y1, float x2, float y2)
        {
            var text = UIStyleHelper.CreateText(name, parent, content, 18, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft);
            text.raycastTarget = false;
            Span(text.rectTransform, x1, y1, x2, y2);
            return text;
        }

        private static void Span(RectTransform rect, float x1, float y1, float x2, float y2)
        {
            rect.anchorMin = new Vector2(x1, y1); rect.anchorMax = new Vector2(x2, y2);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
