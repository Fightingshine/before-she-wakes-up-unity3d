using System;
using System.IO;
using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Data
{
    public static class SaveManager
    {
        private const string ProfileFileName = "cold_her_profile.json";
        private const string SnapshotFileName = "cold_her_match_snapshot.json";
        private const int LegacyFourPlayerDeckSize = 16;

        public static string LastNoticeMessage { get; private set; }
        public static bool LoadSavedMatchOnEnterTabletop { get; set; }
        public static int SelectedPlayerCountForNewMatch { get; set; } = GameState.DefaultPlayerCount;

        public static int PeekSnapshotPlayerCount()
        {
            try
            {
                if (!File.Exists(SnapshotPath)) return GameState.DefaultPlayerCount;
                string json = File.ReadAllText(SnapshotPath);
                var snap = JsonUtility.FromJson<MatchSnapshot>(json);
                if (snap?.State?.Players != null && MatchRulePreset.IsSupported(snap.State.Players.Length))
                    return snap.State.Players.Length;
            }
            catch
            {
                // 读取失败回退默认 4 人
            }
            return GameState.DefaultPlayerCount;
        }

        private static string ProfilePath => Path.Combine(Application.persistentDataPath, ProfileFileName);
        private static string SnapshotPath => Path.Combine(Application.persistentDataPath, SnapshotFileName);

        public static void ClearNotice()
        {
            LastNoticeMessage = null;
        }

        public static PlayerProfileData LoadProfile(GameConfigSO config = null)
        {
            var fallback = CreateDefaultProfile(config);
            try
            {
                if (!File.Exists(ProfilePath)) return fallback;
                string json = File.ReadAllText(ProfilePath);
                if (string.IsNullOrWhiteSpace(json)) return fallback;
                var loaded = JsonUtility.FromJson<PlayerProfileData>(json);
                if (loaded == null || loaded.FormatVersion <= 0)
                {
                    HandleCorruptedFile(ProfilePath, "战绩与设置存档损坏，已自动为你重置。");
                    return fallback;
                }
                loaded.MasterVolume = Mathf.Clamp01(loaded.MasterVolume);
                loaded.BgmVolume = Mathf.Clamp01(loaded.BgmVolume);
                loaded.SfxVolume = Mathf.Clamp01(loaded.SfxVolume);
                return loaded;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] 读取用户档案失败：{ex.Message}");
                HandleCorruptedFile(ProfilePath, "读取本地设置存档失败，已恢复默认设置。");
                return fallback;
            }
        }

        public static void SaveProfile(PlayerProfileData profile)
        {
            if (profile == null) return;
            try
            {
                string json = JsonUtility.ToJson(profile, true);
                File.WriteAllText(ProfilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] 保存用户档案失败：{ex.Message}");
                LastNoticeMessage = "无法写入本地存档，请检查磁盘权限。";
            }
        }

        public static void RecordMatchResult(EndgameResult result, int humanPlayerId = 0, GameConfigSO config = null)
        {
            if (result == null) return;
            var profile = LoadProfile(config);
            profile.TotalMatches++;
            bool won = result.IsWinner(humanPlayerId);
            if (won)
            {
                profile.TotalWins++;
                profile.CurrentWinStreak++;
                if (profile.CurrentWinStreak > profile.BestWinStreak)
                    profile.BestWinStreak = profile.CurrentWinStreak;

                switch (result.Outcome)
                {
                    case EndgameOutcomeType.StudentWin: profile.StudentWins++; break;
                    case EndgameOutcomeType.CriminalWin: profile.CriminalWins++; break;
                    case EndgameOutcomeType.InfectedWin: profile.InfectedWins++; break;
                    case EndgameOutcomeType.AlienWin: profile.AlienWins++; break;
                    case EndgameOutcomeType.HomeGoerWin: profile.HomeGoerWins++; break;
                }
            }
            else
            {
                profile.CurrentWinStreak = 0;
            }
            SaveProfile(profile);
        }

        public static bool HasActiveMatchSnapshot()
        {
            try
            {
                if (!File.Exists(SnapshotPath)) return false;
                var info = new FileInfo(SnapshotPath);
                return info.Length > 20;
            }
            catch
            {
                return false;
            }
        }

        public static void SaveMatchSnapshot(MatchSnapshot snapshot)
        {
            if (snapshot == null || snapshot.State == null) return;
            try
            {
                string json = JsonUtility.ToJson(snapshot, false);
                string tmpPath = SnapshotPath + ".tmp";
                File.WriteAllText(tmpPath, json);
                if (File.Exists(SnapshotPath)) File.Delete(SnapshotPath);
                File.Move(tmpPath, SnapshotPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] 写入断点存档失败：{ex.Message}");
            }
        }

        public static MatchSnapshot LoadMatchSnapshot()
        {
            try
            {
                if (!File.Exists(SnapshotPath)) return null;
                string json = File.ReadAllText(SnapshotPath);
                var snap = JsonUtility.FromJson<MatchSnapshot>(json);
                if (snap == null || snap.State == null || snap.State.Players == null || !MatchRulePreset.IsSupported(snap.State.Players.Length))
                {
                    HandleCorruptedFile(SnapshotPath, "检测到上次局内存档损坏，已清理并可开启新局。");
                    return null;
                }
                int seatCount = snap.State.Players.Length;
                snap.State.ConfiguredPlayerCount = seatCount;
                int cardCount = snap.State.TotalCardCount();
                int expectedDeckSize = MatchRulePreset.ForPlayerCount(seatCount).DeckSize;
                bool supportedDeckSize = cardCount == expectedDeckSize
                    || (seatCount == GameState.DefaultPlayerCount && cardCount == LegacyFourPlayerDeckSize);
                if (!supportedDeckSize || snap.State.Phase != GamePhase.InProgress)
                {
                    ClearMatchSnapshot();
                    return null;
                }
                return snap;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] 读取断点存档失败：{ex.Message}");
                HandleCorruptedFile(SnapshotPath, "上次局内存档无法解析，已自动清理。");
                return null;
            }
        }

        public static void ClearMatchSnapshot()
        {
            try
            {
                if (File.Exists(SnapshotPath)) File.Delete(SnapshotPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] 清理断点存档失败：{ex.Message}");
            }
        }

        public static void ResetAllSaves(GameConfigSO config = null)
        {
            ClearMatchSnapshot();
            SaveProfile(CreateDefaultProfile(config));
        }

        private static PlayerProfileData CreateDefaultProfile(GameConfigSO config)
        {
            return new PlayerProfileData
            {
                MasterVolume = config != null ? config.DefaultMasterVolume : 0.85f,
                BgmVolume = config != null ? config.DefaultBgmVolume : 0.45f,
                SfxVolume = config != null ? config.DefaultSfxVolume : 0.90f
            };
        }

        private static void HandleCorruptedFile(string path, string notice)
        {
            LastNoticeMessage = notice;
            try
            {
                if (File.Exists(path))
                {
                    string bak = path + ".corrupted";
                    if (File.Exists(bak)) File.Delete(bak);
                    File.Move(path, bak);
                }
            }
            catch
            {
                // 忽略备份失败
            }
        }
    }
}
