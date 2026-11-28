"""CR-617: fits the 18 painted glow rings of the 1920x1080 Plate_Final.png (no source rescale) and prints their ellipse centres in PNG pixels,
then the same centres after the board transform the draw uses (scale k about (960, 540)).

    python -I tools/measure_plate_final.py <plate.png> [--k 0.84] [--json out.json] [--debug out.png]
"""
import json
import sys

import cv2
import numpy as np
from scipy import ndimage

path = sys.argv[1]
k = float(sys.argv[sys.argv.index('--k') + 1]) if '--k' in sys.argv else 0.84
img = cv2.imread(path, cv2.IMREAD_COLOR)
h, w = img.shape[:2]
assert (w, h) == (1920, 1080), (w, h)
b, g, r = [img[:, :, i].astype(np.int32) for i in (0, 1, 2)]
band = np.zeros((h, w), bool)
band[350:780, :] = True
blue = band & (b > 150) & (b > r + 70) & (b > g + 40)
red = band & (r > 150) & (r > b + 80) & (r > g + 60)


GB = [(245, 430), (486, 429), (728, 429), (185, 545), (446, 544), (709, 544), (120, 685), (407, 679), (691, 680)]
GR = [(1192, 430), (1432, 430), (1672, 430), (1213, 545), (1473, 545), (1737, 545), (1230, 680), (1516, 680), (1800, 680)]


def fit(mask, gx, gy, row):
    """Ellipse (cx, cy, w, h, n) of the glow rim inside a window around a visual guess; the rim is a closed ellipse so fitEllipse on its pixels is exact."""
    wx, wy = (112, 118, 125)[row], (58, 64, 72)[row]
    x0, x1, y0, y1 = max(0, gx - wx), min(w, gx + wx), max(0, gy - wy), min(h, gy + wy)
    win = mask[y0:y1, x0:x1].astype(np.uint8)
    lab, n = ndimage.label(cv2.dilate(win, np.ones((5, 5), np.uint8)))
    assert n > 0, (gx, gy)
    sizes = ndimage.sum(win, lab, range(1, n + 1))
    keep = 1 + int(np.argmax(sizes))
    ys, xs = np.nonzero((lab == keep) & (win > 0))
    pts = np.column_stack([xs + x0, ys + y0]).astype(np.float32)
    assert len(pts) > 200, (gx, gy, len(pts))
    (cx, cy), (a, bb), ang = cv2.fitEllipse(pts)
    return (cx, cy, max(a, bb), min(a, bb), len(pts))


def arrange(mask, guesses):
    return [fit(mask, gx, gy, i // 3) for i, (gx, gy) in enumerate(guesses)]


B = arrange(blue, GB)
R = arrange(red, GR)


def tf(v, s):
    return 960.0 + (v - 960.0) * s if s else v


res = {"k": k, "png": {"blue": [[round(t[0], 1), round(t[1], 1)] for t in B], "red": [[round(t[0], 1), round(t[1], 1)] for t in R]},
       "board": {"blue": [{"x": int(round(tf(t[0], k))), "y": int(round(540.0 + (t[1] - 540.0) * k))} for t in B], "red": [{"x": int(round(tf(t[0], k))), "y": int(round(540.0 + (t[1] - 540.0) * k))} for t in R]},
       "ringsPng": [{"x": int(round(float(np.median([t[2] for t in (B + R)[i * 3:i * 3 + 3] + (B + R)[9 + i * 3:9 + i * 3 + 3]])))),
                     "y": int(round(float(np.median([t[3] for t in (B + R)[i * 3:i * 3 + 3] + (B + R)[9 + i * 3:9 + i * 3 + 3]]))))} for i in range(3)]}
print(json.dumps(res))
if '--json' in sys.argv:
    json.dump(res, open(sys.argv[sys.argv.index('--json') + 1], 'w'))
if '--debug' in sys.argv:
    for t in B + R:
        cv2.ellipse(img, (int(t[0]), int(t[1])), (int(t[2] / 2), int(t[3] / 2)), 0, 0, 360, (0, 255, 0), 2)
        cv2.circle(img, (int(t[0]), int(t[1])), 5, (0, 255, 255), -1)
    cv2.imwrite(sys.argv[sys.argv.index('--debug') + 1], img)
