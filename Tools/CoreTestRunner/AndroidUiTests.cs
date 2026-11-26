using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace CoreTestRunner
{
    internal static class AndroidUiTests
    {
        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return ("AndroidUi_ProfileDetection_DistinguishesDesktopPhoneAndTablet", AndroidUi_ProfileDetection_DistinguishesDesktopPhoneAndTablet);
            yield return ("AndroidUi_FontScaleAndRichText_BoostsSmallTextAndPreservesDesktopAndPercent", AndroidUi_FontScaleAndRichText_BoostsSmallTextAndPreservesDesktopAndPercent);
            yield return ("AndroidUi_ExpandCanvasAndSafeArea_NoVerticalShrinkAcrossAspectRatios", AndroidUi_ExpandCanvasAndSafeArea_NoVerticalShrinkAcrossAspectRatios);
            yield return ("AndroidUi_TopHudModalAndBubbles_ZeroOverlapOn16x9And20x9Phones", AndroidUi_TopHudModalAndBubbles_ZeroOverlapOn16x9And20x9Phones);
            yield return ("AndroidUi_TouchDragThreshold_ScalesWithDpi", AndroidUi_TouchDragThreshold_ScalesWithDpi);
        }

        private static void AndroidUi_ProfileDetection_DistinguishesDesktopPhoneAndTablet()
        {
            Assert.AreEqual(UiLayoutProfile.Desktop, MobileUiMetrics.DetectProfile(false, 1920, 1080, 96f), "Desktop platform must stay Desktop");
            Assert.AreEqual(UiLayoutProfile.Desktop, MobileUiMetrics.DetectProfile(false, 2400, 1080, 420f), "Non-mobile high-DPI monitor must stay Desktop");

            // 6.5" 20:9 安卓主流手机（2400x1080 @ 405dpi -> ~6.5in）
            Assert.AreEqual(UiLayoutProfile.MobilePhone, MobileUiMetrics.DetectProfile(true, 2400, 1080, 405f), "6.5-inch phone must map to MobilePhone");
            // 6.1" 19.5:9 手机（2340x1080 @ 425dpi -> ~6.07in）
            Assert.AreEqual(UiLayoutProfile.MobilePhone, MobileUiMetrics.DetectProfile(true, 2340, 1080, 425f), "6.1-inch phone must map to MobilePhone");
            // DPI 丢失（部分模拟器/ROM 返回 0）安全兜底为 MobilePhone
            Assert.AreEqual(UiLayoutProfile.MobilePhone, MobileUiMetrics.DetectProfile(true, 2400, 1080, 0f), "Missing DPI on mobile must default to MobilePhone");
            // 11" 安卓平板（2560x1600 @ 274dpi -> ~11.0in）
            Assert.AreEqual(UiLayoutProfile.MobileTablet, MobileUiMetrics.DetectProfile(true, 2560, 1600, 274f), "11-inch tablet must map to MobileTablet");
        }

        private static void AndroidUi_FontScaleAndRichText_BoostsSmallTextAndPreservesDesktopAndPercent()
        {
            // 桌面端零回归：原字号与富文本完全保持不变
            foreach (float size in new[] { 11.5f, 13f, 15f, 18.5f, 24f, 48f })
            {
                Assert.AreEqual(size, MobileUiMetrics.ScaleFontSize(size, UiLayoutProfile.Desktop), $"Desktop font size {size} must remain unchanged");
            }

            string sampleRich = "<size=12.5>图鉴说明</size> <size=120%>强调</size> <size=+2>微调</size> <size=16>正文</size>";
            Assert.AreEqual(sampleRich, MobileUiMetrics.ScaleRichTextSizes(sampleRich, UiLayoutProfile.Desktop), "Desktop rich text must remain unchanged");

            // 手机端：小字必须显著抬升到 >= 19.5pt，且保持单调递增、大字不失控
            float prevPhone = 0f;
            foreach (float size in new[] { 11.5f, 13f, 15f, 18f, 24f, 32f, 48f })
            {
                float phoneScaled = MobileUiMetrics.ScaleFontSize(size, UiLayoutProfile.MobilePhone);
                float tabletScaled = MobileUiMetrics.ScaleFontSize(size, UiLayoutProfile.MobileTablet);
                Assert.IsTrue(phoneScaled >= 19.5f, $"Phone font for desktop {size} must be >= 19.5pt, got {phoneScaled}");
                Assert.IsTrue(tabletScaled >= 16f, $"Tablet font for desktop {size} must be >= 16pt, got {tabletScaled}");
                Assert.IsTrue(phoneScaled >= prevPhone, $"Phone font scaling must be monotonic ({prevPhone} -> {phoneScaled})");
                Assert.IsTrue(phoneScaled > tabletScaled || size >= 44f, $"Phone scale should exceed tablet for body/heading size {size}");
                prevPhone = phoneScaled;
            }

            // AutoSize 下限在手机端不低于 16.5pt，且不超过上限
            float maxScaled = MobileUiMetrics.ScaleFontSize(18.5f, UiLayoutProfile.MobilePhone);
            float minScaled = MobileUiMetrics.ScaleFontMin(13f, maxScaled, UiLayoutProfile.MobilePhone);
            Assert.IsTrue(minScaled >= 16.5f && minScaled <= maxScaled, $"Phone auto-size min {minScaled} must lie in [16.5, {maxScaled}]");

            // 富文本绝对字号被放大，相对/百分比标签保持原样
            string phoneRich = MobileUiMetrics.ScaleRichTextSizes(sampleRich, UiLayoutProfile.MobilePhone);
            Assert.IsFalse(phoneRich.Contains("<size=12.5>"), "Numeric <size=12.5> must be scaled on phone");
            Assert.IsFalse(phoneRich.Contains("<size=16>"), "Numeric <size=16> must be scaled on phone");
            Assert.IsTrue(phoneRich.Contains("<size=120%>"), "Percentage <size=120%> must be preserved");
            Assert.IsTrue(phoneRich.Contains("<size=+2>"), "Relative <size=+2> must be preserved");
        }

        private static void AndroidUi_ExpandCanvasAndSafeArea_NoVerticalShrinkAcrossAspectRatios()
        {
            var resolutions = new[]
            {
                (1280, 720),   // 16:9
                (1920, 1080),  // 16:9
                (2340, 1080),  // 19.5:9
                (2400, 1080),  // 20:9
                (2560, 1080),  // 21.3:9
                (2560, 1600),  // 16:10 tablet
            };

            foreach (var (w, h) in resolutions)
            {
                MobileUiMetrics.ComputeExpandCanvasSize(w, h, out float canvasW, out float canvasH);
                Assert.IsTrue(canvasW >= MobileUiMetrics.ReferenceWidth - 0.1f, $"Expand width {canvasW} < 1920 at {w}x{h}");
                Assert.IsTrue(canvasH >= MobileUiMetrics.ReferenceHeight - 0.1f, $"Expand height {canvasH} < 1080 at {w}x{h}");
            }

            // 20:9 左侧前置挖孔 + 底部手势条安全区换算
            MobileUiMetrics.ComputeExpandCanvasSize(2400, 1080, out float cw, out float ch);
            var safe = MobileUiMetrics.ComputeSafeInsets(2400, 1080, safeX: 96f, safeY: 28f, safeWidth: 2304f, safeHeight: 1052f, cw, ch);
            Assert.IsTrue(Math.Abs(safe.Left - 96f) < 0.5f, $"Expected Left inset ~96, got {safe.Left}");
            Assert.IsTrue(Math.Abs(safe.Bottom - 28f) < 0.5f, $"Expected Bottom inset ~28, got {safe.Bottom}");
            Assert.IsTrue(safe.Right < 0.5f && safe.Top < 0.5f, $"Expected Right/Top ~0, got R={safe.Right}, T={safe.Top}");

            // 畸形安全区保护上限（不得挤压掉主体画布）
            var extreme = MobileUiMetrics.ComputeSafeInsets(2400, 1080, safeX: 900f, safeY: 400f, safeWidth: 600f, safeHeight: 300f, cw, ch);
            Assert.IsTrue(extreme.Left <= cw * 0.14f + 0.1f, "Extreme left inset must be clamped");
            Assert.IsTrue(extreme.Top <= ch * 0.12f + 0.1f, "Extreme top inset must be clamped");
        }

        private static void AndroidUi_TopHudModalAndBubbles_ZeroOverlapOn16x9And20x9Phones()
        {
            var scenarios = new[]
            {
                (W: 1920, H: 1080, SafeL: 0f, SafeR: 0f, SafeT: 0f, SafeB: 0f),
                (W: 1920, H: 1080, SafeL: 84f, SafeR: 0f, SafeT: 0f, SafeB: 24f),
                (W: 2400, H: 1080, SafeL: 100f, SafeR: 0f, SafeT: 0f, SafeB: 28f),
                (W: 2400, H: 1080, SafeL: 0f, SafeR: 100f, SafeT: 0f, SafeB: 28f),
            };

            foreach (var s in scenarios)
            {
                MobileUiMetrics.ComputeExpandCanvasSize(s.W, s.H, out float cw, out float ch);
                var safe = MobileUiMetrics.ComputeSafeInsets(
                    s.W, s.H,
                    s.SafeL, s.SafeB,
                    s.W - s.SafeL - s.SafeR,
                    s.H - s.SafeT - s.SafeB,
                    cw, ch);

                // 1. 顶部 HUD 三段式布局零重叠：左侧 TurnTag(510) / 中央针筒(560) / 右侧 5 颗工具按钮(500)
                float turnRight = safe.Left + 18f + 510f;
                float gaugeLeft = cw * 0.5f - 280f;
                float gaugeRight = cw * 0.5f + 280f;
                float toolsLeft = cw - (safe.Right + 16f) - 500f;
                Assert.IsTrue(turnRight + 24f <= gaugeLeft, $"TurnTag collides with Syringe at {s.W}x{s.H}: {turnRight} vs {gaugeLeft}");
                Assert.IsTrue(gaugeRight + 24f <= toolsLeft, $"Syringe collides with TopTools at {s.W}x{s.H}: {gaugeRight} vs {toolsLeft}");

                // 2. 最大弹窗（档案手册 1760x916，顶部含 46px 艺术字横幅破框）必须严丝合缝落在安全区内
                MobileUiMetrics.FitModalSize(1760f, 916f, cw, ch, safe, topOverhang: 46f, marginX: 20f, marginY: 16f, out float fitW, out float fitH);
                Assert.IsTrue(fitW <= cw - safe.Left - safe.Right - 40f + 0.1f, $"Modal width {fitW} overflows safe canvas {cw}");
                Assert.IsTrue(fitH + 46f <= ch - safe.Top - safe.Bottom - 32f + 0.1f, $"Modal height+overhang {fitH + 46f} overflows safe canvas {ch}");

                // 3. 手机端漫画对白气泡求解器：6 人局密集发言零重叠且不遮挡顶部针筒引导栏
                var bubbleCfg = DialogueBubbleLayoutSolver.LayoutConfig.CreateForViewport(
                    cw * 0.5f, ch * 0.5f,
                    rightInspectorVisible: true,
                    leftTutorialMentorVisible: false,
                    UiLayoutProfile.MobilePhone,
                    safe);
                var inputs = new[]
                {
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 0, HeadX = -520f, HeadY = 12f, Width = 340f, Height = 124f, Order = 1 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 1, HeadX = -265f, HeadY = 120f, Width = 350f, Height = 124f, Order = 2 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 2, HeadX = 0f, HeadY = 142f, Width = 360f, Height = 126f, Order = 3 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 3, HeadX = 265f, HeadY = 120f, Width = 350f, Height = 126f, Order = 4 },
                    new DialogueBubbleLayoutSolver.BubbleInput { SlotIndex = 4, HeadX = 520f, HeadY = 12f, Width = 340f, Height = 124f, Order = 5 }
                };

                var solved = DialogueBubbleLayoutSolver.Solve(inputs, bubbleCfg);
                var visible = solved.Where(p => !p.Hidden).ToArray();
                Assert.IsTrue(visible.Length >= 3, $"Phone bubble solver must fit at least 3 bubbles at {s.W}x{s.H}, got {visible.Length}");
                for (int i = 0; i < visible.Length; i++)
                {
                    for (int j = i + 1; j < visible.Length; j++)
                    {
                        float ov = visible[i].VisualBounds.OverlapArea(visible[j].VisualBounds, 0f, 0f);
                        Assert.IsTrue(ov <= 0.5f, $"Phone bubbles {visible[i].SlotIndex} and {visible[j].SlotIndex} overlap (area={ov:F1})");
                    }
                    float topOv = visible[i].VisualBounds.OverlapArea(bubbleCfg.ExclusionZones[0], 0f, 0f);
                    Assert.IsTrue(topOv <= 1f, $"Phone bubble {visible[i].SlotIndex} overlaps top HUD exclusion zone (area={topOv:F1})");
                }
            }
        }

        private static void AndroidUi_TouchDragThreshold_ScalesWithDpi()
        {
            Assert.AreEqual(10, MobileUiMetrics.ComputeTouchDragThreshold(96f, UiLayoutProfile.Desktop), "Desktop drag threshold stays Unity default 10px");
            int phone440 = MobileUiMetrics.ComputeTouchDragThreshold(440f, UiLayoutProfile.MobilePhone);
            Assert.IsTrue(phone440 >= 30 && phone440 <= 44, $"440dpi phone drag threshold expected in [30,44], got {phone440}");
            int missingDpi = MobileUiMetrics.ComputeTouchDragThreshold(0f, UiLayoutProfile.MobilePhone);
            Assert.IsTrue(missingDpi >= 24 && missingDpi <= 40, $"Fallback mobile drag threshold expected in [24,40], got {missingDpi}");
        }
    }
}
