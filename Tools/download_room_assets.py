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


def main() -> int:
    for slug in MODEL_SLUGS:
        download_model(slug)
    for slug in TEXTURE_SLUGS:
        download_texture(slug)

    print("\n[RoomFx] Generating procedural moonlight textures...", flush=True)
    generate_window_mullion_cookie(ROOMFX_DIR / "window_mullion_cookie.png")
    generate_moonbeam_shaft(ROOMFX_DIR / "moonbeam_shaft.png")
    generate_moon_disc_glow(ROOMFX_DIR / "moon_disc_glow.png")
    print("\nAll room assets ready!", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
