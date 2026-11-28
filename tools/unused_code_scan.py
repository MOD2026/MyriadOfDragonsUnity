"""Indexed dead-code candidate scan.

This is a proof-oriented candidate generator, not a compiler or linker. It
deliberately reports candidates for review before deletion.
"""
from __future__ import annotations

import csv
import re
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"
OUT = ROOT / "artifacts" / "unused_code_scan.csv"
TYPE_RE = re.compile(r"\b(class|struct|enum|interface|record)\s+([A-Za-z_]\w*)")
METHOD_RE = re.compile(r"\b(public|internal)\s+(?:static\s+|virtual\s+|override\s+|async\s+|sealed\s+|new\s+)*[\w<>,.?\[\]]+\s+([A-Za-z_]\w*)\s*\(")
WORD_RE = re.compile(r"\b[A-Za-z_]\w*\b")
STRING_RE = re.compile(r'"([^"\n]{2,300})"')
SPECIAL = {"MatchResult", "BattleController", "GameBootstrap"}
ATTRS = ("InitializeOnLoad", "RuntimeInitializeOnLoadMethod", "MenuItem", "CustomEditor", "Test", "SetUpFixture")


def main() -> None:
    files = [p for p in ASSETS.rglob("*") if p.is_file() and p.suffix.lower() in {".cs", ".json", ".asset", ".unity", ".prefab", ".txt"}]
    texts = {}
    for i, p in enumerate(files, 1):
        try:
            texts[p] = p.read_text(errors="ignore")
        except OSError:
            continue
        if i % 500 == 0:
            print(f"indexed={i}", flush=True)
    corpus = "\n".join(texts.values())
    word_counts = Counter(WORD_RE.findall(corpus))
    strings = STRING_RE.findall(corpus)
    rows = []
    source_files = [p for p in texts if p.suffix.lower() == ".cs" and ("Scripts" in p.parts or "Editor" in p.parts)]
    for p in source_files:
        text = texts[p]
        rel = p.relative_to(ROOT).as_posix()
        if "Save" in p.parts:
            continue
        for kind, name in TYPE_RE.findall(text):
            if name in SPECIAL or name in {"OnMatchCompleted", "SetBattleCanvasVisible"}:
                continue
            if any(a in text[max(0, text.find(name)-400):text.find(name)] for a in ATTRS):
                continue
            if word_counts[name] > 1:
                continue
            if any(name in s for s in strings):
                continue
            rows.append((f"type:{name}", rel, "DEAD-CANDIDATE", "no reference beyond declaration; no reflection-string hit"))
        for name in METHOD_RE.findall(text):
            method = name[1]
            if method in {"if", "for", "while", "switch", "catch", "using"}:
                continue
            if word_counts[method] == 1 and not any(method in s for s in strings):
                rows.append((f"method:{method}", rel, "DEAD-CANDIDATE", "public/internal name appears only at declaration"))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with OUT.open("w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["symbol", "file", "reason", "proof"])
        w.writerows(rows)
    print(f"files={len(texts)} candidates={len(rows)} types={sum(r[0].startswith('type:') for r in rows)} methods={sum(r[0].startswith('method:') for r in rows)}", flush=True)


if __name__ == "__main__":
    main()
