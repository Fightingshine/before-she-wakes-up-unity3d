using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    /// <summary>
    /// 3 / 4 / 5 / 6 人官方牌库、手牌张数、调和阈值与 3D 场景预设。
    /// 所有人数变体均源自盒装 25 张完整牌库。
    /// </summary>
    public sealed class MatchRulePreset
    {
        public int PlayerCount { get; }
        public int DeckSize => DeckTypes.Count;
        public int InitialHandSize { get; }
        public int DefaultPreservationThreshold { get; }
        public int MaxTurnLimit { get; }
        public string SceneName { get; }
        public string RoomTitle { get; }
        public string RoomSubtitle { get; }
        public IReadOnlyList<CardType> DeckTypes { get; }

        private MatchRulePreset(
            int playerCount,
            int initialHandSize,
            int defaultPreservationThreshold,
            int maxTurnLimit,
            string sceneName,
            string roomTitle,
            string roomSubtitle,
            IReadOnlyList<CardType> deckTypes)
        {
            PlayerCount = playerCount;
            InitialHandSize = initialHandSize;
            DefaultPreservationThreshold = defaultPreservationThreshold;
            MaxTurnLimit = maxTurnLimit;
            SceneName = sceneName;
            RoomTitle = roomTitle;
            RoomSubtitle = roomSubtitle;
            DeckTypes = deckTypes;
        }

        public static readonly MatchRulePreset ThreePlayer = new MatchRulePreset(
            playerCount: 3,
            initialHandSize: 6,
            defaultPreservationThreshold: 6,
            maxTurnLimit: 60,
            sceneName: "TabletopScene_3P",
            roomTitle: "旧校舍保健暗室",
            roomSubtitle: "3人局 · 18张牌(各6张) · 调和 ≥ 6 点",
            deckTypes: BuildDeckTypes(
                president: 1, monitor: 2, topStudent: 1, youngLady: 2, news: 2,
                book: 2, discipline: 2, healthCare: 2, homeGoer: 1,
                prisoner: 1, accomplice: 0, infected: 1, alien: 1));

        public static readonly MatchRulePreset FourPlayer = new MatchRulePreset(
            playerCount: 4,
            initialHandSize: 6,
            defaultPreservationThreshold: CardSpec.OfficialFourPlayerPreservationThreshold,
            maxTurnLimit: 60,
            sceneName: "TabletopScene",
            roomTitle: "深夜自习室",
            roomSubtitle: "4人局 · 24张牌(各6张) · 调和 ≥ 8 点",
            deckTypes: BuildDeckTypes(
                president: 1, monitor: 2, topStudent: 2, youngLady: 3, news: 3,
                book: 2, discipline: 3, healthCare: 2, homeGoer: 2,
                prisoner: 1, accomplice: 1, infected: 1, alien: 1));

        public static readonly MatchRulePreset FivePlayer = new MatchRulePreset(
            playerCount: 5,
            initialHandSize: 5,
            defaultPreservationThreshold: 8,
            maxTurnLimit: 75,
            sceneName: "TabletopScene_5P",
            roomTitle: "钟楼图书阅览室",
            roomSubtitle: "5人局 · 25张全盒(各5张) · 调和 ≥ 8 点",
            deckTypes: BuildDeckTypes(
                president: 1, monitor: 2, topStudent: 2, youngLady: 3, news: 3,
                book: 3, discipline: 3, healthCare: 2, homeGoer: 2,
                prisoner: 1, accomplice: 1, infected: 1, alien: 1));

        public static readonly MatchRulePreset SixPlayer = new MatchRulePreset(
            playerCount: 6,
            initialHandSize: 4,
            defaultPreservationThreshold: 7,
            maxTurnLimit: 90,
            sceneName: "TabletopScene_6P",
            roomTitle: "学生会档案礼堂",
            roomSubtitle: "6人局 · 24张牌(各4张) · 调和 ≥ 7 点",
            deckTypes: BuildDeckTypes(
                president: 1, monitor: 2, topStudent: 2, youngLady: 3, news: 3,
                book: 2, discipline: 3, healthCare: 2, homeGoer: 2,
                prisoner: 1, accomplice: 1, infected: 1, alien: 1));

        public static readonly IReadOnlyList<MatchRulePreset> AllPresets = Array.AsReadOnly(new[]
        {
            ThreePlayer,
            FourPlayer,
            FivePlayer,
            SixPlayer
        });

        public static bool IsSupported(int playerCount)
        {
            return playerCount >= GameState.MinPlayerCount && playerCount <= GameState.MaxPlayerCount;
        }

        public static int ClampPlayerCount(int playerCount)
        {
            if (playerCount < GameState.MinPlayerCount) return GameState.MinPlayerCount;
            if (playerCount > GameState.MaxPlayerCount) return GameState.MaxPlayerCount;
            return playerCount;
        }

        public static MatchRulePreset ForPlayerCount(int playerCount)
        {
            switch (playerCount)
            {
                case 3: return ThreePlayer;
                case 4: return FourPlayer;
                case 5: return FivePlayer;
                case 6: return SixPlayer;
                default:
                    throw new ArgumentOutOfRangeException(nameof(playerCount), $"仅支持 3 至 6 人局，当前收到：{playerCount}。");
            }
        }

        public static string GetSceneName(int playerCount)
        {
            return ForPlayerCount(ClampPlayerCount(playerCount)).SceneName;
        }

        public static int ResolvePlayerCountFromSceneName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return GameState.DefaultPlayerCount;
            if (string.Equals(sceneName, ThreePlayer.SceneName, StringComparison.OrdinalIgnoreCase)) return 3;
            if (string.Equals(sceneName, FivePlayer.SceneName, StringComparison.OrdinalIgnoreCase)) return 5;
            if (string.Equals(sceneName, SixPlayer.SceneName, StringComparison.OrdinalIgnoreCase)) return 6;
            return 4;
        }

        public static List<CardInstance> CreateDeck(int playerCount)
        {
            var preset = ForPlayerCount(playerCount);
            var deck = new List<CardInstance>(preset.DeckTypes.Count);
            for (int i = 0; i < preset.DeckTypes.Count; i++)
                deck.Add(CardInstance.Create(i + 1, preset.DeckTypes[i]));
            return deck;
        }

        public List<CardInstance> CreateDeck()
        {
            return CreateDeck(PlayerCount);
        }

        public CardType[] CopyDeckTypes()
        {
            var arr = new CardType[DeckTypes.Count];
            for (int i = 0; i < DeckTypes.Count; i++) arr[i] = DeckTypes[i];
            return arr;
        }

        private static IReadOnlyList<CardType> BuildDeckTypes(
            int president, int monitor, int topStudent, int youngLady, int news,
            int book, int discipline, int healthCare, int homeGoer,
            int prisoner, int accomplice, int infected, int alien)
        {
            var list = new List<CardType>(25);
            Append(list, CardType.President, president);
            Append(list, CardType.Monitor, monitor);
            Append(list, CardType.TopStudent, topStudent);
            Append(list, CardType.YoungLady, youngLady);
            Append(list, CardType.News, news);
            Append(list, CardType.Book, book);
            Append(list, CardType.Discipline, discipline);
            Append(list, CardType.HealthCare, healthCare);
            Append(list, CardType.HomeGoer, homeGoer);
            Append(list, CardType.Prisoner, prisoner);
            Append(list, CardType.Accomplice, accomplice);
            Append(list, CardType.InfectedPerson, infected);
            Append(list, CardType.Alien, alien);
            return list.AsReadOnly();
        }

        private static void Append(List<CardType> list, CardType type, int count)
        {
            for (int i = 0; i < count; i++) list.Add(type);
        }
    }
}
