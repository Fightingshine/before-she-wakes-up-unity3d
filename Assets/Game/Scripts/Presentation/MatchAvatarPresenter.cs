using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Presentation
{
    public static class MatchAvatarPresenter
    {
        public const string ResourceFolder = "TabletopAvatars";

        public static GameObject Load(string avatarId) =>
            MatchAvatarCatalog.Find(avatarId) == null ? null : Resources.Load<GameObject>(ResourceFolder + "/" + avatarId);

        public static string[] DrawAvailable(int randomSeed)
        {
            var all = MatchAvatarCatalog.All.Select(avatar => avatar.Id).ToArray();
            var selected = new List<string>(GameState.PlayerCount);
            foreach (var id in MatchAvatarCatalog.Draw(randomSeed, all, all.Length))
            {
                if (Load(id) == null) continue;
                selected.Add(id);
                if (selected.Count == GameState.PlayerCount) return selected.ToArray();
            }
            return null;
        }

        public static MatchSeatIdentity[] CreateSoloIdentities(int humanSeat = 0)
        {
            var roster = DrawAvailable(Guid.NewGuid().GetHashCode());
            if (roster == null) return null;
            int clampedHuman = ((humanSeat % GameState.PlayerCount) + GameState.PlayerCount) % GameState.PlayerCount;
            return roster.Select((id, seat) => new MatchSeatIdentity(
                seat == clampedHuman,
                seat == clampedHuman ? "你" : MatchAvatarCatalog.Find(id).DisplayName,
                id)).ToArray();
        }

        public static void ApplySeat(int physicalSeat, string avatarId, string displayName)
        {
            if (physicalSeat < 0 || physicalSeat >= GameState.PlayerCount || string.IsNullOrEmpty(avatarId)) return;
            var model = Load(avatarId);
            // 仅对暗夜牌桌中确认过曝的三个旧版模型抑制加色反光。
            bool suppressAdditiveReflection = avatarId == "shen-wen" || avatarId == "wei-qi" || avatarId == "bai-qi";
            float nightTintScale = avatarId == "wei-qi" ? .75f : 1f;
            if (model == null || !SeatedStudentController.TryApplyMatchAvatar(physicalSeat, model, displayName,
                suppressAdditiveReflection, nightTintScale))
                Debug.LogWarning($"[角色池] 座位 {physicalSeat} 的 {avatarId} 未能落座，保留场景角色。");
        }
    }
}
