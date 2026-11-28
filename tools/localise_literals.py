"""CR-279: direct literal rewriter for the localisation catalogue (replaces the CSV-driven apply_strings.py for files it could not reach).
Usage: python tools/localise_literals.py [--dry] FILE_OR_DIR ...
Every player-visible string literal in a .cs file becomes StringTable.T("<file>.<slug>", "<english>"), inline, so literals inside arrays, ternaries and switch expressions are covered.
Skipped on purpose: comments, interpolated/verbatim strings, asset paths, object and asset names, comparisons, case labels, attributes, log/exception text, and Settings files (owner order).
'const string' and 'static readonly string' fields become static properties (=>) so the language can change at runtime. A static readonly string[] is reported, not rewritten."""
import json, os, re, sys

ROOT = os.getcwd()
EXCLUDE = re.compile(r'Settings', re.I)
LIT = re.compile(r'(?<![$@])"((?:[^"\\\n]|\\.)*)"')
BADLINE = re.compile(r'(PlateTextField\.Load|Resources\.Load|\.Load\(|\.Find\(|GetChild|name ==|Debug\.|throw new|Assert|nameof|Equals\(|\.Contains\(|StartsWith\(|EndsWith\(|Path\.|File\.|Directory\.|PlayerPrefs|JsonUtility|"UI/|\.png|\.json|\.mp4|using |namespace |Shader|Material|SetTrigger|AddComponent|new GameObject|typeof)')
CONSTFIELD = re.compile(r'^(\s*)((?:public |private |internal |protected )?)(?:const|static readonly) string (\w+) = ("(?:[^"\\\n]|\\.)*");\s*(//.*)?$')


class Tok:
    def __init__(self, a, b, text): self.a, self.b, self.text = a, b, text
    def start(self): return self.a
    def end(self): return self.b
    def group(self, n=0): return self.text

def tokens(line):
    """Plain (non-interpolated, non-verbatim) string literals of one line, found with a real scanner so a quote inside an interpolated string never pairs up wrongly."""
    out, i, n = [], 0, len(line)
    while i < n:
        c = line[i]
        if c == '/' and line[i:i+2] == '//': break
        if c == "'":
            j = i + 1
            while j < n and line[j] != "'":
                j += 2 if line[j] == '\\' else 1
            i = j + 1; continue
        prefix = ''
        if c in '$@' :
            j = i
            while j < n and line[j] in '$@': j += 1
            if j < n and line[j] == '"': prefix = line[i:j]; i = j; c = '"'
        if c == '"':
            j = i + 1; verb = '@' in prefix; interp = '$' in prefix; depth = 0
            while j < n:
                d = line[j]
                if interp and d == '{':
                    if line[j:j+2] == '{{': j += 2; continue
                    depth += 1
                elif interp and d == '}' and depth > 0: depth -= 1
                elif d == '"' and depth > 0:      # a string nested in an interpolation hole
                    k = j + 1
                    while k < n and line[k] != '"': k += 2 if line[k] == '\\' else 1
                    j = k
                elif d == '"' and verb and line[j:j+2] == '""': j += 2; continue
                elif d == '"' and depth == 0: break
                elif d == '\\' and not verb: j += 2; continue
                j += 1
            if not prefix and j < n: out.append(Tok(i, j + 1, line[i+1:j]))
            i = j + 1; continue
        i += 1
    return out


def player_text(line, m, text):
    if not re.search(r'[A-Za-z]{2}', text): return False
    if '{' in text or '}' in text or text.startswith(('http', '/', 'Assets')): return False
    if ' ' not in text:
        if re.search(r'[_/.\\:#]', text): return False
        if re.search(r'[a-z]', text) and re.search(r'[A-Z]', text[1:]): return False      # CamelCase object or asset name
        if re.fullmatch(r'[A-Z][a-z]+', text): return False      # one Capitalised word is an object name here (real one-word labels are ALL CAPS)
        if re.fullmatch(r'[A-Z]+-\d+', text): return False
        if text.islower(): return False
    before = line[:m.start()].rstrip()
    if before.endswith(('==', '!=', 'case', 'Equals(', '[')): return False
    ls = line.lstrip()
    if ls.startswith(('case ', '[', 'default:', '//', '///', '*')): return False
    cut = line.find('//')
    if 0 <= cut < m.start() and line[:cut].count('"') % 2 == 0: return False      # inside a trailing comment
    return not BADLINE.search(line)


def slug(text):
    s = re.sub(r'[^a-z0-9]+', '_', text.lower()).strip('_')
    return s[:36].rstrip('_') or 'text'


def main():
    dry = '--dry' in sys.argv
    lo, hi = 0, 10**9
    for a in sys.argv:
        if a.startswith('--lines='): lo, hi = [int(x) for x in a[8:].split('-')]
    targets = [a for a in sys.argv[1:] if not a.startswith('--')]
    files = []
    for t in targets:
        if os.path.isdir(t):
            for d, _, fs in os.walk(t):
                files += [os.path.join(d, f) for f in fs if f.endswith('.cs')]
        else: files.append(t)
    p = 'Assets/Resources/Localization/en.json'; data = json.load(open(p, encoding='utf-8'))
    known = {e['k']: e['v'] for e in data['entries']}
    added, total, report = {}, 0, []
    for f in sorted(files):
        if EXCLUDE.search(os.path.basename(f)): continue
        raw = open(f, encoding='utf-8', newline='').read(); nl = '\r\n' if '\r\n' in raw else '\n'
        lines = raw.replace('\r\n', '\n').split('\n'); base = os.path.basename(f)[:-3].lower().replace('.', '_'); changed = 0
        for i, line in enumerate(lines):
            if 'StringTable' in line or not (lo <= i + 1 <= hi): continue
            cm = CONSTFIELD.match(line)
            if cm and player_text(line, (tokens(line) or [None])[0], (tokens(line)[0].group(1) if tokens(line) else '')):
                ind, acc, name, lit, tail = cm.groups(); text = (tokens(line)[0].group(1) if tokens(line) else '')
                key = base + '.' + slug(text)
                if key in known and known[key] != text: key += '_' + str(abs(hash(text)) % 1000)
                lines[i] = f'{ind}{acc}static string {name} => StringTable.T("{key}", {lit});' + (' ' + tail if tail else '')
                added[key] = text; changed += 1; continue
            if re.search(r'\b(const|static readonly)\b', line):
                if LIT.search(line) and re.search(r'string\[\]', line): report.append(f'{f}:{i+1} static array left: {line.strip()[:90]}')
                continue
            out, pos, did = [], 0, False
            for m in tokens(line):
                text = m.group(1)
                if not player_text(line, m, text): continue
                key = base + '.' + slug(text)
                if key in known and known[key] != text or key in added and added[key] != text: key += '_' + str(abs(hash(text)) % 1000)
                out.append(line[pos:m.start()]); out.append(f'StringTable.T("{key}", "{text}")'); pos = m.end(); added[key] = text; did = True; changed += 1
            if did: out.append(line[pos:]); lines[i] = ''.join(out)
        if changed and not dry:
            text = nl.join(lines)
            if 'using MyriadOfDragons.UI;' not in text and 'namespace MyriadOfDragons.UI' not in text:
                pass      # files outside the UI namespace add their own using by hand (the compile check names them)
            open(f, 'w', encoding='utf-8', newline='').write(text)
        total += changed; report.append(f'{f}: {changed}')
    if not dry:
        data['entries'].extend({'k': k, 'v': v} for k, v in added.items() if k not in known)
        with open(p, 'w', encoding='utf-8') as fh: json.dump(data, fh, ensure_ascii=False, indent=2); fh.write('\n')
    print('\n'.join(r for r in report if not r.endswith(': 0')))
    print(f'literals {"found" if dry else "rewritten"}: {total}')

if __name__ == '__main__': main()
