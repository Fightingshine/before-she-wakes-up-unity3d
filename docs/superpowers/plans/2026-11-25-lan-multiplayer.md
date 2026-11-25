# 《冰冷的她醒来之前》多人模式完整实施计划

> **执行要求：** 开始实现时，逐项执行本计划并在每个检查点复核；可采用子任务驱动或逐项执行，所有步骤使用 `- [ ]` 跟踪。

**目标：** 在 `E:\unity\project\coursexam-lan` 的 `feat/lan-multiplayer` 分支完成 Windows 局域网多人模式：房主自动发布房间，其他玩家自动发现并点击加入，2～4 名真人同桌，不足座位由现有人机补齐，支持自由连局、积分赛、九人随机角色池、私密信息隔离、60 秒操作时限和掉线接管。

**架构：** UDP 只负责局域网房间发现，TCP 负责握手、房间状态、牌局视图和决策提交。房主运行唯一的 `GameRulesEngine`，为每个客户端生成按座位裁剪的视图；客户端只提交房主下发的合法选项。角色编号、房间状态、积分榜和回合编号通过明确的数据契约同步，Unity 表现层只消费主线程队列中的结果。

**技术栈：** 团结引擎 `1.6.13` / Unity API `2022.3.61t14`、C#、`System.Net.Sockets`、`Tools/CoreTestRunner`（`.NET 9`）、现有 `GameRulesEngine`、`MemoryAIPlayerAgent`、UniVRM `0.131.4`；不新增公网服务器、第三方网络 SDK 或中继服务。

**许可前提：** 林浅、苏砚、夏弥、艾莉西亚、星遥、顾言、沈文、维琪、白栖九个角色均已确认有项目使用许可。实施时继续登记原始素材名、作者、来源和具体许可，但不再把授权确认作为功能开发的阻塞条件。

**当前基线：** 截至 2026 年 11 月 25 日，执行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release` 已验证 `145/145 passed, 0 failed`。该结果只覆盖可脱离 Unity 的核心和联机模拟，不代表 Unity 编译、牌桌视觉或真实双电脑局域网已验收。

**当前进度盘点：** 传输、房间、主机裁定和 Unity 大厅/牌桌接入已分批提交。全量 C# 回归最近为 146/146，随后存档、角色、规则与联机定向回归为 39/39。在实际 Windows 开发播放器中，九个角色逐一通过了坐姿、六张暗牌、出牌动作、选中标靶、名牌及档案检查，覆盖 1280×800 和 1600×900；未含角色编号的 24 张旧存档可以从主菜单继续，已有编号的存档不重新抽角。同机两进程自动发现、连打两局后，两端局号、阵容、胜负和积分一致；隔离测试中的单人存档、战绩 SHA256 与修改时间均不变。两台 Windows 电脑的真实局域网未验收。

---

## 1. 已确认范围

### 1.1 工作位置和分支

- 工作区固定为 `E:\unity\project\coursexam-lan`。
- 工作分支固定为 `feat/lan-multiplayer`。
- `master` 不在本计划中自动修改、合并或推送；只有用户明确要求时才进入集成步骤。
- 规则基线为提交 `6ba9350`；多人开发已形成提交 `0363f7a`，其后的联机核心、Unity 接入和角色导入需要按本计划继续验证和分批整理。

### 1.2 玩法规则

- 沿用现有 4 座、24 张牌、调和目标 8 点和原有胜负优先级。
- 支持 2～4 名真人；房主也占一个真人座位，空位由 AI 补到 4 座。
- 房主创建房间；同一 IPv4 局域网内的客户端通过 UDP 自动发现，点击条目后加入，不提供输入 IP 或端口的入口。
- 支持「自由模式」和「积分模式」；创建房间时选择，开局后锁定。
- 积分模式目标分默认 10 分，允许设置 1～99 分。
- 学生阵营获胜时，仍由真人控制且属于赢家的每个真人 `+2` 分；其他阵营获胜时每个真人赢家 `+1` 分；AI 不上榜、不累计分数。
- 超时仍属于真人控制，不取消该局真人得分资格；掉线后由 AI 接管的座位保留历史积分，但本局不再得分。
- 自由模式积分只用于显示排名，不因达到目标分结束；积分模式在本局积分发放后检查目标分，达到后宣布总冠军并关闭本场开局入口。
- 班长和新闻部的秘密选牌并行发出，所有有效选择或超时补选齐备后一次结算；提交顺序不影响牌局结果。
- 真人出牌和会改变牌局的技能选择各有 60 秒窗口；前置动画不计入窗口，掉线不做局内重连。
- 房主只能在等待室踢人；踢人确认框中的「同时拉黑」默认不勾选，勾选后只在当前房间拒绝同一参与者标识再次加入。
- 房主退出或掉线会关闭房间并让所有客户端返回房间列表；不做房主迁移。
- 联机不读写单人存档和单人战绩；单人开始新局、继续上次牌局保持原逻辑。

### 1.3 角色池规则

- 九个角色全部纳入正式角色池：林浅、苏砚、夏弥、艾莉西亚、星遥、顾言、沈文、维琪、白栖。
- 每个角色拥有稳定 `AvatarId`；每局从 9 个角色中无放回抽取 4 个，同一局不重复。
- 角色随机源与洗牌随机源分离；房主统一分配角色，只同步编号，不传模型文件。
- 角色外观不代表阵营、不改变 AI 策略；掉线由 AI 接管时仍保留原角色模型。
- 新局抽取阵容，单人继续存档沿用已有阵容；旧存档没有 `AvatarId` 时沿用原场景人物，不强行重抽。

### 1.4 明确不做

- 公网匹配、跨网段发现、手输 IP、密码房、中继、服务器账号。
- 手机跨端、聊天、语音、局内重连、房主迁移、联机中途存档。
- 自定义牌组、自定义牌数、自定义人数；本阶段只完成现有 4 座、24 张牌的多人化基础。
- 客户端各自运行规则引擎并依赖随机数对齐；规则只在房主执行。
- 针对恶意房主、局域网窃听或伪造客户端的完整安全防护；首版只做消息边界、权限校验和私密信息不误发。

## 2. 实施原则和文件边界

### 2.1 线程和状态原则

- 网络读写线程只负责收发字节并写入线程安全队列，不直接调用 Unity API、`GameRulesEngine` 或 UI。
- 房主在单一调度队列中串行处理握手、加入、退出、决策和结算；客户端在 Unity `Update` 中取队列并更新表现。
- 所有客户端提交都携带 `RoundId`、`DecisionId` 和临时选项编号；房主通过连接绑定关系反查逻辑座位，不相信客户端自报座位。
- 所有规则状态以房主状态为准；客户端只保存当前席位可见投影和可提交选项。
- 角色编号、玩家昵称、逻辑座位、视觉座位、参与者标识和连接编号分开，不能互相替代。

### 2.2 资源和工作区保护

- 不回滚或批量清理现有 VRM 导入产生的 `.asset`、`.meta`、材质、网格、BlendShape、Avatar 和预制体修改。
- 不复制、不提交 `Assets/UOSLauncherEncrypt/`；其中可能包含本机密钥或本地加密程序集。
- 只把可复现的源码、必要的 `.meta`、定稿角色模型、预制体、授权登记和验证脚本加入提交。
- `Tools/vrm_cache/`、临时构建、日志、截图和运行时输出留在忽略目录或 `%TEMP%\ColdHerLanValidation\`，不混入正式资源。
- 修改已有未提交文件前先读取当前差异，保留用户已有改动；不使用 `git reset --hard`、`git checkout --` 或递归删除工作区。

### 2.3 主要文件职责

| 模块 | 文件 | 职责 |
|---|---|---|
| 角色池 | `Assets/Game/Scripts/Core/MatchAvatarCatalog.cs` | 九个稳定角色编号、展示名、资源名和无放回抽取 |
| 角色表现 | `Assets/Game/Scripts/Presentation/MatchAvatarPresenter.cs`、`SeatedStudentController.cs` | 资源加载、入座、手牌锚点、动作和夜间材质适配 |
| 规则扩展 | `Assets/Game/Scripts/Core/GameRulesEngine.cs`、`GameState.cs`、`MatchSnapshot.cs` | 真人身份、角色编号、并行秘密选牌和存档兼容 |
| 网络协议 | `Assets/Game/Scripts/Lan/LanWireCodec.cs` | 帧、消息类型、版本、长度上限和发现数据编解码 |
| 网络传输 | `Assets/Game/Scripts/Lan/LanDiscovery.cs`、`LanTcpTransport.cs` | UDP 自动搜房、TCP 连接、心跳、超时和收发队列 |
| 房间 | `Assets/Game/Scripts/Lan/LanRoomSession.cs`、`LanRoomScoreboard.cs` | 等待室、权限、参与者、模式、跨局状态和积分 |
| 主机对局 | `Assets/Game/Scripts/Lan/LanMatchHost.cs`、`LanDecisionWindow.cs`、`LanRemotePlayerAgent.cs` | 权威裁定、决策窗口、AI 补位和掉线接管 |
| 视图 | `Assets/Game/Scripts/Lan/LanSeatViewProjector.cs` | 按席位裁剪手牌、公开信息、私密结果和终局信息 |
| Unity 房间 | `Assets/Game/Scripts/Presentation/LanRoomConnection.cs`、`LanRoomConnection.Round.cs`、`Assets/Game/Scripts/UI/LanRoomPanel.cs` | 跨场景连接句柄、等待室和决策回传 |
| Unity 牌桌 | `Assets/Game/Scripts/Presentation/LanTabletopSession.cs`、`TabletopDirector.cs`、`TableSlotLayout.cs`、`TableRaycastController.cs` | 逻辑座位到本机视觉座位的映射、牌桌输入和状态刷新 |
| Unity UI | `MainMenuController.cs`、`GameHUDController.cs`、`SkillPromptModal.cs`、`EndgameOverlayController.cs` | 大厅、倒计时、私密手账、技能弹窗和积分结算 |
| 自动化 | `Tools/CoreTestRunner/*.cs`、`Assets/Game/Editor/LanDevelopmentBuild.cs`、`Assets/Game/Scripts/Presentation/LanDevelopmentSmoke.cs` | 核心回归、Windows 开发构建和双实例冒烟 |

## 3. 任务 0：冻结基线并清点工作区

**目标：** 在继续改动前确认分支、基线、敏感目录和当前测试结果；不把已有用户改动误当成多人功能新增。

**文件：**

- 读取：`.gitignore`、`Tools/CoreTestRunner/CoreTestRunner.csproj`、`docs/superpowers/specs/2026-11-25-lan-multiplayer-design.md`。
- 输出：`%TEMP%\ColdHerLanValidation\baseline.txt` 和同目录验收资料（临时目录，不提交）。

- [ ] **步骤 1：确认分支和差异边界。**

```powershell
git status --short --branch
git branch --show-current
git diff --check
git status --short --untracked-files=all | Select-String 'UOSLauncherEncrypt|Lan|Pool_|TabletopAvatars|MainMenuController|TabletopDirector|EndgameOverlay'
```

预期分支为 `feat/lan-multiplayer`；若出现 `Assets/UOSLauncherEncrypt/`，保持未跟踪，不加入任何提交。若 `git diff --check` 报空白错误，先单独修复错误文件再继续。

- [ ] **步骤 2：保存基线测试日志。**

```powershell
$validationRoot = Join-Path $env:TEMP 'ColdHerLanValidation'
New-Item -ItemType Directory -Force $validationRoot | Out-Null
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release 2>&1 | Tee-Object (Join-Path $validationRoot 'baseline.txt')
```

预期输出末尾为 `Summary: 145/145 passed, 0 failed.`；若后续增加用例，接受的条件改为所有测试 `[PASS]` 且失败数为 0。管道结束后立即检查 `$LASTEXITCODE`，非 0 即停止后续提交。

- [ ] **步骤 3：建立验收目录。**

```powershell
$validationRoot = Join-Path $env:TEMP 'ColdHerLanValidation'
New-Item -ItemType Directory -Force (Join-Path $validationRoot 'Builds'),(Join-Path $validationRoot 'Logs'),(Join-Path $validationRoot 'Screenshots') | Out-Null
```

- [ ] **步骤 4：提交计划文档。**

```powershell
git add 'docs/superpowers/plans/2026-11-25-lan-multiplayer.md'
git diff --cached --check
git commit -m '文档：完善多人模式完整实施计划'
```

## 4. 任务 1：核验九人角色池和单人牌桌表现

**目标：** 不重复导入已存在的角色资产；核对九个角色编号、资源加载、单人牌桌落座和旧存档兼容，并确认角色随机不改变洗牌。

**文件：**

- 核对：`Assets/Game/Scripts/Core/MatchAvatarCatalog.cs`、`Assets/Game/Scripts/Presentation/MatchAvatarPresenter.cs`、`Assets/Game/Scripts/Core/GameRulesEngine.cs`、`Assets/Game/Scripts/Core/MatchSnapshot.cs`、`Assets/Game/Editor/MatchAvatarImporter.cs`。
- 已存在资源：`Assets/Game/Characters/Pool_Alicia*`、`Pool_XingYao*`、`Pool_GuYan*`、`Pool_ShenWen*`、`Pool_WeiQi*`、`Pool_BaiQi*`、三个原角色目录及 `Assets/Game/Resources/TabletopAvatars/*`。只有确认缺失时才补导入缺失角色，不重导整个角色目录。
- 授权登记：`Assets/Game/Resources/CREDITS.txt`，只核对准确性；许可已确认，不设授权审批门槛。
- 测试：`Tools/CoreTestRunner/Program.cs`、当前未跟踪的 `Tools/CoreTestRunner/MatchAvatarTests.cs`。

- [ ] **步骤 1：固定角色目录契约。** `MatchAvatarCatalog.All` 必须恰好包含以下唯一编号：

```text
lin-qian, su-yan, xia-mi, alicia, xing-yao, gu-yan, shen-wen, wei-qi, bai-qi
```

每个定义必须同时提供展示名和资源名；未知编号、重复编号和少于 4 个可用角色时直接拒绝开局，不能静默用重复模型填充。

- [ ] **步骤 2：分离角色随机和发牌随机。** 角色抽取只接收角色随机种子，发牌继续使用规则引擎的牌局种子。固定牌局种子并替换角色种子时，四个座位的初始牌型、首个行动者和规则状态必须完全一致；固定角色种子时重复抽取结果必须一致。

固定同一 `dealSeed`、使用两组不同的角色抽取种子建立牌局，比较两次的初始牌型和首行动者；固定角色种子时比较抽取结果，并验证抽取 4 个且无重复。测试通过 `GameRulesEngine.StartNewMatch(..., seed: dealSeed, ..., identities: identities)` 提供显式身份，不新增不存在的生产 API。

- [ ] **步骤 3：保持存档兼容。** 新快照保存 4 个 `AvatarId`、座位昵称和真人标识；读取旧快照遇到空 `AvatarId` 时沿用旧场景人物，不重抽角色、不改变牌局顺序。联机路径不得调用 `SaveManager.SaveMatchSnapshot` 或 `LoadMatchSnapshot`。

- [ ] **步骤 4：检查九个资源和预制体。** 对每个角色确认 `Resources.Load<GameObject>("TabletopAvatars/" + avatarId)` 非空，预制体根节点具备有效 Humanoid Avatar，且没有缺失材质、网格或 BlendShape 导入错误。当前目录应包含 9 个角色 VRM、9 个角色预制体和 9 个 `Resources/TabletopAvatars` 预制体。

- [ ] **步骤 5：完成牌桌表现验收。** 在 `TabletopScene` 中逐个将九个角色放入非本机座位，检查入座、持牌、出牌、选中高亮、头部位置、名字标签、碰撞射线和表情动作；按项目暗夜材质规则检查 MToon 不过曝。角色只换外观，不修改阵营、AI 策略和牌面。

  已补采九角色常态和选中相机图，并修复沈文、维琪、白栖的强反光。[本机牌桌画面与材质复核](2026-11-25-lan-acceptance.md#九角色画面与暗夜材质复核)保留同机位数据及运行时断言；不代替物理电脑实测。

- [ ] **步骤 6：运行角色和单人回归。**

```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- AvatarRoster_DrawsDistinctAndCoversPool AvatarRoster_PreservesDealAndRestore AvatarRoster_RejectsUnknownOrDuplicateIds Rules_ParallelHandsSubmitInAnyOrder
```

预期所有指定用例通过；Unity 编辑器日志记录 `MATCH_AVATARS 9/9`，并保存九个预制体均能加载的截图。

- [ ] **步骤 7：处理角色验收后的必要修复。** 先用 `git status --short` 和 `git diff -- Assets/Game/Characters` 审查 Unity 现有导入差异。不要用 `git add Assets/Game/Characters`、`git add -A` 或通配整个角色目录；只暂存经核对确属角色池且需要修复的单个路径。当前角色模型和资源已经在分支中，若验收没有发现缺陷，不为“验收通过”制造空提交；把测试输出和九人验收记录留到最终验收摘要。

角色池测试类及其三个测试注册目前已在工作区；如果后续补充专门修复，只提交该修复对应的明确路径。不要为已经跟踪且已验证的九人模型重复导入或重复提交。

## 5. 任务 2：完成协议、自动搜房和 TCP 传输

**目标：** 让同一 IPv4 局域网内的 Windows 客户端能自动发现房主房间，并通过可靠 TCP 传递受长度和版本约束的联机消息。

**文件：**

- 修改/完善：`Assets/Game/Scripts/Lan/LanWireCodec.cs`、`LanDiscovery.cs`、`LanTcpTransport.cs`。
- 测试：`Tools/CoreTestRunner/LanTransportTests.cs`、`Tools/CoreTestRunner/Program.cs`、`Tools/CoreTestRunner/CoreTestRunner.csproj`。

- [ ] **步骤 1：固定协议边界。** `LanWireCodec` 使用固定魔数、协议版本、消息类型、4 字节长度和 UTF-8 字段长度上限。TCP 单帧总大小不得超过 64 KiB；UDP 发现数据报不得超过 1,200 字节；未知消息类型、版本不符、负长度、过大长度和截断帧直接拒绝。

```csharp
const int MaxFrameBytes = 64 * 1024;
const int MaxDiscoveryDatagramBytes = 1200;
```

帧读取必须支持半包、粘包和一次读取多个帧，不假设一次 `NetworkStream.Read` 正好返回一个完整消息。

- [ ] **步骤 2：实现发现数据。** UDP 探测只携带发现请求；房主回复房间编号、房间名、房主昵称、模式、状态、真人数、容量、规则版本、角色目录版本和 TCP 端口。客户端把 UDP 回复的来源地址和端口作为连接端点，不采用数据包内自报 IP。

- [ ] **步骤 3：实现去重和过期。** 房间列表按 `RoomId` 去重，重复回复更新最后发现时间；连续 6 秒未刷新自动移除。房间关闭后发送关闭状态或自然过期，不能残留可点击的旧条目。

- [ ] **步骤 4：实现连接生命周期。** TCP 每 2 秒发送心跳，连续 10 秒没有响应判定失联；重复关闭只产生一次断线事件。网络线程只写 `LanTransportEvent` 队列，主线程负责消费，不在网络线程触发场景加载或规则回调。

- [ ] **步骤 5：运行传输用例。**

```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- LanWire_SplitFramesAndRejectInvalidLengths LanWire_ValidatesDiscoveryPacketsAndCatalogVersion LanDiscovery_DeduplicatesAndExpires LanDiscovery_UsesTheReplySourceAndIgnoresMalformedDatagrams LanTransport_ConnectAndDisconnectOverLoopback LanTransport_ReceivesPartialAndCoalescedWrites LanTransport_DisconnectsPeersThatSendInvalidHeaders LanTransport_KeepsIdlePeersAliveAndConsumesHeartbeats LanTransport_TimesOutSilentPeers
```

预期所有用例通过；额外启动两个 .NET 进程验证发现、连接、心跳和关闭。回环只证明协议和实现正确，不计入双电脑验收。

- [ ] **步骤 6：提交网络批次。**

```powershell
git add 'Assets/Game/Scripts/Lan.meta' 'Assets/Game/Scripts/Lan/LanWireCodec.cs' 'Assets/Game/Scripts/Lan/LanWireCodec.cs.meta' 'Assets/Game/Scripts/Lan/LanDiscovery.cs' 'Assets/Game/Scripts/Lan/LanDiscovery.cs.meta' 'Assets/Game/Scripts/Lan/LanTcpTransport.cs' 'Assets/Game/Scripts/Lan/LanTcpTransport.cs.meta' 'Tools/CoreTestRunner/LanTransportTests.cs' 'Tools/CoreTestRunner/CoreTestRunner.csproj'
git diff --cached --check
git diff --cached --stat
git commit -m '功能：完成局域网自动搜房与可靠传输'
```

传输测试的统一入口注册留到最后的测试批次；本提交只包含协议、发现、传输和对应测试文件。

## 6. 任务 3：完成房间、权限和跨局积分

**目标：** 建立等待室、2～4 真人开局条件、踢人/拉黑、自由模式换人、积分模式名单锁定和房间内临时积分榜。

**文件：**

- 修改/完善：`Assets/Game/Scripts/Lan/LanRoomSession.cs`、`LanRoomScoreboard.cs`。
- 测试：`Tools/CoreTestRunner/LanRoomTests.cs`、`Tools/CoreTestRunner/Program.cs`。

- [ ] **步骤 1：实现房间状态机。** 状态只允许以下转移：

```text
Waiting -> Playing -> Waiting       （自由模式或未达标积分模式）
Playing -> Finished                 （积分模式达到目标）
Waiting/Playing/Finished -> Closed  （房主关闭或房主掉线）
```

`Waiting` 允许加入、退出、踢人和拉黑；`Playing` 拒绝中途加入和踢人；`Finished` 只广播最终榜单，不允许再次开局。

- [ ] **步骤 2：实现握手和身份绑定。** 客户端生成并保存随机参与者标识；房主把该标识映射为本房参与者记录和当前连接。加入时重新校验协议版本、规则版本、角色目录版本、房间状态、容量、黑名单和积分赛名单。昵称只用于显示，不能作为身份、积分或拉黑键。

- [ ] **步骤 3：实现踢人和拉黑。** 房主只能在等待室对非房主执行踢出；不勾选「同时拉黑」时，被踢者可以重新加入；勾选后拒绝同一参与者标识再次加入当前房间。离开房间不再占在线真人座位；关房清空黑名单和积分。

- [ ] **步骤 4：实现两种模式的局间规则。** 自由模式结算后回原等待室，空位允许新玩家加入；积分模式第一局开始时锁定真人参赛名单，后续局间只允许原参赛者重新加入，缺席座位由 AI 补上，达到目标后进入 `Finished`。

- [ ] **步骤 5：实现幂等积分结算。** 以 `RoundId` 去重；先给本局仍由真人控制的赢家批量加分，再判断积分模式是否达到目标。学生胜每人 `+2`，其他阵营胜每人 `+1`，AI、掉线后 AI 接管的座位和未获胜真人不加分；无人胜或中止为 0 分；共同赢家不分摊。

```csharp
Assert.IsTrue(room.TryCompleteRound(roundId, result));
Assert.IsFalse(room.TryCompleteRound(roundId, result));
```

积分由现有 `LanRoomSession.TryCompleteRound` 和 `LanRoomScoreboard.TrySettle` 根据 `EndgameResult` 与本局座位快照执行；测试比较结算前后的 `GetStandings()`，不另造 `TryMarkRoundAwarded`、`IsStillHumanControlled` 等不存在的接口。

- [ ] **步骤 6：运行房间和积分用例。**

```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- LanRoom_JoinKickBanAndClose LanRoom_HandshakeAndConnectionBinding LanRoom_OnlyRoutesToCurrentHumanSeats LanRoom_StartsWithTwoToFourHumans LanRoom_StableCompetitionRoster LanRoom_FreeRoomReplacesPlayersAndKeepsHistory LanRoom_HostDisconnectClosesDuringRound LanScore_OneAwardPerRoundAndAiDoesNotScore LanScore_DisconnectTakesOverButOneTimeoutDoesNot LanScore_AbortedRoundGivesNoPoints LanScore_TargetEndsOnlyPointMode LanScore_HighestTotalWinsAfterAllAwards LanScore_TargetRange
```

必须覆盖：单踢可重进、勾选拉黑不可重进、对局中踢人被拒绝、自由模式过目标仍能开局、积分赛名单锁定、同一 `RoundId` 重复结算只加一次、共同胜者各拿全分、AI 不计分、房主关闭后积分清零。

- [ ] **步骤 7：提交房间批次。**

```powershell
git add 'Assets/Game/Scripts/Lan/LanRoomSession.cs' 'Assets/Game/Scripts/Lan/LanRoomSession.cs.meta' 'Assets/Game/Scripts/Lan/LanRoomScoreboard.cs' 'Assets/Game/Scripts/Lan/LanRoomScoreboard.cs.meta' 'Tools/CoreTestRunner/LanRoomTests.cs'
git diff --cached --check
git diff --cached --stat
git commit -m '功能：完成房间权限与跨局积分'
```

房间测试的统一入口注册留到最后的测试批次；本提交只包含房间和积分逻辑及对应测试文件。

## 7. 任务 4：完成房主裁定、私密视图、AI 补位和超时

**目标：** 把现有规则引擎接入房主权威会话，保证合法动作、私密信息、并行选牌、超时补选和掉线接管都不破坏牌局一致性。

**文件：**

- 修改/完善：`Assets/Game/Scripts/Lan/LanMatchHost.cs`、`LanDecisionWindow.cs`、`LanRemotePlayerAgent.cs`、`LanSeatViewProjector.cs`。
- 规则接口：`Assets/Game/Scripts/Core/GameRulesEngine.cs`、`GameState.cs`、`PlayerKnowledgeTracker.cs` 及现有观察对象类型。
- 测试：`Tools/CoreTestRunner/LanMatchHostTests.cs`、`ParallelHandRulesTests.cs`、`Tools/CoreTestRunner/Program.cs`。

- [ ] **步骤 1：建立四席主机。** 房主创建一局时固定 4 个角色编号和 4 个逻辑座位，真人席使用 `LanRemotePlayerAgent`，空位使用现有 `MemoryAIPlayerAgent`。本机房主输入也通过同一 `DecisionId`、选项白名单和连接映射边界提交，不能绕过校验。

- [ ] **步骤 2：建立决策窗口。** `LanDecisionWindow` 保存 `RoundId`、`DecisionId`、逻辑座位、截止时间、合法选项白名单和提交状态。拒绝错误回合、错误座位、重复提交、过期提交、非法选项和已断开连接；同一窗口只允许一次有效提交。

- [ ] **步骤 3：实现 60 秒超时。** 操作可用且前置动画完成后才启动 60 秒倒计时；自动化测试注入时钟，不真实等待一分钟。到期只为尚未提交的当前窗口调用 AI；已提交真人不再被覆盖；超时仍保持真人控制资格。

- [ ] **步骤 4：实现掉线接管。** 心跳失联或连接关闭后，结束该连接并把对应席位切换为 AI，当前局剩余动作均由 AI 继续；本局内不允许重新接回。掉线前已经发出的窗口立即作废，迟到提交必须被拒绝；房间榜保留参与者历史积分，但本局不奖励该真人。

- [ ] **步骤 5：实现按席位视图。** `LanSeatViewProjector` 只发送：本席手牌、合法获知的牌、公开牌区、其他座位手牌数量、公开日志、可见角色编号、可见决策和该席私密查验结果。禁止发送完整 `GameState`、随机种子、原始事件对象、其他座位暗牌、他人的私密技能结果、真实卡实例 ID 或 AI 内部推理提示。

- [ ] **步骤 6：实现并行秘密选牌。** 班长先选择目标，目标双方在同一个 60 秒窗口秘密选牌；新闻部让规则允许的参与者同时选择。所有窗口先登记，提交顺序只进入缓冲区；全部有效或超时补选后一次修改手牌并触发原规则结算。大小姐抽牌后返还等有依赖的技能保持原有先后顺序。

```csharp
host.Submit(secondSeat, roundId, decisionId, secondOption);
Assert.IsTrue(engine.HasPendingHandChoiceBatch);
host.Submit(firstSeat, roundId, decisionId, firstOption);
Assert.IsFalse(engine.HasPendingHandChoiceBatch);
```

两次提交之间逐席比较 `GameState.Players[*].Hand`，手牌必须保持原样；批次结束后再核对交换结果。

- [ ] **步骤 7：隔离私密查验。** 私密查验结果只发送给目标席位并存入该客户端手账，不要求全桌确认；真正需要后续选择的技能仍生成正常决策窗口。其他席位只收到中性等待或公开结果。

- [ ] **步骤 8：运行主机和私密性用例。**

```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- LanMatch_RejectsCrossSeatAndRepeatedAction LanMatch_ViewAndPrivateEventsAreSeatScoped LanMatch_AlienResponseIsPrivate LanMatch_BatchChoiceDoesNotChangeHandsBeforeCommit LanMatch_BatchTimeoutOnlyFillsUnsubmitted LanMatch_DropInsideDispatchRejectsLaterSubmission LanMatch_ZoneOptionsMatchVisibleSlots LanMatch_TimeoutAndDropUseAiAtDifferentScope LanMatch_PrepareDoesNotStartClockAndCancelDisarmsIt LanMatch_EndToEndTwoHumansTwoAi LanMatch_EndToEndThreeAndFourHumans Rules_ParallelHandsSubmitInAnyOrder
```

另加一条序列化检查：遍历发送给任一连接的所有 payload，确认不存在其他座位私密牌型、完整牌局快照、发牌种子和私密技能正文。所有指定用例通过后再接 Unity UI。

- [ ] **步骤 9：提交主机裁定批次。**

```powershell
git add 'Assets/Game/Scripts/Lan/LanMatchHost.cs' 'Assets/Game/Scripts/Lan/LanMatchHost.cs.meta' 'Assets/Game/Scripts/Lan/LanDecisionWindow.cs' 'Assets/Game/Scripts/Lan/LanDecisionWindow.cs.meta' 'Assets/Game/Scripts/Lan/LanRemotePlayerAgent.cs' 'Assets/Game/Scripts/Lan/LanRemotePlayerAgent.cs.meta' 'Assets/Game/Scripts/Lan/LanSeatViewProjector.cs' 'Assets/Game/Scripts/Lan/LanSeatViewProjector.cs.meta' 'Assets/Game/Scripts/Core/GameRulesEngine.cs' 'Tools/CoreTestRunner/LanMatchHostTests.cs' 'Tools/CoreTestRunner/ParallelHandRulesTests.cs'
git diff --cached --check
git diff --cached --stat
git commit -m '功能：完成主机裁定与人机接管'
```

主机测试的统一入口注册留到最后的测试批次；提交后从当前分支运行主机测试和全量核心测试，确认该中间提交依赖完整。

## 8. 任务 5：接入主菜单、房间列表和等待室

**目标：** 把真实 UDP/TCP 房间状态接入主菜单，完成创建、自动发现、点击加入、等待室、房主开始、踢人和可勾选拉黑。

**文件：**

- 修改/完善：`Assets/Game/Scripts/Presentation/LanRoomConnection.cs`、`LanRoomConnection.Round.cs`、`Assets/Game/Scripts/UI/LanRoomPanel.cs`、`Assets/Game/Scripts/UI/MainMenuController.cs`。
- 依赖：`LanDiscovery.cs`、`LanTcpTransport.cs`、`LanRoomSession.cs`、`LanRoomScoreboard.cs`。

- [ ] **步骤 1：接通主菜单入口。** 主菜单的「局域网联机」打开房间列表并开始 UDP 探测；「刷新列表」只重发探测，不创建重复连接；返回主菜单时正确释放浏览器或保留当前房间会话。
- [ ] **步骤 2：实现创建房间。** 创建表单包含房间名、昵称、模式和积分目标；积分模式目标只能为 1～99，默认 10；创建成功后房主自动进入等待室并占一个真人座位。界面不出现 IP、端口、密码或审批输入。
- [ ] **步骤 3：实现列表和点击加入。** 列表显示房间名、房主昵称、模式、真人数量、容量、状态和积分赛限制。点击条目后使用 UDP 来源地址建立 TCP，握手失败时显示版本不符、房间已满、已拉黑、名单不符、房间消失或端口不可用等中文原因，并保留列表。
- [ ] **步骤 4：实现等待室控制。** 等待室显示 4 个逻辑座位、真人/AI 状态、角色编号对应展示名和当前榜单；只有房主显示「开始」「踢出」和踢人确认框。确认框显示「□ 同时拉黑」，默认不勾选；勾选后显示「☑ 同时拉黑」。
- [ ] **步骤 5：实现跨场景句柄。** `LanRoomConnection` 使用 `DontDestroyOnLoad` 保留连接、房间状态、当前 `RoundId`、本机座位和榜单；接收线程只入队，`Update` 中分发 `Changed`、`TableChanged` 和状态回调。客户端不在本地读写单人存档。
- [ ] **步骤 6：运行大厅人工检查。** 在 Unity 编辑器中执行创建、刷新、点击加入、踢出、拉黑、离开和房主开始；检查任何界面和错误日志中都没有要求输入房主 IP。对局中点击踢人和加入必须被拒绝而不改变牌局。

## 9. 任务 6：接入 3D 牌桌、技能弹窗、倒计时和结算

**目标：** 每台电脑看到同一逻辑牌局，但本机逻辑座位显示在牌桌下方；所有牌、角色、名字、点击目标和技能结果使用同一座位映射。

**文件：**

- 修改/完善：`Assets/Game/Scripts/Presentation/LanTabletopSession.cs`、`TabletopDirector.cs`、`TableSlotLayout.cs`、`TableRaycastController.cs`、`SeatedStudentController.cs`。
- 修改/完善：`Assets/Game/Scripts/UI/GameHUDController.cs`、`SkillPromptModal.cs`、`EndgameOverlayController.cs`。

- [ ] **步骤 1：建立逻辑座位到视觉座位的单一映射。** 定义 `logicalSeat -> displaySeat` 的轮转函数，本机逻辑座位固定映射到显示座位 0，其他三席按左、对面、右排列。角色模型、手牌锚点、怀疑区、名字、行动日志、头像、射线点击目标和 HUD 都只能通过该映射取座位。

```csharp
int DisplaySeatFor(int logicalSeat, int localSeat)
    => (logicalSeat - localSeat + GameState.PlayerCount) % GameState.PlayerCount;
```

- [ ] **步骤 2：接入牌桌视图。** `LanTabletopSession` 消费 `LanSeatView`，刷新公开桌区、自己的手牌、其他人的手牌数量、角色模型、当前行动者和终局数据；不能从客机重新构造完整 `GameRulesEngine` 状态。
- [ ] **步骤 3：接入决策输入。** 只有 `CurrentDecision.SeatId == LocalSeat` 且窗口未过期时才允许点击牌、目标或技能选项；提交只发送选项编号和回合标识，不发送视觉座位编号。其他席位只显示公开动画或中性等待提示。
- [ ] **步骤 4：接入 60 秒显示。** 倒计时使用房主窗口的截止时间或剩余毫秒数；前置动画显示准备状态但不消耗窗口；动画超过上限时由房主继续推进，不能让客机无限阻塞全桌。
- [ ] **步骤 5：接入私密手账和技能弹窗。** `SkillPromptModal` 只显示本席合法选项；查验结果写入本机手账；新闻部、班长并行选牌窗口显示为同时等待，不显示其他人的已选牌或提交顺序。
- [ ] **步骤 6：接入终局和跨局。** 终局显示本局结果、公开底牌、个人得分和本房排名。自由模式返回原等待室并允许新人加入；积分模式未达标返回原等待室但只允许原参赛者，达标显示总冠军和并列冠军并关闭再次开局入口；房主关闭时所有客户端返回列表并显示原因。
- [ ] **步骤 7：隔离单人存档。** `TabletopDirector` 在 `InLanTable` 分支不调用 `SaveManager.SaveMatchSnapshot`、`LoadMatchSnapshot` 或清理单人存档；离开联机后单人「开始新局」和「继续上次牌局」各自回归。
- [ ] **步骤 8：在 Unity 中验证牌桌。** 使用主菜单场景和牌桌场景完成真实消息驱动的 2+2、3+1 和 4 真人界面流程，检查桌面不重建、角色不串座、模型不重抽、牌不显示到错误席位、私密提示不泄露。
- [ ] **步骤 9：提交 Unity 接入批次。**

```powershell
git add 'Assets/Game/Scripts/Presentation/LanRoomConnection.cs' 'Assets/Game/Scripts/Presentation/LanRoomConnection.cs.meta' 'Assets/Game/Scripts/Presentation/LanRoomConnection.Round.cs' 'Assets/Game/Scripts/Presentation/LanRoomConnection.Round.cs.meta' 'Assets/Game/Scripts/Presentation/LanTabletopSession.cs' 'Assets/Game/Scripts/Presentation/LanTabletopSession.cs.meta' 'Assets/Game/Scripts/Presentation/TabletopDirector.cs' 'Assets/Game/Scripts/Presentation/TableSlotLayout.cs' 'Assets/Game/Scripts/Presentation/TableRaycastController.cs' 'Assets/Game/Scripts/Presentation/SeatedStudentController.cs' 'Assets/Game/Scripts/UI/LanRoomPanel.cs' 'Assets/Game/Scripts/UI/LanRoomPanel.cs.meta' 'Assets/Game/Scripts/UI/MainMenuController.cs' 'Assets/Game/Scripts/UI/GameHUDController.cs' 'Assets/Game/Scripts/UI/SkillPromptModal.cs' 'Assets/Game/Scripts/UI/EndgameOverlayController.cs'
git diff --cached --check
git commit -m '功能：接入多人大厅与三维牌桌'
```

## 10. 任务 7：Unity 编译、开发构建和同机双实例

**同机人数矩阵：** 在功能工作区执行 `Tools/Test-LanWindowsMatrix.ps1 -PlayerPath <开发播放器路径>`。使用 `Tools/Build-LanValidation.ps1` 的返回值时可传 `$build.Player`。脚本逐组启动 2、3、4 个独立 Windows 进程，通过真实主菜单、房间列表、等待室和结算页按钮完成两局；每组核对真人席位、AI 数量、各端局号/阵容/结果/积分、房主退出后客机回列表。当前三组均已通过，共六局。它验证同机程序与消息路由，不能替代双电脑手动验收。

**同机积分赛：** 同一脚本加 `-Score`，默认以四个 Windows 进程建目标 3 分的积分房。验证每局按真人赢家计分、未达标仍可继续、达标后四端冠军榜一致且无开局按钮，房主直接调用开局也被拒绝。实测第三局产生冠军，四端结算一致；真实双电脑验收仍独立进行。

**同机掉线与自由房换人：** 同一脚本加 `-ReplaceDisconnected`，三名真人开局，一个客机在待操作时关闭进程，房主与剩余客机验证 AI 接管原座位、沿用原角色，第一局正常完成且掉线者记录保留。第二局由新客机以独立的零分身份填入空位，三端第二局的阵容、胜负与积分一致。此场景验证 TCP 断开，不替代实际断网或跨设备验收。

**同机一分钟超时：** 同一脚本加 `-Timeout`，两名真人开局，客机在第一轮可操作时保持在线且不提交。播放器实测收到 `60,000` 毫秒窗口，`60,052` 毫秒后收到房主裁定的代打结果；席位仍是在线真人。下一回合客机亲自操作，房主按其选择裁定，两局结算一致。该场景不依靠快进或缩短超时。

**同机房主权限：** 同一脚本加 `-Permissions`。通过实际等待室按钮验证「同时拉黑」默认为未勾选；不勾选踢出后，客机可改昵称并以同一身份重进。勾选后，客机重新发现旧房并点击加入，收到「你已被当前房间拉黑」；关闭旧房后，同一身份可以加入新房。客机的等待室不显示踢出入口。

**同机对局中房主异常退出：** 使用包含本专项的开发构建，运行 `Tools/Test-LanWindowsMatrix.ps1 -PlayerPath <开发播放器路径> -HostLoss`。脚本等客机的首局真人出牌窗口实际打开后，终止本次验收的房主进程；客机须在同一局号下清理牌局状态、返回可刷新房间列表、显示离线原因且不收到终局。该专项不替代物理电脑断网或手动退出测试。

**同机搜房停止响应：** 同一脚本加 `-DiscoveryLoss`，客机通过 UDP 看到等待中的房间后，脚本终止本次验收的房主进程。验证 960×600 下房间从列表过期，点击刷新后看到完整网络排查提示，没有新增 IP 或端口输入。测试环境不能有其他房间，不修改防火墙。

**目标：** 在真实 Unity/团结编辑器中证明网络代码、角色资源、两个场景和 UI 连接能够编译、启动和完成两局；核心层测试不能替代这一阶段。

**文件：**

- 使用：`Assets/Game/Editor/LanDevelopmentBuild.cs`、`Assets/Game/Scripts/Presentation/LanDevelopmentSmoke.cs`、`Assets/Game/Scenes/MainMenuScene.unity`、`Assets/Game/Scenes/TabletopScene.unity`。
- 输出：`%TEMP%\ColdHerLanValidation\Builds\`、`Logs\`、`Screenshots\`。Windows 冒烟构建入口强制要求 exe 输出位于系统临时目录。

- [ ] **步骤 1：检查编辑器编译。** 等待资产导入和脚本编译结束，确认 Console 没有 C# 编译错误、GUID 长度错误、缺少脚本、缺失 prefab 或材质引用错误。若 `Assets/UOSLauncherEncrypt/` 缺本地程序集，不得为了通过构建提交密钥目录；只在本地验证配置中处理，不把本机配置带入提交。
- [ ] **步骤 2：生成 Windows 开发构建。** 使用项目编辑器 `E:\unity\editor\2022.3.61t14\Editor\Tuanjie.exe` 调用 `ColdHer.Editor.LanDevelopmentBuild.BuildWindowsSmoke`。输出必须在系统 `%TEMP%` 目录内，保留编辑器日志。

```powershell
$validationRoot = Join-Path $env:TEMP 'ColdHerLanValidation'
$playerPath = Join-Path $validationRoot 'Builds\ColdHerLanSmoke.exe'
$editorLog = Join-Path $validationRoot 'Logs\editor-build.log'
$projectPath = (Resolve-Path '.').Path
& 'E:\unity\editor\2022.3.61t14\Editor\Tuanjie.exe' -batchmode -quit -projectPath $projectPath -executeMethod ColdHer.Editor.LanDevelopmentBuild.BuildWindowsSmoke --coldher-output-player $playerPath -logFile $editorLog
if ($LASTEXITCODE -ne 0) { throw "Windows 冒烟构建失败，查看 $editorLog" }
```

预期构建日志含 `LAN_WINDOWS_BUILD_OK` 且 exe 存在；构建场景为 `MainMenuScene`、`TabletopScene`。失败时记录首个真实编译或导入错误，不把核心测试结果写成构建成功。
- [ ] **步骤 3：使用不同客户端标识启动双实例。** 两个实例必须使用不同的 `--coldher-lan-id`，房主和客机分别输出到不同日志目录：

```powershell
$validationRoot = Join-Path $env:TEMP 'ColdHerLanValidation'
$exe = Join-Path $validationRoot 'Builds\ColdHerLanSmoke.exe'
$hostOutput = Join-Path $validationRoot 'Screenshots\host'
$guestOutput = Join-Path $validationRoot 'Screenshots\guest'
$hostLog = Join-Path $validationRoot 'Logs\host.log'
$guestLog = Join-Path $validationRoot 'Logs\guest.log'
$hostArgs = @('--coldher-lan-smoke', 'host', 'smoke-room', $hostOutput, '--coldher-lan-id', '11111111-1111-4111-8111-111111111111', '-logFile', $hostLog)
$guestArgs = @('--coldher-lan-smoke', 'guest', 'smoke-room', $guestOutput, '--coldher-lan-id', '22222222-2222-4222-8222-222222222222', '-logFile', $guestLog)
$hostProcess = Start-Process -FilePath $exe -ArgumentList $hostArgs -PassThru -WindowStyle Hidden
$guestProcess = Start-Process -FilePath $exe -ArgumentList $guestArgs -PassThru -WindowStyle Hidden
Wait-Process -Id $hostProcess.Id,$guestProcess.Id -Timeout 190
if (Get-Process -Id $hostProcess.Id,$guestProcess.Id -ErrorAction SilentlyContinue) { throw '双实例超过 190 秒仍未退出，检查各自日志。' }
```

检查日志的明确命令：

```powershell
Select-String -Path $hostLog,$guestLog -Pattern 'LAN_SMOKE_OK|LAN_SMOKE_FAIL|LAN_SMOKE_ROUND'
```

禁止复用同一个 `PlayerPrefs` 身份导致房间绑定冲突。若需交互观察窗口，可省略 `-WindowStyle Hidden`，但仍保留不同 GUID 和独立 `-logFile`。
- [ ] **步骤 4：检查双局冒烟证据。** 两个实例都必须输出 `LAN_SMOKE_OK`；日志包含两局不同 `RoundId`、每局 4 个不重复 `AvatarId`、一致的公开结果和同一份榜单。不能出现 `LAN_SMOKE_FAIL`、决策死锁、重复积分或客机收到其他席位暗牌。
- [ ] **步骤 5：补测退出和断线。** 第一局进行中关闭客机，房主应让该席 AI 接管并完成本局；关闭房主，客机应收到房主离线提示并回到列表。不能把局内断线当成可重连。
- [ ] **步骤 6：提交构建入口和冒烟脚本。**

```powershell
git add 'Assets/Game/Editor/LanDevelopmentBuild.cs' 'Assets/Game/Editor/LanDevelopmentBuild.cs.meta' 'Assets/Game/Scripts/Presentation/LanDevelopmentSmoke.cs' 'Assets/Game/Scripts/Presentation/LanDevelopmentSmoke.cs.meta'
git diff --cached --check
git commit -m '测试：加入多人 Windows 构建与双实例冒烟'
```

## 11. 任务 8：完整自动化回归和安全边界检查

**目标：** 在声称多人模式可试玩前，证明旧单人行为没有退化，新增联机状态没有挂起、重复结算或泄露私密信息。

- [ ] **步骤 1：运行全量核心回归。**

```powershell
$validationRoot = Join-Path $env:TEMP 'ColdHerLanValidation'
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release 2>&1 | Tee-Object (Join-Path $validationRoot 'full-core.txt')
if ($LASTEXITCODE -ne 0) { throw "核心回归失败，查看 $(Join-Path $validationRoot 'full-core.txt')" }
```

预期末尾 `failed = 0`；记录完整测试数量、运行时间和失败日志路径。

- [ ] **步骤 2：核对规则覆盖。** 确认既有单人规则与 AI 基线仍在，新增角色、并行选牌和联机用例均已进入同一入口；不使用只运行联机子集的结果代表全量回归。
- [ ] **步骤 3：核对私密消息。** 在测试传输层捕获房主发往每个连接的 payload，逐条断言不得包含完整 `GameState`、随机种子、其他座位暗牌、其他座位私密技能结果、AI 推理提示和真实隐藏卡实例编号；可以包含本席手牌、合法获知信息、公开牌区、公开日志、选项白名单和本席私密结果。
- [ ] **步骤 4：核对积分幂等。** 使用相同 `RoundId` 重复发送结算事件，确认只发一次奖励；用学生胜、其他阵营胜、共同胜、无人胜、超时、掉线接管和中止分别核对榜单。
- [ ] **步骤 5：核对单人存档隔离。** 先在单人模式生成并读取一个存档，再完成一局联机，确认存档文件内容、修改时间和单人继续入口未被联机流程改变；联机房间关闭后积分和拉黑不出现在单人数据中。
- [ ] **步骤 6：提交自动化批次。** 只暂存测试源码、必要测试入口和不含本机路径/密钥的验证说明。

```powershell
git add 'Tools/CoreTestRunner/CoreTestRunner.csproj' 'Tools/CoreTestRunner/Program.cs' 'Tools/CoreTestRunner/LanMatchHostTests.cs' 'Tools/CoreTestRunner/LanRoomTests.cs' 'Tools/CoreTestRunner/LanTransportTests.cs' 'Tools/CoreTestRunner/MatchAvatarTests.cs' 'Tools/CoreTestRunner/ParallelHandRulesTests.cs'
git diff --cached --check
git diff --cached --stat
git commit -m '测试：完成多人核心回归与私密信息检查'
```

## 12. 任务 9：两台 Windows 物理电脑局域网验收（暂缓）

按用户确认，物理双机验收不作为当前阶段的门槛。保留以下流程与通过标准供后续执行；本阶段单独记录同机测试和 VMware 跨系统验证，不将其填写为物理双机结果。

**目标：** 用两台位于同一 IPv4 局域网的 Windows 电脑、同一构建和真实网卡完成从创建房间到连续对战的验收。回环和同机双进程不能替代本阶段。

### 12.1 环境记录

- 双机候选更新至 `f885b79de568db571319c2ee5129a09f730875f1`，包含暗夜材质修复和空列表网络排查提示。在独立 Git 源码快照构建，未复制原工作区的 `Library` 或未提交的角色变更。只在快照构建时临时排除缺失的 UOS 本地依赖和未跟踪的 Codely 生成器，结束后恢复被保护的配置。
- 两端均使用同一份完整运行目录和 SHA256 清单，不单独复制 exe。候选包的版本、校验值、VMware 复验、单人隔离和实机补测说明见[多人模式验收记录](2026-11-25-lan-acceptance.md)。**`255afaa` 已通过 VMnet8 自动化复验；当前候选的同机搜房专项通过，两台物理电脑的手动验收尚未执行。**
- 可从功能工作区用 `Tools/Build-LanValidation.ps1 -EditorPath <团结编辑器路径>` 重建 Windows 验收播放器。仅当本机缺少可选的 UOS 本地依赖时使用 `-WithoutUos`，它在构建结束后恢复原配置。两台电脑使用同一份完整构建目录，包含 exe、数据目录及配套 DLL；手动验收时不传入 `--coldher-lan-smoke` 或 `--coldher-table-smoke`。
- 两台电脑安装同一 `ColdHerLanSmoke.exe` 构建，记录构建版本、规则版本、角色目录版本和团结/Unity 版本。
- 两台电脑连接同一局域网，处理访客网络隔离和系统局域网权限；程序只提示检查网络，不自动关闭防火墙。
- 测试记录只使用「电脑 A」「电脑 B」和构建哈希，不在 UI 或日志中要求输入 IP。

### 12.2 必测流程

- [ ] **流程 A：2 真人 + 2 AI，自由模式连续两局。** A 创建房间，B 的列表自动出现；B 点击加入；房主开始；两人完成一局；双方返回同一等待室；房主再开一局。核对两端角色编号、公开牌局结果、局内日志和积分一致。
- [ ] **流程 B：3 真人 + 1 AI。** 使用三台实例，确认只补一个 AI，AI 不进榜，三台客户端都显示正确本机下方座位。
- [ ] **流程 C：4 真人。** 四个真人全部加入，确认不创建 AI 席，不允许第五个客户端加入，房间列表正确显示满员。
- [ ] **流程 D：自由房换人。** 第一局结束后一个玩家离开，未参加过本房的新玩家加入并参与下一局；旧玩家历史分数不迁移给新玩家。
- [ ] **流程 E：积分模式。** 建立目标分为 1～99 范围内的积分房，首局开始后锁定参赛名单；局间让一名参赛者暂时离线，确认该席 AI 接管且原参赛者可以在下一局开始前重新加入；达到目标后先发放本局分数，再宣布最高分冠军或并列冠军并关闭开局入口。
- [ ] **流程 F：踢人和拉黑。** 等待室中只踢出时被踢玩家可以再次加入；勾选「同时拉黑」后同一参与者标识加入失败；对局中踢人无效且牌局继续。
- [ ] **流程 G：房主退出。** 房主在等待室和对局中各验证一次，所有客机收到明确提示并返回房间列表，房间不残留。
- [ ] **流程 H：搜房失败。** 使用不同网络或关闭发现端口后，列表给出检查同一网络、局域网权限和网络隔离的提示，但不显示 IP 输入框。

### 12.3 通过标准

只有同时满足以下条件，才能把多人模式标为真实局域网验收通过：

1. 两台电脑都能自动发现并点击加入，不输入房主 IP。
2. 至少完成「创建 → 自动发现 → 加入 → 完整一局 → 结算 → 回原房间 → 再开一局」。
3. 2+2、3+1、4+0 的座位、角色、公开结果和操作权限一致。
4. 学生胜真人赢家每人加 2 分，其他阵营胜真人赢家每人加 1 分，AI 不加分，重复结算不重复加分。
5. 班长/新闻部并行选牌、私密查验、60 秒超时、掉线 AI 接管均无死锁和私密信息误发。
6. 房主退出、踢人、勾选拉黑、积分赛名单锁定和自由房换人符合本计划。

验收证据保存到 `%TEMP%\ColdHerLanValidation\Logs\` 和 `Screenshots\`，最终摘要记录构建版本、测试矩阵、通过/失败、失败原因和实际未覆盖项。没有第二台设备时，必须明确写「真实局域网未验收」，不能用回环或同机双进程替代。

## 13. 分批提交和最终交付顺序

执行期间按以下中文提交批次整理，每次提交前执行 `git diff --cached --check` 和对应阶段测试；不使用 `git add -A`：

1. `文档：完善多人模式完整实施计划`
2. `功能：完成局域网自动搜房与可靠传输`
3. `功能：完成房间权限与跨局积分`
4. `功能：完成主机裁定与人机接管`
5. `功能：接入多人大厅与三维牌桌`
6. `测试：加入多人 Windows 构建与双实例冒烟`
7. `测试：完成多人核心回归与私密信息检查`
8. `验收：记录角色池与双电脑局域网结果`

角色模型、九人资源预制体、稳定角色编号和主要导入已经存在于功能分支，不重复安排资源提交；角色核验如发现需要修复的明确缺陷，再按文件范围单独补交中文提交。

每个批次都必须满足以下提交前检查：

```powershell
git diff --cached --check
git status --short --branch
git diff --cached --stat
```

最终交付报告必须分别写明：

- 核心 C# 测试总数和失败数；
- Unity 编辑器编译和 Windows 构建结果；
- 九个角色资源的导入和牌桌表现结果；
- 同机双实例结果；
- 双电脑真实局域网结果；
- 未完成或未验证的项目；
- 当前分支 HEAD、是否合并 `master`、是否推送远端。

在用户没有明确要求前，最后一步停留在 `feat/lan-multiplayer`，不自动合并 `master`，不自动推送。
