"""Generate the original REVKORA workshop: three static meshes; surfaces and light are baked into one texture each for room, floor and props.

blender --background --factory-startup --python-exit-code 1 --python build_garage.py -- OUT.fbx [--textures DIR] [--size 2048] [--samples 256] [--preview PNG]
Coordinates below are Unity metres (y up, z towards the camera, so -x is screen right, where the menu sits);
each group is authored locally and moved by place(). emit() converts to Blender.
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
import car_textures as kt
import rvk_common as rvk
import rvk_scenery as kit
from rvk_scenery import box, lathe, material, panorama, place, prism, setup_cycles, sweep, tube, world

p = argparse.ArgumentParser(prog="build_garage.py")
p.add_argument("output")
p.add_argument("--textures", help="folder for the PNGs")
p.add_argument("--size", type=int, default=2048)
p.add_argument("--samples", type=int, default=128)
p.add_argument("--preview")
p.add_argument("--gpu", choices=["HIP", "CUDA", "OPTIX", "ONEAPI"], help="bake on the graphics card")
p.add_argument("--reflection-only", action="store_true", help="refresh just the car reflection")
p.add_argument("--report")
a = p.parse_args(rvk.script_args())
rvk.clear_scene()

FLOOR, WALL = -.10, -5.0


CONCRETE, JOINT = material("concrete", "#6B7178"), material("joint", "#3A3F45")
PANEL, WAINSCOT, CEIL = material("wall", "#4A545F"), material("wainscot", "#262D36"), material("ceiling", "#2A3038")
STEEL, DARK, RUBBER = material("steel", "#8C959D"), material("dark", "#1B2027"), material("rubber", "#17191C")
ORANGE, ICE, GREEN = material("orange", "#F97316"), material("ice", "#D6E4EF"), material("green", "#2EBB83")
WOOD, CARD = material("bench_top", "#7A5B3C"), material("crate", "#57606A")
PLATE, DOOR, CREAM = material("plate", "#8C959D"), material("door", "#8C959D"), material("cabinet", "#57606A")
for name, build, args in (("concrete", gm.concrete, ()), ("wainscot", gm.blocks, (("#2A323B", "#323B45", "#171B20"),)),
                          ("wall", gm.sheet, ("#55606B", "#2C3238")), ("door", gm.sheet, ("#8B9299", "#54585B", .25, 1)),
                          ("steel", gm.brushed, ("#A2A9AE",)), ("plate", gm.plate, ()), ("bench_top", gm.wood, ()),
                          ("dark", gm.painted, ("#20262D", "#6E757B")), ("orange", gm.painted, ("#F97316",)),
                          ("crate", gm.painted, ("#57606A",)), ("cabinet", gm.painted, ("#46525E", "#9AA1A6", .32)), ("ceiling", gm.sheet, ("#2A3038", "#1A1E23"))):
    build(bpy.data.materials["scenery_" + name], *args)
CHROME, IRON, BRASS = material("chrome", "#B8BEC4"), material("iron", "#4A4440"), material("brass", "#B08A4A")
gm.brushed(bpy.data.materials["scenery_chrome"], "#C4CACF")
gm.painted(bpy.data.materials["scenery_iron"], "#4B423B", "#7A6A5C", .7)
gm.brushed(bpy.data.materials["scenery_brass"], "#B98F4C")
LAMP, SIGN, SCREEN = material("lamp", "#FFF6E8", 14), material("sign", "#F97316", 3.5), material("screen", "#101820")
TORQUE = ((1000, 95), (2000, 125), (3000, 142), (4300, 152), (5000, 149), (5600, 145), (6200, 137.8), (6600, 122), (7000, 100))     # Kairo C1, as in Unity
TREAD = kt.tire(os.path.join(bpy.app.tempdir, "tread.png"))


def tire(x, y, z, axis="y", r=.30, w=.10):
    name = material(f"tire{len(kit.MATS)}", "#FFFFFF")
    gm.mounted_tire(bpy.data.materials["scenery_" + name], TREAD, world(x, y, z), {"x": "x", "y": "z", "z": "y"}[axis], r, w)
    lathe((x, y, z), axis, [(-.90 * w, .70 * r), (.90 * w, .70 * r), (w, .82 * r), (.95 * w, .93 * r), (.78 * w, r), (-.78 * w, r), (-.95 * w, .93 * r), (-w, .82 * r)], name, 26)


def dyno_screen(w=640, h=400):
    """Power and torque of the real Kairo curve."""
    img = np.full((h, w, 3), (.004, .007, .012))
    def put(text, x, y, size, color):
        m = kit.text_mask(text, size)
        mh, mw = m.shape
        x = int(x - mw if x > w * .6 else x)
        img[y:y + mh, x:x + mw] = img[y:y + mh, x:x + mw] * (1 - m[..., None]) + np.array(color) * m[..., None]
        return mw
    orange, ice, green = (1.0, .17, .01), (.55, .75, .95), (.03, .5, .22)
    gx0, gx1, gy0, gy1 = 30, w - 26, 34, 268
    for k in range(8):
        x = gx0 + (gx1 - gx0) * k // 7
        img[gy0:gy1, x:x + 2] = (.03, .05, .07)
    for k in range(6):
        y = gy0 + (gy1 - gy0) * k // 5
        img[y:y + 2, gx0:gx1] = (.03, .05, .07)
    rpm = np.linspace(1000, 7000, gx1 - gx0)
    torque = np.interp(rpm, *zip(*TORQUE))
    power = torque * rpm * 2 * math.pi / 60 / 745.7
    rows = np.arange(h)[:, None]
    for values, color in ((torque, ice), (power, orange)):
        y = gy0 + values / 170 * (gy1 - gy0)
        slope = np.hypot(1, np.gradient(y))
        line = np.clip(5 * slope - np.abs(rows - y), 0, 1)[..., None]
        glow = (np.clip((y - rows) / (gy1 - gy0), 0, 1) * (rows < y) * (rows > gy0))[..., None] * .10
        part = img[:, gx0:gx1]
        part += glow * np.array(color)
        part[:] = part * (1 - line) + np.array(color) * line
    img[:, :gx0 - 10] = img[:, gx1 + 10:] = (.004, .007, .012)
    put("KAIRO C1", 30, 352, 30, ice)
    put("DYNO OK", w - 26, 352, 24, green)
    put(f"{power.max():.0f} HP", 30, 288, 42, orange)
    put(f"{torque.max():.0f} Nm", w - 26, 288, 42, ice)
    return kt.save(os.path.join(bpy.app.tempdir, "dyno.png"), img)


def floor():
    box(-10.2, 12, FLOOR - .1, FLOOR, WALL, 9, CONCRETE, "bkrfl")
    for x in (-7.5, -4, 3.5, 7.5):
        box(x - .012, x + .012, FLOOR, FLOOR + .002, WALL, 9, JOINT, "bk")
    for z in (-2.75, 3.2):
        box(-10.2, 12, FLOOR, FLOOR + .002, z - .012, z + .012, JOINT, "bk")


def room():
    box(-10.2, 12, 1.05, 4.9, WALL - .2, WALL, PANEL, "bktrl")
    box(-10.2, 12, FLOOR, 1.05, WALL - .2, WALL + .03, WAINSCOT, "bk")
    box(-10.2, 12, 1.05, 1.10, WALL, WALL + .045, ORANGE, "k")
    for x in np.arange(-9.2, 12, 1.7):                      # wall panel joints
        box(x - .012, x + .012, 1.1, 4.9, WALL, WALL + .004, JOINT, "k")
    box(-10.4, -10.2, FLOOR, 4.9, WALL, 9, PANEL, "bkl")
    box(12, 12.2, FLOOR, 4.9, WALL, 9, PANEL, "bkr")
    box(-10.2, 12, 4.9, 5.0, WALL, 9, CEIL, "tk")
    for k in range(13):                                    # roller door on the left wall
        box(-10.2, -10.13, FLOOR + k * .25, FLOOR + k * .25 + .235, -3.2, .8, DOOR, "l")
    box(-10.2, -10.05, FLOOR, 3.25, -3.35, -3.2, ORANGE, "l")
    box(-10.2, -10.05, FLOOR, 3.25, .8, .95, ORANGE, "l")


def lamps():
    for z in (-3.7, .2, 4.0):                              # three long luminaires, matching the painted reflections
        box(-7.6, 3.2, 3.98, 4.06, z - .17, z + .17, DARK, "b")
        box(-7.55, 3.15, 3.955, 3.98, z - .13, z + .13, LAMP, "t")
        for x in (-6.5, -2, 2.4):
            box(x - .015, x + .015, 4.06, 4.9, z - .015, z + .015, DARK, "tb")


def turntable():
    tube((0, -.05, 0), "y", 2.5, 2.5, .0495, PLATE, 64)
    tube((0, -.045, 0), "y", 2.56, 2.56, .03, ORANGE, 64, 2.49)
    tube((0, -.0495, 0), "y", 2.2, 2.2, .0505, DARK, 64, 2.17)


def lift():
    for side, x in ((1, -8.5), (-1, -5.5)):
        z = -3.0
        box(x - .28, x + .28, FLOOR, FLOOR + .03, z - .35, z + .35, DARK, "b")
        box(x - .15, x + .15, FLOOR + .03, 3.35, z - .16, z + .16, CARD, "b")
        box(x + side * .15, x + side * .20, .1, 3.2, z - .07, z + .07, DARK, "b")
        box(x - .19, x + .19 + side * .02, 1.02, 1.55, z - .20, z + .20, ORANGE)
        for dz in (-.75, .75):                             # folded arms with rubber pads
            n = 6
            for k in range(n):
                t0, t1 = k / n, (k + 1) / n
                xa, za = x + side * (.15 + .85 * t0), z + dz * t0
                xb, zb = x + side * (.15 + .85 * t1), z + dz * t1
                box(min(xa, xb), max(xa, xb), 1.05, 1.13, min(za, zb) - .05, max(za, zb) + .05, ORANGE)
            tube((x + side * .98, 1.17, z + dz), "y", .08, .08, .04, RUBBER, 12)
    box(-8.5, -5.5, 3.35, 3.5, -3.1, -2.9, CARD)
    box(-5.72, -5.5, 1.75, 2.2, -2.84, -2.78, DARK)       # control box
    box(-5.68, -5.62, 2.04, 2.1, -2.78, -2.765, GREEN)
    box(-5.60, -5.54, 2.04, 2.1, -2.78, -2.765, ORANGE)


def dyno():
    x0, x1, z0, z1 = -7.3, -4.5, -.9, 1.5
    top = FLOOR + .22
    box(x0, x1, FLOOR, top, z0, -.15, DARK, "b")
    box(x0, x1, FLOOR, top, .75, z1, DARK, "b")
    box(x0, x1, FLOOR, FLOOR + .05, -.15, .75, JOINT, "b")
    box(-6.15, -5.65, FLOOR, top, -.15, .75, DARK, "b")
    for x in (-6.72, -5.08):
        for z in (.06, .54):
            tube((x, FLOOR + .13, z), "x", .17, .17, .52, STEEL, 20)
    for k in range(9):                                     # hazard edge towards the camera
        w = (x1 - x0) / 18
        box(x0 + 2 * k * w, x0 + (2 * k + 1) * w, top, top + .004, z1 - .12, z1, ORANGE, "b")
    box(-7.55, -7.42, FLOOR, 1.1, -1.12, -.98, CARD, "b")
    box(-8.06, -6.94, 1.07, 1.83, -1.12, -1.03, DARK)
    for rim in ((-8.06, -6.94, 1.07, 1.12), (-8.06, -6.94, 1.78, 1.83), (-8.06, -8.01, 1.07, 1.83), (-6.99, -6.94, 1.07, 1.83)):
        box(*rim, -1.03, -1.005, CARD, "k")
    box(-8.01, -6.99, 1.12, 1.78, -1.03, -1.022, SCREEN, "k")
    (x0, _, y0), (x1, _, y1) = world(-6.99, 1.12, 0), world(-8.01, 1.78, 0)
    gm.display(bpy.data.materials["scenery_screen"], dyno_screen(), (x0, y0), (x1, y1), 2.0)
    for k in range(4):                                     # console buttons below the screen
        tube((-7.84 + k * .11, 1.04, -1.02), "z", .022, .022, .02, (GREEN, ORANGE, STEEL, STEEL)[k], 10)


def bench():
    z0, z1 = WALL + .03, WALL + .78
    x0, x1 = -2.9, .9
    box(x0, x1, .80, .87, z0, z1 + .03, WOOD, "k")
    for k in range(3):
        xa = x0 + .05 + k * 1.27
        box(xa, xa + 1.16, FLOOR + .08, .80, z0, z1, DARK, "bkt")
        for d in range(4):
            box(xa + .04, xa + 1.12, FLOOR + .12 + d * .195, FLOOR + .29 + d * .195, z1, z1 + .015, CREAM if k != 1 else ORANGE, "k")
            box(xa + .40, xa + .76, FLOOR + .235 + d * .195, FLOOR + .255 + d * .195, z1 + .015, z1 + .04, STEEL, "k")
    prism([(-2.66, .87), (-2.04, .87), (-2.04, 1.06), (-2.16, 1.15), (-2.54, 1.15), (-2.66, 1.06)], z0 + .2, z0 + .52, ORANGE)     # toolbox
    sweep([(-2.50, 1.14, z0 + .36), (-2.48, 1.21, z0 + .36), (-2.22, 1.21, z0 + .36), (-2.20, 1.14, z0 + .36)], .013, DARK, 8)
    for x in (-2.52, -2.18):
        box(x - .025, x + .025, 1.0, 1.07, z0 + .52, z0 + .535, CHROME, "k")
    vice(-1.56, .87, z0 + .5)
    engine(-.62, .87, z0 + .40)
    tool_wall()


def vice(x, y, z):
    tube((x, y + .02, z), "y", .10, .10, .02, IRON, 16)
    prism([(x - .07, y + .04), (x + .07, y + .04), (x + .05, y + .11), (x + .09, y + .17), (x - .09, y + .17), (x - .05, y + .11)], z - .10, z + .06, IRON)
    box(x - .09, x + .09, y + .17, y + .22, z - .03, z + .0, CHROME)
    box(x - .09, x + .09, y + .17, y + .22, z + .05, z + .08, CHROME)
    box(x - .07, x + .07, y + .08, y + .17, z + .05, z + .13, IRON)
    tube((x, y + .12, z + .19), "z", .016, .016, .07, CHROME, 10)
    tube((x, y + .12, z + .25), "x", .009, .009, .12, CHROME, 8)


def engine(x, y, z):
    """Inline four on the bench: block, head, painted cover, intake runners, exhaust header and pulleys."""
    prism([(x - .30, y + .05), (x + .30, y + .05), (x + .33, y + .12), (x + .33, y + .27), (x - .33, y + .27), (x - .33, y + .12)], z - .15, z + .15, IRON)
    box(x - .24, x + .24, y, y + .06, z - .11, z + .11, DARK, "b")
    box(x - .33, x + .33, y + .27, y + .36, z - .14, z + .14, STEEL, "b")
    prism([(x - .31, y + .36), (x + .31, y + .36), (x + .31, y + .41), (x + .28, y + .45), (x - .28, y + .45), (x - .31, y + .41)], z - .10, z + .10, ORANGE)
    for k in range(4):
        cx = x - .225 + k * .15
        box(cx - .02, cx + .02, y + .45, y + .468, z - .05, z + .05, DARK, "b")                                  # coil packs
        sweep([(cx, y + .31, z + .13), (cx, y + .33, z + .22), (cx * .9 + x * .1, y + .25, z + .27), (cx * .8 + x * .2, y + .14, z + .26)], .026, CHROME, 8)
        tube((cx, y + .17, z + .155), "z", .03, .03, .01, STEEL, 10)
    sweep([(x - .22, y + .12, z + .26), (x, y + .11, z + .27), (x + .22, y + .12, z + .26), (x + .30, y + .06, z + .25)], .036, CHROME, 10)
    for dy, r, c in ((.12, .085, DARK), (.30, .055, STEEL), (.20, .035, STEEL)):
        tube((x + .35, y + dy + .02, z + (.06 if r == .035 else 0)), "x", r, r, .018, c, 18)


def wrench(x, top, h, z):
    """Combination wrench: open jaw above, ring below."""
    w = h * .030 + .006
    j = w * 2.9
    prism([(x - w, top - j * 1.6), (x - j, top - j * .9), (x - j * 1.05, top - j * .1), (x - j * .62, top + j * .5), (x - j * .48, top - j * .45), (x, top - j * .75),
           (x + j * .48, top - j * .45), (x + j * .62, top + j * .5), (x + j * 1.05, top - j * .1), (x + j, top - j * .9), (x + w, top - j * 1.6),
           (x + w * .8, top - h), (x - w * .8, top - h)], z + .045, z + .062, CHROME)
    tube((x, top - h - j * .55, z + .054), "z", j * .95, j * .95, .012, CHROME, 14, j * .55)


def gear(x, y, z, r, teeth, mat):
    pts = []
    for k in range(teeth):
        for f, q in ((0, .86), (.18, 1), (.45, 1), (.63, .86)):
            t = 2 * math.pi * (k + f) / teeth
            pts.append((x + r * q * math.cos(t), y + r * q * math.sin(t)))
    prism(pts, z + .045, z + .075, mat)
    tube((x, y, z + .08), "z", r * .42, r * .36, .012, IRON, 14, r * .2)


def tool_wall():
    px0, px1, py0, py1, z = -2.9, .9, 1.38, 2.48, WALL
    box(px0, px1, py0, py1, z, z + .04, CREAM, "k")
    box(px0, px1, py1, py1 + .035, z, z + .06, ORANGE, "k")
    for y in np.arange(py0 + .1, py1, .11):                              # peg holes
        for x in np.arange(px0 + .08, px1, .125):
            box(x - .007, x + .007, y - .007, y + .007, z + .04, z + .0405, RUBBER, "k")
    for k in range(7):
        wrench(-2.72 + k * .165, 2.36, .60 - k * .055, z)
    for k in range(5):                                                   # screwdrivers
        x, c = -1.47 + k * .115, (ORANGE, ICE)[k % 2]
        lathe((x, 2.28, z + .075), "y", [(-.10, .001), (-.10, .020), (-.07, .026), (.06, .028), (.10, .020), (.10, .001)], c, 10)
        tube((x, 2.03, z + .075), "y", .007, .007, .15, CHROME, 8)
    prism([(-.735, 1.62), (-.665, 1.62), (-.675, 1.85), (-.68, 2.30), (-.72, 2.30), (-.725, 1.85)], z + .05, z + .085, WOOD)               # claw hammer
    prism([(-.60, 2.27), (-.57, 2.27), (-.57, 2.37), (-.60, 2.37), (-.63, 2.345), (-.72, 2.355), (-.80, 2.33), (-.87, 2.25), (-.85, 2.245), (-.77, 2.295), (-.63, 2.29)], z + .045, z + .095, IRON)
    for x, c in ((-.44, ORANGE), (-.20, DARK)):                           # pliers
        for m in (-1, 1):
            prism([(x + m * .005, 2.20), (x + m * .035, 2.17), (x + m * .060, 2.02), (x + m * .050, 1.84), (x + m * .030, 1.84), (x + m * .034, 2.00), (x + m * .012, 2.13)], z + .05, z + .08, c)
            prism([(x + m * .004, 2.18), (x + m * .034, 2.20), (x + m * .030, 2.27), (x + m * .008, 2.36), (x + m * .002, 2.36)], z + .05, z + .078, CHROME)
        tube((x, 2.185, z + .075), "z", .016, .016, .012, IRON, 10)
    gear(.12, 2.18, z, .17, 22, STEEL)
    gear(.44, 2.24, z, .11, 15, BRASS)
    gear(.68, 2.15, z, .135, 18, STEEL)
    box(-1.55, -.95, 1.50, 1.53, z + .04, z + .09, DARK, "k")            # socket rail
    for k in range(7):
        r = .024 + k * .0035
        tube((-1.50 + k * .083, 1.53 + .035, z + .075), "y", r, r, .035, CHROME, 12, r * .6)
    sweep([(-.35, 1.56, z + .07), (-.05, 1.56, z + .07)], .013, CHROME, 8)                                            # ratchet
    tube((-.02, 1.56, z + .07), "z", .035, .035, .018, CHROME, 14)
    tube((-.43, 1.56, z + .07), "x", .02, .022, .09, DARK, 10)
    for k in range(3):                                                   # spray cans on a small ledge
        x = .36 + k * .13
        tube((x, 1.57, z + .10), "y", .042, .042, .095, (ORANGE, ICE, GREEN)[k], 14)
        tube((x, 1.69, z + .10), "y", .030, .022, .022, DARK, 12)
    box(.28, .74, 1.45, 1.475, z + .04, z + .16, STEEL, "k")


def shelf():
    x0, x1, z0, z1 = -5.05, -3.15, WALL + .05, WALL + .68
    for x in (x0, x1 - .05):
        for z in (z0, z1 - .05):
            box(x, x + .05, FLOOR, 2.5, z, z + .05, DARK, "b")
    for y in (.12, .90, 1.62, 2.36):
        box(x0, x1, y, y + .04, z0, z1, STEEL)
    for k in range(5):                                     # tires standing on the lower shelf
        tire(x0 + .24 + k * .35, .16 + .30, z0 + .33, "x", .30, .10)
    box(x0 + .10, x0 + .52, .94, 1.26, z0 + .08, z1 - .08, ORANGE, "b")
    box(x0 + .20, x0 + .42, 1.08, 1.16, z1 - .08, z1 - .075, ICE, "k")
    for k in range(2):
        coilover(x0 + .68 + k * .17, .94, z0 + .40)
    brake(x0 + 1.18, 1.15, z0 + .36)
    lathe((x0 + 1.63, 1.07, z0 + .36), "x", [(-.20, .001), (-.20, .06), (-.17, .115), (.17, .115), (.20, .06), (.20, .001)], CHROME, 18)               # muffler
    sweep([(x0 + 1.43, 1.07, z0 + .36), (x0 + 1.39, 1.08, z0 + .38), (x0 + 1.37, 1.14, z0 + .46)], .032, CHROME, 10)
    for k in range(2):
        turbo(x0 + .42 + k * .98, 1.66 + .20, z0 + .32)
    for k in range(2):                                     # alloy wheels lying on the top board
        x = x0 + .36 + k * .62
        tube((x, 2.47, z0 + .33), "y", .25, .25, .07, CHROME, 24, .21)
        tube((x, 2.50, z0 + .33), "y", .06, .05, .03, DARK, 12)
        for j in range(5):
            t = 2 * math.pi * j / 5
            sweep([(x + .04 * math.cos(t), 2.50, z0 + .33 + .04 * math.sin(t)), (x + .225 * math.cos(t), 2.51, z0 + .33 + .225 * math.sin(t))], .022, CHROME, 6)
    box(x0 + 1.28, x0 + 1.78, 2.40, 2.64, z0 + .08, z1 - .08, CARD, "b")


def turbo(x, y, z):
    """Turbocharger: machined compressor scroll in front, cast turbine scroll behind."""
    for dz, size, mat, turn in ((.13, 1.0, CHROME, 1), (-.10, .92, IRON, -1)):
        n, path, radii = 22, [], []
        for k in range(n):
            t = math.radians(-60 + 330 * k / (n - 1)) * turn
            r = .028 + .040 * k / (n - 1)
            ring = (.105 + r * .55) * size
            path.append((x + ring * math.cos(t), y + ring * math.sin(t), z + dz))
            radii.append(r * size)
        (ax, ay, _), (bx, by, _) = path[-2], path[-1]
        path.append((bx + (bx - ax) * 2.6, by + (by - ay) * 2.6, z + dz))
        radii.append(radii[-1] * 1.05)
        sweep(path, radii, mat, 10)
        tube((x, y, z + dz), "z", .11 * size, .11 * size, .035, mat, 20)
    lathe((x, y, z + .19), "z", [(-.04, .088), (.05, .088), (.05, .078), (-.03, .060), (-.04, .060)], CHROME, 22)
    tube((x, y, z + .165), "z", .060, .060, .004, DARK, 20)
    for k in range(9):                                     # compressor wheel
        t = 2 * math.pi * k / 9
        sweep([(x + .012 * math.cos(t), y + .012 * math.sin(t), z + .20), (x + .056 * math.cos(t + .5), y + .056 * math.sin(t + .5), z + .178)], [.006, .004], BRASS, 4)
    tube((x, y, z + .20), "z", .013, .007, .014, BRASS, 8)
    tube((x, y, z + .015), "z", .06, .06, .07, IRON, 14)


def coilover(x, y, z):
    tube((x, y + .20, z), "y", .018, .018, .20, CHROME, 8)
    tube((x, y + .08, z), "y", .034, .034, .08, DARK, 12)
    path = [(x + .050 * math.cos(t), y + .12 + .23 * t / (2 * math.pi * 5), z + .050 * math.sin(t)) for t in np.linspace(0, 2 * math.pi * 5, 50)]
    sweep(path, .0095, ORANGE, 5)
    for h in (.11, .36):
        tube((x, y + h, z), "y", .062, .062, .008, STEEL, 14)


def brake(x, y, z):
    """Drilled disc with a painted caliper."""
    tube((x, y, z), "z", .185, .185, .012, CHROME, 30, .085)
    tube((x, y, z + .012), "z", .095, .085, .025, IRON, 20, .035)
    for ring, count in ((.115, 10), (.150, 14)):
        for k in range(count):
            t = 2 * math.pi * (k + (ring > .13) * .5) / count
            tube((x + ring * math.cos(t), y + ring * math.sin(t), z + .0125), "z", .007, .007, .0006, RUBBER, 6)
    pts = [(x + r * math.cos(t), y + r * math.sin(t)) for r, ts in ((.205, np.linspace(.15, 1.25, 7)), (.125, np.linspace(1.25, .15, 7))) for t in ts]
    prism(pts, z - .035, z + .045, ORANGE)


def sign():
    x0, x1, y0, y1 = -3.95, -.15, 2.74, 3.66               # Unity places the approved logo on it
    box(x0, x1, y0, y1, WALL, WALL + .10, DARK, "k")
    t = .035
    for r in ((x0, x1, y0, y0 + t), (x0, x1, y1 - t, y1), (x0, x0 + t, y0, y1), (x1 - t, x1, y0, y1)):
        box(*r, WALL + .10, WALL + .125, SIGN, "k")


def extras():
    for k in range(4):                                     # tire stack and drums
        tire(2.62, FLOOR + .10 + k * .205, -4.45)
    for x, z, mat in ((4.75, -4.45, ORANGE), (5.42, -4.5, CARD)):
        tube((x, FLOOR + .44, z), "y", .28, .28, .44, mat, 20)
        for y in (.15, .58):
            tube((x, FLOOR + y + .05, z), "y", .293, .293, .012, DARK, 20, .27)


GROUPS = {"room": ((room, -1, -2.2, 0, .55), (lamps, -1, 0, 0, .5), (turntable, 1, 0, 0, 1.3)),
          "floor": ((floor, -1, -2.2),),
          "props": ((lift, -1, -2.0, 0, .6), (dyno, 1, 10.05, -1.3, .8), (bench, 1, 1.0), (shelf, 1, 1.1), (sign, 1, -.7, 0, .7), (extras, 1, 0, 0, .8))}
parts = {}
for part, groups in GROUPS.items():
    for group in groups:
        place(*group)
    parts[part] = kit.build_mesh("rvk_garage_" + part)
    if part != "floor":
        kit.unwrap(parts[part])
    kit.clear_geometry()
# The floor fills half of the view: a planar map of just the area seen from the menu and the dyno keeps it sharp.
FLOOR_X, FLOOR_Y = (-8.1, 14.25), (-7.0, 5.0)
plane = parts["floor"].data
layer = plane.uv_layers.new()
for loop in plane.loops:
    x, y, _ = plane.vertices[loop.vertex_index].co
    layer.data[loop.index].uv = ((x - FLOOR_X[0]) / (FLOOR_X[1] - FLOOR_X[0]), (y - FLOOR_Y[0]) / (FLOOR_Y[1] - FLOOR_Y[0]))

scene = setup_cycles(a.samples, a.gpu, (.55, .68, .9), .10)
fill = bpy.data.objects.new("fill", bpy.data.lights.new("fill", "AREA"))      # soft light from behind the camera
fill.data.size, fill.data.energy, fill.location = 6, 160, (0, -8.5, 3.6)
fill.rotation_euler = (Vector((2, 2, 1)) - fill.location).to_track_quat("-Z", "Y").to_euler()
scene.collection.objects.link(fill)

eye, target = Vector((-1.4, -7.2, 1.9)), Vector((1.3, 0, .6))          # the garage camera never moves
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.location, cam.rotation_euler = eye, (target - eye).to_track_quat("-Z", "Y").to_euler()
cam.data.sensor_fit, cam.data.angle = "VERTICAL", math.radians(45)
scene.camera = cam
baked = {}
if a.textures and not a.reflection_only:
    # Shine is baked from the fixed game camera, which plain diffuse lightmaps cannot hold.
    scene.render.bake.view_from = "ACTIVE_CAMERA"
    scene.cycles.sample_clamp_indirect, scene.cycles.sample_clamp_direct = 3, 8
    for part, o in parts.items():
        baked[part] = kit.bake(o, os.path.join(os.path.abspath(a.textures), f"rvk_garage_{part}.png"), a.size, a.size, 1.5, {"EMIT", "DIRECT", "INDIRECT", "DIFFUSE", "GLOSSY"})
if a.textures:                                             # what the car paint mirrors, seen from the turntable
    panorama(os.path.join(os.path.abspath(a.textures), "rvk_garage_reflection.png"), (0, 0, 1.0), 1.9,
             [((1, -9, 3.0), 14, 1.5, 4), ((-1, -6, 6.0), 12, 2.2, 3), ((10, -2, 3.0), 7, 1.3, 3)], 1.35)
    scene.camera = cam
if a.reflection_only:
    sys.exit(0)

for part, image in baked.items():                          # from here on, show exactly what the game shows
    kit.use_baked(parts[part], "rvk_garage_" + part, image)
if a.preview:
    scene.cycles.samples, scene.cycles.use_denoising = 48, True
    scene.render.resolution_x, scene.render.resolution_y = 1440, 720
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = os.path.abspath(a.preview)
    bpy.ops.render.render(write_still=True)
bpy.data.objects.remove(cam)
bpy.data.objects.remove(fill)
rvk.export_unity(a.output)
tris = {part: sum(len(q.vertices) - 2 for q in o.data.polygons) for part, o in parts.items()}
rvk.finish({"tris": tris, "errors": [] if sum(tris.values()) < 30000 else ["workshop exceeds 30,000 triangles"]}, a.report)
