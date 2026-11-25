using System;
using System.Collections.Generic;
using System.IO;
using ColdHer.Presentation;
using UnityEditor;
using UnityEngine;

namespace ColdHer.Editor
{
    public enum SchoolhouseRoomTheme
    {
        Study4P = 0,
        Infirmary3P = 1,
        Library5P = 2,
        CouncilHall6P = 3
    }

    /// <summary>
    /// 深夜旧校舍室内实景模块化装配器（支持 4 人深夜自习室 / 3 人保健暗室 / 5 人钟楼图书室 / 6 人学生会档案厅）。
    /// 负责四墙围合建筑硬装、定制正多边形胡桃木牌桌、真镂空木格月光高窗、窗外细雨与摇曳树影、
    /// Poly Haven CC0 写实家具/小物归一化布位、发光药剂标本瓶与多灯三色温氛围。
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
        private const float RoomMinX = -3.40f;
        private const float RoomMaxX = 3.40f;
        private const float RoomMinZ = -3.40f;
        private const float RoomMaxZ = 3.40f;

        // 后墙偏右高大木格月光窗开洞区间
        private const float WinMinX = 0.25f;
        private const float WinMaxX = 1.85f;
        private const float WinMinY = 0.12f;
        private const float WinMaxY = 2.38f;

        public static RoomAtmosphereBindings BuildRoom(bool includePreservationMat, bool holdCardsOnStart = false, bool includeSeatedStudents = true)
        {
            return BuildRoomForTheme(SchoolhouseRoomTheme.Study4P, includePreservationMat, holdCardsOnStart, includeSeatedStudents);
        }

        public static RoomAtmosphereBindings BuildRoomForTheme(
            SchoolhouseRoomTheme theme,
            bool includePreservationMat,
            bool holdCardsOnStart = false,
            bool includeSeatedStudents = true)
        {
            if (theme != SchoolhouseRoomTheme.Study4P)
            {
                return BuildMultiPlayerThemedRoom(theme, includePreservationMat, holdCardsOnStart, includeSeatedStudents);
            }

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
            BuildFurnitureAndProps(envRoot.transform, holdCardsOnStart, includeSeatedStudents, out bindings.CabinetCandleLight);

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

        #region 1. 中心正方复古牌桌与核心桌灯

        private static void BuildCenterTableAndHeroLamps(
            Transform parent,
            bool includePreservationMat,
            out Light deskLampLight,
            out Light oilLampLight)
        {
            BuildVictorianSquareCardTable(parent);

            // 中央“沉睡的她”调和阵垫（居于桌心 (0,0)）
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
                matQuad.transform.position = new Vector3(0f, 0.004f, 0f);
                matQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                matQuad.transform.localScale = new Vector3(0.42f, 0.60f, 1f);
                matQuad.GetComponent<MeshRenderer>().sharedMaterial = presMat;
            }

            // 复古折臂台灯（西北桌角内衬区，稳落于桌布之上且避开四面所有牌区）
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
                NormalizeModelToHeightAndBottomY(lamp, targetHeightY: 0.54f, targetBottomY: 0.0f, centerXZ: new Vector2(-0.88f, 0.88f));
            }

            // 台灯主暖光
            GameObject lampLightGo = new GameObject("DeskLampSpotLight");
            lampLightGo.transform.SetParent(parent, false);
            lampLightGo.transform.position = new Vector3(-0.76f, 1.08f, 0.76f);
            lampLightGo.transform.LookAt(Vector3.zero);
            deskLampLight = lampLightGo.AddComponent<Light>();
            deskLampLight.type = LightType.Spot;
            deskLampLight.color = new Color(1.0f, 0.80f, 0.56f, 1f);
            deskLampLight.intensity = 2.35f;
            deskLampLight.range = 8.5f;
            deskLampLight.spotAngle = 122f;
            deskLampLight.shadows = LightShadows.Soft;
            deskLampLight.shadowStrength = 0.72f;

            // 中央吊灯均匀暖白主补光（四面方位落座时皆可清晰柔和照亮前排手牌与同桌面部）
            GameObject centerFillGo = new GameObject("TableCenterWarmLight");
            centerFillGo.transform.SetParent(parent, false);
            centerFillGo.transform.position = new Vector3(0f, 1.38f, 0f);
            var centerFill = centerFillGo.AddComponent<Light>();
            centerFill.type = LightType.Point;
            centerFill.color = new Color(1.0f, 0.88f, 0.74f, 1f);
            centerFill.intensity = 1.15f;
            centerFill.range = 5.4f;
            centerFill.shadows = LightShadows.None;

            // 复古油灯（东北桌角内衬区）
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
                NormalizeModelToHeightAndBottomY(oil, targetHeightY: 0.34f, targetBottomY: 0.0f, centerXZ: new Vector2(0.88f, 0.88f));
            }

            GameObject oilLightGo = new GameObject("OilLampPointLight");
            oilLightGo.transform.SetParent(parent, false);
            oilLightGo.transform.position = new Vector3(0.86f, 0.36f, 0.86f);
            oilLampLight = oilLightGo.AddComponent<Light>();
            oilLampLight.type = LightType.Point;
            oilLampLight.color = new Color(1.0f, 0.62f, 0.28f, 1f);
            oilLampLight.intensity = 1.55f;
            oilLampLight.range = 4.2f;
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

        /// <summary>
        /// 定制维多利亚旧校舍胡桃木正方牌桌（2.26m × 2.26m 外框，2.02m × 2.02m 嵌入式暗纹提花桌布，
        /// 带黄铜镶边、四角雕花护角、四面围板抽屉拉手、车旋方锥桌腿与底层对角 X 型拉撑）。
        /// 所有桌面布料与木框严丝合缝贴合，四面 90° 完全对称。
        /// </summary>
        private static void BuildVictorianSquareCardTable(Transform parent)
        {
            GameObject tableRoot = new GameObject("SquareCardTable_Victorian");
            tableRoot.transform.SetParent(parent, false);

            Material walnutTopMat = CreatePbrMaterial(
                RoomMaterialsDir + "/SquareTable_WalnutTop.mat",
                ModelsDir + "/wooden_table_02/textures/wooden_table_02_diff_1k.jpg",
                ModelsDir + "/wooden_table_02/textures/wooden_table_02_nor_gl_1k.exr",
                new Color(0.68f, 0.56f, 0.46f, 1f), 0.30f, 0.04f, new Vector2(1.6f, 1.6f));

            Material walnutDarkMat = CreatePbrMaterial(
                RoomMaterialsDir + "/SquareTable_WalnutDark.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                new Color(0.48f, 0.38f, 0.31f, 1f), 0.24f, 0.04f, new Vector2(1.4f, 1.4f));

            Material brassMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/SquareTable_AntiqueBrass.mat", "Standard",
                new Color(0.66f, 0.52f, 0.27f, 1f), 0.68f, 0.78f);

            Material clothMat = CreatePbrMaterial(
                MaterialsDir + "/TableFeltMat.mat",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_diff_1k.jpg",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_nor_gl_1k.jpg",
                new Color(0.18f, 0.21f, 0.20f, 1f), 0.12f, 0.01f, new Vector2(3.2f, 3.2f));

            const float outerSize = 2.26f;      // 桌面外框宽深（±1.13m）
            const float feltSize = 2.02f;       // 内嵌牌布宽深（±1.01m）
            const float rimWidth = (outerSize - feltSize) * 0.5f; // 0.12m 宽实木围边
            const float rimCenter = (outerSize + feltSize) * 0.25f; // 1.07m

            // 1. 实木桌面承重底板（完整托住整块牌布与四面木框，绝无悬空）
            CreateBox("TableTopCoreSlab", tableRoot.transform,
                new Vector3(0f, -0.032f, 0f),
                new Vector3(outerSize - 0.04f, 0.056f, outerSize - 0.04f), walnutDarkMat);

            // 2. 下层阶梯收口线脚（增加桌缘厚重感与倒角阴影）
            CreateBox("TableTopLowerLip", tableRoot.transform,
                new Vector3(0f, -0.064f, 0f),
                new Vector3(outerSize - 0.09f, 0.020f, outerSize - 0.09f), walnutDarkMat);

            // 3. 四面实木围框（略高于牌布 4mm 形成内嵌边框，四面 90° 对称）
            CreateBox("RimRail_North", tableRoot.transform,
                new Vector3(0f, -0.020f, rimCenter),
                new Vector3(outerSize, 0.048f, rimWidth), walnutTopMat);
            CreateBox("RimRail_South", tableRoot.transform,
                new Vector3(0f, -0.020f, -rimCenter),
                new Vector3(outerSize, 0.048f, rimWidth), walnutTopMat);
            CreateBox("RimRail_East", tableRoot.transform,
                new Vector3(rimCenter, -0.020f, 0f),
                new Vector3(rimWidth, 0.048f, feltSize), walnutTopMat);
            CreateBox("RimRail_West", tableRoot.transform,
                new Vector3(-rimCenter, -0.020f, 0f),
                new Vector3(rimWidth, 0.048f, feltSize), walnutTopMat);

            // 4. 嵌入式暗纹提花牌布（顶面精确齐平 y = 0.000f，严密镶嵌在木框内）
            GameObject tabletopPad = CreateNoColliderPrimitive(PrimitiveType.Cube, "TableSurfacePad", tableRoot.transform);
            tabletopPad.transform.position = new Vector3(0f, -0.003f, 0f);
            tabletopPad.transform.localScale = new Vector3(feltSize, 0.006f, feltSize);
            tabletopPad.GetComponent<MeshRenderer>().sharedMaterial = clothMat;

            // 5. 四周黄铜细镶线（紧贴牌布与胡桃木围框交界）与四角黄铜护角片
            const float inlayR = feltSize * 0.5f + 0.005f;
            const float inlayLen = feltSize + 0.020f;
            CreateBox("BrassInlay_N", tableRoot.transform, new Vector3(0f, 0.0042f,  inlayR), new Vector3(inlayLen, 0.003f, 0.010f), brassMat);
            CreateBox("BrassInlay_S", tableRoot.transform, new Vector3(0f, 0.0042f, -inlayR), new Vector3(inlayLen, 0.003f, 0.010f), brassMat);
            CreateBox("BrassInlay_E", tableRoot.transform, new Vector3( inlayR, 0.0042f, 0f), new Vector3(0.010f, 0.003f, inlayLen), brassMat);
            CreateBox("BrassInlay_W", tableRoot.transform, new Vector3(-inlayR, 0.0042f, 0f), new Vector3(0.010f, 0.003f, inlayLen), brassMat);

            float[] cornerSigns = { -1f, 1f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    float sx = cornerSigns[ix];
                    float sz = cornerSigns[iz];
                    CreateBox($"BrassCornerCap_{ix}_{iz}", tableRoot.transform,
                        new Vector3(sx * rimCenter, 0.0044f, sz * rimCenter),
                        new Vector3(0.088f, 0.0032f, 0.088f), brassMat);
                    CreateBox($"BrassCornerEdgeX_{ix}_{iz}", tableRoot.transform,
                        new Vector3(sx * (outerSize * 0.5f + 0.001f), -0.020f, sz * (outerSize * 0.5f - 0.044f)),
                        new Vector3(0.006f, 0.048f, 0.088f), brassMat);
                    CreateBox($"BrassCornerEdgeZ_{ix}_{iz}", tableRoot.transform,
                        new Vector3(sx * (outerSize * 0.5f - 0.044f), -0.020f, sz * (outerSize * 0.5f + 0.001f)),
                        new Vector3(0.088f, 0.048f, 0.006f), brassMat);
                }
            }

            // 6. 四面实木围板（保留膝盖净空至 y = -0.188f）+ 雕花饰板与中央黄铜抽屉拉手
            const float apronR = 0.965f;
            const float apronLen = 1.97f;
            const float apronH = 0.118f;
            const float apronY = -0.070f - apronH * 0.5f; // -0.129f, 底缘 -0.188f

            for (int side = 0; side < 4; side++)
            {
                Quaternion rot = Quaternion.Euler(0f, side * 90f, 0f);
                GameObject apronAnchor = new GameObject($"TableApron_Side{side}");
                apronAnchor.transform.SetParent(tableRoot.transform, false);
                apronAnchor.transform.rotation = rot;

                var skirt = CreateBox("Skirt", apronAnchor.transform, Vector3.zero, new Vector3(apronLen, apronH, 0.046f), walnutDarkMat);
                skirt.transform.localPosition = new Vector3(0f, apronY, -apronR);
                skirt.transform.localRotation = Quaternion.identity;

                var trim = CreateBox("InsetPanel", apronAnchor.transform, Vector3.zero, new Vector3(1.48f, 0.068f, 0.016f), walnutTopMat);
                trim.transform.localPosition = new Vector3(0f, apronY, -apronR - 0.026f);
                trim.transform.localRotation = Quaternion.identity;

                var plate = CreateBox("DrawerPullPlate", apronAnchor.transform, Vector3.zero, new Vector3(0.11f, 0.032f, 0.010f), brassMat);
                plate.transform.localPosition = new Vector3(0f, apronY, -apronR - 0.036f);
                plate.transform.localRotation = Quaternion.identity;

                var knob = CreateBox("DrawerKnob", apronAnchor.transform, Vector3.zero, new Vector3(0.036f, 0.022f, 0.022f), brassMat);
                knob.transform.localPosition = new Vector3(0f, apronY, -apronR - 0.048f);
                knob.transform.localRotation = Quaternion.identity;
            }

            // 7. 四根对称方锥实木桌腿（坐标 (±0.965, ±0.965)，完全避开四把座椅，稳落 FloorY = -0.82f）
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    float lx = cornerSigns[ix] * apronR;
                    float lz = cornerSigns[iz] * apronR;
                    GameObject leg = new GameObject($"TableLeg_{ix}_{iz}");
                    leg.transform.SetParent(tableRoot.transform, false);
                    leg.transform.position = new Vector3(lx, 0f, lz);

                    CreateBox("LegCapital", leg.transform, new Vector3(lx, -0.130f, lz), new Vector3(0.118f, 0.140f, 0.118f), walnutTopMat);
                    CreateBox("LegUpperCollar", leg.transform, new Vector3(lx, -0.214f, lz), new Vector3(0.128f, 0.028f, 0.128f), walnutDarkMat);
                    CreateBox("LegShaft", leg.transform, new Vector3(lx, -0.452f, lz), new Vector3(0.094f, 0.448f, 0.094f), walnutTopMat);
                    CreateBox("LegLowerCollar", leg.transform, new Vector3(lx, -0.688f, lz), new Vector3(0.106f, 0.024f, 0.106f), walnutDarkMat);
                    CreateBox("LegFoot", leg.transform, new Vector3(lx, -0.742f, lz), new Vector3(0.078f, 0.084f, 0.078f), walnutTopMat);
                    CreateBox("LegBrassFerrule", leg.transform, new Vector3(lx, FloorY + 0.022f, lz), new Vector3(0.084f, 0.044f, 0.084f), brassMat);
                }
            }

            // 8. 底层对角 X 型实木拉撑与中心雕花枢纽（沿 45° 对角线走位，完全不碰四位角色的腿脚）
            const float stretcherY = -0.645f;
            float diagLen = apronR * 2f * 1.4142f - 0.08f;
            for (int d = 0; d < 2; d++)
            {
                GameObject bar = CreateNoColliderPrimitive(PrimitiveType.Cube, $"CrossStretcher_{d}", tableRoot.transform);
                bar.transform.position = new Vector3(0f, stretcherY, 0f);
                bar.transform.rotation = Quaternion.Euler(0f, d == 0 ? 45f : -45f, 0f);
                bar.transform.localScale = new Vector3(0.056f, 0.046f, diagLen);
                bar.GetComponent<MeshRenderer>().sharedMaterial = walnutDarkMat;
            }
            CreateBox("StretcherCenterHub", tableRoot.transform, new Vector3(0f, stretcherY + 0.010f, 0f), new Vector3(0.22f, 0.084f, 0.22f), walnutTopMat);
            CreateBox("StretcherHubFinial", tableRoot.transform, new Vector3(0f, stretcherY + 0.068f, 0f), new Vector3(0.09f, 0.042f, 0.09f), brassMat);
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

            // 2. 桌下正方形暗红古董提花地毯 + 暗金滚边（四向对称围合四把木椅）
            CreateBox("AntiqueRugBase", archRoot.transform,
                new Vector3(0f, FloorY + 0.004f, 0f),
                new Vector3(3.96f, 0.008f, 3.96f),
                rugTrimMat);
            CreateBox("AntiqueRugCenter", archRoot.transform,
                new Vector3(0f, FloorY + 0.007f, 0f),
                new Vector3(3.78f, 0.008f, 3.78f),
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

            // 5. 南墙（完整护墙板 + 上部复古灰蓝抹灰 + 腰线 + 踢脚线 + 双开旧校舍长廊木门）与天花板
            float frontZ = RoomMinZ - wallT * 0.5f;
            CreateBox("FrontWall_Wainscot", archRoot.transform,
                new Vector3(midX, FloorY + wainscotH * 0.5f, frontZ),
                new Vector3(roomW + 0.4f, wainscotH, wallT), wainscotMat);
            CreateBox("FrontWall_Upper", archRoot.transform,
                new Vector3(midX, wainscotTopY + upperH * 0.5f, frontZ),
                new Vector3(roomW + 0.4f, upperH, wallT), upperWallMat);
            CreateBox("FrontChairRail", archRoot.transform,
                new Vector3(midX, wainscotTopY, RoomMinZ + 0.025f),
                new Vector3(roomW, 0.065f, 0.055f), trimWoodMat);
            CreateBox("FrontBaseboard", archRoot.transform,
                new Vector3(midX, FloorY + 0.075f, RoomMinZ + 0.02f),
                new Vector3(roomW, 0.15f, 0.045f), trimWoodMat);

            BuildSouthHallwayDoor(archRoot.transform, trimWoodMat, wainscotMat);

            CreateBox("RoomCeiling", archRoot.transform,
                new Vector3(midX, CeilingY + 0.06f, midZ),
                new Vector3(roomW + 0.6f, 0.12f, roomD + 0.6f), ceilingMat);

            // 6. 四面均衡旧校舍木立柱、顶棚横梁与四墙顶角阴角线（360° 任一朝向皆具厚重老建筑纵深）
            float fullH = CeilingY - FloorY;
            float pilasterY = (FloorY + CeilingY) * 0.5f;
            Vector3[] pilasterPositions =
            {
                new Vector3(RoomMinX + 0.08f, pilasterY, RoomMaxZ - 0.08f),
                new Vector3(RoomMaxX - 0.08f, pilasterY, RoomMaxZ - 0.08f),
                new Vector3(RoomMinX + 0.08f, pilasterY, RoomMinZ + 0.08f),
                new Vector3(RoomMaxX - 0.08f, pilasterY, RoomMinZ + 0.08f),
                new Vector3(-1.35f, pilasterY, RoomMaxZ - 0.05f),
                new Vector3(-1.18f, pilasterY, RoomMinZ + 0.05f),
                new Vector3( 1.18f, pilasterY, RoomMinZ + 0.05f),
                new Vector3(RoomMinX + 0.06f, pilasterY, 0.0f),
                new Vector3(RoomMaxX - 0.06f, pilasterY, 0.0f),
            };
            for (int i = 0; i < pilasterPositions.Length; i++)
            {
                CreateBox($"TimberPilaster_{i}", archRoot.transform,
                    pilasterPositions[i], new Vector3(0.15f, fullH, 0.15f), trimWoodMat);
            }

            float[] beamZs = { -2.05f, -0.68f, 0.68f, 2.05f };
            for (int i = 0; i < beamZs.Length; i++)
            {
                CreateBox($"CeilingBeam_{i}", archRoot.transform,
                    new Vector3(midX, CeilingY - 0.11f, beamZs[i]),
                    new Vector3(roomW, 0.22f, 0.18f), trimWoodMat);
            }
            // 四墙顶角阴角线
            CreateBox("CrownMolding_North", archRoot.transform,
                new Vector3(midX, CeilingY - 0.06f, RoomMaxZ - 0.06f),
                new Vector3(roomW, 0.12f, 0.12f), trimWoodMat);
            CreateBox("CrownMolding_South", archRoot.transform,
                new Vector3(midX, CeilingY - 0.06f, RoomMinZ + 0.06f),
                new Vector3(roomW, 0.12f, 0.12f), trimWoodMat);
            CreateBox("CrownMolding_West", archRoot.transform,
                new Vector3(RoomMinX + 0.06f, CeilingY - 0.06f, midZ),
                new Vector3(0.12f, 0.12f, roomD), trimWoodMat);
            CreateBox("CrownMolding_East", archRoot.transform,
                new Vector3(RoomMaxX - 0.06f, CeilingY - 0.06f, midZ),
                new Vector3(0.12f, 0.12f, roomD), trimWoodMat);
        }

        /// <summary>
        /// 南墙中央双开旧校舍长廊木门（带立框、门扇镶板、做旧黄铜拉手与顶部亮窗格栅），北席视角正对南墙时空间感饱满真实。
        /// </summary>
        private static void BuildSouthHallwayDoor(Transform parent, Material trimWoodMat, Material panelWoodMat)
        {
            GameObject doorRoot = new GameObject("SouthHallwayDoor");
            doorRoot.transform.SetParent(parent, false);

            Material brassMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/DoorBrassHardware.mat", "Standard",
                new Color(0.76f, 0.62f, 0.34f, 1f), 0.72f, 0.85f);
            Material transomGlassMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/DoorTransomGlass.mat", "Standard",
                new Color(0.18f, 0.24f, 0.32f, 1f), 0.78f, 0.12f);

            const float doorW = 1.38f;
            const float doorH = 2.18f;
            const float transomH = 0.42f;
            float zWall = RoomMinZ + 0.03f;

            // 外门套与门楣
            CreateBox("DoorJamb_L", doorRoot.transform,
                new Vector3(-doorW * 0.5f - 0.05f, FloorY + (doorH + transomH) * 0.5f, zWall + 0.02f),
                new Vector3(0.11f, doorH + transomH, 0.11f), trimWoodMat);
            CreateBox("DoorJamb_R", doorRoot.transform,
                new Vector3(doorW * 0.5f + 0.05f, FloorY + (doorH + transomH) * 0.5f, zWall + 0.02f),
                new Vector3(0.11f, doorH + transomH, 0.11f), trimWoodMat);
            CreateBox("DoorHeader", doorRoot.transform,
                new Vector3(0f, FloorY + doorH + transomH + 0.05f, zWall + 0.03f),
                new Vector3(doorW + 0.28f, 0.12f, 0.13f), trimWoodMat);
            CreateBox("DoorMidTransomBar", doorRoot.transform,
                new Vector3(0f, FloorY + doorH, zWall + 0.02f),
                new Vector3(doorW + 0.08f, 0.08f, 0.10f), trimWoodMat);

            // 左右双开门扇 + 凹凸镶板 + 黄铜执手
            for (int side = -1; side <= 1; side += 2)
            {
                float leafX = side * (doorW * 0.25f);
                float leafW = doorW * 0.485f;
                CreateBox($"DoorLeaf_{side}", doorRoot.transform,
                    new Vector3(leafX, FloorY + doorH * 0.5f, zWall),
                    new Vector3(leafW, doorH - 0.04f, 0.06f), panelWoodMat);
                CreateBox($"DoorPanelTop_{side}", doorRoot.transform,
                    new Vector3(leafX, FloorY + 1.54f, zWall + 0.028f),
                    new Vector3(leafW - 0.16f, 0.78f, 0.025f), trimWoodMat);
                CreateBox($"DoorPanelBot_{side}", doorRoot.transform,
                    new Vector3(leafX, FloorY + 0.62f, zWall + 0.028f),
                    new Vector3(leafW - 0.16f, 0.74f, 0.025f), trimWoodMat);
                CreateBox($"DoorKnobPlate_{side}", doorRoot.transform,
                    new Vector3(side * 0.075f, FloorY + 0.98f, zWall + 0.042f),
                    new Vector3(0.036f, 0.14f, 0.014f), brassMat);
                CreateBox($"DoorKnob_{side}", doorRoot.transform,
                    new Vector3(side * 0.075f, FloorY + 0.98f, zWall + 0.072f),
                    new Vector3(0.032f, 0.032f, 0.046f), brassMat);
            }

            // 门楣气窗磨砂玻璃与木棂
            float transomY = FloorY + doorH + transomH * 0.5f;
            CreateBox("DoorTransomGlass", doorRoot.transform,
                new Vector3(0f, transomY, zWall - 0.005f),
                new Vector3(doorW - 0.04f, transomH - 0.06f, 0.02f), transomGlassMat);
            for (int c = -1; c <= 1; c++)
            {
                CreateBox($"DoorTransomMullion_{c}", doorRoot.transform,
                    new Vector3(c * 0.34f, transomY, zWall + 0.015f),
                    new Vector3(0.032f, transomH - 0.04f, 0.04f), trimWoodMat);
            }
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

        private static void BuildFurnitureAndProps(Transform parent, bool holdCardsOnStart, bool includeSeatedStudents, out Light cabinetCandleLight)
        {
            GameObject propRoot = new GameObject("RoomFurnitureAndProps");
            propRoot.transform.SetParent(parent, false);

            // --- A. 四把四向对称围桌复古木椅 + 可选四席完整落座校园同学（封面主菜单仅展示空桌静物，牌局四席齐备） ---
            const float chairHeight = 1.06f;
            const float chairSeatSurfaceY = FloorY + chairHeight * 0.48f; // 约 -0.311m
            const float chairRadius = 1.48f;

            Vector2 chair0Pos = new Vector2(0f, -chairRadius);
            Vector2 chair1Pos = new Vector2(-chairRadius, 0f);
            Vector2 chair2Pos = new Vector2(0f, chairRadius);
            Vector2 chair3Pos = new Vector2(chairRadius, 0f);

            PlaceModelByHeight(propRoot.transform, "Chair_Seat0_South", "WoodenChair_01",
                targetHeight: chairHeight, bottomY: FloorY, centerXZ: chair0Pos, yawDeg: 0f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

            PlaceModelByHeight(propRoot.transform, "Chair_Seat1_West", "WoodenChair_01",
                targetHeight: chairHeight, bottomY: FloorY, centerXZ: chair1Pos, yawDeg: 90f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

            PlaceModelByHeight(propRoot.transform, "Chair_Seat2_North", "WoodenChair_01",
                targetHeight: chairHeight, bottomY: FloorY, centerXZ: chair2Pos, yawDeg: 180f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

            PlaceModelByHeight(propRoot.transform, "Chair_Seat3_East", "WoodenChair_01",
                targetHeight: chairHeight, bottomY: FloorY, centerXZ: chair3Pos, yawDeg: -90f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

            if (includeSeatedStudents)
            {
                BuildSeatedStudents(propRoot.transform, chairSeatSurfaceY, chair0Pos, 0f, chair1Pos, 90f, chair2Pos, 180f, chair3Pos, -90f, holdCardsOnStart);
            }

            // --- B. 北墙与西墙：旧书库书架、哥特秘柜、落地摆钟与古画框 ---
            var bookshelfNorthWest = PlaceModelByHeight(propRoot.transform, "Bookshelf_NorthWest", "wooden_bookshelf_worn",
                targetHeight: 2.15f, bottomY: FloorY, centerXZ: new Vector2(-2.35f, 2.98f), yawDeg: 180f,
                tint: new Color(0.74f, 0.66f, 0.58f, 1f), smoothness: 0.20f);
            PopulateBookshelfShelves(propRoot.transform, bookshelfNorthWest, "Bookshelf_NorthWest_Books", yawDeg: 180f, seed: 202611, isBackShelf: true);

            var bookshelfWestNorth = PlaceModelByHeight(propRoot.transform, "Bookshelf_WestNorth", "wooden_bookshelf_worn",
                targetHeight: 2.12f, bottomY: FloorY, centerXZ: new Vector2(-2.98f, 1.18f), yawDeg: 90f,
                tint: new Color(0.72f, 0.64f, 0.56f, 1f), smoothness: 0.20f);
            PopulateBookshelfShelves(propRoot.transform, bookshelfWestNorth, "Bookshelf_WestNorth_Books", yawDeg: 90f, seed: 202689, isBackShelf: false);

            var bookshelfWestSouth = PlaceModelByHeight(propRoot.transform, "Bookshelf_WestSouth", "wooden_bookshelf_worn",
                targetHeight: 2.12f, bottomY: FloorY, centerXZ: new Vector2(-2.98f, -1.18f), yawDeg: 90f,
                tint: new Color(0.72f, 0.64f, 0.56f, 1f), smoothness: 0.20f);
            PopulateBookshelfShelves(propRoot.transform, bookshelfWestSouth, "Bookshelf_WestSouth_Books", yawDeg: 90f, seed: 202697, isBackShelf: false);

            // 西南远角旧校舍课桌椅与地面积书
            PlaceModelByHeight(propRoot.transform, "OldSchoolDesk_SWCorner", "SchoolDesk_01",
                targetHeight: 0.74f, bottomY: FloorY, centerXZ: new Vector2(-2.74f, -2.56f), yawDeg: 42f,
                tint: new Color(0.70f, 0.64f, 0.58f, 1f), smoothness: 0.22f);
            PlaceModelByHeight(propRoot.transform, "OldSchoolChair_SWCorner", "SchoolChair_01",
                targetHeight: 0.80f, bottomY: FloorY, centerXZ: new Vector2(-2.46f, -2.18f), yawDeg: 222f,
                tint: new Color(0.70f, 0.64f, 0.58f, 1f), smoothness: 0.22f);
            PlaceModelByHeight(propRoot.transform, "Encyclopedia_FloorNW", "book_encyclopedia_set_01",
                targetHeight: 0.26f, bottomY: FloorY, centerXZ: new Vector2(-1.62f, 2.72f), yawDeg: 154f,
                tint: new Color(0.80f, 0.74f, 0.66f, 1f), smoothness: 0.18f);

            // --- C. 北墙哥特柜 + 东北落地摆钟 + 东墙药剂标本边桌与东侧药典书架 ---
            var gothicCab = PlaceModelByHeight(propRoot.transform, "GothicArchiveCabinet", "GothicCabinet_01",
                targetHeight: 2.02f, bottomY: FloorY, centerXZ: new Vector2(-0.85f, 2.96f), yawDeg: 180f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.28f);
            float cabinetTopY = gothicCab != null && TryComputeBounds(gothicCab, out Bounds cabBounds) ? cabBounds.max.y : (FloorY + 2.02f);

            PlaceModelByHeight(propRoot.transform, "GrandfatherClock_NorthEast", "vintage_grandfather_clock_01",
                targetHeight: 2.28f, bottomY: FloorY, centerXZ: new Vector2(2.54f, 2.92f), yawDeg: 158f,
                tint: new Color(0.80f, 0.72f, 0.64f, 1f), smoothness: 0.34f);

            var sideTableEast = PlaceModelByHeight(propRoot.transform, "ApothecarySideTable_East", "side_table_01",
                targetHeight: 0.78f, bottomY: FloorY, centerXZ: new Vector2(2.92f, 1.15f), yawDeg: -90f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.26f);
            float sideTableTopY = sideTableEast != null && TryComputeBounds(sideTableEast, out Bounds stBounds) ? stBounds.max.y : (FloorY + 0.78f);

            PlaceModelByMaxExtent(propRoot.transform, "ApothecaryMedicalBox", "medical_box",
                targetMaxExtent: 0.34f, bottomY: sideTableTopY, centerXZ: new Vector2(2.88f, 0.96f), eulerDeg: new Vector3(0f, -112f, 0f),
                tint: new Color(0.72f, 0.68f, 0.62f, 1f), smoothness: 0.24f);
            PlaceModelByHeight(propRoot.transform, "ApothecaryBottles_East", "wine_bottles_01",
                targetHeight: 0.26f, bottomY: sideTableTopY, centerXZ: new Vector2(2.96f, 1.34f), yawDeg: -68f,
                tint: new Color(0.46f, 0.62f, 0.48f, 1f), smoothness: 0.72f);
            PlaceModelByHeight(propRoot.transform, "Encyclopedia_EastFloor", "book_encyclopedia_set_01",
                targetHeight: 0.24f, bottomY: FloorY, centerXZ: new Vector2(2.86f, 1.15f), yawDeg: -82f,
                tint: new Color(0.82f, 0.76f, 0.68f, 1f), smoothness: 0.18f);

            var bookshelfEastSouth = PlaceModelByHeight(propRoot.transform, "Bookshelf_EastSouth", "wooden_bookshelf_worn",
                targetHeight: 2.12f, bottomY: FloorY, centerXZ: new Vector2(2.98f, -1.15f), yawDeg: -90f,
                tint: new Color(0.74f, 0.66f, 0.58f, 1f), smoothness: 0.20f);
            PopulateBookshelfShelves(propRoot.transform, bookshelfEastSouth, "Bookshelf_EastSouth_Books", yawDeg: -90f, seed: 202703, isBackShelf: false);

            // --- C2. 南墙完整实景家具：西南哥特秘柜 + 东南档案边桌 + 东南书架（北席落座正对南墙时质感齐平） ---
            var gothicCabSouth = PlaceModelByHeight(propRoot.transform, "GothicCabinet_SouthWest", "GothicCabinet_01",
                targetHeight: 2.00f, bottomY: FloorY, centerXZ: new Vector2(-1.72f, -2.96f), yawDeg: 0f,
                tint: new Color(0.75f, 0.67f, 0.59f, 1f), smoothness: 0.28f);
            float southCabTopY = gothicCabSouth != null && TryComputeBounds(gothicCabSouth, out Bounds scBounds) ? scBounds.max.y : (FloorY + 2.00f);

            var sideTableSouth = PlaceModelByHeight(propRoot.transform, "SideTable_SouthEast", "side_table_01",
                targetHeight: 0.78f, bottomY: FloorY, centerXZ: new Vector2(1.26f, -2.96f), yawDeg: 0f,
                tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.26f);
            float southSideTopY = sideTableSouth != null && TryComputeBounds(sideTableSouth, out Bounds sstBounds) ? sstBounds.max.y : (FloorY + 0.78f);

            PlaceModelByMaxExtent(propRoot.transform, "SouthTable_Binder", "binder_notebook",
                targetMaxExtent: 0.30f, bottomY: southSideTopY, centerXZ: new Vector2(1.16f, -2.92f), eulerDeg: new Vector3(0f, 22f, 0f),
                tint: new Color(0.78f, 0.70f, 0.62f, 1f), smoothness: 0.22f);
            PlaceModelByHeight(propRoot.transform, "SouthTable_Bottles", "wine_bottles_01",
                targetHeight: 0.25f, bottomY: southSideTopY, centerXZ: new Vector2(1.42f, -2.98f), yawDeg: 18f,
                tint: new Color(0.50f, 0.62f, 0.46f, 1f), smoothness: 0.72f);

            var bookshelfSouthEast = PlaceModelByHeight(propRoot.transform, "Bookshelf_SouthEast", "wooden_bookshelf_worn",
                targetHeight: 2.12f, bottomY: FloorY, centerXZ: new Vector2(2.38f, -2.98f), yawDeg: 0f,
                tint: new Color(0.74f, 0.66f, 0.58f, 1f), smoothness: 0.20f);
            PopulateBookshelfShelves(propRoot.transform, bookshelfSouthEast, "Bookshelf_SouthEast_Books", yawDeg: 0f, seed: 202719, isBackShelf: true);

            // 发光药剂标本瓶群（分布于北柜顶、窗台、东边桌与南柜顶，四面皆有幽光点缀）
            BuildGlowingApothecaryVials(propRoot.transform, "SideTableSpecimenVials_East", new Vector3(2.74f, sideTableTopY, 1.20f), scale: 0.95f);
            BuildGlowingApothecaryVials(propRoot.transform, "CabinetTopSpecimenVials_North", new Vector3(-0.56f, cabinetTopY, 2.90f), scale: 1.15f);
            BuildGlowingApothecaryVials(propRoot.transform, "CabinetTopSpecimenVials_South", new Vector3(-1.46f, southCabTopY, -2.90f), scale: 1.05f);
            BuildGlowingApothecaryVials(propRoot.transform, "WindowSillVials", new Vector3(0.52f, WinMinY + 0.06f, RoomMaxZ + 0.01f), scale: 0.92f);

            // --- D. 古铜烛台与南北呼应暖橙点光源（保证 360° 四面柜壁与走廊木门轮廓温润可见） ---
            PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles_North", "brass_candleholders",
                targetHeight: 0.30f, bottomY: cabinetTopY, centerXZ: new Vector2(-1.02f, 2.90f), yawDeg: 170f,
                tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.58f, metallic: 0.65f);

            PlaceModelByHeight(propRoot.transform, "SideTableBrassCandles_East", "brass_candleholders",
                targetHeight: 0.24f, bottomY: sideTableTopY, centerXZ: new Vector2(2.98f, 0.96f), yawDeg: -75f,
                tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.58f, metallic: 0.65f);

            PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles_South", "brass_candleholders",
                targetHeight: 0.28f, bottomY: southCabTopY, centerXZ: new Vector2(-1.90f, -2.90f), yawDeg: 14f,
                tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.58f, metallic: 0.65f);

            GameObject candleLightGo = new GameObject("CabinetCandlePointLight");
            candleLightGo.transform.SetParent(propRoot.transform, false);
            candleLightGo.transform.position = new Vector3(-0.85f, cabinetTopY + 0.36f, 2.66f);
            cabinetCandleLight = candleLightGo.AddComponent<Light>();
            cabinetCandleLight.type = LightType.Point;
            cabinetCandleLight.color = new Color(1.0f, 0.64f, 0.30f, 1f);
            cabinetCandleLight.intensity = 1.45f;
            cabinetCandleLight.range = 4.8f;
            cabinetCandleLight.shadows = LightShadows.None;

            GameObject southCandleLightGo = new GameObject("SouthCabinetCandlePointLight");
            southCandleLightGo.transform.SetParent(propRoot.transform, false);
            southCandleLightGo.transform.position = new Vector3(-1.35f, southCabTopY + 0.36f, -2.62f);
            var southCandle = southCandleLightGo.AddComponent<Light>();
            southCandle.type = LightType.Point;
            southCandle.color = new Color(1.0f, 0.66f, 0.34f, 1f);
            southCandle.intensity = 1.35f;
            southCandle.range = 5.2f;
            southCandle.shadows = LightShadows.None;

            // --- E. 三面墙古画框与正中复古吊灯 ---
            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_East", "fancy_picture_frame_01",
                targetHeight: 0.72f, bottomY: 1.08f, centerXZ: new Vector2(RoomMaxX - 0.05f, 0.0f), yawDeg: -90f,
                tint: new Color(0.84f, 0.78f, 0.68f, 1f), smoothness: 0.32f);

            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_West", "fancy_picture_frame_01",
                targetHeight: 0.72f, bottomY: 1.08f, centerXZ: new Vector2(RoomMinX + 0.05f, 0.0f), yawDeg: 90f,
                tint: new Color(0.84f, 0.78f, 0.68f, 1f), smoothness: 0.32f);

            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_South", "fancy_picture_frame_01",
                targetHeight: 0.68f, bottomY: 1.12f, centerXZ: new Vector2(1.26f, RoomMinZ + 0.05f), yawDeg: 0f,
                tint: new Color(0.84f, 0.78f, 0.68f, 1f), smoothness: 0.32f);

            PlaceModelByHeight(propRoot.transform, "HangingLanternChandelier", "lantern_chandelier_01",
                targetHeight: 0.86f, bottomY: CeilingY - 0.86f, centerXZ: Vector2.zero, yawDeg: 18f,
                tint: new Color(0.82f, 0.76f, 0.68f, 1f), smoothness: 0.45f, metallic: 0.55f);

            // --- F. 四角桌缘微叙事小物（严格避开四面 16 牌区，且移除所有 Collider） ---
            BuildSeatTrinkets(propRoot.transform);
        }

        private static void BuildSeatedStudents(
            Transform parent,
            float chairSeatSurfaceY,
            Vector2 chair0Pos, float yaw0,
            Vector2 chair1Pos, float yaw1,
            Vector2 chair2Pos, float yaw2,
            Vector2 chair3Pos, float yaw3,
            bool holdCardsOnStart)
        {
            GameObject group = new GameObject("SeatedStudents");
            group.transform.SetParent(parent, false);

            // 四席全员齐备（南=0 / 西=1 / 北=2 / 东=3），运行时按实际角色池替换模型，并仅隐藏当前第一人称镜头席
            PlaceSeatedVrmStudent(group.transform, 0, "Student_Seat0_South", "Assets/Game/Characters/Pool_WeiQi",   chair0Pos, yaw0, 1.92f, chairSeatSurfaceY, 1.1f, holdCardsOnStart);
            PlaceSeatedVrmStudent(group.transform, 1, "Student_Seat1_West",  "Assets/Game/Characters/Seat1_LinQian", chair1Pos, yaw1, 1.92f, chairSeatSurfaceY, 0.0f, holdCardsOnStart);
            PlaceSeatedVrmStudent(group.transform, 2, "Student_Seat2_North", "Assets/Game/Characters/Seat2_SuYan",   chair2Pos, yaw2, 1.92f, chairSeatSurfaceY, 2.1f, holdCardsOnStart);
            PlaceSeatedVrmStudent(group.transform, 3, "Student_Seat3_East",  "Assets/Game/Characters/Seat3_XiaMi",   chair3Pos, yaw3, 1.92f, chairSeatSurfaceY, 4.3f, holdCardsOnStart);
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
            bool holdCardsOnStart,
            int totalSeats = 4)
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
            controller.ConfigureSeat(seatId, chairSeatSurfaceY, phaseOffset, holdCardsOnStart, totalSeats);
        }

        private static void BuildSeatTrinkets(Transform parent)
        {
            GameObject trinketRoot = new GameObject("SeatStoryTrinkets");
            trinketRoot.transform.SetParent(parent, false);

            // 西南桌角：调查记录夹板 + 怀表 + 放大镜（稳落于内嵌牌布四角，避开实木围框与四席牌区）
            PlaceModelByMaxExtent(trinketRoot.transform, "Trinket_SW_Clipboard", "clipboard",
                targetMaxExtent: 0.17f, bottomY: 0.001f, centerXZ: new Vector2(-0.88f, -0.88f), eulerDeg: new Vector3(0f, 34f, 0f),
                tint: new Color(0.84f, 0.78f, 0.70f, 1f), smoothness: 0.25f);
            PlaceModelByMaxExtent(trinketRoot.transform, "Trinket_SW_PocketWatch", "vintage_pocket_watch",
                targetMaxExtent: 0.085f, bottomY: 0.001f, centerXZ: new Vector2(-0.72f, -0.92f), eulerDeg: new Vector3(0f, 145f, 0f),
                tint: new Color(0.92f, 0.82f, 0.62f, 1f), smoothness: 0.62f, metallic: 0.70f);
            PlaceModelByMaxExtent(trinketRoot.transform, "Trinket_SW_MagnifyingGlass", "magnifying_glass_01",
                targetMaxExtent: 0.14f, bottomY: 0.001f, centerXZ: new Vector2(-0.92f, -0.72f), eulerDeg: new Vector3(90f, -32f, 0f),
                tint: new Color(0.88f, 0.82f, 0.72f, 1f), smoothness: 0.55f, metallic: 0.45f);

            // 东南桌角：迷你带塞发光防腐小药瓶 + 复古铜烛台
            BuildGlowingApothecaryVials(trinketRoot.transform, "Trinket_SE_MiniVials", new Vector3(0.88f, 0.001f, -0.88f), scale: 0.56f);
            PlaceModelByHeight(trinketRoot.transform, "Trinket_SE_Candle", "brass_candleholders",
                targetHeight: 0.20f, bottomY: 0.001f, centerXZ: new Vector2(0.76f, -0.91f), yawDeg: -24f,
                tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.58f, metallic: 0.65f);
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

        #region 4b. 书架精装古籍与档案填充（6 层实测层板 + 圆弧书脊硬壳书 + CC0 百科全书与皮面活页夹）

        // 依据 wooden_bookshelf_worn_1k.fbx 实测向上层板三角面高度比与每层净空比（共 6 层开放书格 + 顶板）
        private static readonly float[] BookshelfPlankTopRatios = { 0.0520f, 0.1900f, 0.3250f, 0.4650f, 0.6190f, 0.8060f };
        private static readonly float[] BookshelfBayClearRatios = { 0.1160f, 0.1130f, 0.1180f, 0.1310f, 0.1650f, 0.1700f };

        private static readonly string[] AntiqueBookCoverFiles =
        {
            "book_cover_burgundy.jpg",
            "book_cover_emerald.jpg",
            "book_cover_navy.jpg",
            "book_cover_walnut.jpg",
            "book_cover_ochre.jpg",
            "book_cover_plum.jpg",
            "book_cover_parchment.jpg",
        };

        private static void PopulateBookshelfShelves(
            Transform parent,
            GameObject bookshelf,
            string groupName,
            float yawDeg,
            int seed,
            bool isBackShelf)
        {
            if (bookshelf == null || !TryComputeBounds(bookshelf, out Bounds b))
            {
                return;
            }

            Mesh bookMesh = GetOrBuildAntiqueBookMesh();
            LoadAntiqueBookMaterials(out Material[] coverMats, out Material pageMat);
            if (bookMesh == null || coverMats == null || coverMats.Length == 0 || pageMat == null)
            {
                return;
            }

            GameObject shelfAnchor = new GameObject(groupName);
            shelfAnchor.transform.SetParent(parent, false);
            shelfAnchor.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            shelfAnchor.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            Vector3 fwd = shelfAnchor.transform.forward;
            Vector3 right = shelfAnchor.transform.right;
            float shelfW = Mathf.Abs(right.x) * b.size.x + Mathf.Abs(right.z) * b.size.z;
            float shelfD = Mathf.Abs(fwd.x) * b.size.x + Mathf.Abs(fwd.z) * b.size.z;
            float shelfH = b.size.y;

            // 书架内部木框净宽（外框总宽的 83.5%），确保书本两侧与立柱留出 3cm+ 净空零穿模
            float usableHalfW = shelfW * 0.5f * 0.835f;
            // 书脊朝前（+Z）靠近层板前缘 4.5~7.5cm 处，既不悬空又能充分承接台灯暖光与冷月光
            float frontSpineMaxZ = shelfD * 0.5f - 0.045f;

            var rng = new System.Random(seed);

            for (int bay = 0; bay < BookshelfPlankTopRatios.Length; bay++)
            {
                float plankY = shelfH * BookshelfPlankTopRatios[bay];
                float clearH = shelfH * BookshelfBayClearRatios[bay];
                float maxBookH = Mathf.Clamp(clearH - 0.028f, 0.145f, 0.305f);
                float minBookH = Mathf.Max(0.135f, maxBookH * 0.72f);

                GameObject bayGroup = new GameObject($"Bay_{bay + 1}");
                bayGroup.transform.SetParent(shelfAnchor.transform, false);

                // 高可见度中上层（Bay 4）嵌入一套真实的 Poly Haven CC0 烫金百科全书卷组，提升近景质感
                float encMinX = float.MaxValue;
                float encMaxX = float.MinValue;
                if (bay == 4)
                {
                    float encLocalCenterX = isBackShelf ? 0.25f : -0.24f;
                    float encLocalZ = frontSpineMaxZ - 0.088f;
                    Vector3 encWorld = shelfAnchor.transform.TransformPoint(new Vector3(encLocalCenterX, plankY, encLocalZ));
                    var encGo = PlaceModelByHeight(bayGroup.transform, "Hero_EncyclopediaSet", "book_encyclopedia_set_01",
                        targetHeight: Mathf.Min(0.245f, maxBookH),
                        bottomY: encWorld.y,
                        centerXZ: new Vector2(encWorld.x, encWorld.z),
                        yawDeg: yawDeg,
                        tint: new Color(0.92f, 0.86f, 0.78f, 1f), smoothness: 0.24f);
                    if (encGo != null && TryComputeBounds(encGo, out Bounds encB))
                    {
                        ProjectWorldBoundsOntoLocalX(shelfAnchor.transform, encB, out encMinX, out encMaxX);
                        encMinX -= 0.014f;
                        encMaxX += 0.014f;
                    }
                }

                // 决定本层是否安排一处水平叠书堆 / 档案活页夹 / 发光小药瓶的特色区段
                bool hasHorizontalStack = (bay == 0 || bay == 2 || bay == 3 || bay == 5);
                float stackZoneCenterX = hasHorizontalStack
                    ? (isBackShelf
                        ? (bay % 2 == 0 ? -0.34f : 0.34f)
                        : (bay % 2 == 0 ? 0.32f : -0.32f))
                    : 99f;
                float stackZoneHalfW = 0.145f;

                if (hasHorizontalStack && !(stackZoneCenterX + stackZoneHalfW > encMinX && stackZoneCenterX - stackZoneHalfW < encMaxX))
                {
                    int stackCount = (bay >= 3) ? rng.Next(3, 5) : rng.Next(2, 4);
                    float stackTopY = SpawnHorizontalBookStack(
                        bayGroup.transform, bookMesh, coverMats, pageMat,
                        stackZoneCenterX, plankY, frontSpineMaxZ,
                        maxStackH: maxBookH * 0.78f,
                        bookLength: Mathf.Min(0.235f, maxBookH * 0.94f),
                        bookDepth: 0.165f,
                        count: stackCount, rng: rng);

                    // 在眼高可见层（Bay 3）的平叠古籍顶上点缀一组迷你药剂标本瓶，呼应秘密药剂角主题
                    if (bay == 3)
                    {
                        Vector3 vialWorld = shelfAnchor.transform.TransformPoint(new Vector3(stackZoneCenterX, stackTopY, frontSpineMaxZ - 0.085f));
                        BuildGlowingApothecaryVials(bayGroup.transform, $"ShelfVials_Bay{bay + 1}", vialWorld, scale: 0.62f);
                    }
                    else if (bay == 2 || bay == 5)
                    {
                        // 中层与顶层平叠古籍顶面放置做旧皮面档案活页夹，零穿模且层次丰富
                        Vector3 binderWorld = shelfAnchor.transform.TransformPoint(new Vector3(stackZoneCenterX, stackTopY + 0.001f, frontSpineMaxZ - 0.095f));
                        PlaceModelByMaxExtent(bayGroup.transform, $"ShelfBinder_Bay{bay + 1}", "binder_notebook",
                            targetMaxExtent: 0.22f, bottomY: binderWorld.y,
                            centerXZ: new Vector2(binderWorld.x, binderWorld.z),
                            eulerDeg: new Vector3(0f, yawDeg + (isBackShelf ? 14f : -18f), 0f),
                            tint: new Color(0.86f, 0.78f, 0.70f, 1f), smoothness: 0.22f);
                    }
                }
                else
                {
                    hasHorizontalStack = false;
                }

                // 沿层板从左到右排布竖放精装古籍丛书（含丛书同色群组、自然错落进深、偶发留白与斜靠书本）
                float cursorX = -usableHalfW + 0.012f;
                int seriesRemaining = 0;
                int seriesMatIdx = 0;
                float seriesHeight = minBookH;
                int bookSerial = 0;

                while (cursorX < usableHalfW - 0.036f)
                {
                    // 跳过已被英雄百科全书占据的区段
                    if (encMinX < encMaxX && cursorX + 0.040f > encMinX && cursorX < encMaxX)
                    {
                        cursorX = encMaxX + 0.012f;
                        seriesRemaining = 0;
                        continue;
                    }

                    // 跳过已被水平叠书堆占据的区段
                    if (hasHorizontalStack && cursorX + 0.040f > (stackZoneCenterX - stackZoneHalfW) && cursorX < (stackZoneCenterX + stackZoneHalfW))
                    {
                        cursorX = stackZoneCenterX + stackZoneHalfW + 0.016f;
                        seriesRemaining = 0;
                        continue;
                    }

                    // 偶发小幅留白，并在留白前沿放一本 12°~17° 自然斜靠的书
                    if (bookSerial > 2 && seriesRemaining == 0 && rng.NextDouble() < 0.085)
                    {
                        float leanW = RangeF(rng, 0.028f, 0.040f);
                        float leanH = RangeF(rng, minBookH, maxBookH * 0.92f);
                        float leanD = RangeF(rng, 0.155f, 0.188f);
                        float leanDeg = RangeF(rng, 12f, 17f);
                        float leanRad = leanDeg * Mathf.Deg2Rad;
                        float leanFootprint = leanW * Mathf.Cos(leanRad) + leanH * Mathf.Sin(leanRad);

                        float nextObstacleX = usableHalfW;
                        if (encMinX < encMaxX && encMinX > cursorX) nextObstacleX = Mathf.Min(nextObstacleX, encMinX);
                        if (hasHorizontalStack && (stackZoneCenterX - stackZoneHalfW) > cursorX) nextObstacleX = Mathf.Min(nextObstacleX, stackZoneCenterX - stackZoneHalfW);

                        if (cursorX + leanFootprint + 0.035f < nextObstacleX)
                        {
                            int matIdx = rng.Next(coverMats.Length);
                            SpawnLeaningBook(
                                bayGroup.transform, $"Book_Lean_{++bookSerial}", bookMesh,
                                coverMats[matIdx], pageMat,
                                cursorX, plankY, frontSpineMaxZ - RangeF(rng, 0.005f, 0.025f),
                                leanW, leanH, leanD, leanDeg);
                            cursorX += leanFootprint + RangeF(rng, 0.045f, 0.095f);
                            continue;
                        }
                    }

                    // 决定本本属于同色多卷丛书还是单本藏书
                    int coverIdx;
                    float bh;
                    float bw;
                    float bd;
                    if (seriesRemaining > 0)
                    {
                        coverIdx = seriesMatIdx;
                        bh = Mathf.Clamp(seriesHeight + RangeF(rng, -0.005f, 0.005f), minBookH, maxBookH);
                        bw = RangeF(rng, 0.028f, 0.038f);
                        bd = RangeF(rng, 0.165f, 0.185f);
                        seriesRemaining--;
                    }
                    else if (rng.NextDouble() < 0.34)
                    {
                        seriesMatIdx = rng.Next(coverMats.Length);
                        seriesHeight = RangeF(rng, minBookH + 0.01f, maxBookH);
                        seriesRemaining = rng.Next(2, 6);
                        coverIdx = seriesMatIdx;
                        bh = seriesHeight;
                        bw = RangeF(rng, 0.028f, 0.038f);
                        bd = RangeF(rng, 0.165f, 0.185f);
                    }
                    else
                    {
                        coverIdx = rng.Next(coverMats.Length);
                        bh = RangeF(rng, minBookH, maxBookH);
                        bw = RangeF(rng, 0.024f, 0.046f);
                        bd = RangeF(rng, 0.150f, 0.195f);
                    }

                    if (cursorX + bw > usableHalfW) break;
                    if (encMinX < encMaxX && cursorX + bw > encMinX && cursorX < encMaxX)
                    {
                        cursorX = encMaxX + 0.012f;
                        seriesRemaining = 0;
                        continue;
                    }
                    if (hasHorizontalStack && cursorX + bw > (stackZoneCenterX - stackZoneHalfW) && cursorX < (stackZoneCenterX + stackZoneHalfW))
                    {
                        cursorX = stackZoneCenterX + stackZoneHalfW + 0.016f;
                        seriesRemaining = 0;
                        continue;
                    }

                    float depthJitter = RangeF(rng, 0.000f, 0.028f);
                    float spineZ = frontSpineMaxZ - depthJitter;
                    SpawnUprightBook(
                        bayGroup.transform, $"Book_{++bookSerial}", bookMesh,
                        coverMats[coverIdx], pageMat,
                        localCenterX: cursorX + bw * 0.5f,
                        localBottomY: plankY,
                        localSpineFrontZ: spineZ,
                        thickness: bw, height: bh, depth: bd,
                        yawJitterDeg: RangeF(rng, -2.2f, 2.2f));

                    cursorX += bw + RangeF(rng, 0.0015f, 0.0055f);
                }
            }

            // 书架顶板点缀少量水平叠书与档案活页夹，让高处剪影同样丰富自然
            GameObject roofGroup = new GameObject("TopRoof_Books");
            roofGroup.transform.SetParent(shelfAnchor.transform, false);
            float roofY = shelfH;
            float roofStackX = isBackShelf ? -0.34f : 0.28f;
            float roofStackTopY = SpawnHorizontalBookStack(
                roofGroup.transform, bookMesh, coverMats, pageMat,
                roofStackX, roofY, frontSpineMaxZ - 0.02f,
                maxStackH: 0.22f, bookLength: 0.25f, bookDepth: 0.18f,
                count: 4, rng: rng);

            Vector3 roofBinderWorld = shelfAnchor.transform.TransformPoint(new Vector3(isBackShelf ? 0.26f : -0.26f, roofY, frontSpineMaxZ - 0.11f));
            PlaceModelByMaxExtent(roofGroup.transform, "TopRoof_Binder", "binder_notebook",
                targetMaxExtent: 0.25f, bottomY: roofBinderWorld.y,
                centerXZ: new Vector2(roofBinderWorld.x, roofBinderWorld.z),
                eulerDeg: new Vector3(0f, yawDeg + (isBackShelf ? -18f : 16f), 0f),
                tint: new Color(0.86f, 0.78f, 0.70f, 1f), smoothness: 0.22f);

            if (isBackShelf)
            {
                Vector3 roofVialWorld = shelfAnchor.transform.TransformPoint(new Vector3(roofStackX, roofStackTopY, frontSpineMaxZ - 0.10f));
                BuildGlowingApothecaryVials(roofGroup.transform, "TopRoof_SpecimenVials", roofVialWorld, scale: 0.75f);
            }
        }

        private static void SpawnUprightBook(
            Transform parent,
            string name,
            Mesh mesh,
            Material coverMat,
            Material pageMat,
            float localCenterX,
            float localBottomY,
            float localSpineFrontZ,
            float thickness,
            float height,
            float depth,
            float yawJitterDeg)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localCenterX, localBottomY, localSpineFrontZ - depth * 0.5f);
            go.transform.localRotation = Quaternion.Euler(0f, yawJitterDeg, 0f);
            go.transform.localScale = new Vector3(thickness, height, depth);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { coverMat, pageMat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static void SpawnLeaningBook(
            Transform parent,
            string name,
            Mesh mesh,
            Material coverMat,
            Material pageMat,
            float leftEdgeX,
            float localBottomY,
            float localSpineFrontZ,
            float thickness,
            float height,
            float depth,
            float leanDeg)
        {
            // 绕 +Z 旋转 +leanDeg 使书顶向左倾斜靠向左侧竖书，书底外角恰好贴合层板 localBottomY
            float rad = leanDeg * Mathf.Deg2Rad;
            float pivotX = leftEdgeX + height * Mathf.Sin(rad) + thickness * 0.5f * Mathf.Cos(rad);
            float pivotY = localBottomY + thickness * 0.5f * Mathf.Sin(rad);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pivotX, pivotY, localSpineFrontZ - depth * 0.5f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, leanDeg);
            go.transform.localScale = new Vector3(thickness, height, depth);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { coverMat, pageMat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static float SpawnHorizontalBookStack(
            Transform parent,
            Mesh mesh,
            Material[] coverMats,
            Material pageMat,
            float centerX,
            float startY,
            float frontSpineMaxZ,
            float maxStackH,
            float bookLength,
            float bookDepth,
            int count,
            System.Random rng)
        {
            float curY = startY;
            for (int i = 0; i < count; i++)
            {
                float thickness = RangeF(rng, 0.028f, 0.042f);
                if (curY + thickness > startY + maxStackH) break;

                float shrink = 1.0f - i * 0.06f;
                float len = bookLength * shrink * RangeF(rng, 0.94f, 1.02f);
                float dep = bookDepth * shrink * RangeF(rng, 0.95f, 1.03f);
                float yawJitter = RangeF(rng, -7f, 7f);

                // 绕 +Z 旋转 +90°：原 X(厚度) 变为竖向 Y，原 Y∈[0,len] 变为 -X∈[-len,0]，+Z(烫金书脊) 依然朝向镜头！
                GameObject go = new GameObject($"Book_FlatStack_{i + 1}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(
                    centerX + len * 0.5f + RangeF(rng, -0.008f, 0.008f),
                    curY + thickness * 0.5f,
                    frontSpineMaxZ - dep * 0.5f - RangeF(rng, 0.008f, 0.026f));
                go.transform.localRotation = Quaternion.Euler(0f, yawJitter, 90f);
                go.transform.localScale = new Vector3(thickness, len, dep);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { coverMats[rng.Next(coverMats.Length)], pageMat };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

                curY += thickness + 0.001f;
            }
            return curY;
        }

        private static void ProjectWorldBoundsOntoLocalX(Transform anchor, Bounds worldBounds, out float minLocalX, out float maxLocalX)
        {
            minLocalX = float.MaxValue;
            maxLocalX = float.MinValue;
            Vector3 c = worldBounds.center;
            Vector3 e = worldBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = c + new Vector3(e.x * sx, e.y * sy, e.z * sz);
                float lx = anchor.InverseTransformPoint(corner).x;
                if (lx < minLocalX) minLocalX = lx;
                if (lx > maxLocalX) maxLocalX = lx;
            }
        }

        private static float RangeF(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        private static void LoadAntiqueBookMaterials(out Material[] coverMats, out Material pageMat)
        {
            string booksTexDir = TexturesDir + "/RoomFx/Books";
            string normalPath = booksTexDir + "/book_cover_normal.png";
            EnsureNormalMapImporter(normalPath);

            coverMats = new Material[AntiqueBookCoverFiles.Length];
            for (int i = 0; i < AntiqueBookCoverFiles.Length; i++)
            {
                string file = AntiqueBookCoverFiles[i];
                string diffPath = $"{booksTexDir}/{file}";
                string tag = Path.GetFileNameWithoutExtension(file);
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath) == null && File.Exists(diffPath))
                {
                    AssetDatabase.ImportAsset(diffPath);
                }

                coverMats[i] = CreatePbrMaterial(
                    $"{RoomMaterialsDir}/{tag}.mat",
                    diffPath,
                    normalPath,
                    tint: new Color(0.95f, 0.93f, 0.90f, 1f),
                    smoothness: 0.26f,
                    metallic: 0.10f);
            }

            // 书页内芯直接复用 Poly Haven 真实做旧书页 PBR 贴图
            string paperDiff = ModelsDir + "/book_encyclopedia_set_01/textures/book_encyclopedia_set_01_paper_diff_1k.png";
            string paperNor = ModelsDir + "/book_encyclopedia_set_01/textures/book_encyclopedia_set_01_paper_nor_gl_1k.png";
            pageMat = CreatePbrMaterial(
                RoomMaterialsDir + "/AntiqueBook_Pages.mat",
                paperDiff,
                paperNor,
                tint: new Color(0.88f, 0.82f, 0.68f, 1f),
                smoothness: 0.08f,
                metallic: 0.0f);
        }

        private static void EnsureNormalMapImporter(string assetPath)
        {
            if (!File.Exists(assetPath)) return;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// 构建并持久化低面数雕刻精装硬壳书网格（约 72 三角面，双子网格：0=圆弧烫金书脊与硬壳封皮，1=内凹做旧米黄书页芯）。
        /// 局部坐标系：X∈[-0.5,0.5] 书厚、Y∈[0,1] 书高（书底贴地 Y=0）、Z∈[-0.5,0.5]（+Z 为圆弧烫金书脊）。
        /// </summary>
        private static Mesh GetOrBuildAntiqueBookMesh()
        {
            string meshPath = RoomMaterialsDir + "/AntiqueBookMesh.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool isNew = mesh == null;
            if (isNew)
            {
                mesh = new Mesh { name = "AntiqueBookMesh" };
            }
            else
            {
                mesh.Clear();
            }

            var verts = new List<Vector3>(120);
            var uvs = new List<Vector2>(120);
            var coverTris = new List<int>(180);
            var pageTris = new List<int>(48);

            const float boardInX = 0.37f;   // 书页内缩半宽（两侧各留 0.13 硬壳封皮出檐）
            const float spineBaseZ = 0.44f; // 书脊两侧铰链 Z
            const float spineArcZ = 0.06f;  // 书脊向外拱起弧度（顶点 Z = +0.50）
            const float spineMaxU = 0.35f;

            // 1. 四段圆弧书脊（+Z 朝外，U ∈ [0, 0.35] 从左到右贴合烫金书脊贴图）
            const int segs = 4;
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float x0 = Mathf.Lerp(0.5f, -0.5f, t0);
                float x1 = Mathf.Lerp(0.5f, -0.5f, t1);
                float z0 = spineBaseZ + spineArcZ * Mathf.Sin(Mathf.PI * t0);
                float z1 = spineBaseZ + spineArcZ * Mathf.Sin(Mathf.PI * t1);
                float u0 = Mathf.Lerp(0.0f, spineMaxU, t0);
                float u1 = Mathf.Lerp(0.0f, spineMaxU, t1);

                AddOrientedQuad(verts, uvs, coverTris,
                    new Vector3(x0, 0f, z0), new Vector3(x0, 1f, z0),
                    new Vector3(x1, 1f, z1), new Vector3(x1, 0f, z1),
                    new Vector2(u0, 0f), new Vector2(u0, 1f),
                    new Vector2(u1, 1f), new Vector2(u1, 0f),
                    Vector3.forward);

                // 书脊顶部与底部弧面封口
                AddOrientedQuad(verts, uvs, coverTris,
                    new Vector3(x0, 1f, spineBaseZ), new Vector3(x0, 1f, z0),
                    new Vector3(x1, 1f, z1), new Vector3(x1, 1f, spineBaseZ),
                    new Vector2(u0, 0.96f), new Vector2(u0, 1f),
                    new Vector2(u1, 1f), new Vector2(u1, 0.96f),
                    Vector3.up);

                AddOrientedQuad(verts, uvs, coverTris,
                    new Vector3(x0, 0f, spineBaseZ), new Vector3(x0, 0f, z0),
                    new Vector3(x1, 0f, z1), new Vector3(x1, 0f, spineBaseZ),
                    new Vector2(u0, 0.04f), new Vector2(u0, 0f),
                    new Vector2(u1, 0f), new Vector2(u1, 0.04f),
                    Vector3.down);
            }

            // 2. 左右硬壳封皮大面（U ∈ [0.36, 0.99] 贴合压纹封面框）
            AddOrientedQuad(verts, uvs, coverTris,
                new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 1f, -0.5f),
                new Vector3(0.5f, 1f, spineBaseZ), new Vector3(0.5f, 0f, spineBaseZ),
                new Vector2(0.99f, 0f), new Vector2(0.99f, 1f),
                new Vector2(0.36f, 1f), new Vector2(0.36f, 0f),
                Vector3.right);

            AddOrientedQuad(verts, uvs, coverTris,
                new Vector3(-0.5f, 0f, spineBaseZ), new Vector3(-0.5f, 1f, spineBaseZ),
                new Vector3(-0.5f, 1f, -0.5f), new Vector3(-0.5f, 0f, -0.5f),
                new Vector2(0.36f, 0f), new Vector2(0.36f, 1f),
                new Vector2(0.99f, 1f), new Vector2(0.99f, 0f),
                Vector3.left);

            // 3. 左右硬壳封皮的顶边、底边、书口边（形成清晰硬壳出檐轮廓）
            float[] sideSigns = { -1f, 1f };
            for (int s = 0; s < sideSigns.Length; s++)
            {
                float sg = sideSigns[s];
                float xOut = sg * 0.50f;
                float xIn = sg * boardInX;
                float xMin = Mathf.Min(xOut, xIn);
                float xMax = Mathf.Max(xOut, xIn);

                // 顶边 (+Y)
                AddOrientedQuad(verts, uvs, coverTris,
                    new Vector3(xMin, 1f, -0.5f), new Vector3(xMin, 1f, spineBaseZ),
                    new Vector3(xMax, 1f, spineBaseZ), new Vector3(xMax, 1f, -0.5f),
                    new Vector2(0.42f, 0.95f), new Vector2(0.42f, 0.99f),
                    new Vector2(0.50f, 0.99f), new Vector2(0.50f, 0.95f),
                    Vector3.up);

                // 底边 (-Y)
                AddOrientedQuad(verts, uvs, coverTris,
                    new Vector3(xMin, 0f, -0.5f), new Vector3(xMin, 0f, spineBaseZ),
                    new Vector3(xMax, 0f, spineBaseZ), new Vector3(xMax, 0f, -0.5f),
                    new Vector2(0.42f, 0.01f), new Vector2(0.42f, 0.05f),
                    new Vector2(0.50f, 0.05f), new Vector2(0.50f, 0.01f),
                    Vector3.down);

                // 书口外立边 (-Z)
                AddOrientedQuad(verts, uvs, coverTris,
                    new Vector3(xMin, 0f, -0.5f), new Vector3(xMin, 1f, -0.5f),
                    new Vector3(xMax, 1f, -0.5f), new Vector3(xMax, 0f, -0.5f),
                    new Vector2(0.92f, 0f), new Vector2(0.92f, 1f),
                    new Vector2(0.98f, 1f), new Vector2(0.98f, 0f),
                    Vector3.back);
            }

            // 4. 子网格 1：内凹做旧米黄书页芯（切口顶/底/书口三面 + 少量外露内檐）
            const float pageYMin = 0.024f;
            const float pageYMax = 0.976f;
            const float pageZBack = -0.455f;
            const float pageZFront = spineBaseZ;

            // 书顶书页切口 (+Y)
            AddOrientedQuad(verts, uvs, pageTris,
                new Vector3(-boardInX, pageYMax, pageZBack), new Vector3(-boardInX, pageYMax, pageZFront),
                new Vector3(boardInX, pageYMax, pageZFront), new Vector3(boardInX, pageYMax, pageZBack),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                Vector3.up);

            // 书底书页切口 (-Y)
            AddOrientedQuad(verts, uvs, pageTris,
                new Vector3(-boardInX, pageYMin, pageZBack), new Vector3(-boardInX, pageYMin, pageZFront),
                new Vector3(boardInX, pageYMin, pageZFront), new Vector3(boardInX, pageYMin, pageZBack),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                Vector3.down);

            // 书口书页切口 (-Z)
            AddOrientedQuad(verts, uvs, pageTris,
                new Vector3(-boardInX, pageYMin, pageZBack), new Vector3(-boardInX, pageYMax, pageZBack),
                new Vector3(boardInX, pageYMax, pageZBack), new Vector3(boardInX, pageYMin, pageZBack),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                Vector3.back);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(coverTris, 0);
            mesh.SetTriangles(pageTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            else
            {
                EditorUtility.SetDirty(mesh);
            }
            return mesh;
        }

        private static void AddOrientedQuad(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3,
            Vector3 expectedOutwardNormal)
        {
            int idx = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);
            uvs.Add(uv0);
            uvs.Add(uv1);
            uvs.Add(uv2);
            uvs.Add(uv3);

            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0) + Vector3.Cross(v2 - v0, v3 - v0);
            if (Vector3.Dot(n, expectedOutwardNormal) >= 0f)
            {
                tris.Add(idx + 0); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
            }
            else
            {
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
            }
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

        #region 6. 多人数主题房间与正多边形定制牌桌 (3P 保健暗室 / 5P 钟楼图书室 / 6P 学生会档案厅)

        private static readonly string[] DefaultMultiSeatAvatarPaths =
        {
            "Assets/Game/Characters/Pool_WeiQi",
            "Assets/Game/Characters/Seat1_LinQian",
            "Assets/Game/Characters/Seat2_SuYan",
            "Assets/Game/Characters/Seat3_XiaMi",
            "Assets/Game/Characters/Pool_Alicia",
            "Assets/Game/Characters/Pool_XingYao"
        };

        private static RoomAtmosphereBindings BuildMultiPlayerThemedRoom(
            SchoolhouseRoomTheme theme,
            bool includePreservationMat,
            bool holdCardsOnStart,
            bool includeSeatedStudents)
        {
            EnsureRoomMaterialFolder();

            int seatCount;
            float roomHalf;
            float ceilingY;
            float chairRadius;
            float rugSize;
            string roomTag;
            string tableName;
            int tableSides;
            float tableOuterR;
            Color feltColor;
            Color ambientColor;
            Color fogColor;
            float fogDensity;
            Color floorTint;
            Color rugTint;
            Color wainscotTint;
            Color upperWallTint;
            Color sideWallTint;
            Color ceilingTint;
            Color spotColor;
            Color centerFillColor;
            float centerFillIntensity;
            float centerFillRange;

            switch (theme)
            {
                case SchoolhouseRoomTheme.Infirmary3P:
                    seatCount = 3;
                    roomHalf = 3.20f;
                    ceilingY = 2.90f;
                    chairRadius = 1.44f;
                    rugSize = 3.70f;
                    roomTag = "Infirmary3P";
                    tableName = "RoundApothecaryTable_3P";
                    tableSides = 36;
                    tableOuterR = 1.08f;
                    feltColor = new Color(0.13f, 0.24f, 0.22f, 1f);
                    ambientColor = new Color(0.13f, 0.175f, 0.185f, 1f);
                    fogColor = new Color(0.024f, 0.050f, 0.062f, 1f);
                    fogDensity = 0.024f;
                    floorTint = new Color(0.46f, 0.44f, 0.40f, 1f);
                    rugTint = new Color(0.14f, 0.27f, 0.26f, 1f);
                    wainscotTint = new Color(0.30f, 0.34f, 0.32f, 1f);
                    upperWallTint = new Color(0.36f, 0.49f, 0.50f, 1f);
                    sideWallTint = new Color(0.34f, 0.44f, 0.46f, 1f);
                    ceilingTint = new Color(0.20f, 0.25f, 0.27f, 1f);
                    spotColor = new Color(0.95f, 0.88f, 0.72f, 1f);
                    centerFillColor = new Color(0.86f, 0.94f, 0.90f, 1f);
                    centerFillIntensity = 1.15f;
                    centerFillRange = 5.4f;
                    break;

                case SchoolhouseRoomTheme.Library5P:
                    seatCount = 5;
                    roomHalf = 4.00f;
                    ceilingY = 3.25f;
                    chairRadius = 1.58f;
                    rugSize = 4.60f;
                    roomTag = "Library5P";
                    tableName = "PentagonalLibraryTable_5P";
                    tableSides = 5;
                    tableOuterR = 1.48f;
                    feltColor = new Color(0.27f, 0.11f, 0.13f, 1f);
                    ambientColor = new Color(0.185f, 0.155f, 0.135f, 1f);
                    fogColor = new Color(0.048f, 0.036f, 0.030f, 1f);
                    fogDensity = 0.018f;
                    floorTint = new Color(0.58f, 0.44f, 0.33f, 1f);
                    rugTint = new Color(0.46f, 0.18f, 0.14f, 1f);
                    wainscotTint = new Color(0.50f, 0.36f, 0.24f, 1f);
                    upperWallTint = new Color(0.50f, 0.43f, 0.35f, 1f);
                    sideWallTint = new Color(0.46f, 0.39f, 0.32f, 1f);
                    ceilingTint = new Color(0.28f, 0.23f, 0.19f, 1f);
                    spotColor = new Color(1.0f, 0.79f, 0.50f, 1f);
                    centerFillColor = new Color(1.0f, 0.85f, 0.66f, 1f);
                    centerFillIntensity = 1.32f;
                    centerFillRange = 6.8f;
                    break;

                case SchoolhouseRoomTheme.CouncilHall6P:
                default:
                    seatCount = 6;
                    roomHalf = 4.40f;
                    ceilingY = 3.45f;
                    chairRadius = 1.76f;
                    rugSize = 5.20f;
                    roomTag = "CouncilHall6P";
                    tableName = "HexagonalCouncilTable_6P";
                    tableSides = 6;
                    tableOuterR = 1.62f;
                    feltColor = new Color(0.15f, 0.16f, 0.19f, 1f);
                    ambientColor = new Color(0.145f, 0.155f, 0.195f, 1f);
                    fogColor = new Color(0.026f, 0.034f, 0.064f, 1f);
                    fogDensity = 0.016f;
                    floorTint = new Color(0.48f, 0.40f, 0.34f, 1f);
                    rugTint = new Color(0.52f, 0.13f, 0.16f, 1f);
                    wainscotTint = new Color(0.36f, 0.26f, 0.20f, 1f);
                    upperWallTint = new Color(0.34f, 0.39f, 0.50f, 1f);
                    sideWallTint = new Color(0.32f, 0.36f, 0.46f, 1f);
                    ceilingTint = new Color(0.21f, 0.23f, 0.29f, 1f);
                    spotColor = new Color(1.0f, 0.84f, 0.60f, 1f);
                    centerFillColor = new Color(0.98f, 0.89f, 0.78f, 1f);
                    centerFillIntensity = 1.45f;
                    centerFillRange = 7.8f;
                    break;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            GameObject envRoot = new GameObject($"SchoolhouseEnvironment_{roomTag}");
            var bindings = new RoomAtmosphereBindings();

            // 1. 定制正多边形胡桃木牌桌、中央调和阵、避让全部牌区的顶点灯具与三色温主光
            BuildPolygonalCardTable(envRoot.transform, tableName, roomTag, tableSides, tableOuterR, feltColor, isRoundPedestal: seatCount == 3);
            BuildMultiPlayerCenterMatAndLamps(
                envRoot.transform, seatCount, tableOuterR, includePreservationMat,
                spotColor, centerFillColor, centerFillIntensity, centerFillRange,
                out bindings.DeskLampLight, out bindings.OilLampLight);

            // 2. 360° 全向围合定制尺幅建筑硬装 + 复古南门
            float winMinX = roomHalf * 0.08f;
            float winMaxX = roomHalf * 0.54f;
            float winMinY = 0.12f;
            float winMaxY = Mathf.Min(ceilingY - 0.52f, 2.52f);
            BuildThemedRoomArchitecture(
                envRoot.transform, roomTag, roomHalf, ceilingY, rugSize,
                winMinX, winMaxX, winMinY, winMaxY,
                floorTint, rugTint, wainscotTint, upperWallTint, sideWallTint, ceilingTint);

            // 3. 北墙真镂空月光高窗、冷月细雨、树影与丁达尔光束
            BuildThemedMoonlightWindow(envRoot.transform, roomHalf, winMinX, winMaxX, winMinY, winMaxY, out bindings.WindowBranchPivot);

            // 4. N 把极坐标对称木椅、N 名落座 VRM 校园角色与专属主题家具陈设
            BuildThemedFurnitureAndSeats(
                envRoot.transform, theme, seatCount, roomHalf, ceilingY, chairRadius,
                winMinX, winMinY, holdCardsOnStart, includeSeatedStudents, out bindings.CabinetCandleLight);

            // 5. 室内微尘粒子
            BuildFloatingDustParticles(envRoot.transform);

            return bindings;
        }

        /// <summary>
        /// 构建实体胡桃木正 K 边形牌桌（3P 正圆 K=36 + 三爪立柱 / 5P 正五边形 K=5 + 五顶点车旋腿 / 6P 正六边形 K=6 + 六顶点车旋腿），
        /// 保证 0 号位南向为平整直边、桌面牌布严格齐平 Y = 0.000f、外圈胡桃木围框高出 4mm 且严密镶嵌黄铜线脚。
        /// </summary>
        private static void BuildPolygonalCardTable(
            Transform parent,
            string tableName,
            string roomTag,
            int sides,
            float outerRadius,
            Color feltTint,
            bool isRoundPedestal)
        {
            GameObject tableRoot = new GameObject(tableName);
            tableRoot.transform.SetParent(parent, false);

            Material walnutTopMat = CreatePbrMaterial(
                RoomMaterialsDir + "/SquareTable_WalnutTop.mat",
                ModelsDir + "/wooden_table_02/textures/wooden_table_02_diff_1k.jpg",
                ModelsDir + "/wooden_table_02/textures/wooden_table_02_nor_gl_1k.exr",
                new Color(0.68f, 0.56f, 0.46f, 1f), 0.30f, 0.04f, new Vector2(1.6f, 1.6f));

            Material walnutDarkMat = CreatePbrMaterial(
                RoomMaterialsDir + "/SquareTable_WalnutDark.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                new Color(0.48f, 0.38f, 0.31f, 1f), 0.24f, 0.04f, new Vector2(1.4f, 1.4f));

            Material brassMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/SquareTable_AntiqueBrass.mat", "Standard",
                new Color(0.66f, 0.52f, 0.27f, 1f), 0.68f, 0.78f);

            Material feltMat = CreatePbrMaterial(
                $"{RoomMaterialsDir}/TableFelt_{roomTag}.mat",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_diff_1k.jpg",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_nor_gl_1k.jpg",
                feltTint, 0.12f, 0.01f, new Vector2(3.4f, 3.4f));

            Mesh polyMesh = GetOrBuildPolygonPrismMesh(sides);
            const float rimWidth = 0.11f;
            float halfAngleRad = Mathf.PI / sides;
            float cosHalf = Mathf.Cos(halfAngleRad);
            float sinHalf = Mathf.Sin(halfAngleRad);
            float outerInRadius = outerRadius * cosHalf;
            float feltInRadius = outerInRadius - rimWidth;
            float feltOuterRadius = feltInRadius / cosHalf;

            // 1. 实木承重底板与下层阶梯线脚
            CreateMeshObject("TableTopCoreSlab", tableRoot.transform, polyMesh, walnutDarkMat,
                new Vector3(0f, -0.032f, 0f), Quaternion.identity,
                new Vector3(outerRadius - 0.02f, 0.056f, outerRadius - 0.02f));

            CreateMeshObject("TableTopLowerLip", tableRoot.transform, polyMesh, walnutDarkMat,
                new Vector3(0f, -0.064f, 0f), Quaternion.identity,
                new Vector3(outerRadius - 0.055f, 0.020f, outerRadius - 0.055f));

            // 2. 嵌入式提花牌布（顶面精确 Y = 0.000f）
            CreateMeshObject("TableSurfacePad", tableRoot.transform, polyMesh, feltMat,
                new Vector3(0f, -0.003f, 0f), Quaternion.identity,
                new Vector3(feltOuterRadius + 0.006f, 0.006f, feltOuterRadius + 0.006f));

            // 3. 正 K 边形实木围框（高出牌布 4mm）与内缘黄铜细镶线
            float rimCenterIn = (outerInRadius + feltInRadius) * 0.5f;
            float rimSegLen = 2f * outerRadius * sinHalf + (sides <= 6 ? 0.018f : 0.012f);
            float inlayIn = feltInRadius + 0.005f;
            float inlayLen = 2f * (inlayIn / cosHalf) * sinHalf + 0.010f;
            float stepDeg = 360f / sides;

            for (int s = 0; s < sides; s++)
            {
                Quaternion rot = Quaternion.Euler(0f, s * stepDeg, 0f);
                var rail = CreateBox($"RimRail_{s}", tableRoot.transform,
                    rot * new Vector3(0f, -0.020f, -rimCenterIn),
                    new Vector3(rimSegLen, 0.048f, rimWidth), walnutTopMat);
                rail.transform.rotation = rot;

                var inlay = CreateBox($"BrassInlay_{s}", tableRoot.transform,
                    rot * new Vector3(0f, 0.0042f, -inlayIn),
                    new Vector3(inlayLen, 0.003f, 0.010f), brassMat);
                inlay.transform.rotation = rot;
            }

            if (isRoundPedestal)
            {
                // 3P 正圆药剂桌：圆形围裙 + 中央雕花车旋立柱 + 60°/180°/300° 三爪实木支脚（严格错开 0°/120°/240° 三把座椅）
                CreateMeshObject("RoundApronBand", tableRoot.transform, polyMesh, walnutDarkMat,
                    new Vector3(0f, -0.125f, 0f), Quaternion.identity,
                    new Vector3(outerRadius - 0.14f, 0.112f, outerRadius - 0.14f));

                var colUpper = CreateNoColliderPrimitive(PrimitiveType.Cylinder, "PedestalCapital", tableRoot.transform);
                colUpper.transform.position = new Vector3(0f, -0.22f, 0f);
                colUpper.transform.localScale = new Vector3(0.32f, 0.08f, 0.32f);
                colUpper.GetComponent<MeshRenderer>().sharedMaterial = walnutDarkMat;

                var colShaft = CreateNoColliderPrimitive(PrimitiveType.Cylinder, "PedestalShaft", tableRoot.transform);
                colShaft.transform.position = new Vector3(0f, -0.49f, 0f);
                colShaft.transform.localScale = new Vector3(0.22f, 0.24f, 0.22f);
                colShaft.GetComponent<MeshRenderer>().sharedMaterial = walnutTopMat;

                var colRing = CreateNoColliderPrimitive(PrimitiveType.Cylinder, "PedestalBrassRing", tableRoot.transform);
                colRing.transform.position = new Vector3(0f, -0.46f, 0f);
                colRing.transform.localScale = new Vector3(0.255f, 0.022f, 0.255f);
                colRing.GetComponent<MeshRenderer>().sharedMaterial = brassMat;

                var colBase = CreateNoColliderPrimitive(PrimitiveType.Cylinder, "PedestalBaseHub", tableRoot.transform);
                colBase.transform.position = new Vector3(0f, -0.71f, 0f);
                colBase.transform.localScale = new Vector3(0.34f, 0.075f, 0.34f);
                colBase.GetComponent<MeshRenderer>().sharedMaterial = walnutDarkMat;

                float[] clawAngles = { 60f, 180f, 300f };
                for (int i = 0; i < clawAngles.Length; i++)
                {
                    Quaternion rot = Quaternion.Euler(0f, clawAngles[i], 0f);
                    var claw = CreateBox($"PedestalClaw_{i}", tableRoot.transform,
                        rot * new Vector3(0f, -0.745f, -0.34f),
                        new Vector3(0.088f, 0.086f, 0.62f), walnutTopMat);
                    claw.transform.rotation = rot * Quaternion.Euler(-12f, 0f, 0f);

                    var paw = CreateBox($"PedestalClawBrass_{i}", tableRoot.transform,
                        rot * new Vector3(0f, FloorY + 0.024f, -0.62f),
                        new Vector3(0.098f, 0.048f, 0.11f), brassMat);
                    paw.transform.rotation = rot;
                }
            }
            else
            {
                // 5P / 6P 正多边形桌：K 面围板 + 黄铜抽屉拉手 + K 根顶点车旋方锥桌腿 + K 辐放射状拉撑
                float apronIn = outerInRadius - 0.145f;
                float apronLen = 2f * (apronIn / cosHalf) * sinHalf - 0.04f;
                const float apronH = 0.118f;
                const float apronY = -0.129f;
                float legVertexR = outerRadius - 0.175f;
                const float stretcherY = -0.645f;

                for (int s = 0; s < sides; s++)
                {
                    Quaternion sideRot = Quaternion.Euler(0f, s * stepDeg, 0f);
                    var skirt = CreateBox($"TableApron_{s}", tableRoot.transform,
                        sideRot * new Vector3(0f, apronY, -apronIn),
                        new Vector3(apronLen, apronH, 0.046f), walnutDarkMat);
                    skirt.transform.rotation = sideRot;

                    var pullPlate = CreateBox($"DrawerPull_{s}", tableRoot.transform,
                        sideRot * new Vector3(0f, apronY, -apronIn - 0.032f),
                        new Vector3(0.11f, 0.032f, 0.010f), brassMat);
                    pullPlate.transform.rotation = sideRot;

                    // 桌腿落在每两个相邻席位之间的多边形顶点处，完全避开全部座椅腿部空间
                    Quaternion vRot = Quaternion.Euler(0f, (s + 0.5f) * stepDeg, 0f);
                    Vector3 vPos = vRot * new Vector3(0f, 0f, -legVertexR);
                    float lx = vPos.x;
                    float lz = vPos.z;

                    var cap = CreateBox($"TableLegCapital_{s}", tableRoot.transform, new Vector3(lx, -0.130f, lz), new Vector3(0.116f, 0.140f, 0.116f), walnutTopMat);
                    cap.transform.rotation = vRot;
                    var uCol = CreateBox($"TableLegUpperCollar_{s}", tableRoot.transform, new Vector3(lx, -0.214f, lz), new Vector3(0.126f, 0.028f, 0.126f), walnutDarkMat);
                    uCol.transform.rotation = vRot;
                    var shaft = CreateBox($"TableLegShaft_{s}", tableRoot.transform, new Vector3(lx, -0.452f, lz), new Vector3(0.092f, 0.448f, 0.092f), walnutTopMat);
                    shaft.transform.rotation = vRot;
                    var lCol = CreateBox($"TableLegLowerCollar_{s}", tableRoot.transform, new Vector3(lx, -0.688f, lz), new Vector3(0.104f, 0.024f, 0.104f), walnutDarkMat);
                    lCol.transform.rotation = vRot;
                    var foot = CreateBox($"TableLegFoot_{s}", tableRoot.transform, new Vector3(lx, -0.742f, lz), new Vector3(0.076f, 0.084f, 0.076f), walnutTopMat);
                    foot.transform.rotation = vRot;
                    var fer = CreateBox($"TableLegBrassFerrule_{s}", tableRoot.transform, new Vector3(lx, FloorY + 0.022f, lz), new Vector3(0.082f, 0.044f, 0.082f), brassMat);
                    fer.transform.rotation = vRot;

                    // 顶点拉撑辐射至中心枢纽
                    var spoke = CreateBox($"RadialStretcher_{s}", tableRoot.transform,
                        vRot * new Vector3(0f, stretcherY, -legVertexR * 0.5f),
                        new Vector3(0.052f, 0.044f, legVertexR - 0.06f), walnutDarkMat);
                    spoke.transform.rotation = vRot;
                }

                CreateMeshObject("StretcherCenterHub", tableRoot.transform, polyMesh, walnutTopMat,
                    new Vector3(0f, stretcherY + 0.010f, 0f), Quaternion.identity,
                    new Vector3(0.24f, 0.084f, 0.24f));
                CreateMeshObject("StretcherHubFinial", tableRoot.transform, polyMesh, brassMat,
                    new Vector3(0f, stretcherY + 0.068f, 0f), Quaternion.identity,
                    new Vector3(0.10f, 0.042f, 0.10f));
            }
        }

        private static Mesh GetOrBuildPolygonPrismMesh(int sides)
        {
            string meshPath = $"{RoomMaterialsDir}/PolyPrism_K{sides}.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = $"PolyPrism_K{sides}" };
            else mesh.Clear();

            var verts = new List<Vector3>(sides * 6 + 2);
            var uvs = new List<Vector2>(sides * 6 + 2);
            var tris = new List<int>(sides * 12);

            var ringX = new float[sides];
            var ringZ = new float[sides];
            float step = 360f / sides;
            for (int i = 0; i < sides; i++)
            {
                // 顶点偏移半步使 0 号边精准朝向 -Z（正南平直边）
                float rad = (i + 0.5f) * step * Mathf.Deg2Rad;
                ringX[i] = -Mathf.Sin(rad);
                ringZ[i] = -Mathf.Cos(rad);
            }

            // 顶面圆盘 (+Y)
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, 0.5f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int topStart = verts.Count;
            for (int i = 0; i < sides; i++)
            {
                verts.Add(new Vector3(ringX[i], 0.5f, ringZ[i]));
                uvs.Add(new Vector2(ringX[i] * 0.5f + 0.5f, ringZ[i] * 0.5f + 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 v1 = verts[topStart + i] - verts[topCenter];
                Vector3 v2 = verts[topStart + next] - verts[topCenter];
                if (Vector3.Cross(v1, v2).y >= 0f)
                {
                    tris.Add(topCenter); tris.Add(topStart + i); tris.Add(topStart + next);
                }
                else
                {
                    tris.Add(topCenter); tris.Add(topStart + next); tris.Add(topStart + i);
                }
            }

            // 底面圆盘 (-Y)
            int botCenter = verts.Count;
            verts.Add(new Vector3(0f, -0.5f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int botStart = verts.Count;
            for (int i = 0; i < sides; i++)
            {
                verts.Add(new Vector3(ringX[i], -0.5f, ringZ[i]));
                uvs.Add(new Vector2(ringX[i] * 0.5f + 0.5f, ringZ[i] * 0.5f + 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 v1 = verts[botStart + i] - verts[botCenter];
                Vector3 v2 = verts[botStart + next] - verts[botCenter];
                if (Vector3.Cross(v1, v2).y <= 0f)
                {
                    tris.Add(botCenter); tris.Add(botStart + i); tris.Add(botStart + next);
                }
                else
                {
                    tris.Add(botCenter); tris.Add(botStart + next); tris.Add(botStart + i);
                }
            }

            // K 面垂直侧壁（向外法线）
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 b0 = new Vector3(ringX[i], -0.5f, ringZ[i]);
                Vector3 t0 = new Vector3(ringX[i],  0.5f, ringZ[i]);
                Vector3 t1 = new Vector3(ringX[next],  0.5f, ringZ[next]);
                Vector3 b1 = new Vector3(ringX[next], -0.5f, ringZ[next]);
                Vector3 outward = new Vector3(ringX[i] + ringX[next], 0f, ringZ[i] + ringZ[next]).normalized;
                float u0 = i / (float)sides;
                float u1 = (i + 1) / (float)sides;
                AddOrientedQuad(verts, uvs, tris, b0, t0, t1, b1,
                    new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f), outward);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            if (isNew) AssetDatabase.CreateAsset(mesh, meshPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static GameObject CreateMeshObject(
            string name,
            Transform parent,
            Mesh mesh,
            Material mat,
            Vector3 pos,
            Quaternion rot,
            Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static void BuildMultiPlayerCenterMatAndLamps(
            Transform parent,
            int seatCount,
            float tableOuterR,
            bool includePreservationMat,
            Color spotColor,
            Color centerFillColor,
            float centerFillIntensity,
            float centerFillRange,
            out Light deskLampLight,
            out Light oilLampLight)
        {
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
                matQuad.transform.position = new Vector3(0f, 0.004f, 0f);
                matQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                matQuad.transform.localScale = new Vector3(0.42f, 0.60f, 1f);
                matQuad.GetComponent<MeshRenderer>().sharedMaterial = presMat;
            }

            // 将台灯与油灯精准落在相邻席位之间的空闲多边形顶点区（避开所有 3/5/6 席牌区）
            float propR = tableOuterR - 0.22f;
            float lampAngle = seatCount == 3 ? 180f : (seatCount == 5 ? 180f : 150f);
            float oilAngle = seatCount == 3 ? 60f : (seatCount == 5 ? 252f : 210f);
            Vector3 lampVec = Quaternion.Euler(0f, lampAngle, 0f) * new Vector3(0f, 0f, -propR);
            Vector3 oilVec = Quaternion.Euler(0f, oilAngle, 0f) * new Vector3(0f, 0f, -propR);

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
                lamp.transform.rotation = Quaternion.Euler(0f, lampAngle, 0f);
                ApplyMaterialRecursive(lamp, lampMat);
                NormalizeModelToHeightAndBottomY(lamp, targetHeightY: 0.50f, targetBottomY: 0.0f, centerXZ: new Vector2(lampVec.x, lampVec.z));
            }

            GameObject lampLightGo = new GameObject("DeskLampSpotLight");
            lampLightGo.transform.SetParent(parent, false);
            lampLightGo.transform.position = new Vector3(lampVec.x * 0.78f, 1.24f, lampVec.z * 0.78f);
            lampLightGo.transform.LookAt(Vector3.zero);
            deskLampLight = lampLightGo.AddComponent<Light>();
            deskLampLight.type = LightType.Spot;
            deskLampLight.color = spotColor;
            deskLampLight.intensity = seatCount >= 5 ? 2.65f : 2.35f;
            deskLampLight.range = seatCount >= 5 ? 10.5f : 8.5f;
            deskLampLight.spotAngle = seatCount >= 5 ? 132f : 122f;
            deskLampLight.shadows = LightShadows.Soft;
            deskLampLight.shadowStrength = 0.68f;

            GameObject centerFillGo = new GameObject("TableCenterWarmLight");
            centerFillGo.transform.SetParent(parent, false);
            centerFillGo.transform.position = new Vector3(0f, 1.48f, 0f);
            var centerFill = centerFillGo.AddComponent<Light>();
            centerFill.type = LightType.Point;
            centerFill.color = centerFillColor;
            centerFill.intensity = centerFillIntensity;
            centerFill.range = centerFillRange;
            centerFill.shadows = LightShadows.None;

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
                NormalizeModelToHeightAndBottomY(oil, targetHeightY: 0.32f, targetBottomY: 0.0f, centerXZ: new Vector2(oilVec.x, oilVec.z));
            }

            GameObject oilLightGo = new GameObject("OilLampPointLight");
            oilLightGo.transform.SetParent(parent, false);
            oilLightGo.transform.position = new Vector3(oilVec.x, 0.36f, oilVec.z);
            oilLampLight = oilLightGo.AddComponent<Light>();
            oilLampLight.type = LightType.Point;
            oilLampLight.color = new Color(1.0f, 0.62f, 0.28f, 1f);
            oilLampLight.intensity = 1.55f;
            oilLampLight.range = 4.6f;
            oilLampLight.shadows = LightShadows.None;

            GameObject moonDirGo = new GameObject("MoonlightDirectional");
            moonDirGo.transform.SetParent(parent, false);
            moonDirGo.transform.rotation = Quaternion.Euler(44f, 24f, 0f);
            var moonDir = moonDirGo.AddComponent<Light>();
            moonDir.type = LightType.Directional;
            moonDir.color = new Color(0.45f, 0.62f, 0.88f, 1f);
            moonDir.intensity = 0.30f;
            moonDir.shadows = LightShadows.None;

            // 其余空闲顶点点缀桌缘微叙事小物（完全避开所有席位出牌区）
            GameObject trinketRoot = new GameObject("SeatStoryTrinkets");
            trinketRoot.transform.SetParent(parent, false);
            float stepDeg = 360f / seatCount;
            for (int k = 0; k < seatCount; k++)
            {
                float vAngle = (k + 0.5f) * stepDeg;
                if (Mathf.Abs(Mathf.DeltaAngle(vAngle, lampAngle)) < 5f
                    || Mathf.Abs(Mathf.DeltaAngle(vAngle, oilAngle)) < 5f)
                {
                    continue;
                }
                Vector3 p = Quaternion.Euler(0f, vAngle, 0f) * new Vector3(0f, 0f, -propR);
                if (k % 3 == 0)
                {
                    BuildGlowingApothecaryVials(trinketRoot.transform, $"TableVertexVials_{k}", new Vector3(p.x, 0.001f, p.z), scale: 0.55f);
                }
                else if (k % 3 == 1)
                {
                    PlaceModelByMaxExtent(trinketRoot.transform, $"TableVertexClipboard_{k}", "clipboard",
                        targetMaxExtent: 0.16f, bottomY: 0.001f, centerXZ: new Vector2(p.x, p.z),
                        eulerDeg: new Vector3(0f, vAngle + 28f, 0f),
                        tint: new Color(0.84f, 0.78f, 0.70f, 1f), smoothness: 0.25f);
                }
                else
                {
                    PlaceModelByHeight(trinketRoot.transform, $"TableVertexCandle_{k}", "brass_candleholders",
                        targetHeight: 0.19f, bottomY: 0.001f, centerXZ: new Vector2(p.x, p.z), yawDeg: vAngle,
                        tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.58f, metallic: 0.65f);
                }
            }
        }

        private static void BuildThemedRoomArchitecture(
            Transform parent,
            string roomTag,
            float roomHalf,
            float ceilingY,
            float rugSize,
            float winMinX, float winMaxX, float winMinY, float winMaxY,
            Color floorTint, Color rugTint, Color wainscotTint, Color upperWallTint, Color sideWallTint, Color ceilingTint)
        {
            GameObject archRoot = new GameObject("RoomArchitecture");
            archRoot.transform.SetParent(parent, false);

            Material woodFloorMat = CreatePbrMaterial(
                $"{RoomMaterialsDir}/{roomTag}_WoodFloor.mat",
                TexturesDir + "/old_wood_floor/old_wood_floor_diff_1k.jpg",
                TexturesDir + "/old_wood_floor/old_wood_floor_nor_gl_1k.jpg",
                floorTint, 0.26f, 0.02f, new Vector2(roomHalf, roomHalf));

            Material rugMat = CreatePbrMaterial(
                $"{RoomMaterialsDir}/{roomTag}_Rug.mat",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_diff_1k.jpg",
                TexturesDir + "/quatrefoil_jacquard_fabric/quatrefoil_jacquard_fabric_nor_gl_1k.jpg",
                rugTint, 0.08f, 0.0f, new Vector2(3.8f, 3.8f));

            Material rugTrimMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/AntiqueRugTrim.mat", "Standard",
                new Color(0.38f, 0.29f, 0.15f, 1f), 0.16f, 0.22f);

            Material wainscotMat = CreatePbrMaterial(
                $"{RoomMaterialsDir}/{roomTag}_Wainscot.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                wainscotTint, 0.28f, 0.04f, new Vector2(3.6f, 1.4f));

            Material trimWoodMat = CreatePbrMaterial(
                RoomMaterialsDir + "/DarkTimberTrim_CC0.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                new Color(0.30f, 0.22f, 0.16f, 1f), 0.32f, 0.05f, new Vector2(2.0f, 1.0f));

            Material upperWallMat = CreatePbrMaterial(
                $"{RoomMaterialsDir}/{roomTag}_UpperWall.mat",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_diff_1k.jpg",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_nor_gl_1k.jpg",
                upperWallTint, 0.08f, 0.0f, new Vector2(3.0f, 1.8f));

            Material sideWallpaperMat = CreatePbrMaterial(
                $"{RoomMaterialsDir}/{roomTag}_SideWallpaper.mat",
                TexturesDir + "/decrepit_wallpaper/decrepit_wallpaper_diff_1k.jpg",
                TexturesDir + "/decrepit_wallpaper/decrepit_wallpaper_nor_gl_1k.jpg",
                sideWallTint, 0.08f, 0.0f, new Vector2(3.6f, 1.8f));

            Material ceilingMat = CreatePbrMaterial(
                $"{RoomMaterialsDir}/{roomTag}_Ceiling.mat",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_diff_1k.jpg",
                TexturesDir + "/blue_plaster_wall/blue_plaster_wall_nor_gl_1k.jpg",
                ceilingTint, 0.05f, 0.0f, new Vector2(3.5f, 3.5f));

            float roomSpan = roomHalf * 2f;
            float minX = -roomHalf;
            float maxX = roomHalf;
            float minZ = -roomHalf;
            float maxZ = roomHalf;
            float wainscotTopY = 0.60f;
            float wainscotH = wainscotTopY - FloorY;
            float upperH = ceilingY - wainscotTopY;
            float wallT = 0.18f;

            // 1. 地板与中心对称提花地毯
            CreateBox("RoomFloor", archRoot.transform,
                new Vector3(0f, FloorY - 0.05f, 0f),
                new Vector3(roomSpan + 0.6f, 0.10f, roomSpan + 0.6f), woodFloorMat);

            CreateBox("AntiqueRugBase", archRoot.transform,
                new Vector3(0f, FloorY + 0.004f, 0f),
                new Vector3(rugSize, 0.008f, rugSize), rugTrimMat);
            CreateBox("AntiqueRugCenter", archRoot.transform,
                new Vector3(0f, FloorY + 0.007f, 0f),
                new Vector3(rugSize - 0.20f, 0.008f, rugSize - 0.20f), rugMat);

            // 2. 北墙（开窗洞）
            float backZ = maxZ + wallT * 0.5f;
            float leftSpanW = winMinX - minX;
            float leftSpanX = (minX + winMinX) * 0.5f;
            CreateBox("BackWall_LeftWainscot", archRoot.transform,
                new Vector3(leftSpanX, FloorY + wainscotH * 0.5f, backZ), new Vector3(leftSpanW, wainscotH, wallT), wainscotMat);
            CreateBox("BackWall_LeftUpper", archRoot.transform,
                new Vector3(leftSpanX, wainscotTopY + upperH * 0.5f, backZ), new Vector3(leftSpanW, upperH, wallT), upperWallMat);

            float rightSpanW = maxX - winMaxX;
            float rightSpanX = (winMaxX + maxX) * 0.5f;
            CreateBox("BackWall_RightWainscot", archRoot.transform,
                new Vector3(rightSpanX, FloorY + wainscotH * 0.5f, backZ), new Vector3(rightSpanW, wainscotH, wallT), wainscotMat);
            CreateBox("BackWall_RightUpper", archRoot.transform,
                new Vector3(rightSpanX, wainscotTopY + upperH * 0.5f, backZ), new Vector3(rightSpanW, upperH, wallT), upperWallMat);

            float winW = winMaxX - winMinX;
            float winMidX = (winMinX + winMaxX) * 0.5f;
            float belowH = winMinY - FloorY;
            CreateBox("BackWall_BelowWindow", archRoot.transform,
                new Vector3(winMidX, FloorY + belowH * 0.5f, backZ), new Vector3(winW, belowH, wallT), wainscotMat);
            float aboveH = ceilingY - winMaxY;
            CreateBox("BackWall_AboveWindow", archRoot.transform,
                new Vector3(winMidX, winMaxY + aboveH * 0.5f, backZ), new Vector3(winW, aboveH, wallT), upperWallMat);

            CreateBox("BackChairRail_Left", archRoot.transform,
                new Vector3(leftSpanX, wainscotTopY, maxZ - 0.025f), new Vector3(leftSpanW, 0.065f, 0.055f), trimWoodMat);
            CreateBox("BackChairRail_Right", archRoot.transform,
                new Vector3(rightSpanX, wainscotTopY, maxZ - 0.025f), new Vector3(rightSpanW, 0.065f, 0.055f), trimWoodMat);
            CreateBox("BackBaseboard", archRoot.transform,
                new Vector3(0f, FloorY + 0.075f, maxZ - 0.02f), new Vector3(roomSpan, 0.15f, 0.045f), trimWoodMat);

            // 3. 东西两侧墙
            float leftWallX = minX - wallT * 0.5f;
            float rightWallX = maxX + wallT * 0.5f;
            CreateBox("LeftWall_Wainscot", archRoot.transform,
                new Vector3(leftWallX, FloorY + wainscotH * 0.5f, 0f), new Vector3(wallT, wainscotH, roomSpan), wainscotMat);
            CreateBox("LeftWall_Upper", archRoot.transform,
                new Vector3(leftWallX, wainscotTopY + upperH * 0.5f, 0f), new Vector3(wallT, upperH, roomSpan), sideWallpaperMat);
            CreateBox("LeftChairRail", archRoot.transform,
                new Vector3(minX + 0.025f, wainscotTopY, 0f), new Vector3(0.055f, 0.065f, roomSpan), trimWoodMat);
            CreateBox("LeftBaseboard", archRoot.transform,
                new Vector3(minX + 0.02f, FloorY + 0.075f, 0f), new Vector3(0.045f, 0.15f, roomSpan), trimWoodMat);

            CreateBox("RightWall_Wainscot", archRoot.transform,
                new Vector3(rightWallX, FloorY + wainscotH * 0.5f, 0f), new Vector3(wallT, wainscotH, roomSpan), wainscotMat);
            CreateBox("RightWall_Upper", archRoot.transform,
                new Vector3(rightWallX, wainscotTopY + upperH * 0.5f, 0f), new Vector3(wallT, upperH, roomSpan), sideWallpaperMat);
            CreateBox("RightChairRail", archRoot.transform,
                new Vector3(maxX - 0.025f, wainscotTopY, 0f), new Vector3(0.055f, 0.065f, roomSpan), trimWoodMat);
            CreateBox("RightBaseboard", archRoot.transform,
                new Vector3(maxX - 0.02f, FloorY + 0.075f, 0f), new Vector3(0.045f, 0.15f, roomSpan), trimWoodMat);

            // 4. 南墙 + 双开旧校舍长廊木门 + 天花板
            float frontZ = minZ - wallT * 0.5f;
            CreateBox("FrontWall_Wainscot", archRoot.transform,
                new Vector3(0f, FloorY + wainscotH * 0.5f, frontZ), new Vector3(roomSpan + 0.4f, wainscotH, wallT), wainscotMat);
            CreateBox("FrontWall_Upper", archRoot.transform,
                new Vector3(0f, wainscotTopY + upperH * 0.5f, frontZ), new Vector3(roomSpan + 0.4f, upperH, wallT), upperWallMat);
            CreateBox("FrontChairRail", archRoot.transform,
                new Vector3(0f, wainscotTopY, minZ + 0.025f), new Vector3(roomSpan, 0.065f, 0.055f), trimWoodMat);
            CreateBox("FrontBaseboard", archRoot.transform,
                new Vector3(0f, FloorY + 0.075f, minZ + 0.02f), new Vector3(roomSpan, 0.15f, 0.045f), trimWoodMat);

            BuildSouthHallwayDoorAtZ(archRoot.transform, trimWoodMat, wainscotMat, minZ + 0.03f);

            CreateBox("RoomCeiling", archRoot.transform,
                new Vector3(0f, ceilingY + 0.06f, 0f), new Vector3(roomSpan + 0.6f, 0.12f, roomSpan + 0.6f), ceilingMat);

            // 5. 四角与中段立柱、顶梁与四壁阴角线
            float fullH = ceilingY - FloorY;
            float pilasterY = (FloorY + ceilingY) * 0.5f;
            Vector3[] pilasterPositions =
            {
                new Vector3(minX + 0.08f, pilasterY, maxZ - 0.08f),
                new Vector3(maxX - 0.08f, pilasterY, maxZ - 0.08f),
                new Vector3(minX + 0.08f, pilasterY, minZ + 0.08f),
                new Vector3(maxX - 0.08f, pilasterY, minZ + 0.08f),
                new Vector3(-roomHalf * 0.38f, pilasterY, maxZ - 0.05f),
                new Vector3(-1.18f, pilasterY, minZ + 0.05f),
                new Vector3( 1.18f, pilasterY, minZ + 0.05f),
                new Vector3(minX + 0.06f, pilasterY, 0.0f),
                new Vector3(maxX - 0.06f, pilasterY, 0.0f)
            };
            for (int i = 0; i < pilasterPositions.Length; i++)
            {
                CreateBox($"TimberPilaster_{i}", archRoot.transform,
                    pilasterPositions[i], new Vector3(0.15f, fullH, 0.15f), trimWoodMat);
            }

            float[] beamFracs = { -0.60f, -0.20f, 0.20f, 0.60f };
            for (int i = 0; i < beamFracs.Length; i++)
            {
                CreateBox($"CeilingBeam_{i}", archRoot.transform,
                    new Vector3(0f, ceilingY - 0.11f, roomHalf * beamFracs[i]),
                    new Vector3(roomSpan, 0.22f, 0.18f), trimWoodMat);
            }
            CreateBox("CrownMolding_North", archRoot.transform, new Vector3(0f, ceilingY - 0.06f, maxZ - 0.06f), new Vector3(roomSpan, 0.12f, 0.12f), trimWoodMat);
            CreateBox("CrownMolding_South", archRoot.transform, new Vector3(0f, ceilingY - 0.06f, minZ + 0.06f), new Vector3(roomSpan, 0.12f, 0.12f), trimWoodMat);
            CreateBox("CrownMolding_West",  archRoot.transform, new Vector3(minX + 0.06f, ceilingY - 0.06f, 0f), new Vector3(0.12f, 0.12f, roomSpan), trimWoodMat);
            CreateBox("CrownMolding_East",  archRoot.transform, new Vector3(maxX - 0.06f, ceilingY - 0.06f, 0f), new Vector3(0.12f, 0.12f, roomSpan), trimWoodMat);
        }

        private static void BuildSouthHallwayDoorAtZ(Transform parent, Material trimWoodMat, Material panelWoodMat, float zWall)
        {
            GameObject doorRoot = new GameObject("SouthHallwayDoor");
            doorRoot.transform.SetParent(parent, false);

            Material brassMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/DoorBrassHardware.mat", "Standard",
                new Color(0.76f, 0.62f, 0.34f, 1f), 0.72f, 0.85f);
            Material transomGlassMat = CreateOrLoadMaterial(
                RoomMaterialsDir + "/DoorTransomGlass.mat", "Standard",
                new Color(0.18f, 0.24f, 0.32f, 1f), 0.78f, 0.12f);

            const float doorW = 1.38f;
            const float doorH = 2.18f;
            const float transomH = 0.42f;

            CreateBox("DoorJamb_L", doorRoot.transform, new Vector3(-doorW * 0.5f - 0.05f, FloorY + (doorH + transomH) * 0.5f, zWall + 0.02f), new Vector3(0.11f, doorH + transomH, 0.11f), trimWoodMat);
            CreateBox("DoorJamb_R", doorRoot.transform, new Vector3(doorW * 0.5f + 0.05f, FloorY + (doorH + transomH) * 0.5f, zWall + 0.02f), new Vector3(0.11f, doorH + transomH, 0.11f), trimWoodMat);
            CreateBox("DoorHeader", doorRoot.transform, new Vector3(0f, FloorY + doorH + transomH + 0.05f, zWall + 0.03f), new Vector3(doorW + 0.28f, 0.12f, 0.13f), trimWoodMat);
            CreateBox("DoorMidTransomBar", doorRoot.transform, new Vector3(0f, FloorY + doorH, zWall + 0.02f), new Vector3(doorW + 0.08f, 0.08f, 0.10f), trimWoodMat);

            for (int side = -1; side <= 1; side += 2)
            {
                float leafX = side * (doorW * 0.25f);
                float leafW = doorW * 0.485f;
                CreateBox($"DoorLeaf_{side}", doorRoot.transform, new Vector3(leafX, FloorY + doorH * 0.5f, zWall), new Vector3(leafW, doorH - 0.04f, 0.06f), panelWoodMat);
                CreateBox($"DoorPanelTop_{side}", doorRoot.transform, new Vector3(leafX, FloorY + 1.54f, zWall + 0.028f), new Vector3(leafW - 0.16f, 0.78f, 0.025f), trimWoodMat);
                CreateBox($"DoorPanelBot_{side}", doorRoot.transform, new Vector3(leafX, FloorY + 0.62f, zWall + 0.028f), new Vector3(leafW - 0.16f, 0.74f, 0.025f), trimWoodMat);
                CreateBox($"DoorKnobPlate_{side}", doorRoot.transform, new Vector3(side * 0.075f, FloorY + 0.98f, zWall + 0.042f), new Vector3(0.036f, 0.14f, 0.014f), brassMat);
                CreateBox($"DoorKnob_{side}", doorRoot.transform, new Vector3(side * 0.075f, FloorY + 0.98f, zWall + 0.072f), new Vector3(0.032f, 0.032f, 0.046f), brassMat);
            }

            float transomY = FloorY + doorH + transomH * 0.5f;
            CreateBox("DoorTransomGlass", doorRoot.transform, new Vector3(0f, transomY, zWall - 0.005f), new Vector3(doorW - 0.04f, transomH - 0.06f, 0.02f), transomGlassMat);
            for (int c = -1; c <= 1; c++)
            {
                CreateBox($"DoorTransomMullion_{c}", doorRoot.transform, new Vector3(c * 0.34f, transomY, zWall + 0.015f), new Vector3(0.032f, transomH - 0.04f, 0.04f), trimWoodMat);
            }
        }

        private static void BuildThemedMoonlightWindow(
            Transform parent,
            float maxZ,
            float winMinX, float winMaxX, float winMinY, float winMaxY,
            out Transform windowBranchPivot)
        {
            GameObject winRoot = new GameObject("MoonlightLatticeWindow");
            winRoot.transform.SetParent(parent, false);

            float winW = winMaxX - winMinX;
            float winH = winMaxY - winMinY;
            float winMidX = (winMinX + winMaxX) * 0.5f;
            float winMidY = (winMinY + winMaxY) * 0.5f;

            Material frameWoodMat = CreatePbrMaterial(
                RoomMaterialsDir + "/WindowFrameWood.mat",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                TexturesDir + "/dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg",
                new Color(0.24f, 0.18f, 0.14f, 1f), 0.30f, 0.04f);

            const float frameT = 0.08f;
            const float frameD = 0.24f;
            CreateBox("WindowFrame_Left", winRoot.transform, new Vector3(winMinX + frameT * 0.5f, winMidY, maxZ + 0.08f), new Vector3(frameT, winH, frameD), frameWoodMat);
            CreateBox("WindowFrame_Right", winRoot.transform, new Vector3(winMaxX - frameT * 0.5f, winMidY, maxZ + 0.08f), new Vector3(frameT, winH, frameD), frameWoodMat);
            CreateBox("WindowFrame_Top", winRoot.transform, new Vector3(winMidX, winMaxY - frameT * 0.5f, maxZ + 0.08f), new Vector3(winW + 0.14f, frameT + 0.04f, frameD + 0.04f), frameWoodMat);
            CreateBox("WindowSill", winRoot.transform, new Vector3(winMidX, winMinY + 0.025f, maxZ + 0.03f), new Vector3(winW + 0.20f, 0.07f, 0.34f), frameWoodMat);

            for (int c = 1; c <= 2; c++)
            {
                float x = Mathf.Lerp(winMinX + frameT, winMaxX - frameT, c / 3f);
                CreateBox($"WindowMullion_V{c}", winRoot.transform, new Vector3(x, winMidY, maxZ + 0.10f), new Vector3(0.038f, winH - frameT * 1.4f, 0.055f), frameWoodMat);
            }
            for (int r = 1; r <= 3; r++)
            {
                float y = Mathf.Lerp(winMinY + frameT, winMaxY - frameT, r / 4f);
                CreateBox($"WindowMullion_H{r}", winRoot.transform, new Vector3(winMidX, y, maxZ + 0.10f), new Vector3(winW - frameT * 1.4f, 0.038f, 0.055f), frameWoodMat);
            }

            Material glassMat = CreateTransparentStandardMaterial(RoomMaterialsDir + "/WindowGlass.mat", new Color(0.55f, 0.72f, 0.92f, 0.11f), 0.92f, 0.12f);
            GameObject glassPane = CreateNoColliderPrimitive(PrimitiveType.Quad, "WindowGlassPane", winRoot.transform);
            glassPane.transform.position = new Vector3(winMidX, winMidY, maxZ + 0.12f);
            glassPane.transform.localScale = new Vector3(winW - frameT, winH - frameT, 1f);
            var glassMr = glassPane.GetComponent<MeshRenderer>();
            glassMr.sharedMaterial = glassMat;
            glassMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Material skyMat = CreateOrLoadMaterial(RoomMaterialsDir + "/NightSkyBackdrop.mat", "Unlit/Color", new Color(0.032f, 0.058f, 0.125f, 1f), 0f, 0f);
            GameObject skyQuad = CreateNoColliderPrimitive(PrimitiveType.Quad, "ExteriorNightSky", winRoot.transform);
            skyQuad.transform.position = new Vector3(winMidX + 0.10f, winMidY + 0.10f, maxZ + 1.05f);
            skyQuad.transform.localScale = new Vector3(5.2f, 4.4f, 1f);
            var skyMr = skyQuad.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skyMr.receiveShadows = false;

            Material moonDiscMat = CreateParticleMat(RoomMaterialsDir + "/MoonDiscGlowMat.mat", "Legacy Shaders/Particles/Alpha Blended", TexturesDir + "/RoomFx/moon_disc_glow.png", new Color(0.92f, 0.96f, 1.0f, 0.95f));
            GameObject moonQuad = CreateNoColliderPrimitive(PrimitiveType.Quad, "ExteriorMoonDisc", winRoot.transform);
            moonQuad.transform.position = new Vector3(winMidX + 0.20f, winMaxY - 0.54f, maxZ + 0.94f);
            moonQuad.transform.localScale = new Vector3(1.22f, 1.22f, 1f);
            var moonMr = moonQuad.GetComponent<MeshRenderer>();
            moonMr.sharedMaterial = moonDiscMat;
            moonMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            moonMr.receiveShadows = false;

            GameObject branchPivotGo = new GameObject("WindowBranchPivot");
            branchPivotGo.transform.SetParent(winRoot.transform, false);
            branchPivotGo.transform.position = new Vector3(winMaxX + 0.22f, winMaxY - 0.52f, maxZ + 0.56f);
            windowBranchPivot = branchPivotGo.transform;

            Material branchMat = CreateOrLoadMaterial(RoomMaterialsDir + "/BranchSilhouetteMat.mat", "Unlit/Color", new Color(0.018f, 0.026f, 0.045f, 1f), 0f, 0f);
            CreateBranchSegment("MainBranch", windowBranchPivot, new Vector3(-0.48f, -0.18f, 0f), new Vector3(0f, 0f, 18f), new Vector3(1.18f, 0.042f, 0.042f), branchMat);
            CreateBranchSegment("SubBranch_A", windowBranchPivot, new Vector3(-0.56f, -0.02f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.62f, 0.024f, 0.024f), branchMat);
            CreateBranchSegment("SubBranch_B", windowBranchPivot, new Vector3(-0.82f, -0.34f, 0f), new Vector3(0f, 0f, 34f), new Vector3(0.56f, 0.020f, 0.020f), branchMat);

            BuildExteriorRainParticles(winRoot.transform, new Vector3(winMidX, winMaxY + 0.15f, maxZ + 0.42f), winW);

            GameObject moonSpotGo = new GameObject("MoonlightWindowSpotLight");
            moonSpotGo.transform.SetParent(winRoot.transform, false);
            moonSpotGo.transform.position = new Vector3(winMidX + 0.16f, 2.02f, maxZ + 0.78f);
            moonSpotGo.transform.LookAt(new Vector3(0.52f, FloorY, maxZ * 0.35f));
            var moonSpot = moonSpotGo.AddComponent<Light>();
            moonSpot.type = LightType.Spot;
            moonSpot.color = new Color(0.54f, 0.76f, 1.0f, 1f);
            moonSpot.intensity = 3.4f;
            moonSpot.range = 12.0f;
            moonSpot.spotAngle = 48f;
            moonSpot.shadows = LightShadows.None;
            Texture2D cookieTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/RoomFx/window_mullion_cookie.png");
            if (cookieTex != null) moonSpot.cookie = cookieTex;

            Material beamMat = CreateParticleMat(RoomMaterialsDir + "/MoonbeamShaftMat.mat", "Legacy Shaders/Particles/Additive", TexturesDir + "/RoomFx/moonbeam_shaft.png", new Color(0.45f, 0.68f, 1.0f, 0.11f));
            Vector3 beamStart = new Vector3(winMidX, winMidY + 0.12f, maxZ - 0.12f);
            Vector3 beamTarget = new Vector3(0.32f, FloorY + 0.18f, maxZ * 0.16f);
            Vector3 beamDir = (beamTarget - beamStart).normalized;
            Vector3 beamCenter = Vector3.Lerp(beamStart, beamTarget, 0.48f);
            float[] yawOffsets = { -16f, 0f, 16f };
            float[] widths = { 1.75f, 2.05f, 1.65f };
            for (int i = 0; i < yawOffsets.Length; i++)
            {
                GameObject shaft = CreateNoColliderPrimitive(PrimitiveType.Quad, $"MoonbeamShaft_{i}", winRoot.transform);
                shaft.transform.position = beamCenter + new Vector3((i - 1) * 0.14f, 0f, 0f);
                Quaternion baseRot = Quaternion.LookRotation(-Vector3.Cross(Vector3.right, beamDir), -beamDir);
                shaft.transform.rotation = baseRot * Quaternion.Euler(0f, yawOffsets[i], 0f);
                shaft.transform.localScale = new Vector3(widths[i], 3.45f, 1f);
                var mr = shaft.GetComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static void BuildThemedFurnitureAndSeats(
            Transform parent,
            SchoolhouseRoomTheme theme,
            int seatCount,
            float roomHalf,
            float ceilingY,
            float chairRadius,
            float winMinX, float winMinY,
            bool holdCardsOnStart,
            bool includeSeatedStudents,
            out Light cabinetCandleLight)
        {
            GameObject propRoot = new GameObject("RoomFurnitureAndProps");
            propRoot.transform.SetParent(parent, false);

            // A. N 把极坐标对称复古木椅 + N 名落座 VRM 校园角色（0..N-1）
            const float chairHeight = 1.06f;
            const float chairSeatSurfaceY = FloorY + chairHeight * 0.48f;
            float angleStep = 360f / seatCount;
            var seatGroup = includeSeatedStudents ? new GameObject("SeatedStudents") : null;
            if (seatGroup != null) seatGroup.transform.SetParent(propRoot.transform, false);

            for (int seat = 0; seat < seatCount; seat++)
            {
                float yaw = seat * angleStep;
                Vector3 chairWorld = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -chairRadius);
                Vector2 chairXZ = new Vector2(chairWorld.x, chairWorld.z);

                PlaceModelByHeight(propRoot.transform, $"Chair_Seat{seat}", "WoodenChair_01",
                    targetHeight: chairHeight, bottomY: FloorY, centerXZ: chairXZ, yawDeg: yaw,
                    tint: new Color(0.76f, 0.68f, 0.60f, 1f), smoothness: 0.24f);

                if (seatGroup != null)
                {
                    string avatarPath = DefaultMultiSeatAvatarPaths[seat % DefaultMultiSeatAvatarPaths.Length];
                    PlaceSeatedVrmStudent(
                        seatGroup.transform, seat, $"Student_Seat{seat}", avatarPath,
                        chairXZ, yaw, 1.92f, chairSeatSurfaceY, seat * 1.4f, holdCardsOnStart, totalSeats: seatCount);
                }
            }

            float wallInset = roomHalf - 0.44f;
            float cabTopY = FloorY + 2.02f;

            // B. 按房间主题摆放差异化室内家具与叙事道具
            if (theme == SchoolhouseRoomTheme.Infirmary3P)
            {
                // 3P 旧校舍保健暗室：药剂陈列柜 + 东西双诊疗边桌 + 多组医疗箱/发光标本瓶 + 病历课桌 + 医学典籍书架
                var medCab = PlaceModelByHeight(propRoot.transform, "InfirmaryMedicineCabinet_NW", "GothicCabinet_01",
                    targetHeight: 2.02f, bottomY: FloorY, centerXZ: new Vector2(-1.12f, wallInset), yawDeg: 180f,
                    tint: new Color(0.70f, 0.72f, 0.68f, 1f), smoothness: 0.28f);
                if (medCab != null && TryComputeBounds(medCab, out Bounds cb)) cabTopY = cb.max.y;

                var shelfNW = PlaceModelByHeight(propRoot.transform, "MedicalReferenceShelf_NW", "wooden_bookshelf_worn",
                    targetHeight: 2.10f, bottomY: FloorY, centerXZ: new Vector2(-2.38f, wallInset), yawDeg: 180f,
                    tint: new Color(0.68f, 0.70f, 0.66f, 1f), smoothness: 0.20f);
                PopulateBookshelfShelves(propRoot.transform, shelfNW, "MedicalReferenceShelf_NW_Books", yawDeg: 180f, seed: 30011, isBackShelf: true);

                var benchEast = PlaceModelByHeight(propRoot.transform, "ApothecaryBench_East", "side_table_01",
                    targetHeight: 0.80f, bottomY: FloorY, centerXZ: new Vector2(wallInset, 0.92f), yawDeg: -90f,
                    tint: new Color(0.72f, 0.74f, 0.70f, 1f), smoothness: 0.26f);
                float eastTopY = benchEast != null && TryComputeBounds(benchEast, out Bounds eb) ? eb.max.y : FloorY + 0.80f;
                PlaceModelByMaxExtent(propRoot.transform, "MedicalBox_EastA", "medical_box", 0.36f, eastTopY, new Vector2(wallInset - 0.04f, 0.72f), new Vector3(0f, -104f, 0f), new Color(0.76f, 0.78f, 0.74f, 1f), 0.26f);
                PlaceModelByHeight(propRoot.transform, "ReagentBottles_East", "wine_bottles_01", 0.28f, eastTopY, new Vector2(wallInset + 0.04f, 1.14f), -72f, new Color(0.40f, 0.68f, 0.56f, 1f), 0.76f);
                BuildGlowingApothecaryVials(propRoot.transform, "InfirmaryVials_East", new Vector3(wallInset - 0.14f, eastTopY, 0.96f), scale: 1.12f);

                var benchWest = PlaceModelByHeight(propRoot.transform, "ApothecaryBench_West", "side_table_01",
                    targetHeight: 0.80f, bottomY: FloorY, centerXZ: new Vector2(-wallInset, 0.20f), yawDeg: 90f,
                    tint: new Color(0.72f, 0.74f, 0.70f, 1f), smoothness: 0.26f);
                float westTopY = benchWest != null && TryComputeBounds(benchWest, out Bounds wb) ? wb.max.y : FloorY + 0.80f;
                PlaceModelByMaxExtent(propRoot.transform, "MedicalBox_WestA", "medical_box", 0.34f, westTopY, new Vector2(-wallInset + 0.04f, 0.38f), new Vector3(0f, 78f, 0f), new Color(0.78f, 0.76f, 0.72f, 1f), 0.26f);
                BuildGlowingApothecaryVials(propRoot.transform, "InfirmaryVials_West", new Vector3(-wallInset + 0.12f, westTopY, 0.02f), scale: 1.08f);

                PlaceModelByHeight(propRoot.transform, "ClinicDesk_SW", "SchoolDesk_01", 0.76f, FloorY, new Vector2(-2.36f, -2.30f), 38f, new Color(0.70f, 0.68f, 0.64f, 1f), 0.24f);
                PlaceModelByHeight(propRoot.transform, "ClinicChair_SW", "SchoolChair_01", 0.80f, FloorY, new Vector2(-2.06f, -1.96f), 218f, new Color(0.70f, 0.68f, 0.64f, 1f), 0.24f);
                PlaceModelByMaxExtent(propRoot.transform, "MedicalBox_FloorSE", "medical_box", 0.38f, FloorY, new Vector2(2.30f, -2.18f), new Vector3(0f, -24f, 0f), new Color(0.74f, 0.72f, 0.68f, 1f), 0.24f);

                var shelfSE = PlaceModelByHeight(propRoot.transform, "MedicalArchiveShelf_SE", "wooden_bookshelf_worn",
                    targetHeight: 2.10f, bottomY: FloorY, centerXZ: new Vector2(2.12f, -wallInset), yawDeg: 0f,
                    tint: new Color(0.70f, 0.70f, 0.66f, 1f), smoothness: 0.20f);
                PopulateBookshelfShelves(propRoot.transform, shelfSE, "MedicalArchiveShelf_SE_Books", yawDeg: 0f, seed: 30059, isBackShelf: true);

                BuildGlowingApothecaryVials(propRoot.transform, "CabinetTopVials_Infirmary", new Vector3(-0.88f, cabTopY, wallInset - 0.04f), scale: 1.20f);
                BuildGlowingApothecaryVials(propRoot.transform, "WindowSillVials_Infirmary", new Vector3(winMinX + 0.30f, winMinY + 0.06f, roomHalf + 0.01f), scale: 0.96f);
                PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles_North", "brass_candleholders", 0.28f, cabTopY, new Vector2(-1.32f, wallInset - 0.04f), 170f, new Color(0.92f, 0.80f, 0.58f, 1f), 0.58f, 0.65f);

                // 保健暗室冷青药剂柜氛围点光
                GameObject jadeLightGo = new GameObject("InfirmaryJadeAccentLight");
                jadeLightGo.transform.SetParent(propRoot.transform, false);
                jadeLightGo.transform.position = new Vector3(wallInset - 0.45f, eastTopY + 0.42f, 0.92f);
                var jadeLight = jadeLightGo.AddComponent<Light>();
                jadeLight.type = LightType.Point;
                jadeLight.color = new Color(0.32f, 0.84f, 0.70f, 1f);
                jadeLight.intensity = 1.15f;
                jadeLight.range = 4.6f;
                jadeLight.shadows = LightShadows.None;
            }
            else if (theme == SchoolhouseRoomTheme.Library5P)
            {
                // 5P 钟楼图书阅览室：6 座满排古籍高书架 + 钟楼复古落地座钟 + 珍本哥特柜 + 多处阅读烛台
                var shelfNW = PlaceModelByHeight(propRoot.transform, "LibraryShelf_NorthWest", "wooden_bookshelf_worn", 2.26f, FloorY, new Vector2(-2.70f, wallInset), 180f, new Color(0.76f, 0.65f, 0.54f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfNW, "LibraryShelf_NW_Books", 180f, 50011, true);

                var shelfWN = PlaceModelByHeight(propRoot.transform, "LibraryShelf_WestNorth", "wooden_bookshelf_worn", 2.24f, FloorY, new Vector2(-wallInset, 1.55f), 90f, new Color(0.76f, 0.65f, 0.54f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfWN, "LibraryShelf_WN_Books", 90f, 50023, false);

                var shelfWS = PlaceModelByHeight(propRoot.transform, "LibraryShelf_WestSouth", "wooden_bookshelf_worn", 2.24f, FloorY, new Vector2(-wallInset, -1.55f), 90f, new Color(0.76f, 0.65f, 0.54f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfWS, "LibraryShelf_WS_Books", 90f, 50037, false);

                var shelfEN = PlaceModelByHeight(propRoot.transform, "LibraryShelf_EastNorth", "wooden_bookshelf_worn", 2.24f, FloorY, new Vector2(wallInset, 1.55f), -90f, new Color(0.76f, 0.65f, 0.54f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfEN, "LibraryShelf_EN_Books", -90f, 50051, false);

                var shelfES = PlaceModelByHeight(propRoot.transform, "LibraryShelf_EastSouth", "wooden_bookshelf_worn", 2.24f, FloorY, new Vector2(wallInset, -1.55f), -90f, new Color(0.76f, 0.65f, 0.54f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfES, "LibraryShelf_ES_Books", -90f, 50069, false);

                var shelfSE = PlaceModelByHeight(propRoot.transform, "LibraryShelf_SouthEast", "wooden_bookshelf_worn", 2.24f, FloorY, new Vector2(2.58f, -wallInset), 0f, new Color(0.76f, 0.65f, 0.54f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfSE, "LibraryShelf_SE_Books", 0f, 50087, true);

                var cabN = PlaceModelByHeight(propRoot.transform, "RareFolioCabinet_North", "GothicCabinet_01", 2.12f, FloorY, new Vector2(-0.98f, wallInset), 180f, new Color(0.78f, 0.66f, 0.54f, 1f), 0.28f);
                if (cabN != null && TryComputeBounds(cabN, out Bounds cb)) cabTopY = cb.max.y;

                PlaceModelByHeight(propRoot.transform, "ClocktowerGrandfatherClock", "vintage_grandfather_clock_01", 2.48f, FloorY, new Vector2(2.96f, wallInset - 0.04f), 154f, new Color(0.82f, 0.72f, 0.62f, 1f), 0.34f);

                var cabS = PlaceModelByHeight(propRoot.transform, "RareFolioCabinet_SW", "GothicCabinet_01", 2.10f, FloorY, new Vector2(-2.22f, -wallInset), 0f, new Color(0.78f, 0.66f, 0.54f, 1f), 0.28f);
                float cabSTopY = cabS != null && TryComputeBounds(cabS, out Bounds csb) ? csb.max.y : FloorY + 2.10f;

                var readDeskE = PlaceModelByHeight(propRoot.transform, "ReadingSideTable_East", "side_table_01", 0.78f, FloorY, new Vector2(wallInset - 0.04f, 0.0f), -90f, new Color(0.78f, 0.66f, 0.56f, 1f), 0.26f);
                float readTopY = readDeskE != null && TryComputeBounds(readDeskE, out Bounds rb) ? rb.max.y : FloorY + 0.78f;
                PlaceModelByHeight(propRoot.transform, "ReadingEncyclopedia", "book_encyclopedia_set_01", 0.26f, readTopY, new Vector2(wallInset - 0.02f, 0.16f), -84f, new Color(0.88f, 0.80f, 0.70f, 1f), 0.20f);
                PlaceModelByHeight(propRoot.transform, "ReadingCandles_East", "brass_candleholders", 0.26f, readTopY, new Vector2(wallInset - 0.04f, -0.18f), -72f, new Color(0.94f, 0.82f, 0.58f, 1f), 0.58f, 0.65f);

                PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles_North", "brass_candleholders", 0.32f, cabTopY, new Vector2(-1.12f, wallInset - 0.04f), 170f, new Color(0.94f, 0.82f, 0.58f, 1f), 0.58f, 0.65f);
                PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles_South", "brass_candleholders", 0.30f, cabSTopY, new Vector2(-2.08f, -wallInset + 0.04f), 12f, new Color(0.94f, 0.82f, 0.58f, 1f), 0.58f, 0.65f);
                BuildGlowingApothecaryVials(propRoot.transform, "WindowSillVials_Library", new Vector3(winMinX + 0.32f, winMinY + 0.06f, roomHalf + 0.01f), scale: 0.92f);

                // 南侧暖烛点光，照亮南门与南壁书架
                GameObject southLightGo = new GameObject("LibrarySouthWarmLight");
                southLightGo.transform.SetParent(propRoot.transform, false);
                southLightGo.transform.position = new Vector3(-1.85f, cabSTopY + 0.42f, -wallInset + 0.38f);
                var southLight = southLightGo.AddComponent<Light>();
                southLight.type = LightType.Point;
                southLight.color = new Color(1.0f, 0.68f, 0.34f, 1f);
                southLight.intensity = 1.45f;
                southLight.range = 6.2f;
                southLight.shadows = LightShadows.None;
            }
            else
            {
                // 6P 学生会档案礼堂：对称双哥特档案柜 + 4 座礼堂高书架 + 四壁肖像画框 + 落地座钟 + 礼堂双案几 + 大型吊灯
                var cabNW = PlaceModelByHeight(propRoot.transform, "CouncilArchiveCabinet_NW", "GothicCabinet_01", 2.18f, FloorY, new Vector2(-1.16f, wallInset), 180f, new Color(0.74f, 0.66f, 0.58f, 1f), 0.30f);
                if (cabNW != null && TryComputeBounds(cabNW, out Bounds cb)) cabTopY = cb.max.y;

                var cabSW = PlaceModelByHeight(propRoot.transform, "CouncilArchiveCabinet_SW", "GothicCabinet_01", 2.18f, FloorY, new Vector2(-2.32f, -wallInset), 0f, new Color(0.74f, 0.66f, 0.58f, 1f), 0.30f);
                float cabSTopY = cabSW != null && TryComputeBounds(cabSW, out Bounds csb) ? csb.max.y : FloorY + 2.18f;

                var shelfNW = PlaceModelByHeight(propRoot.transform, "CouncilShelf_NW", "wooden_bookshelf_worn", 2.30f, FloorY, new Vector2(-3.00f, wallInset), 180f, new Color(0.72f, 0.64f, 0.56f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfNW, "CouncilShelf_NW_Books", 180f, 60013, true);

                var shelfW = PlaceModelByHeight(propRoot.transform, "CouncilShelf_West", "wooden_bookshelf_worn", 2.28f, FloorY, new Vector2(-wallInset, 1.72f), 90f, new Color(0.72f, 0.64f, 0.56f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfW, "CouncilShelf_W_Books", 90f, 60029, false);

                var shelfE = PlaceModelByHeight(propRoot.transform, "CouncilShelf_East", "wooden_bookshelf_worn", 2.28f, FloorY, new Vector2(wallInset, -1.72f), -90f, new Color(0.72f, 0.64f, 0.56f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfE, "CouncilShelf_E_Books", -90f, 60047, false);

                var shelfSE = PlaceModelByHeight(propRoot.transform, "CouncilShelf_SE", "wooden_bookshelf_worn", 2.28f, FloorY, new Vector2(2.86f, -wallInset), 0f, new Color(0.72f, 0.64f, 0.56f, 1f), 0.22f);
                PopulateBookshelfShelves(propRoot.transform, shelfSE, "CouncilShelf_SE_Books", 0f, 60071, true);

                PlaceModelByHeight(propRoot.transform, "CouncilGrandfatherClock_NE", "vintage_grandfather_clock_01", 2.52f, FloorY, new Vector2(3.32f, wallInset - 0.04f), 154f, new Color(0.80f, 0.72f, 0.64f, 1f), 0.34f);

                var standE = PlaceModelByHeight(propRoot.transform, "DossierStand_East", "side_table_01", 0.80f, FloorY, new Vector2(wallInset - 0.04f, 1.50f), -90f, new Color(0.76f, 0.68f, 0.60f, 1f), 0.28f);
                float standETopY = standE != null && TryComputeBounds(standE, out Bounds seb) ? seb.max.y : FloorY + 0.80f;
                PlaceModelByMaxExtent(propRoot.transform, "CouncilBinder_East", "binder_notebook", 0.32f, standETopY, new Vector2(wallInset - 0.04f, 1.32f), new Vector3(0f, -76f, 0f), new Color(0.80f, 0.72f, 0.62f, 1f), 0.24f);
                BuildGlowingApothecaryVials(propRoot.transform, "CouncilVials_East", new Vector3(wallInset - 0.08f, standETopY, 1.66f), scale: 1.05f);

                var standW = PlaceModelByHeight(propRoot.transform, "DossierStand_West", "side_table_01", 0.80f, FloorY, new Vector2(-wallInset + 0.04f, -1.50f), 90f, new Color(0.76f, 0.68f, 0.60f, 1f), 0.28f);
                float standWTopY = standW != null && TryComputeBounds(standW, out Bounds swb) ? swb.max.y : FloorY + 0.80f;
                PlaceModelByMaxExtent(propRoot.transform, "CouncilMedicalBox_West", "medical_box", 0.34f, standWTopY, new Vector2(-wallInset + 0.04f, -1.66f), new Vector3(0f, 82f, 0f), new Color(0.74f, 0.70f, 0.64f, 1f), 0.24f);
                PlaceModelByHeight(propRoot.transform, "CouncilCandles_West", "brass_candleholders", 0.28f, standWTopY, new Vector2(-wallInset + 0.04f, -1.30f), 78f, new Color(0.94f, 0.82f, 0.58f, 1f), 0.58f, 0.65f);

                PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles_North", "brass_candleholders", 0.32f, cabTopY, new Vector2(-1.32f, wallInset - 0.04f), 170f, new Color(0.94f, 0.82f, 0.58f, 1f), 0.58f, 0.65f);
                PlaceModelByHeight(propRoot.transform, "CabinetBrassCandles_South", "brass_candleholders", 0.32f, cabSTopY, new Vector2(-2.14f, -wallInset + 0.04f), 14f, new Color(0.94f, 0.82f, 0.58f, 1f), 0.58f, 0.65f);
                BuildGlowingApothecaryVials(propRoot.transform, "WindowSillVials_Council", new Vector3(winMinX + 0.36f, winMinY + 0.06f, roomHalf + 0.01f), scale: 0.96f);

                // 礼堂南北双侧柔和烛光补光
                GameObject southLightGo = new GameObject("CouncilSouthCandleLight");
                southLightGo.transform.SetParent(propRoot.transform, false);
                southLightGo.transform.position = new Vector3(-2.0f, cabSTopY + 0.44f, -wallInset + 0.45f);
                var southLight = southLightGo.AddComponent<Light>();
                southLight.type = LightType.Point;
                southLight.color = new Color(1.0f, 0.68f, 0.36f, 1f);
                southLight.intensity = 1.55f;
                southLight.range = 6.8f;
                southLight.shadows = LightShadows.None;

                // 额外挂上礼堂对称第四幅古典油画框
                PlaceModelByHeight(propRoot.transform, "WallPictureFrame_NorthWest", "fancy_picture_frame_01", 0.76f, 1.38f, new Vector2(-2.08f, roomHalf - 0.05f), 180f, new Color(0.84f, 0.78f, 0.68f, 1f), 0.32f);
            }

            // C. 三面墙古典画框、北柜顶主摇曳烛光（绑定给 TableAtmosphereController）与中央复古吊灯
            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_East", "fancy_picture_frame_01", 0.74f, 1.18f, new Vector2(roomHalf - 0.05f, 0.0f), -90f, new Color(0.84f, 0.78f, 0.68f, 1f), 0.32f);
            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_West", "fancy_picture_frame_01", 0.74f, 1.18f, new Vector2(-roomHalf + 0.05f, 0.0f), 90f, new Color(0.84f, 0.78f, 0.68f, 1f), 0.32f);
            PlaceModelByHeight(propRoot.transform, "WallPictureFrame_South", "fancy_picture_frame_01", 0.70f, 1.18f, new Vector2(1.48f, -roomHalf + 0.05f), 0f, new Color(0.84f, 0.78f, 0.68f, 1f), 0.32f);

            float chandelierH = theme == SchoolhouseRoomTheme.CouncilHall6P ? 1.06f : (theme == SchoolhouseRoomTheme.Library5P ? 0.96f : 0.84f);
            PlaceModelByHeight(propRoot.transform, "HangingLanternChandelier", "lantern_chandelier_01",
                targetHeight: chandelierH, bottomY: ceilingY - chandelierH, centerXZ: Vector2.zero, yawDeg: 18f,
                tint: new Color(0.84f, 0.78f, 0.68f, 1f), smoothness: 0.45f, metallic: 0.55f);

            GameObject candleLightGo = new GameObject("CabinetCandlePointLight");
            candleLightGo.transform.SetParent(propRoot.transform, false);
            candleLightGo.transform.position = new Vector3(-1.08f, cabTopY + 0.36f, wallInset - 0.30f);
            cabinetCandleLight = candleLightGo.AddComponent<Light>();
            cabinetCandleLight.type = LightType.Point;
            cabinetCandleLight.color = new Color(1.0f, 0.64f, 0.30f, 1f);
            cabinetCandleLight.intensity = 1.50f;
            cabinetCandleLight.range = 5.6f;
            cabinetCandleLight.shadows = LightShadows.None;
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
