import os, re, sys, json
ROOT = sys.argv[1]
SYMS_OFF = {}   # every define false (release build, MOD_DEMO_DATA off, not editor)

def ev(expr):
    e = re.sub(r'//.*', '', expr).strip()
    e = e.replace('&&', ' and ').replace('||', ' or ')
    e = re.sub(r'!', ' not ', e)
    e = re.sub(r'[A-Za-z_][A-Za-z_0-9]*', lambda m: m.group(0) if m.group(0) in ('and', 'or', 'not') else 'False', e)
    try:
        return bool(eval(e))
    except Exception:
        return True

def regions(lines):
    """Yield (line_no, active_without_define, text)."""
    stack = []   # each: [parent_active, cond_taken, this_active]
    out = []
    for i, line in enumerate(lines, 1):
        s = line.strip()
        parent = stack[-1][2] if stack else True
        if s.startswith('#if'):
            c = ev(s[3:])
            stack.append([parent, c, parent and c])
            out.append((i, False, s)); continue
        if s.startswith('#elif'):
            top = stack[-1]; c = ev(s[5:]) and not top[1]
            top[1] = top[1] or c
            top[2] = top[0] and c
            out.append((i, False, s)); continue
        if s.startswith('#else'):
            top = stack[-1]
            top[2] = top[0] and not top[1]; top[1] = True
            out.append((i, False, s)); continue
        if s.startswith('#endif'):
            stack.pop(); out.append((i, False, s)); continue
        out.append((i, stack[-1][2] if stack else True, line))
    return out

files = []
for d, _, fs in os.walk(ROOT):
    for f in fs:
        if f.endswith('.cs'):
            files.append(os.path.join(d, f))

# pass 1: types declared only in inactive (demo-only) code, and not also declared in active code
decl = re.compile(r'\b(?:class|struct|enum|interface)\s+([A-Z][A-Za-z0-9_]*)')
inactive_types, active_types = {}, set()
data = {}
for f in files:
    lines = open(f, encoding='utf-8', errors='ignore').read().split('\n')
    r = regions(lines)
    data[f] = r
    for no, act, text in r:
        if text.strip().startswith('#'): continue
        for m in decl.finditer(text):
            (active_types.add(m.group(1)) if act else inactive_types.setdefault(m.group(1), (f, no)))
only_demo = {t: v for t, v in inactive_types.items() if t not in active_types}

# pass 2: active code that references an only-demo type
use = []
for f, r in data.items():
    for no, act, text in r:
        if not act or text.strip().startswith('#'): continue
        code = re.sub(r'//.*', '', text)
        code = re.sub(r'"(?:[^"\\]|\\.)*"', '""', code)
        for t, (df, dno) in only_demo.items():
            if df == f: continue
            if re.search(r'\b' + re.escape(t) + r'\b', code):
                use.append((f, no, t, df))
json.dump({'only_demo': {t: [v[0], v[1]] for t, v in only_demo.items()}, 'use': use}, open(sys.argv[2], 'w'), indent=1)
print(len(only_demo), 'demo-only types;', len(use), 'active uses')

# pass 3: members declared only in inactive code, used from active code
mdecl = re.compile(r'\b(?:public|internal|private|protected)\s+(?:static\s+|readonly\s+|const\s+|override\s+|virtual\s+|async\s+)*[\w<>\[\],\.\?\s]+?\s([A-Za-z_][A-Za-z0-9_]*)\s*(?:\(|\{|=|;)')
inact_m, act_m = {}, set()
for f, r in data.items():
    for no, act, text in r:
        if text.strip().startswith('#') or text.strip().startswith('//') or text.strip().startswith('///'): continue
        for m in mdecl.finditer(text):
            (act_m.add(m.group(1)) if act else inact_m.setdefault(m.group(1), (f, no)))
only_m = {k: v for k, v in inact_m.items() if k not in act_m and k not in only_demo and len(k) > 3}
muse = []
for f, r in data.items():
    for no, act, text in r:
        if not act or text.strip().startswith('#'): continue
        code = re.sub(r'//.*', '', text); code = re.sub(r'"(?:[^"\\]|\\.)*"', '""', code)
        for k, (df, dno) in only_m.items():
            if re.search(r'\b' + re.escape(k) + r'\b', code):
                muse.append((f, no, k, df, dno))
json.dump({'members': muse}, open(sys.argv[2] + '.members.json', 'w'), indent=1)
print(len(only_m), 'demo-only members;', len(muse), 'active uses')
