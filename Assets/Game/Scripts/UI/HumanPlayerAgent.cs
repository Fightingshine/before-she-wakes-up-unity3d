using System;
using System.Collections.Generic;
using ColdHer.Core;
using ColdHer.Presentation;

namespace ColdHer.UI
{
    /// <summary>
    /// 人类玩家的 IPlayerAgent 实现：连接规则引擎与 3D 射线选牌、HUD 操作栏和技能弹窗。
    /// </summary>
    public sealed class HumanPlayerAgent : IPlayerAgent
    {
        public int PlayerId { get; }
        public bool IsAwaitingTurnAction { get; private set; }

        private readonly TabletopDirector _director;
        private readonly GameHUDController _hud;
        private readonly SkillPromptModal _modal;
        private Action<TurnActionChoice> _pendingTurnCallback;

        public HumanPlayerAgent(int playerId, TabletopDirector director, GameHUDController hud, SkillPromptModal modal)
        {
            PlayerId = playerId;
            _director = director;
            _hud = hud;
            _modal = modal;
        }

        public void RequestTurnAction(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            Action<TurnActionChoice> onChosen)
        {
            IsAwaitingTurnAction = true;
            _pendingTurnCallback = onChosen;
            _director.SetHumanTurnInteractive(true);
            if (_hud != null)
            {
                _hud.ShowToast("你的回合：点击下方 3D 手牌选择【正面技能 / 调和 / 怀疑】");
            }
        }

        public void SubmitTurnAction(TurnActionChoice choice)
        {
            if (!IsAwaitingTurnAction || _pendingTurnCallback == null) return;
            IsAwaitingTurnAction = false;
            var cb = _pendingTurnCallback;
            _pendingTurnCallback = null;
            _director.SetHumanTurnInteractive(false);
            if (_hud != null) _hud.HideToast();
            cb.Invoke(choice);
        }

        public void RequestSelectTargetPlayer(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            string prompt,
            List<int> candidatePlayerIds,
            Action<int> onChosen)
        {
            _director.SetHumanTurnInteractive(false);
            // 直接开启 3D 人物点选（风纪委员/大小姐/班长/共犯等无需弹窗挡住画面，直接点击人物或铭牌即可选择）
            _director.BeginHumanPlayerTargetSelection(prompt, candidatePlayerIds, chosenId =>
            {
                onChosen?.Invoke(chosenId);
            });
        }

        public void RequestSelectHandCard(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            string prompt,
            List<int> candidateCardIds,
            bool allowSkip,
            Action<int> onChosen)
        {
            _director.SetHumanTurnInteractive(false);
            _modal.ShowSelectHandCard(state, PlayerId, prompt, candidateCardIds, allowSkip, chosenCardId =>
            {
                onChosen?.Invoke(chosenCardId);
            });
        }

        public void RequestSelectZoneCard(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            ZonePickContext context,
            bool allowSkip,
            Action<int> onChosen)
        {
            _director.SetHumanTurnInteractive(false);
            _modal.ShowSelectZoneCard(state, context, allowSkip, chosenCardId =>
            {
                onChosen?.Invoke(chosenCardId);
            });
        }

        public void RequestAlienBluff(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            int topStudentUserId,
            Action<bool> onChosen)
        {
            _director.SetHumanTurnInteractive(false);
            string userName = state.Players[topStudentUserId].SeatName;
            _modal.ShowAlienBluffPrompt(userName, wantBluff =>
            {
                onChosen?.Invoke(wantBluff);
            });
        }

        public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged)
        {
            _director.SetHumanTurnInteractive(false);
            _modal.ShowPrivateReveal(info, () =>
            {
                onAcknowledged?.Invoke();
            });
        }
    }
}
