using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class KnownCardEntryDto
    {
        public int ViewerId;
        public int CardInstanceId;
        public CardType KnownType;
    }

    [Serializable]
    public sealed class TopStudentMemoryDto
    {
        public int ViewerId;
        public int ResponderPlayerId;
        public bool Responded;
    }

    [Serializable]
    public sealed class KnowledgeTrackerDto
    {
        public List<KnownCardEntryDto> KnownCards = new List<KnownCardEntryDto>();
        public List<TopStudentMemoryDto> TopStudentResponses = new List<TopStudentMemoryDto>();
    }

    public sealed class PlayerKnowledgeTracker
    {
        private readonly Dictionary<int, CardType>[] _knownCards = new Dictionary<int, CardType>[GameState.PlayerCount];
        private readonly Dictionary<int, bool>[] _topStudentResponses = new Dictionary<int, bool>[GameState.PlayerCount];

        public PlayerKnowledgeTracker()
        {
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                _knownCards[i] = new Dictionary<int, CardType>();
                _topStudentResponses[i] = new Dictionary<int, bool>();
            }
        }

        public void Clear()
        {
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                _knownCards[i].Clear();
                _topStudentResponses[i].Clear();
            }
        }

        public void ObserveCard(int viewerId, CardInstance card)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount || card == null) return;
            _knownCards[viewerId][card.InstanceId] = card.Type;
        }

        public void ObserveAll(int viewerId, IList<CardInstance> cards)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount || cards == null) return;
            for (int i = 0; i < cards.Count; i++)
            {
                _knownCards[viewerId][cards[i].InstanceId] = cards[i].Type;
            }
        }

        public void ObserveByAll(CardInstance card)
        {
            if (card == null) return;
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                _knownCards[i][card.InstanceId] = card.Type;
            }
        }

        public void ForgetCard(int viewerId, int cardInstanceId)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount) return;
            _knownCards[viewerId].Remove(cardInstanceId);
        }

        public void ForgetCardForAllExcept(int cardInstanceId, int keepViewerId = -1, int keepViewerId2 = -1)
        {
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                if (i == keepViewerId || i == keepViewerId2) continue;
                _knownCards[i].Remove(cardInstanceId);
            }
        }

        public void InvalidateHandMemoriesForOthers(int ownerPlayerId, IList<CardInstance> hand, int exceptViewerId = -1)
        {
            if (hand == null) return;
            for (int v = 0; v < GameState.PlayerCount; v++)
            {
                if (v == ownerPlayerId || v == exceptViewerId) continue;
                for (int i = 0; i < hand.Count; i++)
                {
                    _knownCards[v].Remove(hand[i].InstanceId);
                }
            }
        }

        public bool TryGetKnownType(int viewerId, int cardInstanceId, out CardType type)
        {
            if (viewerId >= 0 && viewerId < GameState.PlayerCount)
            {
                return _knownCards[viewerId].TryGetValue(cardInstanceId, out type);
            }
            type = default;
            return false;
        }

        public void RecordTopStudentResponse(int viewerId, int responderPlayerId, bool responded)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount) return;
            _topStudentResponses[viewerId][responderPlayerId] = responded;
        }

        public bool DidPlayerRespondToTopStudent(int viewerId, int targetPlayerId)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount) return false;
            return _topStudentResponses[viewerId].TryGetValue(targetPlayerId, out bool val) && val;
        }

        public void ClearTopStudentResponsesForAll()
        {
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                _topStudentResponses[i].Clear();
            }
        }

        public KnowledgeTrackerDto ExportDto()
        {
            var dto = new KnowledgeTrackerDto();
            for (int v = 0; v < GameState.PlayerCount; v++)
            {
                foreach (var kv in _knownCards[v])
                {
                    dto.KnownCards.Add(new KnownCardEntryDto
                    {
                        ViewerId = v,
                        CardInstanceId = kv.Key,
                        KnownType = kv.Value
                    });
                }

                foreach (var kv in _topStudentResponses[v])
                {
                    dto.TopStudentResponses.Add(new TopStudentMemoryDto
                    {
                        ViewerId = v,
                        ResponderPlayerId = kv.Key,
                        Responded = kv.Value
                    });
                }
            }
            return dto;
        }

        public void ImportDto(KnowledgeTrackerDto dto)
        {
            Clear();
            if (dto == null) return;

            if (dto.KnownCards != null)
            {
                for (int i = 0; i < dto.KnownCards.Count; i++)
                {
                    var item = dto.KnownCards[i];
                    if (item.ViewerId >= 0 && item.ViewerId < GameState.PlayerCount)
                    {
                        _knownCards[item.ViewerId][item.CardInstanceId] = item.KnownType;
                    }
                }
            }

            if (dto.TopStudentResponses != null)
            {
                for (int i = 0; i < dto.TopStudentResponses.Count; i++)
                {
                    var item = dto.TopStudentResponses[i];
                    if (item.ViewerId >= 0 && item.ViewerId < GameState.PlayerCount)
                    {
                        _topStudentResponses[item.ViewerId][item.ResponderPlayerId] = item.Responded;
                    }
                }
            }
        }
    }
}
