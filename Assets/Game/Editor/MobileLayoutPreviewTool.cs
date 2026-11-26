using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using ColdHer.Core;
using ColdHer.Presentation;
using ColdHer.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdHer.Editor
{
    /// <summary>
    /// 编辑器内安卓手机/平板 UI 布局实时预览与 2400×1080 实机截图抓取工具。
    /// 仅位于 Editor/ 目录，不进入最终打包程序集。
    /// </summary>
    [InitializeOnLoad]
    public static class MobileLayoutPreviewTool
    {
        private const string PendingCapturePrefKey = "ColdHer.PendingMobilePreviewCapture";
        private const string ShotsRelDir = "Temp/MobilePreviewShots";
        private const string AutoTriggerFlagPath = "Temp/MobilePreviewShots/START_CAPTURE.flag";

        static MobileLayoutPreviewTool()
        {
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            EditorApplication.delayCall += CheckAutoCaptureTrigger;
        }

        [MenuItem("冰冷的她/6. 手机布局预览/跟随当前平台（默认桌面）", false, 60)]
        public static void SetAutoProfile()
        {
            EditorPrefs.SetInt(MobileAdaptiveCanvas.EditorPreviewProfilePrefKey, -1);
            EditorPrefs.SetBool(MobileAdaptiveCanvas.EditorPreviewSafeAreaPrefKey, false);
            MobileAdaptiveCanvas.SyncEditorPreviewOverride();
            SetGameViewResolution(1920, 1080, "PC 1920x1080");
            Debug.Log("[MobileLayoutPreviewTool] 已恢复默认平台布局（桌面 1920×1080）。");
        }

        [MenuItem("冰冷的她/6. 手机布局预览/跟随当前平台（默认桌面）", true)]
        private static bool ValidateAutoProfile()
        {
            Menu.SetChecked("冰冷的她/6. 手机布局预览/跟随当前平台（默认桌面）",
                EditorPrefs.GetInt(MobileAdaptiveCanvas.EditorPreviewProfilePrefKey, -1) < 0);
            return true;
        }

        [MenuItem("冰冷的她/6. 手机布局预览/模拟安卓手机 (2400×1080 · 20:9)", false, 61)]
        public static void SetPhoneProfile()
        {
            EditorPrefs.SetInt(MobileAdaptiveCanvas.EditorPreviewProfilePrefKey, (int)UiLayoutProfile.MobilePhone);
            MobileAdaptiveCanvas.SyncEditorPreviewOverride();
            SetGameViewResolution(2400, 1080, "Android 20:9 Phone");
            Debug.Log("[MobileLayoutPreviewTool] 已切换为安卓手机布局预览（MobilePhone · 2400×1080），点击 Play 即可实时体验。");
        }

        [MenuItem("冰冷的她/6. 手机布局预览/模拟安卓手机 (2400×1080 · 20:9)", true)]
        private static bool ValidatePhoneProfile()
        {
            Menu.SetChecked("冰冷的她/6. 手机布局预览/模拟安卓手机 (2400×1080 · 20:9)",
                EditorPrefs.GetInt(MobileAdaptiveCanvas.EditorPreviewProfilePrefKey, -1) == (int)UiLayoutProfile.MobilePhone);
            return true;
        }

        [MenuItem("冰冷的她/6. 手机布局预览/模拟安卓平板 (2560×1600)", false, 62)]
        public static void SetTabletProfile()
        {
            EditorPrefs.SetInt(MobileAdaptiveCanvas.EditorPreviewProfilePrefKey, (int)UiLayoutProfile.MobileTablet);
            MobileAdaptiveCanvas.SyncEditorPreviewOverride();
            SetGameViewResolution(2560, 1600, "Android Tablet");
            Debug.Log("[MobileLayoutPreviewTool] 已切换为安卓平板布局预览（MobileTablet · 2560×1600），点击 Play 即可实时体验。");
        }

        [MenuItem("冰冷的她/6. 手机布局预览/模拟安卓平板 (2560×1600)", true)]
        private static bool ValidateTabletProfile()
        {
            Menu.SetChecked("冰冷的她/6. 手机布局预览/模拟安卓平板 (2560×1600)",
                EditorPrefs.GetInt(MobileAdaptiveCanvas.EditorPreviewProfilePrefKey, -1) == (int)UiLayoutProfile.MobileTablet);
            return true;
        }

        [MenuItem("冰冷的她/6. 手机布局预览/切换模拟挖孔安全区（左96px / 底28px）", false, 63)]
        public static void ToggleSimulatedSafeArea()
        {
            bool next = !EditorPrefs.GetBool(MobileAdaptiveCanvas.EditorPreviewSafeAreaPrefKey, false);
            EditorPrefs.SetBool(MobileAdaptiveCanvas.EditorPreviewSafeAreaPrefKey, next);
            Debug.Log($"[MobileLayoutPreviewTool] 模拟安卓挖孔安全区：{(next ? "已开启" : "已关闭")}");
        }

        [MenuItem("冰冷的她/6. 手机布局预览/切换模拟挖孔安全区（左96px / 底28px）", true)]
        private static bool ValidateSimulatedSafeArea()
        {
            Menu.SetChecked("冰冷的她/6. 手机布局预览/切换模拟挖孔安全区（左96px / 底28px）",
                EditorPrefs.GetBool(MobileAdaptiveCanvas.EditorPreviewSafeAreaPrefKey, false));
            return true;
        }

        [MenuItem("冰冷的她/6. 手机布局预览/一键抓取手机布局预览图 (2400×1080) %#&m", false, 70)]
        public static void StartCaptureMobilePreviewMenu()
        {
            BeginMobileLayoutCapture();
        }

        private static void CheckAutoCaptureTrigger()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(AutoTriggerFlagPath)) return;
            try
            {
                File.Delete(AutoTriggerFlagPath);
            }
            catch
            {
                // 忽略偶发文件锁
            }
            BeginMobileLayoutCapture();
        }

        public static void BeginMobileLayoutCapture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MobileLayoutPreviewTool] 当前正在播放中，请先停止播放后再触发抓取。");
                return;
            }

            Directory.CreateDirectory(ShotsRelDir);
            string donePath = Path.Combine(ShotsRelDir, "DONE.txt");
            if (File.Exists(donePath)) File.Delete(donePath);

            EditorPrefs.SetInt(MobileAdaptiveCanvas.EditorPreviewProfilePrefKey, (int)UiLayoutProfile.MobilePhone);
            EditorPrefs.SetBool(MobileAdaptiveCanvas.EditorPreviewSafeAreaPrefKey, true);
            EditorPrefs.SetBool(PendingCapturePrefKey, true);
            MobileAdaptiveCanvas.SyncEditorPreviewOverride();

            SetGameViewResolution(2400, 1080, "Android 20:9 Phone");
            string mainMenuPath = "Assets/Game/Scenes/MainMenuScene.unity";
            if (File.Exists(mainMenuPath))
            {
                EditorSceneManager.OpenScene(mainMenuPath, OpenSceneMode.Single);
            }

            EditorApplication.isPlaying = true;
        }

        private static void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!EditorPrefs.GetBool(PendingCapturePrefKey, false)) return;

            EditorPrefs.SetBool(PendingCapturePrefKey, false);
            var host = new GameObject("__MobilePreviewCaptureRunner");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<MobilePreviewCaptureRunner>();
        }

        public static void SetGameViewResolution(int width, int height, string label)
        {
            try
            {
                var asm = typeof(EditorWindow).Assembly;
                var gvType = asm.GetType("UnityEditor.GameView");
                if (gvType == null) return;

                var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var win = EditorWindow.GetWindow(gvType, false, "Game", true);
                if (win == null) return;

                var lowResProp = gvType.GetProperty("lowResolutionForAspectRatios", flags);
                if (lowResProp != null && lowResProp.CanWrite)
                {
                    lowResProp.SetValue(win, false, null);
                }

                var setCustomRes = gvType.GetMethod("SetCustomResolution", flags);
                if (setCustomRes != null)
                {
                    setCustomRes.Invoke(win, new object[] { new Vector2(width, height), label });
                }

                win.Focus();
                win.Repaint();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MobileLayoutPreviewTool] 切换 Game 视图分辨率时提示：" + ex.Message);
            }
        }

        private sealed class MobilePreviewCaptureRunner : MonoBehaviour
        {
            private readonly StringBuilder _report = new StringBuilder();

            private IEnumerator Start()
            {
                Directory.CreateDirectory(ShotsRelDir);
                _report.AppendLine($"CapturedAt: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

                // 1. 等待 MainMenuScene 完全初始化并稳定 6 帧
                yield return WaitFrames(8);
                LogCanvasMetrics("MainMenuScene");
                yield return CaptureShot("01_MainMenu_Phone.png");

                var menu = FindObjectOfType<MainMenuController>();
                if (menu != null)
                {
                    // 2. 人数选择弹窗（3/4/5/6 人局卡片）
                    InvokePrivate(menu, "OnClickStartNew");
                    yield return WaitFrames(8);
                    yield return CaptureShot("02_PlayerCount_Phone.png");
                    SetModalFieldActive(menu, "_playerCountModal", false);
                    yield return WaitFrames(3);

                    // 3. 档案规则手册 → 卡牌图鉴 3 列大字网格
                    var rules = GetPrivateField<RulesGuideModal>(menu, "_rulesGuideModal");
                    if (rules != null)
                    {
                        rules.Open(RulesGuideModal.TabCodex);
                        yield return WaitFrames(8);
                        yield return CaptureShot("03_RulesCodex_Phone.png");
                        rules.Close();
                        yield return WaitFrames(3);
                    }

                    // 4. 设置弹窗（触控音量滑块与战绩统计）
                    InvokePrivate(menu, "RefreshSettingsModal");
                    SetModalFieldActive(menu, "_settingsModal", true);
                    yield return WaitFrames(8);
                    yield return CaptureShot("04_Settings_Phone.png");
                    SetModalFieldActive(menu, "_settingsModal", false);
                    yield return WaitFrames(3);

                    // 5. 局域网大厅面板
                    InvokePrivate(menu, "OpenLanRooms");
                    yield return WaitFrames(8);
                    yield return CaptureShot("05_LanLobby_Phone.png");
                    var lanPanel = GetPrivateField<LanRoomPanel>(menu, "_lanRoomPanel");
                    if (lanPanel != null) lanPanel.gameObject.SetActive(false);
                }

                // 6. 进入 4 人牌桌主场景，等待发牌与 HUD 稳定
                SceneManager.LoadScene("TabletopScene");
                yield return WaitFrames(15);

                float waitSec = 0f;
                TabletopDirector director = null;
                while (waitSec < 12f)
                {
                    director = FindObjectOfType<TabletopDirector>();
                    if (director != null && director.Engine != null && director.Engine.State != null && !director.IsAnimating)
                    {
                        break;
                    }
                    yield return new WaitForSecondsRealtime(0.25f);
                    waitSec += 0.25f;
                }
                yield return WaitFrames(10);
                LogCanvasMetrics("TabletopScene");

                var hud = FindObjectOfType<GameHUDController>();
                var logPanel = FindObjectOfType<ActionLogPanel>();
                var skillModal = FindObjectOfType<SkillPromptModal>();
                if (skillModal != null) skillModal.Hide();
                if (logPanel != null) logPanel.HideAllBubbles();
                if (hud != null)
                {
                    hud.HideCardInspector();
                    hud.HideActionChoiceBar();
                    hud.HideStudentDossier();
                }
                yield return WaitFrames(4);

                int seatCount = director != null && director.SeatCount >= 3 ? director.SeatCount : 4;
                int humanSeat = director != null ? director.HumanSeat : 0;
                int oppLeft = (humanSeat + 1) % seatCount;
                int oppFront = (humanSeat + 2) % seatCount;
                string oppLeftName = (director != null && director.Engine?.State != null) ? director.Engine.State.Players[oppLeft].SeatName : "夏弥";
                string oppFrontName = (director != null && director.Engine?.State != null) ? director.Engine.State.Players[oppFront].SeatName : "苏砚";
                string oppLeftAvatar = (director != null && director.Engine?.State != null) ? director.Engine.State.Players[oppLeft].AvatarId : null;

                // 6a. 牌桌标准无遮挡 HUD
                yield return CaptureShot("06_TabletopHud_Phone.png");

                // 7. 展示行动印章坞 + 右侧卡面检视框 + 对手漫画对白气泡（检验并行布局零重叠与关闭 × 图标）
                if (hud != null)
                {
                    hud.ShowCardInspector(CardType.TopStudent, isFromMemory: false);
                    hud.ShowActionChoiceBar(CardType.TopStudent, canPlay: true);
                    hud.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
                }
                if (logPanel != null)
                {
                    logPanel.ShowBubble(1, oppLeftName, "刚才那张牌的流向不太对劲……大家先别急着下结论。", oppLeft);
                    logPanel.ShowBubble(2, oppFrontName, "调和区点数还不够，这一步得稳一点才行。", oppFront);
                }
                yield return WaitFrames(10);
                yield return CaptureShot("07_TabletopActionAndInspector_Phone.png");

                // 8. 展开调查手账 + 对手人物档案卡
                if (hud != null)
                {
                    hud.HideActionChoiceBar();
                    hud.HideCardInspector();
                    hud.ShowStudentDossier(1, "先观察大家这一轮的出牌节奏吧。", true, oppLeftAvatar, worldSeatId: oppLeft);
                }
                if (logPanel != null)
                {
                    logPanel.HideAllBubbles();
                    logPanel.AppendLog("第 1 回合 · 林浅将一张牌扣置注入调和区。");
                    logPanel.AppendLog("第 2 回合 · 苏砚正面打出【优等生】发起查凶确认。");
                    if (!logPanel.IsJournalExpanded) InvokePrivate(logPanel, "ToggleDrawer");
                }
                yield return WaitFrames(12);
                yield return CaptureShot("08_TabletopJournalAndDossier_Phone.png");

                // 9. 技能抉择手牌弹窗（并确认不被对白气泡穿透遮挡）
                if (hud != null) hud.HideStudentDossier();
                if (logPanel != null && logPanel.IsJournalExpanded) InvokePrivate(logPanel, "ToggleDrawer");
                if (skillModal != null && director != null && director.Engine != null && director.Engine.State != null)
                {
                    var ownHand = director.Engine.State.Players[director.HumanSeat].Hand;
                    if (ownHand != null && ownHand.Count > 0)
                    {
                        var ids = new List<int>(ownHand.Count);
                        for (int i = 0; i < ownHand.Count; i++) ids.Add(ownHand[i].InstanceId);
                        skillModal.ShowSelectHandCard(
                            director.Engine.State,
                            director.HumanSeat,
                            "【新闻部】请选择 1 张手牌传给左手边的同学：",
                            ids,
                            allowSkip: false,
                            onChosen: _ => { });
                        yield return WaitFrames(10);
                        yield return CaptureShot("09_TabletopSkillModal_Phone.png");
                    }
                }

                File.WriteAllText(Path.Combine(ShotsRelDir, "DONE.txt"), _report.ToString(), Encoding.UTF8);
                Debug.Log("[MobileLayoutPreviewTool] 手机布局预览图抓取完成：\n" + _report);

                EditorApplication.isPlaying = false;
            }

            private void LogCanvasMetrics(string sceneLabel)
            {
                var adapter = FindObjectOfType<MobileAdaptiveCanvas>();
                if (adapter != null)
                {
                    var ins = adapter.CurrentInsets;
                    var sz = adapter.CurrentCanvasSize;
                    _report.AppendLine($"[{sceneLabel}] Screen={Screen.width}x{Screen.height}, Profile={MobileUiMetrics.ActiveProfile}, Canvas={sz.x:F0}x{sz.y:F0}, SafeInsets=(L:{ins.Left:F0}, B:{ins.Bottom:F0}, R:{ins.Right:F0}, T:{ins.Top:F0})");
                }
                else
                {
                    _report.AppendLine($"[{sceneLabel}] Screen={Screen.width}x{Screen.height}, Profile={MobileUiMetrics.ActiveProfile}, Adapter=null");
                }
            }

            private IEnumerator CaptureShot(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null)
                {
                    byte[] png = tex.EncodeToPNG();
                    string outPath = Path.Combine(ShotsRelDir, fileName);
                    File.WriteAllBytes(outPath, png);
                    _report.AppendLine($"  Saved {fileName} ({tex.width}x{tex.height}, {png.Length / 1024} KB)");
                    Destroy(tex);
                }
                else
                {
                    _report.AppendLine($"  FAILED {fileName} (null texture)");
                }
            }

            private static IEnumerator WaitFrames(int count)
            {
                for (int i = 0; i < count; i++) yield return null;
            }

            private static void InvokePrivate(object target, string methodName)
            {
                if (target == null) return;
                var m = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                m?.Invoke(target, null);
            }

            private static T GetPrivateField<T>(object target, string fieldName) where T : class
            {
                if (target == null) return null;
                var f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return f?.GetValue(target) as T;
            }

            private static void SetModalFieldActive(object target, string fieldName, bool active)
            {
                var go = GetPrivateField<GameObject>(target, fieldName);
                if (go != null)
                {
                    go.SetActive(active);
                    if (active) go.transform.SetAsLastSibling();
                }
            }
        }
    }
}
