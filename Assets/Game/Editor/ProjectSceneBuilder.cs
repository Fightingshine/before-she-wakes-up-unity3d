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
        }

        private static void AutoBuildIfNotInitialized()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            FixGameViewHighDpiScale();
            if (File.Exists(ScenesDir + "/MainMenuScene.unity") && File.Exists(ScenesDir + "/TabletopScene.unity"))
            {
                return;
            }
            Debug.Log("[ProjectSceneBuilder] 检测到双场景尚未生成，正在自动执行首次工程装配…");
            BuildAllInternal(interactive: false);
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
        /// 供批处理命令行调用：Tuanjie.exe -batchmode -quit -projectPath ... -executeMethod ColdHer.Editor.ProjectSceneBuilder.BuildAllFromCli
        /// </summary>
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
                UpdateBuildSettings();
                PlayerSettings.defaultScreenWidth = 1920;
                PlayerSettings.defaultScreenHeight = 1080;
                PlayerSettings.runInBackground = true;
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

            // 3. PBR 法线贴图识别
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Game/Models", "Assets/Game/Textures" });
            foreach (string guid in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("_nor_gl_") || path.Contains("_nor_dx_"))
                {
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.SaveAndReimport();
                    }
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
                        : ((fileName == "ui_dossier_page.png" || fileName == "ui_journal_page.png" || fileName == "ui_paper_tag.png") ? 1024 : 512);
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

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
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
            else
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
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CardCatalogSO>();
                AssetDatabase.CreateAsset(catalog, path);
            }

            catalog.Definitions.Clear();
            var specs = CardSpec.AllSpecs();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                string defPath = $"{ConfigDir}/Cards/CardDef_{spec.ArtKey}.asset";
                var def = AssetDatabase.LoadAssetAtPath<CardDefinitionSO>(defPath);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<CardDefinitionSO>();
                    AssetDatabase.CreateAsset(def, defPath);
                }
                def.PopulateFromSpec(spec);
                EditorUtility.SetDirty(def);
                catalog.Definitions.Add(def);
            }

            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static AnimatorController BuildCameraAnimatorController()
        {
            string ctrlPath = AnimationsDir + "/TableCameraController.controller";
            string idleClipPath = AnimationsDir + "/Cam_NormalTable.anim";
            string endClipPath = AnimationsDir + "/Cam_EndgameFocus.anim";

            AnimationClip idleClip = CreateCameraClip(idleClipPath, new Vector3(0f, 1.85f, -1.52f), new Vector3(50f, 0f, 0f), 0.015f);
            AnimationClip endgameClip = CreateCameraClip(endClipPath, new Vector3(0f, 2.02f, -1.04f), new Vector3(62f, 0f, 0f), 0.008f);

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
            ConfigureDarkSchoolhouseLighting();

            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.045f, 0.08f, 1f);
            cam.fieldOfView = 42f;
            camGo.transform.position = new Vector3(-0.28f, 1.48f, -1.62f);
            camGo.transform.LookAt(new Vector3(-0.24f, 0.08f, 0.06f));

            BuildDarkSchoolhouseEnvironment(includePreservationMat: true, out Light deskLamp, out Light oilLamp);
            var envAtmo = new GameObject("AtmosphereController").AddComponent<TableAtmosphereController>();
            envAtmo.BindReferences(deskLamp, oilLamp, null, null);

            // 在桌面右侧错落摆放静态氛围展示牌（移除 CardView 运行时脚本，彻底消除归零抽搐与 Z-fighting）
            var cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsDir + "/CardView.prefab");
            if (cardPrefab != null)
            {
                Vector3[] decoPos =
                {
                    new Vector3(0.46f, 0.012f, -0.22f),
                    new Vector3(0.64f, 0.018f,  0.02f),
                    new Vector3(0.42f, 0.024f,  0.28f)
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
            ConfigureDarkSchoolhouseLighting();

            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.045f, 0.08f, 1f);
            cam.fieldOfView = 42f;
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 1.85f, -1.52f), Quaternion.Euler(50f, 0f, 0f));

            var camAnim = camGo.AddComponent<Animator>();
            camAnim.runtimeAnimatorController = camController;

            BuildDarkSchoolhouseEnvironment(includePreservationMat: true, out Light deskLamp, out Light oilLamp);

            // 系统管理器根物体
            GameObject systems = new GameObject("TabletopSystems");
            var slotLayout = systems.AddComponent<TableSlotLayout>();
            var raycastCtrl = systems.AddComponent<TableRaycastController>();
            raycastCtrl.ConfigureMasks(1 << LayerInteractiveCard, 1 << LayerInteractiveZone);

            var atmosphere = systems.AddComponent<TableAtmosphereController>();
            atmosphere.BindReferences(deskLamp, oilLamp, camGo.transform, camAnim);

            // 创建 3 个对手的 3D 怀疑区碰撞标靶（与防重叠新分区坐标严格对齐）
            var doubtTargets = new DoubtZoneTarget[3];
            Vector3[] zonePositions =
            {
                new Vector3(-0.68f, 0.010f, 0.30f), // 座位 1：林浅怀疑区（左）
                new Vector3( 0.28f, 0.010f, 0.45f), // 座位 2：苏砚怀疑区（顶右，距夏弥 18cm 净空）
                new Vector3( 0.72f, 0.010f, 0.28f)  // 座位 3：夏弥怀疑区（右）
            };
            Vector3[] zoneScales =
            {
                new Vector3(0.32f, 0.012f, 0.30f),
                new Vector3(0.28f, 0.012f, 0.28f),
                new Vector3(0.32f, 0.012f, 0.30f)
            };

            for (int i = 0; i < 3; i++)
            {
                int seatId = i + 1;
                GameObject zoneGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                zoneGo.name = $"DoubtZoneHitbox_Seat{seatId}";
                zoneGo.layer = LayerInteractiveZone;
                zoneGo.transform.SetParent(systems.transform, false);
                zoneGo.transform.position = zonePositions[i];
                zoneGo.transform.localScale = zoneScales[i];

                var targetComp = zoneGo.AddComponent<DoubtZoneTarget>();
                targetComp.Configure(seatId, zoneGo.GetComponent<MeshRenderer>());
                zoneGo.SetActive(false);
                doubtTargets[i] = targetComp;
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

        private static void ConfigureDarkSchoolhouseLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            // 降低偏蓝环境光色偏，避免阴影处卡牌被蒙上一层冷蓝灰雾
            RenderSettings.ambientLight = new Color(0.16f, 0.16f, 0.19f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.042f, 0.07f, 1f);
            RenderSettings.fogDensity = 0.05f;
        }

        private static void BuildDarkSchoolhouseEnvironment(bool includePreservationMat, out Light deskLampLight, out Light oilLampLight)
        {
            GameObject envRoot = new GameObject("SchoolhouseEnvironment");

            // 1. 开源 CC0 Poly Haven 旧木桌（自动归一化缩放到宽 2.65m，桌面顶面精确对齐 Y = 0）
            GameObject tableFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Models/wooden_table_02/wooden_table_02_1k.fbx");
            Material tableMat = CreatePbrMaterial(
                MaterialsDir + "/PolyHaven_WoodenTable02.mat",
                "Assets/Game/Models/wooden_table_02/textures/wooden_table_02_diff_1k.jpg",
                "Assets/Game/Models/wooden_table_02/textures/wooden_table_02_nor_gl_1k.exr",
                new Color(0.72f, 0.64f, 0.56f, 1f), 0.22f, 0.05f);

            if (tableFbx != null)
            {
                GameObject table = (GameObject)PrefabUtility.InstantiatePrefab(tableFbx);
                table.name = "WoodenTable_CC0";
                table.transform.SetParent(envRoot.transform, false);
                ApplyMaterialRecursive(table, tableMat);
                NormalizeModelToTargetSizeAndTopY(table, targetWidthX: 2.68f, targetTopY: 0.0f, centerXZ: Vector2.zero);
            }
            else
            {
                GameObject fallbackDesk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallbackDesk.name = "WoodenTable_Fallback";
                fallbackDesk.transform.SetParent(envRoot.transform, false);
                fallbackDesk.transform.position = new Vector3(0f, -0.05f, 0f);
                fallbackDesk.transform.localScale = new Vector3(2.68f, 0.10f, 1.75f);
                fallbackDesk.GetComponent<MeshRenderer>().sharedMaterial = tableMat;
            }

            // 2. 桌面暗纹桌布垫板（确保极佳平整度与牌面对比度）
            Material clothMat = CreatePbrMaterial(
                MaterialsDir + "/TableFeltMat.mat",
                "Assets/Game/Textures/wood_table_worn/wood_table_worn_diff_1k.jpg",
                "Assets/Game/Textures/wood_table_worn/wood_table_worn_nor_gl_1k.jpg",
                new Color(0.22f, 0.24f, 0.28f, 1f), 0.18f, 0.02f);
            GameObject tabletopPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tabletopPad.name = "TableSurfacePad";
            UnityEngine.Object.DestroyImmediate(tabletopPad.GetComponent<Collider>());
            tabletopPad.transform.SetParent(envRoot.transform, false);
            tabletopPad.transform.position = new Vector3(0f, -0.002f, 0.02f);
            tabletopPad.transform.localScale = new Vector3(2.42f, 0.006f, 1.58f);
            tabletopPad.GetComponent<MeshRenderer>().sharedMaterial = clothMat;

            // 3. 中央“沉睡的她”调和阵垫（带柔和自发光与哑光质感，清晰而不反光）
            if (includePreservationMat)
            {
                Texture2D presTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Resources/CardArt/preservation_mat.png");
                Material presMat = CreateOrLoadMaterial(MaterialsDir + "/PreservationMat.mat", "Standard", new Color(0.82f, 0.80f, 0.78f, 1f), 0.12f, 0.02f);
                if (presTex != null)
                {
                    presMat.mainTexture = presTex;
                    presMat.EnableKeyword("_EMISSION");
                    presMat.SetTexture("_EmissionMap", presTex);
                    presMat.SetColor("_EmissionColor", new Color(0.24f, 0.23f, 0.22f, 1f));
                    EditorUtility.SetDirty(presMat);
                }

                GameObject matQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                matQuad.name = "PreservationRitualMat";
                UnityEngine.Object.DestroyImmediate(matQuad.GetComponent<Collider>());
                matQuad.transform.SetParent(envRoot.transform, false);
                matQuad.transform.position = new Vector3(0f, 0.004f, 0.06f);
                matQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                matQuad.transform.localScale = new Vector3(0.42f, 0.63f, 1f);
                matQuad.GetComponent<MeshRenderer>().sharedMaterial = presMat;
            }

            // 4. 开源 CC0 Poly Haven 复古折臂台灯（左后桌角）
            GameObject lampFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Models/desk_lamp_arm_01/desk_lamp_arm_01_1k.fbx");
            Material lampMat = CreatePbrMaterial(
                MaterialsDir + "/PolyHaven_DeskLamp.mat",
                "Assets/Game/Models/desk_lamp_arm_01/textures/desk_lamp_arm_01_diff_1k.jpg",
                "Assets/Game/Models/desk_lamp_arm_01/textures/desk_lamp_arm_01_nor_gl_1k.exr",
                new Color(0.85f, 0.82f, 0.76f, 1f), 0.45f, 0.65f);

            if (lampFbx != null)
            {
                GameObject lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampFbx);
                lamp.name = "DeskLamp_CC0";
                lamp.transform.SetParent(envRoot.transform, false);
                lamp.transform.rotation = Quaternion.Euler(0f, 135f, 0f);
                ApplyMaterialRecursive(lamp, lampMat);
                NormalizeModelToHeightAndBottomY(lamp, targetHeightY: 0.56f, targetBottomY: 0.0f, centerXZ: new Vector2(-1.08f, 0.62f));
            }

            // 台灯主暖光（宽柔聚光覆盖全桌，消除生硬黑边光圈）
            GameObject lampLightGo = new GameObject("DeskLampSpotLight");
            lampLightGo.transform.SetParent(envRoot.transform, false);
            lampLightGo.transform.position = new Vector3(-0.82f, 1.05f, 0.42f);
            lampLightGo.transform.LookAt(new Vector3(0f, 0f, -0.05f));
            deskLampLight = lampLightGo.AddComponent<Light>();
            deskLampLight.type = LightType.Spot;
            deskLampLight.color = new Color(1.0f, 0.80f, 0.56f, 1f);
            deskLampLight.intensity = 2.35f;
            deskLampLight.range = 8.5f;
            deskLampLight.spotAngle = 122f;
            deskLampLight.shadows = LightShadows.Soft;

            // 人类玩家近景暖白补光（消除前排倾斜手牌背光暗蓝影）
            GameObject handFillGo = new GameObject("HandWarmFillLight");
            handFillGo.transform.SetParent(envRoot.transform, false);
            handFillGo.transform.position = new Vector3(0f, 1.05f, -0.95f);
            var handFill = handFillGo.AddComponent<Light>();
            handFill.type = LightType.Point;
            handFill.color = new Color(1.0f, 0.90f, 0.78f, 1f);
            handFill.intensity = 0.85f;
            handFill.range = 3.6f;
            handFill.shadows = LightShadows.None;

            // 5. 开源 CC0 Poly Haven 复古油灯（右后桌角）
            GameObject oilFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Models/vintage_oil_lamp/vintage_oil_lamp_1k.fbx");
            Material oilMat = CreatePbrMaterial(
                MaterialsDir + "/PolyHaven_OilLamp.mat",
                "Assets/Game/Models/vintage_oil_lamp/textures/vintage_oil_lamp_diff_1k.jpg",
                "Assets/Game/Models/vintage_oil_lamp/textures/vintage_oil_lamp_nor_gl_1k.exr",
                new Color(0.88f, 0.76f, 0.58f, 1f), 0.48f, 0.60f);

            if (oilFbx != null)
            {
                GameObject oil = (GameObject)PrefabUtility.InstantiatePrefab(oilFbx);
                oil.name = "VintageOilLamp_CC0";
                oil.transform.SetParent(envRoot.transform, false);
                ApplyMaterialRecursive(oil, oilMat);
                NormalizeModelToHeightAndBottomY(oil, targetHeightY: 0.34f, targetBottomY: 0.0f, centerXZ: new Vector2(1.08f, 0.62f));
            }

            GameObject oilLightGo = new GameObject("OilLampPointLight");
            oilLightGo.transform.SetParent(envRoot.transform, false);
            oilLightGo.transform.position = new Vector3(1.04f, 0.34f, 0.58f);
            oilLampLight = oilLightGo.AddComponent<Light>();
            oilLampLight.type = LightType.Point;
            oilLampLight.color = new Color(1.0f, 0.62f, 0.28f, 1f);
            oilLampLight.intensity = 1.6f;
            oilLampLight.range = 3.8f;

            // 6. 窗外冷蓝月光（DirectionalLight）
            GameObject moonGo = new GameObject("MoonlightDirectional");
            moonGo.transform.SetParent(envRoot.transform, false);
            moonGo.transform.rotation = Quaternion.Euler(46f, 28f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.46f, 0.64f, 0.90f, 1f);
            moon.intensity = 0.62f;
            moon.shadows = LightShadows.Soft;

            // 7. 旧校舍斑驳蓝灰背景墙与木地板（Poly Haven CC0 PBR 贴图）
            Material wallMat = CreatePbrMaterial(
                MaterialsDir + "/SchoolWall_CC0.mat",
                "Assets/Game/Textures/blue_plaster_wall/blue_plaster_wall_diff_1k.jpg",
                "Assets/Game/Textures/blue_plaster_wall/blue_plaster_wall_nor_gl_1k.jpg",
                new Color(0.32f, 0.38f, 0.48f, 1f), 0.10f, 0.0f);
            wallMat.mainTextureScale = new Vector2(3f, 2f);

            GameObject backWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backWall.name = "SchoolhouseBackWall";
            UnityEngine.Object.DestroyImmediate(backWall.GetComponent<Collider>());
            backWall.transform.SetParent(envRoot.transform, false);
            backWall.transform.position = new Vector3(0f, 1.1f, 2.2f);
            backWall.transform.localScale = new Vector3(8f, 4.5f, 0.2f);
            backWall.GetComponent<MeshRenderer>().sharedMaterial = wallMat;

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "SchoolhouseFloor";
            UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(envRoot.transform, false);
            floor.transform.position = new Vector3(0f, -0.82f, 0f);
            floor.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = clothMat;

            // 8. 柔光圆形微尘粒子系统（绑定 dust_soft.png 径向透明贴图，彻底消除方块白点）
            GameObject dustGo = new GameObject("FloatingDustParticles");
            dustGo.transform.SetParent(envRoot.transform, false);
            dustGo.transform.position = new Vector3(0f, 0.52f, 0.05f);
            var ps = dustGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 7.0f;
            main.startSpeed = 0.022f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.030f);
            main.startColor = new Color(0.96f, 0.88f, 0.72f, 0.42f);
            main.maxParticles = 45;
            var emission = ps.emission;
            emission.rateOverTime = 6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.4f, 0.85f, 1.6f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.94f, 0.80f), 0f), new GradientColorKey(new Color(1f, 0.90f, 0.72f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = dustGo.GetComponent<ParticleSystemRenderer>();
            Shader dustShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Standard Unlit");
            Material dustMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/DustMoteMat.mat");
            if (dustMat == null)
            {
                dustMat = new Material(dustShader);
                AssetDatabase.CreateAsset(dustMat, MaterialsDir + "/DustMoteMat.mat");
            }
            else if (dustShader != null)
            {
                dustMat.shader = dustShader;
            }
            Texture2D dustTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Resources/UI/dust_soft.png");
            if (dustTex != null) dustMat.mainTexture = dustTex;
            if (dustMat.HasProperty("_TintColor")) dustMat.SetColor("_TintColor", new Color(0.95f, 0.88f, 0.72f, 0.42f));
            else if (dustMat.HasProperty("_Color")) dustMat.SetColor("_Color", new Color(0.95f, 0.88f, 0.72f, 0.42f));
            EditorUtility.SetDirty(dustMat);
            psr.sharedMaterial = dustMat;
        }

        private static void NormalizeModelToTargetSizeAndTopY(GameObject go, float targetWidthX, float targetTopY, Vector2 centerXZ)
        {
            if (!TryComputeBounds(go, out Bounds b) || b.size.x <= 0.0001f) return;
            float scaleFactor = targetWidthX / b.size.x;
            go.transform.localScale *= scaleFactor;

            TryComputeBounds(go, out b);
            Vector3 shift = new Vector3(centerXZ.x - b.center.x, targetTopY - b.max.y, centerXZ.y - b.center.z);
            go.transform.position += shift;
        }

        private static void NormalizeModelToHeightAndBottomY(GameObject go, float targetHeightY, float targetBottomY, Vector2 centerXZ)
        {
            if (!TryComputeBounds(go, out Bounds b) || b.size.y <= 0.0001f) return;
            float scaleFactor = targetHeightY / b.size.y;
            go.transform.localScale *= scaleFactor;

            TryComputeBounds(go, out b);
            Vector3 shift = new Vector3(centerXZ.x - b.center.x, targetBottomY - b.min.y, centerXZ.y - b.center.z);
            go.transform.position += shift;
        }

        private static bool TryComputeBounds(GameObject go, out Bounds bounds)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0)
            {
                bounds = default;
                return false;
            }
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
            return true;
        }

        private static void ApplyMaterialRecursive(GameObject go, Material mat)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                var mats = new Material[renderers[i].sharedMaterials.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                renderers[i].sharedMaterials = mats;
            }
        }

        private static Material CreatePbrMaterial(string matPath, string diffPath, string normalPath, Color tint, float smoothness, float metallic)
        {
            Material mat = CreateOrLoadMaterial(matPath, "Standard", tint, smoothness, metallic);
            Texture2D diff = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
            Texture2D nor = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (diff != null) mat.mainTexture = diff;
            if (nor != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", nor);
                mat.SetFloat("_BumpScale", 0.7f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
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
                new EditorBuildSettingsScene(ScenesDir + "/TabletopScene.unity", true)
            };
        }

        private static int ValidateProjectInternal()
        {
            int issues = 0;
            string[] requiredAssets =
            {
                ConfigDir + "/GameConfig.asset",
                ConfigDir + "/CardCatalog.asset",
                PrefabsDir + "/CardView.prefab",
                ScenesDir + "/MainMenuScene.unity",
                ScenesDir + "/TabletopScene.unity",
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

            Debug.Log($"[Validate] 项目完整性检查完成，共发现 {issues} 个问题。");
            return issues;
        }
    }
}
