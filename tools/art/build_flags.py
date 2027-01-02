"""Draws the selectable flags from their public geometry. No image sources.

python tools/art/build_flags.py OUT_DIR [SHEET.png]
Flags whose official or common version needs a coat of arms are drawn in the civil version without it, or left out.
"""
import math
import os
import sys

from PIL import Image, ImageDraw

W, H, K = 192, 128, 4


def bands(colors, weights=None, vertical=False):
    image = Image.new("RGB", (W * K, H * K))
    d, weights = ImageDraw.Draw(image), weights or [1] * len(colors)
    at, full = 0, (W if vertical else H) * K / sum(weights)
    for c, w in zip(colors, weights):
        end = at + w * full
        d.rectangle((at, 0, end, H * K) if vertical else (0, at, W * K, end), fill=c)
        at = end
    return image, d


def star(d, x, y, r, color, turn=0):
    """Centre and radius as fractions of the flag height."""
    pts = []
    for i in range(10):
        a, q = math.radians(-90 + 36 * i + turn), r * (1 if i % 2 == 0 else .382)
        pts.append(((x + q * math.cos(a)) * H * K, (y + q * math.sin(a)) * H * K))
    d.polygon(pts, fill=color)


def box(d, x0, y0, x1, y1, color):
    d.rectangle((x0 * W * K, y0 * H * K, x1 * W * K, y1 * H * K), fill=color)


def triangle(d, color):
    d.polygon([(0, 0), (H * K * math.sqrt(3) / 2, H * K / 2), (0, H * K)], fill=color)


WHITE = "#FFFFFF"


def dominican():
    image, d = bands([WHITE])
    for x0, y0, x1, y1, c in ((0, 0, .434, .4, "#002D62"), (.566, 0, 1, .4, "#CE1126"), (0, .6, .434, 1, "#CE1126"), (.566, .6, 1, 1, "#002D62")):
        box(d, x0, y0, x1, y1, c)
    return image


def striped(stripe, wedge):
    image, d = bands([stripe, WHITE, stripe, WHITE, stripe])
    triangle(d, wedge)
    star(d, .289, .5, .17, WHITE)
    return image


def usa():
    image, d = bands(["#B22234" if i % 2 == 0 else WHITE for i in range(13)])
    wide, tall = .44, 7 / 13
    box(d, 0, 0, wide, tall, "#3C3B6E")
    for row in range(9):
        for col in range(6 if row % 2 == 0 else 5):
            star(d, (col * 2 + 1 + row % 2) / 12 * wide * 1.5, (row + 1) / 10 * tall, .026, WHITE)
    return image


def venezuela():
    image, d = bands(["#FFCC00", "#00247D", "#CF142B"])
    for i in range(8):
        a = math.radians(-160 + i * 20)
        star(d, .75 + .23 * math.cos(a), .62 + .23 * math.sin(a), .036, WHITE, math.degrees(a) + 90)
    return image


def panama():
    image, d = bands([WHITE])
    box(d, .5, 0, 1, .5, "#DA121A")
    box(d, 0, .5, .5, 1, "#072357")
    star(d, .375, .25, .13, "#072357")
    star(d, 1.125, .75, .13, "#DA121A")
    return image


def argentina():
    image, d = bands(["#74ACDF", WHITE, "#74ACDF"])
    for i in range(32):
        a = math.radians(i * 11.25)
        b, r = math.radians(4), .145 if i % 2 == 0 else .12
        d.polygon([((.75 + q * math.cos(t)) * H * K, (.5 + q * math.sin(t)) * H * K) for q, t in ((.05, a - b * 2), (r, a), (.05, a + b * 2))], fill="#F6B40E")
    d.ellipse([c * H * K for c in (.75 - .07, .5 - .07, .75 + .07, .5 + .07)], fill="#F6B40E", outline="#85340A", width=K)
    return image


def chile():
    image, d = bands([WHITE, "#D52B1E"])
    box(d, 0, 0, 1 / 3, .5, "#0039A6")
    star(d, .25, .25, .125, WHITE)
    return image


def honduras():
    image, d = bands(["#00BCE4", WHITE, "#00BCE4"])
    for x, y in ((.75, .5), (.57, .42), (.93, .42), (.57, .58), (.93, .58)):
        star(d, x, y, .05, "#00BCE4")
    return image


def japan():
    image, d = bands([WHITE])
    d.ellipse([c * H * K for c in (.45, .2, 1.05, .8)], fill="#BC002D")
    return image


def checkered():
    image, d = bands([WHITE])
    for i in range(6):
        for j in range(4):
            if (i + j) % 2 == 0:
                box(d, i / 6, j / 4, (i + 1) / 6, (j + 1) / 4, "#101216")
    return image


FLAGS = {
    "race": checkered, "do": dominican, "pr": lambda: striped("#EF3340", "#0050A0"), "cu": lambda: striped("#002A8F", "#CF142B"), "us": usa,
    "co": lambda: bands(["#FCD116", "#003893", "#CE1126"], [2, 1, 1])[0], "ve": venezuela, "pa": panama, "ar": argentina, "cl": chile,
    "pe": lambda: bands(["#D91023", WHITE, "#D91023"], vertical=True)[0], "cr": lambda: bands(["#002B7F", WHITE, "#CE1126", WHITE, "#002B7F"], [1, 1, 2, 1, 1])[0],
    "hn": honduras, "gt": lambda: bands(["#4997D0", WHITE, "#4997D0"], vertical=True)[0], "bo": lambda: bands(["#D52B1E", "#F9E300", "#007934"])[0],
    "ht": lambda: bands(["#00209F", "#D21034"])[0], "es": lambda: bands(["#AA151B", "#F1BF00", "#AA151B"], [1, 2, 1])[0],
    "it": lambda: bands(["#009246", WHITE, "#CE2B37"], vertical=True)[0], "fr": lambda: bands(["#002654", WHITE, "#CE1126"], vertical=True)[0],
    "de": lambda: bands(["#000000", "#DD0000", "#FFCE00"])[0], "jp": japan,
}

out = sys.argv[1]
os.makedirs(out, exist_ok=True)
sheet = Image.new("RGB", (7 * (W + 12), 3 * (H + 12)), "#808890")
for i, (name, draw) in enumerate(FLAGS.items()):
    image = draw().resize((W, H), Image.LANCZOS)
    image.save(os.path.join(out, name + ".png"), optimize=True)
    sheet.paste(image, (i % 7 * (W + 12) + 6, i // 7 * (H + 12) + 6))
if len(sys.argv) > 2:
    sheet.save(sys.argv[2])
