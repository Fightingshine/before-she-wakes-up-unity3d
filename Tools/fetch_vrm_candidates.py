#!/usr/bin/env python3
"""
通过国内镜像 (ghfast.top) 拉取 UniVRM 0.131.4 与候选校园 3D VRM 模型至 Tools/vrm_cache/，
自动解析每个 .vrm (GLB) 内嵌的官方预览头像与元信息，并拼合带编号与授权标注的选角一览图。
"""

import json
import struct
import sys
import time
import urllib.request
from io import BytesIO
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
CACHE_DIR = ROOT / "Tools" / "vrm_cache"
THUMB_DIR = CACHE_DIR / "thumbs"

MIRROR = "https://ghfast.top/"
HEADERS = {"User-Agent": "ColdHerVrmFetcher/1.0"}

UNIVRM_PKG_NAME = "UniVRM-0.131.4_efd2.unitypackage"
UNIVRM_URL = f"https://github.com/vrm-c/UniVRM/releases/download/v0.131.4/{UNIVRM_PKG_NAME}"

CANDIDATES = [
    ("01_AliciaSolid", "https://raw.githubusercontent.com/vrm-c/UniVRM/master/Tests/Models/Alicia_vrm-0.51/AliciaSolid_vrm-0.51.vrm", "Niconico 免费授权"),
    ("02_AvatarSample_A", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/stable/AvatarSample_A.vrm", "VRoid 官方免费商用"),
    ("03_AvatarSample_B", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/stable/AvatarSample_B.vrm", "VRoid 官方免费商用"),
    ("04_AvatarSample_C", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/stable/AvatarSample_C.vrm", "VRoid 官方免费商用"),
    ("05_Sendagaya_Shibu", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/beta/Sendagaya_Shibu.vrm", "VRoid CC0"),
    ("06_Sakurada_Fumiriya", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/beta/Sakurada_Fumiriya.vrm", "VRoid CC0"),
    ("07_Victoria_Rubin", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/beta/Victoria_Rubin.vrm", "VRoid CC0"),
    ("08_Vivi", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/beta/Vivi.vrm", "VRoid CC0"),
    ("09_Vita", "https://raw.githubusercontent.com/madjin/vrm-samples/master/vroid/beta/Vita.vrm", "VRoid CC0"),
]


def download(url: str, dest: Path, retries: int = 3) -> bool:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 100_000:
        print(f"  [skip] {dest.name} ({dest.stat().st_size // 1024} KB)", flush=True)
        return True
    for candidate_url in (MIRROR + url, url):
        for attempt in range(1, retries + 1):
            try:
                req = urllib.request.Request(candidate_url, headers=HEADERS)
                with urllib.request.urlopen(req, timeout=60) as resp:
                    data = resp.read()
                if len(data) < 50_000:
                    raise RuntimeError(f"Suspiciously small payload ({len(data)} bytes)")
                dest.write_bytes(data)
                print(f"  [ok]   {dest.name} ({len(data) // 1024} KB)", flush=True)
                return True
            except Exception as exc:
                print(f"  [retry {attempt}] {dest.name} via {candidate_url[:28]}...: {exc}", flush=True)
                time.sleep(1.2 * attempt)
    return False


def extract_vrm_thumbnail(vrm_path: Path):
    """解析 VRM (GLB 2.0) 二进制块，提取 meta 信息与内嵌官方预览图。"""
    raw = vrm_path.read_bytes()
    magic, version, length = struct.unpack_from("<4sII", raw, 0)
    if magic != b"glTF":
        return {}, None

    offset = 12
    json_chunk = None
    bin_chunk = None
    while offset < len(raw):
        chunk_len, chunk_type = struct.unpack_from("<I4s", raw, offset)
        offset += 8
        chunk_data = raw[offset : offset + chunk_len]
        offset += chunk_len
        if chunk_type == b"JSON":
            json_chunk = json.loads(chunk_data.decode("utf-8"))
        elif chunk_type == b"BIN\x00":
            bin_chunk = chunk_data

    if not json_chunk:
        return {}, None

    meta = json_chunk.get("extensions", {}).get("VRM", {}).get("meta", {})
    tex_idx = meta.get("texture", -1)
    if tex_idx is None or tex_idx < 0 or bin_chunk is None:
        return meta, None

    textures = json_chunk.get("textures", [])
    images = json_chunk.get("images", [])
    views = json_chunk.get("bufferViews", [])
    if tex_idx >= len(textures):
        return meta, None
    img_idx = textures[tex_idx].get("source", -1)
    if img_idx < 0 or img_idx >= len(images):
        return meta, None
    bv_idx = images[img_idx].get("bufferView", -1)
    if bv_idx < 0 or bv_idx >= len(views):
        return meta, None

    bv = views[bv_idx]
    b_off = bv.get("byteOffset", 0)
    b_len = bv.get("byteLength", 0)
    img_bytes = bin_chunk[b_off : b_off + b_len]
    try:
        im = Image.open(BytesIO(img_bytes)).convert("RGBA")
        return meta, im
    except Exception:
        return meta, None


def load_cn_font(size: int):
    for fp in (
        r"C:\Windows\Fonts\msyhbd.ttc",
        r"C:\Windows\Fonts\msyh.ttc",
        r"C:\Windows\Fonts\simhei.ttf",
    ):
        if Path(fp).exists():
            return ImageFont.truetype(fp, size)
    return ImageFont.load_default()


def main() -> int:
    CACHE_DIR.mkdir(parents=True, exist_ok=True)
    THUMB_DIR.mkdir(parents=True, exist_ok=True)

    print("[1/3] Downloading UniVRM 0.131.4 UnityPackage...", flush=True)
    download(UNIVRM_URL, CACHE_DIR / UNIVRM_PKG_NAME)

    print("\n[2/3] Downloading candidate VRM student models...", flush=True)
    records = []
    for key, url, lic_label in CANDIDATES:
        dest = CACHE_DIR / f"{key}.vrm"
        ok = download(url, dest)
        if not ok:
            continue
        meta, thumb = extract_vrm_thumbnail(dest)
        title = meta.get("title") or key
        if thumb is not None:
            thumb.save(THUMB_DIR / f"{key}.png")
        records.append((key, title, lic_label, thumb))
        print(f"       -> meta title='{title}', has_thumb={thumb is not None}", flush=True)

    print("\n[3/3] Composing candidate preview sheet...", flush=True)
    cols = 3
    rows = (len(records) + cols - 1) // cols
    cell_w, cell_h = 360, 420
    pad = 18
    sheet = Image.new("RGB", (cols * cell_w + (cols + 1) * pad, rows * cell_h + (rows + 1) * pad), (24, 21, 19))
    draw = ImageDraw.Draw(sheet)
    f_title = load_cn_font(22)
    f_sub = load_cn_font(16)

    for idx, (key, title, lic_label, thumb) in enumerate(records):
        r, c = divmod(idx, cols)
        x0 = pad + c * (cell_w + pad)
        y0 = pad + r * (cell_h + pad)
        draw.rounded_rectangle([x0, y0, x0 + cell_w, y0 + cell_h], radius=12, fill=(38, 34, 30), outline=(128, 102, 68), width=2)
        if thumb is not None:
            im = thumb.copy()
            im.thumbnail((cell_w - 24, 330), Image.Resampling.LANCZOS)
            bg = Image.new("RGB", im.size, (32, 36, 46))
            bg.paste(im, (0, 0), im)
            px = x0 + (cell_w - bg.width) // 2
            py = y0 + 14 + (330 - bg.height) // 2
            sheet.paste(bg, (px, py))
        draw.text((x0 + 16, y0 + 354), f"{key}", fill=(242, 232, 210), font=f_title)
        draw.text((x0 + 16, y0 + 384), f"{title[:22]} | {lic_label}", fill=(186, 168, 140), font=f_sub)

    out_sheet = CACHE_DIR / "candidates_preview.png"
    sheet.save(out_sheet)
    print(f"Saved preview contact sheet: {out_sheet}", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
