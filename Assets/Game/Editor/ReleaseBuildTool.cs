using System;
using System.IO;
using System.Linq;
using ColdHer.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ColdHer.Editor
{
    /// <summary>
    /// Windows x64 测试版打包工具（支持编辑器菜单与批处理命令行调用）：
    /// 默认以 1280×720 可调窗口 + 后台运行模式导出无调试水印的测试版客户端，方便双机或多开联机实测。
    /// </summary>
    public static class ReleaseBuildTool
    {
        public const string DefaultVersion = "0.1.0-beta.1";
        private const string DefaultOutputRelative = "Builds/v0.1.0-beta.1/EmbalmingGirl_v0.1.0-beta.1/EmbalmingGirl.exe";

        [MenuItem("冰冷的她/5. 发布测试版 (Windows x64)", false, 50)]
        public static void BuildWindowsTestBetaMenu()
        {
            string exePath = Path.GetFullPath(DefaultOutputRelative);
            BuildWindowsTestBeta(exePath, DefaultVersion, interactive: true);
        }

        /// <summary>
        /// 命令行入口：
        /// Tuanjie.exe -batchmode -quit -projectPath ... -executeMethod ColdHer.Editor.ReleaseBuildTool.BuildWindowsTestBetaFromCli --coldher-output &lt;exePath&gt; [--coldher-version 0.1.0-beta.1]
        /// </summary>
        public static void BuildWindowsTestBetaFromCli()
        {
            string[] args = Environment.GetCommandLineArgs();
            string output = ReadArg(args, "--coldher-output");
            string version = ReadArg(args, "--coldher-version");
            if (string.IsNullOrWhiteSpace(output)) output = Path.GetFullPath(DefaultOutputRelative);
            else output = Path.GetFullPath(output);
            if (string.IsNullOrWhiteSpace(version)) version = DefaultVersion;

            BuildWindowsTestBeta(output, version, interactive: false);
        }

        private static void BuildWindowsTestBeta(string exePath, string version, bool interactive)
        {
            string[] scenes =
            {
                "Assets/Game/Scenes/MainMenuScene.unity",
                "Assets/Game/Scenes/TabletopScene.unity",
                "Assets/Game/Scenes/TabletopScene_3P.unity",
                "Assets/Game/Scenes/TabletopScene_5P.unity",
                "Assets/Game/Scenes/TabletopScene_6P.unity"
            };
            foreach (string s in scenes)
            {
                if (!File.Exists(s))
                    throw new FileNotFoundException("缺少必选场景文件，无法打包测试版。", s);
            }

            // 校验九名角色池预制体完整存在，确保双机角色目录哈希一致
            foreach (var avatar in MatchAvatarCatalog.All)
            {
                string prefabPath = $"Assets/Game/Resources/TabletopAvatars/{avatar.Id}.prefab";
                if (!File.Exists(prefabPath))
                    throw new FileNotFoundException($"缺少牌桌角色预制体：{avatar.Id}", prefabPath);
            }

            string outDir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrEmpty(outDir))
            {
                if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
                Directory.CreateDirectory(outDir);
            }

            string origCompany = PlayerSettings.companyName;
            string origProduct = PlayerSettings.productName;
            string origVersion = PlayerSettings.bundleVersion;
            FullScreenMode origFs = PlayerSettings.fullScreenMode;
            int origW = PlayerSettings.defaultScreenWidth;
            int origH = PlayerSettings.defaultScreenHeight;
            bool origResizable = PlayerSettings.resizableWindow;
            bool origRunInBg = PlayerSettings.runInBackground;

            try
            {
                PlayerSettings.companyName = "SaintLilyStudio";
                PlayerSettings.productName = "EmbalmingGirl";
                PlayerSettings.bundleVersion = version;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = true;

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = exePath,
                    options = BuildOptions.None
                });

                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException($"Windows x64 测试版构建失败：{report.summary.result} (Errors={report.summary.totalErrors})");
                }

                string msg = $"测试版 {version} 构建成功！输出路径：{exePath}（总大小 {report.summary.totalSize / (1024f * 1024f):F1} MB）";
                Debug.Log("RELEASE_BETA_BUILD_OK " + exePath + " | " + msg);
                if (interactive)
                {
                    EditorUtility.DisplayDialog("测试版打包完成", msg, "打开目录");
                    EditorUtility.RevealInFinder(exePath);
                }
            }
            finally
            {
                PlayerSettings.companyName = origCompany;
                PlayerSettings.productName = origProduct;
                PlayerSettings.bundleVersion = origVersion;
                PlayerSettings.fullScreenMode = origFs;
                PlayerSettings.defaultScreenWidth = origW;
                PlayerSettings.defaultScreenHeight = origH;
                PlayerSettings.resizableWindow = origResizable;
                PlayerSettings.runInBackground = origRunInBg;
            }
        }

        private static string ReadArg(string[] args, string flag)
        {
            int idx = Array.IndexOf(args, flag);
            return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
        }
    }
}
