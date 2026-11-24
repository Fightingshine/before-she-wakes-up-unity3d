using System.Collections.Generic;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 「旧档案手账 × 防腐药剂」牌局内 HUD：
    /// 顶部中央动态防腐玻璃针筒液位槽、左上红蜡封回合档案签、右上暗黄铜胶囊工具栏、
    /// 四席圣莉莉旧学生证铭牌、选牌后三枚手绘主题印章（悬停联动 3D 桌面光圈）、
    /// 哥特丝带技能播报卷轴、右侧高清实体卡面放大镜与泛黄一页式规则档案夹。
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private TabletopDirector _director;

        // 左上红蜡封回合档案签
        private TMP_Text _turnStatusText;
        private Image _turnWaxSeal;

        // 顶部中央防腐针筒液位槽
        private Image _serumFillImage;
        private TMP_Text _preservationCounterText;
        private float _targetSerumFill;

        // 四席圣莉莉学生证铭牌
        private TMP_Text[] _seatStatusTexts = new TMP_Text[4];
        private Image[] _seatActiveSeals = new Image[4];
        private RectTransform[] _seatBadgeRects = new RectTransform[4];
        private Image[] _seatBadges = new Image[4];
        private Button[] _seatButtons = new Button[4];
        private int _activeTurnSeat = -1;
        private bool _isSelectingPlayerTarget;
        private bool _isTargetSelectionDoubtStyle;
        private readonly bool[] _selectableSeats = new bool[4];

        private TMP_Text _speedBtnLabel;
        private TMP_Text _demoBtnLabel;
        private Image _demoBtnImage;

        // 选中手牌后的三枚手绘复古印章坞
        private GameObject _actionBarRoot;
        private UIMotionJuice _actionBarJuice;
        private TMP_Text _actionBarTitle;
        private Button _btnFaceUp;
        private Button _btnPreservation;
        private Button _btnDoubt;

        // 右侧高清实体卡面检视框
        private GameObject _inspectorRoot;
        private Image _inspectorArt;
        private TMP_Text _inspectorTitle;
        private TMP_Text _inspectorMeta;
        private Image _inspectorFactionStripe;

        // 哥特暗红卷轴技能播报横幅 & 顶部引导胶囊
        private GameObject _skillBannerRoot;
        private UIMotionJuice _skillBannerJuice;
        private TMP_Text _skillBannerText;
        private GameObject _toastRoot;
        private TMP_Text _toastText;

        // 终局跳过按钮 & 泛黄规则档案夹
        private GameObject _skipEndgameBtnRoot;
        private GameObject _quickRulesOverlay;
        private UIMotionJuice _quickRulesJuice;

        private void Awake()
        {
            BuildHudUI();
        }

        public void Initialize(TabletopDirector director)
        {
            _director = director;
        }

        private void Update()
        {
            // 平滑驱动顶部针筒「牌局进度条」液位涨落（随剩余可出手牌逼近 0，液色由幽绿 → 琥珀 → 警示暗红递增紧迫感）
            if (_serumFillImage != null)
            {
                _serumFillImage.fillAmount = Mathf.Lerp(_serumFillImage.fillAmount, _targetSerumFill, Time.deltaTime * 5.5f);
                float pulse = 0.88f + Mathf.Sin(Time.time * (_targetSerumFill >= 0.82f ? 4.4f : 2.5f)) * 0.10f;
                Color baseCol;
                if (_targetSerumFill >= 0.82f)
                    baseCol = new Color(0.84f, 0.25f, 0.23f, 0.92f); // 终局将至：警示暗红
                else if (_targetSerumFill >= 0.58f)
                    baseCol = new Color(0.86f, 0.62f, 0.28f, 0.90f); // 中后期：紧张琥珀金
                else
                    baseCol = new Color(0.46f, 0.74f, 0.46f, 0.88f); // 开局/前期：防腐幽绿

                _serumFillImage.color = new Color(baseCol.r * pulse, baseCol.g * pulse, baseCol.b * pulse, baseCol.a);
            }

            // 当前行动席位的学生证铭牌轻柔放大高亮；进入选人/怀疑模式时目标铭牌按金/红脉动高亮并可直接点击
            for (int p = 0; p < 4; p++)
            {
                if (_seatBadgeRects[p] == null) continue;
                bool isTargetCandidate = _isSelectingPlayerTarget && _selectableSeats[p];
                float targetScale = isTargetCandidate
                    ? 1.06f + Mathf.Sin(Time.time * 5.0f + p) * 0.025f
                    : (p == _activeTurnSeat ? 1.055f : 1.0f);
                Vector3 desired = Vector3.one * targetScale;
                if ((_seatBadgeRects[p].localScale - desired).sqrMagnitude > 0.00001f)
                {
                    _seatBadgeRects[p].localScale = Vector3.Lerp(_seatBadgeRects[p].localScale, desired, Time.deltaTime * 10f);
                }

                if (isTargetCandidate && _seatBadges[p] != null)
                {
                    float glow = 0.85f + Mathf.Sin(Time.time * 5.0f + p) * 0.15f;
                    _seatBadges[p].color = _isTargetSelectionDoubtStyle
                        ? new Color(1.22f * glow, 0.72f * glow, 0.70f * glow, 0.99f)
                        : new Color(1.22f * glow, 1.08f * glow, 0.72f * glow, 0.99f);
                }
            }
        }

        private void BuildHudUI()
        {
            // 1. 顶部柔和暗暖渐变暗幕
            var topScrim = UIStyleHelper.CreateScrim("TopGradientScrim", transform, "ui_gradient_top", new Color(1f, 1f, 1f, 0.86f), raycastTarget: false);
            topScrim.rectTransform.anchorMin = new Vector2(0f, 1f);
            topScrim.rectTransform.anchorMax = new Vector2(1f, 1f);
            topScrim.rectTransform.pivot = new Vector2(0.5f, 1f);
            topScrim.rectTransform.anchoredPosition = Vector2.zero;
            topScrim.rectTransform.sizeDelta = new Vector2(0f, 118f);

            // 1a. 左上角「红蜡封回合档案签」（加宽至 356px 且禁折行，两位数回合也稳居单行）
            var turnTag = UIStyleHelper.CreateBrassPill("TurnTag", transform, 0.96f);
            turnTag.rectTransform.anchorMin = new Vector2(0f, 1f);
            turnTag.rectTransform.anchorMax = new Vector2(0f, 1f);
            turnTag.rectTransform.pivot = new Vector2(0f, 1f);
            turnTag.rectTransform.anchoredPosition = new Vector2(24f, -16f);
            turnTag.rectTransform.sizeDelta = new Vector2(356f, 48f);
            turnTag.raycastTarget = false;

            _turnWaxSeal = UIStyleHelper.CreateIcon("TurnWaxSeal", turnTag.transform, "ui_wax_seal");
            _turnWaxSeal.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _turnWaxSeal.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _turnWaxSeal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _turnWaxSeal.rectTransform.anchoredPosition = new Vector2(10f, 0f);
            _turnWaxSeal.rectTransform.sizeDelta = new Vector2(46f, 46f);

            _turnStatusText = UIStyleHelper.CreateText("TurnStatus", turnTag.transform, "正在准备牌局…", 18.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, bold: true, useSerif: true);
            _turnStatusText.enableWordWrapping = false;
            _turnStatusText.rectTransform.anchorMin = Vector2.zero;
            _turnStatusText.rectTransform.anchorMax = Vector2.one;
            _turnStatusText.rectTransform.offsetMin = new Vector2(44f, 2f);
            _turnStatusText.rectTransform.offsetMax = new Vector2(-16f, -2f);

            // 1b. 顶部中央标志性「复古黄铜玻璃防腐针筒」调和液位槽
            var gaugeRoot = UIStyleHelper.CreateRect("PreservationSyringeGauge", transform);
            gaugeRoot.anchorMin = new Vector2(0.5f, 1f);
            gaugeRoot.anchorMax = new Vector2(0.5f, 1f);
            gaugeRoot.pivot = new Vector2(0.5f, 1f);
            gaugeRoot.anchoredPosition = new Vector2(0f, -6f);
            gaugeRoot.sizeDelta = new Vector2(396f, 88f);

            var syringeBox = UIStyleHelper.CreateRect("SyringeVisual", gaugeRoot);
            syringeBox.anchorMin = new Vector2(0.5f, 1f);
            syringeBox.anchorMax = new Vector2(0.5f, 1f);
            syringeBox.pivot = new Vector2(0.5f, 1f);
            syringeBox.anchoredPosition = new Vector2(0f, -2f);
            syringeBox.sizeDelta = new Vector2(342f, 66f);

            // 玻璃管内暗底（严格对齐实测玻璃管坐标 x=[0.303..0.807], y=[0.24..0.76]）
            var chamberBg = UIStyleHelper.CreatePanel("ChamberBg", syringeBox, new Color(0.06f, 0.08f, 0.07f, 0.80f), addOutline: false);
            chamberBg.rectTransform.anchorMin = new Vector2(0.304f, 0.25f);
            chamberBg.rectTransform.anchorMax = new Vector2(0.806f, 0.75f);
            chamberBg.rectTransform.offsetMin = Vector2.zero;
            chamberBg.rectTransform.offsetMax = Vector2.zero;
            chamberBg.raycastTarget = false;

            // 动态发光防腐液位填充条
            var fillRt = UIStyleHelper.CreateRect("SerumFill", syringeBox);
            fillRt.anchorMin = new Vector2(0.306f, 0.27f);
            fillRt.anchorMax = new Vector2(0.804f, 0.73f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _serumFillImage = fillRt.gameObject.AddComponent<Image>();
            _serumFillImage.sprite = ResourceLoader.LoadUISprite("ui_panel_rounded", new Vector4(28, 28, 28, 28));
            _serumFillImage.type = Image.Type.Filled;
            _serumFillImage.fillMethod = Image.FillMethod.Horizontal;
            _serumFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            _serumFillImage.fillAmount = 0f;
            _serumFillImage.color = new Color(0.50f, 0.78f, 0.44f, 0.88f);
            _serumFillImage.raycastTarget = false;

            // 顶层叠加手绘玻璃黄铜针筒外壳（透明玻璃高光与刻度线自然盖在液位上）
            var syringeFrame = UIStyleHelper.CreateIcon("SyringeFrame", syringeBox, "ui_syringe_gauge", preserveAspect: false);
            UIStyleHelper.StretchFull(syringeFrame.rectTransform);

            // 针筒下方简洁复古文字铭牌（显示牌局剩余步数与调和区状态）
            var presLblPill = UIStyleHelper.CreateBrassPill("PresCaption", gaugeRoot, 0.94f);
            presLblPill.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            presLblPill.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            presLblPill.rectTransform.pivot = new Vector2(0.5f, 0f);
            presLblPill.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            presLblPill.rectTransform.sizeDelta = new Vector2(396f, 26f);
            presLblPill.raycastTarget = false;

            _preservationCounterText = UIStyleHelper.CreateText("PresCounter", presLblPill.transform, "距她醒来还剩 12 步  ·  调和区 0 张 (目标 ≥ 6 点)", 14f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: false);
            _preservationCounterText.enableWordWrapping = false;
            UIStyleHelper.StretchFull(_preservationCounterText.rectTransform, 10f, 0f);

            // 1c. 右上暗黄铜精简工具胶囊
            var toolRow = UIStyleHelper.CreateRect("TopTools", transform);
            toolRow.anchorMin = new Vector2(1f, 1f);
            toolRow.anchorMax = new Vector2(1f, 1f);
            toolRow.pivot = new Vector2(1f, 1f);
            toolRow.anchoredPosition = new Vector2(-22f, -18f);
            toolRow.sizeDelta = new Vector2(392f, 40f);

            var thlg = toolRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 8f;
            thlg.childAlignment = TextAnchor.MiddleRight;
            thlg.childControlWidth = false;
            thlg.childControlHeight = true;

            var speedBtn = UIStyleHelper.CreatePillButton("SpeedBtn", toolRow, "速度 1x", 15f, Color.white, () => _director?.ToggleFastSpeedMode());
            speedBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(84f, 38f);
            _speedBtnLabel = speedBtn.GetComponentInChildren<TMP_Text>();

            var demoBtn = UIStyleHelper.CreatePillButton("DemoBtn", toolRow, "F2 透视", 15f, Color.white, () => _director?.ToggleDemoXrayMode());
            demoBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(96f, 38f);
            _demoBtnLabel = demoBtn.GetComponentInChildren<TMP_Text>();
            _demoBtnImage = demoBtn.GetComponent<Image>();

            var rulesBtn = UIStyleHelper.CreatePillButton("RulesBtn", toolRow, "档案规则", 15f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                if (_quickRulesOverlay != null)
                {
                    bool next = !_quickRulesOverlay.activeSelf;
                    _quickRulesOverlay.SetActive(next);
                    if (next) _quickRulesJuice?.PlayPopIn(0.92f);
                }
            });
            rulesBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(94f, 38f);

            var menuBtn = UIStyleHelper.CreatePillButton("MenuBtn", toolRow, "主菜单", 15f, UIStyleHelper.ButtonAccentWine, () => _director?.ReturnToMainMenu(), useBrassStyle: false);
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(80f, 38f);

            // 2. 四席「圣莉莉旧校舍学生证」复古铭牌（零重叠、行动中自动微放大并亮起红蜡封章）
            Vector2[] seatPos =
            {
                new Vector2(0.50f, 0.032f),  // 0: 你（底部横向学生证条）
                new Vector2(0.095f, 0.805f), // 1: 林浅（左上方，彻底避开平视视角林浅脸部）
                new Vector2(0.355f, 0.858f), // 2: 苏砚（顶左旁，彻底避开苏砚本人脸部与刘海）
                new Vector2(0.905f, 0.805f)  // 3: 夏弥（右上方，彻底避开平视视角夏弥脸部）
            };
            Vector2[] seatSizes =
            {
                new Vector2(396f, 40f),
                new Vector2(188f, 66f),
                new Vector2(278f, 42f),
                new Vector2(188f, 66f)
            };

            for (int p = 0; p < 4; p++)
            {
                bool isHorizontal = (p == 0 || p == 2);
                var badge = UIStyleHelper.CreateStudentIdBadge($"SeatBadge_{p}", transform, 0.95f);
                badge.raycastTarget = false;

                var rt = badge.rectTransform;
                rt.anchorMin = seatPos[p];
                rt.anchorMax = seatPos[p];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = seatSizes[p];
                _seatBadges[p] = badge;
                _seatBadgeRects[p] = rt;

                int seatIdx = p;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = badge;
                btn.interactable = false;
                btn.onClick.AddListener(() => _director?.OnHumanClickSeatBadge(seatIdx));
                _seatButtons[p] = btn;

                var activeSeal = UIStyleHelper.CreateIcon("ActiveWaxSeal", rt, "ui_wax_seal");
                activeSeal.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                activeSeal.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                activeSeal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                activeSeal.rectTransform.anchoredPosition = new Vector2(18f, 0f);
                activeSeal.rectTransform.sizeDelta = isHorizontal ? new Vector2(24f, 24f) : new Vector2(26f, 26f);
                _seatActiveSeals[p] = activeSeal;

                _seatStatusTexts[p] = UIStyleHelper.CreateText("Txt", rt, "", isHorizontal ? 16f : 16.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, useSerif: true);
                _seatStatusTexts[p].rectTransform.anchorMin = Vector2.zero;
                _seatStatusTexts[p].rectTransform.anchorMax = Vector2.one;
                _seatStatusTexts[p].rectTransform.offsetMin = new Vector2(34f, 4f);
                _seatStatusTexts[p].rectTransform.offsetMax = new Vector2(-12f, -4f);
            }

            // 3. 选牌后的「三枚主题复古印章行动坞」（眼眸 / 药瓶 / 血手掌，悬停联动 3D 桌面区域光圈！）
            var actionPanel = UIStyleHelper.CreateSmokedPanel("ActionChoiceBar", transform, 0.97f);
            var art = actionPanel.rectTransform;
            art.anchorMin = new Vector2(0.5f, 0.445f);
            art.anchorMax = new Vector2(0.5f, 0.445f);
            art.pivot = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(632f, 166f);
            _actionBarJuice = art.gameObject.AddComponent<UIMotionJuice>();
            _actionBarJuice.HoverScale = 1f;

            _actionBarTitle = UIStyleHelper.CreateText("Title", art, "请盖下行动印章", 18f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            _actionBarTitle.rectTransform.anchorMin = new Vector2(0.04f, 0.76f);
            _actionBarTitle.rectTransform.anchorMax = new Vector2(0.96f, 0.95f);
            _actionBarTitle.rectTransform.offsetMin = Vector2.zero;
            _actionBarTitle.rectTransform.offsetMax = Vector2.zero;

            var btnRow = UIStyleHelper.CreateRect("SealButtons", art);
            btnRow.anchorMin = new Vector2(0.04f, 0.08f);
            btnRow.anchorMax = new Vector2(0.96f, 0.74f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var ahlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ahlg.spacing = 16f;
            ahlg.childAlignment = TextAnchor.MiddleCenter;
            ahlg.childControlWidth = true;
            ahlg.childControlHeight = true;

            _btnFaceUp = UIStyleHelper.CreateActionSealButton(
                "BtnFaceUp", btnRow, "ui_stamp_eye", "正面打出", "发动角色技能",
                UIStyleHelper.AccentCyan,
                () => _director?.OnHumanChooseFaceUp(),
                hovered => _director?.PreviewActionZoneHover(hovered ? 1 : 0),
                restTiltDeg: -1.6f);

            _btnPreservation = UIStyleHelper.CreateActionSealButton(
                "BtnPreservation", btnRow, "ui_stamp_vial", "注入调和区", "扣置计入调和点数",
                UIStyleHelper.AccentEmerald,
                () => _director?.OnHumanChoosePreservation(),
                hovered => _director?.PreviewActionZoneHover(hovered ? 2 : 0),
                restTiltDeg: 0f);

            _btnDoubt = UIStyleHelper.CreateActionSealButton(
                "BtnDoubt", btnRow, "ui_stamp_doubt", "盖章怀疑", "扣置指控对手",
                new Color(0.92f, 0.44f, 0.42f, 1f),
                () => _director?.OnHumanChooseDoubtMode(),
                hovered => _director?.PreviewActionZoneHover(hovered ? 3 : 0),
                restTiltDeg: 1.6f);

            _actionBarRoot = actionPanel.gameObject;
            _actionBarRoot.SetActive(false);

            // 4. 右侧高清实体卡面放大检视框（熏黑羊皮纸 + 暗铜铆钉）
            var insp = UIStyleHelper.CreateSmokedPanel("CardInspectorPanel", transform, 0.96f);
            var irt = insp.rectTransform;
            irt.anchorMin = new Vector2(1f, 0.5f);
            irt.anchorMax = new Vector2(1f, 0.5f);
            irt.pivot = new Vector2(1f, 0.5f);
            irt.anchoredPosition = new Vector2(-18f, -18f);
            irt.sizeDelta = new Vector2(394f, 654f);
            insp.raycastTarget = false;

            var stripe = UIStyleHelper.CreateTintedPill("Stripe", irt, UIStyleHelper.AccentGold);
            stripe.rectTransform.anchorMin = new Vector2(0.24f, 1f);
            stripe.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            stripe.rectTransform.pivot = new Vector2(0.5f, 1f);
            stripe.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            stripe.rectTransform.sizeDelta = new Vector2(0f, 3.5f);
            stripe.raycastTarget = false;
            _inspectorFactionStripe = stripe;

            _inspectorTitle = UIStyleHelper.CreateText("Name", irt, "", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            _inspectorTitle.rectTransform.anchorMin = new Vector2(0.05f, 0.915f);
            _inspectorTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.972f);
            _inspectorTitle.rectTransform.offsetMin = Vector2.zero;
            _inspectorTitle.rectTransform.offsetMax = Vector2.zero;

            var artBox = UIStyleHelper.CreateRect("ArtBox", irt);
            artBox.anchorMin = new Vector2(0.045f, 0.085f);
            artBox.anchorMax = new Vector2(0.955f, 0.910f);
            artBox.offsetMin = Vector2.zero;
            artBox.offsetMax = Vector2.zero;
            _inspectorArt = artBox.gameObject.AddComponent<Image>();
            _inspectorArt.preserveAspect = true;
            _inspectorArt.raycastTarget = false;

            _inspectorMeta = UIStyleHelper.CreateText("Meta", irt, "", 14.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center);
            _inspectorMeta.rectTransform.anchorMin = new Vector2(0.05f, 0.020f);
            _inspectorMeta.rectTransform.anchorMax = new Vector2(0.95f, 0.080f);
            _inspectorMeta.rectTransform.offsetMin = Vector2.zero;
            _inspectorMeta.rectTransform.offsetMax = Vector2.zero;

            _inspectorRoot = insp.gameObject;
            _inspectorRoot.SetActive(false);

            // 5. 居中哥特暗红卷轴丝带技能播报横幅
            var banner = UIStyleHelper.CreateIcon("SkillBanner", transform, "ui_ribbon_scroll", preserveAspect: false, raycastTarget: false);
            var brt = banner.rectTransform;
            brt.anchorMin = new Vector2(0.5f, 0.52f);
            brt.anchorMax = new Vector2(0.5f, 0.52f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(880f, 154f);
            _skillBannerJuice = brt.gameObject.AddComponent<UIMotionJuice>();
            _skillBannerJuice.HoverScale = 1f;

            _skillBannerText = UIStyleHelper.CreateText("BannerTxt", brt, "", 26f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true, useSerif: true);
            _skillBannerText.rectTransform.anchorMin = new Vector2(0.14f, 0.16f);
            _skillBannerText.rectTransform.anchorMax = new Vector2(0.86f, 0.84f);
            _skillBannerText.rectTransform.offsetMin = Vector2.zero;
            _skillBannerText.rectTransform.offsetMax = Vector2.zero;
            _skillBannerRoot = banner.gameObject;
            _skillBannerRoot.SetActive(false);

            // 6. 轻量暗铜悬浮引导条（位于苏砚铭牌下方，互不打架）
            var toast = UIStyleHelper.CreateBrassPill("ToastBar", transform, 0.95f);
            var trt = toast.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 0.790f);
            trt.anchorMax = new Vector2(0.5f, 0.790f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(568f, 38f);
            toast.raycastTarget = false;
            _toastText = UIStyleHelper.CreateText("ToastTxt", trt, "", 16.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, useSerif: true);
            UIStyleHelper.StretchFull(_toastText.rectTransform, 20f, 2f);
            _toastRoot = toast.gameObject;
            _toastRoot.SetActive(false);

            // 7. 终局跳过按钮
            var skipBtn = UIStyleHelper.CreatePillButton("SkipEndgameBtn", transform, "跳过揭示动画 >>", 17f, new Color(0.42f, 0.28f, 0.14f, 0.96f), () => _director?.RequestSkipEndgameAnimation(), useBrassStyle: false);
            var srt = skipBtn.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(1f, 0f);
            srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-24f, 24f);
            srt.sizeDelta = new Vector2(210f, 44f);
            _skipEndgameBtnRoot = skipBtn.gameObject;
            _skipEndgameBtnRoot.SetActive(false);

            // 8. 泛黄一页式规则档案夹
            BuildQuickRulesOverlay();
        }

        private void BuildQuickRulesOverlay()
        {
            var bg = UIStyleHelper.CreatePanel("QuickRulesOverlay", transform, new Color(0.03f, 0.022f, 0.018f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _quickRulesOverlay = bg.gameObject;

            var win = UIStyleHelper.CreateDossierPage("RulesWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(960f, 634f);
            _quickRulesJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _quickRulesJuice.HoverScale = 1f;

            var seal = UIStyleHelper.CreateIcon("RulesSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-24f, -18f);
            seal.rectTransform.sizeDelta = new Vector2(68f, 68f);

            var title = UIStyleHelper.CreateText("Title", win, "《冰冷的她醒来之前》调查守则与胜负优先链", 27f, UIStyleHelper.InkDark, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.06f, 0.88f);
            title.rectTransform.anchorMax = new Vector2(0.90f, 0.955f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var ruleLine = UIStyleHelper.CreatePanel("RulesLine", win, new Color(0.58f, 0.14f, 0.13f, 0.52f), addOutline: false);
            ruleLine.rectTransform.anchorMin = new Vector2(0.14f, 0.865f);
            ruleLine.rectTransform.anchorMax = new Vector2(0.86f, 0.869f);
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;
            ruleLine.raycastTarget = false;

            string rulesText =
                "<b><color=#94211D>【核心流程】</color></b>\n" +
                "· 开局每人 4 张手牌，持有<b>【学生会长】</b>者先手；<b>最终留在手中的最后 1 张底牌</b>决定你的真实身份！\n" +
                "· 每回合选 1 张非【犯人】手牌盖下三枚行动印章之一：<b>正面发动技能</b> / <b>注入调和区</b> / <b>盖章怀疑他人</b>。\n" +
                "· 当全员手牌均仅剩 1 张时立刻进入终局结案。\n\n" +
                "<b><color=#24506B>【终局双指标】</color></b>\n" +
                "· <b>调和成功</b>：中央调和区卡牌手掌点数之和 <b>≥ 6</b>（< 6 则为调和失败）。\n" +
                "· <b>被监禁</b>：面前怀疑牌点数之和<b>唯一最高且 > 0</b> 的玩家被监禁（平票或全 ≤ 0 则无人被监禁）。\n\n" +
                "<b><color=#94211D>【胜负优先顺序（1 → 5，命中高优先级即停止）】</color></b>\n" +
                "  <b>优先 1 · 外星人 (-1)</b>：自己被监禁即独胜。\n" +
                "  <b>优先 2 · 感染者 (0)</b>：调和失败即独胜。\n" +
                "  <b>优先 3 · 犯人 (0) & 共犯 (0)</b>：犯人未被监禁则犯人（及共犯）胜。\n" +
                "  <b>优先 4 · 学生阵营 (1~3)</b>：调和成功则所有学生共同获胜。\n" +
                "  <b>优先 5 · 归宅部 (0)</b>：上述 1~4 均无人获胜则独胜。\n\n" +
                "<color=#5C4B3B>提示：悬停任意牌可右侧放大检视；已查验暗牌自动标注「已知」；左下皮面手账本可翻阅日志；按住 Tab 键可临时俯身鸟瞰全局牌桌。</color>";

            var body = UIStyleHelper.CreateText("Body", win, rulesText, 18.5f, UIStyleHelper.InkDark, TextAlignmentOptions.TopLeft);
            body.rectTransform.anchorMin = new Vector2(0.06f, 0.155f);
            body.rectTransform.anchorMax = new Vector2(0.94f, 0.845f);
            body.rectTransform.offsetMin = Vector2.zero;
            body.rectTransform.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreatePillButton("CloseRulesBtn", win, "合上守则档案", 18f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _quickRulesOverlay.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.042f);
            crt.anchorMax = new Vector2(0.5f, 0.042f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(214f, 44f);

            _quickRulesOverlay.SetActive(false);
        }

        public void RefreshState(GameState state)
        {
            if (state == null) return;
            var currentSeat = state.Players[state.CurrentTurnPlayerId];
            bool isHumanTurn = state.Phase == GamePhase.InProgress && state.CurrentTurnPlayerId == 0;
            _activeTurnSeat = state.Phase == GamePhase.InProgress ? state.CurrentTurnPlayerId : -1;

            _turnStatusText.text = state.Phase == GamePhase.Endgame
                ? "终局结案揭示"
                : $"第 {state.TurnCount + 1} 回合  ·  {currentSeat.SeatName} 行动";
            if (_turnWaxSeal != null)
            {
                _turnWaxSeal.color = isHumanTurn ? new Color(1.12f, 1.04f, 0.96f, 1f) : new Color(0.86f, 0.80f, 0.76f, 0.95f);
            }

            // 按全员剩余可打手牌数驱动「距她醒来」牌局进度条（开局 16 张→终局 4 张底牌，共 12 步）
            int totalHandCards = 0;
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                totalHandCards += state.Players[i].Hand.Count;
            }
            int remainingSteps = Mathf.Max(0, totalHandCards - GameState.PlayerCount);
            int presCount = state.PreservationZone.Count;

            if (state.Phase == GamePhase.Endgame)
            {
                _targetSerumFill = 1f;
                _preservationCounterText.text = $"牌局终结 · 她已苏醒   |   调和区 {presCount} 张（目标 ≥ {state.PreservationThreshold} 点）";
            }
            else
            {
                _targetSerumFill = Mathf.Clamp01((12f - remainingSteps) / 12f);
                _preservationCounterText.text = $"距她醒来还剩 {remainingSteps} 步  ·  调和区 {presCount} 张 (目标 ≥ {state.PreservationThreshold} 点)";
            }

            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var seat = state.Players[p];
                bool isTurn = _activeTurnSeat == p;

                if (_seatActiveSeals[p] != null)
                {
                    _seatActiveSeals[p].color = isTurn ? Color.white : new Color(0.55f, 0.45f, 0.40f, 0.28f);
                }
                if (_seatBadges[p] != null)
                {
                    _seatBadges[p].color = isTurn
                        ? new Color(1.10f, 1.04f, 0.94f, 0.99f)
                        : new Color(0.92f, 0.90f, 0.87f, 0.86f);
                }

                string nameColor = isTurn ? "#E5C687" : "#F2E9D8";
                string doubtStr = seat.DoubtCards.Count > 0
                    ? $"<color=#E06C68>怀疑 {seat.DoubtCards.Count}</color>"
                    : "怀疑 0";

                if (p == 0)
                {
                    _seatStatusTexts[p].text = $"<b><color={nameColor}>你</color></b>   <color=#BEB29E>手牌 {seat.Hand.Count}  ·  正面 {seat.FaceUpCards.Count}  ·</color>  {doubtStr}";
                }
                else if (p == 2)
                {
                    _seatStatusTexts[p].text = $"<b><color={nameColor}>{seat.SeatName}</color></b>   <color=#BEB29E>手牌 {seat.Hand.Count} ·</color> {doubtStr}";
                }
                else
                {
                    _seatStatusTexts[p].text = $"<b><color={nameColor}>{seat.SeatName}</color></b>\n<size=14><color=#BEB29E>手牌 {seat.Hand.Count} ·</color> {doubtStr}</size>";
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
                _demoBtnImage.color = active ? new Color(1.15f, 0.96f, 1.12f, 1f) : Color.white;
            }
        }

        public void ShowActionChoiceBar(CardType cardType, bool canPlay)
        {
            var spec = CardSpec.Get(cardType);
            _actionBarTitle.text = canPlay
                ? $"已选中【{spec.DisplayName} · 手掌 {spec.Value} 点】  请盖下行动印章"
                : "【犯人】不可主动打出，仅能通过技能交换或传递";
            _btnFaceUp.interactable = canPlay;
            _btnPreservation.interactable = canPlay;
            _btnDoubt.interactable = canPlay;
            _actionBarRoot.SetActive(true);
            _actionBarJuice?.PlayPopIn(0.88f);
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
            _inspectorTitle.text = isFromMemory ? $"{spec.DisplayName}  ·  记忆中的暗牌" : spec.DisplayName;
            _inspectorMeta.text = $"手掌点数 {spec.Value}   ·   优先顺序 {spec.VictoryPriority}   ·   {spec.VictoryRule}";
        }

        public void ShowUnknownCardInspector(CardZone zone)
        {
            _inspectorRoot.SetActive(true);
            _inspectorArt.sprite = ResourceLoader.LoadCardBackSprite();
            _inspectorFactionStripe.color = UIStyleHelper.AccentGold;
            _inspectorTitle.text = "未知暗牌";
            _inspectorMeta.text = zone == CardZone.Preservation
                ? "中央调和区 · 图书委员可查验"
                : (zone == CardZone.Doubt ? "怀疑区 · 终局计入怀疑点数" : "对手手牌 · 风纪委员可查验");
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
            _skillBannerJuice?.PlayPopIn(0.84f);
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

        /// <summary>
        /// 怀疑选人模式便捷封装：激活 3 位对手学生证铭牌血红呼吸高亮。
        /// </summary>
        public void SetDoubtTargetSelectionMode(bool active)
        {
            SetPlayerTargetSelectionMode(active, active ? new[] { 1, 2, 3 } : null, isDoubtStyle: true);
        }

        /// <summary>
        /// 统一选人模式（供风纪委员/大小姐/班长/共犯的 3D 人物点选及怀疑点选复用），
        /// 同步点亮候选席位的学生证铭牌作为直观视觉联动与兜底点击入口（共犯转给自己时也可点击底部“你”铭牌）。
        /// </summary>
        public void SetPlayerTargetSelectionMode(bool active, IList<int> allowedSeats, bool isDoubtStyle)
        {
            _isSelectingPlayerTarget = active;
            _isTargetSelectionDoubtStyle = isDoubtStyle;

            for (int p = 0; p < 4; p++)
            {
                bool allowed = active && allowedSeats != null && allowedSeats.Contains(p);
                _selectableSeats[p] = allowed;

                if (_seatBadges[p] != null)
                {
                    _seatBadges[p].raycastTarget = allowed;
                    if (!allowed)
                    {
                        bool isTurn = _activeTurnSeat == p;
                        _seatBadges[p].color = isTurn
                            ? new Color(1.10f, 1.04f, 0.94f, 0.99f)
                            : new Color(0.92f, 0.90f, 0.87f, 0.86f);
                    }
                }
                if (_seatButtons[p] != null)
                {
                    _seatButtons[p].interactable = allowed;
                }
            }
        }
    }
}
