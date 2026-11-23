using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 「旧档案手账 × 防腐药剂」主菜单控制器：
    /// 左侧零厚重底栏，官方标题艺术字下方排列手撕毛边熏黑牛皮纸档案签（主按钮盖圣莉莉红蜡封章，悬停右滑微倾），
    /// 图鉴与设置弹窗呈现为黑暗中摊开的泛黄旧校舍调查档案夹。
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("主菜单布局参数（Inspector 可直接调优）")]
        [SerializeField] private float tagStepY = 72f;
        [SerializeField] private Transform backgroundCamera;

        private GameConfigSO _config;
        private Button _continueButton;
        private TMP_Text _continueBadgeText;
        private GameObject _noticeBar;
        private TMP_Text _noticeText;

        private GameObject _encyclopediaModal;
        private UIMotionJuice _encyclopediaJuice;
        private GameObject _settingsModal;
        private UIMotionJuice _settingsJuice;
        private TMP_Text _statsText;

        private Slider _masterSlider;
        private Slider _bgmSlider;
        private Slider _sfxSlider;

        public void BindBackgroundCamera(Transform cam)
        {
            backgroundCamera = cam;
        }

        private void Start()
        {
            if (QualitySettings.antiAliasing < 4) QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;

            _config = ResourceLoader.LoadGameConfig();
            AudioManager.EnsureInstance().PlayBgm();
            BuildMenuUI();
            RefreshMenuState();
        }

        private void Update()
        {
            if (backgroundCamera != null)
            {
                float t = Time.time * 0.22f;
                backgroundCamera.position = new Vector3(-0.28f + Mathf.Sin(t) * 0.12f, 1.48f + Mathf.Cos(t * 0.7f) * 0.03f, -1.62f);
                backgroundCamera.LookAt(new Vector3(-0.24f, 0.08f, 0.06f));
            }
        }

        private void BuildMenuUI()
        {
            // 1. 左侧温暖熏黑渐变暗幕（零硬边，让 3D 木桌与复古卡牌自然融出）
            var leftScrim = UIStyleHelper.CreateScrim("MenuLeftGradient", transform, "ui_gradient_left", new Color(1f, 1f, 1f, 0.92f), raycastTarget: false);
            leftScrim.rectTransform.anchorMin = new Vector2(0f, 0f);
            leftScrim.rectTransform.anchorMax = new Vector2(0.54f, 1f);
            leftScrim.rectTransform.offsetMin = Vector2.zero;
            leftScrim.rectTransform.offsetMax = Vector2.zero;

            // 2. 官方精抠透明艺术字 Logo
            var logoSprite = ResourceLoader.LoadUISprite("title_logo");
            if (logoSprite != null)
            {
                var logoRt = UIStyleHelper.CreateRect("TitleLogo", transform);
                logoRt.anchorMin = new Vector2(0.038f, 0.675f);
                logoRt.anchorMax = new Vector2(0.458f, 0.905f);
                logoRt.offsetMin = Vector2.zero;
                logoRt.offsetMax = Vector2.zero;

                var logoImg = logoRt.gameObject.AddComponent<Image>();
                logoImg.sprite = logoSprite;
                logoImg.preserveAspect = true;
                logoImg.color = Color.white;
                logoImg.raycastTarget = false;
            }
            else
            {
                var fallbackTitle = UIStyleHelper.CreateText("GameTitle", transform, "冰冷的她醒来之前", 58f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, bold: true, useSerif: true);
                fallbackTitle.rectTransform.anchorMin = new Vector2(0.055f, 0.72f);
                fallbackTitle.rectTransform.anchorMax = new Vector2(0.44f, 0.88f);
                fallbackTitle.rectTransform.offsetMin = Vector2.zero;
                fallbackTitle.rectTransform.offsetMax = Vector2.zero;
            }

            // 3. 精致渐隐古铜金线 + 华文中宋副标题
            var div = UIStyleHelper.CreateGoldDivider("TitleDivider", transform, 0.72f);
            div.rectTransform.anchorMin = new Vector2(0.048f, 0.654f);
            div.rectTransform.anchorMax = new Vector2(0.40f, 0.660f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            var sub = UIStyleHelper.CreateText(
                "Subtitle",
                transform,
                "圣莉莉旧校舍暗夜推理  ·  4 人桌游  ·  13 角色技能全实装",
                16.5f,
                new Color(0.84f, 0.76f, 0.62f, 0.90f),
                TextAlignmentOptions.Left,
                useSerif: true);
            sub.rectTransform.anchorMin = new Vector2(0.052f, 0.610f);
            sub.rectTransform.anchorMax = new Vector2(0.45f, 0.648f);
            sub.rectTransform.offsetMin = Vector2.zero;
            sub.rectTransform.offsetMax = Vector2.zero;

            // 4. 五枚微错落「手撕熏黑牛皮纸档案签」按钮（独立锚点以支持自由右滑 + 微妙自然纸张倾角）
            var tagRoot = UIStyleHelper.CreateRect("ArchiveTagList", transform);
            tagRoot.anchorMin = new Vector2(0.048f, 0.565f);
            tagRoot.anchorMax = new Vector2(0.048f, 0.565f);
            tagRoot.pivot = new Vector2(0f, 1f);
            tagRoot.anchoredPosition = Vector2.zero;
            tagRoot.sizeDelta = new Vector2(440f, 420f);

            var startBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnNewMatch", tagRoot, "开始新的牌局", OnClickStartNew,
                out _, initialBadge: null, withWaxSeal: true, restTiltDeg: 0.6f);
            PlaceTag(startBtn.GetComponent<RectTransform>(), 0f, 0f, 404f, 68f);

            _continueButton = UIStyleHelper.CreatePaperTagButton(
                "BtnContinue", tagRoot, "继续上次牌局", OnClickContinue,
                out _continueBadgeText, initialBadge: "可继续", withWaxSeal: false, restTiltDeg: -0.5f);
            PlaceTag(_continueButton.GetComponent<RectTransform>(), 8f, -tagStepY - 6f, 386f, 58f);

            var encycBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnEncyclopedia", tagRoot, "规则速览与角色图鉴", () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    _encyclopediaModal.SetActive(true);
                    _encyclopediaJuice?.PlayPopIn(0.92f);
                },
                out _, initialBadge: null, withWaxSeal: false, restTiltDeg: 0.45f);
            PlaceTag(encycBtn.GetComponent<RectTransform>(), 4f, -(tagStepY * 2f) - 4f, 382f, 58f);

            var setBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnSettings", tagRoot, "战绩统计与音频设置", () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    RefreshSettingsModal();
                    _settingsModal.SetActive(true);
                    _settingsJuice?.PlayPopIn(0.92f);
                },
                out _, initialBadge: null, withWaxSeal: false, restTiltDeg: -0.4f);
            PlaceTag(setBtn.GetComponent<RectTransform>(), 10f, -(tagStepY * 3f) - 2f, 378f, 58f);

            var quitBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnQuit", tagRoot, "离开旧校舍", OnClickQuit,
                out _, initialBadge: null, withWaxSeal: false, restTiltDeg: 0.3f);
            PlaceTag(quitBtn.GetComponent<RectTransform>(), 6f, -(tagStepY * 4f) - 14f, 344f, 54f);

            // 5. 右上异常/存档提示胶囊
            var notice = UIStyleHelper.CreateBrassPill("NoticeBar", transform, 0.96f);
            notice.rectTransform.anchorMin = new Vector2(0.55f, 0.90f);
            notice.rectTransform.anchorMax = new Vector2(0.96f, 0.955f);
            notice.rectTransform.offsetMin = Vector2.zero;
            notice.rectTransform.offsetMax = Vector2.zero;

            var noticeSeal = UIStyleHelper.CreateIcon("NoticeSeal", notice.transform, "ui_wax_seal");
            noticeSeal.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            noticeSeal.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            noticeSeal.rectTransform.pivot = new Vector2(0f, 0.5f);
            noticeSeal.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            noticeSeal.rectTransform.sizeDelta = new Vector2(28f, 28f);

            _noticeText = UIStyleHelper.CreateText("NoticeTxt", notice.transform, "", 16.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left);
            _noticeText.rectTransform.anchorMin = Vector2.zero;
            _noticeText.rectTransform.anchorMax = Vector2.one;
            _noticeText.rectTransform.offsetMin = new Vector2(48f, 4f);
            _noticeText.rectTransform.offsetMax = new Vector2(-18f, -4f);
            _noticeBar = notice.gameObject;
            _noticeBar.SetActive(false);

            // 6. 右下角低调操作提示
            var footer = UIStyleHelper.CreateText(
                "FooterTip",
                transform,
                "左键 3D 射线选牌  ·  悬停放大检视实体卡面  ·  F2 答辩演示透视视角",
                15f,
                new Color(0.80f, 0.74f, 0.64f, 0.74f),
                TextAlignmentOptions.Right,
                useSerif: true);
            footer.rectTransform.anchorMin = new Vector2(0.45f, 0.025f);
            footer.rectTransform.anchorMax = new Vector2(0.965f, 0.065f);
            footer.rectTransform.offsetMin = Vector2.zero;
            footer.rectTransform.offsetMax = Vector2.zero;

            BuildEncyclopediaModal();
            BuildSettingsModal();
        }

        private static void PlaceTag(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>
        /// 第二层泛黄牛皮纸档案夹：角色调查图鉴。
        /// </summary>
        private void BuildEncyclopediaModal()
        {
            var bg = UIStyleHelper.CreatePanel("EncyclopediaBackdrop", transform, new Color(0.03f, 0.022f, 0.018f, 0.80f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _encyclopediaModal = bg.gameObject;

            var win = UIStyleHelper.CreateDossierPage("EncycWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1500f, 890f);
            _encyclopediaJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _encyclopediaJuice.HoverScale = 1f;

            // 右上红蜡封印鉴章
            var seal = UIStyleHelper.CreateIcon("DossierSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-28f, -18f);
            seal.rectTransform.sizeDelta = new Vector2(76f, 76f);

            var title = UIStyleHelper.CreateText("Title", win, "圣莉莉旧校舍 · 角色调查档案（13 角色 / 16 张牌 · 1 → 5 优先顺序）", 28f, UIStyleHelper.InkDark, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.06f, 0.91f);
            title.rectTransform.anchorMax = new Vector2(0.92f, 0.97f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var ruleLine = UIStyleHelper.CreatePanel("HeaderRule", win, new Color(0.58f, 0.14f, 0.13f, 0.55f), addOutline: false);
            ruleLine.rectTransform.anchorMin = new Vector2(0.14f, 0.902f);
            ruleLine.rectTransform.anchorMax = new Vector2(0.86f, 0.905f);
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;
            ruleLine.raycastTarget = false;

            var gridRt = UIStyleHelper.CreateRect("CardGrid", win);
            gridRt.anchorMin = new Vector2(0.035f, 0.125f);
            gridRt.anchorMax = new Vector2(0.965f, 0.885f);
            gridRt.offsetMin = Vector2.zero;
            gridRt.offsetMax = Vector2.zero;

            var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(268f, 200f);
            grid.spacing = new Vector2(12f, 12f);
            grid.childAlignment = TextAnchor.UpperCenter;

            var specs = CardSpec.AllSpecs();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var item = UIStyleHelper.CreateDossierSubcard($"Item_{spec.ArtKey}", gridRt, new Color(1f, 0.99f, 0.96f, 0.94f));

                var thumbRt = UIStyleHelper.CreateRect("Thumb", item.transform);
                thumbRt.anchorMin = new Vector2(0.04f, 0.06f);
                thumbRt.anchorMax = new Vector2(0.46f, 0.94f);
                thumbRt.offsetMin = Vector2.zero;
                thumbRt.offsetMax = Vector2.zero;
                var thumb = thumbRt.gameObject.AddComponent<Image>();
                thumb.preserveAspect = true;
                thumb.sprite = ResourceLoader.LoadCardSprite(spec.Type);
                thumb.raycastTarget = false;

                string desc = $"<b><color=#231B16>{spec.DisplayName}</color></b> <color=#8A231E>×{spec.CopiesInFourPlayer}</color>\n"
                            + $"<size=14><color=#24506B>手掌 {spec.Value} · 优先 {spec.VictoryPriority}</color></size>\n"
                            + $"<size=13.5><color=#2F261F>{spec.ShortAbility}</color></size>\n"
                            + $"<size=12.5><color=#665442>{spec.VictoryRule}</color></size>";
                var txt = UIStyleHelper.CreateText("Info", item.transform, desc, 16f, UIStyleHelper.InkDark, TextAlignmentOptions.TopLeft);
                txt.rectTransform.anchorMin = new Vector2(0.48f, 0.06f);
                txt.rectTransform.anchorMax = new Vector2(0.96f, 0.94f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var closeBtn = UIStyleHelper.CreatePillButton("CloseEncycBtn", win, "合上调查档案", 19f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _encyclopediaModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.032f);
            crt.anchorMax = new Vector2(0.5f, 0.032f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(236f, 48f);

            _encyclopediaModal.SetActive(false);
        }

        /// <summary>
        /// 第二层泛黄牛皮纸档案夹：战绩记录与音频设置。
        /// </summary>
        private void BuildSettingsModal()
        {
            var bg = UIStyleHelper.CreatePanel("SettingsBackdrop", transform, new Color(0.03f, 0.022f, 0.018f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _settingsModal = bg.gameObject;

            var win = UIStyleHelper.CreateDossierPage("SettingsWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(840f, 636f);
            _settingsJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _settingsJuice.HoverScale = 1f;

            var seal = UIStyleHelper.CreateIcon("SetSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-26f, -18f);
            seal.rectTransform.sizeDelta = new Vector2(68f, 68f);

            var title = UIStyleHelper.CreateText("Title", win, "调查员履历与音频设定", 28f, UIStyleHelper.InkDark, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.06f, 0.875f);
            title.rectTransform.anchorMax = new Vector2(0.90f, 0.955f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var ruleLine = UIStyleHelper.CreatePanel("SetRule", win, new Color(0.58f, 0.14f, 0.13f, 0.52f), addOutline: false);
            ruleLine.rectTransform.anchorMin = new Vector2(0.14f, 0.860f);
            ruleLine.rectTransform.anchorMax = new Vector2(0.86f, 0.864f);
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;
            ruleLine.raycastTarget = false;

            var statsCard = UIStyleHelper.CreateDossierSubcard("StatsCard", win, new Color(1f, 0.99f, 0.96f, 0.94f));
            statsCard.rectTransform.anchorMin = new Vector2(0.07f, 0.555f);
            statsCard.rectTransform.anchorMax = new Vector2(0.93f, 0.825f);
            statsCard.rectTransform.offsetMin = Vector2.zero;
            statsCard.rectTransform.offsetMax = Vector2.zero;

            _statsText = UIStyleHelper.CreateText("Stats", statsCard.transform, "", 18.5f, UIStyleHelper.InkDark, TextAlignmentOptions.TopLeft);
            UIStyleHelper.StretchFull(_statsText.rectTransform, 24f, 16f);

            _masterSlider = CreateVolumeSlider(win, "主音量 (Master)", 0.43f, OnVolumeSliderChanged);
            _bgmSlider = CreateVolumeSlider(win, "背景音乐 (BGM)", 0.32f, OnVolumeSliderChanged);
            _sfxSlider = CreateVolumeSlider(win, "交互音效 (SFX)", 0.21f, OnVolumeSliderChanged);

            var resetBtn = UIStyleHelper.CreateButton("ResetSaveBtn", win, "销毁本地档案", 18.5f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                SaveManager.ResetAllSaves(_config);
                RefreshSettingsModal();
                RefreshMenuState();
            });
            var rrt = resetBtn.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.14f, 0.06f);
            rrt.anchorMax = new Vector2(0.45f, 0.14f);
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreateButton("CloseSetBtn", win, "保存并合上", 18.5f, UIStyleHelper.ButtonAccentJade, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                SaveCurrentAudioProfile();
                _settingsModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.55f, 0.06f);
            crt.anchorMax = new Vector2(0.86f, 0.14f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            _settingsModal.SetActive(false);
        }

        private Slider CreateVolumeSlider(Transform parent, string label, float anchorY, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var txt = UIStyleHelper.CreateText($"Lbl_{label}", parent, label, 18.5f, UIStyleHelper.InkDark, TextAlignmentOptions.Left, bold: true, useSerif: true);
            txt.rectTransform.anchorMin = new Vector2(0.08f, anchorY);
            txt.rectTransform.anchorMax = new Vector2(0.40f, anchorY + 0.07f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            var sliderGo = new GameObject($"Slider_{label}", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.42f, anchorY + 0.022f);
            srt.anchorMax = new Vector2(0.90f, anchorY + 0.044f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            var bg = UIStyleHelper.CreateTintedPill("Bg", srt, new Color(0.28f, 0.22f, 0.17f, 0.85f));
            UIStyleHelper.StretchFull(bg.rectTransform);

            var fillArea = UIStyleHelper.CreateRect("FillArea", srt);
            UIStyleHelper.StretchFull(fillArea);
            var fill = UIStyleHelper.CreateTintedPill("Fill", fillArea, UIStyleHelper.InkCrimson);
            UIStyleHelper.StretchFull(fill.rectTransform);

            var handleArea = UIStyleHelper.CreateRect("HandleArea", srt);
            UIStyleHelper.StretchFull(handleArea);
            var handle = UIStyleHelper.CreateDot("Handle", handleArea, 24f, new Color(0.22f, 0.16f, 0.12f, 1f));

            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        private void RefreshMenuState()
        {
            bool hasSave = SaveManager.HasActiveMatchSnapshot();
            if (_continueButton != null) _continueButton.interactable = hasSave;
            if (_continueBadgeText != null)
            {
                _continueBadgeText.text = hasSave ? "可继续" : "无存档";
                _continueBadgeText.color = hasSave ? UIStyleHelper.AccentEmerald : UIStyleHelper.TextMuted;
            }

            if (!string.IsNullOrEmpty(SaveManager.LastNoticeMessage))
            {
                _noticeText.text = SaveManager.LastNoticeMessage;
                _noticeBar.SetActive(true);
                SaveManager.ClearNotice();
            }
            else
            {
                _noticeBar.SetActive(false);
            }
        }

        private void RefreshSettingsModal()
        {
            var profile = SaveManager.LoadProfile(_config);
            float winRate = profile.TotalMatches > 0 ? (profile.TotalWins * 100f / profile.TotalMatches) : 0f;
            _statsText.text =
                $"<b>总对局数：</b>{profile.TotalMatches} 局    |    <b>胜场：</b><color=#94211D><b>{profile.TotalWins}</b></color> 局（胜率 {winRate:F1}%）    |    <b>最高连胜：</b>{profile.BestWinStreak}\n\n" +
                $"<b><color=#94211D>【各阵营结案获胜记录】</color></b>\n" +
                $"· 学生阵营：{profile.StudentWins} 次      · 犯人/共犯：{profile.CriminalWins} 次      · 感染者：{profile.InfectedWins} 次\n" +
                $"· 外星人：{profile.AlienWins} 次          · 归宅部：{profile.HomeGoerWins} 次";

            _masterSlider.SetValueWithoutNotify(profile.MasterVolume);
            _bgmSlider.SetValueWithoutNotify(profile.BgmVolume);
            _sfxSlider.SetValueWithoutNotify(profile.SfxVolume);
        }

        private void OnVolumeSliderChanged(float _)
        {
            AudioManager.EnsureInstance().SetVolumes(_masterSlider.value, _bgmSlider.value, _sfxSlider.value);
        }

        private void SaveCurrentAudioProfile()
        {
            var profile = SaveManager.LoadProfile(_config);
            profile.MasterVolume = _masterSlider.value;
            profile.BgmVolume = _bgmSlider.value;
            profile.SfxVolume = _sfxSlider.value;
            SaveManager.SaveProfile(profile);
            AudioManager.EnsureInstance().SetVolumes(profile.MasterVolume, profile.BgmVolume, profile.SfxVolume);
        }

        private void OnClickStartNew()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            SaveManager.ClearMatchSnapshot();
            SaveManager.LoadSavedMatchOnEnterTabletop = false;
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync("TabletopScene");
        }

        private void OnClickContinue()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            SaveManager.LoadSavedMatchOnEnterTabletop = true;
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync("TabletopScene");
        }

        private void OnClickQuit()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            Application.Quit();
        }
    }
}
