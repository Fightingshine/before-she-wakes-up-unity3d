using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace ColdHer.Lan
{
    public sealed class LanDiscoveredRoom
    {
        private readonly IPAddress address;

        internal LanDiscoveredRoom(LanRoomAnnouncement announcement, IPAddress address, TimeSpan lastSeen)
        {
            Announcement = announcement;
            this.address = address;
            LastSeen = lastSeen;
        }

        public LanRoomAnnouncement Announcement { get; }
        public IPEndPoint EndPoint => new IPEndPoint(address, Announcement.TcpPort);
        internal TimeSpan LastSeen { get; }
    }

    public sealed class LanDiscovery : IDisposable
    {
        public const int DiscoveryPort = 39740;
        public static readonly TimeSpan RoomLifetime = TimeSpan.FromSeconds(6);
        public static readonly TimeSpan DefaultProbeInterval = TimeSpan.FromSeconds(2);

        private static readonly byte[] Probe = LanWireCodec.EncodeProbe();
        private readonly object gate = new object();
        private readonly Dictionary<Guid, LanDiscoveredRoom> rooms = new Dictionary<Guid, LanDiscoveredRoom>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly UdpClient socket;
        private readonly IPEndPoint probeTarget;
        private readonly Timer probeTimer;
        private byte[] announcement;
        private bool disposed;

        private LanDiscovery(UdpClient socket, IPEndPoint probeTarget, TimeSpan probeInterval)
        {
            this.socket = socket;
            this.probeTarget = probeTarget;
            LocalPort = ((IPEndPoint)socket.Client.LocalEndPoint).Port;
            _ = ReceiveLoopAsync();

            if (probeTarget != null)
                probeTimer = new Timer(_ => ProbeNow(), null, TimeSpan.Zero, probeInterval);
        }

        public int LocalPort { get; }

        public static LanDiscovery StartHost(int discoveryPort = DiscoveryPort, IPAddress bindAddress = null)
        {
            var endpoint = new IPEndPoint(bindAddress ?? IPAddress.Any, discoveryPort);
            RequireIPv4(endpoint);
            return Start(endpoint, null, TimeSpan.Zero);
        }

        public static LanDiscovery StartBrowser(IPEndPoint probeEndPoint = null, TimeSpan? probeInterval = null)
        {
            var target = probeEndPoint ?? new IPEndPoint(IPAddress.Broadcast, DiscoveryPort);
            RequireIPv4(target);
            if (target.Port == 0)
                throw new ArgumentOutOfRangeException(nameof(probeEndPoint));

            TimeSpan interval = probeInterval ?? DefaultProbeInterval;
            if (interval.TotalMilliseconds < 1 || interval.TotalMilliseconds > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(probeInterval));

            return Start(new IPEndPoint(IPAddress.Any, 0), new IPEndPoint(target.Address, target.Port), interval);
        }

        // 传 null 暂停回应，现有浏览器条目按正常时限过期。
        public void SetAnnouncement(LanRoomAnnouncement room)
        {
            if (probeTarget != null)
                throw new InvalidOperationException("只有发现主机可以设置房间公告。");

            byte[] packet = room == null ? null : LanWireCodec.EncodeAnnouncement(room);
            lock (gate)
            {
                if (disposed)
                    throw new ObjectDisposedException(nameof(LanDiscovery));
                announcement = packet;
            }
        }

        public bool ProbeNow()
        {
            lock (gate)
            {
                if (disposed || probeTarget == null)
                    return false;

                RemoveExpiredRooms();
                bool sent = Send(Probe, probeTarget);
                if (probeTarget.Address.Equals(IPAddress.Broadcast))
                {
                    try
                    {
                        foreach (IPAddress subnetBroadcast in CollectSubnetBroadcastAddresses())
                        {
                            if (Send(Probe, new IPEndPoint(subnetBroadcast, probeTarget.Port)))
                                sent = true;
                        }
                    }
                    catch (Exception error) when (error is NetworkInformationException
                        || error is SocketException || error is NotSupportedException)
                    {
                        // 部分运行平台不开放网卡或掩码信息，仍可使用默认广播地址。
                    }
                }
                return sent;
            }
        }

        private static IEnumerable<IPAddress> CollectSubnetBroadcastAddresses()
        {
            var seen = new HashSet<IPAddress>();
            NetworkInterface[] interfaces;
            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch (NetworkInformationException)
            {
                yield break;
            }

            foreach (NetworkInterface nic in interfaces)
            {
                if (nic.OperationalStatus != OperationalStatus.Up
                    || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                IPInterfaceProperties props;
                try { props = nic.GetIPProperties(); }
                catch (NetworkInformationException) { continue; }

                foreach (UnicastIPAddressInformation unicast in props.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || unicast.IPv4Mask == null)
                        continue;

                    byte[] ip = unicast.Address.GetAddressBytes();
                    byte[] mask = unicast.IPv4Mask.GetAddressBytes();
                    if (ip.Length != 4 || mask.Length != 4) continue;

                    var bcast = new byte[4];
                    for (int i = 0; i < 4; i++) bcast[i] = (byte)(ip[i] | ~mask[i]);
                    var addr = new IPAddress(bcast);
                    if (!addr.Equals(IPAddress.Broadcast) && seen.Add(addr))
                        yield return addr;
                }
            }
        }

        public IReadOnlyList<LanDiscoveredRoom> GetRooms()
        {
            lock (gate)
            {
                RemoveExpiredRooms();
                return new List<LanDiscoveredRoom>(rooms.Values).AsReadOnly();
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;

                disposed = true;
                probeTimer?.Dispose();
                socket.Close();
                rooms.Clear();
            }
        }

        private static LanDiscovery Start(IPEndPoint localEndPoint, IPEndPoint target, TimeSpan interval)
        {
            var socket = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                // Windows 默认允许地址复用，其他平台保留默认的不复用绑定。
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                    socket.ExclusiveAddressUse = true;
                socket.Client.Bind(localEndPoint);
                if (target != null)
                    socket.EnableBroadcast = true;
                return new LanDiscovery(socket, target, interval);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        private static void RequireIPv4(IPEndPoint endPoint)
        {
            if (endPoint.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException("局域网发现仅支持 IPv4。", nameof(endPoint));
        }

        private async Task ReceiveLoopAsync()
        {
            while (true)
            {
                UdpReceiveResult received;
                try
                {
                    received = await socket.ReceiveAsync().ConfigureAwait(false);
                }
                catch (SocketException error) when (error.SocketErrorCode == SocketError.ConnectionReset ||
                    error.SocketErrorCode == SocketError.MessageSize)
                {
                    // Windows 可能把对端端口不可达作为 UDP 接收错误上报。
                    continue;
                }
                catch (SocketException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                if (probeTarget == null)
                {
                    if (!LanWireCodec.IsDiscoveryProbe(received.Buffer))
                        continue;
                    lock (gate)
                    {
                        if (!disposed && announcement != null)
                            Send(announcement, received.RemoteEndPoint);
                    }
                }
                else if (LanWireCodec.TryDecodeAnnouncement(received.Buffer, out var room))
                {
                    lock (gate)
                    {
                        if (!disposed)
                            rooms[room.RoomId] = new LanDiscoveredRoom(room, received.RemoteEndPoint.Address, clock.Elapsed);
                    }
                }
            }
        }

        private bool Send(byte[] packet, IPEndPoint target)
        {
            try
            {
                return socket.Send(packet, packet.Length, target) == packet.Length;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        private void RemoveExpiredRooms()
        {
            TimeSpan cutoff = clock.Elapsed - RoomLifetime;
            List<Guid> expired = null;
            foreach (var entry in rooms)
            {
                if (entry.Value.LastSeen <= cutoff)
                    (expired ??= new List<Guid>()).Add(entry.Key);
            }
            if (expired != null)
            {
                foreach (Guid id in expired)
                    rooms.Remove(id);
            }
        }
    }
}
