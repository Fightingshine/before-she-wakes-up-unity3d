# 《冰冷的她醒来之前》Unity 3D 现代化重制版 — 设计规范文档

- **日期**：2026-11-23
- **目标工程**：`e:\unity\project\coursexam`（团结引擎 `1.6.13` / Unity `2022.3.61t14`，3D Built-in Render Pipeline）
- **原型来源**：大一 C/C++ EasyX + Winsock TCP 作业 `D:\code\c-learning\c-language-homework\冰冷的她醒来之前`
- **课程目标**：游戏开发基础期末项目（覆盖 A–E 评分维度优秀线，满足 3 分钟稳定演示、答辩三问与 AI 使用三句话规范）

---

## 1. 项目定位与核心设计目标

### 1.1 改造目标
将大一时期的 `720×480` 2D 简易局域网原型全面升级为**具备暗黑校园悬疑氛围的 3D 桌面推理卡牌游戏**：
1. **玩法完整化**：补齐旧版缺失的**正面打出角色技能（全部 13 种角色 / 16 张牌）**与**终局 1→5 优先级胜负判定**。
2. **单人畅玩 + 联机预留**：以**单人 + 3 名性格化记牌 AI**为核心交付闭环（确保 3 分钟答辩零翻车），通过统一 `IPlayerAgent` 接口为后续局域网联机留出零侵入扩展点。
3. **3D 沉浸式桌游表现**：采用类《邪恶冥刻（Inscryption）》暗夜旧校舍木桌视角、暖色台灯 + 冷蓝月光、3D 实体卡牌碰撞体射线点选与平滑翻牌/飞牌动画，并重绘统一风格的高清角色立绘与清晰可读的卡面排版。
4. **课程评分全维度对齐**：自然覆盖课内 **6 类核心技术模块**（UI、动画、物理/射线、音频、资源加载、本地存档）及 L05 预制体复用、委托事件解耦与 Inspector 面板调参。

### 1.2 明确不做的范围（YAGNI 取舍）
- 本阶段**不实装网络联机代码**（Socket/Mirror），仅保留 `IPlayerAgent` 接口边界；原因是在有限时间内优先保障单人 AI 全规则零卡死闭环与答辩稳定性。
- 本阶段**不使用 Rigidbody 重力抛牌**，而采用 `BoxCollider + Physics.Raycast` + 曲线协程动画；原因是 3D 刚体牌堆容易穿模弹飞导致流程死锁。
- 本阶段**聚焦 4 人局标准 16 张牌**，不做 5~7 人扩展包，以保证 3 分钟演示节奏紧凑、测试覆盖充分。

---

## 2. 游戏规则内核规范（4 人局 16 张牌）

### 2.1 牌组构成（16 张，总点数 14，开局每人 4 张）

| 枚举名 (`CardType`) | 中文名 | 点数 | 份数 | 阵营 (`Faction`) | 胜负优先级 | 正面打出技能（完整电子化规则） |
|---|---|---:|---:|---|---:|---|
| `President` | 学生会长 | 3 | 1 | 学生 (`Student`) | 4 | 持有者为先手起始玩家；正面打出无效果 |
| `Monitor` | 班长 | 2 | 1 | 学生 (`Student`) | 4 | 选择 1 名其他玩家，双方各选 1 张手牌背面互换 |
| `TopStudent` | 优等生 | 2 | 1 | 学生 (`Student`) | 4 | 除使用者外：持有【犯人】的玩家必须秘密回应；持有【外星人】的玩家可自主选择是否伪装犯人回应。使用者私密查看回应者座位列表（0~2 人） |
| `YoungLady` | 大小姐 | 1 | 1 | 学生 (`Student`) | 4 | 选择 1 名其他玩家随机抽取其 1 张手牌查看，再选自己 1 张手牌背面返还给该玩家（可返还原牌） |
| `News` | 新闻部 | 1 | 2 | 学生 (`Student`) | 4 | 全部 4 名玩家各自选择 1 张手牌，同时背面传给左手边（顺时针 `(id + 1) % 4`）玩家 |
| `Book` | 图书委员 | 1 | 2 | 学生 (`Student`) | 4 | 秘密查看当前调和区中的所有扣置卡牌（保持顺序；若为空则提示跳过） |
| `Discipline` | 风纪委员 | 1 | 2 | 学生 (`Student`) | 4 | 选择 1 名其他玩家，秘密查看其当前全部手牌 |
| `HealthCare` | 保健委员 | 1 | 1 | 学生 (`Student`) | 4 | 从其他玩家正面已打出的牌中选择 1 张**非保健委员**牌加入自己手牌（若无合法目标则空发动并提示） |
| `HomeGoer` | 归宅部 | 0 | 1 | 归宅部 (`HomeGoer`) | 5 | 可选将自己 1 张手牌（含【犯人】）与调和区 1 张扣置牌盲换（可跳过；若调和区为空则提示跳过） |
| `Prisoner` | 犯人 | 0 | 1 | 犯人 (`Criminal`) | 3 | **禁止主动打出**（正面、调和、怀疑均不可选）；**允许**作为班长/大小姐/新闻部/归宅部等技能的交换/传牌对象被移动 |
| `Accomplice` | 共犯 | 0 | 1 | 共犯 (`Accomplice`) | 3 | 选择任意玩家面前 1 张反面怀疑牌，转移至另一名不同玩家面前（若全场无怀疑牌则空发动并提示） |
| `InfectedPerson` | 感染者 | 0 | 1 | 感染者 (`Infected`) | 2 | 置入自己正面区；在**你的下一个回合开始时**，若该牌仍留在你正面区且尚未触发过，则可选择调和区 1 张扣置牌加入手牌（每张正面感染者仅触发一次） |
| `Alien` | 外星人 | -1 | 1 | 外星人 (`Alien`) | 1 | 被动：他人发动【优等生】时可选择伪装犯人；正面打出无效果 |

### 2.2 回合流程与边界兜底
1. **先手判定**：发牌后持有 `President`（学生会长）的玩家成为第 1 回合行动者，之后按 `0 → 1 → 2 → 3 → 0` 顺时针轮转（玩家 0 为人类，1/2/3 分别为左/上/右三名 AI 同学）。
2. **回合开始阶段（感染者延迟触发）**：
   - 检查当前玩家正面区是否存在 `InfectedPerson` 且 `HasTriggeredInfection == false`。
   - 若存在且调和区非空，询问该玩家是否从调和区选取 1 张牌加入手牌，并将 `HasTriggeredInfection` 置为 `true`。
   - 若该玩家此时手牌数仍 `== 1`（例如未拿牌或调和区为空），直接自动跳过本回合。
   - 若该玩家拿牌后手牌数变为 `>= 2`，正常进入主行动阶段。
3. **主行动阶段（三选一）**：
   - 玩家从手牌选择 1 张非 `Prisoner` 卡牌，执行：
     - `PlayFaceUp`：进入本人 `FaceUpZone` 并结算技能；
     - `PlayPreservation`：背面进入中央 `PreservationZone`；
     - `PlayDoubt`：背面进入选定的任意其他玩家（`target != self`）的 `DoubtZone`。
   - 保健委员拿走其他玩家正面区的 `InfectedPerson` 后，该牌离开原持有者正面区，其延迟效果自动失效；再次正面打出时作为新一轮触发状态。
4. **终局触发与死锁保护**：
   - 每次主行动结算结束后，立即检查是否 **4 名玩家手牌数量全部 `== 1`**；若是，立刻进入 `Endgame` 结算阶段。
   - 设置全局最大回合保护上限 `MaxTurnLimit = 40`（正常对局约 12~16 回合），触及上限强制进入终局结算，从数学上杜绝无限循环。

### 2.3 终局结算与 1→5 优先级裁定（`VictoryResolver`）
1. **调和结算**：翻开 `PreservationZone` 全部卡牌并求和 `PreservationSum`。`PreservationSum >= 6`（可在 `GameConfigSO` 调参）判定为**调和成功**，否则为**调和失败**。
2. **监禁结算**：翻开每位玩家 `DoubtZone` 全部卡牌计算 `DoubtSum[i]`。找出最大值 `maxDoubt`；当且仅当 `maxDoubt > 0` 且**仅有一名玩家**取得该最大值时，该玩家被监禁（`ImprisonedPlayerId = i`）；若最高分并列或所有玩家均 `<= 0`，则**无人被监禁**（`ImprisonedPlayerId = -1`）。
3. **底牌揭晓与 1→5 唯一档位裁定**：翻开 4 人最后 1 张手牌作为最终身份，按优先级自高向低依次检查，**命中第一个满足条件的档位后立刻停止**：
   - **优先级 1（外星人）**：若 `ImprisonedPlayerId != -1` 且被监禁者底牌为 `Alien` → 该玩家独胜。
   - **优先级 2（感染者）**：若调和失败（`< 6`）且有玩家底牌为 `InfectedPerson` → 感染者独胜。
   - **优先级 3（犯人 & 共犯）**：若存在玩家持有 `Prisoner` 底牌，且该玩家未被监禁 → 持有 `Prisoner` 的玩家胜出；若另有玩家持有 `Accomplice` 底牌，则共同获胜。
   - **优先级 4（学生阵营）**：若调和成功（`>= 6`）→ 所有持有学生阵营底牌（会长/班长/优等生/大小姐/新闻部/图书/风纪/保健）的玩家共同获胜。
   - **优先级 5（归宅部）**：若优先级 1~4 均无人获胜，且有玩家持有 `HomeGoer` 底牌 → 归宅部独胜。
   - **兜底结局**：若 1~5 均无人满足（如调和失败、犯人被监禁且无人拿感染者与归宅部）→ 无人获胜（暗夜失控结局）。

---

## 3. 3D 暗夜桌面视觉、交互与课内模块映射

### 3.1 场景与氛围设计
- **双场景流转**：`MainMenuScene` ↔ `TabletopScene`，通过 `SceneManager.LoadSceneAsync` 搭配暗场淡入淡出和加载进度条切换。
- **旧校舍暗夜木桌构图（3D Built-in RP）**：
  - **桌面与环境**：程序化/开源木纹贴图方桌、暗色旧教室墙框、窗外冷蓝月光（`Directional Light`，冷青蓝色）、桌角复古暖黄台灯（`Spot/Point Light`，带脚本轻微呼吸脉动）、桌面中央“沉睡的她”调和垫模型、低密度尘埃漂浮粒子（`ParticleSystem`）。
  - **空间布局（以人类玩家位于下方为基准）**：
    - 下方近景：人类玩家 4 张微弧扇形立牌（朝向相机，便于直接看清与射线点击），左侧/右侧分别是个人正面已出区与怀疑区。
    - 左 / 上 / 右三方：3 名 AI 同学的扣置手牌排布、各自正面已出牌区与怀疑区，并配 3D/World-UI 座位铭牌与台词气泡锚点。
    - 桌面中央：调和区（“沉睡的她”垫子，叠放/平铺扣置调和牌，实时显示张数）。
- **高清 3D 卡牌预制体（`CardView.prefab`）**：
  - 统一复用的 3D 薄卡模型（正面 Mesh + 背面 Mesh + `BoxCollider` + 高亮描边框 + 分层高清排版层）。
  - **分层精简排版**：3D 实体卡面仅显示高清角色立绘 + 大号醒目数值角标 + 大字角色名 + 阵营色框 + 优先级徽章（保证斜视角与投影清晰可辨）；完整技能文本与胜利条件在鼠标悬停时于屏幕右侧高清检视面板呈现。
  - **两段式 3D 射线交互**：己方回合先用射线点选 3D 手牌使其出列聚焦，牌旁弹出三选一大按钮（正面技能 / 调和 / 怀疑）；点选“怀疑”后 3 位对手的 3D 怀疑区同步高亮，再用射线点选对应 3D 区域完成落牌（点空白或右键取消）。
  - **已知信息视觉标记（共享记忆追踪器）**：人类与 3 名 AI 复用同一 `PlayerKnowledgeTracker`。凡玩家曾亲眼看过的暗牌（图书委员/风纪委员/大小姐查验或自己扣置的牌）会在 3D 牌背角标与悬停提示中显示已知标记；一旦该牌因交换/转移发生未知变动，标记自动失效回退为 `?`。
  - **轻量无打断节奏**：开局不弹强制教程，主菜单与局内右上角随时可展开“一页式规则与优先度速查卡”；AI 发动需要人类配合的技能（班长/新闻部/优等生触发外星人伪装）前先播放 1 秒居中横幅提示再弹出选择框；右上角支持 `1x / 2x` 倍速切换；终局翻牌支持一键跳过直达结算总览。

### 3.2 资源获取策略（开源网络资源优先 + 专属卡面定向生成）
- **网上现成开源 CC0 资源（通用 3D 模型、材质、音频、字体）**：
  - **3D 课桌与台灯/场景道具模型**：优先从 Poly Haven / Kenney（CC0 开源）下载现成的旧木桌、复古台灯等模型与配套 PBR 贴图导入 `Assets/Game/Models/` 与 `Assets/Game/Textures/`；优先直读 `.fbx`/`.obj`，遇到质感更佳的 `.glb` 开源模型时引入开源 `glTFast` 包解析。
  - **音频（BGM 与 SFX）**：优先下载开源 CC0 音效包（如 Kenney Casino Audio 卡牌洗牌/发牌/翻牌/落桌音效、开源 CC0 悬疑钢琴氛围 BGM）存入 `Assets/Game/Resources/Audio/`；缺失项以程序化无版权 WAV 兜底，确保开箱即响且全部支持 Inspector 热替换。
  - **中文字体**：使用开源免费中文字体（思源黑体 / NotoSansSC，或本机中文字体兜底）生成 `TMP_FontAsset`。
- **AI 定向生成资源（仅限难以在开源库找到统一风格的专属内容）**：
  - 通过 `image_generator` MCP（`generate_image`）调用 **`model = "image2.6-sunburst"`**、尺寸 **`"1024x1536"`**（若中转站不支持该竖版尺寸则自动回退 `"1024x1024"` 并裁剪适配），批量生成 13 种角色的暗黑校园水彩悬疑风立绘、1 张统一卡背与 1 张中央“沉睡的她”调和阵垫贴图，存入 `Assets/Game/Resources/CardArt/`。

### 3.3 课内 6 大技术模块精准映射（对标 B 维优秀线）

| 课内模块 | 本项目具体落点 | 合理性说明（绝非硬塞） |
|---|---|---|
| **1. UI（UGUI + TMP）** | 主菜单、规则图鉴弹窗、回合/计数 HUD、三选一浮动操作栏、技能子决策弹窗、可折叠行动日志、终局逐张揭晓面板 | 卡牌推理游戏的信息清晰度与技能交互核心 |
| **2. 物理与射线（L09/L11）** | 3D 卡牌与桌面投放区（调和区/对手怀疑区）挂载 `BoxCollider` 与独立 `LayerMask`，由 `Camera.main.ScreenPointToRay` + `Physics.Raycast` 驱动悬停与点选 | 3D 桌游天然的点选交互方式 |
| **3. 动画（L08 + 协程）** | `Animator` 控制桌面灯光与结算聚焦镜头；协程 + `AnimationCurve` 驱动发牌弧线、飞牌落桌、180° 3D 翻面与终局翻底牌演出 | 赋予实体卡牌触感与推理仪式感 |
| **4. 音频（L11）** | `AudioSource`（`Streaming`）循环悬疑 BGM；`PlayOneShot` 播放摸牌、落桌、翻牌、心跳查凶、警报、胜负结算音效；`AudioListener.volume` 联动滑块 | 烘托暗夜校园悬疑氛围并提供操作听觉反馈 |
| **5. 资源加载（L11）** | `Resources.Load` / `Resources.LoadAsync` 动态加载卡牌定义与立绘贴图，`SceneManager.LoadSceneAsync` 异步切换双场景 | 解耦静态场景与卡牌数据资源 |
| **6. 本地存档** | `SaveManager` JSON 持久化至 `Application.persistentDataPath`：保存设置/各阵营胜率统计，以及每回合自动局内断点存档（主菜单可一键“继续游戏”） | 支持中断续玩与成长战绩反馈 |

### 3.4 原创个人亮点设计（对标 E 维 10 分）
1. **性格化记牌推理 AI + 心理台词气泡**：
   - 3 名旧校舍 AI 同学各自维护私有记忆表 `AIMemory`（记录自己看过的手牌、调和区已知牌、交换出去的牌以及别人面前的怀疑趋势），并拥有差异化权重性格：
     - **林浅（稳健调和派）**：高权重促成调和达标，倾向早期用图书/风纪收集信息。
     - **苏砚（激进怀疑派）**：倾向早期施压怀疑、追查犯人，拿到优等生/风纪积极查验。
     - **夏弥（狡猾搅局派）**：拿到外星人时高概率伪装犯人，拿到感染者/共犯/归宅部时擅长打乱节奏和倒打一耙。
   - 每次出牌弹出简短性格台词气泡，弥补单人模式缺少真人桌游“口头博弈与微表情”的体验缺口。
2. **推理行动日志 + 一键「答辩演示视角」开关**：
   - 局内右侧可折叠行动日志自动记录全部公开事件（谁正面打出了什么、给谁放了怀疑牌、向调和区放了几张）。
   - 提供一个 `演示透视开关`（设置或快捷键 `F2`）：开启后以半透明方式透视 3 名 AI 的手牌、实时显示 AI 的阵营倾向与出牌评分理由，并支持开启 2 倍动画加速——专为 **3 分钟答辩演示**设计，评委一眼即可验证规则完整度与 AI 决策逻辑。

---

## 4. 代码分层架构与关键接口设计

### 4.1 目录结构
```text
Assets/Game/
├── Scenes/
│   ├── MainMenuScene.unity
│   └── TabletopScene.unity
├── Resources/
│   ├── Config/
│   │   ├── GameConfig.asset          # GameConfigSO（Inspector 集中调参）
│   │   └── CardCatalog.asset         # CardCatalogSO（13 种牌配置索引）
│   ├── CardArt/                      # 高清重绘 13 角色插画 + 卡背 + 调和垫 + 木纹
│   ├── Audio/                        # 无版权 BGM (Streaming) + SFX
│   └── Prefabs/
│       └── CardView.prefab           # 唯一复用 3D 卡牌预制体
├── Scripts/
│   ├── Core/                         # 纯 C#，不引用 MonoBehaviour，零引擎耦合
│   │   ├── Enums.cs
│   │   ├── CardInstance.cs
│   │   ├── GameState.cs
│   │   ├── GameEvents.cs
│   │   ├── VictoryResolver.cs
│   │   ├── GameRulesEngine.cs
│   │   ├── IPlayerAgent.cs           # 统一玩家输入接口（人类/AI/未来联机）
│   │   ├── AIMemory.cs
│   │   └── MemoryAIPlayerAgent.cs
│   ├── Data/
│   │   ├── CardDefinitionSO.cs
│   │   ├── CardCatalogSO.cs
│   │   ├── GameConfigSO.cs
│   │   ├── SaveDataModels.cs
│   │   └── SaveManager.cs
│   ├── Presentation/
│   │   ├── ResourceLoader.cs
│   │   ├── AudioManager.cs
│   │   ├── CardView.cs
│   │   ├── TableSlotLayout.cs
│   │   ├── TableRaycastController.cs
│   │   ├── TableAtmosphereController.cs
│   │   └── TabletopDirector.cs       # 事件订阅 + 协程演出队列总控
│   ├── UI/
│   │   ├── SceneTransitionOverlay.cs
│   │   ├── MainMenuController.cs
│   │   ├── GameHUDController.cs
│   │   ├── SkillPromptModal.cs
│   │   ├── ActionLogPanel.cs
│   │   └── EndgameOverlayController.cs
│   └── Tests/
│       └── EditMode/
│           └── GameRulesEngineTests.cs
└── Editor/
    └── ProjectSceneBuilder.cs        # 一键自动装配预制体、资产、双场景与 BuildSettings
```

### 4.2 核心接口与数据流

```text
[Human Input (Raycast + UI)] ──┐
[MemoryAIPlayerAgent]        ──┼──▶ IPlayerAgent ──▶ GameRulesEngine (纯 C#)
[Future: LanNetworkAgent]    ──┘                          │
                                                          │ C# event Action<GameEvent>
                                                          ▼
                                                  TabletopDirector
                                         (协程串行演出队列，演出期间锁输入)
                                         ├──▶ CardView (飞牌/翻面动画)
                                         ├──▶ AudioManager (SFX/心跳)
                                         ├──▶ GameHUD & SkillPromptModal
                                         └──▶ SaveManager (每回合自动存档)
```

- **`IPlayerAgent` 核心异步请求契约**（使用回调 `Action<T>`，兼容 Unity 协程且无多线程竞争）：
  - `RequestTurnAction(GameStateView view, Action<TurnActionChoice> onChosen)`：选择手牌 + 行动类型（正面 / 调和 / 怀疑 + 目标玩家）。
  - `RequestSelectTargetPlayer(GameStateView view, string prompt, List<int> candidates, Action<int> onChosen)`：用于班长、大小姐、风纪委员、共犯选目标。
  - `RequestSelectHandCard(GameStateView view, string prompt, List<int> cardIds, bool allowSkip, Action<int> onChosen)`：用于班长互换、大小姐返牌、新闻部顺传、归宅部选牌。
  - `RequestSelectZoneCard(GameStateView view, ZonePickContext ctx, bool allowSkip, Action<int> onChosen)`：用于保健委员选正面牌、共犯选怀疑牌、归宅部/感染者选调和区槽位。
  - `RequestAlienBluff(GameStateView view, int topStudentUserId, Action<bool> onChosen)`：优等生查凶时询问外星人持有者是否伪装。
  - `NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged)`：向当事人私密展示查验结果（图书委员/风纪委员/优等生/大小姐抽牌）。
- **Inspector 集中可调参数（`GameConfigSO`）**：
  - 规则参数：`PreservationSuccessThreshold = 6`、`MaxTurnLimit = 40`、`RandomSeedOverride`（便于复现固定测试局）。
  - 动画手感：`CardDealDuration`、`CardMoveDuration`、`CardFlipDuration`、`HoverLiftHeight`、`MoveArcCurve`、`DemoSpeedMultiplier`。
  - AI 参数：`AIThinkDelayMin/Max`、三种性格的调和/怀疑/技能权重滑块。
  - 音频参数：`DefaultMasterVolume`、`DefaultBgmVolume`、`DefaultSfxVolume`。

### 4.3 异常与容错设计
- **输入重入防护**：`TabletopDirector` 维护 `IsAnimating` 状态锁，协程动画播放期间屏蔽 3D 射线点击与按钮点击，防止双击连发导致状态错乱。
- **存档容错与原子粒度**：`SaveManager` 仅在每个完整回合结算边界写入原子快照（绝不在多步技能中途存档，终局结算后自动清除续局存档）；对文件读取与 JSON 解析全程 `try-catch`，发现文件损坏或版本不匹配时记录警告、安全重置并提示“存档已损坏，已为你重置”，绝不抛出未捕获异常阻塞启动。
- **交付兼容边界**：严格将 `Editor/` 工具脚本隔离于独立编辑器目录/程序集，所有运行时脚本零 `UnityEditor` 引用，确保 Unity Editor Play 与 Windows 64 位独立 `.exe` 打包均零编译报错。
- **资源缺失兜底**：`ResourceLoader` 加载贴图或音频为空时自动回退至程序化纯色材质/静音，避免空引用 `NullReferenceException`。

---

## 5. 测试与验收计划

### 5.1 自动化规则测试（EditMode Tests）
1. **发牌与初始化测试**：验证 16 张牌种类/份数完全匹配、每人 4 张、先手必为学生会长持有者。
2. **犯人禁用测试**：验证无论正面、调和还是怀疑，打出 `Prisoner` 均被引擎拒绝并返回非法操作。
3. **13 种角色技能逐一单元测试**：覆盖正常触发、空场容错（如首回合共犯/保健委员/归宅部）、外星人伪装响应优等生、保健委员夺走正面感染者后原延迟触发失效、手牌剩 1 跳过回合。
4. **终局 1→5 优先级全覆盖测试**：构造 7 组精确局面，覆盖外星人胜、感染者胜、犯人+共犯胜、犯人被监禁后学生胜、平票无人监禁、归宅部胜、全员败北。
5. **100 局纯 AI 自动对局压力测试**：使用不同随机种子连续跑满 100 局，断言 **0 异常、0 死锁、100% 正常触发终局并产出合法赢家**。
6. **存档往返测试**：中途任意回合序列化 `MatchSnapshotData` → 反序列化还原 → 继续运行至终局结果一致。

### 5.2 运行态手动验收清单（3 分钟答辩彩排标准）
- [ ] 从 `MainMenuScene` 异步切入 `TabletopScene` 无 Console 红字、无卡顿。
- [ ] 3D 射线悬停卡牌高亮 + 右侧高清检视卡清晰可读。
- [ ] 完成至少 1 整局对局（包含调和、怀疑、正面技能、AI 台词气泡、终局逐张揭晓、再来一局）。
- [ ] 中途返回主菜单，点击“继续游戏”能正确恢复桌面全部卡牌与回合状态。
- [ ] 调节音频音量实时生效；开启「答辩演示视角」可清晰查看 AI 底牌与推理意图。

---

## 6. 课程答辩与 AI 使用透明对照（供答辩准备）

### 6.1 必答三问预设落点
1. **哪一处是 Unity 替你做的？（引擎 vs 自研边界）**
   - **Unity 引擎提供**：3D 渲染管线与光照阴影、碰撞体与射线相交计算（`Physics.Raycast`）、UGUI 布局与事件系统、音频解码与混音播放（`AudioSource`/`AudioListener`）、协程调度与场景异步加载。
   - **自研编写**：纯 C# 规则状态机（16 牌 13 技能 + 1→5 优先级裁定）、带私有记忆与性格权重的推理 AI、事件驱动的 3D 演出编排队列、JSON 断点存档恢复逻辑。
2. **在哪里做了简化 / 取舍？**
   - 放弃了大一原版的实时局域网多开联机，转为单人 + 3 名性格化 AI（用 `IPlayerAgent` 接口保留扩展口），确保 3 分钟答辩单机零故障演示；放弃了 `Rigidbody` 真实抛牌物理，改用碰撞体射线 + 曲线动画，规避卡牌穿模死锁风险。
3. **如果再给一周，先改哪里？为什么？**
   - 实现基于 `IPlayerAgent` 的 `LanNetworkPlayerAgent`（Mirror 或 TCP 房间大厅），把单人桌游扩展为支持真实好友语音/局域网联机，同时补齐 5~7 人局扩展卡组，恢复多人聚会推理的社交体验。

### 6.2 便于你亲自参与调优并写入“AI 三句话”的扩展位
在实现完成后，以下参数和内容均独立外置在 Inspector（`GameConfigSO` / `CardCatalogSO`）和可读脚本中，方便你亲自试玩、调整并记录真实的修改依据：
- `GameConfigSO` 中的 **飞牌速度曲线、悬停高度、AI 思考停顿时长、三种 AI 性格权重**；
- `MemoryAIPlayerAgent` 中的 **AI 性格化心理台词库**；
- 桌面光照色温、台灯强度与 UI 字体字号/布局间距（结合教室投影仪试看效果调整）。
