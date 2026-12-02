import sys
from PIL import Image, ImageChops, ImageFilter, ImageDraw
src, out = sys.argv[1], sys.argv[2]
im = Image.open(src).convert('RGB').crop((900, 700, 1150, 1400))
# Paper colour from the corner, then "ink-ness" = distance from it
paper = im.resize((1, 1), Image.Resampling.BOX).getpixel((0, 0))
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
import numpy as np, scipy.ndimage as nd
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

BOX = (0xFB, 0xF8, 0xF1, 255); INK = (0x1E, 0x1A, 0x16, 255)
def tile(n):
    big = n * 8
    t = Image.new('RGBA', (big, big), BOX)
    lw, lh = letter.size
    fill = 0.80 if n >= 32 else 0.92
    sh = int(big * fill); sw = int(lw * sh / lh)
    l = letter.resize((sw, sh), Image.Resampling.LANCZOS)
    if n < 48:
        # Thicken a little so the brush stroke survives at small sizes
        a = l.getchannel('A').filter(ImageFilter.MaxFilter(5 if n < 32 else 3))
        l.putalpha(a)
    t.alpha_composite(l, ((big - sw) // 2, (big - sh) // 2))
    if n >= 32:
        lwid = max(8, big // 96)
        ImageDraw.Draw(t).rectangle([0, 0, big - 1, big - 1], outline=INK, width=lwid)
    return t.resize((n, n), Image.Resampling.LANCZOS)
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
tiles = [tile(n) for n in sizes]
tiles[-1].save(out + '-256.png')
tiles[-1].save(out + '.ico', sizes=[(n, n) for n in sizes], append_images=tiles[:-1])
sheet = Image.new('RGBA', (sum(sizes) + 10 * len(sizes), 266), (200, 200, 200, 255))
x = 5
for n, t in zip(sizes, tiles):
    sheet.alpha_composite(t, (x, 5)); x += n + 10
sheet.save(out + '-sheet.png')
print(paper, bbox)
