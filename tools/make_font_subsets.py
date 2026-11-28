"""Regenerate the shipped JP/KR subsets without changing the original source fonts.

Coverage contract: Basic Latin, Latin-1, Latin Extended-A, punctuation, digits;
JIS X 0208-compatible characters for JP; KS X 1001 Hangul for KR; and all
characters extracted from localization/campaign JSON and C# source literals.
"""
from pathlib import Path
import json, re
from fontTools.subset import Subsetter, Options
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
FONT_DIR = ROOT / "Assets/Resources/Fonts"
ORIGINAL_DIR = ROOT / "TO_REVIEW/UNUSED_ART_CANDIDATES/Fonts"

def _jis():
    out=set()
    for a in range(0x21,0x7f):
        for b in range(0x21,0x7f):
            try: out.update(bytes((a+0x80,b+0x80)).decode("euc_jp"))
            except UnicodeDecodeError: pass
    return out

def _ks():
    out=set()
    for a in range(0xa1,0xff):
        for b in range(0xa1,0xff):
            try:
                s=bytes((a,b)).decode("euc_kr")
                out.update(c for c in s if 0xac00 <= ord(c) <= 0xd7a3)
            except UnicodeDecodeError: pass
    return out

def _observed():
    out=set()
    def walk(v):
        if isinstance(v,str): out.update(v)
        elif isinstance(v,dict):
            for x in v.values(): walk(x)
        elif isinstance(v,list):
            for x in v: walk(x)
    for p in ROOT.rglob("*.json"):
        if any(k in p.name.lower() for k in ("string","local","translation","table","campaign")):
            try: walk(json.loads(p.read_text(encoding="utf-8-sig")))
            except Exception: pass
    for p in (ROOT/"Assets/Scripts").rglob("*.cs"):
        for m in re.finditer(r'"([^"\n]{1,400})"', p.read_text(encoding="utf-8", errors="ignore")):
            out.update(m.group(1))
    return out

latin = set(map(chr, range(0x20,0x180))) | set("–—‘’“”•…‰′″€™©®™×÷·°«»‹›¿¡")
observed = _observed()
requested = {"JP": latin | _jis() | observed, "KR": latin | _ks() | observed}

def main():
    for lang in ("JP", "KR"):
        source = ORIGINAL_DIR / f"NotoSans{lang}-Regular.otf"
        target = FONT_DIR / f"NotoSans{lang}-Regular.subset.otf"
        font = TTFont(str(source)); cmap = font.getBestCmap() or {}
        supported = {chr(c) for c in cmap}
        keep = requested[lang] & supported
        subset = Subsetter(options=Options()); subset.populate(text="".join(sorted(keep)))
        subset.subset(font); font.save(str(target))
        print(lang, "requested", len(keep), "glyphs", len(TTFont(str(target)).getBestCmap() or {}))

if __name__ == "__main__":
    main()
