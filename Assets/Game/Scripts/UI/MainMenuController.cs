using System;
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
        private TMP_Text _replayBadgeText;
        private GameObject _noticeBar;
        private TMP_Text _noticeText;

        private GameObject _encyclopediaModal;
        private UIMotionJuice _encyclopediaJuice;
        private GameObject _settingsModal;
        private UIMotionJuice _settingsJuice;
        private GameObject _replayArchiveModal;
        private UIMotionJuice _replayArchiveJuice;
        private GameObject _playerCountModal;
        private UIMotionJuice _playerCountJuice;
        private RectTransform _replayListContent;
        private TMP_Text _replayEmptyText;
        private TMP_Text _replayCountText;
        private TMP_Text _statsText;

        private Slider _masterSlider;
        private Slider _bgmSlider;
        private Slider _sfxSlider;
        private LanRoomPanel _lanRoomPanel;

        public void BindBackgroundCamera(Transform cam)
        {
            backgroundCamera = cam;
        }

        private void Start()
        {
            if (QualitySettings.antiAliasing < 4) QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;

            RemoveCoverCharacters();

            _config = ResourceLoader.LoadGameConfig();
            AudioManager.EnsureInstance().PlayBgm();
            BuildMenuUI();
            RefreshMenuState();
            if (LanRoomConnection.Existing is LanRoomConnection lan && (lan.HasRoom || lan.ShowLobbyOnMain)) OpenLanRooms();
        }

        private static void RemoveCoverCharacters()
        {
            var studentsGroup = GameObject.Find("SeatedStudents");
            if (studentsGroup != null)
            {
                Destroy(studentsGroup);
            }
            var seated = FindObjectsOfType<SeatedStudentController>(includeInactive: true);
            for (int i = 0; i < seated.Length; i++)
            {
                if (seated[i] != null) Destroy(seated[i].gameObject);
            }
        }

        private void Update()
        {
            if (backgroundCamera != null)
            {
                float t = Time.time * 0.22f;
                backgroundCamera.position = new Vector3(-0.46f + Mathf.Sin(t) * 0.08f, 0.98f + Mathf.Cos(t * 0.7f) * 0.02f, -1.94f);
                backgroundCamera.LookAt(new Vector3(0.20f, 0.34f, 0.50f));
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

            // 3. 精致渐隐古铜金线（去掉多余说明小字，保持高级电影感留白）
            var div = UIStyleHelper.CreateGoldDivider("TitleDivider", transform, 0.72f);
            div.rectTransform.anchorMin = new Vector2(0.048f, 0.648f);
            div.rectTransform.anchorMax = new Vector2(0.40f, 0.654f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            // 4. 七枚微错落「手撕熏黑牛皮纸档案签」按钮（独立锚点以支持自由右滑 + 微妙自然纸张倾角）
            float stepY = Mathf.Min(tagStepY, 61f);
            var tagRoot = UIStyleHelper.CreateRect("ArchiveTagList", transform);
            tagRoot.anchorMin = new Vector2(0.048f, 0.625f);
            tagRoot.anchorMax = new Vector2(0.048f, 0.625f);
            tagRoot.pivot = new Vector2(0f, 1f);
            tagRoot.anchoredPosition = Vector2.zero;
            tagRoot.sizeDelta = new Vector2(440f, 470f);

            var startBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnNewMatch", tagRoot, "开始新的牌局", OnClickStartNew,
                out _, initialBadge: null, withWaxSeal: true, restTiltDeg: 0.6f);
            PlaceTag(startBtn.GetComponent<RectTransform>(), 0f, 0f, 404f, 62f);

            _continueButton = UIStyleHelper.CreatePaperTagButton(
                "BtnContinue", tagRoot, "继续上次牌局", OnClickContinue,
                out _continueBadgeText, initialBadge: "可继续", withWaxSeal: false, restTiltDeg: -0.5f);
            PlaceTag(_continueButton.GetComponent<RectTransform>(), 8f, -68f, 386f, 54f);

            var lanBtn = UIStyleHelper.CreatePaperTagButton("BtnLanRooms", tagRoot, "局域网联机", OpenLanRooms,
                out _, initialBadge: null, withWaxSeal: false, restTiltDeg: 0.25f);
            PlaceTag(lanBtn.GetComponent<RectTransform>(), 4f, -68f - stepY, 382f, 54f);

            var replayBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnReplayArchive", tagRoot, "对局复盘档案", OpenReplayArchive,
                out _replayBadgeText, initialBadge: "0 局", withWaxSeal: false, restTiltDeg: -0.35f);
            PlaceTag(replayBtn.GetComponent<RectTransform>(), 8f, -68f - stepY * 2f, 382f, 54f);

            var encycBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnEncyclopedia", tagRoot, "规则速览与角色图鉴", () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    _encyclopediaModal.SetActive(true);
                    _encyclopediaJuice?.PlayPopIn(0.92f);
                },
                out _, initialBadge: null, withWaxSeal: false, restTiltDeg: 0.45f);
            PlaceTag(encycBtn.GetComponent<RectTransform>(), 4f, -68f - stepY * 3f, 382f, 54f);

            var setBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnSettings", tagRoot, "战绩统计与音频设置", () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    RefreshSettingsModal();
                    _settingsModal.SetActive(true);
                    _settingsJuice?.PlayPopIn(0.92f);
                },
                out _, initialBadge: null, withWaxSeal: false, restTiltDeg: -0.4f);
            PlaceTag(setBtn.GetComponent<RectTransform>(), 10f, -68f - stepY * 4f, 378f, 54f);

            var quitBtn = UIStyleHelper.CreatePaperTagButton(
                "BtnQuit", tagRoot, "离开旧校舍", OnClickQuit,
                out _, initialBadge: null, withWaxSeal: false, restTiltDeg: 0.3f);
            PlaceTag(quitBtn.GetComponent<RectTransform>(), 6f, -68f - stepY * 5f - 8f, 344f, 50f);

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

            BuildEncyclopediaModal();
            BuildSettingsModal();
            BuildReplayArchiveModal();
            BuildPlayerCountModal();
        }

        private void OpenLanRooms()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            if (_lanRoomPanel == null) _lanRoomPanel = LanRoomPanel.Create(transform);
            _lanRoomPanel.Open();
        }

        private void OpenReplayArchive()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            RefreshReplayArchiveModal();
            _replayArchiveModal.SetActive(true);
            _replayArchiveModal.transform.SetAsLastSibling();
            _replayArchiveJuice?.PlayPopIn(0.92f);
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
        /// 黑曜胡桃木与复古黄铜牌桌风：角色调查图鉴。
        /// </summary>
        private void BuildEncyclopediaModal()
        {
            var bg = UIStyleHelper.CreatePanel("EncyclopediaBackdrop", transform, new Color(0.02f, 0.015f, 0.012f, 0.84f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _encyclopediaModal = bg.gameObject;

            var win = UIStyleHelper.CreateObsidianModal("EncycWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1460f, 840f);
            win.anchoredPosition = new Vector2(0f, -14f);
            _encyclopediaJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _encyclopediaJuice.HoverScale = 1f;

            // 破框书法艺术字主标「角色档案」
            var artTitle = UIStyleHelper.CreateArtTitleBanner("CodexArtTitle", win, "ui_arttitle_codex");
            artTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            artTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            artTitle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            artTitle.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            artTitle.rectTransform.sizeDelta = new Vector2(340f, 160f);

            var seal = UIStyleHelper.CreateIcon("DossierSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-38f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(52f, 52f);
            seal.color = new Color(1f, 1f, 1f, 0.86f);

            var subTitle = UIStyleHelper.CreateText("SubTitle", win, "圣莉莉旧校舍 · 全盒 25 张 / 13 角色 · 3人(18张/调和6) · 4人(24张/调和8) · 5人(25张/调和8) · 6人(24张/调和7)", 15f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: false, useSerif: true);
            subTitle.rectTransform.anchorMin = new Vector2(0.08f, 0.868f);
            subTitle.rectTransform.anchorMax = new Vector2(0.92f, 0.912f);
            subTitle.rectTransform.offsetMin = Vector2.zero;
            subTitle.rectTransform.offsetMax = Vector2.zero;

            var ruleLine = UIStyleHelper.CreateGoldDivider("HeaderRule", win, 0.52f);
            ruleLine.rectTransform.anchorMin = new Vector2(0.14f, 0.862f);
            ruleLine.rectTransform.anchorMax = new Vector2(0.86f, 0.865f);
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;

            // 下凹深绒布内盘承托全部 13 张牌鉴
            var tray = UIStyleHelper.CreateVelvetTray("CodexTray", win, 0.96f);
            tray.rectTransform.anchorMin = new Vector2(0.034f, 0.124f);
            tray.rectTransform.anchorMax = new Vector2(0.966f, 0.852f);
            tray.rectTransform.offsetMin = Vector2.zero;
            tray.rectTransform.offsetMax = Vector2.zero;

            var gridRt = UIStyleHelper.CreateRect("CardGrid", tray.transform);
            UIStyleHelper.StretchFull(gridRt, 14f, 12f);

            var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(256f, 184f);
            grid.spacing = new Vector2(10f, 10f);
            grid.childAlignment = TextAnchor.UpperCenter;

            var specs = CardSpec.AllSpecs();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                Color plateTint = GetCodexPlateTint(spec.Type);
                var item = UIStyleHelper.CreateSuspectPlate($"Item_{spec.ArtKey}", gridRt, plateTint);
                item.raycastTarget = false;

                var thumbRt = UIStyleHelper.CreateRect("Thumb", item.transform);
                thumbRt.anchorMin = new Vector2(0.04f, 0.06f);
                thumbRt.anchorMax = new Vector2(0.44f, 0.94f);
                thumbRt.offsetMin = Vector2.zero;
                thumbRt.offsetMax = Vector2.zero;
                var thumb = thumbRt.gameObject.AddComponent<Image>();
                thumb.preserveAspect = true;
                thumb.sprite = ResourceLoader.LoadCardSprite(spec.Type);
                thumb.raycastTarget = false;

                string countNote = spec.Type == CardType.Book
                    ? "×2<size=11.5><color=#C8B89A>(5人×3)</color></size>"
                    : (spec.Type == CardType.Accomplice
                        ? "×1<size=11.5><color=#C8B89A>(3人移出)</color></size>"
                        : $"×{spec.CopiesInFourPlayer}");
                string desc = $"<b><color=#F8E8C8>{spec.DisplayName}</color></b> <color=#E87A72>{countNote}</color>\n"
                            + $"<size=13.5><color=#8CC8E4>手掌 {spec.Value} · 优先 {spec.VictoryPriority}</color></size>\n"
                            + $"<size=13><color=#EFE6D5>{spec.ShortAbility}</color></size>\n"
                            + $"<size=12><color=#B8AB98>{spec.VictoryRule}</color></size>";
                var txt = UIStyleHelper.CreateText("Info", item.transform, desc, 15.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                txt.rectTransform.anchorMin = new Vector2(0.46f, 0.06f);
                txt.rectTransform.anchorMax = new Vector2(0.96f, 0.94f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var closeBtn = UIStyleHelper.CreateButton("CloseEncycBtn", win, "合上角色档案", 18.5f, new Color(0.30f, 0.24f, 0.19f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _encyclopediaModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.044f);
            crt.anchorMax = new Vector2(0.5f, 0.044f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(246f, 48f);

            _encyclopediaModal.SetActive(false);
        }

        private static Color GetCodexPlateTint(CardType type)
        {
            switch (type)
            {
                case CardType.Prisoner:
                case CardType.Accomplice:
                    return new Color(0.34f, 0.17f, 0.17f, 0.96f);
                case CardType.InfectedPerson:
                    return new Color(0.17f, 0.27f, 0.22f, 0.96f);
                case CardType.Alien:
                    return new Color(0.24f, 0.19f, 0.31f, 0.96f);
                case CardType.HomeGoer:
                    return new Color(0.20f, 0.24f, 0.30f, 0.96f);
                default:
                    return new Color(0.24f, 0.21f, 0.18f, 0.96f);
            }
        }

        /// <summary>
        /// 黑曜胡桃木与复古黄铜牌桌风：战绩记录与音频设置。
        /// </summary>
        private void BuildSettingsModal()
        {
            var bg = UIStyleHelper.CreatePanel("SettingsBackdrop", transform, new Color(0.02f, 0.015f, 0.012f, 0.82f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _settingsModal = bg.gameObject;

            var win = UIStyleHelper.CreateObsidianModal("SettingsWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(800f, 560f);
            _settingsJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _settingsJuice.HoverScale = 1f;

            var seal = UIStyleHelper.CreateIcon("SetSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-36f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(48f, 48f);
            seal.color = new Color(1f, 1f, 1f, 0.84f);

            var title = UIStyleHelper.CreateText("Title", win, "对局履历与音频设定", 27f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.08f, 0.848f);
            title.rectTransform.anchorMax = new Vector2(0.92f, 0.932f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var ruleLine = UIStyleHelper.CreateGoldDivider("SetRule", win, 0.58f);
            ruleLine.rectTransform.anchorMin = new Vector2(0.14f, 0.835f);
            ruleLine.rectTransform.anchorMax = new Vector2(0.86f, 0.839f);
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;

            // 下凹深绒布战绩盘
            var statsTray = UIStyleHelper.CreateVelvetTray("StatsTray", win, 0.95f);
            statsTray.rectTransform.anchorMin = new Vector2(0.06f, 0.540f);
            statsTray.rectTransform.anchorMax = new Vector2(0.94f, 0.812f);
            statsTray.rectTransform.offsetMin = Vector2.zero;
            statsTray.rectTransform.offsetMax = Vector2.zero;

            _statsText = UIStyleHelper.CreateText("Stats", statsTray.transform, "", 17.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft);
            UIStyleHelper.StretchFull(_statsText.rectTransform, 24f, 12f);

            // 嵌入式音频控制铭牌
            var audioPlate = UIStyleHelper.CreateSuspectPlate("AudioPlate", win, new Color(0.22f, 0.19f, 0.17f, 0.94f));
            audioPlate.rectTransform.anchorMin = new Vector2(0.06f, 0.192f);
            audioPlate.rectTransform.anchorMax = new Vector2(0.94f, 0.512f);
            audioPlate.rectTransform.offsetMin = Vector2.zero;
            audioPlate.rectTransform.offsetMax = Vector2.zero;

            _masterSlider = CreateVolumeSlider(audioPlate.transform, "主音量 (Master)", 0.68f, OnVolumeSliderChanged);
            _bgmSlider = CreateVolumeSlider(audioPlate.transform, "背景音乐 (BGM)", 0.37f, OnVolumeSliderChanged);
            _sfxSlider = CreateVolumeSlider(audioPlate.transform, "交互音效 (SFX)", 0.06f, OnVolumeSliderChanged);

            var resetBtn = UIStyleHelper.CreateButton("ResetSaveBtn", win, "销毁本地档案", 18f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                SaveManager.ResetAllSaves(_config);
                RefreshSettingsModal();
                RefreshMenuState();
            });
            var rrt = resetBtn.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.13f, 0.062f);
            rrt.anchorMax = new Vector2(0.45f, 0.152f);
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreateButton("CloseSetBtn", win, "保存并合上", 18f, UIStyleHelper.ButtonAccentJade, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                SaveCurrentAudioProfile();
                _settingsModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.55f, 0.062f);
            crt.anchorMax = new Vector2(0.87f, 0.152f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            _settingsModal.SetActive(false);
        }

        /// <summary>
        /// 黑曜胡桃木与复古黄铜牌桌风：最近 20 局单人/联机复盘档案库。
        /// </summary>
        private void BuildReplayArchiveModal()
        {
            var bg = UIStyleHelper.CreatePanel("ReplayArchiveBackdrop", transform, new Color(0.02f, 0.015f, 0.012f, 0.84f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _replayArchiveModal = bg.gameObject;

            var win = UIStyleHelper.CreateObsidianModal("ReplayArchiveWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1060f, 700f);
            _replayArchiveJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _replayArchiveJuice.HoverScale = 1f;

            var seal = UIStyleHelper.CreateIcon("ReplaySeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-36f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(50f, 50f);
            seal.color = new Color(1f, 1f, 1f, 0.84f);

            var title = UIStyleHelper.CreateText("Title", win, "圣莉莉旧校舍 · 对局复盘档案", 27f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.08f, 0.876f);
            title.rectTransform.anchorMax = new Vector2(0.92f, 0.946f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            _replayCountText = UIStyleHelper.CreateText("SubCount", win, "", 14.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center, useSerif: true);
            _replayCountText.rectTransform.anchorMin = new Vector2(0.08f, 0.834f);
            _replayCountText.rectTransform.anchorMax = new Vector2(0.92f, 0.875f);
            _replayCountText.rectTransform.offsetMin = Vector2.zero;
            _replayCountText.rectTransform.offsetMax = Vector2.zero;

            var ruleLine = UIStyleHelper.CreateGoldDivider("ReplayRule", win, 0.58f);
            ruleLine.rectTransform.anchorMin = new Vector2(0.12f, 0.824f);
            ruleLine.rectTransform.anchorMax = new Vector2(0.88f, 0.828f);
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;

            var tray = UIStyleHelper.CreateVelvetTray("ReplayListTray", win, 0.96f);
            tray.rectTransform.anchorMin = new Vector2(0.042f, 0.148f);
            tray.rectTransform.anchorMax = new Vector2(0.958f, 0.810f);
            tray.rectTransform.offsetMin = Vector2.zero;
            tray.rectTransform.offsetMax = Vector2.zero;

            var scrollGo = new GameObject("ReplayScroll", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(tray.transform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            UIStyleHelper.StretchFull(scrollRt, 10f, 10f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollRt, false);
            var vpRt = viewport.GetComponent<RectTransform>();
            UIStyleHelper.StretchFull(vpRt);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpRt, false);
            _replayListContent = contentGo.GetComponent<RectTransform>();
            _replayListContent.anchorMin = new Vector2(0f, 1f);
            _replayListContent.anchorMax = new Vector2(1f, 1f);
            _replayListContent.pivot = new Vector2(0.5f, 1f);
            _replayListContent.anchoredPosition = Vector2.zero;
            _replayListContent.sizeDelta = Vector2.zero;

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(8, 8, 6, 8);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = vpRt;
            scroll.content = _replayListContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            _replayEmptyText = UIStyleHelper.CreateText(
                "EmptyHint",
                tray.transform,
                "暂无已保存的对局复盘档案\n完成任意一局单人或联机对局后将自动归档（保留最近 20 局）",
                18f,
                UIStyleHelper.TextMuted,
                TextAlignmentOptions.Center,
                useSerif: true);
            UIStyleHelper.StretchFull(_replayEmptyText.rectTransform, 40f, 40f);

            var closeBtn = UIStyleHelper.CreateButton("CloseReplayBtn", win, "合上复盘档案", 18.5f, new Color(0.30f, 0.24f, 0.19f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _replayArchiveModal.SetActive(false);
            });
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.050f);
            crt.anchorMax = new Vector2(0.5f, 0.050f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(246f, 48f);

            _replayArchiveModal.SetActive(false);
        }

        private void RefreshReplayArchiveModal()
        {
            var list = ReplayStorage.LoadIndex();
            UpdateReplayMenuBadge(list.Count);
            if (_replayCountText != null)
            {
                _replayCountText.text = $"已归档 {list.Count} / {ReplayDiskStore.DefaultMaxRecords} 局 · 支持 3～6 人单人/联机上帝视角与全席回溯";
            }

            if (_replayListContent == null) return;
            UIStyleHelper.ClearChildren(_replayListContent);

            bool empty = list.Count == 0;
            if (_replayEmptyText != null) _replayEmptyText.gameObject.SetActive(empty);
            if (empty) return;

            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                Color tint = item.LocalPlayerWon
                    ? new Color(0.24f, 0.27f, 0.21f, 0.96f)
                    : new Color(0.26f, 0.19f, 0.19f, 0.96f);
                var row = UIStyleHelper.CreateSuspectPlate($"ReplayRow_{i}", _replayListContent, tint);
                row.raycastTarget = false;
                var le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 82f;
                le.minHeight = 82f;

                string timeStr = DateTimeOffset.TryParse(item.RecordedAtUtc, out var parsedUtc)
                    ? parsedUtc.ToLocalTime().ToString("MM-dd HH:mm")
                    : "--";
                string seatSummary = item.SeatNames != null && item.SeatNames.Length > 0
                    ? string.Join(" / ", item.SeatNames)
                    : string.Empty;
                int playerCount = MatchRulePreset.IsSupported(item.PlayerCount) ? item.PlayerCount : GameState.DefaultPlayerCount;
                string seatsTag = $"<color=#C9B382>[{playerCount}人局]</color>";
                string modeTag = item.IsLanMatch
                    ? $"<color=#8CC8E4>[联机{(string.IsNullOrEmpty(item.RoomName) ? string.Empty : " · " + item.RoomName)}]</color>"
                    : "<color=#E6CFA0>[单人]</color>";
                string resTag = item.LocalPlayerWon
                    ? "<color=#7EE09B><b>[胜]</b></color>"
                    : "<color=#F0867E><b>[败]</b></color>";
                string info = $"{modeTag} {seatsTag} {resTag} <color=#FAF0DC><b>{item.Headline}</b></color>   <size=13.5><color=#B8AB98>{timeStr}</color></size>\n"
                    + $"<size=14><color=#D2C6B2>{seatSummary}</color>   <color=#A69A88>·   {item.TotalTurns} 回合 / {item.FrameCount} 步</color></size>";

                var txt = UIStyleHelper.CreateText("Info", row.transform, info, 16.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, useSerif: true);
                txt.rectTransform.anchorMin = new Vector2(0.025f, 0.08f);
                txt.rectTransform.anchorMax = new Vector2(0.71f, 0.92f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
                txt.enableWordWrapping = true;

                string replayId = item.ReplayId;
                var watchBtn = UIStyleHelper.CreateButton("WatchBtn", row.transform, "进入复盘", 16f, new Color(0.52f, 0.37f, 0.16f, 0.98f), () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    var record = ReplayStorage.LoadById(replayId);
                    if (record == null || record.Frames == null || record.Frames.Count == 0)
                    {
                        RefreshReplayArchiveModal();
                        return;
                    }
                    ReplayLaunchContext.SetPending(record, ReplayReturnTarget.MainMenu);
                    SceneTransitionOverlay.EnsureInstance().LoadSceneAsync(MatchRulePreset.GetSceneName(record.EffectivePlayerCount));
                }, useSerif: true);
                var wrt = watchBtn.GetComponent<RectTransform>();
                wrt.anchorMin = new Vector2(0.725f, 0.19f);
                wrt.anchorMax = new Vector2(0.875f, 0.81f);
                wrt.offsetMin = Vector2.zero;
                wrt.offsetMax = Vector2.zero;

                var delBtn = UIStyleHelper.CreateButton("DelBtn", row.transform, "删除", 15.5f, UIStyleHelper.ButtonAccentWine, () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    ReplayStorage.Delete(replayId);
                    RefreshReplayArchiveModal();
                }, useSerif: true);
                var drt = delBtn.GetComponent<RectTransform>();
                drt.anchorMin = new Vector2(0.89f, 0.19f);
                drt.anchorMax = new Vector2(0.975f, 0.81f);
                drt.offsetMin = Vector2.zero;
                drt.offsetMax = Vector2.zero;
            }
        }

        private void UpdateReplayMenuBadge(int count)
        {
            if (_replayBadgeText == null) return;
            _replayBadgeText.text = count > 0 ? $"{count} 局" : "暂无";
            _replayBadgeText.color = count > 0 ? UIStyleHelper.AccentGold : UIStyleHelper.TextMuted;
        }

        private Slider CreateVolumeSlider(Transform parent, string label, float anchorY, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var txt = UIStyleHelper.CreateText($"Lbl_{label}", parent, label, 17.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            txt.rectTransform.anchorMin = new Vector2(0.05f, anchorY);
            txt.rectTransform.anchorMax = new Vector2(0.38f, anchorY + 0.25f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            var sliderGo = new GameObject($"Slider_{label}", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.40f, anchorY + 0.085f);
            srt.anchorMax = new Vector2(0.94f, anchorY + 0.165f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            var bg = UIStyleHelper.CreateTintedPill("Bg", srt, new Color(0.09f, 0.075f, 0.065f, 0.92f));
            UIStyleHelper.StretchFull(bg.rectTransform);

            var fillArea = UIStyleHelper.CreateRect("FillArea", srt);
            UIStyleHelper.StretchFull(fillArea);
            var fill = UIStyleHelper.CreateTintedPill("Fill", fillArea, new Color(0.76f, 0.54f, 0.25f, 0.96f));
            UIStyleHelper.StretchFull(fill.rectTransform);

            var handleArea = UIStyleHelper.CreateRect("HandleArea", srt);
            UIStyleHelper.StretchFull(handleArea);
            var handle = UIStyleHelper.CreateDot("Handle", handleArea, 22f, UIStyleHelper.AccentGold);

            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        private void BuildPlayerCountModal()
        {
            var bg = UIStyleHelper.CreatePanel("PlayerCountBackdrop", transform, new Color(0.02f, 0.015f, 0.012f, 0.84f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _playerCountModal = bg.gameObject;

            var win = UIStyleHelper.CreateObsidianModal("PlayerCountWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1260f, 552f);
            _playerCountJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _playerCountJuice.HoverScale = 1f;

            var seal = UIStyleHelper.CreateIcon("ModeSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-36f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(50f, 50f);
            seal.color = new Color(1f, 1f, 1f, 0.84f);

            var title = UIStyleHelper.CreateText("Title", win, "选择牌局人数与圣莉莉旧校舍场景", 28f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0.08f, 0.836f);
            title.rectTransform.anchorMax = new Vector2(0.92f, 0.930f);
            title.rectTransform.offsetMin = Vector2.zero;
            title.rectTransform.offsetMax = Vector2.zero;

            var sub = UIStyleHelper.CreateText("Sub", win, "每种人数均配独立 360° 实景房间、定制对称牌桌与对应官方牌库规则", 15f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center, useSerif: true);
            sub.rectTransform.anchorMin = new Vector2(0.08f, 0.776f);
            sub.rectTransform.anchorMax = new Vector2(0.92f, 0.834f);
            sub.rectTransform.offsetMin = Vector2.zero;
            sub.rectTransform.offsetMax = Vector2.zero;

            var ruleLine = UIStyleHelper.CreateGoldDivider("ModeRule", win, 0.58f);
            ruleLine.rectTransform.anchorMin = new Vector2(0.10f, 0.760f);
            ruleLine.rectTransform.anchorMax = new Vector2(0.90f, 0.766f);
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;

            var tray = UIStyleHelper.CreateVelvetTray("ModeCardsTray", win, 0.96f);
            tray.rectTransform.anchorMin = new Vector2(0.038f, 0.186f);
            tray.rectTransform.anchorMax = new Vector2(0.962f, 0.742f);
            tray.rectTransform.offsetMin = Vector2.zero;
            tray.rectTransform.offsetMax = Vector2.zero;

            var row = UIStyleHelper.CreateRect("CardsRow", tray.transform);
            UIStyleHelper.StretchFull(row, 16f, 14f);
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            (int seats, string tableNote, string ruleNote, Color tint)[] cards =
            {
                (3, "正圆药剂胡桃木桌", "移出共犯等7张 · 紧节奏三人推理", new Color(0.16f, 0.27f, 0.26f, 0.98f)),
                (4, "经典维多利亚方桌", "标准 24 张官方局 · 平衡博弈体验", new Color(0.28f, 0.22f, 0.17f, 0.98f)),
                (5, "正五边形图书长桌", "全盒 25 张齐上阵 · 3 张图书委员", new Color(0.32f, 0.17f, 0.19f, 0.98f)),
                (6, "正六边形议事圆桌", "24 张各 4 张底牌 · 6 席高密暗战", new Color(0.19f, 0.21f, 0.29f, 0.98f))
            };

            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                var preset = MatchRulePreset.ForPlayerCount(c.seats);
                int capturedSeats = c.seats;
                string label =
                    $"<size=28><b><color=#F8E2B0>{preset.PlayerCount} 人局</color></b></size>\n" +
                    $"<size=19><b><color=#FAF0DC>{preset.RoomTitle}</color></b></size>\n\n" +
                    $"<size=14.5><color=#9BD6DE>{c.tableNote}</color></size>\n" +
                    $"<size=14><color=#E8DCC6>{preset.DeckSize} 张牌 · 每人 {preset.InitialHandSize} 张</color></size>\n" +
                    $"<size=14><color=#F0CA7E>调和目标 ≥ {preset.DefaultPreservationThreshold} 点</color></size>\n\n" +
                    $"<size=13><color=#BFB29E>{c.ruleNote}</color></size>";

                var btn = UIStyleHelper.CreateButton($"BtnStart_{c.seats}P", row, label, 16f, c.tint, () =>
                {
                    StartNewMatchWithPlayerCount(capturedSeats);
                }, useSerif: true);
                var juice = btn.gameObject.GetComponent<UIMotionJuice>();
                if (juice != null) juice.HoverScale = 1.04f;
            }

            var closeBtn = UIStyleHelper.CreateButton("CloseModeBtn", win, "返回主菜单", 18f, new Color(0.30f, 0.24f, 0.19f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _playerCountModal.SetActive(false);
            }, useSerif: true);
            var crt = closeBtn.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.058f);
            crt.anchorMax = new Vector2(0.5f, 0.058f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(236f, 48f);

            _playerCountModal.SetActive(false);
        }

        private void StartNewMatchWithPlayerCount(int playerCount)
        {
            AudioManager.EnsureInstance().PlayUiClick();
            int resolved = MatchRulePreset.ClampPlayerCount(playerCount);
            if (_playerCountModal != null) _playerCountModal.SetActive(false);
            SaveManager.ClearMatchSnapshot();
            SaveManager.LoadSavedMatchOnEnterTabletop = false;
            SaveManager.SelectedPlayerCountForNewMatch = resolved;
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync(MatchRulePreset.GetSceneName(resolved));
        }

        private void RefreshMenuState()
        {
            bool hasSave = SaveManager.HasActiveMatchSnapshot();
            if (_continueButton != null) _continueButton.interactable = hasSave;
            if (_continueBadgeText != null)
            {
                if (hasSave)
                {
                    int savedSeats = SaveManager.PeekSnapshotPlayerCount();
                    _continueBadgeText.text = $"{savedSeats}人局";
                    _continueBadgeText.color = UIStyleHelper.AccentEmerald;
                }
                else
                {
                    _continueBadgeText.text = "无存档";
                    _continueBadgeText.color = UIStyleHelper.TextMuted;
                }
            }

            UpdateReplayMenuBadge(ReplayStorage.LoadIndex().Count);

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
                $"<b>总对局数：</b><color=#F2D396>{profile.TotalMatches}</color> 局    |    <b>胜场：</b><color=#7EE09B><b>{profile.TotalWins}</b></color> 局（胜率 {winRate:F1}%）    |    <b>最高连胜：</b><color=#F2D396>{profile.BestWinStreak}</color>\n\n" +
                $"<b><color=#EBC986>◆ 各阵营结案获胜记录</color></b>\n" +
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
            if (_playerCountModal != null)
            {
                _playerCountModal.SetActive(true);
                _playerCountModal.transform.SetAsLastSibling();
                _playerCountJuice?.PlayPopIn(0.92f);
                return;
            }
            StartNewMatchWithPlayerCount(GameState.DefaultPlayerCount);
        }

        private void OnClickContinue()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            int savedSeats = SaveManager.PeekSnapshotPlayerCount();
            SaveManager.SelectedPlayerCountForNewMatch = savedSeats;
            SaveManager.LoadSavedMatchOnEnterTabletop = true;
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync(MatchRulePreset.GetSceneName(savedSeats));
        }

        private void OnClickQuit()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            Application.Quit();
        }
    }
}
