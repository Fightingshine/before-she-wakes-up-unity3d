# 《冰冷的她醒来之前》3 / 4 / 5 / 6 人新场景与官方规则扩展 — 设计规范文档

- **日期**：2026-11-25
- **目标工程**：`e:\unity\project\coursexam`（团结引擎 `1.6.13` / Unity `2022.3.61t14`，Built-in Render Pipeline）
- **基线提交**：`c98f7ef`（`v0.1.0-beta.1`，4 人局 + 360° 四面实景 + 局域网联机 + 3D 复盘）

---

## 1. 目标与范围

将游戏从固定 4 人局扩展为完整支持 **3 人 / 4 人 / 5 人 / 6 人** 的官方多人数版本，在**单人模式、局域网联机与 3D 复盘**全链路打通，并为 3 人、5 人、6 人分别打造独立主题的 360° 旧校舍 3D 场景与专属对称几何牌桌：

1. **官方多人数规则内核**：基于实体盒装 25 张牌库，按人数自动装配牌组、发牌张数与调和达标点数；全套规则引擎、胜负裁定、记牌追踪与推理 AI 原生按动态席位数 `SeatCount ∈ {3, 4, 5, 6}` 运行。
2. **三套全新独立 3D 场景**：保留现有 4 人 `TabletopScene.unity` 零改动，新增 `TabletopScene_3P.unity`（保健暗室 · 正圆药剂桌）、`TabletopScene_5P.unity`（钟楼图书阅览室 · 正五边形桌）与 `TabletopScene_6P.unity`（学生会档案礼堂 · 正六边形大桌），统一接入通用 `N` 席极坐标牌区与环绕镜头。
3. **全模式打通与向后兼容**：主菜单选人数开局、局域网建房选 3~6 人容量、3D 复盘按局人数自动进入对应场景；既有 4 人存档、历史 4 人复盘录像与 167 项核心回归测试保持 100% 兼容。

---

## 2. 官方 3 / 4 / 5 / 6 人规则预设（`MatchRulePreset`）

### 2.1 盒装 25 张全牌库基数

在现有 4 人 24 张牌库基础上补齐实体盒装第 3 张「图书委员」，全盒共 25 张（净总分 24 点，正分总和 25 点）：

| 卡牌 (`CardType`) | 中文名 | 点数 | 25 张全盒份数 | 3 人局 (18 张) | 4 人局 (24 张) | 5 人局 (25 张) | 6 人局 (24 张) |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| `President` | 学生会长 | 3 | 1 | 1 | 1 | 1 | 1 |
| `Monitor` | 班长 | 2 | 2 | 2 | 2 | 2 | 2 |
| `TopStudent` | 优等生 | 2 | 2 | **1** | 2 | 2 | 2 |
| `YoungLady` | 大小姐 | 1 | 3 | **2** | 3 | 3 | 3 |
| `News` | 新闻部 | 1 | 3 | **2** | 3 | 3 | 3 |
| `Book` | 图书委员 | 1 | 3 | **2** | **2** | **3** | **2** |
| `Discipline` | 风纪委员 | 1 | 3 | **2** | 3 | 3 | 3 |
| `HealthCare` | 保健委员 | 1 | 2 | 2 | 2 | 2 | 2 |
| `HomeGoer` | 归宅部 | 0 | 2 | **1** | 2 | 2 | 2 |
| `Prisoner` | 犯人 | 0 | 1 | 1 | 1 | 1 | 1 |
| `Accomplice` | 共犯 | 0 | 1 | **0** | 1 | 1 | 1 |
| `InfectedPerson` | 感染者 | 0 | 1 | 1 | 1 | 1 | 1 |
| `Alien` | 外星人 | -1 | 1 | 1 | 1 | 1 | 1 |
| **合计** | — | — | **25** | **18** | **24** | **25** | **24** |

### 2.2 分人数核心参数表

| 人数 (`PlayerCount`) | 场景名 (`SceneName`) | 主题场景名称 | 初始手牌 / 人 | 单局总行动步数 | 默认调和目标点数 | 最大回合保护 |
| :---: | :--- | :--- | :---: | :---: | :---: | :---: |
| **3** | `TabletopScene_3P` | 旧校舍保健暗室 | 6 张 | 15 步 | **6 点** | 60 |
| **4** | `TabletopScene` | 深夜自习室 | 6 张 | 20 步 | **8 点** | 60 |
| **5** | `TabletopScene_5P` | 钟楼图书阅览室 | 5 张 | 20 步 | **8 点** | 75 |
| **6** | `TabletopScene_6P` | 学生会档案礼堂 | 4 张 | 18 步 | **7 点** | 90 |

### 2.3 规则边界校验
- **先手与轮转**：持有 `President` 者先手，按 `(current + 1) % seatCount` 顺时针轮转，手牌为 1 张时自动锁定底牌并跳过回合；全部 `seatCount` 人手牌均为 1 张时立即终局。
- **新闻部传牌**：所有手牌 `>= 2` 张的未锁定玩家各自选择 1 张手牌，同时背面传给顺时针方向下一位未锁定玩家（跨过已锁定席位）；不足 2 名未锁定玩家时跳过。
- **3 人局无共犯**：因移出 `Accomplice`（0 张），优先 3 档由未被监禁的 `Prisoner` 独胜；其余 12 种卡牌技能按统一公式运转。
- **监禁判定**：计算 `0..seatCount-1` 每席怀疑牌总和（`< 0` 按 `0` 计），局部最高者（含并列最高）一并监禁；仅当全员 `seatCount` 席怀疑值全部相等时无人被监禁。
- **配置可调**：`GameConfigSO` 保留既有 4 人 `PreservationThreshold = 8`，新增 `PreservationThreshold3P = 6`、`PreservationThreshold5P = 8`、`PreservationThreshold6P = 7` 以及 `GetPreservationThreshold(int playerCount)` 辅助查询。

---

## 3. 核心内核与 AI 多人数架构（`ColdHer.Core`）

### 3.1 动态席位数模型
- `GameState`：
  - 保留 `public const int DefaultPlayerCount = 4;`、`public const int MinPlayerCount = 3;`、`public const int MaxPlayerCount = 6;`。
  - 将原静态常量 `PlayerCount` 改为按场景与状态驱动的动态席位：新增 `public int SeatCount => Players != null && Players.Length > 0 ? Players.Length : DefaultPlayerCount;` 与可序列化字段 `public int ConfiguredPlayerCount = DefaultPlayerCount;`（旧快照 JSON 该字段为 `0` 时自动归一化为 `4`）。
  - `GameState.CreateEmpty(int preservationThreshold, int maxTurnLimit, int playerCount = DefaultPlayerCount)` 按 `playerCount` 构造 `Players` 数组与默认名称/性格。
- 新增静态预设中心 `MatchRulePreset`（位于 `Assets/Game/Scripts/Core/MatchRulePreset.cs`）：
  - 提供 `ForPlayerCount(int playerCount)` 返回不可变预设（`PlayerCount`、`DeckSize`、`InitialHandSize`、`DefaultPreservationThreshold`、`MaxTurnLimit`、`SceneName`、`DisplayTitle`、`Subtitle`、`DeckTypes`）。
  - 提供 `IsSupported(int playerCount)`（`3..6`）与 `BuildDeck(int playerCount)`。
- `EndgameResult`：构造或结算时按 `state.SeatCount` 分配 `DoubtSums` 与 `FinalIdentities` 数组。

### 3.2 记牌器、观测器与推理 AI 泛化
- `PlayerKnowledgeTracker`：内部按 `seatCount`（构造入参，默认 4）分配各席 `SeatMemory`，全量克隆与快照恢复兼容任意 3~6 人。
- `PlayerObservationFactory` / `AIObservation`：携带 `int PlayerCount`，所有遍历、席位索引边界检查与公开历史投影全部基于 `PlayerCount`。
- `AIOutcomeSearch` / `MemoryAIStrategy` / `AIBottomCardPlan` / `AICardEvaluations` / `AIStrategyRules` / `MemoryAIPlayerAgent`：
  - 替换全部写死 `4` 的循环与数组分配为 `obs.PlayerCount` / `state.SeatCount`。
  - `MemoryAIPlayerAgent` 在 3~6 人下共享同一套证据优先、底牌规划与结果搜索策略；采样器保持固定最大世界数与时间预算上限，确保 5 人/6 人局每步思考延迟保持在数十毫秒级。
  - `GameConfigSO.GetAIProfileForSeat(int seatIndex)` 改用取模轮询 3 套内置性格配置（稳健调和 / 激进怀疑 / 狡猾搅局），支持最多 5 名 AI 同时落座。

---

## 4. 三套全新 3D 主题场景与极坐标桌台系统

### 4.1 四套场景几何参数与美术定位

所有场景均以 `(0, 0, 0)` 为牌桌中心、`FloorY = -0.82f` 为地面高度、`y = 0.000f` 为嵌入式牌布顶面；席位 `s ∈ [0, N-1]` 沿顺时针方向排列，方位角 `yaw(s) = s * (360° / N)`，0 号席固定在南侧 `(0, 0, -R)` 面朝北（`+Z`）：

| 参数 | 3 人 · 保健暗室 (`TabletopScene_3P`) | 4 人 · 深夜自习室 (`TabletopScene`，现有) | 5 人 · 钟楼图书阅览室 (`TabletopScene_5P`) | 6 人 · 学生会档案礼堂 (`TabletopScene_6P`) |
| :--- | :---: | :---: | :---: | :---: |
| 房间尺寸 (`X × Z`) | `6.40m × 6.40m` | `6.80m × 6.80m` | `8.00m × 8.00m` | `8.80m × 8.80m` |
| 牌桌几何体 | **正圆药剂胡桃木桌**（外径 `R=1.08m`，36 边圆框 + 三爪中心立柱于 `60°/180°/300°`） | **2.26m 维多利亚正方桌**（保持现状） | **正五边形胡桃木桌**（外接 `R=1.48m`，内切 `1.20m`，5 顶点方锥腿） | **正六边形议事大桌**（外接 `R=1.62m`，内切 `1.40m`，6 顶点方锥腿 + 六辐拉撑） |
| 桌布主色调 | 暗青绿提花（冷诊室药剂感） | 暗炭灰提花（现有） | 深酒红暗纹提花（古典藏书馆） | 炭墨暗纹提花（庄重礼堂感） |
| 座椅半径 / 相邻椅距 | `1.44m` / `2.49m` | `1.48m` / `2.09m` | `1.62m` / `1.90m` | `1.80m` / `1.80m` |
| 相机半径 / 高度 / 俯角 / FOV | `2.08m` / `0.88m` / `17°` / `54°` | `2.14m` / `0.90m` / `17°` / `54°` | `2.34m` / `0.96m` / `18°` / `58°` | `2.62m` / `1.04m` / `19°` / `62°` |
| 正面/怀疑牌区半径 (`ZoneZ`) | `0.62m`（横向 `±0.28m`） | `0.68m`（横向 `±0.32m`） | `0.86m`（横向 `±0.30m`） | `0.98m`（横向 `±0.29m`） |
| 复盘展开手牌半径 (`OpenHandZ`) | `0.84m` | `0.94m` | `1.12m` | `1.28m` |
| 终局聚焦机位 / Tab 俯视机位 | `(0, 1.48, -1.26)` / `(0, 1.80, -1.55)` | `(0, 1.54, -1.32)` / `(0, 1.88, -1.62)` | `(0, 1.72, -1.52)` / `(0, 2.15, -1.86)` | `(0, 1.92, -1.72)` / `(0, 2.42, -2.10)` |
| 相机背后墙面净空 | `1.12m` | `1.26m` | `1.66m` | `1.78m` |

### 4.2 三套新房间硬装与主题陈设（全部 360° 四面围合，零空白墙面）
- **3 人 · 旧校舍保健暗室（`TabletopScene_3P`）**：
  - 冷青灰墙面 + 深墨护墙板，北墙月光高窗，南墙木质诊室门；
  - 环周陈设：多组医药箱（`medical_box`）、高大药剂柜（`GothicCabinet_01`）、三处发光防腐药剂瓶架（翠绿/绯红/琥珀试剂瓶）、诊疗边桌、旧课桌椅、复古折臂灯与油灯；主光偏冷月白 + 柔和台灯暖光，凸显私密压迫感。
- **5 人 · 钟楼图书阅览室（`TabletopScene_5P`）**：
  - 深褐护墙板 + 做旧暗纹壁纸，四面环墙布置 **6 座满排精装古籍高书架**（程序化 6 层书脊与烫金百科全书）；
  - 北墙月光窗旁立复古落地大座钟（`vintage_grandfather_clock_01`），南墙双开走廊门，四隅烛台与中央暖琥珀吊灯构成厚重古典书房光影。
- **6 人 · 学生会档案礼堂（`TabletopScene_6P`）**：
  - 宽敞高挑 `8.80m × 8.80m` 礼堂格局，深蓝灰壁纸 + 暗红古典大地毯（`5.20m × 5.20m`），四壁对称悬挂古典油画框（`fancy_picture_frame_01`）；
  - 对称双哥特档案柜、环周书架、边桌药剂瓶、复古座钟、北墙宽幅月光高窗与南墙双开礼堂门，中央大型复古吊灯均衡照亮全部 6 席角色与牌面。

### 4.3 通用 `N` 席呈现组件改造
- **定制多边形牌桌网格工具**（`SchoolhouseRoomBuilder.cs`）：新增通用正 `K` 边形桌面/内嵌牌布/围框/黄铜镶边/多腿生成器（`K=36` 生成 3P 圆形药剂桌、`K=5` 生成 5P 正五边形桌、`K=6` 生成 6P 正六边形桌），所有木框高于嵌入式牌布 `4mm`、底部实木承重板完整托底，杜绝任何桌布浮空。
- **`TableSlotLayout`**：新增序列化配置 `seatCount`、`zoneRadius`、`zoneHalfSpreadX`、`openHandRadius`、`foregroundHandRadius`、`foregroundHandY`，所有区位坐标改为 `Quaternion.Euler(0f, seat * (360f / seatCount), 0f)` 计算；4P 默认值与现有逐毫米一致。
- **`TableAtmosphereController`**：新增序列化配置 `seatCount`，目标偏航角改为 `ActiveViewSeat * (360f / seatCount)`，相机 FOV 与三种姿态（常规 / 终局聚焦 / `Tab` 俯视）均从场景序列化参数读取，平滑阻尼环绕旋转。
- **`SeatedStudentController`**：
  - `SpawnRuntimeSeatFallback(int seatIndex, int totalSeats, float chairRadius)` 支持动态 `N` 席兜底；
  - 9 名角色池足够 6 人局抽取 6 名不重样角色，全部实体入座，仅隐藏当前第一人称镜头席位；悬停直视继续面向实时 `Camera.main.transform.position`。
- **`MatchAvatarPresenter`**：`DrawAvailable(int randomSeed, int count = 4)`、`CreateSoloIdentities(int humanSeat, int playerCount = 4)`、`ApplySeat(int physicalSeat, ...)` 全部泛化至 `3..6` 席。

---

## 5. UI、局域网联机、3D 复盘与存档系统

### 5.1 UI 多人数自适应
- **`MainMenuController`**：
  - 点击「开始新的牌局」打开四格人数选择浮窗（3 人保健暗室 / 4 人深夜自习室 / 5 人钟楼图书室 / 6 人学生会档案厅），清晰展示牌数、每手张数与调和目标点数，选定后写入 `SaveManager.SelectedPlayerCountForNewMatch` 并异步加载对应场景。
  - 点击「继续上次牌局」按快照 `SeatCount` 自动加载对应人数场景；点击「对局复盘档案」列表项按录像 `PlayerCount` 自动加载对应人数场景。
  - 「规则速览与角色图鉴」补全 3/4/5/6 人官方牌库与调和目标对照说明。
- **`GameHUDController`**：
  - 人物台词气泡与悬停人物档案卡移除 `seatId == 1/2/3` 写死屏幕偏移，改为直接取 `Camera.main.WorldToScreenPoint(headWorld)`：位于屏幕左半边时卡片向右偏移，位于右半边时向左偏移，顶部留出针筒槽安全边距，3~6 人任意视角下皆不挡脸、不越界。
  - 顶部调和进度条文案动态绑定当前局的 `PreservationThreshold`（`6 / 7 / 8` 点）。
- **`EndgameOverlayController`**：终局底牌展示行按 `state.SeatCount` 动态生成 `3~6` 张卡片（5~6 人自动收窄单卡宽度与字号，单行排齐）。
- **`ReplayHUDController`**：顶部视角切换栏按 `record.Seats.Length` 动态生成 `上帝视角 + 3~6 个角色按钮`（5~6 人自动微调按钮宽度和字号，避免挤压犯人状态签与退出按钮）。

### 5.2 局域网联机 3~6 人全链路（`ColdHer.Lan` + `LanRoomConnection` + `LanRoomPanel`）
- **协议版本与广播包（`LanWireCodec`）**：
  - `ProtocolVersion` 从 `1` 升级为 `2`（阻止旧版仅支持 4 人的测试客户端误连新版多人数房主）。
  - `LanRoomAnnouncement.Capacity` 合法范围扩展为 `1..6`（房间建房限定 `3..6`）。
  - 规则版本统一升级为 `RulesVersion = "coldher-multi-3to6-v2"`，并由公告字段 `Capacity`（`3..6`）明确区分房间人数，客机加入时版本一致即自动同步房间人数与对应场景。
- **房间会话与权威主持（`LanRoomSession` & `LanMatchHost`）**：
  - `LanRoomSession` 构造新增 `int seatCount = GameState.DefaultPlayerCount`（校验 `3..6`），`_members` 与开局席位列表按 `SeatCount` 动态创建；2 名及以上真人即可开局，空位由 AI 自动补齐。
  - `LanMatchHost` 按 `identities.Count`（`3..6`）自动匹配 `MatchRulePreset.ForPlayerCount(seatCount)`（牌库、调和目标、最大回合数），随机洗牌 `0..seatCount-1` 座次并传递 `hostSeat: RoundSeat`。
- **大厅与开局同步（`LanRoomConnection` & `LanRoomPanel`）**：
  - `LanRoomPanel` 建房栏新增「人数切换」按钮（循环切换 `3人局 / 4人局 / 5人局 / 6人局`，默认 `4人局`），房间列表卡片清晰标注如 `旧校舍牌局 · 房主 · 5人(图书室) · 自由 · 2/5`。
  - `LanRoomConnection.Round` 的 `round-start` 消息继续传递 `{roundId}|{perm0,perm1,...,permN-1}`，客户端按排列长度 `N` 自动识别本局人数并异步加载 `MatchRulePreset.ForPlayerCount(N).SceneName`。
  - `LanTabletopSession` 全部替换 `GameState.PlayerCount` 为 `_lastView.Seats.Length` / `SeatCount`，完整支持 3~6 人牌面渲染、选人、悬停档案、终局结算与原地复盘。

### 5.3 3D 复盘与本地存档兼容
- `MatchReplayRecord` 新增 `public int PlayerCount;`（读取旧录像若 `<= 0` 自动取 `Seats?.Length ?? 4`）。
- `MatchReplayRecorder`、`MatchReplayCodec`、`TabletopReplayController` 全面改用 `record.EffectivePlayerCount`。
- `SaveManager` 的 `MatchSnapshot` 自动保存/恢复 `State.ConfiguredPlayerCount` 及完整动态长度 `Players` 与 `PlayerKnowledgeTracker`。

---

## 6. 编辑器装配、打包与验证计划

1. **场景装配与打包**（`ProjectSceneBuilder` & `ReleaseBuildTool`）：
   - `EditorBuildSettings` 统一注册全部 5 个场景：`MainMenuScene`、`TabletopScene`、`TabletopScene_3P`、`TabletopScene_5P`、`TabletopScene_6P`。
   - `ProjectSceneBuilder` 的一键重建与自动升级检测同步检查 3P/5P/6P 场景是否存在及是否含新桌型标志，缺失时自动重建全部 5 场景。
   - `ReleaseBuildTool` 将全部 5 个场景纳入 Windows x64 测试版构建列表。
2. **全量编译与自动化测试**：
   - Roslyn 离线编译校验 Runtime + Editor 全部脚本零错误零警告。
   - `CoreTestRunner` 在保持既有 167 项 4 人回归测试全绿的基础上，新增多人数测试套件：
     - **规则与牌库测试**：3/4/5/6 人牌库张数、移出卡牌、发牌数、新闻部多席顺传、3 人无共犯裁定、5/6 人局部并列与全员平票监禁。
     - **多人数 AI 压力测试**：3 人 / 5 人 / 6 人各运行满局 AI 模拟（数百局），断言零异常、零死锁、每步搜索耗时受控。
     - **多人数复盘测试**：3/5/6 人完整录制、视角知识隔离、GZip 编解码往返与向后兼容旧 4 人录像。
     - **多人数联机端到端测试**：3 人（2+1 / 3+0）、5 人（2+3 / 5+0）、6 人（2+4 / 6+0）含随机房主席位、掉线 AI 接管与积分赛结算。
   - **团结引擎实机验证**：完成场景重建后逐一验证 3P/4P/5P/6P 场景构建与加载无报错。
