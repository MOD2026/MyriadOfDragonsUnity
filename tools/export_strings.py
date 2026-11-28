"""CR-289: regenerates the translator key list Assets/Resources/Localization/en.json from source.
1. Every StringTable.T("key", "english") call under Assets/Scripts (plain string literals) gives one entry.
2. The campaign keys campaign.<stageId>.title/.enemy/.desc come from artifacts/campaign_strings.json, written by the EditMode capture
   MockProofCapture.CaptureExportCampaignStrings (it reads the real stage tables); run that first when stages change.
A key found twice with different English keeps the first and is listed in the report. Existing entries whose key is no longer in source are kept (a translator may already use them).
Usage: python tools/export_strings.py"""
import glob, json, os, re, sys

CALL = re.compile(r'StringTable\.[TF]\("([^"]+)",\s*"((?:[^"\\]|\\.)*)"[,)]')


def unescape(s):
    s = re.sub(r'\\u([0-9a-fA-F]{4})', lambda m: chr(int(m.group(1), 16)), s)      # CR-309: real characters, never a literal backslash-u sequence
    return s.replace('\\"', '"').replace('\\\\', '\\').replace('\\n', '\n').replace('\\t', '\t')


def main():
    found, clash = {}, []
    for f in sorted(glob.glob('Assets/Scripts/**/*.cs', recursive=True)):
        for i, line in enumerate(open(f, encoding='utf-8', errors='ignore')):
            for m in CALL.finditer(line):
                k, v = m.group(1), unescape(m.group(2))
                if k in found and found[k] != v: clash.append(f'{f}:{i + 1} {k}')
                found.setdefault(k, v)
    camp = 'artifacts/campaign_strings.json'
    n_camp = 0
    if os.path.exists(camp):
        for r in json.load(open(camp, encoding='utf-8'))['rows']:
            for suffix, field in (('title', 't'), ('enemy', 'e'), ('desc', 'd')):
                if r.get(field): found['campaign.' + r['id'] + '.' + suffix] = r[field]; n_camp += 1
    p = 'Assets/Resources/Localization/en.json'
    data = json.load(open(p, encoding='utf-8')) if os.path.exists(p) else {'entries': []}
    old = {e['k']: e['v'] for e in data['entries']}
    merged = dict(old); merged.update(found)
    if '--prune' in sys.argv:      # CR-309: drop keys no source line uses any more
        merged = {k: v for k, v in merged.items() if k in found}
    data['entries'] = [{'k': k, 'v': merged[k]} for k in sorted(merged)]
    with open(p, 'w', encoding='utf-8') as fh: json.dump(data, fh, ensure_ascii=False, indent=2); fh.write('\n')
    print(f'keys: {len(data["entries"])} (source {len(found)}, campaign {n_camp}, kept from before {len(old.keys() - found.keys())}); clashes: {len(clash)}')
    for c in clash[:20]: print('  clash', c)
    print('bytes:', os.path.getsize(p))


if __name__ == '__main__': main()
