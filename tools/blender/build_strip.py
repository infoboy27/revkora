"""Generate the original REVKORA night strip: repeating modules with surfaces and light baked into textures.

blender --background --factory-startup --python-exit-code 1 --python build_strip.py -- OUT.fbx --textures DIR [--samples 128] [--gpu HIP] [--preview PNG]
Coordinates are Unity metres: x right, y up, z down the track. Road and verge repeat every 50 m, the yard every 150 m.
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
import kairo_textures as kt
import rvk_common as rvk
import rvk_scenery as kit
from rvk_scenery import box, material, place, prism, tube

p = argparse.ArgumentParser(prog="build_strip.py")
p.add_argument("output")
p.add_argument("--textures", required=True)
p.add_argument("--samples", type=int, default=128)
p.add_argument("--preview")
p.add_argument("--gpu", choices=["HIP", "CUDA", "OPTIX", "ONEAPI"])
p.add_argument("--reflection-only", action="store_true", help="refresh just the car reflection")
p.add_argument("--report")
a = p.parse_args(rvk.script_args())
rvk.clear_scene()
out = os.path.abspath(a.textures)
HAZE, ZENITH = np.array([.030, .040, .062]), np.array([.0035, .0050, .0095])     # linear; Unity fog and clear colour match
rng = np.random.default_rng(1987)

SURFACES = {"asphalt": (gm.asphalt,), "gravel": (gm.gravel,), "cast": (gm.cast,),
            "sheet": (gm.sheet, "#56616B", "#2A2F34", .30), "sheet_warm": (gm.sheet, "#7A6A58", "#3A3027", .30), "roof": (gm.sheet, "#30363D", "#1C2024", .5),
            "door": (gm.sheet, "#8B9299", "#4D5154", .25, 1), "blocks": (gm.blocks, ("#4A5158", "#565E66", "#2A2F34")),
            "orange": (gm.painted, "#F97316"), "pole": (gm.painted, "#59636D"), "dark": (gm.painted, "#20262D"),
            "box_orange": (gm.sheet, "#C4571A", "#57270F", .28), "box_ice": (gm.sheet, "#8FA3B2", "#4B5258", .28), "box_green": (gm.sheet, "#2A7A5C", "#1B3A2F", .28),
            "rubber": (gm.rubber,)}
for name, (build, *args) in SURFACES.items():
    material(name, "#808080")
    build(bpy.data.materials["scenery_" + name], *args)
LAMP, WARM, COOL = material("lamp", "#EAF2FF", 9), material("window_warm", "#FFC27A", 1.5), material("window_cool", "#BFD8F2", 1.0)
ICE = material("ice", "#D6E4EF")


def road():
    box(-5.25, 5.25, -.1, 0, -25, 25, "asphalt", "bkfrl")


def barrier(x, flip):
    shape = [(-.30, -.05), (.30, -.05), (.30, .08), (.13, .30), (.08, .82), (-.08, .82), (-.13, .30), (-.30, .08)]
    for k in range(10):
        prism([(x + flip * u, v) for u, v in shape], -24.97 + k * 5, -20.03 + k * 5, "cast")
        # Connector: without it the floodlight shines through the joint and draws a bright line on the gravel.
        prism([(x + flip * u * .8, v * .97 + .002) for u, v in shape], -25 + k * 5, -24.97 + k * 5, "dark")
        prism([(x + flip * u * .8, v * .97 + .002) for u, v in shape], -20.03 + k * 5, -20 + k * 5, "dark")


def verge():
    box(-16, -5.25, -.1, -.03, -25, 25, "gravel", "bkfrl")
    box(5.25, 12, -.1, -.03, -25, 25, "gravel", "bkfrl")
    barrier(-5.65, 1)
    barrier(5.65, -1)
    box(-8.35, -7.65, -.05, .35, -.35, .35, "cast", "b")                  # lamp post on a footing
    tube((-8, 4.2, 0), "y", .13, .08, 3.9, "pole", 10)
    box(-8.05, -6.7, 8.02, 8.12, -.05, .05, "pole")
    for dz in (-.75, 0, .75):
        box(-7.15, -6.45, 7.86, 8.04, dz - .28, dz + .28, "dark", "b")
        box(-7.10, -6.50, 7.85, 7.86, dz - .24, dz + .24, LAMP, "t")
    box(-6.95, -6.85, 7.98, 8.10, -1.0, 1.0, "pole")
    for z in np.arange(-22.5, 25, 5):                                     # fence behind the barrier
        box(-10.04, -9.96, 0, 2.1, z - .04, z + .04, "pole", "b")
    for y in (.25, 1.15, 2.05):
        box(-10.02, -9.98, y, y + .05, -25, 25, "pole", "kf")
    box(-5.72, -5.58, .82, 1.45, -.06, .06, "pole", "b")                  # distance board
    box(-5.95, -5.35, 1.0, 1.42, -.09, -.06, "orange")
    for k in range(3):                                                    # tire stacks at the foot of the fence
        for j in range(3):
            tube((-9.2 + (k % 2) * .1, .09 + j * .2, 12 + k * .72), "y", .31, .31, .1, "rubber", 14, .18)


def warehouse(x1, z0, z1, h, skin, lit):
    x0 = x1 - 16
    box(x0, x1, -.1, 1.1, z0, z1, "blocks", "b")
    box(x0, x1, 1.1, h, z0, z1, skin, "bt")
    ridge = h + 2.0
    prism([(x0 - .4, h), (x1 + .4, h), ((x0 + x1) / 2, ridge)], z0 - .4, z1 + .4, "roof")
    n = int((z1 - z0) // 9)
    for k in range(n):
        c = z0 + (k + .5) * (z1 - z0) / n
        if k % 2 == 0:
            box(x1, x1 + .06, -.1, 4.0, c - 2.1, c + 2.1, "door", "l")
            box(x1, x1 + .12, 4.0, 4.2, c - 2.3, c + 2.3, "orange", "l")
            box(x1, x1 + .7, 4.75, 4.9, c - .25, c + .25, "dark", "l")     # wall lamp above each door
            box(x1 + .25, x1 + .65, 4.73, 4.75, c - .2, c + .2, LAMP, "t")
        for j in range(3):
            w = c - 2.4 + j * 1.7
            glow = WARM if rng.random() < lit else "dark"
            box(x1, x1 + .04, h - 1.5, h - .6, w, w + 1.3, glow, "l")


def container(x, y, z, skin, along=True):
    lx, lz = (1.22, 3.05) if along else (3.05, 1.22)
    box(x - lx, x + lx, y, y + 2.6, z - lz, z + lz, skin, "b")
    for sx in (-1, 1):
        for sz in (-1, 1):
            cx, cz = x + sx * lx, z + sz * lz
            box(cx - .07, cx + .07, y, y + 2.62, cz - .07, cz + .07, "dark", "b")


def yard():
    warehouse(-22, -72, -28, 7.0, "sheet", .45)
    warehouse(-27, -14, 20, 9.5, "sheet_warm", .6)
    warehouse(-21, 42, 72, 6.2, "sheet", .3)
    for x, y, z, skin, along in ((-20, 0, -18, "box_orange", 1), (-20, 2.6, -18.4, "box_ice", 1), (-23, 0, -21, "box_green", 1), (-19, 0, 27, "box_ice", 1),
                                 (-19.3, 0, 34, "box_orange", 1), (-19, 2.6, 30.5, "box_green", 1), (-23.5, 0, 31, "box_orange", 0),
                                 (24, 0, -40, "box_ice", 0), (27, 0, 12, "box_orange", 1), (27, 2.6, 12.5, "box_green", 1), (22, 0, 55, "box_green", 1)):
        container(x, y, z, skin, along)
    for z in (36.5,):                                                      # water tower between the blocks
        tube((-31, 11, z), "y", 2.6, 2.6, 2.0, "sheet", 20)
        tube((-31, 13.7, z), "y", 2.7, .3, .7, "roof", 20)
        for sx in (-1, 1):
            for sz in (-1, 1):
                box(-31 + sx * 1.8 - .12, -31 + sx * 1.8 + .12, 0, 9.1, z + sz * 1.8 - .12, z + sz * 1.8 + .12, "pole", "b")


def yard_ground():
    box(-60, -16, -.1, -.03, -75, 75, "gravel", "bkfrl")
    box(12, 45, -.1, -.03, -75, 75, "gravel", "bkfrl")


def far_ground():
    box(-420, -60, -.1, -.03, -75, 75, "gravel", "bkfrl")
    box(45, 300, -.1, -.03, -75, 75, "gravel", "bkfrl")


def sky_texture(path, w=4096, h=512):
    """Half a turn of night sky: haze over the city, lit windows, a few stars. Repeats sideways. Rows run bottom to top, 20 degrees."""
    e = np.linspace(0, 1, h)[:, None]
    glow = np.exp(-e * 5.0)
    rows = ZENITH + (HAZE - ZENITH) * glow[..., None]
    img = np.repeat(rows, w, 1) + 0
    for _ in range(420):
        y, x = rng.integers(int(h * .35), h), rng.integers(0, w)
        img[y, x] += rng.uniform(.02, .22)
    for layer, (count, tall, shade, lit) in enumerate(((95, 120, .62, .10), (70, 84, .34, .22))):
        for _ in range(count):
            bw, bh = int(rng.integers(26, 96)), int(tall * rng.uniform(.25, 1) ** 1.5) + 12
            x0 = int(rng.integers(0, w))
            cols = np.arange(x0, x0 + bw) % w
            img[:bh, cols] = HAZE * shade * (1 - .25 * np.linspace(0, 1, bh))[:, None, None]
            for wy in range(5, bh - 4, 6):
                for wx in range(3, bw - 4, 5):
                    if rng.random() < lit:
                        c = np.array([.42, .27, .12]) if rng.random() < .7 else np.array([.20, .28, .36])
                        img[wy:wy + 3, cols[wx:wx + 2]] = c * rng.uniform(.35, 1)
            if bh > tall * .75:                                            # aviation light
                img[bh:bh + 2, cols[bw // 2:bw // 2 + 2]] = (.55, .05, .03)
    low = np.clip(1 - e * 22, 0, 1)[..., None]
    return kt.save(path, img * (1 - low) + HAZE * low)


def sky_ring(image, radius=1300.0, segments=48):
    verts, faces, uvs = [], [], []
    top = radius * math.tan(math.radians(20))
    for s in range(segments):
        quad = []
        for k, v in ((s, 0), (s + 1, 0), (s + 1, 1), (s, 1)):
            t = 2 * math.pi * k / segments
            quad.append(len(verts))
            verts.append((radius * math.cos(t), radius * math.sin(t) - 200, -14 + v * (top + 14)))
            uvs.append((2 * k / segments, v))
        faces.append(quad)
    mesh = bpy.data.meshes.new("rvk_strip_sky")
    mesh.from_pydata(verts, [], faces)
    layer = mesh.uv_layers.new()
    for loop in mesh.loops:
        layer.data[loop.index].uv = uvs[loop.vertex_index]
    o = bpy.data.objects.new("rvk_strip_sky", mesh)
    bpy.context.scene.collection.objects.link(o)
    mesh.materials.append(kit.baked_material("rvk_strip_sky", image))
    return o


parts = {}
place(road)
parts["road"] = kit.build_mesh("rvk_strip_road")
kit.clear_geometry()
place(verge)
parts["verge"] = kit.build_mesh("rvk_strip_verge")
kit.unwrap(parts["verge"], .004)
kit.clear_geometry()
place(yard)
place(yard_ground, density=.45)
place(far_ground, density=.06)
parts["yard"] = kit.build_mesh("rvk_strip_yard")
kit.unwrap(parts["yard"], .004)
layer = parts["road"].data.uv_layers.new()
for loop in parts["road"].data.loops:
    x, y, _ = parts["road"].data.vertices[loop.vertex_index].co
    layer.data[loop.index].uv = ((x + 5.25) / 10.5, (y + 25) / 50)

scene = kit.setup_cycles(a.samples, a.gpu, (.35, .48, .85), .17)
scene.cycles.sample_clamp_indirect = 3
copies = []


def repeat(o, offsets):
    for dz in offsets:
        c = o.copy()
        c.location.y = -dz
        scene.collection.objects.link(c)
        copies.append(c)


repeat(parts["road"], (-100, -50, 50, 100, 150, 200))
repeat(parts["verge"], (-100, -50, 50, 100, 150, 200))
repeat(parts["yard"], (-150, 150, 300))
for k in range(-3, 6):                                                    # floodlights aimed across both lanes
    lamp = bpy.data.objects.new("flood", bpy.data.lights.new("flood", "AREA"))
    lamp.data.shape, lamp.data.size, lamp.data.size_y = "RECTANGLE", .6, 2
    lamp.data.energy, lamp.data.color, lamp.data.spread = 1500, (.86, .93, 1), math.radians(130)
    lamp.location = (6.8, -50 * k, 7.8)
    lamp.rotation_euler = (Vector((-1.5, -50 * k, 0)) - lamp.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(lamp)
    copies.append(lamp)
for m in (-1, 0, 1):                                                      # warm wall lamps over the warehouse doors
    for x1, zs in ((-22, (-66.5, -44.5)), (-27, (-8.3, 14.3)), (-21, (47, 67))):
        for z in zs:
            lamp = bpy.data.objects.new("wall", bpy.data.lights.new("wall", "SPOT"))
            lamp.data.energy, lamp.data.color, lamp.data.spot_size = 700, (1, .74, .45), math.radians(140)
            lamp.location = (-(x1 + .5), -(z + 150 * m), 4.7)
            scene.collection.objects.link(lamp)
            copies.append(lamp)

EXPOSURE = 1.75
DIFFUSE = {"EMIT", "DIRECT", "INDIRECT", "DIFFUSE"}
sky = sky_ring(sky_texture(os.path.join(out, "rvk_strip_sky.png")))
sizes = {"road": (1024, 4096), "verge": (2048, 2048), "yard": (2048, 2048)}
ambient = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND").inputs[1]
fill, ambient.default_value = ambient.default_value, .012                 # the real night sky, not the bake fill
kit.panorama(os.path.join(out, "rvk_strip_reflection.png"), (-1.0, -12, 1.0), EXPOSURE,
             [((-14, -14, 6), 36, 2.4, .9), ((9, -14, 9), 32, 2.6, 1.2), ((-2, 14, 6.5), 16, 2.4, .8), ((-1, -12, 14), 7, 30, .25)], 1.1)
if a.reflection_only:
    sys.exit(0)
ambient.default_value = fill
images = {part: kit.bake(o, os.path.join(out, f"rvk_strip_{part}.png"), *sizes[part], EXPOSURE, DIFFUSE) for part, o in parts.items()}
for part, o in parts.items():
    kit.use_baked(o, "rvk_strip_" + part, images[part])
if a.preview:
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    cam.location = (-7.6, 6.5, 2.1)
    cam.rotation_euler = (Vector((-2.4, -1.5, .8)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.sensor_fit, cam.data.angle, cam.data.clip_end = "VERTICAL", math.radians(45), 3000
    scene.camera, scene.cycles.samples, scene.cycles.use_denoising = cam, 16, False
    scene.render.resolution_x, scene.render.resolution_y = 1440, 720
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = os.path.abspath(a.preview)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
for c in copies:
    bpy.data.objects.remove(c)
rvk.export_unity(a.output)
tris = {part: sum(len(q.vertices) - 2 for q in o.data.polygons) for part, o in {**parts, "sky": sky}.items()}
rvk.finish({"tris": tris, "errors": [f"{k} exceeds its triangle budget" for k, v in tris.items() if v > 5000]}, a.report)
