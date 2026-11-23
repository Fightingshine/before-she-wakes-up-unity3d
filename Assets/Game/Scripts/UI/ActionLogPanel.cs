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
    /// 局内右侧可折叠推理行动日志、AI 心理台词气泡及 F2 答辩演示推理面板。
    /// </summary>
    public class ActionLogPanel : MonoBehaviour
    {
        [Header("可折叠日志配置（Inspector 可调）")]
        [SerializeField] private float bubbleDuration = 3.2f;
        [SerializeField] private int maxVisibleLogs = 26;

        private RectTransform _logDrawer;
        private TMP_Text _logContentText;
        private TMP_Text _toggleBtnText;
        private bool _isExpanded = true;
        private readonly List<string> _logs = new List<string>();

        // 3 名 AI 心理台词气泡（index 0=林浅左, 1=苏砚上, 2=夏弥右）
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
            // 1. 左下可折叠推理日志抽屉
            _logDrawer = UIStyleHelper.CreatePanel("ActionLogDrawer", transform, UIStyleHelper.PanelBgSoft, addOutline: true).rectTransform;
            _logDrawer.anchorMin = new Vector2(0f, 0f);
            _logDrawer.anchorMax = new Vector2(0f, 0f);
            _logDrawer.pivot = new Vector2(0f, 0f);
            _logDrawer.anchoredPosition = new Vector2(18f, 18f);
            _logDrawer.sizeDelta = new Vector2(410f, 275f);

            var header = UIStyleHelper.CreatePanel("LogHeader", _logDrawer, new Color(0.11f, 0.14f, 0.21f, 0.96f), addOutline: false).rectTransform;
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = Vector2.zero;
            header.sizeDelta = new Vector2(0f, 38f);

            var title = UIStyleHelper.CreateText("LogTitle", header, "推理行动日志", 20f, UIStyleHelper.AccentGold, TextAlignmentOptions.Left, bold: true);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(0.75f, 1f);
            title.rectTransform.offsetMin = new Vector2(12f, 0f);
            title.rectTransform.offsetMax = Vector2.zero;

            var toggleBtn = UIStyleHelper.CreateButton("ToggleLogBtn", header, "收起", 16f, UIStyleHelper.ButtonNormal, ToggleDrawer);
            toggleBtn.GetComponent<RectTransform>().anchorMin = new Vector2(0.76f, 0.12f);
            toggleBtn.GetComponent<RectTransform>().anchorMax = new Vector2(0.98f, 0.88f);
            toggleBtn.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            toggleBtn.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            _toggleBtnText = toggleBtn.GetComponentInChildren<TMP_Text>();

            _logContentText = UIStyleHelper.CreateText("LogText", _logDrawer, "等待发牌…", 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _logContentText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _logContentText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _logContentText.rectTransform.offsetMin = new Vector2(12f, 10f);
            _logContentText.rectTransform.offsetMax = new Vector2(-12f, -44f);

            // 2. 三个 AI 同学的屏幕锚点心理台词气泡
            Vector2[] bubbleAnchors =
            {
                new Vector2(0.14f, 0.62f), // 座位 1：左（林浅）
                new Vector2(0.50f, 0.86f), // 座位 2：上（苏砚）
                new Vector2(0.86f, 0.62f)  // 座位 3：右（夏弥）
            };

            for (int i = 0; i < 3; i++)
            {
                var panel = UIStyleHelper.CreatePanel($"AIBubble_{i + 1}", transform, new Color(0.08f, 0.10f, 0.16f, 0.94f), addOutline: true);
                var rt = panel.rectTransform;
                rt.anchorMin = bubbleAnchors[i];
                rt.anchorMax = bubbleAnchors[i];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(310f, 84f);

                var txt = UIStyleHelper.CreateText("Text", rt, "", 18f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
                UIStyleHelper.StretchFull(txt.rectTransform, 12f, 8f);

                _bubbleRoots[i] = panel.gameObject;
                _bubbleTexts[i] = txt;
                _bubbleRoots[i].SetActive(false);
            }

            // 3. F2 答辩演示模式：AI 实时推理意图面板（左上）
            var demoPanel = UIStyleHelper.CreatePanel("DemoReasoningPanel", transform, new Color(0.19f, 0.08f, 0.25f, 0.92f), addOutline: true);
            var drt = demoPanel.rectTransform;
            drt.anchorMin = new Vector2(0f, 1f);
            drt.anchorMax = new Vector2(0f, 1f);
            drt.pivot = new Vector2(0f, 1f);
            drt.anchoredPosition = new Vector2(18f, -92f);
            drt.sizeDelta = new Vector2(560f, 130f);

            var demoTitle = UIStyleHelper.CreateText("Title", drt, "[F2 答辩演示透视 · AI 实时决策意图]", 18f, UIStyleHelper.AccentCyan, TextAlignmentOptions.TopLeft, bold: true);
            demoTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            demoTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            demoTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            demoTitle.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            demoTitle.rectTransform.sizeDelta = new Vector2(-20f, 26f);

            _demoReasoningText = UIStyleHelper.CreateText("Body", drt, "", 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _demoReasoningText.rectTransform.anchorMin = Vector2.zero;
            _demoReasoningText.rectTransform.anchorMax = Vector2.one;
            _demoReasoningText.rectTransform.offsetMin = new Vector2(12f, 8f);
            _demoReasoningText.rectTransform.offsetMax = new Vector2(-12f, -36f);

            _demoReasoningRoot = demoPanel.gameObject;
            _demoReasoningRoot.SetActive(false);
        }

        private void ToggleDrawer()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            _isExpanded = !_isExpanded;
            _logDrawer.sizeDelta = _isExpanded ? new Vector2(410f, 275f) : new Vector2(410f, 40f);
            _logContentText.gameObject.SetActive(_isExpanded);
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
            int start = Mathf.Max(0, _logs.Count - 9);
            for (int i = start; i < _logs.Count; i++)
            {
                sb.Append("• ").AppendLine(_logs[i]);
            }
            _logContentText.text = sb.ToString();
        }

        public void ShowBubble(int seatId, string seatName, string message)
        {
            int idx = seatId - 1;
            if (idx < 0 || idx >= _bubbleRoots.Length) return;

            if (_bubbleRoutines[idx] != null) StopCoroutine(_bubbleRoutines[idx]);
            _bubbleRoots[idx].SetActive(true);
            _bubbleTexts[idx].text = $"<color=#D4B475><b>{seatName}</b></color>：{message}";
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
