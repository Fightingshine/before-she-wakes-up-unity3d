using System;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class CardInstance
    {
        public int InstanceId;
        public CardType Type;
        public int Value;
        public CardZone Zone;
        public int OwnerPlayerId;
        public bool IsFaceUp;
        public bool HasTriggeredInfection;

        public CardSpec Spec => CardSpec.Get(Type);
        public Faction Faction => Spec.Faction;
        public int VictoryPriority => Spec.VictoryPriority;
        public string DisplayName => Spec.DisplayName;

        public static CardInstance Create(int instanceId, CardType type)
        {
            var spec = CardSpec.Get(type);
            return new CardInstance
            {
                InstanceId = instanceId,
                Type = type,
                Value = spec.Value,
                Zone = CardZone.Hand,
                OwnerPlayerId = -1,
                IsFaceUp = false,
                HasTriggeredInfection = false
            };
        }

        public CardInstance Clone()
        {
            return new CardInstance
            {
                InstanceId = InstanceId,
                Type = Type,
                Value = Value,
                Zone = Zone,
                OwnerPlayerId = OwnerPlayerId,
                IsFaceUp = IsFaceUp,
                HasTriggeredInfection = HasTriggeredInfection
            };
        }
    }
}
