"""Shared kit for baked scenery: surfaces, primitives in Unity metres, Cycles setup and reflection panoramas."""
import math
import os

import bpy
import numpy as np
from mathutils import Vector

import kairo_textures as kt

MATS, VERTS, FACES, FACE_MATS, WEIGHTS = {}, [], [], [], []


def material(name, hex_color, light=0.0):
    """Registers a named surface; `light` makes it glow."""
    m = bpy.data.materials.new("scenery_" + name)
    m.use_nodes = True
    srgb = [int(hex_color[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    rgba = [c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in srgb] + [1]
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = rgba
    b.inputs["Roughness"].default_value = 1
    b.inputs["Specular IOR Level"].default_value = 0
    if light:
        b.inputs["Emission Color"].default_value = rgba
        b.inputs["Emission Strength"].default_value = light
    MATS[name] = len(MATS)
    bpy.data.materials[m.name]["slot"] = MATS[name]
    return name


TRANSFORM = [1, 0, 0]                                      # x sign, x offset, z offset
DENSITY = [1.0]                                            # texels per metre, relative


def place(group, flip=1, dx=0.0, dz=0.0, density=1.0):
    TRANSFORM[:], DENSITY[0] = (flip, dx, dz), density
    group()
    TRANSFORM[:] = 1, 0, 0


def emit(verts, faces, mat, keep=None):
    """Adds a closed solid facing outwards; `keep` lists the faces to store."""
    flip, dx, dz = TRANSFORM
    v = np.array([(-(flip * x + dx), -(z + dz), y) for x, y, z in verts])
    c = v.mean(0)
    volume = sum(np.dot(np.cross(v[f[i]] - c, v[f[i + 1]] - c), v[f[0]] - c) for f in faces for i in range(1, len(f) - 1))
    base = len(VERTS)
    VERTS.extend(map(tuple, v))
    WEIGHTS.extend([DENSITY[0]] * len(v))
    for i, f in enumerate(faces):
        if keep is None or i in keep:
            FACES.append([base + k for k in (f if volume > 0 else f[::-1])])
            FACE_MATS.append(MATS[mat])


def box(x0, x1, y0, y1, z0, z1, mat, skip=""):
    """Axis-aligned box. `skip` drops faces nobody sees: b(ottom), k (back, towards the wall), t(op)."""
    v = [(x, y, z) for y in (y0, y1) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
    f = {"b": (0, 1, 2, 3), "t": (7, 6, 5, 4), "k": (4, 5, 1, 0), "r": (5, 6, 2, 1), "f": (6, 7, 3, 2), "l": (7, 4, 0, 3)}
    emit(v, list(f.values()), mat, {i for i, k in enumerate(f) if k not in skip})


def tube(c, axis, r0, r1, half, mat, seg=16, inner=0.0):
    """Cylinder or cone along an axis, radius r0 at -half and r1 at +half; `inner` opens a hole."""
    i = "xyz".index(axis)
    u, w = (i + 1) % 3, (i + 2) % 3
    v = []
    for h, r in ((-half, r0), (half, r1)):
        for rad in ((r, inner) if inner else (r,)):
            for s in range(seg):
                q = list(c)
                t = 2 * math.pi * s / seg
                q[i] += h
                q[u] += rad * math.cos(t)
                q[w] += rad * math.sin(t)
                v.append(q)
    n = seg
    nxt = lambda s: (s + 1) % n
    if inner:
        f = [(s, nxt(s), 2 * n + nxt(s), 2 * n + s) for s in range(n)] + [(n + nxt(s), n + s, 3 * n + s, 3 * n + nxt(s)) for s in range(n)]
        f += [(n + s, n + nxt(s), nxt(s), s) for s in range(n)] + [(2 * n + s, 2 * n + nxt(s), 3 * n + nxt(s), 3 * n + s) for s in range(n)]
    else:
        f = [(s, nxt(s), n + nxt(s), n + s) for s in range(n)] + [tuple(range(n))[::-1], tuple(range(n, 2 * n))]
    emit(v, f, mat)


def prism(profile, z0, z1, mat):
    """Extrudes an (x, y) outline along z."""
    n = len(profile)
    v = [(x, y, z) for z in (z0, z1) for x, y in profile]
    emit(v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n))[::-1], tuple(range(n, 2 * n))], mat)


def world(x, y, z):
    """Blender position of a point given in the current group's Unity coordinates."""
    flip, dx, dz = TRANSFORM
    return -(flip * x + dx), -(z + dz), y


def sweep(points, radii, mat, seg=10):
    """Round tube along a path, with its own radius at every point."""
    pts = [np.array(q, float) for q in points]
    v, up = [], None
    for i, q in enumerate(pts):
        t = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        t /= np.linalg.norm(t)
        if up is None:
            up = np.cross(t, (0, 0, 1) if abs(t[2]) < .9 else (1, 0, 0))
        up = up - t * np.dot(up, t)
        up /= np.linalg.norm(up)
        side = np.cross(t, up)
        r = radii[i] if hasattr(radii, "__len__") else radii
        v += [tuple(q + r * (math.cos(2 * math.pi * s / seg) * up + math.sin(2 * math.pi * s / seg) * side)) for s in range(seg)]
    n = len(pts)
    f = [(i * seg + s, i * seg + (s + 1) % seg, (i + 1) * seg + (s + 1) % seg, (i + 1) * seg + s) for i in range(n - 1) for s in range(seg)]
    emit(v, f + [tuple(range(seg))[::-1], tuple(range((n - 1) * seg, n * seg))], mat)


def lathe(c, axis, profile, mat, seg=20):
    """Solid of revolution from a closed (height along axis, radius) outline."""
    i = "xyz".index(axis)
    u, w = (i + 1) % 3, (i + 2) % 3
    v, n = [], len(profile)
    for h, r in profile:
        for s in range(seg):
            q = list(c)
            q[i] += h
            q[u] += r * math.cos(2 * math.pi * s / seg)
            q[w] += r * math.sin(2 * math.pi * s / seg)
            v.append(q)
    emit(v, [(k * seg + s, k * seg + (s + 1) % seg, (k + 1) % n * seg + (s + 1) % seg, (k + 1) % n * seg + s) for k in range(n) for s in range(seg)], mat)


def text_mask(text, height, width=None):
    """Coverage in [0, 1] of a line of text, rasterised from Blender's built-in font. Row 0 is the bottom."""
    curve = bpy.data.curves.new("text", "FONT")
    curve.body = text
    o = bpy.data.objects.new("text", curve)
    mesh = o.to_mesh()
    mesh.calc_loop_triangles()
    co = np.array([v.co[:2] for v in mesh.vertices])
    tris = [t.vertices[:] for t in mesh.loop_triangles]
    lo, hi = co.min(0), co.max(0)
    ss = 3
    k = height * ss / (hi[1] - lo[1])
    w = int(math.ceil((hi[0] - lo[0]) * k / ss))
    if width and w > width:
        w = width
    px = (co - lo) * (w * ss / (hi[0] - lo[0]), k)
    mask = np.zeros((height * ss, w * ss), np.float32)
    for t in tris:
        p0, p1, p2 = px[list(t)]
        x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(p0, p1), p2)).astype(int), 0)
        x1, y1 = np.ceil(np.maximum(np.maximum(p0, p1), p2)).astype(int) + 1
        gx, gy = np.meshgrid(np.arange(x0, min(x1, w * ss)) + .5, np.arange(y0, min(y1, height * ss)) + .5)
        e = [(b[0] - a[0]) * (gy - a[1]) - (b[1] - a[1]) * (gx - a[0]) for a, b in ((p0, p1), (p1, p2), (p2, p0))]
        inside = ((e[0] >= 0) & (e[1] >= 0) & (e[2] >= 0)) | ((e[0] <= 0) & (e[1] <= 0) & (e[2] <= 0))
        mask[y0:y0 + gx.shape[0], x0:x0 + gx.shape[1]] += inside
    o.to_mesh_clear()
    bpy.data.objects.remove(o)
    return np.clip(mask, 0, 1).reshape(height, ss, w, ss).mean((1, 3))


def build_mesh(name):
    """Turns everything emitted so far into one object and starts an empty one."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(VERTS, [], FACES)
    for m in sorted((m for m in bpy.data.materials if "slot" in m), key=lambda m: m["slot"]):
        mesh.materials.append(m)
    mesh.polygons.foreach_set("material_index", FACE_MATS)
    mesh["density"] = list(WEIGHTS)
    mesh.update()
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    for other in bpy.context.scene.objects:
        other.select_set(other == o)
    bpy.context.view_layer.objects.active = o
    return o


def clear_geometry():
    for store in (VERTS, FACES, FACE_MATS, WEIGHTS):
        store.clear()


def unwrap(o, margin=.0012):
    """Packed box-like projection; texel density follows the weight given to place()."""
    mesh = o.data
    co = np.array([v.co[:] for v in mesh.vertices])
    mesh.vertices.foreach_set("co", (co * np.array(mesh["density"][:])[:, None]).ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margin, area_weight=0, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    mesh.vertices.foreach_set("co", co.ravel())
    mesh.update()


def setup_cycles(samples, gpu, sky, strength):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples, scene.cycles.max_bounces, scene.cycles.diffuse_bounces = samples, 5, 5
    world = scene.world = bpy.data.worlds.new("w")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (*sky, 1), strength
    if gpu:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = gpu
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == gpu
        scene.cycles.device = "GPU"
    return scene


def tone(light, exposure):
    """Soft shoulder instead of clipping."""
    return 1 - np.exp(-np.maximum(light, 0) * exposure)


def bake(o, path, width, height, exposure, passes):
    image = bpy.data.images.new("bake", width, height, alpha=False, float_buffer=True)
    for m in o.data.materials:
        node = m.node_tree.nodes.get("bake") or m.node_tree.nodes.new("ShaderNodeTexImage")
        node.name, node.image = "bake", image
        m.node_tree.nodes.active = node
    for other in bpy.context.scene.objects:
        other.select_set(other == o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.bake(type="COMBINED", pass_filter=passes, margin=4, use_clear=True)
    px = np.empty(width * height * 4, np.float32)
    image.pixels.foreach_get(px)
    return kt.save(path, tone(px.reshape(height, width, 4)[..., :3], exposure))


def baked_material(name, image):
    """Emission of a finished texture: what the unlit game material displays."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    node, glow = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeEmission")
    node.image = image
    links.new(node.outputs[0], glow.inputs[0])
    links.new(glow.outputs[0], next(n for n in nodes if n.type == "OUTPUT_MATERIAL").inputs[0])
    return m


def use_baked(o, name, image):
    o.data.materials.clear()
    o.data.materials.append(baked_material(name, image))
    o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))


def panorama(path, position, exposure, studio=(), contrast=1.0, width=1024):
    """Latitude-longitude view for a Unity cubemap. Image centre is Unity +x, which is Blender -x.

    `studio` adds light panels that exist only in the reflection, as (centre, width, height, strength): they draw the
    highlights that shape the body, like the softboxes of a car photograph.
    """
    scene = bpy.context.scene
    panels = []
    for centre, w, h, strength in studio:
        mesh = bpy.data.meshes.new("panel")
        mesh.from_pydata([(-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0)], [], [(0, 1, 2, 3)])
        m = bpy.data.materials.new("panel")
        m.use_nodes = True
        glow = m.node_tree.nodes.new("ShaderNodeEmission")
        glow.inputs["Strength"].default_value = strength
        m.node_tree.links.new(glow.outputs[0], next(n for n in m.node_tree.nodes if n.type == "OUTPUT_MATERIAL").inputs[0])
        mesh.materials.append(m)
        o = bpy.data.objects.new("panel", mesh)
        o.location = centre
        o.rotation_euler = (Vector(position) - o.location).to_track_quat("Z", "Y").to_euler()
        o.visible_diffuse = o.visible_glossy = o.visible_shadow = False
        scene.collection.objects.link(o)
        panels.append(o)
    cam = bpy.data.objects.new("pano", bpy.data.cameras.new("pano"))
    scene.collection.objects.link(cam)
    cam.data.clip_end = 5000
    cam.data.type, cam.data.panorama_type = "PANO", "EQUIRECTANGULAR"
    cam.location, cam.rotation_euler = position, (math.pi / 2, 0, math.pi / 2)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = width, width // 2
    scene.cycles.use_denoising = True
    scene.render.image_settings.file_format = "OPEN_EXR"
    scene.render.filepath = path + ".exr"
    bpy.ops.render.render(write_still=True)
    shot = bpy.data.images.load(path + ".exr")
    shot.colorspace_settings.name = "Linear Rec.709"
    px = np.empty(width * (width // 2) * shot.channels, np.float32)
    shot.pixels.foreach_get(px)
    kt.save(path, tone(px.reshape(width // 2, width, -1)[..., :3], exposure) ** contrast)
    bpy.data.images.remove(shot)
    os.remove(path + ".exr")
    scene.render.image_settings.file_format = "PNG"
    for o in [cam, *panels]:
        bpy.data.objects.remove(o)
