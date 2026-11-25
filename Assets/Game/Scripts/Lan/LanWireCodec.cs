using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ColdHer.Core;

namespace ColdHer.Lan
{
    public enum LanFrameType : byte
    {
        Data = 1,
        Heartbeat = 2
    }

    public sealed class LanFrame
    {
        internal LanFrame(LanFrameType type, byte[] payload)
        {
            Type = type;
            Payload = payload;
        }

        public LanFrameType Type { get; }
        public ReadOnlyMemory<byte> Payload { get; }
    }

    public enum LanRoomMode : byte
    {
        Free = 1,
        Score = 2
    }

    public enum LanRoomState : byte
    {
        Waiting = 1,
        Playing = 2,
        Finished = 3,
        Closed = 4
    }

    public sealed class LanRoomAnnouncement
    {
        public LanRoomAnnouncement(Guid roomId, string roomName, string hostName, LanRoomMode mode,
            LanRoomState state, int playerCount, int capacity, int tcpPort, string rulesVersion,
            string roleCatalogVersion, bool returningPlayersOnly = false)
        {
            if (roomId == Guid.Empty)
                throw new ArgumentException("房间编号不能为空。", nameof(roomId));
            if (mode < LanRoomMode.Free || mode > LanRoomMode.Score)
                throw new ArgumentOutOfRangeException(nameof(mode));
            if (state < LanRoomState.Waiting || state > LanRoomState.Closed)
                throw new ArgumentOutOfRangeException(nameof(state));
            if (capacity < 1 || capacity > GameState.MaxPlayerCount)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            if (playerCount < 1 || playerCount > capacity)
                throw new ArgumentOutOfRangeException(nameof(playerCount));
            if (tcpPort < 1 || tcpPort > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(tcpPort));

            RoomId = roomId;
            RoomName = roomName;
            HostName = hostName;
            Mode = mode;
            State = state;
            PlayerCount = playerCount;
            Capacity = capacity;
            TcpPort = tcpPort;
            RulesVersion = rulesVersion;
            RoleCatalogVersion = roleCatalogVersion;
            ReturningPlayersOnly = returningPlayersOnly;
        }

        public Guid RoomId { get; }
        public string RoomName { get; }
        public string HostName { get; }
        public LanRoomMode Mode { get; }
        public LanRoomState State { get; }
        public int PlayerCount { get; }
        public int Capacity { get; }
        public int TcpPort { get; }
        public ushort ProtocolVersion => LanWireCodec.ProtocolVersion;
        public string RulesVersion { get; }
        public string RoleCatalogVersion { get; }
        public bool ReturningPlayersOnly { get; }
    }

    public static class LanWireCodec
    {
        private const uint Magic = 0x52454843; // CHER
        private const byte DiscoveryProbe = 3;
        private const byte DiscoveryAnnouncement = 4;
        private const int MaxNameBytes = 128;
        private const int MaxVersionBytes = 64;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        // 小端序：4 字节魔数、2 字节版本、1 字节类型、4 字节 payload 长度。
        public const ushort ProtocolVersion = 2;
        public const int HeaderBytes = 11;
        public const int MaxFrameBytes = 64 * 1024;
        public const int MaxPayloadBytes = MaxFrameBytes - HeaderBytes;
        public const int MaxDiscoveryDatagramBytes = 1200;

        public static byte[] EncodeFrame(LanFrameType type, byte[] payload)
        {
            if (payload == null)
                throw new ArgumentNullException(nameof(payload));
            if (payload.Length > MaxPayloadBytes)
                throw new ArgumentOutOfRangeException(nameof(payload));
            if (!IsValidFrame(type, payload.Length))
                throw new ArgumentException("未知帧类型或非法心跳长度。", nameof(type));

            return EncodePacket((byte)type, payload);
        }

        // 仅在帧边界收到 EOF 时返回 null。
        public static async Task<LanFrame> ReadFrameAsync(Stream stream, CancellationToken cancellationToken = default)
        {
            var header = new byte[HeaderBytes];
            if (!await ReadExactlyAsync(stream, header, allowEof: true, cancellationToken).ConfigureAwait(false))
                return null;
            if (!TryReadHeader(header, out byte type, out int length) || !IsValidFrame((LanFrameType)type, length))
                throw new InvalidDataException("无效的 TCP 帧头。");

            byte[] payload = length == 0 ? Array.Empty<byte>() : new byte[length];
            await ReadExactlyAsync(stream, payload, allowEof: false, cancellationToken).ConfigureAwait(false);
            return new LanFrame((LanFrameType)type, payload);
        }

        public static byte[] EncodeProbe() => EncodePacket(DiscoveryProbe, Array.Empty<byte>());

        public static bool IsDiscoveryProbe(byte[] datagram)
        {
            return datagram != null && datagram.Length == HeaderBytes &&
                TryReadHeader(datagram, out byte type, out int length) && type == DiscoveryProbe && length == 0;
        }

        public static byte[] EncodeAnnouncement(LanRoomAnnouncement room)
        {
            if (room == null)
                throw new ArgumentNullException(nameof(room));

            using var body = new MemoryStream();
            using var writer = new BinaryWriter(body, Utf8);
            writer.Write(room.RoomId.ToByteArray());
            WriteText(writer, room.RoomName, MaxNameBytes, nameof(room.RoomName));
            WriteText(writer, room.HostName, MaxNameBytes, nameof(room.HostName));
            writer.Write((byte)room.Mode);
            writer.Write((byte)room.State);
            writer.Write((byte)room.PlayerCount);
            writer.Write((byte)room.Capacity);
            writer.Write((ushort)room.TcpPort);
            WriteText(writer, room.RulesVersion, MaxVersionBytes, nameof(room.RulesVersion));
            WriteText(writer, room.RoleCatalogVersion, MaxVersionBytes, nameof(room.RoleCatalogVersion));
            writer.Write(room.ReturningPlayersOnly);

            if (body.Length + HeaderBytes > MaxDiscoveryDatagramBytes)
                throw new ArgumentException("房间公告超过 UDP 报文上限。", nameof(room));
            return EncodePacket(DiscoveryAnnouncement, body.ToArray());
        }

        public static bool TryDecodeAnnouncement(byte[] datagram, out LanRoomAnnouncement room)
        {
            room = null;
            if (datagram == null || datagram.Length < HeaderBytes || datagram.Length > MaxDiscoveryDatagramBytes ||
                !TryReadHeader(datagram, out byte type, out int length) ||
                type != DiscoveryAnnouncement || length != datagram.Length - HeaderBytes)
                return false;

            using var body = new MemoryStream(datagram, HeaderBytes, length, writable: false);
            using var reader = new BinaryReader(body, Utf8);
            try
            {
                var id = new Guid(reader.ReadBytes(16));
                string name = ReadText(reader, MaxNameBytes);
                string host = ReadText(reader, MaxNameBytes);
                var mode = (LanRoomMode)reader.ReadByte();
                var state = (LanRoomState)reader.ReadByte();
                int players = reader.ReadByte();
                int capacity = reader.ReadByte();
                int port = reader.ReadUInt16();
                string rules = ReadText(reader, MaxVersionBytes);
                string roles = ReadText(reader, MaxVersionBytes);
                byte returningPlayersOnly = reader.ReadByte();
                if (returningPlayersOnly > 1 || body.Position != body.Length)
                    return false;
                room = new LanRoomAnnouncement(id, name, host, mode, state, players, capacity, port, rules, roles,
                    returningPlayersOnly == 1);
                return true;
            }
            catch (Exception error) when (error is EndOfStreamException || error is InvalidDataException ||
                error is ArgumentException)
            {
                return false;
            }
        }

        // 由调用方传入当前构建实际可用的稳定角色编号。
        public static string ComputeRoleCatalogVersion(IEnumerable<string> stableRoleIds)
        {
            if (stableRoleIds == null)
                throw new ArgumentNullException(nameof(stableRoleIds));

            using var canonical = new MemoryStream();
            using var writer = new BinaryWriter(canonical, Utf8);
            foreach (string id in new SortedSet<string>(stableRoleIds, StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(id))
                    throw new ArgumentException("角色编号不能为空。", nameof(stableRoleIds));
                writer.Write(id);
            }

            canonical.Position = 0;
            using var sha256 = SHA256.Create();
            return BitConverter.ToString(sha256.ComputeHash(canonical)).Replace("-", "").ToLowerInvariant();
        }

        private static bool IsValidFrame(LanFrameType type, int length)
        {
            return type == LanFrameType.Data && length >= 0 && length <= MaxPayloadBytes ||
                type == LanFrameType.Heartbeat && length == 0;
        }

        private static byte[] EncodePacket(byte type, byte[] payload)
        {
            var packet = new byte[HeaderBytes + payload.Length];
            using var stream = new MemoryStream(packet, writable: true);
            using var writer = new BinaryWriter(stream, Utf8);
            writer.Write(Magic);
            writer.Write(ProtocolVersion);
            writer.Write(type);
            writer.Write(payload.Length);
            writer.Write(payload);
            return packet;
        }

        private static bool TryReadHeader(byte[] bytes, out byte type, out int length)
        {
            using var stream = new MemoryStream(bytes, 0, HeaderBytes, writable: false);
            using var reader = new BinaryReader(stream, Utf8);
            uint magic = reader.ReadUInt32();
            ushort version = reader.ReadUInt16();
            type = reader.ReadByte();
            length = reader.ReadInt32();
            return magic == Magic && version == ProtocolVersion;
        }

        private static async Task<bool> ReadExactlyAsync(Stream stream, byte[] bytes, bool allowEof,
            CancellationToken cancellationToken)
        {
            int count = 0;
            while (count < bytes.Length)
            {
                int read = await stream.ReadAsync(bytes, count, bytes.Length - count, cancellationToken)
                    .ConfigureAwait(false);
                if (read == 0)
                {
                    if (count == 0 && allowEof)
                        return false;
                    throw new InvalidDataException("TCP 帧尚未收完整，连接已结束。");
                }
                count += read;
            }
            return true;
        }

        private static void WriteText(BinaryWriter writer, string text, int maxBytes, string paramName)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("公开文本字段不能为空。", paramName);
            int byteCount = Utf8.GetByteCount(text);
            if (byteCount > maxBytes)
                throw new ArgumentException("公开文本字段超过 UTF-8 字节上限。", paramName);

            writer.Write((ushort)byteCount);
            writer.Write(Utf8.GetBytes(text));
        }

        private static string ReadText(BinaryReader reader, int maxBytes)
        {
            int length = reader.ReadUInt16();
            if (length == 0 || length > maxBytes)
                throw new InvalidDataException("公开文本字段长度无效。");
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
                throw new EndOfStreamException();
            string text = Utf8.GetString(bytes);
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidDataException("公开文本字段不能为空。");
            return text;
        }
    }
}
