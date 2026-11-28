#!/usr/bin/env python3
"""Validate and prepare the eight landscape Play listing screenshots."""

from __future__ import annotations

import argparse
import re
import shutil
from pathlib import Path

from PIL import Image


BANNED = ("demo", "unavailable")


def caption_labels(path: Path) -> list[str]:
    labels: list[str] = []
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line:
            continue
        labels.append(line.split(":", 1)[0].strip())
    if len(labels) != 8:
        raise ValueError(f"{path}: expected 8 captions, found {len(labels)}")
    return labels


def norm(value: str) -> str:
    return re.sub(r"[^a-z0-9]+", "", value.casefold())


def validate(path: Path) -> tuple[int, int]:
    if any(word in path.name.casefold() for word in BANNED):
        raise ValueError(f"{path}: banned marker in filename")
    with Image.open(path) as image:
        if image.size[0] * 9 != image.size[1] * 16:
            raise ValueError(f"{path}: expected 16:9, found {image.size[0]}x{image.size[1]}")
        if min(image.size) < 1080:
            raise ValueError(f"{path}: short side is {min(image.size)}; minimum is 1080")
        if "A" in image.getbands() and image.getchannel("A").getextrema()[0] != 255:
            raise ValueError(f"{path}: transparency detected")
        return image.size


def eligible(path: Path) -> bool:
    try:
        with Image.open(path) as image:
            return image.size[0] * 9 == image.size[1] * 16 and min(image.size) >= 1080
    except OSError:
        return False


def choose(files: list[Path], labels: list[str], dry_run: bool) -> list[Path]:
    remaining = list(files)
    chosen: list[Path] = []
    for label in labels:
        key = norm(label)
        match = next((p for p in remaining if key in norm(p.stem)), None)
        if match is None:
            if not dry_run:
                raise ValueError(f"no screenshot filename matches caption '{label}'")
            if not remaining:
                raise ValueError(f"no screenshot available for dry-run caption '{label}'")
            match = remaining[0]
        chosen.append(match)
        remaining.remove(match)
    return chosen


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", type=Path, default=Path("artifacts/ui_sweep_2026-10-24"))
    parser.add_argument("--captions", type=Path, default=Path("docs/PLAY_LISTING_PACKAGE/en/screenshot_captions.txt"))
    parser.add_argument("--output", type=Path, default=Path("docs/PLAY_LISTING_PACKAGE/screenshots"))
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()

    files = [path for path in sorted(args.source.rglob("*.png")) if eligible(path)]
    if len(files) < 8:
        raise SystemExit(f"{args.source}: need 8 PNGs, found {len(files)}")
    labels = caption_labels(args.captions)
    chosen = choose(files, labels, args.dry_run)
    for path in chosen:
        validate(path)

    print(f"PASS: validated {len(chosen)} screenshots from {args.source}")
    for number, (label, path) in enumerate(zip(labels, chosen), 1):
        print(f"{number:02d} {label}: {path}")
    if not args.dry_run:
        args.output.mkdir(parents=True, exist_ok=True)
        for number, path in enumerate(chosen, 1):
            shutil.copyfile(path, args.output / f"{number:02d}.png")
        print(f"COPIED: {args.output}")
    else:
        print("DRY-RUN: no files copied")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError) as error:
        print(f"FAIL: {error}")
        raise SystemExit(1)
