using System;
using System.Text;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 「圣莉莉旧校舍 · 终局结案台」：
    /// 采用杀戮尖塔2 × 邪恶铭刻 × 炉石暗夜雕金卡牌风格，顶部破框展示生图雕刻艺术字（结案胜利 / 结案落败），
    /// 嵌入暗夜天鹅绒牌槽展示四位嫌疑人最终底牌与 1 → 5 优先判定链，彻底消除大面积留白。
    /// </summary>
    public class EndgameOverlayController : MonoBehaviour
    {
        private GameObject _root;
        private UIMotionJuice _windowJuice;
        private UIMotionJuice _sealJuice;
        private Image _artTitleImg;
        private TMP_Text _headlineText;
        private TMP_Text _metricsText;
        private TMP_Text _priorityBreakdownText;
        private Transform _identitiesRow;
        private TabletopDirector _director;
        private Button _reviewButton, _replayButton, _menuButton;
        private Action _onReviewClicked;

        private void Awake()
        {
            BuildUI();
            Hide();
        }

        private void BuildUI()
        {
            var bg = UIStyleHelper.CreatePanel("EndgameBackdrop", transform, new Color(0.02f, 0.015f, 0.012f, 0.86f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _root = bg.gameObject;

            var win = UIStyleHelper.CreateObsidianModal("EndgameWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            float artW = UIStyleHelper.Pick(400f, 340f, 370f);
            float artH = UIStyleHelper.Pick(186f, 152f, 168f);
            UIStyleHelper.FitModalWindow(
                win,
                transform,
                UIStyleHelper.Pick(1140f, 1680f, 1420f),
                UIStyleHelper.Pick(742f, 896f, 820f),
                topOverhang: artH * 0.5f + 10f);
            win.anchoredPosition = new Vector2(0f, UIStyleHelper.Pick(0f, -18f, -10f));
            _windowJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _windowJuice.HoverScale = 1f;

            // 顶部破框金属雕刻艺术字横幅（胜利 / 落败动态切换）
            _artTitleImg = UIStyleHelper.CreateArtTitleBanner("VerdictArtTitle", win, "ui_arttitle_victory");
            var artRt = _artTitleImg.rectTransform;
            artRt.anchorMin = new Vector2(0.5f, 1f);
            artRt.anchorMax = new Vector2(0.5f, 1f);
            artRt.pivot = new Vector2(0.5f, 0.5f);
            artRt.anchoredPosition = new Vector2(0f, 8f);
            artRt.sizeDelta = new Vector2(artW, artH);

            // 右上红蜡「结案」官方印章（带盖章落点动画）
            var seal = UIStyleHelper.CreateIcon("CaseClosedSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            seal.rectTransform.anchoredPosition = new Vector2(-58f, -54f);
            seal.rectTransform.sizeDelta = new Vector2(82f, 82f);
            _sealJuice = seal.gameObject.AddComponent<UIMotionJuice>();
            _sealJuice.HoverScale = 1f;
            _sealJuice.SetRestTilt(-10f);

            var divider = UIStyleHelper.CreateGoldDivider("EndDivider", win, 0.72f);
            divider.rectTransform.anchorMin = new Vector2(0.10f, 1f);
            divider.rectTransform.anchorMax = new Vector2(0.90f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            divider.rectTransform.anchoredPosition = new Vector2(0f, -72f);
            divider.rectTransform.sizeDelta = new Vector2(0f, 6f);

            _headlineText = UIStyleHelper.CreateText("Headline", win, "", 20.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_headlineText, 15.5f, 20.5f);
            _headlineText.rectTransform.anchorMin = new Vector2(0.06f, 0.818f);
            _headlineText.rectTransform.anchorMax = new Vector2(0.90f, 0.892f);
            _headlineText.rectTransform.offsetMin = Vector2.zero;
            _headlineText.rectTransform.offsetMax = Vector2.zero;

            var metricsPill = UIStyleHelper.CreateBrassPill("MetricsPill", win, 0.96f);
            metricsPill.rectTransform.anchorMin = new Vector2(UIStyleHelper.Pick(0.10f, 0.05f), 0.742f);
            metricsPill.rectTransform.anchorMax = new Vector2(UIStyleHelper.Pick(0.90f, 0.95f), 0.806f);
            metricsPill.rectTransform.offsetMin = Vector2.zero;
            metricsPill.rectTransform.offsetMax = Vector2.zero;
            metricsPill.raycastTarget = false;

            _metricsText = UIStyleHelper.CreateText("Metrics", metricsPill.transform, "", 17f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, useSerif: true);
            if (UIStyleHelper.IsMobile)
            {
                _metricsText.enableWordWrapping = false;
                UIStyleHelper.ApplyAutoSize(_metricsText, 13.5f, 17f);
            }
            UIStyleHelper.StretchFull(_metricsText.rectTransform, 18f, 2f);

            // 中央嵌入式暗夜天鹅绒牌槽：承托 4 位嫌疑人最终底牌
            var tray = UIStyleHelper.CreateVelvetTray("IdentitiesTray", win, 0.96f);
            tray.raycastTarget = false;
            tray.rectTransform.anchorMin = new Vector2(0.038f, 0.304f);
            tray.rectTransform.anchorMax = new Vector2(0.962f, 0.722f);
            tray.rectTransform.offsetMin = Vector2.zero;
            tray.rectTransform.offsetMax = Vector2.zero;

            var idRow = UIStyleHelper.CreateRect("IdentitiesRow", tray.transform);
            UIStyleHelper.StretchFull(idRow, 16f, 12f);
            var hlg = idRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            _identitiesRow = idRow;

            // 下方 1 → 5 优先判定链（嵌入式暗金铭槽）
            var prioCard = UIStyleHelper.CreateVelvetTray("PriorityCard", win, 0.94f);
            prioCard.rectTransform.anchorMin = new Vector2(0.055f, 0.148f);
            prioCard.rectTransform.anchorMax = new Vector2(0.945f, 0.288f);
            prioCard.rectTransform.offsetMin = Vector2.zero;
            prioCard.rectTransform.offsetMax = Vector2.zero;
            prioCard.raycastTarget = false;

            _priorityBreakdownText = UIStyleHelper.CreateText("PriorityBreakdown", prioCard.transform, "", 15.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_priorityBreakdownText, 12.5f, 15.5f);
            UIStyleHelper.StretchFull(_priorityBreakdownText.rectTransform, 18f, 8f);

            var btnRow = UIStyleHelper.CreateRect("ButtonsRow", win);
            btnRow.anchorMin = new Vector2(0.08f, UIStyleHelper.Pick(0.048f, 0.040f));
            btnRow.anchorMax = new Vector2(0.92f, UIStyleHelper.Pick(0.132f, 0.136f));
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var bhlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bhlg.spacing = 24f;
            bhlg.childAlignment = TextAnchor.MiddleCenter;
            bhlg.childControlWidth = false;
            bhlg.childControlHeight = false;

            float endBtnW = UIStyleHelper.Pick(216f, 294f, 256f);
            float endBtnH = UIStyleHelper.Pick(52f, 68f, 60f);

            var reviewBtn = UIStyleHelper.CreateButton("ReviewBtn", btnRow, "复盘本局", 19.5f, new Color(0.52f, 0.37f, 0.16f, 0.98f), () => _onReviewClicked?.Invoke());
            _reviewButton = reviewBtn;
            reviewBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(endBtnW, endBtnH);
            reviewBtn.gameObject.SetActive(false);

            var replayBtn = UIStyleHelper.CreateButton("ReplayBtn", btnRow, "再开一局", 19.5f, new Color(0.18f, 0.39f, 0.32f, 0.98f), () => _director?.RestartNewMatch());
            _replayButton = replayBtn;
            replayBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(endBtnW, endBtnH);

            var menuBtn = UIStyleHelper.CreateButton("BackMenuBtn", btnRow, "返回主菜单", 19.5f, new Color(0.32f, 0.25f, 0.19f, 0.98f), () => _director?.ReturnToMainMenu());
            _menuButton = menuBtn;
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(endBtnW, endBtnH);
        }

        private string _baseConclusion;

        public void SetRoomStandings(string standings)
        {
            if (_priorityBreakdownText != null && _baseConclusion != null)
                _priorityBreakdownText.text = _baseConclusion + (string.IsNullOrEmpty(standings) ? "" : "\n" + standings);
        }

        public void SetReviewAction(Action onReviewClicked)
        {
            _onReviewClicked = onReviewClicked;
            if (_reviewButton != null)
            {
                _reviewButton.gameObject.SetActive(onReviewClicked != null);
            }
        }

        public void Show(GameState state, EndgameResult result, TabletopDirector director, int viewerSeat = 0, bool isLan = false, Action onReviewClicked = null)
        {
            _director = director;
            SetReviewAction(onReviewClicked);
            _replayButton.GetComponentInChildren<TMP_Text>().text = isLan ? "返回房间" : "再开一局";
            _menuButton.gameObject.SetActive(!isLan);
            bool humanWon = result.IsWinner(viewerSeat);

            if (_artTitleImg != null)
            {
                var sp = ResourceLoader.LoadUISprite(humanWon ? "ui_arttitle_victory" : "ui_arttitle_defeat");
                if (sp != null) _artTitleImg.sprite = sp;
            }

            _headlineText.text = UIStyleHelper.FormatRichText($"{result.Headline}   <size=16.5><color=#D8CCB8>{result.DetailReason}</color></size>");

            string prisonStr;
            if (result.ImprisonedPlayerIds != null && result.ImprisonedPlayerIds.Count > 0)
            {
                var names = new string[result.ImprisonedPlayerIds.Count];
                for (int i = 0; i < result.ImprisonedPlayerIds.Count; i++)
                {
                    int pid = result.ImprisonedPlayerIds[i];
                    names[i] = state.Players[pid].SeatName;
                }
                int maxDoubt = result.DoubtSums[result.ImprisonedPlayerIds[0]];
                prisonStr = $"{string.Join("、", names)}（怀疑 {maxDoubt} 点）";
            }
            else
            {
                prisonStr = "无人被监禁";
            }
            string presStatus = result.IsPreservationSuccess ? "<color=#7EE09B>调和成功</color>" : "<color=#EE7872>调和失败</color>";
            _metricsText.text = $"中央调和值  <b><color=#F2D396>{result.PreservationSum} / {result.PreservationThreshold}</color></b>（{presStatus}）    ·    监禁结果  <b><color=#F2D396>{prisonStr}</color></b>";

            UIStyleHelper.ClearChildren(_identitiesRow);
            int seatCount = state != null ? state.SeatCount : (result.FinalIdentities != null ? result.FinalIdentities.Length : GameState.DefaultPlayerCount);
            float cardW = UIStyleHelper.Pick(
                seatCount <= 3 ? 264f : (seatCount == 4 ? 236f : (seatCount == 5 ? 192f : 160f)),
                seatCount <= 3 ? 380f : (seatCount == 4 ? 336f : (seatCount == 5 ? 280f : 236f)));
            float cardH = UIStyleHelper.Pick(
                seatCount <= 4 ? 276f : (seatCount == 5 ? 272f : 268f),
                326f);
            float spacing = seatCount <= 3 ? 26f : (seatCount == 4 ? 18f : (seatCount == 5 ? 12f : 10f));
            float captionFont = seatCount <= 3 ? 15.5f : (seatCount == 4 ? 15f : (seatCount == 5 ? 13.5f : 12.5f));
            float subFont = seatCount <= 4 ? 13f : (seatCount == 5 ? 12f : 11f);
            var hlg = _identitiesRow.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) hlg.spacing = spacing;

            for (int p = 0; p < seatCount; p++)
            {
                var cardType = result.FinalIdentities[p];
                var spec = CardSpec.Get(cardType);
                bool isWin = result.IsWinner(p);
                bool isImprisoned = result.IsImprisoned(p);

                Color tint = isWin
                    ? new Color(0.42f, 0.34f, 0.21f, 0.98f)
                    : (isImprisoned ? new Color(0.36f, 0.17f, 0.18f, 0.96f) : new Color(0.22f, 0.20f, 0.22f, 0.95f));
                var box = UIStyleHelper.CreateSuspectPlate($"Identity_{p}", _identitiesRow, tint);
                box.rectTransform.sizeDelta = new Vector2(cardW, cardH);
                box.raycastTarget = false;

                var artRt = UIStyleHelper.CreateRect("Art", box.transform);
                artRt.anchorMin = new Vector2(0.11f, UIStyleHelper.IsMobile ? 0.35f : 0.30f);
                artRt.anchorMax = new Vector2(0.89f, 0.94f);
                artRt.offsetMin = Vector2.zero;
                artRt.offsetMax = Vector2.zero;
                var art = artRt.gameObject.AddComponent<Image>();
                art.preserveAspect = true;
                art.sprite = ResourceLoader.LoadCardSprite(cardType);
                art.raycastTarget = false;

                if (isWin)
                {
                    var winSeal = UIStyleHelper.CreateIcon("WinWax", box.transform, "ui_wax_seal");
                    winSeal.rectTransform.anchorMin = new Vector2(1f, 1f);
                    winSeal.rectTransform.anchorMax = new Vector2(1f, 1f);
                    winSeal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    winSeal.rectTransform.anchoredPosition = new Vector2(-18f, -18f);
                    winSeal.rectTransform.sizeDelta = new Vector2(seatCount >= 6 ? 36f : 44f, seatCount >= 6 ? 36f : 44f);
                }

                string seatName = state != null && p < state.Players.Length ? state.Players[p].SeatName : $"座位 {p + 1}";
                string selfTag = p == viewerSeat && seatName != "你" ? "<color=#9BD6DE>(你)</color>" : "";
                string badges = (isWin ? "<color=#F7D57E>[胜]</color> " : "") + (isImprisoned ? "<color=#F0867E>[监禁]</color>" : "");
                string caption = $"<b><color=#FAF0DC>{p + 1}号 · {seatName}{selfTag}</color></b> {badges}\n<color=#E6CFA0>{spec.DisplayName}</color> <size={subFont}><color=#C0B39E>（优先 {spec.VictoryPriority}）</color></size>\n<size={subFont}><color=#B7AA96>怀疑值：{result.DoubtSums[p]}</color></size>";
                var txt = UIStyleHelper.CreateText("Caption", box.transform, caption, captionFont, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, useSerif: true);
                if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(txt, 11.5f, captionFont);
                txt.rectTransform.anchorMin = new Vector2(0.03f, 0.02f);
                txt.rectTransform.anchorMax = new Vector2(0.97f, UIStyleHelper.IsMobile ? 0.34f : 0.29f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var sb = new StringBuilder("<b><color=#E7CA8E>1 → 5 优先顺序结案判定链</color></b>\n");
            string[] labels =
            {
                "优先 1 · 外星人（被监禁）",
                "优先 2 · 感染者（调和失败）",
                "优先 3 · 犯人&共犯（犯人未被监禁）",
                "优先 4 · 学生阵营（调和成功）",
                "优先 5 · 归宅部（其余均未胜）"
            };
            for (int i = 0; i < labels.Length; i++)
            {
                int prio = i + 1;
                if (result.WinningPriority == prio)
                    sb.Append($"<color=#F8C86C><b>★ {labels[i]} [命中]</b></color>   ");
                else
                    sb.Append($"<color=#9C9182>{labels[i]}</color>   ");
                if (i == 2) sb.Append('\n');
            }
            _baseConclusion = sb.ToString();
            _priorityBreakdownText.text = _baseConclusion;

            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            _windowJuice?.PlayPopIn(0.90f);
            _sealJuice?.PlayPopIn(1.55f);
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }
    }
}
