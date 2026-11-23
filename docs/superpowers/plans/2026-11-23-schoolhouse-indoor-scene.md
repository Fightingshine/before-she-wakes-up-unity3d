# 深夜旧校舍「图书档案室 × 秘密药剂角」室内实景实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为《冰冷的她醒来之前》的 `MainMenuScene` 与 `TabletopScene` 构建完整的深夜旧校舍四墙围合室内实景（木地板、复古地毯、护墙板与斑驳墙面、真镂空木格月光高窗、12 组 Poly Haven CC0 写实家具/小物、发光药剂瓶、六灯三色温与窗格月光投影、体积光束、窗外细雨树影，以及封面低机位电影运镜 + 对局 `Tab` 抬头环顾）。

**Architecture:** 将 3D 室内建筑与家具装配解耦为独立的 `Assets/Game/Editor/SchoolhouseRoomBuilder.cs`，由 `ProjectSceneBuilder` 单入口调用；离线 Python 脚本 `Tools/download_room_assets.py` 拉取全部 1K CC0 模型/贴图并程序生成窗格 Spotlight Cookie 与体积光束纹理；运行时由 `TableAtmosphereController` 驱动烛火/树影微动态，并通过 `CameraRig -> Main Camera` 父子解耦实现不干扰 `Animator` 状态机的 `Tab` 抬头环顾。

**Tech Stack:** Unity 2022.3 / Tuanjie 1.6.13 (Built-in Render Pipeline), C#, Python 3 (Pillow + urllib), Poly Haven CC0 1K FBX & PBR Textures, Git.

---

## File Structure

- **Create**: `Tools/download_room_assets.py` — 批量下载 12 组 Poly Haven CC0 1K 模型与 4 组 PBR 材质贴图、生成 `RoomFx` 程序贴图（`window_mullion_cookie.png`, `moonbeam_shaft.png`, `moon_disc_glow.png`）并校验完整性。
- **Modify**: `Assets/Game/Resources/CREDITS.txt` — 完整补录新增的 Poly Haven CC0 3D 模型与 PBR 材质署名。
- **Create**: `Assets/Game/Editor/SchoolhouseRoomBuilder.cs` — 独立房间建筑、月光窗、窗外细雨/树影、CC0 家具归一化摆位、三席小物、发光药剂瓶、六灯三色温光照与体积光束装配器。
- **Modify**: `Assets/Game/Scripts/Presentation/TableAtmosphereController.cs` — 扩展烛火摇曳、窗外枯枝轻曳、`QualitySettings.pixelLightCount = 8` 及对局 `Tab` 抬头环顾（`LateUpdate` 子相机局部偏移）。
- **Modify**: `Assets/Game/Editor/ProjectSceneBuilder.cs` — 接入新 PBR/Cookie/RoomFx 贴图导入配置、委托 `SchoolhouseRoomBuilder.BuildRoom`、创建 `TabletopScene` 的 `CameraRig -> Main Camera` 层级与 `MainMenuScene` 低机位电影构图。
- **Modify**: `Assets/Game/Scripts/UI/MainMenuController.cs` — 调整封面相机呼吸运镜参数适配低机位全景构图。
- **Modify**: `Assets/Game/Scripts/UI/GameHUDController.cs` — 在 `档案规则` 弹窗底部提示行补充 `按住 Tab 可抬头环顾旧校舍`。

---

### Task 1: 离线资产拉取脚本、Poly Haven CC0 1K 素材下载与 RoomFx 程序纹理生成

**Files:**
- Create: `Tools/download_room_assets.py`
- Create (generated): `Assets/Game/Models/<12 slugs>/...`
- Create (generated): `Assets/Game/Textures/<4 pbr slugs>/...`
- Create (generated): `Assets/Game/Textures/RoomFx/window_mullion_cookie.png`
- Create (generated): `Assets/Game/Textures/RoomFx/moonbeam_shaft.png`
- Create (generated): `Assets/Game/Textures/RoomFx/moon_disc_glow.png`
- Modify: `Assets/Game/Resources/CREDITS.txt`

- [ ] **Step 1: 编写 `Tools/download_room_assets.py` 下载并校验全部 CC0 素材 + 生成 3 张 RoomFx 贴图**

```python
#!/usr/bin/env python3
"""
批量下载《冰冷的她醒来之前》深夜旧校舍室内实景所需的 Poly Haven CC0 1K 模型与 PBR 贴图，
并生成 3 张轻量 Built-in 管线氛围贴图：
  - window_mullion_cookie.png (512x512 Spot Light 窗格投影 Cookie)
  - moonbeam_shaft.png        (512x512 柔和斜射体积月光束)
  - moon_disc_glow.png        (512x512 窗外冷月光晕圆盘)
"""

import json
import math
import os
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
MODELS_DIR = ROOT / "Assets" / "Game" / "Models"
TEXTURES_DIR = ROOT / "Assets" / "Game" / "Textures"
ROOMFX_DIR = TEXTURES_DIR / "RoomFx"

MODEL_SLUGS = [
    "WoodenChair_01",
    "wooden_bookshelf_worn",
    "GothicCabinet_01",
    "vintage_grandfather_clock_01",
    "side_table_01",
    "SchoolDesk_01",
    "SchoolChair_01",
    "medical_box",
    "wine_bottles_01",
    "book_encyclopedia_set_01",
    "brass_candleholders",
    "fancy_picture_frame_01",
    "lantern_chandelier_01",
    "clipboard",
    "vintage_pocket_watch",
    "magnifying_glass_01",
]

TEXTURE_SLUGS = [
    "old_wood_floor",
    "dark_wooden_planks",
    "decrepit_wallpaper",
    "quatrefoil_jacquard_fabric",
]

HEADERS = {"User-Agent": "ColdHerSchoolhouseAssetFetcher/1.0"}


def fetch_json(url: str, retries: int = 3) -> dict:
    for attempt in range(1, retries + 1):
        try:
            req = urllib.request.Request(url, headers=HEADERS)
            with urllib.request.urlopen(req, timeout=30) as resp:
                return json.loads(resp.read().decode("utf-8"))
        except Exception as exc:
            if attempt == retries:
                raise
            print(f"  [retry {attempt}] {url}: {exc}")
            time.sleep(1.5 * attempt)
    return {}


def download_file(url: str, dest: Path, expected_size: int = 0, retries: int = 3) -> None:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and (expected_size == 0 or dest.stat().st_size == expected_size):
        print(f"  [skip] {dest.relative_to(ROOT)}")
        return
    for attempt in range(1, retries + 1):
        try:
            req = urllib.request.Request(url, headers=HEADERS)
            with urllib.request.urlopen(req, timeout=60) as resp:
                data = resp.read()
            dest.write_bytes(data)
            print(f"  [ok]   {dest.relative_to(ROOT)} ({len(data) // 1024} KB)")
            return
        except Exception as exc:
            if attempt == retries:
                raise
            print(f"  [retry {attempt}] {dest.name}: {exc}")
            time.sleep(1.5 * attempt)


def download_model(slug: str) -> None:
    print(f"\n[Model] {slug}")
    info = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    fbx_root = info.get("fbx", {}).get("1k", {}).get("fbx")
    if not fbx_root:
        raise RuntimeError(f"Model {slug} has no 1k fbx entry on Poly Haven")

    out_dir = MODELS_DIR / slug
    fbx_url = fbx_root["url"]
    fbx_name = fbx_url.rsplit("/", 1)[-1]
    download_file(fbx_url, out_dir / fbx_name, fbx_root.get("size", 0))

    includes = fbx_root.get("include", {})
    for rel_path, meta in includes.items():
        download_file(meta["url"], out_dir / rel_path, meta.get("size", 0))


def download_texture(slug: str) -> None:
    print(f"\n[Texture] {slug}")
    info = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    out_dir = TEXTURES_DIR / slug
    for channel in ("Diffuse", "nor_gl", "Rough"):
        ch_entry = info.get(channel, {}).get("1k", {})
        fmt = ch_entry.get("jpg") or ch_entry.get("png")
        if not fmt:
            print(f"  [warn] {slug} missing channel {channel}")
            continue
        url = fmt["url"]
        filename = url.rsplit("/", 1)[-1]
        download_file(url, out_dir / filename, fmt.get("size", 0))


def generate_window_mullion_cookie(dest: Path) -> None:
    """生成 512x512 田字格木窗 Spotlight Cookie（四边严格全黑，中间 3x4 柔和冷月窗格）。"""
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # 窗口内有效发光区（留足外圈全黑防 Unity Spot Cookie 边缘涂抹）
    left, top, right, bottom = 78, 68, 434, 444
    cols, rows = 3, 4
    bar_w = 18
    cell_w = (right - left - bar_w * (cols - 1)) / cols
    cell_h = (bottom - top - bar_w * (rows - 1)) / rows

    for r in range(rows):
        for c in range(cols):
            x0 = int(round(left + c * (cell_w + bar_w)))
            y0 = int(round(top + r * (cell_h + bar_w)))
            x1 = int(round(x0 + cell_w))
            y1 = int(round(y0 + cell_h))
            draw.rounded_rectangle([x0, y0, x1, y1], radius=5, fill=(255, 255, 255, 255))

    # 轻微高斯模糊让窗格投影带真实半影，再用圆形柔和边缘裁切确保 Spot 锥外绝对为 0
    img = img.filter(ImageFilter.GaussianBlur(radius=4.5))
    px = img.load()
    cx = cy = size * 0.5
    max_r = size * 0.46
    fade_start = size * 0.36
    for y in range(size):
        for x in range(size):
            r_val, g_val, b_val, a_val = px[x, y]
            dist = math.hypot(x - cx, y - cy)
            if dist >= max_r:
                factor = 0.0
            elif dist <= fade_start:
                factor = 1.0
            else:
                t = (dist - fade_start) / (max_r - fade_start)
                factor = 0.5 * (1.0 + math.cos(math.pi * t))
            v = int(round(a_val * factor))
            px[x, y] = (v, v, v, v)

    dest.parent.mkdir(parents=True, exist_ok=True)
    img.save(dest)
    print(f"  [gen]  {dest.relative_to(ROOT)}")


def generate_moonbeam_shaft(dest: Path) -> None:
    """生成 512x512 柔和斜射体积月光束贴图（上下左右四边全透明零硬边，中心带微细窗棂条纹）。"""
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = img.load()

    for y in range(size):
        # v=0 靠近窗口顶部最亮，v=1 靠近地板渐隐消散
        v = y / (size - 1)
        top_fade = min(1.0, v / 0.14)
        bottom_fade = pow(max(0.0, 1.0 - v), 1.45)
        vert = top_fade * bottom_fade

        # 向下逐渐略微张开的锥形束宽
        half_width = 0.24 + v * 0.19
        for x in range(size):
            u = (x / (size - 1)) - 0.5
            if abs(u) >= half_width:
                continue
            norm_u = abs(u) / half_width
            horiz = pow(0.5 * (1.0 + math.cos(math.pi * norm_u)), 1.35)
            # 叠入微妙三束窗格分隔感
            rib = 0.78 + 0.22 * math.cos(u * 22.0)
            alpha = max(0.0, min(1.0, vert * horiz * rib))
            a_byte = int(round(alpha * 255))
            px[x, y] = (176, 212, 255, a_byte)

    img = img.filter(ImageFilter.GaussianBlur(radius=3.0))
    dest.parent.mkdir(parents=True, exist_ok=True)
    img.save(dest)
    print(f"  [gen]  {dest.relative_to(ROOT)}")


def generate_moon_disc_glow(dest: Path) -> None:
    """生成 512x512 窗外冷月光晕贴图。"""
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = img.load()
    cx = cy = size * 0.5
    disc_r = size * 0.165
    halo_r = size * 0.48

    for y in range(size):
        for x in range(size):
            d = math.hypot(x - cx, y - cy)
            if d >= halo_r:
                continue
            if d <= disc_r:
                # 柔白冷月本体，带轻微月海明暗纹理
                crater = 0.90 + 0.10 * math.sin(x * 0.07) * math.cos(y * 0.065)
                edge = 1.0 if d < disc_r * 0.88 else 1.0 - ((d - disc_r * 0.88) / (disc_r * 0.12)) * 0.35
                lum = max(0.0, min(1.0, crater * edge))
                px[x, y] = (int(228 * lum), int(239 * lum), int(255 * lum), 255)
            else:
                t = (d - disc_r) / (halo_r - disc_r)
                halo = pow(1.0 - t, 2.7) * 0.62
                px[x, y] = (140, 184, 245, int(round(halo * 255)))

    img = img.filter(ImageFilter.GaussianBlur(radius=2.0))
    dest.parent.mkdir(parents=True, exist_ok=True)
    img.save(dest)
    print(f"  [gen]  {dest.relative_to(ROOT)}")


def main() -> int:
    for slug in MODEL_SLUGS:
        download_model(slug)
    for slug in TEXTURE_SLUGS:
        download_texture(slug)

    print("\n[RoomFx] Generating procedural moonlight textures...")
    generate_window_mullion_cookie(ROOMFX_DIR / "window_mullion_cookie.png")
    generate_moonbeam_shaft(ROOMFX_DIR / "moonbeam_shaft.png")
    generate_moon_disc_glow(ROOMFX_DIR / "moon_disc_glow.png")
    print("\nAll room assets ready!")
    return 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 2: 执行下载脚本拉取全部 CC0 模型、PBR 贴图与 RoomFx 纹理**

Run:
```powershell
E:\unity\project\coursexam\Tools\denoise_env\venv\Scripts\python.exe e:\unity\project\coursexam\Tools\download_room_assets.py
```
Expected: 输出 `All room assets ready!`，16 个模型目录中均含 `.fbx` 与 `textures/`，4 个纹理目录含 `diff`/`nor_gl`/`rough`，`Assets/Game/Textures/RoomFx/` 含 3 张 PNG。

- [ ] **Step 3: 更新 `Assets/Game/Resources/CREDITS.txt` 补录全部新增 CC0 资产**

更新 `Assets/Game/Resources/CREDITS.txt` 第 1 节，列明全部新增的 Poly Haven CC0 3D 模型与 PBR 材质贴图。

- [ ] **Step 4: 提交资产脚本与署名清单（注：大体积模型/贴图文件一并提交以保证完整工程可复现）**

```powershell
git add Tools/download_room_assets.py Assets/Game/Resources/CREDITS.txt Assets/Game/Models Assets/Game/Textures
git commit -m "导入旧校舍室内实景 Poly Haven CC0 模型贴图与月光氛围纹理"
```

---

### Task 2: 扩展 `TableAtmosphereController.cs`（烛火摇曳、枯枝微曳、`pixelLightCount` 保障与 `Tab` 抬头环顾）

**Files:**
- Modify: `Assets/Game/Scripts/Presentation/TableAtmosphereController.cs`

- [ ] **Step 1: 完整更新 `TableAtmosphereController.cs`**

设计要点：
- 保留原有 `BindReferences(Light deskLamp, Light oilLamp, Transform camTf, Animator camAnim = null)` 签名兼容旧调用，并新增重载/辅助方法 `BindRoomAtmosphere(Light cabinetCandle, Transform branchPivot, Transform peekCam, bool allowTabPeek)`。
- `Start()` 中自动确保 `QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 8);`（避免 Built-in 默认 4 像素灯裁掉窗光或烛光）。
- `Update()` 驱动：
  - `deskLampLight` 与 `oilLampLight` 原有呼吸/摇曳；
  - `cabinetCandleLight` 轻柔双频摇曳；
  - `windowBranchPivot` 窗外枯枝轻微风动摇摆（`localRotation = _branchBaseRot * Quaternion.Euler(swayX, swayY, swayZ)`）。
- `LateUpdate()` 实现 **`Tab` 抬头环顾**：
  - 仅在 `enableTabPeek && peekCameraTransform != null && !_isEndgameFocus` 时响应 `Input.GetKey(KeyCode.Tab)`；
  - 检测当前是否有全屏遮罩弹窗（如 `SkillPromptModal` 或规则档案打开时可安全允许或平滑过渡；为防焦点混乱，若按下 `Tab` 且 `Time.timeScale > 0` 则平滑递增 `_peekBlend` 至 `1f`，否则平滑回落至 `0f`）；
  - 当 `_peekBlend > 0.0005f` 时，将 `peekCameraTransform`（位于 `CameraRig` 下的子相机）从局部原点平滑插值到世界目标位 `(0f, 1.04f, -1.66f)` 与目标欧拉角 `(16f, yawOffset, 0f)`（其中 `yawOffset` 根据鼠标水平屏幕坐标 `[-1, 1]` 映射为 `±18°`），松开后完全归零至 `localPosition = Vector3.zero, localRotation = Quaternion.identity`，与父级 `CameraRig` 上的 `Animator` 零冲突。

- [ ] **Step 2: 运行 `CoreTestRunner` 与编译语法自检**

Run:
```powershell
dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj
```
Expected: `30/30` 全部通过。

- [ ] **Step 3: 提交 `TableAtmosphereController.cs`**

```powershell
git add Assets/Game/Scripts/Presentation/TableAtmosphereController.cs
git commit -m "扩展氛围控制器：新增烛火树影动态与对局按住 Tab 抬头环顾"
```

---

### Task 3: 创建模块化室内实景构建器 `Assets/Game/Editor/SchoolhouseRoomBuilder.cs`

**Files:**
- Create: `Assets/Game/Editor/SchoolhouseRoomBuilder.cs`

- [ ] **Step 1: 编写 `SchoolhouseRoomBuilder.cs`**

实现清晰的数据结构与模块化私有方法：
- `public struct RoomAtmosphereBindings`：返回 `DeskLampLight`, `OilLampLight`, `CabinetCandleLight`, `WindowBranchPivot`。
- `public static RoomAtmosphereBindings BuildRoom(bool includePreservationMat)`：
  1. `ConfigureRoomLightingGlobals()`：柔和暗夜环境光与远距轻雾（降低 `fogDensity = 0.028f`，避免把后墙 2.55m 处的书架与月光窗糊成一片灰黑！）。
  2. `BuildCenterTableAndHeroLamps(...)`：保留现有 `wooden_table_02`、`TableSurfacePad`、`PreservationRitualMat`、`desk_lamp_arm_01`、`vintage_oil_lamp`、`DeskLampSpotLight`、`OilLampPointLight`、`HandWarmFillLight`。
  3. `BuildRoomArchitecture(...)`：
     - `old_wood_floor` 木地板 + `quatrefoil_jacquard_fabric` 暗红提花地毯（带薄古金边条）；
     - 四面主墙（护墙板 `dark_wooden_planks` + 腰线 + 踢脚线 + 上墙 `blue_plaster_wall` / `decrepit_wallpaper` + 竖向木柱 + 天花板与暗木横梁）；
     - 后墙在 `X ∈ [+0.15, +1.75], Y ∈ [+0.12, +2.38]` 精确分段留出真实窗口洞口（左段、右段、窗台下段、窗楣上段四块拼接，无任何遮挡穿插）。
  4. `BuildMoonlightWindowAndExterior(...)`：
     - 凹槽深木窗框 + `3×4` 田字格木窗棂 + 极淡反光冷蓝半透明玻璃；
     - 窗外夜空背景板（Unlit 深夜蓝）+ 发光冷月光晕板（`moon_disc_glow.png`）；
     - `WindowBranchPivot` 暗影枯枝剪影（数根斜伸扭曲细枝，供运行时微风摇曳）；
     - `WindowRainParticles`（窗外冷月细雨粒子，Stretched Billboard）；
     - `MoonlightWindowSpotLight`（挂载 `window_mullion_cookie.png` Cookie 贴图，斜照地板与桌后沿）；
     - 3 层半透明斜射 `MoonbeamShaft` 体积月光束（绑定 `moonbeam_shaft.png`）。
  5. `BuildSchoolhouseFurnitureAndProps(...)`：
     - 统一助手 `PlaceModelByHeight(...)` 自动加载 FBX、智能匹配 `textures/` 下的 Diffuse/Normal/Roughness/Metallic 构建 PBR 材质、移除全部多余 `Collider`、按目标高度归一化并将底面精确落于指定 `Y`；
     - 严格按设计文档第 2.2 节坐标摆放 3 把围桌木椅、2 座做旧木书架、哥特档案药剂柜、复古落地摆钟、右侧药剂边桌、远角旧课桌椅、医疗箱、药剂玻璃瓶群、3 处精装古籍堆、2 处古铜烛台（含自发光微火芯与 `CabinetCandlePointLight`）、墙面古画框、高悬吊灯；
     - 调用 `BuildGlowingApothecaryVials(...)` 在右侧边桌与哥特柜顶生成带透明玻璃管与微发光翠绿/暗红液芯的标本药瓶组；
     - 调用 `BuildSeatTrinkets(...)` 在三席极边缘摆放 `clipboard`、`vintage_pocket_watch` + `magnifying_glass_01`、迷你防腐小药瓶与蜡封铜座（全部移除 Collider，零干扰牌区）。
  6. `BuildFloatingDustParticles(...)`：柔和圆形空气微尘覆盖台灯暖区与窗口月光区。

- [ ] **Step 2: 审校 `SchoolhouseRoomBuilder.cs` 中所有坐标、Shader 名称与零 `Collider` 规则**

确认所有使用 Built-in 内置 Shader（`Standard`, `Unlit/Color`, `Legacy Shaders/Particles/Alpha Blended`, `Legacy Shaders/Particles/Additive`）均在团结引擎 Built-in 管线下原生存在，且绝不引用不存在的 URP Shader。

- [ ] **Step 3: 提交 `SchoolhouseRoomBuilder.cs`**

```powershell
git add Assets/Game/Editor/SchoolhouseRoomBuilder.cs
git commit -m "新增模块化旧校舍室内实景场景装配器 SchoolhouseRoomBuilder"
```

---

### Task 4: 接入 `ProjectSceneBuilder.cs`、`MainMenuController.cs` 与 `GameHUDController.cs`

**Files:**
- Modify: `Assets/Game/Editor/ProjectSceneBuilder.cs`
- Modify: `Assets/Game/Scripts/UI/MainMenuController.cs`
- Modify: `Assets/Game/Scripts/UI/GameHUDController.cs`

- [ ] **Step 1: 更新 `ProjectSceneBuilder.cs`**
  - 在 `ConfigureAssetImporters()` 中为 `Assets/Game/Textures/RoomFx/window_mullion_cookie.png` 自动配置 `TextureImporterType.Cookie`、`lightType = TextureImporterCookieLightType.Spot`、`alphaSource = TextureImporterAlphaSource.FromGrayScale`、`wrapMode = TextureWrapMode.Clamp`；为 `moonbeam_shaft.png` 和 `moon_disc_glow.png` 配置 `alphaIsTransparency = true`、`wrapMode = TextureWrapMode.Clamp`。
  - 在 `BuildMainMenuScene` 中：
    - 将主相机切为低机位电影构图：`position = (-0.34f, 0.92f, -1.78f)`，`LookAt(+0.18f, 0.30f, +0.52f)`，`fieldOfView = 44f`；
    - 调用 `SchoolhouseRoomBuilder.BuildRoom(includePreservationMat: true)` 并绑定至 `TableAtmosphereController`（`allowTabPeek: false`）；
    - 微调桌面右侧 3 张复古展示牌坐标至低机位最佳构图区。
  - 在 `BuildTabletopScene` 中：
    - 创建 `CameraRig` 根物体位于 `(0f, 1.85f, -1.52f)` 旋转 `(50f, 0f, 0f)`，挂载 `Animator`（`TableCameraController.controller`）；
    - 将 `Main Camera` 挂为 `CameraRig` 子物体（局部位置/旋转归零）；
    - 调用 `SchoolhouseRoomBuilder.BuildRoom(includePreservationMat: true)` 并调用 `atmosphere.BindRoomAtmosphere(bindings.CabinetCandleLight, bindings.WindowBranchPivot, camGo.transform, allowTabPeek: true)`；
    - 删除 `ProjectSceneBuilder.cs` 中已被 `SchoolhouseRoomBuilder` 取代的旧 `BuildDarkSchoolhouseEnvironment` 冗余代码，保持文件整洁精干。

- [ ] **Step 2: 更新 `MainMenuController.cs` 封面电影运镜**

将 `Update()` 改为适配新低机位：
```csharp
if (backgroundCamera != null)
{
    float t = Time.time * 0.22f;
    backgroundCamera.position = new Vector3(-0.34f + Mathf.Sin(t) * 0.10f, 0.92f + Mathf.Cos(t * 0.7f) * 0.025f, -1.78f);
    backgroundCamera.LookAt(new Vector3(0.18f, 0.30f, 0.52f));
}
```

- [ ] **Step 3: 更新 `GameHUDController.cs` 档案规则底部提示行**

在 `rulesText` 末行补充 `按住 Tab 可抬头环顾旧校舍档案室`。

- [ ] **Step 4: 运行单元测试与提交代码**

Run:
```powershell
dotnet run --project e:\unity\project\coursexam\Tools\CoreTestRunner\CoreTestRunner.csproj
```
Expected: `30/30 PASS`。

```powershell
git add Assets/Game/Editor/ProjectSceneBuilder.cs Assets/Game/Scripts/UI/MainMenuController.cs Assets/Game/Scripts/UI/GameHUDController.cs
git commit -m "接入旧校舍室内实景构建器、低机位封面构图与对局 Tab 环顾"
```

---

### Task 5: 场景一键重建与实机验收

**Files:**
- Regenerated in Unity/Tuanjie: `Assets/Game/Scenes/MainMenuScene.unity`, `Assets/Game/Scenes/TabletopScene.unity`, `Assets/Game/Materials/*.mat`

- [ ] **Step 1: 确认团结引擎无编译错误并触发一键装配**
  - 检查 `Temp/UnityLockfile`（若引擎未打开则直接命令行 `-batchmode` 执行 `BuildAllFromCli`；若用户已打开团结引擎，则提示用户在菜单点击 **`冰冷的她 → 1. 一键装配完整资源与双场景`**）。
- [ ] **Step 2: 验证清单**
  - Console 报错数 `0`、告警数 `0`；
  - `MainMenuScene` 封面展示月光高窗、斜射光束、书架、哥特柜、落地钟、围桌木椅与清晰无遮挡的标题/纸签按钮；
  - `TabletopScene` 50° 俯视四周铺满木地板、地毯、3 把围桌木椅、右侧药剂边桌与地板月光窗格投影；12 牌区与怀疑区点击 100% 正常；按住 `Tab` 平滑抬头环顾、松开丝滑归位。
- [ ] **Step 3: 提交最终重建的场景与材质资产**

```powershell
git add Assets/Game/Scenes Assets/Game/Materials
git commit -m "装配并保存深夜旧校舍室内实景双场景与 PBR 材质"
```
