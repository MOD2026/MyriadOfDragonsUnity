"""CR-536: measures the 9 + 9 glowing rings of the clean battle plate and prints the slot data for Config/battle_plate_slots.json.

    python tools/measure_battle_plate.py <plate.png> [--write-debug out.png]

The plate (1672x941 source) is shown at 1920x1080 (cover), so every value is scaled by 1920/src_w and 1080/src_h. A ring is a connected blob of the glow colour (blue on the
left, red on the right); the filled blob gives the ring centre (centroid of its bounding ellipse) and its width and height. Rings are sorted into rows (top to bottom) and,
inside a row, left to right; the JSON lists blue 9 (rows top to bottom, columns left to right) and red 9 the same way, as battle_plate_slots.json does.
"""
import json
import sys

import cv2
import numpy as np
from scipy import ndimage

path = sys.argv[1]
img = cv2.imread(path, cv2.IMREAD_COLOR)
if img is None:
    sys.exit('cannot read ' + path)
h, w = img.shape[:2]
sx, sy = 1920.0 / w, 1080.0 / h
b, g, r = [img[:, :, i].astype(np.int32) for i in (0, 1, 2)]

# the floor with the rings lies between the back wall (y ~ 300) and the front edge (y ~ 660) of the 941 px plate
band = np.zeros((h, w), bool)
band[int(h * 0.33):int(h * 0.72), :] = True
blue = band & (b > 110) & (b > r + 50) & (b > g + 25)
red = band & (r > 110) & (r > b + 60) & (r > g + 45)


# approximate ring centres read off the plate (source px), used only to cut a window around each ring; the measured values come from an ellipse fitted to the glow pixels inside it
GUESS_BLUE = [(212, 375), (422, 375), (632, 375), (160, 477), (388, 478), (618, 478), (105, 597), (352, 598), (600, 598)]
GUESS_RED = [(1050, 375), (1262, 375), (1473, 375), (1055, 478), (1288, 478), (1523, 478), (1073, 597), (1320, 597), (1572, 597)]


def fit(mask, gx, gy, row):
    """Ellipse (cx, cy, width, height) of the glow inside a window around the guess; the rim is a closed ellipse so fitEllipse on all its pixels is exact even when the plate edge clips it."""
    wx, wy = (106, 108, 112)[row], (50, 58, 70)[row]      # tighter than the ring spacing so a neighbouring glow (the dragon pedestals, the outer ring of the edge columns) cannot join the blob
    x0, x1, y0, y1 = max(0, gx - wx), min(w, gx + wx), max(0, gy - wy), min(h, gy + wy)
    win = mask[y0:y1, x0:x1].astype(np.uint8)
    lab, n = ndimage.label(cv2.dilate(win, np.ones((5, 5), np.uint8)))
    if n == 0:
        return None
    sizes = ndimage.sum(win, lab, range(1, n + 1))
    keep = 1 + int(np.argmax(sizes))
    ys, xs = np.nonzero((lab == keep) & (win > 0))
    pts = np.column_stack([xs + x0, ys + y0]).astype(np.float32)
    if len(pts) < 50:
        return None
    (cx, cy), (a, b), ang = cv2.fitEllipse(pts)
    return (cx, cy, max(a, b), min(a, b))


def rings(mask, guesses):
    out = []
    for k, (gx, gy) in enumerate(guesses):
        e = fit(mask, gx, gy, k // 3)
        if e is None:
            print('WARNING: no ring near', gx, gy, file=sys.stderr)
            e = (gx, gy, 200.0, 100.0)
        out.append(e)
    return out


B = rings(blue, GUESS_BLUE)
R = rings(red, GUESS_RED)


def by_rows(items):
    return [items[0:3], items[3:6], items[6:9]]


Brows, Rrows = by_rows(B), by_rows(R)
# a ring that touches a pedestal glow (blue top-left) can still pull its fit upward: the rows of a board stand level within a few pixels, so snap such a centre to its row median
for row in range(3):
    med = float(np.median([t[1] for t in Brows[row] + Rrows[row]]))
    for rows in (Brows, Rrows):
        for k, t in enumerate(rows[row]):
            if abs(t[1] - med) > 10:
                rows[row][k] = (t[0], med, t[2], min(t[3], float(np.median([u[3] for u in Brows[row] + Rrows[row]]))))
pt = lambda t: {"x": int(round(t[0] * sx)), "y": int(round(t[1] * sy))}
rings_wh = []
for row in range(3):
    ws = [t[2] for t in Brows[row] + Rrows[row]]
    hs = [t[3] for t in Brows[row] + Rrows[row]]
    rings_wh.append({"x": int(round(float(np.median(ws)) * sx)), "y": int(round(float(np.median(hs)) * sy))})
front = rings_wh[2]["x"]
res = {
    "blue": [pt(t) for row in Brows for t in row],
    "red": [pt(t) for row in Rrows for t in row],
    "rings": rings_wh,
    "figureScale": [round(r["x"] / float(front), 3) for r in rings_wh],
}
print(json.dumps(res, indent=1))

if '--write-debug' in sys.argv:
    dbg = cv2.resize(img, (1920, 1080))
    for t in B + R:
        cv2.ellipse(dbg, (int(t[0] * sx), int(t[1] * sy)), (int(t[2] * sx / 2), int(t[3] * sy / 2)), 0, 0, 360, (0, 255, 0), 2)
        cv2.circle(dbg, (int(t[0] * sx), int(t[1] * sy)), 4, (0, 255, 255), -1)
    cv2.imwrite(sys.argv[sys.argv.index('--write-debug') + 1], dbg)
