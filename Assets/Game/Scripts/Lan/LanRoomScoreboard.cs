using System;
using System.Collections.Generic;
using System.Linq;
using ColdHer.Core;

namespace ColdHer.Lan
{
    public sealed class LanRoomScoreEntry
    {
        public Guid ParticipantId { get; }
        public string Nickname { get; }
        public int Points { get; }

        internal LanRoomScoreEntry(Guid participantId, string nickname, int points)
        {
            ParticipantId = participantId;
            Nickname = nickname;
            Points = points;
        }
    }

    public sealed class LanRoomScoreboard
    {
        public const int DefaultTargetScore = 10;
        public const int MinTargetScore = 1;
        public const int MaxTargetScore = 99;

        private readonly LanRoomPlayMode _mode;
        private readonly Dictionary<Guid, LanRoomScoreEntry> _entries = new Dictionary<Guid, LanRoomScoreEntry>();
        private readonly HashSet<Guid> _settledRounds = new HashSet<Guid>();
        private IReadOnlyList<LanRoomScoreEntry> _champions = Array.Empty<LanRoomScoreEntry>();

        public int TargetScore { get; }
        internal bool IsFinished => _champions.Count > 0;

        internal LanRoomScoreboard(LanRoomPlayMode mode, int targetScore)
        {
            if (targetScore < MinTargetScore || targetScore > MaxTargetScore)
                throw new ArgumentOutOfRangeException(nameof(targetScore), "目标分必须在 1 到 99 之间。");

            _mode = mode;
            TargetScore = targetScore;
        }

        public IReadOnlyList<LanRoomScoreEntry> GetStandings()
        {
            return _entries.Values.OrderByDescending(entry => entry.Points)
                .ThenBy(entry => entry.ParticipantId).ToArray();
        }

        public IReadOnlyList<LanRoomScoreEntry> GetChampions() => _champions;

        internal void Register(Guid participantId, string nickname)
        {
            _entries.TryGetValue(participantId, out var existing);
            _entries[participantId] = new LanRoomScoreEntry(participantId, nickname, existing?.Points ?? 0);
        }

        internal bool TrySettle(Guid roundId, EndgameResult result, IReadOnlyList<LanRoomSeat> seats)
        {
            if (!_settledRounds.Add(roundId))
                return false;

            int award = PointsFor(result?.Outcome);
            var winners = result?.WinnerPlayerIds;
            if (award == 0 || winners == null || winners.Count == 0)
                return true;

            foreach (var seat in seats)
            {
                if (seat.IsAi || !seat.ParticipantId.HasValue || !winners.Contains(seat.SeatId))
                    continue;

                var entry = _entries[seat.ParticipantId.Value];
                _entries[entry.ParticipantId] = new LanRoomScoreEntry(entry.ParticipantId, entry.Nickname, entry.Points + award);
            }

            if (_mode == LanRoomPlayMode.Score)
            {
                var standings = GetStandings();
                int highest = standings[0].Points;
                if (highest >= TargetScore)
                    _champions = Array.AsReadOnly(standings.TakeWhile(entry => entry.Points == highest).ToArray());
            }

            return true;
        }

        internal void Clear()
        {
            _entries.Clear();
            _settledRounds.Clear();
            _champions = Array.Empty<LanRoomScoreEntry>();
        }

        private static int PointsFor(EndgameOutcomeType? outcome)
        {
            switch (outcome)
            {
                case EndgameOutcomeType.StudentWin:
                    return 2;
                case EndgameOutcomeType.AlienWin:
                case EndgameOutcomeType.InfectedWin:
                case EndgameOutcomeType.CriminalWin:
                case EndgameOutcomeType.HomeGoerWin:
                    return 1;
                default:
                    return 0;
            }
        }
    }
}
