using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    public sealed class TurnActionChoice
    {
        public int CardInstanceId;
        public PlayActionType ActionType;
        public int TargetPlayerId = -1; // 仅 PlayActionType.Doubt 时必填
        public string DialogueLine;
        public string ReasoningHint;
    }

    public enum ZonePickKind
    {
        OtherFaceUpNonHealthCare = 0,
        AnyDoubtCard = 1,
        PreservationSlot = 2
    }

    public sealed class ZoneCardOption
    {
        public int CardInstanceId;
        public int OwnerPlayerId; // 调和区为 -1
        public int SlotIndex;
        public bool IsFaceUp;
        public CardType? KnownTypeForViewer;
    }

    public sealed class ZonePickContext
    {
        public ZonePickKind Kind;
        public string Prompt;
        public List<ZoneCardOption> Options = new List<ZoneCardOption>();
    }

    public enum PrivateRevealKind
    {
        BookPreservationCards = 0,
        DisciplineTargetHand = 1,
        TopStudentResponders = 2,
        YoungLadyDrawnCard = 3
    }

    public sealed class PrivateRevealInfo
    {
        public PrivateRevealKind Kind;
        public int ViewerPlayerId;
        public int TargetPlayerId = -1;
        public string Title;
        public string Body;
        public List<CardInstance> RevealedCards = new List<CardInstance>();
        public List<int> ResponderPlayerIds = new List<int>();
    }

    /// <summary>
    /// 统一玩家决策接口：当前由 HumanPlayerAgent 与 MemoryAIPlayerAgent 实现，
    /// 未来局域网联机仅需新增 LanNetworkPlayerAgent 即可零改动接入 GameRulesEngine。
    /// </summary>
    public interface IPlayerAgent
    {
        int PlayerId { get; }

        void RequestTurnAction(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            Action<TurnActionChoice> onChosen);

        void RequestSelectTargetPlayer(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            string prompt,
            List<int> candidatePlayerIds,
            Action<int> onChosen);

        void RequestSelectHandCard(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            string prompt,
            List<int> candidateCardIds,
            bool allowSkip,
            Action<int> onChosen); // 返回 -1 表示跳过

        void RequestSelectZoneCard(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            ZonePickContext context,
            bool allowSkip,
            Action<int> onChosen); // 返回选中的 CardInstanceId，-1 表示跳过

        void RequestAlienBluff(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            int topStudentUserId,
            Action<bool> onChosen);

        void NotifyPrivateInfo(
            PrivateRevealInfo info,
            Action onAcknowledged);
    }
}
