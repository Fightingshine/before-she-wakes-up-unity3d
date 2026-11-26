using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    /// <summary>
    /// 多人对局（3~6 人）漫画对白气泡的纯 C# 二维防重叠布局求解器：
    /// 综合考虑气泡本体、上方凸出的角色铭牌、下方凸出的指向尖尾、顶部 HUD 引导条禁区与相邻人物头部位置，
    /// 通过多候选方位择优 + 双向分离松弛 + 最旧冲突气泡兜底退场，确保任意时刻同屏气泡零重叠且不遮挡顶部引导栏。
    /// </summary>
    public static class DialogueBubbleLayoutSolver
    {
        public struct Rect2D
        {
            public float MinX;
            public float MaxX;
            public float MinY;
            public float MaxY;

            public Rect2D(float minX, float maxX, float minY, float maxY)
            {
                MinX = minX;
                MaxX = maxX;
                MinY = minY;
                MaxY = maxY;
            }

            public static Rect2D FromBubbleCenter(float cx, float cy, float w, float h, float topExt, float bottomExt)
            {
                return new Rect2D(
                    cx - w * 0.5f,
                    cx + w * 0.5f,
                    cy - h * 0.5f - bottomExt,
                    cy + h * 0.5f + topExt);
            }

            public float OverlapArea(Rect2D other, float padX = 0f, float padY = 0f)
            {
                float ox = Math.Min(MaxX + padX, other.MaxX) - Math.Max(MinX - padX, other.MinX);
                if (ox <= 0f) return 0f;
                float oy = Math.Min(MaxY + padY, other.MaxY) - Math.Max(MinY - padY, other.MinY);
                return oy > 0f ? ox * oy : 0f;
            }
        }

        public struct BubbleInput
        {
            public int SlotIndex;
            public float HeadX;
            public float HeadY;
            public float Width;
            public float Height;
            /// <summary>单调递增的发言序号，越大越新、优先级越高。</summary>
            public int Order;
        }

        public struct BubblePlacement
        {
            public int SlotIndex;
            public float CenterX;
            public float CenterY;
            public bool TailRight;
            public bool Hidden;
            public Rect2D VisualBounds;
        }

        public struct LayoutConfig
        {
            public float HalfCanvasW;
            public float HalfCanvasH;
            public float EdgePadX;
            public float TopOuterMargin;
            public float BottomSafeMargin;
            public float TopExt;
            public float BottomExt;
            public float BubbleGapX;
            public float BubbleGapY;
            public Rect2D[] ExclusionZones;
            public Rect2D[] CharacterHeadZones;

            public static LayoutConfig CreateDefault(
                float halfCanvasW,
                float halfCanvasH,
                bool rightInspectorVisible = false,
                bool leftTutorialMentorVisible = false)
            {
                return CreateForViewport(
                    halfCanvasW,
                    halfCanvasH,
                    rightInspectorVisible,
                    leftTutorialMentorVisible,
                    UiLayoutProfile.Desktop,
                    UiSafeInsets.Zero);
            }

            public static LayoutConfig CreateForViewport(
                float halfCanvasW,
                float halfCanvasH,
                bool rightInspectorVisible,
                bool leftTutorialMentorVisible,
                UiLayoutProfile profile,
                UiSafeInsets safeInsets)
            {
                bool isMobile = profile != UiLayoutProfile.Desktop;
                bool isPhone = profile == UiLayoutProfile.MobilePhone;
                float topPad = safeInsets.Top;
                float bottomPad = safeInsets.Bottom;
                float sidePad = Math.Max(safeInsets.Left, safeInsets.Right);

                var exclusions = new List<Rect2D>(3);
                // 顶部中央针筒液位条 + 悬浮引导条
                float topCenterHalfW = isPhone ? 406f : (isMobile ? 366f : 330f);
                float topCenterDepth = isPhone ? 276f : (isMobile ? 250f : 226f);
                exclusions.Add(new Rect2D(-topCenterHalfW, topCenterHalfW, halfCanvasH - topCenterDepth - topPad, halfCanvasH));
                if (rightInspectorVisible)
                {
                    float inspReserveW = (isPhone ? 464f : (isMobile ? 446f : 432f)) + safeInsets.Right;
                    float inspHalfH = isPhone ? 390f : 365f;
                    exclusions.Add(new Rect2D(halfCanvasW - inspReserveW, halfCanvasW, -inspHalfH, inspHalfH - 25f));
                }
                if (leftTutorialMentorVisible)
                {
                    float leftX = -halfCanvasW + safeInsets.Left + 16f;
                    float mentorW = isPhone ? 576f : (isMobile ? 510f : 432f);
                    float mentorTop = halfCanvasH - (isPhone ? 80f : 66f) - topPad;
                    float mentorBottom = mentorTop - (isPhone ? 410f : (isMobile ? 344f : 274f));
                    exclusions.Add(new Rect2D(leftX, leftX + mentorW, mentorBottom, mentorTop));
                }

                return new LayoutConfig
                {
                    HalfCanvasW = halfCanvasW,
                    HalfCanvasH = halfCanvasH,
                    EdgePadX = (isMobile ? 20f : 24f) + sidePad,
                    TopOuterMargin = (isPhone ? 106f : (isMobile ? 98f : 92f)) + topPad,
                    BottomSafeMargin = (isPhone ? 248f : (isMobile ? 238f : 228f)) + bottomPad,
                    TopExt = isPhone ? 28f : (isMobile ? 25f : 22f),
                    BottomExt = isPhone ? 24f : 22f,
                    BubbleGapX = isPhone ? 14f : 16f,
                    BubbleGapY = isPhone ? 12f : 14f,
                    ExclusionZones = exclusions.ToArray(),
                    CharacterHeadZones = Array.Empty<Rect2D>()
                };
            }
        }

        public static BubblePlacement[] Solve(IReadOnlyList<BubbleInput> inputs, LayoutConfig cfg)
        {
            if (inputs == null || inputs.Count == 0)
                return Array.Empty<BubblePlacement>();

            int count = inputs.Count;
            // 按最新优先排序：最新发言者获得最理想方位，较早气泡主动让位或在极端拥挤时优雅退场
            var ordered = new List<BubbleInput>(count);
            for (int i = 0; i < count; i++) ordered.Add(inputs[i]);
            ordered.Sort((a, b) => b.Order.CompareTo(a.Order));

            var placed = new List<BubblePlacement>(count);
            for (int i = 0; i < ordered.Count; i++)
            {
                var item = ordered[i];
                var best = FindBestCandidate(item, placed, cfg, out float bestOverlapWithBubbles);

                // 若候选搜索后仍与已放置气泡或 HUD 禁区相交，尝试向空白方向做局部松弛推开
                float hudOverlapNow = ComputeZoneOverlap(best.VisualBounds, cfg.ExclusionZones, 6f, 6f);
                if (bestOverlapWithBubbles > 0.5f || hudOverlapNow > 1f)
                {
                    best = TryRelaxPosition(item, best, placed, cfg, out bestOverlapWithBubbles);
                }

                // 极端情况（如 6 人局连续高速刷屏且局部无足够安全空位）：优先保留最新气泡，让当前更旧的冲突气泡退场
                if (bestOverlapWithBubbles > 0.5f)
                {
                    best.Hidden = true;
                }

                placed.Add(best);
            }

            return placed.ToArray();
        }

        private static BubblePlacement FindBestCandidate(
            BubbleInput item,
            List<BubblePlacement> alreadyPlaced,
            LayoutConfig cfg,
            out float bestBubbleOverlap)
        {
            float sideDx = item.Width * 0.44f + 46f;
            float farDx = item.Width * 0.56f + 86f;

            // 根据角色所在横坐标决定首选朝向：
            // 偏右角色优先放左侧或外侧，偏左角色优先放右侧或外侧，居中角色同时评估左/右避开顶部中央引导栏
            bool defaultLeft = item.HeadX > 70f;
            float dir1 = defaultLeft ? -1f : 1f;
            float dir2 = -dir1;

            // 多组自然漫画方位候选（涵盖左右两侧、标准高度、高/低错落、正上方偏置与外扩避让）
            float[] candDx =
            {
                dir1 * sideDx,
                dir2 * sideDx,
                dir1 * sideDx,
                dir2 * sideDx,
                dir1 * farDx,
                dir2 * farDx,
                dir1 * sideDx,
                dir2 * sideDx,
                dir1 * farDx,
                dir2 * farDx,
                0f,
                dir1 * (sideDx * 0.65f),
                dir2 * (sideDx * 0.65f)
            };
            float[] candDy =
            {
                96f,
                96f,
                148f,
                148f,
                96f,
                96f,
                34f,
                34f,
                156f,
                156f,
                138f,
                -18f,
                -18f
            };

            BubblePlacement best = default;
            float bestScore = float.MaxValue;
            bestBubbleOverlap = float.MaxValue;

            for (int c = 0; c < candDx.Length; c++)
            {
                float cx = ClampX(item.HeadX + candDx[c], item.Width, cfg);
                float cy = ClampY(item.HeadY + candDy[c], item.Height, cfg);
                var bounds = Rect2D.FromBubbleCenter(cx, cy, item.Width, item.Height, cfg.TopExt, cfg.BottomExt);

                float bubbleOverlap = ComputeBubbleOverlap(bounds, alreadyPlaced, cfg.BubbleGapX, cfg.BubbleGapY);
                float hudOverlap = ComputeZoneOverlap(bounds, cfg.ExclusionZones, 8f, 8f);
                float headOverlap = ComputeOtherHeadOverlap(bounds, item, cfg.CharacterHeadZones);

                float dxFromHead = cx - item.HeadX;
                float dyFromHead = cy - (item.HeadY + 92f);
                float distCost = (float)Math.Sqrt(dxFromHead * dxFromHead + dyFromHead * dyFromHead) * 0.45f;
                float secondarySidePenalty = (c % 2 == 1) ? 18f : 0f;
                float lowPenalty = cy < item.HeadY + 12f ? 55f : 0f;

                float score = bubbleOverlap * 5000f
                            + hudOverlap * 1200f
                            + headOverlap * 80f
                            + distCost
                            + secondarySidePenalty
                            + lowPenalty;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestBubbleOverlap = bubbleOverlap;
                    best = new BubblePlacement
                    {
                        SlotIndex = item.SlotIndex,
                        CenterX = cx,
                        CenterY = cy,
                        TailRight = cx < item.HeadX,
                        Hidden = false,
                        VisualBounds = bounds
                    };
                }
            }

            return best;
        }

        private static BubblePlacement TryRelaxPosition(
            BubbleInput item,
            BubblePlacement current,
            List<BubblePlacement> alreadyPlaced,
            LayoutConfig cfg,
            out float remainingOverlap)
        {
            float cx = current.CenterX;
            float cy = current.CenterY;

            for (int iter = 0; iter < 8; iter++)
            {
                var bounds = Rect2D.FromBubbleCenter(cx, cy, item.Width, item.Height, cfg.TopExt, cfg.BottomExt);
                bool moved = false;

                for (int i = 0; i < alreadyPlaced.Count; i++)
                {
                    var other = alreadyPlaced[i];
                    if (other.Hidden) continue;
                    var ob = other.VisualBounds;
                    float ox = Math.Min(bounds.MaxX + cfg.BubbleGapX, ob.MaxX) - Math.Max(bounds.MinX - cfg.BubbleGapX, ob.MinX);
                    float oy = Math.Min(bounds.MaxY + cfg.BubbleGapY, ob.MaxY) - Math.Max(bounds.MinY - cfg.BubbleGapY, ob.MinY);
                    if (ox <= 0f || oy <= 0f) continue;

                    // 优先沿重叠较小或横向展开方向推离
                    if (ox <= oy * 1.25f)
                    {
                        float pushDir = cx >= other.CenterX ? 1f : -1f;
                        float nextX = ClampX(cx + pushDir * (ox + 4f), item.Width, cfg);
                        if (Math.Abs(nextX - cx) > 0.5f)
                        {
                            cx = nextX;
                            moved = true;
                        }
                        else
                        {
                            float altY = ClampY(cy + (cy >= other.CenterY ? (oy + 4f) : -(oy + 4f)), item.Height, cfg);
                            if (Math.Abs(altY - cy) > 0.5f) { cy = altY; moved = true; }
                        }
                    }
                    else
                    {
                        float pushDirY = cy <= other.CenterY ? -1f : 1f;
                        float nextY = ClampY(cy + pushDirY * (oy + 4f), item.Height, cfg);
                        if (Math.Abs(nextY - cy) > 0.5f)
                        {
                            cy = nextY;
                            moved = true;
                        }
                        else
                        {
                            float altX = ClampX(cx + (cx >= other.CenterX ? (ox + 4f) : -(ox + 4f)), item.Width, cfg);
                            if (Math.Abs(altX - cx) > 0.5f) { cx = altX; moved = true; }
                        }
                    }

                    bounds = Rect2D.FromBubbleCenter(cx, cy, item.Width, item.Height, cfg.TopExt, cfg.BottomExt);
                }

                // 同时推离顶部中央 HUD 引导条、右侧卡面检视框与左上教学导师卡
                if (cfg.ExclusionZones != null)
                {
                    for (int z = 0; z < cfg.ExclusionZones.Length; z++)
                    {
                        var ez = cfg.ExclusionZones[z];
                        if (bounds.OverlapArea(ez, 6f, 6f) <= 0f) continue;

                        // 右侧高大检视框优先向左推离，左侧教学卡优先向右推离，顶部中央条优先向下推离
                        if (ez.MinX > 0f && ez.MaxX >= cfg.HalfCanvasW - 8f)
                        {
                            float pushLeftX = ClampX(ez.MinX - 10f - item.Width * 0.5f, item.Width, cfg);
                            if (pushLeftX < cx - 1f)
                            {
                                cx = pushLeftX;
                                moved = true;
                                bounds = Rect2D.FromBubbleCenter(cx, cy, item.Width, item.Height, cfg.TopExt, cfg.BottomExt);
                            }
                        }
                        else if (ez.MaxX < 0f && ez.MinX <= -cfg.HalfCanvasW + 32f)
                        {
                            float pushRightX = ClampX(ez.MaxX + 10f + item.Width * 0.5f, item.Width, cfg);
                            if (pushRightX > cx + 1f)
                            {
                                cx = pushRightX;
                                moved = true;
                                bounds = Rect2D.FromBubbleCenter(cx, cy, item.Width, item.Height, cfg.TopExt, cfg.BottomExt);
                            }
                        }
                        else
                        {
                            float pushDownY = ClampY(ez.MinY - 10f - item.Height * 0.5f - cfg.TopExt, item.Height, cfg);
                            if (pushDownY < cy - 1f)
                            {
                                cy = pushDownY;
                                moved = true;
                                bounds = Rect2D.FromBubbleCenter(cx, cy, item.Width, item.Height, cfg.TopExt, cfg.BottomExt);
                            }
                        }
                    }
                }

                if (!moved) break;
            }

            var finalBounds = Rect2D.FromBubbleCenter(cx, cy, item.Width, item.Height, cfg.TopExt, cfg.BottomExt);
            remainingOverlap = ComputeBubbleOverlap(finalBounds, alreadyPlaced, cfg.BubbleGapX, cfg.BubbleGapY);
            return new BubblePlacement
            {
                SlotIndex = item.SlotIndex,
                CenterX = cx,
                CenterY = cy,
                TailRight = cx < item.HeadX,
                Hidden = false,
                VisualBounds = finalBounds
            };
        }

        private static float ClampX(float x, float w, LayoutConfig cfg)
        {
            float minX = -cfg.HalfCanvasW + w * 0.5f + cfg.EdgePadX;
            float maxX = cfg.HalfCanvasW - w * 0.5f - cfg.EdgePadX;
            if (minX > maxX) return 0f;
            if (x < minX) return minX;
            if (x > maxX) return maxX;
            return x;
        }

        private static float ClampY(float y, float h, LayoutConfig cfg)
        {
            float minY = -cfg.HalfCanvasH + h * 0.5f + cfg.BottomExt + cfg.BottomSafeMargin;
            float maxY = cfg.HalfCanvasH - h * 0.5f - cfg.TopExt - cfg.TopOuterMargin;
            if (minY > maxY) return (minY + maxY) * 0.5f;
            if (y < minY) return minY;
            if (y > maxY) return maxY;
            return y;
        }

        private static float ComputeBubbleOverlap(Rect2D bounds, List<BubblePlacement> placed, float gapX, float gapY)
        {
            float sum = 0f;
            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i].Hidden) continue;
                sum += bounds.OverlapArea(placed[i].VisualBounds, gapX, gapY);
            }
            return sum;
        }

        private static float ComputeZoneOverlap(Rect2D bounds, Rect2D[] zones, float padX, float padY)
        {
            if (zones == null || zones.Length == 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < zones.Length; i++)
            {
                sum += bounds.OverlapArea(zones[i], padX, padY);
            }
            return sum;
        }

        private static float ComputeOtherHeadOverlap(Rect2D bounds, BubbleInput self, Rect2D[] headZones)
        {
            if (headZones == null || headZones.Length == 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < headZones.Length; i++)
            {
                var hz = headZones[i];
                // 自身头顶上方的正常气泡不计入“遮挡他人面部”惩罚
                if (self.HeadX >= hz.MinX - 8f && self.HeadX <= hz.MaxX + 8f && self.HeadY >= hz.MinY - 8f && self.HeadY <= hz.MaxY + 8f)
                    continue;
                sum += bounds.OverlapArea(hz, 6f, 6f);
            }
            return sum;
        }
    }
}
