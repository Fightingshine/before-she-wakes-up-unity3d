# 冰冷的她醒来之前 · Unity 3D（Before She Wakes Up / Embalming Girl）

基于 **Unity / 团结引擎（Tuanjie `2022.3.61t14`，Built-in Render Pipeline）** 开发的《冰冷的她醒来之前》3D 心理推理桌游数字化实现，支持 **3～6 人官方规则**、**4 套独立 360° 实景暗夜校园房间**、**信息集推理 AI**、**Windows & Android 跨平台局域网联机**、**全席 3D 对局复盘**、**可交互新手教学关**，以及面向安卓全面屏手机/平板的深度 UI 与触控优化。

> **非商用声明**：本项目玩法与世界观致敬日本推理桌游《彼女が冷たくなる前に / 冰冷的她醒来之前》，仅供非商用学习与课程研究使用。全部 3D 模型、PBR 贴图、VRM 角色、美术、音频与字体的来源与许可条款请详见 [ASSETS_ATTRIBUTION.md](ASSETS_ATTRIBUTION.md)。

---

## 核心特性

- **完整 3 / 4 / 5 / 6 人官方规则引擎（纯 C# 零 Unity 依赖）**
  - 完整实现 13 种角色技能（学生会长、班长、优等生、大小姐、新闻部、图书委员、风纪委员、保健委员、归宅部、犯人、共犯、感染者、外星人）、5 级胜负优先级判定、1 张手牌锁定保护与原子回合存档。
  - 纯 C# 规则核心（`Assets/Game/Scripts/Core/`）与离线测试运行器 `Tools/CoreTestRunner` 解耦，可独立编译并运行百余项自动化回归测试。
- **4 套独立 360° 实景校园房间与 VRM 角色群像**
  - **3 人局**：旧校舍保健暗室（圆桌、病床隔帘、轮椅、显微镜与发光药剂架）
  - **4 人局 & 主菜单**：午夜旧教室（维多利亚胡桃木方桌、落地摆钟、书架与冷月体积光）
  - **5 人局**：钟楼图书阅览室（正五边形无缝斜接红木桌、罗马表盘花窗、二层藏书回廊）
  - **6 人局**：学生会档案礼堂（正六边形黑檀鎏金桌、圣莉莉彩绘尖拱花窗、大理石雕像与纹章挂旗）
  - 内置 9 人校园 VRM 角色池（基于 UniVRM 0.131.4），每局随机抽选落座，配备独立性格人设、防重叠漫画对白气泡与暗夜 MToon 光影适配。
- **信息集记忆与蒙特卡洛搜索 AI**
  - 严格基于玩家主观观测（`PlayerObservation`）与记忆追踪器（`PlayerKnowledgeTracker`）做决策，不偷看隐藏真值；支持 3 种性格策略、F2 透视推理面板与 F3 调试视角切换。
- **Windows / Android 局域网联机与 3D 全程复盘**
  - 支持多网卡 UDP 局域网广播发现与 TCP 权威房主同步，支持自由模式/积分模式、断线重连与私密手账。
  - 自动归档最近 20 局完整对局，支持进度条拖拽、关键帧标点跳转与上帝/任意席位视角切换。
- **安卓端深度 UI / 字号 / 触控适配**
  - 自动识别 `Desktop` / `MobileTablet` / `MobilePhone` 档位：桌面端 1080p 保持 1:1 零回归，安卓手机启用 `Expand` 全面屏防压缩、`Screen.safeArea` 挖孔/手势条避让、非线性字号放大曲线（含 TMP `<size=...>` 富文本标签同步缩放）、3 列可滚动角色图鉴、大触控热区、触控鸟瞰视角（「俯瞰」按钮）与系统返回键逐级收起。
  - 开启 TMP 动态字体 `m_ClearDynamicDataOnBuild` 减小包体，并在移动端自动切换 60fps / 2x MSAA / 4 逐像素光源 / 8x 各向异性滤波以平衡清晰度与功耗。

---

## 目录结构

```text
Assets/Game/
├── Animations/          # 相机动画控制器
├── Characters/          # 9 位校园 VRM 角色模型（来源见 ASSETS_ATTRIBUTION.md）
├── Editor/              # 一键装配、3/5/6P 场景构建、发布打包与手机布局预览工具
├── Materials/           # 牌桌、无缝多边形环形网格与房间材质资产
├── Models/              # 64 个 Poly Haven CC0 1K FBX 写实家具/道具模型
├── Resources/
│   ├── Audio/           # 9 个程序化合成 WAV 音效与流式 BGM
│   ├── CardArt/         # 15 张角色卡面、卡背与中央调和垫
│   ├── Config/          # GameConfig / CardCatalog ScriptableObject
│   ├── Fonts/           # TMP 中文字体资产（字体版权特别说明见下方）
│   ├── Prefabs/         # CardView 3D 实体卡牌预制体
│   ├── TabletopAvatars/ # 预装配的 9 位 VRM 角色预制体
│   ├── UI/              # 44 张拟物 UI 精灵与书法艺术字
│   └── CREDITS.txt      # 随包分发的素材来源与协议声明
├── Scenes/              # MainMenuScene + 3P/4P/5P/6P 全套 5 场景
├── Scripts/
│   ├── Core/            # 纯 C# 规则引擎、推理 AI、气泡求解器、移动端度量
│   ├── Data/            # 存档、复盘持久化与配置模型
│   ├── Lan/             # 局域网房间协议 v2、UDP 发现与权威房主
│   ├── Presentation/    # 3D 牌桌导演、射线/触控、相机氛围与角色表现
│   └── UI/              # 全套 uGUI + TMP 界面控制器与安全区适配器
└── Textures/            # 18 套 Poly Haven PBR 贴图 + RoomArt + RoomFx 程序化贴图

Tools/
├── CoreTestRunner/      # .NET 9 离线 C# 核心规则、AI、联机、气泡与安卓 UI 自动化测试
├── download_room_assets.py  # Poly Haven CC0 资产拉取与 Pillow 程序化贴图生成脚本
├── fetch_vrm_candidates.py  # VRM 候选模型镜像拉取与离线 GLB 预览图提取脚本
└── Build-LanValidation.ps1  # Windows 联机验证打包脚本

docs/
└── asset-sourcing-manual.md # Unity 3D 找模型、PBR 材质与 VRM 角色标准操作手册（SOP）
```

---

## 快速开始

### 1. 环境要求
- **引擎**：团结引擎 `2022.3.61t14`（Tuanjie Editor 1.6.13）或兼容的 Unity `2022.3 LTS`（Built-in Render Pipeline）
- **离线测试**：.NET 9 SDK（用于运行 `Tools/CoreTestRunner`）
- **素材脚本（可选）**：Python 3 + `Pillow`

### 2. 在引擎中运行与预览
1. 使用团结引擎 / Unity 2022.3 打开项目根目录。
2. 打开 `Assets/Game/Scenes/MainMenuScene.unity`，点击 **Play** 即可开始体验（支持单人 3～6 人局、新手教学关、局域网联机与复盘回放）。
3. 顶部扩展菜单 `冰冷的她/` 提供实用工具：
   - `1. 一键装配完整资源与双场景` / `1c. 仅重建 3/5/6 人特色主题场景`
   - `2. 校验场景与引用完整性`
   - `5. 发布测试版 (Windows x64)`
   - `6. 手机布局预览`：支持在桌面编辑器中一键切换 `模拟安卓手机 (2400×1080 · 20:9)` / `模拟安卓平板 (2560×1600)` / `模拟挖孔安全区` 及一键抓取实机布局图。

### 3. 运行离线自动化测试（无需启动 Unity）
```powershell
# 运行安卓 UI 度量、触控、漫画气泡求解器、新手教学与核心规则回归测试
dotnet run --project Tools\CoreTestRunner\CoreTestRunner.csproj -- `
  AndroidUi_ProfileDetection_DistinguishesDesktopPhoneAndTablet `
  AndroidUi_FontScaleAndRichText_BoostsSmallTextAndPreservesDesktopAndPercent `
  AndroidUi_ExpandCanvasAndSafeArea_NoVerticalShrinkAcrossAspectRatios `
  AndroidUi_TopHudModalAndBubbles_ZeroOverlapOn16x9And20x9Phones `
  AndroidUi_TouchDragThreshold_ScalesWithDpi `
  TableTouchTap_RejectsUiDragAndInterruptedGestures `
  BubbleSolver_SixPlayerCrowdedTurn_ZeroOverlapAndClearsTopToast `
  TutorialScenario_OfficialDeckPlayerStartsAndPlaysToEndgame `
  DeckHasExact24CardsAndOfficialDistribution
```

---

## 素材来源与版权许可总览

本项目明确区分 **自研代码** 与 **第三方素材** 的版权归属，完整逐项清单、链接与注意事项请参阅 **[ASSETS_ATTRIBUTION.md](ASSETS_ATTRIBUTION.md)**（以及游戏内随包文件 [Assets/Game/Resources/CREDITS.txt](Assets/Game/Resources/CREDITS.txt)）：

| 类别 | 数量 / 内容 | 来源 | 许可协议 |
| :--- | :--- | :--- | :--- |
| **自研代码与工具** | `Assets/Game/Scripts/`、`Editor/`、`Tools/`、`docs/` | 本项目原创 | **MIT License** |
| **3D 写实模型** | 64 个家具/道具模型（`Assets/Game/Models/`） | [Poly Haven Models](https://polyhaven.com/models) | **CC0 1.0 Public Domain** |
| **PBR 材质贴图** | 18 套建筑/面料贴图（`Assets/Game/Textures/`） | [Poly Haven Textures](https://polyhaven.com/textures) | **CC0 1.0 Public Domain** |
| **VRM 加载插件** | `UniVRM 0.131.4`（`com.vrmc.gltf`, `com.vrmc.univrm`） | [vrm-c/UniVRM](https://github.com/vrm-c/UniVRM) | **MIT License** |
| **3D 校园角色（CC0 组）** | 5 个 VRM（`Sendagaya Shibu`, `Vivi`, `Sakurada Fumiriya`, `Victoria Rubin`, `Vita`） | VRoid Studio Beta 示例（`madjin/vrm-samples`） | **CC0 1.0 Public Domain** |
| **3D 校园角色（官方条款组）** | 3 个 VRM（`AvatarSample_A / B / C`） | `© pixiv Inc.`（VRoid Studio 示例） | **VRoid 官方示例条款**（非 CC0，详见[条款](https://vroid.pixiv.help/hc/en-us/articles/4402394424089)） |
| **3D 校园角色（Niconico 组）** | 1 个 VRM（`Alicia Solid`） | `© DWANGO Co., Ltd.` | **Alicia Solid 许可条款**（非 CC0，详见[规则](https://3d.nicovideo.jp/alicia/rule.html)） |
| **2D 卡面 / 房间图 / UI** | 15 张卡面、5 张房间艺术图、44 张拟物 UI | AI 辅助生成（`seedream-5.5` / `gpt-image-2.6-sunburst`）+ [gpt-anime-denoise](https://github.com/CXP-2024/gpt-anime-denoise)（MIT）+ Python `Pillow` 加工 | 仅作本项目非商用展示 |
| **程序化光效与音频** | `RoomFx` 贴图、9 个 44.1kHz WAV 音效与 BGM | Python / 算法 100% 程序化生成 | 无第三方版权限制 |
| **中文字体（重要）** | `SimHei.ttf`（中易黑体）、`STZHONGS.TTF`（华文中宋） | 系统 / 商业版权字体 | **非开源（不在 MIT 范围内）**；二次公开发布或商用请替换为思源黑体/思源宋体等 OFL 开源字体 |

---

## 开源协议

- 本项目原创源代码、编辑器脚本、测试运行器与文档基于 **[MIT License](LICENSE)** 开源。
- 第三方资产、VRM 角色、专有字体与原作桌游 IP 权利均归其各自权利人所有，详见 [ASSETS_ATTRIBUTION.md](ASSETS_ATTRIBUTION.md)。
