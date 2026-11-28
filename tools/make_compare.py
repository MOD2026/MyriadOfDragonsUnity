"""Build a side-by-side compare image: mock (left) | capture (right), both scaled to 1920x1080.
Usage: python -I tools/make_compare.py <mock.png> <capture.png> <out.png>
Rule (CC13): a screen is judged ONLY on a compare image built from a capture NEWER than the last code commit.
This script refuses a capture that is older than the newest commit touching Assets/ (pass --force to override)."""
import os
import subprocess
import sys

from PIL import Image


def newest_commit_time() -> float:
    try:
        out = subprocess.check_output(["git", "log", "-1", "--format=%ct", "--", "Assets"], text=True).strip()
        return float(out)
    except Exception:
        return 0.0


def main() -> int:
    args = [a for a in sys.argv[1:] if a != "--force"]
    force = "--force" in sys.argv
    if len(args) != 3:
        print(__doc__)
        return 2
    mock, cap, out = args
    if not force and os.path.getmtime(cap) < newest_commit_time():
        print("STALE: the capture is older than the newest Assets commit; re-run the capture first.")
        return 3
    img = Image.new("RGB", (3840, 1080))
    img.paste(Image.open(mock).convert("RGB").resize((1920, 1080)), (0, 0))
    img.paste(Image.open(cap).convert("RGB").resize((1920, 1080)), (1920, 0))
    img.save(out)
    print("wrote", out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
