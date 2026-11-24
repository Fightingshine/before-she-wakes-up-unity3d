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
import random
import sys
import time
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
    "binder_notebook",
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


def fetch_json(url: str, retries: int = 4) -> dict:
    for attempt in range(1, retries + 1):
        try:
            req = urllib.request.Request(url, headers=HEADERS)
            with urllib.request.urlopen(req, timeout=30) as resp:
                return json.loads(resp.read().decode("utf-8"))
        except Exception as exc:
            if attempt == retries:
                raise
            print(f"  [retry {attempt}] {url}: {exc}", flush=True)
            time.sleep(1.5 * attempt)
    return {}


def download_file(url: str, dest: Path, expected_size: int = 0, retries: int = 4) -> None:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and (expected_size == 0 or dest.stat().st_size == expected_size):
        print(f"  [skip] {dest.relative_to(ROOT)}", flush=True)
        return
    for attempt in range(1, retries + 1):
        try:
            req = urllib.request.Request(url, headers=HEADERS)
            with urllib.request.urlopen(req, timeout=60) as resp:
                data = resp.read()
            dest.write_bytes(data)
            print(f"  [ok]   {dest.relative_to(ROOT)} ({len(data) // 1024} KB)", flush=True)
            return
        except Exception as exc:
            if attempt == retries:
                raise
            print(f"  [retry {attempt}] {dest.name}: {exc}", flush=True)
            time.sleep(1.5 * attempt)


def download_model(slug: str) -> None:
    print(f"\n[Model] {slug}", flush=True)
    info = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    fbx_section = info.get("fbx", {})
    fbx_root = (
        fbx_section.get("1k", {}).get("fbx")
        or fbx_section.get("2k", {}).get("fbx")
    )
    if not fbx_root:
        raise RuntimeError(f"Model {slug} has no 1k/2k fbx entry on Poly Haven")

    out_dir = MODELS_DIR / slug
    fbx_url = fbx_root["url"]
    fbx_name = fbx_url.rsplit("/", 1)[-1]
    download_file(fbx_url, out_dir / fbx_name, fbx_root.get("size", 0))

    includes = fbx_root.get("include", {})
    for rel_path, meta in includes.items():
        download_file(meta["url"], out_dir / rel_path, meta.get("size", 0))


def download_texture(slug: str) -> None:
    print(f"\n[Texture] {slug}", flush=True)
    info = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    out_dir = TEXTURES_DIR / slug
    for channel in ("Diffuse", "nor_gl", "Rough"):
        ch_entry = info.get(channel, {}).get("1k", {})
        fmt = ch_entry.get("jpg") or ch_entry.get("png")
        if not fmt:
            print(f"  [warn] {slug} missing channel {channel}", flush=True)
            continue
        url = fmt["url"]
        filename = url.rsplit("/", 1)[-1]
        download_file(url, out_dir / filename, fmt.get("size", 0))


def generate_window_mullion_cookie(dest: Path) -> None:
    """生成 512x512 田字格木窗 Spotlight Cookie（四边严格全黑，中间 3x4 柔和冷月窗格）。"""
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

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

    img = img.filter(ImageFilter.GaussianBlur(radius=4.5))
    px = img.load()
    cx = cy = size * 0.5
    max_r = size * 0.46
    fade_start = size * 0.36
    for y in range(size):
        for x in range(size):
            _, _, _, a_val = px[x, y]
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
    print(f"  [gen]  {dest.relative_to(ROOT)}", flush=True)


def generate_moonbeam_shaft(dest: Path) -> None:
    """生成 512x512 柔和斜射体积月光束贴图（四边全透明零硬边，中心带微细窗棂条纹）。"""
    size = 512
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    px = img.load()

    for y in range(size):
        v = y / (size - 1)
        top_fade = min(1.0, v / 0.14)
        bottom_fade = pow(max(0.0, 1.0 - v), 1.45)
        vert = top_fade * bottom_fade
        half_width = 0.24 + v * 0.19
        for x in range(size):
            u = (x / (size - 1)) - 0.5
            if abs(u) >= half_width:
                continue
            norm_u = abs(u) / half_width
            horiz = pow(0.5 * (1.0 + math.cos(math.pi * norm_u)), 1.35)
            rib = 0.78 + 0.22 * math.cos(u * 22.0)
            alpha = max(0.0, min(1.0, vert * horiz * rib))
            px[x, y] = (176, 212, 255, int(round(alpha * 255)))

    img = img.filter(ImageFilter.GaussianBlur(radius=3.0))
    dest.parent.mkdir(parents=True, exist_ok=True)
    img.save(dest)
    print(f"  [gen]  {dest.relative_to(ROOT)}", flush=True)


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
    print(f"  [gen]  {dest.relative_to(ROOT)}", flush=True)


def generate_antique_book_textures(out_dir: Path) -> None:
    """生成 7 套复古精装图书封面+烫金书脊贴图（512x512）及配套浮雕书脊法线贴图。
    UV 约定：U ∈ [0.00, 0.35] 为圆弧书脊（V=0 书底、V=1 书顶），U ∈ [0.35, 1.00] 为封面/封底。
    """
    out_dir.mkdir(parents=True, exist_ok=True)
    size = 512
    spine_w = int(size * 0.35)  # 179 px

    styles = [
        # (filename, base_rgb, gold_rgb, label_rgb, band_pattern, has_call_tag)
        ("book_cover_burgundy.jpg",  (118, 38, 42),   (212, 174, 92),  (34, 44, 38),    [0.19, 0.34, 0.56, 0.84, 0.91], True),
        ("book_cover_emerald.jpg",   (42, 86, 66),    (216, 180, 96),  (196, 178, 138), [0.19, 0.33, 0.58, 0.85],       True),
        ("book_cover_navy.jpg",      (42, 62, 98),    (208, 174, 100), (192, 174, 136), [0.16, 0.34, 0.60, 0.86],       False),
        ("book_cover_walnut.jpg",    (102, 66, 44),   (222, 184, 98),  (124, 36, 36),   [0.19, 0.32, 0.54, 0.86],       True),
        ("book_cover_ochre.jpg",     (158, 118, 70),  (78, 48, 28),    (110, 36, 34),   [0.19, 0.55, 0.83, 0.90],       True),
        ("book_cover_plum.jpg",      (86, 46, 68),    (212, 176, 104), (194, 176, 140), [0.14, 0.32, 0.58, 0.84],       False),
        ("book_cover_parchment.jpg", (174, 156, 124), (118, 52, 42),   (78, 46, 36),    [0.20, 0.52, 0.82],             True),
    ]

    for idx, (fname, base_rgb, gold_rgb, label_rgb, bands, has_call_tag) in enumerate(styles):
        rng = random.Random(104729 + idx * 7919)
        img = Image.new("RGB", (size, size), base_rgb)
        px = img.load()

        # 1. 皮革/布面肌理 + 书脊两侧折痕暗部 + 书顶/书底做旧磨损
        for y in range(size):
            v = 1.0 - (y / (size - 1))  # v=0 书底, v=1 书顶
            edge_v = 0.82 + 0.18 * math.sin(math.pi * min(1.0, max(0.0, v)))
            wear_top = 1.0 - 0.10 * math.exp(-((1.0 - v) * 14.0) ** 2)
            for x in range(size):
                grain = (rng.random() - 0.5) * 14.0
                if x < spine_w:
                    u_s = x / float(spine_w)
                    # 书脊弧面柔和明暗 + 铰链折槽暗线
                    curve = 0.86 + 0.16 * math.sin(math.pi * u_s)
                    hinge = 0.72 if (abs(u_s - 0.05) < 0.025 or abs(u_s - 0.95) < 0.025) else 1.0
                    shade = curve * hinge * edge_v * wear_top
                else:
                    u_c = (x - spine_w) / float(size - spine_w)
                    shade = (0.90 + 0.10 * math.sin(math.pi * u_c)) * edge_v
                r = int(max(0, min(255, base_rgb[0] * shade + grain)))
                g = int(max(0, min(255, base_rgb[1] * shade + grain)))
                b = int(max(0, min(255, base_rgb[2] * shade + grain)))
                px[x, y] = (r, g, b)

        draw = ImageDraw.Draw(img)

        # 2. 书脊烫金竹节线（双金线 + 暗色阴影槽，远近都清晰可读）
        for bv in bands:
            cy = int((1.0 - bv) * size)
            dark_col = tuple(max(0, int(c * 0.45)) for c in base_rgb)
            draw.rectangle([8, cy - 6, spine_w - 9, cy + 6], fill=dark_col)
            draw.rectangle([10, cy - 4, spine_w - 11, cy - 1], fill=gold_rgb)
            draw.rectangle([10, cy + 1, spine_w - 11, cy + 4], fill=gold_rgb)

        # 3. 书脊中上部压金书名牌（V ∈ [0.64, 0.80]；浅米色标签配深褐墨迹，深色标签配烫金字迹）
        ly0 = int((1.0 - 0.80) * size)
        ly1 = int((1.0 - 0.64) * size)
        label_lum = (label_rgb[0] + label_rgb[1] + label_rgb[2]) / 3.0
        stroke_col = (54, 40, 32) if label_lum > 140 else gold_rgb
        draw.rectangle([18, ly0, spine_w - 19, ly1], fill=label_rgb, outline=gold_rgb, width=3)
        draw.rectangle([24, ly0 + 6, spine_w - 25, ly1 - 6], outline=stroke_col, width=1)
        # 模拟三行细密烫金/墨迹书名笔触
        for line_i, frac in enumerate((0.30, 0.52, 0.72)):
            ly = int(ly0 + (ly1 - ly0) * frac)
            pad = 34 if line_i != 1 else 28
            draw.rectangle([pad, ly - 2, spine_w - pad, ly + 2], fill=stroke_col)

        # 4. 书脊中部菱形/十字烫金小徽记（V ≈ 0.44）
        my = int((1.0 - 0.44) * size)
        mx = spine_w // 2
        draw.polygon([(mx, my - 13), (mx + 11, my), (mx, my + 13), (mx - 11, my)], outline=gold_rgb, fill=None)
        draw.ellipse([mx - 4, my - 4, mx + 4, my + 4], fill=gold_rgb)

        # 5. 部分图书底部贴上旧校舍图书室米白索书号小签（V ∈ [0.06, 0.13]）
        if has_call_tag:
            ty0 = int((1.0 - 0.135) * size)
            ty1 = int((1.0 - 0.055) * size)
            tag_bg = (212, 198, 168)
            tag_ink = (46, 40, 36)
            draw.rectangle([28, ty0, spine_w - 29, ty1], fill=tag_bg, outline=(128, 114, 92), width=2)
            draw.rectangle([42, ty0 + 11, spine_w - 43, ty0 + 15], fill=tag_ink)
            draw.rectangle([52, ty0 + 22, spine_w - 53, ty0 + 26], fill=tag_ink)

        # 6. 封面压纹双框
        draw.rectangle([spine_w + 18, 22, size - 18, size - 22], outline=gold_rgb, width=2)
        draw.rectangle([spine_w + 28, 32, size - 28, size - 32], outline=tuple(max(0, int(c * 0.55)) for c in base_rgb), width=2)

        img = img.filter(ImageFilter.GaussianBlur(radius=0.45))
        dest = out_dir / fname
        img.save(dest, quality=88)
        print(f"  [gen]  {dest.relative_to(ROOT)}", flush=True)

    # 7. 配套书脊浮雕法线贴图（让烛光与月光在书脊竹节凸筋与皮革颗粒上产生细腻高光）
    rng_n = random.Random(314159)
    hmap = [[0.0] * size for _ in range(size)]
    rib_vs = [0.14, 0.30, 0.56, 0.84]
    for y in range(size):
        v = 1.0 - (y / (size - 1))
        rib = 0.0
        for rv in rib_vs:
            d = abs(v - rv)
            if d < 0.016:
                rib = max(rib, math.cos((d / 0.016) * math.pi * 0.5) * 0.85)
        for x in range(size):
            bump = (rng_n.random() - 0.5) * 0.16
            if x < spine_w:
                u_s = x / float(spine_w)
                if abs(u_s - 0.05) < 0.022 or abs(u_s - 0.95) < 0.022:
                    bump -= 0.55
                else:
                    bump += rib
            hmap[y][x] = bump

    nor = Image.new("RGB", (size, size), (128, 128, 255))
    npx = nor.load()
    strength = 2.6
    for y in range(size):
        ym = max(0, y - 1)
        yp = min(size - 1, y + 1)
        for x in range(size):
            xm = max(0, x - 1)
            xp = min(size - 1, x + 1)
            dx = (hmap[y][xp] - hmap[y][xm]) * strength
            dy = (hmap[yp][x] - hmap[ym][x]) * strength
            nx, ny, nz = -dx, dy, 1.0
            inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
            npx[x, y] = (
                int((nx * inv * 0.5 + 0.5) * 255),
                int((ny * inv * 0.5 + 0.5) * 255),
                int((nz * inv * 0.5 + 0.5) * 255),
            )
    nor_dest = out_dir / "book_cover_normal.png"
    nor.save(nor_dest)
    print(f"  [gen]  {nor_dest.relative_to(ROOT)}", flush=True)


def main() -> int:
    for slug in MODEL_SLUGS:
        download_model(slug)
    for slug in TEXTURE_SLUGS:
        download_texture(slug)

    print("\n[RoomFx] Generating procedural moonlight & antique book textures...", flush=True)
    generate_window_mullion_cookie(ROOMFX_DIR / "window_mullion_cookie.png")
    generate_moonbeam_shaft(ROOMFX_DIR / "moonbeam_shaft.png")
    generate_moon_disc_glow(ROOMFX_DIR / "moon_disc_glow.png")
    generate_antique_book_textures(ROOMFX_DIR / "Books")
    print("\nAll room assets ready!", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
