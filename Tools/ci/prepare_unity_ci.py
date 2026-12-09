#!/usr/bin/env python3
"""Prepare a Tuanjie (Unity CN) project checkout for official international Unity LTS CI builds.

Runs ONLY inside ephemeral GitHub Actions runners so the local Tuanjie workspace stays untouched:
1. Converts `%TAG !u! tag:yousandi.cn,2023:` -> `%TAG !u! tag:unity3d.com,2011:` in YAML assets.
2. Restores Tuanjie 56-char Base64 `.meta` GUIDs back to their exact standard 32-hex Unity GUIDs
   using `Tools/ci/guid_map.json` (exported from `AssetDatabase.AssetPathToGUID`).
3. Removes Tuanjie-only / local-path / editor-MCP packages (including Tuanjie's builtin
   `com.unity.modules.infinity`) from `Packages/manifest.json` and deletes `Packages/packages-lock.json`
   so official Unity resolves clean UPM packages.
4. Removes Tuanjie-only `ProjectSettings/*.asset` files (`AutoStreamingSettings`,
   `TextureManagerSettings`, `ThreadInfoSettings`, and Tuanjie `PackageManagerSettings`).
5. Aligns `ProjectSettings/ProjectVersion.txt` to the requested Unity LTS version.
6. Aligns `AndroidTargetSdkVersion` (default 34 for GameCI `sdkmanager` + Unity 2022.3 LTS AGP)
   and updates `bundleVersion` / `AndroidBundleVersionCode`.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import pathlib
import re
import sys

TUANJIE_TAG = b"%TAG !u! tag:yousandi.cn,2023:"
UNITY_TAG = b"%TAG !u! tag:unity3d.com,2011:"
HEX32_RE = re.compile(r"^[0-9a-fA-F]{32}$")
META_GUID_LINE_RE = re.compile(r"(?m)^(guid:\s*)(\S+)(\s*)$")

YAML_EXTS = {
    ".unity",
    ".scene",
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

# Tuanjie-only builtin modules whose names still use the com.unity.modules.* prefix
STRIP_EXACT_PACKAGES = {
    "com.unity.modules.infinity",
}

TUANJIE_ONLY_PROJECT_SETTINGS = (
    "AutoStreamingSettings.asset",
    "TextureManagerSettings.asset",
    "ThreadInfoSettings.asset",
    "PackageManagerSettings.asset",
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


def convert_tuanjie_meta_guids(root: pathlib.Path, dry_run: bool) -> dict[str, int]:
    map_path = root / "Tools" / "ci" / "guid_map.json"
    tuanjie_to_unity: dict[str, str] = {}
    path_to_unity: dict[str, str] = {}
    if map_path.exists():
        data = json.loads(map_path.read_text(encoding="utf-8"))
        tuanjie_to_unity = data.get("tuanjie_to_unity_guid", {})
        path_to_unity = data.get("path_to_unity_guid", {})

    stats = {"already_hex32": 0, "mapped": 0, "fallback_md5": 0}
    seen_guids: dict[str, str] = {}
    fallback_paths: list[str] = []

    for sub in ("Assets", "Packages"):
        base = root / sub
        if not base.exists():
            continue
        for meta_path in sorted(base.rglob("*.meta")):
            if not meta_path.is_file():
                continue
            text = meta_path.read_text(encoding="utf-8", errors="replace")
            m = META_GUID_LINE_RE.search(text)
            if not m:
                continue
            raw_guid = m.group(2)
            rel_meta = meta_path.relative_to(root).as_posix()
            rel_asset = rel_meta[:-5] if rel_meta.endswith(".meta") else rel_meta

            if HEX32_RE.match(raw_guid):
                final_guid = raw_guid.lower()
                stats["already_hex32"] += 1
            else:
                final_guid = tuanjie_to_unity.get(raw_guid) or path_to_unity.get(rel_asset)
                if final_guid and HEX32_RE.match(final_guid):
                    final_guid = final_guid.lower()
                    stats["mapped"] += 1
                else:
                    final_guid = hashlib.md5(raw_guid.encode("utf-8")).hexdigest()
                    stats["fallback_md5"] += 1
                    fallback_paths.append(rel_asset)

                updated = (
                    text[: m.start(2)]
                    + final_guid
                    + text[m.end(2) :]
                )
                if not dry_run:
                    meta_path.write_text(updated, encoding="utf-8", newline="")

            if final_guid in seen_guids and seen_guids[final_guid] != rel_meta:
                raise RuntimeError(
                    f"GUID collision detected: {final_guid} for {seen_guids[final_guid]} and {rel_meta}"
                )
            seen_guids[final_guid] = rel_meta

    if fallback_paths:
        sample = ", ".join(fallback_paths[:10])
        print(
            f"::warning::[prepare_unity_ci] {len(fallback_paths)} .meta files were not in Tools/ci/guid_map.json "
            f"and used MD5 fallback ({sample}). Run '冰冷的她/9. 导出国际版 CI GUID 映射表' in Tuanjie to keep references exact."
        )
    return stats


def sanitize_packages(root: pathlib.Path, dry_run: bool) -> list[str]:
    manifest_path = root / "Packages" / "manifest.json"
    lock_path = root / "Packages" / "packages-lock.json"
    removed: list[str] = []

    if manifest_path.exists():
        data = json.loads(manifest_path.read_text(encoding="utf-8"))
        deps = data.get("dependencies", {})
        for pkg in list(deps.keys()):
            val = str(deps[pkg])
            if (
                pkg in STRIP_EXACT_PACKAGES
                or any(pkg.startswith(prefix) for prefix in STRIP_PACKAGE_PREFIXES)
                or val.startswith("file:../")
            ):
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

    return removed


def remove_tuanjie_project_settings(root: pathlib.Path, dry_run: bool) -> list[str]:
    removed: list[str] = []
    ps_dir = root / "ProjectSettings"
    for name in TUANJIE_ONLY_PROJECT_SETTINGS:
        p = ps_dir / name
        if p.exists():
            removed.append(name)
            if not dry_run:
                p.unlink()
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
    android_target_sdk: int | None,
    dry_run: bool,
) -> list[str]:
    ps_path = root / "ProjectSettings" / "ProjectSettings.asset"
    if not ps_path.exists():
        return []

    text = ps_path.read_text(encoding="utf-8", errors="replace")
    notes: list[str] = []

    # GameCI entrypoint.sh greps AndroidTargetSdkVersion and runs `sdkmanager "platforms;android-<N>"`.
    # Keep it as an explicit valid API level (34 for Unity 2022.3 LTS + AGP 7.4) instead of 0.
    if android_target_sdk is not None and android_target_sdk > 0:
        new_text, n_sdk = re.subn(
            r"(?m)^(\s*AndroidTargetSdkVersion:\s*)\d+\s*$",
            rf"\g<1>{android_target_sdk}",
            text,
            count=1,
        )
        if n_sdk:
            text = new_text
            notes.append(f"AndroidTargetSdkVersion -> {android_target_sdk}")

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
    parser.add_argument("--android-target-sdk", type=int, default=34, help="AndroidTargetSdkVersion for CI (default 34)")
    parser.add_argument("--dry-run", action="store_true", help="Inspect changes without modifying files")
    args = parser.parse_args()

    root = pathlib.Path(args.root).resolve()
    mode = "DRY-RUN" if args.dry_run else "APPLY"
    print(f"[prepare_unity_ci] mode={mode} root={root} unity={args.unity_version}")

    yaml_count = rewrite_yaml_tags(root, dry_run=args.dry_run)
    guid_stats = convert_tuanjie_meta_guids(root, dry_run=args.dry_run)
    removed_pkgs = sanitize_packages(root, dry_run=args.dry_run)
    removed_ps = remove_tuanjie_project_settings(root, dry_run=args.dry_run)
    update_project_version(root, args.unity_version, dry_run=args.dry_run)
    ps_notes = patch_project_settings(
        root,
        args.version,
        args.version_code,
        args.android_target_sdk,
        dry_run=args.dry_run,
    )

    print(f"[prepare_unity_ci] YAML tags rewritten (yousandi -> unity3d): {yaml_count}")
    print(f"[prepare_unity_ci] Meta GUIDs normalized: {guid_stats}")
    print(f"[prepare_unity_ci] Packages removed from manifest.json: {removed_pkgs}")
    print(f"[prepare_unity_ci] Tuanjie ProjectSettings removed: {removed_ps}")
    print(f"[prepare_unity_ci] ProjectSettings updates: {ps_notes}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
