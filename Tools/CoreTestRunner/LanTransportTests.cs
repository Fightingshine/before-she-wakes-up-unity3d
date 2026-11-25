using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ColdHer.Lan;

namespace CoreTestRunner
{
    internal static class LanTransportTests
    {
        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return (nameof(LanWire_SplitFramesAndRejectInvalidLengths), LanWire_SplitFramesAndRejectInvalidLengths);
            yield return (nameof(LanWire_ValidatesDiscoveryPacketsAndCatalogVersion), LanWire_ValidatesDiscoveryPacketsAndCatalogVersion);
            yield return (nameof(LanDiscovery_DeduplicatesAndExpires), LanDiscovery_DeduplicatesAndExpires);
            yield return (nameof(LanDiscovery_UsesTheReplySourceAndIgnoresMalformedDatagrams), LanDiscovery_UsesTheReplySourceAndIgnoresMalformedDatagrams);
            yield return (nameof(LanTransport_ConnectAndDisconnectOverLoopback), LanTransport_ConnectAndDisconnectOverLoopback);
            yield return (nameof(LanTransport_ReceivesPartialAndCoalescedWrites), LanTransport_ReceivesPartialAndCoalescedWrites);
            yield return (nameof(LanTransport_DisconnectsPeersThatSendInvalidHeaders), LanTransport_DisconnectsPeersThatSendInvalidHeaders);
            yield return (nameof(LanTransport_KeepsIdlePeersAliveAndConsumesHeartbeats), LanTransport_KeepsIdlePeersAliveAndConsumesHeartbeats);
            yield return (nameof(LanTransport_TimesOutSilentPeers), LanTransport_TimesOutSilentPeers);
        }

        private static void LanWire_SplitFramesAndRejectInvalidLengths()
        {
            byte[] maxPayload = new byte[LanWireCodec.MaxPayloadBytes];
            maxPayload[0] = 45;
            maxPayload[maxPayload.Length - 1] = 76;
            byte[] maxFrame = LanWireCodec.EncodeFrame(LanFrameType.Data, maxPayload);
            Equal(64 * 1024, maxFrame.Length);
            byte[] smallFrame = LanWireCodec.EncodeFrame(LanFrameType.Data, new byte[] { 1, 2, 3 });
            using var split = new ChunkedStream(smallFrame.Concat(maxFrame).ToArray());
            Check(ReadFrame(split).Payload.Span.SequenceEqual(new byte[] { 1, 2, 3 }), "半包应按顺序重组");
            Check(ReadFrame(split).Payload.Span.SequenceEqual(maxPayload), "粘包应读出第二帧");
            Check(ReadFrame(split) == null, "帧边界上的 EOF 应正常结束");

            Expect<ArgumentOutOfRangeException>(() =>
                LanWireCodec.EncodeFrame(LanFrameType.Data, new byte[maxPayload.Length + 1]));
            Expect<ArgumentException>(() => LanWireCodec.EncodeFrame(LanFrameType.Heartbeat, new byte[] { 1 }));

            foreach (byte[] invalidHeader in InvalidHeaders())
            {
                using var invalid = new MemoryStream(invalidHeader);
                Expect<InvalidDataException>(() => ReadFrame(invalid));
                Equal((long)LanWireCodec.HeaderBytes, invalid.Position, "错误头部应独立于 payload 被拒绝");
            }

            foreach (int length in new[] { 1, LanWireCodec.HeaderBytes + 1 })
            {
                using var truncated = new MemoryStream(smallFrame.Take(length).ToArray());
                Expect<InvalidDataException>(() => ReadFrame(truncated));
            }
        }

        private static void LanWire_ValidatesDiscoveryPacketsAndCatalogVersion()
        {
            string catalogVersion = LanWireCodec.ComputeRoleCatalogVersion(new[] { "林浅", "su-yan" });
            Equal(catalogVersion, LanWireCodec.ComputeRoleCatalogVersion(new[] { "su-yan", "林浅", "林浅" }));
            Check(catalogVersion != LanWireCodec.ComputeRoleCatalogVersion(new[] { "su-yan" }), "可用角色变化应改变版本");
            Check(LanWireCodec.ComputeRoleCatalogVersion(new[] { "ab", "c" }) !=
                LanWireCodec.ComputeRoleCatalogVersion(new[] { "a", "bc" }), "ID 组合边界应参与版本计算");

            var original = new LanRoomAnnouncement(Guid.NewGuid(), "校园房间", "夏弥", LanRoomMode.Score,
                LanRoomState.Waiting, 3, 4, 39741, "rules-1", catalogVersion, true);
            byte[] valid = LanWireCodec.EncodeAnnouncement(original);
            Check(LanWireCodec.TryDecodeAnnouncement(valid, out var decoded), "应解码房间公开字段");
            Equal(original.RoomId, decoded.RoomId);
            Equal(original.RoomName, decoded.RoomName);
            Equal(original.HostName, decoded.HostName);
            Equal(original.Mode, decoded.Mode);
            Equal(original.State, decoded.State);
            Equal(original.PlayerCount, decoded.PlayerCount);
            Equal(original.Capacity, decoded.Capacity);
            Equal(original.TcpPort, decoded.TcpPort);
            Equal(LanWireCodec.ProtocolVersion, decoded.ProtocolVersion);
            Equal(original.RulesVersion, decoded.RulesVersion);
            Equal(catalogVersion, decoded.RoleCatalogVersion);
            Check(decoded.ReturningPlayersOnly, "积分房应保留限制标记");

            byte[] probe = LanWireCodec.EncodeProbe();
            Check(LanWireCodec.IsDiscoveryProbe(probe), "应识别发现探测");
            Check(!LanWireCodec.IsDiscoveryProbe(probe.Concat(new byte[] { 0 }).ToArray()), "探测不允许尾随字节");
            byte[] wrongVersion = (byte[])valid.Clone();
            wrongVersion[4] ^= 0x7f;
            byte[] invalidUtf8 = (byte[])valid.Clone();
            invalidUtf8[LanWireCodec.HeaderBytes + 16 + 2] = 0xff;
            foreach (byte[] invalid in new[] { new byte[1201], probe, wrongVersion, invalidUtf8, valid.Take(valid.Length - 1).ToArray() })
                Check(!LanWireCodec.TryDecodeAnnouncement(invalid, out _), "非法 UDP 报文应被丢弃");

            Equal(1200, LanWireCodec.MaxDiscoveryDatagramBytes);
            Expect<ArgumentException>(() => LanWireCodec.EncodeAnnouncement(Room(Guid.NewGuid(), new string('房', 400), 39741)));
        }

        private static void LanDiscovery_DeduplicatesAndExpires()
        {
            Equal(39740, LanDiscovery.DiscoveryPort);
            Equal(TimeSpan.FromSeconds(6), LanDiscovery.RoomLifetime);
            var roomId = Guid.NewGuid();
            using var host = LanDiscovery.StartHost(0, IPAddress.Loopback);
            host.SetAnnouncement(Room(roomId, "房间 A", 39741));
            using var browser = LanDiscovery.StartBrowser(new IPEndPoint(IPAddress.Loopback, host.LocalPort),
                TimeSpan.FromMilliseconds(50));
            Check(browser.LocalPort != host.LocalPort && browser.LocalPort > 0, "浏览器应绑定独立临时端口");
            WaitFor(() => browser.GetRooms().Count == 1, "主机应单播回复");
            Equal(IPAddress.Loopback, browser.GetRooms()[0].EndPoint.Address);
            Equal(39741, browser.GetRooms()[0].EndPoint.Port);

            host.SetAnnouncement(Room(roomId, "房间 B", 39742));
            WaitFor(() => browser.GetRooms().Any(room => room.Announcement.RoomName == "房间 B"), "同房间应更新字段");
            Equal(1, browser.GetRooms().Count);
            Equal(39742, browser.GetRooms()[0].EndPoint.Port);

            host.Dispose();
            Check(browser.GetRooms().Count == 1, "关闭主机后已有条目应暂时保留");
            WaitFor(() => browser.GetRooms().Count == 0, "关闭的房间应在停止刷新后过期",
                LanDiscovery.RoomLifetime + TimeSpan.FromSeconds(2));
        }

        private static void LanDiscovery_UsesTheReplySourceAndIgnoresMalformedDatagrams()
        {
            using var rawHost = new UdpClient(new IPEndPoint(IPAddress.Parse("127.0.0.2"), 0));
            var hostEndPoint = (IPEndPoint)rawHost.Client.LocalEndPoint;
            using var browser = LanDiscovery.StartBrowser(hostEndPoint);
            var probe = Await(rawHost.ReceiveAsync());
            Equal(browser.LocalPort, probe.RemoteEndPoint.Port);
            Check(LanWireCodec.IsDiscoveryProbe(probe.Buffer), "浏览器应发探测");
            Guid roomId = Guid.NewGuid();
            byte[] reply = LanWireCodec.EncodeAnnouncement(Room(roomId, "原始 UDP 房间", 39801));
            byte[] malformed = LanWireCodec.EncodeAnnouncement(Room(Guid.NewGuid(), "畸形 UDP 房间", 39802));
            malformed[4] ^= 0x7f;
            byte[] invalid = new byte[1201];
            Buffer.BlockCopy(malformed, 0, invalid, 0, malformed.Length);
            rawHost.Send(invalid, invalid.Length, probe.RemoteEndPoint);
            rawHost.Send(malformed, malformed.Length, probe.RemoteEndPoint);
            rawHost.Send(reply, reply.Length, probe.RemoteEndPoint);
            WaitFor(() => browser.GetRooms().Any(found => found.Announcement.RoomId == roomId), "应接受合法 UDP 回复");
            var room = browser.GetRooms().Single();
            Equal(hostEndPoint.Address, room.EndPoint.Address);
            Equal(39801, room.EndPoint.Port);
        }

        private static void LanTransport_ConnectAndDisconnectOverLoopback()
        {
            using var host = new LanTcpTransport();
            using var client = new LanTcpTransport();
            int port = host.StartListening(0, IPAddress.Loopback);
            var endpoint = new IPEndPoint(IPAddress.Loopback, port);
            long clientId = Await(client.ConnectAsync(endpoint));
            var joined = NextEvent(host, LanTransportEventType.Connected);
            Equal(clientId, NextEvent(client, LanTransportEventType.Connected).ConnectionId);
            Equal(IPAddress.Loopback, joined.RemoteEndPoint.Address);

            byte[] outbound = { 8, 12, 19 };
            Check(client.TrySend(clientId, outbound), "连接后应能入发送队列");
            outbound[0] = 0;
            var message = NextEvent(host, LanTransportEventType.Message);
            Equal(joined.ConnectionId, message.ConnectionId);
            Check(message.Payload.Span.SequenceEqual(new byte[] { 8, 12, 19 }), "发送队列应保留独立字节副本");
            Check(host.TrySend(joined.ConnectionId, Array.Empty<byte>()), "应支持空业务 payload");
            Equal(0, NextEvent(client, LanTransportEventType.Message).Payload.Length);

            using var secondClient = new LanTcpTransport();
            long secondId = Await(secondClient.ConnectAsync(endpoint));
            long secondHostId = NextEvent(host, LanTransportEventType.Connected).ConnectionId;
            Check(secondHostId != joined.ConnectionId, "每个客机应有独立的连接 ID");
            Equal(secondId, NextEvent(secondClient, LanTransportEventType.Connected).ConnectionId);
            Check(host.TrySend(secondHostId, new byte[] { 52 }), "主机应按连接发送");
            Equal((byte)52, NextEvent(secondClient, LanTransportEventType.Message).Payload.Span[0]);

            Check(client.Disconnect(clientId), "应关闭活跃连接");
            Check(!client.Disconnect(clientId), "重复关闭应为无操作");
            Equal(LanDisconnectReason.LocalClosed, NextEvent(client, LanTransportEventType.Disconnected).DisconnectReason);
            Equal(LanDisconnectReason.RemoteClosed, NextEvent(host, LanTransportEventType.Disconnected).DisconnectReason);
            Check(!client.TrySend(clientId, outbound), "断线后应拒绝发送");
            Check(!client.Poll(out _) && !host.Poll(out _), "断开通知应只出现一次");
            host.Dispose();
            Equal(secondHostId, NextEvent(host, LanTransportEventType.Disconnected).ConnectionId);
            Equal(secondId, NextEvent(secondClient, LanTransportEventType.Disconnected).ConnectionId);
            using var replacement = new LanTcpTransport();
            Equal(port, replacement.StartListening(port, IPAddress.Loopback), "关闭后监听端口应可重新绑定");
        }

        private static void LanTransport_ReceivesPartialAndCoalescedWrites()
        {
            using var host = new LanTcpTransport();
            int port = host.StartListening(0, IPAddress.Loopback);
            using var peer = new TcpClient(AddressFamily.InterNetwork);
            Await(peer.ConnectAsync(IPAddress.Loopback, port));
            NextEvent(host, LanTransportEventType.Connected);
            var stream = peer.GetStream();

            byte[] first = LanWireCodec.EncodeFrame(LanFrameType.Data, new byte[] { 1, 2 });
            byte[] second = LanWireCodec.EncodeFrame(LanFrameType.Data, new byte[] { 3, 4 });
            stream.Write(first, 0, 3);
            Check(!SpinWait.SpinUntil(() => host.Poll(out _), 80), "半个帧头不应生成事件");
            stream.Write(first, 3, LanWireCodec.HeaderBytes - 2);
            Check(!SpinWait.SpinUntil(() => host.Poll(out _), 80), "半个 payload 不应生成事件");
            byte[] rest = first.Skip(LanWireCodec.HeaderBytes + 1).Concat(second).ToArray();
            stream.Write(rest, 0, rest.Length);
            Check(NextEvent(host, LanTransportEventType.Message).Payload.Span.SequenceEqual(new byte[] { 1, 2 }),
                "首帧应完整到达");
            Check(NextEvent(host, LanTransportEventType.Message).Payload.Span.SequenceEqual(new byte[] { 3, 4 }),
                "粘连的第二帧应独立到达");
        }

        private static void LanTransport_DisconnectsPeersThatSendInvalidHeaders()
        {
            using var host = new LanTcpTransport();
            int port = host.StartListening(0, IPAddress.Loopback);
            foreach (byte[] header in InvalidHeaders())
            {
                using var peer = new TcpClient(AddressFamily.InterNetwork);
                Await(peer.ConnectAsync(IPAddress.Loopback, port));
                long id = NextEvent(host, LanTransportEventType.Connected).ConnectionId;
                peer.GetStream().Write(header, 0, header.Length);
                var disconnected = NextEvent(host, LanTransportEventType.Disconnected);
                Equal(id, disconnected.ConnectionId);
                Equal(LanDisconnectReason.InvalidFrame, disconnected.DisconnectReason);
            }
        }

        private static void LanTransport_KeepsIdlePeersAliveAndConsumesHeartbeats()
        {
            Equal(TimeSpan.FromSeconds(2), LanTcpTransport.DefaultHeartbeatInterval);
            Equal(TimeSpan.FromSeconds(10), LanTcpTransport.DefaultHeartbeatTimeout);
            TimeSpan interval = TimeSpan.FromMilliseconds(40);
            TimeSpan timeout = TimeSpan.FromMilliseconds(450);
            using var host = new LanTcpTransport(interval, timeout);
            using var client = new LanTcpTransport(interval, timeout);
            int port = host.StartListening(0, IPAddress.Loopback);
            long clientId = Await(client.ConnectAsync(new IPEndPoint(IPAddress.Loopback, port)));
            NextEvent(host, LanTransportEventType.Connected);
            NextEvent(client, LanTransportEventType.Connected);

            Check(!SpinWait.SpinUntil(() => host.Poll(out _) || client.Poll(out _), 800), "空闲时心跳应维持连接且不进入 Poll");
            Check(client.TrySend(clientId, new byte[] { 27 }), "超过超时时长后应依然能发送");
            Equal((byte)27, NextEvent(host, LanTransportEventType.Message).Payload.Span[0]);
        }

        private static void LanTransport_TimesOutSilentPeers()
        {
            using var host = new LanTcpTransport(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(450));
            int port = host.StartListening(0, IPAddress.Loopback);
            using var peer = new TcpClient(AddressFamily.InterNetwork);
            Await(peer.ConnectAsync(IPAddress.Loopback, port));
            NextEvent(host, LanTransportEventType.Connected);
            var heartbeat = Await(LanWireCodec.ReadFrameAsync(peer.GetStream()));
            Equal(LanFrameType.Heartbeat, heartbeat.Type);
            Equal(0, heartbeat.Payload.Length);
            Equal(LanDisconnectReason.HeartbeatTimeout, NextEvent(host, LanTransportEventType.Disconnected).DisconnectReason);
        }

        private static LanRoomAnnouncement Room(Guid id, string name, int port)
        {
            return new LanRoomAnnouncement(id, name, "房主", LanRoomMode.Free, LanRoomState.Waiting,
                1, 4, port, "rules-1", "roles-1");
        }

        private static IEnumerable<byte[]> InvalidHeaders()
        {
            byte[] header = LanWireCodec.EncodeFrame(LanFrameType.Data, Array.Empty<byte>());
            // 魔数、版本、类型、负长度、超长和心跳携带 payload。
            foreach (int offset in new[] { 0, 4, 6 })
            {
                byte[] invalid = (byte[])header.Clone();
                invalid[offset] = 0xff;
                yield return invalid;
            }

            byte[] negativeLength = (byte[])header.Clone();
            negativeLength[10] = 0xff;
            yield return negativeLength;

            byte[] oversized = (byte[])header.Clone();
            oversized[9] = 1;
            yield return oversized;

            byte[] heartbeatWithPayload = LanWireCodec.EncodeFrame(LanFrameType.Heartbeat, Array.Empty<byte>());
            heartbeatWithPayload[7] = 1;
            yield return heartbeatWithPayload;
        }

        private static LanFrame ReadFrame(Stream stream) => Await(LanWireCodec.ReadFrameAsync(stream));

        private static LanTransportEvent NextEvent(LanTcpTransport transport, LanTransportEventType expectedType)
        {
            LanTransportEvent next = null;
            WaitFor(() => transport.Poll(out next), $"没有收到 {expectedType}");
            Equal(expectedType, next.Type);
            return next;
        }

        private static void WaitFor(Func<bool> condition, string message, TimeSpan? timeout = null)
        {
            Check(SpinWait.SpinUntil(condition, timeout ?? TimeSpan.FromSeconds(4)), message);
        }

        private static void Await(Task task)
        {
            var completed = Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(4))).GetAwaiter().GetResult();
            if (completed != task)
                throw new TimeoutException("等待套接字操作超时。");
            task.GetAwaiter().GetResult();
        }

        private static T Await<T>(Task<T> task)
        {
            Await((Task)task);
            return task.GetAwaiter().GetResult();
        }

        private static void Expect<TException>(Action action) where TException : Exception
        {
            try { action(); }
            catch (TException) { return; }
            throw new InvalidOperationException($"应抛出 {typeof(TException).Name}");
        }

        private static void Equal<T>(T expected, T actual, string message = "值不相等")
        {
            Check(EqualityComparer<T>.Default.Equals(expected, actual), $"{message}，预期 {expected}，实际 {actual}");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private sealed class ChunkedStream : MemoryStream
        {
            public ChunkedStream(byte[] buffer) : base(buffer) { }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return base.ReadAsync(buffer, offset, Math.Min(count, 3), cancellationToken);
            }
        }
    }
}
