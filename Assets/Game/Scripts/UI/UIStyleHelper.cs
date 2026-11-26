using System;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 《冰冷的她醒来之前 · Embalming Girl》暗夜学园「旧档案手账 × 防腐药剂」统一 UI 设计系统：
    /// - 第一层（桌面常驻）：低明度熏黑羊皮纸 + 做旧暗黄铜边框 + 干涸血红蜡封 + 暖象牙文字（绝不抢 3D 桌面戏）
    /// - 第二层（主动翻开案卷）：泛黄牛皮/羊皮纸页 + 深墨炭字 + 红笔批注 + 横线手账本（沉浸案卷阅读质感）
    /// - 双字体层级：华文中宋（标题/印章/播报/角色名）+ 清晰无衬线黑体（数值/正文/手账记录）
    /// </summary>
    public static class UIStyleHelper
    {
        // 第一层 · 桌面常驻暗暖色板
        public static readonly Color PanelBg = new Color(0.13f, 0.105f, 0.088f, 0.94f);
        public static readonly Color PanelBgSoft = new Color(0.15f, 0.12f, 0.10f, 0.90f);
        public static readonly Color CardBg = new Color(0.16f, 0.13f, 0.105f, 0.95f);

        // 克制复古强调色（做旧黄铜金 / 冷月青 / 干涸蜡封红 / 防腐液翡翠绿）
        public static readonly Color AccentGold = new Color(0.84f, 0.71f, 0.46f, 1f);
        public static readonly Color AccentBrass = new Color(0.69f, 0.56f, 0.36f, 1f);
        public static readonly Color AccentCyan = new Color(0.50f, 0.78f, 0.84f, 1f);
        public static readonly Color AccentCrimson = new Color(0.76f, 0.24f, 0.23f, 1f);
        public static readonly Color AccentEmerald = new Color(0.42f, 0.72f, 0.48f, 1f);

        // 第一层暗底文字色
        public static readonly Color TextPrimary = new Color(0.95f, 0.91f, 0.83f, 1f);
        public static readonly Color TextMuted = new Color(0.73f, 0.67f, 0.58f, 1f);

        // 第二层泛黄牛皮纸案卷墨水色
        public static readonly Color InkDark = new Color(0.14f, 0.11f, 0.09f, 1f);
        public static readonly Color InkMuted = new Color(0.36f, 0.29f, 0.23f, 1f);
        public static readonly Color InkCrimson = new Color(0.58f, 0.14f, 0.13f, 1f);
        public static readonly Color InkTeal = new Color(0.16f, 0.35f, 0.44f, 1f);

        // 暗暖实体按钮底色
        public static readonly Color ButtonNormal = new Color(0.22f, 0.175f, 0.14f, 0.95f);
        public static readonly Color ButtonAccentBlue = new Color(0.17f, 0.24f, 0.30f, 0.96f);
        public static readonly Color ButtonAccentJade = new Color(0.16f, 0.26f, 0.21f, 0.96f);
        public static readonly Color ButtonAccentWine = new Color(0.36f, 0.13f, 0.13f, 0.96f);
        public static readonly Color ButtonAccentViolet = new Color(0.25f, 0.16f, 0.27f, 0.96f);

        private static readonly Vector4 BorderSmoked = new Vector4(36f, 36f, 36f, 36f);
        private static readonly Vector4 BorderStudentId = new Vector4(34f, 26f, 34f, 26f);
        private static readonly Vector4 BorderBrassPill = new Vector4(40f, 20f, 40f, 20f);
        private static readonly Vector4 BorderDossier = new Vector4(48f, 48f, 48f, 48f);
        private static readonly Vector4 BorderSubcard = new Vector4(24f, 24f, 24f, 24f);
        private static readonly Vector4 BorderTornNote = new Vector4(36f, 24f, 36f, 24f);
        private static readonly Vector4 BorderComicBubble = new Vector4(56f, 42f, 56f, 42f);
        private static readonly Vector4 BorderComicNameTag = new Vector4(24f, 14f, 24f, 14f);
        private static readonly Vector4 BorderObsidianModal = new Vector4(56f, 56f, 56f, 56f);
        private static readonly Vector4 BorderVelvetTray = new Vector4(32f, 32f, 32f, 32f);
        private static readonly Vector4 BorderSuspectPlate = new Vector4(36f, 36f, 36f, 36f);
        private static readonly Vector4 BorderChunkyBtn = new Vector4(36f, 26f, 36f, 26f);
        private static readonly Vector4 BorderPaperTag = new Vector4(86f, 22f, 92f, 22f);
        private static readonly Vector4 BorderPanel = new Vector4(28f, 28f, 28f, 28f);
        private static readonly Vector4 BorderPill = new Vector4(34f, 16f, 34f, 16f);

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        public static Image CreatePanel(string name, Transform parent, Color bgColor, bool addOutline = false)
        {
            if (addOutline) return CreateSmokedPanel(name, parent, bgColor.a);
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bgColor;
            return img;
        }

        // ==================== 第一层：桌面常驻熏黑羊皮纸 + 暗黄铜材质 ====================

        public static Image CreateSmokedPanel(string name, Transform parent, float alpha = 0.96f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_smoked_panel", BorderSmoked, 1.45f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), PanelBg);
        }

        public static Image CreateStampCard(string name, Transform parent, float alpha = 0.96f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_stamp_card", BorderSmoked, 1.55f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), CardBg);
        }

        public static Image CreateStudentIdBadge(string name, Transform parent, float alpha = 0.94f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_student_id", BorderStudentId, 1.5f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), PanelBgSoft);
        }

        public static Image CreateBrassPill(string name, Transform parent, float alpha = 0.95f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_brass_pill", BorderBrassPill, 1.6f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), PanelBgSoft);
        }

        // ==================== 第二层：主动翻开泛黄牛皮纸案卷材质 ====================

        public static Image CreateDossierPage(string name, Transform parent, float alpha = 0.98f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_dossier_page", BorderDossier, 1.25f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), new Color(0.88f, 0.83f, 0.72f, alpha));
        }

        public static Image CreateJournalPage(string name, Transform parent, float alpha = 0.98f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_journal_page", BorderDossier, 1.25f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), new Color(0.85f, 0.80f, 0.69f, alpha));
        }

        public static Image CreateDossierSubcard(string name, Transform parent, Color tint)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_dossier_subcard", BorderSubcard, 1.4f, tint, new Color(0.82f, 0.75f, 0.64f, 0.95f));
        }

        public static Image CreateTornNote(string name, Transform parent, float alpha = 0.97f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_torn_note", BorderTornNote, 1.45f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), new Color(0.89f, 0.85f, 0.75f, alpha));
        }

        /// <summary>
        /// 日式悬疑漫画风格对话框主体（粗墨描边 + 暖象牙漫画纸底 + 底部细微网点 + 硬边漫画投影，1:1 九宫格无拉伸）。
        /// </summary>
        public static Image CreateComicBubbleBody(string name, Transform parent, float alpha = 0.99f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_comic_bubble_body", BorderComicBubble, 1.0f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), new Color(0.98f, 0.96f, 0.92f, alpha));
        }

        /// <summary>
        /// 暗夜卡牌主弹窗底板（杀戮尖塔2 × 邪恶铭刻 × 炉石风格：暗黑曜石皮革 + 雕刻做旧黄铜双框 + 四角铆钉）。
        /// </summary>
        public static Image CreateObsidianModal(string name, Transform parent, float alpha = 0.99f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_obsidian_modal", BorderObsidianModal, 1.0f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), PanelBg);
        }

        /// <summary>
        /// 嵌入式暗夜天鹅绒牌槽托盘（用于紧致承托查验卡牌、嫌疑人状态牌与规则条目，消除大面积空白）。
        /// </summary>
        public static Image CreateVelvetTray(string name, Transform parent, float alpha = 0.97f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_velvet_tray", BorderVelvetTray, 1.0f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), new Color(0.06f, 0.045f, 0.04f, alpha));
        }

        /// <summary>
        /// 可着色雕花金属边状态卡/卡牌底座（用于嫌疑人查凶铭板、手牌选择卡框、规则条目卡）。
        /// </summary>
        public static Image CreateSuspectPlate(string name, Transform parent, Color tint)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_suspect_plate", BorderSuspectPlate, 1.0f, tint, tint);
        }

        /// <summary>
        /// 艺术字标题横幅（生图金属雕刻书法 PNG，悬浮压在弹窗黄铜顶框之上，彻底消除普通系统字标题的违和感）。
        /// </summary>
        public static Image CreateArtTitleBanner(string name, Transform parent, string spriteName)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite(spriteName);
            if (sp != null) img.sprite = sp;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// 漫画对话框左上/右上角角色铭牌标签（深墨底 + 浅纸外框 + 复古暗金内细线）。
        /// </summary>
        public static Image CreateComicNameTag(string name, Transform parent, float alpha = 0.99f)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_comic_name_tag", BorderComicNameTag, 1.0f, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)), new Color(0.11f, 0.085f, 0.075f, alpha));
        }

        // ==================== 通用图标 / 装饰 / 渐变暗幕 ====================

        public static Image CreateRoundedPanel(string name, Transform parent, Color bgColor)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_panel_rounded", BorderPanel, 2.0f, bgColor, bgColor);
        }

        public static Image CreateTintedPill(string name, Transform parent, Color color)
        {
            return CreateSlicedSpritePanel(name, parent, "ui_pill_white", BorderPill, 1.6f, color, color);
        }

        public static Image CreateIcon(string name, Transform parent, string spriteName, bool preserveAspect = true, bool raycastTarget = false)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite(spriteName);
            if (sp != null) img.sprite = sp;
            img.preserveAspect = preserveAspect;
            img.color = Color.white;
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static Image CreateScrim(string name, Transform parent, string spriteName, Color tint, bool raycastTarget = false)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite(spriteName);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Simple;
            }
            img.color = tint;
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static Image CreateGoldDivider(string name, Transform parent, float alpha = 0.75f)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite("ui_divider_gold");
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Simple;
                img.color = new Color(1f, 1f, 1f, alpha);
            }
            else
            {
                img.color = new Color(AccentGold.r, AccentGold.g, AccentGold.b, alpha * 0.6f);
            }
            img.raycastTarget = false;
            return img;
        }

        public static Image CreateDot(string name, Transform parent, float size, Color color)
        {
            var rt = CreateRect(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite("ui_dot");
            if (sp != null) img.sprite = sp;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // ==================== 移动端自适应排版与安全区辅助 ====================

        public static bool IsMobile => MobileUiMetrics.IsMobile;
        public static bool IsPhone => MobileUiMetrics.IsPhone;

        public static float Pick(float desktop, float phone, float? tablet = null)
        {
            return MobileUiMetrics.Pick(desktop, phone, tablet);
        }

        public static float ScaleFont(float desktopSize)
        {
            return MobileUiMetrics.ScaleFontSize(desktopSize);
        }

        public static string FormatRichText(string content)
        {
            return MobileUiMetrics.ScaleRichTextSizes(content);
        }

        public static void ApplyAutoSize(TMP_Text txt, float desktopMin, float desktopMax)
        {
            if (txt == null) return;
            float scaledMax = MobileUiMetrics.ScaleFontSize(desktopMax);
            float scaledMin = MobileUiMetrics.ScaleFontMin(desktopMin, scaledMax);
            txt.enableAutoSizing = true;
            txt.fontSizeMax = scaledMax;
            txt.fontSizeMin = scaledMin;
            txt.fontSize = scaledMax;
        }

        public static void ConfigureTouchScroll(ScrollRect scroll)
        {
            if (scroll == null) return;
            if (MobileUiMetrics.IsMobile)
            {
                scroll.movementType = ScrollRect.MovementType.Elastic;
                scroll.elasticity = 0.08f;
                scroll.inertia = true;
                scroll.decelerationRate = 0.135f;
                scroll.scrollSensitivity = 42f;
            }
            else
            {
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 36f;
            }
        }

        public static Vector2 FitModalWindow(
            RectTransform win,
            Transform canvasContext,
            float desiredW,
            float desiredH,
            float topOverhang = 0f,
            float marginX = 24f,
            float marginY = 20f)
        {
            if (win == null) return new Vector2(desiredW, desiredH);
            if (!MobileUiMetrics.IsMobile)
            {
                var size = new Vector2(desiredW, desiredH);
                win.sizeDelta = size;
                return size;
            }

            var adapter = MobileAdaptiveCanvas.EnsureOnCanvas(canvasContext != null ? canvasContext : win);
            Vector2 canvasSize = adapter != null
                ? adapter.CurrentCanvasSize
                : new Vector2(MobileUiMetrics.ReferenceWidth, MobileUiMetrics.ReferenceHeight);
            UiSafeInsets insets = adapter != null ? adapter.CurrentInsets : UiSafeInsets.Zero;

            MobileUiMetrics.FitModalSize(
                desiredW, desiredH,
                canvasSize.x, canvasSize.y,
                insets, topOverhang, marginX, marginY,
                out float fittedW, out float fittedH);
            var fitted = new Vector2(fittedW, fittedH);
            win.sizeDelta = fitted;
            return fitted;
        }

        public static TextMeshProUGUI CreateScrollableText(
            string name,
            Transform parent,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft,
            float padX = 22f,
            float padY = 16f,
            float lineSpacing = 4.5f,
            bool bold = false,
            bool useSerif = false)
        {
            var scrollGo = new GameObject(name + "_Scroll", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(parent, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            StretchFull(scrollRt, 6f, 6f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewport.transform.SetParent(scrollRt, false);
            var vpRt = viewport.GetComponent<RectTransform>();
            StretchFull(vpRt);
            // 透明底图保证移动端手指在任意文字留白处均可顺畅拖动滚动
            var vpImg = viewport.GetComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0f);
            vpImg.raycastTarget = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpRt, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            int px = Mathf.RoundToInt(padX);
            int py = Mathf.RoundToInt(padY);
            vlg.padding = new RectOffset(px, px, py, py + 8);
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var txt = CreateText(name, contentRt, content, fontSize, color, align, bold, useSerif);
            txt.lineSpacing = lineSpacing;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = vpRt;
            scroll.content = contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            ConfigureTouchScroll(scroll);
            return txt;
        }

        // ==================== 双字体雕刻排版（融入暗夜卡牌质感，杜绝贴图漂浮违和感） ====================

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            bool bold = false,
            bool useSerif = false)
        {
            var rt = CreateRect(name, parent);
            var txt = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var font = useSerif ? ResourceLoader.LoadChineseSerifFont() : ResourceLoader.LoadChineseFont();
            if (font != null) txt.font = font;
            float resolvedSize = MobileUiMetrics.ScaleFontSize(fontSize);
            txt.text = MobileUiMetrics.ScaleRichTextSizes(content);
            txt.fontSize = resolvedSize;
            txt.color = color;
            txt.alignment = align;
            txt.enableWordWrapping = true;
            txt.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            txt.raycastTarget = false;

            ApplyCardGameTypography(txt, color, resolvedSize, bold, useSerif);
            return txt;
        }

        /// <summary>
        /// 参照杀戮尖塔2 / 炉石 / 小丑牌的文字融合规范：
        /// 暗底浅字自动加柔和深墨投影与微距字间，衬线大标题自动附加香槟金立体纵渐变，让文字牢牢“刻”进 UI 材质中。
        /// </summary>
        private static void ApplyCardGameTypography(TextMeshProUGUI txt, Color baseColor, float fontSize, bool bold, bool useSerif)
        {
            float lum = baseColor.r * 0.299f + baseColor.g * 0.587f + baseColor.b * 0.114f;
            if (lum > 0.42f)
            {
                var shadow = txt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.015f, 0.01f, 0.88f);
                shadow.effectDistance = fontSize >= 20f ? new Vector2(1.8f, -2.2f) : new Vector2(1.2f, -1.5f);

                if (useSerif)
                {
                    txt.characterSpacing = fontSize >= 20f ? 2.6f : 1.1f;
                }

                if (bold && useSerif && fontSize >= 18f)
                {
                    // 顶部暖香槟高光 → 底部沉稳古铜，呈现经典卡牌游戏金属浮雕字感
                    Color topCol = Color.Lerp(baseColor, new Color(1f, 0.97f, 0.88f, baseColor.a), 0.34f);
                    Color botCol = Color.Lerp(baseColor, new Color(baseColor.r * 0.72f, baseColor.g * 0.66f, baseColor.b * 0.56f, baseColor.a), 0.55f);
                    txt.enableVertexGradient = true;
                    txt.colorGradient = new VertexGradient(topCol, topCol, botCol, botCol);
                }
            }
            else if (useSerif && bold)
            {
                txt.characterSpacing = 1.4f;
            }
        }

        // ==================== 实体拟物交互按钮（内置 UIMotionJuice 物理回弹手感） ====================

        /// <summary>
        /// 主菜单专属「手撕熏黑牛皮纸档案签」按钮（带黄铜孔眼、右撕毛边、可选红蜡封章与悬停右滑微倾）。
        /// </summary>
        public static Button CreatePaperTagButton(
            string name,
            Transform parent,
            string label,
            UnityEngine.Events.UnityAction onClick,
            out TMP_Text badgeLabel,
            string initialBadge = null,
            bool withWaxSeal = false,
            float restTiltDeg = 0f)
        {
            var img = CreateSlicedSpritePanel(
                name, parent, "ui_paper_tag", BorderPaperTag, 1.85f,
                withWaxSeal ? new Color(1.06f, 1.00f, 0.94f, 0.98f) : new Color(0.95f, 0.92f, 0.89f, 0.94f),
                ButtonNormal);

            var rt = img.rectTransform;
            var btn = ConfigureButtonTransition(rt.gameObject, img, onClick);

            var txt = CreateText(
                "Label", rt, label,
                withWaxSeal ? 24f : 20f,
                withWaxSeal ? TextPrimary : new Color(0.90f, 0.86f, 0.78f, 1f),
                TextAlignmentOptions.Left,
                bold: withWaxSeal || IsMobile,
                useSerif: true);
            txt.enableWordWrapping = false;
            txt.overflowMode = TextOverflowModes.Ellipsis;
            if (IsMobile)
            {
                ApplyAutoSize(txt, withWaxSeal ? 18f : 16f, withWaxSeal ? 24f : 20f);
            }
            txt.rectTransform.anchorMin = new Vector2(0f, 0f);
            txt.rectTransform.anchorMax = new Vector2(withWaxSeal ? 0.78f : (initialBadge != null ? 0.71f : 0.90f), 1f);
            txt.rectTransform.offsetMin = new Vector2(Pick(56f, 64f, 60f), 0f);
            txt.rectTransform.offsetMax = Vector2.zero;

            badgeLabel = null;
            if (initialBadge != null)
            {
                var pill = CreateBrassPill("StatusTag", rt, 0.94f);
                pill.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                pill.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                pill.rectTransform.pivot = new Vector2(1f, 0.5f);
                pill.rectTransform.anchoredPosition = new Vector2(Pick(-34f, -32f, -34f), 0f);
                pill.rectTransform.sizeDelta = new Vector2(Pick(78f, 120f, 98f), Pick(26f, 40f, 32f));
                pill.raycastTarget = false;

                badgeLabel = CreateText("BadgeTxt", pill.transform, initialBadge, 13f, AccentEmerald, TextAlignmentOptions.Center, bold: IsMobile);
                badgeLabel.enableWordWrapping = false;
                if (IsMobile) ApplyAutoSize(badgeLabel, 11.5f, 13f);
                StretchFull(badgeLabel.rectTransform, 6f, 0f);
            }

            if (withWaxSeal)
            {
                var seal = CreateIcon("WaxSeal", rt, "ui_wax_seal");
                seal.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                seal.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                seal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                seal.rectTransform.anchoredPosition = new Vector2(Pick(-34f, -40f, -36f), 2f);
                float sealSize = Pick(66f, 78f, 72f);
                seal.rectTransform.sizeDelta = new Vector2(sealSize, sealSize);
                seal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -8f);
            }

            var juice = rt.gameObject.AddComponent<UIMotionJuice>();
            juice.HoverScale = withWaxSeal ? 1.055f : 1.038f;
            juice.PressScale = 0.95f;
            juice.SetRestTilt(restTiltDeg);
            juice.HoverTiltDeg = 0f;
            juice.HoverSlideX = IsMobile ? 8f : 16f;
            return btn;
        }

        /// <summary>
        /// 牌局核心三选一「手绘主题印章卡」（眼眸 / 药瓶 / 血手掌，支持悬停联动 3D 桌面光圈）。
        /// </summary>
        public static Button CreateActionSealButton(
            string name,
            Transform parent,
            string iconSpriteName,
            string title,
            string subtitle,
            Color accentTitleColor,
            UnityEngine.Events.UnityAction onClick,
            Action<bool> onHoverChanged = null,
            float restTiltDeg = 0f)
        {
            var img = CreateStampCard(name, parent, 0.97f);
            var rt = img.rectTransform;
            var btn = ConfigureButtonTransition(rt.gameObject, img, onClick);

            var icon = CreateIcon("SealIcon", rt, iconSpriteName);
            icon.rectTransform.anchorMin = new Vector2(0.5f, IsMobile ? 0.50f : 0.46f);
            icon.rectTransform.anchorMax = new Vector2(0.5f, 0.95f);
            icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            float halfIconW = Pick(34f, 44f, 38f);
            icon.rectTransform.offsetMin = new Vector2(-halfIconW, 0f);
            icon.rectTransform.offsetMax = new Vector2(halfIconW, 0f);

            var titleTxt = CreateText("Title", rt, title, 18f, accentTitleColor, TextAlignmentOptions.Center, bold: true, useSerif: true);
            titleTxt.enableWordWrapping = false;
            if (IsMobile) ApplyAutoSize(titleTxt, 15f, 18f);
            titleTxt.rectTransform.anchorMin = new Vector2(0.04f, IsMobile ? 0.25f : 0.22f);
            titleTxt.rectTransform.anchorMax = new Vector2(0.96f, IsMobile ? 0.49f : 0.45f);
            titleTxt.rectTransform.offsetMin = Vector2.zero;
            titleTxt.rectTransform.offsetMax = Vector2.zero;

            var subTxt = CreateText("Subtitle", rt, subtitle, 12.5f, TextMuted, TextAlignmentOptions.Center);
            subTxt.enableWordWrapping = false;
            if (IsMobile) ApplyAutoSize(subTxt, 11f, 12.5f);
            subTxt.rectTransform.anchorMin = new Vector2(0.04f, 0.04f);
            subTxt.rectTransform.anchorMax = new Vector2(0.96f, IsMobile ? 0.25f : 0.23f);
            subTxt.rectTransform.offsetMin = Vector2.zero;
            subTxt.rectTransform.offsetMax = Vector2.zero;

            var juice = rt.gameObject.AddComponent<UIMotionJuice>();
            juice.HoverScale = 1.075f;
            juice.PressScale = 0.93f;
            juice.SetRestTilt(restTiltDeg);
            juice.HoverTiltDeg = 0f;
            juice.OnHoverChanged = onHoverChanged;
            return btn;
        }

        /// <summary>
        /// 炉石 / 杀戮尖塔2 质感「立体斜边金属嵌框实体按钮」（适用于弹窗确认、分支抉择与主操作）。
        /// </summary>
        public static Button CreateButton(
            string name,
            Transform parent,
            string label,
            float fontSize,
            Color bgColor,
            UnityEngine.Events.UnityAction onClick = null,
            bool useSerif = true)
        {
            var img = CreateSlicedSpritePanel(name, parent, "ui_chunky_btn", BorderChunkyBtn, 1.0f, bgColor, bgColor);
            var btn = ConfigureButtonTransition(img.gameObject, img, onClick);

            var txt = CreateText("Label", img.transform, label, fontSize, TextPrimary, TextAlignmentOptions.Center, bold: true, useSerif: useSerif);
            if (IsMobile && (string.IsNullOrEmpty(label) || !label.Contains("\n")))
            {
                txt.enableWordWrapping = false;
                ApplyAutoSize(txt, Mathf.Max(13f, fontSize - 4f), fontSize);
            }
            StretchFull(txt.rectTransform, Pick(18f, 16f, 18f), Pick(6f, 5f, 6f));

            var juice = img.gameObject.AddComponent<UIMotionJuice>();
            juice.HoverScale = 1.05f;
            juice.PressScale = 0.94f;
            return btn;
        }

        /// <summary>
        /// 暗铜细边悬浮胶囊按钮（用于顶部轻量工具栏与关闭案卷按钮）。
        /// </summary>
        public static Button CreatePillButton(
            string name,
            Transform parent,
            string label,
            float fontSize,
            Color tintColor,
            UnityEngine.Events.UnityAction onClick = null,
            bool useBrassStyle = true)
        {
            Image img = useBrassStyle
                ? CreateBrassPill(name, parent, tintColor.a)
                : CreateTintedPill(name, parent, tintColor);

            if (useBrassStyle) img.color = tintColor;

            var btn = ConfigureButtonTransition(img.gameObject, img, onClick);
            var txt = CreateText("Label", img.transform, label, fontSize, TextPrimary, TextAlignmentOptions.Center, bold: IsMobile, useSerif: true);
            if (IsMobile)
            {
                txt.enableWordWrapping = false;
                ApplyAutoSize(txt, Mathf.Max(12f, fontSize - 3.5f), fontSize);
            }
            StretchFull(txt.rectTransform, Pick(12f, 10f, 12f), 2f);

            var juice = img.gameObject.AddComponent<UIMotionJuice>();
            juice.HoverScale = 1.05f;
            juice.PressScale = 0.94f;
            return btn;
        }

        private static Image CreateSlicedSpritePanel(string name, Transform parent, string spriteName, Vector4 border, float ppuMul, Color color, Color fallbackColor)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite(spriteName, border);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = ppuMul;
                img.color = color;
            }
            else
            {
                img.color = fallbackColor;
            }
            return img;
        }

        private static Button ConfigureButtonTransition(GameObject go, Graphic target, UnityEngine.Events.UnityAction onClick)
        {
            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.16f, 1.13f, 1.08f, 1f);
            colors.pressedColor = new Color(0.84f, 0.82f, 0.80f, 1f);
            colors.selectedColor = new Color(1.08f, 1.06f, 1.03f, 1f);
            colors.disabledColor = new Color(0.58f, 0.56f, 0.54f, 0.45f);
            colors.fadeDuration = 0.12f;
            btn.colors = colors;
            btn.targetGraphic = target;
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        public static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
