using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ColdHer.Core;
using ColdHer.Lan;

namespace CoreTestRunner
{
    internal static class LanRoomTests
    {
        private static readonly Guid HostClient = Guid.NewGuid();
        private const long HostConnection = LanRoomSession.HostConnectionId;
        private static long _nextConnectionId;
        private const ushort ProtocolVersion = 1;
        private const string RoleCatalogVersion = "roles-v1";

        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return (nameof(LanRoom_JoinKickBanAndClose), LanRoom_JoinKickBanAndClose);
            yield return (nameof(LanRoom_HandshakeAndConnectionBinding), LanRoom_HandshakeAndConnectionBinding);
            yield return (nameof(LanRoom_OnlyRoutesToCurrentHumanSeats), LanRoom_OnlyRoutesToCurrentHumanSeats);
            yield return (nameof(LanRoom_StartsWithTwoToFourHumans), LanRoom_StartsWithTwoToFourHumans);
            yield return (nameof(LanRoom_LobbySeatsExposeHumanAndAiSlots), LanRoom_LobbySeatsExposeHumanAndAiSlots);
            yield return (nameof(LanRoom_StableCompetitionRoster), LanRoom_StableCompetitionRoster);
            yield return (nameof(LanRoom_FreeRoomReplacesPlayersAndKeepsHistory), LanRoom_FreeRoomReplacesPlayersAndKeepsHistory);
            yield return (nameof(LanRoom_HostDisconnectClosesDuringRound), LanRoom_HostDisconnectClosesDuringRound);
            yield return (nameof(LanScore_OneAwardPerRoundAndAiDoesNotScore), LanScore_OneAwardPerRoundAndAiDoesNotScore);
            yield return (nameof(LanScore_DisconnectTakesOverButOneTimeoutDoesNot), LanScore_DisconnectTakesOverButOneTimeoutDoesNot);
            yield return (nameof(LanScore_AbortedRoundGivesNoPoints), LanScore_AbortedRoundGivesNoPoints);
            yield return (nameof(LanScore_TargetEndsOnlyPointMode), LanScore_TargetEndsOnlyPointMode);
            yield return (nameof(LanScore_HighestTotalWinsAfterAllAwards), LanScore_HighestTotalWinsAfterAllAwards);
            yield return (nameof(LanScore_TargetRange), LanScore_TargetRange);
        }

        private static void LanRoom_JoinKickBanAndClose()
        {
            var room = CreateRoom();
            var guest = Join(room);
            var host = room.GetMembers()[0];
            Assert.IsFalse(room.TryKick(guest.Connection, host.ParticipantId.Value, out _));
            Assert.IsFalse(room.TryKick(HostConnection, host.ParticipantId.Value, out _));
            Assert.IsFalse(room.TryClose(guest.Connection));

            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.HomeGoerWin, 1)));
            Assert.IsTrue(room.TryKick(HostConnection, guest.Seat.ParticipantId.Value, out var kickedConnection));
            Assert.AreEqual(guest.Connection, kickedConnection);
            Assert.AreEqual(1, room.HumanCount);

            var returned = Join(room, guest.Client, "改名");
            Assert.AreEqual(guest.Seat.ParticipantId, returned.Seat.ParticipantId);
            Assert.AreEqual(1, Points(room, returned.Seat));
            Assert.IsTrue(room.TryKick(HostConnection, returned.Seat.ParticipantId.Value, out _, ban: true));
            Assert.AreEqual(LanRoomJoinResult.Banned, TryJoin(room, NewConnection(), guest.Client, "再改名"));
            Assert.AreEqual(1, Points(room, returned.Seat));

            Assert.IsTrue(room.TryClose(HostConnection));
            Assert.AreEqual(LanRoomPhase.Closed, room.Phase);
            Assert.AreEqual(0, room.HumanCount);
            Assert.AreEqual(0, room.Scoreboard.GetStandings().Count);
            Assert.IsFalse(room.TryClose(HostConnection));
            Assert.AreEqual(LanRoomJoinResult.NotWaiting, TryJoin(room, NewConnection(), guest.Client));

            var newRoom = CreateRoom();
            var newGuest = Join(newRoom, guest.Client);
            Assert.IsFalse(guest.Seat.ParticipantId == newGuest.Seat.ParticipantId);
            Assert.AreEqual(0, Points(newRoom, newGuest.Seat));
        }

        private static void LanRoom_HandshakeAndConnectionBinding()
        {
            var room = CreateRoom();
            var client = Guid.NewGuid();
            var connection = NewConnection();
            Assert.AreEqual(LanRoomJoinResult.InvalidIdentity, TryJoin(room, connection, Guid.Empty));
            Assert.AreEqual(LanRoomJoinResult.InvalidIdentity, TryJoin(room, 0, client));
            Assert.AreEqual(LanRoomJoinResult.InvalidIdentity, TryJoin(room, HostConnection, client));
            Assert.AreEqual(LanRoomJoinResult.ProtocolVersionMismatch,
                TryJoin(room, connection, client, protocolVersion: ProtocolVersion + 1));
            Assert.AreEqual(LanRoomJoinResult.RoleCatalogVersionMismatch,
                TryJoin(room, connection, client, roleCatalogVersion: "roles-v2"));
            Assert.AreEqual(1, room.HumanCount);
            Assert.AreEqual(1, room.Scoreboard.GetStandings().Count);

            Assert.AreEqual(LanRoomJoinResult.Joined,
                room.TryJoin(connection, client, "同名", ProtocolVersion, RoleCatalogVersion, out var guest));
            Assert.AreEqual(LanRoomJoinResult.ConnectionAlreadyUsed, TryJoin(room, connection, Guid.NewGuid()));
            Assert.AreEqual(LanRoomJoinResult.ClientAlreadyConnected, TryJoin(room, NewConnection(), client));
            Assert.AreEqual(LanRoomJoinResult.ClientAlreadyConnected, TryJoin(room, NewConnection(), HostClient));
            var other = Join(room, nickname: "同名");
            Assert.IsFalse(guest.ParticipantId == other.Seat.ParticipantId);
            Assert.IsFalse(guest.ParticipantId == client);

            var round = Start(room);
            Assert.IsTrue(room.TryGetRoundSeat(HostConnection, round, out var hostSeat));
            Assert.AreEqual(0, hostSeat);
            Assert.IsTrue(room.TryGetRoundSeat(connection, round, out var guestSeat));
            Assert.AreEqual(1, guestSeat);
            Assert.IsFalse(room.TryGetRoundSeat(connection, Guid.NewGuid(), out _));
            Assert.IsFalse(room.TryGetRoundSeat(NewConnection(), round, out _));
            Assert.IsTrue(room.TryGetRoundSeat(other.Connection, round, out var otherSeat));
            Assert.AreEqual(2, otherSeat);

            Assert.IsTrue(room.TryCompleteRound(round, Win(EndgameOutcomeType.NoWinner)));
            Assert.IsTrue(room.TryDisconnect(connection, out _));
            Assert.AreEqual(LanRoomJoinResult.ConnectionAlreadyUsed, TryJoin(room, connection, client));
            var returned = Join(room, client);
            var nextRound = Start(room);
            Assert.IsFalse(room.TryGetRoundSeat(connection, nextRound, out _));
            Assert.IsTrue(room.TryGetRoundSeat(returned.Connection, nextRound, out _));
        }

        private static void LanRoom_OnlyRoutesToCurrentHumanSeats()
        {
            var room = CreateRoom();
            var guest = Join(room);
            Assert.IsFalse(room.TryGetRoundConnection(Guid.Empty, 1, out _));

            var round = Start(room);
            Assert.IsTrue(room.TryGetRoundConnection(round, 0, out var hostConnection));
            Assert.AreEqual(HostConnection, hostConnection);
            Assert.IsTrue(room.TryGetRoundConnection(round, 1, out var guestConnection));
            Assert.AreEqual(guest.Connection, guestConnection);
            Assert.IsFalse(room.TryGetRoundConnection(round, 2, out _));
            Assert.IsFalse(room.TryGetRoundConnection(round, -1, out _));
            Assert.IsFalse(room.TryGetRoundConnection(round, GameState.PlayerCount, out _));

            Assert.IsTrue(room.TryDisconnect(guest.Connection, out _));
            Assert.IsFalse(room.TryGetRoundConnection(round, 1, out _));
            Assert.IsTrue(room.TryAbortRound(round));
            var returned = Join(room, guest.Client);
            var nextRound = Start(room);
            Assert.IsFalse(room.TryGetRoundConnection(round, 1, out _));
            Assert.IsTrue(room.TryGetRoundConnection(nextRound, 1, out var newConnection));
            Assert.AreEqual(returned.Connection, newConnection);
        }

        private static void LanRoom_StartsWithTwoToFourHumans()
        {
            var room = CreateRoom();
            Assert.AreEqual(LanRoomPhase.Waiting, room.Phase);
            Assert.IsFalse(room.CanStart);
            Assert.IsFalse(room.TryStartRound(HostConnection, out _));

            for (int humans = 2; humans <= GameState.PlayerCount; humans++)
            {
                var guest = Join(room);
                Assert.IsTrue(room.CanStart);
                Assert.IsFalse(room.TryStartRound(guest.Connection, out _));
                if (humans == GameState.PlayerCount)
                    Assert.AreEqual(LanRoomJoinResult.Full, TryJoin(room, NewConnection(), Guid.NewGuid()));

                var round = Start(room);
                Assert.AreEqual(LanRoomPhase.Playing, room.Phase);
                Assert.IsFalse(room.CanStart);
                Assert.IsFalse(room.TryStartRound(HostConnection, out _));
                Assert.AreEqual(LanRoomJoinResult.NotWaiting, TryJoin(room, NewConnection(), Guid.NewGuid()));
                Assert.IsFalse(room.TryKick(HostConnection, guest.Seat.ParticipantId.Value, out _, ban: true));
                var seats = room.GetRoundSeats();
                Assert.CollectionEquals(new[] { 0, 1, 2, 3 }, seats.Select(seat => seat.SeatId).ToArray());
                Assert.AreEqual(GameState.PlayerCount - humans, seats.Count(seat => seat.IsAi));
                Assert.AreEqual(humans, seats.Count(seat => seat.ParticipantId.HasValue));
                Assert.IsTrue(room.TryCompleteRound(round, Win(EndgameOutcomeType.NoWinner)));
                Assert.AreEqual(LanRoomPhase.Waiting, room.Phase);
                Assert.IsFalse(room.ActiveRoundId.HasValue);
                Assert.AreEqual(0, room.GetRoundSeats().Count);
            }
        }

        private static void LanRoom_LobbySeatsExposeHumanAndAiSlots()
        {
            var room = CreateRoom();
            var guest = Join(room, nickname: "客机");

            var seats = room.GetLobbySeats();
            Assert.AreEqual(GameState.PlayerCount, seats.Count);
            Assert.IsFalse(seats[0].IsAi);
            Assert.AreEqual("房主", seats[0].Nickname);
            Assert.IsFalse(seats[1].IsAi);
            Assert.AreEqual(guest.Seat.Nickname, seats[1].Nickname);
            Assert.IsTrue(seats[2].IsAi);
            Assert.IsTrue(seats[3].IsAi);
            Assert.IsFalse(seats[2].ParticipantId.HasValue);
            Assert.IsFalse(seats[3].ParticipantId.HasValue);

            var round = Start(room);
            var playingSeats = room.GetLobbySeats();
            Assert.AreEqual(GameState.PlayerCount, playingSeats.Count);
            Assert.IsTrue(playingSeats[2].IsAi);
            Assert.IsTrue(playingSeats[3].IsAi);
            Assert.IsTrue(room.TryAbortRound(round));
        }

        private static void LanRoom_StableCompetitionRoster()
        {
            var room = CreateRoom(LanRoomPlayMode.Score);
            var first = Join(room);
            var second = Join(room);
            var third = Join(room);
            Assert.IsFalse(room.IsRosterLocked);
            var opening = Start(room);
            Assert.IsTrue(room.IsRosterLocked);
            Assert.IsTrue(room.TryCompleteRound(opening, Win(EndgameOutcomeType.StudentWin, 1, 2, 3)));
            Assert.IsTrue(room.TryDisconnect(first.Connection, out _));
            Assert.IsTrue(room.TryDisconnect(second.Connection, out _));
            Assert.IsTrue(room.TryDisconnect(third.Connection, out _));
            Assert.AreEqual(LanRoomJoinResult.RosterLocked, TryJoin(room, NewConnection(), Guid.NewGuid()));
            Assert.IsFalse(room.TryStartRound(HostConnection, out _));

            var thirdReturn = Join(room, third.Client);
            var firstReturn = Join(room, first.Client);
            Assert.AreEqual(third.Seat.SeatId, thirdReturn.Seat.SeatId);
            Assert.AreEqual(first.Seat.SeatId, firstReturn.Seat.SeatId);
            Assert.AreEqual(third.Seat.ParticipantId, thirdReturn.Seat.ParticipantId);
            Assert.AreEqual(2, Points(room, firstReturn.Seat));

            var round = Start(room);
            Assert.IsTrue(room.GetRoundSeats()[2].IsAi);
            Assert.IsFalse(room.GetRoundSeats()[2].ParticipantId.HasValue);
            Assert.AreEqual(third.Seat.ParticipantId, room.GetRoundSeats()[3].ParticipantId);
            Assert.IsTrue(room.TryCompleteRound(round, Win(EndgameOutcomeType.StudentWin, 2, 3)));
            Assert.AreEqual(2, Points(room, second.Seat));
            Assert.AreEqual(4, Points(room, third.Seat));

            var secondReturn = Join(room, second.Client);
            Assert.AreEqual(2, secondReturn.Seat.SeatId);
            Assert.AreEqual(2, Points(room, secondReturn.Seat));
        }

        private static void LanRoom_FreeRoomReplacesPlayersAndKeepsHistory()
        {
            var room = CreateRoom();
            var guest = Join(room);
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.StudentWin, 1)));
            Assert.IsTrue(room.TryDisconnect(guest.Connection, out var seatId));
            Assert.AreEqual(1, seatId);

            var replacement = Join(room, nickname: guest.Seat.Nickname);
            Assert.AreEqual(seatId, replacement.Seat.SeatId);
            Assert.AreEqual(0, Points(room, replacement.Seat));
            Assert.AreEqual(2, Points(room, guest.Seat));
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.AlienWin, 1)));
            Assert.AreEqual(1, Points(room, replacement.Seat));
            Assert.AreEqual(2, Points(room, guest.Seat));

            var returned = Join(room, guest.Client, "新昵称");
            Assert.AreEqual(2, returned.Seat.SeatId);
            Assert.AreEqual(guest.Seat.ParticipantId, returned.Seat.ParticipantId);
            Assert.AreEqual(2, Points(room, returned.Seat));
            Assert.AreEqual("新昵称", room.Scoreboard.GetStandings()[0].Nickname);
        }

        private static void LanRoom_HostDisconnectClosesDuringRound()
        {
            var room = CreateRoom();
            var guest = Join(room);
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.StudentWin, 0, 1)));
            var round = Start(room);
            Assert.IsTrue(room.TryDisconnect(HostConnection, out var seatId));
            Assert.AreEqual(0, seatId);
            Assert.AreEqual(LanRoomPhase.Closed, room.Phase);
            Assert.IsFalse(room.ActiveRoundId.HasValue);
            Assert.AreEqual(0, room.GetRoundSeats().Count);
            Assert.AreEqual(0, room.GetMembers().Count);
            Assert.AreEqual(0, room.Scoreboard.GetStandings().Count);
            Assert.IsFalse(room.TryCompleteRound(round, Win(EndgameOutcomeType.StudentWin, 0, 1)));
            Assert.IsFalse(room.TryDisconnect(guest.Connection, out _));
        }

        private static void LanScore_OneAwardPerRoundAndAiDoesNotScore()
        {
            var room = CreateRoom();
            var host = room.GetMembers()[0];
            var guest = Join(room);
            var opening = Start(room);
            Assert.IsTrue(room.TryCompleteRound(opening, Win(EndgameOutcomeType.StudentWin, 0, 1, 1, 2, 3, -1, 4)));
            Assert.IsFalse(room.TryCompleteRound(opening, Win(EndgameOutcomeType.StudentWin, 0, 1)));
            Assert.AreEqual(2, Points(room, host));
            Assert.AreEqual(2, Points(room, guest.Seat));
            Assert.AreEqual(2, room.Scoreboard.GetStandings().Count);

            var round = Start(room);
            Assert.IsFalse(room.TryCompleteRound(opening, Win(EndgameOutcomeType.HomeGoerWin, 0)));
            Assert.IsFalse(room.TryCompleteRound(Guid.Empty, Win(EndgameOutcomeType.HomeGoerWin, 0)));
            Assert.IsFalse(room.TryCompleteRound(round, null));
            Assert.IsTrue(room.TryCompleteRound(round, Win(EndgameOutcomeType.CriminalWin, 1, 2)));
            Assert.AreEqual(2, Points(room, host));
            Assert.AreEqual(3, Points(room, guest.Seat));

            foreach (var outcome in new[] { EndgameOutcomeType.AlienWin, EndgameOutcomeType.InfectedWin, EndgameOutcomeType.HomeGoerWin })
                Assert.IsTrue(room.TryCompleteRound(Start(room), Win(outcome, 0)));
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.NoWinner, 0, 1)));
            Assert.AreEqual(5, Points(room, host));
            Assert.AreEqual(3, Points(room, guest.Seat));
        }

        private static void LanScore_DisconnectTakesOverButOneTimeoutDoesNot()
        {
            var room = CreateRoom();
            var dropped = Join(room);
            var timedOut = Join(room);
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.StudentWin, 1)));

            var round = Start(room);
            var initialSeats = room.GetRoundSeats();
            Assert.IsTrue(room.TryGetRoundSeat(timedOut.Connection, round, out var timedOutSeat));
            // 单次代选由主机处理。下一次决策对同一连接仍应解析到原席位。
            Assert.IsTrue(room.TryDisconnect(dropped.Connection, out var droppedSeat));
            Assert.AreEqual(1, droppedSeat);
            Assert.IsFalse(room.TryDisconnect(dropped.Connection, out _));
            Assert.IsFalse(room.TryGetRoundSeat(dropped.Connection, round, out _));
            Assert.IsTrue(room.TryGetRoundSeat(timedOut.Connection, round, out var nextDecisionSeat));
            Assert.AreEqual(timedOutSeat, nextDecisionSeat);
            Assert.IsFalse(initialSeats[droppedSeat].IsAi);
            Assert.IsTrue(room.GetRoundSeats()[droppedSeat].IsAi);
            Assert.AreEqual(dropped.Seat.ParticipantId, room.GetRoundSeats()[droppedSeat].ParticipantId);
            Assert.IsFalse(room.GetRoundSeats()[timedOutSeat].IsAi);
            Assert.AreEqual(LanRoomJoinResult.NotWaiting, TryJoin(room, NewConnection(), dropped.Client));

            Assert.IsTrue(room.TryCompleteRound(round, Win(EndgameOutcomeType.StudentWin, droppedSeat, timedOutSeat)));
            Assert.AreEqual(2, Points(room, dropped.Seat));
            Assert.AreEqual(2, Points(room, timedOut.Seat));

            var returned = Join(room, dropped.Client);
            Assert.AreEqual(dropped.Seat.ParticipantId, returned.Seat.ParticipantId);
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.StudentWin, returned.Seat.SeatId)));
            Assert.AreEqual(4, Points(room, returned.Seat));
        }

        private static void LanScore_AbortedRoundGivesNoPoints()
        {
            var room = CreateRoom(LanRoomPlayMode.Score, 1);
            var guest = Join(room);
            var round = Start(room);
            Assert.IsTrue(room.TryAbortRound(round));
            Assert.IsFalse(room.TryAbortRound(round));
            Assert.IsFalse(room.TryCompleteRound(round, Win(EndgameOutcomeType.StudentWin, 1)));
            Assert.AreEqual(LanRoomPhase.Waiting, room.Phase);
            Assert.IsTrue(room.IsRosterLocked);
            Assert.AreEqual(0, Points(room, guest.Seat));
            Assert.AreEqual(0, room.Scoreboard.GetChampions().Count);
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.HomeGoerWin, 1)));
            Assert.AreEqual(LanRoomPhase.Finished, room.Phase);
        }

        private static void LanScore_TargetEndsOnlyPointMode()
        {
            var free = CreateRoom(LanRoomPlayMode.Free, 1);
            var freeGuest = Join(free);
            Assert.IsTrue(free.TryCompleteRound(Start(free), Win(EndgameOutcomeType.StudentWin, 1)));
            Assert.AreEqual(2, Points(free, freeGuest.Seat));
            Assert.AreEqual(LanRoomPhase.Waiting, free.Phase);
            Assert.AreEqual(0, free.Scoreboard.GetChampions().Count);
            Start(free);

            var points = CreateRoom(LanRoomPlayMode.Score, 2);
            var guest = Join(points);
            var host = points.GetMembers()[0];
            var round = Start(points);
            Assert.IsTrue(points.TryCompleteRound(round, Win(EndgameOutcomeType.StudentWin, 0, 1)));
            Assert.AreEqual(LanRoomPhase.Finished, points.Phase);
            Assert.AreEqual(2, Points(points, host));
            Assert.AreEqual(2, Points(points, guest.Seat));
            var champions = points.Scoreboard.GetChampions();
            Assert.AreEqual(2, champions.Count);
            Assert.IsTrue(champions.Select(entry => entry.ParticipantId).ToHashSet()
                .SetEquals(new[] { host.ParticipantId.Value, guest.Seat.ParticipantId.Value }));
            Assert.IsFalse(points.TryStartRound(HostConnection, out _));
            Assert.IsFalse(points.TryKick(HostConnection, guest.Seat.ParticipantId.Value, out _));
            Assert.AreEqual(LanRoomJoinResult.NotWaiting, TryJoin(points, NewConnection(), Guid.NewGuid()));
            Assert.IsTrue(points.TryDisconnect(guest.Connection, out _));
            Assert.AreEqual(2, points.Scoreboard.GetChampions().Count);
            Assert.IsTrue(points.TryClose(HostConnection));
            Assert.AreEqual(0, points.Scoreboard.GetChampions().Count);
            Assert.AreEqual(0, points.Scoreboard.GetStandings().Count);
        }

        private static void LanScore_HighestTotalWinsAfterAllAwards()
        {
            var room = CreateRoom(LanRoomPlayMode.Score, 3);
            var host = room.GetMembers()[0];
            var guest = Join(room);
            var other = Join(room);
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.StudentWin, 0)));
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.CriminalWin, 1)));
            Assert.AreEqual(LanRoomPhase.Waiting, room.Phase);
            Assert.AreEqual(0, room.Scoreboard.GetChampions().Count);
            Assert.IsTrue(room.TryCompleteRound(Start(room), Win(EndgameOutcomeType.StudentWin, 0, 1, 2)));
            Assert.AreEqual(LanRoomPhase.Finished, room.Phase);
            Assert.CollectionEquals(new[] { 4, 3, 2 }, room.Scoreboard.GetStandings().Select(entry => entry.Points).ToArray());
            Assert.AreEqual(host.ParticipantId.Value, room.Scoreboard.GetChampions().Single().ParticipantId);
            Assert.AreEqual(3, Points(room, guest.Seat));
            Assert.AreEqual(2, Points(room, other.Seat));
        }

        private static void LanScore_TargetRange()
        {
            Assert.AreEqual(10, new LanRoomSession(HostClient, "房主", LanRoomPlayMode.Score,
                ProtocolVersion, RoleCatalogVersion).Scoreboard.TargetScore);
            Assert.AreEqual(1, CreateRoom(LanRoomPlayMode.Score, 1).Scoreboard.TargetScore);
            Assert.AreEqual(99, CreateRoom(LanRoomPlayMode.Score, 99).Scoreboard.TargetScore);
            AssertInvalidTarget(0);
            AssertInvalidTarget(100);
        }

        private static LanRoomSession CreateRoom(LanRoomPlayMode mode = LanRoomPlayMode.Free, int target = 10)
        {
            return new LanRoomSession(HostClient, "房主", mode, ProtocolVersion, RoleCatalogVersion, target);
        }

        private static void AssertInvalidTarget(int target)
        {
            try
            {
                CreateRoom(LanRoomPlayMode.Score, target);
            }
            catch (ArgumentOutOfRangeException)
            {
                return;
            }

            Assert.IsTrue(false, $"目标分 {target} 应被拒绝");
        }

        private static (Guid Client, long Connection, LanRoomSeat Seat) Join(LanRoomSession room,
            Guid? clientId = null, string nickname = "客机")
        {
            var client = clientId ?? Guid.NewGuid();
            var connection = NewConnection();
            Assert.AreEqual(LanRoomJoinResult.Joined,
                room.TryJoin(connection, client, nickname, ProtocolVersion, RoleCatalogVersion, out var seat));
            return (client, connection, seat);
        }

        private static LanRoomJoinResult TryJoin(LanRoomSession room, long connection, Guid client,
            string nickname = "客机", ushort protocolVersion = ProtocolVersion, string roleCatalogVersion = RoleCatalogVersion)
        {
            return room.TryJoin(connection, client, nickname, protocolVersion, roleCatalogVersion, out _);
        }

        private static long NewConnection() => Interlocked.Increment(ref _nextConnectionId);

        private static Guid Start(LanRoomSession room)
        {
            Assert.IsTrue(room.TryStartRound(HostConnection, out var round));
            Assert.IsTrue(round != Guid.Empty);
            Assert.AreEqual(round, room.ActiveRoundId.Value);
            return round;
        }

        private static int Points(LanRoomSession room, LanRoomSeat seat)
        {
            return room.Scoreboard.GetStandings().Single(entry => entry.ParticipantId == seat.ParticipantId).Points;
        }

        private static EndgameResult Win(EndgameOutcomeType outcome, params int[] winners)
        {
            return new EndgameResult
            {
                Outcome = outcome,
                WinnerPlayerIds = new List<int>(winners)
            };
        }
    }
}
