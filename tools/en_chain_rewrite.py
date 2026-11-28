"""CR-309: turns concatenations of StringTable.T fragments into ONE StringTable.F format key.
  python tools/en_chain_rewrite.py --report     (list only)
  python tools/en_chain_rewrite.py --apply
A chain is  operand + operand + ...  (joined by +) that contains at least one fragment T-call (en.json value with a leading or trailing space, or ending in ':' or '=').
Result: StringTable.F("<first T key>", "<sentence with {0} {1}>", arg0, arg1 ...). The first key stays (keys are stable); the other merged keys are listed in artifacts/tmp/en_merged_keys.txt for pruning.
Chains whose sentence would still start or end with a space (they sit inside a bigger expression, e.g. a ternary) are left alone and listed for hand work."""
import glob, json, re, sys
BOMB = bytes([0xEF, 0xBB, 0xBF])

APPLY = '--apply' in sys.argv
en = {e['k']: e['v'] for e in json.load(open('Assets/Resources/Localization/en.json', encoding='utf-8'))['entries']}
def is_frag(v): return v != v.strip() or re.search(r'[=:]\s*$', v) is not None
ASSIGNED = {}
FRAG = {k for k, v in en.items() if is_frag(v)}
SKIP_FILES = ()

def match_back(s, i):          # s[i] is ')' or ']': index of its opening
    close = s[i]; opn = '(' if close == ')' else '['; d = 0
    while i >= 0:
        c = s[i]
        if c == '"': i = str_open(s, i);
        elif c == close: d += 1
        elif c == opn:
            d -= 1
            if d == 0: return i
        i -= 1
    return -1

def str_open(s, i):            # s[i] is a closing quote: index of the opening quote
    i -= 1
    while i >= 0:
        if s[i] == '"':
            k = 0; j = i - 1
            while j >= 0 and s[j] == '\\': k += 1; j -= 1
            if k % 2 == 0: return i
        i -= 1
    return -1

def str_close(s, i):           # s[i] is an opening quote: index of the closing quote
    i += 1
    while i < len(s):
        if s[i] == '\\': i += 2; continue
        if s[i] == '"': return i
        i += 1
    return -1

def match_fwd(s, i):           # s[i] is '(' or '[': index of its closing
    opn = s[i]; close = ')' if opn == '(' else ']'; d = 0
    while i < len(s):
        c = s[i]
        if c == '"': i = str_close(s, i)
        elif c == opn: d += 1
        elif c == close:
            d -= 1
            if d == 0: return i
        i += 1
    return -1

def scan_left(s, end):
    i = end
    while i > 0 and s[i - 1] in ' \t\r\n': i -= 1
    while i > 0:
        c = s[i - 1]
        if c in ')]': j = match_back(s, i - 1); i = j if j >= 0 else 0; continue
        if c == '"':
            i = str_open(s, i - 1)
            while i > 0 and s[i - 1] in '$@': i -= 1
            continue
        if c.isalnum() or c in '_.': i -= 1; continue
        if c in ' \t':
            j = i - 1
            while j > 0 and s[j - 1] in ' \t\r\n': j -= 1
            prev = s[j - 1] if j > 0 else ''
            if prev in '*/%' : i = j - 1; continue
            break
        break
    return i

def scan_right(s, start):
    i = start
    while i < len(s) and s[i] in ' \t\r\n': i += 1
    while i < len(s):
        c = s[i]
        if c in '([': j = match_fwd(s, i); i = j + 1 if j >= 0 else len(s); continue
        if c == '"': i = str_close(s, i) + 1; continue
        if c in '$@' and i + 1 < len(s) and s[i + 1] == '"': i += 1; continue
        if c.isalnum() or c in '_.': i += 1; continue
        if c in ' \t':
            j = i
            while j < len(s) and s[j] in ' \t\r\n': j += 1
            nxt = s[j] if j < len(s) else ''
            if nxt in '*/%': i = j + 1; continue
            break
        break
    return i

def parse_t(op):
    m = re.fullmatch(r'StringTable\.T\(\s*"([^"]+)"\s*,\s*"((?:[^"\\]|\\.)*)"\s*\)', op.strip())
    return (m.group(1), m.group(2)) if m else None

def is_string_ish(op):
    o = op.strip()
    return o.startswith('"') or o.startswith('$"') or o.startswith('StringTable.') or o == 'string.Empty'

def raw_to_value(raw):
    return raw.replace('\\"', '"').replace('\\n', '\n').replace('\\t', '\t').replace('\\\\', '\\')

def brace(raw): return raw.replace('{', '{{').replace('}', '}}')

def chain_at(s, tpos):
    """operands (text, start, end) of the + chain around the T call starting at tpos"""
    # the T call itself
    j = match_fwd(s, s.index('(', tpos)); tend = j + 1
    ops = [(s[tpos:tend], tpos, tend)]
    # left
    start = tpos
    while True:
        i = start
        while i > 0 and s[i - 1] in ' \t\r\n': i -= 1
        if i > 0 and s[i - 1] == '+' and not (i > 1 and s[i - 2] == '+'):
            e = i - 1
            st = scan_left(s, e)
            if st >= e: break
            ops.insert(0, (s[st:e].strip(), st, e)); start = st
        else: break
    end = tend
    while True:
        i = end
        while i < len(s) and s[i] in ' \t\r\n': i += 1
        if i < len(s) and s[i] == '+' and not (i + 1 < len(s) and s[i + 1] == '+'):
            st = i + 1
            e = scan_right(s, st)
            if e <= st: break
            ops.append((s[st:e].strip(), st, e)); end = e
        else: break
    return ops, start, end

def rewrite(s, path, report):
    pos = 0; changed = 0; merged = []
    while True:
        m = None
        for mm in re.finditer(r'StringTable\.T\(\s*"([^"]+)"', s[pos:]):
            if mm.group(1) in FRAG: m = mm; break
        if not m: break
        tpos = pos + m.start()
        ops, a, b = chain_at(s, tpos)
        # group numeric operands that come before the first string-ish one
        f = next((i for i, o in enumerate(ops) if is_string_ish(o[0])), 0)
        if f > 1:
            grp = ('(' + ' + '.join(o[0] for o in ops[:f]) + ')', ops[0][1], ops[f - 1][2]); ops = [grp] + ops[f:]
        fmt = ''; args = []; keys = []
        for text, st, e in ops:
            t = parse_t(text)
            if t: fmt += brace(t[1]); keys.append(t[0])
            elif text.startswith('"') and text.endswith('"') and str_close(text, 0) == len(text) - 1: fmt += brace(text[1:-1])
            elif text.startswith('StringTable.T('):
                fmt = None; break
            else: fmt += '{%d}' % len(args); args.append(text)
        val = raw_to_value(fmt) if fmt is not None else None
        line = s.count('\n', 0, tpos) + 1
        if fmt is None or len(keys) == 0 or val != val.strip() or not args and len(keys) == 1:
            report.append(f'MANUAL {path}:{line} {keys} {val!r}'); pos = tpos + 10; continue
        key = keys[0]
        k2 = key; n2 = 1
        while k2 in ASSIGNED and ASSIGNED[k2] != val: n2 += 1; k2 = key + '_f' + str(n2)
        key = k2; ASSIGNED[key] = val
        call = 'StringTable.F("%s", "%s"%s)' % (key, fmt, ''.join(', ' + a_ for a_ in args))
        report.append(f'AUTO   {path}:{line} {key} -> {val!r}')
        if APPLY:
            s = s[:a] + call + s[b:]; pos = a + len(call)
        else: pos = tpos + 10
        merged.append((key, val, keys[1:])); changed += 1
    return s, merged

UNWRAP_PREFIX = ('screentourrunner.', 'uiwhiteimageaudit.', 'homev3uilibrary.', 'uisharedfoundation.', 'transientuidestroy.', 'progressionsimulation', 'uiemptystate.',
                 'avatarpresenter_kit3d.the_avatar_backdrop', 'avatarpresenter_summaryv2.active', 'avatarpresenter_summaryv2.anchored', 'avatarpresenter_summaryv2.size',
                 'shopsuppliesreviewkit.active', 'shopsuppliesreviewkit.anchored', 'shopsuppliesreviewkit.size', 'shopsuppliesreviewkit.missing',
                 'shoppresenter.attemptpurchase', 'shoppresenter.catalog_miss', 'shoppresenter.v1_stub', 'cc10frontierpresenter.cargoconfirmunavailable')
UNWRAP_RE = re.compile(r'StringTable\.T\(\s*"([^"]+)"\s*,\s*("(?:[^"\\]|\\.)*")\s*\)')

def unwrap_pass():
    """developer / diagnostic text is not translatable: back to a plain literal"""
    gone = set()
    for p in sorted(glob.glob('Assets/Scripts/**/*.cs', recursive=True)):
        raw = open(p, 'rb').read(); bom = raw[:3] == BOMB
        s = raw.decode('utf-8-sig'); n = 0
        def f(m):
            nonlocal n
            if m.group(1).startswith(UNWRAP_PREFIX): gone.add(m.group(1)); n += 1; return m.group(2)
            return m.group(0)
        s2 = UNWRAP_RE.sub(f, s)
        if n and APPLY: open(p, 'wb').write((BOMB if bom else b'') + s2.encode('utf-8'))
    return gone

def main():
    unwrapped = unwrap_pass() if APPLY else set()
    report = []; allmerged = []
    for p in sorted(glob.glob('Assets/Scripts/**/*.cs', recursive=True)):
        if any(x in p for x in SKIP_FILES): continue
        s = open(p, encoding='utf-8-sig', newline='').read()
        bom = open(p, 'rb').read(3) == b'\xef\xbb\xbf'
        nl = '\r\n' if '\r\n' in s else '\n'; s2 = s.replace('\r\n', '\n')
        if 'StringTable.T(' not in s2: continue
        out, merged = rewrite(s2, p, report)
        if merged and APPLY:
            open(p, 'w', encoding=('utf-8-sig' if bom else 'utf-8'), newline='').write(out.replace('\n', nl))
        allmerged += merged
    open('artifacts/tmp/en_chain_report.txt', 'w', encoding='utf-8').write('\n'.join(report))
    if APPLY:
        data = json.load(open('Assets/Resources/Localization/en.json', encoding='utf-8'))
        byk = {e['k']: e for e in data['entries']}
        drop = set(unwrapped)
        for key, val, others in allmerged:
            if key not in byk: byk[key] = {'k': key, 'v': val}; data['entries'].append(byk[key])
        for key, val, others in allmerged:
            byk[key]['v'] = val; drop.update(others)
        data['entries'] = [e for e in data['entries'] if e['k'] not in drop]
        with open('Assets/Resources/Localization/en.json', 'w', encoding='utf-8') as fh: json.dump(data, fh, ensure_ascii=False, indent=2); fh.write('\n')
        open('artifacts/tmp/en_merged_keys.txt', 'w', encoding='utf-8').write('\n'.join(sorted(drop)))
    print('auto', sum(1 for r in report if r.startswith('AUTO')), 'manual', sum(1 for r in report if r.startswith('MANUAL')))

main()
