"""Existing-art lookup (CC13, 2026-10-19). RUN THIS BEFORE EVERY ART PROMPT to UX/GUI/AN.
Usage: python -I tools/art_exists.py <keyword> [<keyword> ...]
Searches file names under Assets/Resources, Assets/_StoreAssets and the UX review folders
(f206 TO_REVIEW) for ANY keyword (case-insensitive, also matches folder names), groups hits by folder,
and prints counts + sample files. If it prints hits, the prompt MUST list them under 'EXISTING ART' and say what is
different about the new request; if the hits already cover the need, DO NOT send the prompt."""
import os, sys, collections
ROOTS = [r"C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity\Assets\Resources",
         r"C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity\Assets\_StoreAssets",
         r"C:\Users\zihan\.codex\worktrees\f206\MyriadOfDragonsUnity\TO_REVIEW\UIUX_REWORK",
         r"C:\Users\zihan\.codex\UIUX_ART_LIBRARY_CLEAN_2026-10-04\APPROVED_ART\SCREENS_PAINTED"]
EXT = (".png", ".jpg", ".jpeg", ".wav", ".ogg", ".mp4")
def main():
    kws = [k.lower() for k in sys.argv[1:]]
    if not kws:
        print(__doc__); return 2
    hits = collections.defaultdict(list)
    for root in ROOTS:
        for r, _, fs in os.walk(root):
            for f in fs:
                if not f.lower().endswith(EXT): continue
                p = os.path.join(r, f); low = p.lower()
                if any(k in low for k in kws):
                    hits[os.path.relpath(r, os.path.dirname(root))].append(f)
    total = sum(len(v) for v in hits.values())
    print("keywords:", kws, "| files found:", total)
    for d, fl in sorted(hits.items(), key=lambda x: -len(x[1]))[:25]:
        print("%4d  %s   e.g. %s" % (len(fl), d, ", ".join(sorted(fl)[:4])))
    return 0
if __name__ == "__main__":
    sys.exit(main())
