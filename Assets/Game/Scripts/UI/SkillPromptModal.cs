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
    /// 统一承接全部 13 种角色技能的人机交互弹窗（杀戮尖塔2 × 邪恶铭刻 × 炉石暗夜雕金卡牌风格）：
    /// - 按内容动态紧凑定宽定高，彻底消除大面积空白
    /// - 顶部采用生图雕刻书法艺术字横幅（秘密查凶 / 机密查验 / 抉择手牌 / 暗影伪装），融入暗夜黑曜石黄铜台框
    /// - 优等生查凶展示 3 位同学可视化回应状态铭板（猩红「秘密回应」/ 沉夜「闭目沉默」），一眼读懂全场
    /// </summary>
    public class SkillPromptModal : MonoBehaviour
    {
        private static readonly string[] DefaultSeatNames = { "你", "林浅", "苏砚", "夏弥" };

        private GameObject _backdrop;
        private RectTransform _windowRect;
        private UIMotionJuice _windowJuice;
        private Image _artTitleImg;
        private TMP_Text _fallbackTitleText;
        private TMP_Text _bodyText;
        private RectTransform _trayRect;
        private Transform _contentContainer;
        private TMP_Text _hintStripText;
        private RectTransform _footerRect;
        private Transform _footerContainer;

        private void Awake()
        {
            BuildModalUI();
            Hide();
        }

        private void BuildModalUI()
        {
            // 暗夜聚焦暗幕（与旧校舍烛光色调统一，聚焦视线而不割裂 3D 氛围）
            var bgImg = UIStyleHelper.CreatePanel("SkillModalBackdrop", transform, new Color(0.025f, 0.018f, 0.015f, 0.78f), addOutline: false);
            UIStyleHelper.StretchFull(bgImg.rectTransform);
            _backdrop = bgImg.gameObject;

            var winImg = UIStyleHelper.CreateObsidianModal("ModalWindow", _backdrop.transform, 0.99f);
            _windowRect = winImg.rectTransform;
            _windowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _windowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _windowRect.pivot = new Vector2(0.5f, 0.5f);
            _windowRect.sizeDelta = new Vector2(820f, 440f);
            _windowJuice = _windowRect.gameObject.AddComponent<UIMotionJuice>();
            _windowJuice.HoverScale = 1f;

            // 顶部破框悬浮的生图金属雕刻书法艺术字（参考杀戮尖塔2 / 炉石标题压框结构）
            _artTitleImg = UIStyleHelper.CreateArtTitleBanner("ArtTitleBanner", _windowRect, "ui_arttitle_secret_inspect");
            var artRt = _artTitleImg.rectTransform;
            artRt.anchorMin = new Vector2(0.5f, 1f);
            artRt.anchorMax = new Vector2(0.5f, 1f);
            artRt.pivot = new Vector2(0.5f, 0.5f);
            artRt.anchoredPosition = new Vector2(0f, 6f);
            artRt.sizeDelta = new Vector2(UIStyleHelper.Pick(360f, 320f, 340f), UIStyleHelper.Pick(168f, 144f, 156f));

            // 兜底标题（仅当艺术字贴图缺失时显示）
            _fallbackTitleText = UIStyleHelper.CreateText("FallbackTitle", _windowRect, "", 26f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            _fallbackTitleText.rectTransform.anchorMin = new Vector2(0.08f, 1f);
            _fallbackTitleText.rectTransform.anchorMax = new Vector2(0.92f, 1f);
            _fallbackTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _fallbackTitleText.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            _fallbackTitleText.rectTransform.sizeDelta = new Vector2(0f, UIStyleHelper.Pick(40f, 54f, 46f));
            _fallbackTitleText.gameObject.SetActive(false);

            // 精致复古古铜分割线（位于艺术字下方）
            var divider = UIStyleHelper.CreateGoldDivider("HeaderDivider", _windowRect, 0.72f);
            divider.rectTransform.anchorMin = new Vector2(0.12f, 1f);
            divider.rectTransform.anchorMax = new Vector2(0.88f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            divider.rectTransform.anchoredPosition = new Vector2(0f, UIStyleHelper.Pick(-66f, -62f, -64f));
            divider.rectTransform.sizeDelta = new Vector2(0f, 6f);

            // 精炼氛围引导文案（紧贴分割线下方，高对比暖象牙字带深墨微阴影）
            _bodyText = UIStyleHelper.CreateText("Body", _windowRect, "", 17.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: false, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_bodyText, 13.5f, 17.5f);
            _bodyText.rectTransform.anchorMin = new Vector2(0.05f, 1f);
            _bodyText.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            _bodyText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _bodyText.rectTransform.anchoredPosition = new Vector2(0f, UIStyleHelper.Pick(-76f, -72f, -74f));
            _bodyText.rectTransform.sizeDelta = new Vector2(0f, UIStyleHelper.Pick(46f, 66f, 56f));

            // 嵌入式暗夜天鹅绒牌槽托盘（紧包卡牌或嫌疑人状态板，彻底杜绝大空白）
            var trayImg = UIStyleHelper.CreateVelvetTray("ContentTray", _windowRect, 0.96f);
            trayImg.raycastTarget = false;
            _trayRect = trayImg.rectTransform;
            _trayRect.anchorMin = new Vector2(0f, 0f);
            _trayRect.anchorMax = new Vector2(1f, 1f);
            _trayRect.offsetMin = new Vector2(36f, UIStyleHelper.Pick(92f, 114f, 102f));
            _trayRect.offsetMax = new Vector2(-36f, UIStyleHelper.Pick(-128f, -144f, -136f));

            var contentRt = UIStyleHelper.CreateRect("ContentContainer", _trayRect);
            UIStyleHelper.StretchFull(contentRt, 16f, 12f);
            _contentContainer = contentRt;

            // 托盘下方细语推论提示行（无额外提示时自动隐藏）
            _hintStripText = UIStyleHelper.CreateText("HintStrip", _windowRect, "", 14.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: false, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_hintStripText, 12f, 14.5f);
            _hintStripText.rectTransform.anchorMin = new Vector2(0.05f, 0f);
            _hintStripText.rectTransform.anchorMax = new Vector2(0.95f, 0f);
            _hintStripText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hintStripText.rectTransform.anchoredPosition = new Vector2(0f, UIStyleHelper.Pick(84f, 104f, 94f));
            _hintStripText.rectTransform.sizeDelta = new Vector2(0f, UIStyleHelper.Pick(26f, 40f, 32f));
            _hintStripText.gameObject.SetActive(false);

            // 底部厚重金属雕边确认/跳过按钮行
            _footerRect = UIStyleHelper.CreateRect("FooterRow", _windowRect);
            _footerRect.anchorMin = new Vector2(0.08f, 0f);
            _footerRect.anchorMax = new Vector2(0.92f, 0f);
            _footerRect.pivot = new Vector2(0.5f, 0f);
            _footerRect.anchoredPosition = new Vector2(0f, UIStyleHelper.Pick(32f, 28f, 30f));
            _footerRect.sizeDelta = new Vector2(0f, UIStyleHelper.Pick(52f, 68f, 60f));
            var fhlg = _footerRect.gameObject.AddComponent<HorizontalLayoutGroup>();
            fhlg.spacing = 24f;
            fhlg.childAlignment = TextAnchor.MiddleCenter;
            fhlg.childControlWidth = false;
            fhlg.childControlHeight = false;
            _footerContainer = _footerRect;
        }

        public void Hide()
        {
            if (_backdrop != null) _backdrop.SetActive(false);
        }

        public void ShowSelectTarget(GameState state, string prompt, List<int> candidates, Action<int> onChosen)
        {
            int count = candidates != null ? candidates.Count : 0;
            float btnW = UIStyleHelper.Pick(
                count <= 3 ? 204f : (count == 4 ? 184f : 162f),
                count <= 3 ? 290f : (count == 4 ? 260f : 226f));
            float btnH = UIStyleHelper.Pick(128f, 180f, 154f);
            float spacing = count <= 3 ? 18f : 14f;
            float modalW = Mathf.Clamp(count * (btnW + spacing) + 132f, UIStyleHelper.Pick(560f, 760f), UIStyleHelper.Pick(1140f, 1600f));
            Prepare("ui_arttitle_secret_inspect", "指定调查对象", prompt, modalW, UIStyleHelper.Pick(344f, 464f, 404f), showFooter: false, hintText: null);
            ConfigureHorizontalLayout(spacing: spacing);

            for (int i = 0; i < count; i++)
            {
                int pid = candidates[i];
                var seat = state.Players[pid];
                string label = $"<b>{seat.SeatName}</b>\n<size=14><color=#CFC1A9>手牌 {seat.Hand.Count} 张 · 怀疑 {seat.DoubtCards.Count} 张</color></size>";
                var btn = UIStyleHelper.CreateButton($"Target_{pid}", _contentContainer, label, count >= 5 ? 18.5f : 21f, new Color(0.28f, 0.22f, 0.18f, 0.98f), () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    Hide();
                    onChosen?.Invoke(pid);
                });
                btn.GetComponent<RectTransform>().sizeDelta = new Vector2(btnW, btnH);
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
            var validCards = new List<CardInstance>();
            if (candidateCardIds != null)
            {
                for (int i = 0; i < candidateCardIds.Count; i++)
                {
                    var card = state.Players[playerId].FindHandCard(candidateCardIds[i]);
                    if (card != null) validCards.Add(card);
                }
            }

            ConfigureCardModalLayout("ui_arttitle_select_card", "选择 1 张手牌", prompt, validCards.Count, allowSkip, hintText: null, out float cardW, out float cardH);

            for (int i = 0; i < validCards.Count; i++)
            {
                var card = validCards[i];
                int cid = card.InstanceId;
                float tilt = validCards.Count > 1 ? Mathf.Lerp(-1.6f, 1.6f, i / (float)(validCards.Count - 1)) : 0f;
                CreateVisualCardButton(
                    card.Type,
                    showFront: true,
                    subtitle: $"手掌 {card.Value} · 优先 {card.VictoryPriority}",
                    cardW: cardW,
                    cardH: cardH,
                    restTilt: tilt,
                    onClick: () =>
                    {
                        AudioManager.EnsureInstance().PlayUiClick();
                        Hide();
                        onChosen?.Invoke(cid);
                    });
            }

            if (allowSkip)
            {
                AddFooterButton("放弃 / 跳过本次交换", new Color(0.30f, 0.24f, 0.20f, 0.98f), () =>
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
            string fallbackTitle = context.Kind == ZonePickKind.PreservationSlot
                ? "选择调和区卡牌"
                : (context.Kind == ZonePickKind.AnyDoubtCard ? "选择要转移的怀疑牌" : "选择要拾取的正面牌");

            int count = context.Options != null ? context.Options.Count : 0;
            ConfigureCardModalLayout("ui_arttitle_select_card", fallbackTitle, context.Prompt, count, allowSkip, hintText: null, out float cardW, out float cardH);

            for (int i = 0; i < count; i++)
            {
                var opt = context.Options[i];
                int cid = opt.CardInstanceId;
                bool showArt = opt.IsFaceUp || opt.KnownTypeForViewer.HasValue;
                CardType displayType = opt.KnownTypeForViewer ?? CardType.HomeGoer;

                string ownerLabel = opt.OwnerPlayerId >= 0
                    ? $"{state.Players[opt.OwnerPlayerId].SeatName} · 第{opt.SlotIndex + 1}张"
                    : $"调和区 · 第{opt.SlotIndex + 1}张";
                string knownTag = opt.KnownTypeForViewer.HasValue
                    ? $"<color=#E6C98B>{CardSpec.Get(opt.KnownTypeForViewer.Value).DisplayName} ({CardSpec.Get(opt.KnownTypeForViewer.Value).Value})</color>"
                    : "<color=#A99B88>未知暗牌</color>";

                float tilt = count > 1 && count <= 6 ? Mathf.Lerp(-1.4f, 1.4f, i / (float)(count - 1)) : 0f;
                CreateVisualCardButton(
                    displayType,
                    showFront: showArt,
                    subtitle: $"{ownerLabel}\n{knownTag}",
                    cardW: cardW,
                    cardH: cardH,
                    restTilt: tilt,
                    onClick: () =>
                    {
                        AudioManager.EnsureInstance().PlayUiClick();
                        Hide();
                        onChosen?.Invoke(cid);
                    });
            }

            if (allowSkip)
            {
                AddFooterButton("放弃 / 跳过", new Color(0.30f, 0.24f, 0.20f, 0.98f), () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    Hide();
                    onChosen?.Invoke(-1);
                });
            }
        }

        public void ShowAlienBluffPrompt(string topStudentUserName, Action<bool> onChosen)
        {
            string prompt = $"{topStudentUserName} 发动了【优等生】秘密查凶！你正持有【外星人】（被监禁即优先 1 独胜）";
            Prepare("ui_arttitle_alien_bluff", "【外星人】秘密伪装抉择", prompt, UIStyleHelper.Pick(836f, 1220f, 1020f), UIStyleHelper.Pick(430f, 588f, 510f), showFooter: false, hintText: null);
            ConfigureHorizontalLayout(spacing: UIStyleHelper.Pick(24f, 30f, 26f));

            // 左侧：发光【外星人】实体卡面展示（邪恶铭刻 / 小丑牌式核心道具聚焦）
            var previewPlate = UIStyleHelper.CreateSuspectPlate("AlienCardFrame", _contentContainer, new Color(0.28f, 0.20f, 0.34f, 0.98f));
            previewPlate.rectTransform.sizeDelta = new Vector2(UIStyleHelper.Pick(158f, 224f, 190f), UIStyleHelper.Pick(224f, 316f, 270f));
            previewPlate.raycastTarget = false;
            var artRt = UIStyleHelper.CreateRect("Art", previewPlate.transform);
            UIStyleHelper.StretchFull(artRt, 10f, 10f);
            var artImg = artRt.gameObject.AddComponent<Image>();
            artImg.preserveAspect = true;
            artImg.sprite = ResourceLoader.LoadCardSprite(CardType.Alien);
            artImg.raycastTarget = false;

            // 右侧：双行厚重金属质感决策块
            float colW = UIStyleHelper.Pick(546f, 780f, 664f);
            float colH = UIStyleHelper.Pick(218f, 306f, 262f);
            float btnH = UIStyleHelper.Pick(96f, 138f, 118f);
            var rightCol = UIStyleHelper.CreateRect("ChoiceColumn", _contentContainer);
            rightCol.sizeDelta = new Vector2(colW, colH);
            var vlg = rightCol.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = UIStyleHelper.Pick(18f, 22f, 20f);
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;

            var yesBtn = UIStyleHelper.CreateButton(
                "BluffYes",
                rightCol,
                "伪装为【犯人】秘密回应\n<size=14><color=#F0D0CC>吸引众人投来怀疑票，被监禁即可优先 1 独自获胜</color></size>",
                20f,
                new Color(0.56f, 0.18f, 0.20f, 0.98f),
                () =>
                {
                    AudioManager.EnsureInstance().PlayHeartbeat();
                    Hide();
                    onChosen?.Invoke(true);
                });
            yesBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(colW, btnH);

            var noBtn = UIStyleHelper.CreateButton(
                "BluffNo",
                rightCol,
                "保持沉默 · 隐匿外星人身份\n<size=14><color=#CBBFA9>按兵不动，静观局势变化</color></size>",
                20f,
                new Color(0.25f, 0.23f, 0.28f, 0.98f),
                () =>
                {
                    AudioManager.EnsureInstance().PlayUiClick();
                    Hide();
                    onChosen?.Invoke(false);
                });
            noBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(colW, btnH);
        }

        public void ShowPrivateReveal(PrivateRevealInfo info, Action onAcknowledged)
        {
            if (info.Kind == PrivateRevealKind.TopStudentResponders)
            {
                BuildTopStudentRevealModal(info, onAcknowledged);
                return;
            }

            int cardCount = info.RevealedCards != null ? info.RevealedCards.Count : 0;
            ConfigureCardModalLayout("ui_arttitle_secret_inspect", info.Title, info.Body, cardCount, showFooter: true, hintText: null, out float cardW, out float cardH);

            if (info.RevealedCards != null)
            {
                for (int i = 0; i < cardCount; i++)
                {
                    var card = info.RevealedCards[i];
                    float tilt = cardCount > 1 && cardCount <= 6 ? Mathf.Lerp(-1.2f, 1.2f, i / (float)(cardCount - 1)) : 0f;
                    CreateVisualCardButton(
                        card.Type,
                        showFront: true,
                        subtitle: $"手掌 {card.Value} · 优先 {card.VictoryPriority}",
                        cardW: cardW,
                        cardH: cardH,
                        restTilt: tilt,
                        onClick: null);
                }
            }

            AddFooterButton("记入档案 · 合上查验", new Color(0.18f, 0.39f, 0.32f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                Hide();
                onAcknowledged?.Invoke();
            });
        }

        /// <summary>
        /// 【优等生】秘密查凶专属可视化结果台：
        /// 用在座其余所有同学（2~5 名）的实体状态铭板（猩红「秘密回应」/ 沉夜「闭目沉默」）填满视觉焦点。
        /// </summary>
        private void BuildTopStudentRevealModal(PrivateRevealInfo info, Action onAcknowledged)
        {
            var responders = info.ResponderPlayerIds ?? new List<int>();
            bool anyResponder = responders.Count > 0;
            string subtitle = anyResponder
                ? "【优等生】查凶落幕 · 以下同学在暗中作出了回应（留意【外星人】混入伪装）"
                : "【优等生】查凶落幕 · 在座各位同学均闭目沉默，无人作出回应";
            string hint = anyResponder
                ? "线索已记入你的私人记忆：可优先聚焦回应者的出牌与怀疑动向。"
                : "推论：【犯人】不在其他同学手中——可能在你的手牌里，或已被投入调和 / 怀疑区。";

            var director = FindObjectOfType<TabletopDirector>();
            var activeState = director != null && director.Engine != null ? director.Engine.State : null;
            int seatCount = activeState != null ? activeState.SeatCount : GameState.DefaultPlayerCount;
            int otherCount = Mathf.Max(2, seatCount - 1);
            float plateW = UIStyleHelper.Pick(
                otherCount <= 3 ? 216f : (otherCount == 4 ? 190f : 166f),
                otherCount <= 3 ? 304f : (otherCount == 4 ? 268f : 230f));
            float plateH = UIStyleHelper.Pick(152f, 224f, 188f);
            float spacing = otherCount <= 3 ? 18f : 14f;
            float modalW = Mathf.Clamp(otherCount * (plateW + spacing) + 132f, UIStyleHelper.Pick(640f, 840f), UIStyleHelper.Pick(1080f, 1600f));

            Prepare("ui_arttitle_secret_check", info.Title, subtitle, modalW, UIStyleHelper.Pick(434f, 594f, 514f), showFooter: true, hintText: hint);
            ConfigureHorizontalLayout(spacing: spacing);

            for (int p = 0; p < seatCount; p++)
            {
                if (p == info.ViewerPlayerId) continue;
                bool responded = responders.Contains(p);
                string seatName = activeState != null && p < activeState.Players.Length
                    ? activeState.Players[p].SeatName
                    : (p >= 0 && p < DefaultSeatNames.Length ? DefaultSeatNames[p] : $"座位 {p + 1}");

                Color plateTint = responded
                    ? new Color(0.56f, 0.16f, 0.17f, 0.98f)
                    : new Color(0.22f, 0.21f, 0.25f, 0.96f);
                var plate = UIStyleHelper.CreateSuspectPlate($"Suspect_{p}", _contentContainer, plateTint);
                plate.rectTransform.sizeDelta = new Vector2(plateW, plateH);
                plate.raycastTarget = false;

                var pJuice = plate.gameObject.AddComponent<UIMotionJuice>();
                pJuice.HoverScale = 1.03f;
                pJuice.SetRestTilt(responded ? 1.2f : 0f);

                if (responded)
                {
                    var seal = UIStyleHelper.CreateIcon("ResponderSeal", plate.transform, "ui_wax_seal");
                    seal.rectTransform.anchorMin = new Vector2(1f, 1f);
                    seal.rectTransform.anchorMax = new Vector2(1f, 1f);
                    seal.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    seal.rectTransform.anchoredPosition = new Vector2(-18f, -18f);
                    seal.rectTransform.sizeDelta = new Vector2(44f, 44f);
                }

                // 嫌疑人姓名
                var nameTxt = UIStyleHelper.CreateText(
                    "SeatName",
                    plate.transform,
                    seatName,
                    24f,
                    responded ? new Color(1f, 0.93f, 0.78f, 1f) : new Color(0.88f, 0.84f, 0.78f, 1f),
                    TextAlignmentOptions.Center,
                    bold: true,
                    useSerif: true);
                nameTxt.enableWordWrapping = false;
                UIStyleHelper.ApplyAutoSize(nameTxt, 17f, 24f);
                nameTxt.overflowMode = TextOverflowModes.Ellipsis;
                nameTxt.rectTransform.anchorMin = new Vector2(0.08f, 0.58f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.92f, 0.88f);
                nameTxt.rectTransform.offsetMin = Vector2.zero;
                nameTxt.rectTransform.offsetMax = Vector2.zero;

                // 状态徽章条
                Color badgeBg = responded
                    ? new Color(0.28f, 0.06f, 0.07f, 0.92f)
                    : new Color(0.11f, 0.11f, 0.14f, 0.86f);
                var statusPill = UIStyleHelper.CreateTintedPill("StatusPill", plate.transform, badgeBg);
                statusPill.rectTransform.anchorMin = new Vector2(0.10f, 0.27f);
                statusPill.rectTransform.anchorMax = new Vector2(0.90f, 0.54f);
                statusPill.rectTransform.offsetMin = Vector2.zero;
                statusPill.rectTransform.offsetMax = Vector2.zero;
                statusPill.raycastTarget = false;

                var statusTxt = UIStyleHelper.CreateText(
                    "StatusText",
                    statusPill.transform,
                    responded ? "★ 秘密回应 ★" : "— 闭目沉默 —",
                    15.5f,
                    responded ? new Color(1f, 0.82f, 0.54f, 1f) : new Color(0.68f, 0.66f, 0.64f, 1f),
                    TextAlignmentOptions.Center,
                    bold: true,
                    useSerif: true);
                if (UIStyleHelper.IsMobile)
                {
                    statusTxt.enableWordWrapping = false;
                    UIStyleHelper.ApplyAutoSize(statusTxt, 12.5f, 15.5f);
                }
                UIStyleHelper.StretchFull(statusTxt.rectTransform, 6f, 0f);

                // 底部注脚
                var subTxt = UIStyleHelper.CreateText(
                    "Sub",
                    plate.transform,
                    responded ? "疑似【犯人】或伪装【外星人】" : "本次查凶未回应",
                    12.5f,
                    responded ? new Color(0.96f, 0.78f, 0.74f, 1f) : new Color(0.58f, 0.56f, 0.54f, 1f),
                    TextAlignmentOptions.Center);
                if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(subTxt, 11f, 12.5f);
                subTxt.rectTransform.anchorMin = new Vector2(0.06f, 0.06f);
                subTxt.rectTransform.anchorMax = new Vector2(0.94f, 0.25f);
                subTxt.rectTransform.offsetMin = Vector2.zero;
                subTxt.rectTransform.offsetMax = Vector2.zero;
            }

            AddFooterButton("记入档案 · 合上查验", new Color(0.18f, 0.39f, 0.32f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                Hide();
                onAcknowledged?.Invoke();
            });
        }

        private void ConfigureCardModalLayout(
            string artTitleSprite,
            string fallbackTitle,
            string prompt,
            int cardCount,
            bool showFooter,
            string hintText,
            out float cardW,
            out float cardH)
        {
            if (cardCount <= 0)
            {
                cardW = 160f;
                cardH = 248f;
                Prepare(artTitleSprite, fallbackTitle, prompt, 680f, showFooter ? 278f : 220f, showFooter, hintText);
                ConfigureHorizontalLayout(spacing: 16f);
                return;
            }

            if (cardCount <= 6)
            {
                cardW = UIStyleHelper.Pick(cardCount <= 5 ? 164f : 152f, cardCount <= 5 ? 216f : 196f);
                cardH = UIStyleHelper.Pick(cardCount <= 5 ? 264f : 246f, cardCount <= 5 ? 352f : 322f);
                float spacing = cardCount <= 5 ? 16f : 12f;
                float modalW = Mathf.Clamp(cardCount * (cardW + spacing) + 128f, UIStyleHelper.Pick(540f, 760f), UIStyleHelper.Pick(1120f, 1620f));
                float chromeH = UIStyleHelper.Pick(showFooter ? 244f : 186f, showFooter ? 286f : 214f);
                float modalH = chromeH + cardH;
                Prepare(artTitleSprite, fallbackTitle, prompt, modalW, modalH, showFooter, hintText);
                ConfigureHorizontalLayout(spacing);
            }
            else
            {
                // 7~12 张（例如官方 24 张局后期调和区）：自动切换双排规整网格，绝不截断漏牌！
                int cols = Mathf.CeilToInt(cardCount / 2f);
                cardW = UIStyleHelper.Pick(cols <= 5 ? 148f : 134f, cols <= 5 ? 196f : 176f);
                cardH = UIStyleHelper.Pick(cols <= 5 ? 218f : 202f, cols <= 5 ? 276f : 254f);
                float modalW = Mathf.Clamp(cols * (cardW + 12f) + 128f, UIStyleHelper.Pick(780f, 960f), UIStyleHelper.Pick(1160f, 1660f));
                float chromeH = UIStyleHelper.Pick(showFooter ? 260f : 202f, showFooter ? 288f : 220f);
                float modalH = chromeH + cardH * 2f + 12f;
                Prepare(artTitleSprite, fallbackTitle, prompt, modalW, Mathf.Min(modalH, UIStyleHelper.Pick(740f, 880f)), showFooter, hintText);
                ConfigureGridLayout(cardW, cardH, 12f, 10f, cols);
            }
        }

        private void Prepare(
            string artTitleSprite,
            string fallbackTitle,
            string body,
            float width,
            float height,
            bool showFooter,
            string hintText)
        {
            UIStyleHelper.ClearChildren(_contentContainer);
            UIStyleHelper.ClearChildren(_footerContainer);

            UIStyleHelper.FitModalWindow(_windowRect, transform, width, height, topOverhang: UIStyleHelper.Pick(84f, 76f));

            var sp = !string.IsNullOrEmpty(artTitleSprite) ? ResourceLoader.LoadUISprite(artTitleSprite) : null;
            if (sp != null && _artTitleImg != null)
            {
                _artTitleImg.sprite = sp;
                _artTitleImg.gameObject.SetActive(true);
                _fallbackTitleText.gameObject.SetActive(false);
            }
            else
            {
                if (_artTitleImg != null) _artTitleImg.gameObject.SetActive(false);
                _fallbackTitleText.text = fallbackTitle;
                _fallbackTitleText.gameObject.SetActive(true);
            }

            _bodyText.text = body;

            bool hasHint = !string.IsNullOrEmpty(hintText);
            _hintStripText.gameObject.SetActive(hasHint);
            if (hasHint)
            {
                _hintStripText.text = hintText;
                _hintStripText.rectTransform.anchoredPosition = new Vector2(0f, showFooter ? UIStyleHelper.Pick(90f, 106f) : 32f);
            }

            _footerRect.gameObject.SetActive(showFooter);

            // 紧致计算天鹅绒托盘上下留边，严格避开 25px 外层黑曜黄铜边框
            float bottomMargin = showFooter
                ? (hasHint ? UIStyleHelper.Pick(122f, 152f) : UIStyleHelper.Pick(96f, 112f))
                : (hasHint ? UIStyleHelper.Pick(62f, 78f) : 36f);
            _trayRect.offsetMin = new Vector2(36f, bottomMargin);
            _trayRect.offsetMax = new Vector2(-36f, UIStyleHelper.Pick(-124f, -142f));

            transform.SetAsLastSibling();
            _backdrop.SetActive(true);
            _backdrop.transform.SetAsLastSibling();
            _windowJuice?.PlayPopIn(0.90f);
        }

        private void ConfigureHorizontalLayout(float spacing)
        {
            ClearLayoutGroups();
            var hlg = _contentContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
        }

        private void ConfigureGridLayout(float cellW, float cellH, float spaceX, float spaceY, int cols)
        {
            ClearLayoutGroups();
            var grid = _contentContainer.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cellW, cellH);
            grid.spacing = new Vector2(spaceX, spaceY);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Mathf.Max(1, cols);
            grid.childAlignment = TextAnchor.MiddleCenter;
        }

        private void ClearLayoutGroups()
        {
            var oldH = _contentContainer.GetComponent<HorizontalLayoutGroup>();
            if (oldH != null) DestroyImmediate(oldH);
            var oldG = _contentContainer.GetComponent<GridLayoutGroup>();
            if (oldG != null) DestroyImmediate(oldG);
        }

        private void CreateVisualCardButton(
            CardType cardType,
            bool showFront,
            string subtitle,
            float cardW,
            float cardH,
            float restTilt,
            UnityEngine.Events.UnityAction onClick)
        {
            Color plateTint = onClick != null
                ? new Color(0.28f, 0.23f, 0.19f, 0.98f)
                : new Color(0.24f, 0.20f, 0.17f, 0.96f);
            var cardPanel = UIStyleHelper.CreateSuspectPlate("ModalCard", _contentContainer, plateTint);
            cardPanel.rectTransform.sizeDelta = new Vector2(cardW, cardH);

            var artRt = UIStyleHelper.CreateRect("Art", cardPanel.transform);
            artRt.anchorMin = new Vector2(0.06f, UIStyleHelper.IsMobile ? 0.29f : 0.24f);
            artRt.anchorMax = new Vector2(0.94f, 0.95f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            var artImg = artRt.gameObject.AddComponent<Image>();
            artImg.preserveAspect = true;
            artImg.sprite = showFront ? ResourceLoader.LoadCardSprite(cardType) : ResourceLoader.LoadCardBackSprite();
            artImg.raycastTarget = false;

            string caption = showFront
                ? $"<b><color=#F6E7C8>{CardSpec.Get(cardType).DisplayName}</color></b>\n<size=12.5><color=#CBBCA4>{subtitle}</color></size>"
                : $"<size=12.5><color=#DFD2BC>{subtitle}</color></size>";

            var txt = UIStyleHelper.CreateText("Caption", cardPanel.transform, caption, 14.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(txt, 11.5f, 14.5f);
            txt.rectTransform.anchorMin = new Vector2(0.04f, 0.02f);
            txt.rectTransform.anchorMax = new Vector2(0.96f, UIStyleHelper.IsMobile ? 0.28f : 0.23f);
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            var juice = cardPanel.gameObject.AddComponent<UIMotionJuice>();
            juice.SetRestTilt(restTilt);

            if (onClick != null)
            {
                var btn = cardPanel.gameObject.AddComponent<Button>();
                var colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.24f, 1.15f, 0.98f, 1f);
                colors.pressedColor = new Color(0.84f, 0.80f, 0.74f, 1f);
                colors.fadeDuration = 0.10f;
                btn.colors = colors;
                btn.targetGraphic = cardPanel;
                btn.onClick.AddListener(onClick);

                juice.HoverScale = 1.08f;
                juice.PressScale = 0.95f;
                juice.HoverTiltDeg = 0f;
            }
            else
            {
                cardPanel.raycastTarget = false;
                juice.HoverScale = 1.04f;
                juice.HoverTiltDeg = 0f;
            }
        }

        private void AddFooterButton(string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var btn = UIStyleHelper.CreateButton("FooterBtn", _footerContainer, label, 18.5f, color, onClick, useSerif: true);
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(264f, 348f, 306f), UIStyleHelper.Pick(52f, 68f, 60f));
        }
    }
}
