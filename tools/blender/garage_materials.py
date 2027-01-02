"""Procedural workshop surfaces built from Blender nodes. Positions are world metres; no image sources."""
import bpy


def linear(hex_color):
    srgb = [int(hex_color[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in srgb] + [1]


class Nodes:
    """Short helpers over one material's node tree. Values are sockets or numbers."""

    def __init__(self, mat):
        self.tree = mat.node_tree
        self.bsdf = next(n for n in self.tree.nodes if n.type == "BSDF_PRINCIPLED")
        self.geo = self.tree.nodes.new("ShaderNodeNewGeometry")
        self.pos = self.geo.outputs["Position"]

    def put(self, socket, value):
        if hasattr(value, "links"):
            self.tree.links.new(value, socket)
        else:
            socket.default_value = value

    def math(self, op, a, b=0.0, c=0.0, clamp=False):
        n = self.tree.nodes.new("ShaderNodeMath")
        n.operation, n.use_clamp = op, clamp
        for s, v in zip(n.inputs, (a, b, c)):
            self.put(s, v)
        return n.outputs[0]

    def vec(self, op, a, b):
        n = self.tree.nodes.new("ShaderNodeVectorMath")
        n.operation = op
        self.put(n.inputs[0], a)
        self.put(n.inputs[1], b)
        return n.outputs["Value" if op in ("DOT_PRODUCT", "DISTANCE") else "Vector"]

    def noise(self, scale, detail=4, stretch=(1, 1, 1)):
        n = self.tree.nodes.new("ShaderNodeTexNoise")
        self.put(n.inputs["Vector"], self.vec("MULTIPLY", self.pos, stretch))
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = scale, detail
        return n.outputs[0]

    def ramp(self, value, lo, hi, out_lo=0.0, out_hi=1.0):
        n = self.tree.nodes.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        for s, v in zip(n.inputs, (value, lo, hi, out_lo, out_hi)):
            self.put(s, v)
        return n.outputs[0]

    def mix(self, factor, a, b):
        n = self.tree.nodes.new("ShaderNodeMix")
        n.data_type = "RGBA"
        socks = {s.identifier: s for s in n.inputs}
        self.put(socks["Factor_Float"], factor)
        self.put(socks["A_Color"], a)
        self.put(socks["B_Color"], b)
        return next(s for s in n.outputs if s.identifier == "Result_Color")

    def split(self):
        n = self.tree.nodes.new("ShaderNodeSeparateXYZ")
        self.put(n.inputs[0], self.pos)
        return n.outputs

    def bump(self, height, distance, strength=1.0):
        n = self.tree.nodes.new("ShaderNodeBump")
        n.inputs["Strength"].default_value, n.inputs["Distance"].default_value = strength, distance
        self.put(n.inputs["Height"], height)
        self.put(self.bsdf.inputs["Normal"], n.outputs[0])

    def edges(self, radius=.02):
        """1 on convex or concave edges, from the difference between bevelled and real normals."""
        n = self.tree.nodes.new("ShaderNodeBevel")
        n.samples, n.inputs["Radius"].default_value = 6, radius
        return self.math("SUBTRACT", 1, self.vec("DOT_PRODUCT", n.outputs[0], self.geo.outputs["Normal"]), clamp=True)

    def finish(self, color, roughness, metallic=0.0, specular=.5):
        for name, v in (("Base Color", color), ("Roughness", roughness), ("Metallic", metallic), ("Specular IOR Level", specular)):
            self.put(self.bsdf.inputs[name], v)


def concrete(mat):
    """Sealed workshop floor: cloudy tone, pores, hairline cracks, oil stains and two curved tire tracks."""
    n = Nodes(mat)
    color = n.mix(n.ramp(n.noise(.9, 6), .32, .68), linear("#565A5D"), linear("#8A8E8F"))
    color = n.mix(n.ramp(n.noise(7, 5), .35, .75, 0, .45), color, linear("#A3A5A2"))
    color = n.mix(n.ramp(n.noise(42, 2), .56, .70, 0, .5), color, linear("#3E4143"))
    cell = n.tree.nodes.new("ShaderNodeTexVoronoi")
    cell.feature, cell.inputs["Scale"].default_value = "DISTANCE_TO_EDGE", .42
    wobble = n.tree.nodes.new("ShaderNodeTexNoise")
    wobble.inputs["Scale"].default_value = 2.2
    n.put(wobble.inputs["Vector"], n.pos)
    n.put(cell.inputs["Vector"], n.vec("ADD", n.pos, n.vec("MULTIPLY", wobble.outputs[1], (.55, .55, 0))))
    crack = n.math("MULTIPLY", n.ramp(cell.outputs["Distance"], .0015, .006, 1, 0), n.ramp(n.noise(.6, 2), .50, .60))
    color = n.mix(n.math("MULTIPLY", crack, .8), color, linear("#232628"))
    rough_edge = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(3.5, 5), .5), .55)
    stain = 0.0
    for x, y, r in ((-3.4, -.6, .42), (-2.9, 2.9, .30), (3.3, -1.9, .36), (1.9, -3.6, .22), (-1.1, -4.3, .30)):
        d = n.math("ADD", n.vec("DISTANCE", n.vec("MULTIPLY", n.pos, (1, 1, 0)), (x, y, 0)), rough_edge)
        stain = n.math("MAXIMUM", stain, n.ramp(d, r * .55, r, 1, 0))
    color = n.mix(n.math("MULTIPLY", stain, .72), color, linear("#1F2122"))
    track = 0.0
    for radius in (6.25, 7.77):                            # one car width apart, turning towards the camera
        d = n.math("ABSOLUTE", n.math("SUBTRACT", n.vec("DISTANCE", n.vec("MULTIPLY", n.pos, (1, 1, 0)), (6.9, -3.1, 0)), radius))
        track = n.math("MAXIMUM", track, n.ramp(d, .065, .10, 1, 0))
    track = n.math("MULTIPLY", track, n.ramp(n.noise(5, 5), .34, .64, .1, .62))
    color = n.mix(track, color, linear("#1C1D1F"))
    n.bump(n.noise(30, 4), .006, .5)
    worn = n.ramp(n.noise(1.6, 4), .35, .7, .24, .50)
    n.finish(color, n.math("SUBTRACT", worn, n.math("MULTIPLY", stain, .12)))


def blocks(mat, tone):
    """Painted cinder blocks, 40 x 20 cm, with dust gathered near the floor."""
    n = Nodes(mat)
    xyz = n.split()
    uv = n.tree.nodes.new("ShaderNodeCombineXYZ")
    n.put(uv.inputs[0], n.math("ADD", xyz[0], xyz[1]))
    n.put(uv.inputs[1], xyz[2])
    brick = n.tree.nodes.new("ShaderNodeTexBrick")
    n.put(brick.inputs["Vector"], uv.outputs[0])
    for name, v in (("Scale", 1), ("Mortar Size", .012), ("Mortar Smooth", .5), ("Brick Width", .40), ("Row Height", .20), ("Bias", 0)):
        brick.inputs[name].default_value = v
    brick.inputs["Color1"].default_value, brick.inputs["Color2"].default_value = linear(tone[0]), linear(tone[1])
    brick.inputs["Mortar"].default_value = linear(tone[2])
    color = n.mix(n.ramp(n.noise(4, 6), .52, .80, 0, .5), brick.outputs[0], linear("#6A6F73"))
    low = n.math("MULTIPLY", n.ramp(xyz[2], -.1, .35, 1, 0), n.ramp(n.noise(3, 5), .3, .7, .25, .8))
    color = n.mix(low, color, linear("#5A554D"))
    n.bump(n.math("ADD", n.math("MULTIPLY", brick.outputs[1], -1), n.math("MULTIPLY", n.noise(38, 3), .28)), .012, .8)
    n.finish(color, .62)


def sheet(mat, base, grime, wave=.18, across=0):
    """Corrugated painted sheet with vertical water streaks."""
    n = Nodes(mat)
    xyz = n.split()
    along = n.math("ADD", xyz[0], xyz[1])
    ridge = n.math("SINE", n.math("MULTIPLY", along if not across else xyz[2], 6.28318 / wave))
    streak = n.ramp(n.noise(2.4, 5, (5, 5, .35)), .50, .74, 0, .65)
    color = n.mix(streak, linear(base), linear(grime))
    color = n.mix(n.ramp(n.noise(11, 4), .62, .76, 0, .35), color, linear("#8B9095"))
    n.bump(ridge, .014, .9)
    n.finish(color, n.ramp(n.noise(3, 3), .3, .7, .34, .55), .15)


def painted(mat, base, chip="#8E959B", rough=.38):
    """Machine paint: worn to metal along edges, a little grime in the flats."""
    n = Nodes(mat)
    wear = n.math("MULTIPLY", n.ramp(n.edges(.018), .01, .16), n.ramp(n.noise(16, 5), .42, .62))
    color = n.mix(n.ramp(n.noise(5, 6), .45, .80, 0, .45), linear(base), [c * .42 for c in linear(base)[:3]] + [1])
    color = n.mix(wear, color, linear(chip))
    n.bump(n.noise(45, 2), .002, .35)
    n.finish(color, n.ramp(n.noise(8, 3), .3, .7, rough, rough + .2), n.math("MULTIPLY", wear, .8))


def brushed(mat, base):
    n = Nodes(mat)
    grain = n.noise(22, 5, (1, .25, 6))
    color = n.mix(n.ramp(grain, .3, .7), [c * .68 for c in linear(base)[:3]] + [1], linear(base))
    color = n.mix(n.ramp(n.noise(3.2, 6), .55, .78, 0, .55), color, linear("#4B4E50"))
    n.finish(color, n.ramp(grain, .3, .7, .30, .48), .75)


def plate(mat):
    """Turntable: steel chequer plate with a scuffed centre."""
    n = Nodes(mat)
    xyz = n.split()
    k = 6.28318 / .115
    a = n.math("SINE", n.math("MULTIPLY", n.math("ADD", xyz[0], xyz[1]), k))
    b = n.math("SINE", n.math("MULTIPLY", n.math("SUBTRACT", xyz[0], xyz[1]), k))
    stud = n.ramp(n.math("MULTIPLY", a, b), .30, .62)
    color = n.mix(n.ramp(n.noise(1.7, 6), .3, .7), linear("#62686D"), linear("#8D9499"))
    color = n.mix(n.math("MULTIPLY", stud, .55), color, linear("#C3C8CB"))
    color = n.mix(n.ramp(n.noise(6, 6), .58, .82, 0, .35), color, linear("#4A4D50"))
    n.bump(stud, .006, .9)
    n.finish(color, n.ramp(n.noise(4, 4), .3, .7, .30, .50), .55)


def wood(mat):
    """Bench top of 9 cm boards with grain along x."""
    n = Nodes(mat)
    board = n.math("FLOOR", n.math("DIVIDE", n.split()[1], .09))
    shift = n.tree.nodes.new("ShaderNodeCombineXYZ")
    n.put(shift.inputs[0], n.math("MULTIPLY", board, 3.7))
    grain = n.tree.nodes.new("ShaderNodeTexNoise")
    grain.inputs["Scale"].default_value, grain.inputs["Detail"].default_value = 5, 7
    n.put(grain.inputs["Vector"], n.vec("ADD", n.vec("MULTIPLY", n.pos, (.6, 9, 9)), shift.outputs[0]))
    color = n.mix(n.ramp(grain.outputs[0], .34, .66), linear("#4A3322"), linear("#A27A4E"))
    color = n.mix(n.ramp(n.noise(4, 5), .58, .74, 0, .75), color, linear("#241A12"))
    n.bump(grain.outputs[0], .004, .5)
    n.finish(color, .42)


def rubber(mat):
    n = Nodes(mat)
    color = n.mix(n.ramp(n.noise(9, 5), .45, .75, 0, .6), linear("#151719"), linear("#3B3B39"))
    n.finish(color, .72)


def asphalt(mat):
    """Drag strip surface, 10.5 x 50 m: aggregate, rubbered lanes, sealed cracks and worn paint."""
    n = Nodes(mat)
    x, y, _ = n.split()
    color = n.mix(n.ramp(n.noise(.7, 5), .3, .7), linear("#4C4F52"), linear("#66696B"))
    color = n.mix(n.ramp(n.noise(55, 2), .42, .68, 0, .55), color, linear("#8D8F8E"))
    color = n.mix(n.ramp(n.noise(70, 2), .55, .72, 0, .6), color, linear("#2A2C2E"))
    grooves = 0.0
    for lane in (-2.4, 2.4):                               # two tire tracks per lane, as left by front tires
        for wheel in (-.74, .74):
            wander = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(.12, 2), .5), .5)
            d = n.math("ABSOLUTE", n.math("SUBTRACT", n.math("ADD", x, wander), lane + wheel))
            grooves = n.math("MAXIMUM", grooves, n.ramp(d, .10, .42, 1, 0))
    rubbered = n.math("MULTIPLY", grooves, n.ramp(n.noise(1.5, 5, (6, .25, 1)), .25, .7, .35, .85))
    color = n.mix(rubbered, color, linear("#1B1C1E"))
    cell = n.tree.nodes.new("ShaderNodeTexVoronoi")
    cell.feature, cell.inputs["Scale"].default_value = "DISTANCE_TO_EDGE", .16
    wobble = n.tree.nodes.new("ShaderNodeTexNoise")
    wobble.inputs["Scale"].default_value = 1.1
    n.put(wobble.inputs["Vector"], n.pos)
    n.put(cell.inputs["Vector"], n.vec("ADD", n.pos, n.vec("MULTIPLY", wobble.outputs[1], (1.6, 1.6, 0))))
    seal = n.math("MULTIPLY", n.ramp(cell.outputs["Distance"], .004, .010, 1, 0), n.ramp(n.noise(.35, 2), .48, .54))
    joint = n.ramp(n.math("SUBTRACT", 25, n.math("ABSOLUTE", y)), .05, .09, 1, 0)      # module seam becomes a sealed joint
    color = n.mix(n.math("MAXIMUM", seal, joint), color, linear("#141517"))
    worn = n.ramp(n.noise(9, 6), .30, .52, .25, .95)
    line = n.math("MAXIMUM", n.ramp(n.math("ABSOLUTE", x), .055, .065, 1, 0),
                  n.ramp(n.math("ABSOLUTE", n.math("SUBTRACT", n.math("ABSOLUTE", x), 4.75)), .07, .08, 1, 0))
    color = n.mix(n.math("MULTIPLY", line, worn), color, linear("#D6DEE4"))
    n.bump(n.noise(60, 3), .008, .8)
    n.finish(color, .8, 0, .2)


def gravel(mat):
    n = Nodes(mat)
    color = n.mix(n.ramp(n.noise(.35, 6), .35, .65), linear("#3B3D38"), linear("#5E5B52"))
    color = n.mix(n.ramp(n.noise(24, 3), .4, .7, 0, .6), color, linear("#8A877E"))
    color = n.mix(n.ramp(n.noise(1.1, 6), .52, .64, 0, .8), color, linear("#3C4630"))
    n.bump(n.noise(20, 4), .03, .9)
    n.finish(color, .95, 0, .1)


def cast(mat):
    """Cast concrete barrier: rain streaks, dirt at the foot and black tire scuffs."""
    n = Nodes(mat)
    x, y, z = n.split()
    color = n.mix(n.ramp(n.noise(2, 6), .3, .7), linear("#8B8E8D"), linear("#B2B3AF"))
    color = n.mix(n.ramp(n.noise(2.2, 5, (1, 2.5, .3)), .5, .72, 0, .6), color, linear("#4E4F4D"))
    low = n.math("MULTIPLY", n.ramp(z, 0, .3, 1, 0), n.ramp(n.noise(3, 4), .3, .7, .3, .9))
    color = n.mix(low, color, linear("#4A443B"))
    scuff = n.math("MULTIPLY", n.ramp(n.math("ABSOLUTE", n.math("SUBTRACT", z, .42)), .05, .14, 1, 0), n.ramp(n.noise(1.6, 6, (1, .35, 8)), .52, .62, 0, .8))
    color = n.mix(scuff, color, linear("#191A1B"))
    n.bump(n.noise(26, 4), .006, .6)
    n.finish(color, .85, 0, .2)


def mapped(n, image, u, v):
    """Samples an image with computed coordinates."""
    uv = n.tree.nodes.new("ShaderNodeCombineXYZ")
    n.put(uv.inputs[0], u)
    n.put(uv.inputs[1], v)
    tex = n.tree.nodes.new("ShaderNodeTexImage")
    tex.image = image
    n.put(tex.inputs[0], uv.outputs[0])
    return tex.outputs[0]


def mounted_tire(mat, image, centre, axis, radius, half):
    """The car's own tire texture wrapped around a tire at `centre` (Blender metres, axis x, y or z)."""
    n = Nodes(mat)
    d = n.tree.nodes.new("ShaderNodeSeparateXYZ")
    n.put(d.inputs[0], n.vec("SUBTRACT", n.pos, centre))
    i = "xyz".index(axis)
    along, a, b = d.outputs[i], d.outputs[(i + 1) % 3], d.outputs[(i + 2) % 3]
    r = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", a, a), n.math("MULTIPLY", b, b)))
    turn = n.math("MULTIPLY", n.math("ARCTAN2", a, b), n.math("MULTIPLY", n.math("SIGN", along), 2 / 6.28318))      # clockwise from outside
    on_tread = n.math("GREATER_THAN", r, radius * .983)
    tread = n.math("MULTIPLY_ADD", along, .15 / (half * .8), .5)
    wall = n.math("MULTIPLY_ADD", n.math("SUBTRACT", radius * .983, r), .35 / (radius * .267), .65)      # letters face out on both sides
    v = n.math("ADD", n.math("MULTIPLY", tread, on_tread), n.math("MULTIPLY", wall, n.math("SUBTRACT", 1, on_tread)))
    color = mapped(n, image, turn, v)
    bw = n.tree.nodes.new("ShaderNodeRGBToBW")
    n.put(bw.inputs[0], color)
    n.bump(n.ramp(bw.outputs[0], .002, .03), .006, .8)
    n.finish(color, .62, 0, .5)


def display(mat, image, lo, hi, strength):
    """Lit screen facing the camera; lo and hi are its (x, z) corners in Blender metres."""
    n = Nodes(mat)
    x, _, z = n.split()
    color = mapped(n, image, n.math("DIVIDE", n.math("SUBTRACT", x, lo[0]), hi[0] - lo[0]), n.math("DIVIDE", n.math("SUBTRACT", z, lo[1]), hi[1] - lo[1]))
    n.finish((0, 0, 0, 1), .3, 0, 0)
    n.put(n.bsdf.inputs["Emission Color"], color)
    n.bsdf.inputs["Emission Strength"].default_value = strength
