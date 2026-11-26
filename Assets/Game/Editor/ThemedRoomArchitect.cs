using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ColdHer.Editor
{
    /// <summary>
    /// 3P 保健暗室 / 5P 钟楼图书阅览室 / 6P 学生会档案礼堂 三套独立 360° 实景建筑与特色道具装配器。
    /// 每个房间使用各自独立的地板、墙面、桌布、座椅、吊灯、窗户形式、专属 CC0 家具与定制艺术贴图，
    /// 彻底区分于 4P 午夜旧教室，杜绝换皮复用感。
    /// </summary>
    internal static class ThemedRoomArchitect
    {
        private const string RoomArtDir = "Assets/Game/Textures/RoomArt";
        private const float FloorY = SchoolhouseRoomBuilder.FloorY;

        public static SchoolhouseRoomBuilder.RoomAtmosphereBindings Build(
            SchoolhouseRoomTheme theme,
            bool includePreservationMat,
            bool holdCardsOnStart,
            bool includeSeatedStudents)
        {
            SchoolhouseRoomBuilder.EnsureRoomMaterialFolder();
            switch (theme)
            {
                case SchoolhouseRoomTheme.Infirmary3P:
                    return BuildInfirmary3P(includePreservationMat, holdCardsOnStart, includeSeatedStudents);
                case SchoolhouseRoomTheme.Library5P:
                    return BuildClocktowerLibrary5P(includePreservationMat, holdCardsOnStart, includeSeatedStudents);
                case SchoolhouseRoomTheme.CouncilHall6P:
                default:
                    return BuildCouncilHall6P(includePreservationMat, holdCardsOnStart, includeSeatedStudents);
            }
        }

        // ============================================================================================
        // 3P 旧校舍保健暗室：水磨石地面 + 复古青白瓷砖半墙 + 铁艺病床隔帘 + 轮椅拐杖 + 金属标本架 + 显微镜
        // ============================================================================================
        private static SchoolhouseRoomBuilder.RoomAtmosphereBindings BuildInfirmary3P(
            bool includePreservationMat,
            bool holdCardsOnStart,
            bool includeSeatedStudents)
        {
            const int seatCount = 3;
            const float roomHalf = 3.28f;
            const float ceilingY = 2.94f;
            const float chairRadius = 1.44f;
            const float tableOuterR = 1.08f;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.135f, 0.175f, 0.180f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.022f, 0.048f, 0.056f, 1f);
            RenderSettings.fogDensity = 0.022f;

            GameObject envRoot = new GameObject("SchoolhouseEnvironment_Infirmary3P");
            var bindings = new SchoolhouseRoomBuilder.RoomAtmosphereBindings();

            // 1. 专属圆桌（烟熏医疗暗绿皮革台面 + 暗灰白蜡木框 + 磨砂银钢嵌边与三爪立柱）
            Material clinicWoodMat = CreatePolyHavenTexMat("Infirmary3P_TableWood", "dark_wooden_planks",
                new Color(0.32f, 0.36f, 0.35f, 1f), 0.28f, 0.05f, new Vector2(1.8f, 1.8f));
            Material clinicDarkWoodMat = CreatePolyHavenTexMat("Infirmary3P_TableDark", "dark_wooden_planks",
                new Color(0.20f, 0.23f, 0.23f, 1f), 0.24f, 0.06f, new Vector2(1.6f, 1.6f));
            Material brushedSteelMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_BrushedSteel.mat", "Standard",
                new Color(0.70f, 0.75f, 0.74f, 1f), 0.68f, 0.84f);
            Material clinicFeltMat = CreatePolyHavenTexMat("TableFelt_Infirmary3P", "fabric_leather_01",
                new Color(0.14f, 0.25f, 0.23f, 1f), 0.22f, 0.02f, new Vector2(3.6f, 3.6f));

            BuildCustomPolygonalTable(envRoot.transform, "RoundApothecaryTable_3P", 36, tableOuterR,
                clinicWoodMat, clinicDarkWoodMat, brushedSteelMat, clinicFeltMat, isRoundPedestal: true);

            if (includePreservationMat) BuildPreservationMat(envRoot.transform);

            // 桌面三空位（60°/180°/300°）：复古实验室显微镜、发光标本药瓶、医疗试剂瓶（绝不复用 4P 折臂灯+油灯）
            float propR = tableOuterR - 0.22f;
            Vector3 microPos = Quaternion.Euler(0f, 180f, 0f) * new Vector3(0f, 0f, -propR);
            Vector3 vialPos = Quaternion.Euler(0f, 60f, 0f) * new Vector3(0f, 0f, -propR);
            Vector3 reagentPos = Quaternion.Euler(0f, 300f, 0f) * new Vector3(0f, 0f, -propR);

            SchoolhouseRoomBuilder.PlaceModelByHeight(envRoot.transform, "TableHero_Microscope", "vintage_microscope",
                targetHeight: 0.34f, bottomY: 0.001f, centerXZ: new Vector2(microPos.x, microPos.z), yawDeg: 28f,
                tint: new Color(0.86f, 0.84f, 0.76f, 1f), smoothness: 0.52f, metallic: 0.58f);
            SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(envRoot.transform, "TableHero_SerumVials",
                new Vector3(vialPos.x, 0.001f, vialPos.z), scale: 0.64f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(envRoot.transform, "TableHero_ReagentBottle", "bleach_bottle",
                targetHeight: 0.20f, bottomY: 0.001f, centerXZ: new Vector2(reagentPos.x, reagentPos.z), yawDeg: -42f,
                tint: new Color(0.68f, 0.78f, 0.74f, 1f), smoothness: 0.45f, metallic: 0.05f);

            // 2. 保健室专属硬装：水磨石地砖 + 圆形冷灰地垫 + 瓷砖半墙 + 防腐灰绿粉刷上墙 + 铁艺导管吊顶 + 磨砂玻璃双开诊疗门
            GameObject archRoot = new GameObject("RoomArchitecture");
            archRoot.transform.SetParent(envRoot.transform, false);

            Material terrazzoMat = CreatePolyHavenTexMat("Infirmary3P_TerrazzoFloor", "terrazzo_tiles",
                new Color(0.56f, 0.60f, 0.58f, 1f), 0.38f, 0.04f, new Vector2(4.2f, 4.2f));
            Material clinicMatFloor = CreatePolyHavenTexMat("Infirmary3P_RoundMat", "fabric_leather_01",
                new Color(0.14f, 0.20f, 0.21f, 1f), 0.14f, 0.0f, new Vector2(3.5f, 3.5f));
            Material tileWallMat = CreatePolyHavenTexMat("Infirmary3P_ClinicTileWall", "square_tiled_wall",
                new Color(0.58f, 0.68f, 0.65f, 1f), 0.48f, 0.05f, new Vector2(2.0f, 0.65f));
            Material plasterUpperMat = CreatePolyHavenTexMat("Infirmary3P_UpperPlaster", "plaster_grey_04",
                new Color(0.42f, 0.51f, 0.51f, 1f), 0.08f, 0.0f, new Vector2(3.2f, 1.6f));
            Material ceilingMat = CreatePolyHavenTexMat("Infirmary3P_Ceiling", "plaster_grey_04",
                new Color(0.24f, 0.30f, 0.31f, 1f), 0.05f, 0.0f, new Vector2(3.5f, 3.5f));
            Material enamelTrimMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_EnamelTrim.mat", "Standard",
                new Color(0.30f, 0.38f, 0.37f, 1f), 0.45f, 0.22f);

            float roomSpan = roomHalf * 2f;
            const float tileTopY = 0.68f;
            const float wallT = 0.18f;

            // 水磨石地面 + 圆形暗青地垫
            SchoolhouseRoomBuilder.CreateBox("RoomFloor", archRoot.transform,
                new Vector3(0f, FloorY - 0.05f, 0f), new Vector3(roomSpan + 0.6f, 0.10f, roomSpan + 0.6f), terrazzoMat);
            Mesh roundMesh = SchoolhouseRoomBuilder.GetOrBuildPolygonPrismMesh(36);
            SchoolhouseRoomBuilder.CreateMeshObject("ClinicMatTrim", archRoot.transform, roundMesh, brushedSteelMat,
                new Vector3(0f, FloorY + 0.004f, 0f), Quaternion.identity, new Vector3(1.98f, 0.008f, 1.98f));
            SchoolhouseRoomBuilder.CreateMeshObject("ClinicMatCenter", archRoot.transform, roundMesh, clinicMatFloor,
                new Vector3(0f, FloorY + 0.007f, 0f), Quaternion.identity, new Vector3(1.90f, 0.008f, 1.90f));

            // 北墙（开宽幅水平磨砂诊疗窗 [-0.75..+1.35, 0.74..2.32]）
            const float winMinX = -0.65f;
            const float winMaxX = 1.45f;
            const float winMinY = 0.72f;
            const float winMaxY = 2.34f;
            BuildFourWallsWithNorthOpening(archRoot.transform, roomHalf, ceilingY, tileTopY, wallT,
                winMinX, winMaxX, winMinY, winMaxY, tileWallMat, plasterUpperMat, plasterUpperMat, enamelTrimMat, ceilingMat);

            // 天花板冷铁管道梁
            for (int i = -1; i <= 1; i++)
            {
                SchoolhouseRoomBuilder.CreateBox($"ClinicCeilingBeam_{i + 1}", archRoot.transform,
                    new Vector3(0f, ceilingY - 0.08f, i * 1.45f), new Vector3(roomSpan, 0.14f, 0.12f), enamelTrimMat);
            }

            // 南墙：复古浅灰绿漆木 + 磨砂玻璃双开诊疗室推拉门
            BuildInfirmaryDoubleDoor(archRoot.transform, enamelTrimMat, brushedSteelMat, -roomHalf + 0.03f);

            // 3. 北墙宽幅磨砂冷月高窗 + 金属百叶框架 + 细雨树影
            BuildInfirmaryCasementWindow(envRoot.transform, roomHalf, winMinX, winMaxX, winMinY, winMaxY, enamelTrimMat, out bindings.WindowBranchPivot);

            // 4. 三席专属座椅（painted_wooden_chair_01，区别于 4P）+ 落座 VRM 角色
            GameObject propRoot = new GameObject("RoomFurnitureAndProps");
            propRoot.transform.SetParent(envRoot.transform, false);
            BuildChairsAndStudents(propRoot.transform, seatCount, chairRadius, "painted_wooden_chair_01",
                chairHeight: 1.04f, chairYawOffset: 0f,
                chairTint: new Color(0.68f, 0.76f, 0.73f, 1f), smoothness: 0.28f,
                holdCardsOnStart: holdCardsOnStart, includeSeatedStudents: includeSeatedStudents);

            // 5. 保健暗室专属标志性实景家具与叙事物件（零复用 4P 书架/哥特柜/落地钟）
            float wallInset = roomHalf - 0.48f;

            // 5a. 西北角：复古铁艺病床 + 白色半透围帘轨道（核心标志！）
            BuildInfirmarySickbedCorner(propRoot.transform, new Vector2(-2.24f, 2.26f), roomHalf, ceilingY, brushedSteelMat);

            // 5b. 东北角：复古轮椅 + 斜靠双拐杖（强悬疑氛围！）
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "InfirmaryWheelchair_NE", "wheelchair_01",
                targetHeight: 1.02f, bottomY: FloorY, centerXZ: new Vector2(2.38f, 2.24f), yawDeg: -142f,
                tint: new Color(0.76f, 0.80f, 0.78f, 1f), smoothness: 0.42f, metallic: 0.40f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "InfirmaryCrutches_NE", "vintage_crutches_01",
                targetHeight: 1.24f, bottomY: FloorY, centerXZ: new Vector2(2.96f, 2.58f), yawDeg: -125f,
                tint: new Color(0.74f, 0.68f, 0.58f, 1f), smoothness: 0.24f);

            // 5c. 东墙：金属标本陈列架（满排发光药瓶+试剂）+ 滚轮医疗推车 + 工业笼式壁灯
            var eastRack = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "MetalSpecimenRack_East", "steel_frame_shelves_02",
                targetHeight: 1.92f, bottomY: FloorY, centerXZ: new Vector2(wallInset, 0.42f), yawDeg: -90f,
                tint: new Color(0.64f, 0.70f, 0.68f, 1f), smoothness: 0.44f, metallic: 0.55f);
            PopulateMetalRackWithVials(propRoot.transform, eastRack, "EastRackVials", new Vector3(wallInset - 0.08f, FloorY, 0.42f));

            var cartEast = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "MedicalTrolley_East", "industrial_storage_cart",
                targetHeight: 0.86f, bottomY: FloorY, centerXZ: new Vector2(wallInset - 0.08f, -1.25f), yawDeg: -102f,
                tint: new Color(0.68f, 0.74f, 0.72f, 1f), smoothness: 0.48f, metallic: 0.55f);
            float cartTopY = cartEast != null && SchoolhouseRoomBuilder.TryComputeBounds(cartEast, out Bounds cb) ? cb.max.y : FloorY + 0.86f;
            SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(propRoot.transform, "TrolleyVials_East",
                new Vector3(wallInset - 0.10f, cartTopY, -1.16f), scale: 1.05f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "TrolleyBottle_East", "bleach_bottle",
                0.24f, cartTopY, new Vector2(wallInset - 0.06f, -1.40f), -60f, new Color(0.74f, 0.84f, 0.80f, 1f), 0.46f);

            // 5d. 西墙：复古金属值班诊疗桌 + 旋转诊查圆凳 + 桌上显微镜 + 定制植物解剖标本挂图！
            var nurseDesk = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "NurseMetalDesk_West", "metal_office_desk",
                targetHeight: 0.78f, bottomY: FloorY, centerXZ: new Vector2(-wallInset + 0.14f, -0.35f), yawDeg: 90f,
                tint: new Color(0.62f, 0.68f, 0.66f, 1f), smoothness: 0.40f, metallic: 0.45f);
            float deskTopY = nurseDesk != null && SchoolhouseRoomBuilder.TryComputeBounds(nurseDesk, out Bounds db) ? db.max.y : FloorY + 0.78f;
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ExamStool_West", "metal_stool_02",
                0.56f, FloorY, new Vector2(-wallInset + 0.78f, -0.32f), 65f, new Color(0.70f, 0.75f, 0.74f, 1f), 0.48f, 0.55f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "DeskMicroscope_West", "vintage_microscope",
                0.34f, deskTopY, new Vector2(-wallInset + 0.14f, -0.10f), 72f, new Color(0.84f, 0.82f, 0.74f, 1f), 0.52f, 0.58f);
            SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(propRoot.transform, "DeskVials_West",
                new Vector3(-wallInset + 0.16f, deskTopY, -0.62f), scale: 1.0f);

            // 西墙与东墙定制复古植物解剖挂图（使用新生成的 infirmary_anatomy_chart.png！）
            BuildFramedWallArtwork(propRoot.transform, "InfirmaryAnatomyChart_West",
                RoomArtDir + "/infirmary_anatomy_chart.png", "Infirmary3P_ChartMat",
                new Vector3(-roomHalf + 0.045f, 1.46f, -0.35f), Quaternion.Euler(0f, -90f, 0f),
                width: 1.18f, height: 1.18f, frameMat: clinicDarkWoodMat, emissionTint: new Color(0.10f, 0.11f, 0.09f, 1f));
            BuildFramedWallArtwork(propRoot.transform, "InfirmaryAnatomyChart_SouthWest",
                RoomArtDir + "/infirmary_anatomy_chart.png", "Infirmary3P_ChartMat",
                new Vector3(-1.95f, 1.46f, -roomHalf + 0.045f), Quaternion.Euler(0f, 180f, 0f),
                width: 0.96f, height: 0.96f, frameMat: clinicDarkWoodMat, emissionTint: new Color(0.10f, 0.11f, 0.09f, 1f));

            // 南墙东侧：第二座金属标本柜
            var southRack = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "MetalSpecimenRack_SE", "steel_frame_shelves_02",
                targetHeight: 1.92f, bottomY: FloorY, centerXZ: new Vector2(2.12f, -wallInset), yawDeg: 0f,
                tint: new Color(0.64f, 0.70f, 0.68f, 1f), smoothness: 0.44f, metallic: 0.55f);
            PopulateMetalRackWithVials(propRoot.transform, southRack, "SouthRackVials", new Vector3(2.12f, FloorY, -wallInset + 0.08f));

            // 5e. 吊顶专属工业灯具：中央笼式吊灯（配双吊杆）+ 两侧老式荧光灯管 + 东西壁灯
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(propRoot.transform, "ClinicCagedLamp_Center", "caged_hanging_light",
                targetMaxExtent: 1.02f, bottomY: ceilingY - 0.54f, centerXZ: Vector2.zero, eulerDeg: Vector3.zero,
                tint: new Color(0.76f, 0.82f, 0.80f, 1f), smoothness: 0.50f, metallic: 0.62f);
            CreateCylinder("CagedLampRod_L", propRoot.transform, new Vector3(-0.34f, ceilingY - 0.22f, 0f), new Vector3(0.018f, 0.22f, 0.018f), brushedSteelMat);
            CreateCylinder("CagedLampRod_R", propRoot.transform, new Vector3( 0.34f, ceilingY - 0.22f, 0f), new Vector3(0.018f, 0.22f, 0.018f), brushedSteelMat);
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(propRoot.transform, "ClinicFluorescent_West", "mounted_fluorescent_lights",
                targetMaxExtent: 1.28f, bottomY: ceilingY - 0.14f, centerXZ: new Vector2(-1.68f, 0f), eulerDeg: new Vector3(0f, 90f, 0f),
                tint: new Color(0.84f, 0.90f, 0.88f, 1f), smoothness: 0.48f, metallic: 0.40f);
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(propRoot.transform, "ClinicFluorescent_East", "mounted_fluorescent_lights",
                targetMaxExtent: 1.28f, bottomY: ceilingY - 0.14f, centerXZ: new Vector2(1.68f, 0f), eulerDeg: new Vector3(0f, 90f, 0f),
                tint: new Color(0.84f, 0.90f, 0.88f, 1f), smoothness: 0.48f, metallic: 0.40f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ClinicSconce_West", "industrial_wall_sconce",
                targetHeight: 0.34f, bottomY: 1.68f, centerXZ: new Vector2(-roomHalf + 0.16f, -1.95f), yawDeg: 90f,
                tint: new Color(0.78f, 0.82f, 0.80f, 1f), smoothness: 0.52f, metallic: 0.65f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ClinicSconce_East", "industrial_wall_sconce",
                targetHeight: 0.34f, bottomY: 1.68f, centerXZ: new Vector2(roomHalf - 0.16f, 1.85f), yawDeg: -90f,
                tint: new Color(0.78f, 0.82f, 0.80f, 1f), smoothness: 0.52f, metallic: 0.65f);

            // 6. 保健暗室专属三色温照明：头顶暖白诊疗聚光 + 冷青药液点光 + 西侧柔光
            bindings.DeskLampLight = CreateSpotLight(envRoot.transform, "ClinicOverheadSpot",
                new Vector3(0f, 1.85f, -0.12f), Vector3.zero, new Color(0.95f, 0.96f, 0.86f, 1f), 2.55f, 9.0f, 118f, softShadow: true);
            CreatePointLight(envRoot.transform, "TableCenterClinicFill",
                new Vector3(0f, 1.38f, 0f), new Color(0.86f, 0.96f, 0.93f, 1f), 1.15f, 5.8f);
            bindings.OilLampLight = CreatePointLight(envRoot.transform, "SpecimenRackEmeraldLight",
                new Vector3(wallInset - 0.55f, 0.45f, 0.42f), new Color(0.26f, 0.90f, 0.72f, 1f), 1.55f, 5.2f);
            bindings.CabinetCandleLight = CreatePointLight(envRoot.transform, "NurseDeskAmberLight",
                new Vector3(-wallInset + 0.62f, 1.25f, -0.35f), new Color(1.0f, 0.82f, 0.54f, 1f), 1.35f, 5.4f);
            CreateDirectionalLight(envRoot.transform, "MoonlightDirectional",
                Quaternion.Euler(46f, 22f, 0f), new Color(0.42f, 0.68f, 0.86f, 1f), 0.28f);

            SchoolhouseRoomBuilder.BuildFloatingDustParticles(envRoot.transform);
            return bindings;
        }

        // ============================================================================================
        // 5P 钟楼图书阅览室：人字拼木地板 + 古堡砖石墙 + 巨型发光罗马钟楼玫瑰花窗 + 阁楼栏杆 + 华丽枝形吊灯
        // ============================================================================================
        private static SchoolhouseRoomBuilder.RoomAtmosphereBindings BuildClocktowerLibrary5P(
            bool includePreservationMat,
            bool holdCardsOnStart,
            bool includeSeatedStudents)
        {
            const int seatCount = 5;
            const float roomHalf = 4.08f;
            const float ceilingY = 3.72f;
            const float chairRadius = 1.58f;
            const float tableOuterR = 1.48f;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.185f, 0.150f, 0.125f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.045f, 0.032f, 0.025f, 1f);
            RenderSettings.fogDensity = 0.016f;

            GameObject envRoot = new GameObject("SchoolhouseEnvironment_Library5P");
            var bindings = new SchoolhouseRoomBuilder.RoomAtmosphereBindings();

            // 1. 专属正五边形红木阅览桌（酒红压纹皮革台面 + 温暖红木围框 + 古董黄铜镶线）
            Material mahogMat = CreatePolyHavenTexMat("Library5P_MahoganyWood", "wood_table_worn",
                new Color(0.62f, 0.42f, 0.30f, 1f), 0.34f, 0.05f, new Vector2(1.8f, 1.8f));
            Material mahogDarkMat = CreatePolyHavenTexMat("Library5P_MahoganyDark", "dark_wooden_planks",
                new Color(0.38f, 0.24f, 0.16f, 1f), 0.28f, 0.05f, new Vector2(1.6f, 1.6f));
            Material warmBrassMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Library5P_WarmBrass.mat", "Standard",
                new Color(0.76f, 0.58f, 0.28f, 1f), 0.72f, 0.82f);
            Material redLeatherMat = CreatePolyHavenTexMat("TableFelt_Library5P", "leather_red_02",
                new Color(0.36f, 0.13f, 0.14f, 1f), 0.26f, 0.02f, new Vector2(3.2f, 3.2f));

            BuildCustomPolygonalTable(envRoot.transform, "PentagonalLibraryTable_5P", 5, tableOuterR,
                mahogMat, mahogDarkMat, warmBrassMat, redLeatherMat, isRoundPedestal: false);

            if (includePreservationMat) BuildPreservationMat(envRoot.transform);

            // 五顶点专属桌缘器物（避开 5 席牌区）：古木提灯、木质高烛台、航海罗盘、精装套书、暖琥珀小瓶
            float propR = tableOuterR - 0.22f;
            float[] vAngles = { 36f, 108f, 180f, 252f, 324f };
            Vector3 pLantern = Quaternion.Euler(0f, vAngles[2], 0f) * new Vector3(0f, 0f, -propR);
            Vector3 pCandle = Quaternion.Euler(0f, vAngles[3], 0f) * new Vector3(0f, 0f, -propR);
            Vector3 pCompass = Quaternion.Euler(0f, vAngles[0], 0f) * new Vector3(0f, 0f, -propR);
            Vector3 pBooks = Quaternion.Euler(0f, vAngles[1], 0f) * new Vector3(0f, 0f, -propR);
            Vector3 pVials = Quaternion.Euler(0f, vAngles[4], 0f) * new Vector3(0f, 0f, -propR);

            SchoolhouseRoomBuilder.PlaceModelByHeight(envRoot.transform, "LibraryTableLantern", "wooden_lantern_01",
                0.30f, 0.001f, new Vector2(pLantern.x, pLantern.z), 180f, new Color(0.92f, 0.78f, 0.58f, 1f), 0.36f, 0.18f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(envRoot.transform, "LibraryTableCandlestick", "wooden_candlestick",
                0.24f, 0.001f, new Vector2(pCandle.x, pCandle.z), 252f, new Color(0.88f, 0.72f, 0.52f, 1f), 0.34f);
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(envRoot.transform, "LibraryTableCompass", "seadogs_compass",
                0.13f, 0.001f, new Vector2(pCompass.x, pCompass.z), new Vector3(0f, 52f, 0f), new Color(0.94f, 0.82f, 0.56f, 1f), 0.62f, 0.72f);
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(envRoot.transform, "LibraryTableBooks", "book_encyclopedia_set_01",
                0.24f, 0.001f, new Vector2(pBooks.x, pBooks.z), new Vector3(0f, 118f, 0f), new Color(0.88f, 0.80f, 0.70f, 1f), 0.22f);
            SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(envRoot.transform, "LibraryTableVials",
                new Vector3(pVials.x, 0.001f, pVials.z), scale: 0.55f);

            // 2. 钟楼图书室专属硬装：人字拼橡木地板 + 提花圆毯 + 古堡红灰石砖高墙 + 二层木质藏书回廊栏杆 + 拱形木梁顶棚
            GameObject archRoot = new GameObject("RoomArchitecture");
            archRoot.transform.SetParent(envRoot.transform, false);

            Material parquetMat = CreatePolyHavenTexMat("Library5P_HerringboneFloor", "herringbone_parquet",
                new Color(0.62f, 0.48f, 0.35f, 1f), 0.34f, 0.03f, new Vector2(4.2f, 4.2f));
            Material rugMat = CreatePolyHavenTexMat("Library5P_FloralRug", "floral_jacquard",
                new Color(0.76f, 0.36f, 0.28f, 1f), 0.08f, 0.0f, new Vector2(3.6f, 3.6f));
            Material brickWallMat = CreatePolyHavenTexMat("Library5P_TowerBrickWall", "castle_brick_07",
                new Color(0.54f, 0.44f, 0.38f, 1f), 0.12f, 0.0f, new Vector2(3.4f, 2.2f));
            Material ceilingMat = CreatePolyHavenTexMat("Library5P_VaultCeiling", "dark_wooden_planks",
                new Color(0.28f, 0.20f, 0.15f, 1f), 0.22f, 0.02f, new Vector2(4.0f, 4.0f));

            float roomSpan = roomHalf * 2f;
            const float wallT = 0.20f;
            const float wainscotTopY = 0.56f;

            // 人字拼木地板 + 正五边形织锦地毯（呼应五边形阅览桌！）
            SchoolhouseRoomBuilder.CreateBox("RoomFloor", archRoot.transform,
                new Vector3(0f, FloorY - 0.05f, 0f), new Vector3(roomSpan + 0.6f, 0.10f, roomSpan + 0.6f), parquetMat);
            Mesh pentaMesh = SchoolhouseRoomBuilder.GetOrBuildPolygonPrismMesh(5);
            SchoolhouseRoomBuilder.CreateMeshObject("LibraryRugTrim", archRoot.transform, pentaMesh, warmBrassMat,
                new Vector3(0f, FloorY + 0.004f, 0f), Quaternion.identity, new Vector3(2.68f, 0.008f, 2.68f));
            SchoolhouseRoomBuilder.CreateMeshObject("LibraryRugCenter", archRoot.transform, pentaMesh, rugMat,
                new Vector3(0f, FloorY + 0.007f, 0f), Quaternion.identity, new Vector3(2.58f, 0.008f, 2.58f));

            // 四面完整古堡砖石高墙 + 实木护墙板 + 二层悬挑图书阁楼回廊栏杆（Y = 2.25m）
            BuildClosedSolidFourWalls(archRoot.transform, roomHalf, ceilingY, wainscotTopY, wallT,
                mahogDarkMat, brickWallMat, brickWallMat, mahogMat, ceilingMat);
            BuildLibraryMezzanineBalcony(archRoot.transform, roomHalf, ceilingY, mahogDarkMat, mahogMat, warmBrassMat);

            // 南墙：沉重拱顶钟楼双开木门
            BuildTowerDoubleDoor(archRoot.transform, mahogDarkMat, mahogMat, warmBrassMat, -roomHalf + 0.04f);

            // 3. 北墙核心地标：2.55m 巨型发光哥特钟楼圆形罗马表盘花窗（MoonlightLatticeWindow）！
            BuildClocktowerRoseWindow(envRoot.transform, roomHalf, mahogDarkMat, warmBrassMat, out bindings.WindowBranchPivot);

            // 4. 五席专属雕花高背图书椅（dining_chair_02）+ 落座 VRM 角色
            GameObject propRoot = new GameObject("RoomFurnitureAndProps");
            propRoot.transform.SetParent(envRoot.transform, false);
            BuildChairsAndStudents(propRoot.transform, seatCount, chairRadius, "dining_chair_02",
                chairHeight: 1.06f, chairYawOffset: 0f,
                chairTint: new Color(0.84f, 0.72f, 0.60f, 1f), smoothness: 0.28f,
                holdCardsOnStart: holdCardsOnStart, includeSeatedStudents: includeSeatedStudents);

            // 5. 钟楼图书室专属实景家具与叙事角（全用新模型，告别 4P 复用！）
            float wallInset = roomHalf - 0.52f;

            // 5a. 西北与东北侧：实木开放陈列书架（3 层上格满排藏书，精准避开下层柜门）+ 珍本柜 + 天文演算黑板立架
            float[] displayPlanks = { 0.31f, 0.54f, 0.77f };
            float[] displayClears = { 0.19f, 0.19f, 0.19f };
            var shelfNW = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "DisplayShelves_NW", "wooden_display_shelves_01",
                2.16f, FloorY, new Vector2(-2.65f, wallInset), 180f, new Color(0.58f, 0.44f, 0.34f, 1f), 0.24f);
            SchoolhouseRoomBuilder.PopulateBookshelfShelves(propRoot.transform, shelfNW, "DisplayShelves_NW_Books", 180f, 51011, isBackShelf: true, displayPlanks, displayClears);

            var shelfNE = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "DisplayShelves_NE", "wooden_display_shelves_01",
                2.16f, FloorY, new Vector2(2.65f, wallInset), 180f, new Color(0.58f, 0.44f, 0.34f, 1f), 0.24f);
            SchoolhouseRoomBuilder.PopulateBookshelfShelves(propRoot.transform, shelfNE, "DisplayShelves_NE_Books", 180f, 51029, isBackShelf: true, displayPlanks, displayClears);

            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ChronologyChalkboard_NW", "standing_chalkboard_01",
                1.52f, FloorY, new Vector2(-2.95f, 2.35f), 142f, new Color(0.82f, 0.76f, 0.68f, 1f), 0.22f);

            // 5b. 西墙：哥特珍本五斗柜 + 古典陈列柜 + 定制大型黄金星象图油画（library_star_chart.png）！
            var commodeW = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "RareManuscriptCommode_West", "GothicCommode_01",
                1.08f, FloorY, new Vector2(-wallInset, 0.10f), 90f, new Color(0.78f, 0.64f, 0.50f, 1f), 0.30f);
            float commodeTopY = commodeW != null && SchoolhouseRoomBuilder.TryComputeBounds(commodeW, out Bounds cmb) ? cmb.max.y : FloorY + 1.08f;
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ClocktowerMantelClock_West", "mantel_clock_01",
                0.34f, commodeTopY, new Vector2(-wallInset + 0.04f, 0.16f), 90f, new Color(0.92f, 0.78f, 0.52f, 1f), 0.58f, 0.62f);
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(propRoot.transform, "CommodeBooks_West", "decorative_book_set_01",
                0.42f, commodeTopY, new Vector2(-wallInset + 0.04f, -0.34f), new Vector3(0f, 84f, 0f), new Color(0.88f, 0.80f, 0.70f, 1f), 0.22f);

            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "VintageCabinet_WS", "vintage_cabinet_01",
                1.92f, FloorY, new Vector2(-wallInset, -2.05f), 90f, new Color(0.80f, 0.66f, 0.52f, 1f), 0.26f);

            BuildFramedWallArtwork(propRoot.transform, "CelestialStarChart_West",
                RoomArtDir + "/library_star_chart.png", "Library5P_StarChartMat",
                new Vector3(-roomHalf + 0.05f, 1.32f, 0.10f), Quaternion.Euler(0f, -90f, 0f),
                width: 1.36f, height: 1.36f, frameMat: warmBrassMat, emissionTint: new Color(0.14f, 0.11f, 0.06f, 1f));

            // 5c. 东墙：阅读扶手椅与脚凳休息角 + 古典长案几 + 开放陈列书架（满排藏书）+ 星象画框
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ReadingArmchair_East", "ArmChair_01",
                1.04f, FloorY, new Vector2(wallInset - 0.18f, 1.85f), -122f, new Color(0.76f, 0.54f, 0.44f, 1f), 0.18f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ReadingOttoman_East", "Ottoman_01",
                0.44f, FloorY, new Vector2(wallInset - 0.88f, 1.48f), -122f, new Color(0.74f, 0.52f, 0.42f, 1f), 0.18f);

            var consoleE = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "LibraryConsole_East", "ClassicConsole_01",
                0.86f, FloorY, new Vector2(wallInset, -0.25f), -90f, new Color(0.80f, 0.66f, 0.52f, 1f), 0.30f);
            float consoleTopY = consoleE != null && SchoolhouseRoomBuilder.TryComputeBounds(consoleE, out Bounds csb) ? csb.max.y : FloorY + 0.86f;
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ConsoleLantern_East", "wooden_lantern_01",
                0.32f, consoleTopY, new Vector2(wallInset - 0.02f, 0.12f), -75f, new Color(0.92f, 0.78f, 0.56f, 1f), 0.38f, 0.18f);
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(propRoot.transform, "ConsoleBooks_East", "decorative_book_set_01",
                0.46f, consoleTopY, new Vector2(wallInset - 0.02f, -0.42f), new Vector3(0f, -94f, 0f), new Color(0.88f, 0.78f, 0.68f, 1f), 0.22f);

            var shelfES = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "DisplayShelves_ES", "wooden_display_shelves_01",
                2.16f, FloorY, new Vector2(wallInset, -2.15f), -90f, new Color(0.58f, 0.44f, 0.34f, 1f), 0.24f);
            SchoolhouseRoomBuilder.PopulateBookshelfShelves(propRoot.transform, shelfES, "DisplayShelves_ES_Books", -90f, 51047, isBackShelf: false, displayPlanks, displayClears);

            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "LibraryWallFrame_East", "hanging_picture_frame_02",
                0.82f, 1.04f, new Vector2(roomHalf - 0.06f, -0.25f), -90f, new Color(0.86f, 0.76f, 0.62f, 1f), 0.32f);

            // 5d. 南墙：门两侧复古书柜与满排陈列架
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "VintageCabinet_SW", "vintage_cabinet_01",
                1.92f, FloorY, new Vector2(-2.22f, -wallInset), 0f, new Color(0.80f, 0.66f, 0.52f, 1f), 0.26f);
            var shelfSE = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "DisplayShelves_SE", "wooden_display_shelves_01",
                2.16f, FloorY, new Vector2(2.38f, -wallInset), 0f, new Color(0.58f, 0.44f, 0.34f, 1f), 0.24f);
            SchoolhouseRoomBuilder.PopulateBookshelfShelves(propRoot.transform, shelfSE, "DisplayShelves_SE_Books", 0f, 51071, isBackShelf: true, displayPlanks, displayClears);

            // 5e. 吊顶专属主吊灯：Chandelier_01 复古华丽多臂吊灯
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "ClocktowerChandelier_Main", "Chandelier_01",
                targetHeight: 1.18f, bottomY: ceilingY - 1.18f, centerXZ: Vector2.zero, yawDeg: 22f,
                tint: new Color(0.92f, 0.80f, 0.58f, 1f), smoothness: 0.56f, metallic: 0.70f);

            // 6. 钟楼图书室专属暖琥珀×冷银月照明
            bindings.DeskLampLight = CreateSpotLight(envRoot.transform, "LibraryChandelierSpot",
                new Vector3(0f, 2.25f, -0.15f), Vector3.zero, new Color(1.0f, 0.80f, 0.50f, 1f), 2.75f, 11.0f, 132f, softShadow: true);
            CreatePointLight(envRoot.transform, "TableCenterWarmLight",
                new Vector3(0f, 1.56f, 0f), new Color(1.0f, 0.84f, 0.62f, 1f), 1.35f, 7.2f);
            bindings.OilLampLight = CreatePointLight(envRoot.transform, "LibraryTableLanternLight",
                new Vector3(pLantern.x, 0.36f, pLantern.z), new Color(1.0f, 0.66f, 0.28f, 1f), 1.45f, 5.0f);
            bindings.CabinetCandleLight = CreatePointLight(envRoot.transform, "LibraryWestAmberLight",
                new Vector3(-wallInset + 0.65f, 1.25f, 0.10f), new Color(1.0f, 0.68f, 0.34f, 1f), 1.45f, 6.2f);
            CreatePointLight(envRoot.transform, "LibraryEastWarmFill",
                new Vector3(wallInset - 0.65f, 1.15f, -0.25f), new Color(1.0f, 0.70f, 0.36f, 1f), 1.25f, 6.0f);
            CreateDirectionalLight(envRoot.transform, "MoonlightDirectional",
                Quaternion.Euler(42f, 16f, 0f), new Color(0.52f, 0.68f, 0.94f, 1f), 0.28f);

            SchoolhouseRoomBuilder.BuildFloatingDustParticles(envRoot.transform);
            return bindings;
        }

        // ============================================================================================
        // 6P 学生会档案礼堂：大理石地砖 + 圣莉莉彩绘尖拱花窗 + 四壁深红烫金纹章挂旗 + 大理石雕像 + 绒面沙发国际象棋
        // ============================================================================================
        private static SchoolhouseRoomBuilder.RoomAtmosphereBindings BuildCouncilHall6P(
            bool includePreservationMat,
            bool holdCardsOnStart,
            bool includeSeatedStudents)
        {
            const int seatCount = 6;
            const float roomHalf = 4.48f;
            const float ceilingY = 3.92f;
            const float chairRadius = 1.76f;
            const float tableOuterR = 1.62f;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.155f, 0.150f, 0.195f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.026f, 0.028f, 0.058f, 1f);
            RenderSettings.fogDensity = 0.014f;

            GameObject envRoot = new GameObject("SchoolhouseEnvironment_CouncilHall6P");
            var bindings = new SchoolhouseRoomBuilder.RoomAtmosphereBindings();

            // 1. 专属正六边形议事礼桌（午夜蓝紫丝绒台面 + 黑檀礼木框 + 鎏金黄铜线脚）
            Material ebonyMat = CreatePolyHavenTexMat("CouncilHall6P_EbonyWood", "dark_wooden_planks",
                new Color(0.26f, 0.20f, 0.19f, 1f), 0.38f, 0.06f, new Vector2(1.8f, 1.8f));
            Material ebonyDarkMat = CreatePolyHavenTexMat("CouncilHall6P_EbonyDark", "dark_wooden_planks",
                new Color(0.16f, 0.12f, 0.12f, 1f), 0.30f, 0.06f, new Vector2(1.6f, 1.6f));
            Material gildedGoldMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/CouncilHall6P_GildedGold.mat", "Standard",
                new Color(0.84f, 0.68f, 0.32f, 1f), 0.78f, 0.88f);
            Material velvetFeltMat = CreatePolyHavenTexMat("TableFelt_CouncilHall6P", "velour_velvet",
                new Color(0.15f, 0.15f, 0.24f, 1f), 0.12f, 0.01f, new Vector2(3.6f, 3.6f));

            BuildCustomPolygonalTable(envRoot.transform, "HexagonalCouncilTable_6P", 6, tableOuterR,
                ebonyMat, ebonyDarkMat, gildedGoldMat, velvetFeltMat, isRoundPedestal: false);

            if (includePreservationMat) BuildPreservationMat(envRoot.transform);

            // 六顶点仪式器物（避开 6 席牌区）：黄铜礼杯组、古铜礼瓶、高烛台、发光红金药瓶
            float propR = tableOuterR - 0.23f;
            for (int k = 0; k < 6; k++)
            {
                float vAngle = (k + 0.5f) * 60f;
                Vector3 p = Quaternion.Euler(0f, vAngle, 0f) * new Vector3(0f, 0f, -propR);
                if (k == 0 || k == 3)
                {
                    SchoolhouseRoomBuilder.PlaceModelByHeight(envRoot.transform, $"CouncilGoblets_{k}", "brass_goblets",
                        0.17f, 0.001f, new Vector2(p.x, p.z), vAngle, new Color(0.95f, 0.82f, 0.50f, 1f), 0.72f, 0.85f);
                }
                else if (k == 1 || k == 4)
                {
                    SchoolhouseRoomBuilder.PlaceModelByHeight(envRoot.transform, $"CouncilCandlestick_{k}", "wooden_candlestick",
                        0.23f, 0.001f, new Vector2(p.x, p.z), vAngle, new Color(0.92f, 0.76f, 0.44f, 1f), 0.62f, 0.72f);
                }
                else if (k == 2)
                {
                    SchoolhouseRoomBuilder.PlaceModelByHeight(envRoot.transform, "CouncilBrassVase_Table", "brass_vase_01",
                        0.22f, 0.001f, new Vector2(p.x, p.z), vAngle, new Color(0.92f, 0.78f, 0.48f, 1f), 0.68f, 0.82f);
                }
                else
                {
                    SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(envRoot.transform, "CouncilTableVials",
                        new Vector3(p.x, 0.001f, p.z), scale: 0.56f);
                }
            }

            // 2. 学生会礼堂专属硬装：宫廷大理石地砖 + 正六边形帝国深红天鹅绒地毯 + 浮雕深靛护墙 + 白色古典大理石柱列 + 藻井顶棚
            GameObject archRoot = new GameObject("RoomArchitecture");
            archRoot.transform.SetParent(envRoot.transform, false);

            Material marbleFloorMat = CreatePolyHavenTexMat("CouncilHall6P_MarbleFloor", "marble_tiles",
                new Color(0.54f, 0.52f, 0.54f, 1f), 0.58f, 0.08f, new Vector2(4.4f, 4.4f));
            Material crimsonCarpetMat = CreatePolyHavenTexMat("CouncilHall6P_VelvetCarpet", "velour_velvet",
                new Color(0.46f, 0.11f, 0.15f, 1f), 0.08f, 0.0f, new Vector2(3.8f, 3.8f));
            Material reliefWallMat = CreatePolyHavenTexMat("CouncilHall6P_ReliefWall", "patterned_plaster_wall",
                new Color(0.30f, 0.33f, 0.44f, 1f), 0.14f, 0.02f, new Vector2(4.2f, 2.2f));
            Material whiteMarbleMat = CreatePolyHavenTexMat("CouncilHall6P_MarbleColumn", "marble_01",
                new Color(0.74f, 0.72f, 0.69f, 1f), 0.52f, 0.05f, new Vector2(1.5f, 3.0f));
            Material ceilingMat = CreatePolyHavenTexMat("CouncilHall6P_Ceiling", "patterned_plaster_wall",
                new Color(0.18f, 0.19f, 0.26f, 1f), 0.10f, 0.0f, new Vector2(4.0f, 4.0f));

            float roomSpan = roomHalf * 2f;
            const float wallT = 0.22f;
            const float wainscotTopY = 0.66f;

            // 大理石地砖 + 正六边形深红丝绒礼毯
            SchoolhouseRoomBuilder.CreateBox("RoomFloor", archRoot.transform,
                new Vector3(0f, FloorY - 0.05f, 0f), new Vector3(roomSpan + 0.6f, 0.10f, roomSpan + 0.6f), marbleFloorMat);
            Mesh hexMesh = SchoolhouseRoomBuilder.GetOrBuildPolygonPrismMesh(6);
            SchoolhouseRoomBuilder.CreateMeshObject("CouncilCarpetGoldTrim", archRoot.transform, hexMesh, gildedGoldMat,
                new Vector3(0f, FloorY + 0.004f, 0f), Quaternion.identity, new Vector3(2.96f, 0.008f, 2.96f));
            SchoolhouseRoomBuilder.CreateMeshObject("CouncilCarpetCenter", archRoot.transform, hexMesh, crimsonCarpetMat,
                new Vector3(0f, FloorY + 0.007f, 0f), Quaternion.identity, new Vector3(2.85f, 0.008f, 2.85f));

            BuildClosedSolidFourWalls(archRoot.transform, roomHalf, ceilingY, wainscotTopY, wallT,
                ebonyDarkMat, reliefWallMat, reliefWallMat, gildedGoldMat, ceilingMat);
            BuildCouncilMarbleColumnsAndCoffers(archRoot.transform, roomHalf, ceilingY, whiteMarbleMat, ebonyDarkMat, gildedGoldMat);

            // 南墙：古典大理石柱框礼堂双开大门
            BuildCouncilCeremonialDoor(archRoot.transform, ebonyDarkMat, whiteMarbleMat, gildedGoldMat, -roomHalf + 0.04f);

            // 3. 北墙核心地标：圣莉莉尖拱教堂彩绘花窗（council_stained_glass.png）！
            BuildCouncilStainedGlassWindow(envRoot.transform, roomHalf, whiteMarbleMat, gildedGoldMat, out bindings.WindowBranchPivot);

            // 3b. 四壁悬挂 4 幅深红鎏金「圣莉莉学生会纹章挂旗」（council_crest_banner.png）——6 席任意视角皆见名门学院威仪！
            BuildCouncilCrestBanner(envRoot.transform, "CouncilBanner_NorthLeft",  new Vector3(-2.38f, 1.56f,  roomHalf - 0.06f), Quaternion.Euler(0f, 0f, 0f),    gildedGoldMat);
            BuildCouncilCrestBanner(envRoot.transform, "CouncilBanner_NorthRight", new Vector3( 2.38f, 1.56f,  roomHalf - 0.06f), Quaternion.Euler(0f, 0f, 0f),    gildedGoldMat);
            BuildCouncilCrestBanner(envRoot.transform, "CouncilBanner_East",       new Vector3( roomHalf - 0.06f, 1.62f, 0.0f),  Quaternion.Euler(0f, 90f, 0f),   gildedGoldMat);
            BuildCouncilCrestBanner(envRoot.transform, "CouncilBanner_SouthEast",  new Vector3( 2.25f, 1.56f, -roomHalf + 0.06f), Quaternion.Euler(0f, 180f, 0f),  gildedGoldMat);

            // 4. 六席专属软包议事椅（GreenChair_01，深酒红绒面染色）+ 落座 VRM 角色
            GameObject propRoot = new GameObject("RoomFurnitureAndProps");
            propRoot.transform.SetParent(envRoot.transform, false);
            BuildChairsAndStudents(propRoot.transform, seatCount, chairRadius, "GreenChair_01",
                chairHeight: 1.04f, chairYawOffset: 0f,
                chairTint: new Color(0.76f, 0.50f, 0.52f, 1f), smoothness: 0.22f,
                holdCardsOnStart: holdCardsOnStart, includeSeatedStudents: includeSeatedStudents);

            // 5. 学生会档案礼堂专属实景家具与贵族雕塑（零复用 4P！）
            float wallInset = roomHalf - 0.56f;

            // 5a. 北墙彩绘花窗左右对称大理石基座 + 古典大理石胸像 & 哥特雕像！
            BuildMarblePedestalWithStatue(propRoot.transform, "CouncilBustPedestal_NW", new Vector2(-1.62f, wallInset - 0.14f),
                whiteMarbleMat, gildedGoldMat, "marble_bust_01", statueHeight: 0.72f, yawDeg: 162f);
            BuildMarblePedestalWithStatue(propRoot.transform, "CouncilGothicStatue_NE", new Vector2(1.62f, wallInset - 0.14f),
                whiteMarbleMat, gildedGoldMat, "gothic_statue", statueHeight: 0.84f, yawDeg: -162f);

            // 北角双礼堂观叶盆栽
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilPlant_NW", "potted_plant_01",
                1.35f, FloorY, new Vector2(-3.55f, wallInset - 0.08f), 32f, new Color(0.78f, 0.84f, 0.76f, 1f), 0.22f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilPlant_NE", "potted_plant_01",
                1.35f, FloorY, new Vector2(3.55f, wallInset - 0.08f), -42f, new Color(0.78f, 0.84f, 0.76f, 1f), 0.22f);

            // 5b. 东墙：礼堂会客丝绒沙发 + 哥特矮茶几 + 国际象棋残局 + 瓷瓶（与 5 号席座椅留足通道）！
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilVelvetSofa_East", "Sofa_01",
                0.96f, FloorY, new Vector2(wallInset + 0.08f, 0.0f), -90f, new Color(0.68f, 0.34f, 0.36f, 1f), 0.18f);
            var coffeeE = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilCoffeeTable_East", "gothic_coffee_table",
                0.42f, FloorY, new Vector2(wallInset - 0.74f, 0.0f), -90f, new Color(0.72f, 0.62f, 0.54f, 1f), 0.34f);
            float coffeeTopY = coffeeE != null && SchoolhouseRoomBuilder.TryComputeBounds(coffeeE, out Bounds ctb) ? ctb.max.y : FloorY + 0.42f;
            SchoolhouseRoomBuilder.PlaceModelByMaxExtent(propRoot.transform, "CouncilChessSet_East", "chess_set",
                0.42f, coffeeTopY, new Vector2(wallInset - 0.74f, 0.0f), new Vector3(0f, 18f, 0f), new Color(0.90f, 0.86f, 0.78f, 1f), 0.45f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilVase_SE", "antique_ceramic_vase_01",
                0.76f, FloorY, new Vector2(wallInset - 0.04f, -2.55f), -45f, new Color(0.84f, 0.82f, 0.78f, 1f), 0.56f);

            // 5c. 西墙：巴洛克鎏金大挂镜 + 学生会密档抽屉柜 + 校内播音老式电话壁钟 + 古铜礼瓶！
            var drawerW = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilArchiveDrawers_West", "vintage_wooden_drawer_01",
                0.96f, FloorY, new Vector2(-wallInset, 0.0f), 90f, new Color(0.76f, 0.64f, 0.54f, 1f), 0.32f);
            float drawerTopY = drawerW != null && SchoolhouseRoomBuilder.TryComputeBounds(drawerW, out Bounds dwb) ? dwb.max.y : FloorY + 0.96f;
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilBrassVase_West", "brass_vase_01",
                0.36f, drawerTopY, new Vector2(-wallInset + 0.04f, 0.46f), 65f, new Color(0.94f, 0.80f, 0.48f, 1f), 0.68f, 0.84f);
            SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(propRoot.transform, "CouncilVials_West",
                new Vector3(-wallInset + 0.08f, drawerTopY, -0.44f), scale: 1.05f);

            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "BaroqueMirror_West", "ornate_mirror_01",
                1.62f, drawerTopY + 0.14f, new Vector2(-roomHalf + 0.14f, 0.0f), 90f, new Color(0.94f, 0.84f, 0.58f, 1f), 0.65f, 0.74f);
            var cabWS = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilFilingCabinet_WS", "drawer_cabinet",
                1.36f, FloorY, new Vector2(-wallInset, -2.15f), 90f, new Color(0.68f, 0.56f, 0.46f, 1f), 0.30f);
            if (cabWS != null && SchoolhouseRoomBuilder.TryComputeBounds(cabWS, out Bounds wsB))
            {
                SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilWS_Books", "book_encyclopedia_set_01",
                    0.24f, wsB.min.y + wsB.size.y * 0.66f, new Vector2(-wallInset + 0.02f, -2.15f), 90f, new Color(0.88f, 0.80f, 0.70f, 1f), 0.22f);
                SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilWS_Vase", "brass_vase_01",
                    0.28f, wsB.max.y, new Vector2(-wallInset + 0.02f, -1.96f), 40f, new Color(0.94f, 0.80f, 0.48f, 1f), 0.68f, 0.82f);
            }
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilWallPhoneClock_WN", "vintage_telephone_wall_clock",
                0.68f, 1.15f, new Vector2(-roomHalf + 0.12f, 2.05f), 90f, new Color(0.86f, 0.78f, 0.66f, 1f), 0.38f, 0.25f);

            // 5d. 南墙：两侧档案柜（带档案卷宗与礼杯）与观叶植物
            var cabSW = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilFilingCabinet_SW", "drawer_cabinet",
                1.36f, FloorY, new Vector2(-2.35f, -wallInset), 0f, new Color(0.68f, 0.56f, 0.46f, 1f), 0.30f);
            if (cabSW != null && SchoolhouseRoomBuilder.TryComputeBounds(cabSW, out Bounds swB))
            {
                SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilSW_Books", "book_encyclopedia_set_01",
                    0.24f, swB.min.y + swB.size.y * 0.66f, new Vector2(-2.35f, -wallInset + 0.02f), 0f, new Color(0.88f, 0.80f, 0.70f, 1f), 0.22f);
                SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilSW_Goblets", "brass_goblets",
                    0.20f, swB.max.y, new Vector2(-2.18f, -wallInset + 0.02f), 12f, new Color(0.95f, 0.82f, 0.50f, 1f), 0.72f, 0.85f);
            }
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilFrame_SW", "fancy_picture_frame_02",
                0.86f, 1.12f, new Vector2(-2.35f, -roomHalf + 0.06f), 0f, new Color(0.90f, 0.80f, 0.60f, 1f), 0.42f, 0.35f);
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilPlant_SE", "potted_plant_01",
                1.32f, FloorY, new Vector2(3.35f, -wallInset + 0.10f), -28f, new Color(0.78f, 0.84f, 0.76f, 1f), 0.22f);

            // 5e. 吊顶专属主吊灯：Chandelier_02 宫廷华丽多灯大吊灯
            SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot.transform, "CouncilGrandChandelier", "Chandelier_02",
                targetHeight: 1.32f, bottomY: ceilingY - 1.32f, centerXZ: Vector2.zero, yawDeg: 15f,
                tint: new Color(0.96f, 0.86f, 0.66f, 1f), smoothness: 0.64f, metallic: 0.74f);

            // 6. 礼堂专属三色温照明：金白水晶吊灯主光 + 圣莉莉彩窗深蓝红冷辉 + 东西暖金洗墙光
            bindings.DeskLampLight = CreateSpotLight(envRoot.transform, "CouncilChandelierSpot",
                new Vector3(0f, 2.45f, -0.10f), Vector3.zero, new Color(1.0f, 0.88f, 0.68f, 1f), 2.85f, 12.5f, 136f, softShadow: true);
            CreatePointLight(envRoot.transform, "TableCenterCouncilFill",
                new Vector3(0f, 1.68f, 0f), new Color(0.98f, 0.90f, 0.78f, 1f), 1.48f, 8.2f);
            bindings.OilLampLight = CreatePointLight(envRoot.transform, "CouncilMirrorGoldLight",
                new Vector3(-wallInset + 0.75f, 1.45f, 0.0f), new Color(1.0f, 0.74f, 0.42f, 1f), 1.45f, 6.8f);
            bindings.CabinetCandleLight = CreatePointLight(envRoot.transform, "CouncilEastGalleryLight",
                new Vector3(wallInset - 0.75f, 1.45f, 0.0f), new Color(1.0f, 0.72f, 0.44f, 1f), 1.40f, 6.8f);
            CreatePointLight(envRoot.transform, "CouncilSouthWarmFill",
                new Vector3(0f, 1.55f, -wallInset + 0.85f), new Color(0.96f, 0.78f, 0.56f, 1f), 1.25f, 6.6f);
            CreateDirectionalLight(envRoot.transform, "MoonlightDirectional",
                Quaternion.Euler(40f, 18f, 0f), new Color(0.46f, 0.58f, 0.96f, 1f), 0.30f);

            SchoolhouseRoomBuilder.BuildFloatingDustParticles(envRoot.transform);
            return bindings;
        }

        // ============================================================================================
        // 建筑与定制道具构件 Helpers
        // ============================================================================================

        private static void BuildPreservationMat(Transform parent)
        {
            Texture2D presTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Resources/CardArt/preservation_mat.png");
            Material presMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.MaterialsDir + "/PreservationMat.mat", "Standard", new Color(0.82f, 0.80f, 0.78f, 1f), 0.12f, 0.02f);
            if (presTex != null)
            {
                presMat.mainTexture = presTex;
                presMat.EnableKeyword("_EMISSION");
                presMat.SetTexture("_EmissionMap", presTex);
                presMat.SetColor("_EmissionColor", new Color(0.24f, 0.23f, 0.22f, 1f));
                EditorUtility.SetDirty(presMat);
            }
            GameObject matQuad = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, "PreservationRitualMat", parent);
            matQuad.transform.position = new Vector3(0f, 0.004f, 0f);
            matQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            matQuad.transform.localScale = new Vector3(0.42f, 0.60f, 1f);
            matQuad.GetComponent<MeshRenderer>().sharedMaterial = presMat;
        }

        private static void BuildCustomPolygonalTable(
            Transform parent, string tableName, int sides, float outerRadius,
            Material rimWoodMat, Material darkWoodMat, Material metalInlayMat, Material surfacePadMat, bool isRoundPedestal)
        {
            GameObject tableRoot = new GameObject(tableName);
            tableRoot.transform.SetParent(parent, false);

            Mesh polyMesh = SchoolhouseRoomBuilder.GetOrBuildPolygonPrismMesh(sides);
            const float rimWidth = 0.11f;
            float halfAngleRad = Mathf.PI / sides;
            float cosHalf = Mathf.Cos(halfAngleRad);
            float sinHalf = Mathf.Sin(halfAngleRad);
            float outerInRadius = outerRadius * cosHalf;
            float feltInRadius = outerInRadius - rimWidth;
            float feltOuterRadius = feltInRadius / cosHalf;

            SchoolhouseRoomBuilder.CreateMeshObject("TableTopCoreSlab", tableRoot.transform, polyMesh, darkWoodMat,
                new Vector3(0f, -0.032f, 0f), Quaternion.identity, new Vector3(outerRadius - 0.02f, 0.056f, outerRadius - 0.02f));
            SchoolhouseRoomBuilder.CreateMeshObject("TableTopLowerLip", tableRoot.transform, polyMesh, darkWoodMat,
                new Vector3(0f, -0.064f, 0f), Quaternion.identity, new Vector3(outerRadius - 0.055f, 0.020f, outerRadius - 0.055f));
            SchoolhouseRoomBuilder.CreateMeshObject("TableSurfacePad", tableRoot.transform, polyMesh, surfacePadMat,
                new Vector3(0f, -0.003f, 0f), Quaternion.identity, new Vector3(feltOuterRadius + 0.003f, 0.006f, feltOuterRadius + 0.003f));

            // 采用无缝斜接多边形环形网格生成外圈木框与内圈金属镶边，彻底杜绝桌角共面 Z-Fighting 闪烁与顶点凸刺
            float rimInnerRatio = feltOuterRadius / outerRadius;
            Mesh rimRingMesh = SchoolhouseRoomBuilder.GetOrBuildPolygonRingMesh(
                sides, rimInnerRatio, $"Rim_{Mathf.RoundToInt(rimInnerRatio * 1000f)}");
            SchoolhouseRoomBuilder.CreateMeshObject("TableRimRing", tableRoot.transform, rimRingMesh, rimWoodMat,
                new Vector3(0f, -0.020f, 0f), Quaternion.identity, new Vector3(outerRadius, 0.048f, outerRadius));

            float inlayInnerIn = feltInRadius + 0.002f;
            float inlayOuterIn = feltInRadius + 0.012f;
            float inlayOuterR = inlayOuterIn / cosHalf;
            float inlayInnerRatio = inlayInnerIn / inlayOuterIn;
            Mesh inlayRingMesh = SchoolhouseRoomBuilder.GetOrBuildPolygonRingMesh(
                sides, inlayInnerRatio, $"Inlay_{Mathf.RoundToInt(inlayInnerRatio * 1000f)}");
            SchoolhouseRoomBuilder.CreateMeshObject("TableMetalInlayRing", tableRoot.transform, inlayRingMesh, metalInlayMat,
                new Vector3(0f, 0.0044f, 0f), Quaternion.identity, new Vector3(inlayOuterR, 0.0024f, inlayOuterR));

            float stepDeg = 360f / sides;

            if (isRoundPedestal)
            {
                SchoolhouseRoomBuilder.CreateMeshObject("RoundApronBand", tableRoot.transform, polyMesh, darkWoodMat,
                    new Vector3(0f, -0.125f, 0f), Quaternion.identity, new Vector3(outerRadius - 0.14f, 0.112f, outerRadius - 0.14f));
                CreateCylinder("PedestalCapital", tableRoot.transform, new Vector3(0f, -0.22f, 0f), new Vector3(0.32f, 0.08f, 0.32f), darkWoodMat);
                CreateCylinder("PedestalShaft", tableRoot.transform, new Vector3(0f, -0.49f, 0f), new Vector3(0.22f, 0.24f, 0.22f), rimWoodMat);
                CreateCylinder("PedestalMetalRing", tableRoot.transform, new Vector3(0f, -0.46f, 0f), new Vector3(0.255f, 0.022f, 0.255f), metalInlayMat);
                CreateCylinder("PedestalBaseHub", tableRoot.transform, new Vector3(0f, -0.71f, 0f), new Vector3(0.34f, 0.075f, 0.34f), darkWoodMat);
                float[] clawAngles = { 60f, 180f, 300f };
                for (int i = 0; i < clawAngles.Length; i++)
                {
                    Quaternion rot = Quaternion.Euler(0f, clawAngles[i], 0f);
                    var claw = SchoolhouseRoomBuilder.CreateBox($"PedestalClaw_{i}", tableRoot.transform,
                        rot * new Vector3(0f, -0.745f, -0.34f), new Vector3(0.088f, 0.086f, 0.62f), rimWoodMat);
                    claw.transform.rotation = rot * Quaternion.Euler(-12f, 0f, 0f);
                    var paw = SchoolhouseRoomBuilder.CreateBox($"PedestalClawFoot_{i}", tableRoot.transform,
                        rot * new Vector3(0f, FloorY + 0.024f, -0.62f), new Vector3(0.098f, 0.048f, 0.11f), metalInlayMat);
                    paw.transform.rotation = rot;
                }
            }
            else
            {
                float apronIn = outerInRadius - 0.145f;
                float apronLen = 2f * (apronIn / cosHalf) * sinHalf - 0.04f;
                float legVertexR = outerRadius - 0.175f;
                const float stretcherY = -0.645f;

                for (int s = 0; s < sides; s++)
                {
                    Quaternion sideRot = Quaternion.Euler(0f, s * stepDeg, 0f);
                    var skirt = SchoolhouseRoomBuilder.CreateBox($"TableApron_{s}", tableRoot.transform,
                        sideRot * new Vector3(0f, -0.129f, -apronIn), new Vector3(apronLen, 0.118f, 0.046f), darkWoodMat);
                    skirt.transform.rotation = sideRot;
                    var pullPlate = SchoolhouseRoomBuilder.CreateBox($"DrawerPull_{s}", tableRoot.transform,
                        sideRot * new Vector3(0f, -0.129f, -apronIn - 0.032f), new Vector3(0.11f, 0.032f, 0.010f), metalInlayMat);
                    pullPlate.transform.rotation = sideRot;

                    Quaternion vRot = Quaternion.Euler(0f, (s + 0.5f) * stepDeg, 0f);
                    Vector3 vPos = vRot * new Vector3(0f, 0f, -legVertexR);
                    var cap = SchoolhouseRoomBuilder.CreateBox($"TableLegCapital_{s}", tableRoot.transform, new Vector3(vPos.x, -0.130f, vPos.z), new Vector3(0.116f, 0.140f, 0.116f), rimWoodMat);
                    cap.transform.rotation = vRot;
                    var uCol = SchoolhouseRoomBuilder.CreateBox($"TableLegUpperCollar_{s}", tableRoot.transform, new Vector3(vPos.x, -0.214f, vPos.z), new Vector3(0.126f, 0.028f, 0.126f), darkWoodMat);
                    uCol.transform.rotation = vRot;
                    var shaft = SchoolhouseRoomBuilder.CreateBox($"TableLegShaft_{s}", tableRoot.transform, new Vector3(vPos.x, -0.452f, vPos.z), new Vector3(0.092f, 0.448f, 0.092f), rimWoodMat);
                    shaft.transform.rotation = vRot;
                    var lCol = SchoolhouseRoomBuilder.CreateBox($"TableLegLowerCollar_{s}", tableRoot.transform, new Vector3(vPos.x, -0.688f, vPos.z), new Vector3(0.104f, 0.024f, 0.104f), darkWoodMat);
                    lCol.transform.rotation = vRot;
                    var foot = SchoolhouseRoomBuilder.CreateBox($"TableLegFoot_{s}", tableRoot.transform, new Vector3(vPos.x, -0.742f, vPos.z), new Vector3(0.076f, 0.084f, 0.076f), rimWoodMat);
                    foot.transform.rotation = vRot;
                    var fer = SchoolhouseRoomBuilder.CreateBox($"TableLegFerrule_{s}", tableRoot.transform, new Vector3(vPos.x, FloorY + 0.022f, vPos.z), new Vector3(0.082f, 0.044f, 0.082f), metalInlayMat);
                    fer.transform.rotation = vRot;

                    var spoke = SchoolhouseRoomBuilder.CreateBox($"RadialStretcher_{s}", tableRoot.transform,
                        vRot * new Vector3(0f, stretcherY, -legVertexR * 0.5f), new Vector3(0.052f, 0.044f, legVertexR - 0.06f), darkWoodMat);
                    spoke.transform.rotation = vRot;
                }
                SchoolhouseRoomBuilder.CreateMeshObject("StretcherCenterHub", tableRoot.transform, polyMesh, rimWoodMat,
                    new Vector3(0f, stretcherY + 0.010f, 0f), Quaternion.identity, new Vector3(0.24f, 0.084f, 0.24f));
                SchoolhouseRoomBuilder.CreateMeshObject("StretcherHubFinial", tableRoot.transform, polyMesh, metalInlayMat,
                    new Vector3(0f, stretcherY + 0.068f, 0f), Quaternion.identity, new Vector3(0.10f, 0.042f, 0.10f));
            }
        }

        private static void BuildChairsAndStudents(
            Transform propRoot, int seatCount, float chairRadius, string chairSlug,
            float chairHeight, float chairYawOffset, Color chairTint, float smoothness,
            bool holdCardsOnStart, bool includeSeatedStudents)
        {
            float chairSeatSurfaceY = FloorY + 1.06f * 0.48f;
            float angleStep = 360f / seatCount;
            var seatGroup = includeSeatedStudents ? new GameObject("SeatedStudents") : null;
            if (seatGroup != null) seatGroup.transform.SetParent(propRoot, false);

            for (int seat = 0; seat < seatCount; seat++)
            {
                float yaw = seat * angleStep;
                Vector3 chairWorld = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -chairRadius);
                Vector2 chairXZ = new Vector2(chairWorld.x, chairWorld.z);

                var chair = SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot, $"Chair_Seat{seat}", chairSlug,
                    targetHeight: chairHeight, bottomY: FloorY, centerXZ: chairXZ, yawDeg: yaw + chairYawOffset,
                    tint: chairTint, smoothness: smoothness);
                if (chair == null)
                {
                    SchoolhouseRoomBuilder.PlaceModelByHeight(propRoot, $"Chair_Seat{seat}", "WoodenChair_01",
                        targetHeight: chairHeight, bottomY: FloorY, centerXZ: chairXZ, yawDeg: yaw,
                        tint: chairTint, smoothness: smoothness);
                }

                if (seatGroup != null)
                {
                    string avatarPath = SchoolhouseRoomBuilder.DefaultMultiSeatAvatarPaths[seat % SchoolhouseRoomBuilder.DefaultMultiSeatAvatarPaths.Length];
                    SchoolhouseRoomBuilder.PlaceSeatedVrmStudent(
                        seatGroup.transform, seat, $"Student_Seat{seat}", avatarPath,
                        chairXZ, yaw, 1.92f, chairSeatSurfaceY, seat * 1.4f, holdCardsOnStart, totalSeats: seatCount);
                }
            }
        }

        private static void BuildFourWallsWithNorthOpening(
            Transform archRoot, float roomHalf, float ceilingY, float wainscotTopY, float wallT,
            float winMinX, float winMaxX, float winMinY, float winMaxY,
            Material lowerMat, Material upperMat, Material sideUpperMat, Material trimMat, Material ceilingMat)
        {
            float roomSpan = roomHalf * 2f;
            float minX = -roomHalf, maxX = roomHalf, minZ = -roomHalf, maxZ = roomHalf;
            float lowerH = wainscotTopY - FloorY;
            float upperH = ceilingY - wainscotTopY;
            float backZ = maxZ + wallT * 0.5f;

            // 北墙（含窗洞）
            float lW = winMinX - minX, lX = (minX + winMinX) * 0.5f;
            SchoolhouseRoomBuilder.CreateBox("BackWall_LeftLower", archRoot, new Vector3(lX, FloorY + lowerH * 0.5f, backZ), new Vector3(lW, lowerH, wallT), lowerMat);
            SchoolhouseRoomBuilder.CreateBox("BackWall_LeftUpper", archRoot, new Vector3(lX, wainscotTopY + upperH * 0.5f, backZ), new Vector3(lW, upperH, wallT), upperMat);

            float rW = maxX - winMaxX, rX = (winMaxX + maxX) * 0.5f;
            SchoolhouseRoomBuilder.CreateBox("BackWall_RightLower", archRoot, new Vector3(rX, FloorY + lowerH * 0.5f, backZ), new Vector3(rW, lowerH, wallT), lowerMat);
            SchoolhouseRoomBuilder.CreateBox("BackWall_RightUpper", archRoot, new Vector3(rX, wainscotTopY + upperH * 0.5f, backZ), new Vector3(rW, upperH, wallT), upperMat);

            float winW = winMaxX - winMinX, winMidX = (winMinX + winMaxX) * 0.5f;
            float belowH = winMinY - FloorY;
            SchoolhouseRoomBuilder.CreateBox("BackWall_BelowWin", archRoot, new Vector3(winMidX, FloorY + belowH * 0.5f, backZ), new Vector3(winW, belowH, wallT), lowerMat);
            float aboveH = ceilingY - winMaxY;
            SchoolhouseRoomBuilder.CreateBox("BackWall_AboveWin", archRoot, new Vector3(winMidX, winMaxY + aboveH * 0.5f, backZ), new Vector3(winW, aboveH, wallT), upperMat);

            SchoolhouseRoomBuilder.CreateBox("BackRail_L", archRoot, new Vector3(lX, wainscotTopY, maxZ - 0.025f), new Vector3(lW, 0.06f, 0.055f), trimMat);
            SchoolhouseRoomBuilder.CreateBox("BackRail_R", archRoot, new Vector3(rX, wainscotTopY, maxZ - 0.025f), new Vector3(rW, 0.06f, 0.055f), trimMat);
            SchoolhouseRoomBuilder.CreateBox("BackBase", archRoot, new Vector3(0f, FloorY + 0.07f, maxZ - 0.02f), new Vector3(roomSpan, 0.14f, 0.045f), trimMat);

            BuildEastWestSouthAndCeiling(archRoot, roomHalf, ceilingY, wainscotTopY, wallT, lowerMat, upperMat, sideUpperMat, trimMat, ceilingMat);
        }

        private static void BuildClosedSolidFourWalls(
            Transform archRoot, float roomHalf, float ceilingY, float wainscotTopY, float wallT,
            Material lowerMat, Material upperMat, Material sideUpperMat, Material trimMat, Material ceilingMat)
        {
            float roomSpan = roomHalf * 2f;
            float lowerH = wainscotTopY - FloorY;
            float upperH = ceilingY - wainscotTopY;
            float backZ = roomHalf + wallT * 0.5f;

            SchoolhouseRoomBuilder.CreateBox("BackWall_Lower", archRoot, new Vector3(0f, FloorY + lowerH * 0.5f, backZ), new Vector3(roomSpan + 0.4f, lowerH, wallT), lowerMat);
            SchoolhouseRoomBuilder.CreateBox("BackWall_Upper", archRoot, new Vector3(0f, wainscotTopY + upperH * 0.5f, backZ), new Vector3(roomSpan + 0.4f, upperH, wallT), upperMat);
            SchoolhouseRoomBuilder.CreateBox("BackRail", archRoot, new Vector3(0f, wainscotTopY, roomHalf - 0.025f), new Vector3(roomSpan, 0.065f, 0.055f), trimMat);
            SchoolhouseRoomBuilder.CreateBox("BackBase", archRoot, new Vector3(0f, FloorY + 0.075f, roomHalf - 0.02f), new Vector3(roomSpan, 0.15f, 0.045f), trimMat);

            BuildEastWestSouthAndCeiling(archRoot, roomHalf, ceilingY, wainscotTopY, wallT, lowerMat, upperMat, sideUpperMat, trimMat, ceilingMat);
        }

        private static void BuildEastWestSouthAndCeiling(
            Transform archRoot, float roomHalf, float ceilingY, float wainscotTopY, float wallT,
            Material lowerMat, Material upperMat, Material sideUpperMat, Material trimMat, Material ceilingMat)
        {
            float roomSpan = roomHalf * 2f;
            float lowerH = wainscotTopY - FloorY;
            float upperH = ceilingY - wainscotTopY;

            // 西墙 & 东墙
            float leftX = -roomHalf - wallT * 0.5f, rightX = roomHalf + wallT * 0.5f;
            SchoolhouseRoomBuilder.CreateBox("LeftWall_Lower", archRoot, new Vector3(leftX, FloorY + lowerH * 0.5f, 0f), new Vector3(wallT, lowerH, roomSpan), lowerMat);
            SchoolhouseRoomBuilder.CreateBox("LeftWall_Upper", archRoot, new Vector3(leftX, wainscotTopY + upperH * 0.5f, 0f), new Vector3(wallT, upperH, roomSpan), sideUpperMat);
            SchoolhouseRoomBuilder.CreateBox("LeftRail", archRoot, new Vector3(-roomHalf + 0.025f, wainscotTopY, 0f), new Vector3(0.055f, 0.065f, roomSpan), trimMat);
            SchoolhouseRoomBuilder.CreateBox("LeftBase", archRoot, new Vector3(-roomHalf + 0.02f, FloorY + 0.075f, 0f), new Vector3(0.045f, 0.15f, roomSpan), trimMat);

            SchoolhouseRoomBuilder.CreateBox("RightWall_Lower", archRoot, new Vector3(rightX, FloorY + lowerH * 0.5f, 0f), new Vector3(wallT, lowerH, roomSpan), lowerMat);
            SchoolhouseRoomBuilder.CreateBox("RightWall_Upper", archRoot, new Vector3(rightX, wainscotTopY + upperH * 0.5f, 0f), new Vector3(wallT, upperH, roomSpan), sideUpperMat);
            SchoolhouseRoomBuilder.CreateBox("RightRail", archRoot, new Vector3(roomHalf - 0.025f, wainscotTopY, 0f), new Vector3(0.055f, 0.065f, roomSpan), trimMat);
            SchoolhouseRoomBuilder.CreateBox("RightBase", archRoot, new Vector3(roomHalf - 0.02f, FloorY + 0.075f, 0f), new Vector3(0.045f, 0.15f, roomSpan), trimMat);

            // 南墙 & 顶棚
            float frontZ = -roomHalf - wallT * 0.5f;
            SchoolhouseRoomBuilder.CreateBox("FrontWall_Lower", archRoot, new Vector3(0f, FloorY + lowerH * 0.5f, frontZ), new Vector3(roomSpan + 0.4f, lowerH, wallT), lowerMat);
            SchoolhouseRoomBuilder.CreateBox("FrontWall_Upper", archRoot, new Vector3(0f, wainscotTopY + upperH * 0.5f, frontZ), new Vector3(roomSpan + 0.4f, upperH, wallT), upperMat);
            SchoolhouseRoomBuilder.CreateBox("FrontRail", archRoot, new Vector3(0f, wainscotTopY, -roomHalf + 0.025f), new Vector3(roomSpan, 0.065f, 0.055f), trimMat);
            SchoolhouseRoomBuilder.CreateBox("FrontBase", archRoot, new Vector3(0f, FloorY + 0.075f, -roomHalf + 0.02f), new Vector3(roomSpan, 0.15f, 0.045f), trimMat);

            SchoolhouseRoomBuilder.CreateBox("RoomCeiling", archRoot, new Vector3(0f, ceilingY + 0.06f, 0f), new Vector3(roomSpan + 0.6f, 0.12f, roomSpan + 0.6f), ceilingMat);
        }

        // --- 3P 保健暗室专属构件 ---

        private static void BuildInfirmarySickbedCorner(Transform parent, Vector2 bedXZ, float roomHalf, float ceilingY, Material steelMat)
        {
            GameObject corner = new GameObject("InfirmarySickbedCorner");
            corner.transform.SetParent(parent, false);

            var bed = SchoolhouseRoomBuilder.PlaceModelByHeight(corner.transform, "InfirmaryIronBed", "old_bed_frame",
                targetHeight: 1.04f, bottomY: FloorY, centerXZ: bedXZ, yawDeg: 90f,
                tint: new Color(0.76f, 0.80f, 0.78f, 1f), smoothness: 0.42f, metallic: 0.55f);

            // 白色微透病床隐私围帘轨道与轻柔褶皱窗帘（围绕病床且紧贴北西墙，绝不遮挡 1 号席位）
            Material curtainMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_PrivacyCurtain.mat", "Standard",
                new Color(0.72f, 0.82f, 0.80f, 1f), 0.10f, 0.0f);
            Material pillowMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_BedLinen.mat", "Standard",
                new Color(0.78f, 0.82f, 0.81f, 1f), 0.08f, 0.0f);

            // 病床床垫与枕头
            if (bed != null && SchoolhouseRoomBuilder.TryComputeBounds(bed, out Bounds bb))
            {
                float mattressY = FloorY + 0.48f;
                SchoolhouseRoomBuilder.CreateBox("BedMattress", corner.transform,
                    new Vector3(bb.center.x, mattressY, bb.center.z),
                    new Vector3(Mathf.Min(1.72f, bb.size.x * 0.86f), 0.15f, Mathf.Min(0.88f, bb.size.z * 0.84f)), pillowMat);
                SchoolhouseRoomBuilder.CreateBox("BedPillow", corner.transform,
                    new Vector3(bb.min.x + 0.30f, mattressY + 0.11f, bb.center.z),
                    new Vector3(0.32f, 0.10f, 0.54f), curtainMat);
            }

            // 顶部 L 形镀铬帘杆（稳固锚接北墙与西墙 + 角点顶棚吊杆）+ 收束在北端的轻盈垂坠褶皱隔帘
            float railY = 1.72f;
            float curtainX = -1.24f;
            float curtainZ = 1.50f;
            float hangerH = (ceilingY - railY) * 0.5f;
            CreateCylinder("CurtainPole_Corner", corner.transform, new Vector3(curtainX, railY + hangerH, curtainZ), new Vector3(0.022f, hangerH, 0.022f), steelMat);
            float railZLen = roomHalf - curtainZ;
            SchoolhouseRoomBuilder.CreateBox("CurtainRail_Z", corner.transform,
                new Vector3(curtainX, railY, (roomHalf + curtainZ) * 0.5f), new Vector3(0.026f, 0.026f, railZLen), steelMat);
            float railXLen = curtainX - (-roomHalf);
            SchoolhouseRoomBuilder.CreateBox("CurtainRail_X", corner.transform,
                new Vector3((-roomHalf + curtainX) * 0.5f, railY, curtainZ), new Vector3(railXLen, 0.026f, 0.026f), steelMat);

            // 收拢在北墙侧的 7 道轻薄垂帘褶皱（完整展露复古铁床，绝不横切画面或挡人）
            float clothH = railY - (FloorY + 0.16f);
            float clothMidY = FloorY + 0.16f + clothH * 0.5f;
            for (int f = 0; f < 7; f++)
            {
                float zOff = roomHalf - 0.14f - f * 0.095f;
                float xWave = (f % 2 == 0 ? 0.024f : -0.024f);
                SchoolhouseRoomBuilder.CreateBox($"PrivacyCurtainFold_{f}", corner.transform,
                    new Vector3(curtainX + xWave, clothMidY, zOff),
                    new Vector3(0.016f, clothH, 0.105f), curtainMat);
            }
        }

        private static void PopulateMetalRackWithVials(Transform parent, GameObject rack, string groupName, Vector3 fallbackOrigin)
        {
            if (rack == null || !SchoolhouseRoomBuilder.TryComputeBounds(rack, out Bounds b)) return;
            // 精准贴合 steel_frame_shelves_02 三层可见木隔板顶面，杜绝悬空或贴顶
            float[] shelfRatios = { 0.085f, 0.375f, 0.665f };
            for (int i = 0; i < shelfRatios.Length; i++)
            {
                float y = b.min.y + b.size.y * shelfRatios[i];
                float zOff = (i % 2 == 0 ? -0.18f : 0.18f);
                SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(parent, $"{groupName}_{i}",
                    new Vector3(b.center.x, y, b.center.z + zOff), scale: 0.90f);
                if (i == 0)
                {
                    SchoolhouseRoomBuilder.PlaceModelByMaxExtent(parent, $"{groupName}_MedBox", "medical_box",
                        0.32f, y, new Vector2(b.center.x, b.center.z + 0.20f), new Vector3(0f, -84f, 0f),
                        new Color(0.76f, 0.80f, 0.76f, 1f), 0.26f);
                }
                else
                {
                    SchoolhouseRoomBuilder.PlaceModelByHeight(parent, $"{groupName}_Bottle_{i}", "bleach_bottle",
                        0.23f, y, new Vector2(b.center.x, b.center.z - zOff), i * 38f,
                        new Color(0.68f, 0.80f, 0.76f, 1f), 0.46f);
                }
            }
        }

        private static void BuildInfirmaryDoubleDoor(Transform parent, Material enamelMat, Material steelMat, float zWall)
        {
            GameObject doorRoot = new GameObject("SouthHallwayDoor");
            doorRoot.transform.SetParent(parent, false);
            Material frostedGlassMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_FrostedDoorGlass.mat", "Standard",
                new Color(0.46f, 0.62f, 0.62f, 1f), 0.72f, 0.10f);
            Material leafMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_DoorLeaf.mat", "Standard",
                new Color(0.42f, 0.52f, 0.50f, 1f), 0.38f, 0.12f);

            const float doorW = 1.46f, doorH = 2.16f;
            SchoolhouseRoomBuilder.CreateBox("DoorFrame_L", doorRoot.transform, new Vector3(-doorW * 0.5f - 0.05f, FloorY + doorH * 0.5f, zWall + 0.02f), new Vector3(0.10f, doorH, 0.10f), enamelMat);
            SchoolhouseRoomBuilder.CreateBox("DoorFrame_R", doorRoot.transform, new Vector3(doorW * 0.5f + 0.05f, FloorY + doorH * 0.5f, zWall + 0.02f), new Vector3(0.10f, doorH, 0.10f), enamelMat);
            SchoolhouseRoomBuilder.CreateBox("DoorFrame_Top", doorRoot.transform, new Vector3(0f, FloorY + doorH + 0.05f, zWall + 0.02f), new Vector3(doorW + 0.22f, 0.10f, 0.11f), enamelMat);

            for (int s = -1; s <= 1; s += 2)
            {
                float lx = s * doorW * 0.25f;
                float lw = doorW * 0.485f;
                SchoolhouseRoomBuilder.CreateBox($"ClinicLeaf_{s}", doorRoot.transform, new Vector3(lx, FloorY + doorH * 0.5f, zWall), new Vector3(lw, doorH - 0.03f, 0.055f), leafMat);
                SchoolhouseRoomBuilder.CreateBox($"ClinicGlassPane_{s}", doorRoot.transform, new Vector3(lx, FloorY + 1.48f, zWall + 0.026f), new Vector3(lw - 0.20f, 0.92f, 0.02f), frostedGlassMat);
                SchoolhouseRoomBuilder.CreateBox($"ClinicKickPlate_{s}", doorRoot.transform, new Vector3(lx, FloorY + 0.20f, zWall + 0.032f), new Vector3(lw - 0.08f, 0.34f, 0.012f), steelMat);
                SchoolhouseRoomBuilder.CreateBox($"ClinicPushBar_{s}", doorRoot.transform, new Vector3(s * 0.11f, FloorY + 1.02f, zWall + 0.055f), new Vector3(0.032f, 0.28f, 0.042f), steelMat);
            }
        }

        private static void BuildInfirmaryCasementWindow(
            Transform parent, float maxZ, float winMinX, float winMaxX, float winMinY, float winMaxY,
            Material frameMat, out Transform windowBranchPivot)
        {
            GameObject winRoot = new GameObject("MoonlightLatticeWindow");
            winRoot.transform.SetParent(parent, false);
            float winW = winMaxX - winMinX, winH = winMaxY - winMinY;
            float winMidX = (winMinX + winMaxX) * 0.5f, winMidY = (winMinY + winMaxY) * 0.5f;

            SchoolhouseRoomBuilder.CreateBox("Frame_L", winRoot.transform, new Vector3(winMinX + 0.04f, winMidY, maxZ + 0.08f), new Vector3(0.08f, winH, 0.22f), frameMat);
            SchoolhouseRoomBuilder.CreateBox("Frame_R", winRoot.transform, new Vector3(winMaxX - 0.04f, winMidY, maxZ + 0.08f), new Vector3(0.08f, winH, 0.22f), frameMat);
            SchoolhouseRoomBuilder.CreateBox("Frame_Top", winRoot.transform, new Vector3(winMidX, winMaxY - 0.04f, maxZ + 0.08f), new Vector3(winW + 0.14f, 0.10f, 0.26f), frameMat);
            SchoolhouseRoomBuilder.CreateBox("WindowSill", winRoot.transform, new Vector3(winMidX, winMinY + 0.025f, maxZ + 0.02f), new Vector3(winW + 0.22f, 0.07f, 0.34f), frameMat);

            // 宽幅横向诊疗窗格（4 竖格 + 1 上气窗横梁，形态与 4P 竖窗截然不同）
            for (int c = 1; c <= 3; c++)
            {
                float x = Mathf.Lerp(winMinX + 0.08f, winMaxX - 0.08f, c / 4f);
                SchoolhouseRoomBuilder.CreateBox($"ClinicMullion_V{c}", winRoot.transform, new Vector3(x, winMidY, maxZ + 0.10f), new Vector3(0.032f, winH - 0.10f, 0.05f), frameMat);
            }
            SchoolhouseRoomBuilder.CreateBox("ClinicTransom_H", winRoot.transform, new Vector3(winMidX, winMaxY - 0.44f, maxZ + 0.10f), new Vector3(winW - 0.10f, 0.045f, 0.055f), frameMat);

            // 顶部收起百叶帘盒
            Material blindMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_Blinds.mat", "Standard",
                new Color(0.64f, 0.72f, 0.70f, 1f), 0.26f, 0.15f);
            for (int s = 0; s < 5; s++)
            {
                SchoolhouseRoomBuilder.CreateBox($"VenetianSlat_{s}", winRoot.transform,
                    new Vector3(winMidX, winMaxY - 0.10f - s * 0.055f, maxZ + 0.02f),
                    new Vector3(winW - 0.16f, 0.012f, 0.045f), blindMat);
            }

            // 窗台标本瓶群
            SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(winRoot.transform, "WindowSillClinicVials",
                new Vector3(winMinX + 0.42f, winMinY + 0.06f, maxZ - 0.02f), scale: 0.92f);

            // 窗外冷青夜空 + 月盘 + 树影 + 细雨 + 冷青月光束
            BuildExteriorMoonAndRain(winRoot.transform, maxZ, winMinX, winMaxX, winMinY, winMaxY,
                skyColor: new Color(0.020f, 0.064f, 0.086f, 1f),
                moonSpotColor: new Color(0.46f, 0.86f, 0.94f, 1f),
                beamTint: new Color(0.38f, 0.82f, 0.88f, 0.11f),
                out windowBranchPivot);
        }

        // --- 5P 钟楼图书阅览室专属构件 ---

        private static void BuildLibraryMezzanineBalcony(
            Transform archRoot, float roomHalf, float ceilingY, Material darkWood, Material railWood, Material brassMat)
        {
            GameObject mez = new GameObject("LibraryMezzanineGallery");
            mez.transform.SetParent(archRoot, false);
            const float ledgeY = 2.28f;
            const float ledgeDepth = 0.48f;
            float roomSpan = roomHalf * 2f;

            // 东西南三壁悬挑二层图书挑台与竖柱木栏杆（留出北墙供巨型钟楼表盘花窗完整展现）
            SchoolhouseRoomBuilder.CreateBox("MezDeck_West", mez.transform, new Vector3(-roomHalf + ledgeDepth * 0.5f, ledgeY, 0f), new Vector3(ledgeDepth, 0.10f, roomSpan - 0.12f), darkWood);
            SchoolhouseRoomBuilder.CreateBox("MezDeck_East", mez.transform, new Vector3( roomHalf - ledgeDepth * 0.5f, ledgeY, 0f), new Vector3(ledgeDepth, 0.10f, roomSpan - 0.12f), darkWood);
            SchoolhouseRoomBuilder.CreateBox("MezDeck_South", mez.transform, new Vector3(0f, ledgeY, -roomHalf + ledgeDepth * 0.5f), new Vector3(roomSpan - 0.12f, 0.10f, ledgeDepth), darkWood);

            // 二层木栏扶手 + 均布栏杆立柱
            float railY = ledgeY + 0.66f;
            SchoolhouseRoomBuilder.CreateBox("MezHandrail_West", mez.transform, new Vector3(-roomHalf + ledgeDepth - 0.04f, railY, 0f), new Vector3(0.07f, 0.07f, roomSpan - 0.24f), railWood);
            SchoolhouseRoomBuilder.CreateBox("MezHandrail_East", mez.transform, new Vector3( roomHalf - ledgeDepth + 0.04f, railY, 0f), new Vector3(0.07f, 0.07f, roomSpan - 0.24f), railWood);
            SchoolhouseRoomBuilder.CreateBox("MezHandrail_South", mez.transform, new Vector3(0f, railY, -roomHalf + ledgeDepth - 0.04f), new Vector3(roomSpan - 0.24f, 0.07f, 0.07f), railWood);

            for (int i = -6; i <= 6; i++)
            {
                float p = i * 0.56f;
                SchoolhouseRoomBuilder.CreateBox($"MezBaluster_W_{i + 6}", mez.transform, new Vector3(-roomHalf + ledgeDepth - 0.04f, ledgeY + 0.34f, p), new Vector3(0.042f, 0.60f, 0.042f), darkWood);
                SchoolhouseRoomBuilder.CreateBox($"MezBaluster_E_{i + 6}", mez.transform, new Vector3( roomHalf - ledgeDepth + 0.04f, ledgeY + 0.34f, p), new Vector3(0.042f, 0.60f, 0.042f), darkWood);
                SchoolhouseRoomBuilder.CreateBox($"MezBaluster_S_{i + 6}", mez.transform, new Vector3(p, ledgeY + 0.34f, -roomHalf + ledgeDepth - 0.04f), new Vector3(0.042f, 0.60f, 0.042f), darkWood);
            }

            // 顶棚厚重钟楼木桁架横梁
            for (int b = -2; b <= 2; b++)
            {
                SchoolhouseRoomBuilder.CreateBox($"ClocktowerTrussBeam_{b + 2}", mez.transform,
                    new Vector3(0f, ceilingY - 0.14f, b * 1.55f), new Vector3(roomSpan, 0.24f, 0.22f), darkWood);
            }
            // 四角哥特重木立柱
            float fullH = ceilingY - FloorY;
            float pilY = (FloorY + ceilingY) * 0.5f;
            Vector2[] corners = { new Vector2(-roomHalf + 0.12f, roomHalf - 0.12f), new Vector2(roomHalf - 0.12f, roomHalf - 0.12f), new Vector2(-roomHalf + 0.12f, -roomHalf + 0.12f), new Vector2(roomHalf - 0.12f, -roomHalf + 0.12f) };
            for (int c = 0; c < corners.Length; c++)
            {
                SchoolhouseRoomBuilder.CreateBox($"TowerCornerPillar_{c}", mez.transform, new Vector3(corners[c].x, pilY, corners[c].y), new Vector3(0.24f, fullH, 0.24f), darkWood);
            }
        }

        private static void BuildClocktowerRoseWindow(
            Transform parent, float maxZ, Material darkFrameMat, Material brassMat, out Transform windowBranchPivot)
        {
            GameObject winRoot = new GameObject("MoonlightLatticeWindow");
            winRoot.transform.SetParent(parent, false);

            const float centerY = 1.92f;
            const float diameter = 2.52f;
            float zFace = maxZ - 0.06f;

            // 自发光背光巨型钟楼表盘玫瑰花窗（library_clockface_window.png），使用 36 边形真圆盘裁切，杜绝四角穿出木框！
            Material clockMat = CreateEmissiveArtMaterial(
                "Library5P_ClockfaceWindowMat", RoomArtDir + "/library_clockface_window.png",
                baseColor: new Color(0.95f, 0.94f, 0.92f, 1f),
                emissionColor: new Color(0.88f, 0.90f, 0.96f, 1f) * 0.90f);

            Mesh discMesh = SchoolhouseRoomBuilder.GetOrBuildPolygonPrismMesh(36);
            float radius = diameter * 0.5f;
            GameObject faceDisc = SchoolhouseRoomBuilder.CreateMeshObject(
                "ClocktowerRoseDialDisc", winRoot.transform, discMesh, clockMat,
                new Vector3(0f, centerY, zFace), Quaternion.Euler(-90f, 0f, 0f),
                new Vector3(radius, 0.02f, radius));
            var fmr = faceDisc.GetComponent<MeshRenderer>();
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 16 段立体雕花木框 + 黄铜内圈压条（严丝合缝包裹真圆表盘）
            const int segs = 16;
            float segLen = 2f * (radius + 0.08f) * Mathf.Sin(Mathf.PI / segs) + 0.04f;
            for (int i = 0; i < segs; i++)
            {
                float ang = i * (360f / segs);
                float rad = ang * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Sin(rad) * (radius + 0.03f), centerY + Mathf.Cos(rad) * (radius + 0.03f), zFace - 0.04f);
                var frameSeg = SchoolhouseRoomBuilder.CreateBox($"RoseFrame_{i}", winRoot.transform, pos, new Vector3(segLen, 0.16f, 0.18f), darkFrameMat);
                frameSeg.transform.rotation = Quaternion.Euler(0f, 0f, -ang);

                Vector3 brassPos = new Vector3(Mathf.Sin(rad) * (radius - 0.03f), centerY + Mathf.Cos(rad) * (radius - 0.03f), zFace - 0.08f);
                var brassSeg = SchoolhouseRoomBuilder.CreateBox($"RoseBrassRing_{i}", winRoot.transform, brassPos, new Vector3(segLen * 0.94f, 0.036f, 0.06f), brassMat);
                brassSeg.transform.rotation = Quaternion.Euler(0f, 0f, -ang);
            }

            // 钟楼花窗下方宽厚石木窗台 + 发光药剂瓶
            SchoolhouseRoomBuilder.CreateBox("ClockWindowLedge", winRoot.transform,
                new Vector3(0f, centerY - radius - 0.10f, zFace - 0.10f), new Vector3(diameter + 0.44f, 0.11f, 0.34f), darkFrameMat);
            SchoolhouseRoomBuilder.BuildGlowingApothecaryVials(winRoot.transform, "ClockLedgeVials",
                new Vector3(-0.78f, centerY - radius - 0.04f, zFace - 0.12f), scale: 0.92f);

            // 摇曳树影 Pivot（挂接给 TableAtmosphereController，使钟楼内部光影微动）
            GameObject pivotGo = new GameObject("WindowBranchPivot");
            pivotGo.transform.SetParent(winRoot.transform, false);
            pivotGo.transform.position = new Vector3(0f, centerY, zFace - 0.08f);
            windowBranchPivot = pivotGo.transform;

            // 从巨型钟楼圆窗倾泻而下的冷蓝银月聚光 + 体积光束
            var roseSpot = CreateSpotLight(winRoot.transform, "ClocktowerRoseSpotLight",
                new Vector3(0f, centerY + 0.25f, maxZ - 0.25f), new Vector3(0f, FloorY, 0.65f),
                new Color(0.58f, 0.76f, 1.0f, 1f), 3.6f, 13.0f, 62f, softShadow: false);
            Texture2D cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(SchoolhouseRoomBuilder.TexturesDir + "/RoomFx/window_mullion_cookie.png");
            if (cookie != null) roseSpot.cookie = cookie;

            BuildMoonbeamShafts(winRoot.transform, "Library5P_RoseBeamMat",
                new Vector3(0f, centerY + 0.15f, maxZ - 0.18f), new Vector3(0f, FloorY + 0.20f, 0.85f),
                new Color(0.54f, 0.74f, 1.0f, 0.10f), scaleHeight: 3.9f);
        }

        private static void BuildTowerDoubleDoor(Transform parent, Material darkWood, Material panelWood, Material brassMat, float zWall)
        {
            GameObject doorRoot = new GameObject("SouthHallwayDoor");
            doorRoot.transform.SetParent(parent, false);
            const float doorW = 1.54f, doorH = 2.28f;
            SchoolhouseRoomBuilder.CreateBox("TowerJamb_L", doorRoot.transform, new Vector3(-doorW * 0.5f - 0.07f, FloorY + doorH * 0.5f, zWall + 0.03f), new Vector3(0.14f, doorH, 0.14f), darkWood);
            SchoolhouseRoomBuilder.CreateBox("TowerJamb_R", doorRoot.transform, new Vector3(doorW * 0.5f + 0.07f, FloorY + doorH * 0.5f, zWall + 0.03f), new Vector3(0.14f, doorH, 0.14f), darkWood);
            SchoolhouseRoomBuilder.CreateBox("TowerLintel", doorRoot.transform, new Vector3(0f, FloorY + doorH + 0.08f, zWall + 0.04f), new Vector3(doorW + 0.36f, 0.16f, 0.16f), darkWood);
            for (int s = -1; s <= 1; s += 2)
            {
                float lx = s * doorW * 0.25f, lw = doorW * 0.485f;
                SchoolhouseRoomBuilder.CreateBox($"TowerLeaf_{s}", doorRoot.transform, new Vector3(lx, FloorY + doorH * 0.5f, zWall), new Vector3(lw, doorH - 0.04f, 0.07f), panelWood);
                SchoolhouseRoomBuilder.CreateBox($"TowerStrapTop_{s}", doorRoot.transform, new Vector3(lx, FloorY + 1.72f, zWall + 0.042f), new Vector3(lw - 0.06f, 0.055f, 0.018f), darkWood);
                SchoolhouseRoomBuilder.CreateBox($"TowerStrapBot_{s}", doorRoot.transform, new Vector3(lx, FloorY + 0.56f, zWall + 0.042f), new Vector3(lw - 0.06f, 0.055f, 0.018f), darkWood);
                CreateCylinder($"TowerRingHandle_{s}", doorRoot.transform, new Vector3(s * 0.12f, FloorY + 1.06f, zWall + 0.058f), new Vector3(0.08f, 0.016f, 0.08f), brassMat);
            }
        }

        // --- 6P 学生会档案礼堂专属构件 ---

        private static void BuildCouncilMarbleColumnsAndCoffers(
            Transform archRoot, float roomHalf, float ceilingY, Material marbleMat, Material darkTrimMat, Material goldMat)
        {
            GameObject cols = new GameObject("CouncilClassicalArchitecture");
            cols.transform.SetParent(archRoot, false);
            float fullH = ceilingY - FloorY;
            float colY = (FloorY + ceilingY) * 0.5f;

            // 四壁均布古典白色大理石圆柱 + 鎏金柱础与柱头
            Vector2[] colCoords =
            {
                new Vector2(-roomHalf + 0.18f,  roomHalf - 0.18f),
                new Vector2( roomHalf - 0.18f,  roomHalf - 0.18f),
                new Vector2(-roomHalf + 0.18f, -roomHalf + 0.18f),
                new Vector2( roomHalf - 0.18f, -roomHalf + 0.18f),
                new Vector2(-1.18f,  roomHalf - 0.14f),
                new Vector2( 1.18f,  roomHalf - 0.14f),
                new Vector2(-roomHalf + 0.14f,  1.45f),
                new Vector2(-roomHalf + 0.14f, -1.45f),
                new Vector2( roomHalf - 0.14f,  1.45f),
                new Vector2( roomHalf - 0.14f, -1.45f),
                new Vector2(-1.26f, -roomHalf + 0.14f),
                new Vector2( 1.26f, -roomHalf + 0.14f),
            };
            for (int i = 0; i < colCoords.Length; i++)
            {
                Vector2 c = colCoords[i];
                CreateCylinder($"MarbleColumn_{i}", cols.transform, new Vector3(c.x, colY, c.y), new Vector3(0.24f, fullH * 0.5f, 0.24f), marbleMat);
                SchoolhouseRoomBuilder.CreateBox($"ColumnBase_{i}", cols.transform, new Vector3(c.x, FloorY + 0.14f, c.y), new Vector3(0.34f, 0.28f, 0.34f), marbleMat);
                SchoolhouseRoomBuilder.CreateBox($"ColumnGoldRingB_{i}", cols.transform, new Vector3(c.x, FloorY + 0.30f, c.y), new Vector3(0.28f, 0.045f, 0.28f), goldMat);
                SchoolhouseRoomBuilder.CreateBox($"ColumnCapital_{i}", cols.transform, new Vector3(c.x, ceilingY - 0.14f, c.y), new Vector3(0.36f, 0.24f, 0.36f), marbleMat);
                SchoolhouseRoomBuilder.CreateBox($"ColumnGoldRingT_{i}", cols.transform, new Vector3(c.x, ceilingY - 0.28f, c.y), new Vector3(0.28f, 0.045f, 0.28f), goldMat);
            }

            // 礼堂井字形鎏金藻井顶梁
            float roomSpan = roomHalf * 2f;
            float[] offsets = { -2.1f, 0f, 2.1f };
            for (int i = 0; i < offsets.Length; i++)
            {
                SchoolhouseRoomBuilder.CreateBox($"CofferBeamX_{i}", cols.transform, new Vector3(0f, ceilingY - 0.12f, offsets[i]), new Vector3(roomSpan, 0.22f, 0.20f), darkTrimMat);
                SchoolhouseRoomBuilder.CreateBox($"CofferBeamZ_{i}", cols.transform, new Vector3(offsets[i], ceilingY - 0.12f, 0f), new Vector3(0.20f, 0.22f, roomSpan), darkTrimMat);
            }
        }

        private static void BuildCouncilStainedGlassWindow(
            Transform parent, float maxZ, Material stoneMat, Material goldMat, out Transform windowBranchPivot)
        {
            GameObject winRoot = new GameObject("MoonlightLatticeWindow");
            winRoot.transform.SetParent(parent, false);

            const float winW = 1.88f;
            const float winH = 2.60f;
            const float winMidY = 2.02f;
            float zFace = maxZ - 0.06f;

            // 自发光背光圣莉莉彩绘教堂高窗（council_stained_glass.png）
            Material stainedMat = CreateEmissiveArtMaterial(
                "CouncilHall6P_StainedGlassMat", RoomArtDir + "/council_stained_glass.png",
                baseColor: new Color(0.96f, 0.94f, 0.96f, 1f),
                emissionColor: new Color(0.92f, 0.88f, 1.0f, 1f) * 0.92f);

            GameObject glassQuad = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, "SaintLilyStainedGlass", winRoot.transform);
            glassQuad.transform.position = new Vector3(0f, winMidY, zFace);
            glassQuad.transform.rotation = Quaternion.identity;
            glassQuad.transform.localScale = new Vector3(winW, winH, 1f);
            var mr = glassQuad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = stainedMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 雕花大理石高窗立柱外框 + 顶部鎏金装饰檐
            SchoolhouseRoomBuilder.CreateBox("StainedFrame_L", winRoot.transform, new Vector3(-winW * 0.5f - 0.08f, winMidY, zFace - 0.05f), new Vector3(0.16f, winH + 0.18f, 0.20f), stoneMat);
            SchoolhouseRoomBuilder.CreateBox("StainedFrame_R", winRoot.transform, new Vector3( winW * 0.5f + 0.08f, winMidY, zFace - 0.05f), new Vector3(0.16f, winH + 0.18f, 0.20f), stoneMat);
            SchoolhouseRoomBuilder.CreateBox("StainedFrame_Top", winRoot.transform, new Vector3(0f, winMidY + winH * 0.5f + 0.09f, zFace - 0.06f), new Vector3(winW + 0.44f, 0.18f, 0.24f), stoneMat);
            SchoolhouseRoomBuilder.CreateBox("StainedGoldTrim_Top", winRoot.transform, new Vector3(0f, winMidY + winH * 0.5f - 0.01f, zFace - 0.12f), new Vector3(winW + 0.24f, 0.045f, 0.06f), goldMat);
            SchoolhouseRoomBuilder.CreateBox("StainedSill", winRoot.transform, new Vector3(0f, winMidY - winH * 0.5f - 0.06f, zFace - 0.10f), new Vector3(winW + 0.42f, 0.12f, 0.34f), stoneMat);

            GameObject pivotGo = new GameObject("WindowBranchPivot");
            pivotGo.transform.SetParent(winRoot.transform, false);
            pivotGo.transform.position = new Vector3(0f, winMidY, zFace - 0.08f);
            windowBranchPivot = pivotGo.transform;

            // 从彩绘花窗透射的皇家蓝宝石冷辉聚光与光束
            CreateSpotLight(winRoot.transform, "StainedGlassMoonSpot",
                new Vector3(0f, winMidY + 0.40f, maxZ - 0.28f), new Vector3(0f, FloorY, 0.70f),
                new Color(0.56f, 0.66f, 1.0f, 1f), 3.4f, 13.5f, 58f, softShadow: false);
            BuildMoonbeamShafts(winRoot.transform, "CouncilHall6P_StainedBeamMat",
                new Vector3(0f, winMidY + 0.35f, maxZ - 0.20f), new Vector3(0f, FloorY + 0.18f, 0.90f),
                new Color(0.52f, 0.58f, 1.0f, 0.10f), scaleHeight: 4.1f);
        }

        private static void BuildCouncilCrestBanner(Transform parent, string name, Vector3 pos, Quaternion rot, Material goldMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, rot);

            Material bannerMat = CreateEmissiveArtMaterial(
                "CouncilHall6P_CrestBannerMat", RoomArtDir + "/council_crest_banner.png",
                baseColor: new Color(0.92f, 0.88f, 0.86f, 1f),
                emissionColor: new Color(0.16f, 0.08f, 0.07f, 1f));

            const float w = 1.02f, h = 1.82f;
            GameObject cloth = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, "BannerCloth", root.transform);
            cloth.transform.localPosition = Vector3.zero;
            cloth.transform.localRotation = Quaternion.identity;
            cloth.transform.localScale = new Vector3(w, h, 1f);
            cloth.GetComponent<MeshRenderer>().sharedMaterial = bannerMat;

            // 顶部鎏金挂杆与两端球饰
            var rod = SchoolhouseRoomBuilder.CreateBox("BannerRod", root.transform, Vector3.zero, new Vector3(w + 0.22f, 0.042f, 0.042f), goldMat);
            rod.transform.localPosition = new Vector3(0f, h * 0.5f + 0.03f, -0.02f);
            rod.transform.localRotation = Quaternion.identity;
            var finL = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Sphere, "FinialL", root.transform);
            finL.transform.localPosition = new Vector3(-(w * 0.5f + 0.13f), h * 0.5f + 0.03f, -0.02f);
            finL.transform.localScale = Vector3.one * 0.08f;
            finL.GetComponent<MeshRenderer>().sharedMaterial = goldMat;
            var finR = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Sphere, "FinialR", root.transform);
            finR.transform.localPosition = new Vector3(w * 0.5f + 0.13f, h * 0.5f + 0.03f, -0.02f);
            finR.transform.localScale = Vector3.one * 0.08f;
            finR.GetComponent<MeshRenderer>().sharedMaterial = goldMat;
        }

        private static void BuildMarblePedestalWithStatue(
            Transform parent, string name, Vector2 posXZ, Material marbleMat, Material goldMat,
            string statueSlug, float statueHeight, float yawDeg)
        {
            GameObject ped = new GameObject(name);
            ped.transform.SetParent(parent, false);
            const float pedH = 1.02f;
            SchoolhouseRoomBuilder.CreateBox("PedestalPlinth", ped.transform, new Vector3(posXZ.x, FloorY + 0.08f, posXZ.y), new Vector3(0.56f, 0.16f, 0.56f), marbleMat);
            SchoolhouseRoomBuilder.CreateBox("PedestalShaft", ped.transform, new Vector3(posXZ.x, FloorY + 0.16f + (pedH - 0.28f) * 0.5f, posXZ.y), new Vector3(0.40f, pedH - 0.28f, 0.40f), marbleMat);
            SchoolhouseRoomBuilder.CreateBox("PedestalGoldBand", ped.transform, new Vector3(posXZ.x, FloorY + pedH - 0.12f, posXZ.y), new Vector3(0.46f, 0.035f, 0.46f), goldMat);
            SchoolhouseRoomBuilder.CreateBox("PedestalTopCap", ped.transform, new Vector3(posXZ.x, FloorY + pedH - 0.05f, posXZ.y), new Vector3(0.54f, 0.10f, 0.54f), marbleMat);

            SchoolhouseRoomBuilder.PlaceModelByHeight(ped.transform, $"{name}_Statue", statueSlug,
                targetHeight: statueHeight, bottomY: FloorY + pedH, centerXZ: posXZ, yawDeg: yawDeg,
                tint: new Color(0.86f, 0.84f, 0.80f, 1f), smoothness: 0.42f, metallic: 0.08f);
        }

        private static void BuildCouncilCeremonialDoor(Transform parent, Material darkWood, Material marbleMat, Material goldMat, float zWall)
        {
            GameObject doorRoot = new GameObject("SouthHallwayDoor");
            doorRoot.transform.SetParent(parent, false);
            const float doorW = 1.72f, doorH = 2.48f;
            SchoolhouseRoomBuilder.CreateBox("CouncilJamb_L", doorRoot.transform, new Vector3(-doorW * 0.5f - 0.09f, FloorY + doorH * 0.5f, zWall + 0.04f), new Vector3(0.18f, doorH, 0.18f), marbleMat);
            SchoolhouseRoomBuilder.CreateBox("CouncilJamb_R", doorRoot.transform, new Vector3( doorW * 0.5f + 0.09f, FloorY + doorH * 0.5f, zWall + 0.04f), new Vector3(0.18f, doorH, 0.18f), marbleMat);
            SchoolhouseRoomBuilder.CreateBox("CouncilPediment", doorRoot.transform, new Vector3(0f, FloorY + doorH + 0.12f, zWall + 0.06f), new Vector3(doorW + 0.48f, 0.22f, 0.22f), marbleMat);
            SchoolhouseRoomBuilder.CreateBox("CouncilGoldFrieze", doorRoot.transform, new Vector3(0f, FloorY + doorH + 0.01f, zWall + 0.12f), new Vector3(doorW + 0.34f, 0.045f, 0.06f), goldMat);

            for (int s = -1; s <= 1; s += 2)
            {
                float lx = s * doorW * 0.25f, lw = doorW * 0.485f;
                SchoolhouseRoomBuilder.CreateBox($"CouncilLeaf_{s}", doorRoot.transform, new Vector3(lx, FloorY + doorH * 0.5f, zWall), new Vector3(lw, doorH - 0.04f, 0.07f), darkWood);
                SchoolhouseRoomBuilder.CreateBox($"CouncilGoldInlayTop_{s}", doorRoot.transform, new Vector3(lx, FloorY + 1.72f, zWall + 0.042f), new Vector3(lw - 0.20f, 0.88f, 0.016f), goldMat);
                SchoolhouseRoomBuilder.CreateBox($"CouncilGoldInlayBot_{s}", doorRoot.transform, new Vector3(lx, FloorY + 0.68f, zWall + 0.042f), new Vector3(lw - 0.20f, 0.78f, 0.016f), goldMat);
                SchoolhouseRoomBuilder.CreateBox($"CouncilDoorHandle_{s}", doorRoot.transform, new Vector3(s * 0.10f, FloorY + 1.12f, zWall + 0.072f), new Vector3(0.036f, 0.22f, 0.045f), goldMat);
            }
        }

        // --- 通用视觉辅助 ---

        private static void BuildFramedWallArtwork(
            Transform parent, string name, string artTexPath, string matTag,
            Vector3 worldPos, Quaternion rot, float width, float height, Material frameMat, Color emissionTint)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, rot);

            Material artMat = CreateEmissiveArtMaterial(matTag, artTexPath, new Color(0.92f, 0.90f, 0.86f, 1f), emissionTint);
            GameObject quad = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, "ArtCanvas", root.transform);
            quad.transform.localPosition = new Vector3(0f, 0f, -0.025f);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(width, height, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = artMat;

            const float fT = 0.055f, fD = 0.05f;
            var top = SchoolhouseRoomBuilder.CreateBox("FrameTop", root.transform, Vector3.zero, new Vector3(width + fT * 2f, fT, fD), frameMat);
            top.transform.localPosition = new Vector3(0f, height * 0.5f + fT * 0.5f, -0.02f); top.transform.localRotation = Quaternion.identity;
            var bot = SchoolhouseRoomBuilder.CreateBox("FrameBot", root.transform, Vector3.zero, new Vector3(width + fT * 2f, fT, fD), frameMat);
            bot.transform.localPosition = new Vector3(0f, -height * 0.5f - fT * 0.5f, -0.02f); bot.transform.localRotation = Quaternion.identity;
            var lft = SchoolhouseRoomBuilder.CreateBox("FrameL", root.transform, Vector3.zero, new Vector3(fT, height, fD), frameMat);
            lft.transform.localPosition = new Vector3(-width * 0.5f - fT * 0.5f, 0f, -0.02f); lft.transform.localRotation = Quaternion.identity;
            var rgt = SchoolhouseRoomBuilder.CreateBox("FrameR", root.transform, Vector3.zero, new Vector3(fT, height, fD), frameMat);
            rgt.transform.localPosition = new Vector3( width * 0.5f + fT * 0.5f, 0f, -0.02f); rgt.transform.localRotation = Quaternion.identity;
        }

        private static void BuildExteriorMoonAndRain(
            Transform winRoot, float maxZ, float winMinX, float winMaxX, float winMinY, float winMaxY,
            Color skyColor, Color moonSpotColor, Color beamTint, out Transform windowBranchPivot)
        {
            float winW = winMaxX - winMinX, winH = winMaxY - winMinY;
            float winMidX = (winMinX + winMaxX) * 0.5f, winMidY = (winMinY + winMaxY) * 0.5f;

            Material glassMat = SchoolhouseRoomBuilder.CreateTransparentStandardMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_WindowGlass.mat",
                new Color(0.56f, 0.80f, 0.84f, 0.16f), 0.90f, 0.10f);
            GameObject glassPane = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, "WindowGlassPane", winRoot);
            glassPane.transform.position = new Vector3(winMidX, winMidY, maxZ + 0.12f);
            glassPane.transform.localScale = new Vector3(winW - 0.08f, winH - 0.08f, 1f);
            var gmr = glassPane.GetComponent<MeshRenderer>();
            gmr.sharedMaterial = glassMat;
            gmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Material skyMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/Infirmary3P_NightSky.mat", "Unlit/Color", skyColor, 0f, 0f);
            GameObject skyQuad = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, "ExteriorNightSky", winRoot);
            skyQuad.transform.position = new Vector3(winMidX, winMidY + 0.10f, maxZ + 1.05f);
            skyQuad.transform.localScale = new Vector3(5.2f, 4.2f, 1f);
            var smr = skyQuad.GetComponent<MeshRenderer>();
            smr.sharedMaterial = skyMat; smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; smr.receiveShadows = false;

            Material moonDiscMat = SchoolhouseRoomBuilder.CreateParticleMat(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/MoonDiscGlowMat.mat", "Legacy Shaders/Particles/Alpha Blended",
                SchoolhouseRoomBuilder.TexturesDir + "/RoomFx/moon_disc_glow.png", new Color(0.86f, 0.98f, 1.0f, 0.95f));
            GameObject moonQuad = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, "ExteriorMoonDisc", winRoot);
            moonQuad.transform.position = new Vector3(winMidX + 0.25f, winMaxY - 0.56f, maxZ + 0.94f);
            moonQuad.transform.localScale = new Vector3(1.18f, 1.18f, 1f);
            var mmr = moonQuad.GetComponent<MeshRenderer>();
            mmr.sharedMaterial = moonDiscMat; mmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mmr.receiveShadows = false;

            GameObject branchPivotGo = new GameObject("WindowBranchPivot");
            branchPivotGo.transform.SetParent(winRoot, false);
            branchPivotGo.transform.position = new Vector3(winMaxX + 0.18f, winMaxY - 0.45f, maxZ + 0.54f);
            windowBranchPivot = branchPivotGo.transform;
            Material branchMat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                SchoolhouseRoomBuilder.RoomMaterialsDir + "/BranchSilhouetteMat.mat", "Unlit/Color", new Color(0.015f, 0.025f, 0.038f, 1f), 0f, 0f);
            SchoolhouseRoomBuilder.CreateBranchSegment("MainBranch", windowBranchPivot, new Vector3(-0.55f, -0.18f, 0f), new Vector3(0f, 0f, 16f), new Vector3(1.32f, 0.040f, 0.040f), branchMat);
            SchoolhouseRoomBuilder.CreateBranchSegment("SubBranch_A", windowBranchPivot, new Vector3(-0.62f, -0.02f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.66f, 0.024f, 0.024f), branchMat);

            SchoolhouseRoomBuilder.BuildExteriorRainParticles(winRoot, new Vector3(winMidX, winMaxY + 0.12f, maxZ + 0.42f), winW);

            var moonSpot = CreateSpotLight(winRoot, "MoonlightWindowSpotLight",
                new Vector3(winMidX + 0.14f, 2.02f, maxZ + 0.72f), new Vector3(0.32f, FloorY, maxZ * 0.28f),
                moonSpotColor, 3.2f, 11.5f, 52f, softShadow: false);
            Texture2D cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(SchoolhouseRoomBuilder.TexturesDir + "/RoomFx/window_mullion_cookie.png");
            if (cookie != null) moonSpot.cookie = cookie;

            BuildMoonbeamShafts(winRoot, "Infirmary3P_BeamMat",
                new Vector3(winMidX, winMidY + 0.12f, maxZ - 0.12f), new Vector3(0.24f, FloorY + 0.16f, maxZ * 0.18f),
                beamTint, scaleHeight: 3.35f);
        }

        private static void BuildMoonbeamShafts(Transform parent, string matName, Vector3 beamStart, Vector3 beamTarget, Color tint, float scaleHeight)
        {
            Material beamMat = SchoolhouseRoomBuilder.CreateParticleMat(
                $"{SchoolhouseRoomBuilder.RoomMaterialsDir}/{matName}.mat",
                "Legacy Shaders/Particles/Additive",
                SchoolhouseRoomBuilder.TexturesDir + "/RoomFx/moonbeam_shaft.png", tint);
            Vector3 beamDir = (beamTarget - beamStart).normalized;
            Vector3 beamCenter = Vector3.Lerp(beamStart, beamTarget, 0.48f);
            float[] yawOffsets = { -15f, 0f, 15f };
            float[] widths = { 1.75f, 2.10f, 1.70f };
            for (int i = 0; i < yawOffsets.Length; i++)
            {
                GameObject shaft = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Quad, $"MoonbeamShaft_{i}", parent);
                shaft.transform.position = beamCenter + new Vector3((i - 1) * 0.14f, 0f, 0f);
                Quaternion baseRot = Quaternion.LookRotation(-Vector3.Cross(Vector3.right, beamDir), -beamDir);
                shaft.transform.rotation = baseRot * Quaternion.Euler(0f, yawOffsets[i], 0f);
                shaft.transform.localScale = new Vector3(widths[i], scaleHeight, 1f);
                var mr = shaft.GetComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = SchoolhouseRoomBuilder.CreateNoColliderPrimitive(PrimitiveType.Cylinder, name, parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Light CreateSpotLight(Transform parent, string name, Vector3 pos, Vector3 lookAt, Color color, float intensity, float range, float spotAngle, bool softShadow)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = spotAngle;
            l.shadows = softShadow ? LightShadows.Soft : LightShadows.None;
            if (softShadow) l.shadowStrength = 0.66f;
            return l;
        }

        private static Light CreatePointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void CreateDirectionalLight(Transform parent, string name, Quaternion rot, Color color, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        private static Material CreatePolyHavenTexMat(string matName, string texSlug, Color tint, float smoothness, float metallic, Vector2 tiling)
        {
            string dir = $"{SchoolhouseRoomBuilder.TexturesDir}/{texSlug}";
            string diffPath = null;
            string norPath = null;
            if (Directory.Exists(dir))
            {
                foreach (string raw in Directory.GetFiles(dir))
                {
                    if (raw.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                    string norm = raw.Replace('\\', '/');
                    string fn = Path.GetFileName(norm).ToLowerInvariant();
                    if (fn.Contains("_diff_")) diffPath = norm;
                    else if (fn.Contains("_nor_gl_")) norPath = norm;
                }
            }
            return SchoolhouseRoomBuilder.CreatePbrMaterial(
                $"{SchoolhouseRoomBuilder.RoomMaterialsDir}/{matName}.mat",
                diffPath, norPath, tint, smoothness, metallic, tiling);
        }

        internal static void EnsureThemedAssetImporters()
        {
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { SchoolhouseRoomBuilder.ModelsDir, SchoolhouseRoomBuilder.TexturesDir });
            int reimported = 0;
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
                        reimported++;
                    }
                    continue;
                }

                if (path.StartsWith(RoomArtDir + "/", StringComparison.OrdinalIgnoreCase))
                {
                    bool changed = false;
                    if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
                    if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
                    if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; changed = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                    if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; changed = true; }
                    if (ti.anisoLevel < 8) { ti.anisoLevel = 8; changed = true; }
                    if (changed)
                    {
                        ti.SaveAndReimport();
                        reimported++;
                    }
                }
            }
            if (reimported > 0)
            {
                Debug.Log($"[ThemedRoomArchitect] 已自动规范化 {reimported} 张 PBR 法线与主题艺术贴图导入设置。");
            }
        }

        private static Material CreateEmissiveArtMaterial(string matName, string texPath, Color baseColor, Color emissionColor)
        {
            Material mat = SchoolhouseRoomBuilder.CreateOrLoadMaterial(
                $"{SchoolhouseRoomBuilder.RoomMaterialsDir}/{matName}.mat", "Standard", baseColor, 0.22f, 0.04f);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", emissionColor);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }
    }
}
