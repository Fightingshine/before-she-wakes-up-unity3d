using System.Collections;
using System.Collections.Generic;
using System.Text;
using ColdHer.Core;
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

        // 展开态：泛黄横线手账记录页（横线与 TMP 真实行距逐像素对齐）
        private GameObject _expandedJournalRoot;
        private UIMotionJuice _expandedJournalJuice;
        private TMP_Text _logContentText;
        private readonly List<RectTransform> _ruledLines = new List<RectTransform>();
        private bool _isExpanded;
        private readonly List<string> _logs = new List<string>();

        // 至多 5 名 AI 同学的日式漫画风格对话框（粗墨圆角气泡 + 无缝指向尾巴 + 顶部角色铭签）
        private const int MaxBubbleSlots = GameState.MaxPlayerCount - 1;
        private GameObject[] _bubbleRoots = new GameObject[MaxBubbleSlots];
        private RectTransform[] _bubbleRects = new RectTransform[MaxBubbleSlots];
        private RectTransform[] _bubbleTailRects = new RectTransform[MaxBubbleSlots];
        private RectTransform[] _bubbleNameTagRects = new RectTransform[MaxBubbleSlots];
        private UIMotionJuice[] _bubbleJuices = new UIMotionJuice[MaxBubbleSlots];
        private TMP_Text[] _bubbleNameTexts = new TMP_Text[MaxBubbleSlots];
        private TMP_Text[] _bubbleTexts = new TMP_Text[MaxBubbleSlots];
        private Coroutine[] _bubbleRoutines = new Coroutine[MaxBubbleSlots];
        private readonly int[] _bubbleWorldSeats = new int[MaxBubbleSlots];
        private readonly int[] _bubbleOrders = new int[MaxBubbleSlots];
        private readonly Vector2[] _bubbleSizes = new Vector2[MaxBubbleSlots];
        private int _bubbleOrderCounter;
        private bool _lastInspectorVisible;

        private void Update()
        {
            bool anyActive = false;
            for (int i = 0; i < _bubbleRoots.Length; i++)
            {
                if (_bubbleRoots[i] != null && _bubbleRoots[i].activeSelf)
                {
                    anyActive = true;
                    break;
                }
            }
            if (!anyActive) return;

            bool inspVisible = IsCardInspectorVisible();
            if (inspVisible != _lastInspectorVisible)
            {
                _lastInspectorVisible = inspVisible;
                RelayoutActiveBubbles();
            }
        }

        // F2 答辩演示 AI 推理意图面板
        private GameObject _demoReasoningRoot;
        private RectTransform _demoReasoningRect;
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

            // 1b. 左下角展开态「泛黄牛皮纸调查手账页」（改用无烘焙横线的纯净旧纸底 + 程序化逐行对齐横线与红竖栏线）
            var pageImg = UIStyleHelper.CreateDossierPage("ActionLogJournalPage", transform, 0.98f);
            var prt = pageImg.rectTransform;
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(0f, 0f);
            prt.pivot = new Vector2(0f, 0f);
            prt.anchoredPosition = new Vector2(22f, 20f);
            prt.sizeDelta = new Vector2(424f, 316f);
            _expandedJournalJuice = prt.gameObject.AddComponent<UIMotionJuice>();
            _expandedJournalJuice.HoverScale = 1f;

            // 左侧手账暗红竖向装订/边栏线（严格位于文字左侧 12px 处，绝不压字）
            var marginLine = UIStyleHelper.CreatePanel("JournalMarginRule", prt, new Color(0.68f, 0.24f, 0.22f, 0.38f), addOutline: false);
            marginLine.raycastTarget = false;
            marginLine.rectTransform.anchorMin = new Vector2(0f, 0f);
            marginLine.rectTransform.anchorMax = new Vector2(0f, 1f);
            marginLine.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            marginLine.rectTransform.anchoredPosition = new Vector2(34f, 0f);
            marginLine.rectTransform.sizeDelta = new Vector2(1.5f, -32f);

            var header = UIStyleHelper.CreateRect("JournalHeader", prt);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -12f);
            header.sizeDelta = new Vector2(0f, 34f);

            var title = UIStyleHelper.CreateText("LogTitle", header, "圣莉莉旧校舍 · 调查手账", 18.5f, UIStyleHelper.InkDark, TextAlignmentOptions.Left, bold: true, useSerif: true);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            title.rectTransform.offsetMin = new Vector2(46f, 0f);
            title.rectTransform.offsetMax = Vector2.zero;

            var closeBtn = UIStyleHelper.CreatePillButton("CloseJournalBtn", header, "合上", 13.5f, Color.white, ToggleDrawer);
            var cbrt = closeBtn.GetComponent<RectTransform>();
            cbrt.anchorMin = new Vector2(1f, 0.5f);
            cbrt.anchorMax = new Vector2(1f, 0.5f);
            cbrt.pivot = new Vector2(1f, 0.5f);
            cbrt.anchoredPosition = new Vector2(-18f, 0f);
            cbrt.sizeDelta = new Vector2(64f, 26f);

            // 标题栏下方暗红双横线（清晰隔开标题与正文手账横格）
            var headRuleTop = UIStyleHelper.CreatePanel("HeaderRuleTop", prt, new Color(0.58f, 0.18f, 0.16f, 0.44f), addOutline: false);
            headRuleTop.raycastTarget = false;
            headRuleTop.rectTransform.anchorMin = new Vector2(0f, 1f);
            headRuleTop.rectTransform.anchorMax = new Vector2(1f, 1f);
            headRuleTop.rectTransform.pivot = new Vector2(0.5f, 1f);
            headRuleTop.rectTransform.anchoredPosition = new Vector2(0f, -49f);
            headRuleTop.rectTransform.sizeDelta = new Vector2(-36f, 1.5f);

            var headRuleSub = UIStyleHelper.CreatePanel("HeaderRuleSub", prt, new Color(0.58f, 0.18f, 0.16f, 0.24f), addOutline: false);
            headRuleSub.raycastTarget = false;
            headRuleSub.rectTransform.anchorMin = new Vector2(0f, 1f);
            headRuleSub.rectTransform.anchorMax = new Vector2(1f, 1f);
            headRuleSub.rectTransform.pivot = new Vector2(0.5f, 1f);
            headRuleSub.rectTransform.anchoredPosition = new Vector2(0f, -52f);
            headRuleSub.rectTransform.sizeDelta = new Vector2(-36f, 1f);

            _logContentText = UIStyleHelper.CreateText("LogText", prt, "等待发牌…", 14.5f, UIStyleHelper.InkDark, TextAlignmentOptions.TopLeft);
            _logContentText.lineSpacing = 14f;
            _logContentText.paragraphSpacing = 0f;
            _logContentText.overflowMode = TextOverflowModes.Truncate;
            _logContentText.rectTransform.anchorMin = Vector2.zero;
            _logContentText.rectTransform.anchorMax = Vector2.one;
            _logContentText.rectTransform.offsetMin = new Vector2(46f, 18f);
            _logContentText.rectTransform.offsetMax = new Vector2(-20f, -60f);

            // 预创建手账正文细横线池（挂在正文同级底层，按 TMP 实测基线与行距动态精确对齐）
            var rulesLayer = UIStyleHelper.CreateRect("JournalRuledLines", prt);
            rulesLayer.anchorMin = Vector2.zero;
            rulesLayer.anchorMax = Vector2.one;
            rulesLayer.offsetMin = new Vector2(46f, 18f);
            rulesLayer.offsetMax = new Vector2(-20f, -60f);
            rulesLayer.SetSiblingIndex(_logContentText.transform.GetSiblingIndex());

            _ruledLines.Clear();
            for (int r = 0; r < 14; r++)
            {
                var lineImg = UIStyleHelper.CreatePanel($"RuleLine_{r}", rulesLayer, new Color(0.42f, 0.34f, 0.25f, 0.24f), addOutline: false);
                lineImg.raycastTarget = false;
                var lrt = lineImg.rectTransform;
                lrt.anchorMin = new Vector2(0f, 0.5f);
                lrt.anchorMax = new Vector2(1f, 0.5f);
                lrt.pivot = new Vector2(0.5f, 0.5f);
                // 横线横向向左延展越过红竖线至纸面左缘，还原真实手账本通栏横格
                lrt.offsetMin = new Vector2(-28f, 0f);
                lrt.offsetMax = new Vector2(2f, 0f);
                lrt.sizeDelta = new Vector2(lrt.sizeDelta.x, 1f);
                lineImg.gameObject.SetActive(false);
                _ruledLines.Add(lrt);
            }

            _expandedJournalRoot = prt.gameObject;
            _isExpanded = false;
            _expandedJournalRoot.SetActive(false);

            // 2. 至多 5 名 AI 同学的「日式悬疑漫画风格对话框」（按 3D 人物头部投影动态避让面部，兼容 3~6 人局）
            Vector2[] fallbackAnchors =
            {
                new Vector2(0.242f, 0.728f),
                new Vector2(0.652f, 0.752f),
                new Vector2(0.758f, 0.728f),
                new Vector2(0.360f, 0.752f),
                new Vector2(0.640f, 0.728f)
            };
            bool[] fallbackRight = { false, false, true, false, true };
            float[] bubbleTilts = { -1.5f, 1.0f, 1.5f, -1.0f, 1.2f };

            for (int i = 0; i < MaxBubbleSlots; i++)
            {
                var body = UIStyleHelper.CreateComicBubbleBody($"AIBubble_{i + 1}", transform, 0.99f);
                body.raycastTarget = false;
                var rt = body.rectTransform;
                rt.anchorMin = fallbackAnchors[i];
                rt.anchorMax = fallbackAnchors[i];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(292f, 92f);

                // 无缝漫画尖尾：上沿嵌入气泡底边 23px 覆盖底框墨线，保证 1:1 等粗墨线自然延展指向说话者
                var tailImg = UIStyleHelper.CreateIcon("ComicTail", rt, "ui_comic_bubble_tail", preserveAspect: false);
                var trt = tailImg.rectTransform;
                trt.sizeDelta = new Vector2(64f, 64f);

                // 顶部漫画风角色铭牌（贴于气泡上缘，左右镜像对称）
                var nameTag = UIStyleHelper.CreateComicNameTag("SpeakerTag", rt, 0.99f);
                nameTag.raycastTarget = false;
                var nrt = nameTag.rectTransform;
                nrt.sizeDelta = new Vector2(116f, 32f);

                ApplyBubbleTailSide(trt, nrt, fallbackRight[i]);

                var nameTxt = UIStyleHelper.CreateText("SpeakerName", nrt, "", 14.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true, useSerif: true);
                nameTxt.enableWordWrapping = false;
                nameTxt.overflowMode = TextOverflowModes.Ellipsis;
                UIStyleHelper.StretchFull(nameTxt.rectTransform, 12f, 2f);

                var juice = rt.gameObject.AddComponent<UIMotionJuice>();
                juice.HoverScale = 1f;
                juice.SetRestTilt(bubbleTilts[i]);
                _bubbleJuices[i] = juice;

                var txt = UIStyleHelper.CreateText("Text", rt, "", 16.5f, new Color(0.10f, 0.08f, 0.07f, 1f), TextAlignmentOptions.MidlineLeft, bold: true);
                txt.lineSpacing = 4f;
                txt.rectTransform.anchorMin = Vector2.zero;
                txt.rectTransform.anchorMax = Vector2.one;
                txt.rectTransform.offsetMin = new Vector2(28f, 19f);
                txt.rectTransform.offsetMax = new Vector2(-30f, -19f);

                _bubbleRoots[i] = body.gameObject;
                _bubbleRects[i] = rt;
                _bubbleTailRects[i] = trt;
                _bubbleNameTagRects[i] = nrt;
                _bubbleNameTexts[i] = nameTxt;
                _bubbleTexts[i] = txt;
                _bubbleWorldSeats[i] = -1;
                _bubbleRoots[i].SetActive(false);
            }

            // 3. F2 答辩演示模式：熏黑羊皮纸 AI 实时推理面板（左上回合签下方）
            var demoPanel = UIStyleHelper.CreateSmokedPanel("DemoReasoningPanel", transform, 0.95f);
            demoPanel.raycastTarget = false;
            var drt = demoPanel.rectTransform;
            _demoReasoningRect = drt;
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
                RefreshLogText();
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
            int start = Mathf.Max(0, _logs.Count - 9);
            for (int i = start; i < _logs.Count; i++)
            {
                sb.Append("<color=#94211D>◆</color> ").Append(_logs[i]);
                if (i < _logs.Count - 1) sb.Append('\n');
            }
            string fullText = sb.Length > 0 ? sb.ToString() : "等待发牌…";
            _logContentText.text = fullText;

            if (_expandedJournalRoot != null && _expandedJournalRoot.activeInHierarchy)
            {
                // 若最新几条记录因自动换行超出纸面高度，自动从最早一条裁起确保最新记录完整落在横线上
                _logContentText.ForceMeshUpdate(true, true);
                while (start < _logs.Count - 1 && _logContentText.isTextTruncated)
                {
                    start++;
                    sb.Clear();
                    for (int i = start; i < _logs.Count; i++)
                    {
                        sb.Append("<color=#94211D>◆</color> ").Append(_logs[i]);
                        if (i < _logs.Count - 1) sb.Append('\n');
                    }
                    _logContentText.text = sb.ToString();
                    _logContentText.ForceMeshUpdate(true, true);
                }
                SyncRuledLinesToText();
            }
        }

        /// <summary>
        /// 按 TMP 实际排版基线与行距精确放置每条手账横线，确保无论单行还是自动折行，文字始终稳稳落在横线之上。
        /// </summary>
        private void SyncRuledLinesToText()
        {
            if (_logContentText == null || _ruledLines.Count == 0) return;

            Canvas.ForceUpdateCanvases();
            _logContentText.ForceMeshUpdate(true, true);
            var textInfo = _logContentText.textInfo;
            if (textInfo == null || textInfo.lineCount <= 0) return;

            // 以基线 baseline 为锚点（不受「◆」或标点下延波动影响），保证每行字脚整齐落在横线上方
            float baselineOffset = _logContentText.fontSize * 0.34f;
            float firstRuleY = textInfo.lineInfo[0].baseline - baselineOffset;
            float lineStep;

            if (textInfo.lineCount >= 2)
            {
                lineStep = Mathf.Abs(textInfo.lineInfo[0].baseline - textInfo.lineInfo[1].baseline);
            }
            else
            {
                // 仅有一行日志时用临时两行精准测出 TMP 真实行步长，再立即还原
                string saved = _logContentText.text;
                _logContentText.text = saved + "\n测";
                _logContentText.ForceMeshUpdate(true, true);
                lineStep = (_logContentText.textInfo != null && _logContentText.textInfo.lineCount >= 2)
                    ? Mathf.Abs(_logContentText.textInfo.lineInfo[0].baseline - _logContentText.textInfo.lineInfo[1].baseline)
                    : 24f;
                _logContentText.text = saved;
                _logContentText.ForceMeshUpdate(true, true);
            }

            if (lineStep < 12f) lineStep = 24f;

            Rect textRect = _logContentText.rectTransform.rect;
            float minY = textRect.yMin + 2f;
            int actualLines = _logContentText.textInfo != null ? _logContentText.textInfo.lineCount : 0;
            float lastActualRuleY = firstRuleY;

            for (int r = 0; r < _ruledLines.Count; r++)
            {
                var lrt = _ruledLines[r];
                if (lrt == null) continue;
                float y;
                if (r < actualLines)
                {
                    y = _logContentText.textInfo.lineInfo[r].baseline - baselineOffset;
                    lastActualRuleY = y;
                }
                else
                {
                    int extra = actualLines > 0 ? (r - actualLines + 1) : r;
                    y = (actualLines > 0 ? lastActualRuleY : firstRuleY) - extra * lineStep;
                }

                if (y < minY)
                {
                    lrt.gameObject.SetActive(false);
                }
                else
                {
                    lrt.gameObject.SetActive(true);
                    lrt.anchoredPosition = new Vector2(lrt.anchoredPosition.x, y);
                }
            }
        }

        private static void ApplyBubbleTailSide(RectTransform tailRt, RectTransform nameTagRt, bool tailRight)
        {
            if (tailRt != null)
            {
                if (tailRight)
                {
                    tailRt.anchorMin = new Vector2(1f, 0f);
                    tailRt.anchorMax = new Vector2(1f, 0f);
                    tailRt.pivot = new Vector2(0.5f, 1f);
                    tailRt.anchoredPosition = new Vector2(-78f, 23f);
                    tailRt.localScale = new Vector3(-1f, 1f, 1f);
                }
                else
                {
                    tailRt.anchorMin = new Vector2(0f, 0f);
                    tailRt.anchorMax = new Vector2(0f, 0f);
                    tailRt.pivot = new Vector2(0.5f, 1f);
                    tailRt.anchoredPosition = new Vector2(74f, 23f);
                    tailRt.localScale = Vector3.one;
                }
            }
            if (nameTagRt != null)
            {
                if (tailRight)
                {
                    nameTagRt.anchorMin = new Vector2(1f, 1f);
                    nameTagRt.anchorMax = new Vector2(1f, 1f);
                    nameTagRt.pivot = new Vector2(1f, 0.5f);
                    nameTagRt.anchoredPosition = new Vector2(-28f, 2f);
                }
                else
                {
                    nameTagRt.anchorMin = new Vector2(0f, 1f);
                    nameTagRt.anchorMax = new Vector2(0f, 1f);
                    nameTagRt.pivot = new Vector2(0f, 0.5f);
                    nameTagRt.anchoredPosition = new Vector2(24f, 2f);
                }
            }
        }

        public void ShowBubble(int seatId, string seatName, string message, int worldSeatId = -1)
        {
            int idx = seatId - 1;
            if (idx < 0 || idx >= _bubbleRoots.Length) return;

            if (_bubbleRoutines[idx] != null) StopCoroutine(_bubbleRoutines[idx]);
            _bubbleRoots[idx].SetActive(true);
            float nameTagW = 104f;
            if (_bubbleNameTexts[idx] != null)
            {
                _bubbleNameTexts[idx].text = $"<color=#D6423A>◆</color> {seatName}";
                Vector2 namePref = _bubbleNameTexts[idx].GetPreferredValues();
                nameTagW = Mathf.Clamp(namePref.x + 30f, 96f, 224f);
                if (_bubbleNameTagRects[idx] != null)
                {
                    _bubbleNameTagRects[idx].sizeDelta = new Vector2(nameTagW, 32f);
                }
            }
            _bubbleTexts[idx].text = message;

            // 根据台词长度自适应漫画气泡尺寸，短句干脆紧凑、长句舒展不挤边，同时保证能完整承托角色铭牌
            Vector2 pref = _bubbleTexts[idx].GetPreferredValues(message, 252f, 0f);
            float minBubbleW = Mathf.Max(224f, nameTagW + 64f);
            float targetW = Mathf.Clamp(pref.x + 62f, minBubbleW, 328f);
            float targetH = Mathf.Clamp(pref.y + 44f, 86f, 128f);
            if (_bubbleRects[idx] != null)
            {
                _bubbleRects[idx].sizeDelta = new Vector2(targetW, targetH);
                _bubbleWorldSeats[idx] = worldSeatId;
                _bubbleSizes[idx] = new Vector2(targetW, targetH);
                _bubbleOrders[idx] = ++_bubbleOrderCounter;
                _bubbleRects[idx].SetAsLastSibling();
                RelayoutActiveBubbles();
            }

            _bubbleJuices[idx]?.PlayPopIn(0.76f);
            _bubbleRoutines[idx] = StartCoroutine(HideBubbleAfterDelay(idx));
        }

        public void HideAllBubbles()
        {
            for (int i = 0; i < _bubbleRoots.Length; i++)
            {
                if (_bubbleRoutines[i] != null)
                {
                    StopCoroutine(_bubbleRoutines[i]);
                    _bubbleRoutines[i] = null;
                }
                if (_bubbleRoots[i] != null) _bubbleRoots[i].SetActive(false);
                _bubbleWorldSeats[i] = -1;
            }
        }

        /// <summary>
        /// 统一对当前全部活跃漫画对白气泡做二维防重叠排布（兼容 3~6 人密集同屏发言）：
        /// 同时避让顶部中央防腐针筒/引导条、右侧检视框（若开启）与邻座角色面部，彻底杜绝气泡相互遮盖。
        /// </summary>
        private void RelayoutActiveBubbles()
        {
            Camera cam = Camera.main;
            var parentRect = transform as RectTransform;
            if (cam == null || parentRect == null) return;

            var canvas = GetComponentInParent<Canvas>();
            Camera uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
            Vector2 halfCanvas = parentRect.rect.size * 0.5f;
            if (halfCanvas.x <= 1f || halfCanvas.y <= 1f) return;

            var inputs = new List<DialogueBubbleLayoutSolver.BubbleInput>(MaxBubbleSlots);
            for (int i = 0; i < MaxBubbleSlots; i++)
            {
                if (_bubbleRoots[i] == null || !_bubbleRoots[i].activeSelf || _bubbleRects[i] == null) continue;
                Vector2 headLocal = ResolveHeadLocalPoint(i, _bubbleWorldSeats[i], cam, parentRect, uiCam, halfCanvas);
                Vector2 size = _bubbleSizes[i].x > 1f ? _bubbleSizes[i] : _bubbleRects[i].sizeDelta;
                inputs.Add(new DialogueBubbleLayoutSolver.BubbleInput
                {
                    SlotIndex = i,
                    HeadX = headLocal.x,
                    HeadY = headLocal.y,
                    Width = size.x,
                    Height = size.y,
                    Order = _bubbleOrders[i]
                });
            }

            if (inputs.Count == 0) return;

            _lastInspectorVisible = IsCardInspectorVisible();
            var cfg = DialogueBubbleLayoutSolver.LayoutConfig.CreateDefault(
                halfCanvas.x,
                halfCanvas.y,
                _lastInspectorVisible,
                IsTutorialMentorVisible());
            cfg.CharacterHeadZones = CollectCharacterHeadZones(cam, parentRect, uiCam);

            var solved = DialogueBubbleLayoutSolver.Solve(inputs, cfg);
            for (int i = 0; i < solved.Length; i++)
            {
                var p = solved[i];
                int slot = p.SlotIndex;
                if (slot < 0 || slot >= MaxBubbleSlots || _bubbleRects[slot] == null) continue;

                if (p.Hidden)
                {
                    if (_bubbleRoutines[slot] != null)
                    {
                        StopCoroutine(_bubbleRoutines[slot]);
                        _bubbleRoutines[slot] = null;
                    }
                    if (_bubbleRoots[slot] != null) _bubbleRoots[slot].SetActive(false);
                    continue;
                }

                ApplyBubbleTailSide(_bubbleTailRects[slot], _bubbleNameTagRects[slot], tailRight: p.TailRight);
                var rt = _bubbleRects[slot];
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(p.CenterX, p.CenterY);
            }
        }

        private Vector2 ResolveHeadLocalPoint(int slotIdx, int worldSeatId, Camera cam, RectTransform parentRect, Camera uiCam, Vector2 halfCanvas)
        {
            if (worldSeatId >= 0 && SeatedStudentController.TryGetStudentHeadWorldPosition(worldSeatId, out Vector3 headWorld))
            {
                Vector3 screenPos = cam.WorldToScreenPoint(headWorld);
                if (screenPos.z > 0.05f && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, uiCam, out Vector2 localPt))
                {
                    return localPt;
                }
            }

            // 兜底：若未绑定 3D 人物或人物暂在镜头外，按槽位均匀散布在画面上中区域
            float[] fallbackNx = { -0.58f, -0.26f, 0f, 0.26f, 0.58f };
            float nx = slotIdx >= 0 && slotIdx < fallbackNx.Length ? fallbackNx[slotIdx] : 0f;
            return new Vector2(halfCanvas.x * nx, halfCanvas.y * 0.22f);
        }

        private static DialogueBubbleLayoutSolver.Rect2D[] CollectCharacterHeadZones(Camera cam, RectTransform parentRect, Camera uiCam)
        {
            var zones = new List<DialogueBubbleLayoutSolver.Rect2D>(GameState.MaxPlayerCount);
            for (int seat = 0; seat < GameState.MaxPlayerCount; seat++)
            {
                if (!SeatedStudentController.TryGetStudentHeadWorldPosition(seat, out Vector3 headWorld)) continue;
                Vector3 screenPos = cam.WorldToScreenPoint(headWorld);
                if (screenPos.z <= 0.05f) continue;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, uiCam, out Vector2 localPt)) continue;
                zones.Add(new DialogueBubbleLayoutSolver.Rect2D(localPt.x - 56f, localPt.x + 56f, localPt.y - 52f, localPt.y + 42f));
            }
            return zones.ToArray();
        }

        private Transform FindCanvasOverlayObject(string relativePath)
        {
            var t = transform.Find(relativePath);
            if (t != null) return t;
            if (transform.parent != null)
            {
                t = transform.parent.Find(relativePath);
                if (t != null) return t;
            }
            var canvas = GetComponentInParent<Canvas>();
            return canvas != null ? canvas.transform.Find(relativePath) : null;
        }

        private bool IsCardInspectorVisible()
        {
            var insp = FindCanvasOverlayObject("CardInspectorPanel");
            return insp != null && insp.gameObject.activeInHierarchy;
        }

        private bool IsTutorialMentorVisible()
        {
            var mentor = FindCanvasOverlayObject("TutorialOverlayRoot/TutorialMentorCard");
            return mentor != null && mentor.gameObject.activeInHierarchy;
        }

        private IEnumerator HideBubbleAfterDelay(int idx)
        {
            yield return new WaitForSeconds(bubbleDuration);
            if (_bubbleRoots[idx] != null) _bubbleRoots[idx].SetActive(false);
            _bubbleRoutines[idx] = null;
            RelayoutActiveBubbles();
        }

        public void ShowDemoReasoning(string text)
        {
            if (_demoReasoningRoot == null) return;
            _demoReasoningRoot.SetActive(true);
            _demoReasoningText.text = text;
            if (_demoReasoningRect != null)
            {
                int lines = string.IsNullOrEmpty(text) ? 1 : text.Split('\n').Length;
                _demoReasoningRect.sizeDelta = new Vector2(510f, Mathf.Clamp(62f + lines * 24f, 122f, 210f));
            }
        }

        public void HideDemoReasoning()
        {
            if (_demoReasoningRoot != null) _demoReasoningRoot.SetActive(false);
        }

        /// <summary>
        /// 复盘模式仅隐藏手账按钮、展开页与漫画气泡子对象，严禁关闭所在 Canvas 根物体。
        /// </summary>
        public void SetReplayOverlayMode(bool active)
        {
            if (active)
            {
                _isExpanded = false;
                if (_collapsedJournalRoot != null) _collapsedJournalRoot.SetActive(false);
                if (_expandedJournalRoot != null) _expandedJournalRoot.SetActive(false);
                if (_demoReasoningRoot != null) _demoReasoningRoot.SetActive(false);
                for (int i = 0; i < _bubbleRoots.Length; i++)
                {
                    if (_bubbleRoutines[i] != null)
                    {
                        StopCoroutine(_bubbleRoutines[i]);
                        _bubbleRoutines[i] = null;
                    }
                    if (_bubbleRoots[i] != null) _bubbleRoots[i].SetActive(false);
                }
            }
            else
            {
                if (_collapsedJournalRoot != null) _collapsedJournalRoot.SetActive(!_isExpanded);
                if (_expandedJournalRoot != null) _expandedJournalRoot.SetActive(_isExpanded);
            }
        }
    }
}
