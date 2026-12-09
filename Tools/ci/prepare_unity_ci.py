#!/usr/bin/env python3
"""Prepare a Tuanjie (Unity CN) project checkout for official international Unity LTS CI builds.

Runs ONLY inside ephemeral GitHub Actions runners so the local Tuanjie workspace stays untouched:
1. Converts `%TAG !u! tag:yousandi.cn,2023:` -> `%TAG !u! tag:unity3d.com,2011:` in YAML assets.
2. Removes Tuanjie-only / local-path / editor-MCP packages from `Packages/manifest.json`
   and removes `Packages/packages-lock.json` so Unity resolves clean official UPM packages.
3. Resets `ProjectSettings/PackageManagerSettings.asset` default registry URL to `packages.unity.com`.
4. Aligns `ProjectSettings/ProjectVersion.txt` to the requested Unity LTS version.
5. Sets `AndroidTargetSdkVersion: 0` (Auto) and updates `bundleVersion` / `AndroidBundleVersionCode`.
"""

from __future__ import annotations

import argparse
import json
import pathlib
import re
import sys

TUANJIE_TAG = b"%TAG !u! tag:yousandi.cn,2023:"
UNITY_TAG = b"%TAG !u! tag:unity3d.com,2011:"

YAML_EXTS = {
    ".unity",
    ".prefab",
    ".asset",
    ".mat",
    ".controller",
    ".anim",
    ".meta",
    ".lighting",
    ".overridecontroller",
    ".playable",
    ".mask",
    ".mixer",
    ".flare",
    ".guiskin",
    ".fontsettings",
    ".physicmaterial",
    ".physicsmaterial2d",
    ".rendertexture",
    ".shadervariants",
}

STRIP_PACKAGE_PREFIXES = (
    "cn.tuanjie.",
    "cn.unity.uos.",
    "com.coplaydev.",
)


def rewrite_yaml_tags(root: pathlib.Path, dry_run: bool) -> int:
    changed = 0
    for sub in ("Assets", "ProjectSettings"):
        base = root / sub
        if not base.exists():
            continue
        for path in base.rglob("*"):
            if not path.is_file():
                continue
            if sub == "Assets" and path.suffix.lower() not in YAML_EXTS:
                continue
            try:
                raw = path.read_bytes()
            except OSError:
                continue
            if TUANJIE_TAG not in raw[:256]:
                continue
            updated = raw.replace(TUANJIE_TAG, UNITY_TAG, 1)
            changed += 1
            if not dry_run:
                path.write_bytes(updated)
    return changed


def sanitize_packages(root: pathlib.Path, dry_run: bool) -> list[str]:
    manifest_path = root / "Packages" / "manifest.json"
    lock_path = root / "Packages" / "packages-lock.json"
    removed: list[str] = []

    if manifest_path.exists():
        data = json.loads(manifest_path.read_text(encoding="utf-8"))
        deps = data.get("dependencies", {})
        for pkg in list(deps.keys()):
            val = str(deps[pkg])
            if any(pkg.startswith(prefix) for prefix in STRIP_PACKAGE_PREFIXES) or val.startswith("file:../"):
                removed.append(pkg)
                del deps[pkg]

        registries = data.get("scopedRegistries")
        if isinstance(registries, list):
            kept_regs = []
            for reg in registries:
                scopes = [
                    s for s in reg.get("scopes", [])
                    if not any(s.startswith(prefix.rstrip(".")) for prefix in STRIP_PACKAGE_PREFIXES)
                ]
                if scopes:
                    reg["scopes"] = scopes
                    kept_regs.append(reg)
            if kept_regs:
                data["scopedRegistries"] = kept_regs
            else:
                data.pop("scopedRegistries", None)

        if not dry_run:
            manifest_path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    if lock_path.exists() and not dry_run:
        lock_path.unlink()

    pm_settings = root / "ProjectSettings" / "PackageManagerSettings.asset"
    if pm_settings.exists():
        text = pm_settings.read_text(encoding="utf-8", errors="replace")
        if "https://packages.tuanjie.cn" in text:
            text = text.replace("https://packages.tuanjie.cn", "https://packages.unity.com")
            if not dry_run:
                pm_settings.write_text(text, encoding="utf-8")

    return removed


def update_project_version(root: pathlib.Path, unity_version: str, dry_run: bool) -> None:
    pv = root / "ProjectSettings" / "ProjectVersion.txt"
    content = f"m_EditorVersion: {unity_version}\n"
    if not dry_run:
        pv.write_text(content, encoding="utf-8")


def patch_project_settings(
    root: pathlib.Path,
    version: str | None,
    version_code: int | None,
    dry_run: bool,
) -> list[str]:
    ps_path = root / "ProjectSettings" / "ProjectSettings.asset"
    if not ps_path.exists():
        return []

    text = ps_path.read_text(encoding="utf-8", errors="replace")
    notes: list[str] = []

    # Use Automatic (highest installed) Android target SDK inside Unity CI Docker images
    new_text, n_sdk = re.subn(
        r"(?m)^(\s*AndroidTargetSdkVersion:\s*)\d+\s*$",
        r"\g<1>0",
        text,
        count=1,
    )
    if n_sdk:
        text = new_text
        notes.append("AndroidTargetSdkVersion -> 0 (Auto)")

    if version:
        new_text, n_ver = re.subn(
            r"(?m)^(\s*bundleVersion:\s*).*$",
            rf"\g<1>{version}",
            text,
            count=1,
        )
        if n_ver:
            text = new_text
            notes.append(f"bundleVersion -> {version}")

    if version_code is not None and version_code > 0:
        new_text, n_code = re.subn(
            r"(?m)^(\s*AndroidBundleVersionCode:\s*)\d+\s*$",
            rf"\g<1>{version_code}",
            text,
            count=1,
        )
        if n_code:
            text = new_text
            notes.append(f"AndroidBundleVersionCode -> {version_code}")

    if not dry_run:
        ps_path.write_text(text, encoding="utf-8")
    return notes


def main() -> int:
    parser = argparse.ArgumentParser(description="Prepare Tuanjie project for official Unity CI builds.")
    parser.add_argument("--root", default=".", help="Repository root directory")
    parser.add_argument("--unity-version", default="2022.3.62f1", help="Target official Unity version")
    parser.add_argument("--version", default=None, help="Optional bundleVersion override")
    parser.add_argument("--version-code", type=int, default=None, help="Optional AndroidBundleVersionCode override")
    parser.add_argument("--dry-run", action="store_true", help="Inspect changes without modifying files")
    args = parser.parse_args()

    root = pathlib.Path(args.root).resolve()
    mode = "DRY-RUN" if args.dry_run else "APPLY"
    print(f"[prepare_unity_ci] mode={mode} root={root} unity={args.unity_version}")

    yaml_count = rewrite_yaml_tags(root, dry_run=args.dry_run)
    removed_pkgs = sanitize_packages(root, dry_run=args.dry_run)
    update_project_version(root, args.unity_version, dry_run=args.dry_run)
    ps_notes = patch_project_settings(root, args.version, args.version_code, dry_run=args.dry_run)

    print(f"[prepare_unity_ci] YAML tags rewritten (yousandi -> unity3d): {yaml_count}")
    print(f"[prepare_unity_ci] Packages removed from manifest.json: {removed_pkgs}")
    print(f"[prepare_unity_ci] ProjectSettings updates: {ps_notes}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
