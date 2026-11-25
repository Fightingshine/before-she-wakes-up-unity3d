using System;
using System.Linq;
using ColdHer.Core;
using ColdHer.Lan;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    public sealed class LanRoomPanel : MonoBehaviour
    {
        private LanRoomConnection _connection;
        private TMP_InputField _nickname, _roomName, _goal;
        private TMP_Text _status, _title;
        private RectTransform _rows;
        private GameObject _browserActions, _lobbyActions, _kickDialog;
        private TMP_Text _kickLabel, _banLabel, _modeLabel, _seatCountLabel;
        private Button _start;
        private string _kickTarget, _rowsKey;
        private bool _scoreMode, _ban;
        private int _seatCount = GameState.DefaultPlayerCount;
        private float _nextRefresh;

        public static LanRoomPanel Create(Transform parent)
        {
            var shade = UIStyleHelper.CreatePanel("LanRoomRoot", parent, new Color(0.015f, 0.014f, 0.018f, 0.95f));
            UIStyleHelper.StretchFull(shade.rectTransform);
            var p = shade.gameObject.AddComponent<LanRoomPanel>();
            p.Build(shade.transform);
            return p;
        }

        public void Open()
        {
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _connection = LanRoomConnection.GetOrCreate();
            _connection.Changed -= Refresh;
            _connection.Changed += Refresh;
            if (!_connection.HasRoom) _connection.OpenBrowser();
            _rowsKey = null;
            Refresh();
        }

        private void OnDisable()
        {
            if (_connection == null) return;
            _connection.Changed -= Refresh;
            _connection.CloseBrowser();
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.5f;
            Refresh();
        }

        private void Build(Transform parent)
        {
            var frame = UIStyleHelper.CreateObsidianModal("LanRoomFrame", parent, 1f).rectTransform;
            Span(frame, .115f, .07f, .885f, .93f);
            _title = TextBlock("Title", frame, "局域网联机", 33, .06f, .875f, .78f, .98f, true);
            ActionButton("返回", frame, .81f, .89f, .95f, .96f, () =>
            {
                if (_connection.HasRoom || _connection.IsJoining) _connection.LeaveRoom();
                gameObject.SetActive(false);
            });
            _status = TextBlock("Status", frame, "", 17, .05f, .028f, .95f, .12f);

            var browser = UIStyleHelper.CreateRect("BrowserActions", frame);
            Span(browser, .05f, .66f, .95f, .875f);
            _browserActions = browser.gameObject;
            _nickname = Field(browser, "昵称", "调查员", .0f, .55f, .20f, .97f, 24);
            _roomName = Field(browser, "房间名", "旧校舍牌局", .215f, .55f, .46f, .97f, 24);
            var seatBtn = ActionButton(FormatSeatToggleLabel(_seatCount), browser, .475f, .55f, .675f, .97f, () =>
            {
                _seatCount = _seatCount >= GameState.MaxPlayerCount ? GameState.MinPlayerCount : _seatCount + 1;
                _seatCountLabel.text = FormatSeatToggleLabel(_seatCount);
            });
            _seatCountLabel = seatBtn.GetComponentInChildren<TMP_Text>();
            var mode = ActionButton("自由模式", browser, .69f, .55f, .855f, .97f, () =>
            {
                _scoreMode = !_scoreMode;
                _modeLabel.text = _scoreMode ? "积分模式" : "自由模式";
                _goal.gameObject.SetActive(_scoreMode);
            });
            _modeLabel = mode.GetComponentInChildren<TMP_Text>();
            _goal = Field(browser, "目标分", "10", .87f, .55f, 1f, .97f, 2);
            _goal.contentType = TMP_InputField.ContentType.IntegerNumber;
            _goal.gameObject.SetActive(false);
            ActionButton("创建房间", browser, .0f, .04f, .29f, .46f, () =>
            {
                int goal = 10;
                if (_scoreMode && (!int.TryParse(_goal.text, out goal) || goal < 1 || goal > 99))
                { _status.text = "积分模式的目标分须为 1～99。"; return; }
                _connection.CreateRoom(_roomName.text, _nickname.text, _scoreMode ? LanRoomPlayMode.Score : LanRoomPlayMode.Free, goal, _seatCount);
            });
            ActionButton("刷新列表", browser, .31f, .04f, .56f, .46f, () => _connection.RefreshRooms());
            TextBlock("Help", browser, "同一局域网 · 点击房间即可加入", 16, .59f, .06f, 1f, .44f);

            var lobby = UIStyleHelper.CreateRect("LobbyActions", frame);
            Span(lobby, .05f, .72f, .95f, .865f);
            _lobbyActions = lobby.gameObject;
            _start = ActionButton("开始下一局", lobby, .00f, .16f, .32f, .9f, () => _connection.StartRound());
            ActionButton("离开房间", lobby, .69f, .16f, 1f, .9f, () => _connection.LeaveRoom());

            var viewport = UIStyleHelper.CreatePanel("RoomViewport", frame, new Color(0f, 0f, 0f, 0.24f));
            Span(viewport.rectTransform, .05f, .125f, .95f, .655f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            _rows = UIStyleHelper.CreateRect("Rows", viewport.transform);
            _rows.anchorMin = new Vector2(0f, 1f);
            _rows.anchorMax = Vector2.one;
            _rows.pivot = new Vector2(0.5f, 1f);
            _rows.offsetMin = new Vector2(6f, _rows.offsetMin.y);
            _rows.offsetMax = new Vector2(-6f, 0);
            var stack = _rows.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 6;
            stack.padding = new RectOffset(6, 6, 6, 6);
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            var fit = _rows.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = _rows;

            var confirm = UIStyleHelper.CreateObsidianModal("KickConfirm", frame, 1f);
            Span(confirm.rectTransform, .18f, .26f, .82f, .73f);
            _kickDialog = confirm.gameObject;
            _kickLabel = TextBlock("Question", confirm.transform, "", 23, .08f, .60f, .92f, .94f, true);
            var ban = ActionButton("□ 同时拉黑", confirm.transform, .12f, .36f, .88f, .58f, () =>
            { _ban = !_ban; _banLabel.text = _ban ? "☑ 同时拉黑" : "□ 同时拉黑"; });
            _banLabel = ban.GetComponentInChildren<TMP_Text>();
            ActionButton("取消", confirm.transform, .10f, .10f, .45f, .32f, () => _kickDialog.SetActive(false));
            ActionButton("确认踢出", confirm.transform, .55f, .10f, .90f, .32f, () =>
            { _connection.Kick(_kickTarget, _ban); _kickDialog.SetActive(false); });
            _kickDialog.SetActive(false);
        }

        private void Refresh()
        {
            if (_connection == null) return;
            var lobby = _connection.Lobby;
            _browserActions.SetActive(lobby == null);
            _lobbyActions.SetActive(lobby != null);
            _status.text = _connection.Status;
            if (lobby != null)
            {
                var stage = (LanRoomPhase)lobby.Phase;
                int capacity = MatchRulePreset.IsSupported(lobby.SeatCount)
                    ? lobby.SeatCount
                    : (lobby.Seats != null && MatchRulePreset.IsSupported(lobby.Seats.Length) ? lobby.Seats.Length : GameState.DefaultPlayerCount);
                var preset = MatchRulePreset.ForPlayerCount(capacity);
                _title.text = $"{lobby.Name} · {capacity}人{preset.RoomTitle}" + (lobby.Mode == (int)LanRoomPlayMode.Score ? $" · 目标 {lobby.TargetScore} 分" : " · 自由模式");
                _start.gameObject.SetActive(_connection.IsHost && stage == LanRoomPhase.Waiting);
                _start.interactable = lobby.HumanCount >= 2;
                var seatKey = string.Join(";", (lobby.Seats ?? Array.Empty<LanLobbySeatView>()).Select(seat =>
                    $"{seat.Seat},{seat.ParticipantId},{seat.IsAi},{seat.IsOnline},{seat.Nickname}"));
                var key = "L:" + capacity + ":" + lobby.Phase + ":" + seatKey + ":" +
                    string.Join(";", lobby.People.Select(p => $"{p.Id},{p.Seat},{p.Points},{p.Champion},{p.Nickname}"));
                if (_rowsKey == key) return;
                ClearRows(key);
                AddRow($"真人 {lobby.HumanCount}/{capacity}（{preset.RoomSubtitle}） · " + (stage == LanRoomPhase.Finished ? "本场已结束" :
                    lobby.RosterLocked ? "积分赛仅原参赛者可加入" : "等待房主开局，空位由 AI 补齐"));
                foreach (var seat in (lobby.Seats ?? Array.Empty<LanLobbySeatView>()).OrderBy(seat => seat.Seat))
                {
                    string label;
                    if (seat.IsAi && string.IsNullOrEmpty(seat.ParticipantId))
                        label = $"{seat.Seat + 1} 号位 · AI 补位";
                    else if (seat.IsAi)
                        label = $"{seat.Seat + 1} 号位 · {seat.Nickname} · 掉线，AI 接管";
                    else
                        label = $"{seat.Seat + 1} 号位 · {seat.Nickname}" + (seat.Seat == 0 ? " · 房主" : " · 真人");
                    AddRow(label);
                }
                AddRow("本房积分");
                foreach (var person in lobby.People)
                {
                    var row = AddRow($"{person.Nickname}   {person.Points} 分" + (person.Champion ? " · 冠军" : "")
                        + (person.Online ? (person.Seat == 0 ? " · 房主" : "") : " · 已离房"));
                    if (_connection.IsHost && stage == LanRoomPhase.Waiting && person.Online && person.Seat != 0)
                        ActionButton("踢出", row, .77f, .12f, .97f, .88f, () =>
                        {
                            _kickTarget = person.Id;
                            _ban = false; _banLabel.text = "□ 同时拉黑";
                            _kickLabel.text = $"将 {person.Nickname} 移出房间？";
                            _kickDialog.SetActive(true);
                        });
                }
                return;
            }

            _title.text = "局域网联机";
            var rooms = _connection.Rooms;
            var listKey = "R:" + _connection.IsJoining + ":" + string.Join(";", rooms.Select(r =>
                $"{r.Announcement.RoomId},{r.Announcement.PlayerCount},{r.Announcement.Capacity},{r.Announcement.ReturningPlayersOnly},{r.Announcement.RoomName}"));
            if (_rowsKey == listKey) return;
            ClearRows(listKey);
            if (rooms.Count == 0)
                AddRow("暂未找到房间：确认设备在同一局域网，检查应用的局域网权限和访客网络隔离。", fullWidth: true);
            foreach (var room in rooms)
            {
                var entry = room.Announcement;
                int cap = Mathf.Clamp(entry.Capacity, 1, GameState.MaxPlayerCount);
                var row = AddRow($"{entry.RoomName} · {entry.HostName} · {cap}人局 · {(entry.Mode == LanRoomMode.Score ? "积分" : "自由")} · {entry.PlayerCount}/{cap}"
                    + (entry.ReturningPlayersOnly ? " · 仅原参赛者" : ""));
                var button = ActionButton(entry.PlayerCount >= cap ? "已满" : "加入", row, .77f, .1f, .97f, .9f,
                    () => _connection.JoinRoom(room, _nickname.text));
                button.interactable = entry.PlayerCount < cap && !_connection.IsJoining;
            }
        }

        private static string FormatSeatToggleLabel(int seatCount)
        {
            switch (seatCount)
            {
                case 3: return "3人·保健暗室";
                case 5: return "5人·图书室";
                case 6: return "6人·档案厅";
                default: return "4人·自习室";
            }
        }

        private RectTransform AddRow(string text, bool fullWidth = false)
        {
            var image = UIStyleHelper.CreateSmokedPanel("Row", _rows, .78f);
            var item = image.gameObject.AddComponent<LayoutElement>();
            item.preferredHeight = 50f;
            TextBlock("Label", image.transform, text, 17, .025f, .02f, fullWidth ? .975f : .76f, .98f);
            return image.rectTransform;
        }

        private void ClearRows(string key)
        {
            _rowsKey = key;
            for (int i = _rows.childCount - 1; i >= 0; i--)
            {
                GameObject child = _rows.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Destroy(child);
            }
        }

        private static TMP_InputField Field(Transform parent, string name, string initial, float x1, float y1, float x2, float y2, int limit)
        {
            var panel = UIStyleHelper.CreatePanel(name, parent, new Color(0.1f, 0.075f, 0.06f, .95f));
            Span(panel.rectTransform, x1, y1, x2, y2);
            var input = panel.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = panel;
            var viewport = UIStyleHelper.CreateRect("Viewport", panel.transform);
            Span(viewport, .04f, .08f, .96f, .92f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = TextBlock("InputText", viewport, "", 17, 0f, 0f, 1f, 1f);
            var hint = TextBlock("Placeholder", viewport, name, 17, 0f, 0f, 1f, 1f);
            hint.color = UIStyleHelper.TextMuted;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = hint;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = limit;
            input.text = initial;
            return input;
        }

        private static Button ActionButton(string text, Transform parent, float x1, float y1, float x2, float y2, UnityEngine.Events.UnityAction action)
        {
            var button = UIStyleHelper.CreateButton(text, parent, text, 17, UIStyleHelper.ButtonAccentJade, action);
            Span(button.GetComponent<RectTransform>(), x1, y1, x2, y2);
            return button;
        }

        private static TMP_Text TextBlock(string name, Transform parent, string text, float size, float x1, float y1, float x2, float y2, bool bold = false)
        {
            var ui = UIStyleHelper.CreateText(name, parent, text, size, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, bold);
            ui.raycastTarget = false;
            Span(ui.rectTransform, x1, y1, x2, y2);
            return ui;
        }

        private static void Span(RectTransform rect, float x1, float y1, float x2, float y2)
        {
            rect.anchorMin = new Vector2(x1, y1);
            rect.anchorMax = new Vector2(x2, y2);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
