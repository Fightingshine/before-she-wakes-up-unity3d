using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdHer.Core
{
    public sealed class MatchAvatarDefinition
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string AssetName { get; }

        public MatchAvatarDefinition(string id, string displayName, string assetName)
        {
            Id = id;
            DisplayName = displayName;
            AssetName = assetName;
        }
    }

    public sealed class MatchSeatIdentity
    {
        public bool IsHuman { get; }
        public string DisplayName { get; }
        public string AvatarId { get; }

        public MatchSeatIdentity(bool isHuman, string displayName, string avatarId)
        {
            IsHuman = isHuman;
            DisplayName = displayName;
            AvatarId = avatarId;
        }
    }

    public static class MatchAvatarCatalog
    {
        public static IReadOnlyList<MatchAvatarDefinition> All { get; } = Array.AsReadOnly(new[]
        {
            new MatchAvatarDefinition("lin-qian", "林浅", "Seat1_LinQian"),
            new MatchAvatarDefinition("su-yan", "苏砚", "Seat2_SuYan"),
            new MatchAvatarDefinition("xia-mi", "夏弥", "Seat3_XiaMi"),
            new MatchAvatarDefinition("alicia", "艾莉西亚", "Pool_Alicia"),
            new MatchAvatarDefinition("xing-yao", "星遥", "Pool_XingYao"),
            new MatchAvatarDefinition("gu-yan", "顾言", "Pool_GuYan"),
            new MatchAvatarDefinition("shen-wen", "沈文", "Pool_ShenWen"),
            new MatchAvatarDefinition("wei-qi", "维琪", "Pool_WeiQi"),
            new MatchAvatarDefinition("bai-qi", "白栖", "Pool_BaiQi"),
        });

        private static readonly Dictionary<string, MatchAvatarDefinition> ById =
            All.ToDictionary(avatar => avatar.Id, StringComparer.Ordinal);

        public static MatchAvatarDefinition Find(string id) =>
            id != null && ById.TryGetValue(id, out var avatar) ? avatar : null;

        public static string[] Draw(int seed, IReadOnlyList<string> ids, int seats)
        {
            if (ids == null) throw new ArgumentNullException(nameof(ids));
            if (seats < 0 || seats > ids.Count) throw new ArgumentOutOfRangeException(nameof(seats));
            var order = ids.ToArray();
            if (order.Any(id => Find(id) == null) || order.Distinct(StringComparer.Ordinal).Count() != order.Length)
                throw new ArgumentException("角色池含无效或重复编号。", nameof(ids));
            var random = new Random(seed);
            for (int index = 0; index < seats; index++)
            {
                int pick = random.Next(index, order.Length);
                (order[index], order[pick]) = (order[pick], order[index]);
            }
            return order.Take(seats).ToArray();
        }
    }
}
