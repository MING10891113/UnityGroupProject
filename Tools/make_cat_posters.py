#!/usr/bin/env python3
"""
Draws the minimalist cat posters hung in the restaurant (modern line/shape art).
Output: Assets/_Team12/Textures/Posters/cat_poster_<n>.png   (run from the repository root; needs Pillow)
"""
import math, os
from PIL import Image, ImageDraw, ImageFont

OUT = os.path.join("Assets", "_Team12", "Textures", "Posters")
W, H, S = 900, 1200, 2            # final size, supersampling factor
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf"
SANS = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"

INK = (28, 28, 30); GOLD = (196, 152, 78); CREAM = (240, 233, 220); SAND = (226, 210, 186)
TERRA = (192, 108, 78); SAGE = (150, 168, 146); BLUSH = (232, 200, 190); NAVY = (32, 44, 62); GREEN = (28, 64, 52)


def canvas(bg):
    im = Image.new("RGB", (W * S, H * S), bg)
    return im, ImageDraw.Draw(im)


def s(*v):  # scale coordinates to the supersampled canvas
    return [x * S for x in v]


def finish(im, n, label=None, color=INK):
    d = ImageDraw.Draw(im)
    if label:
        f = ImageFont.truetype(SANS, 26 * S)
        tw = d.textlength(label, font=f)
        d.text(((W * S - tw) / 2, (H - 90) * S), label, font=f, fill=color)
    im = im.resize((W, H), Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    im.save(os.path.join(OUT, f"cat_poster_{n}.png"), optimize=True)


def poster1():  # sitting cat seen from behind, under a gold moon
    im, d = canvas(SAND)
    d.ellipse(s(520, 170, 760, 410), fill=GOLD)
    d.ellipse(s(270, 560, 630, 1010), fill=INK)                 # body
    d.ellipse(s(330, 400, 570, 640), fill=INK)                  # head
    d.polygon(s(345, 470, 360, 330, 440, 420), fill=INK)        # ears
    d.polygon(s(555, 470, 540, 330, 460, 420), fill=INK)
    d.arc(s(560, 760, 820, 1060), 90, 300, fill=INK, width=34 * S)   # tail
    d.rectangle(s(200, 1000, 700, 1012), fill=INK)
    finish(im, 1, "NIGHT  WATCH")


def poster2():  # geometric cat face
    im, d = canvas(CREAM)
    d.polygon(s(230, 480, 270, 230, 420, 380), fill=TERRA)
    d.polygon(s(670, 480, 630, 230, 480, 380), fill=TERRA)
    d.ellipse(s(200, 330, 700, 830), fill=TERRA)
    for cx in (360, 540):                                       # almond eyes
        d.ellipse(s(cx - 55, 520, cx + 55, 590), fill=GOLD)
        d.ellipse(s(cx - 12, 520, cx + 12, 590), fill=INK)
    d.polygon(s(425, 640, 475, 640, 450, 672), fill=INK)        # nose
    for dy in (-20, 10, 40):                                    # whiskers
        d.line(s(400, 680, 170, 650 + dy), fill=INK, width=5 * S)
        d.line(s(500, 680, 730, 650 + dy), fill=INK, width=5 * S)
    finish(im, 2, "HELLO,  HUMAN")


def paw(d, cx, cy, r, color, rot=0.0):
    c, sn = math.cos(rot), math.sin(rot)
    def p(x, y):
        return cx + x * c - y * sn, cy + x * sn + y * c
    x, y = p(0, r * 0.35); d.ellipse(s(x - r * 0.62, y - r * 0.5, x + r * 0.62, y + r * 0.5), fill=color)
    for tx, ty in ((-0.62, -0.32), (-0.24, -0.72), (0.24, -0.72), (0.62, -0.32)):
        x, y = p(tx * r, ty * r); d.ellipse(s(x - r * 0.22, y - r * 0.27, x + r * 0.22, y + r * 0.27), fill=color)


def poster3():  # brass paw trail on deep green
    im, d = canvas(GREEN)
    for i in range(7):
        x = 300 + (i % 2) * 260 + i * 10
        y = 1040 - i * 140
        paw(d, x, y, 70, GOLD, rot=math.radians(-12 if i % 2 else 12))
    finish(im, 3, "THIS  WAY  TO  COFFEE", GOLD)


def poster4():  # sleeping cat, curled up (line art)
    im, d = canvas(BLUSH)
    w = 14 * S
    d.arc(s(200, 420, 700, 920), 150, 30 + 360, fill=INK, width=w)       # body curl
    d.arc(s(260, 560, 520, 820), 200, 340, fill=INK, width=w)             # head
    d.line(s(300, 640, 300, 560, 345, 600), fill=INK, width=w)            # ear
    d.line(s(470, 600, 495, 560, 505, 640), fill=INK, width=w)            # ear
    d.arc(s(330, 690, 380, 720), 10, 170, fill=INK, width=8 * S)          # closed eyes
    d.arc(s(410, 690, 460, 720), 10, 170, fill=INK, width=8 * S)
    d.arc(s(420, 760, 760, 960), 200, 330, fill=INK, width=w)             # tail
    for i, (x, y) in enumerate(((600, 330), (650, 270), (705, 215))):     # z z z
        f = ImageFont.truetype(FONT, (40 + i * 14) * S)
        d.text(s(x, y), "z", font=f, fill=GOLD)
    finish(im, 4, "DO  NOT  DISTURB")


def poster5():  # coffee cup with cat ears + steam
    im, d = canvas(NAVY)
    d.rounded_rectangle(s(250, 520, 600, 860), radius=60 * S, fill=CREAM)
    d.polygon(s(275, 540, 300, 440, 370, 525), fill=CREAM)
    d.polygon(s(575, 540, 550, 440, 480, 525), fill=CREAM)
    d.arc(s(560, 600, 700, 760), 270, 90, fill=CREAM, width=26 * S)       # handle
    for cx in (365, 485):
        d.arc(s(cx - 28, 640, cx + 28, 680), 200, 340, fill=NAVY, width=9 * S)
    d.ellipse(s(200, 860, 650, 900), fill=GOLD)                           # saucer
    for x in (350, 425, 500):                                             # steam
        d.arc(s(x - 30, 300, x + 30, 400), 90, 270, fill=GOLD, width=8 * S)
        d.arc(s(x - 30, 380, x + 30, 480), 270, 90, fill=GOLD, width=8 * S)
    f = ImageFont.truetype(FONT, 64 * S)
    tw = d.textlength("MEOW CAFÉ", font=f)
    d.text(((W * S - tw) / 2, 150 * S), "MEOW CAFÉ", font=f, fill=GOLD)
    finish(im, 5, "EST.  2026", CREAM)


def poster6():  # abstract tabby: stacked arcs with ears
    im, d = canvas(CREAM)
    colors = [SAGE, TERRA, GOLD, INK, SAND, SAGE]
    for i, col in enumerate(colors):
        r = 300 - i * 45
        d.pieslice(s(450 - r, 700 - r, 450 + r, 700 + r), 180, 360, fill=col)
    d.polygon(s(170, 700, 200, 470, 330, 600), fill=INK)
    d.polygon(s(730, 700, 700, 470, 570, 600), fill=INK)
    d.rectangle(s(140, 700, 760, 712), fill=INK)
    finish(im, 6, "TABBY  NO. 6")


if __name__ == "__main__":
    for fn in (poster1, poster2, poster3, poster4, poster5, poster6):
        fn()
    print("posters written to", OUT)
