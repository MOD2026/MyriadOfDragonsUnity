#!/usr/bin/env python3
"""Summarise Unity's text Build Report into a compact markdown ledger."""
from __future__ import annotations

import argparse
import re
from collections import defaultdict
from pathlib import Path


SIZE_RE = re.compile(r"^\s*(?P<size>[0-9]+(?:\.[0-9]+)?)\s*(?P<unit>kb|mb|gb)\s+(?:[0-9]+(?:\.[0-9]+)?%\s+)?(?P<path>.+?)\s*$", re.I)


def bytes_from(value: float, unit: str) -> int:
    return int(value * {"kb": 1024, "mb": 1024**2, "gb": 1024**3}[unit.lower()])


def parse(path: Path):
    rows = []
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        match = SIZE_RE.match(line)
        if not match:
            continue
        size = bytes_from(float(match.group("size")), match.group("unit"))
        asset = match.group("path").strip()
        if asset.startswith(("Assets/", "Assets\\", "Packages/", "Packages\\")):
            rows.append((size, asset.replace("\\", "/")))
    return rows


def folder_for(asset: str) -> str:
    parts = asset.split("/")
    return "/".join(parts[:3]) if len(parts) > 2 else asset


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("log", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    rows = parse(args.log)
    if not rows:
        raise SystemExit("No Build Report asset rows found")
    total = sum(size for size, _ in rows)
    folders = defaultdict(int)
    for size, asset in rows:
        folders[folder_for(asset)] += size
    lines = [f"# Build size report: {args.log}", "", f"- Reported asset rows: {len(rows)}", f"- Parsed total: {total / 1024**2:.2f} MB", "", "## Top folders", "", "| Folder | MB |", "|---|---:|"]
    lines += [f"| `{folder}` | {size / 1024**2:.2f} |" for folder, size in sorted(folders.items(), key=lambda item: item[1], reverse=True)[:30]]
    lines += ["", "## Top files", "", "| File | MB |", "|---|---:|"]
    lines += [f"| `{asset}` | {size / 1024**2:.2f} |" for size, asset in sorted(rows, reverse=True)[:20]]
    output = "\n".join(lines) + "\n"
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(output, encoding="utf-8")
    print(output, end="")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
