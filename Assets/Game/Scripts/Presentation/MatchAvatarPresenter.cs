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

        public static MatchSeatIdentity[] CreateSoloIdentities()
        {
            var roster = DrawAvailable(Guid.NewGuid().GetHashCode());
            return roster?.Select((id, seat) => new MatchSeatIdentity(seat == 0,
                seat == 0 ? "你" : MatchAvatarCatalog.Find(id).DisplayName, id)).ToArray();
        }

        public static void ApplySeat(int displaySeat, string avatarId, string displayName)
        {
            if (displaySeat == 0 || string.IsNullOrEmpty(avatarId)) return;
            var model = Load(avatarId);
            if (model == null || !SeatedStudentController.TryApplyMatchAvatar(displaySeat, model, displayName))
                Debug.LogWarning($"[角色池] 座位 {displaySeat} 的 {avatarId} 未能落座，保留场景角色。");
        }
    }
}
