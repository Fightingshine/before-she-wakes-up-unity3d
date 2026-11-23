using System.Collections.Generic;
using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Data
{
    [CreateAssetMenu(fileName = "CardCatalog", menuName = "冰冷的她/卡牌图鉴目录 (CardCatalogSO)")]
    public class CardCatalogSO : ScriptableObject
    {
        public string CardBackResourcePath = "CardArt/card_back";
        public string PreservationMatResourcePath = "CardArt/preservation_mat";
        public List<CardDefinitionSO> Definitions = new List<CardDefinitionSO>();

        private Dictionary<CardType, CardDefinitionSO> _lookup;

        public CardDefinitionSO GetDefinition(CardType type)
        {
            if (_lookup == null || _lookup.Count != Definitions.Count)
            {
                _lookup = new Dictionary<CardType, CardDefinitionSO>();
                for (int i = 0; i < Definitions.Count; i++)
                {
                    if (Definitions[i] != null)
                        _lookup[Definitions[i].CardType] = Definitions[i];
                }
            }

            if (_lookup.TryGetValue(type, out var def)) return def;
            return null;
        }
    }
}
