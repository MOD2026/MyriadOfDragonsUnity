"""Chunked UI translation helper. Run with: python -I tools/lang_chunks.py <cmd> <code> [n]

  split <code>      writes artifacts/lang/<code>/chunk_01_in.json .. chunk_12_in.json (250 entries each; the room
                    translates the "v" values and saves chunk_NN_out.json: same shape, same keys, same order)
  check <code> [n]  validates every chunk_NN_out.json that exists (or only chunk n): keys, order, placeholders, empties
  assemble <code>   validates all chunks present, then writes Assets/Resources/Localization/<code>.json
  report <code>     identical-to-English %, per-chunk status
"""
import json, os, re, sys

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOC = os.path.join(ROOT, "Assets", "Resources", "Localization")
SIZE = 250
PH = re.compile(r"\{[^{}]*\}|%[sdif]|<[^<>]+>|\\n|\n")


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)["entries"]


def work(code):
    d = os.path.join(ROOT, "artifacts", "lang", code)
    os.makedirs(d, exist_ok=True)
    return d


def chunks(entries):
    return [entries[i:i + SIZE] for i in range(0, len(entries), SIZE)]


def phs(s):
    return sorted(PH.findall(s))


def check_chunk(src, out, n):
    errs = []
    if len(src) != len(out):
        errs.append(f"chunk {n}: {len(out)} entries, expected {len(src)}")
        return errs
    for a, b in zip(src, out):
        if a["k"] != b["k"]:
            errs.append(f"chunk {n}: key mismatch {a['k']} vs {b['k']}")
            continue
        if re.match(r"^\d+\|", b["v"]) or (re.match(r"^[^\W\d_]{2,12}: ", b["v"]) and not re.match(r"^[^\W\d_]{2,12}: ", a["v"])):
            errs.append(f"chunk {n}: junk prefix {a['k']}: {b['v'][:30]}")
        if a["v"] == b["v"] and len(a["v"]) > 40:
            errs.append(f"chunk {n}: long string untranslated {a['k']}")
        if not b["v"].strip():
            errs.append(f"chunk {n}: empty {a['k']}")
        if phs(a["v"]) != phs(b["v"]):
            errs.append(f"chunk {n}: placeholders differ {a['k']}: {phs(a['v'])} vs {phs(b['v'])}")
    return errs


def main():
    cmd, code = sys.argv[1], sys.argv[2]
    en = load(os.path.join(LOC, "en.json"))
    cs = chunks(en)
    d = work(code)
    if cmd == "split":
        for i, c in enumerate(cs, 1):
            with open(os.path.join(d, f"chunk_{i:02d}_in.json"), "w", encoding="utf-8") as f:
                json.dump({"entries": c}, f, ensure_ascii=False, indent=1)
        print(f"{len(cs)} chunks in {d}")
        return
    only = int(sys.argv[3]) if len(sys.argv) > 3 else None
    all_errs, done, merged = [], 0, []
    for i, c in enumerate(cs, 1):
        p = os.path.join(d, f"chunk_{i:02d}_out.json")
        if not os.path.exists(p):
            merged = None
            continue
        if only and i != only:
            continue
        out = load(p)
        e = check_chunk(c, out, i)
        all_errs += e
        done += 0 if e else 1
        if merged is not None and not e:
            merged += out
    if cmd in ("check", "report"):
        print(f"chunks valid {done}/{len(cs)}; errors {len(all_errs)}")
        for e in all_errs[:40]:
            print(" ", e)
        if cmd == "report":
            same = 0
            tot = 0
            for i, c in enumerate(cs, 1):
                p = os.path.join(d, f"chunk_{i:02d}_out.json")
                if os.path.exists(p):
                    for a, b in zip(c, load(p)):
                        tot += 1
                        same += a["v"] == b["v"]
            print(f"identical to English: {same}/{tot} = {100.0 * same / max(tot, 1):.1f}%")
        sys.exit(1 if all_errs else 0)
    if cmd == "assemble":
        if all_errs or merged is None or len(merged) != len(en):
            print("NOT assembled: missing chunks or errors")
            for e in all_errs[:40]:
                print(" ", e)
            sys.exit(1)
        with open(os.path.join(LOC, f"{code}.json"), "w", encoding="utf-8", newline="\n") as f:
            json.dump({"entries": merged}, f, ensure_ascii=False, indent=1)
        print(f"wrote {code}.json with {len(merged)} entries")


main()

