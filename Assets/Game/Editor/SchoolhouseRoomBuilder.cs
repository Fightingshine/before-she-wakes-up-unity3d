using System;
using System.Collections.Generic;
using System.IO;
using ColdHer.Presentation;
using UnityEditor;
using UnityEngine;

namespace ColdHer.Editor
{
    /// <summary>
    /// 深夜旧校舍「图书档案室 × 秘密药剂角」室内实景模块化装配器。
    /// 负责四墙围合建筑硬装、真镂空木格月光高窗、窗外细雨与摇曳树影、
    /// Poly Haven CC0 写实家具/小物归一化布位、发光药剂标本瓶、六灯三色温与体积月光束。
    /// 严格位于 Editor/ 目录，不进入独立打包运行时程序集。
    /// </summary>
    public static class SchoolhouseRoomBuilder
    {
        public struct RoomAtmosphereBindings
        {
            public Light DeskLampLight;
            public Light OilLampLight;
            public Light CabinetCandleLight;
            public Transform WindowBranchPivot;
        }

        private const string MaterialsDir = "Assets/Game/Materials";
        private const string RoomMaterialsDir = "Assets/Game/Materials/Room";
        private const string ModelsDir = "Assets/Game/Models";
        private const string TexturesDir = "Assets/Game/Textures";

        private const float FloorY = -0.82f;
        private const float CeilingY = 2.95f;
        private const float RoomMinX = -3.20f;
        private const float RoomMaxX = 3.20f;
        private const float RoomMinZ = -3.05f;
        private const float RoomMaxZ = 2.55f;

        // 后墙偏右高大木格月光窗开洞区间
        private const float WinMinX = 0.15f;
        private const float WinMaxX = 1.75f;
        private const float WinMinY = 0.12f;
        private const float WinMaxY = 2.38f;

        public static RoomAtmosphereBindings BuildRoom(bool includePreservationMat, bool holdCardsOnStart = false)
        {
            EnsureRoomMaterialFolder();
            ConfigureRoomLightingGlobals();

            GameObject envRoot = new GameObject("SchoolhouseEnvironment");
            var bindings = new RoomAtmosphereBindings();

            // 1. 核心牌桌、调和垫、折臂台灯与油灯（保持既有 12 牌区坐标基准 Y = 0 不变）
            BuildCenterTableAndHeroLamps(envRoot.transform, includePreservationMat, out bindings.DeskLampLight, out bindings.OilLampLight);

            // 2. 四墙围合旧校舍硬装（木地板、复古提花地毯、深木护墙板、斑驳墙面、立柱与顶梁）
            BuildRoomArchitecture(envRoot.transform);

            // 3. 真镂空田字木格高窗、窗外冷月/细雨/摇曳树影、窗格 Cookie 月光投影与体积光束
            BuildMoonlightWindowAndExterior(envRoot.transform, out bindings.WindowBranchPivot);

            // 4. Poly Haven CC0 写实家具、药剂标本瓶集群、柜顶暖烛与三席桌角微叙事小物
            BuildFurnitureAndProps(envRoot.transform, holdCardsOnStart, out bindings.CabinetCandleLight);

            // 5. 室内轻柔空气微尘（横跨台灯暖区与窗口冷月区）
            BuildFloatingDustParticles(envRoot.transform);

            return bindings;
        }

        private static void EnsureRoomMaterialFolder()
        {
            if (!Directory.Exists(RoomMaterialsDir))
            {
                Directory.CreateDirectory(RoomMaterialsDir);
                AssetDatabase.Refresh();
            }
        }

        private static void ConfigureRoomLightingGlobals()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            // 低饱和微暖暗夜环境光，防止背光卡面发蓝的同时保留深邃层次
            RenderSettings.ambientLight = new Color(0.15f, 0.155f, 0.185f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.032f, 0.044f, 0.072f, 1f);
            // 降低雾浓度，让 2.55m 后墙的书架、哥特柜、落地钟与月光窗轮廓清晰可读
            RenderSettings.fogDensity = 0.022f;
        }

        #region 1. 中心牌桌与核心桌灯

        private static void BuildCenterTableAndHeroLamps(
            Transform parent,
            bool includePreservationMat,
            out Light deskLampLight,
            out Light oilLampLight)
        {
            GameObject tableFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/wooden_table_02/wooden_table_02_1k.fbx");
            Material tableMat = CreatePbrMaterial(
                MaterialsDir + "/PolyHaven_WoodenTable02.mat",
                ModelsDir + "/wooden_table_02/textures/wooden_table_02_diff_1k.jpg",
                ModelsDir + "/wooden_table_02/textures/wooden_table_02_nor_gl_1k.exr",
                new Color(0.72f, 0.64f, 0.56f, 1f), 0.22f, 0.05f);

            if (tableFbx != null)
            {
                GameObject table = (GameObject)PrefabUtility.InstantiatePrefab(tableFbx);
                table.name = "WoodenTable_CC0";
                table.transform.SetParent(parent, false);
                StripAllColliders(table);
                ApplyMaterialRecursive(table, tableMat);
                NormalizeModelToTargetWidthAndTopY(table, targetWidthX: 2.68f, targetTopY: 0.0f, centerXZ: Vector2.zero);
            }
            else
            {
                GameObject fallbackDesk = CreateNoColliderPrimitive(PrimitiveType.Cube, "WoodenTable_Fallback", parent);
                fallbackDesk.transform.position = new Vector3(0f, -0.05f, 0f);
                fallbackDesk.transform.localScale = new Vector3(2.68f, 0.10f, 1.75f);
                fallbackDesk.GetComponent<MeshRenderer>().sharedMaterial = tableMat;
            }

            // 桌面暗纹桌垫板
            Material clothMat = CreatePbrMaterial(
                MaterialsDir + "/TableFeltMat.mat",
                TexturesDir + "/wood_table_worn/wood_table_worn_diff_1k.jpg",
                TexturesDir + "/wood_table_worn/wood_table_worn_nor_gl_1k.jpg",
                new Color(0.22f, 0.24f, 0.28f, 1f), 0.18f, 0.02f);
            GameObject tabletopPad = CreateNoColliderPrimitive(PrimitiveType.Cube, "TableSurfacePad", parent);
            tabletopPad.transform.position = new Vector3(0f, -0.002f, 0.02f);
            tabletopPad.transform.localScale = new Vector3(2.42f, 0.006f, 1.58f);
            tabletopPad.GetComponent<MeshRenderer>().sharedMaterial = clothMat;

            // 中央“沉睡的她”调和阵垫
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

                GameObject matQuad = CreateNoColliderPrimitive(PrimitiveType.Quad, "PreservationRitualMat", parent);
                matQuad.transform.position = new Vector3(0f, 0.004f, 0.06f);
                matQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                matQuad.transform.localScale = new Vector3(0.42f, 0.63f, 1f);
                matQuad.GetComponent<MeshRenderer>().sharedMaterial = presMat;
            }

            // 复古折臂台灯（左后桌角）
            GameObject lampFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/desk_lamp_arm_01/desk_lamp_arm_01_1k.fbx");
            Material lampMat = CreatePbrMaterial(
                MaterialsDir + "/PolyHaven_DeskLamp.mat",
                ModelsDir + "/desk_lamp_arm_01/textures/desk_lamp_arm_01_diff_1k.jpg",
                ModelsDir + "/desk_lamp_arm_01/textures/desk_lamp_arm_01_nor_gl_1k.exr",
                new Color(0.85f, 0.82f, 0.76f, 1f), 0.45f, 0.65f);

            if (lampFbx != null)
            {
                GameObject lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampFbx);
                lamp.name = "DeskLamp_CC0";
                lamp.transform.SetParent(parent, false);
                StripAllColliders(lamp);
                lamp.transform.rotation = Quaternion.Euler(0f, 135f, 0f);
                ApplyMaterialRecursive(lamp, lampMat);
                NormalizeModelToHeightAndBottomY(lamp, targetHeightY: 0.56f, targetBottomY: 0.0f, centerXZ: new Vector2(-1.08f, 0.62f));
            }

            // 台灯主暖光
            GameObject lampLightGo = new GameObject("DeskLampSpotLight");
            lampLightGo.transform.SetParent(parent, false);
            lampLightGo.transform.position = new Vector3(-0.82f, 1.05f, 0.42f);
            lampLightGo.transform.LookAt(new Vector3(0f, 0f, -0.05f));
            deskLampLight = lampLightGo.AddComponent<Light>();
            deskLampLight.type = LightType.Spot;
            deskLampLight.color = new Color(1.0f, 0.80f, 0.56f, 1f);
            deskLampLight.intensity = 2.35f;
            deskLampLight.range = 8.5f;
            deskLampLight.spotAngle = 122f;
            deskLampLight.shadows = LightShadows.Soft;
            deskLampLight.shadowStrength = 0.72f;

            // 人类玩家近景柔和暖白补光（精准照亮前排手牌，避免过曝对座苏砚面部）
            GameObject handFillGo = new GameObject("HandWarmFillLight");
            handFillGo.transform.SetParent(parent, false);
            handFillGo.transform.position = new Vector3(0f, 1.04f, -0.94f);
            var handFill = handFillGo.AddComponent<Light>();
            handFill.type = LightType.Point;
            handFill.color = new Color(1.0f, 0.89f, 0.76f, 1f);
            handFill.intensity = 0.76f;
            handFill.range = 3.6f;
            handFill.shadows = LightShadows.None;

            // 复古油灯（右后桌角）
            GameObject oilFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/vintage_oil_lamp/vintage_oil_lamp_1k.fbx");
            Material oilMat = CreatePbrMaterial(
                MaterialsDir + "/PolyHaven_OilLamp.mat",
                ModelsDir + "/vintage_oil_lamp/textures/vintage_oil_lamp_diff_1k.jpg",
                ModelsDir + "/vintage_oil_lamp/textures/vintage_oil_lamp_nor_gl_1k.exr",
                new Color(0.88f, 0.76f, 0.58f, 1f), 0.48f, 0.60f);

            if (oilFbx != null)
            {
                GameObject oil = (GameObject)PrefabUtility.InstantiatePrefab(oilFbx);
                oil.name = "VintageOilLamp_CC0";
                oil.transform.SetParent(parent, false);
                StripAllColliders(oil);
                ApplyMaterialRecursive(oil, oilMat);
                NormalizeModelToHeightAndBottomY(oil, targetHeightY: 0.34f, targetBottomY: 0.0f, centerXZ: new Vector2(1.08f, 0.62f));
            }

            GameObject oilLightGo = new GameObject("OilLampPointLight");
            oilLightGo.transform.SetParent(parent, false);
            oilLightGo.transform.position = new Vector3(1.04f, 0.34f, 0.58f);
            oilLampLight = oilLightGo.AddComponent<Light>();
            oilLampLight.type = LightType.Point;
            oilLampLight.color = new Color(1.0f, 0.62f, 0.28f, 1f);
            oilLampLight.intensity = 1.6f;
            oilLampLight.range = 4.0f;
            oilLampLight.shadows = LightShadows.None;

            // 全局极轻冷蓝轮廓补光（不抢主光，柔和分离暗处家具剪影）
            GameObject moonDirGo = new GameObject("MoonlightDirectional");
            moonDirGo.transform.SetParent(parent, false);
            moonDirGo.transform.rotation = Quaternion.Euler(44f, 24f, 0f);
            var moonDir = moonDirGo.AddComponent<Light>();
            moonDir.type = LightType.Directional;
            moonDir.color = new Color(0.45f, 0.62f, 0.88f, 1f);
            moonDir.intensity = 0.30f;
            moonDir.shadows = LightShadows.None;
        }

        #endregion

        #region 2. 四墙围合旧校舍建筑硬装

        private static void BuildRoomArchitecture(Transform parent)
        {
            GameObject archRoot = new GameObject("RoomArchitecture");
            archRoot.transform.SetParent(parent, false);

            // 材质准备
            Material woodFloorMat = CreatePbrMaterial(
                RoomMaterialsDir + "/OldWoodFloor_CC0.mat",
                TexturesDir + "/old_wood_floor/old_wood_floor_diff_1k.jpg",
                TexturesDir + "/old_wood_floor/old_wood_floor_nor_gl_1k.jpg",
                new Color(0.56f, 0.46f, 0.38f, 1f), 0.26f, 0.02f, new Vector2(3.2f, 3.0f));

            Material rugMat = CreatePbrMaterial(
                RoomMaterialsDir + "/AntiqueRug_CC0.mat",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_diff_1k.jpg",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_nor_gl_1k.jpg",
                new Color(0.48f, 0.16f, 0.17f, 1f), 0.08f, 0.0f, new Vector2(3.5f, 2.8f));

            Material rugTrimMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/AntiqueRugTrim.mat", "Standard",
                new Color(0.38f, 0.29f, 0.15f, 1f), 0.16f, 0.22f);

            Material wainscotMat = CreatePbrMaterial(
                RoomMaterialsDir + "/DarkWainscot_CC0.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                new Color(0.44f, 0.34f, 0.26f, 1f), 0.28f, 0.04f, new Vector2(3.0f, 1.4f));

            Material trimWoodMat = CreatePbrMaterial(
                RoomMaterialsDir + "/DarkTimberTrim_CC0.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                new Color(0.30f, 0.22f, 0.16f, 1f), 0.32f, 0.05f, new Vector2(2.0f, 1.0f));

            Material upperWallMat = CreatePbrMaterial(
                MaterialsDir + "/SchoolWall_CC0.mat",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_diff_1k.jpg",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_nor_gl_1k.jpg",
                new Color(0.44f, 0.50f, 0.58f, 1f), 0.08f, 0.0f, new Vector2(2.6f, 1.6f));

            Material sideWallpaperMat = CreatePbrMaterial(
                RoomMaterialsDir + "/DecrepitWallpaper_CC0.mat",
                TexturesDir + "/decrepit_wallpaper/decrepit_wallpaper_diff_1k.jpg",
                TexturesDir + "/decrepit_wallpaper/decrepit_wallpaper_nor_gl_1k.jpg",
                new Color(0.42f, 0.44f, 0.48f, 1f), 0.08f, 0.0f, new Vector2(3.2f, 1.6f));

            Material ceilingMat = CreatePbrMaterial(
                RoomMaterialsDir + "/CeilingPlaster.mat",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_diff_1k.jpg",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_nor_gl_1k.jpg",
                new Color(0.24f, 0.26f, 0.30f, 1f), 0.05f, 0.0f, new Vector2(3f, 3f));

            float roomW = RoomMaxX - RoomMinX;
            float roomD = RoomMaxZ - RoomMinZ;
            float midX = (RoomMinX + RoomMaxX) * 0.5f;
            float midZ = (RoomMinZ + RoomMaxZ) * 0.5f;
            float wainscotTopY = 0.58f;
            float wainscotH = wainscotTopY - FloorY; // 1.40m
            float upperH = CeilingY - wainscotTopY;  // 2.37m
            float wallT = 0.18f;

            // 1. 实木长条地板
            CreateBox("RoomFloor", archRoot.transform,
                new Vector3(midX, FloorY - 0.05f, midZ),
                new Vector3(roomW + 0.6f, 0.10f, roomD + 0.6f),
                woodFloorMat);

            // 2. 桌下暗红古董提花地毯 + 暗金滚边
            CreateBox("AntiqueRugBase", archRoot.transform,
                new Vector3(0f, FloorY + 0.004f, 0.06f),
                new Vector3(3.84f, 0.008f, 2.98f),
                rugTrimMat);
            CreateBox("AntiqueRugCenter", archRoot.transform,
                new Vector3(0f, FloorY + 0.007f, 0.06f),
                new Vector3(3.66f, 0.008f, 2.80f),
                rugMat);

            // 3. 后墙（Z = +2.55，精准留出高大木格月光窗开洞 [WinMinX..WinMaxX, WinMinY..WinMaxY]）
            float backZ = RoomMaxZ + wallT * 0.5f;
            // 3a. 窗左墙段（护墙板 + 上墙）
            float leftSpanW = WinMinX - RoomMinX;
            float leftSpanX = (RoomMinX + WinMinX) * 0.5f;
            CreateBox("BackWall_LeftWainscot", archRoot.transform,
                new Vector3(leftSpanX, FloorY + wainscotH * 0.5f, backZ),
                new Vector3(leftSpanW, wainscotH, wallT), wainscotMat);
            CreateBox("BackWall_LeftUpper", archRoot.transform,
                new Vector3(leftSpanX, wainscotTopY + upperH * 0.5f, backZ),
                new Vector3(leftSpanW, upperH, wallT), upperWallMat);

            // 3b. 窗右墙段（护墙板 + 上墙）
            float rightSpanW = RoomMaxX - WinMaxX;
            float rightSpanX = (WinMaxX + RoomMaxX) * 0.5f;
            CreateBox("BackWall_RightWainscot", archRoot.transform,
                new Vector3(rightSpanX, FloorY + wainscotH * 0.5f, backZ),
                new Vector3(rightSpanW, wainscotH, wallT), wainscotMat);
            CreateBox("BackWall_RightUpper", archRoot.transform,
                new Vector3(rightSpanX, wainscotTopY + upperH * 0.5f, backZ),
                new Vector3(rightSpanW, upperH, wallT), upperWallMat);

            // 3c. 窗下墙段与窗上过梁
            float winW = WinMaxX - WinMinX;
            float winMidX = (WinMinX + WinMaxX) * 0.5f;
            float belowH = WinMinY - FloorY;
            CreateBox("BackWall_BelowWindow", archRoot.transform,
                new Vector3(winMidX, FloorY + belowH * 0.5f, backZ),
                new Vector3(winW, belowH, wallT), wainscotMat);

            float aboveH = CeilingY - WinMaxY;
            CreateBox("BackWall_AboveWindow", archRoot.transform,
                new Vector3(winMidX, WinMaxY + aboveH * 0.5f, backZ),
                new Vector3(winW, aboveH, wallT), upperWallMat);

            // 后墙立体木腰线（分左/右两段避开窗户）与踢脚线
            CreateBox("BackChairRail_Left", archRoot.transform,
                new Vector3(leftSpanX, wainscotTopY, RoomMaxZ - 0.025f),
                new Vector3(leftSpanW, 0.065f, 0.055f), trimWoodMat);
            CreateBox("BackChairRail_Right", archRoot.transform,
                new Vector3(rightSpanX, wainscotTopY, RoomMaxZ - 0.025f),
                new Vector3(rightSpanW, 0.065f, 0.055f), trimWoodMat);
            CreateBox("BackBaseboard", archRoot.transform,
                new Vector3(midX, FloorY + 0.075f, RoomMaxZ - 0.02f),
                new Vector3(roomW, 0.15f, 0.045f), trimWoodMat);

            // 4. 左墙（X = -3.20）与右墙（X = +3.20）
            float leftWallX = RoomMinX - wallT * 0.5f;
            float rightWallX = RoomMaxX + wallT * 0.5f;
            CreateBox("LeftWall_Wainscot", archRoot.transform,
                new Vector3(leftWallX, FloorY + wainscotH * 0.5f, midZ),
                new Vector3(wallT, wainscotH, roomD), wainscotMat);
            CreateBox("LeftWall_Upper", archRoot.transform,
                new Vector3(leftWallX, wainscotTopY + upperH * 0.5f, midZ),
                new Vector3(wallT, upperH, roomD), sideWallpaperMat);
            CreateBox("LeftChairRail", archRoot.transform,
                new Vector3(RoomMinX + 0.025f, wainscotTopY, midZ),
                new Vector3(0.055f, 0.065f, roomD), trimWoodMat);
            CreateBox("LeftBaseboard", archRoot.transform,
                new Vector3(RoomMinX + 0.02f, FloorY + 0.075f, midZ),
                new Vector3(0.045f, 0.15f, roomD), trimWoodMat);

            CreateBox("RightWall_Wainscot", archRoot.transform,
                new Vector3(rightWallX, FloorY + wainscotH * 0.5f, midZ),
                new Vector3(wallT, wainscotH, roomD), wainscotMat);
            CreateBox("RightWall_Upper", archRoot.transform,
                new Vector3(rightWallX, wainscotTopY + upperH * 0.5f, midZ),
                new Vector3(wallT, upperH, roomD), sideWallpaperMat);
            CreateBox("RightChairRail", archRoot.transform,
                new Vector3(RoomMaxX - 0.025f, wainscotTopY, midZ),
                new Vector3(0.055f, 0.065f, roomD), trimWoodMat);
            CreateBox("RightBaseboard", archRoot.transform,
                new Vector3(RoomMaxX - 0.02f, FloorY + 0.075f, midZ),
                new Vector3(0.045f, 0.15f, roomD), trimWoodMat);

            // 5. 前墙（镜头背后，防止光线漏出并围合空间）与天花板
            CreateBox("FrontWall", archRoot.transform,
                new Vector3(midX, (FloorY + CeilingY) * 0.5f, RoomMinZ - wallT * 0.5f),
                new Vector3(roomW + 0.4f, CeilingY - FloorY, wallT), wainscotMat);

            CreateBox("RoomCeiling", archRoot.transform,
                new Vector3(midX, CeilingY + 0.06f, midZ),
                new Vector3(roomW + 0.6f, 0.12f, roomD + 0.6f), ceilingMat);

            // 6. 旧校舍木立柱与顶棚横梁（赋予老建筑厚重纵深）
            float fullH = CeilingY - FloorY;
            float pilasterY = (FloorY + CeilingY) * 0.5f;
            Vector3[] pilasterPositions =
            {
                new Vector3(RoomMinX + 0.08f, pilasterY, RoomMaxZ - 0.08f),
                new Vector3(RoomMaxX - 0.08f, pilasterY, RoomMaxZ - 0.08f),
                new Vector3(-1.26f, pilasterY, RoomMaxZ - 0.05f),
                new Vector3(RoomMinX + 0.06f, pilasterY, 0.25f),
                new Vector3(RoomMaxX - 0.06f, pilasterY, 0.25f),
            };
            for (int i = 0; i < pilasterPositions.Length; i++)
            {
                CreateBox($"TimberPilaster_{i}", archRoot.transform,
                    pilasterPositions[i], new Vector3(0.15f, fullH, 0.15f), trimWoodMat);
            }

            float[] beamZs = { -1.20f, 0.30f, 1.80f };
            for (int i = 0; i < beamZs.Length; i++)
            {
                CreateBox($"CeilingBeam_{i}", archRoot.transform,
                    new Vector3(midX, CeilingY - 0.11f, beamZs[i]),
                    new Vector3(roomW, 0.22f, 0.18f), trimWoodMat);
            }
            // 顶角阴角线
            CreateBox("CrownMolding_Back", archRoot.transform,
                new Vector3(midX, CeilingY - 0.06f, RoomMaxZ - 0.06f),
                new Vector3(roomW, 0.12f, 0.12f), trimWoodMat);
        }

        #endregion

        #region 3. 真镂空木格月光高窗、窗外细雨树影与体积光束

        private static void BuildMoonlightWindowAndExterior(Transform parent, out Transform windowBranchPivot)
        {
            GameObject winRoot = new GameObject("MoonlightLatticeWindow");
            winRoot.transform.SetParent(parent, false);

            float winW = WinMaxX - WinMinX;
            float winH = WinMaxY - WinMinY;
            float winMidX = (WinMinX + WinMaxX) * 0.5f;
            float winMidY = (WinMinY + WinMaxY) * 0.5f;

            Material frameWoodMat = CreatePbrMaterial(
                RoomMaterialsDir + "/WindowFrameWood.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                new Color(0.24f, 0.18f, 0.14f, 1f), 0.30f, 0.04f);

            // 窗框四边与厚实内挑窗台
            float frameT = 0.08f;
            float frameD = 0.24f;
            CreateBox("WindowFrame_Left", winRoot.transform,
                new Vector3(WinMinX + frameT * 0.5f, winMidY, RoomMaxZ + 0.08f),
                new Vector3(frameT, winH, frameD), frameWoodMat);
            CreateBox("WindowFrame_Right", winRoot.transform,
                new Vector3(WinMaxX - frameT * 0.5f, winMidY, RoomMaxZ + 0.08f),
                new Vector3(frameT, winH, frameD), frameWoodMat);
            CreateBox("WindowFrame_Top", winRoot.transform,
                new Vector3(winMidX, WinMaxY - frameT * 0.5f, RoomMaxZ + 0.08f),
                new Vector3(winW + 0.14f, frameT + 0.04f, frameD + 0.04f), frameWoodMat);
            CreateBox("WindowSill", winRoot.transform,
                new Vector3(winMidX, WinMinY + 0.025f, RoomMaxZ + 0.03f),
                new Vector3(winW + 0.20f, 0.07f, 0.34f), frameWoodMat);

            // 3x4 田字实木窗棂
            for (int c = 1; c <= 2; c++)
            {
                float x = Mathf.Lerp(WinMinX + frameT, WinMaxX - frameT, c / 3f);
                CreateBox($"WindowMullion_V{c}", winRoot.transform,
                    new Vector3(x, winMidY, RoomMaxZ + 0.10f),
                    new Vector3(0.038f, winH - frameT * 1.4f, 0.055f), frameWoodMat);
            }
            for (int r = 1; r <= 3; r++)
            {
                float y = Mathf.Lerp(WinMinY + frameT, WinMaxY - frameT, r / 4f);
                CreateBox($"WindowMullion_H{r}", winRoot.transform,
                    new Vector3(winMidX, y, RoomMaxZ + 0.10f),
                    new Vector3(winW - frameT * 1.4f, 0.038f, 0.055f), frameWoodMat);
            }

            // 极淡反光冷蓝玻璃（Standard Fade 透明模式；Unity Quad 默认正面朝 -Z 即朝向室内镜头）
            Material glassMat = CreateTransparentStandardMaterial(
                RoomMaterialsDir + "/WindowGlass.mat",
                new Color(0.55f, 0.72f, 0.92f, 0.11f), 0.92f, 0.12f);
            GameObject glassPane = CreateNoColliderPrimitive(PrimitiveType.Quad, "WindowGlassPane", winRoot.transform);
            glassPane.transform.position = new Vector3(winMidX, winMidY, RoomMaxZ + 0.12f);
            glassPane.transform.rotation = Quaternion.identity;
            glassPane.transform.localScale = new Vector3(winW - frameT, winH - frameT, 1f);
            var glassMr = glassPane.GetComponent<MeshRenderer>();
            glassMr.sharedMaterial = glassMat;
            glassMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 窗外深夜蓝夜空背景幕（Unlit，正面默认朝 -Z 面向室内）
            Material skyMat = CreateOrLoadMaterial(RoomMaterialsDir + "/NightSkyBackdrop.mat", "Unlit/Color", new Color(0.032f, 0.058f, 0.125f, 1f), 0f, 0f);
            GameObject skyQuad = CreateNoColliderPrimitive(PrimitiveType.Quad, "ExteriorNightSky", winRoot.transform);
            skyQuad.transform.position = new Vector3(winMidX + 0.10f, winMidY + 0.10f, RoomMaxZ + 1.05f);
            skyQuad.transform.rotation = Quaternion.identity;
            skyQuad.transform.localScale = new Vector3(4.6f, 4.2f, 1f);
            var skyMr = skyQuad.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skyMr.receiveShadows = false;

            // 窗外冷月光晕圆盘（略微抬高至高窗中上格，透过田字窗棂与枝影透出冷辉）
            Material moonDiscMat = CreateParticleMat(
                RoomMaterialsDir + "/MoonDiscGlowMat.mat",
                "Legacy Shaders/Particles/Alpha Blended",
                TexturesDir + "/RoomFx/moon_disc_glow.png",
                new Color(0.92f, 0.96f, 1.0f, 0.95f));
            GameObject moonQuad = CreateNoColliderPrimitive(PrimitiveType.Quad, "ExteriorMoonDisc", winRoot.transform);
            moonQuad.transform.position = new Vector3(winMidX + 0.20f, WinMaxY - 0.54f, RoomMaxZ + 0.94f);
            moonQuad.transform.rotation = Quaternion.identity;
            moonQuad.transform.localScale = new Vector3(1.18f, 1.18f, 1f);
            var moonMr = moonQuad.GetComponent<MeshRenderer>();
            moonMr.sharedMaterial = moonDiscMat;
            moonMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            moonMr.receiveShadows = false;

            // 窗外摇曳枯枝剪影（供 TableAtmosphereController 驱动微风摇摆）
            GameObject branchPivotGo = new GameObject("WindowBranchPivot");
            branchPivotGo.transform.SetParent(winRoot.transform, false);
            branchPivotGo.transform.position = new Vector3(WinMaxX + 0.22f, WinMaxY - 0.52f, RoomMaxZ + 0.56f);
            windowBranchPivot = branchPivotGo.transform;

            Material branchMat = CreateOrLoadMaterial(RoomMaterialsDir + "/BranchSilhouetteMat.mat", "Unlit/Color", new Color(0.018f, 0.026f, 0.045f, 1f), 0f, 0f);
            CreateBranchSegment("MainBranch", windowBranchPivot, new Vector3(-0.48f, -0.18f, 0f), new Vector3(0f, 0f, 18f), new Vector3(1.18f, 0.042f, 0.042f), branchMat);
            CreateBranchSegment("SubBranch_A", windowBranchPivot, new Vector3(-0.56f, -0.02f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.62f, 0.024f, 0.024f), branchMat);
            CreateBranchSegment("SubBranch_B", windowBranchPivot, new Vector3(-0.82f, -0.34f, 0f), new Vector3(0f, 0f, 34f), new Vector3(0.56f, 0.020f, 0.020f), branchMat);
            CreateBranchSegment("SubBranch_C", windowBranchPivot, new Vector3(-0.26f, -0.30f, 0f), new Vector3(0f, 0f, 48f), new Vector3(0.45f, 0.018f, 0.018f), branchMat);

            // 窗外斜落冷月细雨粒子（严格限定在窗玻璃外侧）
            BuildExteriorRainParticles(winRoot.transform, new Vector3(winMidX, WinMaxY + 0.15f, RoomMaxZ + 0.42f), winW);

            // 窗外冷蓝月光主束（收窄聚光角并精准斜射桌后地板，让 3x4 田字窗格投影清晰可辨）
            GameObject moonSpotGo = new GameObject("MoonlightWindowSpotLight");
            moonSpotGo.transform.SetParent(winRoot.transform, false);
            moonSpotGo.transform.position = new Vector3(winMidX + 0.16f, 1.98f, RoomMaxZ + 0.78f);
            moonSpotGo.transform.LookAt(new Vector3(0.52f, FloorY, 1.05f));
            var moonSpot = moonSpotGo.AddComponent<Light>();
            moonSpot.type = LightType.Spot;
            moonSpot.color = new Color(0.54f, 0.76f, 1.0f, 1f);
            moonSpot.intensity = 3.4f;
            moonSpot.range = 10.0f;
            moonSpot.spotAngle = 46f;
            moonSpot.shadows = LightShadows.None;
            Texture2D cookieTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/RoomFx/window_mullion_cookie.png");
            if (cookieTex != null)
            {
                moonSpot.cookie = cookieTex;
            }

            // 3 层柔和斜射丁达尔体积月光束（无硬边、零投影）
            Material beamMat = CreateParticleMat(
                RoomMaterialsDir + "/MoonbeamShaftMat.mat",
                "Legacy Shaders/Particles/Additive",
                TexturesDir + "/RoomFx/moonbeam_shaft.png",
                new Color(0.45f, 0.68f, 1.0f, 0.12f));

            Vector3 beamStart = new Vector3(winMidX, winMidY + 0.12f, RoomMaxZ - 0.12f);
            Vector3 beamTarget = new Vector3(0.32f, FloorY + 0.18f, 0.38f);
            Vector3 beamDir = (beamTarget - beamStart).normalized;
            Vector3 beamCenter = Vector3.Lerp(beamStart, beamTarget, 0.48f);

            float[] yawOffsets = { -16f, 0f, 16f };
            float[] widths = { 1.75f, 2.05f, 1.65f };
            for (int i = 0; i < yawOffsets.Length; i++)
            {
                GameObject shaft = CreateNoColliderPrimitive(PrimitiveType.Quad, $"MoonbeamShaft_{i}", winRoot.transform);
                shaft.transform.position = beamCenter + new Vector3((i - 1) * 0.14f, 0f, 0f);
                // 使 Quad 的 -Z 正面朝向室内镜头，+Y 指向高窗顶端，-Y 顺着月光倾泻至地板
                Quaternion baseRot = Quaternion.LookRotation(-Vector3.Cross(Vector3.right, beamDir), -beamDir);
                shaft.transform.rotation = baseRot * Quaternion.Euler(0f, yawOffsets[i], 0f);
                shaft.transform.localScale = new Vector3(widths[i], 3.35f, 1f);
                var mr = shaft.GetComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static void CreateBranchSegment(string name, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 scale, Material mat)
        {
            GameObject seg = CreateNoColliderPrimitive(PrimitiveType.Cube, name, parent);
            seg.transform.localPosition = localPos;
            seg.transform.localRotation = Quaternion.Euler(localEuler);
            seg.transform.localScale = scale;
            var mr = seg.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void BuildExteriorRainParticles(Transform parent, Vector3 emitterPos, float windowWidth)
        {
            GameObject rainGo = new GameObject("WindowRainParticles");
            rainGo.transform.SetParent(parent, false);
            rainGo.transform.position = emitterPos;
            rainGo.transform.rotation = Quaternion.Euler(0f, 0f, -9f);

            var ps = rainGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.85f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.014f);
            main.startColor = new Color(0.68f, 0.84f, 1.0f, 0.40f);
            main.gravityModifier = 0f;
            main.maxParticles = 95;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 62f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(windowWidth + 0.35f, 0.1f, 0.24f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.32f);
            vel.y = new ParticleSystem.MinMaxCurve(-3.4f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);

            var psr = rainGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.085f;
            psr.lengthScale = 3.2f;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = CreateParticleMat(
                RoomMaterialsDir + "/RainStreakMat.mat",
                "Legacy Shaders/Particles/Alpha Blended",
                "Assets/Game/Resources/UI/dust_soft.png",
                new Color(0.70f, 0.86f, 1.0f, 0.42f));
        }

        #endregion

        #region 4. CC0 写实家具、发光药剂标本瓶与三席桌角小物

        private static void BuildFurnitureAndProps(Transform parent, bool holdCardsOnStart, out Light cabinetCandleLight)
        {
            GameObject propRoot = new GameObject("RoomFurnitureAndProps");
            propRoot.transform.SetParent(parent, false);

            // --- A. 三把围桌复古木椅 + 自适应放大比例的三位落座校园同学（匹配 2.68m 大木桌体量，舒展大气） ---
            const float chairHeight = 1.06f;
            const float chairSeatSurfaceY = FloorY + chairHeight * 0.48f; // 约 -0.311m

            Vector2 chair1Pos = new Vector2(-1.72f, 0.22f);
            Vector2 chair2Pos = new Vector2(0.02f, 1.28f);
            Vector2 chair3Pos = new Vector2(1.72f, 0.22f);

            PlaceModelByHeight(propRoot.transform, "Chair_Seat1_LinQian", "WoodenChair_01",
                targetHeight: chairHeight, bottomY: FloorY, centerXZ: chair1Pos, yawDeg: 96f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

            PlaceModelByHeight(propRoot.transform, "Chair_Seat2_SuYan", "WoodenChair_01",
                targetHeight: chairHeight, bottomY: FloorY, centerXZ: chair2Pos, yawDeg: 176f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

            PlaceModelByHeight(propRoot.transform, "Chair_Seat3_XiaMi", "WoodenChair_01",
                targetHeight: chairHeight, bottomY: FloorY, centerXZ: chair3Pos, yawDeg: -96f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

            BuildSeatedStudents(propRoot.transform, chairSeatSurfaceY, chair1Pos, 96f, chair2Pos, 176f, chair3Pos, -96f, holdCardsOnStart);

            // --- B. 图书档案区（左后 & 左侧靠墙做旧书架 + 古籍堆 + 远角旧课桌椅） ---
            PlaceModelByHeight(propRoot.transform, "Bookshelf_BackLeft", "wooden_bookshelf_worn",
                targetHeight: 2.15f, bottomY: FloorY, centerXZ: new Vector2(-2.00f, 2.20f), yawDeg: 180f,
                tint: new Color(0.74f, 0.66f, 0.58f, 1f), smoothness: 0.20f);

            PlaceModelByHeight(propRoot.transform, "Bookshelf_SideLeft", "wooden_bookshelf_worn",
                targetHeight: 2.12f, bottomY: FloorY, centerXZ: new Vector2(-2.62f, 0.55f), yawDeg: 90f,
                tint: new Color(0.72f, 0.64f, 0.56f, 1f), smoothness: 0.20f);

            // 书架与地板上的精装古籍堆
            PlaceModelByHeight(propRoot.transform, "Encyclopedia_FloorLeft", "book_encyclopedia_set_01",
                targetHeight: 0.28f, bottomY: FloorY, centerXZ: new Vector2(-2.06f, -0.42f), yawDeg: 38f,
                tint: new Color(0.82f, 0.76f, 0.68f, 1f), smoothness: 0.18f);
            PlaceModelByHeight(propRoot.transform, "Encyclopedia_BackFloor", "book_encyclopedia_set_01",
                targetHeight: 0.26f, bottomY: FloorY, centerXZ: new Vector2(-1.35f, 1.92f), yawDeg: 154f,
                tint: new Color(0.80f, 0.74f, 0.66f, 1f), smoothness: 0.18f);

            // 远角旧校舍课桌椅（点题圣莉莉旧校舍）
            PlaceModelByHeight(propRoot.transform, "OldSchoolDesk_LeftCorner", "SchoolDesk_01",
                targetHeight: 0.74f, bottomY: FloorY, centerXZ: new Vector2(-2.45f, -1.08f), yawDeg: 78f,
                tint: new Color(0.70f, 0.64f, 0.58f, 1f), smoothness: 0.22f);
            PlaceModelByHeight(propRoot.transform, "OldSchoolChair_LeftCorner", "SchoolChair_01",
                targetHeight: 0.80f, bottomY: FloorY, centerXZ: new Vector2(-2.12f, -1.36f), yawDeg: 22f,
                tint: new Color(0.70f, 0.64f, 0.58f, 1f), smoothness: 0.22f);

            // --- C. 秘密药剂与哥特档案区（哥特木柜 + 落地摆钟 + 右侧药剂边桌 + 医疗箱 + 药瓶） ---
            var gothicCab = PlaceModelByHeight(propRoot.transform, "GothicArchiveCabinet", "GothicCabinet_01",
                targetHeight: 2.02f, bottomY: FloorY, centerXZ: new Vector2(-0.62f, 2.16f), yawDeg: 180f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.28f);
            float cabinetTopY = gothicCab != null && TryComputeBounds(gothicCab, out Bounds cabBounds) ? cabBounds.max.y : (FloorY + 2.02f);

            PlaceModelByHeight(propRoot.transform, "GrandfatherClock_BackRight", "vintage_grandfather_clock_01",
                targetHeight: 2.28f, bottomY: FloorY, centerXZ: new Vector2(2.30f, 2.12f), yawDeg: 154f,
                tint: new Color(0.80f, 0.72f, 0.64f, 1f), smoothness: 0.34f);

            // 右侧药剂边桌（后撤并靠右摆放，与夏弥木椅留足 55cm 净空，彻底杜绝穿模）
            var sideTable = PlaceModelByHeight(propRoot.transform, "ApothecarySideTable", "side_table_01",
                targetHeight: 0.78f, bottomY: FloorY, centerXZ: new Vector2(2.38f, 0.96f), yawDeg: -90f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.26f);
            float sideTableTopY = sideTable != null && TryComputeBounds(sideTable, out Bounds stBounds) ? stBounds.max.y : (FloorY + 0.78f);

            // 边桌上的旧医疗箱（改按最大外形尺寸 34cm 归一化，杜绝扁盒按高度放大成巨箱穿模！）
            PlaceModelByMaxExtent(propRoot.transform, "ApothecaryMedicalBox", "medical_box",
                targetMaxExtent: 0.34f, bottomY: sideTableTopY, centerXZ: new Vector2(2.34f, 0.80f), eulerDeg: new Vector3(0f, -112f, 0f),
                tint: new Color(0.72f, 0.68f, 0.62f, 1f), smoothness: 0.24f);

            PlaceModelByHeight(propRoot.transform, "ApothecaryBottles_SideTable", "wine_bottles_01",
                targetHeight: 0.26f, bottomY: sideTableTopY, centerXZ: new Vector2(2.42f, 1.14f), yawDeg: -68f,
                tint: new Color(0.46f, 0.62f, 0.48f, 1f), smoothness: 0.72f);

            PlaceModelByHeight(propRoot.transform, "Encyclopedia_SideTableFloor", "book_encyclopedia_set_01",
                targetHeight: 0.24f, bottomY: FloorY, centerXZ: new Vector2(2.32f, 0.96f), yawDeg: -82f,
                tint: new Color(0.82f, 0.76f, 0.68f, 1f), smoothness: 0.18f);

            BuildGlowingApothecaryVials(propRoot.transform, "SideTableSpecimenVials", new Vector3(2.22f, sideTableTopY, 1.02f), scale: 0.95f);
            BuildGlowingApothecaryVials(propRoot.transform, "CabinetTopSpecimenVials", new Vector3(-0.34f, cabinetTopY, 2.12f), scale: 1.15f);
            BuildGlowingApothecaryVials(propRoot.transform, "WindowSillVials", new Vector3(0.42f, WinMinY + 0.06f, RoomMaxZ + 0.01f), scale: 0.92f);

            // --- D. 古铜烛台与第 5 盏室内暖橙点光源（勾勒后景书架/哥特柜/落地钟） ---
            PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles", "brass_candleholders",
                targetHeight: 0.30f, bottomY: cabinetTopY, centerXZ: new Vector2(-0.76f, 2.12f), yawDeg: 170f,
                tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.58f, metallic: 0.65f);

            PlaceModelByHeight(propRoot.transform, "SideTableBrassCandles", "brass_candleholders",
                targetHeight: 0.24f, bottomY: sideTableTopY, centerXZ: new Vector2(2.46f, 0.78f), yawDeg: -75f,
                tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.58f, metallic: 0.65f);

            GameObject candleLightGo = new GameObject("CabinetCandlePointLight");
            candleLightGo.transform.SetParent(propRoot.transform, false);
            candleLightGo.transform.position = new Vector3(-0.62f, cabinetTopY + 0.36f, 1.88f);
            cabinetCandleLight = candleLightGo.AddComponent<Light>();
            cabinetCandleLight.type = LightType.Point;
            cabinetCandleLight.color = new Color(1.0f, 0.64f, 0.30f, 1f);
            cabinetCandleLight.intensity = 1.45f;
            cabinetCandleLight.range = 4.6f;
            cabinetCandleLight.shadows = LightShadows.None;

            // --- E. 墙面古画框与高悬复古吊灯（封面与 Tab 抬头环顾时可见） ---
            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_Right", "fancy_picture_frame_01",
                targetHeight: 0.72f, bottomY: 1.08f, centerXZ: new Vector2(RoomMaxX - 0.05f, 1.05f), yawDeg: -90f,
                tint: new Color(0.84f, 0.78f, 0.68f, 1f), smoothness: 0.32f);

            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_Left", "fancy_picture_frame_01",
                targetHeight: 0.72f, bottomY: 1.08f, centerXZ: new Vector2(RoomMinX + 0.05f, 1.48f), yawDeg: 90f,
                tint: new Color(0.84f, 0.78f, 0.68f, 1f), smoothness: 0.32f);

            PlaceModelByHeight(propRoot.transform, "HangingLanternChandelier", "lantern_chandelier_01",
                targetHeight: 0.86f, bottomY: CeilingY - 0.86f, centerXZ: new Vector2(0.08f, 0.35f), yawDeg: 18f,
                tint: new Color(0.82f, 0.76f, 0.68f, 1f), smoothness: 0.45f, metallic: 0.55f);

            // --- F. 三席桌角微叙事小物（严格避开 12 牌区 >= 24cm，且移除所有 Collider） ---
            BuildSeatTrinkets(propRoot.transform);
        }

        private static void BuildSeatedStudents(
            Transform parent,
            float chairSeatSurfaceY,
            Vector2 chair1Pos, float yaw1,
            Vector2 chair2Pos, float yaw2,
            Vector2 chair3Pos, float yaw3,
            bool holdCardsOnStart)
        {
            GameObject group = new GameObject("SeatedStudents");
            group.transform.SetParent(parent, false);

            // 与 2.68m 大木桌按 1.23x 协调比例放大人物（1.88~1.96m），上身与面容在平视镜头下舒展立体、不被桌面压小
            PlaceSeatedVrmStudent(group.transform, 1, "Student_Seat1_LinQian", "Assets/Game/Characters/Seat1_LinQian", chair1Pos, yaw1, 1.92f, chairSeatSurfaceY, 0.0f, holdCardsOnStart);
            PlaceSeatedVrmStudent(group.transform, 2, "Student_Seat2_SuYan",   "Assets/Game/Characters/Seat2_SuYan",   chair2Pos, yaw2, 1.96f, chairSeatSurfaceY, 2.1f, holdCardsOnStart);
            PlaceSeatedVrmStudent(group.transform, 3, "Student_Seat3_XiaMi",   "Assets/Game/Characters/Seat3_XiaMi",   chair3Pos, yaw3, 1.88f, chairSeatSurfaceY, 4.3f, holdCardsOnStart);
        }

        private static void PlaceSeatedVrmStudent(
            Transform parent,
            int seatId,
            string instanceName,
            string baseAssetPath,
            Vector2 chairCenterXZ,
            float yawDeg,
            float targetStandingHeight,
            float chairSeatSurfaceY,
            float phaseOffset,
            bool holdCardsOnStart)
        {
            string prefabPath = baseAssetPath + ".prefab";
            string vrmPath = baseAssetPath + ".vrm";

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                if (File.Exists(vrmPath))
                {
                    Debug.LogWarning($"[SchoolhouseRoomBuilder] 检测到 {vrmPath} 尚未生成 VRM 预制体，请稍等 UniVRM 完成导入后再点一次「一键装配」（或点击菜单「4. 导入/刷新三席校园角色 VRM」）。");
                }
                return;
            }

            // VRM 0.x 角色默认朝向 +Z，与椅子朝向一致；落坐于椅面中心微靠椅背 2cm，前胸与桌面保持充裕自然净空
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector2 seatXZ = chairCenterXZ - new Vector2(fwd.x, fwd.z) * 0.02f;

            GameObject wrapper = new GameObject(instanceName);
            wrapper.transform.SetParent(parent, false);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = Path.GetFileNameWithoutExtension(baseAssetPath) + "_Avatar";
            inst.transform.SetParent(wrapper.transform, worldPositionStays: false);
            StripAllColliders(inst);

            wrapper.transform.rotation = rot;
            NormalizeModelToHeightAndBottomY(wrapper, targetStandingHeight, FloorY, seatXZ, maxFootprintXZ: 2.2f);

            var controller = wrapper.AddComponent<SeatedStudentController>();
            controller.ConfigureSeat(seatId, chairSeatSurfaceY, phaseOffset, holdCardsOnStart);
        }

        private static void BuildSeatTrinkets(Transform parent)
        {
            GameObject trinketRoot = new GameObject("SeatStoryTrinkets");
            trinketRoot.transform.SetParent(parent, false);

            // 林浅席（左前桌角）：调查记录夹板（平放于桌面外缘）
            PlaceModelByMaxExtent(trinketRoot.transform, "Trinket_Seat1_Clipboard", "clipboard",
                targetMaxExtent: 0.17f, bottomY: 0.002f, centerXZ: new Vector2(-1.14f, -0.64f), eulerDeg: new Vector3(0f, 28f, 0f),
                tint: new Color(0.84f, 0.78f, 0.70f, 1f), smoothness: 0.25f);

            // 苏砚席（顶左桌缘）：复古怀表 + 放大镜
            PlaceModelByMaxExtent(trinketRoot.transform, "Trinket_Seat2_PocketWatch", "vintage_pocket_watch",
                targetMaxExtent: 0.085f, bottomY: 0.002f, centerXZ: new Vector2(-0.76f, 0.73f), eulerDeg: new Vector3(0f, 145f, 0f),
                tint: new Color(0.92f, 0.82f, 0.62f, 1f), smoothness: 0.62f, metallic: 0.70f);

            PlaceModelByMaxExtent(trinketRoot.transform, "Trinket_Seat2_MagnifyingGlass", "magnifying_glass_01",
                targetMaxExtent: 0.15f, bottomY: 0.002f, centerXZ: new Vector2(-0.56f, 0.74f), eulerDeg: new Vector3(90f, -32f, 0f),
                tint: new Color(0.88f, 0.82f, 0.72f, 1f), smoothness: 0.55f, metallic: 0.45f);

            // 夏弥席（右前桌角）：迷你带塞发光防腐小药瓶 + 铜蜡印章座
            BuildGlowingApothecaryVials(trinketRoot.transform, "Trinket_Seat3_MiniVials", new Vector3(1.14f, 0.002f, -0.64f), scale: 0.56f);
        }

        private static void BuildGlowingApothecaryVials(Transform parent, string groupName, Vector3 baseWorldPos, float scale)
        {
            GameObject group = new GameObject(groupName);
            group.transform.SetParent(parent, false);
            group.transform.position = baseWorldPos;

            Material glassMat = CreateTransparentStandardMaterial(
                RoomMaterialsDir + "/ApothecaryGlassMat.mat",
                new Color(0.78f, 0.90f, 0.86f, 0.28f), 0.92f, 0.08f);
            Material corkMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/ApothecaryCorkMat.mat", "Standard",
                new Color(0.48f, 0.34f, 0.20f, 1f), 0.10f, 0.0f);
            Material jadeSerumMat = CreateEmissiveMaterial(
                RoomMaterialsDir + "/SerumJadeGlowMat.mat",
                new Color(0.11f, 0.34f, 0.24f, 1f),
                new Color(0.08f, 0.30f, 0.20f, 1f), 0.70f);
            Material crimsonSerumMat = CreateEmissiveMaterial(
                RoomMaterialsDir + "/SerumCrimsonGlowMat.mat",
                new Color(0.38f, 0.08f, 0.09f, 1f),
                new Color(0.32f, 0.06f, 0.07f, 1f), 0.65f);
            Material amberSerumMat = CreateEmissiveMaterial(
                RoomMaterialsDir + "/SerumAmberGlowMat.mat",
                new Color(0.42f, 0.27f, 0.08f, 1f),
                new Color(0.34f, 0.20f, 0.06f, 1f), 0.65f);

            CreateSingleVial(group.transform, "Vial_Jade", new Vector3(0f, 0f, 0f), 0.028f * scale, 0.135f * scale, glassMat, jadeSerumMat, corkMat);
            CreateSingleVial(group.transform, "Vial_Crimson", new Vector3(0.068f * scale, 0f, -0.026f * scale), 0.023f * scale, 0.105f * scale, glassMat, crimsonSerumMat, corkMat);
            CreateSingleVial(group.transform, "Vial_Amber", new Vector3(-0.056f * scale, 0f, 0.036f * scale), 0.021f * scale, 0.090f * scale, glassMat, amberSerumMat, corkMat);
        }

        private static void CreateSingleVial(Transform parent, string name, Vector3 localOffset, float radius, float height, Material glassMat, Material liquidMat, Material corkMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localOffset;

            // 玻璃外管（Unity Cylinder 默认高 2m、直径 1m）
            GameObject outer = CreateNoColliderPrimitive(PrimitiveType.Cylinder, "GlassBody", root.transform);
            outer.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            outer.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var outerMr = outer.GetComponent<MeshRenderer>();
            outerMr.sharedMaterial = glassMat;
            outerMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 发光药液内芯
            float liqH = height * 0.62f;
            GameObject liq = CreateNoColliderPrimitive(PrimitiveType.Cylinder, "SerumCore", root.transform);
            liq.transform.localPosition = new Vector3(0f, liqH * 0.5f + height * 0.05f, 0f);
            liq.transform.localScale = new Vector3(radius * 1.56f, liqH * 0.5f, radius * 1.56f);
            var liqMr = liq.GetComponent<MeshRenderer>();
            liqMr.sharedMaterial = liquidMat;
            liqMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 软木瓶塞
            float corkH = height * 0.16f;
            GameObject cork = CreateNoColliderPrimitive(PrimitiveType.Cylinder, "Cork", root.transform);
            cork.transform.localPosition = new Vector3(0f, height + corkH * 0.35f, 0f);
            cork.transform.localScale = new Vector3(radius * 1.38f, corkH * 0.5f, radius * 1.38f);
            cork.GetComponent<MeshRenderer>().sharedMaterial = corkMat;
        }

        #endregion

        #region 5. 室内空气微尘

        private static void BuildFloatingDustParticles(Transform parent)
        {
            GameObject dustGo = new GameObject("FloatingDustParticles");
            dustGo.transform.SetParent(parent, false);
            dustGo.transform.position = new Vector3(0.25f, 0.72f, 0.55f);

            var ps = dustGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 8.0f;
            main.startSpeed = 0.024f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.030f);
            main.startColor = new Color(0.94f, 0.89f, 0.78f, 0.42f);
            main.maxParticles = 65;

            var emission = ps.emission;
            emission.rateOverTime = 8f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.4f, 1.55f, 2.8f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.92f, 0.86f), 0f), new GradientColorKey(new Color(0.84f, 0.90f, 1.0f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = dustGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CreateParticleMat(
                MaterialsDir + "/DustMoteMat.mat",
                "Legacy Shaders/Particles/Alpha Blended",
                "Assets/Game/Resources/UI/dust_soft.png",
                new Color(0.95f, 0.90f, 0.78f, 0.42f));
        }

        #endregion

        #region 模型加载、智能多材质匹配与几何工具

        private static GameObject PlaceModelByHeight(
            Transform parent,
            string instanceName,
            string slug,
            float targetHeight,
            float bottomY,
            Vector2 centerXZ,
            float yawDeg,
            Color tint,
            float smoothness = 0.28f,
            float metallic = 0.05f)
        {
            GameObject fbx = LoadModelFbx(slug);
            if (fbx == null)
            {
                Debug.LogWarning($"[SchoolhouseRoomBuilder] 未找到 CC0 模型：{slug}，跳过摆放 {instanceName}");
                return null;
            }

            // 关键：用独立空父节点包裹 FBX 实例，完整保留单网格 FBX 根节点自带的 Blender(-90° X) 与 100x 导入变换，
            // 严禁直接覆写 inst.transform.rotation（否则单网格书架/椅子会横倒在地并按厚度放大 7 倍吞没全屋！）
            GameObject wrapper = new GameObject(instanceName);
            wrapper.transform.SetParent(parent, false);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = slug + "_Mesh";
            inst.transform.SetParent(wrapper.transform, worldPositionStays: false);
            StripAllColliders(inst);
            ApplySmartModelMaterials(inst, slug, tint, smoothness, metallic);

            wrapper.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            NormalizeModelToHeightAndBottomY(wrapper, targetHeight, bottomY, centerXZ, maxFootprintXZ: 2.35f);
            return wrapper;
        }

        private static GameObject PlaceModelByMaxExtent(
            Transform parent,
            string instanceName,
            string slug,
            float targetMaxExtent,
            float bottomY,
            Vector2 centerXZ,
            Vector3 eulerDeg,
            Color tint,
            float smoothness = 0.30f,
            float metallic = 0.08f)
        {
            GameObject fbx = LoadModelFbx(slug);
            if (fbx == null)
            {
                Debug.LogWarning($"[SchoolhouseRoomBuilder] 未找到 CC0 小物模型：{slug}，跳过摆放 {instanceName}");
                return null;
            }

            GameObject wrapper = new GameObject(instanceName);
            wrapper.transform.SetParent(parent, false);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = slug + "_Mesh";
            inst.transform.SetParent(wrapper.transform, worldPositionStays: false);
            StripAllColliders(inst);
            ApplySmartModelMaterials(inst, slug, tint, smoothness, metallic);

            wrapper.transform.rotation = Quaternion.Euler(eulerDeg);

            if (TryComputeBounds(wrapper, out Bounds b))
            {
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 0.0001f)
                {
                    wrapper.transform.localScale *= (targetMaxExtent / maxDim);
                    TryComputeBounds(wrapper, out b);
                    Vector3 shift = new Vector3(centerXZ.x - b.center.x, bottomY - b.min.y, centerXZ.y - b.center.z);
                    wrapper.transform.position += shift;
                }
            }
            return wrapper;
        }

        private static GameObject LoadModelFbx(string slug)
        {
            string folder = $"{ModelsDir}/{slug}";
            string exact = $"{folder}/{slug}_1k.fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(exact);
            if (fbx != null) return fbx;

            if (!Directory.Exists(folder)) return null;
            string[] files = Directory.GetFiles(folder, "*.fbx", SearchOption.TopDirectoryOnly);
            if (files.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<GameObject>(files[0].Replace('\\', '/'));
        }

        /// <summary>
        /// 针对 Poly Haven 多材质子网格（如烛台火焰/蜡身/铜座、古籍封面/纸页、画框/画布、吊灯/玻璃）
        /// 智能分配对应贴图与光学材质，避免一刀切覆盖造成“单色泥塑感”。
        /// </summary>
        private static void ApplySmartModelMaterials(GameObject go, string slug, Color baseTint, float smoothness, float metallic)
        {
            string texDir = $"{ModelsDir}/{slug}/textures";
            string[] allTexFiles = Directory.Exists(texDir) ? Directory.GetFiles(texDir) : Array.Empty<string>();

            Material primaryMat = BuildOrLoadModelSlotMaterial(slug, "Primary", allTexFiles, null, baseTint, smoothness, metallic);
            Material glassMat = null;
            Material flameMat = null;

            var renderers = go.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                var origMats = r.sharedMaterials;
                var nextMats = new Material[origMats.Length];
                for (int i = 0; i < origMats.Length; i++)
                {
                    string matName = origMats[i] != null ? origMats[i].name.ToLowerInvariant() : string.Empty;

                    if (matName.Contains("glass"))
                    {
                        if (glassMat == null)
                        {
                            glassMat = CreateTransparentStandardMaterial(
                                $"{RoomMaterialsDir}/Model_{slug}_Glass.mat",
                                new Color(0.68f, 0.80f, 0.78f, 0.26f), 0.90f, 0.10f);
                        }
                        nextMats[i] = glassMat;
                    }
                    else if (matName.Contains("flame"))
                    {
                        if (flameMat == null)
                        {
                            flameMat = CreateEmissiveMaterial(
                                $"{RoomMaterialsDir}/Model_{slug}_Flame.mat",
                                new Color(1.0f, 0.78f, 0.34f, 1f),
                                new Color(1.0f, 0.64f, 0.22f, 1f) * 2.4f, 0.2f);
                        }
                        nextMats[i] = flameMat;
                    }
                    else if (matName.Contains("candle"))
                    {
                        nextMats[i] = BuildOrLoadModelSlotMaterial(slug, "Candle", allTexFiles, "candle", new Color(0.95f, 0.90f, 0.78f, 1f), 0.22f, 0.0f);
                    }
                    else if (matName.Contains("paper") || matName.Contains("page"))
                    {
                        nextMats[i] = BuildOrLoadModelSlotMaterial(slug, "Paper", allTexFiles, "paper", new Color(0.86f, 0.80f, 0.68f, 1f), 0.10f, 0.0f);
                    }
                    else if (matName.Contains("canvas") || matName.Contains("paint"))
                    {
                        nextMats[i] = BuildOrLoadModelSlotMaterial(slug, "Canvas", allTexFiles, "canvas", new Color(0.68f, 0.64f, 0.58f, 1f), 0.14f, 0.0f);
                    }
                    else if (matName.Contains("label"))
                    {
                        nextMats[i] = BuildOrLoadModelSlotMaterial(slug, "Label", allTexFiles, "label", new Color(0.82f, 0.76f, 0.66f, 1f), 0.16f, 0.0f);
                    }
                    else
                    {
                        nextMats[i] = primaryMat;
                    }
                }
                r.sharedMaterials = nextMats;
            }
        }

        private static Material BuildOrLoadModelSlotMaterial(
            string slug,
            string slotTag,
            string[] texFiles,
            string keyword,
            Color tint,
            float smoothness,
            float metallic)
        {
            string matPath = $"{RoomMaterialsDir}/PH_{slug}_{slotTag}.mat";
            string diffPath = FindTextureByTokens(texFiles, "_diff_", keyword);
            string norPath = FindTextureByTokens(texFiles, "_nor_gl_", keyword);

            if (string.IsNullOrEmpty(diffPath) && !string.IsNullOrEmpty(keyword))
            {
                diffPath = FindTextureByTokens(texFiles, "_diff_", null);
            }
            if (string.IsNullOrEmpty(norPath) && !string.IsNullOrEmpty(keyword))
            {
                norPath = FindTextureByTokens(texFiles, "_nor_gl_", null);
            }

            return CreatePbrMaterial(matPath, diffPath, norPath, tint, smoothness, metallic);
        }

        private static string FindTextureByTokens(string[] files, string channelToken, string subKeyword)
        {
            string fallback = null;
            foreach (string raw in files)
            {
                if (raw.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string norm = raw.Replace('\\', '/');
                string lower = Path.GetFileName(norm).ToLowerInvariant();
                if (!lower.Contains(channelToken)) continue;

                if (!string.IsNullOrEmpty(subKeyword))
                {
                    if (lower.Contains(subKeyword)) return norm;
                }
                else
                {
                    // 优先选择不含 canvas/paper/flame/glass/label/candle 的主贴图
                    if (!lower.Contains("canvas") && !lower.Contains("paper") && !lower.Contains("flame")
                        && !lower.Contains("glass") && !lower.Contains("label") && !lower.Contains("candle"))
                    {
                        return norm;
                    }
                    if (fallback == null) fallback = norm;
                }
            }
            return fallback;
        }

        private static GameObject CreateNoColliderPrimitive(PrimitiveType type, string name, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = CreateNoColliderPrimitive(PrimitiveType.Cube, name, parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void StripAllColliders(GameObject go)
        {
            var cols = go.GetComponentsInChildren<Collider>(includeInactive: true);
            for (int i = 0; i < cols.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(cols[i]);
            }
        }

        private static void NormalizeModelToTargetWidthAndTopY(GameObject go, float targetWidthX, float targetTopY, Vector2 centerXZ)
        {
            if (!TryComputeBounds(go, out Bounds b) || b.size.x <= 0.0001f) return;
            float scaleFactor = targetWidthX / b.size.x;
            go.transform.localScale *= scaleFactor;

            TryComputeBounds(go, out b);
            Vector3 shift = new Vector3(centerXZ.x - b.center.x, targetTopY - b.max.y, centerXZ.y - b.center.z);
            go.transform.position += shift;
        }

        private static void NormalizeModelToHeightAndBottomY(GameObject go, float targetHeightY, float targetBottomY, Vector2 centerXZ, float maxFootprintXZ = 0f)
        {
            if (!TryComputeBounds(go, out Bounds b) || b.size.y <= 0.0001f) return;
            float scaleFactor = targetHeightY / b.size.y;
            if (maxFootprintXZ > 0f)
            {
                float maxXZ = Mathf.Max(b.size.x, b.size.z);
                if (maxXZ * scaleFactor > maxFootprintXZ && maxXZ > 0.0001f)
                {
                    scaleFactor = maxFootprintXZ / maxXZ;
                }
            }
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

        private static Material CreatePbrMaterial(
            string matPath,
            string diffPath,
            string normalPath,
            Color tint,
            float smoothness,
            float metallic,
            Vector2? tiling = null)
        {
            Material mat = CreateOrLoadMaterial(matPath, "Standard", tint, smoothness, metallic);
            if (!string.IsNullOrEmpty(diffPath))
            {
                Texture2D diff = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
                if (diff != null) mat.mainTexture = diff;
            }
            if (!string.IsNullOrEmpty(normalPath))
            {
                Texture2D nor = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (nor != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", nor);
                    mat.SetFloat("_BumpScale", 0.72f);
                }
            }
            if (tiling.HasValue)
            {
                mat.mainTextureScale = tiling.Value;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTransparentStandardMaterial(string matPath, Color color, float smoothness, float metallic)
        {
            Material mat = CreateOrLoadMaterial(matPath, "Standard", color, smoothness, metallic);
            mat.SetFloat("_Mode", 2f); // Fade
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveMaterial(string matPath, Color baseColor, Color emissionColor, float smoothness)
        {
            Material mat = CreateOrLoadMaterial(matPath, "Standard", baseColor, smoothness, 0.05f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateParticleMat(string matPath, string shaderName, string texPath, Color tint)
        {
            Shader shader = Shader.Find(shaderName) ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Standard Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }

            if (!string.IsNullOrEmpty(texPath))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex != null) mat.mainTexture = tex;
            }
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrLoadMaterial(string path, string shaderName, Color color, float glossiness, float metallic)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName) ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.color = color;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", glossiness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        #endregion
    }
}
