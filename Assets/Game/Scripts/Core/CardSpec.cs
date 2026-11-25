using System.Collections.Generic;

namespace ColdHer.Core
{
    public sealed class CardSpec
    {
        public CardType Type { get; }
        public string DisplayName { get; }
        public string ArtKey { get; }
        public int Value { get; }
        public int CopiesInFourPlayer { get; }
        public Faction Faction { get; }
        public int VictoryPriority { get; }
        public string ShortAbility { get; }
        public string FullAbility { get; }
        public string VictoryRule { get; }

        public CardSpec(
            CardType type,
            string displayName,
            string artKey,
            int value,
            int copiesInFourPlayer,
            Faction faction,
            int victoryPriority,
            string shortAbility,
            string fullAbility,
            string victoryRule)
        {
            Type = type;
            DisplayName = displayName;
            ArtKey = artKey;
            Value = value;
            CopiesInFourPlayer = copiesInFourPlayer;
            Faction = faction;
            VictoryPriority = victoryPriority;
            ShortAbility = shortAbility;
            FullAbility = fullAbility;
            VictoryRule = victoryRule;
        }

        public const int OfficialFullBoxDeckSize = 25;
        public const int OfficialFourPlayerDeckSize = 24;
        public const int OfficialFourPlayerPreservationThreshold = 8;

        public int CopiesInFullBox => Type == CardType.Book ? 3 : CopiesInFourPlayer;

        private static readonly Dictionary<CardType, CardSpec> SpecMap = new Dictionary<CardType, CardSpec>
        {
            {
                CardType.President,
                new CardSpec(
                    CardType.President, "学生会长", "president", 3, 1, Faction.Student, 4,
                    "起始玩家；正面无效果",
                    "持有此牌的玩家成为首回合先手。正面打出时不会产生任何效果。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.Monitor,
                new CardSpec(
                    CardType.Monitor, "班长", "monitor", 2, 2, Faction.Student, 4,
                    "与一名未锁定玩家各选 1 张手牌互换",
                    "选择 1 名手牌 ≥ 2 张的其他玩家，双方各选 1 张手牌背面互换（若其余人均锁定底牌则落空）。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.TopStudent,
                new CardSpec(
                    CardType.TopStudent, "优等生", "top_student", 2, 2, Faction.Student, 4,
                    "秘密查明犯人（外星人可伪装）",
                    "除你以外，持有【犯人】的玩家必须秘密回应；持有【外星人】的玩家也可选择伪装回应。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.YoungLady,
                new CardSpec(
                    CardType.YoungLady, "大小姐", "young_lady", 1, 3, Faction.Student, 4,
                    "随机抽他方 1 张手牌再还 1 张",
                    "选择 1 名手牌 ≥ 2 张的其他玩家，随机抽取 1 张手牌查看，再选 1 张手牌背面返还（可返还原牌）。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.News,
                new CardSpec(
                    CardType.News, "新闻部", "news", 1, 3, Faction.Student, 4,
                    "未锁定玩家各选 1 张牌传给左手边",
                    "所有未锁定底牌的玩家各自选择 1 张手牌，同时背面传给左手边下一位未锁定玩家（跳过仅剩 1 张底牌者）。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.Book,
                new CardSpec(
                    CardType.Book, "图书委员", "book", 1, 2, Faction.Student, 4,
                    "秘密查看调和区全部卡牌（4人局移出1张）",
                    "你可以秘密查看当前放在中央调和位置的所有扣置卡牌（不改变摆放顺序）。官方 4 人局从 3 张中移出 1 张，使用 2 张。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.Discipline,
                new CardSpec(
                    CardType.Discipline, "风纪委员", "discipline", 1, 3, Faction.Student, 4,
                    "秘密查看一名玩家的全部手牌",
                    "选择 1 名其他玩家，秘密查看其当前持有的所有手牌（可查看已锁定最后 1 张底牌的玩家）。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.HealthCare,
                new CardSpec(
                    CardType.HealthCare, "保健委员", "health_care", 1, 2, Faction.Student, 4,
                    "拾取他方 1 张正面非保健牌",
                    "选择 1 张其他玩家已正面打出的非【保健委员】卡牌，将其加入自己的手牌。",
                    "优先 4：调和成功即可获胜")
            },
            {
                CardType.HomeGoer,
                new CardSpec(
                    CardType.HomeGoer, "归宅部", "home_goer", 0, 2, Faction.HomeGoer, 5,
                    "可将 1 张手牌与调和区 1 张盲换",
                    "你可以选择自己 1 张手牌（含犯人），与调和区 1 张扣置牌交换，也可放弃交换。",
                    "优先 5：没有任何更高优先者获胜即胜")
            },
            {
                CardType.Prisoner,
                new CardSpec(
                    CardType.Prisoner, "犯人", "prisoner", 0, 1, Faction.Criminal, 3,
                    "正反面均不可主动打出",
                    "这张牌无论正面还是反面都无法被主动使用（但可因其他卡牌技能效果被交换或移动）。",
                    "优先 3：不被监禁即可获胜")
            },
            {
                CardType.Accomplice,
                new CardSpec(
                    CardType.Accomplice, "共犯", "accomplice", 0, 1, Faction.Accomplice, 3,
                    "转移任意玩家面前 1 张怀疑牌",
                    "将 1 张放在任意玩家面前反面朝上的怀疑牌，转移到另 1 名其他玩家面前。",
                    "优先 3：犯人获胜即可共同获胜")
            },
            {
                CardType.InfectedPerson,
                new CardSpec(
                    CardType.InfectedPerson, "感染者", "infected_person", 0, 1, Faction.Infected, 2,
                    "下回合开始仍在场可拿调和区 1 牌",
                    "在你的下一回合开始时，若此牌仍正面留在你面前，可将调和区 1 张牌加入手牌（仅剩 2 张手牌时打出将因无下一回合而不触发）。",
                    "优先 2：调和失败即可获胜")
            },
            {
                CardType.Alien,
                new CardSpec(
                    CardType.Alien, "外星人", "alien", -1, 1, Faction.Alien, 1,
                    "优等生查凶时可伪装犯人回应",
                    "持有此牌时若他人使用【优等生】，可选择伪装为犯人回应；正面打出无效果。",
                    "优先 1：被监禁即可获胜")
            }
        };

        public static CardSpec Get(CardType type)
        {
            return SpecMap[type];
        }

        public static IReadOnlyList<CardSpec> AllSpecs()
        {
            var list = new List<CardSpec>(SpecMap.Count);
            foreach (var kv in SpecMap)
            {
                list.Add(kv.Value);
            }
            return list;
        }

        public static IReadOnlyList<CardType> StandardDeckTypes { get; } = BuildStandardDeckTypes();

        private static IReadOnlyList<CardType> BuildStandardDeckTypes()
        {
            var deck = new List<CardType>(OfficialFourPlayerDeckSize);
            CardType[] order =
            {
                CardType.President,
                CardType.Monitor,
                CardType.TopStudent,
                CardType.YoungLady,
                CardType.News,
                CardType.Book,
                CardType.Discipline,
                CardType.HealthCare,
                CardType.HomeGoer,
                CardType.Prisoner,
                CardType.Accomplice,
                CardType.InfectedPerson,
                CardType.Alien
            };

            foreach (var type in order)
            {
                var spec = SpecMap[type];
                for (int i = 0; i < spec.CopiesInFourPlayer; i++)
                {
                    deck.Add(type);
                }
            }

            return deck.AsReadOnly();
        }

        public static List<CardInstance> CreateStandardDeck()
        {
            var deck = new List<CardInstance>(StandardDeckTypes.Count);
            foreach (var type in StandardDeckTypes)
                deck.Add(CardInstance.Create(deck.Count + 1, type));
            return deck;
        }

        public static List<CardInstance> CreateDeckForPlayerCount(int playerCount)
        {
            return MatchRulePreset.CreateDeck(playerCount);
        }
    }
}
