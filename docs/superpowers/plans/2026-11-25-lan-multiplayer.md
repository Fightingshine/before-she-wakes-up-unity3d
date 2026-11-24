# Windows 局域网多人模式实施计划

> **执行方式：** 获准开工后按阶段执行，每阶段先加回归用例并观察失败。先实现最小可验收链路，再接下一层；这里不启动开发。

**目标：** 房主创建房间后，同一局域网玩家自动搜到、直接加入，2～4 名真人与 AI 补齐 4 座，支持自由连局和积分赛。

**架构：** UDP 只做发现，TCP 传输房间与牌局消息。房主运行真实规则引擎，客户端收到按席位裁剪的视图及可提交的决策。先完成[角色池专项](2026-11-25-random-tabletop-avatars.md)及单人验收，联机只同步其分配结果。

**技术栈：** 团结引擎 2022.3、C#、`System.Net.Sockets`、`Tools/CoreTestRunner`（.NET 9）；不新增公网服务器和第三方网络 SDK。

---

## 基线和改动边界

- 在 `E:\unity\project\coursexam-lan` 的 `feat/lan-multiplayer` 做开发；现有规则与人机基线为 `6ba9350`。主分支的素材操作说明只作为参考，未提交的主分支资产和含密钥的 UOS 模块不复制、不提交。
- [已确认设计](../specs/2026-11-25-lan-multiplayer-design.md)优先。保留 4 座、24 张牌、调和 8 点；不做公网、手机、手输 IP、聊天、语音、局内重连或房主迁移。
- 新增 `Assets/Game/Scripts/Lan/`，仅放可脱离 Unity 测试的类型。更新 `Tools/CoreTestRunner/CoreTestRunner.csproj` 把该目录纳入编译；Unity 场景衔接放在 `Presentation` 与 `UI`，不从协议层访问 Unity 对象。
- 开工前执行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release`，记录基线结果；保持现有 108 项测试与单人存档兼容，不把未运行的验证写成已通过。

## 任务 B1：消息边界、自动发现与连接

- **创建：** `Assets/Game/Scripts/Lan/LanWireCodec.cs`、`Assets/Game/Scripts/Lan/LanDiscovery.cs`、`Assets/Game/Scripts/Lan/LanTcpTransport.cs`、`Tools/CoreTestRunner/LanTransportTests.cs`。
- **修改：** `Tools/CoreTestRunner/CoreTestRunner.csproj`、`Tools/CoreTestRunner/Program.cs`。

- [ ] 注册 `LanWire_SplitFramesAndRejectInvalidLengths`、`LanDiscovery_DeduplicatesAndExpires`、`LanTransport_ConnectAndDisconnectOverLoopback`。在尺寸、版本不符、半包、粘包、连接释放以及关闭后的房间过期用例上先验红。
- [ ] `LanWireCodec` 定义固定魔数、版本、消息类型及消息长度；使用 `BinaryReader`/`BinaryWriter` 和限定长度 UTF-8 字段。TCP 帧先验证长度再分配内存，超过 64 KiB、无效类型或版本立即断开。完整帧可在同一连接任意分段到达，不假设一次读取等于一个包。
- [ ] `LanDiscovery` 在房间列表打开时向 IPv4 局域网广播探测；房主回复房间编号、名字、模式、状态、人数、协议/规则/角色目录版本以及 TCP 端口。角色目录版本基于当前构建可用的稳定角色编号清单。客户端只用 UDP 来源地址作为连接端点，不采用包内自报地址。UDP 包上限 1,200 字节；按房间编号去重，持续更新发现时间，6 秒未刷新删除。
- [ ] `LanTcpTransport` 管理连接、发送队列、只读接收队列和生命周期。连接层每 2 秒交换心跳，10 秒未响应视为失联；重复关闭不重复发断线通知。读写线程只入队消息，所有规则和房间变更由主机单一调度队列串行处理。联机界面不出现 IP 输入框。
- [ ] 运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- LanWire_SplitFramesAndRejectInvalidLengths LanDiscovery_DeduplicatesAndExpires LanTransport_ConnectAndDisconnectOverLoopback`；通过后做两进程发现验证。固定 UDP 端口由房主监听，客户机用系统分配的临时端口；测试注入回环端点，不把同机回环当成跨设备验收。

## 任务 B2：房间、权限、积分赛和局间状态

- **创建：** `Assets/Game/Scripts/Lan/LanRoomSession.cs`、`Assets/Game/Scripts/Lan/LanRoomScoreboard.cs`、`Tools/CoreTestRunner/LanRoomTests.cs`。
- **修改：** `Tools/CoreTestRunner/Program.cs`。

- [ ] 注册 `LanRoom_JoinKickBanAndClose`、`LanRoom_StableCompetitionRoster`、`LanScore_OneAwardPerRoundAndAiDoesNotScore`、`LanScore_TargetEndsOnlyPointMode`。每个测试直接构造房间、真人连接和终局胜者列表，不接 UI。
- [ ] 房间状态限定 `Waiting → Playing → Waiting/Finished → Closed`。主机校验协议版本、版本兼容的角色目录、已有连接、容量和拉黑。由客户端本地保存随机标识，主机将其映射为本房参与者编号；只广播本房编号，昵称仅展示。房主也占一个真人座位，在至少 2 名真人在线时才能开每一局。
- [ ] 等待室踢出不默认拉黑；只有勾选才保留本房拒绝记录。`Playing` 不接收新入座和踢人；`Finished` 只保留总榜。自由房局间接受新人；积分房首局开打锁定真人名单，之后只接收原参赛者重进等待室，空座仍由 AI 补。保持同一人离房前的积分，但离房不占在线座位。
- [ ] `LanRoomScoreboard` 按 `RoundId` 幂等结算，先批量给仍由真人控制的赢家加分，再检查房间是否结束：

```text
学生胜：对赢家名单中仍有效的每个真人 +2
其他胜：对赢家名单中仍有效的每个真人 +1
无人胜 / 中止：0；AI 和已退出接管的座位不加分
自由模式：返回等待室，不因分数停局
积分模式达标：进入 Finished；总分最高的真人（含并列）是冠军
```

- [ ] 验证同一局重复结算一次加分、共同胜者各拿全分、单次超时仍属真人、断线接管不计该局、自由模式超过目标仍可开局、关房不保留分数或拉黑。运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- LanRoom_JoinKickBanAndClose LanRoom_StableCompetitionRoster LanScore_OneAwardPerRoundAndAiDoesNotScore LanScore_TargetEndsOnlyPointMode`。

## 任务 B3：主机裁定、私密视图、并行技能与超时

- **创建：** `Assets/Game/Scripts/Lan/LanMatchHost.cs`、`Assets/Game/Scripts/Lan/LanSeatViewProjector.cs`、`Assets/Game/Scripts/Lan/LanDecisionWindow.cs`、`Assets/Game/Scripts/Lan/LanRemotePlayerAgent.cs`、`Tools/CoreTestRunner/LanMatchHostTests.cs`。
- **修改：** `Assets/Game/Scripts/Core/GameRulesEngine.cs`、`Tools/CoreTestRunner/Program.cs`。

- [ ] 注册 `LanMatch_RejectsCrossSeatAndRepeatedAction`、`LanMatch_ViewAndPrivateEventsAreSeatScoped`、`LanMatch_BatchChoiceDoesNotChangeHandsBeforeCommit`、`LanMatch_TimeoutAndDropUseAiAtDifferentScope`、`LanMatch_EndToEndTwoHumansTwoAi`。
- [ ] `LanMatchHost` 用真人座位的 `LanRemotePlayerAgent` 与现有 `MemoryAIPlayerAgent` 启动同一规则引擎。从两真人两 AI 做起，主机本地输入也走同一有效性边界。房主创建新局时一次确定四个角色编号，写入座位视图；客户机不交换模型原文件、不自行抽角色，也不接收发牌种子。
- [ ] `LanSeatViewProjector` 白名单投影座位、角色编号、手牌数量、己方牌及可合法看见的牌、公开桌区与终局。原始 `GameState`、引擎 `GameEvent`、真实卡实例 ID、随机种子、非接收者的技能正文和推理提示不进入线协议。稳定的可见槽位与临时选择编号分开；换牌前后不靠完全相同的隐藏卡编号暴露流向。
- [ ] `LanDecisionWindow` 保存 `RoundId / DecisionId / SeatId / Deadline`、该席选择白名单与已提交记录。按连接反查座位，不相信客机自报席号。拒绝错误回合、重复、已过期和未提供的选项，保持原等待状态；靠时钟做 60 秒测试，不让自动化真实等待一分钟。
- [ ] 班长先选目标，双方后并行选；新闻部对规则认定的参与者并行发窗口。现有单人逐步回调保持原行为；联机接入批量决策入口时，从同一结算前的权威状态冻结合法选项，全部窗口先登记后才派发，按席位缓冲选择。截止时只为缺席的选择运行 AI；等全部有效后才修改手牌，依原规则一次结算。测试发送相反的提交顺序，最后牌面和公开事件一致，提交过程中其他席看不到选牌、确认顺序或私密身份。
- [ ] 私密展示投递到对应席即可继续，不要求确认阻塞全桌。对真正须提交的步骤（如大小姐返还或外星人回应）抽象为正常窗口，不给第三方发送私密提示或选项，也不公开谁在回应。掉线时结束该连接并让 AI 接管本局剩余动作；单次超时只补一次，不更改真人计分资格。
- [ ] 运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- LanMatch_RejectsCrossSeatAndRepeatedAction LanMatch_ViewAndPrivateEventsAreSeatScoped LanMatch_BatchChoiceDoesNotChangeHandsBeforeCommit LanMatch_TimeoutAndDropUseAiAtDifferentScope LanMatch_EndToEndTwoHumansTwoAi`。另做 3+1、4+0，并模拟房主关房与客户机掉线；检查全局不会出现挂起决策或多次发奖。

## 任务 B4：房间入口、3D 牌桌、决策展示和结算

- **创建：** `Assets/Game/Scripts/UI/LanRoomPanel.cs`、`Assets/Game/Scripts/Presentation/LanTabletopSession.cs`。
- **修改：** `Assets/Game/Scripts/UI/MainMenuController.cs`、`Assets/Game/Scripts/UI/GameHUDController.cs`、`Assets/Game/Scripts/UI/SkillPromptModal.cs`、`Assets/Game/Scripts/UI/EndgameOverlayController.cs`、`Assets/Game/Scripts/Presentation/TabletopDirector.cs`、`Assets/Game/Scripts/Presentation/TableSlotLayout.cs`、`Assets/Game/Scripts/Presentation/TableRaycastController.cs`。

- [ ] 主菜单增加「局域网联机」并复用现有美术组件。房间列表显示模式、人数和限制；建房选自由或积分、积分填写目标分。在等待室展示可开的前提、真人座位与积分榜，房主操作才会显示开始、踢人及可勾选的拉黑框。满员、版本不符、拉黑和房间失效都有中文反馈。
- [ ] 用 `LanTabletopSession` 保存本机玩法投影、当前决策请求与跨场景连接句柄，将本机逻辑座位映射到正下方。左、对面、右三个位放对应座位分配的模型，手牌锚点、点击目标、疑犯牌位置、名字、日志和动画使用同一映射。网络层提交真实逻辑座位关联的临时选项，不直接把视觉座位传回去。
- [ ] 局内只在本机有合法窗口时开点击，倒计时由主机发出的窗口和剩余时长显示。动画前置阶段不计时；动画就绪有上限，不让卡住的客机无限阻塞。普通旁观者只看公开操作，对私密选择仅显示中性等待提示；查验结果留在本机手账。
- [ ] 终局显示牌局结果及本房排名；自由模式返回同房，积分赛未结束回同房等待原参赛者，达到终点时显示总冠军并关闭开局入口。主机关闭房间时回房间列表并提示，联机全过程不读写单人存档与战绩。
- [ ] 在团结中验证两张场景可加载、角色预制体有效、不同本机坐标正确、各技能弹窗可提交，单人模式仍可开局和继续存档。源资源引用未改变时不要重建整张牌桌场景。所有界面变化都先用真实消息驱动，不靠手写假对局替代。

## 任务 B5：可交付验收

- [ ] **同机自动化：** 运行全部核心与联机测试；记录版本、样本数和失败日志。额外验证断线超时、并行超时与单次结算不死锁；改动前后的既有单人规则测试全部保留。
- [ ] **同机双实例：** 用两份不同客户端标识启动房主和客机，跑完一局、回到原房间并再开一局；检查两端角色映射和结算一致，客机消息里没有不该出现的暗牌。
- [ ] **双电脑 Windows 局域网：** 两台安装同一构建，A 创建、B 的游戏列表自动出现、点击加入。不输 IP；2+2 打完并按规则加分，接着验证名单锁定、自由房换人以及主机退出时返回列表。没有第二台设备时标记“真实局域网未验收”，不把回环、编辑器编译或同机双进程当作同网成功。
- [ ] **整理提交：** 角色代码及授权允许的资源、网络与测试、Unity 接入分别做中文提交。记录构建是否含限定本地使用的模型；未授权素材不合入对外构建。仅在用户明确要求时合并 `master` 或推送。
