using System;
using System.Collections.Generic;
using ColdHer.Core;

namespace ColdHer.Lan
{
    internal sealed class LanRemotePlayerAgent : IPlayerAgent
    {
        private readonly LanMatchHost _host;
        private readonly MemoryAIPlayerAgent _ai;

        public int PlayerId => _ai.PlayerId;

        public LanRemotePlayerAgent(LanMatchHost host, MemoryAIPlayerAgent ai)
        {
            _host = host;
            _ai = ai;
        }

        public void RequestTurnAction(GameState state, PlayerKnowledgeTracker knowledge, Action<TurnActionChoice> onChosen)
        {
            _host.RequestDecision(PlayerId, LanDecisionKind.TurnAction, "请选择手牌和出牌方式。", window =>
            {
                var hand = state.Players[PlayerId].Hand;
                for (int slot = 0; slot < hand.Count; slot++)
                {
                    var card = hand[slot];
                    if (card.Type == CardType.Prisoner) continue;

                    AddTurnOption(window, card, slot, PlayActionType.FaceUpSkill, -1, onChosen);
                    AddTurnOption(window, card, slot, PlayActionType.Preservation, -1, onChosen);
                    for (int target = 0; target < GameState.PlayerCount; target++)
                        if (target != PlayerId)
                            AddTurnOption(window, card, slot, PlayActionType.Doubt, target, onChosen);
                }
            }, () => _ai.RequestTurnAction(state, knowledge, onChosen));
        }

        public void RequestSelectTargetPlayer(GameState state, PlayerKnowledgeTracker knowledge,
            string prompt, List<int> candidatePlayerIds, Action<int> onChosen)
        {
            _host.RequestDecision(PlayerId, LanDecisionKind.TargetPlayer, prompt, window =>
            {
                foreach (int seat in candidatePlayerIds)
                    window.Add(new LanDecisionOption { TargetSeat = seat }, () => onChosen(seat));
            }, () => _ai.RequestSelectTargetPlayer(state, knowledge, prompt, candidatePlayerIds, onChosen));
        }

        public void RequestSelectHandCard(GameState state, PlayerKnowledgeTracker knowledge,
            string prompt, List<int> candidateCardIds, bool allowSkip, Action<int> onChosen)
        {
            _host.RequestDecision(PlayerId, LanDecisionKind.HandCard, prompt, window =>
            {
                var hand = state.Players[PlayerId].Hand;
                for (int slot = 0; slot < hand.Count; slot++)
                {
                    var card = hand[slot];
                    int id = card.InstanceId;
                    if (candidateCardIds.Contains(id))
                        window.Add(new LanDecisionOption
                        {
                            Zone = (int)CardZone.Hand,
                            OwnerSeat = PlayerId,
                            SlotIndex = slot,
                            CardType = (int)card.Type
                        }, () => onChosen(id));
                }
                AddSkip(window, allowSkip, onChosen);
            }, () => _ai.RequestSelectHandCard(state, knowledge, prompt, candidateCardIds, allowSkip, onChosen));
        }

        public void RequestSelectZoneCard(GameState state, PlayerKnowledgeTracker knowledge,
            ZonePickContext context, bool allowSkip, Action<int> onChosen)
        {
            CardZone zone = context.Kind switch
            {
                ZonePickKind.PreservationSlot => CardZone.Preservation,
                ZonePickKind.AnyDoubtCard => CardZone.Doubt,
                ZonePickKind.OtherFaceUpNonHealthCare => CardZone.FaceUp,
                _ => throw new ArgumentOutOfRangeException(nameof(context))
            };
            _host.RequestDecision(PlayerId, LanDecisionKind.ZoneCard, context.Prompt, window =>
            {
                foreach (var card in context.Options)
                {
                    int id = card.CardInstanceId;
                    window.Add(new LanDecisionOption
                    {
                        Zone = (int)zone,
                        OwnerSeat = card.OwnerPlayerId,
                        SlotIndex = card.SlotIndex,
                        CardType = card.KnownTypeForViewer.HasValue ? (int)card.KnownTypeForViewer.Value : -1
                    }, () => onChosen(id));
                }
                AddSkip(window, allowSkip, onChosen);
            }, () => _ai.RequestSelectZoneCard(state, knowledge, context, allowSkip, onChosen), (int)context.Kind);
        }

        public void RequestAlienBluff(GameState state, PlayerKnowledgeTracker knowledge, int topStudentUserId,
            Action<bool> onChosen)
        {
            _host.RequestDecision(PlayerId, LanDecisionKind.AlienBluff, "【外星人】是否伪装回应优等生？", window =>
            {
                window.Add(new LanDecisionOption { TargetSeat = topStudentUserId, Bluff = 0 }, () => onChosen(false));
                window.Add(new LanDecisionOption { TargetSeat = topStudentUserId, Bluff = 1 }, () => onChosen(true));
            }, () => _ai.RequestAlienBluff(state, knowledge, topStudentUserId, onChosen));
        }

        public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged) =>
            _host.DeliverPrivateInfo(PlayerId, info, onAcknowledged);

        private void AddTurnOption(LanDecisionWindow window, CardInstance card, int slot, PlayActionType action,
            int target, Action<TurnActionChoice> onChosen)
        {
            var choice = new TurnActionChoice { CardInstanceId = card.InstanceId, ActionType = action, TargetPlayerId = target };
            window.Add(new LanDecisionOption
            {
                Zone = (int)CardZone.Hand,
                OwnerSeat = PlayerId,
                SlotIndex = slot,
                CardType = (int)card.Type,
                ActionType = (int)action,
                TargetSeat = target
            }, () => onChosen(choice));
        }

        private static void AddSkip(LanDecisionWindow window, bool allowSkip, Action<int> onChosen)
        {
            if (allowSkip) window.Add(new LanDecisionOption { IsSkip = true }, () => onChosen(-1));
        }
    }
}
