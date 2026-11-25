# 《冰冷的她醒来之前》3 / 4 / 5 / 6 人新场景与官方规则扩展 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将游戏从固定 4 人扩展为完整支持 3 / 4 / 5 / 6 人的官方规则版本，在单人、局域网联机与 3D 复盘全链路打通，并新增 3 人（保健暗室 · 正圆药剂桌）、5 人（钟楼图书阅览室 · 正五边形桌）、6 人（学生会档案礼堂 · 正六边形桌）三套独立 360° 3D 场景。

**Architecture:** 在纯 C# 内核中引入 `MatchRulePreset`（基于实体盒装 25 张牌库分人数装配牌组与阈值），将 `GameState.PlayerCount` 演进为实例动态席位数 `SeatCount`（保留 `DefaultPlayerCount = 4` 兼容旧存档与既有测试）；呈现层将 `TableSlotLayout` / `TableAtmosphereController` 升级为通用 `360° / N` 极坐标模型，编辑器通过多边形定制牌桌与四面围合硬装生成三套全新 `.unity` 场景并与 `MainMenuScene` / 既有 `TabletopScene` 一并纳入构建清单。

**Tech Stack:** C# 9.0 / .NET 9 (`Tools/CoreTestRunner`)、Tuanjie Editor 1.6.13 (Unity `2022.3.61t14` Built-in RP)、UGUI + TextMeshPro、UniVRM 0.x、Roslyn `csc.dll` 离线编译校验。

---

## 文件结构总览

- **新增文件**：
  - `Assets/Game/Scripts/Core/MatchRulePreset.cs` — 3/4/5/6 人官方牌库、发牌数、默认调和阈值、最大回合数与目标场景名
  - `Tools/CoreTestRunner/MultiPlayerRulesAndLanTests.cs` — 3/5/6 人规则、胜负结算、AI 压测、复盘与联机端到端测试
  - `Assets/Game/Scenes/TabletopScene_3P.unity` — 3 人旧校舍保健暗室（正圆药剂桌）
  - `Assets/Game/Scenes/TabletopScene_5P.unity` — 5 人钟楼图书阅览室（正五边形桌）
  - `Assets/Game/Scenes/TabletopScene_6P.unity` — 6 人学生会档案礼堂（正六边形大桌）
- **核心修改模块**：
  - 内核与配置：`CardSpec.cs`、`GameState.cs`、`VictoryResolver.cs`、`GameRulesEngine.cs`、`PlayerKnowledgeTracker.cs`、`PlayerObservation.cs`、`PlayerObservationFactory.cs`、`MatchSnapshot.cs`、`GameConfigSO.cs`、`SaveManager.cs`
  - 推理 AI：`AIMemory.cs`、`AIStrategyRules.cs`、`AIBottomCardPlan.cs`、`AICardEvaluations.cs`、`MemoryAIStrategy.cs`、`AIOutcomeSearch.cs`、`MemoryAIPlayerAgent.cs`
  - 复盘：`MatchReplayModels.cs`、`MatchReplayRecorder.cs`、`MatchReplayCodec.cs`、`TabletopReplayController.cs`、`ReplayHUDController.cs`
  - 联机：`LanWireCodec.cs`、`LanRoomSession.cs`、`LanMatchHost.cs`、`LanSeatViewProjector.cs`、`LanRemotePlayerAgent.cs`、`LanRoomConnection.cs`、`LanRoomConnection.Round.cs`、`LanTabletopSession.cs`、`LanRoomPanel.cs`
  - 3D 呈现与 UI：`TableSlotLayout.cs`、`TableAtmosphereController.cs`、`SeatedStudentController.cs`、`MatchAvatarPresenter.cs`、`TabletopDirector.cs`、`GameHUDController.cs`、`EndgameOverlayController.cs`、`SkillPromptModal.cs`、`MainMenuController.cs`、`TabletopDevelopmentSmoke.cs`、`LanDevelopmentSmoke.cs`
  - 编辑器与打包：`SchoolhouseRoomBuilder.cs`、`ProjectSceneBuilder.cs`、`ReleaseBuildTool.cs`

---

### Task 1: 官方多人数规则预设 `MatchRulePreset` 与 `GameState` / `VictoryResolver` / `GameConfigSO` 底座

**Files:**
- Create: `Assets/Game/Scripts/Core/MatchRulePreset.cs`
- Modify: `Assets/Game/Scripts/Core/CardSpec.cs`
- Modify: `Assets/Game/Scripts/Core/GameState.cs`
- Modify: `Assets/Game/Scripts/Core/VictoryResolver.cs`
- Modify: `Assets/Game/Scripts/Core/MatchSnapshot.cs`
- Modify: `Assets/Game/Scripts/Data/GameConfigSO.cs`
- Modify: `Assets/Game/Scripts/Data/SaveManager.cs`
- Test: `Tools/CoreTestRunner/MultiPlayerRulesAndLanTests.cs` & `Tools/CoreTestRunner/Program.cs`

- [ ] **Step 1: 创建 `MultiPlayerRulesAndLanTests.cs` 并写入牌库与规则预设失败测试**

在 `Tools/CoreTestRunner/MultiPlayerRulesAndLanTests.cs` 中编写针对 3/4/5/6 人牌库张数、移出卡牌、发牌数、调和阈值与场景路由的断言：
- 3 人：18 张、每人 6 张、调和目标 6、`Accomplice == 0`、`Book == 2`、场景 `TabletopScene_3P`
- 4 人：24 张、每人 6 张、调和目标 8、`Accomplice == 1`、`Book == 2`、场景 `TabletopScene`
- 5 人：25 张、每人 5 张、调和目标 8、`Book == 3`、场景 `TabletopScene_5P`
- 6 人：24 张、每人 4 张、调和目标 7、`Book == 2`、场景 `TabletopScene_6P`
并在 `Tools/CoreTestRunner/Program.cs` 注册 `MultiPlayerRulesAndLanTests.Cases()`。

- [ ] **Step 2: 运行测试确认编译/断言失败**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: FAIL（`MatchRulePreset` 尚未定义）。

- [ ] **Step 3: 实现 `MatchRulePreset` 并升级 `CardSpec`、`GameState`、`VictoryResolver`、`MatchSnapshot`、`GameConfigSO`、`SaveManager`**

1. `Assets/Game/Scripts/Core/MatchRulePreset.cs`：
   - 定义不可变 `MatchRulePreset`（`PlayerCount`、`DeckSize`、`InitialHandSize`、`DefaultPreservationThreshold`、`MaxTurnLimit`、`SceneName`、`RoomTitle`、`SummaryLine`、`DeckTypes`）。
   - 提供 `ForPlayerCount(int playerCount)`、`IsSupported(int playerCount)`、`CreateDeck(int playerCount)`、`GetSceneName(int playerCount)`、`ResolveFromSceneName(string sceneName)`。
2. `Assets/Game/Scripts/Core/CardSpec.cs`：
   - 新增 `OfficialFullBoxDeckSize = 25`、`CopiesInFullBox` 字段（`Book` 为 3，其余与 4 人一致），`CreateDeckForPlayerCount(int playerCount)` 委托 `MatchRulePreset`。
3. `Assets/Game/Scripts/Core/GameState.cs`：
   - 新增 `MinPlayerCount = 3`、`DefaultPlayerCount = 4`、`MaxPlayerCount = 6`；保留 `const int PlayerCount = 4`（过渡期）或同步新增 `public int SeatCount => Players != null && Players.Length > 0 ? Players.Length : DefaultPlayerCount;` 与可序列化字段 `public int ConfiguredPlayerCount = DefaultPlayerCount;`。
   - `CreateEmpty(int preservationThreshold = ..., int maxTurnLimit = 60, int playerCount = DefaultPlayerCount)` 按 `playerCount` 初始化 `Players` 数组（默认名 `"你", "林浅", "苏砚", "夏弥", "白栖", "沈文"`，性格循环分配）。
   - `AllPlayersHaveOneCard()`、`FindCardAnywhere()`、`TotalCardCount()` 改用 `SeatCount`。
4. `Assets/Game/Scripts/Core/VictoryResolver.cs`：
   - `EndgameResult` 新增按人数构造辅助 `EndgameResult.Create(int seatCount)`；`Resolve(GameState state, int preservationThreshold)` 全部改用 `int seatCount = state.SeatCount`，按 `seatCount` 计算 `DoubtSums`、`FinalIdentities`、局部/全员并列监禁与优先 1→5 胜负判定。
5. `Assets/Game/Scripts/Data/GameConfigSO.cs` & `SaveManager.cs`：
   - `GameConfigSO` 新增 `PreservationThreshold3P = 6`、`PreservationThreshold5P = 8`、`PreservationThreshold6P = 7`、`GetPreservationThreshold(int playerCount)`，将 `GetAIProfileForSeat(int seatIndex)` 改为取模循环分配，支持最多 5 名 AI。
   - `SaveManager` 新增 `SelectedPlayerCountForNewMatch`（默认 4）与 `PeekSnapshotPlayerCount()`（兼容旧版缺省为 4），放宽 `LoadMatchSnapshot` 牌数校验以接受 16 / 18 / 24 / 25 张合法牌库。

- [ ] **Step 4: 运行 `CoreTestRunner` 验证通过并提交**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: 原有 167 项 + 新增规则预设测试全部 PASS。
Commit: `git commit -m "功能：新增3/4/5/6人官方规则预设并泛化GameState与胜负结算席位数"`

---

### Task 2: 规则引擎 `GameRulesEngine`、记牌器 `PlayerKnowledgeTracker` 与观测工厂动态 `N` 席化

**Files:**
- Modify: `Assets/Game/Scripts/Core/GameRulesEngine.cs`
- Modify: `Assets/Game/Scripts/Core/PlayerKnowledgeTracker.cs`
- Modify: `Assets/Game/Scripts/Core/PlayerObservation.cs`
- Modify: `Assets/Game/Scripts/Core/PlayerObservationFactory.cs`
- Test: `Tools/CoreTestRunner/MultiPlayerRulesAndLanTests.cs`

- [ ] **Step 1: 在 `MultiPlayerRulesAndLanTests.cs` 补充 3 / 5 / 6 人核心规则引擎失败测试**

覆盖：
- `MultiPlayer_StartGame_DealsOfficialHandsFor3_5_6`（3P 6×3=18、5P 5×5=25、6P 4×6=24，先手必持会长）
- `MultiPlayer_NewsPassesClockwiseAcross3_5_6AndSkipsLockedSeats`（顺时针跨席传牌）
- `MultiPlayer_3P_HasNoAccompliceAndPrisonerWinsAlone`
- `MultiPlayer_5P_And_6P_TieImprisonmentRules`（局部最高并列监禁、全员 5/6 人同分无人监禁）
- `MultiPlayer_SnapshotRoundTripFor3_5_6`

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: FAIL（`StartNewMatch` 仍强校验 4 名代理）。

- [ ] **Step 3: 改造 `GameRulesEngine`、`PlayerKnowledgeTracker`、`PlayerObservation` 与 `PlayerObservationFactory`**

1. `PlayerKnowledgeTracker`：
   - 构造函数增加 `int seatCount = GameState.DefaultPlayerCount`，暴露 `public int SeatCount { get; }`；所有数组初始化、边界判断、深拷贝与 DTO 导入导出改为 `SeatCount`（DTO 反序列化时自动从最大 `ViewerId + 1` 或参数恢复席位数）。
2. `GameRulesEngine`：
   - `StartNewMatch` 校验 `agents != null && MatchRulePreset.IsSupported(agents.Length)`；依据 `int seatCount = agents.Length` 自动获取 `MatchRulePreset.ForPlayerCount(seatCount)`（当调用方未显式覆写阈值时使用预设默认阈值；牌库使用 `preset.CreateDeck()`，`State.ConfiguredDeckTypes` 记录非 4 人或自定义牌库组成）。
   - `RestoreFromSnapshot` 按 `snapshot.State.SeatCount` 校验代理长度并恢复 `PlayerKnowledgeTracker(seatCount)`。
   - 全部 `(seat + 1) % 4`、`< GameState.PlayerCount`、新闻部、优等生、风纪委员、保健委员、共犯、终局检测循环统一替换为 `State.SeatCount`。
3. `PlayerObservation` & `PlayerObservationFactory`：
   - `PlayerObservation` 新增 `public int PlayerCount => Players.Count;`；`PlayerObservationFactory.Build` 边界与循环改用 `state.SeatCount`。

- [ ] **Step 4: 运行测试验证通过并提交**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: 全部测试 PASS。
Commit: `git commit -m "功能：改造规则引擎、记牌器与玩家观测工厂支持3至6人动态席位"`

---

### Task 3: 推理 AI 子系统全面泛化至 3~6 人并做多人数压力基准测试

**Files:**
- Modify: `Assets/Game/Scripts/Core/AIMemory.cs`
- Modify: `Assets/Game/Scripts/Core/AIStrategyRules.cs`
- Modify: `Assets/Game/Scripts/Core/AIBottomCardPlan.cs`
- Modify: `Assets/Game/Scripts/Core/AICardEvaluations.cs`
- Modify: `Assets/Game/Scripts/Core/MemoryAIStrategy.cs`
- Modify: `Assets/Game/Scripts/Core/AIOutcomeSearch.cs`
- Modify: `Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs`
- Test: `Tools/CoreTestRunner/MultiPlayerRulesAndLanTests.cs`

- [ ] **Step 1: 编写 3 人 / 5 人 / 6 人满局 AI 压力测试与合法性测试**

在 `MultiPlayerRulesAndLanTests.cs` 新增 `MultiPlayer_AIStressTest_3P_5P_6P_ZeroExceptionsZeroDeadlocks`：分别对 3 人、5 人、6 人连续跑 120 局全 AI 对局（共 360 局），断言每局零异常、零死锁、牌数守恒且单步耗时受控。

- [ ] **Step 2: 改造全部 AI 文件替换硬编码 `4` / `GameState.PlayerCount`**

逐一检查并更新：
- `AIStrategyRules.cs`：所有对手枚举与牌组计数改用 `observation.PlayerCount` 与 `observation.DeckCounts`。
- `AIBottomCardPlan.cs` / `AICardEvaluations.cs` / `MemoryAIStrategy.cs`：动态长度数组 `new int[playerCount]`、`new bool[playerCount]`，所有邻座/顺时针/总剩余回合公式使用 `observation.PlayerCount`。
- `AIOutcomeSearch.cs`：采样世界 `WorldSample`、模拟 `GameState.CreateEmpty(..., playerCount)`、`BuildAgents`、`Rollout`、收益评估与证据检查全面改用 `observation.PlayerCount`；为 5P/6P 保持固定 rollout 预算确保响应迅捷。
- `MemoryAIPlayerAgent.cs`：移除 4 席硬编码数组假设，支持 0..5 任意席位索引。

- [ ] **Step 3: 运行 `CoreTestRunner` 验证 167+ 旧测试与 3/5/6 人 AI 压力测试全部通过并提交**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: 零报错、零死锁，全部 PASS。
Commit: `git commit -m "功能：泛化推理AI策略与结果搜索支持3至6人局并通过多人数压力测试"`

---

### Task 4: 3D 复盘系统多人数支持（模型、录制、编解码、回放器与播控台）

**Files:**
- Modify: `Assets/Game/Scripts/Core/MatchReplayModels.cs`
- Modify: `Assets/Game/Scripts/Core/MatchReplayRecorder.cs`
- Modify: `Assets/Game/Scripts/Core/MatchReplayCodec.cs`
- Modify: `Assets/Game/Scripts/Presentation/TabletopReplayController.cs`
- Modify: `Assets/Game/Scripts/UI/ReplayHUDController.cs`
- Test: `Tools/CoreTestRunner/MultiPlayerRulesAndLanTests.cs`

- [ ] **Step 1: 编写 3 / 5 / 6 人复盘录制、视角隔离与 GZip 编解码测试**

在 `MultiPlayerRulesAndLanTests.cs` 新增 `MultiPlayer_Replay_RecordsIsolatesAndRoundTripsFor3_5_6`，验证：
- 3P（18 张）、5P（25 张）、6P（24 张）录像的 `EffectivePlayerCount` 与 `Seats.Length` 精确一致；
- 编解码往返后帧数、牌数、视角秘密隔离完全无损；
- 反序列化旧版无 `PlayerCount` 字段的 4 人录像时 `EffectivePlayerCount == 4`。

- [ ] **Step 2: 改造复盘核心与表现层**

1. `MatchReplayModels.cs`：
   - `MatchReplayRecord` 新增 `public int PlayerCount;` 与计算属性 `public int EffectivePlayerCount => PlayerCount >= GameState.MinPlayerCount ? PlayerCount : (Seats != null && Seats.Length >= GameState.MinPlayerCount ? Seats.Length : GameState.DefaultPlayerCount);`。
   - `MatchReplayFrame.GetSummaryForPerspective(int perspectiveSeat)` 按 `SeatKnowledge.Length` 判界。
2. `MatchReplayRecorder.cs` & `MatchReplayCodec.cs`：
   - 录制与构建录像时按 `state.SeatCount` 采集各席信息与知识并写入 `record.PlayerCount = state.SeatCount`。
   - `MatchReplayCodec` 验证范围放宽为 `3..6` 席。
3. `TabletopReplayController.cs` & `ReplayHUDController.cs`：
   - 所有循环改用 `_record.EffectivePlayerCount`。
   - `ReplayHUDController` 顶部视角按钮行按 `record.Seats.Length` 动态生成 `上帝视角 + N 席角色按钮`，5~6 人自动缩放按钮宽度与字号避免挤压犯人状态签与退出按钮。

- [ ] **Step 3: 运行 `CoreTestRunner` 验证通过并提交**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: 全部 PASS。
Commit: `git commit -m "功能：扩展3D复盘录制、编解码与播控台支持3至6人局"`

---

### Task 5: 局域网联机 3~6 人全链路（协议 v2、动态房间容量、权威主持与联机大厅）

**Files:**
- Modify: `Assets/Game/Scripts/Lan/LanWireCodec.cs`
- Modify: `Assets/Game/Scripts/Lan/LanRoomSession.cs`
- Modify: `Assets/Game/Scripts/Lan/LanMatchHost.cs`
- Modify: `Assets/Game/Scripts/Lan/LanSeatViewProjector.cs`
- Modify: `Assets/Game/Scripts/Lan/LanRemotePlayerAgent.cs`
- Modify: `Assets/Game/Scripts/Presentation/LanRoomConnection.cs`
- Modify: `Assets/Game/Scripts/Presentation/LanRoomConnection.Round.cs`
- Modify: `Assets/Game/Scripts/Presentation/LanTabletopSession.cs`
- Modify: `Assets/Game/Scripts/UI/LanRoomPanel.cs`
- Test: `Tools/CoreTestRunner/MultiPlayerRulesAndLanTests.cs` & `Tools/CoreTestRunner/LanWireCodecTests.cs`

- [ ] **Step 1: 编写 3 / 5 / 6 人联机房间与端到端对局测试**

在 `MultiPlayerRulesAndLanTests.cs` 新增：
- `MultiPlayer_LanWire_SupportsCapacity3To6AndRejectsOutOfRange`
- `MultiPlayer_LanRoom_Supports3_5_6SeatCapacities`
- `MultiPlayer_LanMatch_EndToEnd3P_5P_6P_WithRandomHostSeat`（含 2+1、3+2、4+2 与客机掉线接管、随机房主席位及终局复盘生成）

- [ ] **Step 2: 升级联机核心与表现层**

1. `LanWireCodec.cs`：
   - `ProtocolVersion` 升至 `2`，`LanRoomAnnouncement.Capacity` 合法范围扩展至 `1..6`。
2. `LanRoomSession.cs`：
   - 构造新增 `int seatCount = GameState.DefaultPlayerCount`（校验 `3..6`），暴露 `public int SeatCount { get; }`；内部 `_members` 与开局席位列表全部按 `SeatCount` 运转。
3. `LanMatchHost.cs` / `LanSeatViewProjector.cs` / `LanRemotePlayerAgent.cs`：
   - `LanMatchHost` 按 `identities.Count`（`3..6`）自动取 `MatchRulePreset.ForPlayerCount(seatCount)`（牌库、调和阈值、最大回合数），`_dropped / _nextDecision / _nextOption` 与决策/选项 ID 步长均改为 `seatCount`。
   - `LanSeatViewProjector` 与 `LanRemotePlayerAgent` 全量替换为 `state.SeatCount`。
4. `LanRoomConnection.cs` / `LanRoomConnection.Round.cs` / `LanTabletopSession.cs` / `LanRoomPanel.cs`：
   - `RulesVersion` 升级为 `"coldher-multi-3to6-v2"`。
   - `CreateRoom(..., int seatCount = 4)` 传递房间人数上限并广播 `Capacity = seatCount`；`LanLobbyView` 增加 `public int SeatCount;`。
   - `StartHostRound` 按 `seatCount` 随机洗牌 `0..seatCount-1` 排列并通过 `round-start` 广播 `{roundId}|{perm0,...,permN-1}`；房主与客机统一按 `MatchRulePreset.GetSceneName(seatCount)` 加载对应场景！
   - `LanRoomPanel` 建房栏新增人数切换按钮（`3人局 / 4人局 / 5人局 / 6人局`），房间列表卡片显示 `人数上限` 与房间主题标签；待机席位列表按 `SeatCount` 渲染 `1~N 号位`。
   - `LanTabletopSession` 按 `_lastView.Seats.Length` 动态渲染、选人、悬停与复盘。

- [ ] **Step 3: 运行 `CoreTestRunner` 验证所有 180+ 测试通过并提交**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: 全部 PASS。
Commit: `git commit -m "功能：升级局域网联机协议v2并全面打通3/4/5/6人建房、开局与对局同步"`

---

### Task 6: 通用 `N` 席 3D 极坐标布局、环绕镜头、人物与全套 UI 自适应

**Files:**
- Modify: `Assets/Game/Scripts/Presentation/TableSlotLayout.cs`
- Modify: `Assets/Game/Scripts/Presentation/TableAtmosphereController.cs`
- Modify: `Assets/Game/Scripts/Presentation/SeatedStudentController.cs`
- Modify: `Assets/Game/Scripts/Presentation/MatchAvatarPresenter.cs`
- Modify: `Assets/Game/Scripts/Presentation/TabletopDirector.cs`
- Modify: `Assets/Game/Scripts/Presentation/TabletopDevelopmentSmoke.cs`
- Modify: `Assets/Game/Scripts/Presentation/LanDevelopmentSmoke.cs`
- Modify: `Assets/Game/Scripts/UI/GameHUDController.cs`
- Modify: `Assets/Game/Scripts/UI/EndgameOverlayController.cs`
- Modify: `Assets/Game/Scripts/UI/SkillPromptModal.cs`
- Modify: `Assets/Game/Scripts/UI/MainMenuController.cs`

- [ ] **Step 1: 升级 `TableSlotLayout` 与 `TableAtmosphereController` 为通用 `N` 席极坐标引擎**

1. `TableSlotLayout`：
   - 新增序列化场景配置（`ConfigureTableGeometry(int seatCount, float zoneZ, float zoneHalfX, float openHandZ, float fgHandZ, float fgHandY)`），4P 默认值与当前逐毫米保持不变。
   - `SeatAngleStep => 360f / Mathf.Max(3, seatCount)`，所有牌区位置、旋转、预览框与 `DoubtZoneTarget` 均按 `Quaternion.Euler(0f, seat * SeatAngleStep, 0f)` 计算。
2. `TableAtmosphereController`：
   - 新增 `ConfigureCameraGeometry(int seatCount, Vector3 normalPos, Vector3 normalEuler, Vector3 endgamePos, Vector3 endgameEuler, Vector3 peekPos, Vector3 peekEuler, float fov)`；
   - `TargetSeatYaw => ActiveViewSeat * (360f / Mathf.Max(3, seatCount))`，保持 4P 旧场景默认参数自动兼容。
3. `SeatedStudentController` & `MatchAvatarPresenter`：
   - `MatchAvatarPresenter.DrawAvailable(seed, count)` 与 `CreateSoloIdentities(humanSeat, playerCount)` 支持 `3..6` 人；
   - `SeatedStudentController.SpawnRuntimeSeatFallback` 按动态席位角度与半径兜底，默认聚焦点按 `360f / totalSeats` 计算。

- [ ] **Step 2: 升级 `TabletopDirector`、局内 HUD、终局、复盘入口与主菜单选人数弹窗**

1. `TabletopDirector`：
   - 根据当前场景的 `slotLayout.SeatCount`（或 `SaveManager.SelectedPlayerCountForNewMatch`）确定本局 `SeatCount`（3/4/5/6），动态创建 `_aiAgentsBySeat = new MemoryAIPlayerAgent[SeatCount]`、随机分配 `HumanSeat ∈ [0, SeatCount)`、抽取 `SeatCount` 名 VRM 角色并传入 `Config.GetPreservationThreshold(SeatCount)`。
2. `GameHUDController`：
   - 悬停人物档案卡与 AI 台词气泡改用 `Camera.main.WorldToScreenPoint(headWorld)` 自动判断左右偏移（不再写死 `seatId == 1/2/3`），动态支持 3~6 席任意方位！
   - 顶部针筒进度与底部提示动态读取当前局 `state.PreservationThreshold` 与 `state.SeatCount`。
3. `EndgameOverlayController` & `SkillPromptModal`：
   - 终局底牌展示行按 `state.SeatCount` 生成 3~6 张卡片，5~6 人自动缩放卡片宽度与字体保证单行齐整；
   - 技能选人按钮行自适应 3~6 人。
4. `MainMenuController`：
   - 点击「开始新的牌局」弹出四格人数选择卡（3人保健暗室 / 4人深夜自习室 / 5人钟楼图书室 / 6人学生会档案厅），选定后异步加载对应场景；
   - 「继续上次牌局」按 `SaveManager.PeekSnapshotPlayerCount()` 跳转对应场景；
   - 「对局复盘档案」标注人数标签并按 `record.EffectivePlayerCount` 跳转对应场景；
   - 规则图鉴页补全 3/4/5/6 人官方牌库与调和阈值对照说明。

- [ ] **Step 3: 运行 Roslyn Runtime+Editor 编译检查并提交**

Run: Roslyn `csc.dll` 编译全部 Runtime 与 Editor 脚本
Expected: `RUNTIME_EXIT=0`, `EDITOR_EXIT=0`，零错误零警告。
Commit: `git commit -m "功能：泛化极坐标桌台布局、环绕镜头、人物与全套UI支持3至6人场景"`

---

### Task 7: 打造 3 人保健暗室 / 5 人钟楼图书室 / 6 人学生会档案厅三套新 3D 场景与构建工具

**Files:**
- Modify: `Assets/Game/Editor/SchoolhouseRoomBuilder.cs`
- Modify: `Assets/Game/Editor/ProjectSceneBuilder.cs`
- Modify: `Assets/Game/Editor/ReleaseBuildTool.cs`

- [ ] **Step 1: 在 `SchoolhouseRoomBuilder.cs` 实现通用多边形定制牌桌与 3 套全新主题房间生成器**

1. 新增 `SchoolhouseRoomTheme` 枚举（`Infirmary3P`, `Study4P`, `Library5P`, `CouncilHall6P`）与通用重载 `BuildRoomForTheme(SchoolhouseRoomTheme theme, bool includePreservationMat, bool holdCardsOnStart, bool includeSeatedStudents)`（保留原 `BuildRoom(...)` 签名默认委托 `Study4P`，4 人场景零改动）。
2. 新增程序化多边形牌桌生成器 `BuildPolygonalCardTable(...)`：
   - 生成实体胡桃木承重底板、下层收口线脚、正 `K` 边形实木围框（高出牌布 `4mm`）、嵌入式提花牌布、黄铜镶边与对称桌腿/中心立柱：
     - **3P 正圆药剂桌**：`K=36` 平滑圆框（外径 `1.08m`，牌布 `0.96m`，暗青绿提花），中心雕花柱 + `60°/180°/300°` 三爪实木底座；
     - **5P 正五边形图书桌**：`K=5`（外接 `1.48m`，内切 `1.20m`，深酒红提花），5 顶点车旋方锥桌腿 + 五辐底层拉撑；
     - **6P 正六边形议事桌**：`K=6`（外接 `1.62m`，内切 `1.40m`，炭墨提花），6 顶点车旋方锥桌腿 + 六辐底层拉撑。
3. 分别实现三套 360° 全向闭合房间硬装、灯光与主题家具陈设：
   - **3P 保健暗室**（`6.40m`）：冷青灰壁板、多组 `medical_box`、发光防腐药剂架、药剂柜、诊疗边桌、旧课桌、北窗南门、3 席实体木椅与 3 名 VRM 角色（`120°` 间隔，`R=1.44m`）；
   - **5P 钟楼图书阅览室**（`8.00m`）：暖木护墙与 6 座满排古籍高书架、复古落地座钟、多组黄铜烛台与中央琥珀吊灯、北窗南双开门、5 席实体木椅与 5 名 VRM 角色（`72°` 间隔，`R=1.62m`）；
   - **6P 学生会档案礼堂**（`8.80m`）：深蓝灰壁纸与 `5.20m` 暗红大地毯、四壁对称古典油画框、双哥特档案柜、环周书架与边桌、大型中央复古吊灯、北窗南双开门、6 席实体木椅与 6 名 VRM 角色（`60°` 间隔，`R=1.80m`）。

- [ ] **Step 2: 升级 `ProjectSceneBuilder.cs` 与 `ReleaseBuildTool.cs`**

1. `ProjectSceneBuilder.cs`：
   - 新增 `BuildTabletopSceneVariant(TMP_FontAsset font, AnimatorController camController, int seatCount)` 生成并保存 `TabletopScene_3P.unity`、`TabletopScene_5P.unity`、`TabletopScene_6P.unity`（每场景自动写入 `TableSlotLayout` / `TableAtmosphereController` 对应极坐标与镜头参数，以及 `N` 个对称 `DoubtZoneHitbox_Seat0..N-1`）。
   - `UpdateBuildSettings()` 注册全部 5 个场景（`MainMenuScene`、`TabletopScene`、`TabletopScene_3P`、`TabletopScene_5P`、`TabletopScene_6P`）。
   - 菜单更新为 `冰冷的她/1b. 快速重建全套多人数场景 (3/4/5/6人)`，自动升级检测同步检查 `TabletopScene_3P / 5P / 6P` 是否齐全。
   - 新增批处理 CLI 方法 `RebuildAllScenesFromCli()` 供离线生成全部 `.unity` 场景。
2. `ReleaseBuildTool.cs`：
   - 将全部 5 个场景纳入 Windows x64 测试版打包列表与打包前完整性校验。

- [ ] **Step 3: 运行 Roslyn 全量编译检查并提交**

Run: Roslyn `csc.dll` 编译全部 Runtime + Editor 脚本
Expected: `RUNTIME_EXIT=0`, `EDITOR_EXIT=0`，零错误零警告。
Commit: `git commit -m "功能：新增3人保健暗室、5人钟楼图书室与6人学生会档案厅三套3D场景生成器"`

---

### Task 8: 生成三套新 `.unity` 场景、全量回归验证与提交收尾

**Files:**
- Generate/Update: `Assets/Game/Scenes/TabletopScene_3P.unity`, `Assets/Game/Scenes/TabletopScene_5P.unity`, `Assets/Game/Scenes/TabletopScene_6P.unity`, `Assets/Game/Scenes/TabletopScene.unity`, `Assets/Game/Scenes/MainMenuScene.unity`, `ProjectSettings/EditorBuildSettings.asset`, 新增材质 `.mat` 与 `.meta`

- [ ] **Step 1: 全量运行 `CoreTestRunner` 与 Roslyn 编译校验**

Run: `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`
Expected: 所有既有 167 项 + 新增 3/5/6 人规则、AI 压测、复盘与联机测试全部 PASS（0 failed）。

- [ ] **Step 2: 生成全部新场景资产并验证场景结构**

通过独立临时工作树调用团结引擎 `-batchmode -quit -executeMethod ColdHer.Editor.ProjectSceneBuilder.RebuildAllScenesFromCli`（不打断当前已打开的编辑器），将生成的 `TabletopScene_3P.unity`、`TabletopScene_5P.unity`、`TabletopScene_6P.unity` 及新增材质与 `EditorBuildSettings.asset` 同步回主仓库并核验各场景节点完整性（`RoundApothecaryTable_3P`、`PentagonalLibraryTable_5P`、`HexagonalCouncilTable_6P`、对应数量 `Chair_Seat*` / `Student_Seat*` / `DoubtZoneHitbox_Seat*`）。

- [ ] **Step 3: 分批中文提交新场景、材质与配置资产并确认工作区干净**

Run: `git status --short` & `git log -8 --oneline`
Expected: 工作区干净、全部提交信息为中文、所有校验项通过。
