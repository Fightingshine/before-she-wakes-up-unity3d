using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    public enum GameEventType
    {
        MatchStarted,
        MatchRestored,
        TurnStarted,
        TurnSkipped,
        CardPlayed,
        SkillAnnounced,
        SkillFizzled,
        CardsSwapped,
        YoungLadyDrawn,
        YoungLadyReturned,
        NewsPassed,
        CardTransferred,
        PrivatePeek,
        TopStudentResolved,
        InfectionTriggered,
        DialogueBubble,
        TurnCompleted,
        MatchEnded
    }

    public sealed class GameEvent
    {
        public GameEventType EventType;
        public int ActorPlayerId = -1;
        public int TargetPlayerId = -1;
        public int CardInstanceId = -1;
        public int SecondaryCardInstanceId = -1;
        public CardType CardType;
        public PlayActionType ActionType;
        public CardZone FromZone;
        public CardZone ToZone;
        public string Message;
        public string AIReasoningHint;
        public List<int> IntPayload = new List<int>();
        public EndgameResult EndgameResult;
    }
}
