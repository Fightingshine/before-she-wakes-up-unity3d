using ColdHer.Core;
using ColdHer.UI;

namespace ColdHer.Data
{
    /// <summary>
    /// 跨场景启动「新手教学关」的轻量上下文，与正式存档、战绩统计与复盘档案完全隔离。
    /// </summary>
    public static class TutorialMatchContext
    {
        public static bool HasPendingTutorial { get; private set; }

        public static void LaunchTutorialMatch()
        {
            // 清理回放/续局标记，但保留磁盘上的正式单人存档不被破坏
            ReplayLaunchContext.Clear();
            SaveManager.LoadSavedMatchOnEnterTabletop = false;
            HasPendingTutorial = true;
            SceneTransitionOverlay.EnsureInstance().LoadSceneAsync(MatchRulePreset.FourPlayer.SceneName);
        }

        public static bool ConsumePending()
        {
            if (!HasPendingTutorial) return false;
            HasPendingTutorial = false;
            return true;
        }

        public static void Clear()
        {
            HasPendingTutorial = false;
        }
    }
}
