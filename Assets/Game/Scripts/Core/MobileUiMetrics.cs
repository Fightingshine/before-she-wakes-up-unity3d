using System;
using System.Globalization;
using System.Text;

namespace ColdHer.Core
{
    /// <summary>
    /// 运行时设备 UI 档位：桌面保持既有 1080p 精致比例不变，安卓手机与平板分别启用更易读的字号、触控热区与全屏安全区适配。
    /// 纯 C# 实现，便于 CoreTestRunner 直接做多分辨率与零重叠回归验证。
    /// </summary>
    public enum UiLayoutProfile
    {
        Desktop = 0,
        MobileTablet = 1,
        MobilePhone = 2
    }

    public readonly struct UiSafeInsets
    {
        public readonly float Left;
        public readonly float Bottom;
        public readonly float Right;
        public readonly float Top;

        public UiSafeInsets(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }

        public static readonly UiSafeInsets Zero = new UiSafeInsets(0f, 0f, 0f, 0f);
    }

    public static class MobileUiMetrics
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        /// <summary>平板与手机的估算物理对角线分界（英寸）。</summary>
        public const float TabletDiagonalThresholdInches = 7.8f;

        /// <summary>可选覆盖档位（用于自动化测试或在编辑器内快速预览手机/平板布局；null 表示自动检测）。</summary>
        public static UiLayoutProfile? OverrideProfile { get; set; }

        /// <summary>当前生效档位（由 Unity 入口在启动时自动同步，或由测试直接覆盖）。</summary>
        private static UiLayoutProfile _detectedProfile = UiLayoutProfile.Desktop;

        public static UiLayoutProfile ActiveProfile => OverrideProfile ?? _detectedProfile;

        public static bool IsMobile => ActiveProfile != UiLayoutProfile.Desktop;
        public static bool IsPhone => ActiveProfile == UiLayoutProfile.MobilePhone;
        public static bool IsTablet => ActiveProfile == UiLayoutProfile.MobileTablet;

        public static void SetDetectedProfile(UiLayoutProfile profile)
        {
            _detectedProfile = profile;
        }

        /// <summary>
        /// 根据平台与屏幕像素/DPI 判定 UI 档位：
        /// - 非移动平台恒定为 Desktop；
        /// - 移动平台若 DPI 缺失（部分模拟器/设备返回 0）默认按 MobilePhone 处理，确保字号足够清晰；
        /// - 若估算物理对角线 >= 7.8 英寸判定为 MobileTablet，否则为 MobilePhone。
        /// </summary>
        public static UiLayoutProfile DetectProfile(bool isMobilePlatform, int screenWidth, int screenHeight, float dpi)
        {
            if (!isMobilePlatform) return UiLayoutProfile.Desktop;
            if (dpi < 72f || screenWidth <= 0 || screenHeight <= 0) return UiLayoutProfile.MobilePhone;

            float widthInches = screenWidth / dpi;
            float heightInches = screenHeight / dpi;
            float diagInches = (float)Math.Sqrt(widthInches * widthInches + heightInches * heightInches);
            return diagInches >= TabletDiagonalThresholdInches ? UiLayoutProfile.MobileTablet : UiLayoutProfile.MobilePhone;
        }

        /// <summary>
        /// 计算 Expand 模式下 1920×1080 基准画布在任意分辨率下的逻辑尺寸（保证宽 >= 1920 且高 >= 1080，
        /// 彻底解决 20:9 / 21:9 安卓长屏在 Match=0.5 时高度被压缩至 966px 导致弹窗顶底贴边的问题）。
        /// </summary>
        public static void ComputeExpandCanvasSize(int screenWidth, int screenHeight, out float canvasW, out float canvasH)
        {
            if (screenWidth <= 0 || screenHeight <= 0)
            {
                canvasW = ReferenceWidth;
                canvasH = ReferenceHeight;
                return;
            }

            float scaleX = screenWidth / ReferenceWidth;
            float scaleY = screenHeight / ReferenceHeight;
            float scale = Math.Min(scaleX, scaleY);
            if (scale <= 0.0001f)
            {
                canvasW = ReferenceWidth;
                canvasH = ReferenceHeight;
                return;
            }

            canvasW = screenWidth / scale;
            canvasH = screenHeight / scale;
        }

        /// <summary>
        /// 将屏幕像素系下的 SafeArea 矩形换算为 Canvas 逻辑坐标四边内边距，防止挖孔/刘海/圆角与手势条遮挡 HUD。
        /// </summary>
        public static UiSafeInsets ComputeSafeInsets(
            int screenWidth,
            int screenHeight,
            float safeX,
            float safeY,
            float safeWidth,
            float safeHeight,
            float canvasWidth,
            float canvasHeight)
        {
            if (screenWidth <= 0 || screenHeight <= 0 || canvasWidth <= 0f || canvasHeight <= 0f)
                return UiSafeInsets.Zero;

            float clampedMinX = Math.Max(0f, Math.Min(safeX, screenWidth));
            float clampedMinY = Math.Max(0f, Math.Min(safeY, screenHeight));
            float clampedMaxX = Math.Max(clampedMinX, Math.Min(safeX + safeWidth, screenWidth));
            float clampedMaxY = Math.Max(clampedMinY, Math.Min(safeY + safeHeight, screenHeight));

            float pxToCanvasX = canvasWidth / screenWidth;
            float pxToCanvasY = canvasHeight / screenHeight;

            float left = clampedMinX * pxToCanvasX;
            float bottom = clampedMinY * pxToCanvasY;
            float right = (screenWidth - clampedMaxX) * pxToCanvasX;
            float top = (screenHeight - clampedMaxY) * pxToCanvasY;

            // 上限保护，防止异常设备回报畸形 safeArea 挤压掉主体界面
            float maxH = canvasWidth * 0.14f;
            float maxV = canvasHeight * 0.12f;
            return new UiSafeInsets(
                Clamp(left, 0f, maxH),
                Clamp(bottom, 0f, maxV),
                Clamp(right, 0f, maxH),
                Clamp(top, 0f, maxV));
        }

        /// <summary>
        /// 按设备物理 DPI 计算触控防抖拖拽阈值（替代 Unity 默认 10px，避免高 DPI 安卓屏手指轻点被误判为拖拽而吞点击）。
        /// </summary>
        public static int ComputeTouchDragThreshold(float dpi, UiLayoutProfile profile)
        {
            if (profile == UiLayoutProfile.Desktop) return 10;
            float effectiveDpi = dpi >= 72f ? dpi : 360f;
            int px = (int)Math.Round(effectiveDpi * 0.085f);
            return px < 18 ? 18 : (px > 44 ? 44 : px);
        }

        /// <summary>
        /// 非线性字号放大曲线：
        /// - 桌面端原样返回，零回归；
        /// - 安卓手机端重点抬升原本在 6.1~6.7 寸屏上难以辨认的小字（11.5~16pt -> 19.5~25.5pt），
        ///   同时对大标题温和放大（24~28pt -> 33~38pt）以维持层次感且不撑爆容器；
        /// - 安卓平板端采用更克制的增强曲线（floor 16pt）。
        /// </summary>
        public static float ScaleFontSize(float desktopSize, UiLayoutProfile? profileOverride = null)
        {
            var profile = profileOverride ?? ActiveProfile;
            if (profile == UiLayoutProfile.Desktop || desktopSize <= 0f) return desktopSize;

            if (profile == UiLayoutProfile.MobileTablet)
            {
                if (desktopSize >= 44f) return desktopSize * 1.06f;
                float boosted = desktopSize * 1.12f + 2.2f;
                return Math.Max(16f, Math.Min(boosted, desktopSize * 1.38f));
            }

            // MobilePhone：6.1"~6.7" 横屏手机高可读曲线
            if (desktopSize >= 44f)
            {
                return desktopSize * 1.14f;
            }
            float phoneBoosted = desktopSize * 1.22f + 5.6f;
            float floor = 19.5f;
            float ceiling = desktopSize * 1.72f;
            return Math.Max(floor, Math.Min(phoneBoosted, ceiling));
        }

        /// <summary>
        /// 为带 AutoSizing 的文本框提供移动端最小字号下限，避免长文本在手机上被自动压回不可读的 10~12pt。
        /// </summary>
        public static float ScaleFontMin(float desktopMinSize, float scaledMaxSize, UiLayoutProfile? profileOverride = null)
        {
            var profile = profileOverride ?? ActiveProfile;
            if (profile == UiLayoutProfile.Desktop) return desktopMinSize;
            float scaled = ScaleFontSize(desktopMinSize, profile);
            float floor = profile == UiLayoutProfile.MobilePhone ? 16.5f : 14f;
            return Math.Min(scaledMaxSize, Math.Max(floor, scaled * 0.88f));
        }

        /// <summary>
        /// 将 TMP 富文本中的绝对字号标签 <size=13.5> 按当前档位等比抬升（保留百分比 <size=120%> 与相对值不变）。
        /// </summary>
        public static string ScaleRichTextSizes(string text, UiLayoutProfile? profileOverride = null)
        {
            var profile = profileOverride ?? ActiveProfile;
            if (profile == UiLayoutProfile.Desktop || string.IsNullOrEmpty(text)) return text;

            int searchFrom = 0;
            int firstIdx = text.IndexOf("<size=", StringComparison.OrdinalIgnoreCase);
            if (firstIdx < 0) return text;

            var sb = new StringBuilder(text.Length + 24);
            while (searchFrom < text.Length)
            {
                int idx = text.IndexOf("<size=", searchFrom, StringComparison.OrdinalIgnoreCase);
                if (idx < 0)
                {
                    sb.Append(text, searchFrom, text.Length - searchFrom);
                    break;
                }

                sb.Append(text, searchFrom, idx - searchFrom);
                int valStart = idx + 6;
                int closeIdx = text.IndexOf('>', valStart);
                if (closeIdx < 0)
                {
                    sb.Append(text, idx, text.Length - idx);
                    break;
                }

                string raw = text.Substring(valStart, closeIdx - valStart).Trim();
                // 跳过百分比、em、px 或带 +/- 的相对字号
                if (raw.Length > 0
                    && raw[0] != '+'
                    && raw[0] != '-'
                    && !raw.EndsWith("%", StringComparison.Ordinal)
                    && !raw.EndsWith("em", StringComparison.OrdinalIgnoreCase)
                    && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                    && parsed > 0f)
                {
                    float scaled = ScaleFontSize(parsed, profile);
                    sb.Append("<size=");
                    sb.Append(scaled.ToString("0.#", CultureInfo.InvariantCulture));
                    sb.Append('>');
                }
                else
                {
                    sb.Append(text, idx, closeIdx - idx + 1);
                }

                searchFrom = closeIdx + 1;
            }

            return sb.ToString();
        }

        /// <summary>
        /// 按档位选择三态尺寸参数（桌面 / 平板 / 手机）。
        /// </summary>
        public static float Pick(float desktop, float phone, float? tablet = null, UiLayoutProfile? profileOverride = null)
        {
            var profile = profileOverride ?? ActiveProfile;
            if (profile == UiLayoutProfile.Desktop) return desktop;
            if (profile == UiLayoutProfile.MobileTablet) return tablet ?? (desktop + (phone - desktop) * 0.48f);
            return phone;
        }

        /// <summary>
        /// 将弹窗尺寸约束在当前画布与安全区可用空间之内（考虑顶部破框艺术字横幅溢出高度），杜绝任何手机屏幕裁切。
        /// </summary>
        public static void FitModalSize(
            float desiredW,
            float desiredH,
            float canvasW,
            float canvasH,
            UiSafeInsets safe,
            float topOverhang,
            float marginX,
            float marginY,
            out float fittedW,
            out float fittedH)
        {
            float usableW = Math.Max(480f, canvasW - safe.Left - safe.Right - marginX * 2f);
            float usableH = Math.Max(360f, canvasH - safe.Top - safe.Bottom - marginY * 2f - Math.Max(0f, topOverhang));
            fittedW = Math.Min(desiredW, usableW);
            fittedH = Math.Min(desiredH, usableH);
        }

        private static float Clamp(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
