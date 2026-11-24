using System;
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

        // ==================== 双字体排版 ====================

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
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.enableWordWrapping = true;
            txt.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            txt.raycastTarget = false;
            return txt;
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
                bold: withWaxSeal,
                useSerif: true);
            txt.rectTransform.anchorMin = new Vector2(0f, 0f);
            txt.rectTransform.anchorMax = new Vector2(withWaxSeal ? 0.78f : 0.72f, 1f);
            txt.rectTransform.offsetMin = new Vector2(56f, 0f);
            txt.rectTransform.offsetMax = Vector2.zero;

            badgeLabel = null;
            if (initialBadge != null)
            {
                var pill = CreateBrassPill("StatusTag", rt, 0.94f);
                pill.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                pill.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                pill.rectTransform.pivot = new Vector2(1f, 0.5f);
                pill.rectTransform.anchoredPosition = new Vector2(-34f, 0f);
                pill.rectTransform.sizeDelta = new Vector2(78f, 26f);
                pill.raycastTarget = false;

                badgeLabel = CreateText("BadgeTxt", pill.transform, initialBadge, 13f, AccentEmerald, TextAlignmentOptions.Center);
                StretchFull(badgeLabel.rectTransform, 4f, 0f);
            }

            if (withWaxSeal)
            {
                var seal = CreateIcon("WaxSeal", rt, "ui_wax_seal");
                seal.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                seal.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                seal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                seal.rectTransform.anchoredPosition = new Vector2(-34f, 2f);
                seal.rectTransform.sizeDelta = new Vector2(66f, 66f);
                seal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -8f);
            }

            var juice = rt.gameObject.AddComponent<UIMotionJuice>();
            juice.HoverScale = withWaxSeal ? 1.055f : 1.038f;
            juice.PressScale = 0.95f;
            juice.SetRestTilt(restTiltDeg);
            juice.HoverTiltDeg = 0f;
            juice.HoverSlideX = 16f;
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
            icon.rectTransform.anchorMin = new Vector2(0.5f, 0.46f);
            icon.rectTransform.anchorMax = new Vector2(0.5f, 0.94f);
            icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            icon.rectTransform.offsetMin = new Vector2(-34f, 0f);
            icon.rectTransform.offsetMax = new Vector2(34f, 0f);

            var titleTxt = CreateText("Title", rt, title, 18f, accentTitleColor, TextAlignmentOptions.Center, bold: true, useSerif: true);
            titleTxt.rectTransform.anchorMin = new Vector2(0.04f, 0.22f);
            titleTxt.rectTransform.anchorMax = new Vector2(0.96f, 0.45f);
            titleTxt.rectTransform.offsetMin = Vector2.zero;
            titleTxt.rectTransform.offsetMax = Vector2.zero;

            var subTxt = CreateText("Subtitle", rt, subtitle, 12.5f, TextMuted, TextAlignmentOptions.Center);
            subTxt.rectTransform.anchorMin = new Vector2(0.04f, 0.04f);
            subTxt.rectTransform.anchorMax = new Vector2(0.96f, 0.23f);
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
        /// 暗铜圆角实体按钮（适用于案卷底部主操作与目标选择）。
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
            var img = CreateRoundedPanel(name, parent, bgColor);
            var btn = ConfigureButtonTransition(img.gameObject, img, onClick);

            var txt = CreateText("Label", img.transform, label, fontSize, TextPrimary, TextAlignmentOptions.Center, bold: true, useSerif: useSerif);
            StretchFull(txt.rectTransform, 14f, 4f);

            var juice = img.gameObject.AddComponent<UIMotionJuice>();
            juice.HoverScale = 1.045f;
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
            var txt = CreateText("Label", img.transform, label, fontSize, TextPrimary, TextAlignmentOptions.Center, bold: false, useSerif: true);
            StretchFull(txt.rectTransform, 12f, 2f);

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
