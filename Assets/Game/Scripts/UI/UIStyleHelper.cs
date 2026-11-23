using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 现代暗夜悬疑独立游戏 UI 规范工具：
    /// 采用九宫格圆角黑曜石毛玻璃、无边框空气感胶囊、克制低饱和强调色与柔和渐变暗幕，彻底摒弃生硬方框与强攻击性描边。
    /// </summary>
    public static class UIStyleHelper
    {
        // 核心深色黑曜石色板（低饱和、沉稳、高可读）
        public static readonly Color PanelBg = new Color(0.055f, 0.068f, 0.100f, 0.92f);
        public static readonly Color PanelBgSoft = new Color(0.072f, 0.088f, 0.128f, 0.86f);
        public static readonly Color CardBg = new Color(0.085f, 0.104f, 0.148f, 0.94f);
        public static readonly Color GlassTint = new Color(1f, 1f, 1f, 0.95f);
        public static readonly Color GlassTintSoft = new Color(1f, 1f, 1f, 0.88f);

        // 克制强调色（香槟金 / 月光青 / 暗玫红 / 幽翠绿）
        public static readonly Color AccentGold = new Color(0.84f, 0.72f, 0.48f, 1f);
        public static readonly Color AccentCyan = new Color(0.46f, 0.78f, 0.86f, 1f);
        public static readonly Color AccentCrimson = new Color(0.82f, 0.34f, 0.36f, 1f);
        public static readonly Color AccentEmerald = new Color(0.34f, 0.74f, 0.56f, 1f);

        // 文字层级
        public static readonly Color TextPrimary = new Color(0.95f, 0.93f, 0.88f, 1f);
        public static readonly Color TextMuted = new Color(0.64f, 0.69f, 0.77f, 1f);

        // 按钮克制暗色调（绝不使用刺眼高饱和色块）
        public static readonly Color ButtonNormal = new Color(0.115f, 0.142f, 0.198f, 0.92f);
        public static readonly Color ButtonAccentBlue = new Color(0.135f, 0.215f, 0.315f, 0.94f);
        public static readonly Color ButtonAccentJade = new Color(0.115f, 0.235f, 0.205f, 0.94f);
        public static readonly Color ButtonAccentWine = new Color(0.265f, 0.125f, 0.148f, 0.94f);
        public static readonly Color ButtonAccentViolet = new Color(0.195f, 0.138f, 0.265f, 0.94f);

        private static readonly Vector4 BorderPanel = new Vector4(28f, 28f, 28f, 28f);
        private static readonly Vector4 BorderPill = new Vector4(34f, 16f, 34f, 16f);
        private static readonly Vector4 BorderMenuBtn = new Vector4(18f, 6f, 18f, 6f);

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

        /// <summary>
        /// 兼容旧接口：创建圆角平滑面板（不再附加生硬 Outline 方框）。
        /// </summary>
        public static Image CreatePanel(string name, Transform parent, Color bgColor, bool addOutline = false)
        {
            if (addOutline)
            {
                return CreateGlassPanel(name, parent, bgColor.a);
            }

            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bgColor;
            return img;
        }

        /// <summary>
        /// 现代黑曜石半透毛玻璃卡片（自带微弱香槟金极细内描边，九宫格圆角绝不拉伸）。
        /// </summary>
        public static Image CreateGlassPanel(string name, Transform parent, float alpha = 0.95f)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite("ui_glass_panel", BorderPanel);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.6f;
                img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
            else
            {
                img.color = new Color(PanelBg.r, PanelBg.g, PanelBg.b, Mathf.Clamp01(alpha));
            }
            return img;
        }

        /// <summary>
        /// 纯白底色可自由染色的九宫格圆角面板（用于卡片底托、强调按钮、状态徽标）。
        /// </summary>
        public static Image CreateRoundedPanel(string name, Transform parent, Color bgColor)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite("ui_panel_rounded", BorderPanel);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.0f;
            }
            img.color = bgColor;
            return img;
        }

        /// <summary>
        /// 现代黑曜石悬浮胶囊（顶部信息、玩家席位铭牌、轻量提示条）。
        /// </summary>
        public static Image CreatePill(string name, Transform parent, float alpha = 0.94f)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite("ui_pill", BorderPill);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.6f;
                img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
            else
            {
                img.color = new Color(PanelBgSoft.r, PanelBgSoft.g, PanelBgSoft.b, Mathf.Clamp01(alpha));
            }
            return img;
        }

        /// <summary>
        /// 纯白可染色全圆角胶囊（滑块轨道、彩色小标签、顶部微型色条）。
        /// </summary>
        public static Image CreateTintedPill(string name, Transform parent, Color color)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite("ui_pill_white", BorderPill);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.6f;
            }
            img.color = color;
            return img;
        }

        /// <summary>
        /// 无硬边渐变暗幕/光影横幅（ui_gradient_left / ui_gradient_top / ui_banner_fade）。
        /// </summary>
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

        /// <summary>
        /// 精致两端渐隐香槟金分割线。
        /// </summary>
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

        /// <summary>
        /// 圆形柔光状态指示点（彻底替代缺失字形的 ▶ 方框）。
        /// </summary>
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

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            bool bold = false)
        {
            var rt = CreateRect(name, parent);
            var txt = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var font = ResourceLoader.LoadChineseFont();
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

        /// <summary>
        /// 现代圆角柔和按钮（无生硬描边，微过渡动画与优雅质感）。
        /// </summary>
        public static Button CreateButton(
            string name,
            Transform parent,
            string label,
            float fontSize,
            Color bgColor,
            UnityEngine.Events.UnityAction onClick = null)
        {
            var img = CreateRoundedPanel(name, parent, bgColor);
            var btn = ConfigureButtonTransition(img.gameObject, img, onClick);

            var txt = CreateText("Label", img.transform, label, fontSize, TextPrimary, TextAlignmentOptions.Center, bold: true);
            StretchFull(txt.rectTransform, 14f, 4f);
            return btn;
        }

        /// <summary>
        /// 顶部悬浮极简胶囊按钮。
        /// </summary>
        public static Button CreatePillButton(
            string name,
            Transform parent,
            string label,
            float fontSize,
            Color tintColor,
            UnityEngine.Events.UnityAction onClick = null,
            bool useGlassStyle = true)
        {
            Image img = useGlassStyle
                ? CreatePill(name, parent, tintColor.a)
                : CreateTintedPill(name, parent, tintColor);

            if (useGlassStyle)
            {
                img.color = tintColor;
            }

            var btn = ConfigureButtonTransition(img.gameObject, img, onClick);
            var txt = CreateText("Label", img.transform, label, fontSize, TextPrimary, TextAlignmentOptions.Center, bold: false);
            StretchFull(txt.rectTransform, 12f, 2f);
            return btn;
        }

        /// <summary>
        /// 带顶部精致色带的现代行动按钮（用于局内三选一操作栏）。
        /// </summary>
        public static Button CreateAccentActionButton(
            string name,
            Transform parent,
            string title,
            string subtitle,
            Color bgColor,
            Color topAccentColor,
            UnityEngine.Events.UnityAction onClick = null)
        {
            var img = CreateRoundedPanel(name, parent, bgColor);
            var btn = ConfigureButtonTransition(img.gameObject, img, onClick);

            var accent = CreateTintedPill("TopAccent", img.transform, topAccentColor);
            accent.rectTransform.anchorMin = new Vector2(0.18f, 1f);
            accent.rectTransform.anchorMax = new Vector2(0.82f, 1f);
            accent.rectTransform.pivot = new Vector2(0.5f, 1f);
            accent.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            accent.rectTransform.sizeDelta = new Vector2(0f, 3.5f);
            accent.raycastTarget = false;

            string combined = string.IsNullOrEmpty(subtitle)
                ? title
                : $"{title}\n<size=13><color=#A5B0C2>{subtitle}</color></size>";
            var txt = CreateText("Label", img.transform, combined, 18f, TextPrimary, TextAlignmentOptions.Center, bold: true);
            StretchFull(txt.rectTransform, 8f, 6f);
            return btn;
        }

        /// <summary>
        /// 现代无框渐隐主菜单项（左细金竖标 + 向右渐隐玻璃底 + 舒展左对齐排版 + 可选右侧小徽标）。
        /// </summary>
        public static Button CreateGhostMenuButton(
            string name,
            Transform parent,
            string label,
            Color accentColor,
            UnityEngine.Events.UnityAction onClick,
            out TMP_Text badgeLabel,
            string initialBadge = null,
            bool primary = false)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = ResourceLoader.LoadUISprite("ui_menu_btn", BorderMenuBtn);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = primary ? new Color(1f, 0.96f, 0.90f, 0.96f) : new Color(0.88f, 0.92f, 0.98f, 0.78f);
            }
            else
            {
                img.color = new Color(0.10f, 0.13f, 0.19f, primary ? 0.85f : 0.60f);
            }

            // 左侧独立微光色条（强化视觉层级而不显生硬）
            var bar = CreateTintedPill("LeftAccentBar", rt, accentColor);
            bar.rectTransform.anchorMin = new Vector2(0f, 0.16f);
            bar.rectTransform.anchorMax = new Vector2(0f, 0.84f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.rectTransform.anchoredPosition = new Vector2(2f, 0f);
            bar.rectTransform.sizeDelta = new Vector2(primary ? 4.5f : 3f, 0f);
            bar.raycastTarget = false;

            var txt = CreateText("Label", rt, label, primary ? 23f : 20f, primary ? TextPrimary : new Color(0.88f, 0.87f, 0.84f, 1f), TextAlignmentOptions.Left, bold: primary);
            txt.rectTransform.anchorMin = new Vector2(0f, 0f);
            txt.rectTransform.anchorMax = new Vector2(0.72f, 1f);
            txt.rectTransform.offsetMin = new Vector2(24f, 0f);
            txt.rectTransform.offsetMax = Vector2.zero;

            badgeLabel = null;
            if (initialBadge != null)
            {
                var pill = CreateTintedPill("StatusBadge", rt, new Color(0.16f, 0.24f, 0.22f, 0.85f));
                pill.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                pill.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                pill.rectTransform.pivot = new Vector2(1f, 0.5f);
                pill.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
                pill.rectTransform.sizeDelta = new Vector2(88f, 26f);
                pill.raycastTarget = false;

                badgeLabel = CreateText("BadgeTxt", pill.transform, initialBadge, 13f, AccentEmerald, TextAlignmentOptions.Center, bold: false);
                StretchFull(badgeLabel.rectTransform, 4f, 0f);
            }

            return ConfigureButtonTransition(rt.gameObject, img, onClick);
        }

        private static Button ConfigureButtonTransition(GameObject go, Graphic target, UnityEngine.Events.UnityAction onClick)
        {
            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.22f, 1.20f, 1.16f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.86f, 1f);
            colors.selectedColor = new Color(1.12f, 1.10f, 1.08f, 1f);
            colors.disabledColor = new Color(0.55f, 0.56f, 0.60f, 0.48f);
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
                Object.Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
