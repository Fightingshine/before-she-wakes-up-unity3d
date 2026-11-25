using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ColdHer.Core
{
    /// <summary>
    /// 纯 C# 复盘紧凑二进制 + GZip + Base64 编解码器（同时兼容 Unity 与 CoreTestRunner，联机单帧仅约 2~5 KB）。
    /// </summary>
    public static class MatchReplayCodec
    {
        private const uint Magic = 0x50455243; // CREP
        private const int CurrentVersion = 1;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static string EncodeBase64(MatchReplayRecord record)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            byte[] compressed = EncodeCompressedBytes(record);
            return Convert.ToBase64String(compressed);
        }

        public static MatchReplayRecord DecodeBase64(string base64)
        {
            if (string.IsNullOrWhiteSpace(base64)) return null;
            try
            {
                byte[] compressed = Convert.FromBase64String(base64.Trim());
                return DecodeCompressedBytes(compressed);
            }
            catch
            {
                return null;
            }
        }

        public static byte[] EncodeCompressedBytes(MatchReplayRecord record)
        {
            using var raw = new MemoryStream();
            using (var w = new BinaryWriter(raw, Utf8, leaveOpen: true))
            {
                w.Write(Magic);
                w.Write(CurrentVersion);
                WriteStr(w, record.ReplayId);
                WriteStr(w, record.RecordedAtUtc);
                w.Write(record.IsLanMatch);
                WriteStr(w, record.RoomName);
                int maxSeatIdx = Math.Max(0, (record.Seats != null && record.Seats.Length > 0 ? record.Seats.Length : GameState.MaxPlayerCount) - 1);
                w.Write((byte)Math.Max(0, Math.Min(maxSeatIdx, record.LocalViewerSeat)));
                w.Write(record.PreservationThreshold);
                w.Write(record.TotalTurns);

                int seatCount = record.Seats != null ? record.Seats.Length : 0;
                w.Write((byte)seatCount);
                for (int i = 0; i < seatCount; i++)
                {
                    var s = record.Seats[i];
                    w.Write((byte)s.PlayerId);
                    WriteStr(w, s.DisplayName);
                    WriteStr(w, s.AvatarId);
                    w.Write(s.IsHuman);
                }

                WriteEndgame(w, record.Endgame);

                int frameCount = record.Frames != null ? record.Frames.Count : 0;
                w.Write(frameCount);
                for (int i = 0; i < frameCount; i++)
                {
                    WriteFrame(w, record.Frames[i]);
                }
            }

            using var output = new MemoryStream();
            using (var gz = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                byte[] bytes = raw.ToArray();
                gz.Write(bytes, 0, bytes.Length);
            }
            return output.ToArray();
        }

        public static MatchReplayRecord DecodeCompressedBytes(byte[] compressed)
        {
            if (compressed == null || compressed.Length < 10) return null;
            try
            {
                using var input = new MemoryStream(compressed);
                using var gz = new GZipStream(input, CompressionMode.Decompress);
                using var raw = new MemoryStream();
                gz.CopyTo(raw);
                raw.Position = 0;

                using var r = new BinaryReader(raw, Utf8);
                if (r.ReadUInt32() != Magic) return null;
                int ver = r.ReadInt32();
                if (ver != CurrentVersion) return null;

                var record = new MatchReplayRecord
                {
                    FormatVersion = ver,
                    ReplayId = ReadStr(r),
                    RecordedAtUtc = ReadStr(r),
                    IsLanMatch = r.ReadBoolean(),
                    RoomName = ReadStr(r),
                    LocalViewerSeat = r.ReadByte(),
                    PreservationThreshold = r.ReadInt32(),
                    TotalTurns = r.ReadInt32()
                };

                int seatCount = r.ReadByte();
                if (!MatchRulePreset.IsSupported(seatCount)) return null;
                record.PlayerCount = seatCount;
                record.Seats = new ReplaySeatInfo[seatCount];
                for (int i = 0; i < seatCount; i++)
                {
                    record.Seats[i] = new ReplaySeatInfo
                    {
                        PlayerId = r.ReadByte(),
                        DisplayName = ReadStr(r),
                        AvatarId = ReadStr(r),
                        IsHuman = r.ReadBoolean()
                    };
                }

                record.Endgame = ReadEndgame(r);

                int frameCount = r.ReadInt32();
                if (frameCount < 0 || frameCount > 500) return null;
                record.Frames = new List<MatchReplayFrame>(frameCount);
                for (int i = 0; i < frameCount; i++)
                {
                    var frame = ReadFrame(r);
                    if (frame == null) return null;
                    record.Frames.Add(frame);
                }
                return record;
            }
            catch
            {
                return null;
            }
        }

        private static void WriteEndgame(BinaryWriter w, EndgameResult e)
        {
            w.Write(e != null);
            if (e == null) return;
            w.Write(e.PreservationSum);
            w.Write(e.PreservationThreshold);
            w.Write(e.IsPreservationSuccess);
            WriteIntArray(w, e.DoubtSums);
            w.Write(e.ImprisonedPlayerId);
            WriteIntList(w, e.ImprisonedPlayerIds);
            int idCount = e.FinalIdentities != null ? e.FinalIdentities.Length : 0;
            w.Write((byte)idCount);
            for (int i = 0; i < idCount; i++) w.Write((byte)e.FinalIdentities[i]);
            w.Write(e.WinningPriority);
            w.Write((byte)e.Outcome);
            WriteIntList(w, e.WinnerPlayerIds);
            WriteStr(w, e.Headline);
            WriteStr(w, e.DetailReason);
        }

        private static EndgameResult ReadEndgame(BinaryReader r)
        {
            if (!r.ReadBoolean()) return null;
            var e = new EndgameResult
            {
                PreservationSum = r.ReadInt32(),
                PreservationThreshold = r.ReadInt32(),
                IsPreservationSuccess = r.ReadBoolean(),
                DoubtSums = ReadIntArray(r),
                ImprisonedPlayerId = r.ReadInt32(),
                ImprisonedPlayerIds = ReadIntList(r)
            };
            int idCount = r.ReadByte();
            e.FinalIdentities = new CardType[idCount];
            for (int i = 0; i < idCount; i++) e.FinalIdentities[i] = (CardType)r.ReadByte();
            e.WinningPriority = r.ReadInt32();
            e.Outcome = (EndgameOutcomeType)r.ReadByte();
            e.WinnerPlayerIds = ReadIntList(r);
            e.Headline = ReadStr(r);
            e.DetailReason = ReadStr(r);
            return e;
        }

        private static void WriteFrame(BinaryWriter w, MatchReplayFrame f)
        {
            w.Write(f.FrameIndex);
            w.Write(f.TurnNumber);
            w.Write((sbyte)f.ActiveSeat);
            w.Write((byte)f.EventType);
            w.Write((sbyte)f.ActorSeat);
            w.Write((sbyte)f.TargetSeat);
            w.Write((byte)f.ActionType);
            w.Write(f.FocusCardId);
            w.Write(f.SecondaryCardId);
            WriteStr(w, f.OmniscientSummary);
            WriteStr(w, f.PublicSummary);
            w.Write(f.HighlightFlags);
            w.Write((sbyte)f.PrisonerHolderSeat);
            w.Write((byte)f.PrisonerZone);

            int cardCount = f.Cards != null ? f.Cards.Length : 0;
            w.Write((byte)cardCount);
            for (int i = 0; i < cardCount; i++)
            {
                var c = f.Cards[i];
                w.Write(c.InstanceId);
                w.Write((byte)c.Type);
                w.Write((byte)c.Zone);
                w.Write((sbyte)c.OwnerSeat);
                w.Write((byte)c.SlotIndex);
                w.Write(c.IsFaceUp);
            }

            int knowCount = f.SeatKnowledge != null ? f.SeatKnowledge.Length : 0;
            w.Write((byte)knowCount);
            for (int i = 0; i < knowCount; i++)
            {
                var k = f.SeatKnowledge[i];
                w.Write((byte)k.ViewerSeat);
                WriteIntArray(w, k.KnownCardIds);
                WriteIntArray(w, k.TopStudentResponders);
                w.Write(k.CanSeeCurrentStepSecret);
            }
        }

        private static MatchReplayFrame ReadFrame(BinaryReader r)
        {
            var f = new MatchReplayFrame
            {
                FrameIndex = r.ReadInt32(),
                TurnNumber = r.ReadInt32(),
                ActiveSeat = r.ReadSByte(),
                EventType = (GameEventType)r.ReadByte(),
                ActorSeat = r.ReadSByte(),
                TargetSeat = r.ReadSByte(),
                ActionType = (PlayActionType)r.ReadByte(),
                FocusCardId = r.ReadInt32(),
                SecondaryCardId = r.ReadInt32(),
                OmniscientSummary = ReadStr(r),
                PublicSummary = ReadStr(r),
                HighlightFlags = r.ReadInt32(),
                PrisonerHolderSeat = r.ReadSByte(),
                PrisonerZone = (CardZone)r.ReadByte()
            };

            int cardCount = r.ReadByte();
            f.Cards = new ReplayCardSnapshot[cardCount];
            for (int i = 0; i < cardCount; i++)
            {
                f.Cards[i] = new ReplayCardSnapshot
                {
                    InstanceId = r.ReadInt32(),
                    Type = (CardType)r.ReadByte(),
                    Zone = (CardZone)r.ReadByte(),
                    OwnerSeat = r.ReadSByte(),
                    SlotIndex = r.ReadByte(),
                    IsFaceUp = r.ReadBoolean()
                };
            }

            int knowCount = r.ReadByte();
            f.SeatKnowledge = new ReplaySeatKnowledge[knowCount];
            for (int i = 0; i < knowCount; i++)
            {
                f.SeatKnowledge[i] = new ReplaySeatKnowledge
                {
                    ViewerSeat = r.ReadByte(),
                    KnownCardIds = ReadIntArray(r),
                    TopStudentResponders = ReadIntArray(r),
                    CanSeeCurrentStepSecret = r.ReadBoolean()
                };
            }
            return f;
        }

        private static void WriteStr(BinaryWriter w, string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                w.Write(0);
                return;
            }
            byte[] bytes = Utf8.GetBytes(s);
            w.Write(bytes.Length);
            w.Write(bytes);
        }

        private static string ReadStr(BinaryReader r)
        {
            int len = r.ReadInt32();
            if (len <= 0) return string.Empty;
            if (len > 32768) throw new InvalidDataException("字符串长度超限");
            byte[] bytes = r.ReadBytes(len);
            return Utf8.GetString(bytes);
        }

        private static void WriteIntArray(BinaryWriter w, int[] arr)
        {
            int len = arr != null ? arr.Length : 0;
            w.Write((byte)len);
            for (int i = 0; i < len; i++) w.Write(arr[i]);
        }

        private static int[] ReadIntArray(BinaryReader r)
        {
            int len = r.ReadByte();
            var arr = new int[len];
            for (int i = 0; i < len; i++) arr[i] = r.ReadInt32();
            return arr;
        }

        private static void WriteIntList(BinaryWriter w, List<int> list)
        {
            int len = list != null ? list.Count : 0;
            w.Write((byte)len);
            for (int i = 0; i < len; i++) w.Write(list[i]);
        }

        private static List<int> ReadIntList(BinaryReader r)
        {
            int len = r.ReadByte();
            var list = new List<int>(len);
            for (int i = 0; i < len; i++) list.Add(r.ReadInt32());
            return list;
        }
    }

    /// <summary>
    /// 独立目录复盘持久化仓库（自动裁剪至最近 N 局，容错跳过损坏文件，不接触单人存档与战绩文件）。
    /// </summary>
    public static class ReplayDiskStore
    {
        public const int DefaultMaxRecords = 20;
        private const string FileExtension = ".chrep";

        public static bool Save(string directory, MatchReplayRecord record, int maxRecords = DefaultMaxRecords)
        {
            if (string.IsNullOrWhiteSpace(directory) || record == null || record.Frames == null || record.Frames.Count < 2)
                return false;

            try
            {
                Directory.CreateDirectory(directory);
                if (string.IsNullOrWhiteSpace(record.ReplayId))
                    record.ReplayId = Guid.NewGuid().ToString("N");
                if (string.IsNullOrWhiteSpace(record.RecordedAtUtc))
                    record.RecordedAtUtc = DateTime.UtcNow.ToString("O");

                string safeId = SanitizeId(record.ReplayId);
                string filePath = Path.Combine(directory, $"replay_{safeId}{FileExtension}");
                string tmpPath = filePath + ".tmp";
                string payload = MatchReplayCodec.EncodeBase64(record);
                File.WriteAllText(tmpPath, payload, Encoding.UTF8);
                if (File.Exists(filePath)) File.Delete(filePath);
                File.Move(tmpPath, filePath);

                TrimOldRecords(directory, maxRecords);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static List<ReplaySummaryInfo> LoadIndex(string directory)
        {
            var entries = LoadValidEntries(directory);
            return entries.Select(e => e.Record.ToSummary()).ToList();
        }

        public static MatchReplayRecord LoadById(string directory, string replayId)
        {
            if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(replayId)) return null;
            string safeId = SanitizeId(replayId);
            string direct = Path.Combine(directory, $"replay_{safeId}{FileExtension}");
            if (File.Exists(direct))
            {
                var rec = TryReadRecord(direct);
                if (rec != null && string.Equals(rec.ReplayId, replayId, StringComparison.Ordinal))
                    return rec;
            }

            foreach (var entry in LoadValidEntries(directory))
            {
                if (string.Equals(entry.Record.ReplayId, replayId, StringComparison.Ordinal))
                    return entry.Record;
            }
            return null;
        }

        public static bool Delete(string directory, string replayId)
        {
            if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(replayId) || !Directory.Exists(directory))
                return false;

            string safeId = SanitizeId(replayId);
            string direct = Path.Combine(directory, $"replay_{safeId}{FileExtension}");
            try
            {
                if (File.Exists(direct))
                {
                    File.Delete(direct);
                    return true;
                }
                foreach (var entry in LoadValidEntries(directory))
                {
                    if (string.Equals(entry.Record.ReplayId, replayId, StringComparison.Ordinal))
                    {
                        File.Delete(entry.Path);
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
            return false;
        }

        private static void TrimOldRecords(string directory, int maxRecords)
        {
            if (maxRecords <= 0) return;
            var entries = LoadValidEntries(directory);
            for (int i = maxRecords; i < entries.Count; i++)
            {
                try { File.Delete(entries[i].Path); } catch { }
            }
        }

        private static List<(string Path, DateTime Timestamp, MatchReplayRecord Record)> LoadValidEntries(string directory)
        {
            var result = new List<(string Path, DateTime Timestamp, MatchReplayRecord Record)>();
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return result;

            string[] files;
            try { files = Directory.GetFiles(directory, "*" + FileExtension, SearchOption.TopDirectoryOnly); }
            catch { return result; }

            for (int i = 0; i < files.Length; i++)
            {
                var rec = TryReadRecord(files[i]);
                if (rec == null || rec.Seats == null || !MatchRulePreset.IsSupported(rec.Seats.Length) || rec.Frames == null || rec.Frames.Count < 2)
                    continue;

                if (!DateTime.TryParse(rec.RecordedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime ts))
                    ts = File.GetLastWriteTimeUtc(files[i]);

                result.Add((files[i], ts, rec));
            }

            result.Sort((a, b) => b.Timestamp.CompareTo(a.Timestamp));
            return result;
        }

        private static MatchReplayRecord TryReadRecord(string filePath)
        {
            try
            {
                string content = File.ReadAllText(filePath, Encoding.UTF8);
                return MatchReplayCodec.DecodeBase64(content);
            }
            catch
            {
                return null;
            }
        }

        private static string SanitizeId(string id)
        {
            var sb = new StringBuilder(id.Length);
            for (int i = 0; i < id.Length; i++)
            {
                char ch = id[i];
                if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-') sb.Append(ch);
            }
            return sb.Length > 0 ? sb.ToString() : "unknown";
        }
    }
}
