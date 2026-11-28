#!/usr/bin/env python3
"""Apply the approved low-risk texture import policy to runtime assets."""
from __future__ import annotations

import argparse
import re
from pathlib import Path


TEXTURES = {".png", ".jpg", ".jpeg", ".tga", ".psd", ".exr"}


def cap_for(path: str) -> int:
    p = path.replace("\\", "/").lower()
    if "/resources/ui/empire/world/ground/" in p:
        return 2048
    if "/resources/ui/empire/world/buildings/" in p:
        return 1024
    if "/standees/" in p:
        return 512
    if "/backdrops/" in p:
        return 2048
    if "/pieces/" in p or "/cardart/" in p or "/icons/" in p:
        return 256
    return 1024


def runtime_texture(path: Path) -> bool:
    text = str(path).replace("\\", "/")
    return path.suffix.lower() in TEXTURES and "/Editor/" not in text and "/_Archive" not in text and "/TestArt/" not in text


def rewrite(meta: Path, asset: Path) -> bool:
    raw = meta.read_bytes()
    newline = b"\r\n" if b"\r\n" in raw else b"\n"
    text = raw.decode("utf-8")
    lines = text.splitlines(keepends=True)
    cap = cap_for(str(asset))
    ui_sprite = "/Resources/UI/" in str(asset).replace("\\", "/") or "/Resources/CardArt/" in str(asset).replace("\\", "/")
    in_platform = False
    platform = ""
    changed = False
    out = []
    for line in lines:
        stripped = line.strip()
        if stripped == "platformSettings:":
            in_platform = True
            platform = ""
        if in_platform and stripped.startswith("buildTarget:"):
            platform = stripped.split(":", 1)[1].strip()
        key_match = re.match(r"^(\s*)(maxTextureSize|textureCompression|crunchedCompression|textureFormat|overridden|enableMipMap):\s*.*?(\r?\n)?$", line)
        if key_match:
            indent, key, ending = key_match.groups()
            value = None
            if key == "maxTextureSize":
                value = str(cap)
            elif key == "enableMipMap" and ui_sprite:
                value = "0"
            elif key == "textureCompression" and in_platform and platform in {"DefaultTexturePlatform", "Standalone", "Android", "WebGL"}:
                value = "1"
            elif key == "crunchedCompression" and in_platform and platform in {"DefaultTexturePlatform", "Standalone", "Android", "WebGL"}:
                value = "0"
            elif key == "textureFormat" and in_platform and platform == "Android":
                value = "51"  # ASTC 6x6
            elif key == "textureFormat" and in_platform and platform == "Standalone":
                value = "45"  # BC7; Unity falls back to an alpha-capable desktop format where unavailable.
            elif key == "overridden" and in_platform and platform == "Android":
                value = "1"
            if value is not None:
                new_line = f"{indent}{key}: {value}{ending or ''}"
                changed |= new_line != line
                line = new_line
        out.append(line)
    if not changed:
        return False
    meta.write_bytes("".join(out).replace("\r\n", "\n").replace("\n", newline.decode()).encode("utf-8"))
    return True


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    changed = 0
    for asset in args.root.rglob("*"):
        if not runtime_texture(asset):
            continue
        meta = Path(str(asset) + ".meta")
        if meta.exists() and args.write and rewrite(meta, asset):
            changed += 1
    print(f"texture_meta_changed={changed}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
