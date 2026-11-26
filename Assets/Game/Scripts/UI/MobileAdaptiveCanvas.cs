using System;
using ColdHer.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 挂在各场景 ScreenSpaceOverlay Canvas 根节点上的移动端自适应组件：
    /// - 自动检测 Desktop / MobileTablet / MobilePhone 档位；
    /// - 移动端将 CanvasScaler 切为 Expand（1920×1080 下限），避免 20:9 / 21:9 屏压缩垂直可用高度；
    /// - 实时追踪 Screen.safeArea 与屏幕旋转（左/右挖孔自动镜像切换），通过事件驱动顶部/边缘 HUD 安全避让；
    /// - 按屏幕 DPI 自动提升 EventSystem.pixelDragThreshold，消除高分屏触控微抖吞点击问题。
    /// </summary>
    public sealed class MobileAdaptiveCanvas : MonoBehaviour
    {
        public const string EditorPreviewProfilePrefKey = "ColdHer.UiPreviewProfile";
        public const string EditorPreviewSafeAreaPrefKey = "ColdHer.UiPreviewSafeArea";

        public event Action<UiSafeInsets, Vector2> OnLayoutMetricsChanged;

        private CanvasScaler _scaler;
        private RectTransform _canvasRect;
        private int _lastScreenW = -1;
        private int _lastScreenH = -1;
        private Rect _lastSafeArea;
        private UiLayoutProfile _lastProfile;

        public UiSafeInsets CurrentInsets { get; private set; } = UiSafeInsets.Zero;
        public Vector2 CurrentCanvasSize { get; private set; } = new Vector2(MobileUiMetrics.ReferenceWidth, MobileUiMetrics.ReferenceHeight);

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitEditorPreviewOverrideOnBoot()
        {
            SyncEditorPreviewOverride();
        }

        public static void SyncEditorPreviewOverride()
        {
            int pref = UnityEditor.EditorPrefs.GetInt(EditorPreviewProfilePrefKey, -1);
            if (pref == (int)UiLayoutProfile.Desktop
                || pref == (int)UiLayoutProfile.MobileTablet
                || pref == (int)UiLayoutProfile.MobilePhone)
            {
                MobileUiMetrics.OverrideProfile = (UiLayoutProfile)pref;
            }
            else
            {
                MobileUiMetrics.OverrideProfile = null;
            }
        }

        private static Rect ResolveEffectiveSafeArea(UiLayoutProfile profile)
        {
            if (!Application.isMobilePlatform
                && profile != UiLayoutProfile.Desktop
                && UnityEditor.EditorPrefs.GetBool(EditorPreviewSafeAreaPrefKey, false))
            {
                // 模拟主流安卓 20:9 横屏左侧摄像头挖孔（约 4% 宽度）与底部手势条（约 2.6% 高度）
                float cutL = Mathf.Round(Screen.width * 0.040f);
                float cutB = Mathf.Round(Screen.height * 0.026f);
                return new Rect(cutL, cutB, Mathf.Max(1f, Screen.width - cutL), Mathf.Max(1f, Screen.height - cutB));
            }
            return Screen.safeArea;
        }
#else
        private static Rect ResolveEffectiveSafeArea(UiLayoutProfile profile) => Screen.safeArea;
#endif

        public static MobileAdaptiveCanvas EnsureOnCanvas(Transform anyTransformInCanvas)
        {
            if (anyTransformInCanvas == null) return null;
            var canvas = anyTransformInCanvas.GetComponentInParent<Canvas>();
            if (canvas == null) canvas = anyTransformInCanvas.GetComponent<Canvas>();
            if (canvas == null) return null;

            var adapter = canvas.GetComponent<MobileAdaptiveCanvas>();
            if (adapter == null)
            {
                adapter = canvas.gameObject.AddComponent<MobileAdaptiveCanvas>();
            }
            adapter.ApplyNow(forceNotify: false);
            return adapter;
        }

        public static void EnsureRuntimePlatformDefaults()
        {
#if UNITY_EDITOR
            SyncEditorPreviewOverride();
#endif
            var detected = MobileUiMetrics.DetectProfile(
                Application.isMobilePlatform,
                Screen.width,
                Screen.height,
                Screen.dpi);
            MobileUiMetrics.SetDetectedProfile(detected);

            if (MobileUiMetrics.IsMobile)
            {
                if (Application.targetFrameRate < 60) Application.targetFrameRate = 60;
                QualitySettings.vSyncCount = 0;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                ApplyTouchDragThreshold();
            }
        }

        private static void ApplyTouchDragThreshold()
        {
            var es = EventSystem.current;
            if (es == null) return;
            es.pixelDragThreshold = MobileUiMetrics.ComputeTouchDragThreshold(Screen.dpi, MobileUiMetrics.ActiveProfile);
        }

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            _canvasRect = transform as RectTransform;
            EnsureRuntimePlatformDefaults();
            ApplyNow(forceNotify: false);
        }

        private void OnEnable()
        {
            ApplyNow(forceNotify: true);
        }

        private void Update()
        {
#if UNITY_EDITOR
            SyncEditorPreviewOverride();
#endif
            var detected = MobileUiMetrics.DetectProfile(
                Application.isMobilePlatform,
                Screen.width,
                Screen.height,
                Screen.dpi);
            MobileUiMetrics.SetDetectedProfile(detected);

            Rect effectiveSafe = ResolveEffectiveSafeArea(MobileUiMetrics.ActiveProfile);
            if (Screen.width != _lastScreenW
                || Screen.height != _lastScreenH
                || effectiveSafe != _lastSafeArea
                || MobileUiMetrics.ActiveProfile != _lastProfile)
            {
                ApplyNow(forceNotify: true);
            }
        }

        public void ApplyNow(bool forceNotify)
        {
            if (_scaler == null) _scaler = GetComponent<CanvasScaler>();
            if (_canvasRect == null) _canvasRect = transform as RectTransform;

#if UNITY_EDITOR
            SyncEditorPreviewOverride();
#endif
            var detected = MobileUiMetrics.DetectProfile(
                Application.isMobilePlatform,
                Screen.width,
                Screen.height,
                Screen.dpi);
            MobileUiMetrics.SetDetectedProfile(detected);

            var profile = MobileUiMetrics.ActiveProfile;
            if (_scaler != null)
            {
                _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                _scaler.referenceResolution = new Vector2(MobileUiMetrics.ReferenceWidth, MobileUiMetrics.ReferenceHeight);
                if (profile != UiLayoutProfile.Desktop)
                {
                    _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                }
                else
                {
                    _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    _scaler.matchWidthOrHeight = 0.5f;
                }
            }

            if (profile != UiLayoutProfile.Desktop)
            {
                ApplyTouchDragThreshold();
            }

            MobileUiMetrics.ComputeExpandCanvasSize(Screen.width, Screen.height, out float expW, out float expH);
            float canvasW = _canvasRect != null && _canvasRect.rect.width > 10f ? _canvasRect.rect.width : expW;
            float canvasH = _canvasRect != null && _canvasRect.rect.height > 10f ? _canvasRect.rect.height : expH;
            if (profile != UiLayoutProfile.Desktop)
            {
                canvasW = Math.Max(canvasW, expW);
                canvasH = Math.Max(canvasH, expH);
            }

            CurrentCanvasSize = new Vector2(canvasW, canvasH);
            Rect safe = ResolveEffectiveSafeArea(profile);
            CurrentInsets = profile != UiLayoutProfile.Desktop
                ? MobileUiMetrics.ComputeSafeInsets(
                    Screen.width, Screen.height,
                    safe.x, safe.y, safe.width, safe.height,
                    canvasW, canvasH)
                : UiSafeInsets.Zero;

            bool changed = Screen.width != _lastScreenW
                || Screen.height != _lastScreenH
                || safe != _lastSafeArea
                || profile != _lastProfile;

            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;
            _lastSafeArea = safe;
            _lastProfile = profile;

            if (changed || forceNotify)
            {
                OnLayoutMetricsChanged?.Invoke(CurrentInsets, CurrentCanvasSize);
            }
        }
    }
}
