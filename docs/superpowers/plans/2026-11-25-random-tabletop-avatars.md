# 牌桌随机角色池实施计划

> **执行方式：** 实施时使用 `test-driven-development`，按任务依次完成红灯测试、实现、绿灯验证。此文档不是实施结果。

**目标：** 在独立工作区导入并命名 6 个本地候选，与现有 3 人组成角色池，开新局时为 4 座随机分配不重复的角色并复用动作。

**架构：** 角色编号存于对局座位，模型由表现层按编号加载；抽角不使用发牌随机数。单人直接使用本机的分配；联机由房主分配，客机只做座位到位置的映射。

**技术栈：** 团结引擎 2022.3、现有 UniVRM 0.131.4、C#、`Tools/CoreTestRunner`；不升级插件、不重新下载已有模型。

---

## 任务 A1：素材清单、名称和授权

来源目录：`E:\unity\project\coursexam\Tools\vrm_cache`。目标工作区：`E:\unity\project\coursexam-lan` 的 `feat/lan-multiplayer`。参考主分支提交 `a71cd5a` 中的[素材手册](E:/unity/project/coursexam/docs/asset-sourcing-manual.md)，其中的下载命令不是本次必跑步骤。

| 角色编号 | 游戏名 | 原素材 | 原素材在目标工程中的计划位置 |
| --- | --- | --- | --- |
| `lin-qian` | 林浅 | AvatarSample_A | `Assets/Game/Characters/Seat1_LinQian.vrm`，原文件保留 |
| `su-yan` | 苏砚 | Sendagaya Shibu | `Assets/Game/Characters/Seat2_SuYan.vrm`，原文件保留 |
| `xia-mi` | 夏弥 | Vivi | `Assets/Game/Characters/Seat3_XiaMi.vrm`，原文件保留 |
| `alicia` | 艾莉西亚 | `01_AliciaSolid.vrm` | `Assets/Game/Characters/Pool_Alicia.vrm` |
| `xing-yao` | 星遥 | `03_AvatarSample_B.vrm` | `Assets/Game/Characters/Pool_XingYao.vrm` |
| `gu-yan` | 顾言 | `04_AvatarSample_C.vrm` | `Assets/Game/Characters/Pool_GuYan.vrm` |
| `shen-wen` | 沈文 | `06_Sakurada_Fumiriya.vrm` | `Assets/Game/Characters/Pool_ShenWen.vrm` |
| `wei-qi` | 维琪 | `07_Victoria_Rubin.vrm` | `Assets/Game/Characters/Pool_WeiQi.vrm` |
| `bai-qi` | 白栖 | `09_Vita.vrm` | `Assets/Game/Characters/Pool_BaiQi.vrm` |

- [ ] 用 `Get-FileHash` 对照已有三个 VRM 与候选，确保只复制未使用的 6 个；逐个记录原名、作者、来源地址和授权，不改原始 VRM 的署名或许可字段。目的地已有不同内容时停止，不覆盖。
- [ ] 更新 `Assets/Game/Resources/CREDITS.txt`。参考 [pixiv 示例模型条款](https://vroid.pixiv.help/hc/en-us/articles/4402394424089) 标注 AvatarSample_B/C 为非 CC0；参考 [VRoid 示例模型许可索引](https://vroid.pixiv.help/hc/en-us/articles/4402614652569) 与对应旧版模型条款核对旧版三项。Alicia 记录 © DWANGO、原名和 [原许可地址](https://3d.nicovideo.jp/alicia/rule.html)，原页未能核实前只在本机开发工程导入和验收，不进入对外构建、可分发素材包或远程提交。不能把“缓存里有模型”当成发布授权。

## 任务 A2：抽取与存档不重抽

- **创建：** `Assets/Game/Scripts/Core/MatchAvatarCatalog.cs`、`Tools/CoreTestRunner/MatchAvatarTests.cs`。
- **修改：** `Assets/Game/Scripts/Core/GameState.cs`、`Assets/Game/Scripts/Core/GameRulesEngine.cs`、`Assets/Game/Scripts/Core/MatchSnapshot.cs`、`Tools/CoreTestRunner/Program.cs`。

- [ ] 先注册 `AvatarRoster_DrawsDistinctAndCoversPool`、`AvatarRoster_PreservesDealAndRestore`、`AvatarRoster_RejectsUnknownOrDuplicateIds`。基础断言：

```csharp
var assigned = MatchAvatarCatalog.Draw(seed: 42, ids: eligibleIds, seats: 4);
Assert.AreEqual(4, assigned.Distinct().Count());
Assert.CollectionEquals(assigned, MatchAvatarCatalog.Draw(42, eligibleIds, 4));
```

- [ ] 连续 128 个固定抽角种子应覆盖全 9 个角色。测试比较同一发牌种子的不同角色名单：24 张牌的发放及先手完全相同；存档往返后的各座位编号和已采用角色不变。旧存档无角色字段、以及可用资源不足 4 个时沿用原场景，不给旧存档补随机名单。
- [ ] 实现 `string[] MatchAvatarCatalog.Draw(int seed, IReadOnlyList<string> ids, int seats)`，用独立随机源对有效角色编号无放回抽样。新增可选 `PlayerSeatState.AvatarId` 并复制到快照。由入口向 `StartNewMatch` 供给已经校验的 `avatarIds`，接受前校验数量、已知编号、无重复；校验失败不创建半局。发牌随机种子不参与抽角，联机只同步抽取结果。昵称、阵营和 AI 策略不因外观改变。
- [ ] 运行 `dotnet run --project Tools/CoreTestRunner/CoreTestRunner.csproj -c Release -- AvatarRoster_DrawsDistinctAndCoversPool AvatarRoster_PreservesDealAndRestore AvatarRoster_RejectsUnknownOrDuplicateIds`，看到失败再实现，完成后 3/3 通过。

## 任务 A3：批量导入、落座和动作共用

- **创建：** `Assets/Game/Editor/MatchAvatarImporter.cs`、`Assets/Game/Scripts/Presentation/MatchAvatarPresenter.cs`。
- **修改：** `Assets/Game/Scripts/Presentation/SeatedStudentController.cs`、`Assets/Game/Scripts/Presentation/TabletopDirector.cs`、`Assets/Game/Scripts/Presentation/StudentSelectTarget.cs`、`Assets/Game/Scripts/Presentation/DoubtZoneTarget.cs`、`Assets/Game/Scripts/UI/GameHUDController.cs`。

- [ ] 用批处理调用计划中的 `ColdHer.Editor.MatchAvatarImporter.ImportAndVerify`，通过现有 UniVRM 导入，并等待其延迟生成 Prefab 和材质完成。资源目录 `Assets/Game/Resources/TabletopAvatars` 只放按角色编号命名的轻量 Prefab 引用或 Variant，避免再复制整份贴图。仅追踪已核准可随源码分发的素材。
- [ ] 验证每个 Prefab 都有有效 Humanoid Avatar、骨盆、头、左右手骨和可见 Renderer。未通过的模型明确报告，不用静默默认头像冒充它；本地导入通过标记 `MATCH_AVATARS 9/9`。
- [ ] 在发牌表现前按 `AvatarId` 加载 3 个可见人物。利用现有三处桌椅锚点和座位映射，替换模型子树后重建骨骼/持牌/表情缓存，保留原有碰撞目标、悬停高亮和暗夜材质处理。只显示其余三个座位，自己不挡牌；多人客户机根据 `(seatId - localSeatId + 4) % 4` 找相对位置。
- [ ] 人物档案、怀疑目标名牌与角色实际名称对齐；玩家胜负和积分继续使用真人昵称/席位身份。旧场景静态角色作为失效保护，不要重新运行整场景构建去覆盖两张现有场景。
- [ ] 在团结引擎里逐个检查 9 个角色至少一次入座、持六张暗牌、出牌、被怀疑时高亮、鼠标选择和人物档案；保存两轮不同阵容的实际画面，检查重叠、椅高、穿桌和手牌锚点。断线接管沿用同一角色，续局不重抽；这两项在相应联机和单机验收中分别测。

## 交付边界

角色池功能可先在单人验证；只有联机主机和客机实现共同使用名单后，才宣称多人画面一致。导入验证不等于授权发布验证。交付时分开报告源码、可入库素材、本地测试素材，以及仍存在的视觉缺陷。
