using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ColdHer.Editor
{
    public static class LanDevelopmentBuild
    {
        public static void BuildWindowsSmoke()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "--coldher-output-player");
            if (flag < 0 || flag + 1 >= args.Length)
                throw new ArgumentException("须提供 --coldher-output-player <Windows exe 输出路径>。");
            string output = Path.GetFullPath(args[flag + 1]);
            string temp = Path.GetFullPath(Path.GetTempPath());
            if (!output.StartsWith(temp, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("冒烟构建只输出在临时目录。");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            string originalCompany = PlayerSettings.companyName, originalName = PlayerSettings.productName;
            try
            {
                PlayerSettings.companyName = "ColdHerValidation";
                PlayerSettings.productName = "ColdHerLanDevelopment";
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Game/Scenes/MainMenuScene.unity", "Assets/Game/Scenes/TabletopScene.unity" },
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = output,
                    options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("局域网验收构建失败：" + report.summary.result);
                Debug.Log("LAN_WINDOWS_BUILD_OK " + output);
            }
            finally
            {
                PlayerSettings.companyName = originalCompany;
                PlayerSettings.productName = originalName;
            }
        }
    }
}
