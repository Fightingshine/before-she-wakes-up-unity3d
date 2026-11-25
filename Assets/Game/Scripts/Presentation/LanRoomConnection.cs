using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using ColdHer.Core;
using ColdHer.Lan;
using UnityEngine;

namespace ColdHer.Presentation
{
    [Serializable]
    public sealed class LanRoomPersonView
    {
        public string Id;
        public string Nickname;
        public int Seat;
        public int Points;
        public bool Online;
        public bool Champion;
    }

    [Serializable]
    public sealed class LanLobbyView
    {
        public string Name;
        public int Mode;
        public int Phase;
        public int TargetScore;
        public int SeatCount;
        public int HumanCount;
        public bool RosterLocked;
        public LanLobbySeatView[] Seats;
        public LanRoomPersonView[] People;
    }

    [Serializable]
    public sealed class LanLobbySeatView
    {
        public int Seat;
        public string Nickname;
        public string ParticipantId;
        public bool IsAi;
        public bool IsOnline;
    }

    [Serializable]
    internal sealed class LanAppMessage
    {
        public string Kind;
        public string ClientId;
        public string Nickname;
        public string RoomId;
        public string RulesVersion;
        public string CatalogVersion;
        public int ProtocolVersion;
        public int Seat;
        public string Text;
        public string Payload;
        public LanLobbyView Lobby;
    }

    /// <summary>跨场景的本机房间会话。传输仅在 Unity Update 线程派发。</summary>
    public sealed partial class LanRoomConnection : MonoBehaviour
    {
        public const string RulesVersion = "coldher-multi-3to6-v2";
        private const string ClientPreference = "ColdHer.Lan.ClientId";
        private static LanRoomConnection _instance;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly Dictionary<long, float> _unjoined = new Dictionary<long, float>();
        private LanDiscovery _browser;
        private LanDiscovery _advertiser;
        private LanTcpTransport _transport;
        private LanRoomSession _room;
        private Guid _clientId, _roomId;
        private int _tcpPort;
        private long _upstream;
        private string _roomName, _hostName;
        private CancellationTokenSource _joining;
        private string _catalog;
        private float _joinDeadline;

        public static LanRoomConnection Existing => _instance;
        public static LanRoomConnection GetOrCreate()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("局域网联机服务");
            _instance = go.AddComponent<LanRoomConnection>();
            DontDestroyOnLoad(go);
            return _instance;
        }

        public LanLobbyView Lobby { get; private set; }
        public string Status { get; private set; } = "";
        public bool IsHost => _room != null;
        public bool IsJoining => _joining != null;
        public int LocalSeat { get; private set; } = -1;
        public bool HasRoom => Lobby != null;
        public IReadOnlyList<LanDiscoveredRoom> Rooms => _browser?.GetRooms() ?? Array.Empty<LanDiscoveredRoom>();
        public event Action Changed;

        private void Awake()
        {
            if (!Guid.TryParse(PlayerPrefs.GetString(ClientPreference, ""), out _clientId) || _clientId == Guid.Empty)
            {
                _clientId = Guid.NewGuid();
                PlayerPrefs.SetString(ClientPreference, _clientId.ToString("N"));
            }
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "--coldher-lan-id" && Guid.TryParse(args[i + 1], out var overrideId) && overrideId != Guid.Empty)
                    _clientId = overrideId;
        }

        public void OpenBrowser()
        {
            if (_browser != null || HasRoom) return;
            try { _browser = LanDiscovery.StartBrowser(); }
            catch (Exception ex) when (ex is System.Net.Sockets.SocketException || ex is InvalidOperationException)
            { Report("无法启动局域网搜房。请检查网卡、网络隔离或防火墙的局域网权限。"); }
        }

        public void CloseBrowser()
        {
            _browser?.Dispose();
            _browser = null;
        }

        public void RefreshRooms()
        {
            OpenBrowser();
            _browser?.ProbeNow();
        }

        private bool CheckCatalog()
        {
            if (_catalog != null) return true;
            var ids = MatchAvatarCatalog.All.Where(avatar => MatchAvatarPresenter.Load(avatar.Id) != null)
                .Select(avatar => avatar.Id).ToArray();
            if (ids.Length != MatchAvatarCatalog.All.Count)
            {
                Report("角色池资源不完整，无法开始联机。请在团结引擎导入并校验牌桌角色池。");
                return false;
            }
            _catalog = LanWireCodec.ComputeRoleCatalogVersion(ids);
            return true;
        }

        public void CreateRoom(string roomName, string nickname, LanRoomPlayMode mode, int goal,
            int seatCount = GameState.DefaultPlayerCount)
        {
            if (HasRoom || IsJoining || !CheckCatalog()) return;
            try
            {
                int resolvedSeats = MatchRulePreset.IsSupported(seatCount) ? seatCount : GameState.DefaultPlayerCount;
                _roomName = CleanText(roomName, "旧校舍牌局");
                _hostName = CleanText(nickname, "房主");
                _roomId = Guid.NewGuid();
                _transport = new LanTcpTransport();
                _tcpPort = _transport.StartListening();
                _advertiser = LanDiscovery.StartHost();
                _room = new LanRoomSession(_clientId, _hostName, mode, LanWireCodec.ProtocolVersion, _catalog, goal, resolvedSeats);
                LocalSeat = 0;
                CloseBrowser();
                Status = $"已创建 {resolvedSeats} 人房间，等待同一局域网的玩家加入。";
                PublishLobby();
            }
            catch (Exception ex) when (ex is ArgumentException || ex is System.Net.Sockets.SocketException || ex is InvalidOperationException)
            {
                ResetRoom();
                Report("创建失败。请检查局域网端口是否被占用，或确认目标分为 1～99。");
                OpenBrowser();
            }
        }

        public async void JoinRoom(LanDiscoveredRoom entry, string nickname)
        {
            if (entry == null || HasRoom || IsJoining || !CheckCatalog()) return;
            if (entry.Announcement.RulesVersion != RulesVersion || entry.Announcement.RoleCatalogVersion != _catalog)
            { Report("房主的规则或角色目录与本机版本不符。"); return; }
            if (entry.Announcement.PlayerCount >= entry.Announcement.Capacity)
            { Report("房间已满。"); return; }
            var attempt = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            _joining = attempt;
            _joinDeadline = Time.realtimeSinceStartup + 9f;
            _roomId = entry.Announcement.RoomId;
            _transport = new LanTcpTransport();
            Report("正在加入房间…");
            try
            {
                long upstream = await _transport.ConnectAsync(entry.EndPoint, attempt.Token);
                if (_joining != attempt) return;
                _upstream = upstream;
                if (!Send(upstream, new LanAppMessage
                {
                    Kind = "join", ClientId = _clientId.ToString("N"), Nickname = CleanText(nickname, "夜访学生"),
                    RoomId = _roomId.ToString("N"), RulesVersion = RulesVersion, CatalogVersion = _catalog,
                    ProtocolVersion = LanWireCodec.ProtocolVersion
                }))
                { ResetRoom(); Report("未能向房主发送加入请求。"); }
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is System.Net.Sockets.SocketException
                || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                if (_joining != attempt) return;
                ResetRoom();
                Report("加入失败，房间已消失或网络无法连接。");
            }
        }

        public void Kick(string participant, bool ban)
        {
            if (_room == null || !Guid.TryParse(participant, out var id)
                || !_room.TryKick(LanRoomSession.HostConnectionId, id, out long peer, ban)) return;
            _admittedPeers.Remove(peer);
            Send(peer, new LanAppMessage { Kind = "closed", Text = ban ? "房主已将你在本房间拉黑。" : "房主将你移出了等待室。" });
            _unjoined[peer] = Time.realtimeSinceStartup + 0.6f; // 给最终提示留出发送时间。
            PublishLobby();
        }

        public void LeaveRoom()
        {
            if (_room != null) _room.TryClose(LanRoomSession.HostConnectionId);
            ResetRoom();
            Report("已离开房间。");
            OpenBrowser();
        }

        public void StartRound()
        {
            if (_room == null || !_room.CanStart) { Report("至少需要两名在线真人才能开局。"); return; }
            bool accepted = false;
            StartHostRound(ref accepted);
            if (!accepted) Report("未能启动联机牌局。");
        }

        private void Update()
        {
            if (_joining != null && Time.realtimeSinceStartup >= _joinDeadline)
            {
                ResetRoom();
                Report("房主没有回应，加入超时。");
            }
            for (int count = 0; count < 128 && _transport != null && _transport.Poll(out var item); count++)
                Receive(item);
            foreach (long peer in _unjoined.Where(pair => pair.Value <= Time.realtimeSinceStartup).Select(pair => pair.Key).ToArray())
            {
                _unjoined.Remove(peer);
                _transport?.Disconnect(peer);
            }
            UpdateRound();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!Application.isMobilePlatform || paused || _browser == null || HasRoom || IsJoining)
                return;

            // 应用后台期间可能切换 Wi-Fi。用新 socket 重新发现当前网络上的房间。
            CloseBrowser();
            OpenBrowser();
        }

        private void Receive(LanTransportEvent item)
        {
            if (item.Type == LanTransportEventType.Connected)
            {
                if (_room != null) _unjoined[item.ConnectionId] = Time.realtimeSinceStartup + 8f;
                return;
            }
            if (item.Type == LanTransportEventType.Disconnected)
            {
                _unjoined.Remove(item.ConnectionId);
                _admittedPeers.Remove(item.ConnectionId);
                if (_room != null && _room.TryDisconnect(item.ConnectionId, out int seat))
                {
                    RoundPeerDisconnected(seat);
                    PublishLobby();
                }
                else if (item.ConnectionId == _upstream)
                {
                    ResetRoom();
                    Report("房主已离线或关闭房间。");
                    OpenBrowser();
                }
                return;
            }
            LanAppMessage msg;
            try { msg = JsonUtility.FromJson<LanAppMessage>(Utf8.GetString(item.Payload.ToArray())); }
            catch (Exception ex) when (ex is ArgumentException || ex is DecoderFallbackException)
            { _transport?.Disconnect(item.ConnectionId); return; }
            if (msg == null) return;
            if (_room != null)
            {
                if (msg.Kind == "join") Admit(item.ConnectionId, msg);
                else ReceiveHostRound(item.ConnectionId, msg);
            }
            else if (item.ConnectionId == _upstream)
            {
                if (msg.Kind == "closed" || msg.Kind == "rejected")
                {
                    ResetRoom();
                    Report(msg.Text);
                    OpenBrowser();
                }
                else if (msg.Kind == "admitted")
                {
                    LocalSeat = msg.Seat;
                    _joining?.Dispose(); _joining = null;
                    CloseBrowser();
                    Report("已加入房间。");
                }
                else if (msg.Kind == "lobby" && LocalSeat > 0)
                {
                    Lobby = msg.Lobby;
                    Changed?.Invoke();
                }
                else ReceiveClientRound(msg);
            }
        }

        private void Admit(long peer, LanAppMessage message)
        {
            var match = string.Equals(message.RoomId, _roomId.ToString("N"), StringComparison.Ordinal)
                && string.Equals(message.RulesVersion, RulesVersion, StringComparison.Ordinal)
                && message.ProtocolVersion == LanWireCodec.ProtocolVersion;
            LanRoomSeat seat = null;
            var result = match && Guid.TryParse(message.ClientId, out var id)
                ? _room.TryJoin(peer, id, CleanText(message.Nickname, "夜访学生"),
                    (ushort)message.ProtocolVersion, message.CatalogVersion, out seat)
                : LanRoomJoinResult.ProtocolVersionMismatch;
            if (result != LanRoomJoinResult.Joined)
            {
                Send(peer, new LanAppMessage { Kind = "rejected", Text = JoinMessage(result) });
                if (_unjoined.ContainsKey(peer)) _unjoined[peer] = Time.realtimeSinceStartup + 0.6f;
                return;
            }
            _unjoined.Remove(peer);
            _admittedPeers.Add(peer);
            Send(peer, new LanAppMessage { Kind = "admitted", Seat = seat.SeatId });
            PublishLobby();
        }

        private static string JoinMessage(LanRoomJoinResult result) => result switch
        {
            LanRoomJoinResult.Full => "房间已满。",
            LanRoomJoinResult.Banned => "你已被当前房间拉黑。",
            LanRoomJoinResult.RosterLocked => "本场积分赛仅允许原参赛者加入。",
            LanRoomJoinResult.NotWaiting => "房间当前不允许加入。",
            LanRoomJoinResult.ProtocolVersionMismatch => "游戏规则或协议版本不符。",
            LanRoomJoinResult.RoleCatalogVersionMismatch => "房主的角色目录与本机不符。",
            _ => "当前客户端已经加入，或加入请求无效。"
        };

        private void PublishLobby()
        {
            if (_room == null) return;
            var members = _room.GetMembers();
            var champions = _room.Scoreboard.GetChampions().Select(p => p.ParticipantId).ToHashSet();
            Lobby = new LanLobbyView
            {
                Name = _roomName, Mode = (int)_room.Mode, Phase = (int)_room.Phase, TargetScore = _room.Scoreboard.TargetScore,
                SeatCount = _room.SeatCount, HumanCount = _room.HumanCount, RosterLocked = _room.IsRosterLocked,
                Seats = _room.GetLobbySeats().Select(seat => new LanLobbySeatView
                {
                    Seat = seat.SeatId,
                    Nickname = seat.Nickname,
                    ParticipantId = seat.ParticipantId?.ToString("N") ?? "",
                    IsAi = seat.IsAi,
                    IsOnline = seat.ParticipantId.HasValue && members.Any(member => member.ParticipantId == seat.ParticipantId)
                }).ToArray(),
                People = _room.Scoreboard.GetStandings().Select(entry =>
                {
                    var member = members.FirstOrDefault(m => m.ParticipantId == entry.ParticipantId);
                    return new LanRoomPersonView { Id = entry.ParticipantId.ToString("N"), Nickname = entry.Nickname,
                        Seat = member?.SeatId ?? -1, Points = entry.Points, Online = member != null, Champion = champions.Contains(entry.ParticipantId) };
                }).ToArray()
            };
            var announcement = _room.Phase == LanRoomPhase.Waiting ? new LanRoomAnnouncement(_roomId, _roomName, _hostName,
                _room.Mode == LanRoomPlayMode.Score ? LanRoomMode.Score : LanRoomMode.Free, LanRoomState.Waiting,
                _room.HumanCount, _room.SeatCount, _tcpPort, RulesVersion, _catalog, _room.IsRosterLocked) : null;
            _advertiser.SetAnnouncement(announcement);
            foreach (long peer in _admittedPeers)
                Send(peer, new LanAppMessage { Kind = "lobby", Lobby = Lobby });
            Changed?.Invoke();
        }

        private bool Send(long peer, LanAppMessage message)
        {
            if (_transport == null) return false;
            var payload = Utf8.GetBytes(JsonUtility.ToJson(message));
            return payload.Length <= LanWireCodec.MaxPayloadBytes && _transport.TrySend(peer, payload);
        }

        private void Report(string message)
        {
            Status = message ?? "";
            Changed?.Invoke();
        }

        private static string CleanText(string value, string fallback)
        {
            var cleaned = new string((value ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c)
                && c != '<' && c != '>').Take(24).ToArray()).Trim();
            return cleaned.Length == 0 ? fallback : cleaned;
        }

        private void ResetRoom()
        {
            var joining = _joining; _joining = null;
            if (joining != null) { joining.Cancel(); joining.Dispose(); }
            _advertiser?.Dispose(); _advertiser = null;
            _transport?.Dispose(); _transport = null;
            _room = null; _upstream = 0; LocalSeat = -1; Lobby = null;
            _unjoined.Clear();
            _admittedPeers.Clear();
            ResetRound();
        }

        private void OnDestroy()
        {
            if (_instance != this) return;
            _instance = null;
            ResetRoom();
            CloseBrowser();
        }

        private readonly HashSet<long> _admittedPeers = new HashSet<long>();
        partial void UpdateRound();
        partial void ResetRound();
        partial void ReceiveHostRound(long peer, LanAppMessage message);
        partial void ReceiveClientRound(LanAppMessage message);
        partial void RoundPeerDisconnected(int seat);
        partial void StartHostRound(ref bool accepted);
    }
}
