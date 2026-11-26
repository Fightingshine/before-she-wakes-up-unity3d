using System;
using System.IO;
using System.Linq;
using System.Text;
using ColdHer.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ColdHer.Editor
{
    /// <summary>
    /// Android 应用图标自动装配（Default + Adaptive 前后双层 + Round + Legacy）与测试版 APK 一键导出工具。
    /// </summary>
    [InitializeOnLoad]
    public static class AndroidAppIconAndBuildTool
    {
        public const string DefaultAndroidVersion = "0.2.0";
        public const int DefaultAndroidVersionCode = 3;
        private const string DefaultApkRelativePath = "Builds/Android/Test-0.2.0/ColdHer-Android-Test-v0.2.0.apk";

        private const string IconDir = "Assets/Game/Icons/Android";
        private const string LegacyIconPath = IconDir + "/app_icon_1024.png";
        private const string RoundIconPath = IconDir + "/app_icon_round_1024.png";
        private const string AdaptiveFgPath = IconDir + "/ic_launcher_foreground.png";
        private const string AdaptiveBgPath = IconDir + "/ic_launcher_background.png";

        private const string ReportDir = "Temp/AndroidBuildReport";
        private const string ApplyIconsFlag = ReportDir + "/APPLY_ICONS.flag";
        private const string BuildApkFlag = ReportDir + "/BUILD_APK.flag";

        static AndroidAppIconAndBuildTool()
        {
            EditorApplication.delayCall += CheckAutomationFlags;
        }

        private static void CheckAutomationFlags()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(ApplyIconsFlag))
            {
                try { File.Delete(ApplyIconsFlag); } catch { }
                try
                {
                    string log = ApplyAndroidIconsAndMetadata(DefaultAndroidVersion, DefaultAndroidVersionCode);
                    Directory.CreateDirectory(ReportDir);
                    File.WriteAllText(Path.Combine(ReportDir, "ICONS_APPLIED.txt"), log, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(ReportDir);
                    File.WriteAllText(Path.Combine(ReportDir, "ICONS_APPLIED.txt"), "ERROR: " + ex, Encoding.UTF8);
                    Debug.LogError("[AndroidAppIconAndBuildTool] 自动装配图标失败：" + ex);
                }
                return;
            }

            if (File.Exists(BuildApkFlag))
            {
                try { File.Delete(BuildApkFlag); } catch { }
                try
                {
                    string apkPath = Path.GetFullPath(DefaultApkRelativePath);
                    string summary = BuildAndroidTestApk(apkPath, DefaultAndroidVersion, DefaultAndroidVersionCode, interactive: false);
                    Directory.CreateDirectory(ReportDir);
                    File.WriteAllText(Path.Combine(ReportDir, "BUILD_RESULT.txt"), summary, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(ReportDir);
                    File.WriteAllText(Path.Combine(ReportDir, "BUILD_RESULT.txt"), "BUILD_FAILED: " + ex, Encoding.UTF8);
                    Debug.LogError("[AndroidAppIconAndBuildTool] 自动构建 APK 失败：" + ex);
                }
            }
        }

        [MenuItem("冰冷的她/7. 装配安卓应用图标 (Adaptive + Round + Legacy)", false, 80)]
        public static void ApplyAndroidIconsMenu()
        {
            string log = ApplyAndroidIconsAndMetadata(DefaultAndroidVersion, DefaultAndroidVersionCode);
            EditorUtility.DisplayDialog("安卓应用图标装配完成", log, "好的");
        }

        [MenuItem("冰冷的她/8. 发布安卓测试版 APK (Test-0.2.0)", false, 81)]
        public static void BuildAndroidTestApkMenu()
        {
            string apkPath = Path.GetFullPath(DefaultApkRelativePath);
            BuildAndroidTestApk(apkPath, DefaultAndroidVersion, DefaultAndroidVersionCode, interactive: true);
        }

        public static void ApplyAndroidIconsFromCli()
        {
            string log = ApplyAndroidIconsAndMetadata(DefaultAndroidVersion, DefaultAndroidVersionCode, requireAndroidPlatformIcons: true);
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "ICONS_APPLIED.txt"), log, Encoding.UTF8);
        }

        public static void BuildAndroidTestApkFromCli()
        {
            string apkPath = Path.GetFullPath(DefaultApkRelativePath);
            string summary = BuildAndroidTestApk(apkPath, DefaultAndroidVersion, DefaultAndroidVersionCode, interactive: false);
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "BUILD_RESULT.txt"), summary, Encoding.UTF8);
        }

        public static string ApplyAndroidIconsAndMetadata(string version, int versionCode, bool requireAndroidPlatformIcons = false)
        {
            ConfigureIconImporter(LegacyIconPath, hasAlpha: false);
            ConfigureIconImporter(AdaptiveBgPath, hasAlpha: false);
            ConfigureIconImporter(AdaptiveFgPath, hasAlpha: true);
            ConfigureIconImporter(RoundIconPath, hasAlpha: true);

            var legacyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LegacyIconPath);
            var roundTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RoundIconPath);
            var fgTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AdaptiveFgPath);
            var bgTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AdaptiveBgPath);

            if (legacyTex == null || roundTex == null || fgTex == null || bgTex == null)
            {
                throw new FileNotFoundException(
                    $"缺少安卓图标贴图资源：legacy={legacyTex != null}, round={roundTex != null}, fg={fgTex != null}, bg={bgTex != null}");
            }

            var sb = new StringBuilder();
            PlayerSettings.companyName = "SaintLilyStudio";
            PlayerSettings.productName = "冰冷的她醒来之前";
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = versionCode;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.maxAspectRatio = 2.4f;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.coldher.game");

            // 1. 默认通用图标（桌面/兜底）
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { legacyTex }, IconKind.Any);
            sb.AppendLine("Default Icon -> app_icon_1024.png");
            sb.AppendLine($"Android SafeAreaOutside={PlayerSettings.Android.renderOutsideSafeArea}, MaxAspectRatio={PlayerSettings.Android.maxAspectRatio:0.##}");

            // 2. Android 全类型平台图标（Adaptive 背景+前景、Round 圆形、Legacy 传统）
            var supportedKinds = PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android);
            if ((supportedKinds == null || supportedKinds.Length == 0) && requireAndroidPlatformIcons)
            {
                throw new InvalidOperationException("当前引擎未加载 AndroidPlayer 扩展，无法配置 Adaptive/Round/Legacy 平台图标。");
            }

            if (supportedKinds != null)
            {
                foreach (var kind in supportedKinds)
                {
                    var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                    if (icons == null || icons.Length == 0) continue;

                    string kindStr = kind.ToString();
                    if (kindStr.IndexOf("Adaptive", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        for (int i = 0; i < icons.Length; i++)
                        {
                            // Unity Android Adaptive Icon 规范：Layer 0 = Background，Layer 1 = Foreground
                            icons[i].SetTextures(new[] { bgTex, fgTex });
                        }
                        sb.AppendLine($"Android {kindStr}: {icons.Length} slots (layers={icons[0].layerCount}) -> [Layer0: ic_launcher_background, Layer1: ic_launcher_foreground]");
                    }
                    else if (kindStr.IndexOf("Round", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        for (int i = 0; i < icons.Length; i++)
                        {
                            icons[i].SetTexture(roundTex, 0);
                        }
                        sb.AppendLine($"Android {kindStr}: {icons.Length} slots -> app_icon_round_1024.png");
                    }
                    else
                    {
                        for (int i = 0; i < icons.Length; i++)
                        {
                            icons[i].SetTexture(legacyTex, 0);
                        }
                        sb.AppendLine($"Android {kindStr}: {icons.Length} slots -> app_icon_1024.png");
                    }

                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            string msg = sb.ToString().Trim();
            Debug.Log("[AndroidAppIconAndBuildTool] 安卓应用图标与版本信息装配完成：\n" + msg);
            return msg;
        }

        private static void ConfigureIconImporter(string assetPath, bool hasAlpha)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;

            bool changed = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
            if (ti.alphaIsTransparency != hasAlpha) { ti.alphaIsTransparency = hasAlpha; changed = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
            if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
            if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (changed) ti.SaveAndReimport();
        }

        public static string BuildAndroidTestApk(string apkPath, string version, int versionCode, bool interactive)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                throw new InvalidOperationException("当前团结引擎未安装 Android Build Support 模块。");
            }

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
                    throw new FileNotFoundException("缺少必选场景文件，无法打包安卓测试版。", s);
            }

            foreach (var avatar in MatchAvatarCatalog.All)
            {
                string prefabPath = $"Assets/Game/Resources/TabletopAvatars/{avatar.Id}.prefab";
                if (!File.Exists(prefabPath))
                    throw new FileNotFoundException($"缺少牌桌角色预制体：{avatar.Id}", prefabPath);
            }

            // 打包前确保图标与版本号已配置就绪
            ApplyAndroidIconsAndMetadata(version, versionCode, requireAndroidPlatformIcons: true);

            string outDir = Path.GetDirectoryName(apkPath);
            if (!string.IsNullOrEmpty(outDir))
            {
                Directory.CreateDirectory(outDir);
            }
            if (File.Exists(apkPath)) File.Delete(apkPath);

            bool origAppBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    locationPathName = apkPath,
                    options = BuildOptions.None
                });

                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Android 测试版 APK 构建失败：{report.summary.result} (Errors={report.summary.totalErrors}, Warnings={report.summary.totalWarnings})");
                }

                long fileBytes = File.Exists(apkPath) ? new FileInfo(apkPath).Length : (long)report.summary.totalSize;
                string summary = $"ANDROID_TEST_APK_OK\nVersion: {version} (code {versionCode})\nPath: {apkPath}\nSizeMB: {fileBytes / (1024f * 1024f):F2}\nDurationSec: {report.summary.totalTime.TotalSeconds:F1}\nWarnings: {report.summary.totalWarnings}";
                Debug.Log("[AndroidAppIconAndBuildTool] " + summary);
                if (interactive)
                {
                    EditorUtility.DisplayDialog("安卓测试版 APK 打包完成", summary, "打开目录");
                    EditorUtility.RevealInFinder(apkPath);
                }
                return summary;
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = origAppBundle;
            }
        }
    }
}
