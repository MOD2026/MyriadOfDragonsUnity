#!/usr/bin/env python3
"""MT-160: validate and merge ST content translations into Assets/Resources/Localization/<lang>.json. No Unity.

ST returns one JSON object per language per batch:  { "card.warrior.name": "...", "spell.fault_line.desc": "...", ... }
The owner / CC13 saves each as  C:\\Users\\zihan\\.codex\\ST_RETURNS\\content\\<batch>_<lang>.json  (batch = 01, 02, 03 ...).
The batch source is docs/ST_BATCH_CONTENT_<batch>.txt (header with the glossary, then "key | English | context" lines).

Usage (from the repository root of the worktree that should receive the change):
  python tools/merge_st_content.py --lang ms                     # find every <batch>_ms.json in the returns folder
  python tools/merge_st_content.py --lang ms --file 01_ms.json --file 02_ms.json
  python tools/merge_st_content.py --lang ms --dry-run           # validate and report, change nothing
  python tools/merge_st_content.py --self-test                   # the built-in test on a fake language

Checks (ERROR stops the merge for that language, nothing is written):
  JSON parses and is an object of strings; no duplicate keys; the keys equal the batch keys exactly (missing and extra are errors);
  no empty value; {0} {1} placeholders and numbers match the English (as multisets).
Flags (WARNING, reported, never stops the merge):
  translation longer than 150 percent of the English length; a glossary term (header of the batch) that the English holds
  (whole word, any case) is not in the translation (use --strict-glossary to make this an error).
Merge: each key is inserted at its alphabetical (ordinal) place in the language table in the table's own entry layout, line endings
(CRLF) kept, UTF-8 without BOM; the entry count must rise by exactly the number of new keys (a key already in the table is an error,
unless --update, which replaces its value in place and keeps the count). A markdown report is written (default: next to the returns
folder, or --report PATH).
"""
import argparse, collections, datetime, glob, json, os, re, shutil, sys, tempfile

LANGS = ["ms", "id", "th", "vi", "zh-Hans", "ja", "ko", "de", "fr", "es-419", "it", "pt-BR", "ru", "tr", "pl", "nl"]
DEFAULT_RETURNS = r"C:\Users\zihan\.codex\ST_RETURNS\content"
DEFAULT_BATCHES = r"C:\Users\zihan\.codex\worktrees\ms-69\docs"
LOC_DIR = os.path.join("Assets", "Resources", "Localization")
ENTRY_RE = re.compile(r'(\r?\n)([ \t]*)\{\r?\n[ \t]*"k": "((?:[^"\\]|\\.)*)",')
NUM_RE = re.compile(r"\d+(?:[.,]\d+)?")
PH_RE = re.compile(r"\{[0-9A-Za-z_]*\}")


# ---------------------------------------------------------------- batch file
def parse_batch(path):
    """-> (glossary {lang: {english term: translated term}}, lines {key: (english, context)})"""
    text = open(path, encoding="utf-8").read().replace("\r\n", "\n")
    glossary, lines, mode = {}, collections.OrderedDict(), None
    for raw in text.split("\n"):
        l = raw.rstrip()
        if l.startswith("=== GLOSSARY"): mode = "g"; continue
        if l.startswith("=== LINES"): mode = "l"; continue
        if l.startswith("=== "): mode = None; continue
        if not l.strip(): continue
        if mode == "g":
            m = re.match(r"^([A-Za-z\-]+):\s*(.+)$", l)
            if m:
                d = {}
                for part in m.group(2).split(";"):
                    if "=" in part:
                        a, b = part.split("=", 1); d[a.strip()] = b.strip()
                glossary[m.group(1)] = d
        elif mode == "l":
            parts = [p.strip() for p in l.split(" | ")]
            if len(parts) >= 2 and re.match(r"^[A-Za-z0-9_.\-]+$", parts[0]):
                if parts[0] in lines: raise SystemExit("batch %s repeats the key %s" % (path, parts[0]))
                lines[parts[0]] = (parts[1], parts[2] if len(parts) > 2 else "")
    return glossary, lines


# ---------------------------------------------------------------- validation
def load_return(path):
    errors = []
    raw = open(path, "rb").read()
    if raw.startswith(b"\xef\xbb\xbf"): raw = raw[3:]
    try:
        text = raw.decode("utf-8")
    except UnicodeDecodeError as e:
        return None, ["not UTF-8: %s" % e]
    dups = []
    def hook(pairs):
        seen = {}
        for k, v in pairs:
            if k in seen: dups.append(k)
            seen[k] = v
        return seen
    try:
        obj = json.loads(text, object_pairs_hook=hook)
    except json.JSONDecodeError as e:
        return None, ["JSON does not parse: %s (line %d, column %d)" % (e.msg, e.lineno, e.colno)]
    if not isinstance(obj, dict): return None, ["the JSON is not an object of key: text"]
    for k, v in obj.items():
        if not isinstance(v, str): errors.append("%s: the value is not a string" % k)
    for k in dups: errors.append("%s: the key appears twice in the file" % k)
    return obj, errors


def word_in(term, text):
    return re.search(r"(?<![A-Za-z0-9])" + re.escape(term) + r"(?![A-Za-z0-9])", text, re.I) is not None


def validate(lang, obj, batch_lines, glossary):
    errors, warnings = [], []
    want, got = set(batch_lines), set(obj)
    for k in sorted(want - got): errors.append("%s: missing (the batch has it, the file does not)" % k)
    for k in sorted(got - want): errors.append("%s: extra (not in the batch)" % k)
    terms = glossary.get(lang, {})
    for k in batch_lines:
        if k not in obj or not isinstance(obj[k], str): continue
        en, v = batch_lines[k][0], obj[k]
        if not v.strip(): errors.append("%s: empty value" % k); continue
        a, b = sorted(PH_RE.findall(en)), sorted(PH_RE.findall(v))
        if a != b: errors.append("%s: placeholders differ (English %s, translation %s)" % (k, a, b))
        na, nb = sorted(x.replace(",", ".") for x in NUM_RE.findall(PH_RE.sub("", en))), sorted(x.replace(",", ".") for x in NUM_RE.findall(PH_RE.sub("", v)))
        if na != nb: errors.append("%s: numbers differ (English %s, translation %s)" % (k, na, nb))
        if len(en) >= 6 and len(v) > 1.5 * len(en):
            warnings.append((k, "long", "%d characters against %d in English (%d percent)" % (len(v), len(en), round(100.0 * len(v) / len(en)))))
        for t_en, t_loc in terms.items():
            if word_in(t_en, en) and t_loc and t_loc.lower() not in v.lower():
                warnings.append((k, "glossary", "English holds '%s'; the glossary term '%s' is not in the translation" % (t_en, t_loc)))
    return errors, warnings


# ---------------------------------------------------------------- merge
def table_path(lang, loc_dir): return os.path.join(loc_dir, lang + ".json")


def read_table(path):
    raw = open(path, "rb").read()
    if raw.startswith(b"\xef\xbb\xbf"): raise SystemExit("%s has a BOM; fix that first" % path)
    s = raw.decode("utf-8")
    return s, {e["k"]: e["v"] for e in json.loads(s)["entries"]}


def merge_into(s, add, update=False):
    """Insert (or replace) keys in the text of a table; returns the new text."""
    nl = "\r\n" if "\r\n" in s else "\n"
    d0 = {e["k"]: e["v"] for e in json.loads(s)["entries"]}
    first = ENTRY_RE.search(s)
    ind_obj = first.group(2)
    ind_kv = re.search(r'\{\r?\n([ \t]*)"k"', s).group(1)
    for k in sorted(add):
        v = add[k]
        val = json.dumps(v, ensure_ascii=False)
        if k in d0:
            if not update: raise SystemExit("%s is already in the table (use --update to replace values)" % k)
            m = re.search(r'("k": "' + re.escape(k) + r'",\r?\n[ \t]*"v": )"(?:[^"\\]|\\.)*"', s)
            s = s[:m.start()] + m.group(1) + val + s[m.end():]
            continue
        block = ind_obj + "{" + nl + ind_kv + '"k": "' + k + '",' + nl + ind_kv + '"v": ' + val + nl + ind_obj + "},"
        pos = None
        for m in ENTRY_RE.finditer(s):
            if m.group(3) > k: pos = m.start() + len(m.group(1)); break
        if pos is not None:
            s = s[:pos] + block + nl + s[pos:]
        else:
            end = s.rindex("}", 0, s.rindex("]"))
            s = s[:end + 1] + "," + nl + block.rstrip(",") + s[end + 1:]
    d1 = {e["k"]: e["v"] for e in json.loads(s)["entries"]}
    new = [k for k in add if k not in d0]
    assert len(d1) == len(d0) + len(new), "entry count did not rise by exactly the number of new keys"
    assert all(d1[k] == add[k] for k in add), "a merged value differs from the returned text"
    assert all(d1[k] == d0[k] for k in d0 if k not in add), "an untouched entry changed"
    return s


def run_language(lang, files, batches_dir, loc_dir, dry, update, strict_gloss, report_path):
    t0 = datetime.datetime.now().isoformat(timespec="seconds")
    rep = ["# ST content merge report: %s%s" % (lang, " (DRY RUN)" if dry else ""), "", "Run %s. Table: `%s`." % (t0, table_path(lang, loc_dir)), ""]
    all_errors, add, per_file = [], collections.OrderedDict(), []
    for f in files:
        base = os.path.basename(f)
        m = re.match(r"^(?:.*_)?(\d+)_" + re.escape(lang) + r"\.json$", base)
        if not m:      # MT-164: a named batch too, for example MS_MISSING_ms.json reads docs/ST_BATCH_CONTENT_MS_MISSING.txt
            m = re.match(r"^([A-Za-z0-9_]+?)_" + re.escape(lang) + r"\.json$", base)
        if not m:
            all_errors.append("%s: the file name must end <batch>_%s.json (for example 01_%s.json or MS_MISSING_%s.json)" % (base, lang, lang, lang)); continue
        batch = m.group(1)
        bpath = os.path.join(batches_dir, "ST_BATCH_CONTENT_%s.txt" % batch)
        if not os.path.exists(bpath):
            all_errors.append("%s: no batch file %s" % (base, bpath)); continue
        glossary, lines = parse_batch(bpath)
        obj, errs = load_return(f)
        warns = []
        if obj is not None:
            e2, warns = validate(lang, obj, lines, glossary)
            errs += e2
            if strict_gloss: errs += ["%s: %s" % (k, d) for k, kind, d in warns if kind == "glossary"]; warns = [w for w in warns if w[1] != "glossary"]
        per_file.append((base, batch, len(lines), None if obj is None else len(obj), errs, warns))
        if not errs:
            for k, v in obj.items():
                if k in add: all_errors.append("%s: the key is in two files" % k)
                add[k] = v
        all_errors += ["%s: %s" % (base, e) for e in errs]
    for base, batch, nb, nf, errs, warns in per_file:
        rep += ["## %s (batch %s: %d keys in the batch, %s in the file)" % (base, batch, nb, "?" if nf is None else nf), ""]
        rep += (["Errors (%d):" % len(errs)] + ["- " + e for e in errs] + [""]) if errs else ["Errors: none.", ""]
        if warns:
            rep += ["Flags (%d, not blocking):" % len(warns), "", "| Key | Flag | Detail |", "|---|---|---|"] + ["| `%s` | %s | %s |" % w for w in warns] + [""]
        else:
            rep += ["Flags: none.", ""]
    status = "NOT MERGED"
    before = after = None
    if not os.path.exists(table_path(lang, loc_dir)): all_errors.append("no language table %s" % table_path(lang, loc_dir))
    if not all_errors and add:
        s, d0 = read_table(table_path(lang, loc_dir))
        before = len(d0)
        already = [k for k in add if k in d0]
        if already and not update:
            all_errors += ["%s: already in the table (use --update to replace values)" % k for k in already[:40]]
            new_text = None
        else:
            new_text = merge_into(s, dict(add), update)
    if not all_errors and add:
        after = len(json.loads(new_text)["entries"])
        if dry: status = "DRY RUN: would merge %d keys (%d to %d entries)" % (len(add), before, after)
        else:
            open(table_path(lang, loc_dir), "wb").write(new_text.encode("utf-8"))
            status = "MERGED %d keys (%d to %d entries)" % (len(add), before, after)
    rep.insert(3, "**Result: %s.**" % (status if not all_errors else "NOT MERGED, %d error(s)" % len(all_errors)))
    rep.insert(4, "")
    if all_errors:
        rep += ["## Why nothing was written", ""] + ["- " + e for e in all_errors[:80]]
    open(report_path, "w", encoding="utf-8", newline="\n").write("\n".join(rep) + "\n")
    print(rep[3]); print("report:", report_path)
    return 0 if not all_errors else 2


# ---------------------------------------------------------------- self test
def self_test():
    tmp = tempfile.mkdtemp(prefix="st_merge_test_")
    try:
        loc = os.path.join(tmp, "loc"); os.makedirs(loc)
        src = os.path.join(LOC_DIR, "ms.json")
        if not os.path.exists(src): raise SystemExit("run the self-test from a repository root (needs " + src + ")")
        shutil.copy(src, os.path.join(loc, "zz.json"))        # the fake language
        before_s, before = read_table(os.path.join(loc, "zz.json"))
        batches = os.path.join(tmp, "docs"); os.makedirs(batches)
        open(os.path.join(batches, "ST_BATCH_CONTENT_09.txt"), "w", encoding="utf-8").write(
            "ST BATCH test\nLanguages: zz\n=== GLOSSARY (copied from each language table)\nzz: Gold=Emas; Stamina=Stamina; XP=XP; Guild=GUILD\n=== LINES (key | English | context)\n"
            "card.zz_a.name | Test card | card name\ncard.zz_b.name | Zeta card | card name\nspell.zz_c.desc | Deal 3 damage to {0} units, costs 2 Gold. | spell description\nspell.zz_d.desc | Join the Guild for 10 XP. | spell description\n")
        rdir = os.path.join(tmp, "returns"); os.makedirs(rdir)
        def w(name, obj, raw=None):
            p = os.path.join(rdir, name)
            open(p, "w", encoding="utf-8").write(raw if raw is not None else json.dumps(obj, ensure_ascii=False)); return p
        good = {"card.zz_a.name": "Kad ujian", "card.zz_b.name": "Kad zeta", "spell.zz_c.desc": "Beri 3 kerosakan kepada {0} unit, kos 2 Emas.", "spell.zz_d.desc": "Sertai GUILD untuk 10 XP."}
        tests = []
        # 1 a good file, dry run: nothing changes
        p = w("09_zz.json", good)
        rc = run_language("zz", [p], batches, loc, True, False, False, os.path.join(tmp, "r1.md"))
        s1, _ = read_table(os.path.join(loc, "zz.json")); tests.append(("dry run writes nothing", rc == 0 and s1 == before_s))
        # 2 bad files each stop the merge
        for name, obj, raw in [("missing key", {k: v for k, v in good.items() if k != "card.zz_b.name"}, None),
                               ("extra key", dict(good, **{"card.zz_x.name": "x"}), None),
                               ("bad placeholder", dict(good, **{"spell.zz_c.desc": "Beri 3 kerosakan, kos 2 Emas."}), None),
                               ("bad number", dict(good, **{"spell.zz_c.desc": "Beri 4 kerosakan kepada {0} unit, kos 2 Emas."}), None),
                               ("empty value", dict(good, **{"card.zz_a.name": " "}), None),
                               ("not json", None, "{not json")]:
            p = w("09_zz.json", obj, raw)
            rc = run_language("zz", [p], batches, loc, False, False, False, os.path.join(tmp, "r2.md"))
            s2, _ = read_table(os.path.join(loc, "zz.json")); tests.append((name + " is an error and writes nothing", rc == 2 and s2 == before_s))
        # 3 long text and a missing glossary term are flags, not errors
        flagged = dict(good, **{"card.zz_a.name": "Kad ujian yang sangat sangat panjang sekali", "spell.zz_d.desc": "Sertai kumpulan untuk 10 XP."})
        p = w("09_zz.json", flagged)
        rc = run_language("zz", [p], batches, loc, True, False, False, os.path.join(tmp, "r3.md"))
        rep = open(os.path.join(tmp, "r3.md"), encoding="utf-8").read()
        tests.append(("long text and glossary are flags, not errors", rc == 0 and "| long |" in rep and "| glossary |" in rep))
        rc = run_language("zz", [p], batches, loc, True, False, True, os.path.join(tmp, "r3b.md"))
        tests.append(("--strict-glossary turns the glossary flag into an error", rc == 2))
        # 4 the real merge
        p = w("09_zz.json", good)
        rc = run_language("zz", [p], batches, loc, False, False, False, os.path.join(tmp, "r4.md"))
        s4, d4 = read_table(os.path.join(loc, "zz.json"))
        keys = [e["k"] for e in json.loads(s4)["entries"]]
        tests.append(("merge adds exactly 4 entries", rc == 0 and len(d4) == len(before) + 4))
        tests.append(("alphabetical placement", all(keys.index(a) < keys.index(b) for a, b in zip(sorted(good), sorted(good)[1:]) if True) and all(keys[i] <= keys[i + 1] for i in range(len(keys) - 1) if keys[i].startswith(("card.zz", "spell.zz")) and keys[i + 1].startswith(("card.zz", "spell.zz")))))
        raw4 = open(os.path.join(loc, "zz.json"), "rb").read()
        tests.append(("CRLF kept, no lone LF", raw4.count(b"\n") == raw4.count(b"\r\n")))
        tests.append(("no BOM", not raw4.startswith(b"\xef\xbb\xbf")))
        tests.append(("untouched entries identical", all(d4[k] == before[k] for k in before)))
        rc = run_language("zz", [p], batches, loc, False, False, False, os.path.join(tmp, "r5.md"))
        tests.append(("merging the same keys again is refused", rc == 2))
        ok = True
        for name, passed in tests:
            print(("PASS " if passed else "FAIL ") + name); ok = ok and passed
        print("SELF-TEST " + ("PASSED" if ok else "FAILED"))
        return 0 if ok else 1
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--lang", choices=LANGS)
    ap.add_argument("--file", action="append", default=[])
    ap.add_argument("--returns-dir", default=DEFAULT_RETURNS)
    ap.add_argument("--batches-dir", default=DEFAULT_BATCHES)
    ap.add_argument("--loc-dir", default=LOC_DIR)
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--update", action="store_true")
    ap.add_argument("--strict-glossary", action="store_true")
    ap.add_argument("--report")
    ap.add_argument("--self-test", action="store_true")
    a = ap.parse_args()
    if a.self_test: sys.exit(self_test())
    if not a.lang: ap.error("--lang is required")
    files = a.file or sorted(glob.glob(os.path.join(a.returns_dir, "*_%s.json" % a.lang)))
    files = [f if os.path.isabs(f) or os.path.exists(f) else os.path.join(a.returns_dir, f) for f in files]
    if not files: sys.exit("no returned files for %s in %s" % (a.lang, a.returns_dir))
    rp = a.report or os.path.join(a.returns_dir, "report_%s_%s.md" % (a.lang, datetime.datetime.now().strftime("%Y%m%d_%H%M%S")))
    os.makedirs(os.path.dirname(os.path.abspath(rp)), exist_ok=True)
    sys.exit(run_language(a.lang, files, a.batches_dir, a.loc_dir, a.dry_run, a.update, a.strict_glossary, rp))


if __name__ == "__main__":
    main()
