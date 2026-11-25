using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class PlayerSeatState
    {
        public int PlayerId;
        public string SeatName;
        public string AvatarId;
        public bool IsHuman;
        public AIPersonality Personality;
        public List<CardInstance> Hand = new List<CardInstance>();
        public List<CardInstance> FaceUpCards = new List<CardInstance>();
        public List<CardInstance> DoubtCards = new List<CardInstance>();

        public CardInstance FindHandCard(int instanceId)
        {
            for (int i = 0; i < Hand.Count; i++)
            {
                if (Hand[i].InstanceId == instanceId) return Hand[i];
            }
            return null;
        }

        public bool HasHandCardType(CardType type)
        {
            for (int i = 0; i < Hand.Count; i++)
            {
                if (Hand[i].Type == type) return true;
            }
            return false;
        }
    }

    [Serializable]
    public sealed class GameState
    {
        public const int MinPlayerCount = 3;
        public const int DefaultPlayerCount = 4;
        public const int MaxPlayerCount = 6;
        public const int PlayerCount = 4;

        public int ConfiguredPlayerCount = DefaultPlayerCount;
        public PlayerSeatState[] Players = new PlayerSeatState[DefaultPlayerCount];
        public List<CardInstance> PreservationZone = new List<CardInstance>();
        public int CurrentTurnPlayerId;
        public int TurnCount;
        public int PreservationThreshold = CardSpec.OfficialFourPlayerPreservationThreshold;
        public int MaxTurnLimit = 60;
        public int MatchSeed;
        // 空表示默认 4 人标准牌组。多人数或自定义组成由开局配置提供，不从对局暗牌推断。
        public CardType[] ConfiguredDeckTypes;
        public GamePhase Phase = GamePhase.NotStarted;
        public List<string> ActionLogs = new List<string>();
        public List<PublicActionRecord> PublicActionHistory = new List<PublicActionRecord>();

        public int SeatCount => Players != null && Players.Length > 0
            ? Players.Length
            : (ConfiguredPlayerCount >= MinPlayerCount ? ConfiguredPlayerCount : DefaultPlayerCount);

        public static GameState CreateEmpty(
            int preservationThreshold = CardSpec.OfficialFourPlayerPreservationThreshold,
            int maxTurnLimit = 60,
            int playerCount = DefaultPlayerCount)
        {
            if (!MatchRulePreset.IsSupported(playerCount))
                throw new ArgumentOutOfRangeException(nameof(playerCount), $"仅支持 3 至 6 人局，当前收到：{playerCount}。");

            var state = new GameState
            {
                ConfiguredPlayerCount = playerCount,
                Players = new PlayerSeatState[playerCount],
                PreservationThreshold = preservationThreshold,
                MaxTurnLimit = maxTurnLimit,
                Phase = GamePhase.NotStarted
            };

            string[] defaultNames = { "你", "林浅", "苏砚", "夏弥", "白栖", "沈文" };
            AIPersonality[] aiCycle =
            {
                AIPersonality.SteadyHarmonizer,
                AIPersonality.AggressiveSuspector,
                AIPersonality.CunningDisruptor
            };

            for (int i = 0; i < playerCount; i++)
            {
                state.Players[i] = new PlayerSeatState
                {
                    PlayerId = i,
                    SeatName = i < defaultNames.Length ? defaultNames[i] : $"席位 {i + 1}",
                    IsHuman = i == 0,
                    Personality = i == 0 ? AIPersonality.Human : aiCycle[(i - 1) % aiCycle.Length]
                };
            }

            return state;
        }

        public bool AllPlayersHaveOneCard()
        {
            int count = SeatCount;
            for (int i = 0; i < count; i++)
            {
                if (Players[i].Hand.Count != 1) return false;
            }
            return true;
        }

        public CardInstance FindCardAnywhere(int instanceId)
        {
            int count = SeatCount;
            for (int p = 0; p < count; p++)
            {
                var seat = Players[p];
                for (int i = 0; i < seat.Hand.Count; i++)
                    if (seat.Hand[i].InstanceId == instanceId) return seat.Hand[i];
                for (int i = 0; i < seat.FaceUpCards.Count; i++)
                    if (seat.FaceUpCards[i].InstanceId == instanceId) return seat.FaceUpCards[i];
                for (int i = 0; i < seat.DoubtCards.Count; i++)
                    if (seat.DoubtCards[i].InstanceId == instanceId) return seat.DoubtCards[i];
            }

            for (int i = 0; i < PreservationZone.Count; i++)
                if (PreservationZone[i].InstanceId == instanceId) return PreservationZone[i];

            return null;
        }

        public int TotalCardCount()
        {
            int count = PreservationZone.Count;
            int seats = SeatCount;
            for (int p = 0; p < seats; p++)
            {
                count += Players[p].Hand.Count;
                count += Players[p].FaceUpCards.Count;
                count += Players[p].DoubtCards.Count;
            }
            return count;
        }

        public void AddPublicAction(int actorPlayerId, int targetPlayerId, PlayActionType actionType, CardType? publicCardType)
        {
            if (PublicActionHistory == null) PublicActionHistory = new List<PublicActionRecord>();
            PublicActionHistory.Add(new PublicActionRecord
            {
                TurnCount = TurnCount,
                ActorPlayerId = actorPlayerId,
                TargetPlayerId = targetPlayerId,
                ActionType = actionType,
                HasPublicCardType = publicCardType.HasValue,
                PublicCardType = publicCardType.GetValueOrDefault()
            });
        }
        public void AddLog(string line)
        {
            ActionLogs.Add(line);
        }
    }
}
