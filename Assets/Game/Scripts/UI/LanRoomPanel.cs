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
    /// <summary>
    /// 圣莉莉旧校舍暗夜手账风「局域网联机大厅与等待室」：
    /// 严格内嵌于黑曜黄铜双框安全区内（杜绝文字与按钮溢出边框），
    /// 左侧开设牌局（3/4/5/6 人场景直选卡片 + 自由/积分模式），右侧天鹅绒托盘展示附近房间或入席名单与积分榜。
    /// </summary>
    public sealed class LanRoomPanel : MonoBehaviour
    {
        private LanRoomConnection _connection;
        private UIMotionJuice _frameJuice;
        private TMP_InputField _nickname, _roomName, _goal;
        private TMP_Text _status, _title, _subtitle, _rulePreview;
        private TMP_Text _kickLabel, _banLabel, _modeLabel, _lobbySummary, _lobbyHint;
        private RectTransform _roomRows, _seatRows, _scoreRows;
        private GameObject _browserRoot, _lobbyRoot, _kickDialog, _goalGroup;
        private Button _start, _modeBtn;
        private Image _modeBtnImage;
        private readonly Image[] _seatCardImages = new Image[4];
        private readonly TMP_Text[] _seatCardTexts = new TMP_Text[4];
        private static readonly int[] SupportedSeatCounts = { 3, 4, 5, 6 };
        private string _kickTarget, _rowsKey;
        private bool _scoreMode, _ban;
        private int _seatCount = GameState.DefaultPlayerCount;
        private float _nextRefresh;

        public static LanRoomPanel Create(Transform parent)
        {
            var shade = UIStyleHelper.CreatePanel("LanRoomRoot", parent, new Color(0.015f, 0.012f, 0.010f, 0.85f));
            UIStyleHelper.StretchFull(shade.rectTransform);
            var p = shade.gameObject.AddComponent<LanRoomPanel>();
            p.Build(shade.transform);
            return p;
        }

        public void Open()
        {
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _frameJuice?.PlayPopIn(0.93f);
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

        public void HandleBackAction()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            if (_kickDialog != null && _kickDialog.activeSelf)
            {
                _kickDialog.SetActive(false);
                return;
            }
            if (_connection != null && (_connection.HasRoom || _connection.IsJoining)) _connection.LeaveRoom();
            gameObject.SetActive(false);
        }

        private void Build(Transform parent)
        {
            // 主弹窗采用固定参考尺寸黑曜黄铜框，与角色档案/选人弹窗保持统一视觉比例
            var frame = UIStyleHelper.CreateObsidianModal("LanRoomFrame", parent, 0.99f).rectTransform;
            frame.anchorMin = new Vector2(0.5f, 0.5f);
            frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            UIStyleHelper.FitModalWindow(frame, parent, UIStyleHelper.Pick(1380f, 1760f, 1580f), UIStyleHelper.Pick(830f, 940f, 890f));
            _frameJuice = frame.gameObject.AddComponent<UIMotionJuice>();
            _frameJuice.HoverScale = 1f;

            // 严格内缩于 56px 雕花金框与四角铆钉之内
            var inner = UIStyleHelper.CreateRect("InnerSafeArea", frame);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            float padX = UIStyleHelper.Pick(56f, 48f, 52f);
            float padY = UIStyleHelper.Pick(44f, 38f, 40f);
            inner.offsetMin = new Vector2(padX, padY);
            inner.offsetMax = new Vector2(-padX, -padY);

            // ==================== 顶部标题栏 ====================
            var header = UIStyleHelper.CreateRect("Header", inner);
            Span(header, 0f, 0.885f, 1f, 1f);

            var seal = UIStyleHelper.CreateIcon("HeaderSeal", header, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            seal.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            seal.rectTransform.pivot = new Vector2(0f, 0.5f);
            seal.rectTransform.anchoredPosition = new Vector2(2f, 2f);
            seal.rectTransform.sizeDelta = new Vector2(56f, 56f);

            _title = UIStyleHelper.CreateText("Title", header, "局域网联机 · 旧校舍邀约", 28f, UIStyleHelper.AccentGold, TextAlignmentOptions.Left, bold: true, useSerif: true);
            _title.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_title, 20f, 28f);
            _title.overflowMode = TextOverflowModes.Ellipsis;
            _title.rectTransform.anchorMin = new Vector2(0f, 0.44f);
            _title.rectTransform.anchorMax = new Vector2(UIStyleHelper.Pick(0.84f, 0.80f, 0.82f), 0.98f);
            _title.rectTransform.offsetMin = new Vector2(68f, 0f);
            _title.rectTransform.offsetMax = Vector2.zero;

            _subtitle = UIStyleHelper.CreateText("Subtitle", header, "同一局域网自动发现 · 开局后按随机抽中人物落座与称呼", 14.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Left, bold: false, useSerif: true);
            _subtitle.enableWordWrapping = false;
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_subtitle, 12f, 14.5f);
            _subtitle.overflowMode = TextOverflowModes.Ellipsis;
            _subtitle.rectTransform.anchorMin = new Vector2(0f, 0.04f);
            _subtitle.rectTransform.anchorMax = new Vector2(UIStyleHelper.Pick(0.84f, 0.80f, 0.82f), 0.44f);
            _subtitle.rectTransform.offsetMin = new Vector2(68f, 0f);
            _subtitle.rectTransform.offsetMax = Vector2.zero;

            var backBtn = UIStyleHelper.CreatePillButton("返回", header, "返回主菜单", 16f, Color.white, HandleBackAction);
            var backRt = backBtn.GetComponent<RectTransform>();
            backRt.anchorMin = new Vector2(1f, 0.5f);
            backRt.anchorMax = new Vector2(1f, 0.5f);
            backRt.pivot = new Vector2(1f, 0.5f);
            backRt.anchoredPosition = new Vector2(-2f, 2f);
            backRt.sizeDelta = new Vector2(UIStyleHelper.Pick(132f, 196f, 164f), UIStyleHelper.Pick(40f, 58f, 50f));

            var headerDiv = UIStyleHelper.CreateGoldDivider("HeaderDivider", inner, 0.58f);
            Span(headerDiv.rectTransform, 0f, 0.870f, 1f, 0.876f);

            // ==================== 中央主区：浏览/建房 双栏布局 ====================
            BuildBrowserView(inner);

            // ==================== 中央主区：等待室/积分榜 双栏布局 ====================
            BuildLobbyView(inner);

            // ==================== 底部状态栏（严格留在内框安全区） ====================
            var footerDiv = UIStyleHelper.CreateGoldDivider("FooterDivider", inner, 0.34f);
            Span(footerDiv.rectTransform, 0f, 0.064f, 1f, 0.068f);

            var statusDot = UIStyleHelper.CreateDot("StatusDot", inner, 9f, UIStyleHelper.AccentGold);
            statusDot.rectTransform.anchorMin = new Vector2(0f, 0.032f);
            statusDot.rectTransform.anchorMax = new Vector2(0f, 0.032f);
            statusDot.rectTransform.pivot = new Vector2(0f, 0.5f);
            statusDot.rectTransform.anchoredPosition = new Vector2(4f, 0f);

            _status = UIStyleHelper.CreateText("Status", inner, "", 15.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.MidlineLeft, bold: false, useSerif: true);
            _status.enableWordWrapping = false;
            _status.overflowMode = TextOverflowModes.Ellipsis;
            _status.rectTransform.anchorMin = new Vector2(0f, 0.002f);
            _status.rectTransform.anchorMax = new Vector2(1f, 0.060f);
            _status.rectTransform.offsetMin = new Vector2(22f, 0f);
            _status.rectTransform.offsetMax = Vector2.zero;

            // ==================== 踢人确认弹窗 ====================
            BuildKickDialog(parent);
        }

        private void BuildBrowserView(Transform inner)
        {
            var browser = UIStyleHelper.CreateRect("BrowserActions", inner);
            Span(browser, 0f, 0.082f, 1f, 0.854f);
            _browserRoot = browser.gameObject;

            // 左栏：开设深夜牌局档案板（42% 宽）
            var createPlate = UIStyleHelper.CreateSuspectPlate("CreateRoomPlate", browser, new Color(0.21f, 0.175f, 0.145f, 0.96f));
            Span(createPlate.rectTransform, 0f, 0f, 0.425f, 1f);

            var createPad = UIStyleHelper.CreateRect("CreatePad", createPlate.transform);
            UIStyleHelper.StretchFull(createPad, 24f, 20f);

            var leftHead = UIStyleHelper.CreateText("LeftHead", createPad, "◆ 开设深夜牌局", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            Span(leftHead.rectTransform, 0f, 0.925f, 1f, 1f);

            var leftRule = UIStyleHelper.CreateGoldDivider("LeftRule", createPad, 0.42f);
            Span(leftRule.rectTransform, 0f, 0.908f, 1f, 0.914f);

            // 输入 1：大厅称呼
            var nickLabel = UIStyleHelper.CreateText("NickCaption", createPad, "大厅称呼 <size=12.5><color=#9F927E>（入局后自动改用抽中角色本名）</color></size>", 14.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, useSerif: true);
            Span(nickLabel.rectTransform, 0f, 0.835f, 1f, 0.892f);
            _nickname = StyledField(createPad, "昵称", "夜访学生", "输入房间内显示昵称…", 0f, 0.742f, 1f, 0.830f, 24);

            // 输入 2：房间名
            var roomLabel = UIStyleHelper.CreateText("RoomCaption", createPad, "房间名称", 14.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, useSerif: true);
            Span(roomLabel.rectTransform, 0f, 0.668f, 1f, 0.722f);
            _roomName = StyledField(createPad, "房间名", "旧校舍牌局", "输入联机房间名…", 0f, 0.576f, 1f, 0.664f, 24);

            // 3/4/5/6 人场景直选（2×2 复古铭牌）
            var seatLabel = UIStyleHelper.CreateText("SeatCaption", createPad, "人数与旧校舍实景", 14.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, useSerif: true);
            Span(seatLabel.rectTransform, 0f, 0.502f, 0.42f, 0.556f);

            _rulePreview = UIStyleHelper.CreateText("RulePreview", createPad, "", 12.8f, UIStyleHelper.AccentCyan, TextAlignmentOptions.MidlineRight);
            _rulePreview.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_rulePreview, 10.5f, 13f);
            _rulePreview.overflowMode = TextOverflowModes.Ellipsis;
            Span(_rulePreview.rectTransform, 0.43f, 0.502f, 1f, 0.556f);

            var seatGrid = UIStyleHelper.CreateRect("SeatGrid", createPad);
            Span(seatGrid, 0f, UIStyleHelper.IsMobile ? 0.272f : 0.285f, 1f, 0.495f);
            for (int i = 0; i < SupportedSeatCounts.Length; i++)
            {
                int count = SupportedSeatCounts[i];
                int idx = i;
                int col = i % 2;
                int row = i / 2;
                float x1 = col == 0 ? 0f : 0.515f;
                float x2 = col == 0 ? 0.485f : 1f;
                float y2 = row == 0 ? 1f : 0.465f;
                float y1 = row == 0 ? 0.535f : 0f;

                var cardImg = UIStyleHelper.CreateSmokedPanel($"SeatOpt_{count}P", seatGrid, 0.96f);
                Span(cardImg.rectTransform, x1, y1, x2, y2);
                var btn = cardImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardImg;
                btn.onClick.AddListener(() =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    SelectSeatCount(count);
                });
                var juice = cardImg.gameObject.AddComponent<UIMotionJuice>();
                juice.HoverScale = 1.035f;
                juice.PressScale = 0.95f;

                var preset = MatchRulePreset.ForPlayerCount(count);
                var txt = UIStyleHelper.CreateText("Text", cardImg.transform,
                    $"<b>{count}人 · {preset.RoomTitle}</b>\n<size=12><color=#BFB29E>{preset.DeckSize}张 · 每人{preset.InitialHandSize}张</color></size>",
                    14.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, useSerif: true);
                if (UIStyleHelper.IsMobile)
                {
                    txt.lineSpacing = -4f;
                    UIStyleHelper.ApplyAutoSize(txt, 11.5f, 14.5f);
                }
                UIStyleHelper.StretchFull(txt.rectTransform, 10f, UIStyleHelper.IsMobile ? 8f : 4f);
                _seatCardImages[idx] = cardImg;
                _seatCardTexts[idx] = txt;
            }
            SelectSeatCount(_seatCount);

            // 自由模式 / 积分模式 + 目标分
            var modeCaption = UIStyleHelper.CreateText("ModeCaption", createPad, "对局赛制", 14.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, useSerif: true);
            Span(modeCaption.rectTransform, 0f, UIStyleHelper.IsMobile ? 0.208f : 0.214f, 0.40f, UIStyleHelper.IsMobile ? 0.260f : 0.266f);

            var modeRow = UIStyleHelper.CreateRect("ModeRow", createPad);
            Span(modeRow, 0f, UIStyleHelper.IsMobile ? 0.118f : 0.122f, 1f, UIStyleHelper.IsMobile ? 0.204f : 0.210f);
            _modeBtn = UIStyleHelper.CreateButton("自由模式", modeRow, "自由模式", 16f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _scoreMode = !_scoreMode;
                _modeLabel.text = _scoreMode ? "积分模式" : "自由模式";
                if (_modeBtnImage != null)
                    _modeBtnImage.color = _scoreMode ? new Color(0.32f, 0.22f, 0.15f, 0.98f) : UIStyleHelper.ButtonNormal;
                _goalGroup.SetActive(_scoreMode);
            }, useSerif: true);
            Span(_modeBtn.GetComponent<RectTransform>(), 0f, 0f, 0.56f, 1f);
            _modeLabel = _modeBtn.GetComponentInChildren<TMP_Text>();
            _modeBtnImage = _modeBtn.GetComponent<Image>();

            var goalWrap = UIStyleHelper.CreateRect("GoalWrap", modeRow);
            Span(goalWrap, 0.59f, 0f, 1f, 1f);
            _goalGroup = goalWrap.gameObject;
            var goalTag = UIStyleHelper.CreateText("GoalTag", goalWrap, "目标分", 14f, UIStyleHelper.TextMuted, TextAlignmentOptions.MidlineLeft, useSerif: true);
            Span(goalTag.rectTransform, 0f, 0f, 0.44f, 1f);
            _goal = StyledField(goalWrap, "目标分", "10", "1~99", 0.45f, 0.04f, 1f, 0.96f, 2);
            _goal.contentType = TMP_InputField.ContentType.IntegerNumber;
            _goalGroup.SetActive(false);

            // 主按钮：创建房间（暗红火漆主视觉）
            var createBtn = UIStyleHelper.CreateButton("创建房间", createPad, "创建联机房间", 19.5f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                int goal = 10;
                if (_scoreMode && (!int.TryParse(_goal.text, out goal) || goal < 1 || goal > 99))
                { _status.text = "积分模式的目标分须为 1～99。"; return; }
                _connection.CreateRoom(_roomName.text, _nickname.text, _scoreMode ? LanRoomPlayMode.Score : LanRoomPlayMode.Free, goal, _seatCount);
            }, useSerif: true);
            Span(createBtn.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.100f);

            // 右栏：深色天鹅绒局域网牌局列表（55.5% 宽）
            var listTray = UIStyleHelper.CreateVelvetTray("RoomListTray", browser, 0.97f);
            Span(listTray.rectTransform, 0.445f, 0f, 1f, 1f);

            var listInner = UIStyleHelper.CreateRect("ListInner", listTray.transform);
            UIStyleHelper.StretchFull(listInner, 22f, 18f);

            var rightHead = UIStyleHelper.CreateText("RightHead", listInner, "◆ 附近可加入的牌局", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            Span(rightHead.rectTransform, 0f, 0.920f, 0.72f, 1f);

            var refreshBtn = UIStyleHelper.CreatePillButton("刷新列表", listInner, "刷新列表", 15f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _connection?.RefreshRooms();
            });
            var refRt = refreshBtn.GetComponent<RectTransform>();
            refRt.anchorMin = new Vector2(1f, 0.960f);
            refRt.anchorMax = new Vector2(1f, 0.960f);
            refRt.pivot = new Vector2(1f, 0.5f);
            refRt.anchoredPosition = Vector2.zero;
            refRt.sizeDelta = new Vector2(UIStyleHelper.Pick(114f, 162f, 138f), UIStyleHelper.Pick(36f, 52f, 44f));

            var rightRule = UIStyleHelper.CreateGoldDivider("RightRule", listInner, 0.42f);
            Span(rightRule.rectTransform, 0f, 0.896f, 1f, 0.902f);

            _roomRows = CreateScrollList("RoomViewport", listInner, 0f, 0.068f, 1f, 0.882f, spacing: 10f);

            var helpTxt = UIStyleHelper.CreateText("Help", listInner, "同一局域网自动广播 · 点击房间右侧「加入」即可入席同桌", 13.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.MidlineLeft, useSerif: true);
            Span(helpTxt.rectTransform, 0f, 0f, 1f, 0.056f);
        }

        private void BuildLobbyView(Transform inner)
        {
            var lobby = UIStyleHelper.CreateRect("LobbyActions", inner);
            Span(lobby, 0f, 0.082f, 1f, 0.854f);
            _lobbyRoot = lobby.gameObject;

            // 左栏：入席名单天鹅绒盘（59% 宽）
            var seatTray = UIStyleHelper.CreateVelvetTray("LobbySeatsTray", lobby, 0.97f);
            Span(seatTray.rectTransform, 0f, 0.128f, 0.590f, 1f);
            var seatPad = UIStyleHelper.CreateRect("SeatPad", seatTray.transform);
            UIStyleHelper.StretchFull(seatPad, 22f, 18f);

            var seatTitle = UIStyleHelper.CreateText("SeatTitle", seatPad, "◆ 牌桌入席名单", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            Span(seatTitle.rectTransform, 0f, 0.915f, 0.40f, 1f);

            _lobbySummary = UIStyleHelper.CreateText("LobbySummary", seatPad, "", 14.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineRight, useSerif: true);
            _lobbySummary.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_lobbySummary, 11.5f, 14.5f);
            _lobbySummary.overflowMode = TextOverflowModes.Ellipsis;
            Span(_lobbySummary.rectTransform, 0.41f, 0.915f, 1f, 1f);

            var seatRule = UIStyleHelper.CreateGoldDivider("SeatRule", seatPad, 0.42f);
            Span(seatRule.rectTransform, 0f, 0.892f, 1f, 0.898f);

            _seatRows = CreateScrollList("SeatViewport", seatPad, 0f, 0.080f, 1f, 0.876f, spacing: 8f);

            var seatTip = UIStyleHelper.CreateText("SeatTip", seatPad, "开局时将随机洗牌 1～N 号座次，并为每位玩家分配随机旧校舍人物", 13.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.MidlineLeft, useSerif: true);
            Span(seatTip.rectTransform, 0f, 0f, 1f, 0.064f);

            // 右栏：本房战绩积分天鹅绒盘（39% 宽）
            var scoreTray = UIStyleHelper.CreateVelvetTray("LobbyScoresTray", lobby, 0.97f);
            Span(scoreTray.rectTransform, 0.610f, 0.128f, 1f, 1f);
            var scorePad = UIStyleHelper.CreateRect("ScorePad", scoreTray.transform);
            UIStyleHelper.StretchFull(scorePad, 22f, 18f);

            var scoreTitle = UIStyleHelper.CreateText("ScoreTitle", scorePad, "◆ 本房积分", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            Span(scoreTitle.rectTransform, 0f, 0.915f, 1f, 1f);

            var scoreRule = UIStyleHelper.CreateGoldDivider("ScoreRule", scorePad, 0.42f);
            Span(scoreRule.rectTransform, 0f, 0.892f, 1f, 0.898f);

            _scoreRows = CreateScrollList("ScoreViewport", scorePad, 0f, 0.020f, 1f, 0.876f, spacing: 8f);

            // 底部等待室操作栏
            var actionBar = UIStyleHelper.CreateRect("LobbyBottomBar", lobby);
            Span(actionBar, 0f, 0f, 1f, 0.106f);

            _start = UIStyleHelper.CreateButton("开始下一局", actionBar, "开始下一局", 19.5f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _connection?.StartRound();
            }, useSerif: true);
            var startRt = _start.GetComponent<RectTransform>();
            startRt.anchorMin = new Vector2(0f, 0.04f);
            startRt.anchorMax = new Vector2(0f, 0.96f);
            startRt.pivot = new Vector2(0f, 0.5f);
            startRt.anchoredPosition = Vector2.zero;
            startRt.sizeDelta = new Vector2(UIStyleHelper.Pick(236f, 304f, 270f), 0f);

            _lobbyHint = UIStyleHelper.CreateText("LobbyHint", actionBar, "", 15f, UIStyleHelper.TextMuted, TextAlignmentOptions.MidlineLeft, useSerif: true);
            _lobbyHint.rectTransform.anchorMin = new Vector2(0f, 0.04f);
            _lobbyHint.rectTransform.anchorMax = new Vector2(0.80f, 0.96f);
            _lobbyHint.rectTransform.offsetMin = new Vector2(UIStyleHelper.Pick(256f, 322f, 288f), 0f);
            _lobbyHint.rectTransform.offsetMax = Vector2.zero;

            var leaveBtn = UIStyleHelper.CreateButton("离开房间", actionBar, "离开房间", 17.5f, new Color(0.28f, 0.22f, 0.18f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _connection?.LeaveRoom();
            }, useSerif: true);
            var leaveRt = leaveBtn.GetComponent<RectTransform>();
            leaveRt.anchorMin = new Vector2(1f, 0.04f);
            leaveRt.anchorMax = new Vector2(1f, 0.96f);
            leaveRt.pivot = new Vector2(1f, 0.5f);
            leaveRt.anchoredPosition = Vector2.zero;
            leaveRt.sizeDelta = new Vector2(UIStyleHelper.Pick(182f, 236f, 210f), 0f);

            _lobbyRoot.SetActive(false);
        }

        private void BuildKickDialog(Transform parent)
        {
            var backdrop = UIStyleHelper.CreatePanel("KickBackdrop", parent, new Color(0.015f, 0.012f, 0.010f, 0.72f), addOutline: false);
            UIStyleHelper.StretchFull(backdrop.rectTransform);
            _kickDialog = backdrop.gameObject;

            var confirm = UIStyleHelper.CreateObsidianModal("KickConfirm", backdrop.transform, 0.99f).rectTransform;
            confirm.anchorMin = new Vector2(0.5f, 0.5f);
            confirm.anchorMax = new Vector2(0.5f, 0.5f);
            confirm.pivot = new Vector2(0.5f, 0.5f);
            UIStyleHelper.FitModalWindow(confirm, parent, UIStyleHelper.Pick(560f, 780f, 670f), UIStyleHelper.Pick(310f, 440f, 380f));

            var pad = UIStyleHelper.CreateRect("KickPad", confirm);
            pad.anchorMin = Vector2.zero;
            pad.anchorMax = Vector2.one;
            pad.offsetMin = new Vector2(44f, 34f);
            pad.offsetMax = new Vector2(-44f, -34f);

            _kickLabel = UIStyleHelper.CreateText("Question", pad, "", 22f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            Span(_kickLabel.rectTransform, 0f, 0.64f, 1f, 1f);

            var div = UIStyleHelper.CreateGoldDivider("KickDiv", pad, 0.5f);
            Span(div.rectTransform, 0.08f, 0.60f, 0.92f, 0.612f);

            var ban = UIStyleHelper.CreateButton("□ 同时拉黑", pad, "□ 同时拉黑（禁止再次加入本房）", 16f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _ban = !_ban;
                _banLabel.text = _ban ? "☑ 同时拉黑（禁止再次加入本房）" : "□ 同时拉黑（禁止再次加入本房）";
            }, useSerif: true);
            Span(ban.GetComponent<RectTransform>(), 0.06f, 0.34f, 0.94f, 0.55f);
            _banLabel = ban.GetComponentInChildren<TMP_Text>();

            var cancelBtn = UIStyleHelper.CreateButton("取消", pad, "取消", 17f, new Color(0.28f, 0.22f, 0.18f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _kickDialog.SetActive(false);
            }, useSerif: true);
            Span(cancelBtn.GetComponent<RectTransform>(), 0.06f, 0.02f, 0.47f, 0.25f);

            var okBtn = UIStyleHelper.CreateButton("确认踢出", pad, "确认踢出", 17f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _connection.Kick(_kickTarget, _ban);
                _kickDialog.SetActive(false);
            }, useSerif: true);
            Span(okBtn.GetComponent<RectTransform>(), 0.53f, 0.02f, 0.94f, 0.25f);

            _kickDialog.SetActive(false);
        }

        private void SelectSeatCount(int count)
        {
            _seatCount = MatchRulePreset.ClampPlayerCount(count);
            var preset = MatchRulePreset.ForPlayerCount(_seatCount);
            if (_rulePreview != null)
            {
                _rulePreview.text = $"共 {preset.DeckSize} 张（每人 {preset.InitialHandSize} 张） · 调和 ≥ {preset.DefaultPreservationThreshold} 点";
            }
            for (int i = 0; i < SupportedSeatCounts.Length; i++)
            {
                bool active = SupportedSeatCounts[i] == _seatCount;
                if (_seatCardImages[i] != null)
                {
                    _seatCardImages[i].color = active
                        ? new Color(1.22f, 1.06f, 0.80f, 1f)
                        : new Color(0.76f, 0.72f, 0.68f, 0.88f);
                }
                if (_seatCardTexts[i] != null)
                {
                    _seatCardTexts[i].color = active ? UIStyleHelper.AccentGold : UIStyleHelper.TextPrimary;
                }
            }
        }

        private void Refresh()
        {
            if (_connection == null) return;
            var lobby = _connection.Lobby;
            _browserRoot.SetActive(lobby == null);
            _lobbyRoot.SetActive(lobby != null);
            _status.text = string.IsNullOrEmpty(_connection.Status)
                ? (lobby == null ? "局域网广播监听中 · 可创建或加入同一局域网内的牌局" : "已连接至牌局房间")
                : _connection.Status;

            if (lobby != null)
            {
                RefreshLobby(lobby);
                return;
            }
            RefreshBrowser();
        }

        private void RefreshLobby(LanLobbyView lobby)
        {
            var stage = (LanRoomPhase)lobby.Phase;
            int capacity = MatchRulePreset.IsSupported(lobby.SeatCount)
                ? lobby.SeatCount
                : (lobby.Seats != null && MatchRulePreset.IsSupported(lobby.Seats.Length) ? lobby.Seats.Length : GameState.DefaultPlayerCount);
            var preset = MatchRulePreset.ForPlayerCount(capacity);
            _title.text = lobby.Name;
            _subtitle.text = $"{capacity}人 · {preset.RoomTitle}（{preset.DeckSize}张 / 调和≥{preset.DefaultPreservationThreshold}点）"
                + (lobby.Mode == (int)LanRoomPlayMode.Score ? $" · 积分赛（目标 {lobby.TargetScore} 分）" : " · 自由模式");

            bool canHostStart = _connection.IsHost && stage == LanRoomPhase.Waiting;
            _start.gameObject.SetActive(canHostStart);
            _start.interactable = lobby.HumanCount >= 2;

            if (_lobbyHint != null)
            {
                if (stage == LanRoomPhase.Finished)
                    _lobbyHint.text = "本场积分赛已决出冠军，可返回或重新开设房间。";
                else if (canHostStart)
                    _lobbyHint.text = lobby.HumanCount >= 2
                        ? $"当前 {lobby.HumanCount} 名真人已入席，空位将由 AI 自动补齐。"
                        : "至少需要 2 名在线真人入席后方可开局。";
                else
                    _lobbyHint.text = "已入席，请等待房主发起下一局…";
            }

            string summaryStatus = stage == LanRoomPhase.Finished
                ? "本场已结束"
                : (lobby.RosterLocked ? "积分赛仅原参赛者可加入" : "等待房主开局，空位由 AI 补齐");
            if (_lobbySummary != null)
                _lobbySummary.text = $"真人 {lobby.HumanCount}/{capacity} · {summaryStatus}";

            var seatKey = string.Join(";", (lobby.Seats ?? Array.Empty<LanLobbySeatView>()).Select(seat =>
                $"{seat.Seat},{seat.ParticipantId},{seat.IsAi},{seat.IsOnline},{seat.Nickname}"));
            var key = "L:" + capacity + ":" + lobby.Phase + ":" + seatKey + ":" +
                string.Join(";", lobby.People.Select(p => $"{p.Id},{p.Seat},{p.Points},{p.Champion},{p.Nickname}"));
            if (_rowsKey == key) return;
            _rowsKey = key;

            ClearContainer(_seatRows);
            ClearContainer(_scoreRows);

            foreach (var seat in (lobby.Seats ?? Array.Empty<LanLobbySeatView>()).OrderBy(seat => seat.Seat))
            {
                Color tint;
                string mainText;
                string badgeText;
                Color badgeColor;
                if (seat.IsAi && string.IsNullOrEmpty(seat.ParticipantId))
                {
                    tint = new Color(0.16f, 0.145f, 0.135f, 0.90f);
                    mainText = $"<b>{seat.Seat + 1} 号位</b>   <color=#A99D8B>AI 补位</color>";
                    badgeText = "AI 补齐";
                    badgeColor = UIStyleHelper.TextMuted;
                }
                else if (seat.IsAi)
                {
                    tint = new Color(0.30f, 0.19f, 0.16f, 0.95f);
                    mainText = $"<b>{seat.Seat + 1} 号位</b>   {seat.Nickname}";
                    badgeText = "掉线 · AI 接管";
                    badgeColor = new Color(0.95f, 0.68f, 0.45f, 1f);
                }
                else if (seat.Seat == 0)
                {
                    tint = new Color(0.32f, 0.25f, 0.17f, 0.97f);
                    mainText = $"<b><color=#F8E2B0>{seat.Seat + 1} 号位</color></b>   <b>{seat.Nickname}</b>";
                    badgeText = "房主";
                    badgeColor = UIStyleHelper.AccentGold;
                }
                else
                {
                    tint = new Color(0.18f, 0.24f, 0.27f, 0.96f);
                    mainText = $"<b>{seat.Seat + 1} 号位</b>   <b>{seat.Nickname}</b>";
                    badgeText = "真人入席";
                    badgeColor = UIStyleHelper.AccentCyan;
                }

                var row = UIStyleHelper.CreateSuspectPlate($"SeatRow_{seat.Seat}", _seatRows, tint);
                var le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = capacity >= 6 ? UIStyleHelper.Pick(54f, 74f, 64f) : UIStyleHelper.Pick(62f, 84f, 72f);

                var lbl = UIStyleHelper.CreateText("Label", row.transform, mainText, 17f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, useSerif: true);
                Span(lbl.rectTransform, 0.035f, 0.06f, 0.70f, 0.94f);

                var badgePill = UIStyleHelper.CreateBrassPill("Badge", row.transform, 0.92f);
                badgePill.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                badgePill.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                badgePill.rectTransform.pivot = new Vector2(1f, 0.5f);
                badgePill.rectTransform.anchoredPosition = new Vector2(-16f, 0f);
                badgePill.rectTransform.sizeDelta = new Vector2(UIStyleHelper.Pick(118f, 168f, 144f), UIStyleHelper.Pick(28f, 44f, 36f));
                var badgeTxt = UIStyleHelper.CreateText("BadgeTxt", badgePill.transform, badgeText, 13f, badgeColor, TextAlignmentOptions.Center, bold: true);
                UIStyleHelper.StretchFull(badgeTxt.rectTransform, 6f, 0f);
            }

            foreach (var person in lobby.People)
            {
                Color scoreTint = person.Champion
                    ? new Color(0.36f, 0.28f, 0.16f, 0.97f)
                    : new Color(0.19f, 0.165f, 0.145f, 0.94f);
                var row = UIStyleHelper.CreateSuspectPlate($"ScoreRow_{person.Id}", _scoreRows, scoreTint);
                var le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = UIStyleHelper.Pick(56f, 78f, 68f);

                bool showKick = _connection.IsHost && stage == LanRoomPhase.Waiting && person.Online && person.Seat != 0;
                string scoreLabel = $"{person.Nickname}   {person.Points} 分"
                    + (person.Champion ? " · 冠军" : "")
                    + (person.Online ? (person.Seat == 0 ? " · 房主" : "") : " · 已离房");
                var lbl = UIStyleHelper.CreateText("Label", row.transform, scoreLabel, 16f,
                    person.Champion ? UIStyleHelper.AccentGold : UIStyleHelper.TextPrimary,
                    TextAlignmentOptions.MidlineLeft, bold: person.Champion, useSerif: true);
                Span(lbl.rectTransform, 0.045f, 0.06f, showKick ? 0.68f : 0.955f, 0.94f);

                if (showKick)
                {
                    var kickBtn = UIStyleHelper.CreatePillButton("踢出", row.transform, "踢出", 14f, UIStyleHelper.ButtonAccentWine, () =>
                    {
                        AudioManager.EnsureInstance().PlayUiClick();
                        _kickTarget = person.Id;
                        _ban = false;
                        _banLabel.text = "□ 同时拉黑（禁止再次加入本房）";
                        _kickLabel.text = $"将 {person.Nickname} 移出房间？";
                        _kickDialog.SetActive(true);
                        _kickDialog.transform.SetAsLastSibling();
                    }, useBrassStyle: false);
                    var krt = kickBtn.GetComponent<RectTransform>();
                    krt.anchorMin = new Vector2(1f, 0.5f);
                    krt.anchorMax = new Vector2(1f, 0.5f);
                    krt.pivot = new Vector2(1f, 0.5f);
                    krt.anchoredPosition = new Vector2(-12f, 0f);
                    krt.sizeDelta = new Vector2(UIStyleHelper.Pick(78f, 114f, 96f), UIStyleHelper.Pick(32f, 48f, 40f));
                }
            }
        }

        private void RefreshBrowser()
        {
            _title.text = "局域网联机 · 旧校舍邀约";
            _subtitle.text = "同一局域网自动发现 · 开局后按随机抽中人物落座与称呼";

            var rooms = _connection.Rooms;
            var listKey = "R:" + _connection.IsJoining + ":" + string.Join(";", rooms.Select(r =>
                $"{r.Announcement.RoomId},{r.Announcement.PlayerCount},{r.Announcement.Capacity},{r.Announcement.ReturningPlayersOnly},{r.Announcement.RoomName}"));
            if (_rowsKey == listKey) return;
            _rowsKey = listKey;
            ClearContainer(_roomRows);

            if (rooms.Count == 0)
            {
                var emptyBox = UIStyleHelper.CreateSmokedPanel("EmptyRoomsCard", _roomRows, 0.86f);
                var le = emptyBox.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 260f;

                var seal = UIStyleHelper.CreateIcon("EmptySeal", emptyBox.transform, "ui_wax_seal");
                seal.rectTransform.anchorMin = new Vector2(0.5f, 0.72f);
                seal.rectTransform.anchorMax = new Vector2(0.5f, 0.72f);
                seal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                seal.rectTransform.sizeDelta = new Vector2(64f, 64f);
                seal.color = new Color(1f, 1f, 1f, 0.42f);

                var head = UIStyleHelper.CreateText("EmptyHead", emptyBox.transform, "暂未侦测到附近牌局", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
                Span(head.rectTransform, 0.08f, 0.40f, 0.92f, 0.56f);

                var hint = UIStyleHelper.CreateText("Label", emptyBox.transform,
                    "暂未找到房间：确认设备在同一局域网，检查应用的局域网权限和访客网络隔离；\n也可直接在左侧配置人数与场景后点击「创建联机房间」。",
                    15f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center);
                hint.lineSpacing = 5f;
                Span(hint.rectTransform, 0.08f, 0.10f, 0.92f, 0.39f);
                return;
            }

            foreach (var room in rooms)
            {
                var entry = room.Announcement;
                int cap = Mathf.Clamp(entry.Capacity, 1, GameState.MaxPlayerCount);
                var preset = MatchRulePreset.ForPlayerCount(cap);
                bool full = entry.PlayerCount >= cap;

                var card = UIStyleHelper.CreateSuspectPlate($"Room_{entry.RoomId:N}", _roomRows,
                    full ? new Color(0.18f, 0.16f, 0.15f, 0.88f) : new Color(0.24f, 0.20f, 0.165f, 0.97f));
                var le = card.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = UIStyleHelper.Pick(76f, 110f, 94f);

                string line = $"{entry.RoomName} · {cap}人{preset.RoomTitle}\n"
                    + $"<size=13.5><color=#CBBCA2>房主：{entry.HostName}   |   {(entry.Mode == LanRoomMode.Score ? "积分赛" : "自由局")}   |   已入席 {entry.PlayerCount}/{cap}"
                    + (entry.ReturningPlayersOnly ? " · 仅原参赛者" : "") + "</color></size>";
                var lbl = UIStyleHelper.CreateText("Label", card.transform, line, 17.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
                lbl.lineSpacing = 3f;
                Span(lbl.rectTransform, 0.032f, 0.08f, UIStyleHelper.Pick(0.77f, 0.74f, 0.76f), 0.92f);

                var joinBtn = UIStyleHelper.CreateButton(full ? "已满" : "加入", card.transform,
                    full ? "席位已满" : "入席加入", 16f,
                    full ? new Color(0.22f, 0.20f, 0.19f, 0.85f) : UIStyleHelper.ButtonAccentWine,
                    () =>
                    {
                        AudioManager.EnsureInstance().PlayUiClick();
                        _connection.JoinRoom(room, _nickname.text);
                    }, useSerif: true);
                joinBtn.interactable = !full && !_connection.IsJoining;
                var jrt = joinBtn.GetComponent<RectTransform>();
                jrt.anchorMin = new Vector2(1f, 0.5f);
                jrt.anchorMax = new Vector2(1f, 0.5f);
                jrt.pivot = new Vector2(1f, 0.5f);
                jrt.anchoredPosition = new Vector2(-14f, 0f);
                jrt.sizeDelta = new Vector2(UIStyleHelper.Pick(124f, 174f, 150f), UIStyleHelper.Pick(46f, 66f, 56f));
            }
        }

        private static RectTransform CreateScrollList(string name, Transform parent, float x1, float y1, float x2, float y2, float spacing)
        {
            var viewport = UIStyleHelper.CreateRect(name, parent);
            Span(viewport, x1, y1, x2, y2);
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            UIStyleHelper.ConfigureTouchScroll(scroll);

            var rows = UIStyleHelper.CreateRect("Rows", viewport);
            rows.anchorMin = new Vector2(0f, 1f);
            rows.anchorMax = Vector2.one;
            rows.pivot = new Vector2(0.5f, 1f);
            rows.offsetMin = Vector2.zero;
            rows.offsetMax = Vector2.zero;
            var stack = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = spacing;
            stack.padding = new RectOffset(2, 2, 4, 8);
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            var fit = rows.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = rows;
            return rows;
        }

        private static void ClearContainer(RectTransform container)
        {
            if (container == null) return;
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                GameObject child = container.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Destroy(child);
            }
        }

        private static TMP_InputField StyledField(Transform parent, string name, string initial, string placeholderText,
            float x1, float y1, float x2, float y2, int limit)
        {
            var panel = UIStyleHelper.CreateSmokedPanel(name, parent, 0.96f);
            panel.color = new Color(0.86f, 0.80f, 0.72f, 0.96f);
            Span(panel.rectTransform, x1, y1, x2, y2);
            var input = panel.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = panel;
            var viewport = UIStyleHelper.CreateRect("Viewport", panel.transform);
            Span(viewport, 0.045f, 0.10f, 0.955f, 0.90f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = UIStyleHelper.CreateText("InputText", viewport, "", 16.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft);
            UIStyleHelper.StretchFull(text.rectTransform);
            var hint = UIStyleHelper.CreateText("Placeholder", viewport, placeholderText, 15f, UIStyleHelper.TextMuted, TextAlignmentOptions.MidlineLeft);
            UIStyleHelper.StretchFull(hint.rectTransform);
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = hint;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = limit;
            input.shouldHideMobileInput = false;
            input.caretColor = UIStyleHelper.AccentGold;
            input.selectionColor = new Color(0.84f, 0.71f, 0.46f, 0.28f);
            input.text = initial;
            return input;
        }

        private static void Span(RectTransform rect, float x1, float y1, float x2, float y2)
        {
            rect.anchorMin = new Vector2(x1, y1);
            rect.anchorMax = new Vector2(x2, y2);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
