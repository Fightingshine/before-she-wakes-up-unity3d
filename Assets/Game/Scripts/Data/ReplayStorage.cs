using System.Collections.Generic;
using System.IO;
using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Data
{
    public enum ReplayReturnTarget
    {
        MainMenu = 0,
        SoloEndgame = 1,
        LanLobby = 2
    }

    /// <summary>
    /// 跨场景传递待回放录像的轻量上下文（主菜单进入 3D 复盘时消费一次即清空）。
    /// </summary>
    public static class ReplayLaunchContext
    {
        public static MatchReplayRecord PendingRecord { get; private set; }
        public static ReplayReturnTarget ReturnTarget { get; private set; } = ReplayReturnTarget.MainMenu;
        public static bool HasPendingReplay => PendingRecord != null;

        public static void SetPending(MatchReplayRecord record, ReplayReturnTarget returnTarget = ReplayReturnTarget.MainMenu)
        {
            PendingRecord = record;
            ReturnTarget = returnTarget;
        }

        public static MatchReplayRecord ConsumePending(out ReplayReturnTarget returnTarget)
        {
            var rec = PendingRecord;
            returnTarget = ReturnTarget;
            PendingRecord = null;
            ReturnTarget = ReplayReturnTarget.MainMenu;
            return rec;
        }

        public static void Clear()
        {
            PendingRecord = null;
            ReturnTarget = ReplayReturnTarget.MainMenu;
        }
    }

    /// <summary>
    /// Unity 持久化复盘存储入口（存放于 Application.persistentDataPath/Replays，与单人存档/战绩隔离）。
    /// </summary>
    public static class ReplayStorage
    {
        private static string ReplayDirectory => Path.Combine(Application.persistentDataPath, "Replays");

        public static bool Save(MatchReplayRecord record)
        {
            return ReplayDiskStore.Save(ReplayDirectory, record, ReplayDiskStore.DefaultMaxRecords);
        }

        public static List<ReplaySummaryInfo> LoadIndex()
        {
            return ReplayDiskStore.LoadIndex(ReplayDirectory);
        }

        public static MatchReplayRecord LoadById(string replayId)
        {
            return ReplayDiskStore.LoadById(ReplayDirectory, replayId);
        }

        public static bool Delete(string replayId)
        {
            return ReplayDiskStore.Delete(ReplayDirectory, replayId);
        }
    }
}
