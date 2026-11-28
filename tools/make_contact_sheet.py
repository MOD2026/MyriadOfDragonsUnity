"""Create labelled PNG contact sheets, 12 images per sheet."""
from pathlib import Path
import argparse, math
from PIL import Image, ImageDraw, ImageFont

def main():
    ap = argparse.ArgumentParser(); ap.add_argument('folder'); ap.add_argument('--out', default='contact_sheet'); args = ap.parse_args()
    files = sorted(Path(args.folder).glob('*.png'))
    out = Path(args.out); out.mkdir(parents=True, exist_ok=True)
    cols, rows, cell_w, cell_h, label_h = 3, 4, 640, 390, 28
    for page in range(math.ceil(len(files) / 12)):
        batch = files[page * 12:(page + 1) * 12]; sheet = Image.new('RGB', (cols * cell_w, rows * cell_h), '#202124'); draw = ImageDraw.Draw(sheet)
        for i, path in enumerate(batch):
            im = Image.open(path).convert('RGB'); im.thumbnail((cell_w - 16, cell_h - label_h - 16))
            x, y = (i % cols) * cell_w, (i // cols) * cell_h; sheet.paste(im, (x + (cell_w - im.width) // 2, y + label_h + 8)); draw.text((x + 8, y + 6), path.name, fill='white')
        sheet.save(out / f'contact_{page + 1:03d}.png')
    print(f'{len(files)} PNGs -> {max(1, math.ceil(len(files) / 12))} sheets')
if __name__ == '__main__': main()
