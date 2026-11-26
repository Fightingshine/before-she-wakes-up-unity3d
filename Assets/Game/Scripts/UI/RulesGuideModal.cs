using System;
using ColdHer.Core;
using ColdHer.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColdHer.UI
{
    /// <summary>
    /// 统一复用的「圣莉莉旧校舍 · 规则速查与角色图鉴」四页签黑曜黄铜弹窗（主菜单与局内共用）：
    /// 1. 故事背景与胜负目标（世界观设定、双终局指标、1→5 胜负优先判定链）
    /// 2. 详细流程与人数规则（先手与三大行动、犯人/锁定/感染者/外星人特例、3~6人官方牌库与操作指引）
    /// 3. 13 角色技能图鉴（全卡面插图、张数、手掌点数、优先顺序与技能速查）
    /// 4. 新手教学关（4 节实战课程大纲 + 一键进入 3D 可交互新手教学关）
    /// </summary>
    public sealed class RulesGuideModal : MonoBehaviour
    {
        public const int TabBackground = 0;
        public const int TabDetailedRules = 1;
        public const int TabCodex = 2;
        public const int TabTutorial = 3;

        private static readonly string[] TabTitles =
        {
            "官方背景与胜负",
            "官方详细规则",
            "13 角色图鉴",
            "新手教学关"
        };

        private GameObject _root;
        private UIMotionJuice _windowJuice;
        private Image _artTitleImg;
        private readonly Button[] _tabButtons = new Button[4];
        private readonly Image[] _tabImages = new Image[4];
        private readonly TMP_Text[] _tabTexts = new TMP_Text[4];
        private readonly GameObject[] _tabPages = new GameObject[4];
        private Button _footerTutorialBtn;
        private TMP_Text _footerTutorialText;
        private Button _pageTutorialBtn;
        private TMP_Text _pageTutorialText;
        private TMP_Text _tutorialAvailabilityHint;
        private Action _onLaunchTutorial;
        private bool _allowTutorialLaunch = true;
        private int _currentTab;
        private float _fittedWindowWidth = 1460f;

        public bool IsOpen => _root != null && _root.activeSelf;

        public static RulesGuideModal Create(Transform parent, bool allowTutorialLaunch, Action onLaunchTutorial)
        {
            var bg = UIStyleHelper.CreatePanel("RulesGuideBackdrop", parent, new Color(0.02f, 0.015f, 0.012f, 0.85f), addOutline: false);
            UIStyleHelper.StretchFull(bg.rectTransform);
            var modal = bg.gameObject.AddComponent<RulesGuideModal>();
            modal._root = bg.gameObject;
            modal._allowTutorialLaunch = allowTutorialLaunch;
            modal._onLaunchTutorial = onLaunchTutorial;
            modal.BuildUI(bg.transform);
            bg.gameObject.SetActive(false);
            return modal;
        }

        public void Open(int defaultTab = TabBackground)
        {
            if (_root == null) return;
            SelectTab(Mathf.Clamp(defaultTab, 0, _tabPages.Length - 1), playClickSound: false);
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            _windowJuice?.PlayPopIn(0.92f);
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        public void Toggle(int defaultTab = TabBackground)
        {
            if (IsOpen) Close();
            else Open(defaultTab);
        }

        public void SetTutorialLaunchAllowed(bool allowed, string disabledReason = null)
        {
            _allowTutorialLaunch = allowed;
            string footerText = allowed ? "进入新手教学关" : "联机中暂不可进教学";
            string pageText = allowed ? "立即进入 3D 新手教学关" : "请先返回大厅再进入教学关";
            if (_footerTutorialBtn != null) _footerTutorialBtn.interactable = allowed;
            if (_footerTutorialText != null) _footerTutorialText.text = footerText;
            if (_pageTutorialBtn != null) _pageTutorialBtn.interactable = allowed;
            if (_pageTutorialText != null) _pageTutorialText.text = pageText;
            if (_tutorialAvailabilityHint != null)
            {
                _tutorialAvailabilityHint.text = allowed
                    ? "提示：新手教学关采用独立 4 人实景牌局，不会覆盖你的正式对局存档，也不计入战绩胜率。"
                    : (string.IsNullOrEmpty(disabledReason) ? "当前正在局域网联机牌局中，请先返回联机房间或主菜单后再体验新手教学关。" : disabledReason);
            }
        }

        private void BuildUI(Transform backdrop)
        {
            var win = UIStyleHelper.CreateObsidianModal("RulesGuideWindow", backdrop, 0.99f).rectTransform;
            win.anchorMin = new Vector2(0.5f, 0.5f);
            win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            float artW = UIStyleHelper.Pick(348f, 300f, 328f);
            float artH = UIStyleHelper.Pick(162f, 134f, 150f);
            Vector2 fittedWin = UIStyleHelper.FitModalWindow(
                win,
                backdrop,
                UIStyleHelper.Pick(1460f, 1760f, 1600f),
                UIStyleHelper.Pick(844f, 916f, 880f),
                topOverhang: artH * 0.5f + 10f);
            _fittedWindowWidth = fittedWin.x;
            win.anchoredPosition = new Vector2(0f, UIStyleHelper.Pick(-14f, -22f, -18f));
            _windowJuice = win.gameObject.AddComponent<UIMotionJuice>();
            _windowJuice.HoverScale = 1f;

            // 顶部破框金属雕刻艺术字横幅（按页签在「调查守则」与「角色档案」间联动切换）
            _artTitleImg = UIStyleHelper.CreateArtTitleBanner("RulesArtTitle", win, "ui_arttitle_rules");
            _artTitleImg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _artTitleImg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _artTitleImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _artTitleImg.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            _artTitleImg.rectTransform.sizeDelta = new Vector2(artW, artH);

            // 右上红蜡官方印章（避开 34px 雕花铆钉角）
            var seal = UIStyleHelper.CreateIcon("RulesWaxSeal", win, "ui_wax_seal");
            seal.rectTransform.anchorMin = new Vector2(1f, 1f);
            seal.rectTransform.anchorMax = new Vector2(1f, 1f);
            seal.rectTransform.pivot = new Vector2(1f, 1f);
            seal.rectTransform.anchoredPosition = new Vector2(-38f, -34f);
            seal.rectTransform.sizeDelta = new Vector2(52f, 52f);
            seal.color = new Color(1f, 1f, 1f, 0.86f);

            // 顶部 4 页签切换条（完整位于顶框艺术字下方）
            var tabBar = UIStyleHelper.CreateRect("TabBar", win);
            tabBar.anchorMin = new Vector2(UIStyleHelper.Pick(0.06f, 0.042f, 0.05f), UIStyleHelper.Pick(0.858f, 0.844f, 0.850f));
            tabBar.anchorMax = new Vector2(UIStyleHelper.Pick(0.94f, 0.958f, 0.95f), UIStyleHelper.Pick(0.916f, 0.918f, 0.918f));
            tabBar.offsetMin = Vector2.zero;
            tabBar.offsetMax = Vector2.zero;
            var thlg = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 16f;
            thlg.childAlignment = TextAnchor.MiddleCenter;
            thlg.childControlWidth = true;
            thlg.childControlHeight = true;
            thlg.childForceExpandWidth = true;
            thlg.childForceExpandHeight = true;

            for (int i = 0; i < TabTitles.Length; i++)
            {
                int capturedIdx = i;
                var tabImg = UIStyleHelper.CreateSmokedPanel($"Tab_{i}", tabBar, 0.96f);
                var btn = tabImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = tabImg;
                btn.onClick.AddListener(() => SelectTab(capturedIdx, playClickSound: true));
                var juice = tabImg.gameObject.AddComponent<UIMotionJuice>();
                juice.HoverScale = 1.03f;
                juice.PressScale = 0.96f;

                var label = UIStyleHelper.CreateText("Label", tabImg.transform, TabTitles[i], 18f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true, useSerif: true);
                label.enableWordWrapping = false;
                if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(label, 14f, 18f);
                UIStyleHelper.StretchFull(label.rectTransform, 10f, 2f);

                _tabButtons[i] = btn;
                _tabImages[i] = tabImg;
                _tabTexts[i] = label;
            }

            var ruleLine = UIStyleHelper.CreateGoldDivider("TabDivider", win, 0.56f);
            ruleLine.rectTransform.anchorMin = new Vector2(0.05f, UIStyleHelper.Pick(0.846f, 0.834f, 0.840f));
            ruleLine.rectTransform.anchorMax = new Vector2(0.95f, UIStyleHelper.Pick(0.850f, 0.838f, 0.844f));
            ruleLine.rectTransform.offsetMin = Vector2.zero;
            ruleLine.rectTransform.offsetMax = Vector2.zero;

            // 中央内容区（严格留在 25px 内框安全区内）
            var contentRoot = UIStyleHelper.CreateRect("TabContentRoot", win);
            contentRoot.anchorMin = new Vector2(0.036f, UIStyleHelper.Pick(0.126f, 0.132f, 0.128f));
            contentRoot.anchorMax = new Vector2(0.964f, UIStyleHelper.Pick(0.836f, 0.826f, 0.832f));
            contentRoot.offsetMin = Vector2.zero;
            contentRoot.offsetMax = Vector2.zero;

            _tabPages[TabBackground] = BuildBackgroundAndVictoryTab(contentRoot);
            _tabPages[TabDetailedRules] = BuildDetailedRulesTab(contentRoot);
            _tabPages[TabCodex] = BuildCodexTab(contentRoot);
            _tabPages[TabTutorial] = BuildTutorialTab(contentRoot);

            // 底部常驻行动栏（新手教学关直达按钮 + 关闭规则档案）
            var footer = UIStyleHelper.CreateRect("FooterRow", win);
            footer.anchorMin = new Vector2(0.14f, UIStyleHelper.Pick(0.044f, 0.038f, 0.040f));
            footer.anchorMax = new Vector2(0.86f, UIStyleHelper.Pick(0.106f, 0.118f, 0.112f));
            footer.offsetMin = Vector2.zero;
            footer.offsetMax = Vector2.zero;
            var fhlg = footer.gameObject.AddComponent<HorizontalLayoutGroup>();
            fhlg.spacing = 28f;
            fhlg.childAlignment = TextAnchor.MiddleCenter;
            fhlg.childControlWidth = false;
            fhlg.childControlHeight = false;

            float footH = UIStyleHelper.Pick(48f, 66f, 58f);
            _footerTutorialBtn = UIStyleHelper.CreateButton("FooterTutorialBtn", footer, "进入新手教学关", 18.5f, UIStyleHelper.ButtonAccentJade, TriggerTutorialLaunch, useSerif: true);
            _footerTutorialBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(268f, 350f, 310f), footH);
            _footerTutorialText = _footerTutorialBtn.GetComponentInChildren<TMP_Text>();

            var closeBtn = UIStyleHelper.CreateButton("CloseRulesGuideBtn", footer, "合上规则档案", 18.5f, new Color(0.30f, 0.24f, 0.19f, 0.98f), () =>
            {
                AudioManager.EnsureInstance().PlayUiClick();
                Close();
            }, useSerif: true);
            closeBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(UIStyleHelper.Pick(236f, 300f, 270f), footH);

            SetTutorialLaunchAllowed(_allowTutorialLaunch);
            SelectTab(TabBackground, playClickSound: false);
        }

        private GameObject BuildBackgroundAndVictoryTab(Transform parent)
        {
            var page = UIStyleHelper.CreateRect("Page_Background", parent);
            UIStyleHelper.StretchFull(page);

            // 左栏：游戏背景故事与核心设定
            var leftTray = UIStyleHelper.CreateVelvetTray("StoryTray", page, 0.96f);
            leftTray.raycastTarget = false;
            leftTray.rectTransform.anchorMin = new Vector2(0f, 0f);
            leftTray.rectTransform.anchorMax = new Vector2(0.515f, 1f);
            leftTray.rectTransform.offsetMin = Vector2.zero;
            leftTray.rectTransform.offsetMax = Vector2.zero;

            string storyText =
                "<size=19.5><b><color=#F0CF8E>◆ 官方故事背景 ·《冰冷的她醒来之前》</color></b></size>\n" +
                "<size=15><color=#EDE3D0>　　使感染者突然狂暴化的<b>未知病毒</b>席卷全球，世界随之产生巨变。暴徒汹涌闯入<b>圣莉莉女子学院</b>，惊恐的学生们纷纷逃往荒废的<b>旧校舍</b>避难。虽然「那些家伙」暂时没有发现旧校舍的位置，但少女们只能在这里屏住呼吸、不发出一丝声响，在不安与恐怖中度过了一天。\n" +
                "　　然而第二天天亮后，众人赫然发现：<b>同伴中的一个人离奇死亡了</b>。由于不知救援何时到来，她们无法对遗体放任不管，只能利用校内有限资源对遗体进行<b>防腐调和（Embalming）处理</b>。然而危机不止于此——在她们之中，竟隐藏着冷酷的<b>犯人</b>、企图破坏调和的<b>感染者</b>，甚至混入了渴望被监禁的<b>外星人</b>与只想脱身的<b>归宅部</b>……</color></size>\n\n" +
                "<size=18.5><b><color=#88CBE0>◆ 官方核心机制 ·「一牌多用 & 底牌即身份」</color></b></size>\n" +
                "<size=15><color=#EDE3D0>· <b>无淘汰制 + 一牌多用</b>：玩家扮演领队向角色下达指令（打出手牌），每张牌兼具身份、技能、调和点数与怀疑点数四种用途，全员都会参与至游戏终局。\n" +
                "· <b>最后 1 张手牌定真身</b>：你的最终身份<b>并非开局固定</b>，而是由终局时<b>手里最后剩下的那 1 张底牌</b>决定！技能换牌与传牌随时可能改写阵营，不到翻牌谁都可能逆转。</color></size>\n\n" +
                "<size=18.5><b><color=#E89C8E>◆ 官方终局双指标结算</color></b></size>\n" +
                "<size=15><color=#EDE3D0>· <b>遗体调和</b>：翻开桌心调和区全部暗牌求手掌点数和，<b>≥ 本局目标阈值</b>（3人≥6 / 4人≥8 / 5人≥8 / 6人≥7）即「调和成功」，否则「调和失败」。\n" +
                "· <b>怀疑与监禁</b>：翻开每人面前怀疑牌求和（<b>负分按 0 计</b>）；最高者被监禁，局部并列最高则<b>一并监禁</b>；<b>仅当全员怀疑点数完全相同时无人被监禁</b>。</color></size>";

            if (UIStyleHelper.IsMobile)
            {
                UIStyleHelper.CreateScrollableText("StoryBody", leftTray.transform, storyText, 15.2f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft, padX: 20f, padY: 16f, lineSpacing: 5.5f);
            }
            else
            {
                var leftBody = UIStyleHelper.CreateText("StoryBody", leftTray.transform, storyText, 15.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                leftBody.lineSpacing = 3.8f;
                leftBody.enableAutoSizing = true;
                leftBody.fontSizeMin = 12.5f;
                leftBody.fontSizeMax = 15.5f;
                UIStyleHelper.StretchFull(leftBody.rectTransform, 24f, 18f);
            }

            // 右栏：1 → 5 胜负优先判定链（5 张高辨识度阵营铭板）
            var rightTray = UIStyleHelper.CreateVelvetTray("PriorityTray", page, 0.96f);
            rightTray.raycastTarget = false;
            rightTray.rectTransform.anchorMin = new Vector2(0.532f, 0f);
            rightTray.rectTransform.anchorMax = new Vector2(1f, 1f);
            rightTray.rectTransform.offsetMin = Vector2.zero;
            rightTray.rectTransform.offsetMax = Vector2.zero;

            var prioHeader = UIStyleHelper.CreateText("PrioHeader", rightTray.transform,
                "◆ 1 → 5 胜负优先判定链（自上而下命中即停）", 18.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(prioHeader, 14f, 18f);
            prioHeader.rectTransform.anchorMin = new Vector2(0.04f, 0.90f);
            prioHeader.rectTransform.anchorMax = new Vector2(0.96f, 0.975f);
            prioHeader.rectTransform.offsetMin = Vector2.zero;
            prioHeader.rectTransform.offsetMax = Vector2.zero;

            var prioSub = UIStyleHelper.CreateText("PrioSub", rightTray.transform,
                "高优先级条件一旦触发，低优先级阵营即使满足自身条件也不会获胜", 13.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(prioSub, 11.5f, 13.5f);
            prioSub.rectTransform.anchorMin = new Vector2(0.04f, 0.848f);
            prioSub.rectTransform.anchorMax = new Vector2(0.96f, 0.896f);
            prioSub.rectTransform.offsetMin = Vector2.zero;
            prioSub.rectTransform.offsetMax = Vector2.zero;

            var tierCol = UIStyleHelper.CreateRect("TierCol", rightTray.transform);
            tierCol.anchorMin = new Vector2(0.04f, 0.04f);
            tierCol.anchorMax = new Vector2(0.96f, 0.832f);
            tierCol.offsetMin = Vector2.zero;
            tierCol.offsetMax = Vector2.zero;
            var tvlg = tierCol.gameObject.AddComponent<VerticalLayoutGroup>();
            tvlg.spacing = 10f;
            tvlg.childControlWidth = true;
            tvlg.childControlHeight = true;
            tvlg.childForceExpandWidth = true;
            tvlg.childForceExpandHeight = true;

            (string titleStr, string descStr, Color tint)[] tiers =
            {
                ("优先 1 · 外星人（手掌 -1）", "最终底牌为【外星人】且自己被监禁 → 立刻优先截胡独胜！", new Color(0.32f, 0.21f, 0.43f, 0.96f)),
                ("优先 2 · 感染者（手掌 0）", "最终底牌为【感染者】且遗体调和失败（未达阈值）→ 独自获胜！", new Color(0.17f, 0.34f, 0.27f, 0.96f)),
                ("优先 3 · 犯人 & 共犯（手掌 0）", "底牌为【犯人】者未被监禁 → 【犯人】与【共犯】共同获胜！", new Color(0.45f, 0.17f, 0.18f, 0.96f)),
                ("优先 4 · 学生阵营（手掌 1~3）", "调和成功（且前 3 档均未胜）→ 全体学生同胜（被错怪监禁也同胜）！", new Color(0.19f, 0.29f, 0.43f, 0.96f)),
                ("优先 5 · 归宅部（手掌 0）", "上述优先 1~4 均无人达成胜局 → 全体【归宅部】渔翁得利！", new Color(0.38f, 0.30f, 0.17f, 0.96f))
            };

            for (int t = 0; t < tiers.Length; t++)
            {
                var card = UIStyleHelper.CreateSuspectPlate($"Tier_{t + 1}", tierCol, tiers[t].tint);
                card.raycastTarget = false;
                var txt = UIStyleHelper.CreateText(
                    "Txt",
                    card.transform,
                    $"<b><color=#FAEBCA>{tiers[t].titleStr}</color></b>\n<size=14><color=#E4DAC8>{tiers[t].descStr}</color></size>",
                    16.5f,
                    UIStyleHelper.TextPrimary,
                    TextAlignmentOptions.MidlineLeft,
                    useSerif: true);
                txt.lineSpacing = 3.5f;
                if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(txt, 12.5f, 16f);
                UIStyleHelper.StretchFull(txt.rectTransform, 18f, 6f);
            }

            return page.gameObject;
        }

        private GameObject BuildDetailedRulesTab(Transform parent)
        {
            var page = UIStyleHelper.CreateRect("Page_DetailedRules", parent);
            UIStyleHelper.StretchFull(page);

            // 左栏：回合流程、三大行动与四大特例规则
            var leftTray = UIStyleHelper.CreateVelvetTray("FlowTray", page, 0.96f);
            leftTray.raycastTarget = false;
            leftTray.rectTransform.anchorMin = new Vector2(0f, 0f);
            leftTray.rectTransform.anchorMax = new Vector2(0.535f, 1f);
            leftTray.rectTransform.offsetMin = Vector2.zero;
            leftTray.rectTransform.offsetMax = Vector2.zero;

            string flowText =
                "<size=19><b><color=#F0CF8E>◆ 官方游戏准备与回合流程</color></b></size>\n" +
                "<size=14.8><color=#EDE3D0>1. <b>起始先手</b>：按人数洗混官方牌堆均分后，持有<b>【学生会长】</b>的玩家为起始先手，随后按顺时针轮流行动。\n" +
                "2. <b>回合三选一</b>：轮到你时，从手牌任选 1 张<b>非【犯人】</b>卡牌执行以下三种行动之一：\n" +
                "   · <color=#7CC4D4><b>正面打出（发动能力）</b></color>：正面朝上置于自己面前，立即结算角色能力（查凶、看牌、互换、抽还、左传、拾取或转移怀疑）。\n" +
                "   · <color=#7BE09C><b>背面调和（放入中央）</b></color>：背面朝上扣于桌中央遗体调和区，终局累计手掌点数判定调和成败。\n" +
                "   · <color=#F0867E><b>背面怀疑（指控他人）</b></color>：背面朝上扣于任意一名其他玩家面前，终局累计其怀疑点数判定监禁归属。</color></size>\n\n" +
                "<size=19><b><color=#F0CF8E>◆ 官方四大特殊细则（新手必读）</color></b></size>\n" +
                "<size=14.8><color=#EDE3D0>· <b>【犯人】禁止主动打出</b>：无论正面能力、背面调和还是背面怀疑，均不可主动使用【犯人】；仅能通过【班长】互换、【大小姐】抽还、【新闻部】左传或【归宅部】与调和区盲换移动。\n" +
                "· <b>最后 1 张手牌锁定</b>：手牌减至 1 张时立刻锁定底牌并跳过后续回合；已锁定者<b>免疫</b>【班长】【大小姐】【新闻部】的换牌/抽牌/传牌，但<b>仍可被扣置怀疑牌及【风纪委员】查验</b>。全员锁定立即终局。\n" +
                "· <b>【感染者】下回合触发</b>：正面打出当回合不触发效果；下一回合开始时若仍在你正面区（未被【保健委员】拿走）且手牌 ＞ 1 张，可从调和区拿 1 张暗牌回手。\n" +
                "· <b>【外星人】查凶伪装</b>：他人正面打出【优等生】时，【犯人】持有者必须秘密回应，【外星人】持有者可自主选择<b>伪装为犯人回应</b>或保持沉默。</color></size>";

            if (UIStyleHelper.IsMobile)
            {
                UIStyleHelper.CreateScrollableText("FlowBody", leftTray.transform, flowText, 14.8f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft, padX: 20f, padY: 16f, lineSpacing: 5.5f);
            }
            else
            {
                var leftBody = UIStyleHelper.CreateText("FlowBody", leftTray.transform, flowText, 15.2f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                leftBody.lineSpacing = 3.8f;
                leftBody.enableAutoSizing = true;
                leftBody.fontSizeMin = 12.2f;
                leftBody.fontSizeMax = 15.2f;
                UIStyleHelper.StretchFull(leftBody.rectTransform, 24f, 16f);
            }

            // 右栏上：3 ~ 6 人官方牌库预设卡片
            var rightTopTray = UIStyleHelper.CreateVelvetTray("PresetsTray", page, 0.96f);
            rightTopTray.raycastTarget = false;
            rightTopTray.rectTransform.anchorMin = new Vector2(0.552f, UIStyleHelper.Pick(0.34f, 0.37f, 0.35f));
            rightTopTray.rectTransform.anchorMax = new Vector2(1f, 1f);
            rightTopTray.rectTransform.offsetMin = Vector2.zero;
            rightTopTray.rectTransform.offsetMax = Vector2.zero;

            var presetsHead = UIStyleHelper.CreateText("PresetsHead", rightTopTray.transform,
                "◆ 3 ~ 6 人官方牌库与旧校舍实景规则", 18f, UIStyleHelper.AccentGold, TextAlignmentOptions.MidlineLeft, bold: true, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(presetsHead, 14f, 17.5f);
            presetsHead.rectTransform.anchorMin = new Vector2(0.045f, 0.86f);
            presetsHead.rectTransform.anchorMax = new Vector2(0.955f, 0.965f);
            presetsHead.rectTransform.offsetMin = Vector2.zero;
            presetsHead.rectTransform.offsetMax = Vector2.zero;

            var presetCol = UIStyleHelper.CreateRect("PresetCol", rightTopTray.transform);
            presetCol.anchorMin = new Vector2(0.04f, 0.05f);
            presetCol.anchorMax = new Vector2(0.96f, 0.84f);
            presetCol.offsetMin = Vector2.zero;
            presetCol.offsetMax = Vector2.zero;
            var pvlg = presetCol.gameObject.AddComponent<VerticalLayoutGroup>();
            pvlg.spacing = 8f;
            pvlg.childControlWidth = true;
            pvlg.childControlHeight = true;
            pvlg.childForceExpandWidth = true;
            pvlg.childForceExpandHeight = true;

            (int seats, string diff, Color tint)[] presetRows =
            {
                (3, "移出共犯等 7 张 · 18 张牌(各 6 张) · 调和 ≥ 6 点", new Color(0.17f, 0.27f, 0.26f, 0.96f)),
                (4, "移出 1 张图书委员 · 24 张牌(各 6 张) · 调和 ≥ 8 点", new Color(0.28f, 0.22f, 0.17f, 0.96f)),
                (5, "全盒 25 张齐上阵(3 图书) · 各 5 张 · 调和 ≥ 8 点", new Color(0.32f, 0.18f, 0.20f, 0.96f)),
                (6, "移出 1 张图书委员 · 24 张牌(各 4 张) · 调和 ≥ 7 点", new Color(0.19f, 0.22f, 0.30f, 0.96f))
            };

            for (int i = 0; i < presetRows.Length; i++)
            {
                var p = MatchRulePreset.ForPlayerCount(presetRows[i].seats);
                var card = UIStyleHelper.CreateSuspectPlate($"Preset_{p.PlayerCount}P", presetCol, presetRows[i].tint);
                card.raycastTarget = false;
                var txt = UIStyleHelper.CreateText("Txt", card.transform,
                    $"<b><color=#F8E2B0>{p.PlayerCount} 人局 · {p.RoomTitle}</color></b>\n<size=13.5><color=#E0D6C4>{presetRows[i].diff}</color></size>",
                    15.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.MidlineLeft, useSerif: true);
                if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(txt, 12f, 15f);
                UIStyleHelper.StretchFull(txt.rectTransform, 18f, 4f);
            }

            // 右栏下：键鼠/触控操作与快捷功能指引
            var rightBotTray = UIStyleHelper.CreateVelvetTray("ControlsTray", page, 0.96f);
            rightBotTray.raycastTarget = false;
            rightBotTray.rectTransform.anchorMin = new Vector2(0.552f, 0f);
            rightBotTray.rectTransform.anchorMax = new Vector2(1f, UIStyleHelper.Pick(0.315f, 0.348f, 0.328f));
            rightBotTray.rectTransform.offsetMin = Vector2.zero;
            rightBotTray.rectTransform.offsetMax = Vector2.zero;

            string ctrlText = UIStyleHelper.IsMobile
                ? "<size=17><b><color=#88CBE0>◆ 安卓触控操作指引</color></b></size>\n" +
                  "<size=14><color=#E6DCCB>· <b>点击卡牌 / 人物</b>：随时点击任意牌面查看高清详情，点击 3D 同学查看角色档案；再次点击或点空白处关闭。\n" +
                  "· <b>选牌与取消</b>：点击手牌展开三枚大印章；点击空白处或按系统返回键取消选中。\n" +
                  "· <b>俯瞰与手账</b>：点右上「俯瞰」一键鸟瞰全桌，点左下「调查手账」翻看全盘公开行动记录。</color></size>"
                : "<size=17.5><b><color=#88CBE0>◆ 牌桌交互与实用快捷键</color></b></size>\n" +
                  "<size=14.5><color=#E6DCCB>· <b>悬停卡牌 / 人物</b>：右侧弹出高清卡面详情；悬停 3D 同学阅读角色档案与最近台词。\n" +
                  "· <b>选牌与取消</b>：点击手牌展开三枚印章；右键（移动端点击空白处）取消选中或退出怀疑选人。\n" +
                  "· <b>调查手账与私密手账</b>：左下角可翻看全盘公开行动日志；联机模式右上可翻阅私密查验记忆。\n" +
                  "· <b>视角与演示</b>：按住 <b>Tab</b> 俯身鸟瞰全桌 · <b>F2</b> 开关透视演示 · <b>F3</b> 切换调试人物视角。</color></size>";

            if (UIStyleHelper.IsMobile)
            {
                UIStyleHelper.CreateScrollableText("CtrlBody", rightBotTray.transform, ctrlText, 14.5f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft, padX: 18f, padY: 12f, lineSpacing: 4.5f);
            }
            else
            {
                var ctrlBody = UIStyleHelper.CreateText("CtrlBody", rightBotTray.transform, ctrlText, 15f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                ctrlBody.lineSpacing = 4f;
                UIStyleHelper.StretchFull(ctrlBody.rectTransform, 22f, 14f);
            }

            return page.gameObject;
        }

        private GameObject BuildCodexTab(Transform parent)
        {
            var page = UIStyleHelper.CreateRect("Page_Codex", parent);
            UIStyleHelper.StretchFull(page);

            var tray = UIStyleHelper.CreateVelvetTray("CodexTray", page, 0.96f);
            UIStyleHelper.StretchFull(tray.rectTransform);

            RectTransform gridRt;
            if (UIStyleHelper.IsMobile)
            {
                var scrollGo = new GameObject("CodexScroll", typeof(RectTransform), typeof(ScrollRect));
                scrollGo.transform.SetParent(tray.transform, false);
                var scrollRt = scrollGo.GetComponent<RectTransform>();
                UIStyleHelper.StretchFull(scrollRt, 10f, 10f);

                var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
                vpGo.transform.SetParent(scrollRt, false);
                var vpRt = vpGo.GetComponent<RectTransform>();
                UIStyleHelper.StretchFull(vpRt);
                vpGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

                gridRt = UIStyleHelper.CreateRect("CardGrid", vpRt);
                gridRt.anchorMin = new Vector2(0f, 1f);
                gridRt.anchorMax = new Vector2(1f, 1f);
                gridRt.pivot = new Vector2(0.5f, 1f);
                gridRt.anchoredPosition = Vector2.zero;
                gridRt.sizeDelta = Vector2.zero;

                var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
                int cols = UIStyleHelper.IsPhone ? 3 : 4;
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = cols;
                float spacingX = 14f;
                float usableGridW = Mathf.Max(900f, _fittedWindowWidth * 0.928f - 40f - spacingX * (cols - 1));
                float cellW = Mathf.Floor(usableGridW / cols);
                grid.cellSize = new Vector2(cellW, UIStyleHelper.IsPhone ? 256f : 216f);
                grid.spacing = new Vector2(spacingX, 14f);
                grid.padding = new RectOffset(8, 8, 8, 16);
                grid.childAlignment = TextAnchor.UpperCenter;

                var csf = gridRt.gameObject.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var scroll = scrollGo.GetComponent<ScrollRect>();
                scroll.viewport = vpRt;
                scroll.content = gridRt;
                scroll.horizontal = false;
                scroll.vertical = true;
                UIStyleHelper.ConfigureTouchScroll(scroll);
            }
            else
            {
                gridRt = UIStyleHelper.CreateRect("CardGrid", tray.transform);
                UIStyleHelper.StretchFull(gridRt, 14f, 12f);

                var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(254f, 180f);
                grid.spacing = new Vector2(10f, 10f);
                grid.childAlignment = TextAnchor.UpperCenter;
            }

            var specs = CardSpec.AllSpecs();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                Color plateTint = GetCodexPlateTint(spec.Type);
                var item = UIStyleHelper.CreateSuspectPlate($"Item_{spec.ArtKey}", gridRt, plateTint);
                item.raycastTarget = false;

                var thumbRt = UIStyleHelper.CreateRect("Thumb", item.transform);
                thumbRt.anchorMin = new Vector2(0.04f, 0.06f);
                thumbRt.anchorMax = new Vector2(UIStyleHelper.IsMobile ? 0.37f : 0.44f, 0.94f);
                thumbRt.offsetMin = Vector2.zero;
                thumbRt.offsetMax = Vector2.zero;
                var thumb = thumbRt.gameObject.AddComponent<Image>();
                thumb.preserveAspect = true;
                thumb.sprite = ResourceLoader.LoadCardSprite(spec.Type);
                thumb.raycastTarget = false;

                string countNote = spec.Type == CardType.Book
                    ? "×2<size=11.5><color=#C8B89A>(5人×3)</color></size>"
                    : (spec.Type == CardType.Accomplice
                        ? "×1<size=11.5><color=#C8B89A>(3人移出)</color></size>"
                        : $"×{spec.CopiesInFourPlayer}");
                string desc = $"<b><color=#F8E8C8>{spec.DisplayName}</color></b> <color=#E87A72>{countNote}</color>\n"
                            + $"<size=13><color=#8CC8E4>手掌 {spec.Value} · 优先 {spec.VictoryPriority}</color></size>\n"
                            + $"<size=12.5><color=#EFE6D5>{spec.ShortAbility}</color></size>\n"
                            + $"<size=11.8><color=#B8AB98>{spec.VictoryRule}</color></size>";
                var txt = UIStyleHelper.CreateText("Info", item.transform, desc, 15f, UIStyleHelper.TextPrimary, TextAlignmentOptions.TopLeft);
                if (UIStyleHelper.IsMobile)
                {
                    txt.lineSpacing = 3.5f;
                    UIStyleHelper.ApplyAutoSize(txt, 12.5f, 15f);
                }
                txt.rectTransform.anchorMin = new Vector2(UIStyleHelper.IsMobile ? 0.39f : 0.46f, 0.05f);
                txt.rectTransform.anchorMax = new Vector2(0.96f, 0.95f);
                txt.rectTransform.offsetMin = Vector2.zero;
                txt.rectTransform.offsetMax = Vector2.zero;
            }

            return page.gameObject;
        }

        private GameObject BuildTutorialTab(Transform parent)
        {
            var page = UIStyleHelper.CreateRect("Page_Tutorial", parent);
            UIStyleHelper.StretchFull(page);

            var tray = UIStyleHelper.CreateVelvetTray("TutorialTray", page, 0.96f);
            UIStyleHelper.StretchFull(tray.rectTransform);

            var headline = UIStyleHelper.CreateText("TutHead", tray.transform,
                "◆ 圣莉莉女子学院 · 逐条官方规则精讲 & 3D 实战教学关", 22.5f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
            headline.rectTransform.anchorMin = new Vector2(0.05f, 0.855f);
            headline.rectTransform.anchorMax = new Vector2(0.95f, 0.955f);
            headline.rectTransform.offsetMin = Vector2.zero;
            headline.rectTransform.offsetMax = Vector2.zero;

            var intro = UIStyleHelper.CreateText("TutIntro", tray.transform,
                "零门槛设计：先用 5 页图文卡片逐条讲清官方背景、看牌方式、三选一行动与 1→5 胜负顺序，再在真实 3D 牌桌上分步实操并实时解读结果。",
                15.2f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center, useSerif: true);
            intro.rectTransform.anchorMin = new Vector2(0.06f, 0.785f);
            intro.rectTransform.anchorMax = new Vector2(0.94f, 0.852f);
            intro.rectTransform.offsetMin = Vector2.zero;
            intro.rectTransform.offsetMax = Vector2.zero;

            // 4 大教学阶段卡片横排展示
            var cardsRow = UIStyleHelper.CreateRect("LessonCardsRow", tray.transform);
            cardsRow.anchorMin = new Vector2(0.035f, 0.285f);
            cardsRow.anchorMax = new Vector2(0.965f, 0.755f);
            cardsRow.offsetMin = Vector2.zero;
            cardsRow.offsetMax = Vector2.zero;
            var hlg = cardsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            (string num, string title, string cardArt, string desc, Color tint)[] lessons =
            {
                ("阶段 1", "5 条官方规则逐条精讲", "President", "逐页讲清官方世界观、底牌真身、手掌点数、三选一行动与 1→5 优先链，彻底不懵圈。", new Color(0.24f, 0.22f, 0.32f, 0.96f)),
                ("阶段 2", "实操① · 正面技能与解读", "TopStudent", "亲手打出【优等生】秘密查凶，随后弹出专属解读说明【犯人】回应与【外星人】伪装。", new Color(0.18f, 0.27f, 0.34f, 0.96f)),
                ("阶段 3", "实操②③ · 调和与怀疑", "Discipline", "分步演练暗扣高点数牌注入中央调和区（≥8点），以及 3D 点选嫌疑人扣置怀疑牌。", new Color(0.17f, 0.29f, 0.24f, 0.96f)),
                ("阶段 4", "底牌锁定与终局结案", "Prisoner", "讲清 1 张底牌锁定与【感染者】特例后解锁自由收官，亲历全员翻底牌与 1→5 裁决！", new Color(0.35f, 0.19f, 0.19f, 0.96f))
            };

            for (int i = 0; i < lessons.Length; i++)
            {
                var l = lessons[i];
                var card = UIStyleHelper.CreateSuspectPlate($"Lesson_{i + 1}", cardsRow, l.tint);
                card.raycastTarget = false;

                var badge = UIStyleHelper.CreateText("Num", card.transform, l.num, 14f, UIStyleHelper.AccentGold, TextAlignmentOptions.Center, bold: true, useSerif: true);
                badge.rectTransform.anchorMin = new Vector2(0.06f, 0.87f);
                badge.rectTransform.anchorMax = new Vector2(0.94f, 0.96f);
                badge.rectTransform.offsetMin = Vector2.zero;
                badge.rectTransform.offsetMax = Vector2.zero;

                var titleTxt = UIStyleHelper.CreateText("Title", card.transform, l.title, 18f, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, bold: true, useSerif: true);
                if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(titleTxt, 14f, 17.5f);
                titleTxt.rectTransform.anchorMin = new Vector2(0.05f, 0.74f);
                titleTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.86f);
                titleTxt.rectTransform.offsetMin = Vector2.zero;
                titleTxt.rectTransform.offsetMax = Vector2.zero;

                if (Enum.TryParse<CardType>(l.cardArt, out var cardType))
                {
                    var artRt = UIStyleHelper.CreateRect("CardThumb", card.transform);
                    artRt.anchorMin = new Vector2(0.24f, UIStyleHelper.IsMobile ? 0.40f : 0.34f);
                    artRt.anchorMax = new Vector2(0.76f, 0.73f);
                    artRt.offsetMin = Vector2.zero;
                    artRt.offsetMax = Vector2.zero;
                    var img = artRt.gameObject.AddComponent<Image>();
                    img.sprite = ResourceLoader.LoadCardSprite(cardType);
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                }

                var descTxt = UIStyleHelper.CreateText("Desc", card.transform, l.desc, 13.8f, new Color(0.89f, 0.85f, 0.77f, 1f), TextAlignmentOptions.TopLeft);
                descTxt.lineSpacing = 3.5f;
                if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(descTxt, 11.5f, 13.8f);
                descTxt.rectTransform.anchorMin = new Vector2(0.07f, 0.04f);
                descTxt.rectTransform.anchorMax = new Vector2(0.93f, UIStyleHelper.IsMobile ? 0.39f : 0.32f);
                descTxt.rectTransform.offsetMin = Vector2.zero;
                descTxt.rectTransform.offsetMax = Vector2.zero;
            }

            // 醒目一键开练大按钮
            _pageTutorialBtn = UIStyleHelper.CreateButton("PageLaunchTutorialBtn", tray.transform, "立即进入 3D 新手教学关", 21f, UIStyleHelper.ButtonAccentWine, TriggerTutorialLaunch, useSerif: true);
            var lrt = _pageTutorialBtn.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, UIStyleHelper.Pick(0.132f, 0.120f, 0.126f));
            lrt.anchorMax = new Vector2(0.5f, UIStyleHelper.Pick(0.132f, 0.120f, 0.126f));
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.sizeDelta = new Vector2(UIStyleHelper.Pick(360f, 470f, 420f), UIStyleHelper.Pick(56f, 72f, 64f));
            _pageTutorialText = _pageTutorialBtn.GetComponentInChildren<TMP_Text>();

            _tutorialAvailabilityHint = UIStyleHelper.CreateText("TutHint", tray.transform,
                "提示：新手教学关采用独立 4 人实景牌局，不会覆盖你的正式对局存档，也不计入战绩胜率。",
                13.5f, UIStyleHelper.TextMuted, TextAlignmentOptions.Center, useSerif: true);
            if (UIStyleHelper.IsMobile) UIStyleHelper.ApplyAutoSize(_tutorialAvailabilityHint, 11.5f, 13.5f);
            _tutorialAvailabilityHint.rectTransform.anchorMin = new Vector2(0.06f, 0.028f);
            _tutorialAvailabilityHint.rectTransform.anchorMax = new Vector2(0.94f, 0.110f);
            _tutorialAvailabilityHint.rectTransform.offsetMin = Vector2.zero;
            _tutorialAvailabilityHint.rectTransform.offsetMax = Vector2.zero;

            return page.gameObject;
        }

        private void SelectTab(int index, bool playClickSound)
        {
            if (playClickSound) AudioManager.EnsureInstance().PlayUiClick();
            _currentTab = Mathf.Clamp(index, 0, _tabPages.Length - 1);

            for (int i = 0; i < _tabPages.Length; i++)
            {
                bool active = i == _currentTab;
                if (_tabPages[i] != null) _tabPages[i].SetActive(active);
                if (_tabImages[i] != null)
                {
                    _tabImages[i].color = active
                        ? new Color(1.24f, 1.07f, 0.80f, 1f)
                        : new Color(0.72f, 0.68f, 0.64f, 0.88f);
                }
                if (_tabTexts[i] != null)
                {
                    _tabTexts[i].color = active ? UIStyleHelper.AccentGold : UIStyleHelper.TextMuted;
                }
            }

            if (_artTitleImg != null)
            {
                var sp = ResourceLoader.LoadUISprite(_currentTab == TabCodex ? "ui_arttitle_codex" : "ui_arttitle_rules");
                if (sp != null) _artTitleImg.sprite = sp;
            }

            // 「新手教学关」页签内已有醒目的大主按钮，底栏自动隐藏重复的教学入口以保持版面精炼
            if (_footerTutorialBtn != null)
            {
                _footerTutorialBtn.gameObject.SetActive(_currentTab != TabTutorial);
            }
        }

        private void TriggerTutorialLaunch()
        {
            if (!_allowTutorialLaunch) return;
            AudioManager.EnsureInstance().PlayUiClick();
            Close();
            _onLaunchTutorial?.Invoke();
        }

        private static Color GetCodexPlateTint(CardType type)
        {
            switch (type)
            {
                case CardType.Prisoner:
                case CardType.Accomplice:
                    return new Color(0.34f, 0.17f, 0.17f, 0.96f);
                case CardType.InfectedPerson:
                    return new Color(0.17f, 0.27f, 0.22f, 0.96f);
                case CardType.Alien:
                    return new Color(0.24f, 0.19f, 0.31f, 0.96f);
                case CardType.HomeGoer:
                    return new Color(0.20f, 0.24f, 0.30f, 0.96f);
                default:
                    return new Color(0.24f, 0.21f, 0.18f, 0.96f);
            }
        }
    }
}
