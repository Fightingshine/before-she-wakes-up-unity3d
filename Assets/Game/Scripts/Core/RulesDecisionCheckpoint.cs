using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    public enum PendingDecisionKind
    {
        TurnAction = 0,
        TargetPlayer = 1,
        HandCard = 2,
        ZoneCard = 3,
        AlienBluff = 4,
        Acknowledgement = 5
    }

    public enum RuleContinuationKind
    {
        None = 0,
        TurnAction = 1,
        InfectionPick = 2,
        MonitorTarget = 3,
        MonitorActorHand = 4,
        MonitorTargetHand = 5,
        TopStudentAlienBluff = 6,
        YoungLadyTarget = 7,
        YoungLadyReturnHand = 8,
        NewsCollectChoice = 9,
        NewsApplyPasses = 10,
        BookPrivateAcknowledgement = 11,
        DisciplineTarget = 12,
        DisciplinePrivateAcknowledgement = 13,
        HealthCarePick = 14,
        HomeGoerZone = 15,
        HomeGoerHand = 16,
        AccompliceZone = 17,
        AccompliceTarget = 18,
        TopStudentRevealToUser = 19
    }

    [Serializable]
    public sealed class RulesDecisionCheckpoint
    {
        public string Kind;
        public PendingDecisionKind DecisionKind;
        public RuleContinuationKind ContinuationKind;
        public int ActorPlayerId = -1;
        public int TargetPlayerId = -1;
        public int SourcePlayerId = -1;
        public int CardInstanceId = -1;
        public int SecondaryCardInstanceId = -1;
        public int StepIndex;
        public List<int> CandidateCardInstanceIds = new List<int>();
        public List<int> CandidatePlayerIds = new List<int>();
        public List<int> SelectedCardInstanceIds = new List<int>();
        public List<int> SelectedPlayerIds = new List<int>();
        public bool AllowSkip;
        public string Prompt;
        public ZonePickContext ZoneContext;

        public RulesDecisionCheckpoint Clone()
        {
            return new RulesDecisionCheckpoint
            {
                Kind = Kind,
                DecisionKind = DecisionKind,
                ContinuationKind = ContinuationKind,
                ActorPlayerId = ActorPlayerId,
                TargetPlayerId = TargetPlayerId,
                SourcePlayerId = SourcePlayerId,
                CardInstanceId = CardInstanceId,
                SecondaryCardInstanceId = SecondaryCardInstanceId,
                StepIndex = StepIndex,
                CandidateCardInstanceIds = new List<int>(CandidateCardInstanceIds ?? new List<int>()),
                CandidatePlayerIds = new List<int>(CandidatePlayerIds ?? new List<int>()),
                SelectedCardInstanceIds = new List<int>(SelectedCardInstanceIds ?? new List<int>()),
                SelectedPlayerIds = new List<int>(SelectedPlayerIds ?? new List<int>()),
                AllowSkip = AllowSkip,
                Prompt = Prompt,
                ZoneContext = CloneZoneContext(ZoneContext)
            };
        }

        private static ZonePickContext CloneZoneContext(ZonePickContext source)
        {
            if (source == null) return null;
            var clone = new ZonePickContext { Kind = source.Kind, Prompt = source.Prompt };
            if (source.Options != null)
            {
                for (int i = 0; i < source.Options.Count; i++)
                {
                    var option = source.Options[i];
                    clone.Options.Add(new ZoneCardOption
                    {
                        CardInstanceId = option.CardInstanceId,
                        OwnerPlayerId = option.OwnerPlayerId,
                        SlotIndex = option.SlotIndex,
                        IsFaceUp = option.IsFaceUp,
                        KnownTypeForViewer = option.KnownTypeForViewer
                    });
                }
            }
            return clone;
        }
    }
}
