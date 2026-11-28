#!/usr/bin/env python3
"""Audit Unity texture import settings against conservative UI size budgets."""
from __future__ import annotations

import argparse
import re
from collections import defaultdict
from pathlib import Path


MAX_RE = re.compile(r"^\s*maxTextureSize:\s*(\d+)")
COMP_RE = re.compile(r"^\s*textureCompression:\s*(\d+)")
MIP_RE = re.compile(r"^\s*mipMapsPreserveCoverage:\s*(\d+)")


def budget(path: str) -> tuple[int, str]:
    p = path.replace("\\", "/").lower()
    if "/standee" in p:
        return 512, "standee"
    if "/backdrop" in p:
        return 2048, "backdrop"
    if "/pieces/" in p or "/cardart/" in p or "/icons/" in p:
        return 256, "icon/piece"
    return 1024, "general"


def read_meta(path: Path) -> dict[str, int]:
    values = {"maxTextureSize": -1, "textureCompression": -1, "mipMapsPreserveCoverage": -1}
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        for key, pattern in (("maxTextureSize", MAX_RE), ("textureCompression", COMP_RE), ("mipMapsPreserveCoverage", MIP_RE)):
            match = pattern.match(line)
            if match:
                values[key] = int(match.group(1))
    return values


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    rows = []
    for texture in args.root.rglob("*"):
        if texture.suffix.lower() not in {".png", ".jpg", ".jpeg", ".tga", ".psd", ".exr"}:
            continue
        meta = Path(str(texture) + ".meta")
        if not meta.exists():
            continue
        values = read_meta(meta)
        cap, kind = budget(str(texture))
        if values["textureCompression"] == 0 or values["maxTextureSize"] > cap:
            rows.append((str(texture.relative_to(args.root)).replace("\\", "/"), texture.stat().st_size, values, cap, kind))
    by_folder = defaultdict(lambda: {"files": 0, "bytes": 0, "off": 0, "oversize": 0})
    for path, size, values, cap, _ in rows:
        folder = str(Path(path).parent).replace("\\", "/")
        item = by_folder[folder]
        item["files"] += 1
        item["bytes"] += size
        item["off"] += values["textureCompression"] == 0
        item["oversize"] += values["maxTextureSize"] > cap
    lines = ["# Texture import audit", "", "## Folders requiring review", "", "| Folder | Files | Disk MB | Compression off | Over cap |", "|---|---:|---:|---:|---:|"]
    lines += [f"| `{folder}` | {v['files']} | {v['bytes'] / 1024**2:.2f} | {v['off']} | {v['oversize']} |" for folder, v in sorted(by_folder.items(), key=lambda item: item[1]["bytes"], reverse=True)]
    lines += ["", "## Files", "", "| Texture | Disk MB | Max | Compression | Budget |", "|---|---:|---:|---:|---:|"]
    lines += [f"| `{path}` | {size / 1024**2:.2f} | {values['maxTextureSize']} | {values['textureCompression']} | {cap} ({kind}) |" for path, size, values, cap, kind in sorted(rows, key=lambda row: row[1], reverse=True)]
    output = "\n".join(lines) + "\n"
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(output, encoding="utf-8")
    print(output, end="")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
