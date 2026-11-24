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
        public const int PlayerCount = 4;

        public PlayerSeatState[] Players = new PlayerSeatState[PlayerCount];
        public List<CardInstance> PreservationZone = new List<CardInstance>();
        public int CurrentTurnPlayerId;
        public int TurnCount;
        public int PreservationThreshold = CardSpec.OfficialFourPlayerPreservationThreshold;
        public int MaxTurnLimit = 60;
        public int MatchSeed;
        // 空表示原有标准牌组。显式组成由开局配置提供，不从对局暗牌推断。
        public CardType[] ConfiguredDeckTypes;
        public GamePhase Phase = GamePhase.NotStarted;
        public List<string> ActionLogs = new List<string>();
        public List<PublicActionRecord> PublicActionHistory = new List<PublicActionRecord>();

        public static GameState CreateEmpty(int preservationThreshold = CardSpec.OfficialFourPlayerPreservationThreshold, int maxTurnLimit = 60)
        {
            var state = new GameState
            {
                PreservationThreshold = preservationThreshold,
                MaxTurnLimit = maxTurnLimit,
                Phase = GamePhase.NotStarted
            };

            string[] defaultNames = { "你", "林浅", "苏砚", "夏弥" };
            AIPersonality[] personalities =
            {
                AIPersonality.Human,
                AIPersonality.SteadyHarmonizer,
                AIPersonality.AggressiveSuspector,
                AIPersonality.CunningDisruptor
            };

            for (int i = 0; i < PlayerCount; i++)
            {
                state.Players[i] = new PlayerSeatState
                {
                    PlayerId = i,
                    SeatName = defaultNames[i],
                    IsHuman = i == 0,
                    Personality = personalities[i]
                };
            }

            return state;
        }

        public bool AllPlayersHaveOneCard()
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                if (Players[i].Hand.Count != 1) return false;
            }
            return true;
        }

        public CardInstance FindCardAnywhere(int instanceId)
        {
            for (int p = 0; p < PlayerCount; p++)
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
            for (int p = 0; p < PlayerCount; p++)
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
