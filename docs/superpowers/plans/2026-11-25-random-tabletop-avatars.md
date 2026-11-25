# 牌桌随机角色池实施计划

> **执行方式：** 实施时使用 `test-driven-development`，按任务依次完成红灯测试、实现与绿灯验证。

**目标：** 导入并命名 6 个本地候选，与现有 3 人组成角色池，开新局时为 4 座随机分配不重复的角色并复用动作。

**架构：** 角色编号存于对局座位，模型由表现层按编号加载；抽角使用独立随机源。单人直接使用本机的分配；联机由房主分配，客机按相对座位映射。

**技术栈：** 团结引擎 2022.3、现有 UniVRM 0.131.4、C#、`Tools/CoreTestRunner`。

---

## 任务 A1：素材清单、名称和授权

来源目录：`Tools/vrm_cache`，素材规范参考[素材手册](../../asset-sourcing-manual.md)。

| 角色编号 | 游戏名 | 原素材 | 原素材在工程中的位置 |
| --- | --- | --- | --- |
| `lin-qian` | 林浅 | AvatarSample_A | `Assets/Game/Characters/Seat1_LinQian.vrm` |
| `su-yan` | 苏砚 | Sendagaya Shibu | `Assets/Game/Characters/Seat2_SuYan.vrm` |
| `xia-mi` | 夏弥 | Vivi | `Assets/Game/Characters/Seat3_XiaMi.vrm` |
| `alicia` | 艾莉西亚 | `01_AliciaSolid.vrm` | `Assets/Game/Characters/Pool_Alicia.vrm` |
| `xing-yao` | 星遥 | `03_AvatarSample_B.vrm` | `Assets/Game/Characters/Pool_XingYao.vrm` |
| `gu-yan` | 顾言 | `04_AvatarSample_C.vrm` | `Assets/Game/Characters/Pool_GuYan.vrm` |
| `shen-wen` | 沈文 | `06_Sakurada_Fumiriya.vrm` | `Assets/Game/Characters/Pool_ShenWen.vrm` |
| `wei-qi` | 维琪 | `07_Victoria_Rubin.vrm` | `Assets/Game/Characters/Pool_WeiQi.vrm` |
| `bai-qi` | 白栖 | `09_Vita.vrm` | `Assets/Game/Characters/Pool_BaiQi.vrm` |

- [x] 用 `Get-FileHash` 对照已有三个 VRM 与候选，仅复制未使用的 6 个并保留原文件。
- [x] 更新 `Assets/Game/Resources/CREDITS.txt`，登记全部 9 个角色的原始素材名、作者、来源地址和许可条款。

## 任务 A2：抽取与存档不重抽

- **创建：** `Assets/Game/Scripts/Core/MatchAvatarCatalog.cs`、`Tools/CoreTestRunner/MatchAvatarTests.cs`。
- **修改：** `Assets/Game/Scripts/Core/GameState.cs`、`Assets/Game/Scripts/Core/GameRulesEngine.cs`、`Assets/Game/Scripts/Core/MatchSnapshot.cs`、`Tools/CoreTestRunner/Program.cs`。

- [x] 注册 `AvatarRoster_DrawsDistinctAndCoversPool`、`AvatarRoster_PreservesDealAndRestore`、`AvatarRoster_RejectsUnknownOrDuplicateIds`。基础断言：

```csharp
var assigned = MatchAvatarCatalog.Draw(seed: 42, ids: eligibleIds, seats: 4);
Assert.AreEqual(4, assigned.Distinct().Count());
Assert.CollectionEquals(assigned, MatchAvatarCatalog.Draw(42, eligibleIds, 4));
```

- [x] 连续 128 个固定抽角种子覆盖全 9 个角色。同一发牌种子下不同角色名单的 24 张牌发放与先手完全一致；存档往返后的座位编号与已采用角色保持不变；旧存档无角色字段时沿用原场景角色。
- [x] 实现 `string[] MatchAvatarCatalog.Draw(int seed, IReadOnlyList<string> ids, int seats)`，用独立随机源无放回抽样。新增可选 `PlayerSeatState.AvatarId` 并写入快照，入口处校验数量、有效编号与唯一性；发牌随机种子与抽角分离，联机同步房主抽取结果。
- [x] 运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- AvatarRoster_DrawsDistinctAndCoversPool AvatarRoster_PreservesDealAndRestore AvatarRoster_RejectsUnknownOrDuplicateIds`，全部通过。

## 任务 A3：批量导入、落座和动作共用

- **创建：** `Assets/Game/Editor/MatchAvatarImporter.cs`、`Assets/Game/Scripts/Presentation/MatchAvatarPresenter.cs`。
- **修改：** `Assets/Game/Scripts/Presentation/SeatedStudentController.cs`、`Assets/Game/Scripts/Presentation/TabletopDirector.cs`、`Assets/Game/Scripts/Presentation/StudentSelectTarget.cs`、`Assets/Game/Scripts/Presentation/DoubtZoneTarget.cs`、`Assets/Game/Scripts/UI/GameHUDController.cs`。

- [x] 通过 `ColdHer.Editor.MatchAvatarImporter.ImportAndVerify` 调用 UniVRM 批量导入，在 `Assets/Game/Resources/TabletopAvatars` 中生成按角色编号命名的轻量 Prefab Variant。
- [x] 验证每个 Prefab 具备有效 Humanoid Avatar、骨盆、头、左右手骨和可见 Renderer，本地导入标记 `MATCH_AVATARS 9/9`。
- [x] 在发牌前按 `AvatarId` 加载 3 个可见人物，复用三处桌椅锚点与坐姿、持牌、出牌和表情控制；多人客户端按 `(seatId - localSeatId + 4) % 4` 映射相对座位。
- [x] 人物档案、怀疑目标名牌与角色名称对齐，玩家胜负与积分继续使用真人昵称与席位身份。
- [x] 在团结引擎与开发构建中逐一检查 9 名角色的入座、持六张暗牌、出牌、悬停高亮、鼠标选人与人物档案展示。

## 验证结果

团结引擎批量导入标记 `MATCH_AVATARS 9/9`。Windows 开发构建使用 `--coldher-table-smoke`，在 `1280×800` 和 `1600×900` 下逐一验证九名角色的坐姿、六张暗牌、出牌动作、标靶、选中名牌和人物档案，全部通过；旧存档保持原阵容，同机双进程联机阵容一致。
