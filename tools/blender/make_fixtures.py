"""Write validation fixtures from the Kairo FBX: make_fixtures.py -- KAIRO.fbx OUT_DIR"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import rvk_common as rvk

source, out = rvk.script_args()
os.makedirs(out, exist_ok=True)
rvk.clear_scene()
rvk.import_mesh(source)
for o in rvk.meshes():
    if not o.name.endswith("_lod0"):
        bpy.data.objects.remove(o)


def save(name):
    path = os.path.join(out, name)
    if name.endswith(".obj"):
        bpy.ops.wm.obj_export(filepath=path)
    else:
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB")


save("good.obj")
save("good.glb")
for o in rvk.meshes():
    o.data = o.data.copy()
    o.data.flip_normals()
save("bad_normals.glb")
for o in rvk.meshes():
    o.data.flip_normals()
    o.location *= 100
    o.scale = (100, 100, 100)
save("bad_scale.glb")
