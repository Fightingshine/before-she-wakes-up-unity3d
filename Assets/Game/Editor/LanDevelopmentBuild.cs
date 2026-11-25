using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ColdHer.Editor
{
    public static class LanDevelopmentBuild
    {
        public static void BuildWindowsSmoke() => BuildSmoke(BuildTarget.StandaloneWindows64, ".exe", "LAN_WINDOWS_BUILD_OK");

        public static void BuildAndroidSmoke() => BuildSmoke(BuildTarget.Android, ".apk", "LAN_ANDROID_BUILD_OK");

        private static void BuildSmoke(BuildTarget target, string extension, string successMarker)
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "--coldher-output-player");
            if (flag < 0 || flag + 1 >= args.Length)
                throw new ArgumentException($"须提供 --coldher-output-player <{extension} 输出路径>。");
            string output = Path.GetFullPath(args[flag + 1]);
            string temp = Path.GetFullPath(Path.GetTempPath());
            if (!output.StartsWith(temp, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("冒烟构建只输出在临时目录。");
            if (!string.Equals(Path.GetExtension(output), extension, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"构建输出需要使用 {extension} 扩展名。");
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
                throw new InvalidOperationException($"团结引擎缺少 {target} 构建支持模块。");

            Directory.CreateDirectory(Path.GetDirectoryName(output));
            string originalCompany = PlayerSettings.companyName, originalName = PlayerSettings.productName;
            bool originalBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                PlayerSettings.companyName = "ColdHerValidation";
                PlayerSettings.productName = "ColdHerLanDevelopment";
                if (target == BuildTarget.Android) EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                    target = target,
                    targetGroup = group,
                    locationPathName = output,
                    options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("局域网验收构建失败：" + report.summary.result);
                Debug.Log(successMarker + " " + output);
            }
            finally
            {
                PlayerSettings.companyName = originalCompany;
                PlayerSettings.productName = originalName;
                if (target == BuildTarget.Android) EditorUserBuildSettings.buildAppBundle = originalBundle;
            }
        }
    }
}
