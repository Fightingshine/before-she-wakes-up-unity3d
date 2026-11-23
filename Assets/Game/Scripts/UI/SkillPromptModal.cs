using System;
using System.Collections.Generic;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 统一承接全部 13 种角色技能的人机交互弹窗（选目标玩家、选己方手牌、选场上/调和区牌、外星人伪装选择、秘密查验揭示）。
    /// </summary>
    public class SkillPromptModal : MonoBehaviour
    {
        private GameObject _backdrop;
        private TMP_Text _titleText;
        private TMP_Text _bodyText;
        private Transform _contentContainer;
        private Transform _footerContainer;

        private void Awake()
        {
            BuildModalUI();
            Hide();
        }

        private void BuildModalUI()
        {
            var bgImg = UIStyleHelper.CreatePanel("SkillModalBackdrop", transform, new Color(0.01f, 0.02f, 0.04f, 0.72f), addOutline: false);
            UIStyleHelper.StretchFull(bgImg.rectTransform);
            _backdrop = bgImg.gameObject;

            var card = UIStyleHelper.CreatePanel("ModalWindow", _backdrop.transform, UIStyleHelper.PanelBg, addOutline: true).rectTransform;
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(1060f, 580f);

            _titleText = UIStyleHelper.CreateText("Title", card, "技能交互", 30f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _titleText.rectTransform.anchorMin = new Vector2(0.04f, 0.86f);
            _titleText.rectTransform.anchorMax = new Vector2(0.96f, 0.96f);
            _titleText.rectTransform.offsetMin = Vector2.zero;
            _titleText.rectTransform.offsetMax = Vector2.zero;

            _bodyText = UIStyleHelper.CreateText("Body", card, "", 22f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            _bodyText.rectTransform.anchorMin = new Vector2(0.05f, 0.72f);
            _bodyText.rectTransform.anchorMax = new Vector2(0.95f, 0.85f);
            _bodyText.rectTransform.offsetMin = Vector2.zero;
            _bodyText.rectTransform.offsetMax = Vector2.zero;

            var contentRt = UIStyleHelper.CreateRect("ContentRow", card);
            contentRt.anchorMin = new Vector2(0.04f, 0.18f);
            contentRt.anchorMax = new Vector2(0.96f, 0.70f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            var hlg = contentRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            _contentContainer = contentRt;

            var footerRt = UIStyleHelper.CreateRect("FooterRow", card);
            footerRt.anchorMin = new Vector2(0.10f, 0.04f);
            footerRt.anchorMax = new Vector2(0.90f, 0.15f);
            footerRt.offsetMin = Vector2.zero;
            footerRt.offsetMax = Vector2.zero;
            var fhlg = footerRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            fhlg.spacing = 24f;
            fhlg.childAlignment = TextAnchor.MiddleCenter;
            fhlg.childControlWidth = false;
            fhlg.childControlHeight = false;
            _footerContainer = footerRt;
        }

        public void Hide()
        {
            if (_backdrop != null) _backdrop.SetActive(false);
        }

        public void ShowSelectTarget(GameState state, string prompt, List<int> candidates, Action<int> onChosen)
        {
            Prepare("选择目标玩家", prompt);

            for (int i = 0; i < candidates.Count; i++)
            {
                int pid = candidates[i];
                var seat = state.Players[pid];
                string label = $"{seat.SeatName}\n<size=17><color=#B2B8C6>手牌 {seat.Hand.Count} 张 · 怀疑 {seat.DoubtCards.Count} 张</color></size>";
                var btn = UIStyleHelper.CreateButton($"Target_{pid}", _contentContainer, label, 24f, UIStyleHelper.ButtonNormal, () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    Hide();
                    onChosen?.Invoke(pid);
                });
                btn.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 150f);
            }
        }

        public void ShowSelectHandCard(
            GameState state,
            int playerId,
            string prompt,
            List<int> candidateCardIds,
            bool allowSkip,
            Action<int> onChosen)
        {
            Prepare("选择 1 张手牌", prompt);

            for (int i = 0; i < candidateCardIds.Count; i++)
            {
                int cid = candidateCardIds[i];
                var card = state.Players[playerId].FindHandCard(cid);
                if (card == null) continue;

                CreateVisualCardButton(
                    card.Type,
                    showFront: true,
                    subtitle: $"点数 {card.Value}",
                    onClick: () =>
                    {
                        AudioManager.EnsureInstance().PlayUiClick();
                        Hide();
                        onChosen?.Invoke(cid);
                    });
            }

            if (allowSkip)
            {
                AddFooterButton("放弃 / 跳过", UIStyleHelper.ButtonNormal, () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    Hide();
                    onChosen?.Invoke(-1);
                });
            }
        }

        public void ShowSelectZoneCard(
            GameState state,
            ZonePickContext context,
            bool allowSkip,
            Action<int> onChosen)
        {
            string title = context.Kind == ZonePickKind.PreservationSlot
                ? "选择调和区卡牌"
                : (context.Kind == ZonePickKind.AnyDoubtCard ? "选择要转移的怀疑牌" : "选择要拾取的正面牌");

            Prepare(title, context.Prompt);

            int maxShow = Mathf.Min(context.Options.Count, 6);
            for (int i = 0; i < maxShow; i++)
            {
                var opt = context.Options[i];
                int cid = opt.CardInstanceId;
                bool showArt = opt.IsFaceUp || opt.KnownTypeForViewer.HasValue;
                CardType displayType = opt.KnownTypeForViewer ?? CardType.HomeGoer;

                string ownerLabel = opt.OwnerPlayerId >= 0
                    ? $"{state.Players[opt.OwnerPlayerId].SeatName} · 第{opt.SlotIndex + 1}张"
                    : $"调和区 · 第{opt.SlotIndex + 1}张";
                string knownTag = opt.KnownTypeForViewer.HasValue
                    ? $"{CardSpec.Get(opt.KnownTypeForViewer.Value).DisplayName}({CardSpec.Get(opt.KnownTypeForViewer.Value).Value})"
                    : "未知暗牌 (?)";

                CreateVisualCardButton(
                    displayType,
                    showFront: showArt,
                    subtitle: $"{ownerLabel}\n{knownTag}",
                    onClick: () =>
                    {
                        AudioManager.EnsureInstance().PlayUiClick();
                        Hide();
                        onChosen?.Invoke(cid);
                    });
            }

            if (allowSkip)
            {
                AddFooterButton("放弃 / 跳过", UIStyleHelper.ButtonNormal, () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    Hide();
                    onChosen?.Invoke(-1);
                });
            }
        }

        public void ShowAlienBluffPrompt(string topStudentUserName, Action<bool> onChosen)
        {
            Prepare(
                "【外星人】被动触发：是否伪装犯人？",
                $"{topStudentUserName} 发动了【优等生】正在秘密查凶！\n你当前持有【外星人】（被监禁即可优先 1 获胜），是否假装【犯人】向对方秘密回应？");

            var yesBtn = UIStyleHelper.CreateButton("BluffYes", _contentContainer, "伪装为犯人回应！\n<size=17>吸引众人怀疑并将自己监禁</size>", 22f, new Color(0.45f, 0.20f, 0.56f, 0.96f), () =>
            {
                AudioManager.EnsureInstance().PlayHeartbeat();
                Hide();
                onChosen?.Invoke(true);
            });
            yesBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(380f, 150f);

            var noBtn = UIStyleHelper.CreateButton("BluffNo", _contentContainer, "保持沉默不回应\n<size=17>隐藏自己，不暴露外星人迹象</size>", 22f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                Hide();
                onChosen?.Invoke(false);
            });
            noBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(380f, 150f);
        }

        public void ShowPrivateReveal(PrivateRevealInfo info, Action onAcknowledged)
        {
            Prepare(info.Title, info.Body);

            if (info.RevealedCards != null && info.RevealedCards.Count > 0)
            {
                int count = Mathf.Min(info.RevealedCards.Count, 6);
                for (int i = 0; i < count; i++)
                {
                    var card = info.RevealedCards[i];
                    CreateVisualCardButton(card.Type, showFront: true, subtitle: $"点数 {card.Value} · P{card.VictoryPriority}", onClick: null);
                }
            }

            AddFooterButton("记住了，关闭查验", UIStyleHelper.AccentGold * new Color(0.62f, 0.55f, 0.42f, 1f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                Hide();
                onAcknowledged?.Invoke();
            });
        }

        private void Prepare(string title, string body)
        {
            UIStyleHelper.ClearChildren(_contentContainer);
            UIStyleHelper.ClearChildren(_footerContainer);
            _titleText.text = title;
            _bodyText.text = body;
            _backdrop.SetActive(true);
            _backdrop.transform.SetAsLastSibling();
        }

        private void CreateVisualCardButton(CardType cardType, bool showFront, string subtitle, UnityEngine.Events.UnityAction onClick)
        {
            var cardPanel = UIStyleHelper.CreatePanel("ModalCard", _contentContainer, UIStyleHelper.CardBg, addOutline: true);
            cardPanel.rectTransform.sizeDelta = new Vector2(156f, 268f);

            var artRt = UIStyleHelper.CreateRect("Art", cardPanel.transform);
            artRt.anchorMin = new Vector2(0.06f, 0.28f);
            artRt.anchorMax = new Vector2(0.94f, 0.94f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            var artImg = artRt.gameObject.AddComponent<Image>();
            artImg.preserveAspect = true;
            artImg.sprite = showFront ? ResourceLoader.LoadCardSprite(cardType) : ResourceLoader.LoadCardBackSprite();

            string caption = showFront
                ? $"<b>{CardSpec.Get(cardType).DisplayName}</b>\n<size=14>{subtitle}</size>"
                : $"<size=14>{subtitle}</size>";

            var txt = UIStyleHelper.CreateText("Caption", cardPanel.transform, caption, 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            txt.rectTransform.anchorMin = new Vector2(0.04f, 0.02f);
            txt.rectTransform.anchorMax = new Vector2(0.96f, 0.27f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            if (onClick != null)
            {
                var btn = cardPanel.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardPanel;
                btn.onClick.AddListener(onClick);
            }
        }

        private void AddFooterButton(string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UIStyleHelper.CreateButton("FooterBtn", _footerContainer, label, 22f, color, onClick);
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(280f, 56f);
        }
    }
}
