# 《冰冷的她醒来之前》强对抗 AI 实施计划

> **归档说明：**这是原 16 张牌版本的实施计划，用于回溯观察隔离和终局推演的设计。它不是当前 24 张牌官方四人局的实现依据；证据门槛和阵营收益见[证据优先的人机策略](../specs/2026-11-24-evidence-first-ai-design.md)。

> **执行约束：**实施时逐任务推进，并在每项修改前先写会失败的测试、确认失败原因，再实现最小改动。建议使用 `subagent-driven-development` 逐任务复核；也可使用 `executing-plans` 分批执行。不得把 `MemoryAIPlayerAgent` 的兼容外壳误当成 AI 策略边界，策略只允许接收观察 DTO。

**目标：**在既有 4 人、16 张牌和 1→5 终局规则下，让三名人机基于各自合法信息尽量提高进入终局胜者名单的概率；推演使用真实规则流程，不读取真实隐藏牌。

**架构：**`GameRulesEngine` 继续拥有真实状态并负责裁定。`MemoryAIPlayerAgent` 保留现有 `IPlayerAgent` 外观，充当受信任的适配层，将回调输入转换为不含真实隐藏牌的不可变 `PlayerObservation`，再委托给只依赖观察模型的策略。策略用固定预算对受约束的隐藏局面采样，并在隔离的 `GameRulesEngine` 实例中复用真实规则走到真实终局；非根模拟玩家只取得各自视角。所有主行动和技能续选均以 `VictoryResolver.Resolve` 的获胜者名单作为收益。

**技术栈：**Unity/团结引擎纯 C# 核心、C# 9、现有 `Tools/CoreTestRunner`（.NET 9）；不增加外部 NuGet 依赖，不修改场景和美术。

---

## 文件与边界

| 文件 | 职责 |
| --- | --- |
| `Assets/Game/Scripts/Core/AIObservation.cs` | 只含复制后的玩家观察、观察卡牌/座位/公开记录、匿名选择 token、策略接口和 AI 返回 DTO；不得引用 `GameState`、`CardInstance` 或 `PlayerKnowledgeTracker`。 |
| `Assets/Game/Scripts/Core/PlayerObservationFactory.cs` | 受信任边界：从真实状态和**仅当前玩家**的知识记录构造白名单观察；将本次请求 token 映射回内部卡牌 ID。 |
| `Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs` | 继续实现 `IPlayerAgent` 以兼容 `HumanPlayerAgent`、`TabletopDirector` 和规则引擎；仅负责适配，不保留策略评分或隐藏信息推演。 |
| `Assets/Game/Scripts/Core/MemoryAIStrategy.cs` | 只实现 `IAIPlayerPolicy`；消费观察、 profile 和受控搜索服务，不读取原始事件、全局记忆或真实状态。 |
| `Assets/Game/Scripts/Core/HiddenInformationSampler.cs` | 按牌组多重集合、合法位置容量和当前 AI 观察约束生成假设局面；不读取任何非观察者的真实私有知识值。 |
| `Assets/Game/Scripts/Core/OpponentBeliefModel.cs` | 从公开行动和每个假设局面生成各对手的视角与有界理性 rollout 行为；对手策略永远不收取样真实全局状态。 |
| `Assets/Game/Scripts/Core/AIOutcomeSearch.cs` | 公用 determinization、候选比较、固定搜索预算和真实终局收益；生产策略入口和离线诊断使用同一实现。 |
| `Assets/Game/Scripts/Core/GameRulesEngine.cs` | 继续作为正式对局与模拟对局的唯一规则执行器；将决策回调闭包改为可复制的运行时待处理检查点；只在当前活跃决策中允许恢复，不把它写入回合结束存档；不建立平行技能裁定器。 |
| `Assets/Game/Scripts/Core/GameState.cs` / `GameEvents.cs` / `RulesDecisionCheckpoint.cs` | GameState 保存不含暗牌类型或 ID 的结构化公开历史；运行时引擎检查点独立克隆且不进入 turn-boundary 存档；raw `GameEvent.IntPayload` 不传入策略。 |
| `Assets/Game/Scripts/Core/PlayerKnowledgeTracker.cs` | 保持按真实内部实例追踪已知类型；只在牌身份确实变为不确定时失效，不因仍可追踪的原牌移动而清空整手知识。 |
| `Assets/Game/Scripts/Core/MatchSnapshot.cs` / `Assets/Game/Scripts/Data/SaveDataModels.cs` / `Assets/Game/Scripts/Data/SaveManager.cs` | 按原格式持久化内部实例 ID以兼容续局，新增公开历史及独立于发牌随机数的 AI 策略 seed/决策序号；AI DTO 不暴露内部 ID；兼容旧存档默认值。 |
| `Tools/CoreTestRunner/Program.cs` | 加入边界反射测试、受约束采样测试、规则模拟对照、固定策略局面和全局压力测试；继续使用现有 csproj 通配链接 Core 源码。 |
| `Tools/CoreTestRunner/AIBenchmark.cs`（新建） | 运行可重复的新旧策略对照，轮换座位，输出胜者名单命中率、实际 outcome 分布与搜索耗时分位数，不将单个胜率门槛冒充正确性证明。 |

不修改 `Assets/Game/Scripts/UI/HumanPlayerAgent.cs` 或 `SkillPromptModal.cs` 的人类操作契约。`TabletopDirector` 当前直接保存 `MemoryAIPlayerAgent[]` 且读取 `LastReasoningHint`；适配层必须保留这些兼容成员，若实现时改变成员名，需在同一任务同步改导演并跑 Unity C# 编译检查。

## Task 1：建立旧 AI 对照基线和策略测试夹具

**文件：**
- 修改：`Tools/CoreTestRunner/Program.cs`
- 新建：`Tools/CoreTestRunner/AIBenchmark.cs`
- 参考：`Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs`、`VictoryResolver.cs`

- [ ] **步骤 1：先写固定种子的对照测试**

在测试 runner 注册 `AI_Baseline_ReportsOutcomesAndPreservesDeckAcrossSeeds`，通过 `Type.GetType("CoreTestRunner.AIBenchmark, CoreTestRunner")` 验证基准入口存在；缺失时用 `Assert.IsTrue(type != null, ...)` 报红，确保测试项目先能编译和执行。基准实现后对种子 `1..100` 创建四名现有人机并断言进入终局、`TurnCount <= MaxTurnLimit`、`TotalCardCount() == 16`；输出 outcome 与各席胜者名单次数，不写胜率硬门槛。

- [ ] **步骤 2：运行测试并确认红灯只来自新基准入口缺失**

运行：

```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj --configuration Release
```

预期：runner 编译并运行成功；新 reflection 用例以“`AIBenchmark` 类型不存在”的断言失败，不允许将编译失败作为红灯。既有测试输出作为原始基线。

- [ ] **步骤 3：添加只负责运行和统计的基准入口**

实现 `AIBenchmark.RunLegacy(seedStart, matchCount)`：复用现有的 `CreateDefault` profile 与 `MemoryAIPlayerAgent`，调用 `StartNewMatch(... autoRunFirstTurn: true)`，按 `VictoryResolver` 实际终局结果累计 outcome、四席进入 `WinnerPlayerIds` 的次数以及回合数。统计只写标准输出，不改变规则状态，不下载依赖。

- [ ] **步骤 4：重跑全套离线测试并保存本机基准输出**

运行相同命令。预期：既有规则、技能、记忆与快照测试全通过；新增 100 局没有异常、死锁或牌数漂移。输出只作为后续新旧对照基线，不把随机结果写成硬编码断言。

- [ ] **步骤 5：提交本任务文件**

```powershell
git add Tools/CoreTestRunner/Program.cs Tools/CoreTestRunner/AIBenchmark.cs
git commit -m "test: 建立人机策略对照基线"
```

## Task 2：定义无真实状态引用的观察模型和策略接口

**文件：**
- 新建：`Assets/Game/Scripts/Core/AIObservation.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：先写策略边界反射测试**

新增 `AIObservation_PolicyContractContainsNoAuthorityStateTypes`。通过 `Type.GetType("ColdHer.Core.IAIPlayerPolicy, CoreTestRunner")` 获取待建类型并断言非空，然后检查所有参数/返回类型，以及 `PlayerObservation` 和嵌套 DTO 的字段/属性类型图；禁止出现 `GameState`、`PlayerSeatState`、`CardInstance`、`PlayerKnowledgeTracker`、`PrivateRevealInfo`、`GameEvent` 或包含这些类型的集合/数组。缺类型时测试须以断言失败而不是编译失败。

- [ ] **步骤 2：运行测试确认缺类型失败**

运行全套 `dotnet run`。预期：测试执行到新用例并报告 `IAIPlayerPolicy`/`PlayerObservation` 缺失，不能把编译器错误当成正确红灯。

- [ ] **步骤 3：加入只读 DTO 与固定契约**

在 `AIObservation.cs` 定义 `PlayerObservation`、`ObservedPlayer`、`ObservedCard`、`ObservedPublicAction`、`ObservedChoiceOption`、`ObservedTurnAction`、`IAIPlayerPolicy`。所有集合由构造函数复制并以 `IReadOnlyList<T>` 暴露；不得保留输入 list 引用。

字段白名单：玩家 ID、当前回合 ID、回合计数、阈值、当前 AI 自己的手牌（每张含本次决策 token 和牌型）、所有公开正面牌、每位玩家手牌数与公开怀疑牌数、暗置区槽位数/顺序、只有当前观察者合法知道的牌型、当前请求的合法候选、当前决策阶段及公开的技能上下文、可见的结构化公开历史和当前观察者自己获知的优等生回应。暗置未知牌不得出现 `CardType`、点数、真实 `InstanceId`；历史记录不得放置暗牌实例 ID、暗牌类型、私密查看内容或完整 `GameEvent`。

`IAIPlayerPolicy` 的主回合、目标、手牌、区域牌及外星人回应方法一律只接受 `PlayerObservation` 和独立请求 DTO，并通过回调返回 DTO/token；`NotifyPrivateInfo` 如需保留，只接收同样不含卡牌对象的 `ObservedPrivateInfo`。

- [ ] **步骤 4：运行边界测试和全套规则回归**

运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj --configuration Release`。预期：策略接口反射无禁用类型；尝试修改原始输入 list 不改变已构造的观察；全套测试通过。

- [ ] **步骤 5：提交本任务文件**

```powershell
git add Assets/Game/Scripts/Core/AIObservation.cs Tools/CoreTestRunner/Program.cs
git commit -m "feat(ai): 定义受限玩家观察模型"
```

## Task 3：建立受信任适配层、匿名 token、公开历史与记忆边界

**文件：**
- 新建：`Assets/Game/Scripts/Core/PlayerObservationFactory.cs`
- 新建：`Assets/Game/Scripts/Core/PublicActionRecord.cs`
- 修改：`Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs`
- 修改：`Assets/Game/Scripts/Core/GameRulesEngine.cs`
- 修改：`Assets/Game/Scripts/Core/GameState.cs`
- 修改：`Assets/Game/Scripts/Core/PlayerKnowledgeTracker.cs`
- 修改：`Assets/Game/Scripts/Core/MatchSnapshot.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：添加隐藏实例 ID 泄漏测试**

新增 `Observation_HiddenCardTokenCannotResolveToInternalInstanceId` 与 `Observation_DoesNotExposeStableHiddenCardIds`。在观察卡、候选项、公开历史和嵌套对象字段中遍历断言只存在本次请求 token，不含真实 `InstanceId`，也不能用 token 查询内部 ID；同时以变换测试改变未知卡内部 ID、保持观察相同，断言策略输入相同。内部 ID 保持现有存档兼容性，不重编号牌组。

- [ ] **步骤 2：运行测试确认策略可读取真实身份**

运行全套 `dotnet run`。预期：测试在新行为断言处失败，不因测试代码异常而失败。

- [ ] **步骤 3：实现只做白名单复制的观察工厂和回调 token 映射**

`PlayerObservationFactory.CreateTurn/Target/Hand/Zone/Bluff` 接受规则层传入的状态，但只返回 DTO；工厂为**单次回调**创建 token-to-instance 映射，并把 AI 返回 token 映射回原 `IPlayerAgent` 回调需要的内部 ID。回调执行后丢弃映射。目标玩家 ID 只从规则引擎合法候选中复制。AI 策略类不保存工厂或真实状态引用。

使 `MemoryAIPlayerAgent` 继续实现 `IPlayerAgent`，在每个方法中同步构造 DTO、调用 `IAIPlayerPolicy`，再校验 token 只属于本次请求；非法或缺失响应返回规则层提供的合法第一候选，且记录一次策略错误供测试发现。保留 `PlayerId`、`Profile` 和 `LastReasoningHint` 以兼容 `TabletopDirector`。

- [ ] **步骤 4：记录白名单公开历史，不更改内部 ID**

保留 `CardSpec.CreateStandardDeck` 和现有快照中的真实 `InstanceId`，不额外随机重编号。安全由 `PlayerObservationFactory` 不暴露稳定 ID 保证。`GameState` 增加类型化公开历史，`MatchSnapshot` 深拷贝历史；runtime checkpoint 不写入回合边界 snapshot，因为现有保存时机在 `FinishTurn` 之后，旧存档继续使用默认迁移。仅记录行动者、回合、公开牌型（仅正面公开时）、公开目标和公开动作种类；调和/怀疑暗牌的牌型及 ID、`NewsPassed.IntPayload`、`TopStudentResolved.IntPayload`、`PrivateRevealInfo` 内容不得入历史。

- [ ] **步骤 5：按卡牌身份更新记忆，不整手误清**

增加 `Knowledge_KnownCardSurvivesObservedUnchangedTransfer` 与 `Knowledge_ReplacementInvalidatesOnlyUncertainIdentity`。对班长/新闻部等规则可确认原牌身份及去向的移动，保留该卡的 `InstanceId -> CardType` 约束；只有槽位换入未知牌、牌离开可追踪区或规则无法确认身份时，才忘记对应卡记忆。其他无关已知卡不得被清空。优等生回应按“触发技能 + 当时结果”的公开/私密可见范围保留为历史证据；移动后不能把过往回应误读成玩家当前持有犯人。

- [ ] **步骤 6：运行隐私与记忆用例及全套回归**

运行全套 `dotnet run`。预期：同种子发牌与旧 snapshot 往返兼容、牌数仍为 16；代理观察不含真实 ID；News、班长交换、大小姐替换、归宅部换牌现有规则测试不回归；知识只在身份不确定处失效。

- [ ] **步骤 7：提交本任务文件**

```powershell
git add Assets/Game/Scripts/Core/PlayerObservationFactory.cs Assets/Game/Scripts/Core/PublicActionRecord.cs Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Assets/Game/Scripts/Core/GameState.cs Assets/Game/Scripts/Core/PlayerKnowledgeTracker.cs Assets/Game/Scripts/Core/MatchSnapshot.cs Tools/CoreTestRunner/Program.cs
git commit -m "feat(ai): 隔离人机观察与暗牌身份"
```

## Task 4：实现受约束的隐藏牌采样和对手信念

**文件：**
- 新建：`Assets/Game/Scripts/Core/HiddenInformationSampler.cs`
- 新建：`Assets/Game/Scripts/Core/OpponentBeliefModel.cs`
- 修改：`Assets/Game/Scripts/Core/AIObservation.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：先写牌组约束与视角隔离测试**

新增 `Sampler_RespectsDeckMultiplicityKnownTypesAndZoneCapacity`、`Sampler_RejectsImpossibleKnowledgeWithoutReadingTruth`、`Sampler_DoesNotUseOtherPlayersPrivateMemoryValues`。对同一观察与采样种子多次生成假设局，逐一核对 16 张固定牌份数、公开牌、己方手牌、当前观察者已知牌、区域容量、犯人禁主动/禁放怀疑区等可检验约束。将非观察者私有知识值更换但保持公开信息及当前观察不变时，样本计数和分布必须相同。约束无解时返回明确 `SamplingFailure`，不得读取原状态补洞。

- [ ] **步骤 2：运行测试确认 sampler 缺失而测试可执行**

运行全套 `dotnet run`。预期：新断言因 sampler 类型不存在失败；没有测试编译错误。

- [ ] **步骤 3：构造未知槽位并对牌型多重集合无放回采样**

`HiddenInformationSampler.Sample(PlayerObservation observation, Random random, int sampleCount)` 只接收观察 DTO 和策略侧 RNG。固定自己的手牌和可见正面牌；从 16 张标准牌多重集合扣除这些牌以及该观察者确认的已知约束，再为未知手牌、调和槽及怀疑槽分配牌型。槽位数和位置来自观察，绝不能读取隐藏 `CardInstance.Type/Value`。重复拷贝牌按 `CardSpec.CopiesInFourPlayer` 计数；候选分配违反任一已知牌或牌数约束则拒绝重采，不进行有放回抽样。

- [ ] **步骤 4：建模对手自己的观察而非传递样本全知状态**

`OpponentBeliefModel` 输入公开行动历史和单个假设世界，为每位对手构造只包含其自己可能知道的信息的模拟观察。公开可确认的正面牌、手牌数量、怀疑数量可直接使用；其他玩家真实 `PlayerKnowledgeTracker` 的类型值绝不可读取。若公开历史只表明某玩家发动了私密查看技能而当前观察者不知道查看结果，就在假设世界里采样对手可能看见的内容；记录“此可能信息”而不是把真实对局该座位的 tracker 值注入。采用 profile 有界理性 softmax/权重策略，所有对手只运行轻量 rollout 策略，不递归启动完整搜索。

- [ ] **步骤 5：检验可复现、信息隔离与无解降级**

同观察、同策略 RNG 种子得到字节序一致的采样结果；改变其他玩家私有 tracker 不改变结果；让互相矛盾的已知约束进入测试时得到 `SamplingFailure` 并由调用方走快速评分，不抛异常、不回退到真实隐藏牌。

运行全套 `dotnet run`，预期采样分布统计符合牌组份数，规则测试全通过。

- [ ] **步骤 6：提交本任务文件**

```powershell
git add Assets/Game/Scripts/Core/HiddenInformationSampler.cs Assets/Game/Scripts/Core/OpponentBeliefModel.cs Assets/Game/Scripts/Core/AIObservation.cs Tools/CoreTestRunner/Program.cs
git commit -m "feat(ai): 增加受约束的隐藏牌采样"
```

## Task 5：把回合请求改为可恢复的决策检查点

**文件：**
- 新建：`Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs`
- 修改：`Assets/Game/Scripts/Core/GameRulesEngine.cs`
- 修改：`Assets/Game/Scripts/Core/GameState.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：先测试检查点复制和单次恢复**

新增 `RulesDecisionCheckpoint_CloneCopiesCandidatesAndContinuationData` 与 `Simulation_TurnActionCheckpointResumesExactlyOnce`。测试使用现有 `CreateCustomEngine` 和 `ScriptedAgent`：暂停于主行动请求，复制检查点，分别给副本不同合法选择，断言彼此不改变候选、恢复一次只移动一张牌、第二次恢复返回“无待处理请求”而不重复出牌。当前 checkpoint 实现尚不存在时，测试须通过测试 runner 执行并以 `Type.GetType("ColdHer.Core.RulesDecisionCheckpoint") == null` 的断言失败，避免用编译失败当红灯。

- [ ] **步骤 2：运行测试确认行为红灯**

运行：

```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj --configuration Release
```

预期：只有两个新断言报告待实现类型/能力缺失；现有规则测试仍运行并呈现原有基线。

- [ ] **步骤 3：定义纯数据检查点和克隆**

定义 `PendingDecisionKind`、`RuleContinuationKind`、`RulesDecisionCheckpoint`。检查点只保存恢复规则流程所需字段：请求种类、续接种类、当前 actor/target/source owner、相关真实内部 card ID、已完成的公开选择、合法候选快照、可跳过标志及 `ZonePickContext` 深拷贝。不得存储委托、`IPlayerAgent`、Unity 对象或策略对象。`Clone()` 复制所有列表和 option，不共享可变引用。

- [ ] **步骤 4：先迁移主行动，再迁移回合开始感染取牌**

在 `GameRulesEngine` 中新增 `_pendingDecision`、`CreatePendingDecisionSnapshot()`、`RequestPendingDecision()`、`ResumePendingDecision(...)`。将 `RequestValidTurnAction` 改为创建 `TurnAction` checkpoint；AI/人类回调只提交结果，之后由 continuation switch 调用现有 `ValidateTurnAction` 和 `ExecuteTurnAction`。将 `CheckInfectedStartOfTurn` 的区域选牌请求迁移到 `InfectionPick` continuation；应用选择后只触发一次并继续 `ProceedAfterStartEffects`。候选校验及实际牌移动仍调用原规则方法。

- [ ] **步骤 5：运行主回合/感染恢复回归**

运行全套 `dotnet run`。预期：复制后的待处理主行动可独立恢复；感染者跳过/取牌各自只解决一次；既有 `Rules_Infected_*`、非法犯人和 100 局无死锁测试通过。

- [ ] **步骤 6：提交检查点核心**

```powershell
git add Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Assets/Game/Scripts/Core/GameState.cs Tools/CoreTestRunner/Program.cs
git commit -m "refactor(core): 将回合请求保存为决策检查点"
```

## Task 5.1：迁移班长和大小姐的多步换牌流程

**文件：**
- 修改：`Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs`
- 修改：`Assets/Game/Scripts/Core/GameRulesEngine.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：先写多阶段恢复失败测试**

新增 `Simulation_MonitorRestoresBetweenTargetAndBothHandPicks` 与 `Simulation_YoungLadyRestoresBeforeReturnChoice`。班长测试逐步在选目标、actor 选牌、target 选牌三阶段克隆/恢复 checkpoint，并比较最终双方手牌多重集合；大小姐测试在抽牌后、归还选择前恢复，断言同一随机抽中的卡仍为待归还观察结果且目标手牌只变更一次。

- [ ] **步骤 2：运行测试确认技能 continuation 尚缺失**

运行全套 `dotnet run`，预期失败集中在恢复阶段重播/丢失班长或大小姐待处理选择。

- [ ] **步骤 3：将 Monitor 和 YoungLady 各请求改为 checkpoint 阶段**

为班长定义 `MonitorTarget`、`MonitorActorHand`、`MonitorTargetHand` continuation；为大小姐定义 `YoungLadyTarget`、`YoungLadyReturnHand` continuation。每次响应先将选定目标/卡槽 token 对应的内部 ID写回独立 checkpoint，再请求下一阶段；随机抽牌结果保存为内部 continuation 数据，恢复时不得重抽。最终仍执行现有 `Knowledge` 更新、所有权迁移与事件发布。

- [ ] **步骤 4：运行两技能完整原规则回归**

运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj --configuration Release`。预期现有 `Rules_Monitor_*` 与 `Rules_YoungLady_*` 通过，恢复场景无多次抽牌、双重交换或多发事件。

- [ ] **步骤 5：提交本任务**

```powershell
git add Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Tools/CoreTestRunner/Program.cs
git commit -m "refactor(core): 保存班长和大小姐技能续接点"
```

## Task 5.2：迁移新闻部和优等生私密回应流程

**文件：**
- 修改：`Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs`
- 修改：`Assets/Game/Scripts/Core/GameRulesEngine.cs`
- 修改：`Assets/Game/Scripts/Core/PlayerKnowledgeTracker.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：先写同步选牌与私密回应恢复测试**

新增 `Simulation_NewsPicksAreHiddenUntilAllFourSelectionsComplete` 和 `Simulation_TopStudentAlienResponseResumesWithoutDuplicateReveal`。新闻部前 0~3 个选择完成时，其他观察者手牌/历史不得出现任何中间传牌；完成第四个选择后才同时应用四次传递。优等生测试在外星人回应前后分别恢复，断言回应只询问一次、只向技能发动者写入回应记忆，最后的私密 reveal 与 `TopStudentResolved` 各发生一次。

- [ ] **步骤 2：运行测试确认当前闭包不能恢复阶段**

运行全套 `dotnet run`，预期两项新断言因中间选择或回应状态不能复制而失败。

- [ ] **步骤 3：实现新闻部 gather-then-apply 检查点**

定义 `NewsCollectChoice` 与 `NewsApplyPasses` continuation。每位玩家只针对其当前手牌收到一次选择请求；中间选项留在内部 checkpoint，不改任何座位手牌、不发布包含卡牌 ID 的公开记录；第四份选择收齐后按规则顺时针同时执行并统一更新观察者记忆。

- [ ] **步骤 4：实现优等生/外星人回应检查点**

定义 `TopStudentAlienBluff` 与 `TopStudentRevealToUser` continuation。将真实回应该事件的 actor、回应者与当前 responder 集合放在受信任 checkpoint；外星人 AI 仅收到自身是否持有外星人的授权决策视图，技能发动者只收到允许的回应列表。样本模拟可重建候选世界的回应结果，不能从当前正式局其他座位私有 tracker 取值。检查点恢复时不得重复调用回应者或重复写私密信息。

- [ ] **步骤 5：运行 News/TopStudent、记忆和规则回归**

运行全套 `dotnet run`。预期现有 `Rules_News_*`、`Rules_TopStudent_*`、knowledge 序列化测试通过，延迟公开测试证明前三份新闻部选择不可观察。

- [ ] **步骤 6：提交本任务**

```powershell
git add Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Assets/Game/Scripts/Core/PlayerKnowledgeTracker.cs Tools/CoreTestRunner/Program.cs
git commit -m "refactor(core): 保存新闻部与优等生决策阶段"
```

## Task 5.3：迁移查验、拾取、换区和怀疑转移技能

**文件：**
- 修改：`Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs`
- 修改：`Assets/Game/Scripts/Core/GameRulesEngine.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：先写每个待处理选择点可恢复测试**

新增 `Simulation_BookAndDisciplineRestorePrivateAcknowledgement`、`Simulation_HealthCareRestoreBeforeFaceUpPick`、`Simulation_HomeGoerRestoresBetweenZoneAndHandPick`、`Simulation_AccompliceRestoresBetweenSourceAndDestination`。分别在查验确认、风纪目标选择、保健委员正面牌选择、归宅部调和槽/手牌选择、共犯怀疑来源/目标选择前恢复；断言技能不重复发动、候选范围相同、牌与私密记忆变化次数正确。

- [ ] **步骤 2：运行测试确认其 continuation 还使用不可克隆闭包**

运行全套 `dotnet run`，预期新用例按各技能待恢复阶段失败，不因编译器错误失败。

- [ ] **步骤 3：把 Book、Discipline、HealthCare、HomeGoer、Accomplice 改为显式阶段**

每个阶段生成对应 `RuleContinuationKind`、actor 专属 `PlayerObservation` 之前先构造规则层 checkpoint。私密确认阶段恢复时只重发当前应由 actor 看到的那一条 reveal；区域牌候选保留规则内部槽位，观察 DTO 仍仅获匿名 token。归宅部允许跳过只有在原规则 `allowSkip` 为真时才进入候选；共犯先固定合法怀疑牌 source，再在与 source 不同的玩家中选择 destination。所有卡牌移动、延迟效果取消及 `Knowledge` 维护继续调用现有逻辑。

- [ ] **步骤 4：审计 `GameRulesEngine` 不再将决策后的唯一续接保存在 agent 回调闭包**

运行 `rg -n '_agents\\[.*\\]\\.Request|NotifyPrivateInfo' Assets/Game/Scripts/Core/GameRulesEngine.cs`。预期每个调用点均经过 `RequestPendingDecision` 并关联一个 continuation；没有未迁移的策略回调路径。游戏事件门控继续保留原表现层顺序，但不得作为 AI 观察来源。

- [ ] **步骤 5：运行五种技能的恢复与旧规则回归**

运行全套 `dotnet run`。预期 `Rules_Book_*`、`Rules_Discipline_*`、`Rules_HealthCare_*`、`Rules_HomeGoer_*`、`Rules_Accomplice_*` 均通过，私密 reveal/知识状态不泄漏到无权座位。

- [ ] **步骤 6：提交本任务**

```powershell
git add Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Tools/CoreTestRunner/Program.cs
git commit -m "refactor(core): 显式保存信息与转移技能续接"
```

## Task 5.4：从任一 AI 决策点恢复真实引擎模拟

**文件：**
- 新建：`Assets/Game/Scripts/Core/SimulationAgentFactory.cs`
- 新建：`Assets/Game/Scripts/Core/RootActionOverridePolicy.cs`
- 修改：`Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs`
- 修改：`Assets/Game/Scripts/Core/GameRulesEngine.cs`
- 修改：`Assets/Game/Scripts/Core/AIObservation.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：先写真实引擎 continuation 等价测试**

新增 `Simulation_RestoresEveryDecisionKindWithoutRepeatingPreviousStage`、`Simulation_SameStateAndChoicesMatchRealRuleEngine`、`Simulation_RunsToActualTerminalCondition`、`Simulation_DoesNotMutateLiveStateKnowledgeOrRuleRandom`。对每个 `PendingDecisionKind` 用同一完整状态、检查点、规则 RNG、候选序列，分别驱动连续正式引擎与克隆引擎到真实终局；比较每个座位各区卡牌多重集合、回合数、`VictoryResolver.Resolve` 的 outcome/胜者集合、`TotalCardCount()`。断言根候选只覆盖恢复后的第一次决策，之后所有选择均由 rollout agents 给出。

- [ ] **步骤 2：运行测试确认恢复入口缺失**

运行全套 `dotnet run`，预期在新引擎与克隆引擎一致性行为断言失败。

- [ ] **步骤 3：添加运行时决策检查点捕获和恢复入口**

`GameRulesEngine.CreatePendingDecisionSnapshot()` 返回内部深拷贝；`RestoreAtDecisionPoint(stateClone, knowledgeClone, checkpointClone, agents, ruleSeed)` 只安装克隆数据和待处理决策，不自动重播此前公告、摸牌、知识更新或动作。`ResumePendingDecision(choice)` 验证请求 kind 后进入相应 continuation。模拟引擎不订阅 `OnGameEvent` / `OnGameEventGate`，正式引擎仍完整使用原 gate 和事件顺序。

- [ ] **步骤 4：覆盖根候选并由正式规则继续到终局**

`RootActionOverridePolicy` 只在目标 actor 对应 checkpoint 消费一次根候选。由回调局部 token 根据观察选项顺序映射到每个 sampled world 的槽位；策略端不接触真实实例 ID。其后当前 AI 和对手都只依据各自重建的观察使用轻量 rollout policy。每个分支新建 `GameRulesEngine`，不共享正式 `GameState`、tracker、规则 RNG 或策略 RNG。

- [ ] **步骤 5：只以真实终局胜者名单计分**

对局必须由原 `CheckEndgameCondition` 到达 `Endgame`；收益等于 `LastEndgameResult.WinnerPlayerIds.Contains(rootPlayerId)`。如超过设计回合上限却未结束，报告 rollout 健全性错误并丢弃样本，不构造假身份或提前调用裁决器。游戏规则随机、AI 策略随机各自使用副本/独立 RNG。

- [ ] **步骤 6：运行所有 checkpoint 阶段对照和既有测试**

运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj --configuration Release`。预期各阶段克隆恢复不重播已完成操作，真实/模拟使用等价输入时终局一致，正式局 `State`/知识/下一次规则随机结果完全不变。

- [ ] **步骤 7：提交模拟入口**

```powershell
git add Assets/Game/Scripts/Core/SimulationAgentFactory.cs Assets/Game/Scripts/Core/RootActionOverridePolicy.cs Assets/Game/Scripts/Core/RulesDecisionCheckpoint.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Assets/Game/Scripts/Core/AIObservation.cs Tools/CoreTestRunner/Program.cs
git commit -m "feat(ai): 从真实规则决策点运行局面模拟"
```
## Task 6：以终局胜者命中率搜索主回合动作

**文件：**
- 新建：`Assets/Game/Scripts/Core/AIOutcomeSearch.cs`
- 修改：`Assets/Game/Scripts/Core/MemoryAIStrategy.cs`
- 修改：`Assets/Game/Scripts/Core/AIObservation.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：编写必胜/必败反事实测试**

新增 `AI_Search_ChoosesCertainStudentThresholdWin`、`AI_Search_PreservesCriminalWhenDoubtTieWins`、`AI_Search_DoesNotSendConfirmedAlienToUniqueDoubtLead` 与 `AI_Search_OptimizesInfectedPreservationFailure`。每个测试构造只提供给 AI 合法观察的局面，再断言被选动作的模拟胜者命中率不低于明确劣于它的候选；学生调和值“差一分而唯一合法高分牌可补足”的场景必须选择补足；犯人局面优先保留可导致不被监禁的平票；学生确定知道外星人时不得把它推成唯一高怀疑者；感染者局面在可控时降低调和失败风险。测试固定策略种子，不断言无关的台词或牌 token 数值。

- [ ] **步骤 2：运行测试确认旧权重策略不能满足新合同**

运行全套 `dotnet run`。预期：新场景以行动或收益比较断言失败，测试运行器本身正常。

- [ ] **步骤 3：实现公共 determinization 的有界候选比较**

`AIOutcomeSearch` 枚举每张可打出（排除犯人）手牌上的三种动作，对怀疑动作逐个枚举合法对手。所有候选共用同一批 sampled worlds（common random numbers），对每个根候选累计 `winner-list hit / sampleCount`；并列时依次比较对自己阵营的合作收益、确定性规则启发分、人格微偏置，再用稳定 token 排序，不能添加每候选独立随机噪声。

采用固定的 sample 数、单世界规则回合上限和候选淘汰轮数，先对全候选均匀少量采样，再把剩余预算给领先者及统计不确定性重叠的候选。计时只用于报告，不决定搜索截断，以保证同种子复现。候选无有效样本或预算不足时回退到只读 `PlayerObservation` 的确定性快速策略，绝不访问权威状态。

- [ ] **步骤 4：将三种人格限制在风险及同分取舍**

将旧的 `EvaluateKeepCardValue`、`EvaluateFaceUpSkill`、`EvaluatePreservationPlay`、`EvaluateDoubtPlay` 主回合入口迁至快速 rollout/同分评估，不再以 `PreservationBias` 等倍率覆盖终局收益。林浅更偏向收益方差较低的行动，苏砚更愿意集中怀疑，夏弥在近似胜率时偏向可改变局势的技能；无论人格为何，确定获胜候选不得输给确定败局候选。保留各自 dialogue line 集合，但台词不参与决策。

- [ ] **步骤 5：运行策略反事实和全规则回归**

运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj --configuration Release`。预期固定策略局面成立，所有输出选择通过 `GameRulesEngine.ValidateTurnAction` 的等价候选约束，原有 13 种技能/胜负测试全通过。

- [ ] **步骤 6：提交本任务文件**

```powershell
git add Assets/Game/Scripts/Core/AIOutcomeSearch.cs Assets/Game/Scripts/Core/MemoryAIStrategy.cs Assets/Game/Scripts/Core/AIObservation.cs Tools/CoreTestRunner/Program.cs
git commit -m "feat(ai): 按终局胜率选择主行动"
```

## Task 7：让每项技能续选共享同一胜负目标

**文件：**
- 修改：`Assets/Game/Scripts/Core/AIOutcomeSearch.cs`
- 修改：`Assets/Game/Scripts/Core/MemoryAIStrategy.cs`
- 修改：`Assets/Game/Scripts/Core/AIObservation.cs`
- 修改：`Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`

- [ ] **步骤 1：写所有续选类型的固定局面测试**

分别添加：
- `AI_TargetSelection_ChoosesBestOpponentForMonitorAndDiscipline`；
- `AI_HandSelection_PreservesBestFinalIdentityOrPassesThreat`；
- `AI_ZoneSelection_ComparesInfectionTakeHomeSwapAndSkip`；
- `AI_Accomplice_ChoosesSourceAndDestinationByFinalDoubtTotals`；
- `AI_AlienBluff_ComparesImprisonmentAndSilenceOutcomes`；
- `AI_News_ChoicesDoNotExposeEarlierHiddenSelections`。

用固定状态和候选集合验证班长/风纪目标、班长/新闻部/大小姐传牌、保健委员拾取、感染者取回、归宅部换牌或跳过、共犯转移来源与目的座位、外星人回应；候选点数会改变唯一最高、平票和负分逆转的场景必须按真实 `VictoryResolver` 结果选择。新闻部所有选择在全部候选收齐前不得写入可见状态，策略不能看到先前座位的隐蔽选牌。

- [ ] **步骤 2：运行新用例确认当前续选启发式失败**

运行全套 `dotnet run`，预期新固定局面行为断言失败而测试正常运行。

- [ ] **步骤 3：把目标/手牌/区域牌候选统一交给根选择搜索**

将每项回调候选转成 `ObservedChoiceOption`；对每个候选在同一组假设牌局中覆盖当前待定技能选择，继续调用模拟引擎直至真实终局，并使用与主回合一致的 `WinnerPlayerIds.Contains(PlayerId)` 收益。`allowSkip` 为真时始终把 `Skip` 加入候选；`allowSkip` 为假时不得自行构造跳过。班长/大小姐/新闻部的跨玩家交换只依据规则提供给当前 actor 的选择机会，转入其他 agent 决策时重新构建其自己的观察。

对真实对局中已经公开的当前玩家私密查验结果使用当前观察 DTO；对其他座位可能的私密结果从假设局面和公开技能历史生成潜在记忆，不读其真实 tracker 值。外星人伪装用“回应/沉默”两分支的估计胜者命中率选择，不再用独立固定 `AlienBluffChance` 决定结果；保留该旧字段仅作旧存档读取兼容，不再作为硬决策门槛。

- [ ] **步骤 4：用同一 RNG 账本确保续选、存档可复现**

在 `GameRulesEngine` agent 管理边界增加 AI planner state 导出/恢复：每个 AI 的策略 seed 独立生成、不由 `MatchSeed` 推导，包含单调递增决策序号。由 `CreateSnapshot` 将 planner state 深拷贝写入 `MatchSnapshot`，`RestoreFromSnapshot` 在自动继续前还原；旧快照无该字段时生成一次新独立策略 seed 并保存。`SaveManager` 只透传 snapshot，不将观察或样本世界写入用户存档。

新增 `AI_Search_ReplaysSameObservationAndSeedExactly`、`Snapshot_AIPlannerStateRoundTrips`。同一观察和策略 seed 决策序号得到相同选择与估值；保存/恢复后下一次选择与不中断运行一致；真实发牌 RNG 与 AI sampling RNG 独立。

- [ ] **步骤 5：运行技能、存档、隐私边界全套测试**

运行全套 `dotnet run`。预期上述固定场景通过；现有 `Rules_*`、`Knowledge_*` 与 snapshot roundtrip 无回归；AI 的 reasoning hint 不包含暗牌类型、暗牌值或未授权的其他玩家私密信息。

- [ ] **步骤 6：提交本任务文件**

```powershell
git add Assets/Game/Scripts/Core/AIOutcomeSearch.cs Assets/Game/Scripts/Core/MemoryAIStrategy.cs Assets/Game/Scripts/Core/AIObservation.cs Assets/Game/Scripts/Core/MemoryAIPlayerAgent.cs Assets/Game/Scripts/Core/GameRulesEngine.cs Assets/Game/Scripts/Core/MatchSnapshot.cs Assets/Game/Scripts/Data/SaveDataModels.cs Assets/Game/Scripts/Data/SaveManager.cs Tools/CoreTestRunner/Program.cs
git commit -m "feat(ai): 优化技能续选与搜索复现"
```

## Task 8：全局压力、强度对照、预算调优与 Unity 接入验收

**文件：**
- 修改：`Tools/CoreTestRunner/AIBenchmark.cs`
- 修改：`Tools/CoreTestRunner/Program.cs`
- 视编译实际需要修改：`Assets/Game/Scripts/Presentation/TabletopDirector.cs`
- 视序列化兼容需要修改：`Assets/Game/Scripts/Data/SaveManager.cs`

- [ ] **步骤 1：扩展多种子 1,000 局全 AI 压测**

新增 `StressTest_1000Matches_PreservesRulesAndReportsSeatPersonalityStats`，使用固定种子 `1..1000`、旧策略基线档案及新策略档案分别运行；每局断言进入 `Endgame`、`LastEndgameResult` 存在、`TurnCount <= MaxTurnLimit`、`TotalCardCount() == 16`。将三种人格轮换四个座位，分开报告“独自获胜”和“进入共同获胜名单”的次数、各 `EndgameOutcomeType`、平均/最大回合数、非法选择容错次数、搜索预算降级数；胜率诊断不设未经实验论证的通过下限。

- [ ] **步骤 2：测量搜索 p50/p95/最大延迟并定位超预算用例**

用 `Stopwatch` 在诊断 runner 记录每次策略调用耗时，报告 p50、p95、最大值和每类决策分布。目标环境 p95 不高于 100 ms；若超出，优先减少被淘汰候选的 rollout 数、复用 immutable 样本和缓存只由观察值决定的计算。时钟不得影响候选终止点，保证重复种子选择一致。保留一个明确测试证明超预算 fallback 不读取隐藏真实状态。

- [ ] **步骤 3：运行完整离线验证**

运行：

```powershell
dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj --configuration Release
```

预期：所有既有规则、技能、信息记忆、snapshot 测试及新增观察隔离、采样、模拟一致性、反事实和 1,000 局压力测试均 PASS；输出基线与新 AI 对照数字、预算统计和延迟分位数。任何编译错误、非法动作、牌数漂移或非确定重放均阻断交付，不通过放松断言解决。

- [ ] **步骤 4：编译 Unity 运行时并验收人机表现路径**

若安装的团结引擎/Unity 命令行可用，运行工程现有生成/编译入口并确认零 `error CS`。在编辑器 `TabletopScene` 人工验证：三名人机能够正常思考与完成主行动、目标点选、选手牌、选区域牌、新闻部传牌、私密查看/外星人回应、终局动画和续局；AI reasoning hint 不泄漏牌面。确认 `TabletopDirector` 的 `MemoryAIPlayerAgent[]` 和 `LastReasoningHint` 仍可正常使用。无可用引擎时明确标记该人工/Unity 验收未执行，不以离线测试替代。

- [ ] **步骤 5：提交最终压测和接入调整**

```powershell
git add Tools/CoreTestRunner/AIBenchmark.cs Tools/CoreTestRunner/Program.cs Assets/Game/Scripts/Presentation/TabletopDirector.cs Assets/Game/Scripts/Data/SaveManager.cs
git commit -m "test(ai): 完成强对抗人机全局验收"
```

只暂存本任务实际改过的文件；没有修改的路径从 `git add` 清单中移除，不纳入工作区其他美术或场景改动。

---

## 设计覆盖自检

- 4 人、16 张牌、全部胜负优先级、犯人限制、平票和技能规则：Task 1、5–5.4、6–8；终局通过 `VictoryResolver` 单一来源。
- AI 看不到真实隐藏牌、共享 tracker、raw event、发牌 seed 或可解码实例 ID：Task 2–4、5.4、6–8 的反射、变换观察与重复采样测试。
- 私密知识保留/失效遵循卡牌身份变化：Task 3 的两个记忆回归场景，不做全手粗暴失效。
- 隐藏牌约束采样、其他玩家私密信息重建、确定性和无解降级：Task 4。
- 所有模拟走真实 `GameRulesEngine` 到真实结束条件，根对照用共同样本：Task 5–5.4、6、7。
- 主行动与所有技能续选使用获胜名单命中率：Task 6、7。
- 三种人格、台词和既有导演成员兼容：Task 6、8。
- snapshot/旧存档/策略 RNG 独立性：Task 3、7。
- 多种子胜率诊断、牌数守恒、性能预算和 Unity 试玩：Task 1、8。

## 计划自检记录

已逐项对照 `docs/superpowers/specs/2026-11-24-strong-hidden-information-ai-design.md` 的信息边界、采样、对手建模、规则复用、预算、复现、人格与测试要求。类型名在本计划统一为 `PlayerObservation`、`IAIPlayerPolicy`、`ObservedTurnAction`、`HiddenInformationSampler`、`OpponentBeliefModel`、`AIOutcomeSearch`、`RulesDecisionCheckpoint`、`MatchSnapshot`。实施者先按各任务确立的 DTO 契约编写后续代码，不能在之后任务悄悄更名或把权威类型加入策略签名。占位符扫描未发现未完成事项；需要人工操作的 Unity 验收给出明确步骤和不可用时的如实报告要求。
