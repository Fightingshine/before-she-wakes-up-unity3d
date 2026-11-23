using System;

namespace ColdHer.Data
{
    [Serializable]
    public sealed class PlayerProfileData
    {
        public int FormatVersion = 1;
        public float MasterVolume = 0.85f;
        public float BgmVolume = 0.45f;
        public float SfxVolume = 0.90f;
        public bool FastDemoSpeed = false;

        public int TotalMatches;
        public int TotalWins;
        public int CurrentWinStreak;
        public int BestWinStreak;

        public int StudentWins;
        public int CriminalWins;
        public int InfectedWins;
        public int AlienWins;
        public int HomeGoerWins;
    }
}
