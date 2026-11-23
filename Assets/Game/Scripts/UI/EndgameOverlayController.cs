using System.Text;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 终局揭示总览面板（现代圆角黑曜石毛玻璃风格，全 SimHei 安全字形，零缺失方块）。
    /// </summary>
    public class EndgameOverlayController : MonoBehaviour
    {
        private GameObject _root;
        private TMP_Text _personalBannerText;
        private TMP_Text _headlineText;
        private TMP_Text _metricsText;
        private TMP_Text _priorityBreakdownText;
        private Transform _identitiesRow;
        private TabletopDirector _director;

        private void Awake()
        {
            BuildUI();
            Hide();
        }

        private void BuildUI()
        {
            var bg = UIStyleHelper.CreatePanel("EndgameBackdrop", transform, new Color(0.015f, 0.02f, 0.038f, 0.84f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _root = bg.gameObject;

            var win = UIStyleHelper.CreateGlassPanel("EndgameWindow", bg.transform, 0.97f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1140f, 756f);

            _personalBannerText = UIStyleHelper.CreateText("PersonalResult", win, "", 36f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _personalBannerText.rectTransform.anchorMin = new Vector2(0.04f, 0.875f);
            _personalBannerText.rectTransform.anchorMax = new Vector2(0.96f, 0.965f);
            _personalBannerText.rectTransform.offsetMin = Vector2.zero;
            _personalBannerText.rectTransform.offsetMax = Vector2.zero;

            var div = UIStyleHelper.CreateGoldDivider("EndDiv", win, 0.72f);
            div.rectTransform.anchorMin = new Vector2(0.22f, 0.862f);
            div.rectTransform.anchorMax = new Vector2(0.78f, 0.868f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            _headlineText = UIStyleHelper.CreateText("Headline", win, "", 22f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true);
            _headlineText.rectTransform.anchorMin = new Vector2(0.04f, 0.785f);
            _headlineText.rectTransform.anchorMax = new Vector2(0.96f, 0.858f);
            _headlineText.rectTransform.offsetMin = Vector2.zero;
            _headlineText.rectTransform.offsetMax = Vector2.zero;

            var metricsPill = UIStyleHelper.CreatePill("MetricsPill", win, 0.92f);
            metricsPill.rectTransform.anchorMin = new Vector2(0.12f, 0.715f);
            metricsPill.rectTransform.anchorMax = new Vector2(0.88f, 0.775f);
            metricsPill.rectTransform.offsetMin = Vector2.zero;
            metricsPill.rectTransform.offsetMax = Vector2.zero;
            metricsPill.raycastTarget = false;

            _metricsText = UIStyleHelper.CreateText("Metrics", metricsPill.transform, "", 18f, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center);
            UIStyleHelper.StretchFull(_metricsText.rectTransform, 18f, 2f);

            var idRow = UIStyleHelper.CreateRect("IdentitiesRow", win);
            idRow.anchorMin = new Vector2(0.04f, 0.32f);
            idRow.anchorMax = new Vector2(0.96f, 0.695f);
            idRow.offsetMin = Vector2.zero;
            idRow.offsetMax = Vector2.zero;
            var hlg = idRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            _identitiesRow = idRow;

            var prioCard = UIStyleHelper.CreateRoundedPanel("PriorityCard", win, new Color(0.085f, 0.102f, 0.145f, 0.82f));
            prioCard.rectTransform.anchorMin = new Vector2(0.06f, 0.145f);
            prioCard.rectTransform.anchorMax = new Vector2(0.94f, 0.300f);
            prioCard.rectTransform.offsetMin = Vector2.zero;
            prioCard.rectTransform.offsetMax = Vector2.zero;
            prioCard.raycastTarget = false;

            _priorityBreakdownText = UIStyleHelper.CreateText("PriorityBreakdown", prioCard.transform, "", 17f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center);
            UIStyleHelper.StretchFull(_priorityBreakdownText.rectTransform, 16f, 8f);

            var btnRow = UIStyleHelper.CreateRect("ButtonsRow", win);
            btnRow.anchorMin = new Vector2(0.20f, 0.035f);
            btnRow.anchorMax = new Vector2(0.80f, 0.125f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var bhlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bhlg.spacing = 32f;
            bhlg.childAlignment = TextAnchor.MiddleCenter;
            bhlg.childControlWidth = false;
            bhlg.childControlHeight = false;

            var replayBtn = UIStyleHelper.CreatePillButton("ReplayBtn", btnRow, "再来一局", 21f, UIStyleHelper.ButtonAccentJade, () => _director?.RestartNewMatch(), useGlassStyle: false);
            replayBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(236f, 50f);

            var menuBtn = UIStyleHelper.CreatePillButton("BackMenuBtn", btnRow, "返回主菜单", 21f, new Color(1f, 1f, 1f, 0.94f), () => _director?.ReturnToMainMenu());
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(236f, 50f);
        }

        public void Show(GameState state, EndgameResult result, TabletopDirector director)
        {
            _director = director;
            bool humanWon = result.IsWinner(0);

            // 使用 SimHei 完整支持的 ◆ / — 符号（杜绝 ✦ 缺失方框）
            _personalBannerText.text = humanWon ? "◆ 你获得了胜利 ◆" : "— 本局落败 —";
            _personalBannerText.color = humanWon ? UIStyleHelper.AccentGold : UIStyleHelper.AccentCrimson;
            _headlineText.text = $"{result.Headline}   <size=18><color=#C8C2B6>{result.DetailReason}</color></size>";

            string prisonStr = result.ImprisonedPlayerId >= 0
                ? $"{state.Players[result.ImprisonedPlayerId].SeatName}（怀疑 {result.DoubtSums[result.ImprisonedPlayerId]} 点）"
                : "无人被监禁";
            string presStatus = result.IsPreservationSuccess ? "<color=#57BE8E>调和成功</color>" : "<color=#D65B5E>调和失败</color>";
            _metricsText.text = $"中央调和值  <b>{result.PreservationSum} / {result.PreservationThreshold}</b>（{presStatus}）    ·    监禁结果  <b>{prisonStr}</b>";

            UIStyleHelper.ClearChildren(_identitiesRow);
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var cardType = result.FinalIdentities[p];
                var spec = CardSpec.Get(cardType);
                bool isWin = result.IsWinner(p);
                bool isImprisoned = result.ImprisonedPlayerId == p;

                Color bgCol = isWin
                    ? new Color(0.145f, 0.185f, 0.145f, 0.96f)
                    : new Color(0.092f, 0.112f, 0.158f, 0.92f);
                var box = UIStyleHelper.CreateRoundedPanel($"Identity_{p}", _identitiesRow, bgCol);
                box.rectTransform.sizeDelta = new Vector2(234f, 266f);

                if (isWin || isImprisoned)
                {
                    var topBar = UIStyleHelper.CreateTintedPill("TopFlag", box.transform, isWin ? UIStyleHelper.AccentGold : UIStyleHelper.AccentCrimson);
                    topBar.rectTransform.anchorMin = new Vector2(0.22f, 1f);
                    topBar.rectTransform.anchorMax = new Vector2(0.78f, 1f);
                    topBar.rectTransform.pivot = new Vector2(0.5f, 1f);
                    topBar.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                    topBar.rectTransform.sizeDelta = new Vector2(0f, 3.5f);
                }

                var artRt = UIStyleHelper.CreateRect("Art", box.transform);
                artRt.anchorMin = new Vector2(0.14f, 0.34f);
                artRt.anchorMax = new Vector2(0.86f, 0.93f);
                artRt.offsetMin = Vector2.zero;
                artRt.offsetMax = Vector2.zero;
                var art = artRt.gameObject.AddComponent<Image>();
                art.preserveAspect = true;
                art.sprite = ResourceLoader.LoadCardSprite(cardType);
                art.raycastTarget = false;

                string badges = (isWin ? "<color=#DFC086>[胜]</color> " : "") + (isImprisoned ? "<color=#D65B5E>[监禁]</color>" : "");
                string caption = $"<b>{state.Players[p].SeatName}</b> {badges}\n{spec.DisplayName}（优先 {spec.VictoryPriority}）\n<size=14><color=#9AA6BA>怀疑值：{result.DoubtSums[p]}</color></size>";
                var txt = UIStyleHelper.CreateText("Caption", box.transform, caption, 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
                txt.rectTransform.anchorMin = new Vector2(0.04f, 0.02f);
                txt.rectTransform.anchorMax = new Vector2(0.96f, 0.33f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var sb = new StringBuilder("<b>1 → 5 优先顺序判定链</b>\n");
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
                    sb.Append($"<color=#DFC086><b>★ {labels[i]} [命中]</b></color>   ");
                else
                    sb.Append($"{labels[i]}   ");
                if (i == 2) sb.Append('\n');
            }
            _priorityBreakdownText.text = sb.ToString();

            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }
    }
}
