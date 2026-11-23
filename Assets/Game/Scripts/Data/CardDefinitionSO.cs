using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Data
{
    [CreateAssetMenu(fileName = "CardDef", menuName = "冰冷的她/卡牌配置 (CardDefinitionSO)")]
    public class CardDefinitionSO : ScriptableObject
    {
        [Header("基础属性")]
        public CardType CardType;
        public string DisplayName;
        public int Value;
        public Faction Faction;
        [Range(1, 5)] public int VictoryPriority = 4;

        [Header("视觉配置")]
        public string ArtResourcePath;
        public Color FactionColor = new Color(0.28f, 0.56f, 0.78f, 1f);

        [Header("文本描述")]
        public string ShortAbility;
        [TextArea(2, 5)] public string FullAbility;
        public string VictoryRule;

        public void PopulateFromSpec(CardSpec spec)
        {
            CardType = spec.Type;
            DisplayName = spec.DisplayName;
            Value = spec.Value;
            Faction = spec.Faction;
            VictoryPriority = spec.VictoryPriority;
            ArtResourcePath = "CardArt/" + spec.ArtKey;
            ShortAbility = spec.ShortAbility;
            FullAbility = spec.FullAbility;
            VictoryRule = spec.VictoryRule;
            FactionColor = GetDefaultFactionColor(spec.Faction);
        }

        public static Color GetDefaultFactionColor(Faction faction)
        {
            switch (faction)
            {
                case Faction.Student: return new Color(0.26f, 0.52f, 0.78f, 1f);
                case Faction.Criminal: return new Color(0.76f, 0.18f, 0.22f, 1f);
                case Faction.Accomplice: return new Color(0.62f, 0.22f, 0.34f, 1f);
                case Faction.Infected: return new Color(0.24f, 0.62f, 0.38f, 1f);
                case Faction.Alien: return new Color(0.56f, 0.42f, 0.78f, 1f);
                case Faction.HomeGoer: return new Color(0.76f, 0.62f, 0.26f, 1f);
                default: return Color.gray;
            }
        }
    }
}
