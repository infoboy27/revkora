"""Kairo C1 texture atlas: planar UVs shared by every LOD, baked occlusion and drawn lamp detail. No image sources.

Atlas panels are orthographic views of the car at SCALE pixels per metre (bottom-left origin, like UVs):
front and rear at the bottom, side (used by both sides) in the middle, half of the top view above.
"""
import math
import os

import bpy
import numpy as np

SIZE, SCALE, PAD = 2048, 500, 8
Y0, Y1, Z0, Z1, X1 = -2.11, 1.94, .10, 1.49, 1.02
H = round((Z1 - Z0) * SCALE)
SIDE_V, TOP_V = PAD + H + 16, PAD + 2 * H + 32
TIRE_REPEAT = 18


def atlas_uv(points, normal, lamp):
    """UVs for one face in car space. Lamps always use the front or rear view, where their pattern is drawn."""
    ax = np.abs(normal)
    axis = 1 if lamp else int(np.argmax(ax))
    sign = 1.0 if sum(p[0] for p in points) >= 0 else -1.0
    out = []
    for x, y, z in points:
        if axis == 1:
            rear = sum(p[1] for p in points) > 0
            u = (SIZE / 2 if rear else 0) + (min(max(-x if rear else x, -X1 + .004), X1 - .004) + X1) * SCALE + 2
            v = PAD + (z - Z0) * SCALE
        else:
            u = PAD + (y - Y0) * SCALE
            v = SIDE_V + (z - Z0) * SCALE if axis == 0 else TOP_V + max(0, sign * x) * SCALE
        out.append((u / SIZE, v / SIZE))
    return out


def tire_uv(points, pivot):
    """U runs around the wheel, V across it: inner sidewall, tread (0.35 to 0.65), outer sidewall."""
    side = 1 if pivot[0] > 0 else -1
    out, first = [], None
    for x, y, z in points:
        x, y, z = side * (x - pivot[0]), y - pivot[1], z - pivot[2]
        turn = math.atan2(y, z) / (2 * math.pi)
        first = turn if first is None else first
        turn += round(first - turn)
        r = math.hypot(y, z)
        if r > .2949:
            v = .5 + .15 * max(-1, min(1, x / .078))
        else:
            v = .5 + math.copysign(.15 + .35 * (.295 - r) / .08, x)
        out.append((turn * TIRE_REPEAT, v))
    return out


def save(path, rgb):
    """Write linear multipliers as an sRGB PNG."""
    h, w = rgb.shape[:2]
    rgb = np.clip(rgb, 0, 1)
    srgb = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * rgb ** (1 / 2.4) - .055)
    image = bpy.data.images.new(os.path.basename(path), w, h, alpha=False)
    image.pixels.foreach_set(np.dstack([srgb, np.ones((h, w))]).astype(np.float32).ravel())
    image.filepath_raw, image.file_format = path, "PNG"
    image.save()
    return image


def occlusion(objects, folder):
    """Sky visibility of the finished car in each atlas view: white world, white surfaces, no bounces."""
    scene = bpy.context.scene
    white = bpy.data.materials.new("bake_white")
    white.use_nodes = True
    white.node_tree.nodes.clear()
    diffuse, out = white.node_tree.nodes.new("ShaderNodeBsdfDiffuse"), white.node_tree.nodes.new("ShaderNodeOutputMaterial")
    diffuse.inputs[0].default_value = (1, 1, 1, 1)
    white.node_tree.links.new(diffuse.outputs[0], out.inputs[0])
    world = scene.world = bpy.data.worlds.new("bake")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (1, 1, 1, 1), 1
    for o in scene.objects:
        o.hide_render = o not in objects
    scene.view_layers[0].material_override = white
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", 96, True
    scene.cycles.max_bounces, scene.render.film_transparent = 0, True
    scene.render.image_settings.file_format, scene.render.image_settings.color_depth = "OPEN_EXR", "32"
    cam = bpy.data.objects.new("bake_cam", bpy.data.cameras.new("bake_cam"))
    cam.data.type, cam.data.clip_end = "ORTHO", 50
    scene.collection.objects.link(cam)
    scene.camera = cam
    zc, yc, up = (Z0 + Z1) / 2, (Y0 + Y1) / 2, math.pi / 2
    wide, full = round(2 * X1 * SCALE), round((Y1 - Y0) * SCALE)
    half = round(X1 * SCALE)
    views = [((0, -9, zc), (up, 0, 0), wide, H, 2, PAD), ((0, 9, zc), (up, 0, math.pi), wide, H, SIZE // 2 + 2, PAD),
             ((9, yc, zc), (up, 0, up), full, H, PAD, SIDE_V), ((-X1 / 2, yc, 9), (0, 0, up), full, half, PAD, TOP_V)]
    atlas, known = np.ones((SIZE, SIZE)), np.zeros((SIZE, SIZE), bool)
    for i, (loc, rot, w, h, u, v) in enumerate(views):
        cam.location, cam.rotation_euler, cam.data.ortho_scale = loc, rot, max(w, h) / SCALE
        scene.render.resolution_x, scene.render.resolution_y = w, h
        scene.render.filepath = os.path.join(folder, f"bake{i}.exr")
        bpy.ops.render.render(write_still=True)
        image = bpy.data.images.load(scene.render.filepath)
        px = np.empty(w * h * 4, np.float32)
        image.pixels.foreach_get(px)
        px = px.reshape(h, w, 4)
        solid = px[..., 3] > .99
        atlas[v:v + h, u:u + w] = np.where(solid, px[..., 0], 1)
        known[v:v + h, u:u + w] = solid
        bpy.data.images.remove(image)
        os.remove(scene.render.filepath)
    for _ in range(12):                                    # grow edges so filtering and mipmaps never reach background
        total, count = np.zeros_like(atlas), np.zeros_like(atlas)
        for axis, shift in ((0, 1), (0, -1), (1, 1), (1, -1)):
            k = np.roll(known, shift, axis)
            total += np.roll(atlas, shift, axis) * k
            count += k
        new = ~known & (count > 0)
        atlas[new] = total[new] / count[new]
        known |= new
    bpy.data.objects.remove(cam)
    scene.view_layers[0].material_override, scene.render.film_transparent = None, False
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_depth = "8"
    scene.cycles.max_bounces = 12
    for o in scene.objects:
        o.hide_render = False
    return atlas


def polygon_mask(poly, u0):
    """Front or rear (x, z) polygon as an atlas mask."""
    px = np.array([(u0 + (x + X1) * SCALE, PAD + (z - Z0) * SCALE) for x, z in poly])
    gx, gy = np.meshgrid(np.arange(SIZE) + .5, np.arange(PAD + H) + .5)
    hit = np.zeros(gx.shape, bool)
    for (ax, ay), (bx, by) in zip(px, np.roll(px, -1, axis=0)):
        if ay != by:
            hit ^= ((ay > gy) != (by > gy)) & (gx < (bx - ax) * (gy - ay) / (by - ay) + ax)
    full = np.zeros((SIZE, SIZE), bool)
    full[:PAD + H] = hit
    return full


def car_atlas(objects, tail_lamps, front_lamps, path):
    shade = np.clip(occlusion(objects, os.path.dirname(path)), 0, 1) ** 1.25
    shade = .12 + .88 * shade
    z = (np.arange(SIZE) - SIDE_V) / SCALE + Z0                 # light road film on the sills
    film = np.ones(SIZE)
    film[SIDE_V:SIDE_V + H] = .84 + .16 * np.clip((z[SIDE_V:SIDE_V + H] - .20) / .28, 0, 1)
    film[:PAD + H] = .84 + .16 * np.clip(((np.arange(PAD + H) - PAD) / SCALE + Z0 - .20) / .28, 0, 1)
    shade *= film[:, None]
    u, v = np.meshgrid(np.arange(SIZE), np.arange(SIZE))
    for poly in tail_lamps:                                # ribbed lens, brighter towards the top
        m = polygon_mask(poly, SIZE // 2 + 2)
        rib = .60 + .40 * np.abs(np.sin(math.pi * (u + v * .35) / 9)) ** .7
        low, high = v[m].min(), v[m].max()
        shade = np.where(m, rib * (.65 + .35 * (v - low) / max(high - low, 1)), shade)
    for poly in front_lamps:                               # light guide split into cells
        m = polygon_mask(poly, 2)
        shade = np.where(m, np.where(u % 14 < 2, .55, 1), shade)
    return save(path, np.repeat(shade[..., None], 3, 2))


def tire(path):
    """Original tread: three grooves, slanted shoulder blocks and plain ribbed sidewalls."""
    n = 256
    u, v = np.meshgrid((np.arange(n) + .5) / n, (np.arange(n) + .5) / n)
    d = np.abs(v - .5)
    tone = np.full((n, n), .62)
    tread = d < .15
    tone[tread] = .80
    groove = (d < .010) | (np.abs(d - .062) < .009)
    slant = (np.mod(u * 2 + d * 7, 1) < .16) & (d > .071)
    sipe = (np.mod(u * 4 - (v - .5) * 9, 1) < .07) & (d < .053)
    tone[tread & (groove | slant)] = .16
    tone[tread & sipe & ~groove] = .40
    wall = ~tread
    tone[wall & (d < .215) & (np.mod(u * 12, 1) < .35)] = .46
    tone[wall & (np.abs(d - .235) < .006)] = .95
    tone[wall & (np.abs(d - .43) < .008)] = .95
    return save(path, np.repeat(tone[..., None], 3, 2))
