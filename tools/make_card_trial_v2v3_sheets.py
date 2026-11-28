"""CR-438: per figure, the original, then the v2 and v3 renders of each version side by side (4k/512: v2 | v3, 8k/1024: v2 | v3), same camera and light.
Row 1: full-size front render (1024 px tiles shown at 640). Row 2: the same at battle-board size (372 px tiles, figure about 300 px tall, 1:1 pixels).
usage: python tools/make_card_trial_v2v3_sheets.py <v2_dir> <v3_dir> <out_dir> <v2_glb_dir> <v3_glb_dir> <originals_glb_dir>   (v2_dir / v3_dir hold full/ and board/ with their manifest.tsv)"""
import csv
import os
import sys
from PIL import Image, ImageDraw, ImageFont

COLS = [("orig", None, "original 1.5M"), ("4k_512", "v2", "v2  4k / 512"), ("4k_512", "v3", "v3  4k / 512"), ("8k_1024", "v2", "v2  8k / 1024"), ("8k_1024", "v3", "v3  8k / 1024")]


def font(size):
    for f in ("arial.ttf", "C:/Windows/Fonts/arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


def read(d, sub):
    rows = list(csv.DictReader(open(os.path.join(d, sub, "manifest.tsv"), encoding="utf-8"), delimiter="\t"))
    out = {}
    for r in rows:
        stem = os.path.splitext(r["file"])[0]
        if stem.endswith("_raw"):
            continue
        out[(stem[:8], stem[9:] if "_" in stem else "orig")] = r
    return out


def main(v2, v3, out, glb2, glb3, orig):
    os.makedirs(out, exist_ok=True)
    data = {"v2": (read(v2, "full"), read(v2, "board"), v2, glb2), "v3": (read(v3, "full"), read(v3, "board"), v3, glb3)}
    hashes = sorted({k[0] for k in data["v3"][0] if k[1] != "orig"})
    f, fb = font(26), font(20)
    W = 640
    made = []
    for h in hashes:
        sheet = Image.new("RGB", (len(COLS) * W, 56 + W + 30 + 372 + 30 + 20), (30, 30, 34))
        dr = ImageDraw.Draw(sheet)
        dr.text((16, 12), "card trial %s: original vs v2 vs v3 (same camera and light; look for black specks)" % h, fill=(255, 224, 120), font=f)
        for i, (ver, gen, label) in enumerate(COLS):
            src_key = "v3" if gen is None else gen
            full_idx, board_idx, droot, groot = data[src_key]
            row = full_idx.get((h, ver)); brow = board_idx.get((h, ver))
            x = i * W
            if row is None:
                dr.text((x + 8, 60), "%s: missing" % label, fill=(255, 120, 120), font=f)
                continue
            path = os.path.join(orig if gen is None else groot, row["file"])
            mb = os.path.getsize(path) / 1048576.0 if os.path.exists(path) else float("nan")
            y = 56
            t = Image.open(os.path.join(droot, "full", "%s_front.png" % row["index"])).convert("RGB").resize((W, W), Image.LANCZOS)
            sheet.paste(t, (x, y)); y += W
            dr.text((x + 8, y + 2), "%s   %.1f MB   %s tris" % (label, mb, format(int(row["triangles"]), ",")), fill=(220, 220, 225), font=fb); y += 30
            if brow is not None:
                b = Image.open(os.path.join(droot, "board", "%s_front.png" % brow["index"])).convert("RGB")
                sheet.paste(b, (x + (W - b.width) // 2, y))
            y += 372
            dr.text((x + 8, y + 2), "board size, 1:1 pixels", fill=(150, 200, 255), font=fb)
        p = os.path.join(out, "v2v3_%s.png" % h)
        sheet.save(p)
        made.append(p)
    print("\n".join(made))
    print(len(made), "sheets")


if __name__ == "__main__":
    main(*sys.argv[1:7])
