"""CR-433: one sheet per figure: the 1.5M-triangle original on the left, then the four AN-14 versions (4k/512, 4k/1024, 8k/512, 8k/1024), same camera and light.
Row 1: the full-size front render (ShowcaseContactSheet with -cscell 1024, shown at 640 px wide here; the untouched 1024 tiles are kept in the full folder).
Row 2: the same figures rendered at the battle-board size (-cscell 372: the figure is about 300 px tall, 1:1 pixels).
Row 3: the full-size 3/4 view.
usage: python tools/make_card_trial_sheets.py <full_dir> <board_dir> <out_dir> <trial_glb_dir> <originals_glb_dir>"""
import csv
import os
import sys
from PIL import Image, ImageDraw, ImageFont

VERSIONS = os.environ.get("CT_VERSIONS", "orig,4k_512,4k_1024,8k_512,8k_1024").split(",")      # CR-437: CT_VERSIONS=orig,4k_512,8k_1024 and CT_ROW3=0 for the two-version, two-row sheets
ROW3 = os.environ.get("CT_ROW3", "1") != "0"
LABEL = {"orig": "original 1.5M", "4k_512": "4k / 512", "4k_1024": "4k / 1024", "8k_512": "8k / 512", "8k_1024": "8k / 1024"}


def font(size):
    for f in ("arial.ttf", "C:/Windows/Fonts/arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


def read(d):
    return list(csv.DictReader(open(os.path.join(d, "manifest.tsv"), encoding="utf-8"), delimiter="\t"))


def main(full, board, out, trial, originals):
    os.makedirs(out, exist_ok=True)
    fr, br = read(full), read(board)
    # key = (hash8, version)
    def key(row):
        stem = os.path.splitext(row["file"])[0]
        if "_" in stem:
            h, v = stem.split("_", 1)
            return h[:8], v
        return stem[:8], "orig"
    fidx = {key(r): r for r in fr}
    bidx = {key(r): r for r in br}
    hashes = sorted({k[0] for k in fidx if k[1] != "orig"})
    f, fb = font(26), font(20)
    W = 640
    made = []
    for h in hashes:
        sheet = Image.new("RGB", (len(VERSIONS) * W, W + 372 + 24 + (W if ROW3 else 0) + 2 * 70 + 90), (30, 30, 34))
        dr = ImageDraw.Draw(sheet)
        dr.text((16, 12), "card trial %s: original 1.5M vs AN-14 versions (same camera and light)" % h, fill=(255, 224, 120), font=f)
        for i, v in enumerate(VERSIONS):
            fr_row, br_row = fidx.get((h, v)), bidx.get((h, v))
            x = i * W
            if fr_row is None:
                dr.text((x + 8, 60), "%s: missing" % v, fill=(255, 120, 120), font=f)
                continue
            src = os.path.join(originals if v == "orig" else trial, fr_row["file"])
            mb = os.path.getsize(src) / 1048576.0 if os.path.exists(src) else float("nan")
            lab = "%s   %.1f MB   %s tris" % (LABEL[v], mb, format(int(fr_row["triangles"]), ","))
            y = 56
            t = Image.open(os.path.join(full, "%s_front.png" % fr_row["index"])).convert("RGB").resize((W, W), Image.LANCZOS)
            sheet.paste(t, (x, y)); y += W
            dr.text((x + 8, y + 2), lab, fill=(220, 220, 225), font=fb); y += 30
            if br_row is not None:
                b = Image.open(os.path.join(board, "%s_front.png" % br_row["index"])).convert("RGB")
                sheet.paste(b, (x + (W - b.width) // 2, y))
                y += b.height
            dr.text((x + 8, y + 2), "board size (about 300 px tall), 1:1 pixels", fill=(150, 200, 255), font=fb); y += 30
            if ROW3:
                t3 = Image.open(os.path.join(full, "%s_34.png" % fr_row["index"])).convert("RGB").resize((W, W), Image.LANCZOS)
                sheet.paste(t3, (x, y))
        p = os.path.join(out, "cardtrial_%s.png" % h)
        sheet.save(p)
        made.append(p)
    print("\n".join(made))
    print(len(made), "sheets")


if __name__ == "__main__":
    main(*sys.argv[1:6])
