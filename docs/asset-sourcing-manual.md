# Unity 3D 找模型与找材质标准操作手册（SOP）

> 沉淀自《冰冷的她醒来之前 · Embalming Girl》Unity / 团结引擎 3D 重制项目实战流程。  
> 适用环境：Windows PowerShell + Python 3（Pillow）+ Unity / Tuanjie 2022.3（Built-in Render Pipeline）。

---

## 总体选型策略

| 资产类型 | 首选来源 | 协议特点 | 项目内对应脚本 / 参考 |
| :--- | :--- | :--- | :--- |
| **写实家具 / 场景道具 3D 模型** | [Poly Haven Models](https://polyhaven.com/models)（公开 REST API） | **CC0 1.0**（免署名可商用） | `Tools/download_room_assets.py` |
| **建筑 / 环境 PBR 材质贴图** | [Poly Haven Textures](https://polyhaven.com/textures)（公开 REST API） | **CC0 1.0** | `Tools/download_room_assets.py` |
| **3D 二次元 / 校园人物模型** | VRoid 官方样本 / UniVRM 仓库（`.vrm`） | **CC0** 或 **VRoid 官方免费商用** | `Tools/fetch_vrm_candidates.py` |
| **特殊光效 / 细碎道具贴图** | Python `Pillow` 程序化生成（法线 / Cookie / 光束） | 100% 自产无版权风险 | `Tools/download_room_assets.py` |

> **核心规范**：先在 `Tools/*_cache/`（写入 `.gitignore`）中批量拉取与离线筛选，确认定稿后再将正式资产拷入 `Assets/Game/`，并同步登记来源与协议到 `Assets/Game/Resources/CREDITS.txt`。

---

## 一、找 3D 场景与道具模型（Poly Haven CC0 API）

Poly Haven 官方 CDN 国内通常可直连，且开放了无鉴权 REST API，适合批量筛选和精准下载 `1K FBX` 及配套贴图。

### 1. 用 PowerShell 快速检索候选模型 `slug`

```powershell
# 拉取全量模型索引并按关键词筛选（例：搜 book / chair / lamp / clock / desk）
$assets = Invoke-RestMethod 'https://api.polyhaven.com/assets?t=models'
$keyword = 'book|chair|desk|lamp|clock|cabinet|bottle|candle'
$assets.PSObject.Properties | Where-Object {
    $_.Name -match $keyword -or ($_.Value.tags -join ',') -match $keyword
} | ForEach-Object {
    [PSCustomObject]@{
        Slug       = $_.Name
        Name       = $_.Value.name
        Categories = ($_.Value.categories -join ', ')
        Tags       = ($_.Value.tags -join ', ')
    }
} | Format-Table -AutoSize
```

选出候选 `Slug` 后，在浏览器打开 `https://polyhaven.com/a/<Slug>` 查看 3D 预览效果，确认时代感、比例与风格匹配。

### 2. 查询文件清单并批量拉取 `1K FBX` + 配套贴图

请求 `https://api.polyhaven.com/files/<Slug>`，重点解析 `fbx -> 1k -> fbx`（无 `1k` 时回退 `2k`）：

- `url`：主 `.fbx` 模型文件；
- `include`：该 FBX 依赖的全部贴图（如 `textures/*_diff_1k.jpg`、`*_nor_gl_1k.exr`、`*_rough_1k.exr`），按相对路径完整落盘至 `Assets/Game/Models/<Slug>/`。

直接复用项目内幂等下载脚本（自带文件大小校验跳过与失败重试）：

1. 在 [Tools/download_room_assets.py](../Tools/download_room_assets.py) 的 `MODEL_SLUGS` 列表中增删 `Slug`；
2. 在项目根目录执行：

```powershell
python Tools/download_room_assets.py
```

### 3. Unity 导入与自动摆放避坑规范

参考 [Assets/Game/Editor/SchoolhouseRoomBuilder.cs](../Assets/Game/Editor/SchoolhouseRoomBuilder.cs) 中的 `PlaceModelByHeight` / `ApplySmartModelMaterials`：

1. **严禁直接覆写 FBX 实例根节点 `rotation`（防横倒放大）**  
   Blender 导出的单网格 FBX 根节点常自带 `X = -90°` 与 `100x` 导入变换。必须在外层包裹一个空父节点 `wrapper`，把 `Yaw` 朝向和缩放施加在 `wrapper` 上，切勿覆盖实例化 FBX 节点本身的 `rotation`。
2. **基于世界 `Bounds` 归一化尺寸与精准落地**  
   合并全部子 `Renderer.bounds`，按目标高度（如椅子 `0.94m`、书架 `2.15m`）等比缩放，再将 `bounds.min.y` 对齐地面或桌面高度（见 `NormalizeModelToHeightAndBottomY`）。
3. **多材质子槽按关键词拆解（防“单色泥塑感”）**  
   烛台、古籍、画框、吊灯等包含多子材质时，不可暴力覆盖单一材质。遍历 `sharedMaterials` 名称并按关键字分别绑定：
   - `glass` → 半透明 Fade Standard 材质；
   - `flame` → 开启 `_EMISSION` 的自发光材质；
   - `paper` / `canvas` / `candle` / `label` → 在 `textures/` 目录按对应关键词匹配独立贴图。
4. **剔除多余 `Collider`**  
   非交互的纯场景家具与道具统一移除 `Collider`（`StripAllColliders`），防止阻挡卡牌或 3D 人物的鼠标射线检测。

---

## 二、找 PBR 材质与贴图（Poly Haven CC0 + 程序化补齐）

### 1. 用 PowerShell 检索 PBR 材质 `slug`

```powershell
# 搜木地板 / 墙纸 / 墙皮 / 布料 / 地毯等 PBR 材质
$texs = Invoke-RestMethod 'https://api.polyhaven.com/assets?t=textures'
$keyword = 'wood|plaster|wallpaper|fabric|carpet|stone|metal'
$texs.PSObject.Properties | Where-Object {
    $_.Name -match $keyword -or ($_.Value.tags -join ',') -match $keyword
} | ForEach-Object {
    [PSCustomObject]@{
        Slug       = $_.Name
        Name       = $_.Value.name
        Categories = ($_.Value.categories -join ', ')
    }
} | Format-Table -AutoSize
```

### 2. 通道选择规则（重点：Unity 必须选 `nor_gl`）

查询 `https://api.polyhaven.com/files/<Slug>`，只拉取 1K 的三个核心通道：

- `Diffuse`（`_diff_1k.jpg`）：反照率颜色贴图；
- `nor_gl`（`_nor_gl_1k.jpg` / `.exr`）：**OpenGL 切线空间法线贴图**（Unity 法线绿通道方向与 OpenGL 一致，**不要下载 `nor_dx`**，否则凹凸反向）；
- `Rough`（`_rough_1k.jpg`）：粗糙度贴图参考。

将选中的 `Slug` 加入 [Tools/download_room_assets.py](../Tools/download_room_assets.py) 的 `TEXTURE_SLUGS`，运行后自动保存至 `Assets/Game/Textures/<Slug>/`。

### 3. Unity 导入设置与 `Standard` 材质绑定

1. **自动设为法线贴图类型**  
   在 Editor 导入流程中扫描路径含 `_nor_gl_` 的贴图，强制设为 `TextureImporterType.NormalMap` 并调用 `SaveAndReimport()`（见 [Assets/Game/Editor/ProjectSceneBuilder.cs](../Assets/Game/Editor/ProjectSceneBuilder.cs)）。若保持 `Default`，物体表面会出现泛蓝扁平伪影。
2. **Built-in `Standard` Shader 绑定与色调统一**  
   参考 `CreatePbrMaterial`（[Assets/Game/Editor/SchoolhouseRoomBuilder.cs](../Assets/Game/Editor/SchoolhouseRoomBuilder.cs)）：
   - 绑定 `mainTexture`（Diffuse）；
   - 开启 `_NORMALMAP` 关键字，绑定 `_BumpMap` 并适当收束 `_BumpScale`（如 `0.72`）；
   - 按墙面/地面实际米数配置 `mainTextureScale`（Tiling，如 `3.2 × 3.0`）；
   - 通过统一压低 `mat.color`（暗夜场景常用 `0.35~0.58` 低明度偏色）并控制 `_Glossiness`（木头/墙皮 `0.08~0.28`），把不同来源的 CC0 材质统一进同一光影色温。

### 4. 找不到合适贴图时：Python 程序化生成兜底

针对高度定制的轻量纹理，直接用 Python `Pillow` 生成（完整代码见 [Tools/download_room_assets.py](../Tools/download_room_assets.py)）：

- **聚光灯窗格 Cookie**（`window_mullion_cookie.png`）：四边必须平滑衰减至全黑（防投射硬框漏光），Unity 端导入设为 `TextureImporterType.Cookie`；
- **体积光束 / 冷月光晕**（`moonbeam_shaft.png`、`moon_disc_glow.png`）：四边全透明零硬边，配合低透明度粒子着色器；
- **配套凹凸法线贴图**（`book_cover_normal.png`）：先构建高度场 `hmap`，再按中心差分 `(dx, dy)` 归一化映射到 RGB `(128, 128, 255)` 切线空间法线，即可在烛光下获得真实浮雕高光。

---

## 三、找 3D 二次元 / 校园角色模型（VRM 生态工作流）

相比来源杂乱、骨骼不统一的普通 FBX 人形模型，**`.vrm`（基于 glTF 2.0）天然自带标准 Humanoid 骨骼、BlendShape 表情（眨眼/口型）、SpringBone 头发/裙摆物理以及内嵌预览头像**，是 Unity 校园/二次元角色最高效的格式。

### 1. 合规免费来源清单

- **VRoid 官方示例仓库**（GitHub 索引 `madjin/vrm-samples`）：
  - `vroid/beta/`（如 `Sendagaya_Shibu.vrm`、`Vivi.vrm`、`Vita.vrm`、`Sakurada_Fumiriya.vrm`）：**CC0 1.0**；
  - `vroid/stable/`（如 `AvatarSample_A/B/C.vrm`）：**VRoid 官方免费商用条款**（允许商用/非商用与改変，需标注 `© pixiv Inc.`，非 CC0）。
- **UniVRM 官方测试模型**（`vrm-c/UniVRM`）：如 `AliciaSolid`（Niconico 免费授权）。
- **社区扩展渠道**：[VRoid Hub](https://hub.vroid.com/)、[BOOTH](https://booth.pm/)（筛选「VRM」「無料」，下载前务必逐条核对作者页的“游戏/商用/改変”许可范围）。

### 2. 国内镜像加速拉取 UniVRM 插件与候选 `.vrm`

1. 选择与 Unity / 团结引擎大版本兼容的 UniVRM（Unity 2022.3 实测稳定使用 **`UniVRM-0.131.4`**）。
2. GitHub 资源拉取慢时，在原 URL 前拼接国内镜像 `https://ghfast.top/` 并保留直连回退（见 [Tools/fetch_vrm_candidates.py](../Tools/fetch_vrm_candidates.py)）。
3. 全部候选模型先下到 `Tools/vrm_cache/`，**切勿未筛选就直接放进 `Assets/`**（每个 VRM 导入会拆出数十个材质、网格与 BlendShape 资产）。

```powershell
python Tools/fetch_vrm_candidates.py
```

### 3. 不启动 Unity 离线批量选角（解析 GLB 内嵌预览图）

`.vrm` 本质是二进制 **GLB 2.0** 容器，无需打开 Unity 即可秒级提取预览头像：

1. 读取 12 字节 GLB 头，按块拆分 `JSON` 与 `BIN\x00`；
2. 读取 `json["extensions"]["VRM"]["meta"]` 获取角色名、作者、协议与 `texture` 索引；
3. 顺着 `textures -> images -> bufferViews` 从 `BIN` 中直接切出内嵌 PNG 头像；
4. 用 `Pillow` 拼成带编号和授权标注的 `Tools/vrm_cache/candidates_preview.png` 选角总览图。

选定最终角色后，只把定稿 `.vrm` 复制到 `Assets/Game/Characters/` 即可。

### 4. 导入定稿 VRM 与暗夜场景 MToon 光影融合

1. 将 UniVRM 放入 `Packages/`（`com.vrmc.gltf`、`com.vrmc.univrm`），将选定 `.vrm` 放进 `Assets/Game/Characters/` 并执行 `AssetDatabase.Refresh()`，自动生成 Prefab 与 Humanoid Avatar。
2. **暗夜光影适配（非常关键）**：`MToon` 默认偏亮，直接放进写实暗房容易像“发荧光灯泡”。参考 [Assets/Game/Scripts/Presentation/SeatedStudentController.cs](../Assets/Game/Scripts/Presentation/SeatedStudentController.cs) 在运行时对 `MToon` 材质做柔化与压暗：
   - `_Color` 与 `_ShadeColor` 乘以暖暗夜环境偏色系数；
   - `_ShadeToony` 压低至 `<= 0.62`（柔化生硬明暗交界线）；
   - `_LightColorAttenuation = 0.38f`、`_IndirectLightIntensity = 0.16f`（避免多盏桌面灯光把角色面部冲白）；
   - 利用 `_RimColor` + `_RimFresnelPower` 叠加月光轮廓边与回合高亮，让二次元人物自然融入暗夜写实场景。

---

## 四、目录规范与高频踩坑速查表

### 目录与版权管理规范

- `Tools/vrm_cache/`、`Tools/ui_gen_cache/`：临时候选与生成缓存目录，已加入 `.gitignore`，不污染工程与仓库；
- `Assets/Game/Models/<slug>/`：定稿 3D 场景模型与对应贴图；
- `Assets/Game/Textures/<slug>/`：定稿 PBR 环境贴图与 `RoomFx/` 程序化贴图；
- `Assets/Game/Characters/`：定稿 `.vrm` 角色模型；
- [Assets/Game/Resources/CREDITS.txt](../Assets/Game/Resources/CREDITS.txt)：每引入一批新素材立即登记资产名、来源站点与具体开源/商用协议。

### 高频踩坑速查表

| 常见现象 | 根本原因 | 标准解法 |
| :--- | :--- | :--- |
| 书架 / 椅子导入后横倒在地或放大数倍 | 直接覆写了单网格 FBX 根节点的 `rotation`（抹掉了 `-90° X`） | 外部套空 `wrapper` 父节点，只旋转/缩放 `wrapper` |
| 模型导入后像一整块“单色泥塑” | 暴力遍历所有 `Renderer` 覆写了单一材质 | 按原材质名 `glass / flame / paper / canvas` 分槽匹配 |
| PBR 物体表面发蓝或凹凸方向奇怪 | 法线贴图未设为 `NormalMap`，或错下了 `nor_dx` | 统一拉取 `nor_gl`，导入脚本自动设 `TextureImporterType.NormalMap` |
| 点不到卡牌 / 选人被家具挡住 | 免费模型自带 `MeshCollider` 拦截鼠标射线 | 纯装饰模型统一 `StripAllColliders` 且不放进交互 Layer |
| 二次元 VRM 人物在暗房里惨白发荧光 | `MToon` 默认高明度与强间接光系数 | 运行时调低 `_ShadeToony`、`_IndirectLightIntensity` 并叠暗环境色偏 |
| 新增 UI / 卡面 PNG 首次进引擎变糊变形 | 未生成 `.meta` 的非 2 的幂次图默认被 `npotScale` 缩放压缩 | UI 贴图存为 2 的幂次尺寸（`256×256`、`512×256`）；卡面在导入脚本设 `NPOT None + Uncompressed + Trilinear` |
| 开源协议混用风险 | 把非 CC0 商用样本（如 `AvatarSample_A`）误标为 CC0 | 同步登记 [CREDITS.txt](../Assets/Game/Resources/CREDITS.txt)，严格区分 CC0 与署名/商用条款 |
