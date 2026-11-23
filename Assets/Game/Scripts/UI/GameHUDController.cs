using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 牌局内 HUD：顶部回合/调和/四席状态栏、两段式三选一操作栏、右侧高清悬停检视卡、
    /// 居中 1 秒技能播报横幅、一页式规则速查弹窗及答辩演示/倍速快捷按钮。
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private TabletopDirector _director;

        private TMP_Text _turnStatusText;
        private TMP_Text _preservationCounterText;
        private TMP_Text[] _seatStatusTexts = new TMP_Text[4];

        private TMP_Text _speedBtnLabel;
        private TMP_Text _demoBtnLabel;

        // 选中手牌后的三选一操作栏
        private GameObject _actionBarRoot;
        private TMP_Text _actionBarTitle;
        private Button _btnFaceUp;
        private Button _btnPreservation;
        private Button _btnDoubt;

        // 右侧高清检视面板
        private GameObject _inspectorRoot;
        private Image _inspectorArt;
        private TMP_Text _inspectorTitle;
        private TMP_Text _inspectorMeta;
        private TMP_Text _inspectorAbility;
        private TMP_Text _inspectorVictory;
        private Image _inspectorFactionStripe;

        // 居中技能播报横幅 & 底部提示条
        private GameObject _skillBannerRoot;
        private TMP_Text _skillBannerText;
        private GameObject _toastRoot;
        private TMP_Text _toastText;

        // 终局跳过动画按钮 & 一页规则速查弹窗
        private GameObject _skipEndgameBtnRoot;
        private GameObject _quickRulesOverlay;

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
            // 1. 顶部信息条
            var topBar = UIStyleHelper.CreatePanel("TopStatusBar", transform, UIStyleHelper.PanelBg, addOutline: true).rectTransform;
            topBar.anchorMin = new Vector2(0f, 1f);
            topBar.anchorMax = new Vector2(1f, 1f);
            topBar.pivot = new Vector2(0.5f, 1f);
            topBar.anchoredPosition = Vector2.zero;
            topBar.sizeDelta = new Vector2(0f, 76f);

            _turnStatusText = UIStyleHelper.CreateText("TurnStatus", topBar, "正在准备牌局…", 26f, UIStyleHelper.AccentGold, TextAlignmentOptions.Left, bold: true);
            _turnStatusText.rectTransform.anchorMin = new Vector2(0.015f, 0f);
            _turnStatusText.rectTransform.anchorMax = new Vector2(0.30f, 1f);
            _turnStatusText.rectTransform.offsetMin = Vector2.zero;
            _turnStatusText.rectTransform.offsetMax = Vector2.zero;

            _preservationCounterText = UIStyleHelper.CreateText("PresCounter", topBar, "中央调和区：0 张（达标需 ≥ 6 点）", 22f, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center, bold: true);
            _preservationCounterText.rectTransform.anchorMin = new Vector2(0.31f, 0f);
            _preservationCounterText.rectTransform.anchorMax = new Vector2(0.61f, 1f);
            _preservationCounterText.rectTransform.offsetMin = Vector2.zero;
            _preservationCounterText.rectTransform.offsetMax = Vector2.zero;

            // 右上工具按钮组
            var toolRow = UIStyleHelper.CreateRect("TopTools", topBar);
            toolRow.anchorMin = new Vector2(0.62f, 0.14f);
            toolRow.anchorMax = new Vector2(0.99f, 0.86f);
            toolRow.offsetMin = Vector2.zero;
            toolRow.offsetMax = Vector2.zero;
            var thlg = toolRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 10f;
            thlg.childAlignment = TextAnchor.MiddleRight;
            thlg.childControlWidth = false;
            thlg.childControlHeight = true;

            var speedBtn = UIStyleHelper.CreateButton("SpeedBtn", toolRow, "速度 1x", 18f, UIStyleHelper.ButtonNormal, () => _director?.ToggleFastSpeedMode());
            speedBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(115f, 48f);
            _speedBtnLabel = speedBtn.GetComponentInChildren<TMP_Text>();

            var demoBtn = UIStyleHelper.CreateButton("DemoBtn", toolRow, "F2 透视:关", 18f, new Color(0.24f, 0.16f, 0.34f, 0.96f), () => _director?.ToggleDemoXrayMode());
            demoBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(140f, 48f);
            _demoBtnLabel = demoBtn.GetComponentInChildren<TMP_Text>();

            var rulesBtn = UIStyleHelper.CreateButton("RulesBtn", toolRow, "规则速查", 18f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                if (_quickRulesOverlay != null) _quickRulesOverlay.SetActive(!_quickRulesOverlay.activeSelf);
            });
            rulesBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(115f, 48f);

            var menuBtn = UIStyleHelper.CreateButton("MenuBtn", toolRow, "主菜单", 18f, new Color(0.36f, 0.16f, 0.18f, 0.96f), () => _director?.ReturnToMainMenu());
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 48f);

            // 2. 四位玩家状态铭牌（左、上、右、下偏左）
            Vector2[] seatPos =
            {
                new Vector2(0.50f, 0.045f), // 0: 人类底部
                new Vector2(0.09f, 0.72f),  // 1: 林浅左
                new Vector2(0.50f, 0.91f),  // 2: 苏砚上
                new Vector2(0.91f, 0.72f)   // 3: 夏弥右
            };
            for (int p = 0; p < 4; p++)
            {
                var tag = UIStyleHelper.CreatePanel($"SeatBadge_{p}", transform, UIStyleHelper.PanelBgSoft, addOutline: true);
                var rt = tag.rectTransform;
                rt.anchorMin = seatPos[p];
                rt.anchorMax = seatPos[p];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = p == 0 ? new Vector2(360f, 40f) : new Vector2(210f, 64f);

                _seatStatusTexts[p] = UIStyleHelper.CreateText("Txt", rt, "", p == 0 ? 18f : 17f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
                UIStyleHelper.StretchFull(_seatStatusTexts[p].rectTransform, 8f, 4f);
            }

            // 3. 选中手牌后的三选一操作栏（位于手牌上方）
            var actionPanel = UIStyleHelper.CreatePanel("ActionChoiceBar", transform, UIStyleHelper.PanelBg, addOutline: true);
            var art = actionPanel.rectTransform;
            art.anchorMin = new Vector2(0.5f, 0.30f);
            art.anchorMax = new Vector2(0.5f, 0.30f);
            art.pivot = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(680f, 118f);

            _actionBarTitle = UIStyleHelper.CreateText("Title", art, "已选择手牌", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _actionBarTitle.rectTransform.anchorMin = new Vector2(0f, 0.62f);
            _actionBarTitle.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            _actionBarTitle.rectTransform.offsetMin = Vector2.zero;
            _actionBarTitle.rectTransform.offsetMax = Vector2.zero;

            var btnRow = UIStyleHelper.CreateRect("Buttons", art);
            btnRow.anchorMin = new Vector2(0.03f, 0.10f);
            btnRow.anchorMax = new Vector2(0.97f, 0.58f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var ahlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ahlg.spacing = 14f;
            ahlg.childControlWidth = true;
            ahlg.childControlHeight = true;

            _btnFaceUp = UIStyleHelper.CreateButton("BtnFaceUp", btnRow, "正面打出 · 发动技能", 20f, new Color(0.18f, 0.34f, 0.52f, 0.96f), () => _director?.OnHumanChooseFaceUp());
            _btnPreservation = UIStyleHelper.CreateButton("BtnPreservation", btnRow, "扣置 · 放入调和区", 20f, new Color(0.16f, 0.42f, 0.34f, 0.96f), () => _director?.OnHumanChoosePreservation());
            _btnDoubt = UIStyleHelper.CreateButton("BtnDoubt", btnRow, "扣置 · 怀疑他人", 20f, new Color(0.56f, 0.18f, 0.22f, 0.96f), () => _director?.OnHumanChooseDoubtMode());

            _actionBarRoot = actionPanel.gameObject;
            _actionBarRoot.SetActive(false);

            // 4. 右侧高清悬停检视卡
            var insp = UIStyleHelper.CreatePanel("CardInspectorPanel", transform, UIStyleHelper.PanelBg, addOutline: true);
            var irt = insp.rectTransform;
            irt.anchorMin = new Vector2(1f, 0.5f);
            irt.anchorMax = new Vector2(1f, 0.5f);
            irt.pivot = new Vector2(1f, 0.5f);
            irt.anchoredPosition = new Vector2(-18f, -24f);
            irt.sizeDelta = new Vector2(320f, 560f);

            var stripe = UIStyleHelper.CreatePanel("Stripe", irt, UIStyleHelper.AccentCyan, addOutline: false);
            stripe.rectTransform.anchorMin = new Vector2(0f, 1f);
            stripe.rectTransform.anchorMax = new Vector2(1f, 1f);
            stripe.rectTransform.pivot = new Vector2(0.5f, 1f);
            stripe.rectTransform.anchoredPosition = Vector2.zero;
            stripe.rectTransform.sizeDelta = new Vector2(0f, 8f);
            _inspectorFactionStripe = stripe;

            var artBox = UIStyleHelper.CreateRect("ArtBox", irt);
            artBox.anchorMin = new Vector2(0.14f, 0.44f);
            artBox.anchorMax = new Vector2(0.86f, 0.95f);
            artBox.offsetMin = Vector2.zero;
            artBox.offsetMax = Vector2.zero;
            _inspectorArt = artBox.gameObject.AddComponent<Image>();
            _inspectorArt.preserveAspect = true;

            _inspectorTitle = UIStyleHelper.CreateText("Name", irt, "", 26f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _inspectorTitle.rectTransform.anchorMin = new Vector2(0.05f, 0.36f);
            _inspectorTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.44f);
            _inspectorTitle.rectTransform.offsetMin = Vector2.zero;
            _inspectorTitle.rectTransform.offsetMax = Vector2.zero;

            _inspectorMeta = UIStyleHelper.CreateText("Meta", irt, "", 18f, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center);
            _inspectorMeta.rectTransform.anchorMin = new Vector2(0.05f, 0.30f);
            _inspectorMeta.rectTransform.anchorMax = new Vector2(0.95f, 0.36f);
            _inspectorMeta.rectTransform.offsetMin = Vector2.zero;
            _inspectorMeta.rectTransform.offsetMax = Vector2.zero;

            _inspectorAbility = UIStyleHelper.CreateText("Ability", irt, "", 18f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _inspectorAbility.rectTransform.anchorMin = new Vector2(0.07f, 0.11f);
            _inspectorAbility.rectTransform.anchorMax = new Vector2(0.93f, 0.30f);
            _inspectorAbility.rectTransform.offsetMin = Vector2.zero;
            _inspectorAbility.rectTransform.offsetMax = Vector2.zero;

            _inspectorVictory = UIStyleHelper.CreateText("Victory", irt, "", 17f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _inspectorVictory.rectTransform.anchorMin = new Vector2(0.05f, 0.02f);
            _inspectorVictory.rectTransform.anchorMax = new Vector2(0.95f, 0.11f);
            _inspectorVictory.rectTransform.offsetMin = Vector2.zero;
            _inspectorVictory.rectTransform.offsetMax = Vector2.zero;

            _inspectorRoot = insp.gameObject;
            _inspectorRoot.SetActive(false);

            // 5. 居中 1 秒技能横幅播报
            var banner = UIStyleHelper.CreatePanel("SkillBanner", transform, new Color(0.05f, 0.07f, 0.12f, 0.95f), addOutline: true);
            var brt = banner.rectTransform;
            brt.anchorMin = new Vector2(0.18f, 0.46f);
            brt.anchorMax = new Vector2(0.82f, 0.58f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            _skillBannerText = UIStyleHelper.CreateText("BannerTxt", brt, "", 28f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            UIStyleHelper.StretchFull(_skillBannerText.rectTransform, 24f, 10f);
            _skillBannerRoot = banner.gameObject;
            _skillBannerRoot.SetActive(false);

            // 6. 顶部下方引导提示条（Toast）
            var toast = UIStyleHelper.CreatePanel("ToastBar", transform, new Color(0.07f, 0.12f, 0.19f, 0.90f), addOutline: true);
            var trt = toast.rectTransform;
            trt.anchorMin = new Vector2(0.22f, 0.845f);
            trt.anchorMax = new Vector2(0.78f, 0.895f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            _toastText = UIStyleHelper.CreateText("ToastTxt", trt, "", 20f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            UIStyleHelper.StretchFull(_toastText.rectTransform, 14f, 4f);
            _toastRoot = toast.gameObject;
            _toastRoot.SetActive(false);

            // 7. 终局演出一键跳过按钮
            var skipBtn = UIStyleHelper.CreateButton("SkipEndgameBtn", transform, "跳过翻牌动画 ▶", 20f, new Color(0.45f, 0.35f, 0.18f, 0.95f), () => _director?.RequestSkipEndgameAnimation());
            var srt = skipBtn.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(1f, 0f);
            srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-24f, 24f);
            srt.sizeDelta = new Vector2(220f, 54f);
            _skipEndgameBtnRoot = skipBtn.gameObject;
            _skipEndgameBtnRoot.SetActive(false);

            // 8. 一页式规则与优先度速查弹窗
            BuildQuickRulesOverlay();
        }

        private void BuildQuickRulesOverlay()
        {
            var bg = UIStyleHelper.CreatePanel("QuickRulesOverlay", transform, new Color(0.01f, 0.02f, 0.04f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _quickRulesOverlay = bg.gameObject;

            var win = UIStyleHelper.CreatePanel("RulesWindow", bg.transform, UIStyleHelper.PanelBg, addOutline: true).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(980f, 640f);

            var title = UIStyleHelper.CreateText("Title", win, "《冰冷的她醒来之前》一页式规则速查（4 人局）", 30f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            title.rectTransform.anchorMin = new Vector2(0.05f, 0.88f);
            title.rectTransform.anchorMax = new Vector2(0.95f, 0.96f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            string rulesText =
                "<b><color=#5CC2D8>【核心目标】</color></b>\n" +
                "• 开局每人 4 张手牌，持有<b>【学生会长】</b>者先手；<b>最终留在手中的最后 1 张底牌</b>决定你的真实身份！\n" +
                "• 每回合选择 1 张非【犯人】手牌三选一：<b>正面发动技能</b> / <b>扣置入调和区</b> / <b>扣置给他人当怀疑牌</b>。\n" +
                "• 当全员手牌均仅剩 1 张时立刻终局结算。\n\n" +
                "<b><color=#5CC2D8>【终局双指标】</color></b>\n" +
                "• <b>调和成功</b>：中央调和区卡牌点数之和 <b>≥ 6</b>（< 6 则为调和失败）。\n" +
                "• <b>被监禁</b>：面前怀疑牌点数之和<b>唯一最高且 > 0</b> 的玩家被监禁（平票或全 ≤ 0 则无人被监禁）。\n\n" +
                "<b><color=#C8A96E>【胜负优先顺序（1 → 5，命中高优先级即停止）】</color></b>\n" +
                "  <b>优先 1 · 外星人 (-1)</b>：自己被监禁即独胜。\n" +
                "  <b>优先 2 · 感染者 (0)</b>：调和失败即独胜。\n" +
                "  <b>优先 3 · 犯人 (0) & 共犯 (0)</b>：犯人未被监禁则犯人（及共犯）胜。\n" +
                "  <b>优先 4 · 学生阵营 (1~3)</b>：调和成功则所有学生共同获胜。\n" +
                "  <b>优先 5 · 归宅部 (0)</b>：上述 1~4 均无人获胜则独胜。\n\n" +
                "<color=#A6B0C2>提示：悬停任意牌可右侧放大检视；已查验过的暗牌自动在牌背标注“已知”；按 F2 可开启答辩演示透视视角。</color>";

            var body = UIStyleHelper.CreateText("Body", win, rulesText, 21f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            body.rectTransform.anchorMin = new Vector2(0.06f, 0.16f);
            body.rectTransform.anchorMax = new Vector2(0.94f, 0.85f);
            body.rectTransform.offsetMin = Vector2.zero;
            body.rectTransform.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreateButton("CloseRulesBtn", win, "我知道了", 22f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _quickRulesOverlay.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.04f);
            crt.anchorMax = new Vector2(0.5f, 0.04f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(220f, 52f);

            _quickRulesOverlay.SetActive(false);
        }

        public void RefreshState(GameState state)
        {
            if (state == null) return;
            var currentSeat = state.Players[state.CurrentTurnPlayerId];
            _turnStatusText.text = state.Phase == GamePhase.Endgame
                ? "终局揭示阶段"
                : $"第 {state.TurnCount + 1} 回合 · {currentSeat.SeatName} 行动";

            _preservationCounterText.text = $"中央调和区：{state.PreservationZone.Count} 张（达标需 ≥ {state.PreservationThreshold} 点）";

            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var seat = state.Players[p];
                bool isTurn = state.Phase == GamePhase.InProgress && state.CurrentTurnPlayerId == p;
                string mark = isTurn ? "<color=#F2C96B>▶ </color>" : "";
                if (p == 0)
                {
                    _seatStatusTexts[p].text = $"{mark}<b>你</b> · 手牌 {seat.Hand.Count} | 正面 {seat.FaceUpCards.Count} | 怀疑 {seat.DoubtCards.Count}";
                }
                else
                {
                    _seatStatusTexts[p].text = $"{mark}<b>{seat.SeatName}</b>\n<size=15><color=#B2B8C6>手牌 {seat.Hand.Count} · 怀疑 {seat.DoubtCards.Count}</color></size>";
                }
            }
        }

        public void SetSpeedButtonState(bool fast)
        {
            if (_speedBtnLabel != null) _speedBtnLabel.text = fast ? "速度 2x" : "速度 1x";
        }

        public void SetDemoXrayState(bool active)
        {
            if (_demoBtnLabel != null) _demoBtnLabel.text = active ? "F2 透视:开" : "F2 透视:关";
        }

        public void ShowActionChoiceBar(CardType cardType, bool canPlay)
        {
            var spec = CardSpec.Get(cardType);
            _actionBarTitle.text = canPlay
                ? $"已选中【{spec.DisplayName}（点数 {spec.Value}）】— 请选择出牌方式"
                : "【犯人】无论正反面都无法被主动打出（只能靠技能交换/传递）";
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
            _inspectorMeta.text = $"手掌点数：{spec.Value}   |   优先顺序：{spec.VictoryPriority}";
            _inspectorAbility.text = $"<b>正面效果：</b>\n{spec.FullAbility}";
            _inspectorVictory.text = spec.VictoryRule;
        }

        public void ShowUnknownCardInspector(CardZone zone)
        {
            _inspectorRoot.SetActive(true);
            _inspectorArt.sprite = ResourceLoader.LoadCardBackSprite();
            _inspectorFactionStripe.color = UIStyleHelper.AccentGold;
            _inspectorTitle.text = "未知暗牌（?）";
            _inspectorMeta.text = zone == CardZone.Preservation ? "所在区域：中央调和区" : (zone == CardZone.Doubt ? "所在区域：怀疑区" : "所在区域：对手手牌");
            _inspectorAbility.text = "尚未探明该牌内容。\n可使用【图书委员】查看调和区，或【风纪委员】查看对手手牌。";
            _inspectorVictory.text = "查验后将自动标记“已知”";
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
