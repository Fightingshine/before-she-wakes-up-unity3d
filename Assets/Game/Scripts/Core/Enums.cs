using System;

namespace ColdHer.Core
{
    public enum CardType
    {
        President = 0,
        Monitor = 1,
        TopStudent = 2,
        YoungLady = 3,
        News = 4,
        Book = 5,
        Discipline = 6,
        HealthCare = 7,
        HomeGoer = 8,
        Prisoner = 9,
        Accomplice = 10,
        InfectedPerson = 11,
        Alien = 12
    }

    public enum Faction
    {
        Student = 0,
        HomeGoer = 1,
        Criminal = 2,
        Accomplice = 3,
        Infected = 4,
        Alien = 5
    }

    public enum PlayActionType
    {
        FaceUpSkill = 0,
        Preservation = 1,
        Doubt = 2
    }

    public enum CardZone
    {
        Hand = 0,
        FaceUp = 1,
        Doubt = 2,
        Preservation = 3
    }

    public enum GamePhase
    {
        NotStarted = 0,
        InProgress = 1,
        Endgame = 2
    }

    public enum AIPersonality
    {
        Human = 0,
        SteadyHarmonizer = 1,    // 林浅：稳健调和派
        AggressiveSuspector = 2, // 苏砚：激进怀疑派
        CunningDisruptor = 3     // 夏弥：狡猾搅局派
    }

    public enum EndgameOutcomeType
    {
        NoWinner = 0,
        AlienWin = 1,
        InfectedWin = 2,
        CriminalWin = 3,
        StudentWin = 4,
        HomeGoerWin = 5
    }
}
