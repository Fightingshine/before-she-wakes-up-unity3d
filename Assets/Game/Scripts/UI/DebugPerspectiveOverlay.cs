using System;
using System.Collections.Generic;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 牌局内「调试视角」悬浮切换条（按 F3 开启/关闭）：
    /// 贴合旧校舍熏黑羊皮纸与暗黄铜视觉风格，支持点击或按数字键 1~N 自由切入牌桌任意人物第一人称视角，
    /// 按 0 返回本机视角，再次按 F3 退出调试模式。
    /// </summary>
    public sealed class DebugPerspectiveOverlay : MonoBehaviour
    {
        private GameObject _panelRoot;
        private UIMotionJuice _panelJuice;
        private TMP_Text _headerText;
        private RectTransform _buttonRow;
        private readonly List<Button> _seatButtons = new List<Button>(GameState.MaxPlayerCount);
        private readonly List<Image> _seatButtonImages = new List<Image>(GameState.MaxPlayerCount);
        private readonly List<TMP_Text> _seatButtonLabels = new List<TMP_Text>(GameState.MaxPlayerCount);
        private int _seatCount;
        private int _ownSeat;
        private int _activeSeat;
        private string[] _seatNames = Array.Empty<string>();
        private Action<int> _onSelectSeat;
        private Action _onExitDebug;

        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        public static DebugPerspectiveOverlay Create(Transform canvasParent, Action<int> onSelectSeat, Action onExitDebug)
        {
            var go = new GameObject("DebugPerspectiveOverlay", typeof(RectTransform));
            go.transform.SetParent(canvasParent, false);
            var rt = go.GetComponent<RectTransform>();
            UIStyleHelper.StretchFull(rt);
            var overlay = go.AddComponent<DebugPerspectiveOverlay>();
            overlay._onSelectSeat = onSelectSeat;
            overlay._onExitDebug = onExitDebug;
            overlay.Build(go.transform);
            return overlay;
        }

        private void Build(Transform parent)
        {
            // 位于左上回合档案签正下方，零遮挡顶部针筒、引导条、中央印章坞与右侧检视框
            var mobileCanvas = MobileAdaptiveCanvas.EnsureOnCanvas(parent);
            UiSafeInsets safe = mobileCanvas != null ? mobileCanvas.CurrentInsets : UiSafeInsets.Zero;
            float panelH = UIStyleHelper.Pick(96f, 144f, 120f);
            float topBtnH = UIStyleHelper.Pick(26f, 44f, 36f);
            float topRowY = UIStyleHelper.Pick(-20f, -28f, -24f);
            float divY = UIStyleHelper.Pick(-38f, -56f, -48f);

            var panel = UIStyleHelper.CreateSmokedPanel("DebugBar", parent, 0.96f);
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0f, 1f);
            prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(UIStyleHelper.IsMobile ? safe.Left + 18f : 24f, UIStyleHelper.Pick(-74f, -88f, -80f) - safe.Top);
            prt.sizeDelta = new Vector2(UIStyleHelper.Pick(616f, 820f, 718f), panelH);
            _panelRoot = panel.gameObject;
            _panelJuice = panel.gameObject.AddComponent<UIMotionJuice>();
            _panelJuice.HoverScale = 1f;

            var dot = UIStyleHelper.CreateDot("DebugDot", prt, 10f, UIStyleHelper.AccentCrimson);
            dot.rectTransform.anchorMin = new Vector2(0f, 1f);
            dot.rectTransform.anchorMax = new Vector2(0f, 1f);
            dot.rectTransform.pivot = new Vector2(0f, 0.5f);
            dot.rectTransform.anchoredPosition = new Vector2(14f, topRowY);

            _headerText = UIStyleHelper.CreateText(
                "DebugHeader",
                prt,
                "调试视角 [F3 退出]",
                14.5f,
                UIStyleHelper.AccentGold,
                TextAlignmentOptions.MidlineLeft,
                bold: true,
                useSerif: true);
            _headerText.enableWordWrapping = false;
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_headerText, 12f, 14.5f);
            _headerText.overflowMode = TextOverflowModes.Ellipsis;
            _headerText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _headerText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _headerText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _headerText.rectTransform.offsetMin = new Vector2(30f, divY + 4f);
            _headerText.rectTransform.offsetMax = new Vector2(UIStyleHelper.Pick(-178f, -256f, -216f), -6f);

            float resetW = UIStyleHelper.Pick(82f, 120f, 100f);
            float exitW = UIStyleHelper.Pick(76f, 112f, 94f);

            var resetBtn = UIStyleHelper.CreatePillButton("DebugResetBtn", prt, "回本机 [0]", 13f, Color.white, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onSelectSeat?.Invoke(_ownSeat);
            });
            var rrt = resetBtn.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(1f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(1f, 0.5f);
            rrt.anchoredPosition = new Vector2(-(exitW + 18f), topRowY);
            rrt.sizeDelta = new Vector2(resetW, topBtnH);

            var exitBtn = UIStyleHelper.CreatePillButton("DebugExitBtn", prt, "退出 [F3]", 13f, UIStyleHelper.ButtonAccentWine, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                _onExitDebug?.Invoke();
            }, useBrassStyle: false);
            var ert = exitBtn.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(1f, 1f);
            ert.anchorMax = new Vector2(1f, 1f);
            ert.pivot = new Vector2(1f, 0.5f);
            ert.anchoredPosition = new Vector2(-12f, topRowY);
            ert.sizeDelta = new Vector2(exitW, topBtnH);

            var div = UIStyleHelper.CreateGoldDivider("DebugDiv", prt, 0.45f);
            div.rectTransform.anchorMin = new Vector2(0.02f, 1f);
            div.rectTransform.anchorMax = new Vector2(0.98f, 1f);
            div.rectTransform.pivot = new Vector2(0.5f, 1f);
            div.rectTransform.anchoredPosition = new Vector2(0f, divY);
            div.rectTransform.sizeDelta = new Vector2(0f, 2f);

            _buttonRow = UIStyleHelper.CreateRect("SeatButtons", prt);
            _buttonRow.anchorMin = new Vector2(0f, 0f);
            _buttonRow.anchorMax = new Vector2(1f, 0f);
            _buttonRow.pivot = new Vector2(0.5f, 0f);
            _buttonRow.offsetMin = new Vector2(12f, 10f);
            _buttonRow.offsetMax = new Vector2(-12f, UIStyleHelper.Pick(48f, 72f, 60f));
            var hlg = _buttonRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _panelRoot.SetActive(false);
        }

        public void Show(IReadOnlyList<string> seatNames, int ownSeat, int activeSeat)
        {
            UpdateState(seatNames, ownSeat, activeSeat);
            if (!_panelRoot.activeSelf)
            {
                _panelRoot.SetActive(true);
                transform.SetAsLastSibling();
                _panelJuice?.PlayPopIn(0.92f);
            }
        }

        public void Hide()
        {
            if (_panelRoot != null && _panelRoot.activeSelf)
            {
                _panelRoot.SetActive(false);
            }
        }

        public void UpdateState(IReadOnlyList<string> seatNames, int ownSeat, int activeSeat)
        {
            if (seatNames == null || seatNames.Count == 0) return;
            int count = Mathf.Clamp(seatNames.Count, GameState.MinPlayerCount, GameState.MaxPlayerCount);
            _ownSeat = Mathf.Clamp(ownSeat, 0, count - 1);
            _activeSeat = Mathf.Clamp(activeSeat, 0, count - 1);

            bool rebuild = _seatCount != count || _seatNames.Length != count;
            if (!rebuild)
            {
                for (int i = 0; i < count; i++)
                {
                    if (!string.Equals(_seatNames[i], seatNames[i], StringComparison.Ordinal))
                    {
                        rebuild = true;
                        break;
                    }
                }
            }

            if (rebuild)
            {
                _seatCount = count;
                _seatNames = new string[count];
                for (int i = 0; i < count; i++) _seatNames[i] = seatNames[i] ?? $"{i + 1}号位";
                RebuildSeatButtons();
            }

            // 根据席位数动态调宽，确保 3~6 人角色名都能单行清爽展示
            var prt = _panelRoot.GetComponent<RectTransform>();
            float baseWidth = count <= 3 ? 470f : (count == 4 ? 548f : (count == 5 ? 642f : 736f));
            float targetWidth = UIStyleHelper.Pick(baseWidth, baseWidth * 1.32f, baseWidth * 1.16f);
            prt.sizeDelta = new Vector2(targetWidth, UIStyleHelper.Pick(96f, 144f, 120f));

            string currentName = _seatNames[_activeSeat];
            string tag = _activeSeat == _ownSeat ? "本机" : "调试旁观";
            _headerText.text = $"调试模式 · 当前视角：{currentName} ({_activeSeat + 1}号位 · {tag})";

            for (int i = 0; i < _seatButtons.Count && i < count; i++)
            {
                bool selected = i == _activeSeat;
                bool isOwn = i == _ownSeat;
                string star = isOwn ? "★" : "";
                _seatButtonLabels[i].text = $"[{i + 1}] {_seatNames[i]}{star}";
                _seatButtonLabels[i].color = selected ? UIStyleHelper.AccentGold : UIStyleHelper.TextPrimary;
                _seatButtonImages[i].color = selected
                    ? new Color(1.25f, 1.04f, 0.72f, 1f)
                    : new Color(0.82f, 0.80f, 0.78f, 0.94f);
            }
        }

        private void RebuildSeatButtons()
        {
            UIStyleHelper.ClearChildren(_buttonRow);
            _seatButtons.Clear();
            _seatButtonImages.Clear();
            _seatButtonLabels.Clear();

            float fontSize = _seatCount >= 6 ? 13f : 14f;
            for (int i = 0; i < _seatCount; i++)
            {
                int seatIndex = i;
                var btn = UIStyleHelper.CreatePillButton($"DebugSeat_{i}", _buttonRow, $"[{i + 1}] {_seatNames[i]}", fontSize, Color.white, () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    _onSelectSeat?.Invoke(seatIndex);
                });
                var label = btn.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    label.enableWordWrapping = false;
                    label.overflowMode = TextOverflowModes.Ellipsis;
                }
                _seatButtons.Add(btn);
                _seatButtonImages.Add(btn.GetComponent<Image>());
                _seatButtonLabels.Add(label);
            }
        }

        /// <summary>
        /// 统一处理快捷键：F3 切换调试模式；调试开启后 1~N 切入对应人物视角，0 返回本机视角。
        /// </summary>
        public static bool HandleHotkeys(
            ref bool debugModeActive,
            int seatCount,
            int ownSeat,
            Action onToggleDebug,
            Action<int> onSelectSeat)
        {
            if (Input.GetKeyDown(KeyCode.F3))
            {
                onToggleDebug?.Invoke();
                return true;
            }
            if (!debugModeActive) return false;

            if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0))
            {
                onSelectSeat?.Invoke(ownSeat);
                return true;
            }

            for (int i = 0; i < seatCount && i < GameState.MaxPlayerCount; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    onSelectSeat?.Invoke(i);
                    return true;
                }
            }
            return false;
        }
    }
}
