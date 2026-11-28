"""Single-pass Resources usage scanner.

Matching test cases:
* ``CardArt/Archangel_logo.jpg`` is USED when an ArtFile literal contains
  ``Archangel_logo.jpg``.
* ``CardArt/Archangel_logo.jpg`` is USED when code contains the extensionless
  name ``Archangel_logo`` or the key ``CardArt/Archangel_logo``.
* A literal directory prefix such as ``UI/Effects/`` marks all matching keys
  below that directory as USED.
"""

from __future__ import annotations

import csv
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"
RES = ASSETS / "Resources"
OUT = ROOT / "artifacts" / "unused_resources_scan.csv"
CAP = 5 * 1024 * 1024
SOURCE_EXTS = {".cs", ".json", ".asset", ".unity", ".prefab", ".txt", ".md"}
RESOURCE_EXTS = {".png", ".jpg", ".jpeg", ".ogg", ".wav", ".mp4", ".json", ".asset", ".txt", ".bytes", ".ttf", ".otf"}

def n(s: str) -> str:
    return s.replace("\\", "/").lower()

def main() -> None:
    literals, tokens, dynamic = set(), set(), set()
    files = [p for p in ASSETS.rglob("*") if p.is_file() and p.suffix.lower() in SOURCE_EXTS
             and "resources" not in p.relative_to(ASSETS).parts and "library" not in p.parts
             and "logs" not in p.parts and "to_review" not in p.parts and p.stat().st_size <= CAP]
    for i, p in enumerate(files, 1):
        text = p.read_text(errors="ignore").lower()
        if p.suffix.lower() == ".cs":
            literals.update(n(x) for x in re.findall(r'r"([^"\n]{2,200})"', text))
            literals.update(n(x) for x in re.findall(r'"([^"\n]{2,200})"', text))
        else:
            tokens.update(re.findall(r'[a-z0-9_\-.]+', text))
        for x in re.findall(r'"([^"\n]{2,200}/)"', text):
            dynamic.add(n(x))
        if i % 500 == 0:
            print(f"sources={i}", flush=True)
    rows = []
    for p in RES.rglob("*"):
        if not p.is_file() or p.suffix.lower() not in RESOURCE_EXTS:
            continue
        rel = p.relative_to(RES).as_posix(); key = n(str(Path(rel).with_suffix("")))
        base = n(p.stem); filename = n(p.name); dyn = any(key.startswith(x) for x in dynamic)
        literal_prefix = any(base in x or filename in x or key.startswith(x) for x in literals if x.endswith(("/", "_")))
        names = {key, base, filename}
        used = bool(names & literals) or bool(names & tokens) or dyn or literal_prefix
        reason = "USED" if used else "CANDIDATE"
        if dyn: reason += "; dynamic directory"
        elif literal_prefix: reason += "; dynamic literal prefix"
        rows.append((rel, p.stat().st_size, reason))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with OUT.open("w", newline="", encoding="utf-8") as f:
        w = csv.writer(f); w.writerow(["path", "size_kb", "reason"])
        w.writerows((p, round(b / 1024, 2), r) for p, b, r in sorted(rows))
    candidates = [r for r in rows if r[2].startswith("CANDIDATE") and r[1] > 100 * 1024]
    print(f"resources={len(rows)} candidates_over_100kb={len(candidates)} candidate_bytes={sum(r[1] for r in candidates)}", flush=True)

if __name__ == "__main__":
    main()
