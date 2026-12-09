using System;
using System.Collections.Generic;
using System.IO;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.Presentation;
using ColdHer.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace ColdHer.Editor
{
    /// <summary>
    /// 一键自动装配工具：配置导入参数（含 L11 Streaming BGM）、生成中文动态 TMP 字体、
    /// ScriptableObject 资产、3D CardView 预制体、Animator 相机状态机与完整双场景。
    /// 严格位于 Editor/ 目录，不进入 Windows 独立打包程序集。
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSceneBuilder
    {
        private const int LayerInteractiveCard = 8;
        private const int LayerInteractiveZone = 9;
        private const string CardLayerName = "InteractiveCard";
        private const string ZoneLayerName = "InteractiveZone";

        private const string ConfigDir = "Assets/Game/Resources/Config";
        private const string PrefabsDir = "Assets/Game/Resources/Prefabs";
        private const string ScenesDir = "Assets/Game/Scenes";
        private const string MaterialsDir = "Assets/Game/Materials";
        private const string AnimationsDir = "Assets/Game/Animations";

        static ProjectSceneBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfNotInitialized;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        }

        private static void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += AutoBuildIfNotInitialized;
            }
        }

        private static void AutoBuildIfNotInitialized()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            FixGameViewHighDpiScale();
            string mainMenuPath = ScenesDir + "/MainMenuScene.unity";
            string tabletopPath = ScenesDir + "/TabletopScene.unity";
            if (!File.Exists(mainMenuPath) || !File.Exists(tabletopPath))
            {
                Debug.Log("[ProjectSceneBuilder] 检测到双场景尚未生成，正在自动执行首次工程装配…");
                BuildAllInternal(interactive: false);
                return;
            }

            if (NeedsFourWallSceneUpgrade(mainMenuPath, tabletopPath) || NeedsMultiPlayerScenes())
            {
                Debug.Log("[ProjectSceneBuilder] 检测到场景需要升级或缺少 3/5/6 人场景，正在自动重建全套 5 场景…");
                RebuildScenesOnlyInternal(reopenActiveScene: true);
                return;
            }

            if (NeedsPolygonTableRingUpgrade())
            {
                Debug.Log("[ProjectSceneBuilder] 检测到 3/5/6 人牌桌仍使用旧版拼接边框，正在自动升级为无缝环形网格以消除桌角闪烁…");
                RebuildThemedVariantsOnly(reopenActiveScene: true);
            }
        }

        private static bool NeedsMultiPlayerScenes()
        {
            return !File.Exists(ScenesDir + "/TabletopScene_3P.unity")
                || !File.Exists(ScenesDir + "/TabletopScene_5P.unity")
                || !File.Exists(ScenesDir + "/TabletopScene_6P.unity");
        }

        private static bool NeedsPolygonTableRingUpgrade()
        {
            try
            {
                string[] paths =
                {
                    ScenesDir + "/TabletopScene_3P.unity",
                    ScenesDir + "/TabletopScene_5P.unity",
                    ScenesDir + "/TabletopScene_6P.unity"
                };
                foreach (string p in paths)
                {
                    if (!File.Exists(p)) return true;
                    if (!File.ReadAllText(p).Contains("TableRimRing")) return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private static bool NeedsFourWallSceneUpgrade(string mainMenuPath, string tabletopPath)
        {
            try
            {
                string tabletopText = File.ReadAllText(tabletopPath);
                if (!tabletopText.Contains("Chair_Seat0_South")
                    || !tabletopText.Contains("Student_Seat0_South")
                    || !tabletopText.Contains("SouthHallwayDoor")
                    || !tabletopText.Contains("DoubtZoneHitbox_Seat0")
                    || !tabletopText.Contains("SquareCardTable_Victorian"))
                {
                    return true;
                }

                string mainMenuText = File.ReadAllText(mainMenuPath);
                return !mainMenuText.Contains("SouthHallwayDoor")
                    || !mainMenuText.Contains("SquareCardTable_Victorian");
            }
            catch
            {
                return false;
            }
        }

        [MenuItem("冰冷的她/1. 一键装配完整资源与双场景")]
        public static void BuildAllMenu()
        {
            BuildAllInternal(interactive: true);
        }

        [MenuItem("冰冷的她/2. 校验场景与引用完整性")]
        public static void ValidateProjectMenu()
        {
            ValidateProjectInternal();
        }

        [MenuItem("冰冷的她/3. 修复 Game 视图 1.5x 模糊（开启原生高清）")]
        public static void FixGameViewHighDpiMenu()
        {
            bool changed = FixGameViewHighDpiScale();
            EditorUtility.DisplayDialog(
                "Game 视图清晰度修复",
                changed
                    ? "已关闭 Game 视图「低分辨率宽高比」并重置为原生 1x 清晰渲染！\n若画面仍缩放，请将顶部比例切为 16:9 或 1920x1080。"
                    : "已检查当前 Game 视图配置。\n若顶部缩放仍显示 1.5x，请点击顶部 Free Aspect 下拉菜单，取消勾选「低分辨率宽高比 (Low Resolution Aspect Ratios)」即可瞬间变清晰！",
                "好的");
        }

        [MenuItem("冰冷的她/4. 导入并刷新三席校园角色 VRM")]
        public static void ReimportCharactersMenu()
        {
            string[] vrms =
            {
                "Assets/Game/Characters/Seat1_LinQian.vrm",
                "Assets/Game/Characters/Seat2_SuYan.vrm",
                "Assets/Game/Characters/Seat3_XiaMi.vrm"
            };
            int count = 0;
            foreach (string path in vrms)
            {
                if (File.Exists(path))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    count++;
                }
            }
            AssetDatabase.Refresh();
            Debug.Log($"[ProjectSceneBuilder] 已触发 {count} 个 VRM 校园角色刷新导入，等待右下角进度条完成后点「1. 一键装配」即可落座。");
        }

        /// <summary>
        /// 自动关闭 Windows 高分屏（125%/150% DPI）下 Unity GameView 默认勾选的 LowResolutionForAspectRatios，
        /// 解决编辑器预览被强制以 66% 低分辨率渲染再 1.5x 拉伸发糊的问题。
        /// </summary>
        private static bool FixGameViewHighDpiScale()
        {
            bool fixedAny = false;
            try
            {
                var asm = typeof(EditorWindow).Assembly;
                var gvType = asm.GetType("UnityEditor.GameView");
                if (gvType == null) return false;

                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                var windows = Resources.FindObjectsOfTypeAll(gvType);
                foreach (var win in windows)
                {
                    var lowResProp = gvType.GetProperty("lowResolutionForAspectRatios", flags);
                    if (lowResProp != null && lowResProp.CanWrite)
                    {
                        lowResProp.SetValue(win, false, null);
                        fixedAny = true;
                    }
                    else
                    {
                        var lowResField = gvType.GetField("m_LowResolutionForAspectRatios", flags);
                        if (lowResField != null)
                        {
                            lowResField.SetValue(win, false);
                            fixedAny = true;
                        }
                    }

                    // 尝试重置缩放比例为原生 1x
                    var updateZoom = gvType.GetMethod("UpdateZoomAreaAndParent", flags);
                    updateZoom?.Invoke(win, null);
                    var snapZoom = gvType.GetMethod("SnapZoom", flags);
                    if (snapZoom != null)
                    {
                        var pars = snapZoom.GetParameters();
                        if (pars.Length == 1 && pars[0].ParameterType == typeof(float))
                        {
                            snapZoom.Invoke(win, new object[] { 1.0f });
                        }
                    }

                    if (win is EditorWindow ew) ew.Repaint();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ProjectSceneBuilder] 自动关闭 GameView 低分辨率缩放时提示：" + ex.Message);
            }
            return fixedAny;
        }

        /// <summary>
        /// 供批处理命令行调用：Tuanjie.exe -batchmode -quit -projectPath ... -executeMethod ColdHer.Editor.ProjectSceneBuilder.RebuildAllScenesFromCli
        /// </summary>
        [MenuItem("冰冷的她/1b. 快速重建全套多人数场景 (3/4/5/6人)", false, 2)]
        public static void RebuildScenesOnlyMenu()
        {
            RebuildScenesOnlyInternal(reopenActiveScene: false);
        }

        [MenuItem("冰冷的她/1c. 仅重建 3/5/6 人特色主题场景", false, 3)]
        public static void RebuildThemedVariantsOnlyMenu()
        {
            RebuildThemedVariantsOnly(reopenActiveScene: true);
        }

        public static void RebuildThemedVariantsOnly(bool reopenActiveScene = true)
        {
            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            EnsureFolders();
            EnsureLayersRegistered();
            ThemedRoomArchitect.EnsureThemedAssetImporters();
            if (QualitySettings.pixelLightCount < 8) QualitySettings.pixelLightCount = 8;

            TMP_FontAsset chineseFont = BuildChineseTmpFont();
            AnimatorController camController = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimationsDir + "/TableCameraController.controller")
                ?? BuildCameraAnimatorController();
            BuildTabletopSceneVariant(chineseFont, camController, 3);
            BuildTabletopSceneVariant(chineseFont, camController, 5);
            BuildTabletopSceneVariant(chineseFont, camController, 6);
            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string sceneToOpen = reopenActiveScene && !string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath)
                ? previousScenePath
                : ScenesDir + "/TabletopScene_3P.unity";
            EditorSceneManager.OpenScene(sceneToOpen, OpenSceneMode.Single);
            int issues = ValidateProjectInternal(checkScenes: true);
            Debug.Log($"[ProjectSceneBuilder] 3/5/6 人特色主题场景重建完成！全工程校验问题数：{issues}");
        }

        public static void RebuildAllScenesFromCli()
        {
            RebuildScenesOnlyInternal(reopenActiveScene: false);
            int issues = ValidateProjectInternal(checkScenes: true);
            if (issues > 0)
            {
                throw new InvalidOperationException($"[ProjectSceneBuilder] 场景与资产完整性校验失败，共发现 {issues} 个问题。");
            }
        }

        private static void RebuildScenesOnlyInternal(bool reopenActiveScene)
        {
            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            EnsureFolders();
            EnsureLayersRegistered();
            if (QualitySettings.pixelLightCount < 8) QualitySettings.pixelLightCount = 8;

            TMP_FontAsset chineseFont = BuildChineseTmpFont();
            AnimatorController camController = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimationsDir + "/TableCameraController.controller")
                ?? BuildCameraAnimatorController();
            BuildMainMenuScene(chineseFont);
            BuildTabletopScene(chineseFont, camController);
            BuildTabletopSceneVariant(chineseFont, camController, 3);
            BuildTabletopSceneVariant(chineseFont, camController, 5);
            BuildTabletopSceneVariant(chineseFont, camController, 6);
            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string sceneToOpen = reopenActiveScene && !string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath)
                ? previousScenePath
                : ScenesDir + "/TabletopScene.unity";
            EditorSceneManager.OpenScene(sceneToOpen, OpenSceneMode.Single);
            Debug.Log("[ProjectSceneBuilder] 全套 5 场景（MainMenuScene + 3/4/5/6 人牌桌场景）重建完成！");
        }

        public static void BuildAllFromCli()
        {
            BuildAllInternal(interactive: false);
        }

        private static bool _waitingForTmpImport;

        private static void BuildAllInternal(bool interactive)
        {
            try
            {
                if (EnsureTmpEssentialResourcesImporting(interactive))
                {
                    return;
                }

                EnsureFolders();
                EnsureLayersRegistered();
                ConfigureAssetImporters();

                TMP_FontAsset chineseFont = BuildChineseTmpFont();
                BuildChineseSerifTmpFont();
                GameConfigSO gameConfig = BuildGameConfigAsset();
                BuildCardCatalogAsset();
                AnimatorController camController = BuildCameraAnimatorController();
                GameObject cardPrefab = BuildCardViewPrefab(chineseFont);

                BuildMainMenuScene(chineseFont);
                BuildTabletopScene(chineseFont, camController);
                BuildTabletopSceneVariant(chineseFont, camController, 3);
                BuildTabletopSceneVariant(chineseFont, camController, 5);
                BuildTabletopSceneVariant(chineseFont, camController, 6);
                UpdateBuildSettings();
                PlayerSettings.defaultScreenWidth = 1920;
                PlayerSettings.defaultScreenHeight = 1080;
                PlayerSettings.runInBackground = true;
                if (QualitySettings.pixelLightCount < 8) QualitySettings.pixelLightCount = 8;
                FixGameViewHighDpiScale();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                EditorSceneManager.OpenScene(ScenesDir + "/MainMenuScene.unity", OpenSceneMode.Single);

                int issues = ValidateProjectInternal();
                string summary = $"一键装配完成！\n预制体：{AssetDatabase.GetAssetPath(cardPrefab)}\n配置：{AssetDatabase.GetAssetPath(gameConfig)}\n引用检查问题数：{issues}";
                Debug.Log("[ProjectSceneBuilder] " + summary);
                if (interactive)
                {
                    EditorUtility.DisplayDialog("《冰冷的她醒来之前》装配完成", summary, "太好了");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ProjectSceneBuilder] 装配失败：{ex}");
                if (interactive)
                {
                    EditorUtility.DisplayDialog("装配出错", ex.Message, "确定");
                }
                else
                {
                    throw;
                }
            }
        }

        private static bool EnsureTmpEssentialResourcesImporting(bool interactive)
        {
            if (Shader.Find("TextMeshPro/Mobile/Distance Field") != null)
            {
                return false;
            }

            if (_waitingForTmpImport)
            {
                return true;
            }

            string pkgDir = Path.GetFullPath("Library/PackageCache");
            string[] matches = Directory.Exists(pkgDir)
                ? Directory.GetFiles(pkgDir, "TMP Essential Resources.unitypackage", SearchOption.AllDirectories)
                : Array.Empty<string>();

            if (matches.Length == 0)
            {
                Debug.LogError("[ProjectSceneBuilder] 未找到 TMP Essential Resources.unitypackage，请在菜单 Window -> TextMeshPro -> Import TMP Essential Resources 手动导入。");
                return false;
            }

            _waitingForTmpImport = true;
            Debug.Log("[ProjectSceneBuilder] 正在自动静默导入 TMP Essential Resources（含 TMP_SDF 着色器）…");

            AssetDatabase.ImportPackageCallback onCompleted = null;
            onCompleted = pkgName =>
            {
                AssetDatabase.importPackageCompleted -= onCompleted;
                _waitingForTmpImport = false;
                Debug.Log("[ProjectSceneBuilder] TMP Essential Resources 导入完成，继续自动装配工程！");
                EditorApplication.delayCall += () => BuildAllInternal(interactive);
            };
            AssetDatabase.importPackageCompleted += onCompleted;
            AssetDatabase.ImportPackage(matches[0], false);
            return true;
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                ConfigDir,
                ConfigDir + "/Cards",
                PrefabsDir,
                ScenesDir,
                MaterialsDir,
                AnimationsDir
            };

            foreach (string path in folders)
            {
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }
            }
            AssetDatabase.Refresh();
        }

        private static void EnsureLayersRegistered()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;

            var tagManager = new SerializedObject(assets[0]);
            var layersProp = tagManager.FindProperty("layers");
            if (layersProp == null) return;

            SetLayerName(layersProp, LayerInteractiveCard, CardLayerName);
            SetLayerName(layersProp, LayerInteractiveZone, ZoneLayerName);
            tagManager.ApplyModifiedProperties();
        }

        private static void SetLayerName(SerializedProperty layersProp, int index, string layerName)
        {
            if (index >= layersProp.arraySize) return;
            var prop = layersProp.GetArrayElementAtIndex(index);
            if (prop != null && prop.stringValue != layerName)
            {
                prop.stringValue = layerName;
            }
        }

        private static void ConfigureAssetImporters()
        {
            // 1. 课内 L11 验收：背景音乐设为 Streaming
            string bgmPath = "Assets/Game/Resources/Audio/bgm_suspense.wav";
            var bgmImporter = AssetImporter.GetAtPath(bgmPath) as AudioImporter;
            if (bgmImporter != null)
            {
                var settings = bgmImporter.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.Streaming;
                bgmImporter.defaultSampleSettings = settings;
                bgmImporter.SaveAndReimport();
            }

            // 2. 复古卡面插图无损高清配置（2048 尺寸 + 无压缩保真 + 16x 各向异性 + 三线性滤波，杜绝斜视角模糊）
            string[] cardArtGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Game/Resources/CardArt" });
            foreach (string guid in cardArtGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool changed = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; changed = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
                if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; changed = true; }
                if (ti.anisoLevel != 16) { ti.anisoLevel = 16; changed = true; }
                if (changed) ti.SaveAndReimport();
            }

            // 3. PBR 法线贴图与室内 RoomFx 月光氛围贴图识别
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Game/Models", "Assets/Game/Textures" });
            foreach (string guid in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                if (path.Contains("_nor_gl_") || path.Contains("_nor_dx_"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.SaveAndReimport();
                    }
                    continue;
                }

                if (path.EndsWith("window_mullion_cookie.png", StringComparison.OrdinalIgnoreCase))
                {
                    bool cChanged = false;
                    if (ti.textureType != TextureImporterType.Cookie) { ti.textureType = TextureImporterType.Cookie; cChanged = true; }
                    if (ti.textureShape != TextureImporterShape.Texture2D) { ti.textureShape = TextureImporterShape.Texture2D; cChanged = true; }
                    if (ti.alphaSource != TextureImporterAlphaSource.FromInput) { ti.alphaSource = TextureImporterAlphaSource.FromInput; cChanged = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; cChanged = true; }
                    if (!ti.borderMipmap) { ti.borderMipmap = true; cChanged = true; }
                    if (cChanged) ti.SaveAndReimport();
                    continue;
                }

                if (path.EndsWith("moonbeam_shaft.png", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith("moon_disc_glow.png", StringComparison.OrdinalIgnoreCase))
                {
                    bool fxChanged = false;
                    if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; fxChanged = true; }
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; fxChanged = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; fxChanged = true; }
                    if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; fxChanged = true; }
                    if (fxChanged) ti.SaveAndReimport();
                }
            }

            // 4. 现代 UI 圆角九宫格精灵、官方标题 Logo 与柔和尘埃粒子贴图导入配置
            if (Directory.Exists("Assets/Game/Resources/UI"))
            {
                string[] uiGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Game/Resources/UI" });
                foreach (string guid in uiGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string fileName = Path.GetFileName(path);
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) continue;

                    bool changed = false;
                    if (fileName == "dust_soft.png" || fileName == "ui_zone_frame.png")
                    {
                        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
                        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                        if (changed) ti.SaveAndReimport();
                        continue;
                    }

                    if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                    if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                    if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; changed = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }

                    int targetSize = (fileName == "title_logo.png" || fileName == "ui_ribbon_scroll.png" || fileName == "ui_syringe_gauge.png")
                        ? 2048
                        : ((fileName == "ui_dossier_page.png" || fileName == "ui_journal_page.png" || fileName == "ui_paper_tag.png" || fileName == "ui_obsidian_modal.png" || fileName.StartsWith("ui_arttitle_")) ? 1024 : 512);
                    if (ti.maxTextureSize != targetSize) { ti.maxTextureSize = targetSize; changed = true; }
                    if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                    if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }

                    Vector4 border = Vector4.zero;
                    if (fileName == "ui_smoked_panel.png" || fileName == "ui_stamp_card.png") border = new Vector4(36f, 36f, 36f, 36f);
                    else if (fileName == "ui_student_id.png") border = new Vector4(34f, 26f, 34f, 26f);
                    else if (fileName == "ui_brass_pill.png") border = new Vector4(40f, 20f, 40f, 20f);
                    else if (fileName == "ui_dossier_page.png" || fileName == "ui_journal_page.png") border = new Vector4(48f, 48f, 48f, 48f);
                    else if (fileName == "ui_dossier_subcard.png") border = new Vector4(24f, 24f, 24f, 24f);
                    else if (fileName == "ui_torn_note.png") border = new Vector4(36f, 24f, 36f, 24f);
                    else if (fileName == "ui_comic_bubble_body.png") border = new Vector4(56f, 42f, 56f, 42f);
                    else if (fileName == "ui_comic_name_tag.png") border = new Vector4(24f, 14f, 24f, 14f);
                    else if (fileName == "ui_obsidian_modal.png") border = new Vector4(56f, 56f, 56f, 56f);
                    else if (fileName == "ui_velvet_tray.png") border = new Vector4(32f, 32f, 32f, 32f);
                    else if (fileName == "ui_suspect_plate.png") border = new Vector4(36f, 36f, 36f, 36f);
                    else if (fileName == "ui_chunky_btn.png") border = new Vector4(36f, 26f, 36f, 26f);
                    else if (fileName == "ui_paper_tag.png") border = new Vector4(86f, 22f, 92f, 22f);
                    else if (fileName == "ui_glass_panel.png" || fileName == "ui_panel_rounded.png") border = new Vector4(28f, 28f, 28f, 28f);
                    else if (fileName == "ui_pill.png" || fileName == "ui_pill_white.png") border = new Vector4(34f, 16f, 34f, 16f);
                    else if (fileName == "ui_menu_btn.png") border = new Vector4(18f, 6f, 18f, 6f);

                    if (ti.spriteBorder != border) { ti.spriteBorder = border; changed = true; }
                    if (changed) ti.SaveAndReimport();
                }
            }
        }

        private static TMP_FontAsset BuildChineseTmpFont()
        {
            string outPath = "Assets/Game/Resources/Fonts/ChineseTMPFont.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath);
            // 若旧字体图集小于 2048 或采样字号偏小则自动重建为高清 2048 SDF 图集，彻底消除文字发糊
            if (existing != null && existing.material != null && existing.atlasTexture != null && existing.atlasWidth >= 2048)
            {
                return existing;
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Resources/Fonts/SimHei.ttf");
            if (sourceFont == null)
            {
                string[] fontGuids = AssetDatabase.FindAssets("t:Font", new[] { "Assets/Game/Resources/Fonts" });
                if (fontGuids.Length > 0)
                {
                    sourceFont = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(fontGuids[0]));
                }
            }

            if (sourceFont == null)
            {
                Debug.LogWarning("[ProjectSceneBuilder] 未找到中文字体文件，将使用默认 TMP 字体。");
                return TMP_Settings.defaultFontAsset;
            }

            var fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                64,
                6,
                GlyphRenderMode.SDFAA,
                2048,
                2048,
                AtlasPopulationMode.Dynamic,
                true);

            if (fontAsset == null) return TMP_Settings.defaultFontAsset;

            fontAsset.name = "ChineseTMPFont";
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath) != null)
            {
                AssetDatabase.DeleteAsset(outPath);
            }

            AssetDatabase.CreateAsset(fontAsset, outPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "ChineseTMPFont Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "ChineseTMPFont Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EnableClearDynamicDataOnBuild(fontAsset);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        /// <summary>
        /// 构建华文中宋（STZHONGS.TTF）2048×2048 高清动态 TMP 展示字体，供主菜单档案签、印章、横幅与档案大标题使用。
        /// </summary>
        private static TMP_FontAsset BuildChineseSerifTmpFont()
        {
            string outPath = "Assets/Game/Resources/Fonts/ChineseSerifTMPFont.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath);
            if (existing != null && existing.material != null && existing.atlasTexture != null && existing.atlasWidth >= 2048)
            {
                return existing;
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Resources/Fonts/STZHONGS.TTF");
            if (sourceFont == null)
            {
                Debug.LogWarning("[ProjectSceneBuilder] 未找到 STZHONGS.TTF，展示字体将回退使用 ChineseTMPFont。");
                return null;
            }

            var fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                64,
                6,
                GlyphRenderMode.SDFAA,
                2048,
                2048,
                AtlasPopulationMode.Dynamic,
                true);

            if (fontAsset == null) return null;

            fontAsset.name = "ChineseSerifTMPFont";
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath) != null)
            {
                AssetDatabase.DeleteAsset(outPath);
            }

            AssetDatabase.CreateAsset(fontAsset, outPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "ChineseSerifTMPFont Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "ChineseSerifTMPFont Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EnableClearDynamicDataOnBuild(fontAsset);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static void EnableClearDynamicDataOnBuild(TMP_FontAsset fontAsset)
        {
            if (fontAsset == null) return;
            var so = new SerializedObject(fontAsset);
            var prop = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (prop != null && !prop.boolValue)
            {
                prop.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static GameConfigSO BuildGameConfigAsset()
        {
            string path = ConfigDir + "/GameConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfigSO>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<GameConfigSO>();
                cfg.EnsureDefaultAIProfiles();
                AssetDatabase.CreateAsset(cfg, path);
            }
            else if (cfg.AIProfiles == null || cfg.AIProfiles.Count < 3)
            {
                cfg.EnsureDefaultAIProfiles();
                EditorUtility.SetDirty(cfg);
            }
            return cfg;
        }

        private static CardCatalogSO BuildCardCatalogAsset()
        {
            string path = ConfigDir + "/CardCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<CardCatalogSO>(path);
            bool catalogChanged = false;
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CardCatalogSO>();
                AssetDatabase.CreateAsset(catalog, path);
                catalogChanged = true;
            }

            var specs = CardSpec.AllSpecs();
            bool needRebuildList = catalog.Definitions == null || catalog.Definitions.Count != specs.Count;
            if (needRebuildList)
            {
                catalog.Definitions.Clear();
                catalogChanged = true;
            }

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                string defPath = $"{ConfigDir}/Cards/CardDef_{spec.ArtKey}.asset";
                var def = AssetDatabase.LoadAssetAtPath<CardDefinitionSO>(defPath);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<CardDefinitionSO>();
                    def.PopulateFromSpec(spec);
                    AssetDatabase.CreateAsset(def, defPath);
                    EditorUtility.SetDirty(def);
                }

                if (needRebuildList)
                {
                    catalog.Definitions.Add(def);
                }
                else if (catalog.Definitions[i] != def)
                {
                    catalog.Definitions[i] = def;
                    catalogChanged = true;
                }
            }

            if (catalogChanged)
            {
                EditorUtility.SetDirty(catalog);
            }
            return catalog;
        }

        private static AnimatorController BuildCameraAnimatorController()
        {
            string ctrlPath = AnimationsDir + "/TableCameraController.controller";
            string idleClipPath = AnimationsDir + "/Cam_NormalTable.anim";
            string endClipPath = AnimationsDir + "/Cam_EndgameFocus.anim";

            AnimationClip idleClip = CreateCameraClip(idleClipPath, new Vector3(0f, 0.88f, -2.02f), new Vector3(16f, 0f, 0f), 0.010f);
            AnimationClip endgameClip = CreateCameraClip(endClipPath, new Vector3(0f, 1.38f, -1.18f), new Vector3(46f, 0f, 0f), 0.008f);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddParameter("IsEndgame", AnimatorControllerParameterType.Bool);

            var sm = controller.layers[0].stateMachine;
            var idleState = sm.AddState("NormalTable");
            idleState.motion = idleClip;
            var endState = sm.AddState("EndgameFocus");
            endState.motion = endgameClip;
            sm.defaultState = idleState;

            var toEnd = idleState.AddTransition(endState);
            toEnd.AddCondition(AnimatorConditionMode.If, 0f, "IsEndgame");
            toEnd.duration = 0.85f;
            toEnd.hasExitTime = false;

            var toIdle = endState.AddTransition(idleState);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsEndgame");
            toIdle.duration = 0.65f;
            toIdle.hasExitTime = false;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip CreateCameraClip(string path, Vector3 pos, Vector3 euler, float bobAmp)
        {
            var clip = new AnimationClip { legacy = false };
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Constant(0f, 4f, pos.x));
            clip.SetCurve("", typeof(Transform), "localPosition.y", new AnimationCurve(
                new Keyframe(0f, pos.y),
                new Keyframe(2f, pos.y + bobAmp),
                new Keyframe(4f, pos.y)));
            clip.SetCurve("", typeof(Transform), "localPosition.z", AnimationCurve.Constant(0f, 4f, pos.z));
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, 4f, euler.x));
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 4f, euler.y));
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.Constant(0f, 4f, euler.z));

            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static GameObject BuildCardViewPrefab(TMP_FontAsset chineseFont)
        {
            GameObject root = new GameObject("CardView");
            root.layer = LayerInteractiveCard;

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.21f, 0.018f, 0.315f);

            var cardView = root.AddComponent<CardView>();

            // 1. 复古深胡桃木纸板卡身（与复古羊皮纸卡框自然融合）
            Material bodyMat = CreateOrLoadMaterial(MaterialsDir + "/CardBodyMat.mat", "Standard", new Color(0.14f, 0.105f, 0.08f, 1f), 0.25f, 0.08f);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "CardBody";
            body.layer = LayerInteractiveCard;
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.21f, 0.006f, 0.315f);
            var bodyRenderer = body.GetComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = bodyMat;

            // 2. 正面复古桌游卡面（与卡身拉开 1.4mm 安全间距并禁用自投影，彻底杜绝 Z-fighting 与阴影闪烁）
            Material defaultFrontMat = CreateOrLoadMaterial(MaterialsDir + "/CardDefaultFrontMat.mat", "Standard", new Color(0.38f, 0.38f, 0.38f, 1f), 0.08f, 0.0f);
            var defaultFrontTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Resources/CardArt/president.png");
            if (defaultFrontTex != null)
            {
                defaultFrontMat.mainTexture = defaultFrontTex;
                defaultFrontMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                defaultFrontMat.EnableKeyword("_EMISSION");
                defaultFrontMat.SetTexture("_EmissionMap", defaultFrontTex);
                defaultFrontMat.SetColor("_EmissionColor", new Color(0.80f, 0.78f, 0.76f, 1f));
                EditorUtility.SetDirty(defaultFrontMat);
            }

            GameObject front = GameObject.CreatePrimitive(PrimitiveType.Quad);
            front.name = "FrontQuad";
            front.layer = LayerInteractiveCard;
            UnityEngine.Object.DestroyImmediate(front.GetComponent<Collider>());
            front.transform.SetParent(root.transform, false);
            front.transform.localPosition = new Vector3(0f, 0.0044f, 0f);
            front.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            front.transform.localScale = new Vector3(0.204f, 0.306f, 1f);
            var frontRenderer = front.GetComponent<MeshRenderer>();
            frontRenderer.sharedMaterial = defaultFrontMat;
            frontRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            frontRenderer.receiveShadows = false;

            // 3. 背面卡背（朝 -Y，上方朝 +Z，带柔和自发光保持花纹清晰）
            Material defaultBackMat = CreateOrLoadMaterial(MaterialsDir + "/CardDefaultBackMat.mat", "Standard", new Color(0.72f, 0.71f, 0.70f, 1f), 0.20f, 0.06f);
            var defaultBackTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Resources/CardArt/card_back.png");
            if (defaultBackTex != null)
            {
                defaultBackMat.mainTexture = defaultBackTex;
                defaultBackMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                defaultBackMat.EnableKeyword("_EMISSION");
                defaultBackMat.SetTexture("_EmissionMap", defaultBackTex);
                defaultBackMat.SetColor("_EmissionColor", new Color(0.32f, 0.30f, 0.28f, 1f));
                EditorUtility.SetDirty(defaultBackMat);
            }

            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "BackQuad";
            back.layer = LayerInteractiveCard;
            UnityEngine.Object.DestroyImmediate(back.GetComponent<Collider>());
            back.transform.SetParent(root.transform, false);
            back.transform.localPosition = new Vector3(0f, -0.0044f, 0f);
            back.transform.localRotation = Quaternion.Euler(-90f, 0f, 180f);
            back.transform.localScale = new Vector3(0.204f, 0.306f, 1f);
            var backRenderer = back.GetComponent<MeshRenderer>();
            backRenderer.sharedMaterial = defaultBackMat;
            backRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            backRenderer.receiveShadows = false;

            // 4. 悬停/选中高亮描边框
            GameObject highlight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            highlight.name = "HighlightFrame";
            highlight.layer = LayerInteractiveCard;
            UnityEngine.Object.DestroyImmediate(highlight.GetComponent<Collider>());
            highlight.transform.SetParent(root.transform, false);
            highlight.transform.localScale = new Vector3(0.220f, 0.0038f, 0.325f);
            var highlightRenderer = highlight.GetComponent<MeshRenderer>();
            highlight.SetActive(false);

            // 5. 正面仅保留克制复古禁出缎带（手掌印点数、竖排宋体名与羊皮纸栏已高清烘焙于实体卡面中，绝无违和黑框）
            GameObject frontCanvasGo = new GameObject("FrontOverlayCanvas", typeof(RectTransform), typeof(Canvas));
            frontCanvasGo.transform.SetParent(root.transform, false);
            frontCanvasGo.transform.localPosition = new Vector3(0f, 0.0049f, 0f);
            frontCanvasGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            frontCanvasGo.transform.localScale = Vector3.one * 0.001f;

            var fCanvas = frontCanvasGo.GetComponent<Canvas>();
            fCanvas.renderMode = RenderMode.WorldSpace;
            var fRt = frontCanvasGo.GetComponent<RectTransform>();
            fRt.sizeDelta = new Vector2(204f, 306f);

            Sprite roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Game/Resources/UI/ui_panel_rounded.png");
            Sprite pillSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Game/Resources/UI/ui_pill_white.png");

            // 克制暗酒红禁出缎带（仅用于【犯人】，位于立绘下方不挡脸不挡手掌印）
            var disabledImg = CreateWorldImage("DisabledOverlay", fRt, new Color(0.32f, 0.06f, 0.08f, 0.86f), pillSprite);
            disabledImg.rectTransform.anchorMin = new Vector2(0.10f, 0.34f);
            disabledImg.rectTransform.anchorMax = new Vector2(0.90f, 0.44f);
            disabledImg.rectTransform.offsetMin = Vector2.zero;
            disabledImg.rectTransform.offsetMax = Vector2.zero;
            var lockTxt = CreateWorldText("LockText", disabledImg.transform, "不可主动打出", 18f, new Color(0.98f, 0.88f, 0.84f, 1f), chineseFont, bold: true);
            UIStyleHelper.StretchFull(lockTxt.rectTransform);
            disabledImg.gameObject.SetActive(false);

            // 6. 背面记忆/透视角标（World-Space Canvas，朝 -Y）
            GameObject backCanvasGo = new GameObject("BackMemoryCanvas", typeof(RectTransform), typeof(Canvas));
            backCanvasGo.transform.SetParent(root.transform, false);
            backCanvasGo.transform.localPosition = new Vector3(0f, -0.0049f, 0f);
            backCanvasGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 180f);
            backCanvasGo.transform.localScale = Vector3.one * 0.001f;

            var bCanvas = backCanvasGo.GetComponent<Canvas>();
            bCanvas.renderMode = RenderMode.WorldSpace;
            var bRt = backCanvasGo.GetComponent<RectTransform>();
            bRt.sizeDelta = new Vector2(204f, 306f);

            var backBadgeBg = CreateWorldImage("BackBadge", bRt, new Color(0.14f, 0.42f, 0.56f, 0.92f), roundedSprite);
            backBadgeBg.rectTransform.anchorMin = new Vector2(0.08f, 0.36f);
            backBadgeBg.rectTransform.anchorMax = new Vector2(0.92f, 0.64f);
            backBadgeBg.rectTransform.offsetMin = Vector2.zero;
            backBadgeBg.rectTransform.offsetMax = Vector2.zero;
            var backTxt = CreateWorldText("BackBadgeText", backBadgeBg.transform, "已知\n学生会长 (3)", 22f, UIStyleHelper.TextPrimary, chineseFont, bold: true);
            UIStyleHelper.StretchFull(backTxt.rectTransform, 4f, 4f);
            backBadgeBg.gameObject.SetActive(false);

            cardView.BindRuntimeReferences(
                frontRenderer, backRenderer, highlightRenderer, bodyRenderer,
                null, null, null, null, null, disabledImg.gameObject,
                backBadgeBg.gameObject, backBadgeBg, backTxt);

            string prefabPath = PrefabsDir + "/CardView.prefab";
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static void BuildMainMenuScene(TMP_FontAsset chineseFont)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.028f, 0.042f, 0.075f, 1f);
            cam.fieldOfView = 48f;
            camGo.transform.position = new Vector3(-0.36f, 0.86f, -1.96f);
            camGo.transform.LookAt(new Vector3(0.20f, 0.44f, 0.65f));

            // 封面主菜单呈现深夜空桌静物氛围，不放置落座人物
            var room = SchoolhouseRoomBuilder.BuildRoom(includePreservationMat: true, holdCardsOnStart: false, includeSeatedStudents: false);
            var envAtmo = new GameObject("AtmosphereController").AddComponent<TableAtmosphereController>();
            envAtmo.BindReferences(room.DeskLampLight, room.OilLampLight, null, null);
            envAtmo.BindRoomAtmosphere(room.CabinetCandleLight, room.WindowBranchPivot, null, allowTabPeek: false);

            // 在桌面右侧错落摆放静态氛围展示牌（同步缩至精致 0.78x 桌面卡尺寸）
            var cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsDir + "/CardView.prefab");
            if (cardPrefab != null)
            {
                Vector3[] decoPos =
                {
                    new Vector3(0.42f, 0.012f, -0.26f),
                    new Vector3(0.62f, 0.018f, -0.02f),
                    new Vector3(0.40f, 0.024f,  0.24f)
                };
                Vector3[] decoRot =
                {
                    new Vector3(0f, -18f, 0f),    // 1 张正面朝上微斜展示精致卡面
                    new Vector3(0f,  22f, 180f),  // 2 张背面朝上衬托悬疑氛围
                    new Vector3(0f, -12f, 180f)
                };
                for (int i = 0; i < decoPos.Length; i++)
                {
                    var deco = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab);
                    PrefabUtility.UnpackPrefabInstance(deco, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                    deco.name = $"MenuDecoCard_{i}";
                    deco.transform.SetPositionAndRotation(decoPos[i], Quaternion.Euler(decoRot[i]));
                    deco.transform.localScale = Vector3.one * 0.78f;

                    // 纯静态装饰物：移除 CardView 与 BoxCollider，杜绝任何抽搐或射线干扰
                    var cv = deco.GetComponent<CardView>();
                    if (cv != null) UnityEngine.Object.DestroyImmediate(cv);
                    var col = deco.GetComponent<Collider>();
                    if (col != null) UnityEngine.Object.DestroyImmediate(col);
                }
            }

            CreateEventSystem();
            Canvas uiCanvas = CreateScreenCanvas("MainMenuCanvas");
            var menuCtrl = uiCanvas.gameObject.AddComponent<MainMenuController>();
            menuCtrl.BindBackgroundCamera(camGo.transform);

            // AudioManager 节点（运行后自动跨场景驻留）
            new GameObject("AudioManager").AddComponent<AudioManager>();

            EditorSceneManager.SaveScene(scene, ScenesDir + "/MainMenuScene.unity");
        }

        private static void BuildTabletopScene(TMP_FontAsset chineseFont, AnimatorController camController)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 父级 CameraRig 承载 Animator（第一人称落座平视 NormalTable <-> 俯身结案 EndgameFocus），子级 Main Camera 支持按住 Tab 临时俯视全局牌桌
            GameObject camRig = new GameObject("CameraRig");
            camRig.transform.SetPositionAndRotation(new Vector3(0f, 0.88f, -2.02f), Quaternion.Euler(16f, 0f, 0f));
            var camAnim = camRig.AddComponent<Animator>();
            camAnim.runtimeAnimatorController = camController;

            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(camRig.transform, false);
            camGo.transform.localPosition = Vector3.zero;
            camGo.transform.localRotation = Quaternion.identity;
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.028f, 0.042f, 0.075f, 1f);
            cam.fieldOfView = 54f;

            var room = SchoolhouseRoomBuilder.BuildRoom(includePreservationMat: true, holdCardsOnStart: true);

            // 系统管理器根物体
            GameObject systems = new GameObject("TabletopSystems");
            var slotLayout = systems.AddComponent<TableSlotLayout>();
            var raycastCtrl = systems.AddComponent<TableRaycastController>();
            raycastCtrl.ConfigureMasks(1 << LayerInteractiveCard, 1 << LayerInteractiveZone);

            var atmosphere = systems.AddComponent<TableAtmosphereController>();
            atmosphere.BindReferences(room.DeskLampLight, room.OilLampLight, camRig.transform, camAnim);
            atmosphere.BindRoomAtmosphere(room.CabinetCandleLight, room.WindowBranchPivot, camGo.transform, allowTabPeek: true);

            // 创建 4 席全向对称的 3D 怀疑区碰撞标靶（南=0 / 西=1 / 北=2 / 东=3）
            var doubtTargets = new DoubtZoneTarget[4];
            for (int seatId = 0; seatId < 4; seatId++)
            {
                Quaternion rot = Quaternion.Euler(0f, seatId * 90f, 0f);
                Vector3 pos = rot * new Vector3(-0.32f, 0.010f, -0.68f);

                GameObject zoneGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                zoneGo.name = $"DoubtZoneHitbox_Seat{seatId}";
                zoneGo.layer = LayerInteractiveZone;
                zoneGo.transform.SetParent(systems.transform, false);
                zoneGo.transform.SetPositionAndRotation(pos, rot);
                zoneGo.transform.localScale = new Vector3(0.32f, 0.012f, 0.28f);

                var targetComp = zoneGo.AddComponent<DoubtZoneTarget>();
                targetComp.Configure(seatId, zoneGo.GetComponent<MeshRenderer>());
                zoneGo.SetActive(false);
                doubtTargets[seatId] = targetComp;
            }
            slotLayout.SetDoubtTargets(doubtTargets);

            // UI Canvas 与四大面板控制器
            CreateEventSystem();
            Canvas hudCanvas = CreateScreenCanvas("TabletopHUDCanvas");
            var hudCtrl = hudCanvas.gameObject.AddComponent<GameHUDController>();
            var logPanel = hudCanvas.gameObject.AddComponent<ActionLogPanel>();
            var skillModal = hudCanvas.gameObject.AddComponent<SkillPromptModal>();
            var endgameOverlay = hudCanvas.gameObject.AddComponent<EndgameOverlayController>();

            var director = systems.AddComponent<TabletopDirector>();
            director.BindReferences(slotLayout, raycastCtrl, atmosphere, hudCtrl, skillModal, logPanel, endgameOverlay);

            new GameObject("AudioManager").AddComponent<AudioManager>();

            EditorSceneManager.SaveScene(scene, ScenesDir + "/TabletopScene.unity");
        }

        /// <summary>
        /// 构建 3 人保健暗室 / 5 人钟楼图书室 / 6 人学生会档案厅专属 3D 牌桌场景，
        /// 自动配置极坐标槽位参数、环绕相机距离与 FOV 以及 N 席对称怀疑区碰撞标靶。
        /// </summary>
        private static void BuildTabletopSceneVariant(TMP_FontAsset chineseFont, AnimatorController camController, int seatCount)
        {
            SchoolhouseRoomTheme theme;
            Vector3 normalPos, normalEuler, endgamePos, endgameEuler, peekPos;
            float peekPitch, fov;
            float zoneZ, zoneHalfX, openHandZ, fgHandZ, fgHandY;
            Color camBg;

            switch (seatCount)
            {
                case 3:
                    theme = SchoolhouseRoomTheme.Infirmary3P;
                    normalPos = new Vector3(0f, 0.88f, -2.06f);
                    normalEuler = new Vector3(17.0f, 0f, 0f);
                    endgamePos = new Vector3(0f, 1.48f, -1.26f);
                    endgameEuler = new Vector3(46.0f, 0f, 0f);
                    peekPos = new Vector3(0f, 1.82f, -1.56f);
                    peekPitch = 48f;
                    fov = 54f;
                    zoneZ = 0.62f;
                    zoneHalfX = 0.28f;
                    openHandZ = 0.82f;
                    fgHandZ = -1.18f;
                    fgHandY = 0.285f;
                    camBg = new Color(0.022f, 0.045f, 0.055f, 1f);
                    break;

                case 5:
                    theme = SchoolhouseRoomTheme.Library5P;
                    normalPos = new Vector3(0f, 0.96f, -2.34f);
                    normalEuler = new Vector3(18.0f, 0f, 0f);
                    endgamePos = new Vector3(0f, 1.72f, -1.52f);
                    endgameEuler = new Vector3(47.5f, 0f, 0f);
                    peekPos = new Vector3(0f, 2.12f, -1.84f);
                    peekPitch = 49f;
                    fov = 58f;
                    zoneZ = 0.86f;
                    zoneHalfX = 0.30f;
                    openHandZ = 1.02f;
                    fgHandZ = -1.42f;
                    fgHandY = 0.335f;
                    camBg = new Color(0.042f, 0.032f, 0.026f, 1f);
                    break;

                case 6:
                    theme = SchoolhouseRoomTheme.CouncilHall6P;
                    normalPos = new Vector3(0f, 1.04f, -2.62f);
                    normalEuler = new Vector3(19.0f, 0f, 0f);
                    endgamePos = new Vector3(0f, 1.88f, -1.68f);
                    endgameEuler = new Vector3(48.0f, 0f, 0f);
                    peekPos = new Vector3(0f, 2.34f, -2.02f);
                    peekPitch = 50f;
                    fov = 62f;
                    zoneZ = 0.98f;
                    zoneHalfX = 0.29f;
                    openHandZ = 1.18f;
                    fgHandZ = -1.72f;
                    fgHandY = 0.380f;
                    camBg = new Color(0.024f, 0.030f, 0.058f, 1f);
                    break;

                default:
                    BuildTabletopScene(chineseFont, camController);
                    return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camRig = new GameObject("CameraRig");
            camRig.transform.SetPositionAndRotation(normalPos, Quaternion.Euler(normalEuler));
            var camAnim = camRig.AddComponent<Animator>();
            camAnim.runtimeAnimatorController = camController;

            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(camRig.transform, false);
            camGo.transform.localPosition = Vector3.zero;
            camGo.transform.localRotation = Quaternion.identity;
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = camBg;
            cam.fieldOfView = fov;

            var room = SchoolhouseRoomBuilder.BuildRoomForTheme(theme, includePreservationMat: true, holdCardsOnStart: true, includeSeatedStudents: true);

            GameObject systems = new GameObject("TabletopSystems");
            var slotLayout = systems.AddComponent<TableSlotLayout>();
            slotLayout.ConfigureTableGeometry(seatCount, zoneZ, zoneHalfX, openHandZ, fgHandZ, fgHandY);

            var raycastCtrl = systems.AddComponent<TableRaycastController>();
            raycastCtrl.ConfigureMasks(1 << LayerInteractiveCard, 1 << LayerInteractiveZone);

            var atmosphere = systems.AddComponent<TableAtmosphereController>();
            atmosphere.BindReferences(room.DeskLampLight, room.OilLampLight, camRig.transform, camAnim);
            atmosphere.BindRoomAtmosphere(room.CabinetCandleLight, room.WindowBranchPivot, camGo.transform, allowTabPeek: true);
            atmosphere.ConfigureCameraGeometry(seatCount, normalPos, normalEuler, endgamePos, endgameEuler, peekPos, peekPitch, fov);

            float angleStep = 360f / seatCount;
            var doubtTargets = new DoubtZoneTarget[seatCount];
            for (int seatId = 0; seatId < seatCount; seatId++)
            {
                Quaternion rot = Quaternion.Euler(0f, seatId * angleStep, 0f);
                Vector3 pos = rot * new Vector3(-zoneHalfX, 0.010f, -zoneZ);

                GameObject zoneGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                zoneGo.name = $"DoubtZoneHitbox_Seat{seatId}";
                zoneGo.layer = LayerInteractiveZone;
                zoneGo.transform.SetParent(systems.transform, false);
                zoneGo.transform.SetPositionAndRotation(pos, rot);
                zoneGo.transform.localScale = new Vector3(0.32f, 0.012f, 0.28f);

                var targetComp = zoneGo.AddComponent<DoubtZoneTarget>();
                targetComp.Configure(seatId, zoneGo.GetComponent<MeshRenderer>());
                zoneGo.SetActive(false);
                doubtTargets[seatId] = targetComp;
            }
            slotLayout.SetDoubtTargets(doubtTargets);

            CreateEventSystem();
            Canvas hudCanvas = CreateScreenCanvas("TabletopHUDCanvas");
            var hudCtrl = hudCanvas.gameObject.AddComponent<GameHUDController>();
            var logPanel = hudCanvas.gameObject.AddComponent<ActionLogPanel>();
            var skillModal = hudCanvas.gameObject.AddComponent<SkillPromptModal>();
            var endgameOverlay = hudCanvas.gameObject.AddComponent<EndgameOverlayController>();

            var director = systems.AddComponent<TabletopDirector>();
            director.BindReferences(slotLayout, raycastCtrl, atmosphere, hudCtrl, skillModal, logPanel, endgameOverlay);

            new GameObject("AudioManager").AddComponent<AudioManager>();

            string sceneName = MatchRulePreset.GetSceneName(seatCount);
            EditorSceneManager.SaveScene(scene, $"{ScenesDir}/{sceneName}.unity");
        }

        private static Material CreateOrLoadMaterial(string path, string shaderName, Color color, float glossiness, float metallic)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find(shaderName) ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", glossiness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Image CreateWorldImage(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.4f;
            }
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateWorldText(string name, Transform parent, string text, float fontSize, Color color, TMP_FontAsset font, bool bold = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<TextMeshProUGUI>();
            if (font != null) txt.font = font;
            txt.text = text;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = TextAlignmentOptions.Center;
            txt.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            txt.raycastTarget = false;
            return txt;
        }

        private static Canvas CreateScreenCanvas(string name)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static void CreateEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.position = Vector3.zero;
        }

        private static void UpdateBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenesDir + "/MainMenuScene.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/TabletopScene.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/TabletopScene_3P.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/TabletopScene_5P.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/TabletopScene_6P.unity", true)
            };
        }

        private static int ValidateProjectInternal(bool checkScenes = false)
        {
            int issues = 0;
            string[] requiredAssets =
            {
                ConfigDir + "/GameConfig.asset",
                ConfigDir + "/CardCatalog.asset",
                PrefabsDir + "/CardView.prefab",
                ScenesDir + "/MainMenuScene.unity",
                ScenesDir + "/TabletopScene.unity",
                ScenesDir + "/TabletopScene_3P.unity",
                ScenesDir + "/TabletopScene_5P.unity",
                ScenesDir + "/TabletopScene_6P.unity",
                "Assets/Game/Resources/Audio/bgm_suspense.wav"
            };

            foreach (string path in requiredAssets)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) == null)
                {
                    Debug.LogError("[Validate] 缺少关键资产：" + path);
                    issues++;
                }
            }

            // 校验 CardView.prefab 无 Missing Script
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsDir + "/CardView.prefab");
            if (prefab != null)
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab);
                if (missing > 0)
                {
                    Debug.LogError($"[Validate] CardView.prefab 存在 {missing} 个 Missing Script");
                    issues += missing;
                }
            }

            if (checkScenes)
            {
                string previousScene = EditorSceneManager.GetActiveScene().path;
                var sceneSpecs = new (string Path, int ExpectedSeats, string ExpectedTableName)[]
                {
                    (ScenesDir + "/MainMenuScene.unity", 0, "SquareCardTable_Victorian"),
                    (ScenesDir + "/TabletopScene.unity", 4, "SquareCardTable_Victorian"),
                    (ScenesDir + "/TabletopScene_3P.unity", 3, "RoundApothecaryTable_3P"),
                    (ScenesDir + "/TabletopScene_5P.unity", 5, "PentagonalLibraryTable_5P"),
                    (ScenesDir + "/TabletopScene_6P.unity", 6, "HexagonalCouncilTable_6P"),
                };

                foreach (var spec in sceneSpecs)
                {
                    Scene opened = EditorSceneManager.OpenScene(spec.Path, OpenSceneMode.Single);
                    var allObjects = new List<GameObject>();
                    foreach (GameObject root in opened.GetRootGameObjects())
                    {
                        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                        {
                            allObjects.Add(t.gameObject);
                        }
                    }

                    int missingScripts = 0;
                    int nullMeshes = 0;
                    int nullMaterials = 0;
                    int chairCount = 0;
                    int studentCount = 0;
                    int doubtCount = 0;
                    bool hasTable = false;
                    bool hasRitualMat = false;
                    TableSlotLayout slotLayout = null;
                    TabletopDirector director = null;
                    MainMenuController mainMenu = null;

                    foreach (GameObject go in allObjects)
                    {
                        missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                        var mf = go.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh == null) nullMeshes++;
                        var rend = go.GetComponent<Renderer>();
                        if (rend != null)
                        {
                            var mats = rend.sharedMaterials;
                            if (mats == null || mats.Length == 0) nullMaterials++;
                            else
                            {
                                foreach (var m in mats)
                                {
                                    if (m == null) nullMaterials++;
                                }
                            }
                        }

                        if (go.name == spec.ExpectedTableName) hasTable = true;
                        if (go.name == "PreservationRitualMat") hasRitualMat = true;
                        if (go.name.StartsWith("Chair_Seat", StringComparison.Ordinal)) chairCount++;
                        if (go.name.StartsWith("Student_Seat", StringComparison.Ordinal)) studentCount++;
                        if (go.name.StartsWith("DoubtZoneHitbox_Seat", StringComparison.Ordinal)) doubtCount++;
                        if (slotLayout == null) slotLayout = go.GetComponent<TableSlotLayout>();
                        if (director == null) director = go.GetComponent<TabletopDirector>();
                        if (mainMenu == null) mainMenu = go.GetComponent<MainMenuController>();
                    }

                    if (missingScripts > 0) { Debug.LogError($"[Validate] {spec.Path} 存在 {missingScripts} 个 Missing Script"); issues += missingScripts; }
                    if (nullMeshes > 0) { Debug.LogError($"[Validate] {spec.Path} 存在 {nullMeshes} 个空 MeshFilter"); issues += nullMeshes; }
                    if (nullMaterials > 0) { Debug.LogError($"[Validate] {spec.Path} 存在 {nullMaterials} 个空材质槽"); issues += nullMaterials; }
                    if (!hasTable) { Debug.LogError($"[Validate] {spec.Path} 缺少牌桌节点 {spec.ExpectedTableName}"); issues++; }

                    if (spec.ExpectedSeats == 0)
                    {
                        if (mainMenu == null) { Debug.LogError($"[Validate] {spec.Path} 缺少 MainMenuController"); issues++; }
                        if (studentCount != 0) { Debug.LogError($"[Validate] {spec.Path} 主菜单不应包含入座角色，实际={studentCount}"); issues++; }
                    }
                    else
                    {
                        if (slotLayout == null || slotLayout.SeatCount != spec.ExpectedSeats)
                        {
                            Debug.LogError($"[Validate] {spec.Path} TableSlotLayout 席位数异常，期望={spec.ExpectedSeats} 实际={(slotLayout != null ? slotLayout.SeatCount : -1)}");
                            issues++;
                        }
                        if (director == null) { Debug.LogError($"[Validate] {spec.Path} 缺少 TabletopDirector"); issues++; }
                        if (!hasRitualMat) { Debug.LogError($"[Validate] {spec.Path} 缺少 PreservationRitualMat"); issues++; }
                        if (chairCount != spec.ExpectedSeats) { Debug.LogError($"[Validate] {spec.Path} 椅子数={chairCount} != {spec.ExpectedSeats}"); issues++; }
                        if (studentCount != spec.ExpectedSeats) { Debug.LogError($"[Validate] {spec.Path} 角色数={studentCount} != {spec.ExpectedSeats}"); issues++; }
                        if (doubtCount != spec.ExpectedSeats) { Debug.LogError($"[Validate] {spec.Path} 怀疑区数={doubtCount} != {spec.ExpectedSeats}"); issues++; }
                    }

                    Debug.Log($"[SceneAudit] {spec.Path}: objects={allObjects.Count}, missingScripts={missingScripts}, nullMeshes={nullMeshes}, nullMats={nullMaterials}, table={hasTable}, chairs={chairCount}, students={studentCount}, doubtZones={doubtCount}");
                }

                if (EditorBuildSettings.scenes == null || EditorBuildSettings.scenes.Length != 5)
                {
                    Debug.LogError($"[Validate] EditorBuildSettings 场景数异常：{(EditorBuildSettings.scenes != null ? EditorBuildSettings.scenes.Length : 0)}");
                    issues++;
                }

                if (!string.IsNullOrEmpty(previousScene) && File.Exists(previousScene))
                {
                    EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
                }
            }

            Debug.Log($"[Validate] 项目完整性检查完成，共发现 {issues} 个问题。");
            return issues;
        }
    }
}
