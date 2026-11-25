using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class AIPlannerState
    {
        public int PlayerId = -1;
        public int Seed;
        public long DecisionSequence;

        public AIPlannerState Clone()
        {
            return new AIPlannerState
            {
                PlayerId = PlayerId,
                Seed = Seed,
                DecisionSequence = DecisionSequence
            };
        }
    }

    [Serializable]
    public sealed class MatchSnapshot
    {
        public int FormatVersion = 1;
        public string SavedAtUtc;
        public GameState State;
        public KnowledgeTrackerDto Knowledge;
        public int RngSeed;
        public AIPlannerState[] AIPlannerStates = Array.Empty<AIPlannerState>();
        public List<MatchReplayFrame> ReplayFrames = new List<MatchReplayFrame>();

        public static MatchSnapshot Capture(
            GameState state,
            PlayerKnowledgeTracker knowledge,
            IPlayerAgent[] agents = null,
            List<MatchReplayFrame> replayFrames = null)
        {
            var plannerStates = new List<AIPlannerState>();
            if (agents != null)
                foreach (var agent in agents)
                    if (agent is MemoryAIPlayerAgent memoryAgent)
                        plannerStates.Add(memoryAgent.CapturePlannerState());

            var clonedFrames = new List<MatchReplayFrame>();
            if (replayFrames != null)
            {
                for (int i = 0; i < replayFrames.Count; i++)
                    if (replayFrames[i] != null) clonedFrames.Add(replayFrames[i].Clone());
            }

            return new MatchSnapshot
            {
                FormatVersion = 1,
                SavedAtUtc = DateTime.UtcNow.ToString("O"),
                State = CloneState(state),
                Knowledge = knowledge != null ? knowledge.ExportDto() : new KnowledgeTrackerDto(),
                RngSeed = state != null ? (state.MatchSeed ^ (state.TurnCount * 397 + 17)) : 1,
                AIPlannerStates = plannerStates.ToArray(),
                ReplayFrames = clonedFrames
            };
        }

        public static GameState CloneState(GameState src)
        {
            if (src == null) return null;
            int seatCount = src.SeatCount;
            var copy = new GameState
            {
                ConfiguredPlayerCount = seatCount,
                Players = new PlayerSeatState[seatCount],
                CurrentTurnPlayerId = src.CurrentTurnPlayerId,
                TurnCount = src.TurnCount,
                PreservationThreshold = src.PreservationThreshold,
                MaxTurnLimit = src.MaxTurnLimit,
                MatchSeed = src.MatchSeed,
                ConfiguredDeckTypes = (CardType[])src.ConfiguredDeckTypes?.Clone(),
                Phase = src.Phase,
                ActionLogs = new List<string>(src.ActionLogs),
                PublicActionHistory = new List<PublicActionRecord>()
            };

            if (src.PublicActionHistory != null)
            {
                for (int i = 0; i < src.PublicActionHistory.Count; i++)
                    copy.PublicActionHistory.Add(src.PublicActionHistory[i].Clone());
            }

            for (int p = 0; p < seatCount; p++)
            {
                var srcSeat = src.Players[p];
                var dstSeat = new PlayerSeatState
                {
                    PlayerId = srcSeat.PlayerId,
                    SeatName = srcSeat.SeatName,
                    AvatarId = srcSeat.AvatarId,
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
