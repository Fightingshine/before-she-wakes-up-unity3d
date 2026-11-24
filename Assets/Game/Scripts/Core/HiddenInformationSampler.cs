using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class SamplingFailure
    {
        public string Reason { get; }
        public SamplingFailure(string reason) { Reason = reason ?? "未知采样约束冲突。"; }
    }

    public sealed class SampledPlayerState
    {
        public int PlayerId { get; }
        public IReadOnlyList<CardType> Hand { get; }
        public IReadOnlyList<CardType> Doubt { get; }
        public SampledPlayerState(int playerId, IEnumerable<CardType> hand, IEnumerable<CardType> doubt)
        {
            PlayerId = playerId;
            Hand = new List<CardType>(hand ?? Array.Empty<CardType>()).AsReadOnly();
            Doubt = new List<CardType>(doubt ?? Array.Empty<CardType>()).AsReadOnly();
        }
    }

    public sealed class SampledWorld
    {
        public IReadOnlyList<SampledPlayerState> Players { get; }
        public IReadOnlyList<CardType> Preservation { get; }
        public SampledWorld(IEnumerable<SampledPlayerState> players, IEnumerable<CardType> preservation)
        {
            Players = new List<SampledPlayerState>(players ?? Array.Empty<SampledPlayerState>()).AsReadOnly();
            Preservation = new List<CardType>(preservation ?? Array.Empty<CardType>()).AsReadOnly();
        }
    }

    public sealed class SamplingResult
    {
        public bool Succeeded { get; }
        public IReadOnlyList<SampledWorld> Worlds { get; }
        public SamplingFailure Failure { get; }
        private SamplingResult(bool succeeded, IEnumerable<SampledWorld> worlds, SamplingFailure failure)
        {
            Succeeded = succeeded;
            Worlds = new List<SampledWorld>(worlds ?? Array.Empty<SampledWorld>()).AsReadOnly();
            Failure = failure;
        }
        public static SamplingResult Success(IEnumerable<SampledWorld> worlds) => new SamplingResult(true, worlds, null);
        public static SamplingResult Failed(string reason) => new SamplingResult(false, Array.Empty<SampledWorld>(), new SamplingFailure(reason));
    }

    public static class HiddenInformationSampler
    {
        private sealed class SampleSlot
        {
            public CardType? Type;
            public int PlayerId;
            public int SlotIndex;
            public bool ExcludesPrisoner;

            public bool Allows(CardType type) => !ExcludesPrisoner || type != CardType.Prisoner;
        }

        public static SamplingResult Sample(PlayerObservation observation, Random random, int sampleCount)
        {
            if (observation == null) return SamplingResult.Failed("观察视图为空。");
            if (random == null) return SamplingResult.Failed("采样随机源为空。");
            if (sampleCount <= 0) return SamplingResult.Failed("采样数量必须为正数。");

            var remaining = BuildRemainingDeck(observation, out string error);
            if (remaining == null) return SamplingResult.Failed(error);
            var unlocatedTypes = observation.Players.FirstOrDefault(player => player.PlayerId == observation.ViewerPlayerId)?.UnlocatedKnownTypes?.ToList() ?? new List<CardType>();
            var worlds = new List<SampledWorld>(sampleCount);
            var responders = AIStrategyRules.ConstrainedTopStudentResponders(observation);
            // 回应只能限制可能身份，不能指定哪位是犯人；失败时限量重采样。
            long attemptLimit = responders.Count > 0 ? (long)sampleCount * 8 : sampleCount;
            for (long attempt = 0; worlds.Count < sampleCount && attempt < attemptLimit; attempt++)
            {
                var available = new List<CardType>(remaining);
                if (!BuildSlots(observation, out var players, out var slots, out var preservationSlots, out error))
                    return SamplingResult.Failed(error);

                var requiredTypes = new List<CardType>();
                foreach (var type in unlocatedTypes)
                {
                    int index = available.IndexOf(type);
                    if (index < 0) return SamplingResult.Failed("未定位记忆与本局牌组份数冲突。");
                    available.RemoveAt(index);
                    requiredTypes.Add(type);
                }

                foreach (var type in requiredTypes)
                {
                    if (!slots.Any(slot => !slot.Type.HasValue && slot.PlayerId != observation.ViewerPlayerId
                        && slot.Allows(type)))
                        return SamplingResult.Failed("未定位记忆无法放入符合规则的隐藏槽位。");
                }

                requiredTypes = requiredTypes
                    .OrderBy(type => slots.Count(slot => !slot.Type.HasValue && slot.PlayerId != observation.ViewerPlayerId
                        && slot.Allows(type)))
                    .ToList();
                if (!TryAssignUnlocatedTypes(requiredTypes, 0, slots, available, random, observation.ViewerPlayerId))
                    return SamplingResult.Failed("未定位记忆、怀疑区禁牌和剩余牌数无法同时满足。");

                var sampledPlayers = new List<SampledPlayerState>(players.Count);
                foreach (var player in players)
                    sampledPlayers.Add(new SampledPlayerState(player.PlayerId,
                        player.Hand.Select(slot => slot.Type.Value), player.Doubt.Select(slot => slot.Type.Value)));
                if (responders.Any(id => !sampledPlayers.Any(player => player.PlayerId == id
                    && (player.Hand.Contains(CardType.Prisoner) || player.Hand.Contains(CardType.Alien))))) continue;
                worlds.Add(new SampledWorld(sampledPlayers,
                    preservationSlots.OrderBy(slot => slot.SlotIndex).Select(slot => slot.Type.Value)));
            }
            return worlds.Count > 0 ? SamplingResult.Success(worlds) : SamplingResult.Failed("现有牌组与私密回应无法构成一致样本。");
        }

        private static bool BuildSlots(PlayerObservation observation, out List<SampledPlayerSlots> players,
            out List<SampleSlot> allSlots, out List<SampleSlot> preservationSlots, out string error)
        {
            players = new List<SampledPlayerSlots>();
            allSlots = new List<SampleSlot>();
            preservationSlots = new List<SampleSlot>();
            error = null;
            foreach (var observedPlayer in observation.Players)
            {
                var player = new SampledPlayerSlots(observedPlayer.PlayerId);
                players.Add(player);
                for (int i = 0; i < observedPlayer.HandCount; i++)
                {
                    var slot = new SampleSlot
                    {
                        PlayerId = observedPlayer.PlayerId, SlotIndex = i,
                        ExcludesPrisoner = AIStrategyRules.IsLockedNonResponder(observation, observedPlayer)
                    };
                    player.Hand.Add(slot);
                    allSlots.Add(slot);
                }
                for (int i = 0; i < observedPlayer.DoubtCount; i++)
                {
                    var slot = new SampleSlot { PlayerId = observedPlayer.PlayerId, SlotIndex = i, ExcludesPrisoner = true };
                    player.Doubt.Add(slot);
                    allSlots.Add(slot);
                }
            }
            for (int i = 0; i < observation.PreservationCards.Count; i++)
            {
                var card = observation.PreservationCards[i];
                var slot = new SampleSlot { PlayerId = -1, SlotIndex = i, Type = card.Type };
                preservationSlots.Add(slot);
                allSlots.Add(slot);
            }
            foreach (var ownCard in observation.OwnHand)
            {
                var slot = players.FirstOrDefault(player => player.PlayerId == observation.ViewerPlayerId)?.Hand
                    .FirstOrDefault(item => item.SlotIndex == ownCard.SlotIndex);
                if (slot == null || !ownCard.Type.HasValue || slot.Type.HasValue)
                {
                    error = "自己的手牌槽位观察无效。";
                    return false;
                }
                slot.Type = ownCard.Type.Value;
            }
            foreach (var observedPlayer in observation.Players)
            {
                foreach (var known in observedPlayer.KnownCards)
                {
                    if (known.Zone != CardZone.Hand && known.Zone != CardZone.Doubt) continue;
                    var player = players.FirstOrDefault(item => item.PlayerId == known.OwnerPlayerId);
                    var zone = known.Zone == CardZone.Hand ? player?.Hand : player?.Doubt;
                    var slot = zone?.FirstOrDefault(item => item.SlotIndex == known.SlotIndex);
                    if (slot == null || !known.Type.HasValue || slot.Type.HasValue || !slot.Allows(known.Type.Value))
                    {
                        error = "已知暗牌槽位观察无效。";
                        return false;
                    }
                    slot.Type = known.Type.Value;
                }
                foreach (var faceUp in observedPlayer.FaceUpCards)
                    if (!faceUp.Type.HasValue) { error = "正面牌必须已知。"; return false; }
            }
            foreach (var known in observation.PreservationCards)
            {
                if (!known.Type.HasValue || known.SlotIndex < 0 || known.SlotIndex >= preservationSlots.Count) continue;
                var slot = preservationSlots[known.SlotIndex];
                if (slot.Type.HasValue && slot.Type.Value != known.Type.Value)
                {
                    error = "调和区公开槽位信息冲突。";
                    return false;
                }
                slot.Type = known.Type.Value;
            }
            error = null;
            return true;
        }

        private static bool TryAssignUnlocatedTypes(IReadOnlyList<CardType> requiredTypes, int index,
            List<SampleSlot> slots, List<CardType> available, Random random, int viewerPlayerId)
        {
            if (index == requiredTypes.Count)
            {
                var remaining = new List<CardType>(available);
                var restrictedSlots = slots.Where(slot => slot.ExcludesPrisoner && !slot.Type.HasValue).ToList();
                foreach (var slot in restrictedSlots)
                {
                    var eligible = remaining.Where(type => type != CardType.Prisoner).ToList();
                    if (eligible.Count == 0)
                    {
                        foreach (var assigned in restrictedSlots) assigned.Type = null;
                        return false;
                    }
                    var type = eligible[random.Next(eligible.Count)];
                    remaining.Remove(type);
                    slot.Type = type;
                }

                var unknownSlots = slots.Where(slot => !slot.Type.HasValue).ToList();
                foreach (var slot in unknownSlots)
                {
                    if (remaining.Count == 0)
                    {
                        foreach (var assigned in restrictedSlots) assigned.Type = null;
                        foreach (var assigned in unknownSlots) assigned.Type = null;
                        return false;
                    }
                    var type = remaining[random.Next(remaining.Count)];
                    remaining.Remove(type);
                    slot.Type = type;
                }
                if (remaining.Count == 0) return true;
                foreach (var assigned in restrictedSlots) assigned.Type = null;
                foreach (var assigned in unknownSlots) assigned.Type = null;
                return false;
            }

            var candidates = slots.Where(slot => !slot.Type.HasValue && slot.PlayerId != viewerPlayerId
                && slot.Allows(requiredTypes[index])).ToList();
            Shuffle(candidates, random);
            foreach (var slot in candidates)
            {
                slot.Type = requiredTypes[index];
                if (TryAssignUnlocatedTypes(requiredTypes, index + 1, slots, available, random, viewerPlayerId))
                    return true;
                slot.Type = null;
            }
            return false;
        }

        private static void Shuffle<T>(IList<T> items, Random random)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                var item = items[i];
                items[i] = items[j];
                items[j] = item;
            }
        }

        private sealed class SampledPlayerSlots
        {
            public int PlayerId;
            public List<SampleSlot> Hand = new List<SampleSlot>();
            public List<SampleSlot> Doubt = new List<SampleSlot>();
            public SampledPlayerSlots(int playerId) { PlayerId = playerId; }
        }

        private static List<CardType> BuildRemainingDeck(PlayerObservation observation, out string error)
        {
            var counts = observation.DeckTypes.GroupBy(type => type).ToDictionary(group => group.Key, group => group.Count());
            void Remove(CardType type)
            {
                if (!counts.TryGetValue(type, out int count) || count <= 0) throw new InvalidOperationException(type.ToString());
                counts[type] = count - 1;
            }
            try
            {
                foreach (var card in observation.OwnHand)
                {
                    if (!card.Type.HasValue) throw new InvalidOperationException("自己的手牌必须已知。");
                    Remove(card.Type.Value);
                }
                foreach (var player in observation.Players)
                {
                    foreach (var card in player.FaceUpCards)
                    {
                        if (!card.Type.HasValue) throw new InvalidOperationException("正面牌必须已知。");
                        Remove(card.Type.Value);
                    }
                    foreach (var card in player.KnownCards)
                    {
                        if (!card.Type.HasValue) throw new InvalidOperationException("已知暗牌必须有类型。");
                        Remove(card.Type.Value);
                    }
                }
                foreach (var card in observation.PreservationCards)
                    if (card.Type.HasValue) Remove(card.Type.Value);
            }
            catch (Exception ex)
            {
                error = "已知牌超出本局牌组份数：" + ex.Message;
                return null;
            }
            var result = new List<CardType>();
            foreach (var pair in counts)
                for (int i = 0; i < pair.Value; i++) result.Add(pair.Key);
            error = null;
            return result;
        }

    }
}
