using System.Text;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 「圣莉莉旧校舍 · 终局结案报告」：
    /// 泛黄档案夹承托四位嫌疑人最终底牌证物、顶部哥特暗红卷轴裁决横幅、右上官方红蜡结案章与红笔 1 → 5 优先顺序判定链。
    /// </summary>
    public class EndgameOverlayController : MonoBehaviour
    {
        private GameObject _root;
        private UIMotionJuice _windowJuice;
        private UIMotionJuice _sealJuice;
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
            var bg = UIStyleHelper.CreatePanel("EndgameBackdrop", transform, new Color(0.03f, 0.022f, 0.018f, 0.84f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            _root = bg.gameObject;

            var win = UIStyleHelper.CreateDossierPage("EndgameWindow", bg.transform, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(1176f, 780f);
            _windowJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _windowJuice.HoverScale = 1f;

            // 顶部哥特暗红卷轴结案裁决横幅
            var ribbon = UIStyleHelper.CreateIcon("VerdictRibbon", win, "ui_ribbon_scroll", preserveAspect: false);
            ribbon.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            ribbon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            ribbon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ribbon.rectTransform.anchoredPosition = new Vector2(0f, -22f);
            ribbon.rectTransform.sizeDelta = new Vector2(680f, 118f);

            _personalBannerText = UIStyleHelper.CreateText("PersonalResult", ribbon.transform, "", 30f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            _personalBannerText.rectTransform.anchorMin = new Vector2(0.14f, 0.16f);
            _personalBannerText.rectTransform.anchorMax = new Vector2(0.86f, 0.84f);
            _personalBannerText.rectTransform.offsetMin = Vector2.zero;
            _personalBannerText.rectTransform.offsetMax = Vector2.zero;

            // 右上红蜡「结案」官方印章（带盖章落点动画）
            var seal = UIStyleHelper.CreateIcon("CaseClosedSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            seal.rectTransform.anchoredPosition = new Vector2(-64f, -64f);
            seal.rectTransform.sizeDelta = new Vector2(92f, 92f);
            _sealJuice = seal.gameObject.AddComponent<UIMotionJuice>();
            _sealJuice.HoverScale = 1f;
            _sealJuice.SetRestTilt(-10f);

            _headlineText = UIStyleHelper.CreateText("Headline", win, "", 21.5f, UIStyleHelper.InkDark, TextAlignmentOptions.Center, bold: true, useSerif: true);
            _headlineText.rectTransform.anchorMin = new Vector2(0.06f, 0.805f);
            _headlineText.rectTransform.anchorMax = new Vector2(0.90f, 0.878f);
            _headlineText.rectTransform.offsetMin = Vector2.zero;
            _headlineText.rectTransform.offsetMax = Vector2.zero;

            var metricsPill = UIStyleHelper.CreateBrassPill("MetricsPill", win, 0.96f);
            metricsPill.rectTransform.anchorMin = new Vector2(0.11f, 0.728f);
            metricsPill.rectTransform.anchorMax = new Vector2(0.89f, 0.790f);
            metricsPill.rectTransform.offsetMin = Vector2.zero;
            metricsPill.rectTransform.offsetMax = Vector2.zero;
            metricsPill.raycastTarget = false;

            _metricsText = UIStyleHelper.CreateText("Metrics", metricsPill.transform, "", 17.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            UIStyleHelper.StretchFull(_metricsText.rectTransform, 18f, 2f);

            var idRow = UIStyleHelper.CreateRect("IdentitiesRow", win);
            idRow.anchorMin = new Vector2(0.04f, 0.315f);
            idRow.anchorMax = new Vector2(0.96f, 0.708f);
            idRow.offsetMin = Vector2.zero;
            idRow.offsetMax = Vector2.zero;
            var hlg = idRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            _identitiesRow = idRow;

            var prioCard = UIStyleHelper.CreateDossierSubcard("PriorityCard", win, new Color(1f, 0.99f, 0.96f, 0.94f));
            prioCard.rectTransform.anchorMin = new Vector2(0.06f, 0.140f);
            prioCard.rectTransform.anchorMax = new Vector2(0.94f, 0.298f);
            prioCard.rectTransform.offsetMin = Vector2.zero;
            prioCard.rectTransform.offsetMax = Vector2.zero;
            prioCard.raycastTarget = false;

            _priorityBreakdownText = UIStyleHelper.CreateText("PriorityBreakdown", prioCard.transform, "", 16.5f, UIStyleHelper.InkMuted, TextAlignmentOptions.Center);
            UIStyleHelper.StretchFull(_priorityBreakdownText.rectTransform, 16f, 8f);

            var btnRow = UIStyleHelper.CreateRect("ButtonsRow", win);
            btnRow.anchorMin = new Vector2(0.20f, 0.032f);
            btnRow.anchorMax = new Vector2(0.80f, 0.122f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var bhlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bhlg.spacing = 32f;
            bhlg.childAlignment = TextAnchor.MiddleCenter;
            bhlg.childControlWidth = false;
            bhlg.childControlHeight = false;

            var replayBtn = UIStyleHelper.CreatePillButton("ReplayBtn", btnRow, "再开一局", 20f, UIStyleHelper.ButtonAccentJade, () => _director?.RestartNewMatch(), useBrassStyle: false);
            replayBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(236f, 50f);

            var menuBtn = UIStyleHelper.CreatePillButton("BackMenuBtn", btnRow, "返回主菜单", 20f, Color.white, () => _director?.ReturnToMainMenu());
            menuBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(236f, 50f);
        }

        public void Show(GameState state, EndgameResult result, TabletopDirector director)
        {
            _director = director;
            bool humanWon = result.IsWinner(0);

            _personalBannerText.text = humanWon ? "◆ 结案 · 你获得了胜利 ◆" : "— 结案 · 本局落败 —";
            _personalBannerText.color = humanWon ? UIStyleHelper.AccentGold : new Color(0.96f, 0.72f, 0.68f, 1f);
            _headlineText.text = $"{result.Headline}   <size=17><color=#5C4B3B>{result.DetailReason}</color></size>";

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
            string presStatus = result.IsPreservationSuccess ? "<color=#6FD48B>调和成功</color>" : "<color=#E86E68>调和失败</color>";
            _metricsText.text = $"中央调和值  <b>{result.PreservationSum} / {result.PreservationThreshold}</b>（{presStatus}）    ·    监禁结果  <b>{prisonStr}</b>";

            UIStyleHelper.ClearChildren(_identitiesRow);
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var cardType = result.FinalIdentities[p];
                var spec = CardSpec.Get(cardType);
                bool isWin = result.IsWinner(p);
                bool isImprisoned = result.IsImprisoned(p);

                Color tint = isWin
                    ? new Color(1.04f, 1.02f, 0.94f, 1f)
                    : new Color(0.95f, 0.93f, 0.89f, 0.94f);
                var box = UIStyleHelper.CreateDossierSubcard($"Identity_{p}", _identitiesRow, tint);
                box.rectTransform.sizeDelta = new Vector2(240f, 276f);

                var artRt = UIStyleHelper.CreateRect("Art", box.transform);
                artRt.anchorMin = new Vector2(0.12f, 0.30f);
                artRt.anchorMax = new Vector2(0.88f, 0.95f);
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
                    winSeal.rectTransform.sizeDelta = new Vector2(44f, 44f);
                }

                string badges = (isWin ? "<color=#94211D>[胜]</color> " : "") + (isImprisoned ? "<color=#24506B>[监禁]</color>" : "");
                string caption = $"<b>{state.Players[p].SeatName}</b> {badges}\n{spec.DisplayName}（优先 {spec.VictoryPriority}）\n<size=13.5><color=#5C4B3B>怀疑值：{result.DoubtSums[p]}</color></size>";
                var txt = UIStyleHelper.CreateText("Caption", box.transform, caption, 15.5f, UIStyleHelper.InkDark, TextAlignmentOptions.Center, useSerif: true);
                txt.rectTransform.anchorMin = new Vector2(0.04f, 0.02f);
                txt.rectTransform.anchorMax = new Vector2(0.96f, 0.29f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            var sb = new StringBuilder("<b><color=#231B16>1 → 5 优先顺序结案判定链</color></b>\n");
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
                    sb.Append($"<color=#94211D><b>★ {labels[i]} [命中]</b></color>   ");
                else
                    sb.Append($"{labels[i]}   ");
                if (i == 2) sb.Append('\n');
            }
            _priorityBreakdownText.text = sb.ToString();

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
