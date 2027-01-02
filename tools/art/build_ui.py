"""Flat interface shapes: white, tinted in Unity. Drawn at twice their size; radius 12 for panels and 8 for buttons.

python tools/art/build_ui.py OUT_DIR
"""
import os
import sys

import numpy as np
from PIL import Image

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
