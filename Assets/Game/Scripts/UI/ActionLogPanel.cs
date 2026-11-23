using System.Collections;
using System.Collections.Generic;
using System.Text;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 现代暗夜毛玻璃推理日志抽屉、零重叠 AI 心理台词气泡及 F2 演示推理面板。
    /// </summary>
    public class ActionLogPanel : MonoBehaviour
    {
        [Header("可折叠日志配置（Inspector 可调）")]
        [SerializeField] private float bubbleDuration = 3.2f;
        [SerializeField] private int maxVisibleLogs = 26;

        private RectTransform _logDrawer;
        private GameObject _logDivider;
        private TMP_Text _logContentText;
        private TMP_Text _toggleBtnText;
        private bool _isExpanded = true;
        private readonly List<string> _logs = new List<string>();

        // 3 名 AI 心理台词气泡（index 0=林浅左, 1=苏砚上右偏, 2=夏弥右）
        private GameObject[] _bubbleRoots = new GameObject[3];
        private TMP_Text[] _bubbleTexts = new TMP_Text[3];
        private Coroutine[] _bubbleRoutines = new Coroutine[3];

        // F2 答辩演示 AI 推理意图面板
        private GameObject _demoReasoningRoot;
        private TMP_Text _demoReasoningText;

        private void Awake()
        {
            BuildRuntimeUI();
        }

        private void BuildRuntimeUI()
        {
            // 1. 左下角紧凑圆角黑曜石毛玻璃推理日志
            _logDrawer = UIStyleHelper.CreateGlassPanel("ActionLogDrawer", transform, 0.90f).rectTransform;
            _logDrawer.anchorMin = new Vector2(0f, 0f);
            _logDrawer.anchorMax = new Vector2(0f, 0f);
            _logDrawer.pivot = new Vector2(0f, 0f);
            _logDrawer.anchoredPosition = new Vector2(20f, 20f);
            _logDrawer.sizeDelta = new Vector2(368f, 224f);

            var header = UIStyleHelper.CreateRect("LogHeader", _logDrawer);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = Vector2.zero;
            header.sizeDelta = new Vector2(0f, 40f);

            var logDot = UIStyleHelper.CreateDot("LogDot", header, 7f, UIStyleHelper.AccentGold);
            logDot.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            logDot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            logDot.rectTransform.pivot = new Vector2(0f, 0.5f);
            logDot.rectTransform.anchoredPosition = new Vector2(14f, 0f);

            var title = UIStyleHelper.CreateText("LogTitle", header, "推理记录", 17f, UIStyleHelper.AccentGold, TextAlignmentOptions.Left, bold: true);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            title.rectTransform.offsetMin = new Vector2(28f, 0f);
            title.rectTransform.offsetMax = Vector2.zero;

            var toggleBtn = UIStyleHelper.CreatePillButton("ToggleLogBtn", header, "收起", 14f, new Color(0.16f, 0.19f, 0.25f, 0.85f), ToggleDrawer, useGlassStyle: false);
            var tbrt = toggleBtn.GetComponent<RectTransform>();
            tbrt.anchorMin = new Vector2(1f, 0.5f);
            tbrt.anchorMax = new Vector2(1f, 0.5f);
            tbrt.pivot = new Vector2(1f, 0.5f);
            tbrt.anchoredPosition = new Vector2(-10f, 0f);
            tbrt.sizeDelta = new Vector2(60f, 26f);
            _toggleBtnText = toggleBtn.GetComponentInChildren<TMP_Text>();

            var div = UIStyleHelper.CreateGoldDivider("LogDivider", _logDrawer, 0.45f);
            div.rectTransform.anchorMin = new Vector2(0.05f, 1f);
            div.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            div.rectTransform.pivot = new Vector2(0.5f, 1f);
            div.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            div.rectTransform.sizeDelta = new Vector2(0f, 2f);
            _logDivider = div.gameObject;

            _logContentText = UIStyleHelper.CreateText("LogText", _logDrawer, "等待发牌…", 15f, new Color(0.86f, 0.87f, 0.89f, 0.94f), TextAlignmentOptions.TopLeft);
            _logContentText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _logContentText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _logContentText.rectTransform.offsetMin = new Vector2(14f, 10f);
            _logContentText.rectTransform.offsetMax = new Vector2(-14f, -46f);

            // 2. 三个 AI 同学的零重叠心理台词气泡（苏砚气泡错位至其右下方，绝不遮挡铭牌）
            Vector2[] bubbleAnchors =
            {
                new Vector2(0.115f, 0.61f), // 座位 1：左（林浅）
                new Vector2(0.685f, 0.835f), // 座位 2：上偏右（苏砚，避开中央铭牌与手牌）
                new Vector2(0.885f, 0.61f)  // 座位 3：右（夏弥）
            };

            for (int i = 0; i < 3; i++)
            {
                var panel = UIStyleHelper.CreateGlassPanel($"AIBubble_{i + 1}", transform, 0.93f);
                panel.raycastTarget = false;
                var rt = panel.rectTransform;
                rt.anchorMin = bubbleAnchors[i];
                rt.anchorMax = bubbleAnchors[i];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(284f, 70f);

                var accent = UIStyleHelper.CreateTintedPill("BubbleAccent", rt, UIStyleHelper.AccentGold);
                accent.rectTransform.anchorMin = new Vector2(0f, 0.22f);
                accent.rectTransform.anchorMax = new Vector2(0f, 0.78f);
                accent.rectTransform.pivot = new Vector2(0f, 0.5f);
                accent.rectTransform.anchoredPosition = new Vector2(8f, 0f);
                accent.rectTransform.sizeDelta = new Vector2(3f, 0f);
                accent.raycastTarget = false;

                var txt = UIStyleHelper.CreateText("Text", rt, "", 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left);
                txt.rectTransform.anchorMin = Vector2.zero;
                txt.rectTransform.anchorMax = Vector2.one;
                txt.rectTransform.offsetMin = new Vector2(18f, 6f);
                txt.rectTransform.offsetMax = new Vector2(-12f, -6f);

                _bubbleRoots[i] = panel.gameObject;
                _bubbleTexts[i] = txt;
                _bubbleRoots[i].SetActive(false);
            }

            // 3. F2 答辩演示模式：AI 实时推理意图毛玻璃浮卡（左上回合胶囊下方）
            var demoPanel = UIStyleHelper.CreateGlassPanel("DemoReasoningPanel", transform, 0.93f);
            demoPanel.raycastTarget = false;
            var drt = demoPanel.rectTransform;
            drt.anchorMin = new Vector2(0f, 1f);
            drt.anchorMax = new Vector2(0f, 1f);
            drt.pivot = new Vector2(0f, 1f);
            drt.anchoredPosition = new Vector2(22f, -72f);
            drt.sizeDelta = new Vector2(520f, 118f);

            var demoAccent = UIStyleHelper.CreateTintedPill("DemoAccent", drt, new Color(0.68f, 0.45f, 0.90f, 0.90f));
            demoAccent.rectTransform.anchorMin = new Vector2(0f, 0.14f);
            demoAccent.rectTransform.anchorMax = new Vector2(0f, 0.86f);
            demoAccent.rectTransform.pivot = new Vector2(0f, 0.5f);
            demoAccent.rectTransform.anchoredPosition = new Vector2(8f, 0f);
            demoAccent.rectTransform.sizeDelta = new Vector2(3.5f, 0f);
            demoAccent.raycastTarget = false;

            var demoTitle = UIStyleHelper.CreateText("Title", drt, "F2 演示透视 · AI 实时推理意图", 16f, new Color(0.80f, 0.65f, 0.96f, 1f), TextAlignmentOptions.TopLeft, bold: true);
            demoTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            demoTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            demoTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            demoTitle.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            demoTitle.rectTransform.sizeDelta = new Vector2(-34f, 24f);

            _demoReasoningText = UIStyleHelper.CreateText("Body", drt, "", 15f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _demoReasoningText.rectTransform.anchorMin = Vector2.zero;
            _demoReasoningText.rectTransform.anchorMax = Vector2.one;
            _demoReasoningText.rectTransform.offsetMin = new Vector2(20f, 8f);
            _demoReasoningText.rectTransform.offsetMax = new Vector2(-14f, -36f);

            _demoReasoningRoot = demoPanel.gameObject;
            _demoReasoningRoot.SetActive(false);
        }

        private void ToggleDrawer()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            _isExpanded = !_isExpanded;
            _logDrawer.sizeDelta = _isExpanded ? new Vector2(368f, 224f) : new Vector2(196f, 40f);
            _logContentText.gameObject.SetActive(_isExpanded);
            if (_logDivider != null) _logDivider.SetActive(_isExpanded);
            if (_toggleBtnText != null) _toggleBtnText.text = _isExpanded ? "收起" : "展开";
        }

        public void SetLogs(List<string> initialLogs)
        {
            _logs.Clear();
            if (initialLogs != null) _logs.AddRange(initialLogs);
            RefreshLogText();
        }

        public void AppendLog(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            _logs.Add(line);
            while (_logs.Count > maxVisibleLogs) _logs.RemoveAt(0);
            RefreshLogText();
        }

        private void RefreshLogText()
        {
            if (_logContentText == null) return;
            var sb = new StringBuilder();
            int start = Mathf.Max(0, _logs.Count - 7);
            for (int i = start; i < _logs.Count; i++)
            {
                sb.Append("<color=#D6B882>·</color> ").AppendLine(_logs[i]);
            }
            _logContentText.text = sb.ToString();
        }

        public void ShowBubble(int seatId, string seatName, string message)
        {
            int idx = seatId - 1;
            if (idx < 0 || idx >= _bubbleRoots.Length) return;

            if (_bubbleRoutines[idx] != null) StopCoroutine(_bubbleRoutines[idx]);
            _bubbleRoots[idx].SetActive(true);
            _bubbleTexts[idx].text = $"<color=#DFC086><b>{seatName}</b></color>：{message}";
            _bubbleRoutines[idx] = StartCoroutine(HideBubbleAfterDelay(idx));
        }

        private IEnumerator HideBubbleAfterDelay(int idx)
        {
            yield return new WaitForSeconds(bubbleDuration);
            if (_bubbleRoots[idx] != null) _bubbleRoots[idx].SetActive(false);
            _bubbleRoutines[idx] = null;
        }

        public void ShowDemoReasoning(string text)
        {
            if (_demoReasoningRoot == null) return;
            _demoReasoningRoot.SetActive(true);
            _demoReasoningText.text = text;
        }

        public void HideDemoReasoning()
        {
            if (_demoReasoningRoot != null) _demoReasoningRoot.SetActive(false);
        }
    }
}
