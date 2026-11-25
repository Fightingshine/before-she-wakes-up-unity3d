# 《冰冷的她醒来之前》3D 对局复盘系统实施计划

> **执行方式：** 可采用 `subagent-driven-development`（推荐）或 `executing-plans` 按任务顺序推进；每项核心逻辑遵循先写失败用例、实现、验证通过、中文提交的节奏。

**目标：** 为单人与局域网联机对局落地完整的 3D 牌桌全知复盘系统（支持默认上帝视角 / 4 席位视角切换、上一步 / 下一步 / 自动播放 / 倍速 / 带关键节点标点的时间轴、单人断点续局录帧接力、联机终局 GZip 压缩下发与最近 20 局本地持久化回看）。

**架构：** 在纯 C# `ColdHer.Core` 层新增紧凑关键帧模型 `MatchReplayRecord` / `MatchReplayFrame`、事件驱动录制器 `MatchReplayRecorder` 与 GZip 压缩编解码 `MatchReplayCodec`；由 `GameRulesEngine` 按需启用录制（AI 推演默认关闭，零性能开销）。表现层新增独立 `TabletopReplayController` 与暗夜雕金 `ReplayHUDController` 接管 `TabletopScene`，复用 3D 牌桌、卡面、9 名角色与悬停放大镜；存储层使用独立目录 `Replays/`，与单人断点存档和战绩完全隔离。

**技术栈：** Unity / 团结引擎 `2022.3.61t14`、C# 9、`System.IO.Compression.GZipStream`、`TMPro`、`Tools/CoreTestRunner`（`.NET 9`）。

---

## 文件与模块划分

| 文件 | 变更 | 职责 |
| :--- | :--- | :--- |
| `Assets/Game/Scripts/Core/MatchReplayModels.cs` | 新建 | 复盘记录、关键帧、卡牌快照、视角知识快照与高亮标志位（`JsonUtility` 兼容纯 C#） |
| `Assets/Game/Scripts/Core/MatchReplayRecorder.cs` | 新建 | 监听规则事件生成精炼关键帧、全知/公开双文案、犯人追踪与视角知识投影 |
| `Assets/Game/Scripts/Core/MatchReplayCodec.cs` | 新建 | 纯 C# JSON 序列化（供 CoreTestRunner 与 GZip 联机传输）与 `GZip + Base64` 编解码 |
| `Assets/Game/Scripts/Core/MatchSnapshot.cs` | 修改 | 新增可选 `List<MatchReplayFrame> ReplayFrames` 字段，保障单人断点续局录帧无缝接力 |
| `Assets/Game/Scripts/Core/GameRulesEngine.cs` | 修改 | 暴露按需录制开关 `EnableReplayRecording` 与 `CaptureReplayRecord()`，在 `EmitEvent` 自动录帧 |
| `Assets/Game/Scripts/Lan/LanMatchHost.cs` | 修改 | 主机内存开启录制，仅在 `MatchEnded` 后触发 `event Action<MatchReplayRecord> ReplayReady` |
| `Assets/Game/Scripts/Data/ReplayStorage.cs` | 新建 | `Replays/` 独立目录读写、最近 20 局裁剪、单条删除、损坏容错与跨场景启动上下文 `ReplayLaunchContext` |
| `Assets/Game/Scripts/Presentation/LanRoomConnection.Round.cs` | 修改 | 房主终局压缩下发 `"replay"` 消息、客机接收落盘并保存 `CurrentRoundReplay` |
| `Assets/Game/Scripts/Presentation/TableSlotLayout.cs` | 修改 | 新增复盘上帝视角对面 3 席明牌平铺布局 `GetReplayOpenHandTransform` |
| `Assets/Game/Scripts/Presentation/CardView.cs` | 修改 | 支持复盘焦点金边与犯人红边高亮状态（`SetReplayHighlight`） |
| `Assets/Game/Scripts/UI/ReplayHUDController.cs` | 新建 | 暗夜黑曜石黄铜风复盘顶部栏（视角切换 + 犯人追踪）与底部悬浮播控栏（时间轴 + 关键帧彩色标点 + 快捷键） |
| `Assets/Game/Scripts/Presentation/TabletopReplayController.cs` | 新建 | 独立 3D 复盘总控（主菜单进入 & 结算原地切入双路径、帧间飞牌/手势动画、视角渲染、悬停检视） |
| `Assets/Game/Scripts/UI/EndgameOverlayController.cs` | 修改 | 底部新增「复盘本局」按钮与可选回调 |
| `Assets/Game/Scripts/Presentation/TabletopDirector.cs` | 修改 | 单人局开启录制、终局自动存盘、结算弹窗接入原地「复盘本局」，启动时检测主菜单复盘入口 |
| `Assets/Game/Scripts/Presentation/LanTabletopSession.cs` | 修改 | 联机结算弹窗接入原地「复盘本局」，收到新局 `round-start` 自动退出复盘 |
| `Assets/Game/Scripts/UI/MainMenuController.cs` | 修改 | 左侧新增「对局复盘档案」签按钮与暗夜风历史 20 局滚动列表弹窗 |
| `Tools/CoreTestRunner/ReplayTests.cs` | 新建 | 复盘录制、视角隔离、断点续局、联机终局压缩与 20 局裁剪容错测试 |
| `Tools/CoreTestRunner/Program.cs` | 修改 | 注册 `ReplayTests` 全部用例 |

---

### Task 1：复盘核心数据模型、关键帧录制器与断点续局接力

**Files:**
- Create: `Assets/Game/Scripts/Core/MatchReplayModels.cs`
- Create: `Assets/Game/Scripts/Core/MatchReplayRecorder.cs`
- Modify: `Assets/Game/Scripts/Core/MatchSnapshot.cs`
- Modify: `Assets/Game/Scripts/Core/GameRulesEngine.cs`
- Test: `Tools/CoreTestRunner/ReplayTests.cs`、`Tools/CoreTestRunner/Program.cs`

- [ ] **Step 1：先在 `Tools/CoreTestRunner/ReplayTests.cs` 编写录制、视角隔离与断点续局失败测试**

在 `ReplayTests.cs` 中编写 3 个用例并在 `Program.cs` 注册：
1. `Replay_FullSoloMatchCaptures24CardsAndHighlights`：固定种子运行一局 24 张全 AI 对局（开启 `engine.EnableReplayRecording()`），断言 `Frames.Count >= 10`、每帧 `Cards.Length == 24` 且 24 张 `InstanceId` 唯一、首帧为 `MatchStarted`、末帧为 `MatchEnded` 且带 `ReplayHighlightFlags.EndgameReveal`、任一犯人持有者变动帧自动带 `ReplayHighlightFlags.PrisonerMoved`。
2. `Replay_PerspectiveKnowledgeIsolatesSecretsAndSummaries`：固定局面下验证 `CardPlayed` 扣入调和区/怀疑区帧中，`OmniscientSummary` 包含实际牌名而 `PublicSummary` 不包含该暗牌名；`SeatKnowledge[viewer].KnownCardIds` 与 `PlayerKnowledgeTracker.TryGetLocatedKnownType` 一致，不泄露他人未见暗牌。
3. `Replay_SnapshotRoundTripPreservesRecordedFrames`：对局进行若干回合后调用 `engine.CreateSnapshot()`，恢复到新 `GameRulesEngine` 继续打完终局，断言最终录像帧序号从 `0` 连续递增至终局且无断层。

- [ ] **Step 2：运行定向测试确认红灯（类型尚未定义）**

Run:
```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- Replay_FullSoloMatchCaptures24CardsAndHighlights
```
Expected: 编译失败（找不到 `MatchReplayRecord` / `EnableReplayRecording`）。

- [ ] **Step 3：实现 `MatchReplayModels.cs` 与 `MatchReplayRecorder.cs`**

核心契约：
- `ReplayHighlightFlags`（`None=0, PrisonerMoved=1, TopStudentCheck=2, AlienBluff=4, InfectionTrigger=8, EndgameReveal=16`）。
- `MatchReplayRecord` / `MatchReplayFrame` / `ReplaySeatInfo` / `ReplayCardSnapshot` / `ReplaySeatKnowledge` 全量 `[Serializable]` 字段，均提供 `Clone()` 避免外部共享引用。
- `MatchReplayRecorder`：
  - `ShouldRecord(GameEventType)` 仅记录 `MatchStarted`, `CardPlayed`, `CardsSwapped`, `YoungLadyDrawn`, `YoungLadyReturned`, `NewsPassed`, `CardTransferred`, `PrivatePeek`, `TopStudentResolved`, `InfectionTriggered`, `SkillFizzled`, `MatchEnded`；
  - `Record(GameEvent evt, GameState state, PlayerKnowledgeTracker knowledge)`：
    - 扫描全部 24 张牌（4 席 Hand/FaceUp/Doubt + PreservationZone）写入 `Cards`（按 `Zone/OwnerSeat/SlotIndex` 精确记录），同步定位 `PrisonerHolderSeat` 与 `PrisonerZone`；
    - 对比上一帧犯人位置变化自动置 `PrisonerMoved`；
    - `TopStudentResolved` 时读取 `evt.IntPayload` 中每位回应者，检查其手牌持 `Prisoner` 或 `Alien` 分别生成全知说明并标记 `TopStudentCheck` / `AlienBluff`；
    - 生成 `OmniscientSummary` 与 `PublicSummary`（脱敏不暴露暗牌名称），并为 4 席各导出 `KnownCardIds`、`TopStudentResponders` 与 `CanSeeCurrentStepSecret`；
  - `ExportFrames()` / `ImportFrames(List<MatchReplayFrame>)` 支撑 `MatchSnapshot` 接力；
  - `BuildRecord(GameState state, EndgameResult endgame, bool isLanMatch, string roomName, int localViewerSeat)` 生成完整 `MatchReplayRecord`。

- [ ] **Step 4：接入 `MatchSnapshot.cs` 与 `GameRulesEngine.cs`**

- `MatchSnapshot` 新增 `public List<MatchReplayFrame> ReplayFrames = new List<MatchReplayFrame>();`，`Capture(...)` 增加可选参数 `List<MatchReplayFrame> replayFrames = null`（深拷贝，向后兼容旧调用）。
- `GameRulesEngine` 新增：
  - `public bool IsReplayRecordingEnabled { get; private set; }`
  - `public MatchReplayRecorder ReplayRecorder { get; private set; }`
  - `public void EnableReplayRecording(bool enabled = true)`
  - `public MatchReplayRecord BuildReplayRecord(bool isLanMatch = false, string roomName = "", int localViewerSeat = 0)`
  - `StartNewMatch` 中若已启用录制则重置 `ReplayRecorder`；`RestoreFromSnapshot` 中若 `snapshot.ReplayFrames != null && snapshot.ReplayFrames.Count > 0` 则自动导入已有帧；`CreateSnapshot()` 传入 `ReplayRecorder?.ExportFrames()`；`EmitEvent` 开头（`OnGameEvent?.Invoke(evt)` 之前）调用 `ReplayRecorder?.Record(evt, State, Knowledge)`。
  - 注意：`AIOutcomeSearch` 模拟引擎不调用 `EnableReplayRecording()`，保持零开销。

- [ ] **Step 5：运行测试确认全绿并提交**

Run:
```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- Replay_FullSoloMatchCaptures24CardsAndHighlights Replay_PerspectiveKnowledgeIsolatesSecretsAndSummaries Replay_SnapshotRoundTripPreservesRecordedFrames
```
Expected: `3/3 passed, 0 failed`。

```powershell
git add Assets/Game/Scripts/Core/MatchReplayModels.cs Assets/Game/Scripts/Core/MatchReplayRecorder.cs Assets/Game/Scripts/Core/MatchSnapshot.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Tools/CoreTestRunner/ReplayTests.cs Tools/CoreTestRunner/Program.cs
git commit -m "功能：实现复盘核心关键帧模型、录制器与断点续局接力"
```

---

### Task 2：压缩编解码、独立复盘存储与联机终局下发

**Files:**
- Create: `Assets/Game/Scripts/Core/MatchReplayCodec.cs`
- Create: `Assets/Game/Scripts/Data/ReplayStorage.cs`
- Modify: `Assets/Game/Scripts/Lan/LanMatchHost.cs`
- Modify: `Assets/Game/Scripts/Presentation/LanRoomConnection.Round.cs`
- Test: `Tools/CoreTestRunner/ReplayTests.cs`、`Tools/CoreTestRunner/Program.cs`

- [ ] **Step 1：先在 `ReplayTests.cs` 新增压缩、存储与联机终局录像测试**

新增 3 个用例并注册到 `Program.cs`：
1. `Replay_CodecRoundTripAndFitsLanFrameLimit`：编码完整 24 张对局复盘，断言 `Encoding.UTF8.GetByteCount(encoded) < LanWireCodec.MaxPayloadBytes / 2`（实测 < 8KB），解码后逐帧 `Cards`、`HighlightFlags`、`OmniscientSummary`、`PublicSummary`、`Endgame` 完全一致。
2. `Replay_LanHostOnlyEmitsReplayAfterMatchEnded`：运行 `LanMatchHost` 2 真人 + 2 AI 整局，断言整个对局进行期间 `ReplayReady` 未触发，仅在 `MatchEnded` 后触发恰好 1 次，且包含 4 席真实阵容与全部帧；另测房主中途 `Cancel()` 时不触发 `ReplayReady`。
3. `Replay_StoreTrimsTo20AndSkipsCorruptJson`：在临时目录写入 23 条复盘 + 1 个损坏 JSON 文件，验证保留最新 20 条、按时间倒序加载、损坏文件被安全忽略、按 `ReplayId` 删除生效。

- [ ] **Step 2：运行定向测试确认红灯**

Run:
```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- Replay_CodecRoundTripAndFitsLanFrameLimit Replay_LanHostOnlyEmitsReplayAfterMatchEnded Replay_StoreTrimsTo20AndSkipsCorruptJson
```
Expected: 编译失败。

- [ ] **Step 3：实现 `MatchReplayCodec.cs`（含纯 C# 二进制紧凑编码 + GZip + Base64 与目录存储助手 `ReplayDiskStore`）**

说明：
- 为了让 `MatchReplayCodec` 同时在 Unity `.NET Standard 2.1` 与 `CoreTestRunner` `.NET 9` 下零外部依赖高速工作，采用明确版本号的 `BinaryWriter`/`BinaryReader` + `GZipStream` + Base64（比 JSON 更小、更快、无任何反射或 `JsonUtility` 跨运行时差异），体积可压缩至 **2~4 KB**！
- 同时在 `MatchReplayCodec.cs` 中提供纯 C# `ReplayDiskStore`（封装 `Save` / `LoadIndex` / `LoadById` / `Delete` / 20 局裁剪，基于压缩二进制 `.chrep` 或可读摘要头 + 压缩体，或由 `ReplayStorage` 传入目录 `Application.persistentDataPath/Replays`），这样文件读写与 20 局裁剪逻辑 100% 进 `CoreTestRunner` 直接实测！

- [ ] **Step 4：接入 `LanMatchHost.cs`、`ReplayStorage.cs` 与 `LanRoomConnection.Round.cs`**

- `LanMatchHost`：构造函数内调用 `_engine.EnableReplayRecording(true)`；新增 `public event Action<MatchReplayRecord> ReplayReady;`；在 `OnGameEvent` 中 `if (_finished)` 时构建 `MatchReplayRecord`（`isLanMatch: true`, `localViewerSeat: 0`）并触发 `ReplayReady?.Invoke(record)`。
- `ReplayStorage`（`Assets/Game/Scripts/Data/ReplayStorage.cs`）：封装默认目录 `Path.Combine(Application.persistentDataPath, "Replays")`，并定义轻量静态 `ReplayLaunchContext`（`PendingRecord`、`ReturnTarget`、`Clear()`）。
- `LanRoomConnection.Round.cs`：
  - 新增 `public MatchReplayRecord CurrentRoundReplay { get; private set; }` 与 `public event Action ReplayAvailable;`；
  - 房主订阅 `_hostMatch.ReplayReady`：补填 `RoomName = Lobby?.Name`，设 `LocalViewerSeat = 0` 保存至 `ReplayStorage`，存 `CurrentRoundReplay`，并通过 `LanAppMessage { Kind = "replay", Payload = MatchReplayCodec.EncodeBase64(record) }` 下发给所有在线客机；
  - 客机在 `ReceiveClientRound` 处理 `message.Kind == "replay"`：解码，校验非空，设 `record.LocalViewerSeat = LocalSeat`，保存至本机 `ReplayStorage`，赋值 `CurrentRoundReplay` 并触发 `ReplayAvailable?.Invoke()`；
  - `ResetRoundState()` 清理 `CurrentRoundReplay = null`。

- [ ] **Step 5：运行全量 `CoreTestRunner` 确认 152/152 通过并提交**

Run:
```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release
```
Expected: `152/152 passed, 0 failed`。

```powershell
git add Assets/Game/Scripts/Core/MatchReplayCodec.cs Assets/Game/Scripts/Data/ReplayStorage.cs Assets/Game/Scripts/Lan/LanMatchHost.cs Assets/Game/Scripts/Presentation/LanRoomConnection.Round.cs Tools/CoreTestRunner/ReplayTests.cs Tools/CoreTestRunner/Program.cs
git commit -m "功能：实现复盘GZip编解码、20局本地隔离存储与联机终局下发"
```

---

### Task 3：3D 牌桌复盘布局、卡牌高亮、独立回放控制器与暗夜播控 UI

**Files:**
- Modify: `Assets/Game/Scripts/Presentation/TableSlotLayout.cs`
- Modify: `Assets/Game/Scripts/Presentation/CardView.cs`
- Create: `Assets/Game/Scripts/UI/ReplayHUDController.cs`
- Create: `Assets/Game/Scripts/Presentation/TabletopReplayController.cs`

- [ ] **Step 1：扩展 `TableSlotLayout.cs` 与 `CardView.cs`**

- `TableSlotLayout` 新增 `GetReplayOpenHandTransform(int displaySeat, int idx, int count, out Vector3 pos, out Quaternion rot)`：
  - `displaySeat == 0`：沿用人类手牌清晰近景扇面；
  - `displaySeat == 1 / 2 / 3`：在各自桌沿内侧以微仰 `22°` 正面朝向镜头整齐排开（自适应间距，6 张手牌总宽/深收束在 `0.62m` 内，与 `FaceUp`、`Doubt` 区严格错开零重叠），让上帝视角下 4 家手牌清晰可读。
- `CardView` 新增 `SetReplayHighlight(bool isFocusCard, bool isPrisonerHighlight)`：
  - 当处于复盘高亮时，犯人显示暗红轮廓框、焦点牌显示暖金轮廓框（悬停时仍正常叠加悬停高亮），且离开复盘或切换视角时一键复位。

- [ ] **Step 2：实现暗夜雕金复盘控制栏 `ReplayHUDController.cs`**

复用 `UIStyleHelper` 构建两块不遮挡牌桌的紧凑控制区：
- **顶部条**：左侧步数/回合胶囊 + 中间 5 个视角切换胶囊（`上帝视角` + 4 席名称，选中态暗金亮边）+ 右侧「犯人实时位置徽章」与「退出复盘」按钮；
- **底部悬浮播控条**：
  - 上行：彩色关键事件标签（红=犯人流转、金=优等生查凶、紫=外星人伪装、青=感染者触发、绿=终局揭晓）+ 解说文本；
  - 中行：`Slider` 时间轴（`wholeNumbers = true`, `0 .. Frames.Count - 1`）+ 轨道上方动态生成的关键帧彩色圆形刻度按钮（点击直接跳转该帧）；
  - 下行：`|< 开局`、`◀ 上一步`、`▶ 播放 / ❚❚ 暂停`、`下一步 ▶`、`>| 终局`、`1x / 2x` 倍速按钮；
- 内置快捷键响应：`Space`（播放/暂停）、`LeftArrow`/`RightArrow`（单步）、`Alpha1..Alpha5`（切视角）、`Escape`（退出复盘）。

- [ ] **Step 3：实现独立 3D 回放控制器 `TabletopReplayController.cs`**

核心职责：
- 提供 `BeginReplay(MatchReplayRecord record, ReplaySessionBindings bindings, Action onExit)` 与 `ExitReplay()`，同时支持**主菜单加载场景进入**和**结算弹窗原地切入**两种模式：
  - 初始化时隐藏并暂停单人/联机 HUD（退出时精准恢复）；
  - 按 `displaySeat = (logicalSeat - _record.LocalViewerSeat + 4) % 4` 落座 3 位对手的 3D 角色模型（`MatchAvatarPresenter.ApplySeat`）；
  - 生成或复用 24 张 `CardView` 实例，绑定 `TableRaycastController.OnCardHovered` 联动右侧放大镜（非上帝视角下未知暗牌仅显示牌背与所在区域说明）；
  - 每次 `GoToFrame(int index, bool animate)`：
    - 计算目标帧 24 张牌的位置、旋转、正反面、已知角标与犯人/焦点高亮；
    - `animate == true`（顺序下一步或自动播放）时平滑飞牌/翻牌并触发出牌者 3D 出牌手势（`SeatedStudentController.TriggerPlayCardGesture`）与轻量化音效；
    - `animate == false`（后退/跳帧/拖拽滑块/切视角）时立刻停止全部飞牌协程并秒级贴合目标态，零残留；
  - 自动播放协程按 `1.45s / speedMultiplier` 节拍推进，播到末帧自动暂停。

- [ ] **Step 4：运行 Roslyn 编译检查验证零报错零警告并提交**

Run:
```powershell
dotnet 'C:\Program Files\dotnet\sdk\9.0.203\Roslyn\bincore\csc.dll' /noconfig "@..."
```
Expected: `EXIT=0`（0 报错 0 警告）。

```powershell
git add Assets/Game/Scripts/Presentation/TableSlotLayout.cs Assets/Game/Scripts/Presentation/CardView.cs Assets/Game/Scripts/UI/ReplayHUDController.cs Assets/Game/Scripts/Presentation/TabletopReplayController.cs
git commit -m "功能：实现3D牌桌复盘回放控制器与暗夜雕金播控UI"
```

---

### Task 4：接入结算弹窗、单人/联机牌桌与主菜单历史复盘档案

**Files:**
- Modify: `Assets/Game/Scripts/UI/EndgameOverlayController.cs`
- Modify: `Assets/Game/Scripts/Presentation/TabletopDirector.cs`
- Modify: `Assets/Game/Scripts/Presentation/LanTabletopSession.cs`
- Modify: `Assets/Game/Scripts/UI/MainMenuController.cs`

- [ ] **Step 1：扩展 `EndgameOverlayController.cs`**

- 在 `ButtonsRow` 新增暗金色「复盘本局」按钮（`_reviewButton`，默认 `190×52`，其余按钮自适应紧凑排版不超出窗口）；
- `Show(...)` 增加可选参数 `Action onReviewClicked = null`，并新增 `SetReviewAction(Action onReviewClicked)`（便于联机客机在收到终局 `replay` 包的瞬间异步点亮「复盘本局」按钮）。

- [ ] **Step 2：接入单人牌桌 `TabletopDirector.cs`**

- `Start()` 最前检测 `ReplayLaunchContext.HasPendingReplay`：若为真，消费待播录像、禁用单人规则与输入订阅，直接挂载 `TabletopReplayController` 启动 3D 复盘（退出时平滑返回 `MainMenuScene`）；
- 正常单人局启动时调用 `Engine.EnableReplayRecording(true)`；
- 在 `MatchEnded` 结算前调用 `Engine.BuildReplayRecord(isLanMatch: false)` 生成本局复盘并自动 `ReplayStorage.Save(record)`，缓存为 `_lastCompletedReplay`；
- `endgameOverlay.Show(...)` 传入 `onReviewClicked: OpenInPlaceReplay`：点击后隐藏结算弹窗与单人操作栏，原地启动 `TabletopReplayController` 复盘；点击「退出复盘」时销毁复盘 UI、恢复原终局牌面与结算弹窗。

- [ ] **Step 3：接入联机牌桌 `LanTabletopSession.cs`**

- 监听 `_session.ReplayAvailable`：当终局录像到达且结算弹窗可见时，立即调用 `_ending.SetReviewAction(OpenLanReplay)` 点亮「复盘本局」；
- `OpenLanReplay()` 原地启动 `TabletopReplayController`（隐藏联机按钮栏与结算弹窗，不关闭房间连接）；退出复盘时恢复结算弹窗（可继续点「返回房间」）；若房主此时开始新一局，收到场景切换自动清理复盘。

- [ ] **Step 4：接入主菜单 `MainMenuController.cs`**

- 左侧档案签列表新增「对局复盘档案」（微调 `tagStepY` 为 `62f` 与签高 `54f`，7 枚签整齐错落不越底边）；
- 构建暗夜黑曜石黄铜风 `BuildReplayArchiveModal()` 弹窗：
  - 顶部雕金标题「圣莉莉旧校舍 · 对局复盘档案（保留最近 20 局）」+ 分割线；
  - 中央下凹深绒布 `ScrollRect` 滚动列表，每条显示时间、模式徽标（`单人` / `联机`）、四席阵容、胜负徽章、总回合数、「进入复盘」按钮与「删除」按钮；
  - 点击「进入复盘」后加载对应 `MatchReplayRecord` 写入 `ReplayLaunchContext` 并通过 `SceneTransitionOverlay` 平滑进入 `TabletopScene`；
  - 点击「销毁本地档案」时保留或按需联动清理（保持只清战绩与断点存档，不误删用户珍藏复盘，历史弹窗内可单独删除）。

- [ ] **Step 5：全量编译与回归验证并提交**

1. 执行 Runtime + Editor 双 Roslyn 编译检查（`EXIT=0`，0 报错 0 警告）；
2. 执行全量 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`，确认 **152/152 全部通过，0 失败**；
3. 检查 `git diff --cached --check` 并中文提交。

```powershell
git add Assets/Game/Scripts/UI/EndgameOverlayController.cs Assets/Game/Scripts/Presentation/TabletopDirector.cs Assets/Game/Scripts/Presentation/LanTabletopSession.cs Assets/Game/Scripts/UI/MainMenuController.cs
git commit -m "功能：接通单人/联机结算原地复盘与主菜单20局历史复盘档案"
```
