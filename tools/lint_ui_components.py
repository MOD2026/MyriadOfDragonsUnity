#!/usr/bin/env python3
"""Small source lint for common procedural-uGUI runtime mistakes.

Usage: python tools/lint_ui_components.py <repo-or-assets-root> [<file> ...]
The report is plain text on stdout. Exit status is 1 when findings exist.
"""
from __future__ import annotations

import re
import sys
import argparse
from pathlib import Path

GRAPHICS = {"Image", "RawImage", "Text", "TMP_Text"}


def line_no(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


def source_line(lines, n):
    return lines[n - 1].strip() if 0 < n <= len(lines) else ""


def method_ranges(text: str):
    """Approximate C# method ranges using brace balance; adequate for this lint."""
    starts = []
    pairs = {}
    stack = []
    for i, ch in enumerate(text):
        if ch == "{":
            stack.append(i)
        elif ch == "}" and stack:
            pairs[stack.pop()] = i + 1
    for m in re.finditer(r"(?m)^\s*(?:public|private|protected|internal|static|override|virtual|async|sealed|IEnumerator|void|bool|int|float|string|[A-Z]\w*)[^;{}]*\([^;{}]*\)\s*(?:=>\s*[^;]+;|\{)", text):
        if "class " in m.group(0):
            continue
        brace = text.find("{", m.start(), m.end() + 1)
        if brace < 0:
            continue
        end = pairs.get(brace)
        if end is None:
            continue
        starts.append((m.start(), end, text[m.start():m.end()].strip()))
    return starts


def containing_method(text, pos, ranges):
    for start, end, _ in ranges:
        if start <= pos < end:
            return text[start:end]
    return ""


def add(findings, path, lines, n, kind):
    findings.append((str(path), n, kind, source_line(lines, n)))


def lint_file(path: Path, root: Path):
    try:
        text = path.read_text(encoding="utf-8-sig", errors="replace")
    except OSError:
        return []
    lines = text.splitlines()
    findings = []
    methods = method_ranges(text)

    # (5) type-aware struct null checks. Build field declarations once, then
    # add parameters/local declarations for each method. Never infer a type
    # from a shared identifier/function name.
    typed_fields = {name: typ for typ, name in re.findall(
        r"(?m)^\s*(?:public|private|protected|internal|static|readonly|const|serialized|volatile|new|\s)+([A-Za-z_]\w*(?:<[^;=]+>)?)\s+([A-Za-z_]\w*)\s*(?:[;=,)])", text)
        if typ in STRUCT_NAMES}
    for start, end, _ in methods:
        body = text[start:end]
        typed = dict(typed_fields)
        header = text[start:text.find("{", start)]
        for typ, name in re.findall(r"\b([A-Za-z_]\w*)\s+([A-Za-z_]\w*)\b", header):
            if typ in STRUCT_NAMES:
                typed[name] = typ
        for typ, name in re.findall(r"\b([A-Za-z_]\w*)\s+([A-Za-z_]\w*)\s*(?=[=;,)])", body):
            if typ in STRUCT_NAMES:
                typed[name] = typ
        for name, typ in typed.items():
            for m in re.finditer(rf"\b{re.escape(name)}\s*(?:==\s*null|\?\.)", body):
                add(findings, path, lines, line_no(text, start + m.start()), f"struct-null:{typ}:{name}")

    # (1), (4) two graphics in one constructor, and Text plus Image lookup.
    for m in re.finditer(r"new\s+GameObject\s*\(([^;\n]*)\)", text):
        args = m.group(1)
        present = [g for g in GRAPHICS if re.search(rf"typeof\s*\(\s*{g}\s*\)", args)]
        if len(present) >= 2:
            add(findings, path, lines, line_no(text, m.start()), "multiple-graphics:" + ",".join(sorted(present)))
        if re.search(r"typeof\s*\(\s*Text\s*\)", args) and ".GetComponent<Image>" in args:
            add(findings, path, lines, line_no(text, m.start()), "text-object-gets-image")

    # Track GameObject variables with a graphics constructor inside each method.
    for start, end, _ in methods:
        body = text[start:end]
        graphics_vars = {}
        for m in re.finditer(r"(?:GameObject\s+)?(\w+)\s*=\s*new\s+GameObject\s*\(([^;\n]*)\)", body):
            present = {g for g in GRAPHICS if re.search(rf"typeof\s*\(\s*{g}\s*\)", m.group(2))}
            if present:
                graphics_vars[m.group(1)] = present
        for var, present in graphics_vars.items():
            for m in re.finditer(rf"\b{re.escape(var)}\s*\.AddComponent\s*<\s*(Image|RawImage|Text|TMP_Text)\s*>\s*\(\s*\)", body):
                added = m.group(1)
                if added in present:
                    add(findings, path, lines, line_no(text, start + m.start()), f"duplicate-AddComponent:{var}:{added}")
            if present == {"Image"}:
                for m in re.finditer(rf"\b{re.escape(var)}\s*\.GetComponent\s*<\s*Text\s*>\s*\(\s*\)", body):
                    add(findings, path, lines, line_no(text, start + m.start()), f"text-from-image-only:{var}")

    # (6) only flag a non-1 assignment with no finally or class-level
    # CancelPresentationEffects restore. Assigning 1 is itself a restore.
    for start, end, _ in methods:
        body = text[start:end]
        if "finally" not in body and "CancelPresentationEffects" not in text:
            for m in re.finditer(r"\bTime\.timeScale\s*=\s*(?!1(?:\.0*)?\s*[;,)])([^;\n]+)", body):
                add(findings, path, lines, line_no(text, start + m.start()), "timeScale-without-finally")

    # (7)
    if path.name == "GameBootstrap.cs" and ADDED_ONLY:
        for m in re.finditer(r"(?<!StartTracked)\bStartCoroutine\s*\(", text):
            add(findings, path, lines, line_no(text, m.start()), "untracked-StartCoroutine")

    # (8) only File.Move has a three-argument overload worth flagging here;
    # File.Copy(path, backup, overwrite) is valid and must not be reported.
    for m in re.finditer(r"\bFile\.Move\s*\(([^;\n]*)\)", text):
        if m.group(1).count(",") == 2:
            add(findings, path, lines, line_no(text, m.start()), "File.Move-three-args")

    # (9)
    for m in re.finditer(r"HorizontalWrapMode\.Truncate", text):
        add(findings, path, lines, line_no(text, m.start()), "HorizontalWrapMode.Truncate")
    return findings


def finding_key(item):
    _path, _n, kind, line = item
    return kind + "|" + re.sub(r"\s+", " ", line.strip())


def main(argv):
    parser = argparse.ArgumentParser()
    parser.add_argument("root")
    parser.add_argument("files", nargs="*")
    parser.add_argument("--baseline")
    parser.add_argument("--write-baseline")
    parser.add_argument("--added-only", action="store_true")
    args = parser.parse_args(argv[1:])
    base = Path(args.root).resolve()
    global ADDED_ONLY
    ADDED_ONLY = args.added_only
    if args.files:
        files = [Path(x).resolve() for x in args.files]
    else:
        scripts = base / "Assets" / "Scripts"
        files = list(scripts.rglob("*.cs")) if scripts.is_dir() else list(base.rglob("*.cs"))
    global STRUCT_NAMES
    STRUCT_NAMES = set()
    for p in files:
        try:
            t = p.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            continue
        STRUCT_NAMES.update(re.findall(r"\bstruct\s+(\w+)", t))
    findings = []
    for p in files:
        findings.extend(lint_file(p, base))
    findings.sort(key=lambda x: (x[0].lower(), x[1], x[2]))
    crash = [x for x in findings if x[2].startswith("multiple-graphics:Image,Text") or x[2] == "text-object-gets-image"]
    accepted = set()
    if args.baseline and Path(args.baseline).exists():
        accepted = {x.strip() for x in Path(args.baseline).read_text(encoding="utf-8").splitlines() if x.strip() and not x.startswith("#")}
    if args.write_baseline:
        # Keep actionable safety rules visible even when a baseline is created
        # from an existing tree. Rule 10 is always excluded; File.Copy's
        # three-argument overload, invalid HorizontalWrapMode and un-restored
        # timeScale are likewise current-code findings, not accepted debt.
        actionable = {"File.Move-three-args", "HorizontalWrapMode.Truncate", "timeScale-without-finally"}
        Path(args.write_baseline).write_text("\n".join(sorted(finding_key(x) for x in findings if x not in crash and x[2] not in actionable)) + "\n", encoding="utf-8")
    visible = [x for x in findings if x not in crash and finding_key(x) not in accepted] + crash
    for path, n, kind, line in visible:
        print(f"{path}:{n}: [{kind}] {line}")
    return 1 if visible else 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
