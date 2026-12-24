"""Fabrique assets/lest-katana.ico à partir de Lest-Katana.png (Orion).
64 px et plus : images de l'ICO d'Orion, telles quelles. 40 et 48 px : même dessin, cadrage resserré.
16 à 32 px : même composition redessinée au pixel, l'original y devient illisible."""
import io, os, struct, sys
from PIL import Image, ImageDraw
here = os.path.dirname(os.path.abspath(__file__))
src = Image.open(here + "/orion/Lest-Katana.png").convert("RGBA")
orig = Image.open(here + "/orion/Lest-Katana.ico")
BG, TEAL, EDGE, IVORY, GOLD, ORANGE = "#07272D", "#1F7F75", "#35A698", "#FBF0D9", "#FFB52E", "#FF7A2B"

def small(n):
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, n - 1, n - 1), max(2, n // 8), fill=BG)
    k = n / 16; r = lambda v: int(round(v * k))
    top, bot = r(6), r(11)
    d.rectangle((r(1), top, n - 1 - r(1), bot), fill=TEAL); d.line((r(1), top, n - 1 - r(1), top), fill=EDGE)
    for x in (2, 11): d.rectangle((r(x), r(7.6), r(x + 2.4), r(9.6)), fill=IVORY)
    for x in range(r(1), n - r(1), 2): d.line((x, bot + 1, x, bot + max(1, r(1))), fill=GOLD)
    a, g, b = (r(3), r(1)), (r(6), r(5)), (r(12.4), r(14))
    w = max(2, int(1.3 * k + .5))
    d.line((a, b), fill=BG, width=w + 2 + (n >= 24))           # la coupe : un vide de part et d'autre de la lame
    d.line((g, b), fill=IVORY, width=w); d.line((a, g), fill=ORANGE, width=w)
    d.line((g[0] - r(1.6), g[1] + r(1), g[0] + r(1.8), g[1] - r(1.2)), fill=IVORY, width=max(1, r(1)))
    return im

def tight(n):
    x0, y0, side = 66, 100, 380
    c = src.crop((x0, y0, x0 + side, y0 + side)).resize((n * 4, n * 4), Image.LANCZOS).resize((n, n), Image.BOX)
    m = Image.new("L", (n * 8, n * 8), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, n * 8 - 1, n * 8 - 1), n, fill=255)
    c.putalpha(m.resize((n, n), Image.LANCZOS)); return c

imgs = [(n, small(n)) for n in (16, 20, 24, 28, 32)] + [(n, tight(n)) for n in (40, 48)] + [(n, orig.ico.getimage((n, n)).convert("RGBA")) for n in (64, 128, 256)]
data = []
for _, im in imgs:
    o = io.BytesIO(); im.save(o, "PNG", optimize=True); data.append(o.getvalue())
out = struct.pack("<HHH", 0, 1, len(imgs)); off = 6 + 16 * len(imgs)
for (n, _), b in zip(imgs, data): out += struct.pack("<BBBBHHII", n % 256, n % 256, 0, 0, 1, 32, len(b), off); off += len(b)
open(here + "/lest-katana.ico", "wb").write(out + b"".join(data))
if len(sys.argv) > 1:
    s = Image.new("RGB", (1010, 330), "#888"); x = 8
    for n, im in imgs[:7]:
        z = 128 // n if n < 40 else 2
        for bg, y in (("#1c1c1c", 8), ("#f3f3f3", 150)):
            t = Image.new("RGB", (n, n), bg); t.paste(im, (0, 0), im); s.paste(t.resize((n * z, n * z), 0), (x, y)); s.paste(t, (x, y + 0) if False else (x, 285 if bg[1] == "1" else 285)) if bg[1] == "1" else None
        x += n * z + 14
    s.save(sys.argv[1])
