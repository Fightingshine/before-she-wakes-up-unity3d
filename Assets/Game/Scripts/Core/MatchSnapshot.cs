using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class MatchSnapshot
    {
        public int FormatVersion = 1;
        public string SavedAtUtc;
        public GameState State;
        public KnowledgeTrackerDto Knowledge;
        public int RngSeed;

        public static MatchSnapshot Capture(GameState state, PlayerKnowledgeTracker knowledge)
        {
            return new MatchSnapshot
            {
                FormatVersion = 1,
                SavedAtUtc = DateTime.UtcNow.ToString("O"),
                State = CloneState(state),
                Knowledge = knowledge != null ? knowledge.ExportDto() : new KnowledgeTrackerDto(),
                RngSeed = state != null ? (state.MatchSeed ^ (state.TurnCount * 397 + 17)) : 1
            };
        }

        public static GameState CloneState(GameState src)
        {
            if (src == null) return null;
            var copy = new GameState
            {
                CurrentTurnPlayerId = src.CurrentTurnPlayerId,
                TurnCount = src.TurnCount,
                PreservationThreshold = src.PreservationThreshold,
                MaxTurnLimit = src.MaxTurnLimit,
                MatchSeed = src.MatchSeed,
                Phase = src.Phase,
                ActionLogs = new List<string>(src.ActionLogs),
                PublicActionHistory = new List<PublicActionRecord>()
            };

            if (src.PublicActionHistory != null)
            {
                for (int i = 0; i < src.PublicActionHistory.Count; i++)
                    copy.PublicActionHistory.Add(src.PublicActionHistory[i].Clone());
            }

            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var srcSeat = src.Players[p];
                var dstSeat = new PlayerSeatState
                {
                    PlayerId = srcSeat.PlayerId,
                    SeatName = srcSeat.SeatName,
                    IsHuman = srcSeat.IsHuman,
                    Personality = srcSeat.Personality
                };
                for (int i = 0; i < srcSeat.Hand.Count; i++) dstSeat.Hand.Add(srcSeat.Hand[i].Clone());
                for (int i = 0; i < srcSeat.FaceUpCards.Count; i++) dstSeat.FaceUpCards.Add(srcSeat.FaceUpCards[i].Clone());
                for (int i = 0; i < srcSeat.DoubtCards.Count; i++) dstSeat.DoubtCards.Add(srcSeat.DoubtCards[i].Clone());
                copy.Players[p] = dstSeat;
            }

            for (int i = 0; i < src.PreservationZone.Count; i++)
            {
                copy.PreservationZone.Add(src.PreservationZone[i].Clone());
            }

            return copy;
        }
    }
}
