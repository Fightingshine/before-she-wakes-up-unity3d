# 《冰冷的她醒来之前》深夜旧校舍室内实景设计文档

- **日期**：2026-11-23
- **适用场景**：`MainMenuScene.unity`（封面主菜单）与 `TabletopScene.unity`（4 人对局牌桌）
- **视觉主题**：**深夜旧校舍「图书档案室 × 秘密药剂角」**（与现有「旧档案手账 × 防腐药剂」UI 语言及复古实体牌面保持 100% 统一）
- **实现策略**：方案 C —— 模块化旧校舍硬装建筑 + Poly Haven CC0 1K 写实家具/道具 + 月光窗格投影与体积光束 + 窗外细雨树影 + 三席桌角微叙事小物 + 对局 `Tab` 抬头环顾

---

## 1. 设计目标与约束

1. **彻底消除“孤桌悬空感”**：构建完整的四墙围合旧校舍室内空间（地板、地毯、护墙板、斑驳墙面、屋顶横梁、真镂空木格高窗），让封面与对局视野内的每一寸留白都呈现出厚重、真实、潮湿阴郁的圣莉莉旧校舍质感。
2. **双镜头视锥分别最优化**：
   - `MainMenuScene` 压低机位（约 13°~16° 微俯视角），右侧 55% 视野完整展露高大月光格子窗、斜射光束、老式落地钟、哥特药剂柜与围桌木椅；左侧 45% 保持暗幕与深色旧书架背景，确保标题 Logo 与 5 枚档案纸签绝对清晰。
   - `TabletopScene` 默认保持稳健 **50° 俯视操盘视角**，绝不削弱 12 牌区的阅读与射线点击体验；通过精确布设地板、古董地毯、3 把围桌木椅、左侧书架底排、右侧药剂边桌与地板月光窗格投影填满画面四周；同时新增 **按住 `Tab` 抬头环顾房间** 交互。
3. **100% 零遮挡、零碰撞冲突**：
   - 所有新增室内建筑、家具与桌角小物均移除多余 `Collider` 或放置在 `Default` 层（绝不进入 `Layer 8 InteractiveCard` 与 `Layer 9 InteractiveZone`），杜绝任何射线拦截。
   - 桌角三席小物严格避开 `TableSlotLayout` 定义的 12 个卡牌区（间距 ≥ 18cm）。
4. **Built-in 管线性能与画质平衡**：
   - 统一使用 Poly Haven CC0 1K 贴图与精简网格，保持 60+ FPS 与零编译告警。
   - 运行时与项目设置同步确保 `QualitySettings.pixelLightCount >= 8`、`antiAliasing >= 4`、`anisotropicFiltering = ForceEnable`。

---

## 2. 房间空间坐标与双镜头构图

基准坐标沿用现有工程约定：**牌桌顶面中心为 `(0, 0, 0)`**，桌宽 `X ∈ [-1.34, +1.34]`，桌深 `Z ∈ [-0.85, +0.85]`，室内木地板位于 `Y = -0.82m`。

### 2.1 房间尺寸与硬装结构

| 构件 | 坐标 / 尺寸 | 材质（Poly Haven CC0 PBR） | 说明 |
| :--- | :--- | :--- | :--- |
| 木地板 (`RoomFloor`) | `Y = -0.82`, 覆盖 `6.8m × 6.2m` | `old_wood_floor` (`Tiling 3×3`) | 温暖做旧深棕长条实木地板 |
| 复古地毯 (`AntiqueRug`) | `Y = -0.814`, `3.70m × 2.85m`, 居中 `(0, 0.05)` | `quatrefoil_jacquard_fabric`（暗酒红古金调色）+ 暗金滚边 | 承托牌桌与 3 把围桌木椅，丰富俯视层次 |
| 四面主墙 | 后 `Z=+2.55` / 前 `Z=-3.05` / 左 `X=-3.20` / 右 `X=+3.20`，高 `3.77m`（`Y ∈ [-0.82, +2.95]`） | 下半 `Y ∈ [-0.82, +0.58]` 为 `dark_wooden_planks` 护墙板；上半 `Y ∈ [+0.58, +2.95]` 为 `blue_plaster_wall` / `decrepit_wallpaper` | 后墙在 `X ∈ [+0.15, +1.75], Y ∈ [+0.12, +2.38]` 位置做真开洞，嵌装实木格子窗 |
| 踢脚线 / 腰线 / 木立柱 / 顶梁 | 沿四壁与天花 `Y = +2.85` 环绕 | 深胡桃木 PBR (`dark_wood`) | 塑造旧校舍厚重建筑纵深与立体阴影 |
| 高大木格月光窗 (`MoonlightLatticeWindow`) | 后墙 `X = +0.95, Z = +2.55`，洞口 `1.60m × 2.26m` | 深木窗框 + `3×4` 田字实木窗棂 + 极淡冷蓝半透明玻璃片 | 窗外 `Z = +3.35` 放置夜空幕板、微发光冷月圆盘、摇曳树枝剪影与冷月细雨粒子 |

### 2.2 核心家具与道具布位表（实测验证双视锥可见）

| 物体 | Poly Haven CC0 模型 / 来源 | 世界坐标 `(X, Y_bottom, Z)` | 朝向 `Yaw` | 归一化高度/尺寸 | 视觉职责 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 围桌木椅 1（林浅席） | `WoodenChair_01` | `(-1.62, -0.82, +0.06)` | `82°` | 高 `0.94m` | 对局左侧清晰可见椅背与坐垫 |
| 围桌木椅 2（苏砚席） | `WoodenChair_01` | `( 0.02, -0.82, +1.18)` | `173°` | 高 `0.94m` | 对局正上方清晰可见椅背，封面居中偏后衬托仪式感 |
| 围桌木椅 3（夏弥席） | `WoodenChair_01` | `(+1.62, -0.82, +0.04)` | `-78°` | 高 `0.94m` | 对局右侧清晰可见椅背与坐垫 |
| 左后高大书架 | `wooden_bookshelf_worn` | `(-1.95, -0.82, +2.20)` | `0°` | 高 `2.15m` | 封面左后背景（暗幕后隐现厚重书脊） |
| 左侧靠墙书架 | `wooden_bookshelf_worn` | `(-2.72, -0.82, +0.35)` | `90°` | 高 `2.15m` | 对局左边缘可见暗影书架底层与古籍 |
| 哥特档案药剂柜 | `GothicCabinet_01` | `(-0.58, -0.82, +2.18)` | `0°` | 高 `2.05m` | 封面居中偏左英雄道具，柜顶置古铜烛台与药瓶 |
| 复古落地摆钟 | `vintage_grandfather_clock_01` | `(+2.32, -0.82, +2.15)` | `-22°` | 高 `2.28m` | 封面右侧竖向构图锚点，呼应“距她醒来倒计时” |
| 右侧药剂边桌 | `side_table_01` | `(+2.18, -0.82, +0.52)` | `-90°` | 高 `0.78m` | 桌面高度直入对局 50° 镜头右侧视野，承载医疗箱与发光药剂瓶 |
| 旧校舍课桌（远角） | `SchoolDesk_01` + `SchoolChair_01` | `(-2.35, -0.82, -0.95)` | `78°` | 桌高 `0.74m` | 强化“废弃旧校舍”校园叙事 |
| 旧医疗箱 | `medical_box` | `(+2.14, -0.04, +0.32)`（置右侧边桌上） | `-112°` | 高 `0.24m` | “防腐/保健室”核心符号道具，对局右侧直接可见 |
| 药剂玻璃瓶群 | `wine_bottles_01` + 程序定制发光标本瓶 | 右侧边桌 `(+2.20, -0.04, +0.72)` & 哥特柜顶 | 多角度 | `0.16~0.30m` | 暗绿/琥珀玻璃与翠绿/酒红微光液柱，呼应顶部注射器 |
| 精装古籍堆 ×3 | `book_encyclopedia_set_01` | 左侧地板、边桌底层、书架层板 | 错落 | `0.22~0.28m` | 填充书架与地板自然杂乱感 |
| 古铜烛台 ×2 | `brass_candleholders` | 哥特柜顶 `(-0.56, +1.23, +2.16)` & 右边桌角 | 错落 | 高 `0.28m` | 附带暖橙摇曳烛火光球，照亮后景层次 |
| 古画框与高悬吊灯 | `fancy_picture_frame_01` / `lantern_chandelier_01` | 左/右墙面 `Y=+1.42` & 吊灯 `(0, +2.25, +0.25)` | 贴墙/垂吊 | `0.65m` / `0.75m` | 封面与 `Tab` 抬头环顾时展现天花纵深 |

### 2.3 三席桌角微叙事小物（经 `TableSlotLayout` 坐标严审，零重叠）

| 席位 | 道具 | 桌面坐标 `(X, Y, Z)` | 最近牌区边界距离 |
| :--- | :--- | :--- | :--- |
| 林浅（左前角） | `clipboard`（调查记录夹板，缩至 `0.17m`） | `(-1.14, 0.003, -0.64)` | 距玩家怀疑区 (`x=-0.90`) `24cm`、距林浅手牌 (`z=-0.29`) `35cm` |
| 苏砚（后缘偏左） | `vintage_pocket_watch` (`0.08m`) + `magnifying_glass_01` (`0.15m`) | `(-0.68, 0.003, +0.73)` | 距苏砚手牌 (`x=-0.44`) `24cm`、距台灯底座 (`-1.08, +0.62`) `41cm` |
| 夏弥（右前角） | 定制 2 支迷你带塞发光防腐小药瓶 + 铜底座 (`0.09m`) | `(+1.14, 0.003, -0.64)` | 距玩家正面区 (`x=+0.90`) `24cm`、距夏弥手牌 (`z=-0.29`) `35cm` |

### 2.4 双场景摄像机参数与 `Tab` 抬头环顾

- **`MainMenuScene` 封面镜头**：
  - 基础位置 `(-0.34, 0.92, -1.78)`，注视目标 `(+0.18, 0.30, +0.52)`（约 `14.8°` 微俯角），`FOV = 44°`。
  - `MainMenuController.Update()` 保持缓慢电影微摇（`X ±0.10m`, `Y ±0.025m`，周期约 28 秒），让月光窗束与桌上卡牌产生细腻视差。
  - 封面桌上 3 张静态复古展示牌位置微调至右侧桌面前景，保证在低机位下完整清晰地被台灯照亮。
- **`TabletopScene` 对局镜头与 `CameraRig` 解耦**：
  - 引入父节点 `CameraRig` 挂载原 `Animator`（`TableCameraController.controller`，继续驱动 `NormalTable` ↔ `EndgameFocus` 状态机）；`Main Camera` 作为 `CameraRig` 子节点，默认 `localPosition = Vector3.zero, localRotation = Quaternion.identity`。
  - 当玩家在非弹窗/非终局状态下按住 **`Tab`** 键时，`TableAtmosphereController` 平滑将 `Main Camera` 移向世界目标位 `(0, 1.04, -1.66)`、俯角 `16°`，并响应鼠标水平位置产生 `±18°` 左右轻眺；松开 `Tab` 后以 `lerpSpeed = 5.5` 丝滑归零至 50° 操盘视角。
  - 在顶部工具栏增加轻量提示或在「档案规则」中说明 `按住 Tab 抬头环顾旧校舍`，不给 HUD 增加额外杂乱按钮。

---

## 3. 光影层次与动态暗夜氛围

### 3.1 六灯三色温方案（Built-in `pixelLightCount = 8`）

1. **`DeskLampSpotLight`**（保留，Spot，Soft Shadows，暖金 `#FFCC8F`，`intensity = 2.35`，`spotAngle = 122°`）：桌面绝对主角光。
2. **`OilLampPointLight`**（保留，Point，无阴影，暖琥珀 `#FF9E47`，`intensity = 1.60`）：右桌角摇曳暖光。
3. **`HandWarmFillLight`**（保留，Point，无阴影，柔和暖白 `#FFE6C7`，`intensity = 0.85`）：确保玩家手牌卡面文字零阴影清晰。
4. **`MoonlightWindowSpotLight`**（新增，Spot，Soft Shadows，冷月蓝 `#76A8F0`，`intensity = 2.80`，`range = 9.5m`，`spotAngle = 62°`）：置于高窗外侧 `(1.05, 1.85, 3.25)` 斜照入室，指向 `(0.35, -0.82, 0.15)`，挂载程序生成的 **`window_mullion_cookie.png`（灰度 Spot Cookie 贴图）**，在地板、地毯与桌后沿投出锐利又柔和的冷蓝田字窗格光影。
5. **`CabinetCandlePointLight`**（新增，Point，无阴影，温烛橙 `#FF9942`，`intensity = 1.35`，`range = 4.2m`）：位于后左哥特柜顶烛台上方，随时间轻微摇曳，勾勒书架、挂画与药剂瓶轮廓。
6. **`MoonlightDirectional`**（调柔，Directional，无阴影，冷灰蓝 `#4B6B9B`，`intensity = 0.30`）：极轻全局轮廓补光，彻底避免房间死黑或盖过主光层次。

### 3.2 动态暗夜氛围组件（Built-in 原生轻量实现）

- **斜射丁达尔月光光束（Volumetric God-Rays）**：程序生成一张无硬边柔光渐变光柱贴图 `Assets/Game/Textures/RoomFx/moonbeam_shaft.png`，在月光窗内侧交叉叠放 3 片低透明度（`alpha 0.06~0.09`）半透明光片，禁用阴影与射线。
- **窗外夜空、冷月、微曳树影与细雨**：
  - 窗外背景幕（`Z = +3.45`）：深邃暗蓝夜空 + 柔和冷月光晕贴图；
  - 剪影枝条组（`WindowBranchPivot`）：位于玻璃与月盘之间，`TableAtmosphereController` 驱动其以缓慢正弦+柏林噪声微幅摇曳；
  - 窗外斜落细雨（`WindowRainParticles`）：Unity 原生 `ParticleSystem`，拉长 Stretched Billboard 细雨丝在月光背光照耀下隐约闪动，严格限定在窗框外部盒体内，绝不穿进室内。
- **发光药剂标本瓶**：在右侧药剂边桌与哥特柜顶生成带透明玻璃外壳与柔亮翠绿/酒红内液芯的药瓶集群，无须额外高昂 Shader 即可在 Built-in 管线下呈现精致玻璃微光。

---

## 4. 模块化代码与资产架构

为避免单文件膨胀，严格按职责拆分：

1. **`Tools/download_room_assets.py`**（一次性离线拉取脚本，使用国内可直连的 Poly Haven 官方 CDN，并在失败时自动重试）：
   - 下载所有 12 组 1K CC0 模型（FBX + 1K 贴图）与 4 组 PBR 材质贴图到 `Assets/Game/Models/`、`Assets/Game/Textures/`；
   - 生成两张专用轻量程序纹理：`Assets/Game/Textures/RoomFx/window_mullion_cookie.png`（窗格 Spotlight Cookie）与 `Assets/Game/Textures/RoomFx/moonbeam_shaft.png`（月光体积光束）；
   - 更新 `Assets/Game/Resources/CREDITS.txt` 完整列明所有新增 CC0 资产署名。
2. **`Assets/Game/Editor/SchoolhouseRoomBuilder.cs`**（新增 Editor 场景装配模块）：
   - 独立负责：室内四壁/护墙板/天花梁/地板/地毯构建、真镂空木格月光窗与窗外夜空/细雨/树影构建、所有 Poly Haven CC0 家具与三席小物归一化摆放、发光药剂瓶生成、6 灯三色温光照与体积光束装配；
   - 向 `ProjectSceneBuilder` 暴露单一清晰入口 `BuildRoom(bool includePreservationMat, out RoomAtmosphereBindings bindings)`，大幅瘦身 `ProjectSceneBuilder.cs`。
3. **`Assets/Game/Editor/ProjectSceneBuilder.cs`**（轻量调整）：
   - 配置新 PBR 法线贴图、Cookie 贴图（`TextureImporterType.Cookie`）与光束贴图导入参数；
   - 将 `BuildDarkSchoolhouseEnvironment` 委托给 `SchoolhouseRoomBuilder.BuildRoom`；
   - 在 `TabletopScene` 中创建 `CameraRig -> Main Camera` 层级，挂载 `Animator` 至 `CameraRig`；
   - 在 `MainMenuScene` 中将初始相机切换为低机位电影视角并微调 3 张展示牌位置。
4. **`Assets/Game/Scripts/Presentation/TableAtmosphereController.cs`**（扩展运行时动态）：
   - 新增可选引用 `cabinetCandleLight`、`windowBranchPivot`、`peekCameraTransform`、`cameraRigTransform` 及 `enableTabPeek` 开关（仅在 `TabletopScene` 开启，`MainMenuScene` 保持关闭不干扰封面运镜）；
   - 实现烛火摇曳、窗外枯枝微曳、`QualitySettings.pixelLightCount = 8` 运行时保障，以及不干扰 `Animator` 的 **`Tab` 抬头环顾平滑插值**（自动规避弹窗/终局状态）。
5. **`Assets/Game/Scripts/UI/MainMenuController.cs`**（微调封面运镜）：
   - 将 `Update()` 中的封面摄像机呼吸摇移更新为适配低机位电影构图的中心点与注视点。

---

## 5. 验收与验证清单

1. **零报错/零告警**：`CoreTestRunner` 继续 30/30 通过；团结引擎重新执行 `冰冷的她 → 1. 一键装配完整资源与双场景` 与 `2. 校验场景与引用完整性`，Console 报错与警告数均为 `0`。
2. **封面实景检验**：进入 `MainMenuScene`，确认左侧标题与 5 枚纸签清晰无遮挡，右侧完整呈现牌桌、木椅、月光高窗、斜射光束、窗外细雨树影、哥特药剂柜与落地摆钟。
3. **对局实景与操盘检验**：进入 `TabletopScene`，确认默认 50° 视角下四周木地板/古董地毯/3 把木椅/右侧医疗箱药瓶边桌/地板冷蓝窗格投影均清晰可见，12 牌区与怀疑区 100% 无遮挡无重叠；按住 `Tab` 可丝滑抬头环顾整间档案室，松开丝滑归位，且终局相机聚焦动画（`IsEndgame`）正常工作。
