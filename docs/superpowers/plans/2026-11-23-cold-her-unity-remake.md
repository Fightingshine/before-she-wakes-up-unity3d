# 《冰冷的她醒来之前》Unity 3D 现代化重制版 实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将大一 C++ EasyX 作业《冰冷的她醒来之前》完整现代化重制为 Unity 3D（团结引擎 1.6.13 / Unity 2022.3.61t14）暗夜校园悬疑桌游，实装 4 人局 16 张牌全部 13 种角色技能、1→5 优先级结算、性格化记牌 AI、开源 3D 桌台资源、`image2.6-sunburst` 高清卡面、课内全部 6 类技术模块以及完整双场景闭环与 Windows `.exe` 交付兼容性。

**Architecture:** 采用“纯 C# 规则核 + 事件驱动 3D 桌游导演”四层解耦架构。`Assets/Game/Scripts/Core/` 零 `MonoBehaviour` 依赖，通过 `IPlayerAgent` 抽象人类/AI/未来联机输入，并配套零外部 NuGet 依赖的离线 `Tools/CoreTestRunner`（`dotnet run`）实现毫秒级 TDD 验证；Unity 侧通过 `TabletopDirector` 订阅规则事件串行播放 3D 射线选牌、协程飞牌翻面、音频、UI 弹窗与回合边界原子存档；`Assets/Game/Editor/ProjectSceneBuilder.cs` 提供一键无损装配双场景、预制体、资产和 `BuildSettings`，严格隔离运行时与编辑器程序集。

**Tech Stack:** 团结引擎 `1.6.13`（Unity `2022.3.61t14`，3D Built-in RP）、C# 9.0 / .NET Standard 2.1、TextMeshPro、UGUI、Unity `Physics.Raycast`、Coroutines & `AnimationCurve`、AudioSource (`Streaming` + `PlayOneShot`)、`Resources` + `SceneManager.LoadSceneAsync`、`JsonUtility` 本地持久化、`dotnet 9.0` 离线规则测试器、`image_generator` MCP (`image2.6-sunburst`)、开源 CC0 3D 模型/贴图/音频（Poly Haven / Kenney，按需引入 `glTFast`）。

---

## 文件与模块职责全景图

```text
Tools/
└── CoreTestRunner/
    ├── CoreTestRunner.csproj         # 链接编译 Assets/Game/Scripts/Core/*.cs，零 NuGet 离线秒跑 TDD
    └── Program.cs                    # 规则、13 技能、7 终局分支、记忆、存档、100 局 AI 压测套件

Assets/Game/
├── Models/                           # 开源 CC0 3D 课桌、复古台灯等模型与材质
├── Textures/                         # 开源 CC0 PBR 木纹、布料、墙面贴图
├── Scenes/
│   ├── MainMenuScene.unity           # 主菜单场景（异步切换至牌局）
│   └── TabletopScene.unity           # 3D 暗夜旧校舍木桌主场景
├── Resources/
│   ├── Config/
│   │   ├── GameConfig.asset          # Inspector 集中调参（速度曲线、悬停高度、AI 权重、音量、阈值）
│   │   └── CardCatalog.asset         # 13 种卡牌配置索引
│   ├── CardArt/                      # image2.6-sunburst 生成：13 张角色立绘 + 卡背 + 调和垫
│   ├── Audio/                        # 开源 CC0 + 兜底无版权 BGM (Streaming) 与 SFX
│   ├── Fonts/                        # 开源中文字体与动态 TMP_FontAsset
│   └── Prefabs/
│       └── CardView.prefab           # 唯一复用的 3D 实体卡牌预制体
├── Scripts/
│   ├── Core/                         # 纯 C#（ColdHer.Core），严禁引用 UnityEngine
│   │   ├── Enums.cs                  # CardType, Faction, PlayActionType, GamePhase, AIPersonality
│   │   ├── CardSpec.cs               # 静态 16 牌元数据表（点数、份数、优先级、卡名、简介）
│   │   ├── CardInstance.cs           # 运行时单张卡牌实例（InstanceId, Type, Value, Zone, Flags）
│   │   ├── GameState.cs              # 4 人手牌/正面区/怀疑区、调和区、回合号、历史日志、原子快照
│   │   ├── VictoryResolver.cs        # 纯函数终局结算（调和值、监禁、1→5 优先级裁定）
│   │   ├── PlayerKnowledgeTracker.cs # 人类与 AI 共享的私有记忆追踪器（看过记录 + 移动自动失效）
│   │   ├── GameEvents.cs             # 规则引擎广播给表现层的强类型事件结构
│   │   ├── IPlayerAgent.cs           # 统一玩家异步回调接口（人类 / AI / 预留联机代理）
│   │   ├── GameRulesEngine.cs        # 13 角色技能状态机、犯人禁用、单牌跳过、终局触发、死锁上限
│   │   ├── MemoryAIPlayerAgent.cs    # 3 种性格权重 AI + 记牌评分 + 中文心理台词库
│   │   └── MatchSnapshot.cs          # 原子回合快照模型与纯 C# 状态导出/还原器
│   ├── Data/                         # UnityEngine 数据层（ColdHer.Data）
│   │   ├── CardDefinitionSO.cs
│   │   ├── CardCatalogSO.cs
│   │   ├── GameConfigSO.cs
│   │   ├── SaveDataModels.cs
│   │   └── SaveManager.cs            # persistentDataPath JSON 战绩/设置 + 原子续局存档（带容错）
│   ├── Presentation/                 # UnityEngine 3D 表现层（ColdHer.Presentation）
│   │   ├── ResourceLoader.cs         # Resources.Load / LoadAsync 缓存与缺失安全兜底
│   │   ├── AudioManager.cs           # 跨场景单例：Streaming BGM + PlayOneShot SFX + 全局音量
│   │   ├── CardView.cs               # 3D 实体卡牌：分层排版、记忆角标、悬停高亮、曲线飞牌与翻面
│   │   ├── TableSlotLayout.cs        # 4 座位手牌/正面区/怀疑区与中央调和区 3D 槽位计算
│   │   ├── TableRaycastController.cs # ScreenPointToRay + Physics.Raycast + LayerMask 交互控制器
│   │   ├── TableAtmosphereController.cs # 暖光台灯呼吸、冷蓝月光、尘埃粒子、Animator 镜头切换
│   │   └── TabletopDirector.cs       # 事件订阅 + 协程串行演出队列 + 输入锁 + F2 演示视角 + 倍速
│   └── UI/                           # UnityEngine 界面层（ColdHer.UI）
│       ├── SceneTransitionOverlay.cs # 暗场渐隐 + LoadSceneAsync 进度条
│       ├── MainMenuController.cs     # 开始/继续/一页规则图鉴/战绩设置/退出
│       ├── GameHUDController.cs      # 回合 HUD、两段式三选一操作栏、右侧高清检视卡、1s 技能横幅、1x/2x
│       ├── SkillPromptModal.cs       # 全 13 角色技能交互弹窗统一承载
│       ├── ActionLogPanel.cs         # 可折叠推理行动日志与 AI 心理气泡管理
│       ├── EndgameOverlayController.cs # 终局逐张翻牌演出（可跳过）+ 1→5 优先度胜负总览
│       └── HumanPlayerAgent.cs       # 连接 TabletopDirector/Raycast/UI 与 IPlayerAgent 接口
└── Editor/                           # 严格隔离编辑器程序集（零运行时耦合）
    ├── ColdHer.Editor.asmdef
    └── ProjectSceneBuilder.cs        # 一键配置导入参数、生成 TMP 字体/SO/Prefab/双场景/BuildSettings
```

---

### Task 1: 纯 C# 核心数据模型、终局裁决器与离线 TDD 运行器

**Files:**
- Create: `Tools/CoreTestRunner/CoreTestRunner.csproj`
- Create: `Tools/CoreTestRunner/Program.cs`
- Create: `Assets/Game/Scripts/Core/Enums.cs`
- Create: `Assets/Game/Scripts/Core/CardSpec.cs`
- Create: `Assets/Game/Scripts/Core/CardInstance.cs`
- Create: `Assets/Game/Scripts/Core/GameState.cs`
- Create: `Assets/Game/Scripts/Core/VictoryResolver.cs`
- Modify: `.gitignore`（确保 `Tools/CoreTestRunner/bin/` 与 `obj/` 被忽略）

- [ ] **Step 1: 创建离线测试项目与 `.gitignore` 规则，并编写首个失败测试（牌组构成 + 7 种终局优先级分支）**

在 `Tools/CoreTestRunner/CoreTestRunner.csproj` 中使用 `net9.0` 链接编译 `..\..\Assets\Game\Scripts\Core\**\*.cs`（零外部 NuGet 依赖）：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0</TargetFramework>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <LangVersion>9.0</LangVersion>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="..\..\Assets\Game\Scripts\Core\**\*.cs" LinkBase="Core" />
  </ItemGroup>
</Project>
```

在 `Tools/CoreTestRunner/Program.cs` 中编写轻量 `Assert` 工具与 8 个核心测试用例：
1. `DeckHasExact16CardsAndSum14`：验证 16 张标准牌组份数与总点数 `14`。
2. `Victory_Priority1_AlienImprisonedWinsOverAll`：即使同时满足调和失败（有感染者）与犯人未监禁，只要外星人被监禁则仅外星人胜。
3. `Victory_Priority2_InfectedWinsOnPreservationFail`：外星人未被监禁、调和值 `5 < 6` 且有人持感染者，感染者胜（压过犯人）。
4. `Victory_Priority3_CriminalAndAccompliceWinWhenNotImprisoned`：调和值 `6 >= 6` 但犯人未被监禁，犯人与共犯共同胜出（压过学生）。
5. `Victory_Priority4_StudentsWinWhenCriminalImprisonedAndPreservationSuccess`：犯人被监禁且调和值 `>= 6`，所有学生阵营胜。
6. `Victory_DoubtTieMeansNoOneImprisoned`：两名玩家怀疑值并列最高（如均为 3），`ImprisonedPlayerId == -1`，无人被监禁。
7. `Victory_Priority5_HomeGoerWinsWhenNoHigherPriorityWins`：调和失败（`< 6`）、无人拿感染者、犯人被监禁、外星人未监禁时，归宅部独胜。
8. `Victory_NoOneWinsFallback`：优先级 1~5 均不满足时，返回空赢家列表与 `EndgameOutcomeType.NoWinner`。

- [ ] **Step 2: 运行测试确认红灯（因 `Core` 类尚未实现而编译失败）**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: FAIL（缺少 `ColdHer.Core` 命名空间与类型）

- [ ] **Step 3: 实现 `Enums.cs`、`CardSpec.cs`、`CardInstance.cs`、`GameState.cs` 与 `VictoryResolver.cs`**

严格按 C# 9.0 语法实现：
- `CardSpec.AllSpecs` 定义 13 种牌的中文名、数值、份数、阵营、优先级（1~5）、简明效果描述与胜利条件文本，`CreateStandardDeck()` 产出带唯一 `InstanceId` (`1..16`) 的 16 张 `CardInstance`。
- `GameState` 维护 `Players[4]`（`Hand`、`FaceUpCards`、`DoubtCards`、`SeatName`、`IsHuman`、`Personality`）、`PreservationZone`、`CurrentTurnPlayerId`、`TurnCount`、`Phase`、`ActionLogs`。
- `VictoryResolver.Resolve(GameState state, int preservationThreshold = 6)` 按规范第 2.3 节严格执行调和求和、最高唯一怀疑监禁判定、1→5 唯一档位裁决，返回不可变 `EndgameResult`（含 `PreservationSum`、`IsPreservationSuccess`、`DoubtSums[4]`、`ImprisonedPlayerId`、`WinningPriority`、`WinnerPlayerIds`、`SummaryText`）。

- [ ] **Step 4: 运行离线测试验证全部绿灯**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: `PASS: 8/8 tests succeeded`

- [ ] **Step 5: 中文提交**

```powershell
git -C "e:\unity\project\coursexam" add .gitignore Tools/CoreTestRunner Assets/Game/Scripts/Core
git -C "e:\unity\project\coursexam" commit -m "feat(core): 实现卡牌数据模型、终局优先级裁决器与离线测试运行器"
```

---

### Task 2: 共享私有记忆追踪器 (`PlayerKnowledgeTracker`)、事件模型与统一玩家接口 (`IPlayerAgent`)

**Files:**
- Create: `Assets/Game/Scripts/Core/PlayerKnowledgeTracker.cs`
- Create: `Assets/Game/Scripts/Core/GameEvents.cs`
- Create: `Assets/Game/Scripts/Core/IPlayerAgent.cs`
- Modify: `Tools/CoreTestRunner/Program.cs`

- [ ] **Step 1: 为记忆追踪器编写失败测试**

新增 4 个测试到 `Program.cs`：
1. `Knowledge_SelfPlacedPreservationOrDoubtIsRemembered`：玩家 0 自己放入调和区/怀疑区的牌，对玩家 0 查询返回真实 `CardType`，对玩家 1 返回 `null`。
2. `Knowledge_BookAndDisciplineRecordKnownCards`：查看调和区或对手手牌后，对应 `InstanceId` 对查看者标记为已知。
3. `Knowledge_CardMovedUnknownInvalidatesMemory`：若被记住的暗牌通过【共犯】/【归宅部】/【班长】等发生未知转移或被置换，原先对该槽位/卡牌持有的过时记忆按规则更新或失效为未知（`?`）。
4. `Knowledge_DeepCopyAndRestoreMatchesOriginal`：支持导出/还原记忆表，供原子存档使用。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: FAIL（类型未定义）

- [ ] **Step 3: 实现 `PlayerKnowledgeTracker.cs`、`GameEvents.cs`、`IPlayerAgent.cs`**

- `PlayerKnowledgeTracker`：内部按 `playerId (0..3)` 维护 `Dictionary<int, CardType>`（记录该玩家已知的 `cardInstanceId -> CardType`）以及 `HashSet<int> KnownPreservationSlots` / 优等生查凶嫌疑记录 `Dictionary<int, bool> TopStudentResponses`。提供 `ObserveCard(viewerId, card)`、`ForgetCard(viewerId, cardInstanceId)`、`ForgetCardForAllExcept(cardInstanceId, keepViewerId)`、`TryGetKnownType(viewerId, cardInstanceId, out CardType)` 与完整可序列化导出结构。
- `GameEvents.cs`：定义规则层向表现层广播的全部强类型事件（`MatchStartedEvent`、`TurnStartedEvent`、`TurnSkippedEvent`、`CardPlayedEvent`、`SkillAnnouncedEvent`、`CardTransferredEvent`、`CardsSwappedEvent`、`NewsPassedEvent`、`PrivatePeekEvent`、`TopStudentResultEvent`、`InfectionTriggeredEvent`、`BubbleMessageEvent`、`TurnCompletedEvent`、`MatchEndedEvent`）。
- `IPlayerAgent.cs`：定义统一非阻塞异步接口，涵盖全部 6 个玩家交互请求（`RequestTurnAction`、`RequestSelectTargetPlayer`、`RequestSelectHandCard`、`RequestSelectZoneCard`、`RequestAlienBluff`、`NotifyPrivateInfo`）及 `PlayerId` 属性。

- [ ] **Step 4: 运行测试验证全部绿灯**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: `PASS: 12/12 tests succeeded`

- [ ] **Step 5: 中文提交**

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Scripts/Core Tools/CoreTestRunner/Program.cs
git -C "e:\unity\project\coursexam" commit -m "feat(core): 实现共享私有记忆追踪器、规则事件模型与统一玩家接口"
```

---

### Task 3: 完整 13 角色规则状态机 (`GameRulesEngine`)

**Files:**
- Create: `Assets/Game/Scripts/Core/GameRulesEngine.cs`
- Modify: `Tools/CoreTestRunner/Program.cs`

- [ ] **Step 1: 为全部 13 种卡牌与边界条件编写失败测试（使用脚本化 Mock `ScriptedPlayerAgent` 精确驱动每步选择）**

新增 14 个规则测试：
1. `Rules_StartGame_Deals4EachAndPresidentStarts`
2. `Rules_PrisonerCannotBePlayedInAnyMode`（正面/调和/怀疑均拒绝）
3. `Rules_Monitor_SwapsChosenCardsBetweenTwoPlayers`（包含允许交换出【犯人】）
4. `Rules_TopStudent_RevealsPrisonerAndOptionalAlienBluff`（分别验证外星人选择伪装=2人回应 / 不伪装=1人回应）
5. `Rules_YoungLady_DrawsRandomCardAndReturnsChosenCard`
6. `Rules_News_PassesOneCardClockwiseForAll4Players`
7. `Rules_Book_RevealsPreservationCardsAndUpdatesKnowledge`（含空调和区容错）
8. `Rules_Discipline_RevealsTargetHandAndUpdatesKnowledge`
9. `Rules_HealthCare_TakesOtherPlayersNonHealthCareFaceUpCard`（含不能拿保健委员、无目标空发动容错）
10. `Rules_HealthCare_StealingInfectedCancelsOwnersDelayedTrigger`
11. `Rules_HomeGoer_SwapsHandWithPreservationSlotAndAllowsPrisoner`（含跳过与空区容错）
12. `Rules_Accomplice_TransfersDoubtCardBetweenPlayers`（含空场容错）
13. `Rules_Infected_TriggersOnceOnNextTurnStartEvenFrom1CardHand`
14. `Rules_OneCardAutoSkipAndEndgameWhenAll4Have1Card`

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: FAIL（`GameRulesEngine` 未定义）

- [ ] **Step 3: 实现 `GameRulesEngine.cs`**

核心状态机采用回调驱动（零线程阻塞、完全适配 Unity 主线程协程演出）：
- `StartNewMatch(IPlayerAgent[] agents, int seed, int preservationThreshold = 6, int maxTurns = 40)`
- `RestoreFromSnapshot(MatchSnapshot snapshot, IPlayerAgent[] agents)`（为 Task 4 留好构造入口）
- `AdvanceNextStep()`：推进一个回合开始/行动/结束检查，并在每次动作产生事件时触发 `OnGameEvent`，允许表现层先播动画再调用继续回调（或同步直跑供纯 C# 单元测试与 AI 压测使用，通过 `EventGate` 回调机制实现“表现层异步等待动画完毕再继续规则步进”——**这是杜绝动画与状态抢跑的关键架构！**）。
- 严格校验每个动作合法性（非法请求直接报错提示并重问，永不破坏 `GameState`）。
- 每回合完全结束后发出 `TurnCompletedEvent`（原子存档点），若 4 人均剩 1 牌或达到 `MaxTurns` 则调用 `VictoryResolver` 并发出 `MatchEndedEvent`。

- [ ] **Step 4: 运行测试验证全部绿灯**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: `PASS: 26/26 tests succeeded`

- [ ] **Step 5: 中文提交**

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Scripts/Core/GameRulesEngine.cs Tools/CoreTestRunner/Program.cs
git -C "e:\unity\project\coursexam" commit -m "feat(core): 实现完整 13 角色规则状态机与全边界单元测试"
```

---

### Task 4: 性格化记牌 AI (`MemoryAIPlayerAgent`)、原子回合快照 (`MatchSnapshot`) 与 100 局自动压测

**Files:**
- Create: `Assets/Game/Scripts/Core/MatchSnapshot.cs`
- Create: `Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs`
- Modify: `Assets/Game/Scripts/Core/GameRulesEngine.cs`（接入 `CreateSnapshot()` / `RestoreFromSnapshot()`）
- Modify: `Tools/CoreTestRunner/Program.cs`

- [ ] **Step 1: 编写 AI 策略、原子快照往返与 100 局压力测试**

新增 4 个测试：
1. `AI_ThreePersonalitiesHaveDistinctProfilesAndProduceDialogue`：验证林浅（稳健调和）、苏砚（激进怀疑）、夏弥（狡猾搅局）在相同手牌评估时产生差异化倾向与中文推理台词。
2. `AI_AlienBluffRespectsPersonalityWeight`：验证狡猾派持外星人时积极伪装犯人。
3. `Snapshot_RoundTripMidMatchPreservesExactStateAndContinuesToEnd`：在第 6 回合导出 `MatchSnapshot` → 重建新引擎加载快照 → 继续跑完对局，状态与手牌总数严格一致。
4. `StressTest_100FullAIMatches_ZeroExceptionsZeroDeadlocks`：使用种子 `1..100` 连续跑满 100 局 4 AI 全自动对局，断言 **100/100 正常触发 `MatchEndedEvent`**、回合数 `<= 40`、所有牌总数恒等于 16（不丢牌、不重复牌）。

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: FAIL

- [ ] **Step 3: 实现 `MatchSnapshot.cs` 与 `MemoryAIPlayerAgent.cs`**

- `MatchSnapshot`：纯可序列化 DTO（所有字段 `public` + `[Serializable]`，兼容 Unity `JsonUtility`！注意不使用 `Dictionary` 字段，全部用 `List<KeyValuePairDto>` 扁平化保存，确保 Unity `JsonUtility.ToJson` 100% 完整持久化！）。
- `MemoryAIPlayerAgent`：
  - 基于 `PlayerKnowledgeTracker` 与当前手牌评估自己最可能保留的底牌阵营意图（学生促调和 / 犯人共犯防监禁并甩锅 / 感染者压低调和值 / 外星人吸仇恨求监禁 / 归宅部平衡搅局）。
  - 结合 `AIWeights`（稳健调和权重、激进怀疑权重、正面技能权重、外星人伪装概率——与 Inspector `GameConfigSO` 绑定）为每个合法动作打分并选优。
  - 同时生成简短可读的**性格化台词**（用于桌面气泡）与**一句决策意图标签**（供答辩演示模式 `F2` 显示，例如`意图：冲刺调和（已知调和值≈4）`）。

- [ ] **Step 4: 运行全套测试含 100 局压测验证全部绿灯**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: `PASS: 30/30 tests succeeded (including 100/100 AI stress matches)`

- [ ] **Step 5: 中文提交**

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Scripts/Core Tools/CoreTestRunner/Program.cs
git -C "e:\unity\project\coursexam" commit -m "feat(core): 实现性格化记牌推理 AI、原子回合快照与 100 局压测通过"
```

---

### Task 5: 开源网络资源采集 + `image2.6-sunburst` 15 张卡面批量生成 + 音频与中文字体准备

**Files:**
- Create: `Assets/Game/Models/`（开源 CC0 旧木桌 & 复古台灯模型与贴图；若选 `.glb` 则在 `Packages/manifest.json` 安装 `com.unity.cloud.gltfast`）
- Create: `Assets/Game/Textures/`（开源 CC0 木纹 / 教室墙面 / 暗纹桌布 PBR 贴图）
- Create: `Assets/Game/Resources/CardArt/`（15 张 `image2.6-sunburst` 生成高清 PNG：`president.png` ~ `alien.png`、`card_back.png`、`preservation_mat.png`）
- Create: `Assets/Game/Resources/Audio/`（开源 CC0 卡牌 SFX + 暗黑悬疑钢琴 BGM；缺失音轨用 Python 脚本无版权合成补齐）
- Create: `Assets/Game/Resources/Fonts/`（开源中文字体 `.ttf`/`.otf`，如思源黑体或系统可用字体拷贝）
- Create: `Assets/Game/Resources/CREDITS.txt`（记录所有开源 CC0 资源来源与协议，答辩加分且合规透明）

- [ ] **Step 1: 从 Poly Haven API / Kenney 拉取开源 CC0 3D 课桌、复古台灯与 PBR 贴图**

通过 PowerShell 查询 Poly Haven 公开 CC0 API（`https://api.polyhaven.com/assets?t=models` 与 `t=textures`）筛选旧木桌（如 `wooden_table_02` / `coffee_table_round_01` / `antique_wooden_table`）、台灯（如 `desk_lamp_arm_01` / `vintage_oil_lamp`）及深色木纹/墙面贴图，优先下载 `.fbx` + 1K/2K 贴图；若某资产仅提供 `.gltf`/`.glb` 质感最佳，则在 `Packages/manifest.json` 引入 `com.unity.cloud.gltfast` 并在脚本验证下载完整。

- [ ] **Step 2: 获取开源 CC0 卡牌 SFX 与悬疑氛围 BGM（缺失项由 Python 无版权合成补齐）**

下载 Kenney CC0 Casino Audio（`cardSlide`、`cardPlace`、`cardShove`、`chipLay`）到 `Assets/Game/Resources/Audio/`；对暗黑校园悬疑钢琴循环 BGM（`bgm_suspense.wav`）、心跳低鸣（`sfx_heartbeat.wav`）、查凶提示音（`sfx_reveal.wav`）、终局胜/负和弦（`sfx_victory.wav`、`sfx_defeat.wav`）采用开源 CC0 下载或高质量 Python 合成器生成纯净 44.1kHz 16-bit WAV，确保 9 个音频文件全部就位、无杂音、可直接被 Unity `Streaming` / `DecompressOnLoad` 播放。

- [ ] **Step 3: 调用 `image_generator` MCP (`model = "image2.6-sunburst"`, `size = "1024x1536"`) 批量生成 15 张专属卡面美术**

统一视觉提示词基调：*Japanese dark mystery visual novel watercolor and ink illustration, abandoned schoolhouse at midnight, cool moonlight blue and muted sepia shadows, sailor uniform high school girl portrait, atmospheric haunting elegance, clean composition with no text, no watermark, no frame*。
先试调 1 张（`president.png`）确认 `image2.6-sunburst` 与 `1024x1536`（如中转不支持尺寸自动回退 `1024x1024`），跑通后按统一风格生成全部 13 张角色立绘 + 1 张复古秘纹卡背（`card_back.png`）+ 1 张“沉睡的她”桌面中央调和垫（`preservation_mat.png`），统一规范命名存放至 `Assets/Game/Resources/CardArt/`。

- [ ] **Step 4: 准备中文字体并撰写 `CREDITS.txt`**

放置清晰中文字体（优先开源 `NotoSansSC` / `SourceHanSansSC` 国内镜像下载，如网络受限则从 `C:\Windows\Fonts\msyh.ttc` / `simhei.ttf` 复制为项目内字体资产用于 TMP 生成），记录所有素材来源到 `Assets/Game/Resources/CREDITS.txt`。

- [ ] **Step 5: 校验文件存在与大小非空，并中文提交**

Run: `Get-ChildItem -Recurse Assets/Game/Resources/CardArt, Assets/Game/Resources/Audio, Assets/Game/Models, Assets/Game/Textures | Select-Object Name, Length`
Expected: 15 张卡图 PNG、全套音频、3D 桌台/台灯模型与贴图全部存在且大小正常。

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Models Assets/Game/Textures Assets/Game/Resources Packages/manifest.json
git -C "e:\unity\project\coursexam" commit -m "assets: 引入开源 CC0 3D 桌台音频资源并生成 image2.6-sunburst 全套高清卡面"
```

---

### Task 6: Unity 配置资产 (`ScriptableObject`)、资源加载、音频管理与本地存档

**Files:**
- Create: `Assets/Game/Scripts/Data/CardDefinitionSO.cs`
- Create: `Assets/Game/Scripts/Data/CardCatalogSO.cs`
- Create: `Assets/Game/Scripts/Data/GameConfigSO.cs`
- Create: `Assets/Game/Scripts/Data/SaveDataModels.cs`
- Create: `Assets/Game/Scripts/Data/SaveManager.cs`
- Create: `Assets/Game/Scripts/Presentation/ResourceLoader.cs`
- Create: `Assets/Game/Scripts/Presentation/AudioManager.cs`

- [ ] **Step 1: 实现 `CardDefinitionSO`、`CardCatalogSO` 与 `GameConfigSO`**

- `CardDefinitionSO`：包含 `CardType`、`DisplayName`、`Value`、`Priority`、`Faction`、`FactionColor`、`ArtResourcePath`、`ShortAbility`、`FullAbility`、`VictoryCondition`。
- `GameConfigSO`：集中暴露所有 Inspector `[Header]` / `[Range]` 可调参数：
  - 规则：`PreservationThreshold (6)`、`MaxTurnLimit (40)`、`FixedSeed (-1)`
  - 动画：`DealDuration (0.28f)`、`MoveDuration (0.38f)`、`FlipDuration (0.30f)`、`HoverLiftHeight (0.18f)`、`MoveArcHeight (0.35f)`、`MoveArcCurve`、`DemoSpeedMultiplier (2.0f)`
  - AI：`AIThinkDelayMin (0.45f)`、`AIThinkDelayMax (0.95f)`、`SkillBannerDuration (1.0f)` + 三位同学（林浅/苏砚/夏弥）性格权重结构体（均可在面板直接调）。
  - 音频：`DefaultMasterVolume (0.85f)`、`DefaultBgmVolume (0.45f)`、`DefaultSfxVolume (0.9f)`。

- [ ] **Step 2: 实现 `SaveDataModels.cs` 与 `SaveManager.cs`**

- 持久化路径：`Path.Combine(Application.persistentDataPath, "cold_her_profile.json")`（战绩统计：总场次、总胜场、各阵营胜场、音量设置、演示倍速偏好）与 `cold_her_match_snapshot.json`（每回合结束的原子 `MatchSnapshot`）。
- 所有 IO / `JsonUtility` 包裹 `try-catch`，发现文件损坏时记录 `LastErrorMessage`、备份坏文件并安全重建默认配置，同时供 UI 弹出友好提示。

- [ ] **Step 3: 实现 `ResourceLoader.cs` 与 `AudioManager.cs`**

- `ResourceLoader`：统一封装 `Resources.Load<T>` 与 `Resources.LoadAsync<T>` + 字典缓存 + 贴图/预制体缺失兜底（生成纯色占位贴图，绝不抛空引用）。
- `AudioManager`：跨场景 `DontDestroyOnLoad` 单例，持双 `AudioSource`（主 `bgmSource.loop = true` 播放 `Streaming` BGM，`sfxSource.PlayOneShot(clip, vol)` 播放各类音效），同步控制 `AudioListener.volume`，并响应设置滑块实时更新。

- [ ] **Step 4: 中文提交**

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Scripts/Data Assets/Game/Scripts/Presentation/ResourceLoader.cs Assets/Game/Scripts/Presentation/AudioManager.cs
git -C "e:\unity\project\coursexam" commit -m "feat(data): 实现 ScriptableObject 配置、动态资源加载、音频管理与原子本地存档"
```

---

### Task 7: 3D 暗夜桌面表现层、实体卡牌与射线交互

**Files:**
- Create: `Assets/Game/Scripts/Presentation/CardView.cs`
- Create: `Assets/Game/Scripts/Presentation/TableSlotLayout.cs`
- Create: `Assets/Game/Scripts/Presentation/TableRaycastController.cs`
- Create: `Assets/Game/Scripts/Presentation/TableAtmosphereController.cs`
- Create: `Assets/Game/Scripts/Presentation/TabletopDirector.cs`

- [ ] **Step 1: 实现 `CardView.cs`（挂于 `CardView.prefab`）**

- 结构：3D 卡片本体（`BoxCollider`，位于专用 Layer `InteractiveCard`）+ 正面立绘 `MeshRenderer` + 背面卡背 `MeshRenderer` + 边缘高亮光框 + 精简正面信息层（大号手掌数值、角色大字名、阵营色条、优先级角标）+ 背面“已知记忆小标 / `?`”（接入 `PlayerKnowledgeTracker`）+ 演示模式半透明底牌角标。
- 动画方法（纯协程 + `AnimationCurve`，支持倍速系数 `TimeScale`）：
  - `AnimateTo(Vector3 targetPos, Quaternion targetRot, float duration, float arcHeight)`
  - `AnimateFlip(bool faceUp, float duration)`
  - `SetHovered(bool hovered)` / `SetSelected(bool selected)` / `SetDisabled(bool disabled)`（用于禁用【犯人】主动打出）。

- [ ] **Step 2: 实现 `TableSlotLayout.cs` 与 `TableRaycastController.cs`**

- `TableSlotLayout`：计算桌面 4 个座位（下方人类近景立牌弧形手牌 + 左右上 3 名 AI 扣置手牌、4 人正面已出牌区、4 人怀疑区）及桌面中央“沉睡的她”调和区精确 3D 世界坐标与朝向；并为 3 个对手的怀疑区挂载 `DoubtZoneHitbox`（带 `BoxCollider` + 高亮边框模型，位于 Layer `InteractiveZone`）。
- `TableRaycastController`：在 `Update()` 中当 `!EventSystem.current.IsPointerOverGameObject()` 且未锁定时发射 `Camera.main.ScreenPointToRay(Input.mousePosition)`：
  - 普通态：检测 `InteractiveCard` 层实现 3D 悬停抬牌高亮 + 通知 HUD 显示右侧高清检视卡，左键点击己方手牌选中聚焦；
  - 怀疑目标态：点亮 3 个对手 `InteractiveZone` 碰撞高亮框，射线命中即反馈选区高亮，左键点击确认投入怀疑牌，右键或点击空白处取消返回。

- [ ] **Step 3: 实现 `TableAtmosphereController.cs` 与 `TabletopDirector.cs`**

- `TableAtmosphereController`：控制暖黄台灯 `Light` 呼吸微闪（`PerlinNoise`/正弦平滑波动）、冷蓝月光方向光、悬疑尘埃 `ParticleSystem`，并通过 `Animator`（或平滑插值 + Animator 状态参数 `IsEndgame`）在终局揭示时微调相机聚焦中央调和区与四方底牌。
- `TabletopDirector`：
  - 启动时检测是否“继续存档”或“开始新局”，通过 `ResourceLoader` 动态实例化 16 张 `CardView.prefab`；
  - 订阅 `GameRulesEngine.OnGameEvent`，将每条事件按顺序入队由单协程逐条演出（发牌弧线、1s AI 技能居中播报横幅、飞牌落桌、3D 翻面、AI 气泡台词、音效触发、每回合结束调用 `SaveManager.SaveMatchSnapshot()`），演出期间锁定玩家输入；
  - 监听快捷键 `F2`（及 HUD 按钮）切换「答辩演示透视视角」（透视 AI 手牌 + 展示 AI 推理意图）；支持 `1x / 2x` 动画倍速切换。

- [ ] **Step 4: 中文提交**

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Scripts/Presentation
git -C "e:\unity\project\coursexam" commit -m "feat(presentation): 实现 3D 实体卡牌、射线点选、暗夜氛围与事件驱动演出导演"
```

---

### Task 8: UGUI 全套界面、技能弹窗、`HumanPlayerAgent` 与双场景闭环

**Files:**
- Create: `Assets/Game/Scripts/UI/SceneTransitionOverlay.cs`
- Create: `Assets/Game/Scripts/UI/MainMenuController.cs`
- Create: `Assets/Game/Scripts/UI/GameHUDController.cs`
- Create: `Assets/Game/Scripts/UI/SkillPromptModal.cs`
- Create: `Assets/Game/Scripts/UI/ActionLogPanel.cs`
- Create: `Assets/Game/Scripts/UI/EndgameOverlayController.cs`
- Create: `Assets/Game/Scripts/UI/HumanPlayerAgent.cs`

- [ ] **Step 1: 实现 `SceneTransitionOverlay.cs` 与 `MainMenuController.cs`**

- `SceneTransitionOverlay`：单例暗场遮罩 + 加载进度条，内部调用 `SceneManager.LoadSceneAsync(sceneName)`，提供平滑淡入淡出过渡。
- `MainMenuController`：
  - 主按钮组：**开始新局**、**继续游戏**（依据 `SaveManager.HasActiveMatch()` 自动启用/置灰）、**规则与角色图鉴**（一页式三选一动作 + 1→5 优先度 + 13 角色高清图文卡片浏览）、**战绩与设置**（胜率、各阵营胜场、主音量/BGM/SFX 滑块、清除存档确认）、**退出游戏**。
  - 若 `SaveManager` 检测到存档损坏，自动弹出异常提示条（满足 A 维“异常有提示”）。

- [ ] **Step 2: 实现 `GameHUDController.cs`、`ActionLogPanel.cs` 与 `SkillPromptModal.cs`**

- `GameHUDController`：
  - 顶部栏：当前回合指示、调和区张数（目标 ≥ 6）、4 位玩家手牌数/怀疑区张数状态条、右上角快捷按钮（`1x/2x` 倍速、`F2 演示透视`、`规则速查`、`设置/返回主菜单`）。
  - 选中手牌浮动三选一栏：**正面发动技能** / **扣置调和** / **扣置怀疑**（若选中【犯人】，三个按钮全部禁用并提示“犯人不可主动打出”）；点击“怀疑”后进入 3D 怀疑区射线点选态并在顶部显示提示条“请点击桌面任意对手的怀疑区（右键取消）”。
  - 右侧高清检视面板：悬停任意可见卡牌时，清晰展示大尺寸立绘、角色名、点数、优先度、完整技能文字与胜利条件。
  - 居中 1 秒技能播报横幅：AI 发动需要交互或关键技能时醒目展示。
- `ActionLogPanel`：右侧可折叠推理行动记录 + 桌面 3 位 AI 座位上方的性格台词气泡（自动渐隐）+ 演示模式下的 AI 推理意图条。
- `SkillPromptModal`：统一清晰承接全部需要人工决策的技能步骤（班长选目标与选牌、大小姐选目标与返还牌、新闻部选顺传牌、优等生查凶亮灯结果、外星人伪装犯人二选一弹窗、图书委员查看调和区全牌、风纪委员查看对手全部手牌、保健委员选他方正面牌、归宅部手牌与调和槽盲换/跳过、共犯选怀疑牌与新目标、感染者回合初取调和区牌/跳过）。

- [ ] **Step 3: 实现 `EndgameOverlayController.cs` 与 `HumanPlayerAgent.cs`**

- `EndgameOverlayController`：终局时先触发 3D 桌面逐张翻开调和区 → 怀疑区 → 4 人最终底牌（右上角提供**「跳过演出直达结算」**按钮防答辩超时），随后呈现清晰总览面板：调和总分与成败、被监禁者、4 人底牌与 1→5 优先级逐条判定高亮、最终赢家与个人胜负结果，提供**再来一局**与**返回主菜单**。
- `HumanPlayerAgent`：实现 `IPlayerAgent`，桥接 `TabletopDirector`、`TableRaycastController`、`GameHUDController` 与 `SkillPromptModal`，保证在任意等待输入阶段切回主菜单都能安全取消回调无残留。

- [ ] **Step 4: 中文提交**

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Scripts/UI
git -C "e:\unity\project\coursexam" commit -m "feat(ui): 实现主菜单、牌局 HUD、13 角色技能弹窗、终局结算与人类输入代理"
```

---

### Task 9: 一键工程自动装配器 (`ProjectSceneBuilder.cs`) 与程序集/资产装配

**Files:**
- Create: `Assets/Game/Editor/ColdHer.Editor.asmdef`
- Create: `Assets/Game/Editor/ProjectSceneBuilder.cs`
- Generated by Builder:
  - `Assets/Game/Resources/Config/CardCatalog.asset`
  - `Assets/Game/Resources/Config/GameConfig.asset`
  - `Assets/Game/Resources/Fonts/ChineseTMPFont.asset`
  - `Assets/Game/Resources/Prefabs/CardView.prefab`
  - `Assets/Game/Scenes/MainMenuScene.unity`
  - `Assets/Game/Scenes/TabletopScene.unity`
  - `ProjectSettings/EditorBuildSettings.asset` & `ProjectSettings/TagManager.asset`（自动注册 `InteractiveCard`、`InteractiveZone` 两个 Layer）

- [ ] **Step 1: 编写 `Assets/Game/Editor/ColdHer.Editor.asmdef` 与 `ProjectSceneBuilder.cs`**

提供 Unity 菜单项 `[MenuItem("冰冷的她/1. 一键装配完整资源与双场景")]` 与 `[MenuItem("冰冷的她/2. 校验场景与引用完整性")]`（同时支持命令行 `-executeMethod ColdHer.Editor.ProjectSceneBuilder.BuildAllFromCli` 供自动化无头执行）：
1. 自动注册 Layer `InteractiveCard`（Layer 8）与 `InteractiveZone`（Layer 9）；
2. 自动设置 `Assets/Game/Resources/Audio/bgm_suspense.wav` 的 `AudioImporter.defaultSampleSettings.loadType = AudioClipLoadType.Streaming`（严格呼应课内 L11 验收标准！）；
3. 自动从 `Assets/Game/Resources/Fonts/` 生成支持动态回退中文字符的 `TMP_FontAsset`（`AtlasPopulationMode.Dynamic`），杜绝任意汉字显示“口口”方块；
4. 自动生成 13 个 `CardDefinitionSO`、`CardCatalog.asset` 与 `GameConfig.asset`（内置 `MoveArcCurve` 与三名 AI 性格默认权重）；
5. 自动生成 `CardView.prefab`（3D 薄卡体、`BoxCollider`、高亮边框、正面高清立绘与分层 TMP 排版、背面记忆标记）；
6. 自动构建 `MainMenuScene.unity`（暗夜课桌背景场景 + 相机慢摇 + 完整 UGUI 主菜单/图鉴/设置/加载遮罩）与 `TabletopScene.unity`（导入的开源 CC0 3D 木桌、复古台灯、教室墙窗轮廓、暖光/冷月光、尘埃粒子、`Animator` 镜头控制器、中央“沉睡的她”调和垫、4 座位槽位与怀疑区碰撞体、全套 HUD/日志/弹窗/结算 UI 并将全部脚本字段精确连线）；
7. 自动把 `MainMenuScene`（index 0）与 `TabletopScene`（index 1）写入 `EditorBuildSettings`，并运行零 Missing Reference 校验。

- [ ] **Step 2: 静态检查运行时代码零 `UnityEditor` 泄漏并中文提交**

Run: `Select-String -Path "e:\unity\project\coursexam\Assets\Game\Scripts\**\*.cs" -Pattern "UnityEditor"`
Expected: 0 条匹配（确保 Windows 独立 `.exe` 打包绝不因 Editor 引用报错）

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game/Editor
git -C "e:\unity\project\coursexam" commit -m "feat(editor): 实现一键场景预制体资产自动装配器与引用完整性校验"
```

---

### Task 10: 全链路编译验收、自动装配运行与最终闭环验证

**Files:**
- Modify / Generate: `Assets/Game/Scenes/*.unity`, `Assets/Game/Resources/Config/*.asset`, `Assets/Game/Resources/Prefabs/CardView.prefab`, `ProjectSettings/EditorBuildSettings.asset`, `ProjectSettings/TagManager.asset`

- [ ] **Step 1: 运行纯 C# 规则与 100 局 AI 压测全套件**

Run: `dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj`
Expected: 全部测试 PASS（含 100/100 局 AI 压力测试零异常、零死锁）。

- [ ] **Step 2: 触发 Unity/团结引擎编译与一键场景装配**

检查当前团结引擎编译日志（或待编辑器空闲时通过批处理/菜单触发 `ProjectSceneBuilder.BuildAll`），确认：
- 零 C# 编译错误（Editor.log 无 `error CS`）；
- `CardView.prefab`、`MainMenuScene.unity`、`TabletopScene.unity`、`CardCatalog.asset`、`GameConfig.asset`、`ChineseTMPFont.asset` 全部生成且完整性校验返回 **0 Missing References**。

- [ ] **Step 3: 核对独立打包兼容性与中文提交全部生成资产**

确认运行时脚本与 `BuildSettings` 就绪，提交全部生成的资产、场景与配置，并输出清晰的操作指南（如何在团结引擎中点击 Play 试玩、如何使用 `F2` 答辩演示视角、以及可亲自微调的参数路径）。

```powershell
git -C "e:\unity\project\coursexam" add Assets/Game ProjectSettings/EditorBuildSettings.asset ProjectSettings/TagManager.asset
git -C "e:\unity\project\coursexam" commit -m "build: 完成双场景、预制体、资产配置生成与全链路验收"
```

---

## 计划自检（Self-Review）结果

1. **设计规范覆盖度核对**：
   - 4 人局 16 张牌 & 13 种角色技能（含优等生查凶/外星人伪装、保健委员断感染者、归宅部换犯人） → Task 1, 3
   - 终局 1→5 优先级裁定 + 平票无人监禁 + 无赢家兜底 → Task 1
   - 人类与 AI 共享 `PlayerKnowledgeTracker`（看过标记 + 移动失效） → Task 2, 7
   - 3 名性格化 AI + 心理台词气泡 + `IPlayerAgent` 预留联机接口 → Task 2, 4, 8
   - 开源 CC0 3D 课桌/台灯/音频优先 + `image2.6-sunburst` (`1024x1536`) 15 张卡面生成 → Task 5
   - 课内 6 模块全覆盖（UI、Animator+协程动画、BoxCollider+Physics.Raycast、Streaming BGM+PlayOneShot、Resources+LoadSceneAsync、原子 JSON 存档） → Task 6, 7, 8, 9
   - 轻量无打断流、1 秒 AI 技能播报横幅、1x/2x 倍速、`F2` 答辩透视视角、终局一键跳过、独立 `.exe` 兼容 → Task 7, 8, 9, 10
2. **占位符扫描**：无 TBD/TODO，每个 Task 文件路径、命令、验收预期明确具体。
3. **命名与接口一致性**：`CardType`、`GameState`、`PlayerKnowledgeTracker`、`IPlayerAgent`、`GameRulesEngine`、`MatchSnapshot`、`MemoryAIPlayerAgent`、`GameConfigSO`、`CardCatalogSO`、`CardView`、`TabletopDirector` 在全篇计划中完全一致。
