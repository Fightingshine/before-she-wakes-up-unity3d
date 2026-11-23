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
    /// 「旧档案手账 × 防腐药剂」日志与心理便签控制器：
    /// 左下默认收起为皮面黄铜扣「调查手账本」折耳按钮（收到新事件时轻摇并亮红蜡未读角标），
    /// 点击翻开泛黄横线牛皮纸手账页；AI 心理台词呈现为微倾手撕泛黄纸条便签。
    /// </summary>
    public class ActionLogPanel : MonoBehaviour
    {
        [Header("手账与便签配置（Inspector 可调）")]
        [SerializeField] private float bubbleDuration = 3.4f;
        [SerializeField] private int maxVisibleLogs = 30;

        // 折叠态：皮面调查手账按钮 + 红蜡未读数角标
        private GameObject _collapsedJournalRoot;
        private UIMotionJuice _collapsedJournalJuice;
        private GameObject _unreadBadgeRoot;
        private TMP_Text _unreadBadgeText;
        private int _unreadCount;

        // 展开态：泛黄横线手账记录页
        private GameObject _expandedJournalRoot;
        private UIMotionJuice _expandedJournalJuice;
        private TMP_Text _logContentText;
        private bool _isExpanded;
        private readonly List<string> _logs = new List<string>();

        // 3 名 AI 同学的微倾手撕泛黄纸条便签
        private GameObject[] _bubbleRoots = new GameObject[3];
        private UIMotionJuice[] _bubbleJuices = new UIMotionJuice[3];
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
            // 1a. 左下角折叠态「皮面调查手账本」按钮（大幅释放左下桌面视野）
            var tabRt = UIStyleHelper.CreateRect("JournalCollapsedBtn", transform);
            tabRt.anchorMin = new Vector2(0f, 0f);
            tabRt.anchorMax = new Vector2(0f, 0f);
            tabRt.pivot = new Vector2(0f, 0f);
            tabRt.anchoredPosition = new Vector2(22f, 20f);
            tabRt.sizeDelta = new Vector2(90f, 114f);

            var bookImg = tabRt.gameObject.AddComponent<Image>();
            bookImg.sprite = ResourceLoader.LoadUISprite("ui_journal_tab");
            bookImg.preserveAspect = true;
            bookImg.color = Color.white;

            var openBtn = tabRt.gameObject.AddComponent<Button>();
            openBtn.targetGraphic = bookImg;
            openBtn.onClick.AddListener(ToggleDrawer);

            _collapsedJournalJuice = tabRt.gameObject.AddComponent<UIMotionJuice>();
            _collapsedJournalJuice.HoverScale = 1.09f;
            _collapsedJournalJuice.PressScale = 0.93f;
            _collapsedJournalJuice.SetRestTilt(-3.5f);
            _collapsedJournalJuice.HoverTiltDeg = 1.5f;

            // 手账底部复古暗铜铭签
            var captionPill = UIStyleHelper.CreateBrassPill("JournalLabel", tabRt, 0.96f);
            captionPill.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            captionPill.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            captionPill.rectTransform.pivot = new Vector2(0.5f, 0f);
            captionPill.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            captionPill.rectTransform.sizeDelta = new Vector2(88f, 24f);
            captionPill.raycastTarget = false;
            var capTxt = UIStyleHelper.CreateText("Txt", captionPill.transform, "调查手账", 13.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            UIStyleHelper.StretchFull(capTxt.rectTransform, 4f, 0f);

            // 右上红蜡未读角标
            var badgeSeal = UIStyleHelper.CreateIcon("UnreadWaxBadge", tabRt, "ui_wax_seal");
            badgeSeal.rectTransform.anchorMin = new Vector2(1f, 1f);
            badgeSeal.rectTransform.anchorMax = new Vector2(1f, 1f);
            badgeSeal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            badgeSeal.rectTransform.anchoredPosition = new Vector2(-6f, -10f);
            badgeSeal.rectTransform.sizeDelta = new Vector2(32f, 32f);
            _unreadBadgeText = UIStyleHelper.CreateText("Count", badgeSeal.transform, "0", 13.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true);
            UIStyleHelper.StretchFull(_unreadBadgeText.rectTransform);
            _unreadBadgeRoot = badgeSeal.gameObject;
            _unreadBadgeRoot.SetActive(false);

            _collapsedJournalRoot = tabRt.gameObject;

            // 1b. 左下角展开态「泛黄横线牛皮纸调查手账页」
            var pageImg = UIStyleHelper.CreateJournalPage("ActionLogJournalPage", transform, 0.98f);
            var prt = pageImg.rectTransform;
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(0f, 0f);
            prt.pivot = new Vector2(0f, 0f);
            prt.anchoredPosition = new Vector2(22f, 20f);
            prt.sizeDelta = new Vector2(416f, 308f);
            _expandedJournalJuice = prt.gameObject.AddComponent<UIMotionJuice>();
            _expandedJournalJuice.HoverScale = 1f;

            var header = UIStyleHelper.CreateRect("JournalHeader", prt);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -10f);
            header.sizeDelta = new Vector2(0f, 38f);

            var title = UIStyleHelper.CreateText("LogTitle", header, "圣莉莉旧校舍 · 调查手账", 18.5f, UIStyleHelper.InkDark, TextAlignmentOptions.Left, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(0.74f, 1f);
            title.rectTransform.offsetMin = new Vector2(44f, 0f);
            title.rectTransform.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreatePillButton("CloseJournalBtn", header, "合上", 13.5f, Color.white, ToggleDrawer);
            var cbrt = closeBtn.GetComponent<RectTransform>();
            cbrt.anchorMin = new Vector2(1f, 0.5f);
            cbrt.anchorMax = new Vector2(1f, 0.5f);
            cbrt.pivot = new Vector2(1f, 0.5f);
            cbrt.anchoredPosition = new Vector2(-18f, 0f);
            cbrt.sizeDelta = new Vector2(64f, 28f);

            _logContentText = UIStyleHelper.CreateText("LogText", prt, "等待发牌…", 15f, UIStyleHelper.InkDark, TextAlignmentOptions.TopLeft);
            _logContentText.rectTransform.anchorMin = Vector2.zero;
            _logContentText.rectTransform.anchorMax = Vector2.one;
            _logContentText.rectTransform.offsetMin = new Vector2(46f, 18f);
            _logContentText.rectTransform.offsetMax = new Vector2(-20f, -54f);

            _expandedJournalRoot = prt.gameObject;
            _isExpanded = false;
            _expandedJournalRoot.SetActive(false);

            // 2. 三名 AI 同学的「微倾手撕泛黄纸条便签」
            Vector2[] bubbleAnchors =
            {
                new Vector2(0.118f, 0.605f), // 座位 1：左（林浅）
                new Vector2(0.690f, 0.825f), // 座位 2：上偏右（苏砚，避开中央铭牌与针筒）
                new Vector2(0.882f, 0.605f)  // 座位 3：右（夏弥）
            };
            float[] bubbleTilts = { -2.2f, 1.8f, 2.2f };

            for (int i = 0; i < 3; i++)
            {
                var note = UIStyleHelper.CreateTornNote($"AIBubble_{i + 1}", transform, 0.97f);
                note.raycastTarget = false;
                var rt = note.rectTransform;
                rt.anchorMin = bubbleAnchors[i];
                rt.anchorMax = bubbleAnchors[i];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(294f, 78f);

                var juice = rt.gameObject.AddComponent<UIMotionJuice>();
                juice.HoverScale = 1f;
                juice.SetRestTilt(bubbleTilts[i]);
                _bubbleJuices[i] = juice;

                var txt = UIStyleHelper.CreateText("Text", rt, "", 15.5f, UIStyleHelper.InkDark, TextAlignmentOptions.Left);
                txt.rectTransform.anchorMin = Vector2.zero;
                txt.rectTransform.anchorMax = Vector2.one;
                txt.rectTransform.offsetMin = new Vector2(20f, 10f);
                txt.rectTransform.offsetMax = new Vector2(-18f, -10f);

                _bubbleRoots[i] = note.gameObject;
                _bubbleTexts[i] = txt;
                _bubbleRoots[i].SetActive(false);
            }

            // 3. F2 答辩演示模式：熏黑羊皮纸 AI 实时推理面板（左上回合签下方）
            var demoPanel = UIStyleHelper.CreateSmokedPanel("DemoReasoningPanel", transform, 0.95f);
            demoPanel.raycastTarget = false;
            var drt = demoPanel.rectTransform;
            drt.anchorMin = new Vector2(0f, 1f);
            drt.anchorMax = new Vector2(0f, 1f);
            drt.pivot = new Vector2(0f, 1f);
            drt.anchoredPosition = new Vector2(24f, -76f);
            drt.sizeDelta = new Vector2(510f, 122f);

            var demoTitle = UIStyleHelper.CreateText("Title", drt, "F2 演示透视 · AI 实时推理意图", 16.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.TopLeft, bold: true, useSerif: true);
            demoTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            demoTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            demoTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            demoTitle.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            demoTitle.rectTransform.sizeDelta = new Vector2(-36f, 24f);

            _demoReasoningText = UIStyleHelper.CreateText("Body", drt, "", 15f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
            _demoReasoningText.rectTransform.anchorMin = Vector2.zero;
            _demoReasoningText.rectTransform.anchorMax = Vector2.one;
            _demoReasoningText.rectTransform.offsetMin = new Vector2(18f, 10f);
            _demoReasoningText.rectTransform.offsetMax = new Vector2(-16f, -38f);

            _demoReasoningRoot = demoPanel.gameObject;
            _demoReasoningRoot.SetActive(false);
        }

        private void ToggleDrawer()
        {
            AudioManager.EnsureInstance().PlayUiClick();
            _isExpanded = !_isExpanded;
            _expandedJournalRoot.SetActive(_isExpanded);
            _collapsedJournalRoot.SetActive(!_isExpanded);

            if (_isExpanded)
            {
                _unreadCount = 0;
                RefreshUnreadBadge();
                _expandedJournalJuice?.PlayPopIn(0.88f);
            }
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

            if (!_isExpanded)
            {
                _unreadCount = Mathf.Min(99, _unreadCount + 1);
                RefreshUnreadBadge();
                _collapsedJournalJuice?.PlayWiggle();
            }
        }

        private void RefreshUnreadBadge()
        {
            if (_unreadBadgeRoot == null) return;
            _unreadBadgeRoot.SetActive(_unreadCount > 0);
            if (_unreadBadgeText != null) _unreadBadgeText.text = _unreadCount.ToString();
        }

        private void RefreshLogText()
        {
            if (_logContentText == null) return;
            var sb = new StringBuilder();
            int start = Mathf.Max(0, _logs.Count - 8);
            for (int i = start; i < _logs.Count; i++)
            {
                sb.Append("<color=#94211D>◆</color> ").AppendLine(_logs[i]);
            }
            _logContentText.text = sb.ToString();
        }

        public void ShowBubble(int seatId, string seatName, string message)
        {
            int idx = seatId - 1;
            if (idx < 0 || idx >= _bubbleRoots.Length) return;

            if (_bubbleRoutines[idx] != null) StopCoroutine(_bubbleRoutines[idx]);
            _bubbleRoots[idx].SetActive(true);
            _bubbleTexts[idx].text = $"<color=#94211D><b>{seatName}</b></color>：{message}";
            _bubbleJuices[idx]?.PlayPopIn(0.84f);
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
