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
    public sealed class TopStudentCheckDto
    {
        public int ViewerId;
        public int TurnCount;
        public int UserPlayerId;
        public List<int> RespondingPlayerIds = new List<int>();
        public List<int> NonRespondingPlayerIds = new List<int>();
    }

    [Serializable]
    public sealed class TopStudentCheckRecord
    {
        public int TurnCount { get; }
        public int UserPlayerId { get; }
        public IReadOnlyList<int> RespondingPlayerIds { get; }
        public IReadOnlyList<int> NonRespondingPlayerIds { get; }

        public TopStudentCheckRecord(int turnCount, int userPlayerId, IEnumerable<int> responders, IEnumerable<int> nonResponders)
        {
            TurnCount = turnCount;
            UserPlayerId = userPlayerId;
            RespondingPlayerIds = new List<int>(responders ?? Array.Empty<int>()).AsReadOnly();
            NonRespondingPlayerIds = new List<int>(nonResponders ?? Array.Empty<int>()).AsReadOnly();
        }
    }
    [Serializable]
    public sealed class KnowledgeTrackerDto
    {
        public List<KnownCardEntryDto> KnownCards = new List<KnownCardEntryDto>();
        public List<TopStudentMemoryDto> TopStudentResponses = new List<TopStudentMemoryDto>();
        public List<TopStudentCheckDto> TopStudentChecks = new List<TopStudentCheckDto>();
        public List<KnownCardEntryDto> UnlocatedKnownCards = new List<KnownCardEntryDto>();
    }

    public sealed class PlayerKnowledgeTracker
    {
        private readonly Dictionary<int, CardType>[] _knownCards = new Dictionary<int, CardType>[GameState.PlayerCount];
        private readonly Dictionary<int, bool>[] _topStudentResponses = new Dictionary<int, bool>[GameState.PlayerCount];
        private readonly HashSet<int>[] _unlocatedCards = new HashSet<int>[GameState.PlayerCount];
        private readonly List<TopStudentCheckRecord>[] _topStudentChecks = new List<TopStudentCheckRecord>[GameState.PlayerCount];

        public PlayerKnowledgeTracker()
        {
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                _knownCards[i] = new Dictionary<int, CardType>();
                _topStudentResponses[i] = new Dictionary<int, bool>();
                _unlocatedCards[i] = new HashSet<int>();
                _topStudentChecks[i] = new List<TopStudentCheckRecord>();
            }
        }

        public void Clear()
        {
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                _knownCards[i].Clear();
                _topStudentResponses[i].Clear();
                _topStudentChecks[i].Clear();
                _unlocatedCards[i].Clear();
            }
        }

        public void ObserveCard(int viewerId, CardInstance card)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount || card == null) return;
            _knownCards[viewerId][card.InstanceId] = card.Type;
            _unlocatedCards[viewerId].Remove(card.InstanceId);
        }

        public void ObserveUnlocatedCard(int viewerId, CardInstance card)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount || card == null) return;
            _knownCards[viewerId][card.InstanceId] = card.Type;
            _unlocatedCards[viewerId].Add(card.InstanceId);
        }

        public void ObserveAll(int viewerId, IList<CardInstance> cards)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount || cards == null) return;
            for (int i = 0; i < cards.Count; i++)
            {
                _knownCards[viewerId][cards[i].InstanceId] = cards[i].Type;
                _unlocatedCards[viewerId].Remove(cards[i].InstanceId);
            }
        }

        public void ObserveByAll(CardInstance card)
        {
            if (card == null) return;
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                _knownCards[i][card.InstanceId] = card.Type;
            _unlocatedCards[i].Remove(card.InstanceId);
            }
        }

        public void ForgetCard(int viewerId, int cardInstanceId)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount) return;
            _knownCards[viewerId].Remove(cardInstanceId);
            _unlocatedCards[viewerId].Remove(cardInstanceId);
        }

        public void ForgetCardForAllExcept(int cardInstanceId, int keepViewerId = -1, int keepViewerId2 = -1)
        {
            for (int i = 0; i < GameState.PlayerCount; i++)
            {
                if (i == keepViewerId || i == keepViewerId2) continue;
                if (_knownCards[i].ContainsKey(cardInstanceId)) _unlocatedCards[i].Add(cardInstanceId);
            }
        }

        public void InvalidateHandMemoriesForOthers(int ownerPlayerId, IList<CardInstance> hand, int exceptViewerId = -1)
        {
            if (hand == null) return;
            for (int viewerId = 0; viewerId < GameState.PlayerCount; viewerId++)
            {
                if (viewerId == ownerPlayerId || viewerId == exceptViewerId) continue;
                for (int i = 0; i < hand.Count; i++)
                    _knownCards[viewerId].Remove(hand[i].InstanceId);
            }
        }

        public void ForgetCardsForAllExcept(IEnumerable<CardInstance> cards, int keepViewerId)
        {
            if (cards == null) return;
            foreach (var card in cards)
                if (card != null) ForgetCardForAllExcept(card.InstanceId, keepViewerId);
        }
        public bool TryGetLocatedKnownType(int viewerId, int cardInstanceId, out CardType type)
        {
            if (TryGetKnownType(viewerId, cardInstanceId, out type) && !_unlocatedCards[viewerId].Contains(cardInstanceId)) return true;
            type = default;
            return false;
        }

        public IReadOnlyList<CardType> GetUnlocatedKnownCardTypes(int viewerId)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount) return Array.Empty<CardType>();
            var result = new List<CardType>();
            foreach (var cardId in _unlocatedCards[viewerId])
                if (_knownCards[viewerId].TryGetValue(cardId, out var type)) result.Add(type);
            return result.AsReadOnly();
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

        public void RecordTopStudentCheck(int viewerId, int turnCount, int userPlayerId, IList<int> responderPlayerIds)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount) return;
            var responders = new HashSet<int>(responderPlayerIds ?? Array.Empty<int>());
            var nonResponders = new List<int>();
            for (int playerId = 0; playerId < GameState.PlayerCount; playerId++)
            {
                if (playerId == userPlayerId) continue;
                bool responded = responders.Contains(playerId);
                _topStudentResponses[viewerId][playerId] = responded;
                if (!responded) nonResponders.Add(playerId);
            }
            _topStudentChecks[viewerId].Add(new TopStudentCheckRecord(turnCount, userPlayerId, responders, nonResponders));
        }

        public IReadOnlyList<TopStudentCheckRecord> GetTopStudentChecks(int viewerId)
        {
            if (viewerId < 0 || viewerId >= GameState.PlayerCount) return Array.Empty<TopStudentCheckRecord>();
            if (_topStudentChecks[viewerId].Count > 0)
                return new List<TopStudentCheckRecord>(_topStudentChecks[viewerId]).AsReadOnly();

            if (_topStudentResponses[viewerId].Count == 0) return Array.Empty<TopStudentCheckRecord>();
            var responders = new List<int>();
            var nonResponders = new List<int>();
            foreach (var pair in _topStudentResponses[viewerId])
            {
                if (pair.Value) responders.Add(pair.Key);
                else nonResponders.Add(pair.Key);
            }
            return new List<TopStudentCheckRecord>
            {
                new TopStudentCheckRecord(-1, -1, responders, nonResponders)
            }.AsReadOnly();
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
                _topStudentChecks[i].Clear();
                _unlocatedCards[i].Clear();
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
            for (int v = 0; v < GameState.PlayerCount; v++)
            {
                foreach (var cardId in _unlocatedCards[v])
                    if (_knownCards[v].TryGetValue(cardId, out var knownType)) dto.UnlocatedKnownCards.Add(new KnownCardEntryDto { ViewerId = v, CardInstanceId = cardId, KnownType = knownType });
                for (int i = 0; i < _topStudentChecks[v].Count; i++)
                {
                    var check = _topStudentChecks[v][i];
                    dto.TopStudentChecks.Add(new TopStudentCheckDto
                    {
                        ViewerId = v,
                        TurnCount = check.TurnCount,
                        UserPlayerId = check.UserPlayerId,
                        RespondingPlayerIds = new List<int>(check.RespondingPlayerIds),
                        NonRespondingPlayerIds = new List<int>(check.NonRespondingPlayerIds)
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

            if (dto.UnlocatedKnownCards != null)
            {
                for (int i = 0; i < dto.UnlocatedKnownCards.Count; i++)
                {
                    var item = dto.UnlocatedKnownCards[i];
                    if (item.ViewerId < 0 || item.ViewerId >= GameState.PlayerCount) continue;
                    _knownCards[item.ViewerId][item.CardInstanceId] = item.KnownType;
                    _unlocatedCards[item.ViewerId].Add(item.CardInstanceId);
                }
            }
            if (dto.TopStudentChecks != null)
            {
                for (int i = 0; i < dto.TopStudentChecks.Count; i++)
                {
                    var item = dto.TopStudentChecks[i];
                    if (item.ViewerId < 0 || item.ViewerId >= GameState.PlayerCount) continue;
                    _topStudentChecks[item.ViewerId].Add(new TopStudentCheckRecord(
                        item.TurnCount, item.UserPlayerId, item.RespondingPlayerIds, item.NonRespondingPlayerIds));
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
