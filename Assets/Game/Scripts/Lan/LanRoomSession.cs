using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace ColdHer.Lan
{
    public enum LanRoomPlayMode
    {
        Free,
        Score
    }

    public enum LanRoomPhase
    {
        Waiting,
        Playing,
        Finished,
        Closed
    }

    public enum LanRoomJoinResult
    {
        Joined,
        NotWaiting,
        InvalidIdentity,
        ProtocolVersionMismatch,
        RoleCatalogVersionMismatch,
        ConnectionAlreadyUsed,
        ClientAlreadyConnected,
        Banned,
        RosterLocked,
        Full
    }

    public sealed class LanRoomSeat
    {
        public int SeatId { get; }
        public Guid? ParticipantId { get; }
        public string Nickname { get; }
        public bool IsAi { get; }

        internal LanRoomSeat(int seatId, Guid? participantId, string nickname, bool isAi)
        {
            SeatId = seatId;
            ParticipantId = participantId;
            Nickname = nickname;
            IsAi = isAi;
        }
    }

    /// <summary>
    /// 由主机在同一调度队列串行调用。连接编号取自本机输入或主机传输事件。
    /// </summary>
    public sealed class LanRoomSession
    {
        public const int HostSeatId = 0;
        public const long HostConnectionId = -1;
        public const int DefaultSeatCount = GameState.DefaultPlayerCount;

        private sealed class Member
        {
            public readonly long ConnectionId;
            public readonly Guid ClientId;
            public readonly LanRoomSeat Seat;

            public Member(long connectionId, Guid clientId, LanRoomSeat seat)
            {
                ConnectionId = connectionId;
                ClientId = clientId;
                Seat = seat;
            }
        }

        private readonly Member[] _members;
        private readonly Dictionary<Guid, Guid> _participantIds = new Dictionary<Guid, Guid>();
        private readonly HashSet<Guid> _bannedClients = new HashSet<Guid>();
        private readonly HashSet<long> _usedConnections = new HashSet<long>();
        private Dictionary<Guid, int> _lockedRoster;
        private LanRoomSeat[] _roundSeats = Array.Empty<LanRoomSeat>();

        public int SeatCount { get; }
        public LanRoomPlayMode Mode { get; }
        public LanRoomPhase Phase { get; private set; } = LanRoomPhase.Waiting;
        public ushort ProtocolVersion { get; }
        public string RoleCatalogVersion { get; }
        public LanRoomScoreboard Scoreboard { get; }
        public Guid? ActiveRoundId { get; private set; }
        public bool IsRosterLocked => _lockedRoster != null;
        public int HumanCount => _members.Count(member => member != null);
        public bool CanStart => Phase == LanRoomPhase.Waiting && HumanCount >= 2;

        public LanRoomSession(Guid hostClientId, string hostNickname, LanRoomPlayMode mode,
            ushort protocolVersion, string roleCatalogVersion, int targetScore = LanRoomScoreboard.DefaultTargetScore,
            int seatCount = DefaultSeatCount)
        {
            if (hostClientId == Guid.Empty)
                throw new ArgumentException("房主客户端标识不能为空。", nameof(hostClientId));
            if (mode != LanRoomPlayMode.Free && mode != LanRoomPlayMode.Score)
                throw new ArgumentOutOfRangeException(nameof(mode));
            if (string.IsNullOrWhiteSpace(roleCatalogVersion))
                throw new ArgumentException("角色目录版本不能为空。", nameof(roleCatalogVersion));
            if (!MatchRulePreset.IsSupported(seatCount))
                throw new ArgumentOutOfRangeException(nameof(seatCount), "房间座位数须为 3 至 6 人。");

            SeatCount = seatCount;
            _members = new Member[seatCount];
            Mode = mode;
            ProtocolVersion = protocolVersion;
            RoleCatalogVersion = roleCatalogVersion;
            Scoreboard = new LanRoomScoreboard(mode, targetScore);
            BindMember(HostConnectionId, hostClientId, hostNickname, HostSeatId);
        }

        public IReadOnlyList<LanRoomSeat> GetMembers()
        {
            return _members.Where(member => member != null).Select(member => member.Seat).ToArray();
        }

        public IReadOnlyList<LanRoomSeat> GetLobbySeats()
        {
            var seats = new LanRoomSeat[SeatCount];
            for (int seatId = 0; seatId < SeatCount; seatId++)
            {
                var seat = Phase == LanRoomPhase.Playing
                    ? _roundSeats[seatId]
                    : _members[seatId]?.Seat;
                seats[seatId] = seat ?? new LanRoomSeat(seatId, null, string.Empty, isAi: true);
            }
            return Array.AsReadOnly(seats);
        }

        public IReadOnlyList<LanRoomSeat> GetRoundSeats()
        {
            return (LanRoomSeat[])_roundSeats.Clone();
        }

        /// <summary>
        /// connectionId 取自主机侧连接事件，clientId 取自客机的持久参与者标识。
        /// </summary>
        public LanRoomJoinResult TryJoin(long connectionId, Guid clientId, string nickname,
            ushort protocolVersion, string roleCatalogVersion, out LanRoomSeat seat)
        {
            seat = null;
            if (Phase != LanRoomPhase.Waiting)
                return LanRoomJoinResult.NotWaiting;
            if (connectionId <= 0 || clientId == Guid.Empty)
                return LanRoomJoinResult.InvalidIdentity;
            if (protocolVersion != ProtocolVersion)
                return LanRoomJoinResult.ProtocolVersionMismatch;
            if (!string.Equals(roleCatalogVersion, RoleCatalogVersion, StringComparison.Ordinal))
                return LanRoomJoinResult.RoleCatalogVersionMismatch;
            if (_usedConnections.Contains(connectionId))
                return LanRoomJoinResult.ConnectionAlreadyUsed;
            if (_bannedClients.Contains(clientId))
                return LanRoomJoinResult.Banned;
            if (Array.Exists(_members, member => member != null && member.ClientId == clientId))
                return LanRoomJoinResult.ClientAlreadyConnected;

            int seatId;
            if (IsRosterLocked)
            {
                if (!_lockedRoster.TryGetValue(clientId, out seatId))
                    return LanRoomJoinResult.RosterLocked;
            }
            else
            {
                seatId = Array.FindIndex(_members, member => member == null);
                if (seatId < 0)
                    return LanRoomJoinResult.Full;
            }

            seat = BindMember(connectionId, clientId, nickname, seatId);
            return LanRoomJoinResult.Joined;
        }

        public bool TryKick(long requesterConnectionId, Guid participantId, out long kickedConnectionId, bool ban = false)
        {
            kickedConnectionId = default;
            if (Phase != LanRoomPhase.Waiting || requesterConnectionId != HostConnectionId)
                return false;

            var member = Array.Find(_members, candidate => candidate?.Seat.ParticipantId == participantId);
            if (member == null || member.Seat.SeatId == HostSeatId)
                return false;

            if (ban)
                _bannedClients.Add(member.ClientId);
            kickedConnectionId = member.ConnectionId;
            _members[member.Seat.SeatId] = null;
            return true;
        }

        public bool TryDisconnect(long connectionId, out int seatId)
        {
            seatId = -1;
            var member = FindMember(connectionId);
            if (member == null)
                return false;

            var seat = member.Seat;
            seatId = seat.SeatId;
            if (seatId == HostSeatId)
                return TryClose(connectionId);

            _members[seatId] = null;
            if (Phase == LanRoomPhase.Playing)
                _roundSeats[seatId] = new LanRoomSeat(seatId, seat.ParticipantId, seat.Nickname, isAi: true);
            return true;
        }

        public bool TryStartRound(long requesterConnectionId, out Guid roundId)
        {
            roundId = Guid.Empty;
            if (requesterConnectionId != HostConnectionId || !CanStart)
                return false;

            if (Mode == LanRoomPlayMode.Score && !IsRosterLocked)
            {
                _lockedRoster = _members.Where(member => member != null)
                    .ToDictionary(member => member.ClientId, member => member.Seat.SeatId);
            }

            _roundSeats = new LanRoomSeat[SeatCount];
            for (int seatId = 0; seatId < SeatCount; seatId++)
            {
                _roundSeats[seatId] = _members[seatId]?.Seat
                    ?? new LanRoomSeat(seatId, null, string.Empty, isAi: true);
            }

            roundId = Guid.NewGuid();
            ActiveRoundId = roundId;
            Phase = LanRoomPhase.Playing;
            return true;
        }

        /// <summary>
        /// 决策席位由当前局和主机侧连接编号确定。单次超时的代选由主机处理。
        /// </summary>
        public bool TryGetRoundSeat(long connectionId, Guid roundId, out int seatId)
        {
            seatId = -1;
            if (ActiveRoundId != roundId)
                return false;

            var member = FindMember(connectionId);
            if (member == null)
                return false;

            seatId = member.Seat.SeatId;
            return true;
        }

        public bool TryGetRoundConnection(Guid roundId, int seatId, out long connectionId)
        {
            connectionId = default;
            if (ActiveRoundId != roundId || seatId < 0 || seatId >= SeatCount)
                return false;

            var member = _members[seatId];
            if (member == null)
                return false;

            connectionId = member.ConnectionId;
            return true;
        }

        public bool TryCompleteRound(Guid roundId, EndgameResult result)
        {
            return result != null && TryEndRound(roundId, result);
        }

        public bool TryAbortRound(Guid roundId)
        {
            return TryEndRound(roundId, null);
        }

        public bool TryClose(long requesterConnectionId)
        {
            if (requesterConnectionId != HostConnectionId || Phase == LanRoomPhase.Closed)
                return false;

            Array.Clear(_members, 0, _members.Length);
            _participantIds.Clear();
            _bannedClients.Clear();
            _usedConnections.Clear();
            _lockedRoster = null;
            _roundSeats = Array.Empty<LanRoomSeat>();
            ActiveRoundId = null;
            Scoreboard.Clear();
            Phase = LanRoomPhase.Closed;
            return true;
        }

        private Member FindMember(long connectionId)
        {
            return Array.Find(_members, member => member?.ConnectionId == connectionId);
        }

        private LanRoomSeat BindMember(long connectionId, Guid clientId, string nickname, int seatId)
        {
            if (!_participantIds.TryGetValue(clientId, out var participantId))
            {
                participantId = Guid.NewGuid();
                _participantIds.Add(clientId, participantId);
            }

            var seat = new LanRoomSeat(seatId, participantId, nickname ?? string.Empty, isAi: false);
            Scoreboard.Register(participantId, seat.Nickname);
            _members[seatId] = new Member(connectionId, clientId, seat);
            _usedConnections.Add(connectionId);
            return seat;
        }

        private bool TryEndRound(Guid roundId, EndgameResult result)
        {
            if (ActiveRoundId != roundId || !Scoreboard.TrySettle(roundId, result, _roundSeats))
                return false;

            ActiveRoundId = null;
            _roundSeats = Array.Empty<LanRoomSeat>();
            Phase = Scoreboard.IsFinished ? LanRoomPhase.Finished : LanRoomPhase.Waiting;
            return true;
        }
    }
}
