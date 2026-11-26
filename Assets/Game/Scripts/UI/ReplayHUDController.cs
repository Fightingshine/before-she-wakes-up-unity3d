using System;
using System.Collections.Generic;
using ColdHer.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 暗夜黑曜石黄铜风格 3D 复盘控制栏（统一置于屏幕顶部安全带，零遮挡 3D 人物与 4 家手牌）：
    /// - 第一行：步数/回合标、视角切换胶囊组（上帝视角 + 4 席）、犯人实时位置徽章、退出复盘按钮
    /// - 第二行：彩色关键事件标签 + 本步解说（随视角自动切换全知/无剧透文案）
    /// - 第三行：播控按钮（开局 / 上一步 / 播放暂停 / 下一步 / 终局 / 倍速）+ 带关键帧彩色刻度的时间轴
    /// </summary>
    public sealed class ReplayHUDController : MonoBehaviour
    {
        private GameObject _root;
        private RectTransform _deckRect;
        private MobileAdaptiveCanvas _mobileCanvas;
        private TMP_Text _stepBadgeText;
        private TMP_Text _prisonerBadgeText;
        private Image _prisonerBadgeBg;
        private TMP_Text _narrationText;
        private Slider _timelineSlider;
        private RectTransform _markerLayer;
        private TMP_Text _playPauseLabel;
        private TMP_Text _speedLabel;
        private readonly List<Button> _perspectiveButtons = new List<Button>();
        private readonly List<Image> _perspectiveBgs = new List<Image>();
        private readonly List<TMP_Text> _perspectiveLabels = new List<TMP_Text>();

        private bool _suppressSliderCallback;
        private int _totalFrames;
        private int _seatCount = GameState.DefaultPlayerCount;

        public event Action<int> OnSeekFrame;
        public event Action OnStepPrev;
        public event Action OnStepNext;
        public event Action OnTogglePlay;
        public event Action OnToggleSpeed;
        public event Action<int> OnPerspectiveSelected;
        public event Action OnExitRequested;

        public static ReplayHUDController Create(Transform canvasParent, MatchReplayRecord record)
        {
            var go = new GameObject("ReplayHUDRoot", typeof(RectTransform));
            go.transform.SetParent(canvasParent, false);
            var rt = go.GetComponent<RectTransform>();
            UIStyleHelper.StretchFull(rt);
            var ctrl = go.AddComponent<ReplayHUDController>();
            ctrl.BuildUI(record);
            return ctrl;
        }

        private void BuildUI(MatchReplayRecord record)
        {
            _root = gameObject;
            _totalFrames = record != null && record.Frames != null ? record.Frames.Count : 1;
            _mobileCanvas = MobileAdaptiveCanvas.EnsureOnCanvas(transform);

            float deckW = UIStyleHelper.Pick(1340f, 1740f, 1540f);
            float deckH = UIStyleHelper.Pick(132f, 200f, 166f);
            float row1H = UIStyleHelper.Pick(32f, 54f, 44f);
            float row2H = UIStyleHelper.Pick(34f, 54f, 44f);
            float row3H = UIStyleHelper.Pick(34f, 56f, 46f);
            float row2Y = UIStyleHelper.Pick(-48f, -72f, -60f);
            float exitW = UIStyleHelper.Pick(102f, 146f, 124f);
            float prisonerW = UIStyleHelper.Pick(276f, 332f, 304f);
            float stepW = UIStyleHelper.Pick(226f, 286f, 256f);

            // 顶部统一暗夜熏黑黄铜播控台（稳居顶部安全带，零遮挡牌桌与人物）
            var deck = UIStyleHelper.CreateSmokedPanel("ReplayTopDeck", transform, 0.95f);
            var drt = deck.rectTransform;
            _deckRect = drt;
            drt.anchorMin = new Vector2(0.5f, 1f);
            drt.anchorMax = new Vector2(0.5f, 1f);
            drt.pivot = new Vector2(0.5f, 1f);
            drt.anchoredPosition = new Vector2(0f, -10f);
            drt.sizeDelta = new Vector2(deckW, deckH);

            // ========== 第 1 行：步数状态 + 主视角切换 + 犯人追踪 + 退出 ==========
            var row1 = UIStyleHelper.CreateRect("Row1_Header", drt);
            row1.anchorMin = new Vector2(0f, 1f);
            row1.anchorMax = new Vector2(1f, 1f);
            row1.pivot = new Vector2(0.5f, 1f);
            row1.anchoredPosition = new Vector2(0f, -10f);
            row1.sizeDelta = new Vector2(-36f, row1H);

            var stepPill = UIStyleHelper.CreateBrassPill("StepBadge", row1, 0.96f);
            stepPill.raycastTarget = false;
            stepPill.rectTransform.anchorMin = new Vector2(0f, 0f);
            stepPill.rectTransform.anchorMax = new Vector2(0f, 1f);
            stepPill.rectTransform.pivot = new Vector2(0f, 0.5f);
            stepPill.rectTransform.anchoredPosition = Vector2.zero;
            stepPill.rectTransform.sizeDelta = new Vector2(stepW, 0f);
            _stepBadgeText = UIStyleHelper.CreateText("Txt", stepPill.transform, "第 1/1 步 · 回合 1", 14.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            _stepBadgeText.enableWordWrapping = false;
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_stepBadgeText, 12f, 14.5f);
            UIStyleHelper.StretchFull(_stepBadgeText.rectTransform, 10f, 0f);

            // 视角切换组（-1=上帝视角, 0..N-1=直切对应角色主视角，按 3~6 人自动适配胶囊宽度）
            _seatCount = record != null ? record.EffectivePlayerCount : GameState.DefaultPlayerCount;
            var perspRow = UIStyleHelper.CreateRect("PerspectiveRow", row1);
            perspRow.anchorMin = new Vector2(0f, 0f);
            perspRow.anchorMax = new Vector2(1f, 1f);
            perspRow.offsetMin = new Vector2(stepW + 10f, 0f);
            perspRow.offsetMax = new Vector2(-(exitW + prisonerW + 24f), 0f);
            var phlg = perspRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            phlg.spacing = _seatCount >= 6 ? 4f : 6f;
            phlg.childAlignment = TextAnchor.MiddleLeft;
            phlg.childControlWidth = UIStyleHelper.IsMobile;
            phlg.childControlHeight = true;
            phlg.childForceExpandWidth = UIStyleHelper.IsMobile;
            phlg.childForceExpandHeight = true;

            float godW = _seatCount >= 6 ? 80f : 90f;
            float seatW = _seatCount <= 3 ? 146f : (_seatCount == 4 ? 124f : (_seatCount == 5 ? 104f : 89f));
            AddPerspectivePill(perspRow, -1, "上帝视角", godW, row1H);
            for (int p = 0; p < _seatCount; p++)
            {
                string seatName = (record != null && record.Seats != null && p < record.Seats.Length && !string.IsNullOrEmpty(record.Seats[p].DisplayName))
                    ? record.Seats[p].DisplayName
                    : $"座位{p + 1}";
                if (record != null && p == record.LocalViewerSeat && seatName != "你")
                    seatName = _seatCount >= 6 ? $"{seatName}*" : $"{seatName}(你)";
                AddPerspectivePill(perspRow, p, $"{p + 1}号·{seatName}", seatW, row1H);
            }

            // 犯人追踪徽章
            _prisonerBadgeBg = UIStyleHelper.CreateTintedPill("PrisonerTracker", row1, new Color(0.42f, 0.12f, 0.13f, 0.94f));
            _prisonerBadgeBg.raycastTarget = false;
            _prisonerBadgeBg.rectTransform.anchorMin = new Vector2(1f, 0f);
            _prisonerBadgeBg.rectTransform.anchorMax = new Vector2(1f, 1f);
            _prisonerBadgeBg.rectTransform.pivot = new Vector2(1f, 0.5f);
            _prisonerBadgeBg.rectTransform.anchoredPosition = new Vector2(-(exitW + 12f), 0f);
            _prisonerBadgeBg.rectTransform.sizeDelta = new Vector2(prisonerW, 0f);
            _prisonerBadgeText = UIStyleHelper.CreateText("Txt", _prisonerBadgeBg.transform, "犯人位置", 13.5f, new Color(1f, 0.88f, 0.80f, 1f), TextAlignmentOptions.Center, bold: true, useSerif: true);
            _prisonerBadgeText.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_prisonerBadgeText, 11.5f, 13.5f);
            _prisonerBadgeText.overflowMode = TextOverflowModes.Ellipsis;
            UIStyleHelper.StretchFull(_prisonerBadgeText.rectTransform, 10f, 0f);

            var exitBtn = AddTransportButton(row1, "退出复盘", exitW, row1H, UIStyleHelper.ButtonAccentWine, () => OnExitRequested?.Invoke());
            var ert = exitBtn.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(1f, 0f);
            ert.anchorMax = new Vector2(1f, 1f);
            ert.pivot = new Vector2(1f, 0.5f);
            ert.anchoredPosition = Vector2.zero;
            ert.sizeDelta = new Vector2(exitW, 0f);

            // ========== 第 2 行：嵌入深绒布关键事件解说槽 ==========
            var narrationTray = UIStyleHelper.CreateVelvetTray("NarrationTray", drt, 0.95f);
            narrationTray.raycastTarget = false;
            narrationTray.rectTransform.anchorMin = new Vector2(0f, 1f);
            narrationTray.rectTransform.anchorMax = new Vector2(1f, 1f);
            narrationTray.rectTransform.pivot = new Vector2(0.5f, 1f);
            narrationTray.rectTransform.anchoredPosition = new Vector2(0f, row2Y);
            narrationTray.rectTransform.sizeDelta = new Vector2(-36f, row2H);

            _narrationText = UIStyleHelper.CreateText("NarrationTxt", narrationTray.transform, "", 15f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: false, useSerif: true);
            _narrationText.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(_narrationText, 12f, 15f);
            _narrationText.overflowMode = TextOverflowModes.Ellipsis;
            UIStyleHelper.StretchFull(_narrationText.rectTransform, 16f, 2f);

            // ========== 第 3 行：播控胶囊组 + 带彩色关键帧标点的时间轴 ==========
            var row3 = UIStyleHelper.CreateRect("Row3_Controls", drt);
            row3.anchorMin = new Vector2(0f, 0f);
            row3.anchorMax = new Vector2(1f, 0f);
            row3.pivot = new Vector2(0.5f, 0f);
            row3.anchoredPosition = new Vector2(0f, 11f);
            row3.sizeDelta = new Vector2(-36f, row3H);

            float btnScale = UIStyleHelper.Pick(1f, 1.48f, 1.24f);
            float wStart = Mathf.Round(56f * btnScale);
            float wPrev = Mathf.Round(74f * btnScale);
            float wPlay = Mathf.Round(76f * btnScale);
            float wNext = Mathf.Round(74f * btnScale);
            float wEnd = Mathf.Round(56f * btnScale);
            float wSpd = Mathf.Round(50f * btnScale);
            float btnGap = UIStyleHelper.Pick(6f, 8f, 7f);
            float groupW = wStart + wPrev + wPlay + wNext + wEnd + wSpd + btnGap * 5f + 8f;

            var btnGroup = UIStyleHelper.CreateRect("TransportBtns", row3);
            btnGroup.anchorMin = new Vector2(0f, 0f);
            btnGroup.anchorMax = new Vector2(0f, 1f);
            btnGroup.pivot = new Vector2(0f, 0.5f);
            btnGroup.anchoredPosition = Vector2.zero;
            btnGroup.sizeDelta = new Vector2(groupW, 0f);
            var bhlg = btnGroup.gameObject.AddComponent<HorizontalLayoutGroup>();
            bhlg.spacing = btnGap;
            bhlg.childAlignment = TextAnchor.MiddleLeft;
            bhlg.childControlWidth = false;
            bhlg.childControlHeight = true;
            bhlg.childForceExpandHeight = true;

            AddTransportButton(btnGroup, "开局", wStart, row3H, UIStyleHelper.ButtonNormal, () => OnSeekFrame?.Invoke(0));
            AddTransportButton(btnGroup, "上一步", wPrev, row3H, UIStyleHelper.ButtonNormal, () => OnStepPrev?.Invoke());
            var playBtn = AddTransportButton(btnGroup, "播放", wPlay, row3H, UIStyleHelper.ButtonAccentJade, () => OnTogglePlay?.Invoke());
            _playPauseLabel = playBtn.GetComponentInChildren<TMP_Text>();
            AddTransportButton(btnGroup, "下一步", wNext, row3H, UIStyleHelper.ButtonNormal, () => OnStepNext?.Invoke());
            AddTransportButton(btnGroup, "终局", wEnd, row3H, UIStyleHelper.ButtonNormal, () => OnSeekFrame?.Invoke(Mathf.Max(0, _totalFrames - 1)));
            var speedBtn = AddTransportButton(btnGroup, "1x", wSpd, row3H, new Color(0.28f, 0.22f, 0.16f, 0.96f), () => OnToggleSpeed?.Invoke());
            _speedLabel = speedBtn.GetComponentInChildren<TMP_Text>();

            // 右侧时间轴轨道 + 关键帧彩色标点层
            var sliderWrap = UIStyleHelper.CreateRect("TimelineWrap", row3);
            sliderWrap.anchorMin = new Vector2(0f, 0f);
            sliderWrap.anchorMax = new Vector2(1f, 1f);
            sliderWrap.offsetMin = new Vector2(groupW + 10f, 0f);
            sliderWrap.offsetMax = new Vector2(-12f, 0f);

            var sliderGo = new GameObject("TimelineSlider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(sliderWrap, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, UIStyleHelper.IsMobile ? 0.22f : 0.34f);
            srt.anchorMax = new Vector2(1f, UIStyleHelper.IsMobile ? 0.56f : 0.66f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            var bg = UIStyleHelper.CreateTintedPill("TrackBg", srt, new Color(0.08f, 0.065f, 0.055f, 0.95f));
            UIStyleHelper.StretchFull(bg.rectTransform);

            var fillArea = UIStyleHelper.CreateRect("FillArea", srt);
            UIStyleHelper.StretchFull(fillArea);
            var fill = UIStyleHelper.CreateTintedPill("Fill", fillArea, new Color(0.76f, 0.56f, 0.26f, 0.95f));
            UIStyleHelper.StretchFull(fill.rectTransform);

            float handleSize = UIStyleHelper.Pick(20f, 40f, 30f);
            var handleArea = UIStyleHelper.CreateRect("HandleArea", srt);
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.pivot = new Vector2(0.5f, 0.5f);
            handleArea.anchoredPosition = Vector2.zero;
            handleArea.sizeDelta = new Vector2(0f, handleSize);
            var handle = UIStyleHelper.CreateDot("Handle", handleArea, handleSize, UIStyleHelper.AccentGold);
            handle.rectTransform.sizeDelta = new Vector2(handleSize, 0f);
            handle.preserveAspect = true;
            handle.raycastTarget = true;

            _timelineSlider = sliderGo.GetComponent<Slider>();
            _timelineSlider.fillRect = fill.rectTransform;
            _timelineSlider.handleRect = handle.rectTransform;
            _timelineSlider.targetGraphic = handle;
            _timelineSlider.wholeNumbers = true;
            _timelineSlider.minValue = 0;
            _timelineSlider.maxValue = Mathf.Max(1, _totalFrames - 1);
            _timelineSlider.onValueChanged.AddListener(v =>
            {
                if (_suppressSliderCallback) return;
                OnSeekFrame?.Invoke(Mathf.RoundToInt(v));
            });

            _markerLayer = UIStyleHelper.CreateRect("KeyframeMarkers", sliderWrap);
            _markerLayer.anchorMin = new Vector2(0f, UIStyleHelper.IsMobile ? 0.60f : 0.68f);
            _markerLayer.anchorMax = new Vector2(1f, 1f);
            _markerLayer.offsetMin = Vector2.zero;
            _markerLayer.offsetMax = Vector2.zero;
            BuildKeyframeMarkers(record);

            if (_mobileCanvas != null)
            {
                _mobileCanvas.OnLayoutMetricsChanged += HandleLayoutMetricsChanged;
                HandleLayoutMetricsChanged(_mobileCanvas.CurrentInsets, _mobileCanvas.CurrentCanvasSize);
            }
        }

        private void OnDestroy()
        {
            if (_mobileCanvas != null)
            {
                _mobileCanvas.OnLayoutMetricsChanged -= HandleLayoutMetricsChanged;
            }
        }

        private void HandleLayoutMetricsChanged(UiSafeInsets insets, Vector2 canvasSize)
        {
            if (_deckRect == null) return;
            float maxDeckW = Mathf.Max(900f, canvasSize.x - insets.Left - insets.Right - 28f);
            float desiredW = UIStyleHelper.Pick(1340f, 1740f, 1540f);
            _deckRect.sizeDelta = new Vector2(Mathf.Min(desiredW, maxDeckW), _deckRect.sizeDelta.y);
            _deckRect.anchoredPosition = new Vector2((insets.Left - insets.Right) * 0.5f, -10f - insets.Top);
        }

        private void AddPerspectivePill(Transform parent, int seatIndex, string label, float width, float height)
        {
            var img = UIStyleHelper.CreateTintedPill($"Persp_{seatIndex}", parent, new Color(0.18f, 0.15f, 0.13f, 0.94f));
            img.rectTransform.sizeDelta = new Vector2(width, height);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            int captured = seatIndex;
            btn.onClick.AddListener(() => OnPerspectiveSelected?.Invoke(captured));

            var txt = UIStyleHelper.CreateText("Txt", img.transform, label, 13.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center, bold: true, useSerif: true);
            txt.enableWordWrapping = false;
            UIStyleHelper.ApplyAutoSize(txt, 11f, 13.5f);
            txt.overflowMode = TextOverflowModes.Ellipsis;
            UIStyleHelper.StretchFull(txt.rectTransform, 6f, 0f);

            _perspectiveButtons.Add(btn);
            _perspectiveBgs.Add(img);
            _perspectiveLabels.Add(txt);
        }

        private static Button AddTransportButton(Transform parent, string label, float width, float height, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UIStyleHelper.CreatePillButton($"Btn_{label}", parent, label, 14f, bg, onClick, useBrassStyle: false);
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);
            var txt = btn.GetComponentInChildren<TMP_Text>();
            if (txt != null)
            {
                txt.enableWordWrapping = false;
                txt.fontStyle = FontStyles.Bold;
                UIStyleHelper.StretchFull(txt.rectTransform, 6f, 0f);
            }
            return btn;
        }

        private void BuildKeyframeMarkers(MatchReplayRecord record)
        {
            UIStyleHelper.ClearChildren(_markerLayer);
            if (record == null || record.Frames == null || record.Frames.Count <= 1) return;

            int maxIdx = record.Frames.Count - 1;
            float dotSize = UIStyleHelper.Pick(10f, 24f, 16f);
            for (int i = 0; i < record.Frames.Count; i++)
            {
                int flags = record.Frames[i].HighlightFlags;
                if (flags == 0) continue;

                Color markerColor = GetPrimaryHighlightColor(flags);
                float t = i / (float)maxIdx;
                var dot = UIStyleHelper.CreateDot($"Marker_{i}", _markerLayer, dotSize, markerColor);
                dot.raycastTarget = true;
                var drt = dot.rectTransform;
                drt.anchorMin = new Vector2(t, 0.5f);
                drt.anchorMax = new Vector2(t, 0.5f);
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.anchoredPosition = Vector2.zero;

                var btn = dot.gameObject.AddComponent<Button>();
                btn.targetGraphic = dot;
                int targetFrame = i;
                btn.onClick.AddListener(() => OnSeekFrame?.Invoke(targetFrame));
            }
        }

        public void RefreshFrameUI(MatchReplayRecord record, MatchReplayFrame frame, int frameIndex, int perspectiveSeat, bool isPlaying, float speed)
        {
            if (record == null || frame == null) return;

            _stepBadgeText.text = $"第 {frameIndex + 1}/{record.Frames.Count} 步 · 回合 {frame.TurnNumber + 1}";

            _suppressSliderCallback = true;
            _timelineSlider.SetValueWithoutNotify(frameIndex);
            _suppressSliderCallback = false;

            if (_playPauseLabel != null) _playPauseLabel.text = isPlaying ? "暂停" : "播放";
            if (_speedLabel != null) _speedLabel.text = speed > 1.5f ? "2x" : "1x";

            // 高亮当前激活视角按钮
            for (int i = 0; i < _perspectiveBgs.Count; i++)
            {
                int seatVal = i - 1; // 0 => -1 (上帝视角), 1..4 => 0..3
                bool selected = seatVal == perspectiveSeat;
                _perspectiveBgs[i].color = selected
                    ? new Color(0.58f, 0.42f, 0.18f, 0.98f)
                    : new Color(0.18f, 0.15f, 0.13f, 0.92f);
                _perspectiveLabels[i].color = selected ? new Color(1f, 0.96f, 0.84f, 1f) : UIStyleHelper.TextMuted;
            }

            // 犯人追踪徽章
            bool canKnowPrisoner = perspectiveSeat < 0 || frame.EventType == GameEventType.MatchEnded;
            if (!canKnowPrisoner && frame.SeatKnowledge != null && perspectiveSeat < frame.SeatKnowledge.Length)
            {
                var prisonerCard = FindPrisonerCard(frame);
                if (prisonerCard != null)
                    canKnowPrisoner = frame.SeatKnowledge[perspectiveSeat].KnowsCard(prisonerCard.InstanceId)
                        || (prisonerCard.Zone == CardZone.Hand && prisonerCard.OwnerSeat == perspectiveSeat);
            }

            if (canKnowPrisoner)
            {
                string loc = frame.PrisonerZone == CardZone.Preservation
                    ? "中央调和区"
                    : (frame.PrisonerHolderSeat >= 0 && frame.PrisonerHolderSeat < record.Seats.Length
                        ? $"{record.Seats[frame.PrisonerHolderSeat].DisplayName} 手牌"
                        : "未知");
                _prisonerBadgeText.text = $"【犯人】当前：{loc}";
                _prisonerBadgeBg.color = new Color(0.46f, 0.13f, 0.14f, 0.96f);
            }
            else
            {
                _prisonerBadgeText.text = "【犯人】当前视角未知";
                _prisonerBadgeBg.color = new Color(0.20f, 0.18f, 0.22f, 0.94f);
            }

            // 本步关键事件徽标 + 视角对应解说
            string tagPrefix = BuildHighlightPrefix(frame.HighlightFlags, perspectiveSeat < 0 || frame.EventType == GameEventType.MatchEnded);
            string summary = frame.GetSummaryForPerspective(perspectiveSeat);
            _narrationText.text = string.IsNullOrEmpty(tagPrefix) ? summary : $"{tagPrefix} {summary}";
        }

        private void Update()
        {
            if (_root == null || !_root.activeInHierarchy) return;

            if (Input.GetKeyDown(KeyCode.Space)) OnTogglePlay?.Invoke();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) OnStepPrev?.Invoke();
            else if (Input.GetKeyDown(KeyCode.RightArrow)) OnStepNext?.Invoke();
            else if (Input.GetKeyDown(KeyCode.Escape)) OnExitRequested?.Invoke();
            else if (Input.GetKeyDown(KeyCode.Alpha1)) OnPerspectiveSelected?.Invoke(-1);
            else if (Input.GetKeyDown(KeyCode.Alpha2) && _seatCount > 0) OnPerspectiveSelected?.Invoke(0);
            else if (Input.GetKeyDown(KeyCode.Alpha3) && _seatCount > 1) OnPerspectiveSelected?.Invoke(1);
            else if (Input.GetKeyDown(KeyCode.Alpha4) && _seatCount > 2) OnPerspectiveSelected?.Invoke(2);
            else if (Input.GetKeyDown(KeyCode.Alpha5) && _seatCount > 3) OnPerspectiveSelected?.Invoke(3);
            else if (Input.GetKeyDown(KeyCode.Alpha6) && _seatCount > 4) OnPerspectiveSelected?.Invoke(4);
            else if (Input.GetKeyDown(KeyCode.Alpha7) && _seatCount > 5) OnPerspectiveSelected?.Invoke(5);
        }

        private static ReplayCardSnapshot FindPrisonerCard(MatchReplayFrame frame)
        {
            if (frame == null || frame.Cards == null) return null;
            for (int i = 0; i < frame.Cards.Length; i++)
                if (frame.Cards[i].Type == CardType.Prisoner) return frame.Cards[i];
            return null;
        }

        private static Color GetPrimaryHighlightColor(int flags)
        {
            if ((flags & (int)ReplayHighlightFlags.EndgameReveal) != 0) return new Color(0.45f, 0.85f, 0.56f, 1f);
            if ((flags & (int)ReplayHighlightFlags.AlienBluff) != 0) return new Color(0.78f, 0.52f, 0.96f, 1f);
            if ((flags & (int)ReplayHighlightFlags.PrisonerMoved) != 0) return new Color(0.95f, 0.30f, 0.28f, 1f);
            if ((flags & (int)ReplayHighlightFlags.TopStudentCheck) != 0) return new Color(0.96f, 0.78f, 0.34f, 1f);
            return new Color(0.42f, 0.84f, 0.88f, 1f);
        }

        private static string BuildHighlightPrefix(int flags, bool revealSecretTags)
        {
            if (flags == 0) return string.Empty;
            var parts = new List<string>(3);
            if ((flags & (int)ReplayHighlightFlags.EndgameReveal) != 0)
                parts.Add("<color=#7EE09B><b>[终局揭晓]</b></color>");
            if (revealSecretTags && (flags & (int)ReplayHighlightFlags.PrisonerMoved) != 0)
                parts.Add("<color=#F26D68><b>[犯人流转]</b></color>");
            if ((flags & (int)ReplayHighlightFlags.TopStudentCheck) != 0)
                parts.Add("<color=#F5CA6B><b>[优等生查凶]</b></color>");
            if (revealSecretTags && (flags & (int)ReplayHighlightFlags.AlienBluff) != 0)
                parts.Add("<color=#CA8CF8><b>[外星人伪装]</b></color>");
            if ((flags & (int)ReplayHighlightFlags.InfectionTrigger) != 0)
                parts.Add("<color=#6FD6DF><b>[感染者取牌]</b></color>");
            return string.Join(" ", parts);
        }
    }
}
