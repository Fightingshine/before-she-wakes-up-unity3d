using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 现代暗夜悬疑风格主菜单控制器：
    /// 采用无硬边渐变暗幕、官方标题艺术字 Logo、轻盈无框渐隐菜单项、圆角毛玻璃图鉴与音频战绩弹窗。
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("主菜单布局参数（Inspector 可直接调优）")]
        [SerializeField] private float buttonSpacing = 14f;
        [SerializeField] private float buttonWidth = 372f;
        [SerializeField] private float buttonHeight = 56f;
        [SerializeField] private Transform backgroundCamera;

        private GameConfigSO _config;
        private Button _continueButton;
        private TMP_Text _continueBadgeText;
        private GameObject _noticeBar;
        private TMP_Text _noticeText;

        private GameObject _encyclopediaModal;
        private GameObject _settingsModal;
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
                // 相机略向左偏视，将桌面的调和阵、油灯与散落手牌自然构图于画面右侧 60% 区域
                backgroundCamera.position = new Vector3(-0.28f + Mathf.Sin(t) * 0.12f, 1.48f + Mathf.Cos(t * 0.7f) * 0.03f, -1.62f);
                backgroundCamera.LookAt(new Vector3(-0.24f, 0.08f, 0.06f));
            }
        }

        private void BuildMenuUI()
        {
            // 1. 左侧无硬边渐变暗幕，让 3D 暗夜书桌自然融出黑暗
            var leftScrim = UIStyleHelper.CreateScrim("MenuLeftGradient", transform, "ui_gradient_left", new Color(1f, 1f, 1f, 0.96f), raycastTarget: false);
            leftScrim.rectTransform.anchorMin = new Vector2(0f, 0f);
            leftScrim.rectTransform.anchorMax = new Vector2(0.56f, 1f);
            leftScrim.rectTransform.offsetMin = Vector2.zero;
            leftScrim.rectTransform.offsetMax = Vector2.zero;

            // 2. 官方抠图标题艺术字 Logo（含 "冰冷的她醒来之前 · Embalming Girl" 与针筒纹饰）
            var logoSprite = ResourceLoader.LoadUISprite("title_logo");
            if (logoSprite != null)
            {
                var logoRt = UIStyleHelper.CreateRect("TitleLogo", transform);
                logoRt.anchorMin = new Vector2(0.042f, 0.675f);
                logoRt.anchorMax = new Vector2(0.455f, 0.895f);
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
                var fallbackTitle = UIStyleHelper.CreateText("GameTitle", transform, "冰冷的她醒来之前", 58f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, bold: true);
                fallbackTitle.rectTransform.anchorMin = new Vector2(0.055f, 0.72f);
                fallbackTitle.rectTransform.anchorMax = new Vector2(0.44f, 0.88f);
                fallbackTitle.rectTransform.offsetMin = Vector2.zero;
                fallbackTitle.rectTransform.offsetMax = Vector2.zero;
            }

            // 3. 精致渐隐香槟金分割线 + 低调副标题
            var div = UIStyleHelper.CreateGoldDivider("TitleDivider", transform, 0.72f);
            div.rectTransform.anchorMin = new Vector2(0.052f, 0.654f);
            div.rectTransform.anchorMax = new Vector2(0.39f, 0.660f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            var sub = UIStyleHelper.CreateText(
                "Subtitle",
                transform,
                "圣莉莉旧校舍暗夜推理  ·  4 人桌游  ·  13 角色技能全实装",
                16f,
                new Color(0.76f, 0.73f, 0.66f, 0.88f),
                TextAlignmentOptions.Left);
            sub.rectTransform.anchorMin = new Vector2(0.055f, 0.610f);
            sub.rectTransform.anchorMax = new Vector2(0.44f, 0.648f);
            sub.rectTransform.offsetMin = Vector2.zero;
            sub.rectTransform.offsetMax = Vector2.zero;

            // 4. 现代轻盈渐隐主菜单按钮组（无硬边框）
            var btnContainer = UIStyleHelper.CreateRect("ButtonList", transform);
            btnContainer.anchorMin = new Vector2(0.055f, 0.14f);
            btnContainer.anchorMax = new Vector2(0.36f, 0.565f);
            btnContainer.offsetMin = Vector2.zero;
            btnContainer.offsetMax = Vector2.zero;

            var vlg = btnContainer.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = buttonSpacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            var startBtn = UIStyleHelper.CreateGhostMenuButton(
                "BtnNewMatch",
                btnContainer,
                "开始新的牌局",
                UIStyleHelper.AccentGold,
                OnClickStartNew,
                out _,
                initialBadge: null,
                primary: true);
            startBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight + 4f);

            _continueButton = UIStyleHelper.CreateGhostMenuButton(
                "BtnContinue",
                btnContainer,
                "继续上次牌局",
                UIStyleHelper.AccentEmerald,
                OnClickContinue,
                out _continueBadgeText,
                initialBadge: "可继续",
                primary: false);
            _continueButton.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);

            var encycBtn = UIStyleHelper.CreateGhostMenuButton(
                "BtnEncyclopedia",
                btnContainer,
                "规则速览与角色图鉴",
                UIStyleHelper.AccentCyan,
                () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    _encyclopediaModal.SetActive(true);
                },
                out _);
            encycBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);

            var setBtn = UIStyleHelper.CreateGhostMenuButton(
                "BtnSettings",
                btnContainer,
                "战绩统计与音频设置",
                UIStyleHelper.TextMuted,
                () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    RefreshSettingsModal();
                    _settingsModal.SetActive(true);
                },
                out _);
            setBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);

            // 轻微视觉留白再放置退出按钮
            var spacer = UIStyleHelper.CreateRect("QuitSpacer", btnContainer);
            spacer.sizeDelta = new Vector2(buttonWidth, 8f);

            var quitBtn = UIStyleHelper.CreateGhostMenuButton(
                "BtnQuit",
                btnContainer,
                "退出游戏",
                UIStyleHelper.AccentCrimson,
                OnClickQuit,
                out _);
            quitBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight - 4f);

            // 5. 右上轻盈悬浮胶囊异常/存档提示条
            var notice = UIStyleHelper.CreatePill("NoticeBar", transform, 0.94f);
            notice.rectTransform.anchorMin = new Vector2(0.54f, 0.90f);
            notice.rectTransform.anchorMax = new Vector2(0.96f, 0.955f);
            notice.rectTransform.offsetMin = Vector2.zero;
            notice.rectTransform.offsetMax = Vector2.zero;

            var noticeDot = UIStyleHelper.CreateDot("NoticeDot", notice.transform, 10f, UIStyleHelper.AccentCrimson);
            noticeDot.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            noticeDot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            noticeDot.rectTransform.pivot = new Vector2(0f, 0.5f);
            noticeDot.rectTransform.anchoredPosition = new Vector2(18f, 0f);

            _noticeText = UIStyleHelper.CreateText("NoticeTxt", notice.transform, "", 17f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left);
            _noticeText.rectTransform.anchorMin = Vector2.zero;
            _noticeText.rectTransform.anchorMax = Vector2.one;
            _noticeText.rectTransform.offsetMin = new Vector2(38f, 4f);
            _noticeText.rectTransform.offsetMax = new Vector2(-18f, -4f);
            _noticeBar = notice.gameObject;
            _noticeBar.SetActive(false);

            // 6. 右下角克制操作提示
            var footer = UIStyleHelper.CreateText(
                "FooterTip",
                transform,
                "左键 3D 射线选牌  ·  悬停检视高清卡面  ·  F2 演示透视视角",
                15f,
                new Color(0.68f, 0.72f, 0.80f, 0.72f),
                TextAlignmentOptions.Right);
            footer.rectTransform.anchorMin = new Vector2(0.45f, 0.025f);
            footer.rectTransform.anchorMax = new Vector2(0.965f, 0.065f);
            footer.rectTransform.offsetMin = Vector2.zero;
            footer.rectTransform.offsetMax = Vector2.zero;

            BuildEncyclopediaModal();
            BuildSettingsModal();
        }

        private void BuildEncyclopediaModal()
        {
            var bg = UIStyleHelper.CreatePanel("EncyclopediaBackdrop", transform, new Color(0.015f, 0.02f, 0.035f, 0.80f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _encyclopediaModal = bg.gameObject;

            var win = UIStyleHelper.CreateGlassPanel("EncycWindow", bg.transform, 0.97f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1480f, 880f);

            var title = UIStyleHelper.CreateText("Title", win, "角色图鉴（13 种角色 · 共 16 张牌）与 1 → 5 胜利优先度", 28f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            title.rectTransform.anchorMin = new Vector2(0.05f, 0.91f);
            title.rectTransform.anchorMax = new Vector2(0.95f, 0.97f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var div = UIStyleHelper.CreateGoldDivider("HeaderDiv", win, 0.65f);
            div.rectTransform.anchorMin = new Vector2(0.22f, 0.90f);
            div.rectTransform.anchorMax = new Vector2(0.78f, 0.905f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            var gridRt = UIStyleHelper.CreateRect("CardGrid", win);
            gridRt.anchorMin = new Vector2(0.035f, 0.13f);
            gridRt.anchorMax = new Vector2(0.965f, 0.88f);
            gridRt.offsetMin = Vector2.zero;
            gridRt.offsetMax = Vector2.zero;

            var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(264f, 198f);
            grid.spacing = new Vector2(12f, 12f);
            grid.childAlignment = TextAnchor.UpperCenter;

            var specs = CardSpec.AllSpecs();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var item = UIStyleHelper.CreateRoundedPanel($"Item_{spec.ArtKey}", gridRt, new Color(0.095f, 0.116f, 0.162f, 0.92f));

                var thumbRt = UIStyleHelper.CreateRect("Thumb", item.transform);
                thumbRt.anchorMin = new Vector2(0.04f, 0.08f);
                thumbRt.anchorMax = new Vector2(0.42f, 0.92f);
                thumbRt.offsetMin = Vector2.zero;
                thumbRt.offsetMax = Vector2.zero;
                var thumb = thumbRt.gameObject.AddComponent<Image>();
                thumb.preserveAspect = true;
                thumb.sprite = ResourceLoader.LoadCardSprite(spec.Type);

                string desc = $"<b><color=#DFC086>{spec.DisplayName}</color></b> ×{spec.CopiesInFourPlayer}\n"
                            + $"<size=14><color=#74C8DC>点数 {spec.Value} · 优先 {spec.VictoryPriority}</color></size>\n"
                            + $"<size=14>{spec.ShortAbility}</size>\n"
                            + $"<size=13><color=#A4AEC0>{spec.VictoryRule}</color></size>";
                var txt = UIStyleHelper.CreateText("Info", item.transform, desc, 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                txt.rectTransform.anchorMin = new Vector2(0.45f, 0.06f);
                txt.rectTransform.anchorMax = new Vector2(0.96f, 0.94f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var closeBtn = UIStyleHelper.CreatePillButton("CloseEncycBtn", win, "返回主菜单", 19f, new Color(1f, 1f, 1f, 0.95f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _encyclopediaModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.035f);
            crt.anchorMax = new Vector2(0.5f, 0.035f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(220f, 48f);

            _encyclopediaModal.SetActive(false);
        }

        private void BuildSettingsModal()
        {
            var bg = UIStyleHelper.CreatePanel("SettingsBackdrop", transform, new Color(0.015f, 0.02f, 0.035f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _settingsModal = bg.gameObject;

            var win = UIStyleHelper.CreateGlassPanel("SettingsWindow", bg.transform, 0.97f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(820f, 620f);

            var title = UIStyleHelper.CreateText("Title", win, "战绩统计与音频设置", 28f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            title.rectTransform.anchorMin = new Vector2(0.05f, 0.87f);
            title.rectTransform.anchorMax = new Vector2(0.95f, 0.95f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var div = UIStyleHelper.CreateGoldDivider("SetDiv", win, 0.65f);
            div.rectTransform.anchorMin = new Vector2(0.18f, 0.855f);
            div.rectTransform.anchorMax = new Vector2(0.82f, 0.860f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            var statsCard = UIStyleHelper.CreateRoundedPanel("StatsCard", win, new Color(0.09f, 0.11f, 0.155f, 0.85f));
            statsCard.rectTransform.anchorMin = new Vector2(0.07f, 0.56f);
            statsCard.rectTransform.anchorMax = new Vector2(0.93f, 0.82f);
            statsCard.rectTransform.offsetMin = Vector2.zero;
            statsCard.rectTransform.offsetMax = Vector2.zero;

            _statsText = UIStyleHelper.CreateText("Stats", statsCard.transform, "", 19f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            UIStyleHelper.StretchFull(_statsText.rectTransform, 22f, 16f);

            _masterSlider = CreateVolumeSlider(win, "主音量 (Master)", 0.43f, OnVolumeSliderChanged);
            _bgmSlider = CreateVolumeSlider(win, "背景音乐 (BGM)", 0.32f, OnVolumeSliderChanged);
            _sfxSlider = CreateVolumeSlider(win, "交互音效 (SFX)", 0.21f, OnVolumeSliderChanged);

            var resetBtn = UIStyleHelper.CreateButton("ResetSaveBtn", win, "重置本地存档", 19f, UIStyleHelper.ButtonAccentWine, () =>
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

            var closeBtn = UIStyleHelper.CreateButton("CloseSetBtn", win, "保存并关闭", 19f, UIStyleHelper.ButtonAccentJade, () =>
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
            var txt = UIStyleHelper.CreateText($"Lbl_{label}", parent, label, 19f, UIStyleHelper.TextMuted, TextAlignmentOptions.Left);
            txt.rectTransform.anchorMin = new Vector2(0.08f, anchorY);
            txt.rectTransform.anchorMax = new Vector2(0.40f, anchorY + 0.07f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            var sliderGo = new GameObject($"Slider_{label}", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.42f, anchorY + 0.022f);
            srt.anchorMax = new Vector2(0.91f, anchorY + 0.044f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            var bg = UIStyleHelper.CreateTintedPill("Bg", srt, new Color(0.16f, 0.20f, 0.28f, 0.95f));
            UIStyleHelper.StretchFull(bg.rectTransform);

            var fillArea = UIStyleHelper.CreateRect("FillArea", srt);
            UIStyleHelper.StretchFull(fillArea);
            var fill = UIStyleHelper.CreateTintedPill("Fill", fillArea, UIStyleHelper.AccentGold);
            UIStyleHelper.StretchFull(fill.rectTransform);

            var handleArea = UIStyleHelper.CreateRect("HandleArea", srt);
            UIStyleHelper.StretchFull(handleArea);
            var handle = UIStyleHelper.CreateDot("Handle", handleArea, 24f, UIStyleHelper.TextPrimary);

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
                $"<b>总对局数：</b>{profile.TotalMatches} 局    |    <b>胜场：</b>{profile.TotalWins} 局（胜率 {winRate:F1}%）    |    <b>最高连胜：</b>{profile.BestWinStreak}\n\n" +
                $"<b><color=#DFC086>各阵营获胜统计</color></b>\n" +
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
