using System;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 3D 牌桌「新手教学关」引导浮层控制器：
    /// - 开局先呈现居中欢迎序章卡片（讲清世界观、手牌底牌机制与 3 步实操目标）
    /// - 进入实操后收拢为左上角紧凑黑曜黄铜「教学导师卡」，绝不遮挡底部 3D 手牌、桌心牌垫与对手人物
    /// - 实时显示当前课程指令与纠偏反馈，支持随时「跳过指引(自由打)」或「退出教学」
    /// </summary>
    public sealed class TutorialOverlayController : MonoBehaviour
    {
        private GameObject _welcomeBackdrop;
        private UIMotionJuice _welcomeJuice;
        private GameObject _mentorCardRoot;
        private UIMotionJuice _mentorJuice;
        private TMP_Text _badgeText;
        private TMP_Text _titleText;
        private TMP_Text _instructionText;
        private TMP_Text _tipText;
        private GameObject _feedbackBar;
        private TMP_Text _feedbackText;
        private Button _skipBtn;
        private Action _onBeginLessons;
        private Action _onSkipGuidance;
        private Action _onExitTutorial;

        public static TutorialOverlayController Create(
            Transform canvas,
            Action onBeginLessons,
            Action onSkipGuidance,
            Action onExitTutorial)
        {
            var rootRt = UIStyleHelper.CreateRect("TutorialOverlayRoot", canvas);
            UIStyleHelper.StretchFull(rootRt);
            var ctrl = rootRt.gameObject.AddComponent<TutorialOverlayController>();
            ctrl._onBeginLessons = onBeginLessons;
            ctrl._onSkipGuidance = onSkipGuidance;
            ctrl._onExitTutorial = onExitTutorial;
            ctrl.BuildUI(rootRt);
            return ctrl;
        }

        private void BuildUI(Transform root)
        {
            // 1. 开局欢迎序章弹窗（居中，点击「开始实战教学」后关闭）
            var bg = UIStyleHelper.CreatePanel("TutorialWelcomeBackdrop", root, new Color(0.02f, 0.015f, 0.012f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _welcomeBackdrop = bg.gameObject;

            var win = UIStyleHelper.CreateObsidianModal("TutorialWelcomeWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(820f, 486f);
            _welcomeJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _welcomeJuice.HoverScale = 1f;

            var seal = UIStyleHelper.CreateIcon("WelcomeSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-36f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(50f, 50f);

            var title = UIStyleHelper.CreateText("WelcomeTitle", win, "新手教学关 · 圣莉莉深夜自习室", 27f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.08f, 0.835f);
            title.rectTransform.anchorMax = new Vector2(0.92f, 0.930f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var div = UIStyleHelper.CreateGoldDivider("WelcomeDiv", win, 0.56f);
            div.rectTransform.anchorMin = new Vector2(0.12f, 0.822f);
            div.rectTransform.anchorMax = new Vector2(0.88f, 0.826f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            var tray = UIStyleHelper.CreateVelvetTray("WelcomeTray", win, 0.96f);
            tray.rectTransform.anchorMin = new Vector2(0.055f, 0.205f);
            tray.rectTransform.anchorMax = new Vector2(0.945f, 0.798f);
            tray.rectTransform.offsetMin = Vector2.zero;
            tray.rectTransform.offsetMax = Vector2.zero;

            string welcomeBody =
                "<size=16.5><color=#F0CF8E><b>【案件背景】</b></color></size>\n" +
                "<size=15><color=#ECE2CE>暴雨之夜，你与三位同学被困在旧校舍。桌心沉睡着「冰冷的她」，必须在她醒来前调和足量防腐药剂（<b>≥ 8 点</b>），同时揪出并监禁暗藏其中的<b>【犯人】</b>！</color></size>\n\n" +
                "<size=16.5><color=#88CBE0><b>【本关 4 步实战演练】</b></color></size>\n" +
                "<size=15><color=#ECE2CE>· <b>第 1 课</b>：正面打出【优等生】秘密查凶，锁定谁握着【犯人】；\n" +
                "· <b>第 2 课</b>：暗扣高点数学生牌注入中央调和区，推进调和达标；\n" +
                "· <b>第 3 课</b>：盖章怀疑指控嫌疑对手，决定终局谁将被监禁；\n" +
                "· <b>第 4 课</b>：自由收官至全员剩 1 张底牌锁定，体验完整 1 → 5 终局结案！</color></size>";

            var bodyTxt = UIStyleHelper.CreateText("WelcomeBody", tray.transform, welcomeBody, 15.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            bodyTxt.lineSpacing = 4.2f;
            UIStyleHelper.StretchFull(bodyTxt.rectTransform, 26f, 18f);

            var startBtn = UIStyleHelper.CreateButton("BtnBeginTutorial", win, "开始第 1 课 · 实操教学", 19f, UIStyleHelper.ButtonAccentJade, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onBeginLessons?.Invoke();
            }, useSerif: true);
            var srt = startBtn.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.16f, 0.062f);
            srt.anchorMax = new Vector2(0.58f, 0.162f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            var exitBtn = UIStyleHelper.CreateButton("BtnExitWelcome", win, "返回主菜单", 18f, new Color(0.30f, 0.24f, 0.19f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onExitTutorial?.Invoke();
            }, useSerif: true);
            var ert = exitBtn.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(0.62f, 0.062f);
            ert.anchorMax = new Vector2(0.86f, 0.162f);
            ert.offsetMin = Vector2.zero;
            ert.offsetMax = Vector2.zero;

            // 2. 局内常驻紧凑「教学导师卡」（左上角回合签正下方，零遮挡手牌与3D桌台）
            var cardImg = UIStyleHelper.CreateObsidianModal("TutorialMentorCard", root, 0.96f);
            var crt = cardImg.rectTransform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(0f, 1f);
            crt.pivot = new Vector2(0f, 1f);
            crt.anchoredPosition = new Vector2(22f, -74f);
            crt.sizeDelta = new Vector2(428f, 268f);
            _mentorCardRoot = cardImg.gameObject;
            _mentorJuice = crt.gameObject.AddComponent<UIMotionJuice>();
            _mentorJuice.HoverScale = 1f;

            var pad = UIStyleHelper.CreateRect("MentorPad", crt);
            pad.anchorMin = Vector2.zero;
            pad.anchorMax = Vector2.one;
            pad.offsetMin = new Vector2(30f, 26f);
            pad.offsetMax = new Vector2(-30f, -26f);

            var badgePill = UIStyleHelper.CreateBrassPill("StepBadge", pad, 0.95f);
            badgePill.rectTransform.anchorMin = new Vector2(0f, 1f);
            badgePill.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            badgePill.rectTransform.pivot = new Vector2(0f, 1f);
            badgePill.rectTransform.anchoredPosition = Vector2.zero;
            badgePill.rectTransform.sizeDelta = new Vector2(0f, 26f);
            badgePill.raycastTarget = false;
            _badgeText = UIStyleHelper.CreateText("BadgeTxt", badgePill.transform, "第 1 / 4 课", 13.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            UIStyleHelper.StretchFull(_badgeText.rectTransform, 6f, 0f);

            _titleText = UIStyleHelper.CreateText("LessonTitle", pad, "", 18f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            _titleText.enableWordWrapping = false;
            _titleText.enableAutoSizing = true;
            _titleText.fontSizeMin = 14f;
            _titleText.fontSizeMax = 18f;
            _titleText.rectTransform.anchorMin = new Vector2(0f, 0.70f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 0.835f);
            _titleText.rectTransform.offsetMin = Vector2.zero;
            _titleText.rectTransform.offsetMax = Vector2.zero;

            _instructionText = UIStyleHelper.CreateText("LessonInst", pad, "", 14.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _instructionText.lineSpacing = 3.5f;
            _instructionText.rectTransform.anchorMin = new Vector2(0f, 0.415f);
            _instructionText.rectTransform.anchorMax = new Vector2(1f, 0.685f);
            _instructionText.rectTransform.offsetMin = Vector2.zero;
            _instructionText.rectTransform.offsetMax = Vector2.zero;

            _tipText = UIStyleHelper.CreateText("LessonTip", pad, "", 12.8f, UIStyleHelper.TextMuted, TextAlignmentOptions.TopLeft);
            _tipText.lineSpacing = 2.6f;
            _tipText.rectTransform.anchorMin = new Vector2(0f, 0.180f);
            _tipText.rectTransform.anchorMax = new Vector2(1f, 0.400f);
            _tipText.rectTransform.offsetMin = Vector2.zero;
            _tipText.rectTransform.offsetMax = Vector2.zero;

            // 误操作温和提醒条（盖在提示位置上，操作正确后自动消隐）
            var fbImg = UIStyleHelper.CreateTintedPill("FeedbackStrip", pad, new Color(0.48f, 0.15f, 0.15f, 0.96f));
            fbImg.rectTransform.anchorMin = new Vector2(0f, 0.180f);
            fbImg.rectTransform.anchorMax = new Vector2(1f, 0.400f);
            fbImg.rectTransform.offsetMin = Vector2.zero;
            fbImg.rectTransform.offsetMax = Vector2.zero;
            fbImg.raycastTarget = false;
            _feedbackText = UIStyleHelper.CreateText("FbTxt", fbImg.transform, "", 13f, new Color(1f, 0.92f, 0.82f, 1f), TextAlignmentOptions.MidlineLeft, bold: true);
            UIStyleHelper.StretchFull(_feedbackText.rectTransform, 10f, 4f);
            _feedbackBar = fbImg.gameObject;
            _feedbackBar.SetActive(false);

            // 底部轻量功能按钮：跳过指引 / 退出教学
            _skipBtn = UIStyleHelper.CreatePillButton("SkipTutGuideBtn", pad, "跳过指引(自由打)", 13f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onSkipGuidance?.Invoke();
            });
            var skrt = _skipBtn.GetComponent<RectTransform>();
            skrt.anchorMin = new Vector2(0f, 0f);
            skrt.anchorMax = new Vector2(0.56f, 0.155f);
            skrt.offsetMin = Vector2.zero;
            skrt.offsetMax = Vector2.zero;

            var quitTutBtn = UIStyleHelper.CreatePillButton("ExitTutBtn", pad, "退出教学", 13f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onExitTutorial?.Invoke();
            }, useBrassStyle: false);
            var qrt = quitTutBtn.GetComponent<RectTransform>();
            qrt.anchorMin = new Vector2(0.60f, 0f);
            qrt.anchorMax = new Vector2(1f, 0.155f);
            qrt.offsetMin = Vector2.zero;
            qrt.offsetMax = Vector2.zero;

            _welcomeBackdrop.SetActive(false);
            _mentorCardRoot.SetActive(false);
        }

        public void ShowWelcome()
        {
            if (_mentorCardRoot != null) _mentorCardRoot.SetActive(false);
            if (_welcomeBackdrop != null)
            {
                _welcomeBackdrop.SetActive(true);
                _welcomeBackdrop.transform.SetAsLastSibling();
                _welcomeJuice?.PlayPopIn(0.92f);
            }
        }

        public void ShowLesson(TutorialStepPrompt prompt, bool showSkipButton)
        {
            if (_welcomeBackdrop != null) _welcomeBackdrop.SetActive(false);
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
            if (_welcomeBackdrop != null) _welcomeBackdrop.SetActive(false);
            if (_mentorCardRoot != null) _mentorCardRoot.SetActive(false);
        }
    }
}
