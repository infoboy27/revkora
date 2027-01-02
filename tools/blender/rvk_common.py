"""Shared Blender helpers: import, validation, LOD and Unity export. Run through `blender --background`."""
import json
import os
import sys

import bmesh
import bpy
from mathutils import Vector

# Kairo-class cars are checked in metres; Blender front is -Y, which exports to Unity +Z.
LOD_BUDGET = {"hero": [50000, 25000, 10000], "rival": [25000, 12000, 5000], "prop": [3000, 1000, 500]}


def script_args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    unit = bpy.context.scene.unit_settings
    unit.system, unit.scale_length = "METRIC", 1.0


def import_mesh(path):
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=path)
    elif ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    else:
        raise ValueError(f"Unsupported format: {ext} (use FBX, OBJ or GLB)")
    bpy.context.view_layer.update()


def meshes():
    return [o for o in bpy.context.scene.objects if o.type == "MESH"]


def bounds(objects):
    pts = [o.matrix_world @ Vector(c) for o in objects for c in o.bound_box]
    return ([min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)])


def material_report(mat):
    bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if mat.node_tree else None
    images = []
    for node in (mat.node_tree.nodes if mat.node_tree else []):
        if node.type == "TEX_IMAGE" and node.image:
            images.append({"name": node.image.name, "size": list(node.image.size),
                           "colorspace": node.image.colorspace_settings.name})
    return {"name": mat.name, "pbr": bsdf is not None, "textures": images}


def inspect(objects, kind):
    errors, warnings, parts = [], [], []
    total = 0
    for o in objects:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        tris = sum(len(f.verts) - 2 for f in bm.faces)
        # glTF splits vertices at hard edges, which would hide inverted closed shells. Weld this copy only.
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5 * max(1.0, max(o.dimensions)))
        boundary = sum(1 for e in bm.edges if e.is_boundary)
        non_manifold = sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
        flipped = sum(1 for e in bm.edges if e.is_manifold and not e.is_contiguous)
        degenerate = sum(1 for f in bm.faces if f.calc_area() < 1e-10)
        closed = boundary == 0 and non_manifold == 0
        inward = closed and len(bm.faces) > 0 and bm.calc_volume(signed=True) < 0
        bm.free()
        # LOD1+ objects are alternates of LOD0, so only LOD0 counts towards the budget.
        if "_lod" not in o.name or o.name.endswith("_lod0"):
            total += tris
        if tris == 0:
            errors.append(f"{o.name}: no faces")
        if any(abs(s - 1) > 1e-4 for s in o.scale):
            errors.append(f"{o.name}: unapplied scale {[round(s, 4) for s in o.scale]}")
        if flipped or inward:
            errors.append(f"{o.name}: inconsistent or inward normals")
        if degenerate:
            warnings.append(f"{o.name}: {degenerate} degenerate faces")
        if non_manifold:
            warnings.append(f"{o.name}: {non_manifold} non-manifold edges")
        if not o.data.uv_layers:
            warnings.append(f"{o.name}: no UV0")
        if not any(o.data.materials):
            errors.append(f"{o.name}: no material")
        parts.append({"name": o.name, "tris": tris, "pivot": [round(v, 4) for v in o.matrix_world.translation],
                      "open_edges": boundary})
    if not objects:
        errors.append("no meshes found")
        return {"errors": errors, "warnings": warnings}
    lo, hi = bounds(objects)
    size = [hi[i] - lo[i] for i in range(3)]
    if kind in ("hero", "rival"):
        if not (3.0 <= size[1] <= 5.5 and 1.4 <= size[0] <= 2.2 and 1.0 <= size[2] <= 2.0):
            errors.append(f"vehicle size {[round(s, 2) for s in size]} m is implausible; check scale and axes (length must be Y)")
        if abs(lo[2]) > 0.03:
            errors.append(f"tires must touch Z=0, lowest point is {lo[2]:.3f} m")
        if abs(lo[0] + hi[0]) > 0.05:
            warnings.append("vehicle is not centred on X=0")
        for o in (o for o in objects if "wheel_" in o.name):
            wlo, whi = bounds([o])
            centre = [(wlo[i] + whi[i]) / 2 for i in range(3)]
            if (Vector(centre) - o.matrix_world.translation).length > 0.01:
                errors.append(f"{o.name}: pivot is not at the axle centre")
    if total > LOD_BUDGET[kind][0]:
        errors.append(f"{total} triangles exceeds the {kind} LOD0 budget of {LOD_BUDGET[kind][0]}")
    mats = {m.name: m for o in objects for m in o.data.materials if m}
    reports = [material_report(m) for m in mats.values()]
    warnings += [f"material {m['name']}: not Principled PBR" for m in reports if not m["pbr"]]
    return {"kind": kind, "size_m": [round(s, 4) for s in size], "lod0_tris": total, "parts": parts,
            "materials": reports, "errors": errors, "warnings": warnings}


def make_lods(objects, ratios=(0.5, 0.2)):
    created = []
    for o in objects:
        base = o.name[:-5] if o.name.endswith("_lod0") else o.name
        o.name = base + "_lod0"
        for level, ratio in enumerate(ratios, 1):
            dup = o.copy()
            dup.data = o.data.copy()
            dup.name = f"{base}_lod{level}"
            bpy.context.scene.collection.objects.link(dup)
            # Boxes of a few dozen triangles collapse into flat or inverted shells; keep them as they are.
            if sum(len(p.vertices) - 2 for p in dup.data.polygons) > 100:
                mod = dup.modifiers.new("decimate", "DECIMATE")
                mod.ratio = ratio
                apply_modifiers(dup)
            created.append(dup)
    return created


def apply_modifiers(obj):
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    obj.modifiers.clear()
    obj.data = mesh


def export_unity(path):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=path, object_types={"MESH", "EMPTY"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def finish(report, path=None):
    text = json.dumps(report, indent=2)
    print(text)
    if path:
        with open(path, "w", encoding="utf-8") as f:
            f.write(text + "\n")
    sys.stdout.flush()
    sys.exit(1 if report["errors"] else 0)
