using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 主菜单场景总控：提供开始新局、断点继续游戏、一页式规则与 13 角色图鉴、战绩与音频设置、异常存档提示与安全退出。
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("主菜单布局参数（Inspector 可直接调优）")]
        [SerializeField] private float buttonSpacing = 18f;
        [SerializeField] private float buttonWidth = 340f;
        [SerializeField] private float buttonHeight = 60f;
        [SerializeField] private Transform backgroundCamera;

        private GameConfigSO _config;
        private Button _continueButton;
        private TMP_Text _continueSubtitle;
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
                float t = Time.time * 0.25f;
                backgroundCamera.position = new Vector3(Mathf.Sin(t) * 0.18f, 1.55f + Mathf.Cos(t * 0.7f) * 0.04f, -1.65f);
                backgroundCamera.LookAt(new Vector3(0f, 0.12f, 0.05f));
            }
        }

        private void BuildMenuUI()
        {
            // 左侧半透明暗幕衬托主标题与菜单按钮
            var leftGrad = UIStyleHelper.CreatePanel("MenuLeftColumn", transform, new Color(0.04f, 0.06f, 0.10f, 0.86f), addOutline: true).rectTransform;
            leftGrad.anchorMin = new Vector2(0f, 0f);
            leftGrad.anchorMax = new Vector2(0.38f, 1f);
            leftGrad.offsetMin = Vector2.zero;
            leftGrad.offsetMax = Vector2.zero;

            var title = UIStyleHelper.CreateText("GameTitle", leftGrad, "冰冷的她\n醒来之前", 66f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, bold: true);
            title.rectTransform.anchorMin = new Vector2(0.11f, 0.66f);
            title.rectTransform.anchorMax = new Vector2(0.92f, 0.90f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var sub = UIStyleHelper.CreateText("Subtitle", leftGrad, "Before She Awakens · Unity 3D 暗夜推理重制版\n圣莉莉旧校舍 4 人桌游 · 13 角色技能全实装", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.Left);
            sub.rectTransform.anchorMin = new Vector2(0.11f, 0.57f);
            sub.rectTransform.anchorMax = new Vector2(0.92f, 0.66f);
            sub.rectTransform.offsetMin = Vector2.zero;
            sub.rectTransform.offsetMax = Vector2.zero;

            // 主按钮组
            var btnContainer = UIStyleHelper.CreateRect("ButtonList", leftGrad);
            btnContainer.anchorMin = new Vector2(0.11f, 0.12f);
            btnContainer.anchorMax = new Vector2(0.89f, 0.54f);
            btnContainer.offsetMin = Vector2.zero;
            btnContainer.offsetMax = Vector2.zero;

            var vlg = btnContainer.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = buttonSpacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            var startBtn = UIStyleHelper.CreateButton("BtnNewMatch", btnContainer, "开始新的牌局", 24f, new Color(0.18f, 0.36f, 0.52f, 0.96f), OnClickStartNew);
            startBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);

            _continueButton = UIStyleHelper.CreateButton("BtnContinue", btnContainer, "继续上次牌局", 24f, new Color(0.18f, 0.42f, 0.32f, 0.96f), OnClickContinue);
            _continueButton.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);
            _continueSubtitle = _continueButton.GetComponentInChildren<TMP_Text>();

            var encycBtn = UIStyleHelper.CreateButton("BtnEncyclopedia", btnContainer, "规则速览与角色图鉴", 22f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _encyclopediaModal.SetActive(true);
            });
            encycBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);

            var setBtn = UIStyleHelper.CreateButton("BtnSettings", btnContainer, "战绩统计与音频设置", 22f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                RefreshSettingsModal();
                _settingsModal.SetActive(true);
            });
            setBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);

            var quitBtn = UIStyleHelper.CreateButton("BtnQuit", btnContainer, "退出游戏", 22f, new Color(0.36f, 0.15f, 0.18f, 0.96f), OnClickQuit);
            quitBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(buttonWidth, buttonHeight);

            // 异常/存档提示条
            var notice = UIStyleHelper.CreatePanel("NoticeBar", transform, new Color(0.48f, 0.20f, 0.16f, 0.95f), addOutline: true);
            notice.rectTransform.anchorMin = new Vector2(0.42f, 0.88f);
            notice.rectTransform.anchorMax = new Vector2(0.96f, 0.95f);
            notice.rectTransform.offsetMin = Vector2.zero;
            notice.rectTransform.offsetMax = Vector2.zero;
            _noticeText = UIStyleHelper.CreateText("NoticeTxt", notice.transform, "", 20f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            UIStyleHelper.StretchFull(_noticeText.rectTransform, 14f, 6f);
            _noticeBar = notice.gameObject;
            _noticeBar.SetActive(false);

            // 右下角操作提示
            var footer = UIStyleHelper.CreateText("FooterTip", transform, "操作：鼠标左键 3D 射线选牌 | 悬停查看高清卡面 | F2 答辩演示透视视角", 18f, UIStyleHelper.TextMuted, TextAlignmentOptions.Right);
            footer.rectTransform.anchorMin = new Vector2(0.42f, 0.02f);
            footer.rectTransform.anchorMax = new Vector2(0.97f, 0.07f);
            footer.rectTransform.offsetMin = Vector2.zero;
            footer.rectTransform.offsetMax = Vector2.zero;

            BuildEncyclopediaModal();
            BuildSettingsModal();
        }

        private void BuildEncyclopediaModal()
        {
            var bg = UIStyleHelper.CreatePanel("EncyclopediaBackdrop", transform, new Color(0.01f, 0.02f, 0.04f, 0.82f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _encyclopediaModal = bg.gameObject;

            var win = UIStyleHelper.CreatePanel("EncycWindow", bg.transform, UIStyleHelper.PanelBg, addOutline: true).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1460f, 860f);

            var title = UIStyleHelper.CreateText("Title", win, "角色图鉴（13 种角色 · 共 16 张牌）与 1→5 胜利优先度", 30f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            title.rectTransform.anchorMin = new Vector2(0.04f, 0.90f);
            title.rectTransform.anchorMax = new Vector2(0.96f, 0.97f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var gridRt = UIStyleHelper.CreateRect("CardGrid", win);
            gridRt.anchorMin = new Vector2(0.03f, 0.13f);
            gridRt.anchorMax = new Vector2(0.97f, 0.88f);
            gridRt.offsetMin = Vector2.zero;
            gridRt.offsetMax = Vector2.zero;

            var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(262f, 198f);
            grid.spacing = new Vector2(12f, 12f);
            grid.childAlignment = TextAnchor.UpperCenter;

            var specs = CardSpec.AllSpecs();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var item = UIStyleHelper.CreatePanel($"Item_{spec.ArtKey}", gridRt, UIStyleHelper.CardBg, addOutline: true);

                var thumbRt = UIStyleHelper.CreateRect("Thumb", item.transform);
                thumbRt.anchorMin = new Vector2(0.04f, 0.08f);
                thumbRt.anchorMax = new Vector2(0.42f, 0.92f);
                thumbRt.offsetMin = Vector2.zero;
                thumbRt.offsetMax = Vector2.zero;
                var thumb = thumbRt.gameObject.AddComponent<Image>();
                thumb.preserveAspect = true;
                thumb.sprite = ResourceLoader.LoadCardSprite(spec.Type);

                string desc = $"<b><color=#D4B475>{spec.DisplayName}</color></b> ×{spec.CopiesInFourPlayer}\n"
                            + $"<size=14><color=#5CC2D8>点数 {spec.Value} · 优先 {spec.VictoryPriority}</color></size>\n"
                            + $"<size=14>{spec.ShortAbility}</size>\n"
                            + $"<size=13><color=#B2B8C6>{spec.VictoryRule}</color></size>";
                var txt = UIStyleHelper.CreateText("Info", item.transform, desc, 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                txt.rectTransform.anchorMin = new Vector2(0.45f, 0.06f);
                txt.rectTransform.anchorMax = new Vector2(0.96f, 0.94f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var closeBtn = UIStyleHelper.CreateButton("CloseEncycBtn", win, "返回主菜单", 22f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _encyclopediaModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.03f);
            crt.anchorMax = new Vector2(0.5f, 0.03f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(240f, 54f);

            _encyclopediaModal.SetActive(false);
        }

        private void BuildSettingsModal()
        {
            var bg = UIStyleHelper.CreatePanel("SettingsBackdrop", transform, new Color(0.01f, 0.02f, 0.04f, 0.80f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _settingsModal = bg.gameObject;

            var win = UIStyleHelper.CreatePanel("SettingsWindow", bg.transform, UIStyleHelper.PanelBg, addOutline: true).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(820f, 640f);

            var title = UIStyleHelper.CreateText("Title", win, "战绩统计与音频设置", 30f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            title.rectTransform.anchorMin = new Vector2(0.05f, 0.87f);
            title.rectTransform.anchorMax = new Vector2(0.95f, 0.96f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            _statsText = UIStyleHelper.CreateText("Stats", win, "", 20f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _statsText.rectTransform.anchorMin = new Vector2(0.08f, 0.56f);
            _statsText.rectTransform.anchorMax = new Vector2(0.92f, 0.84f);
            _statsText.rectTransform.offsetMin = Vector2.zero;
            _statsText.rectTransform.offsetMax = Vector2.zero;

            _masterSlider = CreateVolumeSlider(win, "主音量 (AudioListener)", 0.44f, OnVolumeSliderChanged);
            _bgmSlider = CreateVolumeSlider(win, "背景音乐音量 (BGM)", 0.33f, OnVolumeSliderChanged);
            _sfxSlider = CreateVolumeSlider(win, "交互音效音量 (SFX)", 0.22f, OnVolumeSliderChanged);

            var resetBtn = UIStyleHelper.CreateButton("ResetSaveBtn", win, "重置全部本地存档", 20f, new Color(0.46f, 0.17f, 0.20f, 0.96f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                SaveManager.ResetAllSaves(_config);
                RefreshSettingsModal();
                RefreshMenuState();
            });
            var rrt = resetBtn.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.14f, 0.05f);
            rrt.anchorMax = new Vector2(0.46f, 0.14f);
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreateButton("CloseSetBtn", win, "保存并关闭", 22f, new Color(0.18f, 0.42f, 0.34f, 0.96f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                SaveCurrentAudioProfile();
                _settingsModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.54f, 0.05f);
            crt.anchorMax = new Vector2(0.86f, 0.14f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            _settingsModal.SetActive(false);
        }

        private Slider CreateVolumeSlider(Transform parent, string label, float anchorY, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var txt = UIStyleHelper.CreateText($"Lbl_{label}", parent, label, 20f, UIStyleHelper.AccentCyan, TextAlignmentOptions.Left);
            txt.rectTransform.anchorMin = new Vector2(0.08f, anchorY);
            txt.rectTransform.anchorMax = new Vector2(0.44f, anchorY + 0.07f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            var sliderGo = new GameObject($"Slider_{label}", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.46f, anchorY + 0.015f);
            srt.anchorMax = new Vector2(0.92f, anchorY + 0.055f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            var bg = UIStyleHelper.CreatePanel("Bg", srt, new Color(0.15f, 0.19f, 0.27f, 1f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);

            var fillArea = UIStyleHelper.CreateRect("FillArea", srt);
            UIStyleHelper.StretchFull(fillArea);
            var fill = UIStyleHelper.CreatePanel("Fill", fillArea, UIStyleHelper.AccentGold, addOutline: false);
            UIStyleHelper.StretchFull(fill.rectTransform);

            var handleArea = UIStyleHelper.CreateRect("HandleArea", srt);
            UIStyleHelper.StretchFull(handleArea);
            var handle = UIStyleHelper.CreatePanel("Handle", handleArea, UIStyleHelper.TextPrimary, addOutline: true);
            handle.rectTransform.sizeDelta = new Vector2(20f, 30f);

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
            if (_continueSubtitle != null)
            {
                _continueSubtitle.text = hasSave ? "继续上次牌局（已有自动存档）" : "继续上次牌局（暂无存档）";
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
                $"<b>各阵营获胜统计：</b>\n" +
                $"• 学生阵营：{profile.StudentWins} 次    • 犯人/共犯：{profile.CriminalWins} 次    • 感染者：{profile.InfectedWins} 次\n" +
                $"• 外星人：{profile.AlienWins} 次        • 归宅部：{profile.HomeGoerWins} 次";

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
