"""Conservative call-site rewriter for the localisation catalogue.
Only rewrites a single quoted literal on a line containing a recognised text sink.
Ambiguous lines are reported, never guessed."""
import csv, json, os, re, sys

ROOT = os.getcwd()
SINK = re.compile(r'(Label|CreateText|CreateButton|Field|FieldIn|AddKitText|MvText|CreateTextElement|CreateWellText|Txt|CardTitle|ShowInfo|SetStatus|\.text\s*=|\.Text\s*=)')
BAD = re.compile(r'(PlateTextField\.Load|Resources\.Load|\.Load\(|\.Find\(|name ==|Piece\(|PieceButton\(|GameObject\(|Path\.|"UI/|const|static readonly|\[Header|\[Tooltip)')      # asset names, paths and object names are not player text
LIT = re.compile(r'"((?:[^"\\\n]|\\.)*)"')

def playerText(line, m, text):
    """True only for text a player reads: has a letter; is not an object or asset name (one token with an underscore, or one mixed-case word such as Title, Text, EventName); is not compared against."""
    if not re.search(r'[A-Za-z]', text): return False
    if ' ' not in text and ('_' in text or (re.search(r'[a-z]', text) and re.search(r'[A-Z]|^[A-Za-z][a-z]+$', text))): return False
    if '{' in text or '}' in text or line[max(0, m.start() - 1):m.start()] in ('$', '@'): return False      # interpolated and verbatim strings stay as they are
    if re.search(r'const|static readonly|\[Header|\[Tooltip', line): return False      # compile-time contexts cannot call StringTable
    ls = line.lstrip()
    if ls.startswith(('case ', '[', 'default:')) or re.match(r'(public |private |internal )?(static )?(readonly )?enum', ls): return False      # case labels, attributes and enum members are compile-time
    before = line[:m.start()].rstrip()
    if before.endswith(('==', '!=', 'case', 'Equals(', 'StartsWith(', 'Contains(')): return False
    return True

def main():
    scope = sys.argv[1] if len(sys.argv) > 1 else 'Assets/Scripts/Frontier'
    rows = list(csv.DictReader(open('docs/LOCALISATION_STRINGS.csv', encoding='utf-8')))
    sc = scope.replace('\\', '/'); rows = [r for r in rows if r['file'] == sc or r['file'].startswith(sc + '/')]      # a directory or one file (CR-276)
    edits, skipped, entries, cache = {}, [], {}, {}
    for r in rows:
        path = r['file'].replace('/', os.sep); full = os.path.join(ROOT, path)
        if not os.path.exists(full): skipped.append(f"{path}:{r['line']} missing"); continue
        if full not in cache: cache[full] = open(full, encoding='utf-8').read().splitlines(True)      # one buffer per file: every edit of a file must survive (CR-276)
        lines = cache[full]
        ix = int(r['line']) - 1
        if ix < 0 or ix >= len(lines): skipped.append(f"{path}:{r['line']} out of range"); continue
        line = lines[ix]; lits = list(LIT.finditer(line))
        candidates = [m for m in lits if m.group(1) == r['text']]
        if len(candidates) != 1 or not SINK.search(line) or BAD.search(line) or not playerText(line, candidates[0], r['text']) or ('+' in line and 'StringTable' not in line):
            skipped.append(f"{path}:{r['line']} ambiguous: {line.strip()}"); continue
        m = candidates[0]; ident = r['id']; english = r['text'].replace('\\"','\\\\"')
        replacement = f'StringTable.T("{ident}", "{english}")'
        lines[ix] = line[:m.start()] + replacement + line[m.end():]
        edits[full] = ''.join(lines); entries[ident] = r['text']
    for full, text in edits.items(): open(full, 'w', encoding='utf-8', newline='').write(text)
    with open('tools/apply_strings_skipped.txt','w',encoding='utf-8') as f: f.write('\n'.join(skipped) + ('\n' if skipped else ''))
    p = 'Assets/Resources/Localization/en.json'; data = json.load(open(p, encoding='utf-8'))
    known = {e['k'] for e in data.get('entries', [])}
    data['entries'].extend({'k':k,'v':v} for k,v in entries.items() if k not in known)
    with open(p,'w',encoding='utf-8') as f: json.dump(data,f,ensure_ascii=False,indent=2); f.write('\n')
    print(f'rewritten={sum(1 for _ in entries)} skipped={len(skipped)} files={len(edits)}')

if __name__ == '__main__': main()
