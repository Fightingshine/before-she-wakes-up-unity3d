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
        public List<int> LockedNonRespondingPlayerIds = new List<int>();
    }

    [Serializable]
    public sealed class TopStudentCheckRecord
    {
        public int TurnCount { get; }
        public int UserPlayerId { get; }
        public IReadOnlyList<int> RespondingPlayerIds { get; }
        public IReadOnlyList<int> NonRespondingPlayerIds { get; }
        public IReadOnlyList<int> LockedNonRespondingPlayerIds { get; }

        public TopStudentCheckRecord(int turnCount, int userPlayerId, IEnumerable<int> responders,
            IEnumerable<int> nonResponders, IEnumerable<int> lockedNonResponders = null)
        {
            TurnCount = turnCount;
            UserPlayerId = userPlayerId;
            RespondingPlayerIds = new List<int>(responders ?? Array.Empty<int>()).AsReadOnly();
            NonRespondingPlayerIds = new List<int>(nonResponders ?? Array.Empty<int>()).AsReadOnly();
            LockedNonRespondingPlayerIds = new List<int>(lockedNonResponders ?? Array.Empty<int>()).AsReadOnly();
        }
    }
    [Serializable]
    public sealed class KnowledgeTrackerDto
    {
        public List<KnownCardEntryDto> KnownCards = new List<KnownCardEntryDto>();
        public List<TopStudentMemoryDto> TopStudentResponses = new List<TopStudentMemoryDto>();
        public List<TopStudentCheckDto> TopStudentChecks = new List<TopStudentCheckDto>();
        public List<KnownCardEntryDto> UnlocatedKnownCards = new List<KnownCardEntryDto>();
        public List<TopStudentMemoryDto> ActiveTopStudentResponders = new List<TopStudentMemoryDto>();
        public List<KnownCardEntryDto> ExposedPrisoners = new List<KnownCardEntryDto>();
    }

    public sealed class PlayerKnowledgeTracker
    {
        public int SeatCount { get; }

        private readonly Dictionary<int, CardType>[] _knownCards;
        private readonly Dictionary<int, bool>[] _topStudentResponses;
        private readonly HashSet<int>[] _unlocatedCards;
        private readonly List<TopStudentCheckRecord>[] _topStudentChecks;
        private readonly HashSet<int>[] _activeResponders;
        // 物理牌编号只在裁定及存档中使用。人机观察只收到自己手牌上的标记。
        private readonly Dictionary<int, int> _exposedPrisonerOwners = new Dictionary<int, int>();

        public PlayerKnowledgeTracker(int seatCount = GameState.DefaultPlayerCount)
        {
            SeatCount = MatchRulePreset.ClampPlayerCount(seatCount);
            _knownCards = new Dictionary<int, CardType>[SeatCount];
            _topStudentResponses = new Dictionary<int, bool>[SeatCount];
            _unlocatedCards = new HashSet<int>[SeatCount];
            _topStudentChecks = new List<TopStudentCheckRecord>[SeatCount];
            _activeResponders = new HashSet<int>[SeatCount];
            for (int i = 0; i < SeatCount; i++)
            {
                _knownCards[i] = new Dictionary<int, CardType>();
                _topStudentResponses[i] = new Dictionary<int, bool>();
                _unlocatedCards[i] = new HashSet<int>();
                _topStudentChecks[i] = new List<TopStudentCheckRecord>();
                _activeResponders[i] = new HashSet<int>();
            }
        }

        public void Clear()
        {
            _exposedPrisonerOwners.Clear();
            for (int i = 0; i < SeatCount; i++)
            {
                _knownCards[i].Clear();
                _topStudentResponses[i].Clear();
                _topStudentChecks[i].Clear();
                _activeResponders[i].Clear();
                _unlocatedCards[i].Clear();
            }
        }

        public void ObserveCard(int viewerId, CardInstance card)
        {
            if (viewerId < 0 || viewerId >= SeatCount || card == null) return;
            if (_exposedPrisonerOwners.TryGetValue(card.InstanceId, out int exposedOwner)
                && (card.OwnerPlayerId != exposedOwner || card.Zone != CardZone.Hand))
                _exposedPrisonerOwners.Remove(card.InstanceId);
            _knownCards[viewerId][card.InstanceId] = card.Type;
            _unlocatedCards[viewerId].Remove(card.InstanceId);
        }

        internal void MarkPrisonerExposed(int playerId, CardInstance card)
        {
            if (playerId >= 0 && playerId < SeatCount && card != null && card.Type == CardType.Prisoner
                && card.Zone == CardZone.Hand && card.OwnerPlayerId == playerId)
                _exposedPrisonerOwners[card.InstanceId] = playerId;
        }

        internal bool IsOwnPrisonerExposed(int playerId, CardInstance card) =>
            card != null && card.Type == CardType.Prisoner && card.Zone == CardZone.Hand && card.OwnerPlayerId == playerId
            && _exposedPrisonerOwners.TryGetValue(card.InstanceId, out int exposedOwner) && exposedOwner == playerId;

        public void ObserveUnlocatedCard(int viewerId, CardInstance card)
        {
            if (viewerId < 0 || viewerId >= SeatCount || card == null) return;
            _knownCards[viewerId][card.InstanceId] = card.Type;
            _unlocatedCards[viewerId].Add(card.InstanceId);
        }

        public void ObserveAll(int viewerId, IList<CardInstance> cards)
        {
            if (viewerId < 0 || viewerId >= SeatCount || cards == null) return;
            for (int i = 0; i < cards.Count; i++)
            {
                _knownCards[viewerId][cards[i].InstanceId] = cards[i].Type;
                _unlocatedCards[viewerId].Remove(cards[i].InstanceId);
            }
        }

        public void ObserveByAll(CardInstance card)
        {
            if (card == null) return;
            for (int i = 0; i < SeatCount; i++)
            {
                _knownCards[i][card.InstanceId] = card.Type;
                _unlocatedCards[i].Remove(card.InstanceId);
            }
        }

        public void ForgetCard(int viewerId, int cardInstanceId)
        {
            if (viewerId < 0 || viewerId >= SeatCount) return;
            _knownCards[viewerId].Remove(cardInstanceId);
            _unlocatedCards[viewerId].Remove(cardInstanceId);
        }

        public void ForgetCardForAllExcept(int cardInstanceId, int keepViewerId = -1, int keepViewerId2 = -1)
        {
            for (int i = 0; i < SeatCount; i++)
            {
                if (i == keepViewerId || i == keepViewerId2) continue;
                if (_knownCards[i].ContainsKey(cardInstanceId)) _unlocatedCards[i].Add(cardInstanceId);
            }
        }

        public void InvalidateHandMemoriesForOthers(int ownerPlayerId, IList<CardInstance> hand, int exceptViewerId = -1,
            bool mayHaveMovedPrisoner = true)
        {
            if (hand == null) return;
            for (int viewerId = 0; viewerId < SeatCount; viewerId++)
            {
                if (viewerId == ownerPlayerId || viewerId == exceptViewerId) continue;
                for (int i = 0; i < hand.Count; i++)
                {
                    int id = hand[i].InstanceId;
                    if (_knownCards[viewerId].TryGetValue(id, out var knownType)
                        && (mayHaveMovedPrisoner || knownType != CardType.Prisoner))
                        _unlocatedCards[viewerId].Add(id);
                }
            }
        }

        internal void RecordHiddenHandDeparture(int ownerPlayerId, CardType movedType, int otherInformedViewerId = -1)
        {
            // 旁观者只知道发生了可能移走犯人或外星人的操作，不能从线索是否过期推断暗牌。
            bool couldInvalidateEvenIfKnown = movedType == CardType.Prisoner || movedType == CardType.Alien;
            for (int viewerId = 0; viewerId < SeatCount; viewerId++)
                if (couldInvalidateEvenIfKnown || (viewerId != ownerPlayerId && viewerId != otherInformedViewerId))
                    _activeResponders[viewerId].Remove(ownerPlayerId);
        }

        internal IReadOnlyList<int> GetActiveTopStudentResponders(int viewerId) =>
            viewerId >= 0 && viewerId < SeatCount
                ? new List<int>(_activeResponders[viewerId]).AsReadOnly()
                : Array.Empty<int>();

        internal void RestoreActiveTopStudentResponders(int viewerId, IEnumerable<int> responders)
        {
            if (viewerId < 0 || viewerId >= SeatCount) return;
            var active = _activeResponders[viewerId];
            active.Clear();
            foreach (int id in responders)
                if (id >= 0 && id < SeatCount && id != viewerId)
                    active.Add(id);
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
            if (viewerId < 0 || viewerId >= SeatCount) return Array.Empty<CardType>();
            var result = new List<CardType>();
            foreach (var cardId in _unlocatedCards[viewerId])
                if (_knownCards[viewerId].TryGetValue(cardId, out var type)) result.Add(type);
            return result.AsReadOnly();
        }
        public bool TryGetKnownType(int viewerId, int cardInstanceId, out CardType type)
        {
            if (viewerId >= 0 && viewerId < SeatCount)
            {
                return _knownCards[viewerId].TryGetValue(cardInstanceId, out type);
            }
            type = default;
            return false;
        }

        public void RecordTopStudentResponse(int viewerId, int responderPlayerId, bool responded)
        {
            if (viewerId < 0 || viewerId >= SeatCount) return;
            _topStudentResponses[viewerId][responderPlayerId] = responded;
        }

        public void RecordTopStudentCheck(int viewerId, int turnCount, int userPlayerId, IList<int> responderPlayerIds,
            IEnumerable<int> lockedPlayerIds = null)
        {
            if (viewerId < 0 || viewerId >= SeatCount) return;
            var responders = new HashSet<int>(responderPlayerIds ?? Array.Empty<int>());
            var nonResponders = new List<int>();
            for (int playerId = 0; playerId < SeatCount; playerId++)
            {
                if (playerId == userPlayerId) continue;
                bool responded = responders.Contains(playerId);
                _topStudentResponses[viewerId][playerId] = responded;
                if (!responded) nonResponders.Add(playerId);
            }
            var locked = new HashSet<int>(lockedPlayerIds ?? Array.Empty<int>());
            var lockedNonResponders = nonResponders.FindAll(locked.Contains);
            _topStudentChecks[viewerId].Add(new TopStudentCheckRecord(turnCount, userPlayerId, responders, nonResponders, lockedNonResponders));
            RestoreActiveTopStudentResponders(viewerId, viewerId == userPlayerId && turnCount >= 0
                ? (IEnumerable<int>)responders : Array.Empty<int>());
        }

        public IReadOnlyList<TopStudentCheckRecord> GetTopStudentChecks(int viewerId)
        {
            if (viewerId < 0 || viewerId >= SeatCount) return Array.Empty<TopStudentCheckRecord>();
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
            if (viewerId < 0 || viewerId >= SeatCount) return false;
            return _topStudentResponses[viewerId].TryGetValue(targetPlayerId, out bool val) && val;
        }

        public void ClearTopStudentResponsesForAll()
        {
            for (int i = 0; i < SeatCount; i++)
            {
                _topStudentResponses[i].Clear();
                _topStudentChecks[i].Clear();
                _activeResponders[i].Clear();
                _unlocatedCards[i].Clear();
            }
        }

        public KnowledgeTrackerDto ExportDto()
        {
            var dto = new KnowledgeTrackerDto();
            foreach (var item in _exposedPrisonerOwners)
                dto.ExposedPrisoners.Add(new KnownCardEntryDto
                    { ViewerId = item.Value, CardInstanceId = item.Key, KnownType = CardType.Prisoner });
            for (int v = 0; v < SeatCount; v++)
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
                foreach (int responderId in _activeResponders[v])
                    dto.ActiveTopStudentResponders.Add(new TopStudentMemoryDto
                    {
                        ViewerId = v, ResponderPlayerId = responderId, Responded = true
                    });
            }
            for (int v = 0; v < SeatCount; v++)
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
                        NonRespondingPlayerIds = new List<int>(check.NonRespondingPlayerIds),
                        LockedNonRespondingPlayerIds = new List<int>(check.LockedNonRespondingPlayerIds)
                    });
                }
            }
            return dto;
        }

        public void ImportDto(KnowledgeTrackerDto dto)
        {
            Clear();
            if (dto == null) return;
            if (dto.ExposedPrisoners != null)
                foreach (var item in dto.ExposedPrisoners)
                    if (item != null && item.ViewerId >= 0 && item.ViewerId < SeatCount && item.KnownType == CardType.Prisoner)
                        _exposedPrisonerOwners[item.CardInstanceId] = item.ViewerId;

            if (dto.KnownCards != null)
            {
                for (int i = 0; i < dto.KnownCards.Count; i++)
                {
                    var item = dto.KnownCards[i];
                    if (item.ViewerId >= 0 && item.ViewerId < SeatCount)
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
                    if (item.ViewerId < 0 || item.ViewerId >= SeatCount) continue;
                    _knownCards[item.ViewerId][item.CardInstanceId] = item.KnownType;
                    _unlocatedCards[item.ViewerId].Add(item.CardInstanceId);
                }
            }
            if (dto.TopStudentChecks != null)
            {
                for (int i = 0; i < dto.TopStudentChecks.Count; i++)
                {
                    var item = dto.TopStudentChecks[i];
                    if (item.ViewerId < 0 || item.ViewerId >= SeatCount) continue;
                    _topStudentChecks[item.ViewerId].Add(new TopStudentCheckRecord(
                        item.TurnCount, item.UserPlayerId, item.RespondingPlayerIds, item.NonRespondingPlayerIds,
                        item.LockedNonRespondingPlayerIds));
                }
            }
            if (dto.TopStudentResponses != null)
            {
                for (int i = 0; i < dto.TopStudentResponses.Count; i++)
                {
                    var item = dto.TopStudentResponses[i];
                    if (item.ViewerId >= 0 && item.ViewerId < SeatCount)
                    {
                        _topStudentResponses[item.ViewerId][item.ResponderPlayerId] = item.Responded;
                    }
                }
            }
            if (dto.ActiveTopStudentResponders != null)
                foreach (var item in dto.ActiveTopStudentResponders)
                    if (item.Responded && item.ViewerId >= 0 && item.ViewerId < SeatCount
                        && item.ResponderPlayerId >= 0 && item.ResponderPlayerId < SeatCount
                        && item.ViewerId != item.ResponderPlayerId)
                        _activeResponders[item.ViewerId].Add(item.ResponderPlayerId);
        }
    }
}
