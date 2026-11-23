using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 统一暗夜旧校舍悬疑 UI 视觉规范工具，保证双场景与动态弹窗字号、色板与中文字体一致。
    /// </summary>
    public static class UIStyleHelper
    {
        public static readonly Color PanelBg = new Color(0.06f, 0.08f, 0.13f, 0.92f);
        public static readonly Color PanelBgSoft = new Color(0.08f, 0.11f, 0.17f, 0.84f);
        public static readonly Color CardBg = new Color(0.11f, 0.14f, 0.21f, 0.96f);
        public static readonly Color AccentGold = new Color(0.80f, 0.67f, 0.42f, 1f);
        public static readonly Color AccentCyan = new Color(0.36f, 0.76f, 0.86f, 1f);
        public static readonly Color AccentCrimson = new Color(0.76f, 0.22f, 0.26f, 1f);
        public static readonly Color AccentEmerald = new Color(0.24f, 0.65f, 0.45f, 1f);
        public static readonly Color TextPrimary = new Color(0.94f, 0.91f, 0.84f, 1f);
        public static readonly Color TextMuted = new Color(0.68f, 0.72f, 0.79f, 1f);
        public static readonly Color ButtonNormal = new Color(0.14f, 0.18f, 0.26f, 0.96f);
        public static readonly Color ButtonHover = new Color(0.22f, 0.28f, 0.40f, 1f);
        public static readonly Color ButtonPressed = new Color(0.10f, 0.13f, 0.20f, 1f);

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

        public static Image CreatePanel(string name, Transform parent, Color bgColor, bool addOutline = true)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bgColor;
            if (addOutline)
            {
                var outline = rt.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.45f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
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

        public static Button CreateButton(
            string name,
            Transform parent,
            string label,
            float fontSize,
            Color bgColor,
            UnityEngine.Events.UnityAction onClick = null)
        {
            var img = CreatePanel(name, parent, bgColor, addOutline: true);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.65f);
            btn.colors = colors;
            btn.targetGraphic = img;

            var txt = CreateText("Label", img.transform, label, fontSize, TextPrimary, TextAlignmentOptions.Center, bold: true);
            StretchFull(txt.rectTransform, 10f, 4f);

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
