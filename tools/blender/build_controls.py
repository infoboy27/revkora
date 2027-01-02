"""Render the touch pedals and shift paddles and draw the menu shapes as transparent sprites.

blender --background --factory-startup --python-exit-code 1 --python build_controls.py -- OUT_DIR [--samples 96]
"""
import argparse
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from mathutils import Vector

import garage_materials as gm
import rvk_common as rvk
import rvk_scenery as kit
from rvk_scenery import box, material, prism, tube

p = argparse.ArgumentParser(prog="build_controls.py")
p.add_argument("output")
p.add_argument("--samples", type=int, default=96)
a = p.parse_args(rvk.script_args())
rvk.clear_scene()
out = os.path.abspath(a.output)
os.makedirs(out, exist_ok=True)

METAL, RUBBER, CARBON = material("metal", "#AEB6BD"), material("grip", "#15181C"), material("carbon", "#20262D")
GLYPH, ORANGE = material("glyph", "#FFFFFF", 1.0), material("orange", "#F97316")


def satin(name, base, metallic, rough, grain):
    """Brushed finish with a little wear; no scene positions involved."""
    n = gm.Nodes(bpy.data.materials["scenery_" + name])
    g = n.noise(9, 5, grain)
    low = [c * .72 for c in gm.linear(base)[:3]] + [1]
    n.finish(n.mix(n.ramp(g, .3, .7), low, gm.linear(base)), n.ramp(g, .3, .7, rough, rough + .14), metallic)


satin("metal", "#C9D0D6", .9, .28, (14, 1, .4))
satin("grip", "#1A1D21", 0, .55, (3, 3, 3))
satin("carbon", "#2A313A", .4, .32, (1, 1, 20))
satin("orange", "#F97316", .2, .30, (3, 3, 3))


def rounded(w, h, r, taper=0.0, steps=6):
    """Outline centred on the origin; `taper` narrows the foot."""
    pts = []
    for cx, cy, t0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for k in range(steps + 1):
            t = math.radians(t0 + 90 * k / steps)
            x, y = cx + r * math.cos(t), cy + r * math.sin(t)
            pts.append((x * (1 - taper * (.5 - y / h)), y))
    return pts


def pedal(w, h, ribs, taper):
    prism(rounded(w, h, .11, taper), -.10, -.02, CARBON)
    prism(rounded(w * .93, h * .955, .09, taper), -.02, .04, METAL)
    plate = .30                                             # clear strip at the foot for the label
    y0, y1 = -h / 2 + plate + .10, h / 2 - .12
    for k in range(ribs):
        y = y0 + (y1 - y0) * (k + .5) / ribs
        half = w * .5 * (1 - taper * (.5 - y / h)) - .13
        prism([(-half, y - .045), (half, y - .045), (half, y + .045), (-half, y + .045)], .04, .085, RUBBER)
        if k < ribs - 1:
            gap = (y1 - y0) / ribs / 2
            for x in (-half * .6, 0, half * .6):
                tube((x, y + gap, .041), "z", .034, .034, .002, CARBON, 16)
    half = w * .5 * (1 - taper * .9) - .10
    prism([(-half, -h / 2 + .07), (half, -h / 2 + .07), (half, -h / 2 + plate), (-half, -h / 2 + plate)], .035, .05, CARBON)
    for x in (-half + .0, half - .0):
        tube((x, h / 2 - .09, .042), "z", .026, .026, .008, CARBON, 6)


def paddle(w, h, plus):
    prism(rounded(w, h, .16), -.10, -.01, METAL)
    prism(rounded(w * .93, h * .91, .13), -.01, .03, CARBON)
    s = h * .24
    box(-s, s, -.045, .045, .03, .06, GLYPH, "k")
    if plus:
        box(-.045, .045, .045, s, .03, .06, GLYPH, "k")
        box(-.045, .045, -s, -.045, .03, .06, GLYPH, "k")
    for y in (-h * .36, h * .36):
        box(-w * .30, w * .30, y - .014, y + .014, .03, .038, ORANGE, "k")


scene = kit.setup_cycles(a.samples, None, (.7, .8, 1), .35)
scene.render.film_transparent = True
scene.cycles.use_denoising = True
scene.view_settings.view_transform = "Standard"
scene.render.image_settings.color_mode = "RGBA"
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
cam.data.type = "ORTHO"
cam.location, cam.rotation_euler = (0, -5, 0), (math.pi / 2, 0, 0)
scene.collection.objects.link(cam)
scene.camera = cam
for position, size, energy in (((-1.6, -3, 2.6), 1.6, 170), ((2.4, -2.5, .6), 1.0, 45)):
    lamp = bpy.data.objects.new("key", bpy.data.lights.new("key", "AREA"))
    lamp.data.size, lamp.data.energy, lamp.location = size, energy, position
    lamp.rotation_euler = (-Vector(position)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(lamp)


def shoot(name, draw, w, h, width):
    draw()
    o = kit.build_mesh(name)
    kit.clear_geometry()
    bevel = o.modifiers.new("edge", "BEVEL")
    bevel.width, bevel.segments, bevel.limit_method = .012, 2, "ANGLE"
    cam.data.ortho_scale = max(w, h) * 1.02
    scene.render.resolution_x, scene.render.resolution_y = width, int(round(width * h / w))
    scene.render.filepath = os.path.join(out, name + ".png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(o)


# Sizes follow the on-screen rects: 230 x 389, 230 x 216, 173 x 140 and 173 x 119 reference pixels.
shoot("pedal_gas", lambda: pedal(1.0, 1.69, 6, .10), 1.0, 1.69, 288)
shoot("pedal_brake", lambda: pedal(1.15, 1.08, 3, .04), 1.15, 1.08, 288)
shoot("paddle_up", lambda: paddle(1.15, .93, True), 1.15, .93, 224)
shoot("paddle_down", lambda: paddle(1.15, .79, False), 1.15, .79, 224)


def sprite(name, n, shade):
    """Flat shapes: `shade(distance inside the rounded edge, x, y)` returns grey and coverage."""
    c = np.arange(n) + .5
    x, y = np.meshgrid(c, c)
    grey, alpha = shade(x, y)
    image = bpy.data.images.new(name, n, n, alpha=True)
    image.pixels.foreach_set(np.dstack([grey, grey, grey, alpha]).astype(np.float32).ravel())
    image.filepath_raw, image.file_format = os.path.join(out, name + ".png"), "PNG"
    image.save()


def edge(x, y, n, r):
    qx, qy = np.maximum(np.abs(x - n / 2) - (n / 2 - r), 0), np.maximum(np.abs(y - n / 2) - (n / 2 - r), 0)
    return r - np.hypot(qx, qy)                             # pixels inside the outline


N, R = 96, 22
sprite("button", N, lambda x, y: (np.clip(.80 + .20 * y / N, 0, 1) * np.where(edge(x, y, N, R) < 2.5, .78, 1), np.clip(edge(x, y, N, R), 0, 1)))
sprite("card", N, lambda x, y: (np.ones_like(x), np.clip(edge(x, y, N, R), 0, 1)))
sprite("frame", N, lambda x, y: (np.ones_like(x), np.clip(edge(x, y, N, R), 0, 1) * np.clip(3 - edge(x, y, N, R), 0, 1)))


def lamp(x, y):
    d = np.hypot(x - 64, y - 64) / 60
    hot = np.exp(-((x - 52) ** 2 + (y - 80) ** 2) / 420)
    return np.clip(.62 + .30 * (1 - d) + .5 * hot, 0, 1) * np.where(d > .88, .45, 1), np.clip((1 - d) * 60, 0, 1)


sprite("lamp", 128, lamp)
rvk.finish({"sprites": sorted(os.listdir(out)), "errors": []})
