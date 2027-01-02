"""Flat interface shapes: white, tinted in Unity. Drawn at twice their size; radius 12 for panels and 8 for buttons.

python tools/art/build_ui.py OUT_DIR
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

N, LINE = 64, 3


def inside(radius):
    """Distance in pixels from the edge of a rounded square, positive inside."""
    c = np.abs(np.arange(N) + .5 - N / 2)
    x, y = np.meshgrid(c, c)
    qx, qy = x - (N / 2 - radius), y - (N / 2 - radius)
    return radius - np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) - np.minimum(np.maximum(qx, qy), 0)


for name, radius, line in (("card", 24, 0), ("card_frame", 24, LINE), ("button", 16, 0), ("frame", 16, LINE)):
    d = inside(radius)
    alpha = np.clip(d + .5, 0, 1)
    if line:
        alpha *= np.clip(line + .5 - d, 0, 1)
    image = np.full((N, N, 4), 255, np.uint8)
    image[..., 3] = np.round(alpha * 255)
    Image.fromarray(image).save(os.path.join(sys.argv[1], name + ".png"), optimize=True)


# Icons: white line art on a 24-unit grid, drawn large and reduced.
def icon(name, draw):
    k = 32
    image = Image.new("L", (24 * k, 24 * k), 0)
    d = ImageDraw.Draw(image)

    def line(points, width=2.2, fill=255):
        points = [(x * k, y * k) for x, y in points]
        d.line(points, fill=fill, width=round(width * k), joint="curve")
        r = width * k / 2
        for x, y in points:
            d.ellipse((x - r, y - r, x + r, y + r), fill=fill)

    def disc(x, y, r, fill=255):
        d.ellipse(((x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k), fill=fill)

    def area(points, fill=255):
        d.polygon([(x * k, y * k) for x, y in points], fill=fill)

    draw(line, disc, area)
    alpha = image.resize((96, 96), Image.LANCZOS)
    result = Image.new("RGBA", (96, 96), (255, 255, 255, 0))
    result.putalpha(alpha)
    result.save(os.path.join(sys.argv[1], "icon_" + name + ".png"), optimize=True)


def wrench(line, disc, area):
    line([(5, 19), (14, 10)], 4)
    disc(16, 8, 5)
    area([(16, 8), (17.5, .5), (23.5, 6.5)], 0)
    disc(16.6, 7.4, 2, 0)
    disc(5.2, 18.8, .9, 0)


def drop(line, disc, area):
    disc(12, 15, 7)
    area([(12, 1.5), (18.2, 11.8), (5.8, 11.8)])
    disc(14.6, 16.4, 1.7, 0)


def mark(line, disc, area):
    """The cup trophy: brand mark on a column."""
    s, x0, y0 = 15 / 933, 4.5, 2
    for points in ([(47, 539), (345, 203), (545, 203), (597, 147), (249, 147), (334, 51), (702, 51), (750, 104), (625, 245), (575, 271), (421, 276), (196, 539)],
                   [(243, 537), (445, 309), (577, 302), (628, 276), (844, 60), (980, 58), (675, 363), (819, 534), (655, 534), (538, 401), (383, 537)]):
        area([(x0 + (x - 47) * s, y0 + (y - 51) * s) for x, y in points])
    area([(7.5, 11), (15.5, 11), (17, 19), (6, 19)])
    area([(4.5, 20), (18.5, 20), (18.5, 22.5), (4.5, 22.5)])


icon("wrench", wrench)
icon("drop", drop)
icon("trophy", mark)
