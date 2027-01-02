"""REVKORA cup trophy: the brand mark on a tapered column. Front -Y, metres.

blender --background --python build_trophy.py -- OUT.fbx [--preview PNG]
"""
import argparse
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rvk_common import clear_scene, script_args  # noqa: E402

# Corners of Branding/revkora-mark-primary-1024.png, in pixels.
STEM = [(47, 539), (345, 203), (545, 203), (597, 147), (249, 147), (334, 51), (702, 51), (750, 104), (625, 245), (600, 265), (575, 271), (421, 276), (196, 539)]
BLADE = [(243, 537), (445, 309), (577, 302), (600, 295), (628, 276), (844, 60), (980, 58), (675, 363), (819, 534), (655, 534), (538, 401), (383, 537)]
WIDE, COLUMN = .32, .30

p = argparse.ArgumentParser()
p.add_argument("out")
p.add_argument("--preview")
a = p.parse_args(script_args())
clear_scene()


def material(name, color, metallic, rough):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value = metallic, rough
    return m


METAL, ACCENT, BASE = material("rvk_trophy_metal", (.9, .6, .2), .8, .25), material("rvk_trophy_accent", (.67, .77, .86), .3, .3), material("rvk_trophy_base", (.012, .015, .02), .3, .3)
parts = []


def prism(points, depth, bevel, mat):
    """Extrudes an outline drawn in X and Z, with a small chamfer."""
    curve = bpy.data.curves.new("outline", "CURVE")
    curve.dimensions, curve.fill_mode = "2D", "BOTH"
    curve.extrude, curve.bevel_depth, curve.bevel_resolution, curve.offset = depth / 2 - bevel, bevel, 0, -bevel
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for q, (x, z) in zip(spline.points, points):
        q.co = (x, z, 0, 1)
    spline.use_cyclic_u = True
    o = bpy.data.objects.new("part", curve)
    bpy.context.collection.objects.link(o)
    o.rotation_euler = (math.pi / 2, 0, 0)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    mesh.transform(o.matrix_world)
    bpy.data.objects.remove(o)
    solid = bpy.data.objects.new("part", mesh)
    bpy.context.collection.objects.link(solid)
    mesh.materials.clear()
    mesh.materials.append(mat)
    parts.append(solid)


def block(z0, z1, wide0, wide1, deep0, deep1, mat):
    v = [(sx * w / 2, sy * d / 2, z) for z, w, d in ((z0, wide0, deep0), (z1, wide1, deep1)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    f = [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, (i + 1) % 4 + 4, i + 4) for i in range(4)]
    mesh = bpy.data.meshes.new("block")
    mesh.from_pydata(v, [], f)
    mesh.materials.append(mat)
    o = bpy.data.objects.new("block", mesh)
    bpy.context.collection.objects.link(o)
    parts.append(o)


block(0, .035, .30, .29, .17, .16, BASE)
block(.035, .050, .27, .27, .145, .145, METAL)
block(.050, COLUMN - .012, .25, .17, .125, .085, BASE)
block(COLUMN - .012, COLUMN, .19, .19, .10, .10, METAL)
scale = WIDE / (980 - 47)
for outline, mat in ((STEM, ACCENT), (BLADE, METAL)):
    # The feet sink slightly into the collar so the mark never floats.
    prism([((x - 433) * scale, COLUMN - .003 + (539 - y) * scale) for x, y in outline], .05, .004, mat)

bpy.ops.object.select_all(action="DESELECT")
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = parts[1]
bpy.ops.object.join()
trophy = bpy.context.view_layer.objects.active
trophy.name = trophy.data.name = "rvk_trophy"
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.mode_set(mode="OBJECT")
trophy.data.calc_loop_triangles()
print("trophy tris", len(trophy.data.loop_triangles), "size", [round(x, 3) for x in trophy.dimensions], [m.name for m in trophy.data.materials])
bpy.ops.export_scene.fbx(filepath=a.out, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False)

if a.preview:
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.world = bpy.data.worlds.new("w")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (.35, .38, .42, 1)
    light = bpy.data.objects.new("key", bpy.data.lights.new("key", "AREA"))
    light.location, light.rotation_euler, light.data.energy, light.data.size = (-.8, -1.2, 1.4), (.9, 0, -.6), 30, 1
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.location, cam.rotation_euler, cam.data.lens = (.35, -1.25, .42), (1.45, 0, .27), 60
    for o in (light, cam):
        bpy.context.collection.objects.link(o)
    scene.camera, scene.render.filepath = cam, os.path.abspath(a.preview)
    scene.render.resolution_x, scene.render.resolution_y = 700, 700
    bpy.ops.render.render(write_still=True)
