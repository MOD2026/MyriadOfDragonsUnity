"""CR-253: finds player-facing string literals in Assets/Scripts/**/*.cs and writes a catalogue.

Usage: python -I tools/extract_strings.py [--write-en]
  Writes docs/LOCALISATION_STRINGS.csv (file, line, id, text) and prints counts per area.
  --write-en also writes Assets/Resources/Localization/en_catalogue.json (id -> text), a SEED for translators:
  the call sites are NOT rewritten (do that screen by screen with StringTable.T(id, "text"), see docs/LOCALISATION_PLAN_2026-10-18.md).

A literal counts as player-facing when it is an argument of a text sink (Label, CreateText, Field, FieldIn, AddKitText, MvText, CreateButton,
.text =) or a const string in a *Copy class, has a letter, a space or a capital start, and is not a path, an id, a format of only symbols or a log message.
"""
import csv, json, os, re, sys, collections

ROOT = os.getcwd()
SINKS = r'(?:Label|CreateText|CreateButton|Field|FieldIn|AddKitText|MvText|CreateTextElement|CreateWellText|Txt|CardTitle|ShowInfo|SetStatus|\.text\s*=|\.Text\s*=)'
LIT = re.compile(r'"((?:[^"\\\n]|\\.)*)"')
SKIP_PATH = ('Tests', 'Editor', 'Diagnostics')

def is_text(s):
    if len(s) < 2 or not re.search(r'[A-Za-z]', s): return False
    if '/' in s and ' ' not in s: return False           # resource path
    if re.fullmatch(r'[A-Za-z0-9_.\-]+', s) and not s[0].isupper(): return False   # id-like
    if re.fullmatch(r'[A-Z0-9_]+', s) and len(s) < 4: return False
    if s.startswith(('UI/', 'Config/', 'http', 'Assets')): return False
    if re.fullmatch(r'[#0-9a-fA-F]+', s): return False
    return True

def slug(s):
    return re.sub(r'[^a-z0-9]+', '_', s.lower()).strip('_')[:40]

def area_of(path):
    parts = path.replace('\\', '/').split('/')
    return parts[2] if len(parts) > 3 else 'misc'

def main():
    rows, seen = [], set()
    for dp, dn, fn in os.walk(os.path.join(ROOT, 'Assets', 'Scripts')):
        if any(x in dp for x in SKIP_PATH): continue
        for f in fn:
            if not f.endswith('.cs'): continue
            path = os.path.join(dp, f); rel = os.path.relpath(path, ROOT).replace('\\', '/')
            is_copy = 'Copy' in f
            for n, line in enumerate(open(path, encoding='utf-8', errors='ignore'), 1):
                code = line.split('//')[0]
                if 'Debug.Log' in code or 'throw new' in code or 'Resources.Load' in code: continue
                sink = re.search(SINKS, code) or (is_copy and re.search(r'\bconst\s+string|\bstring\s+\w+\s*=', code))
                if not sink: continue
                for m in LIT.finditer(code):
                    t = m.group(1)
                    if not is_text(t): continue
                    base = os.path.splitext(f)[0]
                    key = (base, t)
                    if key in seen: continue
                    seen.add(key)
                    rows.append((rel, n, f'{slug(base)}.{slug(t)}', t))
    os.makedirs('docs', exist_ok=True)
    with open('docs/LOCALISATION_STRINGS.csv', 'w', encoding='utf-8', newline='') as fh:
        w = csv.writer(fh); w.writerow(['file', 'line', 'id', 'text']); w.writerows(rows)
    by = collections.Counter(area_of(r[0]) for r in rows)
    print(len(rows), 'strings'); [print(' ', k, v) for k, v in by.most_common()]
    if '--write-en' in sys.argv:
        ids = {}
        for r in rows: ids.setdefault(r[2], r[3])
        out = {'entries': [{'k': k, 'v': v.encode().decode('unicode_escape', 'ignore') if '\\' in v else v} for k, v in ids.items()]}
        os.makedirs('Assets/Resources/Localization', exist_ok=True)
        json.dump(out, open('Assets/Resources/Localization/en_catalogue.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        print('wrote en_catalogue.json', len(ids), 'ids')

main()
