#!/usr/bin/env python3
"""
Deterministic VPM (VRChat Package Manager / ALCOM / VCC) package builder & listing generator.
Builds ZIP archives for every package under Packages/<id>/ and updates index.json directly
for zero-config hosting via raw.githubusercontent.com (no GitHub Pages required).
"""
import argparse
import hashlib
import json
import os
import zipfile
from pathlib import Path

OWNER = "alcoinuser"
REPO_NAME = "VRC_Repository"
BRANCH = "main"
REPO_ID = "com.alcoinuser.vpm-repo"
REPO_TITLE = "alcoinuser VPM Repository"
LISTING_URL = f"https://raw.githubusercontent.com/{OWNER}/{REPO_NAME}/{BRANCH}/index.json"
GITHUB_REPO_URL = f"https://github.com/{OWNER}/{REPO_NAME}"

FIXED_ZIP_TIME = (2026, 1, 1, 0, 0, 0)
IGNORED_NAMES = {".DS_Store", "Thumbs.db", "desktop.ini"}


def build_deterministic_zip(pkg_dir: Path, zip_path: Path, pkg_json_data: dict) -> str:
    zip_path.parent.mkdir(parents=True, exist_ok=True)
    rel_files = []
    for root, dirs, files in os.walk(pkg_dir):
        dirs[:] = sorted(d for d in dirs if d not in IGNORED_NAMES and not d.startswith(".git"))
        for fn in sorted(files):
            if fn in IGNORED_NAMES:
                continue
            full = Path(root) / fn
            rel = full.relative_to(pkg_dir).as_posix()
            rel_files.append((rel, full))

    rel_files.sort(key=lambda item: item[0])

    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for rel, full in rel_files:
            zi = zipfile.ZipInfo(filename=rel, date_time=FIXED_ZIP_TIME)
            zi.compress_type = zipfile.ZIP_DEFLATED
            zi.external_attr = 0o644 << 16
            if rel == "package.json":
                payload = (json.dumps(pkg_json_data, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
            else:
                payload = full.read_bytes()
            zf.writestr(zi, payload)

    h = hashlib.sha256()
    with open(zip_path, "rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def main():
    parser = argparse.ArgumentParser(description="Build VPM ZIPs and update root index.json.")
    parser.add_argument("--repo-root", default=".", help="Repository root containing Packages/")
    parser.add_argument("--dist-dir", default="dist", help="Output directory for ZIPs and manifest.json")
    parser.add_argument("--index-out", default="index.json", help="Output path for VPM listing index.json")
    parser.add_argument("--existing-index", default="index.json", help="Optional existing index.json to preserve older versions")
    parser.add_argument("--force-overwrite", action="store_true", help="Overwrite existing version entries even if already listed")
    args = parser.parse_args()

    repo_root = Path(args.repo_root).resolve()
    packages_dir = repo_root / "Packages"
    dist_dir = Path(args.dist_dir).resolve()
    index_out = Path(args.index_out).resolve()
    dist_dir.mkdir(parents=True, exist_ok=True)
    index_out.parent.mkdir(parents=True, exist_ok=True)

    # Preserve older released versions from existing index.json
    listing = {
        "name": REPO_TITLE,
        "author": OWNER,
        "url": LISTING_URL,
        "id": REPO_ID,
        "packages": {},
    }
    if args.existing_index and Path(args.existing_index).is_file():
        try:
            prev = json.loads(Path(args.existing_index).read_text(encoding="utf-8"))
            if isinstance(prev, dict) and isinstance(prev.get("packages"), dict):
                listing["packages"] = prev["packages"]
        except Exception as exc:
            print(f"[WARN] Could not parse existing index ({args.existing_index}): {exc}")

    manifest = []

    for pkg_json_path in sorted(packages_dir.glob("*/package.json")):
        pkg_dir = pkg_json_path.parent
        pkg_data = json.loads(pkg_json_path.read_text(encoding="utf-8"))
        name = pkg_data["name"]
        version = pkg_data["version"]

        tag = f"{name}-v{version}"
        zip_name = f"{name}-{version}.zip"
        download_url = f"{GITHUB_REPO_URL}/releases/download/{tag}/{zip_name}"

        pkg_data_for_zip = dict(pkg_data)
        pkg_data_for_zip["url"] = download_url
        pkg_data_for_zip.pop("zipSHA256", None)

        zip_path = dist_dir / zip_name
        sha256 = build_deterministic_zip(pkg_dir, zip_path, pkg_data_for_zip)

        entry = dict(pkg_data_for_zip)
        entry["zipSHA256"] = sha256

        pkg_bucket = listing["packages"].setdefault(name, {"versions": {}})
        versions_map = pkg_bucket.setdefault("versions", {})

        already_published = version in versions_map
        if not already_published or args.force_overwrite:
            versions_map[version] = entry

        manifest.append({
            "name": name,
            "displayName": pkg_data.get("displayName", name),
            "version": version,
            "tag": tag,
            "zipName": zip_name,
            "zipPath": str(zip_path),
            "url": download_url,
            "zipSHA256": sha256,
            "description": pkg_data.get("description", ""),
        })
        print(f"[OK] Built {zip_name} (sha256={sha256[:12]}...)")

    (dist_dir / "manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    index_out.write_text(
        json.dumps(listing, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"[OK] Wrote {index_out}")


if __name__ == "__main__":
    main()
