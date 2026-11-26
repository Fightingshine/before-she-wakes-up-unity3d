# 素材来源与版权归属声明（Assets Attribution & Licenses）

本项目自研 C# 源代码、编辑器工具、离线测试套件与文档采用 [MIT License](LICENSE) 开源；**项目内使用的第三方 3D 模型、PBR 贴图、VRM 角色、开源插件、AI 辅助生成美术与系统字体各自遵循其独立许可条款，不包含在代码 MIT 协议授权范围内**。以下逐项公开完整来源与使用说明。

---

## 0. 原作桌游致敬与非商用声明

- 本项目玩法规则与题材改编自日本心理推理桌游 **《彼女が冷たくなる前に / 冰冷的她醒来之前（Before She Wakes Up / Embalming Girl）》**。
- 本仓库仅作为 **非商用学习、课程实践与技术研究用途** 的 Unity 3D 数字化实现，不代表原作官方发行版本，请勿用于任何商业用途；欢迎支持正版实体桌游。

---

## 1. 开源 3D 场景与道具模型（共 64 项，CC0 1.0 Public Domain）

- **来源**：[Poly Haven Models](https://polyhaven.com/models)（通过公开无鉴权 REST API 获取 1K FBX 及配套贴图，拉取脚本见 [Tools/download_room_assets.py](Tools/download_room_assets.py)）
- **存放路径**：`Assets/Game/Models/<slug>/`
- **许可协议**：**CC0 1.0 Universal（公共领域，免署名可商用）**

| 场景归属 | 模型 Slug 清单 | 数量 |
| :--- | :--- | :---: |
| **4 人局 · 午夜旧校舍教室（及主菜单）** | `wooden_table_02`, `desk_lamp_arm_01`, `vintage_oil_lamp`, `WoodenChair_01`, `wooden_bookshelf_worn`, `GothicCabinet_01`, `vintage_grandfather_clock_01`, `side_table_01`, `SchoolDesk_01`, `SchoolChair_01`, `medical_box`, `wine_bottles_01`, `book_encyclopedia_set_01`, `binder_notebook`, `brass_candleholders`, `fancy_picture_frame_01`, `lantern_chandelier_01`, `clipboard`, `vintage_pocket_watch`, `magnifying_glass_01` | 20 |
| **3 人局 · 旧校舍保健暗室** | `painted_wooden_chair_01`, `old_bed_frame`, `wheelchair_01`, `vintage_crutches_01`, `steel_frame_shelves_02`, `industrial_storage_cart`, `metal_office_desk`, `metal_stool_02`, `vintage_microscope`, `bleach_bottle`, `caged_hanging_light`, `mounted_fluorescent_lights`, `industrial_wall_sconce` | 13 |
| **5 人局 · 钟楼图书阅览室** | `dining_chair_02`, `wooden_display_shelves_01`, `standing_chalkboard_01`, `GothicCommode_01`, `mantel_clock_01`, `decorative_book_set_01`, `vintage_cabinet_01`, `ArmChair_01`, `Ottoman_01`, `ClassicConsole_01`, `wooden_lantern_01`, `wooden_candlestick`, `seadogs_compass`, `hanging_picture_frame_02`, `Chandelier_01` | 15 |
| **6 人局 · 学生会档案礼堂** | `GreenChair_01`, `marble_bust_01`, `gothic_statue`, `potted_plant_01`, `Sofa_01`, `gothic_coffee_table`, `chess_set`, `antique_ceramic_vase_01`, `vintage_wooden_drawer_01`, `brass_vase_01`, `brass_goblets`, `ornate_mirror_01`, `drawer_cabinet`, `vintage_telephone_wall_clock`, `fancy_picture_frame_02`, `Chandelier_02` | 16 |

---

## 2. 开源 PBR 材质贴图（共 18 套，CC0 1.0 Public Domain）

- **来源**：[Poly Haven Textures](https://polyhaven.com/textures)（1K `Diffuse` / `nor_gl` / `Rough` 通道）
- **存放路径**：`Assets/Game/Textures/<slug>/`
- **许可协议**：**CC0 1.0 Universal**

完整清单（18 套）：
- **4P 旧校舍基础**：`wood_table_worn`、`blue_plaster_wall`、`old_wood_floor`、`dark_wooden_planks`、`decrepit_wallpaper`、`quatrefoil_jacquard_fabric`
- **3P 保健暗室**：`terrazzo_tiles`、`square_tiled_wall`、`plaster_grey_04`、`fabric_leather_01`
- **5P 钟楼图书室**：`herringbone_parquet`、`floral_jacquard`、`castle_brick_07`、`leather_red_02`
- **6P 学生会礼堂**：`marble_tiles`、`marble_01`、`patterned_plaster_wall`、`velour_velvet`

---

## 3. 3D 二次元校园角色模型（9 个 VRM）与 UniVRM 插件

### 3.1 VRM 加载框架
- **UniVRM `0.131.4`**（`Packages/com.vrmc.gltf`、`Packages/com.vrmc.univrm`）
- **来源**：[vrm-c/UniVRM](https://github.com/vrm-c/UniVRM)（VRM Consortium）
- **许可协议**：**MIT License**

### 3.2 9 位校园角色 `.vrm` 模型（严格区分 CC0 与非 CC0 专属条款）

存放路径：`Assets/Game/Characters/`，拉取与预览脚本见 [Tools/fetch_vrm_candidates.py](Tools/fetch_vrm_candidates.py)。

| 项目文件名 | 游戏内角色 | 原始模型名称 | 版权方 / 来源 | 许可协议（请注意区分） |
| :--- | :--- | :--- | :--- | :--- |
| `Seat2_SuYan.vrm` | 苏砚 | Sendagaya Shibu | VRoid Studio Beta 示例（`madjin/vrm-samples`） | **CC0 1.0 Public Domain** |
| `Seat3_XiaMi.vrm` | 夏弥 | Vivi | VRoid Studio Beta 示例（`madjin/vrm-samples`） | **CC0 1.0 Public Domain** |
| `Pool_ShenWen.vrm` | 沈文 | Sakurada Fumiriya | VRoid Studio Beta 示例（`madjin/vrm-samples`） | **CC0 1.0 Public Domain** |
| `Pool_WeiQi.vrm` | 维琪 | Victoria Rubin | VRoid Studio Beta 示例（`madjin/vrm-samples`） | **CC0 1.0 Public Domain** |
| `Pool_BaiQi.vrm` | 白栖 | Vita | VRoid Studio Beta 示例（`madjin/vrm-samples`） | **CC0 1.0 Public Domain** |
| `Seat1_LinQian.vrm` | 林浅 | AvatarSample_A | `© pixiv Inc.`（VRoid Studio 正式示例） | **VRoid 官方示例条款**（非 CC0，允许商用/非商用与改変，需遵守 [官方条款](https://vroid.pixiv.help/hc/en-us/articles/4402394424089)） |
| `Pool_XingYao.vrm` | 星遥 | AvatarSample_B | `© pixiv Inc.`（VRoid Studio 正式示例） | **VRoid 官方示例条款**（非 CC0，同上） |
| `Pool_GuYan.vrm` | 顾言 | AvatarSample_C | `© pixiv Inc.`（VRoid Studio 正式示例） | **VRoid 官方示例条款**（非 CC0，同上） |
| `Pool_Alicia.vrm` | 艾莉西亚 | Alicia Solid | `© DWANGO Co., Ltd.`（`vrm-c/UniVRM` 测试模型） | **Alicia Solid 专属授权**（非 CC0，使用及二次分发须遵守 [Niconico 立体官方规则](https://3d.nicovideo.jp/alicia/rule.html)） |

- VRoid 旧版 CC0 示例说明索引：<https://vroid.pixiv.help/hc/en-us/articles/4402614652569>

---

## 4. 2D 角色卡面、主题场景插画、拟物 UI 与程序化贴图

| 资源类别 | 路径与数量 | 来源与制作方式 |
| :--- | :--- | :--- |
| **角色卡面与中央调和垫** | `Assets/Game/Resources/CardArt/`（15 张）<br>`Assets/Game/Textures/CardPortraitsRaw/`（14 张） | 13 张角色卡面（`president`, `monitor`, `top_student`, `young_lady`, `news`, `book`, `discipline`, `health_care`, `home_goer`, `prisoner`, `accomplice`, `infected_person`, `alien`）与中央调和垫（`preservation_mat`）：参考原桌游角色设定，通过 `seedream-5.5` AI 辅助高清无字重绘后程序化合帧。<br>统一金纹卡背（`card_back`）：由 `gpt-image-2.6-sunburst` 生成并经开源去噪工具 [CXP-2024/gpt-anime-denoise](https://github.com/CXP-2024/gpt-anime-denoise)（作者 B 站 UP 主 `hihihihi202`，MIT License）去噪处理。 |
| **主题房间定制艺术图** | `Assets/Game/Textures/RoomArt/`（5 张） | `infirmary_anatomy_chart.png`（保健室解剖挂图）、`library_clockface_window.png`（钟楼罗马花窗）、`library_star_chart.png`（黄金星象图）、`council_stained_glass.png`（礼堂彩绘花窗）、`council_crest_banner.png`（学生会纹章挂旗）：AI 辅助定制生成。 |
| **拟物 UI 精灵与艺术字** | `Assets/Game/Resources/UI/`（44 张） | 标题 Logo、8 张弹窗书法艺术字横幅、黄铜针筒进度条、纸签、手账、漫画气泡及印章图标等：AI 辅助生成 + Python `Pillow` 精抠与九宫格规范化处理。 |
| **Android 应用图标（Adaptive + Round + Legacy）** | `Assets/Game/Icons/Android/`（4 张 1024×1024） | 「沉睡少女 · 圣莉莉金月防腐徽章」：`seedream-5.5` 基于游戏调和垫与卡背双图风格锁定生成主徽章，`gpt-image-2.6` 生成无缝暗夜提花背景层，经 Python `Pillow` 提取 66dp 安全区透明前景层与 2x 超采样圆图标。 |
| **程序化光效与古籍贴图** | `Assets/Game/Textures/RoomFx/` | `window_mullion_cookie.png`（聚光灯窗格 Cookie）、`moonbeam_shaft.png`（体积月光束）、`moon_disc_glow.png`（月晕）及 7 套精装古籍封面与切线空间法线贴图：100% 由本项目 Python `Pillow` 脚本（[Tools/download_room_assets.py](Tools/download_room_assets.py)）程序化生成。 |

---

## 5. 音频资源（BGM 与交互 SFX）

- **路径**：`Assets/Game/Resources/Audio/`（共 9 个 44.1kHz WAV：`bgm_suspense.wav`、`sfx_card_deal.wav`、`sfx_card_place.wav`、`sfx_card_flip.wav`、`sfx_ui_click.wav`、`sfx_heartbeat.wav`、`sfx_reveal.wav`、`sfx_victory.wav`、`sfx_defeat.wav`）
- **来源**：100% 由本项目通过算法程序化合成，无第三方版权限制；亦可在 `Resources/Audio/` 中自由替换为任意外部 CC0 音频。

---

## 6. 中文字体

- 思源黑体简体中文版 Regular 2.005R，`SourceHanSansSC-Regular.otf`，用于常规界面文字。 [Adobe 官方版本](https://github.com/adobe-fonts/source-han-sans/releases/tag/2.005R)
- 思源宋体简体中文版 Regular 2.003R，`SourceHanSerifSC-Regular.otf`，用于标题和展示文字。 [Adobe 官方版本](https://github.com/adobe-fonts/source-han-serif/releases/tag/2.003R)
- 两款字体均采用 SIL Open Font License 1.1。源字体保存在 `Assets/Game/Resources/Fonts/`，原始版权和授权文本随包提供。 [思源黑体许可证](Assets/StreamingAssets/ThirdPartyLicenses/SourceHanSans-OFL.txt) · [思源宋体许可证](Assets/StreamingAssets/ThirdPartyLicenses/SourceHanSerif-OFL.txt)

---

## 7. 其它开源依赖与参考工具

- **Unity / Tuanjie Engine Packages**：`com.unity.ugui`、`com.unity.textmeshpro`、`com.unity.timeline` 等（遵循 Unity Companion / Package License）。
- **CXP-2024/gpt-anime-denoise**：<https://github.com/CXP-2024/gpt-anime-denoise>（MIT License，用于卡背图像离线去噪处理）。
- 完整 3D 模型、PBR 贴图与 VRM 角色检索流程参见：[docs/asset-sourcing-manual.md](docs/asset-sourcing-manual.md)。
