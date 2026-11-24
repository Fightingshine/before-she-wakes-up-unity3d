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
        public static SamplingResult Sample(PlayerObservation observation, Random random, int sampleCount)
        {
            if (observation == null) return SamplingResult.Failed("观察视图为空。");
            if (random == null) return SamplingResult.Failed("采样随机源为空。");
            if (sampleCount <= 0) return SamplingResult.Failed("采样数量必须为正数。");

            var remaining = BuildRemainingDeck(observation, out string error);
            if (remaining == null) return SamplingResult.Failed(error);
            var unlocatedTypes = observation.Players.FirstOrDefault(player => player.PlayerId == observation.ViewerPlayerId)?.UnlocatedKnownTypes?.ToList() ?? new List<CardType>();
            var worlds = new List<SampledWorld>(sampleCount);
            for (int i = 0; i < sampleCount; i++)
            {
                var available = new List<CardType>(remaining);
                available.AddRange(unlocatedTypes);
                var players = new List<SampledPlayerState>();
                for (int playerId = 0; playerId < observation.Players.Count; playerId++)
                {
                    var player = observation.Players[playerId];
                    int knownHandCount = playerId == observation.ViewerPlayerId ? observation.OwnHand.Count : player.KnownCards.Count(card => card.Zone == CardZone.Hand);
                    int unknownHandCount = Math.Max(0, player.HandCount - knownHandCount);
                    var hand = new List<CardType>();
                    if (playerId == observation.ViewerPlayerId)
                    {
                        for (int h = 0; h < observation.OwnHand.Count; h++)
                            hand.Add(observation.OwnHand[h].Type.Value);
                    }
                    else
                    {
                        var knownHand = player.KnownCards.Where(card => card.Zone == CardZone.Hand).Select(card => card.Type.Value).ToList();
                        hand.AddRange(knownHand);
                        if (!TakeRandom(available, random, unknownHandCount, hand)) return SamplingResult.Failed("未知手牌容量与牌组约束冲突。");
                    }
                    var doubt = new List<CardType>();
                    int doubtSlots = player.DoubtCount;
                    var knownDoubt = player.KnownCards.Where(card => card.Zone == CardZone.Doubt).Select(card => card.Type.Value).ToList();
                    doubt.AddRange(knownDoubt);
                    if (!TakeRandom(available, random, doubtSlots - knownDoubt.Count, doubt, forbidPrisoner: true))
                        return SamplingResult.Failed("怀疑区容量或犯人禁置约束冲突。");
                    players.Add(new SampledPlayerState(playerId, hand, doubt));
                }

                var preservation = new List<CardType>();
                int preservationSlots = observation.PreservationCards.Count;
                var knownPreservation = observation.PreservationCards.Where(card => card.Type.HasValue).Select(card => card.Type.Value).ToList();
                preservation.AddRange(knownPreservation);
                if (!TakeRandom(available, random, preservationSlots - knownPreservation.Count, preservation))
                    return SamplingResult.Failed("调和区容量与已知牌约束冲突。");
                if (available.Count != 0) return SamplingResult.Failed("采样槽位总数与牌组总数不一致。");
                worlds.Add(new SampledWorld(players, preservation));
            }
            return SamplingResult.Success(worlds);
        }

        private static List<CardType> BuildRemainingDeck(PlayerObservation observation, out string error)
        {
            var counts = CardSpec.CreateStandardDeck().GroupBy(card => card.Type).ToDictionary(group => group.Key, group => group.Count());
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
                error = "已知牌超出标准牌组份数：" + ex.Message;
                return null;
            }
            var result = new List<CardType>();
            foreach (var pair in counts)
                for (int i = 0; i < pair.Value; i++) result.Add(pair.Key);
            error = null;
            return result;
        }

        private static bool TakeRandom(List<CardType> available, Random random, int count, List<CardType> destination, bool forbidPrisoner = false)
        {
            if (count < 0) return false;
            for (int i = 0; i < count; i++)
            {
                var candidates = available.Where(type => !forbidPrisoner || type != CardType.Prisoner).ToList();
                if (candidates.Count == 0) return false;
                var type = candidates[random.Next(candidates.Count)];
                available.Remove(type);
                destination.Add(type);
            }
            return true;
        }
    }
}
