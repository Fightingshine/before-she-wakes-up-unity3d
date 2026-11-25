# 《冰冷的她醒来之前》3D 对局复盘系统设计规范

- **日期**：2026-11-25
- **适用范围**：单人对局、局域网联机对局（2~4 真人混合席位）、主菜单历史复盘档案
- **架构策略**：紧凑关键帧录制 + 独立 `TabletopReplayController` 3D 全知回放器

---

## 1. 功能目标与用户体验

1. **3D 牌桌全知回放**：复用 `TabletopScene` 现有 3D 木桌、卡面、9 名角色与悬停高清放大镜（含按住 `Tab` 俯视鸟瞰），支持单步前进/后退、自动播放/暂停、1x/2x 倍速切换与时间轴拖拽秒跳。
2. **默认上帝视角 + 任意席位视角切换**：
   - **上帝全知视角（默认）**：4 席手牌（含对面 3 席手牌正面朝向镜头展开）、中央调和区与全部怀疑区均以明牌呈现；高亮【犯人】卡面并在顶部实时显示【犯人】当前归属。
   - **任意席位视角**：一键切换至 4 名参与者中任意一人的视角，仅展示该席在当前帧合法已知的牌面与已知角标，其余暗牌保持牌背，步骤解说同步切换为无剧透公开文案。
3. **关键推理节点高亮**：在时间轴轨道与步骤栏自动标记【犯人】流转（红）、【优等生】秘密查凶（金）、【外星人】伪装回应（紫）、【感染者】回合初取牌（青）与终局揭晓（绿），点击标点即可直达该步。
4. **双入口与历史持久化**：
   - **结算界面「复盘本局」**：单人局与联机局结算弹窗均提供「复盘本局」入口，直接原地切换至复盘模式；联机回看期间不断开房间连接，退出回等待室，若房主提前开启下一局则自动退出复盘进入新局。
   - **主菜单「对局复盘」**：主菜单新增档案签入口，打开暗夜黑曜石黄铜风格「历史复盘档案」弹窗，自动保存并展示最近 **20 局**单人/联机对局记录（支持回看与单条删除）。

---

## 2. 核心数据模型与录制机制（`ColdHer.Core`）

全部数据结构保持纯 C#、`[Serializable]` 并兼容 Unity `JsonUtility`（仅使用数组与 `List<T>`，不使用 `Dictionary`）。

### 2.1 数据模型（`Assets/Game/Scripts/Core/MatchReplayModels.cs`）

```csharp
[Flags]
public enum ReplayHighlightFlags
{
    None = 0,
    PrisonerMoved = 1 << 0,
    TopStudentCheck = 1 << 1,
    AlienBluff = 1 << 2,
    InfectionTrigger = 1 << 3,
    EndgameReveal = 1 << 4
}
```

- **`MatchReplayRecord`**：
  - `int FormatVersion = 1`
  - `string ReplayId`（GUID `"N"`，用作文件名与去重标识）
  - `string RecordedAtUtc`（ISO-8601）
  - `bool IsLanMatch`、`string RoomName`
  - `int LocalViewerSeat`（单人恒为 `0`，联机为本机 `LocalSeat`，回放时该席自动置于屏幕正下方）
  - `int PreservationThreshold`、`int TotalTurns`
  - `ReplaySeatInfo[] Seats`（长度 4：`PlayerId`、`DisplayName`、`AvatarId`、`IsHuman`）
  - `EndgameResult Endgame`
  - `List<MatchReplayFrame> Frames`
- **`MatchReplayFrame`**：
  - `int FrameIndex`、`int TurnNumber`、`int ActiveSeat`
  - `GameEventType EventType`、`int ActorSeat`、`int TargetSeat`、`PlayActionType ActionType`
  - `int FocusCardId`、`int SecondaryCardId`
  - `string OmniscientSummary`（全知解说，直接点明暗牌与私密查验真实结果）
  - `string PublicSummary`（脱敏公开解说，切至非上帝视角且该席无权看到暗牌时使用）
  - `int HighlightFlags`（`ReplayHighlightFlags` 整型值）
  - `int PrisonerHolderSeat`（`-1` 表示不在任何手牌）、`CardZone PrisonerZone`
  - `ReplayCardSnapshot[] Cards`（24 张牌：`InstanceId`、`Type`、`Zone`、`OwnerSeat`、`SlotIndex`、`IsFaceUp`）
  - `ReplaySeatKnowledge[] SeatKnowledge`（长度 4：`int[] KnownCardIds`、`int[] TopStudentResponders`、`bool CanSeeCurrentStepSecret`）

### 2.2 关键帧录制器（`Assets/Game/Scripts/Core/MatchReplayRecorder.cs`）

- **精炼录帧事件集**：仅在改变牌面布局、私密知识或终局状态的事件处生成新帧：
  - `MatchStarted`（第 0 帧：初始发牌与先手）
  - `CardPlayed`（正面技能 / 投入调和 / 扣置怀疑）
  - `CardsSwapped`（班长 / 归宅部换牌）
  - `YoungLadyDrawn`、`YoungLadyReturned`（大小姐抽还）
  - `NewsPassed`（新闻部传牌）
  - `CardTransferred`（保健委员拾取 / 共犯转移怀疑）
  - `PrivatePeek`（图书委员 / 风纪委员秘密查验）
  - `TopStudentResolved`（优等生秘密查凶，精准标注真犯人与外星人伪装回应者）
  - `InfectionTriggered`（感染者回合初取回）
  - `SkillFizzled`（技能落空提示）
  - `MatchEnded`（终局全员摊牌与结算结果）
- 过滤 `TurnStarted`、`TurnCompleted`、`DialogueBubble`、`SkillAnnounced`、`TurnSkipped` 等纯过渡事件，单局精炼为约 **20~32 帧**。
- **犯人追踪**：每帧自动扫描 24 张牌记录 `PrisonerHolderSeat` 与 `PrisonerZone`；若本帧犯人的持有者或所在区域相对上一帧变化，自动附加 `ReplayHighlightFlags.PrisonerMoved`。
- **单人断点续局接力**：在 `MatchSnapshot` 中新增可选字段 `List<MatchReplayFrame> ReplayFrames`（旧存档反序列化为 `null` 时自动从恢复态开始录制，保持完全兼容）。`GameRulesEngine` 在 `StartNewMatch` 初始化录制器、在 `RestoreFromSnapshot` 续接已有帧列表，确保断点续局打完后产出完整复盘。

---

## 3. 持久化存储与联机终局下发

### 3.1 本地复盘存储（`Assets/Game/Scripts/Data/ReplayStorage.cs`）

- **物理隔离目录**：存放在 `Application.persistentDataPath/Replays/` 下，每局独立文件 `replay_<yyyyMMdd_HHmmss>_<id8>.json`，与 `cold_her_profile.json`、`cold_her_match_snapshot.json` 完全隔离。
- **容量裁剪**：每次保存新复盘后按 `RecordedAtUtc` 倒序扫描目录，超过 **20 局** 自动删除最旧文件。
- **索引与容错**：提供 `Save(MatchReplayRecord)`、`LoadIndex()`（返回轻量列表摘要）、`LoadById(string replayId)`、`Delete(string replayId)`；所有磁盘读写与反序列化均有 `try-catch` 与字段完整性校验（要求 `Frames.Count >= 2` 且 `Seats.Length == 4`），单个损坏文件自动跳过。
- **跨场景传递**：通过轻量静态会话 `ReplayLaunchContext` 携带待播的 `MatchReplayRecord` 与返回目标（`MainMenu` / `SoloTabletop` / `LanLobby`）。

### 3.2 联机终局下发（`LanMatchHost` + `LanRoomConnection.Round.cs`）

- **压缩编解码（`Assets/Game/Scripts/Core/MatchReplayCodec.cs`）**：提供纯 C# `EncodeCompressedBase64(MatchReplayRecord)` 与 `DecodeCompressedBase64(string)`（UTF-8 JSON + `GZipStream` + Base64），实测 30 帧录像压缩后约 **3~5 KB**，远低于 `LanWireCodec.MaxPayloadBytes`（~64 KB）。
- **零泄密时机**：`LanMatchHost` 全程仅在主机内存录制；仅在收到 `GameEventType.MatchEnded`（`_finished == true`）并完成本局状态更新后，触发 `event Action<MatchReplayRecord> ReplayReady`。
- **分发与落盘**：
  - `LanRoomConnection` 收到主机 `ReplayReady` 后，将本机份设 `LocalViewerSeat = 0` 保存至主机 `Replays/`，并通过 `LanAppMessage { Kind = "replay", Payload = compressed }` 发送给所有在线客机；
  - 客机在 `ReceiveClientRound` 收到 `"replay"` 后解码，覆写 `LocalViewerSeat = LocalSeat`，写入客机本地 `Replays/` 并暂存为 `CurrentRoundReplay`，通知结算弹窗点亮「复盘本局」按钮；
  - 房主中止或掉线的未结案对局不触发 `ReplayReady`，不生成残局录像。

---

## 4. 3D 回放表现与 UI 交互

### 4.1 独立 3D 回放控制器（`Assets/Game/Scripts/Presentation/TabletopReplayController.cs`）

- **启动与接管**：
  - **路径 1（主菜单进入）**：`MainMenuController` 写入 `ReplayLaunchContext` 并加载 `TabletopScene`。`TabletopDirector.Start()` 优先检测 `ReplayLaunchContext.HasPendingReplay`，若为真则挂载 `TabletopReplayController` 接管场景并禁用单人引擎与联机逻辑。
  - **路径 2（结算原地进入）**：单人（`TabletopDirector`）或联机（`LanTabletopSession`）结算弹窗点击「复盘本局」时，隐藏结算弹窗与常驻操作 HUD，原地启用 `TabletopReplayController` 接管当前牌桌视图与射线悬停；退出复盘时恢复结算弹窗（单人）或返回联机等待室（联机）。联机中若收到房主新的 `round-start`，自动退出复盘并进入新一局。
- **座位映射与角色落座**：按 `displaySeat = (logicalSeat - _record.LocalViewerSeat + 4) % 4` 映射，确保本机玩家始终位于下方（displaySeat 0），其余 3 席按 `Seats[logicalSeat].AvatarId` 复用 `MatchAvatarPresenter.ApplySeat` 落座。
- **视角渲染规则（`ReplayPerspective`: `-1 = 上帝全知`，`0..3 = 指定逻辑席位`）**：
  - **上帝全知视角（`-1`）**：
    - 全员手牌、中央调和区与全部怀疑区均以**正面朝上**展示；
    - 对面 3 席手牌由原本面向人物的扇形转为**桌前沿平铺/微仰正面朝向镜头**展开（复用 `TableSlotLayout` 专用复盘明牌槽位，确保正面清晰可读且不遮挡正面区与怀疑区）；
    - 【犯人】卡自动叠加暗红高亮边框，本步 `FocusCardId` 叠加暖金焦点边框。
  - **指定席位视角（`0..3`）**：
    - 仅显示该视角本人的手牌正面、公开正面牌与终局揭示帧的全场牌面；
    - 其余暗牌保持牌背，若该牌在 `SeatKnowledge[perspective].KnownCardIds` 中则显示「已知角标」；
    - 解说文案自动采用 `CanSeeCurrentStepSecret ? OmniscientSummary : PublicSummary`。
- **帧间过渡与悬停**：
  - 顺序前进（下一步 / 自动播放）时，24 张牌按位置差值平滑飞牌与翻牌，并触发对应出牌者 3D 手势与轻量化音效；
  - 后退、跳帧或拖拽进度条时，立即停止旧动画协程并迅速复位 24 张牌，杜绝动画残影；
  - 全程支持鼠标悬停任意卡牌在右侧放大镜查看详情（暗牌在非上帝且未知视角下仅显示牌背说明），支持按住 `Tab` 俯视鸟瞰牌桌。

### 4.2 暗夜雕金复盘控制栏与历史弹窗（`Assets/Game/Scripts/UI/`）

- **`ReplayHUDController.cs`**（复用 `UIStyleHelper` 的 `ui_obsidian_modal`、`ui_velvet_tray`、`ui_brass_pill`、`ui_chunky_btn`）：
  - **顶部栏**：
    - 左：`复盘模式 · 第 X / N 步（第 T 回合）`；
    - 中：视角切换胶囊组（`上帝视角` + 4 名玩家昵称/角色名，当前高亮金框）；
    - 右：【犯人】当前位置徽章（上帝视角实时显示；席位视角仅当该席已知时显示，否则显示`位置未知`）+ `退出复盘`按钮。
  - **底部悬浮播控面板**：
    - 上行：彩色关键事件徽标（如 `[犯人流转]` `[优等生查凶]` `[外星人伪装]`）+ 当前步解说正文；
    - 中行：时间轴滑块（`0 .. Frames.Count - 1`）+ 轨道上的彩色关键帧刻度点（点击刻度点直跳该帧）；
    - 下行：`|< 开局`、`◀ 上一步`、`▶ 播放 / ❚❚ 暂停`、`下一步 ▶`、`>| 终局`、`1x / 2x` 倍速切换。
  - **快捷键**：`Space` 播放/暂停、`LeftArrow / RightArrow` 单步、`1` 上帝视角、`2~5` 切换 4 席视角、`Esc` 退出复盘。
- **主菜单「历史复盘档案」弹窗（`MainMenuController.cs`）**：
  - 左侧档案签列表新增「对局复盘档案」（微调签距保持整洁不溢出）；
  - 弹窗采用黑曜石黄铜框 + 顶部生图书法艺术字/雕金标题 + 下凹绒布滚动列表，每条记录显示：时间、模式标签（`单人` / `联机 · 房名`）、四席阵容、胜负结论徽章（`胜` / `败`）、总回合数，配「进入复盘」与「删除」按钮；空列表时显示引导提示。
- **结算弹窗扩展（`EndgameOverlayController.cs`）**：
  - 底部按钮行增加「复盘本局」按钮（暗金配色），接收可选 `Action onReplayClicked` 回调，未提供录像时自动隐藏，保持原单人/联机结算布局零破坏。

---

## 5. 测试与验收计划

1. **核心自动化测试（`Tools/CoreTestRunner/ReplayTests.cs`）**：
   - 完整 24 张对局录制：验证首帧到终局帧连续、每帧 24 张牌无丢无重、`PrisonerMoved` / `TopStudentCheck` / `AlienBluff` / `InfectionTrigger` / `EndgameReveal` 标记精准；
   - 视角知识隔离：验证各席 `KnownCardIds` 与 `PlayerKnowledgeTracker` 一致，`PublicSummary` 不泄露暗牌类型；
   - 断点续局接力：保存 `MatchSnapshot`、恢复并打完终局，验证录制帧衔接完整；
   - 联机终局录像：验证 `LanMatchHost` 局中不触发 `ReplayReady`、仅在终局后触发，且 GZip+Base64 体积远小于 `LanWireCodec.MaxPayloadBytes`、往返解码完全一致；
   - 存储管理：验证 20 局上限裁剪、损坏 JSON 容错跳过与单条删除。
2. **全量回归与编译**：
   - `CoreTestRunner` 原有 146 项 + 新增复盘测试 100% 通过；
   - Runtime + Editor 全量 Roslyn 编译 0 报错、0 警告。
