using System;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 3D 牌桌「逐条官方规则教学关」浮层控制器：
    /// 1. 居中「逐条规则精讲 / 实战解读」图文卡片（左侧大字逐条精讲 + 右侧 2 张实体范例卡面，支持上一条/下一条/跳过精讲直接开练）
    /// 2. 实战演练期间收拢为左上角紧凑「教学导师卡」（绝不遮挡手牌与3D桌台），支持误操作纠偏提醒、随时「重温5条规则」或「跳过指引/退出教学」
    /// </summary>
    public sealed class TutorialOverlayController : MonoBehaviour
    {
        // 居中规则逐条讲解 / 实战解读模态卡
        private GameObject _slideBackdrop;
        private UIMotionJuice _slideJuice;
        private TMP_Text _slideBadgeText;
        private TMP_Text _slideTitleText;
        private TMP_Text _slideSubtitleText;
        private TMP_Text _slideBodyText;
        private ScrollRect _slideBodyScroll;
        private TMP_Text _slideNoteText;
        private GameObject _sampleCardsContainer;
        private Image _sampleCardAImg;
        private TMP_Text _sampleCardALabel;
        private Image _sampleCardBImg;
        private TMP_Text _sampleCardBLabel;
        private Button _prevSlideBtn;
        private Button _nextSlideBtn;
        private TMP_Text _nextSlideBtnText;
        private Button _skipAllBriefingBtn;
        private Button _exitSlideBtn;

        // 左上角常驻非遮挡教学导师卡
        private GameObject _mentorCardRoot;
        private RectTransform _mentorCardRect;
        private MobileAdaptiveCanvas _mobileCanvas;
        private UIMotionJuice _mentorJuice;
        private TMP_Text _badgeText;
        private TMP_Text _titleText;
        private TMP_Text _instructionText;
        private TMP_Text _tipText;
        private GameObject _feedbackBar;
        private TMP_Text _feedbackText;
        private Button _skipBtn;
        private Button _reviewRulesBtn;

        private Action _onPrevSlide;
        private Action _onNextOrContinue;
        private Action _onSkipBriefing;
        private Action _onSkipGuidance;
        private Action _onReviewRules;
        private Action _onExitTutorial;

        public static TutorialOverlayController Create(
            Transform canvas,
            Action onPrevSlide,
            Action onNextOrContinue,
            Action onSkipBriefing,
            Action onSkipGuidance,
            Action onReviewRules,
            Action onExitTutorial)
        {
            var rootRt = UIStyleHelper.CreateRect("TutorialOverlayRoot", canvas);
            UIStyleHelper.StretchFull(rootRt);
            var ctrl = rootRt.gameObject.AddComponent<TutorialOverlayController>();
            ctrl._onPrevSlide = onPrevSlide;
            ctrl._onNextOrContinue = onNextOrContinue;
            ctrl._onSkipBriefing = onSkipBriefing;
            ctrl._onSkipGuidance = onSkipGuidance;
            ctrl._onReviewRules = onReviewRules;
            ctrl._onExitTutorial = onExitTutorial;
            ctrl.BuildUI(rootRt);
            return ctrl;
        }

        private void BuildUI(Transform root)
        {
            _mobileCanvas = MobileAdaptiveCanvas.EnsureOnCanvas(root);
            BuildRuleSlideModal(root);
            BuildCompactMentorCard(root);
            if (_mobileCanvas != null)
            {
                _mobileCanvas.OnLayoutMetricsChanged += HandleLayoutMetricsChanged;
                HandleLayoutMetricsChanged(_mobileCanvas.CurrentInsets, _mobileCanvas.CurrentCanvasSize);
            }
            _slideBackdrop.SetActive(false);
            _mentorCardRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_mobileCanvas != null)
            {
                _mobileCanvas.OnLayoutMetricsChanged -= HandleLayoutMetricsChanged;
            }
        }

        private void HandleLayoutMetricsChanged(UiSafeInsets insets, Vector2 canvasSize)
        {
            if (_mentorCardRect == null) return;
            float leftX = UIStyleHelper.IsMobile ? insets.Left + 18f : 22f;
            float topY = UIStyleHelper.IsMobile ? -insets.Top - 88f : -74f;
            _mentorCardRect.anchoredPosition = new Vector2(leftX, topY);
        }

        private void BuildRuleSlideModal(Transform root)
        {
            var bg = UIStyleHelper.CreatePanel("TutorialSlideBackdrop", root, new Color(0.018f, 0.014f, 0.011f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _slideBackdrop = bg.gameObject;

            var win = UIStyleHelper.CreateObsidianModal("TutorialSlideWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            UIStyleHelper.FitModalWindow(win, root, UIStyleHelper.Pick(1060f, 1640f, 1380f), UIStyleHelper.Pick(600f, 864f, 740f));
            _slideJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _slideJuice.HoverScale = 1f;

            // 左上进度胶囊
            var badgePill = UIStyleHelper.CreateBrassPill("SlideStepBadge", win, 0.95f);
            badgePill.rectTransform.anchorMin = new Vector2(0f, 1f);
            badgePill.rectTransform.anchorMax = new Vector2(0f, 1f);
            badgePill.rectTransform.pivot = new Vector2(0f, 1f);
            badgePill.rectTransform.anchoredPosition = new Vector2(44f, UIStyleHelper.Pick(-38f, -34f));
            badgePill.rectTransform.sizeDelta = new Vector2(UIStyleHelper.Pick(246f, 360f, 304f), UIStyleHelper.Pick(32f, 48f, 40f));
            badgePill.raycastTarget = false;
            _slideBadgeText = UIStyleHelper.CreateText("Txt", badgePill.transform, "官方规则导览 · 第 1 / 5 条", 14f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile)
            {
                _slideBadgeText.enableWordWrapping = false;
                UIStyleHelper.ApplyAutoSize(_slideBadgeText, 12f, 14f);
            }
            UIStyleHelper.StretchFull(_slideBadgeText.rectTransform, 8f, 0f);

            // 右上红蜡印章
            var seal = UIStyleHelper.CreateIcon("SlideSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-38f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(50f, 50f);

            // 主标题与副标题（完整位于顶部黄铜内框之下）
            _slideTitleText = UIStyleHelper.CreateText("SlideTitle", win, "", 24.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Left, bold: true, useSerif: true);
            _slideTitleText.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_slideTitleText, 18f, 24.5f);
            _slideTitleText.rectTransform.anchorMin = new Vector2(0.042f, 0.805f);
            _slideTitleText.rectTransform.anchorMax = new Vector2(0.90f, 0.875f);
            _slideTitleText.rectTransform.offsetMin = Vector2.zero;
            _slideTitleText.rectTransform.offsetMax = Vector2.zero;

            _slideSubtitleText = UIStyleHelper.CreateText("SlideSub", win, "", 14.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Left, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_slideSubtitleText, 12f, 14.5f);
            _slideSubtitleText.rectTransform.anchorMin = new Vector2(0.042f, 0.758f);
            _slideSubtitleText.rectTransform.anchorMax = new Vector2(0.92f, 0.804f);
            _slideSubtitleText.rectTransform.offsetMin = Vector2.zero;
            _slideSubtitleText.rectTransform.offsetMax = Vector2.zero;

            var div = UIStyleHelper.CreateGoldDivider("SlideDiv", win, 0.56f);
            div.rectTransform.anchorMin = new Vector2(0.042f, 0.746f);
            div.rectTransform.anchorMax = new Vector2(0.958f, 0.751f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            // 中央双栏天鹅绒正文区：左栏逐条规则精讲（66%），右栏双张实体范例卡面（32%）
            var bodyTray = UIStyleHelper.CreateVelvetTray("SlideBodyTray", win, 0.96f);
            bodyTray.raycastTarget = false;
            bodyTray.rectTransform.anchorMin = new Vector2(0.042f, 0.252f);
            bodyTray.rectTransform.anchorMax = new Vector2(0.678f, 0.730f);
            bodyTray.rectTransform.offsetMin = Vector2.zero;
            bodyTray.rectTransform.offsetMax = Vector2.zero;

            if (UIStyleHelper.IsMobile)
            {
                _slideBodyText = UIStyleHelper.CreateScrollableText("SlideBody", bodyTray.transform, "", 15.6f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft, padX: 20f, padY: 16f, lineSpacing: 5.5f);
                _slideBodyScroll = bodyTray.GetComponentInChildren<ScrollRect>();
            }
            else
            {
                _slideBodyText = UIStyleHelper.CreateText("SlideBody", bodyTray.transform, "", 15.8f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                _slideBodyText.lineSpacing = 4.4f;
                _slideBodyText.enableAutoSizing = true;
                _slideBodyText.fontSizeMin = 12.5f;
                _slideBodyText.fontSizeMax = 15.8f;
                UIStyleHelper.StretchFull(_slideBodyText.rectTransform, 22f, 16f);
            }

            var cardsTray = UIStyleHelper.CreateVelvetTray("SlideCardsTray", win, 0.96f);
            cardsTray.raycastTarget = false;
            cardsTray.rectTransform.anchorMin = new Vector2(0.694f, 0.252f);
            cardsTray.rectTransform.anchorMax = new Vector2(0.958f, 0.730f);
            cardsTray.rectTransform.offsetMin = Vector2.zero;
            cardsTray.rectTransform.offsetMax = Vector2.zero;
            _sampleCardsContainer = cardsTray.gameObject;

            var cardHeader = UIStyleHelper.CreateText("SampleHead", cardsTray.transform, "◆ 卡面示例", 14.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            cardHeader.rectTransform.anchorMin = new Vector2(0.04f, 0.875f);
            cardHeader.rectTransform.anchorMax = new Vector2(0.96f, 0.975f);
            cardHeader.rectTransform.offsetMin = Vector2.zero;
            cardHeader.rectTransform.offsetMax = Vector2.zero;

            BuildSampleCardSlot(cardsTray.transform, "SampleA", 0.04f, 0.49f, out _sampleCardAImg, out _sampleCardALabel);
            BuildSampleCardSlot(cardsTray.transform, "SampleB", 0.51f, 0.96f, out _sampleCardBImg, out _sampleCardBLabel);

            // 正文下方高亮记忆要点条
            var notePlate = UIStyleHelper.CreateSuspectPlate("SlideNotePlate", win, new Color(0.24f, 0.20f, 0.14f, 0.96f));
            notePlate.raycastTarget = false;
            notePlate.rectTransform.anchorMin = new Vector2(0.042f, 0.156f);
            notePlate.rectTransform.anchorMax = new Vector2(0.958f, 0.236f);
            notePlate.rectTransform.offsetMin = Vector2.zero;
            notePlate.rectTransform.offsetMax = Vector2.zero;

            _slideNoteText = UIStyleHelper.CreateText("SlideNote", notePlate.transform, "", 14.8f, new Color(0.98f, 0.88f, 0.64f, 1f), TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            UIStyleHelper.ApplyAutoSize(_slideNoteText, 11.5f, 14.8f);
            UIStyleHelper.StretchFull(_slideNoteText.rectTransform, 18f, 4f);

            // 底部按钮行（严格清出 25px 底框安全区）
            var footer = UIStyleHelper.CreateRect("SlideFooter", win);
            footer.anchorMin = new Vector2(0.042f, 0.052f);
            footer.anchorMax = new Vector2(0.958f, 0.136f);
            footer.offsetMin = Vector2.zero;
            footer.offsetMax = Vector2.zero;

            _prevSlideBtn = UIStyleHelper.CreateButton("BtnPrevSlide", footer, "← 上一条", 17f, new Color(0.27f, 0.22f, 0.18f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onPrevSlide?.Invoke();
            }, useSerif: true);
            SetAnchorSpan(_prevSlideBtn.GetComponent<RectTransform>(), 0f, 0f, 0.165f, 1f);

            _skipAllBriefingBtn = UIStyleHelper.CreateButton("BtnSkipBriefing", footer, "跳过精讲直接开练", 16f, new Color(0.24f, 0.21f, 0.24f, 0.96f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onSkipBriefing?.Invoke();
            }, useSerif: true);
            SetAnchorSpan(_skipAllBriefingBtn.GetComponent<RectTransform>(), 0.185f, 0f, 0.415f, 1f);

            _nextSlideBtn = UIStyleHelper.CreateButton("BtnNextSlide", footer, "下一条规则 →", 18.5f, UIStyleHelper.ButtonAccentJade, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onNextOrContinue?.Invoke();
            }, useSerif: true);
            SetAnchorSpan(_nextSlideBtn.GetComponent<RectTransform>(), 0.440f, 0f, 0.815f, 1f);
            _nextSlideBtnText = _nextSlideBtn.GetComponentInChildren<TMP_Text>();

            _exitSlideBtn = UIStyleHelper.CreateButton("BtnExitSlide", footer, "返回主菜单", 16.5f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onExitTutorial?.Invoke();
            }, useSerif: true);
            SetAnchorSpan(_exitSlideBtn.GetComponent<RectTransform>(), 0.835f, 0f, 1f, 1f);
        }

        private static void BuildSampleCardSlot(Transform parent, string name, float xMin, float xMax, out Image artImg, out TMP_Text captionTxt)
        {
            var slot = UIStyleHelper.CreateRect(name, parent);
            slot.anchorMin = new Vector2(xMin, 0.04f);
            slot.anchorMax = new Vector2(xMax, 0.86f);
            slot.offsetMin = Vector2.zero;
            slot.offsetMax = Vector2.zero;

            var artRt = UIStyleHelper.CreateRect("Art", slot);
            artRt.anchorMin = new Vector2(0.03f, UIStyleHelper.IsMobile ? 0.24f : 0.18f);
            artRt.anchorMax = new Vector2(0.97f, 0.99f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            artImg = artRt.gameObject.AddComponent<Image>();
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;

            captionTxt = UIStyleHelper.CreateText("Cap", slot, "", 12.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(captionTxt, 11f, 12.5f);
            captionTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            captionTxt.rectTransform.anchorMax = new Vector2(1f, UIStyleHelper.IsMobile ? 0.23f : 0.175f);
            captionTxt.rectTransform.offsetMin = Vector2.zero;
            captionTxt.rectTransform.offsetMax = Vector2.zero;
        }

        private void BuildCompactMentorCard(Transform root)
        {
            var cardImg = UIStyleHelper.CreateObsidianModal("TutorialMentorCard", root, 0.96f);
            var crt = cardImg.rectTransform;
            _mentorCardRect = crt;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(0f, 1f);
            crt.pivot = new Vector2(0f, 1f);
            crt.anchoredPosition = new Vector2(22f, UIStyleHelper.Pick(-74f, -88f, -80f));
            crt.sizeDelta = new Vector2(UIStyleHelper.Pick(432f, 560f, 496f), UIStyleHelper.Pick(276f, 404f, 340f));
            _mentorCardRoot = cardImg.gameObject;
            _mentorJuice = crt.gameObject.AddComponent<UIMotionJuice>();
            _mentorJuice.HoverScale = 1f;

            var pad = UIStyleHelper.CreateRect("MentorPad", crt);
            pad.anchorMin = Vector2.zero;
            pad.anchorMax = Vector2.one;
            pad.offsetMin = new Vector2(30f, 26f);
            pad.offsetMax = new Vector2(-30f, -26f);

            float topPillH = UIStyleHelper.Pick(26f, 42f, 34f);
            var badgePill = UIStyleHelper.CreateBrassPill("StepBadge", pad, 0.95f);
            badgePill.rectTransform.anchorMin = new Vector2(0f, 1f);
            badgePill.rectTransform.anchorMax = new Vector2(UIStyleHelper.Pick(0.68f, 0.66f), 1f);
            badgePill.rectTransform.pivot = new Vector2(0f, 1f);
            badgePill.rectTransform.anchoredPosition = Vector2.zero;
            badgePill.rectTransform.sizeDelta = new Vector2(0f, topPillH);
            badgePill.raycastTarget = false;
            _badgeText = UIStyleHelper.CreateText("BadgeTxt", badgePill.transform, "实战 ① / ③", 13.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile)
            {
                _badgeText.enableWordWrapping = false;
                UIStyleHelper.ApplyAutoSize(_badgeText, 11.5f, 13.5f);
            }
            UIStyleHelper.StretchFull(_badgeText.rectTransform, 6f, 0f);

            // 右上轻量「看规则」快捷胶囊（随时打开四页签规则速查）
            _reviewRulesBtn = UIStyleHelper.CreatePillButton("ReviewRulesBtn", pad, "规则速查", 12.5f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onReviewRules?.Invoke();
            });
            var rrt = _reviewRulesBtn.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(1f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(1f, 1f);
            rrt.anchoredPosition = Vector2.zero;
            rrt.sizeDelta = new Vector2(UIStyleHelper.Pick(96f, 146f, 120f), topPillH);

            _titleText = UIStyleHelper.CreateText("LessonTitle", pad, "", 18f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            _titleText.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_titleText, 14f, 18f);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 0.71f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 0.84f);
            _titleText.rectTransform.offsetMin = Vector2.zero;
            _titleText.rectTransform.offsetMax = Vector2.zero;

            _instructionText = UIStyleHelper.CreateText("LessonInst", pad, "", 14.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _instructionText.lineSpacing = 3.2f;
            UIStyleHelper.ApplyAutoSize(_instructionText, 12f, 14.5f);
            _instructionText.rectTransform.anchorMin = new Vector2(0f, UIStyleHelper.IsMobile ? 0.43f : 0.42f);
            _instructionText.rectTransform.anchorMax = new Vector2(1f, 0.695f);
            _instructionText.rectTransform.offsetMin = Vector2.zero;
            _instructionText.rectTransform.offsetMax = Vector2.zero;

            _tipText = UIStyleHelper.CreateText("LessonTip", pad, "", 12.6f, UIStyleHelper.TextMuted, TextAlignmentOptions.TopLeft);
            _tipText.lineSpacing = 2.4f;
            UIStyleHelper.ApplyAutoSize(_tipText, 10.8f, 12.6f);
            _tipText.rectTransform.anchorMin = new Vector2(0f, UIStyleHelper.IsMobile ? 0.195f : 0.175f);
            _tipText.rectTransform.anchorMax = new Vector2(1f, UIStyleHelper.IsMobile ? 0.415f : 0.405f);
            _tipText.rectTransform.offsetMin = Vector2.zero;
            _tipText.rectTransform.offsetMax = Vector2.zero;

            var fbImg = UIStyleHelper.CreateTintedPill("FeedbackStrip", pad, new Color(0.48f, 0.15f, 0.15f, 0.96f));
            fbImg.rectTransform.anchorMin = new Vector2(0f, UIStyleHelper.IsMobile ? 0.195f : 0.175f);
            fbImg.rectTransform.anchorMax = new Vector2(1f, UIStyleHelper.IsMobile ? 0.415f : 0.405f);
            fbImg.rectTransform.offsetMin = Vector2.zero;
            fbImg.rectTransform.offsetMax = Vector2.zero;
            fbImg.raycastTarget = false;
            _feedbackText = UIStyleHelper.CreateText("FbTxt", fbImg.transform, "", 12.8f, new Color(1f, 0.92f, 0.82f, 1f), TextAlignmentOptions.MidlineLeft, bold: true);
            UIStyleHelper.ApplyAutoSize(_feedbackText, 10.5f, 12.8f);
            UIStyleHelper.StretchFull(_feedbackText.rectTransform, 10f, 4f);
            _feedbackBar = fbImg.gameObject;
            _feedbackBar.SetActive(false);

            float btnTopY = UIStyleHelper.IsMobile ? 0.175f : 0.15f;
            _skipBtn = UIStyleHelper.CreatePillButton("SkipTutGuideBtn", pad, "跳过指引(自由打)", 13f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onSkipGuidance?.Invoke();
            });
            SetAnchorSpan(_skipBtn.GetComponent<RectTransform>(), 0f, 0f, 0.56f, btnTopY);

            var quitTutBtn = UIStyleHelper.CreatePillButton("ExitTutBtn", pad, "退出教学", 13f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onExitTutorial?.Invoke();
            }, useBrassStyle: false);
            SetAnchorSpan(quitTutBtn.GetComponent<RectTransform>(), 0.60f, 0f, 1f, btnTopY);
        }

        public void ShowRuleSlide(TutorialRuleSlide slide, bool canGoPrev, bool showSkipBriefing, string primaryButtonLabel)
        {
            if (_mentorCardRoot != null) _mentorCardRoot.SetActive(false);
            if (_slideBackdrop != null)
            {
                bool wasInactive = !_slideBackdrop.activeSelf;
                _slideBackdrop.SetActive(true);
                _slideBackdrop.transform.SetAsLastSibling();
                if (wasInactive) _slideJuice?.PlayPopIn(0.92f);
            }

            if (_slideBadgeText != null) _slideBadgeText.text = slide.StepBadge;
            if (_slideTitleText != null) _slideTitleText.text = slide.Title;
            if (_slideSubtitleText != null) _slideSubtitleText.text = slide.Subtitle;
            if (_slideBodyText != null) _slideBodyText.text = UIStyleHelper.FormatRichText(slide.Body);
            if (_slideBodyScroll != null) _slideBodyScroll.verticalNormalizedPosition = 1f;
            if (_slideNoteText != null) _slideNoteText.text = "★ " + slide.HighlightNote;

            ApplySampleCard(_sampleCardAImg, _sampleCardALabel, slide.SampleCardA);
            ApplySampleCard(_sampleCardBImg, _sampleCardBLabel, slide.SampleCardB);
            if (_sampleCardsContainer != null)
            {
                _sampleCardsContainer.SetActive(slide.SampleCardA.HasValue || slide.SampleCardB.HasValue);
            }

            if (_prevSlideBtn != null) _prevSlideBtn.gameObject.SetActive(canGoPrev);
            if (_skipAllBriefingBtn != null) _skipAllBriefingBtn.gameObject.SetActive(showSkipBriefing);
            if (_nextSlideBtnText != null) _nextSlideBtnText.text = primaryButtonLabel;
        }

        public void ShowLesson(TutorialStepPrompt prompt, bool showSkipButton)
        {
            if (_slideBackdrop != null) _slideBackdrop.SetActive(false);
            if (_mentorCardRoot != null)
            {
                bool wasInactive = !_mentorCardRoot.activeSelf;
                _mentorCardRoot.SetActive(true);
                if (wasInactive) _mentorJuice?.PlayPopIn(0.92f);
            }
            if (_badgeText != null) _badgeText.text = prompt.StepBadge;
            if (_titleText != null) _titleText.text = prompt.Title;
            if (_instructionText != null) _instructionText.text = prompt.Instruction;
            if (_tipText != null) _tipText.text = prompt.Tip;
            if (_skipBtn != null) _skipBtn.gameObject.SetActive(showSkipButton);
            ClearFeedback();
        }

        public void ShowGuidanceFeedback(string feedback)
        {
            if (string.IsNullOrEmpty(feedback) || _feedbackBar == null || _feedbackText == null) return;
            _feedbackText.text = feedback;
            _feedbackBar.SetActive(true);
            _mentorJuice?.PlayWiggle();
        }

        public void ClearFeedback()
        {
            if (_feedbackBar != null) _feedbackBar.SetActive(false);
        }

        public void HideAll()
        {
            if (_slideBackdrop != null) _slideBackdrop.SetActive(false);
            if (_mentorCardRoot != null) _mentorCardRoot.SetActive(false);
        }

        private static void ApplySampleCard(Image img, TMP_Text cap, CardType? type)
        {
            if (img == null || cap == null) return;
            if (!type.HasValue)
            {
                img.gameObject.SetActive(false);
                cap.gameObject.SetActive(false);
                return;
            }
            img.gameObject.SetActive(true);
            cap.gameObject.SetActive(true);
            img.sprite = ResourceLoader.LoadCardSprite(type.Value);
            var spec = CardSpec.Get(type.Value);
            cap.text = $"<b>{spec.DisplayName}</b>\n<color=#B8C6D0>手掌 {spec.Value} · 优先 {spec.VictoryPriority}</color>";
        }

        private static void SetAnchorSpan(RectTransform rt, float x1, float y1, float x2, float y2)
        {
            rt.anchorMin = new Vector2(x1, y1);
            rt.anchorMax = new Vector2(x2, y2);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
