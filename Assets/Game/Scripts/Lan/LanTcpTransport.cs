using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace ColdHer.Lan
{
    public enum LanTransportEventType
    {
        Connected,
        Message,
        Disconnected
    }

    public enum LanDisconnectReason
    {
        None,
        LocalClosed,
        RemoteClosed,
        InvalidFrame,
        SocketError,
        HeartbeatTimeout
    }

    public sealed class LanTransportEvent
    {
        private readonly IPEndPoint remoteEndPoint;

        internal LanTransportEvent(LanTransportEventType type, long connectionId, IPEndPoint remoteEndPoint,
            ReadOnlyMemory<byte> payload, LanDisconnectReason disconnectReason)
        {
            Type = type;
            ConnectionId = connectionId;
            this.remoteEndPoint = remoteEndPoint;
            Payload = payload;
            DisconnectReason = disconnectReason;
        }

        public LanTransportEventType Type { get; }
        public long ConnectionId { get; }
        public IPEndPoint RemoteEndPoint => new IPEndPoint(remoteEndPoint.Address, remoteEndPoint.Port);
        public ReadOnlyMemory<byte> Payload { get; }
        public LanDisconnectReason DisconnectReason { get; }
    }

    public sealed class LanTcpTransport : IDisposable
    {
        public static readonly TimeSpan DefaultHeartbeatInterval = TimeSpan.FromSeconds(2);
        public static readonly TimeSpan DefaultHeartbeatTimeout = TimeSpan.FromSeconds(10);

        private static readonly byte[] Heartbeat = LanWireCodec.EncodeFrame(LanFrameType.Heartbeat, Array.Empty<byte>());
        private readonly object gate = new object();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Dictionary<long, Peer> peers = new Dictionary<long, Peer>();
        private readonly HashSet<TcpClient> connecting = new HashSet<TcpClient>();
        private readonly Queue<LanTransportEvent> events = new Queue<LanTransportEvent>();
        private readonly TimeSpan heartbeatInterval;
        private readonly TimeSpan heartbeatTimeout;
        private TcpListener listener;
        private long nextConnectionId;
        private bool disposed;

        public LanTcpTransport(TimeSpan? heartbeatInterval = null, TimeSpan? heartbeatTimeout = null)
        {
            this.heartbeatInterval = heartbeatInterval ?? DefaultHeartbeatInterval;
            this.heartbeatTimeout = heartbeatTimeout ?? DefaultHeartbeatTimeout;
            if (this.heartbeatInterval.TotalMilliseconds < 1 || this.heartbeatInterval.TotalMilliseconds > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(heartbeatInterval));
            if (this.heartbeatTimeout <= this.heartbeatInterval || this.heartbeatTimeout.TotalMilliseconds > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(heartbeatTimeout));
        }

        // 传 0 时由系统分配端口。返回实际监听端口。
        public int StartListening(int port = 0, IPAddress bindAddress = null)
        {
            var endpoint = new IPEndPoint(bindAddress ?? IPAddress.Any, port);
            RequireIPv4(endpoint);
            lock (gate)
            {
                ThrowIfDisposed();
                if (listener != null)
                    throw new InvalidOperationException("TCP 监听已经启动。");

                var server = new TcpListener(endpoint);
                try
                {
                    server.Start();
                    listener = server;
                    _ = Task.Run(() => AcceptLoopAsync(server));
                    return ((IPEndPoint)server.LocalEndpoint).Port;
                }
                catch
                {
                    server.Stop();
                    throw;
                }
            }
        }

        public async Task<long> ConnectAsync(IPEndPoint endPoint, CancellationToken cancellationToken = default)
        {
            if (endPoint == null)
                throw new ArgumentNullException(nameof(endPoint));
            RequireIPv4(endPoint);
            cancellationToken.ThrowIfCancellationRequested();

            TcpClient client;
            lock (gate)
            {
                ThrowIfDisposed();
                client = new TcpClient(AddressFamily.InterNetwork);
                connecting.Add(client);
            }

            try
            {
                using (cancellationToken.Register(client.Close))
                {
                    await client.ConnectAsync(endPoint.Address, endPoint.Port).ConfigureAwait(false);
                }

                lock (gate)
                {
                    ThrowIfDisposed();
                    cancellationToken.ThrowIfCancellationRequested();
                    connecting.Remove(client);
                    return AddPeer(client);
                }
            }
            catch (Exception error) when (cancellationToken.IsCancellationRequested &&
                (error is SocketException || error is ObjectDisposedException))
            {
                client.Dispose();
                throw new OperationCanceledException(cancellationToken);
            }
            catch
            {
                client.Dispose();
                throw;
            }
            finally
            {
                lock (gate)
                    connecting.Remove(client);
            }
        }

        // 成功表示已复制并入发送队列。连接断开前仍可能有未发出的数据。
        public bool TrySend(long connectionId, byte[] payload)
        {
            lock (gate)
            {
                if (!peers.TryGetValue(connectionId, out var peer))
                    return false;

                QueueWrite(peer, LanWireCodec.EncodeFrame(LanFrameType.Data, payload));
                return true;
            }
        }

        public bool Disconnect(long connectionId)
        {
            lock (gate)
            {
                if (!peers.TryGetValue(connectionId, out var peer))
                    return false;

                ClosePeer(peer, LanDisconnectReason.LocalClosed);
                return true;
            }
        }

        // 在主线程调用。每个连接的 Connected、Message、Disconnected 按顺序出队。
        public bool Poll(out LanTransportEvent item)
        {
            lock (gate)
            {
                if (events.Count == 0)
                {
                    item = null;
                    return false;
                }

                item = events.Dequeue();
                return true;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;

                disposed = true;
                listener?.Stop();
                foreach (TcpClient pending in connecting)
                    pending.Dispose();
                connecting.Clear();
                foreach (Peer peer in new List<Peer>(peers.Values))
                    ClosePeer(peer, LanDisconnectReason.LocalClosed);
            }
        }

        private async Task AcceptLoopAsync(TcpListener server)
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await server.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (SocketException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (InvalidOperationException)
                {
                    // Stop 可能在两个 Accept 之间先于后台循环完成。
                    return;
                }

                lock (gate)
                {
                    if (disposed)
                    {
                        client.Dispose();
                        return;
                    }

                    try
                    {
                        AddPeer(client);
                    }
                    catch (Exception error) when (error is SocketException || error is InvalidOperationException)
                    {
                        client.Dispose();
                    }
                }
            }
        }

        private long AddPeer(TcpClient client)
        {
            client.NoDelay = true;
            var remoteEndPoint = (IPEndPoint)client.Client.RemoteEndPoint;
            var peer = new Peer(++nextConnectionId, client, remoteEndPoint, clock.Elapsed);
            peers.Add(peer.Id, peer);
            Publish(peer, LanTransportEventType.Connected);
            _ = Task.Run(() => RunPeerAsync(peer));
            return peer.Id;
        }

        private async Task RunPeerAsync(Peer peer)
        {
            CancellationToken stop = peer.Stop.Token;
            await Task.WhenAll(ReadLoopAsync(peer, stop), WriteLoopAsync(peer, stop), HeartbeatLoopAsync(peer, stop))
                .ConfigureAwait(false);
            lock (gate)
            {
                peer.SendReady.Dispose();
                peer.Stop.Dispose();
            }
        }

        private async Task ReadLoopAsync(Peer peer, CancellationToken stop)
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    LanFrame frame = await LanWireCodec.ReadFrameAsync(peer.Stream, stop).ConfigureAwait(false);
                    if (frame == null)
                    {
                        ClosePeer(peer, LanDisconnectReason.RemoteClosed);
                        return;
                    }

                    lock (gate)
                    {
                        if (!peers.ContainsKey(peer.Id))
                            return;

                        peer.LastReceived = clock.Elapsed;
                        if (frame.Type == LanFrameType.Data)
                            Publish(peer, LanTransportEventType.Message, frame.Payload);
                    }
                }
            }
            catch (InvalidDataException)
            {
                ClosePeer(peer, LanDisconnectReason.InvalidFrame);
            }
            catch (Exception error) when (IsSocketClosure(error))
            {
                ClosePeer(peer, LanDisconnectReason.SocketError);
            }
        }

        private async Task WriteLoopAsync(Peer peer, CancellationToken stop)
        {
            try
            {
                while (true)
                {
                    await peer.SendReady.WaitAsync(stop).ConfigureAwait(false);
                    byte[] packet;
                    lock (gate)
                    {
                        if (stop.IsCancellationRequested)
                            return;

                        packet = peer.Outbound.Dequeue();
                        if (ReferenceEquals(packet, Heartbeat))
                            peer.HeartbeatQueued = false;
                    }

                    await peer.Stream.WriteAsync(packet, 0, packet.Length, stop).ConfigureAwait(false);
                }
            }
            catch (Exception error) when (IsSocketClosure(error))
            {
                ClosePeer(peer, LanDisconnectReason.SocketError);
            }
        }

        private async Task HeartbeatLoopAsync(Peer peer, CancellationToken stop)
        {
            TimeSpan nextHeartbeat = clock.Elapsed + heartbeatInterval;
            try
            {
                while (true)
                {
                    TimeSpan delay;
                    lock (gate)
                    {
                        if (stop.IsCancellationRequested)
                            return;

                        TimeSpan now = clock.Elapsed;
                        TimeSpan remaining = heartbeatTimeout - (now - peer.LastReceived);
                        if (remaining <= TimeSpan.Zero)
                        {
                            ClosePeer(peer, LanDisconnectReason.HeartbeatTimeout);
                            return;
                        }

                        if (now >= nextHeartbeat)
                        {
                            if (!peer.HeartbeatQueued)
                            {
                                peer.HeartbeatQueued = true;
                                QueueWrite(peer, Heartbeat);
                            }
                            nextHeartbeat = now + heartbeatInterval;
                        }

                        TimeSpan untilHeartbeat = nextHeartbeat - now;
                        delay = remaining < untilHeartbeat ? remaining : untilHeartbeat;
                    }
                    await Task.Delay((int)Math.Ceiling(delay.TotalMilliseconds), stop).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                // ClosePeer 已发布断开通知。
            }
        }

        private static void QueueWrite(Peer peer, byte[] packet)
        {
            peer.Outbound.Enqueue(packet);
            peer.SendReady.Release();
        }

        private void Publish(Peer peer, LanTransportEventType type, ReadOnlyMemory<byte> payload = default,
            LanDisconnectReason reason = LanDisconnectReason.None)
        {
            events.Enqueue(new LanTransportEvent(type, peer.Id, peer.RemoteEndPoint, payload, reason));
        }

        private void ClosePeer(Peer peer, LanDisconnectReason reason)
        {
            lock (gate)
            {
                if (!peers.Remove(peer.Id))
                    return;

                Publish(peer, LanTransportEventType.Disconnected, reason: reason);
                peer.Stop.Cancel();
                peer.Client.Dispose();
                peer.Outbound.Clear();
            }
        }

        private static bool IsSocketClosure(Exception error)
        {
            return error is IOException || error is SocketException ||
                error is ObjectDisposedException || error is OperationCanceledException;
        }

        private static void RequireIPv4(IPEndPoint endPoint)
        {
            if (endPoint.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException("局域网传输仅支持 IPv4。", nameof(endPoint));
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(LanTcpTransport));
        }

        private sealed class Peer
        {
            public Peer(long id, TcpClient client, IPEndPoint remoteEndPoint, TimeSpan lastReceived)
            {
                Id = id;
                Client = client;
                RemoteEndPoint = remoteEndPoint;
                LastReceived = lastReceived;
                Stream = client.GetStream();
            }

            public long Id { get; }
            public TcpClient Client { get; }
            public IPEndPoint RemoteEndPoint { get; }
            public NetworkStream Stream { get; }
            public Queue<byte[]> Outbound { get; } = new Queue<byte[]>();
            public SemaphoreSlim SendReady { get; } = new SemaphoreSlim(0);
            public CancellationTokenSource Stop { get; } = new CancellationTokenSource();
            public TimeSpan LastReceived { get; set; }
            public bool HeartbeatQueued { get; set; }
        }
    }
}
