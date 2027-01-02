"""Generate the original Kairo C1 from the approved V1.0 design sheet (RVK-003): 18 swappable parts, three LODs.

blender --background --factory-startup --python-exit-code 1 --python build_kairo_c1.py -- OUT.fbx [--blend F] [--preview DIR]
"""
import argparse
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import kairo_surface as ks
import kairo_textures as kt
import rvk_common as rvk

p = argparse.ArgumentParser(prog="build_kairo_c1.py")
p.add_argument("output")
p.add_argument("--blend")
p.add_argument("--preview", help="folder for review renders")
p.add_argument("--report")
p.add_argument("--textures", help="folder for the atlas and tire PNGs")
a = p.parse_args(rvk.script_args())

PREFIX, TRACK_X = "rvk_vehicle_kairo_c1_", 0.76
SKIRT_Z = .222
GRIDS = [(88, 22, 21), (54, 14, 10), (24, 6, 5)]
rvk.clear_scene()


def material(name, hex_color, metallic, roughness, emission=0.0):
    m = bpy.data.materials.new("rvk_" + name)
    m.use_nodes = True
    srgb = [int(hex_color[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    rgba = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb] + [1]
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = rgba
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = roughness
    if emission:
        b.inputs["Emission Color"].default_value = rgba
        b.inputs["Emission Strength"].default_value = emission
    m.diffuse_color = rgba
    return m


PAINT = material("paint_silver", "#B9C2CA", 0.6, 0.35)
DARK = material("trim_carbon", "#11151B", 0.0, 0.7)
GLASS = material("glass", "#202833", 0.1, 0.08)
RUBBER = material("rubber", "#FFFFFF", 0.0, 0.9)     # the texture holds the real tone
ALLOY = material("alloy", "#8D969E", 0.9, 0.3)
LAMP = material("lamp_front", "#D6E4EF", 0.0, 0.2, 1.5)
TAILM = material("lamp_rear", "#E25D60", 0.0, 0.3, 1.0)
ORANGE = material("accent", "#F97316", 0.2, 0.4)


class Part:
    """Accumulates faces with a material and optional corner normals (None means flat)."""

    def __init__(self, pivot=(0, 0, 0)):
        self.v, self.f, self.pivot = [], [], pivot

    def add(self, verts, faces, mat, normals=None):
        base = len(self.v)
        self.v += [tuple(q) for q in verts]
        for face in faces:
            self.f.append(([base + i for i in face], mat, None if normals is None else [tuple(normals[i]) for i in face]))

    def solid(self, verts, faces, mat):
        """Closed convex solid, oriented outwards, flat shaded."""
        c = np.mean(verts, axis=0)
        out = []
        for face in faces:
            q = np.array([verts[i] for i in face])
            n = np.cross(q[1] - q[0], q[2] - q[0])
            out.append(face if n @ (q.mean(axis=0) - c) > 0 else face[::-1])
        self.add(verts, out, mat)

    def box(self, x0, x1, y0, y1, z0, z1, mat):
        self.solid([(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))],
                   [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat)

    def blob(self, centre, size, mat, rings, power=.55):
        """Rounded box (superellipsoid) with smooth normals."""
        rows, seg = rings, rings * 2
        sp = lambda t: math.copysign(abs(t) ** power, t)
        v, n, f = [], [], []
        for i in range(rows + 1):
            t = -math.pi / 2 + math.pi * i / rows
            for j in range(seg if 0 < i < rows else 1):
                u = 2 * math.pi * j / seg
                d = (math.cos(t) * math.cos(u), math.cos(t) * math.sin(u), math.sin(t))
                q = (sp(math.cos(t)) * sp(math.cos(u)), sp(math.cos(t)) * sp(math.sin(u)), sp(math.sin(t)))
                v.append(tuple(c + s * k for c, s, k in zip(centre, size, q)))
                e = Vector(tuple(math.copysign(abs(k) ** (2 / power - 1), k) / s for k, s in zip(q, size)))
                n.append(tuple(e.normalized() if e.length > 1e-9 else Vector(d)))
        row = lambda i, j: 0 if i == 0 else len(v) - 1 if i == rows else 1 + (i - 1) * seg + j % seg
        for i in range(rows):
            for j in range(seg):
                face = [row(i, j), row(i, j + 1), row(i + 1, j + 1), row(i + 1, j)]
                f.append([k for m, k in enumerate(face) if k not in face[:m]])
        self.add(v, f, mat, n)

    def lathe(self, profile, side, centre, seg, mat, smooth=True):
        """Closed (x, radius) ring around the axle; x points outwards. Profile must be counter-clockwise in (x, r)."""
        v, n, f, k = [], [], [], len(profile)
        pr = np.array(profile)
        edge = np.roll(pr, -1, axis=0) - pr
        en = np.stack([edge[:, 1], -edge[:, 0]], 1) / np.linalg.norm(edge, axis=1)[:, None]
        for s in range(seg):
            t = 2 * math.pi * s / seg
            for i in range(k):
                x, r = profile[i]
                v.append((centre[0] + side * x, centre[1] + r * math.cos(t), centre[2] + r * math.sin(t)))
        for s in range(seg):
            q = (s + 1) % seg
            for i in range(k):
                j = (i + 1) % k
                face = [s * k + i, s * k + j, q * k + j, q * k + i]
                ang = [2 * math.pi * s / seg] * 2 + [2 * math.pi * (s + 1) / seg] * 2
                cn = []
                for c, t in zip((i, j, j, i), ang):
                    m = en[i]
                    near = en[i - 1] if c == i else en[j]
                    if smooth and m @ near > .6:
                        m = (m + near) / np.linalg.norm(m + near)
                    cn.append((side * m[0], m[1] * math.cos(t), m[1] * math.sin(t)))
                f.append((face, cn))
        base = len(self.v)
        self.v += v
        for face, cn in f:
            q = [Vector(v[i]) for i in face]
            if (q[1] - q[0]).cross(q[2] - q[0]).dot(Vector(cn[0])) < 0:
                face, cn = face[::-1], cn[::-1]
            self.f.append(([base + i for i in face], mat, cn))


# ---------------------------------------------------------------- design lines, one polygon per shut line or opening
def mirror(poly):
    return [(-u, v) for u, v in reversed(poly)]


def rounded(poly, radius=.045):
    """Replace each corner with a short three-point curve."""
    out, q = [], [np.array(c, float) for c in poly]
    for k, c in enumerate(q):
        ends = []
        for other in (q[k - 1], q[(k + 1) % len(q)]):
            d = np.linalg.norm(other - c)
            ends.append(c + (other - c) * min(radius / d, .4))
        out += [tuple(ends[0]), tuple((ends[0] + 2 * c + ends[1]) / 4), tuple(ends[1])]
    return out


def arch(cy, n):
    """Half circle over the wheel, then straight down through the sill."""
    pts = [(cy + ks.ARCH_R * math.cos(t), ks.WHEEL_R + ks.ARCH_R * math.sin(t)) for t in np.linspace(0, math.pi, n)]
    return [(cy + ks.ARCH_R, .05)] + pts + [(cy - ks.ARCH_R, .05)]


DLO = [(-.70, 1.018), (-.40, 1.165), (-.06, 1.352), (.20, 1.388), (.66, 1.396), (1.20, 1.366), (1.345, 1.27), (1.20, 1.145), (.70, 1.083), (0, 1.043)]
WINDOW_DOOR = [(-.625, 1.040), (-.38, 1.158), (-.05, 1.332), (.20, 1.368), (.60, 1.376), (.625, 1.095), (0, 1.060)]
WINDOW_REAR = [(.695, 1.102), (.67, 1.376), (1.19, 1.347), (1.315, 1.268), (1.185, 1.163)]
DOOR = [(-.72, .35), (-.765, .62), (-.755, .92), (-.72, 1.008), (0, 1.030), (.655, 1.066), (.72, .88), (.69, .62), (.56, .35)]
SCREEN = [(-.60, -.72), (-.38, -.805), (0, -.845), (.38, -.805), (.60, -.72), (.505, -.16), (.28, -.19), (0, -.20), (-.28, -.19), (-.505, -.16)]
ROOF = [(-.475, -.11), (-.25, -.145), (0, -.155), (.25, -.145), (.475, -.11), (.465, 1.28), (-.465, 1.28)]
HOOD = [(-.665, -.90), (-.38, -.935), (0, -.955), (.38, -.935), (.665, -.90), (.70, -1.30), (.64, -1.66), (.40, -1.845), (0, -1.90),
        (-.40, -1.845), (-.64, -1.66), (-.70, -1.30)]
GRILLE_HEX = [(-.56, .525), (-.03, .535), (-.10, .285), (-.44, .262)]
GRILLE_SLAT = [(.01, .505), (.56, .515), (.46, .262), (-.055, .285)]
LAMP_HI = [(.345, .672), (.58, .712), (.80, .775), (.80, .835), (.58, .778), (.37, .722)]
LAMP_HI_DRL = [(.37, .684), (.58, .722), (.80, .785), (.80, .806), (.58, .744), (.375, .703)]
LAMP_LO = [(.475, .565), (.72, .578), (.80, .625), (.80, .705), (.60, .662), (.50, .625)]
LAMP_LO_DRL = [(.49, .578), (.72, .592), (.80, .640), (.80, .662), (.72, .615), (.498, .600)]
VENT = [(.625, .285), (.69, .30), (.755, .50), (.70, .49)]
BACK_GLASS = [(-.495, 1.350), (0, 1.362), (.495, 1.350), (.585, 1.050), (0, 1.036), (-.585, 1.050)]
BACK_BAND = [(-.40, .945), (.40, .945), (.40, .865), (-.40, .865)]
TAIL_LAMP = [(.40, .865), (.40, .945), (.60, .985), (.84, .975), (.84, .865), (.64, .825)]
TAIL_BARS = [[(.44, .878), (.44, .893), (.80, .893), (.80, .878)], [(.44, .915), (.44, .930), (.80, .930), (.80, .915)]]
DIFFUSER = [(-.70, .15), (-.60, .33), (-.50, .395), (.50, .395), (.60, .33), (.70, .15)]
REFLECTOR = [(.575, .385), (.60, .445), (.735, .475), (.70, .400)]

# Projection axes: side (y, z), front/rear (x, z), top (x, y).
SIDE = dict(axis=0, uv=(1, 2), ok=lambda c, n: abs(n[0]) > .30 and abs(c[0]) > .3)
FACE = dict(axis=1, uv=(0, 2), ok=lambda c, n: c[1] < -1.60 and n[1] < -.06)
BACK = dict(axis=1, uv=(0, 2), ok=lambda c, n: c[1] > 1.30 and n[1] > .10)
TOPV = dict(axis=2, uv=(0, 1), ok=lambda c, n: n[2] > .25)


def inside(poly, u, v):
    hit = False
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        if (y0 > v) != (y1 > v) and u < (x1 - x0) * (v - y0) / (y1 - y0) + x0:
            hit = not hit
    return hit


def overlaps(lo, hi, s, e):
    """Segment against a 2D box (slab test)."""
    t0, t1 = 0.0, 1.0
    for i in range(2):
        d = e[i] - s[i]
        if abs(d) < 1e-12:
            if s[i] < lo[i] or s[i] > hi[i]:
                return False
            continue
        q0, q1 = sorted(((lo[i] - s[i]) / d, (hi[i] - s[i]) / d))
        t0, t1 = max(t0, q0), min(t1, q1)
    return t0 <= t1


def cut(bm, view, poly, closed=True):
    """Insert the polygon outline into the mesh by splitting only the faces it crosses."""
    u, v = view["uv"]
    segs = list(zip(poly, poly[1:] + poly[:1])) if closed else list(zip(poly, poly[1:]))
    for s, e in segs:
        faces = []
        for f in bm.faces:
            us, vs = [w.co[u] for w in f.verts], [w.co[v] for w in f.verts]
            if overlaps((min(us), min(vs)), (max(us), max(vs)), s, e) and view["ok"](f.calc_center_median(), f.normal):
                faces.append(f)
        co, no = Vector((0, 0, 0)), Vector((0, 0, 0))
        co[u], co[v] = s
        no[u], no[v] = -(e[1] - s[1]), e[0] - s[0]
        geom = list({x for f in faces for x in (*f.verts, *f.edges)}) + faces
        bmesh.ops.bisect_plane(bm, geom=geom, dist=4e-4, plane_co=co, plane_no=no.normalized())
        bm.normal_update()


def select(bm, view, poly):
    u, v = view["uv"]
    out = []
    for f in bm.faces:
        c = f.calc_center_median()
        if view["ok"](c, f.normal) and inside(poly, c[u], c[v]):
            out.append(f)
    return out


def fit(pts):
    """Exact nominal length, width and height; the smooth blends shave a few millimetres."""
    lo, hi = pts.min(0), pts.max(0)
    out = pts.copy()
    out[:, 0] *= ks.WIDTH / (hi[0] - lo[0])
    out[:, 1] = ks.FRONT + (pts[:, 1] - lo[1]) * ks.LENGTH / (hi[1] - lo[1])
    return out


def body(level, parts):
    pts, faces = ks.grid(*GRIDS[level])
    bm = bmesh.new()
    vs = [bm.verts.new(q) for q in pts]
    for f in faces:
        bm.faces.new([vs[i] for i in f])
    bm.normal_update()
    # Group = (part, panel, material, recess depth). Later tags win.
    group = bm.faces.layers.int.new("group")
    groups = [("chassis", "body", PAINT, 0)]

    def tag(view, poly, spec, only=None):
        cut(bm, view, poly)
        groups.append(spec)
        for f in select(bm, view, poly):
            if only is None or only(f.calc_center_median()):
                f[group] = len(groups) - 1

    both = lambda poly: (poly, mirror(poly))
    fine = level < 2
    soft = rounded if level == 0 else list
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=4e-4, plane_co=(0, 0, SKIRT_Z), plane_no=(0, 0, 1))
    tag(SIDE, [(-2.2, .05), (-2.2, 1.3), (-1.60, 1.3), (-1.60, .05)], ("bumper_front", "main", PAINT, 0))
    tag(FACE, [(-1, .10), (-1, 1.0), (1, 1.0), (1, .10)], ("bumper_front", "main", PAINT, 0))
    tag(SIDE, [(1.60, .05), (1.60, .645), (2.1, .645), (2.1, .05)], ("bumper_rear", "main", PAINT, 0))
    tag(BACK, [(-1, .10), (-1, .645), (1, .645), (1, .10)], ("bumper_rear", "main", PAINT, 0), lambda c: c[1] > 1.60)
    tag(TOPV, soft(HOOD), ("hood", "main", PAINT, 0))
    tag(TOPV, soft(ROOF), ("roof", "main", PAINT, 0))
    tag(TOPV, soft(SCREEN), ("cabin", "screen", GLASS, .004))
    tag(SIDE, soft(DOOR), ("chassis", "door", PAINT, 0))
    tag(SIDE, soft(DLO), ("cabin", "frame", DARK, .003))
    tag(SIDE, soft(WINDOW_DOOR), ("cabin", "window_door", GLASS, .006))
    tag(SIDE, soft(WINDOW_REAR), ("cabin", "window_rear", GLASS, .006))
    tag(BACK, soft(BACK_GLASS), ("cabin", "back", GLASS, .004))
    tag(BACK, BACK_BAND, ("lights_rear", "band", DARK, .006))
    for poly in both(TAIL_LAMP):
        tag(BACK, poly, ("lights_rear", "lamp", TAILM, .004))
    if fine:
        for bar in TAIL_BARS:
            for poly in both(bar):
                tag(BACK, poly, ("lights_rear", "bar", DARK, .010))
    tag(BACK, DIFFUSER, ("bumper_rear", "diffuser", DARK, .018))
    tag(FACE, GRILLE_HEX, ("bumper_front", "hex", DARK, .045))
    tag(FACE, GRILLE_SLAT, ("bumper_front", "slat", DARK, .045))
    for hi, lo, vent in zip(both(LAMP_HI), both(LAMP_LO), both(VENT)):
        tag(FACE, hi, ("lights_front", "hi", DARK, .012))
        tag(FACE, lo, ("lights_front", "lo", DARK, .012))
        if fine:
            tag(FACE, vent, ("bumper_front", "vent", DARK, .03))
    for hi, lo in zip(both(LAMP_HI_DRL), both(LAMP_LO_DRL)):
        tag(FACE, hi, ("lights_front", "drl_hi", LAMP, .006))
        tag(FACE, lo, ("lights_front", "drl_lo", LAMP, .006))
    if fine:
        for poly in both(REFLECTOR):
            tag(BACK, poly, ("bumper_rear", "reflector", TAILM, .004))
    if fine:                                               # mesh edges follow the door crease, or it shades as ripples
        ys = np.linspace(-.95, .90, 12)
        for offset in (.035, -.005, -.045):
            cut(bm, SIDE, [(float(y), float(ks.crease(y)) + offset) for y in ys], closed=False)
    for cy in ks.AXLES:
        tag(SIDE, arch(cy, (25, 17, 11)[level]), None)

    bmesh.ops.dissolve_degenerate(bm, dist=6e-4, edges=bm.edges[:])
    flat = [f for f in bm.faces if f.normal.z < -.9]
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(4), verts=list({v for f in flat for v in f.verts if all(g in flat for g in v.link_faces)}),
                             edges=list({e for f in flat for e in f.edges if all(g in flat for g in e.link_faces)}))
    bm.normal_update()
    bm.verts.index_update()
    co = ks.relax(np.array([v.co[:] for v in bm.verts]))
    nor = ks.gradient(co)
    co = fit(co)
    # Bottom skirt in satin black, all round.
    work = {}
    for f in bm.faces:
        spec = groups[f[group]]
        if spec is None:
            continue
        under = f.calc_center_median().z < SKIRT_Z and spec[3] == 0
        work.setdefault((spec[0], spec[1], f[group], under), (spec, under, []))[2].append([v.index for v in f.verts])
    bm.free()
    for spec, under, fs in work.values():
        panel(parts[spec[0]], co, nor, fs, DARK if under else spec[2], spec[3], .0016 if level == 0 else -.0008)


def panel(part, co, nor, faces, mat, recess, gap):
    """A negative gap overlaps neighbours so lower LODs show no cracks. One panel: outer skin plus a return flange, or a recessed skin plus its walls."""
    used = sorted({i for f in faces for i in f})
    local = {g: i for i, g in enumerate(used)}
    q, n = co[used], nor[used]
    fs = [[local[i] for i in f] for f in faces]
    owner = {}
    for f in fs:
        for s, e in zip(f, f[1:] + f[:1]):
            owner[s, e] = True
    rim = [(s, e) for s, e in owner if (e, s) not in owner]
    pull = np.zeros_like(q)
    for s, e in rim:
        d = np.cross(n[s], q[e] - q[s])
        d /= max(np.linalg.norm(d), 1e-9)
        pull[s] += d
        pull[e] += d
    length = np.linalg.norm(pull, axis=1, keepdims=True)
    pull = np.where(length > 1e-6, pull / np.maximum(length, 1e-6), 0)
    outer = q + pull * gap
    skin = outer - n * recess
    back = outer - n * .016
    for cy in ks.AXLES:                                    # arch lips run inboard and become the wheel well
        r = np.hypot(q[:, 1] - cy, q[:, 2] - ks.WHEEL_R)
        post = (np.abs(np.abs(q[:, 1] - cy) - ks.ARCH_R) < .006) & (q[:, 2] < ks.WHEEL_R)
        lip = ((np.abs(r - ks.ARCH_R) < .006) | post) & (np.abs(q[:, 0]) > .56)
        back[lip] = q[lip]
        back[lip, 0] = np.sign(q[lip, 0]) * .56
        outer[lip] = q[lip]
    part.add(skin, fs, mat, n)
    if recess:
        v = np.concatenate([skin, outer])
        part.add(v, [[e, s, s + len(q), e + len(q)] for s, e in rim], DARK)
    else:
        if gap < 0:                                        # lower LODs draw shut lines in the atlas; only the arches keep a lip
            hub = np.minimum(*[np.hypot(q[:, 1] - cy, q[:, 2] - ks.WHEEL_R) for cy in ks.AXLES])
            rim = [(s, e) for s, e in rim if back[s, 0] == np.sign(q[s, 0]) * .56 and back[e, 0] == np.sign(q[e, 0]) * .56 and min(hub[s], hub[e]) < .5]
        v = np.concatenate([outer, back])
        part.add(v, [[e, s, s + len(q), e + len(q)] for s, e in rim], DARK)


def details(level, parts):
    chassis, front = parts["chassis"], parts["bumper_front"]
    # Dark inner shell stops see-through shut lines; it dips below the hood to leave an engine bay.
    pts, faces = ks.grid(*((30, 8, 6), (24, 6, 6), (12, 4, 3))[level], inset=.032, hood_drop=.34)
    pts = fit(pts) * np.array([.96, .985, 1])
    keep = []
    for f in faces:
        c = pts[f].mean(0)
        if all(min(math.hypot(pts[i][1] - cy, pts[i][2] - ks.WHEEL_R) for i in f) > ks.ARCH_R + .01 or abs(c[0]) < .5 for cy in ks.AXLES):
            keep.append(f)
    chassis.add(pts, keep, DARK)
    for side in (-1, 1):
        for cy in ks.AXLES:                                # inner wall of the wheel well
            ring = [(side * .56, y, max(z, .19)) for y, z in arch(cy, (25, 17, 11)[level])]
            v = [(side * .56, cy, ks.WHEEL_R - .10)] + ring
            f = [[0, i + 1, i] if side > 0 else [0, i, i + 1] for i in range(1, len(ring))]
            f = [g[::-1] for g in f]
            chassis.add(v, f, DARK)
        rings = (8, 5, 3)[level]
        chassis.blob((side * .935, -.595, 1.060), (.098, .062, .062), PAINT, rings)
        chassis.blob((side * .935, -.545, 1.062), (.084, .026, .050), GLASS, rings)
        chassis.blob((side * .815, -.600, 1.015), (.085, .030, .018), DARK, max(3, rings - 3))
        if level < 2:
            x = ks.cast(0, side, .47, .862)[0][0]
            chassis.blob((x + side * .010, .47, .862), (.014, .092, .013), PAINT, 4)
    # Short roof spoiler with a high brake light.
    wing = parts["spoiler"]
    xs = np.linspace(-.50, .50, (17, 9, 5)[level])
    rows = []
    for x in xs:
        k = abs(x) / .50
        z = ks.cast(2, 1, x, 1.30)[0][2]
        y1 = 1.545 - .10 * k ** 3
        rows.append([(x, 1.27, z + .004), (x, 1.40, z + .004 - .012), (x, y1, z - .020), (x, y1 - .004, z - .040), (x, 1.36, z - .050), (x, 1.27, z - .035)])
    rows = np.array(rows)
    m = rows.shape[1]
    wn = []
    for i in range(len(xs)):
        wn += [(0, .05, 1), (0, .10, 1), (0, .35, .94), (0, .6, -.8), (0, .1, -1), (0, 0, -1)]
    wn = np.array([np.array(k) / np.linalg.norm(k) for k in wn])
    f = [[i * m + j, (i + 1) * m + j, (i + 1) * m + j + 1, i * m + j + 1] for i in range(len(xs) - 1) for j in range(m - 1)]
    wing.add(rows.reshape(-1, 3), [g for g in f if g[0] % m < 2], PAINT, wn)
    wing.add(rows.reshape(-1, 3), [g for g in f if g[0] % m >= 2], DARK, wn)
    wing.add(rows[0], [list(range(m))], PAINT)
    wing.add(rows[-1], [list(range(m))[::-1]], PAINT)
    z = float(ks.TOP(1.30))
    wing.box(-.13, .13, 1.535, 1.547, z - .036, z - .024, TAILM)

    eng = parts["engine"]
    eng.box(-.32, .22, -1.46, -1.08, .36, .66, ALLOY)
    eng.box(.22, .44, -1.40, -1.14, .34, .54, ALLOY)
    eng.box(-.28, .18, -1.42, -1.12, .66, .70, ORANGE)
    if level == 2:
        return

    def on_nose(x, z, out):
        q = ks.cast(1, -1, x, z)
        q[:, 1] += out
        return q

    def bar(s, e, w, out, depth, mat):
        """Thin ridge between two (x, z) points on the nose."""
        d = np.array([e[0] - s[0], e[1] - s[1]])
        d = np.array([-d[1], d[0]]) / np.linalg.norm(d) * w
        q = [on_nose(k[0] + g * d[0], k[1] + g * d[1], o)[0] for k in (s, e) for g, o in ((-1, out + depth), (0, out), (1, out + depth))]
        front.add(q, [[0, 3, 4, 1], [1, 4, 5, 2]], mat)
        front.f[-1] = orient(front, front.f[-1])
        front.f[-2] = orient(front, front.f[-2])

    for k in range(4):                                     # slats, offset side
        z0 = .305 + k * .052
        t = (z0 - .262) / .253
        span = np.linspace(-.045 + .065 * t + .012, .46 + .10 * t - .018, 7 if level == 0 else 4)
        for s, e in zip(span, span[1:]):
            bar((s, z0), (e, z0), .010, .010, .016, ALLOY if k == 3 else DARK)
    if level == 0:                                         # honeycomb side
        r, rows_z = .026, 8
        for row in range(rows_z):
            for col in range(15):
                cx = -.56 + col * r * math.sqrt(3) + (row % 2) * r * math.sqrt(3) / 2
                cz = .285 + row * r * 1.5
                h = [(cx + r * math.cos(math.radians(30 + 60 * i)), cz + r * math.sin(math.radians(30 + 60 * i))) for i in range(6)]
                for i in (0, 1, 2):
                    s, e = h[i], h[i + 1]
                    if inside(GRILLE_HEX, *s) and inside(GRILLE_HEX, *e):
                        bar(s, e, .0045, .012, .012, ALLOY)
    for x in (-.36, -.18, 0, .18, .36):                    # diffuser fins
        q = ks.cast(1, 1, x, .27)[0]
        parts["bumper_rear"].box(x - .006, x + .006, q[1] - .05, q[1] + .004, .20, .35, DARK)


def orient(part, face):
    idx, mat, n = face
    q = [Vector(part.v[i]) for i in idx]
    return face if (q[1] - q[0]).cross(q[2] - q[0]).y < 0 else (idx[::-1], mat, n)


def wheels(level, parts):
    seg = (44, 24, 12)[level]
    for tag, side, cy in (("FL", 1, -1.26), ("FR", -1, -1.26), ("RL", 1, 1.26), ("RR", -1, 1.26)):
        c = (side * TRACK_X, cy, ks.WHEEL_R)
        w = parts["wheel_" + tag] = Part(c)
        tire = [(-.090, .215), (.090, .215), (.096, .245), (.092, .278), (.078, .295), (.055, .30), (-.055, .30), (-.078, .295), (-.092, .278), (-.096, .245)]
        if level == 2:
            tire = [(-.090, .215), (.096, .215), (.090, .285), (.070, .30), (-.070, .30), (-.096, .285)]
        w.lathe(tire, side, c, seg, RUBBER)
        w.lathe([(-.085, .190), (.060, .190), (.088, .208), (.088, .222), (-.085, .222)], side, c, seg, ALLOY)
        w.lathe([(-.02, .001), (.012, .001), (.012, .195), (-.02, .195)], side, c, seg, DARK)
        w.lathe([(.01, .001), (.074, .001), (.070, .030), (.052, .052), (.01, .052)], side, c, max(10, seg // 2), ALLOY)
        for k in range(5):                                 # five split spokes
            for twin in ((-1, 1) if level < 2 else (0,)):
                t = 2 * math.pi * k / 5 + math.pi / 2
                sect = []
                for r, off, half, x in ((.036, .012, .016, .068), (.12, .028, .0145, .068), (.204, .046, .018, .080)):
                    if twin == 0:
                        half, off = half * 2.2, 0
                    d, n = (math.cos(t), math.sin(t)), (-math.sin(t), math.cos(t))
                    mid = lambda g, h: (c[0] + side * h, c[1] + d[0] * r + n[0] * (twin * off + g), c[2] + d[1] * r + n[1] * (twin * off + g))
                    sect.append([mid(-half, .018), mid(half, .018), mid(half, x - .010), mid(half * .55, x), mid(-half * .55, x), mid(-half, x - .010)])
                v = [q for s in sect for q in s]
                f = [[i * 6 + j, i * 6 + (j + 1) % 6, (i + 1) * 6 + (j + 1) % 6, (i + 1) * 6 + j] for i in range(2) for j in range(1, 6)]
                o = np.array(c)
                good = []
                for g in f:
                    q = np.array([v[i] for i in g])
                    i0 = 0 if g[0] < 6 else 1
                    centre = np.array(sect[i0] + sect[i0 + 1]).mean(0)
                    nn = np.cross(q[1] - q[0], q[2] - q[0])
                    good.append(g if nn @ (q.mean(0) - centre) > 0 else g[::-1])
                w.add(v, good, ALLOY)
        b = parts["brake_" + tag] = Part(c)
        b.lathe([(-.055, .03), (-.030, .03), (-.030, .155), (-.055, .155)], side, c, max(12, seg // 2), ALLOY)
        ang = 0 if cy > 0 else math.pi
        b.box(c[0] + side * -.075, c[0] + side * -.022, cy + .10 * math.cos(ang) - .035, cy + .10 * math.cos(ang) + .035 + .03 * math.cos(ang), .245, .355, ORANGE)


def finish_part(name, part, level):
    piv = Vector(part.pivot)
    mats = []
    for _, m, _ in part.f:
        if m not in mats:
            mats.append(m)
    mesh = bpy.data.meshes.new(name)
    # Triangulate here: shut-line cuts leave n-gons that Unity's importer splits differently, showing dark specks.
    draft = bpy.data.meshes.new("draft")
    draft.from_pydata([Vector(v) - piv for v in part.v], [], [f[0] for f in part.f])
    draft.calc_loop_triangles()
    tris, uvs = [], []
    for t in draft.loop_triangles:
        if t.area < 1e-9:
            continue
        _, m, n = part.f[t.polygon_index]
        start = draft.polygons[t.polygon_index].loop_start
        flat = tuple(draft.polygons[t.polygon_index].normal)
        tris.append((list(t.vertices), m, [flat] * 3 if n is None else [n[i - start] for i in t.loops]))
        at = [part.v[i] for i in t.vertices]
        uvs += kt.tire_uv(at, part.pivot) if m is RUBBER else kt.atlas_uv(at, flat, m in (LAMP, TAILM))
    bpy.data.meshes.remove(draft)
    part.f = tris
    mesh.from_pydata([Vector(v) - piv for v in part.v], [], [f[0] for f in part.f])
    for m in mats:
        mesh.materials.append(m)
    for poly, (_, m, _) in zip(mesh.polygons, part.f):
        poly.material_index = mats.index(m)
        poly.use_smooth = True
    mesh.update()
    normals = []
    for poly, (_, _, n) in zip(mesh.polygons, part.f):
        normals += n if n is not None else [tuple(poly.normal)] * len(poly.vertices)
    mesh.normals_split_custom_set(normals)
    o = bpy.data.objects.new(f"{PREFIX}{name}_lod{level}", mesh)
    bpy.context.scene.collection.objects.link(o)
    o.location = piv
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for uv in uvs for c in uv])
    return o


PIVOTS = {"chassis": (0, 0, 0), "cabin": (0, 0, 0), "roof": (0, 0, 0), "hood": (0, -.92, 1.02), "bumper_front": (0, -1.615, .46),
          "bumper_rear": (0, 1.66, .46), "lights_front": (0, -1.80, .70), "lights_rear": (0, 1.78, .90), "spoiler": (0, 1.27, 1.43),
          "engine": (0, -1.28, .5)}


def build(level):
    parts = {k: Part(v) for k, v in PIVOTS.items()}
    body(level, parts)
    details(level, parts)
    wheels(level, parts)
    return [finish_part(k, v, level) for k, v in parts.items()]


lods = [build(i) for i in range(3)]
bpy.context.view_layer.update()


def render(folder):
    scene = bpy.context.scene
    for o in lods[1] + lods[2]:
        o.hide_render = True
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (.80, .84, .90, 1), .55
    floor = bpy.data.objects.new("floor", bpy.data.meshes.new("floor"))
    floor.data.from_pydata([(-20, -20, 0), (20, -20, 0), (20, 20, 0), (-20, 20, 0)], [], [(0, 1, 2, 3)])
    floor.data.materials.append(material("floor", "#C9CDD1", 0, .8))
    scene.collection.objects.link(floor)
    extra = [floor]
    for loc, size, power in (((-3, -4, 5), 4, 150), ((4, 3, 4.5), 4, 110), ((0, 0, 6), 3, 50)):
        light = bpy.data.objects.new("key", bpy.data.lights.new("key", "AREA"))
        light.data.size, light.data.energy, light.location = size, power, loc
        light.rotation_euler = (Vector((0, 0, .5)) - light.location).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(light)
        extra.append(light)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.engine = "CYCLES"
    scene.cycles.samples, scene.cycles.use_denoising = 24, True
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y = 960, 540
    os.makedirs(folder, exist_ok=True)
    mid = Vector((0, -.085, .68))
    views = {"front34": ((3.6, -5.2, 1.7), 50), "rear34": ((3.8, 4.9, 1.9), 50), "side": ((8, -.085, .74), 0), "front": ((0, -9, .74), 0),
             "rear": ((0, 9, .74), 0), "top": ((0, -.085, 9), 0)}
    for name, (loc, lens) in views.items():
        cam.location = loc
        cam.data.type = "PERSP" if lens else "ORTHO"
        if lens:
            cam.data.lens = lens
        cam.data.ortho_scale = 4.5
        target = mid if lens else Vector((0, -.085, .74))
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        if name == "top":
            cam.rotation_euler = (0, 0, math.pi / 2)
        scene.render.filepath = os.path.join(os.path.abspath(folder), name + ".png")
        bpy.ops.render.render(write_still=True)
    for o in extra + [cam]:
        bpy.data.objects.remove(o)
    for o in lods[1] + lods[2]:
        o.hide_render = False


report = rvk.inspect(rvk.meshes(), "hero")
report["lod_tris"] = [sum(len(q.vertices) - 2 for o in lod for q in o.data.polygons) for lod in lods]
rvk.export_unity(a.output)
if a.textures:
    folder = os.path.abspath(a.textures)
    lamps = [q for poly in (LAMP_HI_DRL, LAMP_LO_DRL) for q in (poly, mirror(poly))]
    atlas = kt.car_atlas(lods[0], [TAIL_LAMP, mirror(TAIL_LAMP)], lamps, os.path.join(folder, "rvk_vehicle_kairo_c1_atlas.png"))
    tread = kt.tire(os.path.join(folder, "rvk_vehicle_kairo_c1_tire.png"))
    for m, image in ((PAINT, atlas), (TAILM, atlas), (LAMP, atlas), (RUBBER, tread)):
        nodes, links = m.node_tree.nodes, m.node_tree.links
        tex, mix = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeVectorMath")
        tex.image, mix.operation = image, "MULTIPLY"
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        mix.inputs[1].default_value = bsdf.inputs["Base Color"].default_value[:3]
        links.new(tex.outputs[0], mix.inputs[0])
        links.new(mix.outputs[0], bsdf.inputs["Base Color"])
if a.preview:
    render(a.preview)
if a.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.blend), compress=True)
rvk.finish(report, a.report)
