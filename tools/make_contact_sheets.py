"""CR-429: lay the contact-sheet tiles (ShowcaseContactSheet output) out as labelled sheets, 20 per sheet (5 x 4), one set for the front view and one for the 3/4 view.
usage: python tools/make_contact_sheets.py <tiles_dir>   -> <tiles_dir>/sheet_front_01.png ... sheet_34_01.png ..."""
import csv
import os
import sys
from PIL import Image, ImageDraw, ImageFont

CELL, COLS, ROWS, LABEL = 384, 5, 4, 44


def font(size):
    for f in ("arial.ttf", "C:/Windows/Fonts/arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


def main(d):
    rows = list(csv.DictReader(open(os.path.join(d, "manifest.tsv"), encoding="utf-8"), delimiter="\t"))
    f = font(20)
    made = []
    for view in ("front", "34"):
        for s in range(0, len(rows), COLS * ROWS):
            chunk = rows[s:s + COLS * ROWS]
            sheet = Image.new("RGB", (COLS * CELL, ROWS * (CELL + LABEL)), (30, 30, 34))
            dr = ImageDraw.Draw(sheet)
            for i, r in enumerate(chunk):
                x, y = (i % COLS) * CELL, (i // COLS) * (CELL + LABEL)
                p = os.path.join(d, "%s_%s.png" % (r["index"], view))
                if os.path.exists(p):
                    sheet.paste(Image.open(p).convert("RGB"), (x, y))
                dr.text((x + 8, y + CELL + 4), "%s   #%s" % (r["hash8"], r["index"]), fill=(255, 224, 120), font=f)
                dr.text((x + 8, y + CELL + 24), "%s tris" % format(int(r["triangles"]), ","), fill=(220, 220, 225), font=f)
            out = os.path.join(d, "sheet_%s_%02d.png" % (view, s // (COLS * ROWS) + 1))
            sheet.save(out)
            made.append(out)
    print("\n".join(made))
    print(len(rows), "models,", len(made), "sheets")


if __name__ == "__main__":
    main(sys.argv[1])
