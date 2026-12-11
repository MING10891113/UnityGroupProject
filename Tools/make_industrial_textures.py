#!/usr/bin/env python3
"""
Textures for the industrial decoration (run from the repository root; needs Pillow):
  booth_trim_industrial.png : the Leartes booth/table trim sheet recoloured
                              (red wood -> natural oak, grey metal -> black steel, cream seats -> black leather)
  black_marble.png          : black marble with white veins for the bar counter
Output: Assets/_Team12/Textures/Decor/
"""
import math, os, random
from PIL import Image, ImageChops, ImageFilter, ImageOps

SRC = "Assets/LeartesStudios/CoffeeShopInterior/HDRP/Art/Textures/T_BoothChairsTables_Trim_B.TGA"
OUT = os.path.join("Assets", "_Team12", "Textures", "Decor")


def colorize_band(band, dark, light):
    """Keep the band's texture detail (luminance) but recolour it between two colours."""
    lum = ImageOps.autocontrast(band.convert("L"), cutoff=1)
    return ImageOps.colorize(lum, dark, light)


def booth_trim():
    src = Image.open(SRC).convert("RGB")
    w, h = src.size
    # Find the horizontal bands by the average colour of each row.
    rows = [src.crop((0, y, w, y + 1)).resize((1, 1)).getpixel((0, 0)) for y in range(h)]
    def kind(c):
        r, g, b = c
        if r > g + 40: return "wood"
        if max(c) < 70: return "black"
        if r > 170 and g > 170: return "cream"
        return "metal"
    out = Image.new("RGB", (w, h))
    y = 0
    while y < h:
        k = kind(rows[y]); y2 = y
        while y2 < h and kind(rows[y2]) == k: y2 += 1
        band = src.crop((0, y, w, y2))
        if k == "wood":   band = colorize_band(band, (92, 58, 32), (214, 160, 102))   # natural oak
        if k == "metal":  band = colorize_band(band, (14, 14, 15), (58, 58, 62))      # black steel
        if k == "cream":  band = colorize_band(band, (16, 13, 12), (66, 56, 50))      # black leather
        out.paste(band, (0, y))
        y = y2
    out.resize((1024, 1024), Image.LANCZOS).save(os.path.join(OUT, "booth_trim_industrial.png"), optimize=True)


def black_marble(size=1024, seed=7):
    rnd = random.Random(seed)
    # Soft cloudy base.
    base = Image.effect_noise((size // 8, size // 8), 40).resize((size, size), Image.BICUBIC).filter(ImageFilter.GaussianBlur(18))
    base = ImageOps.colorize(ImageOps.autocontrast(base), (10, 10, 12), (38, 37, 40))
    veins = Image.new("L", (size, size), 0)
    from PIL import ImageDraw
    d = ImageDraw.Draw(veins)
    for _ in range(14):
        x, y = rnd.uniform(-100, size), rnd.uniform(0, size)
        ang = rnd.uniform(-0.6, 0.6)
        width = rnd.choice([1, 1, 2, 2, 3, 5])
        bright = rnd.randint(120, 255)
        pts = []
        for _ in range(140):
            ang += rnd.uniform(-0.25, 0.25)
            x += math.cos(ang) * 10; y += math.sin(ang) * 10
            pts.append((x % size, y % size) if 0 <= x < size * 1.2 else (x, y))
        for a, b in zip(pts, pts[1:]):
            if abs(a[0] - b[0]) < 50 and abs(a[1] - b[1]) < 50:
                d.line([a, b], fill=bright, width=width)
                if rnd.random() < 0.03:   # small branch
                    bx, by = b
                    d.line([b, (bx + rnd.uniform(-40, 40), by + rnd.uniform(-40, 40))], fill=bright // 2, width=1)
    veins = veins.filter(ImageFilter.GaussianBlur(1.2))
    glow = veins.filter(ImageFilter.GaussianBlur(6))
    white = Image.new("RGB", (size, size), (225, 225, 228))
    out = Image.composite(white, base, veins)
    out = ImageChops.add(out, ImageOps.colorize(glow, (0, 0, 0), (40, 40, 44)))
    out.save(os.path.join(OUT, "black_marble.png"), optimize=True)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    booth_trim()
    black_marble()
    print("written to", OUT)
