"""Subset a CJK font to the characters the game can show (MT-107).

Re-runnable: run it again whenever a Localization table changes.

    python -I tools/font_subset.py --font C:/Users/zihan/.codex/FONT_WORK/NotoSansSC-Regular.otf --out Assets/Resources/Fonts/NotoSansSC-Regular.otf

The character set is: Latin, digits and punctuation, CJK and full-width punctuation, the 3,755 level-1 GB2312 characters (the common simplified set, so
text the tables do not carry yet still draws), and every character that appears in any table under Assets/Resources/Localization (so a newly
translated string never shows a missing-glyph box). Needs fontTools (pip install fonttools).
"""
import argparse
import glob
import json
import os
import sys

from fontTools import subset


def gb2312_level1():
    chars = []
    for row in range(0xB0, 0xD8):          # rows 16-55 are the level-1 hanzi
        for cell in range(0xA1, 0xFF):
            try:
                chars.append(bytes([row, cell]).decode("gb2312"))
            except UnicodeDecodeError:
                pass
    return chars


def jis_level1():
    chars = []
    for row in range(0x88, 0x9F):          # JIS X 0208 level 1 kanji, shift_jis lead bytes
        for cell in range(0x40, 0xFD):
            try:
                chars.append(bytes([row, cell]).decode("shift_jis"))
            except UnicodeDecodeError:
                pass
    return chars


def ksx1001_hangul():
    chars = []
    for row in range(0xB0, 0xC9):          # KS X 1001 hangul syllables (2,350)
        for cell in range(0xA1, 0xFF):
            try:
                chars.append(bytes([row, cell]).decode("euc_kr"))
            except UnicodeDecodeError:
                pass
    return chars


def table_chars(folder):
    seen = set()
    for path in glob.glob(os.path.join(folder, "*.json")):
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
        for entry in data.get("entries", []):
            seen.update(entry.get("v", ""))
    return seen


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--font", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--set", choices=["sc", "jp", "kr"], default="sc", help="which common-character set to keep besides the table characters (MT-119: jp and kr shrink the Japanese and Korean faces)")
    ap.add_argument("--tables", default=os.path.join("Assets", "Resources", "Localization"))
    args = ap.parse_args()

    wanted = set(chr(c) for c in range(0x20, 0x7F))                 # ASCII
    wanted.update(chr(c) for c in range(0xA0, 0x100))               # Latin-1
    wanted.update(chr(c) for c in range(0x2000, 0x2070))            # general punctuation
    wanted.update(chr(c) for c in range(0x3000, 0x3040))            # CJK punctuation
    wanted.update(chr(c) for c in range(0xFF00, 0xFFF0))            # full-width forms
    if args.set == "sc":
        wanted.update(gb2312_level1())
    elif args.set == "jp":
        wanted.update(chr(c) for c in range(0x3040, 0x3100))        # hiragana and katakana
        wanted.update(jis_level1())
    else:
        wanted.update(chr(c) for c in range(0x3130, 0x3190))        # compatibility jamo
        wanted.update(ksx1001_hangul())
    from_tables = table_chars(args.tables)
    wanted.update(c for c in from_tables if ord(c) >= 0x20)

    options = subset.Options()
    options.layout_features = ["*"]
    options.name_IDs = ["*"]
    options.notdef_outline = True
    options.glyph_names = False
    options.hinting = False
    options.desubroutinize = True
    font = subset.load_font(args.font, options)
    subsetter = subset.Subsetter(options)
    subsetter.populate(text="".join(sorted(wanted)))
    subsetter.subset(font)
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    subset.save_font(font, args.out, options)
    cmap = font.getBestCmap()
    missing = sorted(c for c in from_tables if 0x4E00 <= ord(c) <= 0x9FFF and ord(c) not in cmap)      # only Han matters here; Hangul and kana come from the KR and JP faces
    print("characters requested: %d, glyphs kept: %d, size: %d bytes" % (len(wanted), len(cmap), os.path.getsize(args.out)))
    if missing:
        print("not in the source font (will fall back): " + "".join(missing[:80]).encode("unicode_escape").decode("ascii"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
