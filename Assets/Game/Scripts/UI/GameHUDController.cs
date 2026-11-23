using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 现代轻盈悬浮式牌局 HUD：
    /// 顶部无墙渐变暗幕 + 悬浮胶囊状态条、圆形发光回合指示点、零遮挡三选一行动坞、
    /// 右侧展馆式卡面检视面板、电影感技能播报丝带与一页式规则速查弹窗。
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private TabletopDirector _director;

        private TMP_Text _turnStatusText;
        private Image _turnStatusDot;
        private TMP_Text _preservationCounterText;

        private TMP_Text[] _seatStatusTexts = new TMP_Text[4];
        private Image[] _seatActiveDots = new Image[4];
        private Image[] _seatBadges = new Image[4];

        private TMP_Text _speedBtnLabel;
        private TMP_Text _demoBtnLabel;
        private Image _demoBtnImage;

        // 选中手牌后的三选一悬浮行动坞
        private GameObject _actionBarRoot;
        private TMP_Text _actionBarTitle;
        private Button _btnFaceUp;
        private Button _btnPreservation;
        private Button _btnDoubt;

        // 右侧展馆式高清检视面板
        private GameObject _inspectorRoot;
        private Image _inspectorArt;
        private TMP_Text _inspectorTitle;
        private TMP_Text _inspectorMeta;
        private TMP_Text _inspectorAbility;
        private TMP_Text _inspectorVictory;
        private Image _inspectorFactionStripe;

        // 居中电影感技能横幅 & 轻盈悬浮引导条
        private GameObject _skillBannerRoot;
        private TMP_Text _skillBannerText;
        private GameObject _toastRoot;
        private TMP_Text _toastText;

        // 终局跳过按钮 & 一页规则速查弹窗
        private GameObject _skipEndgameBtnRoot;
        private GameObject _quickRulesOverlay;

        private static readonly Color IdleDotColor = new Color(0.42f, 0.48f, 0.58f, 0.65f);

        private void Awake()
        {
            BuildHudUI();
        }

        public void Initialize(TabletopDirector director)
        {
            _director = director;
        }

        private void BuildHudUI()
        {
            // 1. 顶部无硬边渐变暗幕（替代僵硬通栏方框）
            var topScrim = UIStyleHelper.CreateScrim("TopGradientScrim", transform, "ui_gradient_top", new Color(1f, 1f, 1f, 0.88f), raycastTarget: false);
            topScrim.rectTransform.anchorMin = new Vector2(0f, 1f);
            topScrim.rectTransform.anchorMax = new Vector2(1f, 1f);
            topScrim.rectTransform.pivot = new Vector2(0.5f, 1f);
            topScrim.rectTransform.anchoredPosition = Vector2.zero;
            topScrim.rectTransform.sizeDelta = new Vector2(0f, 108f);

            // 1a. 左上回合悬浮胶囊
            var turnPill = UIStyleHelper.CreatePill("TurnStatusPill", transform, 0.94f);
            turnPill.rectTransform.anchorMin = new Vector2(0f, 1f);
            turnPill.rectTransform.anchorMax = new Vector2(0f, 1f);
            turnPill.rectTransform.pivot = new Vector2(0f, 1f);
            turnPill.rectTransform.anchoredPosition = new Vector2(22f, -16f);
            turnPill.rectTransform.sizeDelta = new Vector2(288f, 44f);
            turnPill.raycastTarget = false;

            _turnStatusDot = UIStyleHelper.CreateDot("TurnDot", turnPill.transform, 10f, UIStyleHelper.AccentGold);
            _turnStatusDot.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _turnStatusDot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _turnStatusDot.rectTransform.pivot = new Vector2(0f, 0.5f);
            _turnStatusDot.rectTransform.anchoredPosition = new Vector2(18f, 0f);

            _turnStatusText = UIStyleHelper.CreateText("TurnStatus", turnPill.transform, "正在准备牌局…", 19f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, bold: true);
            _turnStatusText.rectTransform.anchorMin = Vector2.zero;
            _turnStatusText.rectTransform.anchorMax = Vector2.one;
            _turnStatusText.rectTransform.offsetMin = new Vector2(36f, 2f);
            _turnStatusText.rectTransform.offsetMax = new Vector2(-16f, -2f);

            // 1b. 顶中调和区悬浮胶囊
            var presPill = UIStyleHelper.CreatePill("PreservationPill", transform, 0.94f);
            presPill.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            presPill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            presPill.rectTransform.pivot = new Vector2(0.5f, 1f);
            presPill.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            presPill.rectTransform.sizeDelta = new Vector2(344f, 44f);
            presPill.raycastTarget = false;

            var presDot = UIStyleHelper.CreateDot("PresDot", presPill.transform, 8f, UIStyleHelper.AccentCyan);
            presDot.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            presDot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            presDot.rectTransform.pivot = new Vector2(0f, 0.5f);
            presDot.rectTransform.anchoredPosition = new Vector2(18f, 0f);

            _preservationCounterText = UIStyleHelper.CreateText("PresCounter", presPill.transform, "中央调和区  0 张  ·  目标 ≥ 6 点", 17f, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center, bold: false);
            _preservationCounterText.rectTransform.anchorMin = Vector2.zero;
            _preservationCounterText.rectTransform.anchorMax = Vector2.one;
            _preservationCounterText.rectTransform.offsetMin = new Vector2(30f, 2f);
            _preservationCounterText.rectTransform.offsetMax = new Vector2(-14f, -2f);

            // 1c. 右上轻量胶囊功能栏
            var toolRow = UIStyleHelper.CreateRect("TopTools", transform);
            toolRow.anchorMin = new Vector2(1f, 1f);
            toolRow.anchorMax = new Vector2(1f, 1f);
            toolRow.pivot = new Vector2(1f, 1f);
            toolRow.anchoredPosition = new Vector2(-22f, -18f);
            toolRow.sizeDelta = new Vector2(380f, 40f);

            var thlg = toolRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 8f;
            thlg.childAlignment = TextAnchor.MiddleRight;
            thlg.childControlWidth = false;
            thlg.childControlHeight = true;

            var speedBtn = UIStyleHelper.CreatePillButton("SpeedBtn", toolRow, "速度 1x", 15f, new Color(1f, 1f, 1f, 0.92f), () => _director?.ToggleFastSpeedMode());
            speedBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(82f, 38f);
            _speedBtnLabel = speedBtn.GetComponentInChildren<TMP_Text>();

            var demoBtn = UIStyleHelper.CreatePillButton("DemoBtn", toolRow, "F2 透视", 15f, new Color(1f, 1f, 1f, 0.92f), () => _director?.ToggleDemoXrayMode());
            demoBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(96f, 38f);
            _demoBtnLabel = demoBtn.GetComponentInChildren<TMP_Text>();
            _demoBtnImage = demoBtn.GetComponent<Image>();

            var rulesBtn = UIStyleHelper.CreatePillButton("RulesBtn", toolRow, "规则速查", 15f, new Color(1f, 1f, 1f, 0.92f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                if (_quickRulesOverlay != null) _quickRulesOverlay.SetActive(!_quickRulesOverlay.activeSelf);
            });
            rulesBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(90f, 38f);

            var menuBtn = UIStyleHelper.CreatePillButton("MenuBtn", toolRow, "主菜单", 15f, UIStyleHelper.ButtonAccentWine, () => _director?.ReturnToMainMenu(), useGlassStyle: false);
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(78f, 38f);

            // 2. 四位玩家状态悬浮铭牌（零重叠、无缺失字形方块）
            Vector2[] seatPos =
            {
                new Vector2(0.50f, 0.032f), // 0: 人类底部细胶囊
                new Vector2(0.078f, 0.72f), // 1: 林浅左侧
                new Vector2(0.50f, 0.878f), // 2: 苏砚上方（与顶栏留足安全间距）
                new Vector2(0.922f, 0.72f)  // 3: 夏弥右侧
            };
            Vector2[] seatSizes =
            {
                new Vector2(368f, 36f),
                new Vector2(178f, 58f),
                new Vector2(256f, 38f),
                new Vector2(178f, 58f)
            };

            for (int p = 0; p < 4; p++)
            {
                bool isHorizontalPill = (p == 0 || p == 2);
                Image badge = isHorizontalPill
                    ? UIStyleHelper.CreatePill($"SeatBadge_{p}", transform, 0.90f)
                    : UIStyleHelper.CreateGlassPanel($"SeatBadge_{p}", transform, 0.90f);
                badge.raycastTarget = false;

                var rt = badge.rectTransform;
                rt.anchorMin = seatPos[p];
                rt.anchorMax = seatPos[p];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = seatSizes[p];
                _seatBadges[p] = badge;

                var dot = UIStyleHelper.CreateDot("ActiveDot", rt, isHorizontalPill ? 9f : 10f, IdleDotColor);
                dot.rectTransform.anchorMin = isHorizontalPill ? new Vector2(0f, 0.5f) : new Vector2(0f, 0.72f);
                dot.rectTransform.anchorMax = dot.rectTransform.anchorMin;
                dot.rectTransform.pivot = new Vector2(0f, 0.5f);
                dot.rectTransform.anchoredPosition = new Vector2(15f, 0f);
                _seatActiveDots[p] = dot;

                _seatStatusTexts[p] = UIStyleHelper.CreateText("Txt", rt, "", isHorizontalPill ? 16f : 16f, UIStyleHelper.TextPrimary, isHorizontalPill ? TextAlignmentOptions.Center : TextAlignmentOptions.Center);
                _seatStatusTexts[p].rectTransform.anchorMin = Vector2.zero;
                _seatStatusTexts[p].rectTransform.anchorMax = Vector2.one;
                _seatStatusTexts[p].rectTransform.offsetMin = new Vector2(26f, 3f);
                _seatStatusTexts[p].rectTransform.offsetMax = new Vector2(-12f, -3f);
            }

            // 3. 选中手牌后的悬浮行动坞（上移至 Y=0.425，与下方 4 张手牌完全零重叠！）
            var actionPanel = UIStyleHelper.CreateGlassPanel("ActionChoiceBar", transform, 0.96f);
            var art = actionPanel.rectTransform;
            art.anchorMin = new Vector2(0.5f, 0.425f);
            art.anchorMax = new Vector2(0.5f, 0.425f);
            art.pivot = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(616f, 108f);

            _actionBarTitle = UIStyleHelper.CreateText("Title", art, "已选择手牌", 17f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _actionBarTitle.rectTransform.anchorMin = new Vector2(0.03f, 0.66f);
            _actionBarTitle.rectTransform.anchorMax = new Vector2(0.97f, 0.94f);
            _actionBarTitle.rectTransform.offsetMin = Vector2.zero;
            _actionBarTitle.rectTransform.offsetMax = Vector2.zero;

            var btnRow = UIStyleHelper.CreateRect("Buttons", art);
            btnRow.anchorMin = new Vector2(0.025f, 0.10f);
            btnRow.anchorMax = new Vector2(0.975f, 0.63f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var ahlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ahlg.spacing = 12f;
            ahlg.childControlWidth = true;
            ahlg.childControlHeight = true;

            _btnFaceUp = UIStyleHelper.CreateAccentActionButton(
                "BtnFaceUp", btnRow, "正面打出", "发动角色技能",
                UIStyleHelper.ButtonAccentBlue, UIStyleHelper.AccentCyan,
                () => _director?.OnHumanChooseFaceUp());

            _btnPreservation = UIStyleHelper.CreateAccentActionButton(
                "BtnPreservation", btnRow, "放入调和区", "扣置计入调和点数",
                UIStyleHelper.ButtonAccentJade, UIStyleHelper.AccentEmerald,
                () => _director?.OnHumanChoosePreservation());

            _btnDoubt = UIStyleHelper.CreateAccentActionButton(
                "BtnDoubt", btnRow, "怀疑他人", "扣置到对手面前",
                UIStyleHelper.ButtonAccentWine, UIStyleHelper.AccentCrimson,
                () => _director?.OnHumanChooseDoubtMode());

            _actionBarRoot = actionPanel.gameObject;
            _actionBarRoot.SetActive(false);

            // 4. 右侧展馆式高清悬停检视卡
            var insp = UIStyleHelper.CreateGlassPanel("CardInspectorPanel", transform, 0.96f);
            var irt = insp.rectTransform;
            irt.anchorMin = new Vector2(1f, 0.5f);
            irt.anchorMax = new Vector2(1f, 0.5f);
            irt.pivot = new Vector2(1f, 0.5f);
            irt.anchoredPosition = new Vector2(-20f, -20f);
            irt.sizeDelta = new Vector2(336f, 588f);
            insp.raycastTarget = false;

            var stripe = UIStyleHelper.CreateTintedPill("Stripe", irt, UIStyleHelper.AccentCyan);
            stripe.rectTransform.anchorMin = new Vector2(0.22f, 1f);
            stripe.rectTransform.anchorMax = new Vector2(0.78f, 1f);
            stripe.rectTransform.pivot = new Vector2(0.5f, 1f);
            stripe.rectTransform.anchoredPosition = new Vector2(0f, -7f);
            stripe.rectTransform.sizeDelta = new Vector2(0f, 3.5f);
            stripe.raycastTarget = false;
            _inspectorFactionStripe = stripe;

            var artBox = UIStyleHelper.CreateRect("ArtBox", irt);
            artBox.anchorMin = new Vector2(0.06f, 0.34f);
            artBox.anchorMax = new Vector2(0.94f, 0.96f);
            artBox.offsetMin = Vector2.zero;
            artBox.offsetMax = Vector2.zero;
            _inspectorArt = artBox.gameObject.AddComponent<Image>();
            _inspectorArt.preserveAspect = true;
            _inspectorArt.raycastTarget = false;

            _inspectorTitle = UIStyleHelper.CreateText("Name", irt, "", 21f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true);
            _inspectorTitle.rectTransform.anchorMin = new Vector2(0.06f, 0.275f);
            _inspectorTitle.rectTransform.anchorMax = new Vector2(0.94f, 0.330f);
            _inspectorTitle.rectTransform.offsetMin = Vector2.zero;
            _inspectorTitle.rectTransform.offsetMax = Vector2.zero;

            _inspectorMeta = UIStyleHelper.CreateText("Meta", irt, "", 14f, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center);
            _inspectorMeta.rectTransform.anchorMin = new Vector2(0.06f, 0.238f);
            _inspectorMeta.rectTransform.anchorMax = new Vector2(0.94f, 0.275f);
            _inspectorMeta.rectTransform.offsetMin = Vector2.zero;
            _inspectorMeta.rectTransform.offsetMax = Vector2.zero;

            var inspDiv = UIStyleHelper.CreateGoldDivider("InspDiv", irt, 0.50f);
            inspDiv.rectTransform.anchorMin = new Vector2(0.14f, 0.228f);
            inspDiv.rectTransform.anchorMax = new Vector2(0.86f, 0.233f);
            inspDiv.rectTransform.offsetMin = Vector2.zero;
            inspDiv.rectTransform.offsetMax = Vector2.zero;

            _inspectorAbility = UIStyleHelper.CreateText("Ability", irt, "", 14f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _inspectorAbility.rectTransform.anchorMin = new Vector2(0.07f, 0.095f);
            _inspectorAbility.rectTransform.anchorMax = new Vector2(0.93f, 0.220f);
            _inspectorAbility.rectTransform.offsetMin = Vector2.zero;
            _inspectorAbility.rectTransform.offsetMax = Vector2.zero;

            var vicPill = UIStyleHelper.CreateRoundedPanel("VictoryFooter", irt, new Color(0.13f, 0.14f, 0.18f, 0.85f));
            vicPill.rectTransform.anchorMin = new Vector2(0.06f, 0.022f);
            vicPill.rectTransform.anchorMax = new Vector2(0.94f, 0.086f);
            vicPill.rectTransform.offsetMin = Vector2.zero;
            vicPill.rectTransform.offsetMax = Vector2.zero;
            vicPill.raycastTarget = false;

            _inspectorVictory = UIStyleHelper.CreateText("Victory", vicPill.transform, "", 14f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            UIStyleHelper.StretchFull(_inspectorVictory.rectTransform, 8f, 2f);

            _inspectorRoot = insp.gameObject;
            _inspectorRoot.SetActive(false);

            // 5. 居中电影感丝带技能横幅（两端渐隐，零方框感）
            var banner = UIStyleHelper.CreateScrim("SkillBanner", transform, "ui_banner_fade", Color.white, raycastTarget: false);
            var brt = banner.rectTransform;
            brt.anchorMin = new Vector2(0.14f, 0.47f);
            brt.anchorMax = new Vector2(0.86f, 0.56f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            _skillBannerText = UIStyleHelper.CreateText("BannerTxt", brt, "", 26f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            UIStyleHelper.StretchFull(_skillBannerText.rectTransform, 32f, 8f);
            _skillBannerRoot = banner.gameObject;
            _skillBannerRoot.SetActive(false);

            // 6. 轻量悬浮引导胶囊（位于苏砚铭牌下方，互不遮挡）
            var toast = UIStyleHelper.CreatePill("ToastBar", transform, 0.94f);
            var trt = toast.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 0.812f);
            trt.anchorMax = new Vector2(0.5f, 0.812f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(560f, 38f);
            toast.raycastTarget = false;
            _toastText = UIStyleHelper.CreateText("ToastTxt", trt, "", 17f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            UIStyleHelper.StretchFull(_toastText.rectTransform, 20f, 2f);
            _toastRoot = toast.gameObject;
            _toastRoot.SetActive(false);

            // 7. 终局演出一键跳过胶囊按钮（不使用缺失 ▶ 字形）
            var skipBtn = UIStyleHelper.CreatePillButton("SkipEndgameBtn", transform, "跳过翻牌动画 >>", 17f, new Color(0.32f, 0.25f, 0.14f, 0.94f), () => _director?.RequestSkipEndgameAnimation(), useGlassStyle: false);
            var srt = skipBtn.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(1f, 0f);
            srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-24f, 24f);
            srt.sizeDelta = new Vector2(204f, 44f);
            _skipEndgameBtnRoot = skipBtn.gameObject;
            _skipEndgameBtnRoot.SetActive(false);

            // 8. 一页式规则与优先度速查弹窗
            BuildQuickRulesOverlay();
        }

        private void BuildQuickRulesOverlay()
        {
            var bg = UIStyleHelper.CreatePanel("QuickRulesOverlay", transform, new Color(0.015f, 0.02f, 0.035f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _quickRulesOverlay = bg.gameObject;

            var win = UIStyleHelper.CreateGlassPanel("RulesWindow", bg.transform, 0.97f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(960f, 620f);

            var title = UIStyleHelper.CreateText("Title", win, "《冰冷的她醒来之前》一页式规则速查（4 人局）", 27f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            title.rectTransform.anchorMin = new Vector2(0.05f, 0.88f);
            title.rectTransform.anchorMax = new Vector2(0.95f, 0.95f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var div = UIStyleHelper.CreateGoldDivider("RulesDiv", win, 0.65f);
            div.rectTransform.anchorMin = new Vector2(0.18f, 0.865f);
            div.rectTransform.anchorMax = new Vector2(0.82f, 0.870f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            string rulesText =
                "<b><color=#74C8DC>【核心目标】</color></b>\n" +
                "· 开局每人 4 张手牌，持有<b>【学生会长】</b>者先手；<b>最终留在手中的最后 1 张底牌</b>决定你的真实身份！\n" +
                "· 每回合选择 1 张非【犯人】手牌三选一：<b>正面发动技能</b> / <b>扣置入调和区</b> / <b>扣置给他人当怀疑牌</b>。\n" +
                "· 当全员手牌均仅剩 1 张时立刻终局结算。\n\n" +
                "<b><color=#74C8DC>【终局双指标】</color></b>\n" +
                "· <b>调和成功</b>：中央调和区卡牌点数之和 <b>≥ 6</b>（< 6 则为调和失败）。\n" +
                "· <b>被监禁</b>：面前怀疑牌点数之和<b>唯一最高且 > 0</b> 的玩家被监禁（平票或全 ≤ 0 则无人被监禁）。\n\n" +
                "<b><color=#DFC086>【胜负优先顺序（1 → 5，命中高优先级即停止）】</color></b>\n" +
                "  <b>优先 1 · 外星人 (-1)</b>：自己被监禁即独胜。\n" +
                "  <b>优先 2 · 感染者 (0)</b>：调和失败即独胜。\n" +
                "  <b>优先 3 · 犯人 (0) & 共犯 (0)</b>：犯人未被监禁则犯人（及共犯）胜。\n" +
                "  <b>优先 4 · 学生阵营 (1~3)</b>：调和成功则所有学生共同获胜。\n" +
                "  <b>优先 5 · 归宅部 (0)</b>：上述 1~4 均无人获胜则独胜。\n\n" +
                "<color=#9AA6BA>提示：悬停任意牌可右侧放大检视；查验过的暗牌自动标注「已知」；按 F2 可开启答辩演示透视视角。</color>";

            var body = UIStyleHelper.CreateText("Body", win, rulesText, 19f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            body.rectTransform.anchorMin = new Vector2(0.06f, 0.16f);
            body.rectTransform.anchorMax = new Vector2(0.94f, 0.84f);
            body.rectTransform.offsetMin = Vector2.zero;
            body.rectTransform.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreatePillButton("CloseRulesBtn", win, "我知道了", 18f, new Color(1f, 1f, 1f, 0.95f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _quickRulesOverlay.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.045f);
            crt.anchorMax = new Vector2(0.5f, 0.045f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(200f, 44f);

            _quickRulesOverlay.SetActive(false);
        }

        public void RefreshState(GameState state)
        {
            if (state == null) return;
            var currentSeat = state.Players[state.CurrentTurnPlayerId];
            bool isHumanTurn = state.Phase == GamePhase.InProgress && state.CurrentTurnPlayerId == 0;

            _turnStatusText.text = state.Phase == GamePhase.Endgame
                ? "终局揭示阶段"
                : $"第 {state.TurnCount + 1} 回合  ·  {currentSeat.SeatName} 行动";
            if (_turnStatusDot != null)
            {
                _turnStatusDot.color = isHumanTurn ? UIStyleHelper.AccentCyan : UIStyleHelper.AccentGold;
            }

            _preservationCounterText.text = $"中央调和区  {state.PreservationZone.Count} 张  ·  目标 ≥ {state.PreservationThreshold} 点";

            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var seat = state.Players[p];
                bool isTurn = state.Phase == GamePhase.InProgress && state.CurrentTurnPlayerId == p;

                if (_seatActiveDots[p] != null)
                {
                    _seatActiveDots[p].color = isTurn ? UIStyleHelper.AccentGold : IdleDotColor;
                }
                if (_seatBadges[p] != null)
                {
                    _seatBadges[p].color = isTurn
                        ? new Color(1f, 0.98f, 0.92f, 0.98f)
                        : new Color(0.88f, 0.90f, 0.95f, 0.82f);
                }

                string nameColor = isTurn ? "#DFC086" : "#F2EEE4";
                if (p == 0)
                {
                    _seatStatusTexts[p].text = $"<b><color={nameColor}>你</color></b>   <color=#9FA9BB>手牌 {seat.Hand.Count}  ·  正面 {seat.FaceUpCards.Count}  ·  怀疑 {seat.DoubtCards.Count}</color>";
                }
                else if (p == 2)
                {
                    _seatStatusTexts[p].text = $"<b><color={nameColor}>{seat.SeatName}</color></b>   <color=#9FA9BB>手牌 {seat.Hand.Count} · 怀疑 {seat.DoubtCards.Count}</color>";
                }
                else
                {
                    _seatStatusTexts[p].text = $"<b><color={nameColor}>{seat.SeatName}</color></b>\n<size=14><color=#9FA9BB>手牌 {seat.Hand.Count} · 怀疑 {seat.DoubtCards.Count}</color></size>";
                }
            }
        }

        public void SetSpeedButtonState(bool fast)
        {
            if (_speedBtnLabel != null) _speedBtnLabel.text = fast ? "速度 2x" : "速度 1x";
        }

        public void SetDemoXrayState(bool active)
        {
            if (_demoBtnLabel != null)
            {
                _demoBtnLabel.text = active ? "F2 透视:开" : "F2 透视";
                _demoBtnLabel.color = active ? UIStyleHelper.AccentGold : UIStyleHelper.TextPrimary;
            }
            if (_demoBtnImage != null)
            {
                _demoBtnImage.color = active ? new Color(1f, 0.92f, 1f, 0.98f) : new Color(1f, 1f, 1f, 0.92f);
            }
        }

        public void ShowActionChoiceBar(CardType cardType, bool canPlay)
        {
            var spec = CardSpec.Get(cardType);
            _actionBarTitle.text = canPlay
                ? $"已选中【{spec.DisplayName} · 点数 {spec.Value}】  请选择行动方式"
                : "【犯人】不可被主动打出，只能通过技能交换或传递";
            _btnFaceUp.interactable = canPlay;
            _btnPreservation.interactable = canPlay;
            _btnDoubt.interactable = canPlay;
            _actionBarRoot.SetActive(true);
        }

        public void HideActionChoiceBar()
        {
            if (_actionBarRoot != null) _actionBarRoot.SetActive(false);
        }

        public void ShowCardInspector(CardType cardType, bool isFromMemory)
        {
            var spec = CardSpec.Get(cardType);
            _inspectorRoot.SetActive(true);
            _inspectorArt.sprite = ResourceLoader.LoadCardSprite(cardType);
            _inspectorFactionStripe.color = CardDefinitionSO.GetDefaultFactionColor(spec.Faction);
            _inspectorTitle.text = isFromMemory ? $"{spec.DisplayName}（记忆）" : spec.DisplayName;
            _inspectorMeta.text = $"手掌点数 {spec.Value}   ·   优先顺序 {spec.VictoryPriority}";
            _inspectorAbility.text = $"<color=#A5B0C2>正面效果</color>\n{spec.FullAbility}";
            _inspectorVictory.text = spec.VictoryRule;
        }

        public void ShowUnknownCardInspector(CardZone zone)
        {
            _inspectorRoot.SetActive(true);
            _inspectorArt.sprite = ResourceLoader.LoadCardBackSprite();
            _inspectorFactionStripe.color = UIStyleHelper.AccentGold;
            _inspectorTitle.text = "未知暗牌";
            _inspectorMeta.text = zone == CardZone.Preservation ? "中央调和区" : (zone == CardZone.Doubt ? "怀疑区" : "对手手牌");
            _inspectorAbility.text = "尚未探明该牌身份。\n可使用【图书委员】查验调和区，或【风纪委员】查看对手手牌。";
            _inspectorVictory.text = "查验后将自动标注「已知」";
        }

        public void HideCardInspector()
        {
            if (_inspectorRoot != null) _inspectorRoot.SetActive(false);
        }

        public void ShowSkillBanner(string message)
        {
            _skillBannerText.text = message;
            _skillBannerRoot.SetActive(true);
            _skillBannerRoot.transform.SetAsLastSibling();
        }

        public void HideSkillBanner()
        {
            if (_skillBannerRoot != null) _skillBannerRoot.SetActive(false);
        }

        public void ShowToast(string message)
        {
            _toastText.text = message;
            _toastRoot.SetActive(true);
        }

        public void HideToast()
        {
            if (_toastRoot != null) _toastRoot.SetActive(false);
        }

        public void ShowEndgameSkipButton(bool show)
        {
            if (_skipEndgameBtnRoot != null) _skipEndgameBtnRoot.SetActive(show);
        }
    }
}
