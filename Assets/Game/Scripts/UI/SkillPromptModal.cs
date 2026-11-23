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
    /// 统一承接全部 13 种角色技能的人机交互弹窗（现代圆角黑曜石毛玻璃风格，无生硬方框描边）。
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
            var bgImg = UIStyleHelper.CreatePanel("SkillModalBackdrop", transform, new Color(0.015f, 0.02f, 0.035f, 0.74f), addOutline: false);
            UIStyleHelper.StretchFull(bgImg.rectTransform);
            _backdrop = bgImg.gameObject;

            var card = UIStyleHelper.CreateGlassPanel("ModalWindow", _backdrop.transform, 0.97f).rectTransform;
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(1060f, 576f);

            _titleText = UIStyleHelper.CreateText("Title", card, "技能交互", 28f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true);
            _titleText.rectTransform.anchorMin = new Vector2(0.04f, 0.87f);
            _titleText.rectTransform.anchorMax = new Vector2(0.96f, 0.96f);
            _titleText.rectTransform.offsetMin = Vector2.zero;
            _titleText.rectTransform.offsetMax = Vector2.zero;

            var div = UIStyleHelper.CreateGoldDivider("ModalDiv", card, 0.65f);
            div.rectTransform.anchorMin = new Vector2(0.20f, 0.855f);
            div.rectTransform.anchorMax = new Vector2(0.80f, 0.860f);
            div.rectTransform.offsetMin = Vector2.zero;
            div.rectTransform.offsetMax = Vector2.zero;

            _bodyText = UIStyleHelper.CreateText("Body", card, "", 20f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            _bodyText.rectTransform.anchorMin = new Vector2(0.05f, 0.72f);
            _bodyText.rectTransform.anchorMax = new Vector2(0.95f, 0.845f);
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
                string label = $"{seat.SeatName}\n<size=16><color=#A4AEC0>手牌 {seat.Hand.Count} 张 · 怀疑 {seat.DoubtCards.Count} 张</color></size>";
                var btn = UIStyleHelper.CreateButton($"Target_{pid}", _contentContainer, label, 22f, UIStyleHelper.ButtonNormal, () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    Hide();
                    onChosen?.Invoke(pid);
                });
                btn.GetComponent<RectTransform>().sizeDelta = new Vector2(256f, 136f);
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
                    : "未知暗牌";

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
                "【外星人】被动触发 · 是否伪装犯人？",
                $"{topStudentUserName} 发动了【优等生】正在秘密查凶！\n你当前持有【外星人】（被监禁即可优先 1 获胜），是否假装【犯人】向对方秘密回应？");

            var yesBtn = UIStyleHelper.CreateButton("BluffYes", _contentContainer, "伪装为犯人回应\n<size=16><color=#D5C6E8>吸引众人怀疑并将自己监禁</color></size>", 21f, UIStyleHelper.ButtonAccentViolet, () =>
            {
                AudioManager.EnsureInstance().PlayHeartbeat();
                Hide();
                onChosen?.Invoke(true);
            });
            yesBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(370f, 136f);

            var noBtn = UIStyleHelper.CreateButton("BluffNo", _contentContainer, "保持沉默不回应\n<size=16><color=#A4AEC0>隐藏自己，不暴露外星人迹象</color></size>", 21f, UIStyleHelper.ButtonNormal, () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                Hide();
                onChosen?.Invoke(false);
            });
            noBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(370f, 136f);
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

            AddFooterButton("记住了，关闭查验", UIStyleHelper.ButtonAccentJade, () =>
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
            var cardPanel = UIStyleHelper.CreateRoundedPanel("ModalCard", _contentContainer, new Color(0.10f, 0.12f, 0.17f, 0.94f));
            cardPanel.rectTransform.sizeDelta = new Vector2(158f, 266f);

            var artRt = UIStyleHelper.CreateRect("Art", cardPanel.transform);
            artRt.anchorMin = new Vector2(0.06f, 0.28f);
            artRt.anchorMax = new Vector2(0.94f, 0.94f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            var artImg = artRt.gameObject.AddComponent<Image>();
            artImg.preserveAspect = true;
            artImg.sprite = showFront ? ResourceLoader.LoadCardSprite(cardType) : ResourceLoader.LoadCardBackSprite();
            artImg.raycastTarget = false;

            string caption = showFront
                ? $"<b>{CardSpec.Get(cardType).DisplayName}</b>\n<size=14><color=#B2BCCB>{subtitle}</color></size>"
                : $"<size=14><color=#B2BCCB>{subtitle}</color></size>";

            var txt = UIStyleHelper.CreateText("Caption", cardPanel.transform, caption, 16f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center);
            txt.rectTransform.anchorMin = new Vector2(0.04f, 0.02f);
            txt.rectTransform.anchorMax = new Vector2(0.96f, 0.27f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            if (onClick != null)
            {
                var btn = cardPanel.gameObject.AddComponent<Button>();
                var colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.24f, 1.22f, 1.18f, 1f);
                colors.pressedColor = new Color(0.86f, 0.86f, 0.88f, 1f);
                colors.fadeDuration = 0.12f;
                btn.colors = colors;
                btn.targetGraphic = cardPanel;
                btn.onClick.AddListener(onClick);
            }
        }

        private void AddFooterButton(string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UIStyleHelper.CreatePillButton("FooterBtn", _footerContainer, label, 18f, color, onClick, useGlassStyle: false);
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(248f, 48f);
        }
    }
}
