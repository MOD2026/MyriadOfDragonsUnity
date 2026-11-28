"""CR-310: a 50 percent blend of a capture over its mock, so offsets are visible.  python tools/make_blend.py <mock.png> <capture.png> <out.png>"""
import sys
from PIL import Image
m = Image.open(sys.argv[1]).convert('RGB').resize((1920, 1080)); c = Image.open(sys.argv[2]).convert('RGB').resize((1920, 1080))
Image.blend(m, c, 0.5).save(sys.argv[3]); print('wrote', sys.argv[3])
