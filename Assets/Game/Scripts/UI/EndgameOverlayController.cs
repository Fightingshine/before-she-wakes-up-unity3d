using System.Text;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 终局揭示总览面板：清晰呈现调和结果、怀疑监禁结果、4 人最终底牌与 1→5 优先级判定高亮，提供重玩/回主菜单闭环。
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
            var bg = UIStyleHelper.CreatePanel("EndgameBackdrop", transform, new Color(0.01f, 0.02f, 0.05f, 0.84f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _root = bg.gameObject;

            var win = UIStyleHelper.CreatePanel("EndgameWindow", bg.transform, UIStyleHelper.PanelBg, addOutline: true).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1160f, 760f);

            _personalBannerText = UIStyleHelper.CreateText("PersonalResult", win, "", 38f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _personalBannerText.rectTransform.anchorMin = new Vector2(0.04f, 0.87f);
            _personalBannerText.rectTransform.anchorMax = new Vector2(0.96f, 0.97f);
            _personalBannerText.rectTransform.offsetMin = Vector2.zero;
            _personalBannerText.rectTransform.offsetMax = Vector2.zero;

            _headlineText = UIStyleHelper.CreateText("Headline", win, "", 24f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true);
            _headlineText.rectTransform.anchorMin = new Vector2(0.04f, 0.79f);
            _headlineText.rectTransform.anchorMax = new Vector2(0.96f, 0.87f);
            _headlineText.rectTransform.offsetMin = Vector2.zero;
            _headlineText.rectTransform.offsetMax = Vector2.zero;

            _metricsText = UIStyleHelper.CreateText("Metrics", win, "", 20f, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center);
            _metricsText.rectTransform.anchorMin = new Vector2(0.04f, 0.71f);
            _metricsText.rectTransform.anchorMax = new Vector2(0.96f, 0.79f);
            _metricsText.rectTransform.offsetMin = Vector2.zero;
            _metricsText.rectTransform.offsetMax = Vector2.zero;

            var idRow = UIStyleHelper.CreateRect("IdentitiesRow", win);
            idRow.anchorMin = new Vector2(0.04f, 0.33f);
            idRow.anchorMax = new Vector2(0.96f, 0.70f);
            idRow.offsetMin = Vector2.zero;
            idRow.offsetMax = Vector2.zero;
            var hlg = idRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 22f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            _identitiesRow = idRow;

            _priorityBreakdownText = UIStyleHelper.CreateText("PriorityBreakdown", win, "", 18f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center);
            _priorityBreakdownText.rectTransform.anchorMin = new Vector2(0.05f, 0.14f);
            _priorityBreakdownText.rectTransform.anchorMax = new Vector2(0.95f, 0.31f);
            _priorityBreakdownText.rectTransform.offsetMin = Vector2.zero;
            _priorityBreakdownText.rectTransform.offsetMax = Vector2.zero;

            var btnRow = UIStyleHelper.CreateRect("ButtonsRow", win);
            btnRow.anchorMin = new Vector2(0.20f, 0.03f);
            btnRow.anchorMax = new Vector2(0.80f, 0.13f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var bhlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bhlg.spacing = 36f;
            bhlg.childAlignment = TextAnchor.MiddleCenter;
            bhlg.childControlWidth = false;
            bhlg.childControlHeight = false;

            var replayBtn = UIStyleHelper.CreateButton("ReplayBtn", btnRow, "再来一局", 24f, new Color(0.18f, 0.44f, 0.34f, 0.96f), () => _director?.RestartNewMatch());
            replayBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 58f);

            var menuBtn = UIStyleHelper.CreateButton("BackMenuBtn", btnRow, "返回主菜单", 24f, UIStyleHelper.ButtonNormal, () => _director?.ReturnToMainMenu());
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 58f);
        }

        public void Show(GameState state, EndgameResult result, TabletopDirector director)
        {
            _director = director;
            bool humanWon = result.IsWinner(0);

            _personalBannerText.text = humanWon ? "✦ 你获得了胜利 ✦" : "— 本局落败 —";
            _personalBannerText.color = humanWon ? UIStyleHelper.AccentGold : UIStyleHelper.AccentCrimson;
            _headlineText.text = $"{result.Headline}   <size=19><color=#D9D2C5>{result.DetailReason}</color></size>";

            string prisonStr = result.ImprisonedPlayerId >= 0
                ? $"{state.Players[result.ImprisonedPlayerId].SeatName}（怀疑 {result.DoubtSums[result.ImprisonedPlayerId]} 点）"
                : "无人被监禁（平票或无正怀疑值）";
            string presStatus = result.IsPreservationSuccess ? "<color=#4AD991>调和成功</color>" : "<color=#E65C63>调和失败</color>";
            _metricsText.text = $"中央调和值：<b>{result.PreservationSum} / {result.PreservationThreshold}</b>（{presStatus}）    |    监禁结果：<b>{prisonStr}</b>";

            UIStyleHelper.ClearChildren(_identitiesRow);
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var cardType = result.FinalIdentities[p];
                var spec = CardSpec.Get(cardType);
                bool isWin = result.IsWinner(p);
                bool isImprisoned = result.ImprisonedPlayerId == p;

                Color bgCol = isWin ? new Color(0.20f, 0.25f, 0.17f, 0.98f) : UIStyleHelper.CardBg;
                var box = UIStyleHelper.CreatePanel($"Identity_{p}", _identitiesRow, bgCol, addOutline: true);
                box.rectTransform.sizeDelta = new Vector2(236f, 270f);

                var artRt = UIStyleHelper.CreateRect("Art", box.transform);
                artRt.anchorMin = new Vector2(0.14f, 0.34f);
                artRt.anchorMax = new Vector2(0.86f, 0.94f);
                artRt.offsetMin = Vector2.zero;
                artRt.offsetMax = Vector2.zero;
                var art = artRt.gameObject.AddComponent<Image>();
                art.preserveAspect = true;
                art.sprite = ResourceLoader.LoadCardSprite(cardType);

                string badges = (isWin ? "<color=#F2C96B>[胜]</color> " : "") + (isImprisoned ? "<color=#E65C63>[监禁]</color>" : "");
                string caption = $"<b>{state.Players[p].SeatName}</b> {badges}\n{spec.DisplayName}（优先 {spec.VictoryPriority}）\n<size=15><color=#9AA5B8>怀疑值：{result.DoubtSums[p]}</color></size>";
                var txt = UIStyleHelper.CreateText("Caption", box.transform, caption, 17f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
                txt.rectTransform.anchorMin = new Vector2(0.03f, 0.02f);
                txt.rectTransform.anchorMax = new Vector2(0.97f, 0.33f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var sb = new StringBuilder("<b>1 → 5 优先顺序判定链：</b>\n");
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
                    sb.Append($"<color=#F2C96B><b>★ {labels[i]} [命中]</b></color>   ");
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
