using System.Collections.Generic;
using ColdHer.Core;
using UnityEngine;

namespace ColdHer.Data
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "冰冷的她/全局游戏配置 (GameConfigSO)")]
    public class GameConfigSO : ScriptableObject
    {
        [Header("规则核心参数（Inspector 可直接调优）")]
        [Range(3, 12)] public int PreservationThreshold3P = 6;
        [Range(3, 12)] public int PreservationThreshold = CardSpec.OfficialFourPlayerPreservationThreshold;
        [Range(3, 12)] public int PreservationThreshold5P = 8;
        [Range(3, 12)] public int PreservationThreshold6P = 7;
        [Range(16, 120)] public int MaxTurnLimit = 60;
        [Tooltip("非负数可锁定固定发牌种子，方便复现与答辩测试；-1 为随机")]
        public int FixedSeedOverride = -1;

        public int GetPreservationThreshold(int playerCount)
        {
            switch (playerCount)
            {
                case 3: return PreservationThreshold3P > 0 ? PreservationThreshold3P : MatchRulePreset.ThreePlayer.DefaultPreservationThreshold;
                case 5: return PreservationThreshold5P > 0 ? PreservationThreshold5P : MatchRulePreset.FivePlayer.DefaultPreservationThreshold;
                case 6: return PreservationThreshold6P > 0 ? PreservationThreshold6P : MatchRulePreset.SixPlayer.DefaultPreservationThreshold;
                default: return PreservationThreshold > 0 ? PreservationThreshold : MatchRulePreset.FourPlayer.DefaultPreservationThreshold;
            }
        }

        public int GetMaxTurnLimit(int playerCount)
        {
            var preset = MatchRulePreset.ForPlayerCount(MatchRulePreset.ClampPlayerCount(playerCount));
            return Mathf.Max(MaxTurnLimit, preset.MaxTurnLimit);
        }

        [Header("人机决策")]
        [InspectorName("学生胜利推演加分")]
        [Tooltip("关闭时 AI 推演中所有获胜均为 1 分；开启时学生胜为 2 分。不改变玩家积分。")]
        public bool AiBonusStudentWins;

        [Header("3D 卡牌动画与手感参数")]
        [Range(0.08f, 0.8f)] public float CardDealDuration = 0.24f;
        [Range(0.15f, 1.0f)] public float CardMoveDuration = 0.36f;
        [Range(0.12f, 0.8f)] public float CardFlipDuration = 0.28f;
        [Range(0.05f, 0.4f)] public float HoverLiftHeight = 0.14f;
        [Range(0.10f, 0.6f)] public float SelectedLiftHeight = 0.22f;
        [Range(0.10f, 0.8f)] public float MoveArcHeight = 0.30f;
        public AnimationCurve MoveArcCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 3.2f),
            new Keyframe(0.5f, 1f, 0f, 0f),
            new Keyframe(1f, 0f, -3.2f, 0f));

        [Header("节奏与答辩演示控制")]
        [Range(0.15f, 1.5f)] public float AIThinkDelayMin = 0.45f;
        [Range(0.30f, 2.0f)] public float AIThinkDelayMax = 0.85f;
        [Range(0.4f, 2.0f)] public float SkillBannerDuration = 1.0f;
        [Range(1.2f, 3.5f)] public float DemoSpeedMultiplier = 2.0f;

        [Header("音频默认音量")]
        [Range(0f, 1f)] public float DefaultMasterVolume = 0.85f;
        [Range(0f, 1f)] public float DefaultBgmVolume = 0.45f;
        [Range(0f, 1f)] public float DefaultSfxVolume = 0.90f;

        [Header("暗夜桌面氛围光照")]
        [Range(0.5f, 6.0f)] public float LampBaseIntensity = 2.8f;
        [Range(0f, 0.8f)] public float LampFlickerAmplitude = 0.18f;
        [Range(0.5f, 5.0f)] public float LampFlickerSpeed = 1.9f;

        [Header("三位旧校舍 AI 同学性格与权重配置")]
        public List<AIPersonalityProfile> AIProfiles = new List<AIPersonalityProfile>();

        public void EnsureDefaultAIProfiles()
        {
            if (AIProfiles != null && AIProfiles.Count == 3) return;
            AIProfiles = new List<AIPersonalityProfile>
            {
                AIPersonalityProfile.CreateDefault(AIPersonality.SteadyHarmonizer),
                AIPersonalityProfile.CreateDefault(AIPersonality.AggressiveSuspector),
                AIPersonalityProfile.CreateDefault(AIPersonality.CunningDisruptor)
            };
        }

        public AIPersonalityProfile GetAIProfileForSeat(int seatIndex)
        {
            EnsureDefaultAIProfiles();
            int idx = ((seatIndex - 1) % AIProfiles.Count + AIProfiles.Count) % AIProfiles.Count;
            return AIProfiles[idx];
        }
    }
}
