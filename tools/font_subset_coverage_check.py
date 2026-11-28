"""Release check: fail if table/source characters are missing from shipped fonts."""
from pathlib import Path
from make_font_subsets import requested
from fontTools.ttLib import TTFont
ROOT=Path(__file__).resolve().parents[1]
for lang in ("JP","KR"):
    original=TTFont(str(ROOT/f"TO_REVIEW/UNUSED_ART_CANDIDATES/Fonts/NotoSans{lang}-Regular.otf")).getBestCmap() or {}
    shipped=TTFont(str(ROOT/f"Assets/Resources/Fonts/NotoSans{lang}-Regular.otf")).getBestCmap() or {}
    available={chr(c) for c in original}
    missing=sorted(((requested[lang] & available)-{chr(c) for c in shipped})-{'\n','\r','\t'})
    if missing: raise SystemExit(f"{lang}: missing {missing}")
    print(f"{lang}: coverage OK; missing=0")
