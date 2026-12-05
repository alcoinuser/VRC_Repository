#!/usr/bin/env python3
"""
Deterministic VPM (VRChat Package Manager / ALCOM / VCC) package builder & listing generator.
Builds ZIP archives for every package under Packages/<id>/ and generates public/index.json + public/index.html.
"""
import argparse
import hashlib
import html
import json
import os
import urllib.parse
import zipfile
from pathlib import Path

OWNER = "alcoinuser"
REPO_NAME = "VRC_Repository"
REPO_ID = "com.alcoinuser.vpm-repo"
REPO_TITLE = "alcoinuser VPM Repository"
PAGES_BASE_URL = f"https://{OWNER}.github.io/{REPO_NAME}"
LISTING_URL = f"{PAGES_BASE_URL}/index.json"
GITHUB_REPO_URL = f"https://github.com/{OWNER}/{REPO_NAME}"

FIXED_ZIP_TIME = (2026, 1, 1, 0, 0, 0)
IGNORED_NAMES = {".DS_Store", "Thumbs.db", "desktop.ini"}


def parse_semver(ver: str):
    parts = ver.split("-", 1)[0].split(".")
    nums = []
    for p in parts[:3]:
        try:
            nums.append(int(p))
        except ValueError:
            nums.append(0)
    while len(nums) < 3:
        nums.append(0)
    return tuple(nums)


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


def render_landing_html(listing: dict) -> str:
    add_vcc_url = "vcc://vpm/addRepo?url=" + urllib.parse.quote(LISTING_URL, safe="")
    cards = []

    for pkg_id, pkg_info in sorted(listing.get("packages", {}).items()):
        versions = pkg_info.get("versions", {})
        if not versions:
            continue
        sorted_vers = sorted(versions.keys(), key=parse_semver, reverse=True)
        latest_ver = sorted_vers[0]
        meta = versions[latest_ver]

        display_name = html.escape(meta.get("displayName", pkg_id))
        desc = html.escape(meta.get("description", ""))
        zip_url = html.escape(meta.get("url", ""))
        ver_badges = " ".join(f'<span class="ver-chip">v{html.escape(v)}</span>' for v in sorted_vers[:5])

        cards.append(f"""
        <article class="card">
          <div class="card-head">
            <div>
              <h2>{display_name}</h2>
              <code class="pkg-id">{html.escape(pkg_id)}</code>
            </div>
            <span class="latest-badge">v{html.escape(latest_ver)}</span>
          </div>
          <p class="desc">{desc}</p>
          <div class="card-foot">
            <div class="versions">{ver_badges}</div>
            <a class="dl-link" href="{zip_url}">ZIP ダウンロード</a>
          </div>
        </article>""")

    cards_html = "\n".join(cards)
    return f"""<!DOCTYPE html>
<html lang="ja">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>{html.escape(REPO_TITLE)}</title>
  <style>
    :root {{
      --bg: #0f172a;
      --surface: #1e293b;
      --border: #334155;
      --text: #f1f5f9;
      --muted: #94a3b8;
      --accent: #38bdf8;
      --accent-hover: #0ea5e9;
    }}
    * {{ box-sizing: border-box; }}
    body {{
      margin: 0;
      font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", "Hiragino Kaku Gothic ProN", "Yu Gothic", sans-serif;
      background: radial-gradient(circle at top, #172554 0%, var(--bg) 52%);
      color: var(--text);
      min-height: 100vh;
      line-height: 1.6;
    }}
    .wrap {{
      max-width: 860px;
      margin: 0 auto;
      padding: 48px 20px 64px;
    }}
    header {{
      text-align: center;
      margin-bottom: 36px;
    }}
    h1 {{
      margin: 0 0 8px;
      font-size: 2rem;
      letter-spacing: -0.02em;
    }}
    .subtitle {{
      margin: 0 0 24px;
      color: var(--muted);
    }}
    .actions {{
      display: flex;
      flex-wrap: wrap;
      gap: 12px;
      justify-content: center;
      margin-bottom: 16px;
    }}
    .btn {{
      display: inline-flex;
      align-items: center;
      gap: 8px;
      padding: 12px 22px;
      border-radius: 10px;
      font-weight: 600;
      text-decoration: none;
      cursor: pointer;
      border: 1px solid transparent;
      font-size: 0.95rem;
      transition: background 0.15s, border-color 0.15s, transform 0.1s;
    }}
    .btn:active {{ transform: translateY(1px); }}
    .btn-primary {{
      background: var(--accent);
      color: #082f49;
    }}
    .btn-primary:hover {{ background: var(--accent-hover); }}
    .btn-secondary {{
      background: var(--surface);
      color: var(--text);
      border-color: var(--border);
    }}
    .btn-secondary:hover {{ border-color: var(--accent); }}
    .url-box {{
      display: inline-block;
      background: rgba(15, 23, 42, 0.7);
      border: 1px solid var(--border);
      padding: 8px 14px;
      border-radius: 8px;
      font-size: 0.85rem;
      color: var(--muted);
      word-break: break-all;
    }}
    .grid {{
      display: grid;
      gap: 16px;
    }}
    .card {{
      background: rgba(30, 41, 59, 0.85);
      border: 1px solid var(--border);
      border-radius: 14px;
      padding: 20px 22px;
    }}
    .card-head {{
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 12px;
    }}
    .card h2 {{
      margin: 0 0 4px;
      font-size: 1.25rem;
    }}
    .pkg-id {{
      font-size: 0.82rem;
      color: var(--accent);
    }}
    .latest-badge {{
      background: rgba(56, 189, 248, 0.15);
      color: var(--accent);
      border: 1px solid rgba(56, 189, 248, 0.35);
      padding: 3px 10px;
      border-radius: 999px;
      font-size: 0.82rem;
      font-weight: 600;
      white-space: nowrap;
    }}
    .desc {{
      color: #cbd5e1;
      margin: 12px 0 16px;
      font-size: 0.95rem;
    }}
    .card-foot {{
      display: flex;
      justify-content: space-between;
      align-items: center;
      flex-wrap: wrap;
      gap: 10px;
    }}
    .ver-chip {{
      display: inline-block;
      font-size: 0.78rem;
      color: var(--muted);
      background: rgba(15, 23, 42, 0.6);
      border: 1px solid var(--border);
      padding: 2px 8px;
      border-radius: 6px;
      margin-right: 4px;
    }}
    .dl-link {{
      color: var(--accent);
      text-decoration: none;
      font-size: 0.88rem;
      font-weight: 600;
    }}
    .dl-link:hover {{ text-decoration: underline; }}
    footer {{
      margin-top: 40px;
      text-align: center;
      color: var(--muted);
      font-size: 0.85rem;
    }}
    footer a {{ color: var(--accent); text-decoration: none; }}
  </style>
</head>
<body>
  <div class="wrap">
    <header>
      <h1>{html.escape(REPO_TITLE)}</h1>
      <p class="subtitle">VRChat Creator Companion (VCC) / ALCOM 対応 VPM パッケージリポジトリ</p>
      <div class="actions">
        <a class="btn btn-primary" href="{add_vcc_url}">Add to VCC / ALCOM</a>
        <button class="btn btn-secondary" id="copyBtn" type="button">リポジトリ URL をコピー</button>
        <a class="btn btn-secondary" href="{GITHUB_REPO_URL}" target="_blank" rel="noopener">GitHub</a>
      </div>
      <div class="url-box" id="repoUrl">{html.escape(LISTING_URL)}</div>
    </header>
    <main class="grid">
      {cards_html}
    </main>
    <footer>
      <p>VCC / ALCOM の「リポジトリを追加」に上記 URL を登録すると、各パッケージを個別に導入・更新できます。</p>
      <p><a href="./index.json">index.json</a> &middot; <a href="{GITHUB_REPO_URL}/releases">GitHub Releases</a></p>
    </footer>
  </div>
  <script>
    document.getElementById("copyBtn").addEventListener("click", async () => {{
      const url = document.getElementById("repoUrl").textContent.trim();
      try {{
        await navigator.clipboard.writeText(url);
        const btn = document.getElementById("copyBtn");
        btn.textContent = "コピーしました！";
        setTimeout(() => btn.textContent = "リポジトリ URL をコピー", 1800);
      }} catch (e) {{
        prompt("以下の URL をコピーしてください:", url);
      }}
    }});
  </script>
</body>
</html>
"""


def main():
    parser = argparse.ArgumentParser(description="Build VPM ZIPs and listing JSON/HTML.")
    parser.add_argument("--repo-root", default=".", help="Repository root containing Packages/")
    parser.add_argument("--dist-dir", default="dist", help="Output directory for ZIPs and manifest.json")
    parser.add_argument("--public-dir", default="public", help="Output directory for index.json and index.html")
    parser.add_argument("--existing-index", default="", help="Optional path to existing published index.json to preserve older versions")
    parser.add_argument("--force-overwrite", action="store_true", help="Overwrite existing version entries even if already listed")
    args = parser.parse_args()

    repo_root = Path(args.repo_root).resolve()
    packages_dir = repo_root / "Packages"
    dist_dir = Path(args.dist_dir).resolve()
    public_dir = Path(args.public_dir).resolve()
    dist_dir.mkdir(parents=True, exist_ok=True)
    public_dir.mkdir(parents=True, exist_ok=True)

    # Load previous listing if provided so older versions remain installable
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
    (public_dir / "index.json").write_text(
        json.dumps(listing, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    (public_dir / "index.html").write_text(
        render_landing_html(listing), encoding="utf-8"
    )
    print(f"[OK] Wrote {public_dir / 'index.json'} and {public_dir / 'index.html'}")


if __name__ == "__main__":
    main()
