"""Generate the original Kairo C1 graybox: fictional FWD hatchback, separate swappable parts, three LODs.

blender --background --factory-startup --python-exit-code 1 --python build_kairo_c1.py -- OUT.fbx [--blend OUT.blend] [--preview OUT.png]
"""
import argparse
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector

import rvk_common as rvk

p = argparse.ArgumentParser(prog="build_kairo_c1.py")
p.add_argument("output")
p.add_argument("--blend")
p.add_argument("--preview")
p.add_argument("--report")
a = p.parse_args(rvk.script_args())

PREFIX = "rvk_vehicle_kairo_c1_"
WHEEL_R, TRACK_X, FRONT_Y, REAR_Y = 0.30, 0.76, -1.26, 1.26  # wheelbase 2.52 m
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
RUBBER = material("rubber", "#15171A", 0.0, 0.9)
ALLOY = material("alloy", "#8D969E", 0.9, 0.3)
LAMP = material("lamp_front", "#D6E4EF", 0.0, 0.2, 1.5)
TAIL = material("lamp_rear", "#E25D60", 0.0, 0.3, 1.0)
ORANGE = material("accent", "#F97316", 0.2, 0.4)


def add(name, verts, faces, mats, pivot=(0, 0, 0), bevel=0.0, face_mats=None):
    """Build a part from car-space vertices with its own pivot."""
    piv = Vector(pivot)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([Vector(v) - piv for v in verts], [], faces)
    for m in mats:
        mesh.materials.append(m)
    for i, idx in enumerate(face_mats or []):
        mesh.polygons[i].material_index = idx
    o = bpy.data.objects.new(PREFIX + name, mesh)
    bpy.context.scene.collection.objects.link(o)
    o.location = piv
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    if bevel:
        mod = o.modifiers.new("bevel", "BEVEL")
        mod.width, mod.segments, mod.limit_method = bevel, 3, "ANGLE"
        mod.angle_limit = math.radians(25)
        rvk.apply_modifiers(o)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    o.select_set(False)
    return o


def loft(sections):
    """Closed solid through (y, z_low, z_high, half_width_low, half_width_high) sections."""
    v, f = [], []
    for y, z0, z1, w0, w1 in sections:
        v += [(-w0, y, z0), (w0, y, z0), (w1, y, z1), (-w1, y, z1)]
    for i in range(len(sections) - 1):
        b = i * 4
        f += [(b + j, b + (j + 1) % 4, b + 4 + (j + 1) % 4, b + 4 + j) for j in range(4)]
    n = (len(sections) - 1) * 4
    return v, f + [(0, 1, 2, 3), (n + 3, n + 2, n + 1, n)]


def box(x0, x1, y0, y1, z0, z1):
    v = [(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]
    return v, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]


def merge(*solids):
    v, f = [], []
    for sv, sf in solids:
        f += [tuple(i + len(v) for i in face) for face in sf]
        v += sv
    return v, f


def lathe(profile, x_sign, centre, segments=32):
    """Closed ring of (x, radius) around the axle."""
    v, f, n = [], [], len(profile)
    for s in range(segments):
        t = 2 * math.pi * s / segments
        v += [(centre[0] + x_sign * x, centre[1] + r * math.cos(t), centre[2] + r * math.sin(t)) for x, r in profile]
    for s in range(segments):
        k = (s + 1) % segments
        f += [(s * n + i, s * n + (i + 1) % n, k * n + (i + 1) % n, k * n + i) for i in range(n)]
    return v, f


# Lower body: narrow over the axles so the wheels stay exposed, wide sills between them.
tub = loft([(-1.72, .24, .70, .56, .58), (-.90, .20, .78, .57, .60), (-.88, .19, .84, .80, .82),
            (.88, .19, .88, .80, .82), (.90, .20, .88, .57, .60), (1.72, .28, .88, .56, .58)])
arches = []
for side in (-1, 1):
    for cy in (FRONT_Y, REAR_Y):
        steps = 10
        v = []
        for i in range(steps + 1):
            t = math.pi * i / steps
            for r in (.345, .43):
                for x in (.58, .84):
                    v.append((side * x, cy + r * math.cos(t), WHEEL_R + r * math.sin(t)))
        f = []
        for i in range(steps):
            b = i * 4
            f += [(b, b + 1, b + 5, b + 4), (b + 1, b + 3, b + 7, b + 5),
                  (b + 3, b + 2, b + 6, b + 7), (b + 2, b, b + 4, b + 6)]
        arches.append((v, f + [(0, 2, 3, 1), (steps * 4, steps * 4 + 1, steps * 4 + 3, steps * 4 + 2)]))
shoulders = loft([(-.86, .70, .84, .70, .80), (.90, .72, .90, .70, .80), (1.74, .74, .90, .70, .74)])
add("chassis", *merge(tub, *arches, shoulders), [PAINT], bevel=.018)
# Upright wedge cabin with a steep hatch.
add("cabin", *loft([(-.74, .83, .86, .74, .73), (-.16, .83, 1.40, .76, .60), (1.02, .86, 1.43, .76, .60),
                    (1.58, .88, .93, .73, .70)]), [GLASS], bevel=.02)
add("roof", *loft([(-.14, 1.385, 1.425, .61, .58), (1.04, 1.415, 1.46, .61, .58)]), [PAINT], bevel=.012)
add("hood", *loft([(-1.70, .71, .76, .70, .68), (-.72, .79, .87, .76, .73)]), [PAINT], (0, -.72, .84), .014)
bf = loft([(-1.96, .22, .62, .60, .58), (-1.84, .18, .72, .78, .74), (-1.70, .18, .74, .80, .76)])
# Asymmetric grille: offset slot, a Kairo signature with no badge.
grille = box(-.44, .18, -1.975, -1.90, .36, .46)
bumper = merge(bf, grille)
add("bumper_front", *bumper, [PAINT, DARK], (0, -1.70, .46), .012, [0] * len(bf[1]) + [1] * 6)
br = loft([(1.70, .24, .76, .80, .76), (1.84, .24, .74, .78, .74), (1.94, .30, .66, .62, .60)])
diff = box(-.36, .36, 1.88, 1.955, .25, .34)
add("bumper_rear", *merge(br, diff), [PAINT, DARK], (0, 1.70, .46), .012, [0] * len(br[1]) + [1] * 6)
add("lights_front", *merge(box(-.70, -.50, -1.90, -1.80, .58, .63), box(-.70, -.65, -1.90, -1.80, .50, .58),
                           box(.50, .70, -1.90, -1.80, .58, .63), box(.65, .70, -1.90, -1.80, .50, .58)),
    [LAMP], (0, -1.80, .58))
add("lights_rear", *merge(box(-.72, -.44, 1.80, 1.90, .62, .67), box(.44, .72, 1.80, 1.90, .62, .67)),
    [TAIL], (0, 1.80, .64))
add("spoiler", *loft([(1.00, 1.45, 1.475, .56, .55), (1.30, 1.44, 1.47, .54, .53)]), [DARK], (0, 1.02, 1.45), .006)
add("engine", *merge(box(-.32, .22, -1.48, -1.08, .36, .68), box(.22, .46, -1.42, -1.14, .34, .56)),
    [ALLOY, ORANGE], (0, -1.28, .5), .01, [0] * 6 + [1] * 6)

for tag, side, cy in (("FL", 1, FRONT_Y), ("FR", -1, FRONT_Y), ("RL", 1, REAR_Y), ("RR", -1, REAR_Y)):
    c = (side * TRACK_X, cy, WHEEL_R)
    tire = lathe([(-.09, .20), (-.10, .27), (-.08, .30), (.08, .30), (.10, .27), (.09, .20)], side, c)
    rim = lathe([(-.08, .18), (-.08, .205), (.085, .205), (.085, .18)], side, c)
    hub = lathe([(.03, .002), (.03, .05), (.075, .05), (.075, .002)], side, c, 16)
    spokes = []
    for k in range(5):
        t = 2 * math.pi * k / 5
        d, n = (math.cos(t), math.sin(t)), (-math.sin(t), math.cos(t))
        pts = []
        for x in (.04, .07):
            for r, w in ((.03, .026), (.19, .018)):
                pts += [(c[0] + side * x, c[1] + d[0] * r + n[0] * s * w, c[2] + d[1] * r + n[1] * s * w) for s in (-1, 1)]
        spokes.append((pts, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]))
    v, f = merge(tire, rim, hub, *spokes)
    add("wheel_" + tag, v, f, [RUBBER, ALLOY], c, 0, [0] * len(tire[1]) + [1] * (len(f) - len(tire[1])))
    brake = lathe([(-.05, .03), (-.05, .15), (-.03, .15), (-.03, .03)], side, c, 24)
    add("brake_" + tag, *brake, [DARK], c)

bpy.context.view_layer.update()
lod0 = rvk.meshes()
if a.preview:
    scene = bpy.context.scene
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    cam.location = (4.2, -5.0, 2.3)
    cam.rotation_euler = (Vector((0, 0, .6)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 50
    scene.camera = cam
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.filepath = os.path.abspath(a.preview)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

rvk.make_lods(lod0)
bpy.context.view_layer.update()
report = rvk.inspect(rvk.meshes(), "hero")
rvk.export_unity(a.output)
if a.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.blend), compress=True)
rvk.finish(report, a.report)
