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
    /// 悬停 3D 人物浮现的复古人物档案卡（无手牌/怀疑计数冗余）、选牌后三枚手绘主题印章、
    /// 哥特丝带技能播报卷轴、右侧高清实体卡面放大镜与泛黄一页式规则档案夹。
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private TabletopDirector _director;

        // 左上红蜡封回合档案签 & 顶部基础层根节点（供复盘模式精准显隐）
        private GameObject _topScrimRoot;
        private GameObject _turnTagRoot;
        private RectTransform _turnTagRect;
        private GameObject _serumGaugeRoot;
        private RectTransform _serumGaugeRect;
        private TMP_Text _turnStatusText;
        private Image _turnWaxSeal;
        private MobileAdaptiveCanvas _mobileCanvas;
        private UiSafeInsets _safeInsets = UiSafeInsets.Zero;
        private Vector2 _canvasSize = new Vector2(MobileUiMetrics.ReferenceWidth, MobileUiMetrics.ReferenceHeight);

        // 顶部中央防腐针筒液位槽
        private Image _serumFillImage;
        private TMP_Text _preservationCounterText;
        private float _targetSerumFill;

            // 悬停 3D 人物时浮现的「人物档案」卡片（平时隐藏，零遮挡人物）
        private GameObject _studentDossierRoot;
        private RectTransform _studentDossierRect;
        private CanvasGroup _studentDossierGroup;
        private Image _dossierAccentBar;
        private TMP_Text _dossierNameText;
        private TMP_Text _dossierSubText;
        private TMP_Text _dossierBodyText;
        private TMP_Text _dossierQuoteText;
        private int _hoveredDossierSeat = -1;
        private int _displayedDossierSeat = -1;
        private int _displayedDossierWorldSeat = -1;
        private float _dossierAlpha;
        private int _activeTurnSeat = -1;

        // 仅当技能允许选择“自己”（如共犯转移怀疑牌给自己）时短暂出现的底部兜底按钮
        private GameObject _selfSelectBtnRoot;
        private RectTransform _selfSelectBtnRect;

        private TMP_Text _speedBtnLabel;
        private TMP_Text _demoBtnLabel;
        private Image _demoBtnImage;
        private TMP_Text _peekBtnLabel;
        private Image _peekBtnImage;
        private Button _peekButton;
        private RectTransform _toolRow;
        private Button _speedButton, _demoButton, _menuButton;

        // 选中手牌后的三枚手绘复古印章坞
        private GameObject _actionBarRoot;
        private RectTransform _actionBarRect;
        private UIMotionJuice _actionBarJuice;
        private TMP_Text _actionBarTitle;
        private Button _btnFaceUp;
        private Button _btnPreservation;
        private Button _btnDoubt;
        private System.Action _onFaceUpAction;
        private System.Action _onPreservationAction;
        private System.Action _onDoubtAction;
        private System.Action<int> _onPreviewZoneHover;
        private System.Action _onSelfTargetAction;

        // 右侧高清实体卡面检视框
        private GameObject _inspectorRoot;
        private RectTransform _inspectorRect;
        private Image _inspectorArt;
        private TMP_Text _inspectorTitle;
        private TMP_Text _inspectorMeta;
        private Image _inspectorFactionStripe;

        // 哥特暗红卷轴技能播报横幅 & 顶部引导胶囊
        private GameObject _skillBannerRoot;
        private UIMotionJuice _skillBannerJuice;
        private TMP_Text _skillBannerText;
        private GameObject _toastRoot;
        private RectTransform _toastRect;
        private TMP_Text _toastText;

        // 终局跳过按钮 & 规则速查档案弹窗（含游戏背景、详细规则、13角色图鉴与新手教学关）
        private GameObject _skipEndgameBtnRoot;
        private RectTransform _skipEndgameBtnRect;
        private RulesGuideModal _rulesGuideModal;

        public bool IsCardInspectorOpen => _inspectorRoot != null && _inspectorRoot.activeSelf;
        public bool IsRulesModalOpen => _rulesGuideModal != null && _rulesGuideModal.IsOpen;

        private void Awake()
        {
            _mobileCanvas = MobileAdaptiveCanvas.EnsureOnCanvas(transform);
            if (_mobileCanvas != null)
            {
                _safeInsets = _mobileCanvas.CurrentInsets;
                _canvasSize = _mobileCanvas.CurrentCanvasSize;
            }
            BuildHudUI();
            if (_mobileCanvas != null)
            {
                _mobileCanvas.OnLayoutMetricsChanged += HandleLayoutMetricsChanged;
                HandleLayoutMetricsChanged(_mobileCanvas.CurrentInsets, _mobileCanvas.CurrentCanvasSize);
            }
        }

        private void OnDestroy()
        {
            if (_mobileCanvas != null)
            {
                _mobileCanvas.OnLayoutMetricsChanged -= HandleLayoutMetricsChanged;
            }
        }

        public bool TryConsumeBackKey()
        {
            if (_rulesGuideModal != null && _rulesGuideModal.IsOpen)
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _rulesGuideModal.Close();
                return true;
            }
            if (_inspectorRoot != null && _inspectorRoot.activeSelf)
            {
                HideCardInspector();
                return true;
            }
            if (_hoveredDossierSeat >= 1 || (_studentDossierRoot != null && _studentDossierRoot.activeSelf))
            {
                HideStudentDossier();
                return true;
            }
            return false;
        }

        public void SetTouchPeekState(bool active)
        {
            if (_peekBtnLabel != null)
            {
                _peekBtnLabel.text = active ? "俯瞰:开" : "俯瞰";
                _peekBtnLabel.color = active ? UIStyleHelper.AccentGold : UIStyleHelper.TextPrimary;
            }
            if (_peekBtnImage != null)
            {
                _peekBtnImage.color = active ? new Color(1.16f, 1.04f, 0.84f, 1f) : Color.white;
            }
        }

        private void OnClickToggleTouchPeek()
        {
            if (_director != null)
            {
                _director.ToggleTouchPeek();
                return;
            }
            var atmo = FindObjectOfType<TableAtmosphereController>();
            if (atmo != null)
            {
                AudioManager.EnsureInstance().PlayUiClick();
                atmo.ToggleTouchPeek();
                SetTouchPeekState(atmo.IsTouchPeekActive);
            }
        }

        private void HandleLayoutMetricsChanged(UiSafeInsets insets, Vector2 canvasSize)
        {
            _safeInsets = insets;
            _canvasSize = canvasSize;

            float padL = UIStyleHelper.IsMobile ? insets.Left + 18f : 24f;
            float padR = UIStyleHelper.IsMobile ? insets.Right + 16f : 22f;
            float padT = UIStyleHelper.IsMobile ? insets.Top : 0f;
            float padB = UIStyleHelper.IsMobile ? insets.Bottom : 0f;

            if (_turnTagRect != null)
                _turnTagRect.anchoredPosition = new Vector2(padL, -UIStyleHelper.Pick(16f, 12f, 14f) - padT);
            if (_serumGaugeRect != null)
                _serumGaugeRect.anchoredPosition = new Vector2(0f, -UIStyleHelper.Pick(6f, 4f, 5f) - padT);
            if (_toolRow != null)
                _toolRow.anchoredPosition = new Vector2(-padR, -UIStyleHelper.Pick(18f, 12f, 15f) - padT);
            if (_toastRect != null)
                _toastRect.anchoredPosition = new Vector2(0f, -padT * 0.7f);
            if (_inspectorRect != null)
                _inspectorRect.anchoredPosition = new Vector2(-padR, UIStyleHelper.Pick(-18f, -24f, -20f));
            if (_skipEndgameBtnRect != null)
                _skipEndgameBtnRect.anchoredPosition = new Vector2(-padR - 4f, UIStyleHelper.Pick(24f, 20f, 22f) + padB);
            if (_selfSelectBtnRect != null)
                _selfSelectBtnRect.anchoredPosition = new Vector2(0f, padB * 0.8f);

            UpdateActionBarHorizontalShift();
        }

        private void UpdateActionBarHorizontalShift()
        {
            if (_actionBarRect == null) return;
            if (!UIStyleHelper.IsMobile || _inspectorRoot == null || !_inspectorRoot.activeSelf || _inspectorRect == null)
            {
                _actionBarRect.anchoredPosition = Vector2.zero;
                return;
            }

            float halfCanvasW = _canvasSize.x * 0.5f;
            float inspLeftX = halfCanvasW - (_safeInsets.Right + 16f) - _inspectorRect.sizeDelta.x;
            float barHalfW = _actionBarRect.sizeDelta.x * 0.5f;
            float maxCenterX = inspLeftX - 24f - barHalfW;
            float targetX = maxCenterX < 0f ? Mathf.Max(-halfCanvasW + _safeInsets.Left + barHalfW + 16f, maxCenterX) : 0f;
            _actionBarRect.anchoredPosition = new Vector2(targetX, 0f);
        }

        public void Initialize(TabletopDirector director)
        {
            _director = director;
        }

        public void OpenRulesGuide(int defaultTab = RulesGuideModal.TabBackground)
        {
            _rulesGuideModal?.Open(defaultTab);
        }

        public void InitializeLan(
            UnityEngine.Events.UnityAction openJournal,
            UnityEngine.Events.UnityAction returnToRoom,
            System.Action onFaceUp = null,
            System.Action onPreservation = null,
            System.Action onDoubt = null,
            System.Action<int> onPreviewZoneHover = null,
            System.Action onSelfTarget = null)
        {
            _onFaceUpAction = onFaceUp;
            _onPreservationAction = onPreservation;
            _onDoubtAction = onDoubt;
            _onPreviewZoneHover = onPreviewZoneHover;
            _onSelfTargetAction = onSelfTarget;
            _speedButton.gameObject.SetActive(false);
            _demoButton.gameObject.SetActive(false);
            _turnStatusText.overflowMode = TextOverflowModes.Ellipsis;
            float toolH = UIStyleHelper.Pick(38f, 56f, 48f);
            var journal = UIStyleHelper.CreatePillButton("LanJournalBtn", _toolRow, UIStyleHelper.IsMobile ? "手账" : "私密手账", 15f, Color.white, openJournal);
            journal.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(96f, 108f, 104f), toolH);
            journal.transform.SetSiblingIndex(_menuButton.transform.GetSiblingIndex());
            _menuButton.onClick.RemoveAllListeners();
            _menuButton.onClick.AddListener(returnToRoom);
            _rulesGuideModal?.SetTutorialLaunchAllowed(false, "当前正在局域网联机牌局中，请先返回房间或主菜单后再体验新手教学关。");
            _menuButton.GetComponentInChildren<TMP_Text>().text = UIStyleHelper.IsMobile ? "房间" : "返回房间";
            _menuButton.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(96f, 108f, 104f), toolH);
            RefreshLanProgress(0, CardSpec.OfficialFourPlayerPreservationThreshold, CardSpec.OfficialFourPlayerDeckSize, false);
        }

        public void RefreshLanStatus(string status, bool canAct)
        {
            _turnStatusText.SetText(status);
            _turnWaxSeal.color = canAct ? Color.white : new Color(0.86f, 0.80f, 0.76f, 0.95f);
        }

        public void RefreshLanProgress(int preservationCount, int threshold, int handCount, bool ended, int seatCount = GameState.DefaultPlayerCount)
        {
            int resolvedSeats = MatchRulePreset.IsSupported(seatCount) ? seatCount : GameState.DefaultPlayerCount;
            int deckSize = MatchRulePreset.ForPlayerCount(resolvedSeats).DeckSize;
            int remaining = Mathf.Max(0, handCount - resolvedSeats);
            int total = Mathf.Max(1, deckSize - resolvedSeats);
            _targetSerumFill = ended ? 1f : Mathf.Clamp01((total - remaining) / (float)total);
            _preservationCounterText.text = ended
                ? $"牌局终结 · 调和区 {preservationCount} 张（目标 ≥ {threshold} 点）"
                : $"剩余 {remaining} 步 · 调和区 {preservationCount} 张（目标 ≥ {threshold} 点）";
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

            // 平滑淡入淡出并跟随悬停 3D 人物锚定「人物档案」卡（绝不遮挡人物面部）
            if (_studentDossierRoot != null && _studentDossierGroup != null)
            {
                float targetAlpha = _hoveredDossierSeat >= 1 ? 1f : 0f;
                _dossierAlpha = Mathf.MoveTowards(_dossierAlpha, targetAlpha, Time.deltaTime * 8.5f);
                _studentDossierGroup.alpha = _dossierAlpha;

                if (_dossierAlpha <= 0.005f)
                {
                    if (_studentDossierRoot.activeSelf) _studentDossierRoot.SetActive(false);
                }
                else
                {
                    if (!_studentDossierRoot.activeSelf) _studentDossierRoot.SetActive(true);
                    UpdateStudentDossierPosition(_displayedDossierSeat, _dossierAlpha);
                }
            }
        }

        private void BuildHudUI()
        {
            // 1. 顶部柔和暗暖渐变暗幕
            var topScrim = UIStyleHelper.CreateScrim("TopGradientScrim", transform, "ui_gradient_top", new Color(1f, 1f, 1f, 0.86f), raycastTarget: false);
            _topScrimRoot = topScrim.gameObject;
            topScrim.rectTransform.anchorMin = new Vector2(0f, 1f);
            topScrim.rectTransform.anchorMax = new Vector2(1f, 1f);
            topScrim.rectTransform.pivot = new Vector2(0.5f, 1f);
            topScrim.rectTransform.anchoredPosition = Vector2.zero;
            topScrim.rectTransform.sizeDelta = new Vector2(0f, UIStyleHelper.Pick(118f, 148f, 134f));

            // 1a. 左上角「红蜡封回合档案签」（加宽且禁折行，两位数回合与倒计时也稳居单行）
            var turnTag = UIStyleHelper.CreateBrassPill("TurnTag", transform, 0.96f);
            _turnTagRoot = turnTag.gameObject;
            _turnTagRect = turnTag.rectTransform;
            turnTag.rectTransform.anchorMin = new Vector2(0f, 1f);
            turnTag.rectTransform.anchorMax = new Vector2(0f, 1f);
            turnTag.rectTransform.pivot = new Vector2(0f, 1f);
            turnTag.rectTransform.anchoredPosition = new Vector2(24f, -16f);
            turnTag.rectTransform.sizeDelta = new Vector2(UIStyleHelper.Pick(412f, 510f, 464f), UIStyleHelper.Pick(48f, 64f, 56f));
            turnTag.raycastTarget = false;

            _turnWaxSeal = UIStyleHelper.CreateIcon("TurnWaxSeal", turnTag.transform, "ui_wax_seal");
            _turnWaxSeal.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _turnWaxSeal.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _turnWaxSeal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _turnWaxSeal.rectTransform.anchoredPosition = new Vector2(UIStyleHelper.Pick(10f, 16f, 14f), 0f);
            float waxSz = UIStyleHelper.Pick(46f, 58f, 52f);
            _turnWaxSeal.rectTransform.sizeDelta = new Vector2(waxSz, waxSz);

            _turnStatusText = UIStyleHelper.CreateText("TurnStatus", turnTag.transform, "正在准备牌局…", 18.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, bold: true, useSerif: true);
            _turnStatusText.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_turnStatusText, 14f, 18.5f);
            _turnStatusText.overflowMode = TextOverflowModes.Ellipsis;
            _turnStatusText.rectTransform.anchorMin = Vector2.zero;
            _turnStatusText.rectTransform.anchorMax = Vector2.one;
            _turnStatusText.rectTransform.offsetMin = new Vector2(UIStyleHelper.Pick(44f, 54f, 48f), 2f);
            _turnStatusText.rectTransform.offsetMax = new Vector2(-16f, -2f);

            // 1b. 顶部中央标志性「复古黄铜玻璃防腐针筒」调和液位槽
            var gaugeRoot = UIStyleHelper.CreateRect("PreservationSyringeGauge", transform);
            _serumGaugeRoot = gaugeRoot.gameObject;
            _serumGaugeRect = gaugeRoot;
            gaugeRoot.anchorMin = new Vector2(0.5f, 1f);
            gaugeRoot.anchorMax = new Vector2(0.5f, 1f);
            gaugeRoot.pivot = new Vector2(0.5f, 1f);
            gaugeRoot.anchoredPosition = new Vector2(0f, -6f);
            float gaugeW = UIStyleHelper.Pick(396f, 560f, 480f);
            float gaugeH = UIStyleHelper.Pick(88f, 114f, 102f);
            gaugeRoot.sizeDelta = new Vector2(gaugeW, gaugeH);

            var syringeBox = UIStyleHelper.CreateRect("SyringeVisual", gaugeRoot);
            syringeBox.anchorMin = new Vector2(0.5f, 1f);
            syringeBox.anchorMax = new Vector2(0.5f, 1f);
            syringeBox.pivot = new Vector2(0.5f, 1f);
            syringeBox.anchoredPosition = new Vector2(0f, -2f);
            syringeBox.sizeDelta = new Vector2(UIStyleHelper.Pick(342f, 416f, 380f), UIStyleHelper.Pick(66f, 72f, 68f));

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
            presLblPill.rectTransform.sizeDelta = new Vector2(gaugeW, UIStyleHelper.Pick(26f, 42f, 34f));
            presLblPill.raycastTarget = false;

            _preservationCounterText = UIStyleHelper.CreateText("PresCounter", presLblPill.transform, "距她醒来还剩 12 步  ·  调和区 0 张 (目标 ≥ 6 点)", 14f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: UIStyleHelper.IsMobile);
            _preservationCounterText.enableWordWrapping = false;
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_preservationCounterText, 11.5f, 14f);
            UIStyleHelper.StretchFull(_preservationCounterText.rectTransform, 14f, 0f);

            // 1c. 右上暗黄铜精简工具胶囊
            float toolH = UIStyleHelper.Pick(38f, 56f, 48f);
            var toolRow = UIStyleHelper.CreateRect("TopTools", transform);
            _toolRow = toolRow;
            toolRow.anchorMin = new Vector2(1f, 1f);
            toolRow.anchorMax = new Vector2(1f, 1f);
            toolRow.pivot = new Vector2(1f, 1f);
            toolRow.anchoredPosition = new Vector2(-22f, -18f);
            toolRow.sizeDelta = new Vector2(UIStyleHelper.Pick(392f, 512f, 470f), toolH + 2f);

            var thlg = toolRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = UIStyleHelper.Pick(8f, 10f, 9f);
            thlg.childAlignment = TextAnchor.MiddleRight;
            thlg.childControlWidth = false;
            thlg.childControlHeight = true;

            if (UIStyleHelper.IsMobile)
            {
                _peekButton = UIStyleHelper.CreatePillButton("PeekBtn", toolRow, "俯瞰", 14.5f, Color.white, OnClickToggleTouchPeek);
                _peekButton.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(84f, 88f, 86f), toolH);
                _peekBtnLabel = _peekButton.GetComponentInChildren<TMP_Text>();
                _peekBtnImage = _peekButton.GetComponent<Image>();
            }

            var speedBtn = UIStyleHelper.CreatePillButton("SpeedBtn", toolRow, UIStyleHelper.IsMobile ? "1x速" : "速度 1x", 15f, Color.white, () => _director?.ToggleFastSpeedMode());
            _speedButton = speedBtn;
            speedBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(84f, 92f, 88f), toolH);
            _speedBtnLabel = speedBtn.GetComponentInChildren<TMP_Text>();

            var demoBtn = UIStyleHelper.CreatePillButton("DemoBtn", toolRow, UIStyleHelper.IsMobile ? "透视" : "F2 透视", 15f, Color.white, () => _director?.ToggleDemoXrayMode());
            _demoButton = demoBtn;
            demoBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(96f, 96f, 96f), toolH);
            _demoBtnLabel = demoBtn.GetComponentInChildren<TMP_Text>();
            _demoBtnImage = demoBtn.GetComponent<Image>();

            var rulesBtn = UIStyleHelper.CreatePillButton("RulesBtn", toolRow, UIStyleHelper.IsMobile ? "规则" : "档案规则", 15f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _rulesGuideModal?.Toggle(RulesGuideModal.TabBackground);
            });
            rulesBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(94f, 92f, 94f), toolH);

            var menuBtn = UIStyleHelper.CreatePillButton("MenuBtn", toolRow, UIStyleHelper.IsMobile ? "菜单" : "主菜单", 15f, UIStyleHelper.ButtonAccentWine, () => _director?.ReturnToMainMenu(), useBrassStyle: false);
            _menuButton = menuBtn;
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(80f, 92f, 88f), toolH);

            // 2. 移除不搭的常驻名牌，改为「悬停/点击 3D 人物浮现的人物档案卡」+ 共犯选自己时的临时底部胶囊
            BuildStudentDossierCard();

            var selfBtn = UIStyleHelper.CreatePillButton("SelectSelfTargetBtn", transform, "选择自己（移至我面前）", 17f, new Color(0.46f, 0.34f, 0.14f, 0.96f), () =>
            {
                if (_onSelfTargetAction != null) _onSelfTargetAction.Invoke();
                else _director?.OnHumanClickSelfTarget();
            }, useBrassStyle: false);
            var selfRt = selfBtn.GetComponent<RectTransform>();
            _selfSelectBtnRect = selfRt;
            selfRt.anchorMin = new Vector2(0.5f, 0.055f);
            selfRt.anchorMax = new Vector2(0.5f, 0.055f);
            selfRt.pivot = new Vector2(0.5f, 0.5f);
            selfRt.sizeDelta = new Vector2(UIStyleHelper.Pick(276f, 386f, 330f), UIStyleHelper.Pick(44f, 68f, 56f));
            _selfSelectBtnRoot = selfBtn.gameObject;
            _selfSelectBtnRoot.SetActive(false);

            // 3. 选牌后的「三枚主题复古印章行动坞」（眼眸 / 药瓶 / 血手掌，悬停联动 3D 桌面区域光圈！）
            var actionPanel = UIStyleHelper.CreateSmokedPanel("ActionChoiceBar", transform, 0.97f);
            var art = actionPanel.rectTransform;
            _actionBarRect = art;
            art.anchorMin = new Vector2(0.5f, UIStyleHelper.Pick(0.445f, 0.460f, 0.452f));
            art.anchorMax = new Vector2(0.5f, UIStyleHelper.Pick(0.445f, 0.460f, 0.452f));
            art.pivot = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(UIStyleHelper.Pick(632f, 820f, 728f), UIStyleHelper.Pick(166f, 238f, 202f));
            _actionBarJuice = art.gameObject.AddComponent<UIMotionJuice>();
            _actionBarJuice.HoverScale = 1f;

            _actionBarTitle = UIStyleHelper.CreateText("Title", art, "请盖下行动印章", 18f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile)
            {
                _actionBarTitle.enableWordWrapping = false;
                UIStyleHelper.ApplyAutoSize(_actionBarTitle, 14f, 18f);
            }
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
            ahlg.spacing = UIStyleHelper.Pick(16f, 18f, 16f);
            ahlg.childAlignment = TextAnchor.MiddleCenter;
            ahlg.childControlWidth = true;
            ahlg.childControlHeight = true;

            _btnFaceUp = UIStyleHelper.CreateActionSealButton(
                "BtnFaceUp", btnRow, "ui_stamp_eye", "正面打出", "发动角色技能",
                UIStyleHelper.AccentCyan,
                () => { if (_onFaceUpAction != null) _onFaceUpAction.Invoke(); else _director?.OnHumanChooseFaceUp(); },
                hovered => { if (_onPreviewZoneHover != null) _onPreviewZoneHover.Invoke(hovered ? 1 : 0); else _director?.PreviewActionZoneHover(hovered ? 1 : 0); },
                restTiltDeg: -1.6f);

            _btnPreservation = UIStyleHelper.CreateActionSealButton(
                "BtnPreservation", btnRow, "ui_stamp_vial", "注入调和区", "扣置计入调和点数",
                UIStyleHelper.AccentEmerald,
                () => { if (_onPreservationAction != null) _onPreservationAction.Invoke(); else _director?.OnHumanChoosePreservation(); },
                hovered => { if (_onPreviewZoneHover != null) _onPreviewZoneHover.Invoke(hovered ? 2 : 0); else _director?.PreviewActionZoneHover(hovered ? 2 : 0); },
                restTiltDeg: 0f);

            _btnDoubt = UIStyleHelper.CreateActionSealButton(
                "BtnDoubt", btnRow, "ui_stamp_doubt", "盖章怀疑", "扣置指控对手",
                new Color(0.92f, 0.44f, 0.42f, 1f),
                () => { if (_onDoubtAction != null) _onDoubtAction.Invoke(); else _director?.OnHumanChooseDoubtMode(); },
                hovered => { if (_onPreviewZoneHover != null) _onPreviewZoneHover.Invoke(hovered ? 3 : 0); else _director?.PreviewActionZoneHover(hovered ? 3 : 0); },
                restTiltDeg: 1.6f);

            _actionBarRoot = actionPanel.gameObject;
            _actionBarRoot.SetActive(false);

            // 4. 右侧高清实体卡面放大检视框（熏黑羊皮纸 + 暗铜铆钉）
            var insp = UIStyleHelper.CreateSmokedPanel("CardInspectorPanel", transform, 0.96f);
            var irt = insp.rectTransform;
            _inspectorRect = irt;
            irt.anchorMin = new Vector2(1f, 0.5f);
            irt.anchorMax = new Vector2(1f, 0.5f);
            irt.pivot = new Vector2(1f, 0.5f);
            irt.anchoredPosition = new Vector2(-18f, -18f);
            irt.sizeDelta = new Vector2(UIStyleHelper.Pick(394f, 436f, 416f), UIStyleHelper.Pick(654f, 720f, 688f));
            insp.raycastTarget = UIStyleHelper.IsMobile;

            var stripe = UIStyleHelper.CreateTintedPill("Stripe", irt, UIStyleHelper.AccentGold);
            stripe.rectTransform.anchorMin = new Vector2(0.24f, 1f);
            stripe.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            stripe.rectTransform.pivot = new Vector2(0.5f, 1f);
            stripe.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            stripe.rectTransform.sizeDelta = new Vector2(0f, 3.5f);
            stripe.raycastTarget = false;
            _inspectorFactionStripe = stripe;

            _inspectorTitle = UIStyleHelper.CreateText("Name", irt, "", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile)
            {
                _inspectorTitle.enableWordWrapping = false;
                UIStyleHelper.ApplyAutoSize(_inspectorTitle, 15f, 20f);
            }
            _inspectorTitle.rectTransform.anchorMin = new Vector2(0.05f, 0.910f);
            _inspectorTitle.rectTransform.anchorMax = new Vector2(UIStyleHelper.IsMobile ? 0.85f : 0.95f, 0.974f);
            _inspectorTitle.rectTransform.offsetMin = Vector2.zero;
            _inspectorTitle.rectTransform.offsetMax = Vector2.zero;

            if (UIStyleHelper.IsMobile)
            {
                var closeInspBtn = UIStyleHelper.CreatePillButton("CloseInspectorBtn", irt, "×", 22f, UIStyleHelper.ButtonAccentWine, () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    HideCardInspector();
                }, useBrassStyle: false);
                var cirt = closeInspBtn.GetComponent<RectTransform>();
                cirt.anchorMin = new Vector2(1f, 1f);
                cirt.anchorMax = new Vector2(1f, 1f);
                cirt.pivot = new Vector2(1f, 1f);
                cirt.anchoredPosition = new Vector2(-10f, -10f);
                cirt.sizeDelta = new Vector2(54f, 54f);
            }

            var artBox = UIStyleHelper.CreateRect("ArtBox", irt);
            artBox.anchorMin = new Vector2(0.045f, UIStyleHelper.IsMobile ? 0.132f : 0.085f);
            artBox.anchorMax = new Vector2(0.955f, 0.905f);
            artBox.offsetMin = Vector2.zero;
            artBox.offsetMax = Vector2.zero;
            _inspectorArt = artBox.gameObject.AddComponent<Image>();
            _inspectorArt.preserveAspect = true;
            _inspectorArt.raycastTarget = false;

            _inspectorMeta = UIStyleHelper.CreateText("Meta", irt, "", 14.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_inspectorMeta, 12f, 14.5f);
            _inspectorMeta.rectTransform.anchorMin = new Vector2(0.05f, 0.018f);
            _inspectorMeta.rectTransform.anchorMax = new Vector2(0.95f, UIStyleHelper.IsMobile ? 0.128f : 0.080f);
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
            brt.sizeDelta = new Vector2(UIStyleHelper.Pick(880f, 1040f, 960f), UIStyleHelper.Pick(154f, 184f, 168f));
            _skillBannerJuice = brt.gameObject.AddComponent<UIMotionJuice>();
            _skillBannerJuice.HoverScale = 1f;

            _skillBannerText = UIStyleHelper.CreateText("BannerTxt", brt, "", 26f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_skillBannerText, 19f, 26f);
            _skillBannerText.rectTransform.anchorMin = new Vector2(0.14f, 0.16f);
            _skillBannerText.rectTransform.anchorMax = new Vector2(0.86f, 0.84f);
            _skillBannerText.rectTransform.offsetMin = Vector2.zero;
            _skillBannerText.rectTransform.offsetMax = Vector2.zero;
            _skillBannerRoot = banner.gameObject;
            _skillBannerRoot.SetActive(false);

            // 6. 轻量暗铜悬浮引导条（居于针筒下方，干净留白不遮挡人物）
            var toast = UIStyleHelper.CreateBrassPill("ToastBar", transform, 0.95f);
            var trt = toast.rectTransform;
            _toastRect = trt;
            trt.anchorMin = new Vector2(0.5f, UIStyleHelper.Pick(0.835f, 0.816f, 0.824f));
            trt.anchorMax = new Vector2(0.5f, UIStyleHelper.Pick(0.835f, 0.816f, 0.824f));
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(UIStyleHelper.Pick(568f, 780f, 676f), UIStyleHelper.Pick(38f, 56f, 48f));
            toast.raycastTarget = false;
            _toastText = UIStyleHelper.CreateText("ToastTxt", trt, "", 16.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: UIStyleHelper.IsMobile, useSerif: true);
            if (UIStyleHelper.IsMobile)
            {
                _toastText.enableWordWrapping = false;
                UIStyleHelper.ApplyAutoSize(_toastText, 13f, 16.5f);
            }
            UIStyleHelper.StretchFull(_toastText.rectTransform, 22f, 2f);
            _toastRoot = toast.gameObject;
            _toastRoot.SetActive(false);

            // 7. 终局跳过按钮
            var skipBtn = UIStyleHelper.CreatePillButton("SkipEndgameBtn", transform, "跳过揭示动画 >>", 17f, new Color(0.42f, 0.28f, 0.14f, 0.96f), () => _director?.RequestSkipEndgameAnimation(), useBrassStyle: false);
            var srt = skipBtn.GetComponent<RectTransform>();
            _skipEndgameBtnRect = srt;
            srt.anchorMin = new Vector2(1f, 0f);
            srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-24f, 24f);
            srt.sizeDelta = new Vector2(UIStyleHelper.Pick(210f, 300f, 256f), UIStyleHelper.Pick(44f, 66f, 56f));
            _skipEndgameBtnRoot = skipBtn.gameObject;
            _skipEndgameBtnRoot.SetActive(false);

            // 8. 泛黄一页式规则档案夹
            BuildQuickRulesOverlay();
        }

        private void BuildQuickRulesOverlay()
        {
            _rulesGuideModal = RulesGuideModal.Create(
                transform,
                allowTutorialLaunch: true,
                onLaunchTutorial: () =>
                {
                    if (_director != null && _director.Engine != null) _director.Engine.Cancel();
                    TutorialMatchContext.LaunchTutorialMatch();
                });
        }

        private void BuildStudentDossierCard()
        {
            var panel = UIStyleHelper.CreateSmokedPanel("StudentDossierCard", transform, 0.94f);
            panel.raycastTarget = false;

            _studentDossierRoot = panel.gameObject;
            _studentDossierRect = panel.rectTransform;
            _studentDossierRect.anchorMin = new Vector2(0.5f, 0.5f);
            _studentDossierRect.anchorMax = new Vector2(0.5f, 0.5f);
            _studentDossierRect.pivot = new Vector2(0.5f, 0.5f);
            _studentDossierRect.sizeDelta = new Vector2(UIStyleHelper.Pick(368f, 560f, 464f), UIStyleHelper.Pick(236f, 366f, 302f));

            _studentDossierGroup = _studentDossierRoot.AddComponent<CanvasGroup>();
            _studentDossierGroup.alpha = 0f;
            _studentDossierGroup.blocksRaycasts = false;
            _studentDossierGroup.interactable = false;

            // 左侧细长角色主题色条
            _dossierAccentBar = UIStyleHelper.CreatePanel("AccentBar", _studentDossierRect, UIStyleHelper.AccentGold, addOutline: false);
            _dossierAccentBar.raycastTarget = false;
            _dossierAccentBar.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            _dossierAccentBar.rectTransform.anchorMax = new Vector2(0f, 0.92f);
            _dossierAccentBar.rectTransform.pivot = new Vector2(0f, 0.5f);
            _dossierAccentBar.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            _dossierAccentBar.rectTransform.sizeDelta = new Vector2(4f, 0f);

            // 右上角精致火漆小印
            var seal = UIStyleHelper.CreateIcon("DossierSeal", _studentDossierRect, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-14f, -12f);
            float dSeal = UIStyleHelper.Pick(34f, 46f, 40f);
            seal.rectTransform.sizeDelta = new Vector2(dSeal, dSeal);
            seal.color = new Color(1f, 1f, 1f, 0.84f);

            float nameBot = UIStyleHelper.Pick(-44f, -62f, -54f);
            float subBot = UIStyleHelper.Pick(-66f, -94f, -80f);
            float divTop = UIStyleHelper.Pick(-71f, -100f, -86f);
            float divBot = divTop - 3f;
            float bodyTop = divBot - 6f;
            float quoteTop = UIStyleHelper.Pick(40f, 60f, 50f);

            // 姓名 + 档案编号与校内身份标签
            _dossierNameText = UIStyleHelper.CreateText("DossierName", _studentDossierRect, "", 22f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, bold: true, useSerif: true);
            _dossierNameText.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_dossierNameText, 15f, 22f);
            _dossierNameText.overflowMode = TextOverflowModes.Ellipsis;
            _dossierNameText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _dossierNameText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _dossierNameText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _dossierNameText.rectTransform.offsetMin = new Vector2(26f, nameBot);
            _dossierNameText.rectTransform.offsetMax = new Vector2(-dSeal - 18f, -12f);

            // 旧校舍身份副标题
            _dossierSubText = UIStyleHelper.CreateText("DossierSub", _studentDossierRect, "", 13f, UIStyleHelper.AccentGold, TextAlignmentOptions.Left, bold: false, useSerif: true);
            _dossierSubText.enableWordWrapping = false;
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_dossierSubText, 11.5f, 13f);
            _dossierSubText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _dossierSubText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _dossierSubText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _dossierSubText.rectTransform.offsetMin = new Vector2(26f, subBot);
            _dossierSubText.rectTransform.offsetMax = new Vector2(-dSeal - 18f, nameBot);

            // 暗金细分割线
            var div = UIStyleHelper.CreateGoldDivider("DossierDivider", _studentDossierRect, 0.65f);
            div.rectTransform.anchorMin = new Vector2(0f, 1f);
            div.rectTransform.anchorMax = new Vector2(1f, 1f);
            div.rectTransform.pivot = new Vector2(0.5f, 1f);
            div.rectTransform.offsetMin = new Vector2(24f, divBot);
            div.rectTransform.offsetMax = new Vector2(-18f, divTop);

            // 人物档案正文（人物侧写、旧校传闻与细微特征）
            _dossierBodyText = UIStyleHelper.CreateText("DossierBody", _studentDossierRect, "", 13.4f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _dossierBodyText.lineSpacing = UIStyleHelper.Pick(4.5f, 5.5f, 5f);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_dossierBodyText, 11.5f, 13.4f);
            _dossierBodyText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _dossierBodyText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _dossierBodyText.rectTransform.offsetMin = new Vector2(26f, quoteTop + 4f);
            _dossierBodyText.rectTransform.offsetMax = new Vector2(-18f, bodyTop);

            // 底部动态印象/近期话语
            _dossierQuoteText = UIStyleHelper.CreateText("DossierQuote", _studentDossierRect, "", 12.6f, UIStyleHelper.TextMuted, TextAlignmentOptions.BottomLeft, useSerif: true);
            _dossierQuoteText.enableWordWrapping = true;
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_dossierQuoteText, 11f, 12.6f);
            _dossierQuoteText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _dossierQuoteText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _dossierQuoteText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _dossierQuoteText.rectTransform.offsetMin = new Vector2(26f, 12f);
            _dossierQuoteText.rectTransform.offsetMax = new Vector2(-18f, quoteTop);

            _studentDossierRoot.SetActive(false);
        }

        private readonly struct StudentDossierProfile
        {
            public readonly Color Accent;
            public readonly string DisplayName;
            public readonly string TagColorHex;
            public readonly string ArchiveTag;
            public readonly string SchoolhouseRole;
            public readonly string Body;
            public readonly string DefaultWhisper;

            public StudentDossierProfile(
                Color accent,
                string displayName,
                string tagColorHex,
                string archiveTag,
                string schoolhouseRole,
                string body,
                string defaultWhisper)
            {
                Accent = accent;
                DisplayName = displayName;
                TagColorHex = tagColorHex;
                ArchiveTag = archiveTag;
                SchoolhouseRole = schoolhouseRole;
                Body = body;
                DefaultWhisper = defaultWhisper;
            }
        }

        private static StudentDossierProfile ResolveStudentDossier(string avatarId, int seatId)
        {
            string key = avatarId;
            if (string.IsNullOrEmpty(key))
            {
                key = seatId == 1 ? "lin-qian" : (seatId == 2 ? "su-yan" : "xia-mi");
            }

            switch (key)
            {
                case "lin-qian":
                    return new StudentDossierProfile(
                        new Color(0.43f, 0.65f, 0.72f, 1f),
                        "林浅",
                        "#88BACB",
                        "档案 No.01 · 图书室整理员",
                        "圣莉莉旧校舍 · 旧书库常驻委员",
                        "<color=#D9C193>人物侧写：</color>沉静克制，擅长在纷乱线索中理出头绪。\n" +
                        "<color=#D9C193>旧校传闻：</color>熄灯后仍独自核对借阅单，熟知各人去向。\n" +
                        "<color=#D9C193>细微特征：</color>指尖常抵着书页边角，神色越静越难看透。",
                        "◆ 正垂眸推演着桌面上的每一条线索…");

                case "su-yan":
                    return new StudentDossierProfile(
                        new Color(0.82f, 0.34f, 0.32f, 1f),
                        "苏砚",
                        "#E3817B",
                        "档案 No.02 · 午夜风纪巡查",
                        "圣莉莉旧校舍 · 纪律委员会骨干",
                        "<color=#D9C193>人物侧写：</color>锐利果决、压迫感极强，厌恶含糊搪塞。\n" +
                        "<color=#D9C193>旧校传闻：</color>曾凭半张值日表揭穿旧楼失窃案，威名颇盛。\n" +
                        "<color=#D9C193>细微特征：</color>习惯在寂静中直视双眼，捕捉每瞬细微动摇。",
                        "◆ 眼神犀利地扫视着牌桌上的细微破绽…");

                case "xia-mi":
                    return new StudentDossierProfile(
                        new Color(0.40f, 0.70f, 0.52f, 1f),
                        "夏弥",
                        "#84C99E",
                        "档案 No.03 · 保健室值日生",
                        "圣莉莉旧校舍 · 药剂标本管理人",
                        "<color=#D9C193>人物侧写：</color>笑意温软却难以捉摸，越是紧绷越显从容。\n" +
                        "<color=#D9C193>旧校传闻：</color>熟记保健室每瓶药剂配方，深夜常点灯理架。\n" +
                        "<color=#D9C193>细微特征：</color>袖口带着淡淡药草气味，思索时总爱偏头轻笑。",
                        "◆ 唇角噙着若有若无的笑意，不知在盘算什么…");

                case "alicia":
                    return new StudentDossierProfile(
                        new Color(0.86f, 0.72f, 0.38f, 1f),
                        "艾莉西亚",
                        "#F0D48C",
                        "档案 No.04 · 礼堂声乐生",
                        "圣莉莉旧校舍 · 交换生特待席",
                        "<color=#D9C193>人物侧写：</color>言谈明快大方，举止带着舞台般的优雅从容。\n" +
                        "<color=#D9C193>旧校传闻：</color>自称来旧礼堂试音被雨困住，善用笑语破冰。\n" +
                        "<color=#D9C193>细微特征：</color>暗夜烛火下依然维持一丝不苟的礼仪与微笑。",
                        "◆ 轻轻眨了眨眼，像在欣赏一出精彩的舞台剧…");

                case "xing-yao":
                    return new StudentDossierProfile(
                        new Color(0.64f, 0.48f, 0.84f, 1f),
                        "星遥",
                        "#B99BE6",
                        "档案 No.05 · 校报摄影员",
                        "圣莉莉旧校舍 · 新闻社暗房常客",
                        "<color=#D9C193>人物侧写：</color>敏锐俏皮、好奇心极重，热衷追查旧校秘闻。\n" +
                        "<color=#D9C193>旧校传闻：</color>暗房挂满旧楼底片，镜头不知拍下多少秘密。\n" +
                        "<color=#D9C193>细微特征：</color>发间星形发夹微闪，总能第一时间捕捉异动。",
                        "◆ 金色瞳孔微微一亮，似乎盯上了什么有趣的事…");

                case "gu-yan":
                    return new StudentDossierProfile(
                        new Color(0.76f, 0.30f, 0.34f, 1f),
                        "顾言",
                        "#DE8288",
                        "档案 No.06 · 档案室夜班",
                        "圣莉莉旧校舍 · 沉默的旁观者",
                        "<color=#D9C193>人物侧写：</color>寡言冷峻、不露声色，习惯隐在暗处静观全局。\n" +
                        "<color=#D9C193>旧校传闻：</color>据说熟知每条封锁走廊的钥匙去向，却从不多言。\n" +
                        "<color=#D9C193>细微特征：</color>赤色瞳仁在夜色中格外沉静，出手前极少犹豫。",
                        "◆ 静静倚在椅背阴影里，没有移开视线…");

                case "shen-wen":
                    return new StudentDossierProfile(
                        new Color(0.42f, 0.56f, 0.84f, 1f),
                        "沈文",
                        "#95B3EA",
                        "档案 No.07 · 学生会书记",
                        "圣莉莉旧校舍 · 旧案笔录执笔人",
                        "<color=#D9C193>人物侧写：</color>温和斯文、条理分明，措辞总留恰到好处余地。\n" +
                        "<color=#D9C193>旧校传闻：</color>历届校舍封存档案皆由他誊抄，记忆远超常人。\n" +
                        "<color=#D9C193>细微特征：</color>聆听他人发言时微微颔首，目光始终清醒克制。",
                        "◆ 神色温和地注视着牌面，在心中默默记下顺序…");

                case "wei-qi":
                    return new StudentDossierProfile(
                        new Color(0.84f, 0.58f, 0.68f, 1f),
                        "维琪",
                        "#EDB3C8",
                        "档案 No.08 · 温室园艺生",
                        "圣莉莉旧校舍 · 标本花房看守",
                        "<color=#D9C193>人物侧写：</color>举止优雅柔和，看似随和天真，实则心思缜密。\n" +
                        "<color=#D9C193>旧校传闻：</color>照料后院花房里的夜开植物，熟稔草本与香料。\n" +
                        "<color=#D9C193>细微特征：</color>发间绿缎带随俯身轻晃，清澈目光深处藏着锋芒。",
                        "◆ 轻拢指尖静观牌局，神情温柔却难以琢磨…");

                case "bai-qi":
                    return new StudentDossierProfile(
                        new Color(0.38f, 0.78f, 0.78f, 1f),
                        "白栖",
                        "#87DEDE",
                        "档案 No.09 · 天文部访客",
                        "圣莉莉旧校舍 · 钟楼观测室常客",
                        "<color=#D9C193>人物侧写：</color>来历成谜、语气轻灵跳脱，似以旁观视角俯瞰牌局。\n" +
                        "<color=#D9C193>旧校传闻：</color>无人见过她的入学登记页，只在雨夜钟楼偶遇过她。\n" +
                        "<color=#D9C193>细微特征：</color>青蓝异色双瞳在月光下泛着微光，笑意耐人寻味。",
                        "◆ 异色双瞳微微流转，像在饶有兴致地等待下一幕…");

                default:
                    var fallback = MatchAvatarCatalog.Find(key);
                    string fallbackName = fallback != null ? fallback.DisplayName : $"同桌 {seatId}";
                    return new StudentDossierProfile(
                        new Color(0.63f, 0.53f, 0.36f, 1f),
                        fallbackName,
                        "#D9C193",
                        "圣莉莉档案",
                        "圣莉莉旧校舍 · 深夜牌局同席",
                        "<color=#D9C193>人物侧写：</color>雨夜步入旧校舍的神秘来客，神情在烛火下明灭难辨。",
                        "◆ 正注视着牌桌上的动静…");
            }
        }

        public void ShowStudentDossier(int screenSlot, string lastSpokenLine, bool isActiveTurn,
            string avatarId = null, string participantName = null, bool isAiControlled = false, int worldSeatId = -1)
        {
            if (_studentDossierRoot == null || screenSlot < 1 || screenSlot >= GameState.MaxPlayerCount)
            {
                HideStudentDossier();
                return;
            }

            int headSeat = worldSeatId >= 0 ? worldSeatId : screenSlot;
            _hoveredDossierSeat = screenSlot;
            _displayedDossierSeat = screenSlot;
            _displayedDossierWorldSeat = headSeat;

            string resolvedAvatarId = avatarId;
            if (string.IsNullOrEmpty(resolvedAvatarId) && _director != null && _director.Engine != null && _director.Engine.State != null
                && headSeat >= 0 && headSeat < _director.Engine.State.SeatCount)
            {
                resolvedAvatarId = _director.Engine.State.Players[headSeat].AvatarId;
            }
            var profile = ResolveStudentDossier(resolvedAvatarId, screenSlot);

            Color accent = profile.Accent;
            string seatTag = worldSeatId >= 0 ? $"{worldSeatId + 1}号位 · " : "";
            string nameLine = UIStyleHelper.FormatRichText($"{profile.DisplayName}   <size=13><color={profile.TagColorHex}>{seatTag}{profile.ArchiveTag}</color></size>");
            string subLine = profile.SchoolhouseRole;
            if (isAiControlled)
            {
                subLine = $"{profile.SchoolhouseRole} · AI 补位";
            }
            else if (!string.IsNullOrEmpty(participantName) && participantName != profile.DisplayName)
            {
                subLine = $"{profile.SchoolhouseRole} · 同席真人";
            }
            string body = profile.Body;
            string defaultWhisper = profile.DefaultWhisper;

            if (_dossierAccentBar != null) _dossierAccentBar.color = accent;
            if (_dossierNameText != null) _dossierNameText.text = nameLine;
            if (_dossierSubText != null) _dossierSubText.text = subLine;
            if (_dossierBodyText != null) _dossierBodyText.text = body;

            if (_dossierQuoteText != null)
            {
                if (isActiveTurn)
                {
                    _dossierQuoteText.text = $"<color=#E5C687>{CharacterDialogueCatalog.GetThinkingWhisper(resolvedAvatarId)}</color>";
                }
                else if (!string.IsNullOrEmpty(lastSpokenLine))
                {
                    _dossierQuoteText.text = $"<color=#C7B99F>「{lastSpokenLine}」</color>";
                }
                else
                {
                    _dossierQuoteText.text = defaultWhisper;
                }
            }

            if (!_studentDossierRoot.activeSelf) _studentDossierRoot.SetActive(true);
            UpdateStudentDossierPosition(screenSlot, Mathf.Max(_dossierAlpha, 0.01f));
        }

        public void HideStudentDossier()
        {
            _hoveredDossierSeat = -1;
        }

        private void UpdateStudentDossierPosition(int seatId, float alpha)
        {
            if (_studentDossierRect == null || seatId < 1 || seatId >= GameState.MaxPlayerCount) return;
            Camera cam = Camera.main;
            var parentRect = transform as RectTransform;
            if (cam == null || parentRect == null) return;

            int worldSeat = _displayedDossierWorldSeat >= 0 ? _displayedDossierWorldSeat : seatId;
            if (!SeatedStudentController.TryGetStudentHeadWorldPosition(worldSeat, out Vector3 headWorld)) return;
            Vector3 screenPos = cam.WorldToScreenPoint(headWorld);
            if (screenPos.z <= 0.05f) return;

            var canvas = GetComponentInParent<Canvas>();
            Camera uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, uiCam, out Vector2 localPt)) return;

            // 按 3D 人物头部在屏幕的左右方位自动向内侧错开（兼容 3~6 人所有座位方位，绝不遮挡人物面部与顶部针筒）
            Vector2 offset = localPt.x > 60f
                ? new Vector2(-236f, 22f)
                : new Vector2(236f, localPt.y > 160f ? -18f : 22f);

            float slideY = (1f - alpha) * -10f;
            Vector2 targetPos = localPt + offset + new Vector2(0f, slideY);

            Vector2 halfCanvas = parentRect.rect.size * 0.5f;
            Vector2 halfCard = _studentDossierRect.sizeDelta * 0.5f;
            float padLeft = 24f + _safeInsets.Left;
            float padRight = 24f + _safeInsets.Right;
            float padTop = UIStyleHelper.Pick(108f, 138f, 124f) + _safeInsets.Top;
            float padBottom = 24f + _safeInsets.Bottom;

            targetPos.x = Mathf.Clamp(targetPos.x, -halfCanvas.x + halfCard.x + padLeft, halfCanvas.x - halfCard.x - padRight);
            targetPos.y = Mathf.Clamp(targetPos.y, -halfCanvas.y + halfCard.y + padBottom, halfCanvas.y - halfCard.y - padTop);
            _studentDossierRect.anchoredPosition = targetPos;
        }

        public void RefreshState(GameState state, int viewerSeat = 0)
        {
            if (state == null) return;
            int seatCount = state.SeatCount;
            var currentSeat = state.Players[state.CurrentTurnPlayerId];
            bool isHumanTurn = state.Phase == GamePhase.InProgress && state.CurrentTurnPlayerId == viewerSeat;
            _activeTurnSeat = state.Phase == GamePhase.InProgress ? state.CurrentTurnPlayerId : -1;

            int actingSeat = state.CurrentTurnPlayerId;
            _turnStatusText.text = state.Phase == GamePhase.Endgame
                ? "终局结案揭示"
                : (isHumanTurn
                    ? $"第 {state.TurnCount + 1} 回合 · {currentSeat.SeatName} ({actingSeat + 1}号位 · 你的回合)"
                    : $"第 {state.TurnCount + 1} 回合 · {currentSeat.SeatName} ({actingSeat + 1}号位)");
            if (_turnWaxSeal != null)
            {
                _turnWaxSeal.color = isHumanTurn ? new Color(1.12f, 1.04f, 0.96f, 1f) : new Color(0.86f, 0.80f, 0.76f, 0.95f);
            }

            // 按全员剩余可打手牌数动态驱动「距她醒来」牌局进度条（兼容 3/4/5/6 人官方牌数）
            int totalHandCards = 0;
            for (int i = 0; i < seatCount; i++)
            {
                totalHandCards += state.Players[i].Hand.Count;
            }
            int maxSteps = Mathf.Max(1, state.TotalCardCount() - seatCount);
            int remainingSteps = Mathf.Max(0, totalHandCards - seatCount);
            int presCount = state.PreservationZone.Count;

            if (state.Phase == GamePhase.Endgame)
            {
                _targetSerumFill = 1f;
                _preservationCounterText.text = $"牌局终结 · 她已苏醒   |   调和区 {presCount} 张（目标 ≥ {state.PreservationThreshold} 点）";
            }
            else
            {
                _targetSerumFill = Mathf.Clamp01((maxSteps - remainingSteps) / (float)maxSteps);
                _preservationCounterText.text = $"距她醒来还剩 {remainingSteps} 步  ·  调和区 {presCount} 张 (目标 ≥ {state.PreservationThreshold} 点)";
            }
        }

        public void SetSpeedButtonState(bool fast)
        {
            if (_speedBtnLabel != null)
            {
                _speedBtnLabel.text = UIStyleHelper.IsMobile
                    ? (fast ? "2x速" : "1x速")
                    : (fast ? "速度 2x" : "速度 1x");
            }
        }

        public void SetDemoXrayState(bool active)
        {
            if (_demoBtnLabel != null)
            {
                _demoBtnLabel.text = UIStyleHelper.IsMobile
                    ? (active ? "透视:开" : "透视")
                    : (active ? "F2 透视:开" : "F2 透视");
                _demoBtnLabel.color = active ? UIStyleHelper.AccentGold : UIStyleHelper.TextPrimary;
            }
            if (_demoBtnImage != null)
            {
                _demoBtnImage.color = active ? new Color(1.15f, 0.96f, 1.12f, 1f) : Color.white;
            }
        }

        public void ShowActionChoiceBar(CardType cardType, bool canPlay)
        {
            ShowActionChoiceBar(cardType, canPlay, canPlay, canPlay);
        }

        public void ShowActionChoiceBar(CardType cardType, bool canFaceUp, bool canPreservation, bool canDoubt)
        {
            var spec = CardSpec.Get(cardType);
            bool anyPlayable = canFaceUp || canPreservation || canDoubt;
            _actionBarTitle.text = anyPlayable
                ? $"已选中【{spec.DisplayName} · 手掌 {spec.Value} 点】  请盖下行动印章"
                : (cardType == CardType.Prisoner
                    ? "【犯人】不可主动打出，仅能通过技能交换或传递"
                    : $"【{spec.DisplayName}】当前不可打出");
            _btnFaceUp.interactable = canFaceUp;
            _btnPreservation.interactable = canPreservation;
            _btnDoubt.interactable = canDoubt;
            _actionBarRoot.SetActive(true);
            UpdateActionBarHorizontalShift();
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
            UpdateActionBarHorizontalShift();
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
            UpdateActionBarHorizontalShift();
        }

        public void HideCardInspector()
        {
            if (_inspectorRoot != null) _inspectorRoot.SetActive(false);
            UpdateActionBarHorizontalShift();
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

        public void SetReplayOverlayMode(bool active)
        {
            bool showBaseHud = !active;
            if (_topScrimRoot != null) _topScrimRoot.SetActive(showBaseHud);
            if (_turnTagRoot != null) _turnTagRoot.SetActive(showBaseHud);
            if (_serumGaugeRoot != null) _serumGaugeRoot.SetActive(showBaseHud);
            if (_toolRow != null) _toolRow.gameObject.SetActive(showBaseHud);

            if (active)
            {
                HideStudentDossier();
                HideActionChoiceBar();
                HideSkillBanner();
                HideToast();
                HideCardInspector();
                ShowEndgameSkipButton(false);
                if (_selfSelectBtnRoot != null) _selfSelectBtnRoot.SetActive(false);
                _rulesGuideModal?.Close();
            }
        }

        /// <summary>
        /// 怀疑选人模式便捷封装（进入选人时自动收起悬停人物档案，保持画面清爽）。
        /// </summary>
        public void SetDoubtTargetSelectionMode(bool active)
        {
            SetPlayerTargetSelectionMode(active, null, isDoubtStyle: true);
        }

        /// <summary>
        /// 统一选人模式（供风纪委员/大小姐/班长/共犯的 3D 人物点选及怀疑点选复用）；
        /// 仅在候选人包含自己（Seat 0，如共犯转移怀疑牌给自己）时短暂显示底部「选择自己」按钮。
        /// </summary>
        public void SetPlayerTargetSelectionMode(bool active, IList<int> allowedSeats, bool isDoubtStyle)
        {
            if (active)
            {
                HideStudentDossier();
            }

            if (_selfSelectBtnRoot != null)
            {
                bool showSelf = active && allowedSeats != null && allowedSeats.Contains(0);
                _selfSelectBtnRoot.SetActive(showSelf);
            }
        }
    }
}
