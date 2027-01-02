"""Validate an FBX/OBJ/GLB and optionally export it for Unity.

blender --background --factory-startup --python-exit-code 1 --python process_asset.py -- INPUT
    [--kind hero|rival|prop] [--report out.json] [--export out.fbx] [--scale S] [--rotate-z DEG] [--lods]
    [--recalc-normals] [--center-wheel-pivots]   (OBJ stores no pivots, so split wheels need the last one)
Source files are never modified. Corrections are explicit: nothing is rescaled or rotated silently.
"""
import argparse
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
from mathutils import Matrix, Vector

import rvk_common as rvk

p = argparse.ArgumentParser(prog="process_asset.py")
p.add_argument("input")
p.add_argument("--kind", choices=rvk.LOD_BUDGET, default="hero")
p.add_argument("--report")
p.add_argument("--export")
p.add_argument("--scale", type=float, default=1.0)
p.add_argument("--rotate-z", type=float, default=0.0)
p.add_argument("--recalc-normals", action="store_true")
p.add_argument("--center-wheel-pivots", action="store_true")
p.add_argument("--lods", action="store_true")
a = p.parse_args(rvk.script_args())

rvk.clear_scene()
rvk.import_mesh(os.path.abspath(a.input))
fix = Matrix.Rotation(math.radians(a.rotate_z), 4, "Z") @ Matrix.Scale(a.scale, 4)
for o in rvk.meshes():
    # Bake rotation/scale into the mesh while keeping each part's pivot.
    world = fix @ o.matrix_world
    pivot = Matrix.Translation(world.translation)
    o.data = o.data.copy()
    o.parent = None
    o.data.transform(pivot.inverted() @ world)
    if world.determinant() < 0:
        o.data.flip_normals()
    o.matrix_world = pivot
    if a.center_wheel_pivots and "wheel_" in o.name:
        # Read vertices: bound_box is stale until the next depsgraph update.
        lo, hi = ([f(v.co[i] for v in o.data.vertices) for i in range(3)] for f in (min, max))
        centre = Vector([(lo[i] + hi[i]) / 2 for i in range(3)])
        o.data.transform(Matrix.Translation(-centre))
        o.matrix_world = Matrix.Translation(pivot.translation + centre)
    if a.recalc_normals:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        # Weld split vertices first, otherwise each loose face is recalculated on its own.
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(o.data)
        if "custom_normal" in o.data.attributes:
            o.data.attributes.remove(o.data.attributes["custom_normal"])
        bm.free()
bpy.context.view_layer.update()
if a.lods:
    rvk.make_lods([o for o in rvk.meshes() if "_lod" not in o.name])
    bpy.context.view_layer.update()

report = rvk.inspect(rvk.meshes(), a.kind)
report["source"] = os.path.basename(a.input)
if a.export and not report["errors"]:
    rvk.export_unity(a.export)
rvk.finish(report, a.report)
