using System;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class PublicActionRecord
    {
        public int TurnCount;
        public int ActorPlayerId;
        public int TargetPlayerId = -1;
        public PlayActionType ActionType;
        public bool HasPublicCardType;
        public CardType PublicCardType;

        public PublicActionRecord Clone()
        {
            return new PublicActionRecord
            {
                TurnCount = TurnCount,
                ActorPlayerId = ActorPlayerId,
                TargetPlayerId = TargetPlayerId,
                ActionType = ActionType,
                HasPublicCardType = HasPublicCardType,
                PublicCardType = PublicCardType
            };
        }
    }
}
