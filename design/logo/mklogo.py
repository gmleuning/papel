"""Build the PAPEL app icon: the painted P on a transparent background.

Usage:
  python mklogo.py <out-prefix>                 # reuse <out-prefix>-letter.png
  python mklogo.py <out-prefix> <cover-photo>   # re-cut the letter from the photo first

Writes <out>-letter.png, <out>-256.png, <out>.ico, <out>-backup.ico, <out>-sheet.png.
Copy <out>.ico to NAPS2.Lib/Icons/favicon.ico; <out>-backup.ico is the spare copy.
"""
import shutil
import sys
from PIL import Image, ImageFilter

out = sys.argv[1]


def cut_letter(src):
    import numpy as np
    import scipy.ndimage as nd
    im = Image.open(src).convert('RGB').crop((900, 700, 1150, 1400))
    # Paper colour from the corners, then "ink-ness" = distance from it
    paper = tuple(sorted([im.getpixel((5, 5)), im.getpixel((5, 690)), im.getpixel((240, 690))])[1])
    px = im.load(); w, h = im.size
    mask = Image.new('L', im.size)
    mp = mask.load()
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            d = ((r - paper[0]) ** 2 + (g - paper[1]) ** 2 + (b - paper[2]) ** 2) ** 0.5
            mp[x, y] = max(0, min(255, int((d - 28) * 255 / 70)))
    mask = mask.filter(ImageFilter.MedianFilter(3))
    a = np.array(mask)
    lab, n = nd.label(nd.binary_dilation(a > 60, iterations=3))
    sizes_ = nd.sum(np.ones_like(a), lab, range(1, n + 1))
    keep = lab == (1 + int(np.argmax(sizes_)))
    mask = Image.fromarray((a * keep).astype('uint8'))
    bbox = mask.point(lambda v: 255 if v > 90 else 0).getbbox()
    letter = Image.new('RGBA', im.size); letter.paste(im, (0, 0), mask)
    letter.putalpha(mask)
    letter = letter.crop(bbox)
    letter.save(out + '-letter.png')
    return letter


letter = cut_letter(sys.argv[2]) if len(sys.argv) > 2 else Image.open(out + '-letter.png').convert('RGBA')


def tile(n):
    # No box, no outline: just the letter, centred on transparency
    big = n * 8
    t = Image.new('RGBA', (big, big), (0, 0, 0, 0))
    lw, lh = letter.size
    sh = int(big * 0.96); sw = int(lw * sh / lh)
    l = letter.resize((sw, sh), Image.Resampling.LANCZOS)
    if n < 48:
        # Thicken a little so the brush stroke survives at small sizes
        a = l.getchannel('A').filter(ImageFilter.MaxFilter(7 if n < 32 else 5))
        l.putalpha(a)
    t.alpha_composite(l, ((big - sw) // 2, (big - sh) // 2))
    return t.resize((n, n), Image.Resampling.LANCZOS)


sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
tiles = [tile(n) for n in sizes]
tiles[-1].save(out + '-256.png')
tiles[-1].save(out + '.ico', sizes=[(n, n) for n in sizes], append_images=tiles[:-1])
shutil.copyfile(out + '.ico', out + '-backup.ico')
# Preview on light and dark so both read
sheet = Image.new('RGBA', (sum(sizes) + 10 * len(sizes), 532), (240, 240, 240, 255))
sheet.paste((32, 32, 32, 255), (0, 266, sheet.width, 532))
x = 5
for n, t in zip(sizes, tiles):
    sheet.alpha_composite(t, (x, 5)); sheet.alpha_composite(t, (x, 271)); x += n + 10
sheet.save(out + '-sheet.png')
