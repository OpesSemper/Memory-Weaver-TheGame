"""Builds the village scene and renders its raw layers for paint_layers.py.

python build_village.py -- --art <Game/Assets/MemoryWeaver/Art> --out <folder> --state base|models|terrain|dressed [--cam wide|play] [--size 1920]

Places come from DemoBuilder.cs. Unity (x, y, z) is Blender (-x, -z, y). Lights are kept apart by colour channel:
red is the lanterns the game already has, green is new light from windows, blue is the moon.
"""
import argparse, math, os, random, sys
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector, noise

ap = argparse.ArgumentParser()
for a, d in (("art", None), ("out", None), ("state", "dressed"), ("cam", "wide")):
    ap.add_argument("--" + a, default=d)
ap.add_argument("--size", type=int, default=1920)
ap.add_argument("--samples", type=int, default=12)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
BASE, DRESSED = args.state == "base", args.state in ("terrain", "dressed")
GROUND = -0.36
rnd = random.Random(4)
R = rnd.uniform


def U(x, y, z):
    return Vector((-x, -z, y))


def lin(h):
    c = [((h >> s) & 255) / 255 for s in (16, 8, 0)]
    return [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c]


bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene

# ------------------------------------------------------------------ materials: raw data, painted later


def material(name, colour, texture=None, tint=(1, 1, 1), glow=0, ink=1, vary=0, ground=0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    out, bsdf = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeBsdfDiffuse")
    bsdf.inputs[0].default_value = (1, 1, 1, 1)
    t.links.new(bsdf.outputs[0], out.inputs[0])

    def aov(label, value=None, link=None):
        n = t.nodes.new("ShaderNodeOutputAOV")
        n.aov_name = label
        if link:
            t.links.new(link, n.inputs[0])
        else:
            n.inputs[0].default_value = (*value, 1)
    aov("flat", colour)
    aov("info", (glow, ink, ground))
    if texture:
        n = t.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(args.art, "Textures", texture), check_existing=True)
        mix = t.nodes.new("ShaderNodeVectorMath")
        mix.operation = "MULTIPLY"
        mix.inputs[1].default_value = tint
        t.links.new(n.outputs[0], mix.inputs[0])
        aov("tex", link=mix.outputs[0])
    elif vary:
        # Each piece gets its own shade from the mesh.
        n = t.nodes.new("ShaderNodeAttribute")
        n.attribute_name = "shade"
        mix = t.nodes.new("ShaderNodeVectorMath")
        mix.operation = "MULTIPLY"
        mix.inputs[1].default_value = colour
        t.links.new(n.outputs[0], mix.inputs[0])
        aov("tex", link=mix.outputs[0])
    else:
        aov("tex", colour)
    return m


WOOD, INDIGO, STONE, GRASS, PATH, PINE, AMBER = (lin(h) for h in (0x5C3F30, 0x26304F, 0x8B90A0, 0x5D7363, 0x8C7D6B, 0x33504F, 0xFFC46B))
M = dict(
    wood=material("Wood", WOOD, "T_Granary_Beam_D.png"), plaster=material("Plaster", [.57, .51, .45], vary=1),
    roof=material("Roof", INDIGO, "T_Granary_Roof_D.png", (.72, .74, .80)), stone=material("Stone", STONE, "T_Granary_Stone_D.png"),
    window=material("Window", AMBER, glow=1), grass=material("Grass", GRASS, ground=1, ink=0), blades=material("Blades", GRASS, vary=1, ink=0, ground=.5),
    path=material("Path", PATH, "T_Granary_Stone_D.png", (.80, .90, .84)), pine=material("Pine", PINE, vary=1),
)

# ------------------------------------------------------------------ mesh builder


class Build:
    def __init__(self):
        self.v, self.f, self.uv, self.m, self.shade, self.smooth = [], [], [], [], [], []
        self.slots = []

    def face(self, points, mat, uv=None, shade=(1, 1, 1), smooth=False):
        i = len(self.v)
        self.v += [tuple(p) for p in points]
        self.f.append(tuple(range(i, i + len(points))))
        if uv is None:
            n = (Vector(points[1]) - Vector(points[0])).cross(Vector(points[2]) - Vector(points[0]))
            a = max(range(3), key=lambda k: abs(n[k]))
            u, w = [(1, 2), (0, 2), (0, 1)][a]
            uv = [(p[u] * .5, p[w] * .5) for p in points]
        self.uv += uv
        if mat not in self.slots:
            self.slots.append(mat)
        self.m.append(self.slots.index(mat))
        self.shade += [(*shade, 1)] * len(points)
        self.smooth.append(smooth)

    def box(self, centre, size, mat, turn=(0, 0, 0), jitter=0, shade=(1, 1, 1), along=None):
        """A box; `along` is the axis the wood grain follows."""
        r = Euler(turn).to_matrix()
        h = Vector(size) / 2
        c = [Vector((x * h.x, y * h.y, z * h.z)) + Vector((R(-1, 1), R(-1, 1), R(-1, 1))) * jitter for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
        du, dv = R(0, 1), R(0, 1)
        along = max(range(3), key=lambda k: size[k]) if along is None else along
        for q, ax in (((0, 1, 3, 2), 0), ((4, 6, 7, 5), 0), ((0, 4, 5, 1), 1), ((2, 3, 7, 6), 1), ((0, 2, 6, 4), 2), ((1, 5, 7, 3), 2)):
            others = [k for k in range(3) if k != ax]
            g = along if along in others else others[1]
            o = [k for k in others if k != g][0]
            uv = [(c[i][o] * .9 + du, c[i][g] * .45 + dv) for i in q]
            self.face([r @ c[i] + Vector(centre) for i in q], mat, uv, shade)

    def object(self, name, link=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for s in self.slots:
            me.materials.append(M[s])
        me.polygons.foreach_set("material_index", self.m)
        me.polygons.foreach_set("use_smooth", self.smooth)
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(self.uv, float).ravel())
        me.color_attributes.new("shade", "FLOAT_COLOR", "CORNER").data.foreach_set("color", np.array(self.shade, float).ravel())
        if any(self.smooth):
            import bmesh
            b = bmesh.new()
            b.from_mesh(me)
            bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-4)
            b.to_mesh(me)
            b.free()
        me.update()
        o = bpy.data.objects.new(name, me)
        if link:
            S.collection.objects.link(o)
        return o


def copy(o, at, yaw=0, scale=1):
    c = bpy.data.objects.new(o.name, o.data)
    c.visible_shadow = o.visible_shadow
    c.location, c.scale = at, (scale,) * 3 if not isinstance(scale, tuple) else scale
    c.rotation_euler = (0, 0, yaw)
    S.collection.objects.link(c)
    return c


def frustum(b, r0, r1, h, sides, mat, base=0):
    ring = lambda r, z: [Vector((math.cos(a) * r, math.sin(a) * r, z)) for a in (i * 2 * math.pi / sides for i in range(sides))]
    lo, hi = ring(r0, base), ring(r1, base + h)
    for i in range(sides):
        j = (i + 1) % sides
        b.face([lo[i], lo[j], hi[j], hi[i]], mat, smooth=sides > 6)
    b.face(hi, mat)

# ------------------------------------------------------------------ ground


def ease(a, b, v):
    t = min(max((v - a) / (b - a), 0), 1)
    return t * t * (3 - 2 * t)


def height(x, z):
    """Rise of the ground above its flat level, at Unity x and z. The part where people walk stays flat."""
    if not DRESSED:
        return 0
    outside = max(abs(x) - 8.6, 8 - z if abs(x) > 6.6 else 0, z - 26, 0)
    if abs(x) < 7.2 and z < 9.6:
        return 0
    n = noise.noise(Vector((x * .11, z * .11, 3.1))) + .45 * noise.noise(Vector((x * .31, z * .31, 9.7)))
    rise = ease(0, 9, outside) * (.55 + 1.5 * n)
    small = .05 * noise.noise(Vector((x * .8, z * .8, 1.2)))
    dip = -.07 * (1 - ease(1.1, 2.2, abs(x))) if z > 9.6 else 0
    for hx, hz in HOUSES_AT:
        d = math.hypot(x - hx, z - hz)
        rise *= ease(3.5, 7, d)
    edge = math.hypot(x, z - 8)
    return rise + small + dip - 1.2 * ease(34, 38, edge)


HOUSES = [(-15, 13, 60, 1.05), (15.5, 10, -70, 1.2), (13, 25, -125, .95), (-13.5, 27, 130, 1.1)]
HOUSES_AT = [(h[0], h[1]) for h in HOUSES]


def island():
    b = Build()
    if DRESSED:
        n = 150
        rings = [38 * (i / n) for i in range(n + 1)]
        P = [[(math.sin(a) * r, 8 + math.cos(a) * r) for a in (k * 2 * math.pi / 220 for k in range(220))] for r in rings]
        H = [[U(x, GROUND + height(x, z), z) for x, z in row] for row in P]
        for i in range(n):
            for k in range(220):
                q = [H[i][k], H[i][(k + 1) % 220], H[i + 1][(k + 1) % 220], H[i + 1][k]]
                b.face(q[1:] if i == 0 else q, "grass", smooth=True)
        o = b.object("Island")
        o.data.flip_normals() if o.data.polygons[500].normal.z < 0 else None
    else:
        frustum(b, 38, 38, 1, 64, "grass")
        o = b.object("Island")
        o.data.polygons.foreach_set("use_smooth", [False] * len(o.data.polygons))
        o.location = U(0, GROUND - 1, 8)


def paving():
    for i in range(54):
        b = Build()
        x, z = R(-1.3, 1.3), 9.6 + i * .34
        if BASE or not DRESSED:
            frustum(b, .5, .47, .05, 9, "path")
            o = b.object("PathStone")
            o.location, o.scale = U(x, -.37, z), (R(.9, 1.7), R(.8, 1.3), 1)
        o.rotation_euler = (0, 0, R(0, 6.28)) if (BASE or not DRESSED) else (0, 0, 0)
    if not DRESSED:
        return


def flagstones():
    """Paving laid in rows with gaps, worn and uneven at the sides."""
    b = Build()
    z = 11.2
    while z < 31:
        depth, x = R(.42, .68), -1.35 + R(-.25, .1)
        while x < 1.35:
            w = R(.45, .95)
            if not (abs(x + w / 2) > 1.05 and R(0, 1) < .35):
                cx, cz = x + w / 2, z + depth / 2 + R(-.05, .05)
                n = rnd.choice((5, 6, 7))
                top = GROUND + height(cx, cz) + R(.035, .075)
                pts = [(math.cos(a), math.sin(a)) for a in (i * 2 * math.pi / n + R(-.22, .22) for i in range(n))]
                # Pulled toward the corners of its cell, so neighbours almost meet.
                pts = [(px * min(1 / max(abs(px), abs(py)), 1.22), py * min(1 / max(abs(px), abs(py)), 1.22)) for px, py in pts]
                tilt = (R(-.012, .012), R(-.012, .012))
                ring = lambda k, y: [U(cx + px * w * .465 * k, y + px * tilt[0] + py * tilt[1], cz + py * depth * .46 * k) for px, py in pts]
                s, t, u = ring(1, top - .1), ring(1, top - .015), ring(.93, top)
                shade, du = R(0, 9), R(0, 9)
                b.face(u, "path", [(p.x * .45 + shade, p.y * .45 + du) for p in u])
                for i in range(n):
                    j = (i + 1) % n
                    for lo, hi in ((s, t), (t, u)):
                        b.face([lo[i], lo[j], hi[j], hi[i]], "path", [(p.x * .45 + shade, p.y * .45 + du + p.z) for p in (lo[i], lo[j], hi[j], hi[i])])
            x += w
        z += depth
    b.object("Flagstones")

# ------------------------------------------------------------------ houses


def plain_house():
    b = Build()
    B = lambda x, y, z, sx, sy, sz, m: b.box((-x, -z, y), (sx, sz, sy), m)
    B(0, .3, 0, 6.3, .6, 5.3, "stone")
    B(0, 1.9, 0, 6, 3, 5, "plaster")
    lo = [Vector((x * 3.7, y * 3.15, 3.3)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    hi = [Vector((x * .94, y * .8, 6)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for i in range(4):
        b.face([lo[i], lo[(i + 1) % 4], hi[(i + 1) % 4], hi[i]], "roof")
    b.face(hi, "roof")
    b.face(lo[::-1], "roof")
    B(1.6, 5.4, .4, .7, 1.9, .7, "stone")
    B(0, 1.65, 2.52, 1.1, 2.1, .12, "wood")
    for x in (-1.9, 1.9):
        B(x, 2.1, 2.52, 1.15, 1.15, .08, "wood")
        B(x, 2.1, 2.57, .92, .92, .05, "window")
        B(x, 2.1, 2.60, .07, .92, .05, "wood")
    return b.object("House", False)


def timber_house():
    """Same footprint and openings as the simple one: stone foot, timber frame, plaster, tiled gable roof. Front toward -Y."""
    b = Build()
    grey = lambda lo=.8, hi=1.1: (lambda g: (g, g, g))(R(lo, hi))
    # Foundation of separate stones.
    for side in range(4):
        long = 6.3 if side % 2 == 0 else 5.3
        reach = 2.6 if side % 2 == 0 else 3.1
        for row in range(2):
            p = -long / 2
            while p < long / 2:
                w = min(R(.4, .8), long / 2 - p + .05)
                turn = side * math.pi / 2
                c = Matrix.Rotation(turn, 3, "Z") @ Vector((p + w / 2, -reach, .15 + row * .3))
                b.box(c, (w - .03, .28 + R(-.04, .04), .285), "stone", (0, 0, turn), .018)
                p += w
    # Plaster, with a gable at each end.
    warm = lambda: (lambda g: (g, g * .97, g * .92))(R(.9, 1.05))
    b.box((0, 0, 2.0), (5.8, 4.8, 2.9), "plaster", shade=warm())
    rise, half = 2.65, 2.4
    for s in (-1, 1):
        t = [Vector((s * 2.9, -half, 3.4)), Vector((s * 2.9, half, 3.4)), Vector((s * 2.9, 0, 3.4 + rise * .93))]
        b.face(t if s > 0 else t[::-1], "plaster", shade=warm())
    # Frame.
    T = lambda c, s, turn=(0, 0, 0): b.box(c, s, "wood", turn, .012)
    for x in (-2.92, 2.92):
        for y in (-2.42, 2.42):
            T((x, y, 1.95), (.26, .26, 2.95))
    for y in (-2.44, 2.44):
        for z in (.68, 3.36):
            T((0, y, z), (6.0, .2, .22))
        for x in (-1.02, 1.02):
            T((x, y, 1.95), (.18, .16, 2.6))
        for s in (-1, 1):
            T((s * 2.62, y, 1.15), (.13, .12, 1.15), (0, s * .55, 0))
    for x in (-2.94, 2.94):
        for z in (.68, 2.1, 3.36):
            T((x, 0, z), (.2, 4.9, .2))
        T((x, 0, 3.4 + rise / 2 - .1), (.18, .18, rise - .3))
        T((x, 0, 1.95), (.16, .18, 2.6))
        for s in (-1, 1):
            T((x, s * 1.15, 2.75), (.13, .13, 1.6), (s * .9, 0, 0))
    # Roof boards, tiles in overlapping rows, ridge.
    slope = math.atan2(rise, half)
    run = math.hypot(rise, half) + .75
    for s in (-1, 1):
        d = Vector((0, s * math.cos(slope), -math.sin(slope)))
        up = Vector((0, s * math.sin(slope), math.cos(slope)))
        top = Vector((0, 0, 3.52 + rise))
        turn = (-s * slope, 0, 0)
        b.box(top + d * run / 2, (7.3, run, .07), "wood", turn, along=0)
        rows = 12
        for r in range(rows):
            x = -3.75 + (r % 2) * .17
            while x < 3.72:
                w = .335
                lift = .075 + R(0, .018)
                b.box(top + d * ((r + .5) * run / rows + .05 + R(-.02, .02)) + up * lift + Vector((x + w / 2, 0, 0)), (w - .022, run / rows * 1.28, .045),
                      "roof", (turn[0] + s * -.075, R(-.02, .02), 0), .006, along=1)
                x += w
        for x in (-3.72, 3.72):
            b.box(top + d * run / 2 + Vector((x, 0, 0)) - up * .02, (.1, run + .05, .24), "wood", turn, along=1)
        for i in range(9):
            b.box(top + d * (run - .33) - up * .1 + Vector((-3.4 + i * .85, 0, 0)), (.1, .62, .12), "wood", turn, along=1)
    for i in range(16):
        b.box((-3.6 + i * .48, 0, 3.66 + rise), (.5, .3, .17), "roof", (0, R(-.03, .03), 0), .012, along=0)
    # Chimney of stones.
    for r in range(8):
        for c, q in enumerate(((-.2, -.2), (.2, -.2), (.2, .2), (-.2, .2))):
            b.box((-1.6 + q[0], .75 + q[1], 4.75 + r * .24), (.4, .4, .225), "stone", (0, 0, R(-.05, .05)), .02)
    b.box((-1.6, .75, 6.7), (.98, .98, .13), "stone", jitter=.02)
    # Door, step, windows with shutters and sills.
    for i in range(5):
        b.box((-.42 + i * .21, -2.5, 1.65), (.2, .08, 2.0), "wood", along=2)
    for z in (1.05, 2.25):
        b.box((0, -2.56, z), (1.0, .04, .12), "wood")
    for x in (-.62, .62):
        T((x, -2.52, 1.7), (.16, .2, 2.2))
    T((0, -2.54, 2.82), (1.6, .26, .2))
    b.box((0, -2.95, .22), (1.6, .7, .22), "stone", jitter=.02)
    b.box((0, -3.4, .08), (1.9, .6, .2), "stone", jitter=.03)
    for x in (-1.9, 1.9):
        b.box((x, -2.46, 2.1), (.86, .05, .98), "window")
        for dx in (-.47, 0, .47):
            T((x + dx, -2.5, 2.1), (.07 if dx == 0 else .1, .1, 1.1))
        for z in (1.58, 2.1, 2.62):
            T((x, -2.5, z), (1.02, .1, .06 if z == 2.1 else .1))
        T((x, -2.58, 1.5), (1.24, .28, .08))
        for s in (-1, 1):
            for k in range(3):
                b.box((x + s * (.62 + k * .13), -2.53, 2.1), (.125, .05, 1.08), "wood", along=2)
    return b.object("House", False)

# ------------------------------------------------------------------ trees and grass


def plain_pine():
    b = Build()
    frustum(b, .24, .16, 1.6, 8, "wood")
    for i in range(4):
        frustum(b, 1.9 - i * .4, .28 - i * .08, 1.9, 12, "pine", 1.1 + i * 1.15)
    return b.object("Pine", False)


def layered_pine(seed):
    """Skirts of drooping boughs, each a flat pointed leaf shape, darker inside than at the tips."""
    r = random.Random(seed)
    b = Build()
    frustum(b, .26, .05, 6.6, 8, "wood")
    tiers = 11
    for t in range(tiers):
        k = t / (tiers - 1)
        z, reach = .95 + 5.6 * k ** .93, (1 - k) ** .85 * 2.0 + .22
        n = int(13 - 6 * k)
        for i in range(n):
            a = (i + r.uniform(-.3, .3)) * 2 * math.pi / n + t * 1.7
            L, w = reach * r.uniform(.78, 1.12), (2 * math.pi * reach / n) * r.uniform(.62, .85)
            c, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
            drop = r.uniform(.30, .46) * L + .1
            root = Vector((0, 0, z + .28))
            mid = c * L * .55 + Vector((0, 0, z + .12 - drop * .25))
            tip = c * L + Vector((0, 0, z - drop))
            side = [mid + s * q * w * .62 - Vector((0, 0, .16 * L)) for q in (-1, 1)]
            notch = [c * L * .82 + s * q * w * .33 + Vector((0, 0, z - drop * .95)) for q in (-1, 1)]
            g = r.uniform(.82, 1.15)
            for pts, m in (((root, side[0], mid), .62), ((root, mid, side[1]), .70), ((mid, side[0], notch[0]), .9), ((mid, notch[0], tip), 1.12), ((mid, tip, notch[1]), 1.2), ((mid, notch[1], side[1]), .95)):
                b.face(pts, "pine", shade=(m * g * .95, m * g, m * g * .98))
    top = Vector((0, 0, 7.35))
    for i in range(5):
        a, c = i * 1.257, (i + 1) * 1.257
        b.face((Vector((math.cos(a) * .2, math.sin(a) * .2, 6.3)), Vector((math.cos(c) * .2, math.sin(c) * .2, 6.3)), top), "pine")
    o = b.object("Pine", False)
    # Normals point away from the trunk, so the light falls on the tree as one mass and not on every leaf.
    me = o.data
    me.normals_split_custom_set([(Vector((me.vertices[l.vertex_index].co.x, me.vertices[l.vertex_index].co.y, 0)) * .8 + Vector((0, 0, .55))).normalized() for l in me.loops])
    return o


def tuft(seed, tall):
    r = random.Random(seed)
    b = Build()
    for _ in range(13):
        a, lean, h, w = r.uniform(0, 6.28), r.uniform(.05, .5), tall * r.uniform(.55, 1), r.uniform(.016, .030)
        c, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0)) * w
        o = c * r.uniform(0, .13)
        m, t = o + c * lean * h * .4 + Vector((0, 0, h * .6)), o + c * lean * h + Vector((0, 0, h))
        g = r.uniform(.85, 1.15)
        b.face((o - s, o + s, m + s * .8, m - s * .8), "blades", shade=(.62 * g, .66 * g, .66 * g))
        b.face((m - s * .8, m + s * .8, t), "blades", shade=(1.12 * g, 1.18 * g, 1.0 * g))
    ob = b.object("Tuft", False)
    ob.visible_shadow = False
    ob.data.normals_split_custom_set([(0, 0, 1)] * len(ob.data.loops))
    return ob


def place_plants():
    pines = [plain_pine()] if BASE else [layered_pine(i) for i in range(4)]
    spots = random.Random(11)
    for i in range(46):
        a, d = spots.uniform(0, 6.283), spots.uniform(20.5, 35)
        x, z, k, yaw = math.sin(a) * d, 8 + math.cos(a) * d, spots.uniform(.8, 1.5), spots.uniform(0, 6.28)
        if (abs(x) < 4 and z > 0) or math.hypot(x - 19.5, z + 7) < 5.5 or math.hypot(x - CAM[0], z - CAM[2]) < 5:
            continue
        copy(pines[i % len(pines)], U(x, GROUND + height(x, z) - .05, z), yaw, k)
    if args.state != "dressed":
        return
    tufts = [tuft(i, (.22, .3, .4)[i % 3]) for i in range(9)]
    g = random.Random(21)
    count = 0
    while count < 7500:
        x, z = g.uniform(-24, 24), g.uniform(4, 33)
        if abs(x) < 6.9 and z < 9.9:
            continue
        near_edge = min(abs(abs(x) - 1.5) if z > 9.6 else 9, abs(abs(x) - 8.6) if 10 < z < 25 else 9, abs(z - 10.1) if abs(x) < 7 else 9,
                        min(abs(max(abs(x - hx), abs(z - hz)) - 3.4) for hx, hz in HOUSES_AT))
        patch = noise.noise(Vector((x * .35, z * .35, 5))) + .5 * noise.noise(Vector((x * 1.1, z * 1.1, 2)))
        # Grass gathers at edges and in patches. The walked ground between stays open.
        want = .95 * math.exp(-near_edge * 3.2) + max(0, patch - .26) * (1.7 if abs(x) > 3 else .5)
        if g.random() > want or (abs(x) < 1.35 and z > 9.6) or any(math.hypot(x - hx, z - hz) < 2.9 for hx, hz in HOUSES_AT):
            continue
        copy(g.choice(tufts), U(x, GROUND + height(x, z) - .01, z), g.uniform(0, 6.28), g.uniform(.6, 1.25))
        count += 1
    for _ in range(150):
        x, z = g.uniform(-20, 20), g.uniform(9.5, 31)
        if abs(x) < 1.4 or (abs(x) < 7 and z < 10):
            continue
        if g.random() < .6:
            x = math.copysign(g.uniform(1.4, 1.9), x)
        b = Build()
        s = g.uniform(.05, .17)
        b.box((0, 0, 0), (s * 1.5, s, s * .8), "stone", (g.uniform(-.3, .3), g.uniform(-.3, .3), g.uniform(0, 3)), s * .22)
        b.object("Pebble").location = U(x, GROUND + height(x, z) + s * .15, z)


def fence():
    for side in (-1, 1):
        for i in range(8):
            x, z = side * 8.6, 10.5 + i * 2
            b = Build()
            if BASE:
                frustum(b, .08, .07, 1.05, 8, "wood")
                b.object("Post").location = U(x, -.4, z)
            else:
                b.box((0, 0, .5), (.15, .15, 1.3), "wood", (R(-.05, .05), R(-.05, .05), R(-.3, .3)), .018)
                b.object("Post").location = U(x, GROUND, z)
            if i == 7:
                continue
            for y in (.42, .10):
                b = Build()
                if BASE:
                    b.box((0, 0, 0), (.06, 2, .10), "wood")
                else:
                    b.box((R(-.03, .03), 0, 0), (.07, 2.25, .13), "wood", (R(-.035, .035), 0, R(-.03, .03)), .016)
                b.object("Rail").location = U(x, y, z + 1)

# ------------------------------------------------------------------ the game's own models

KEEP = {"M_Granary_Wall": "T_Granary_Wall_D.png", "M_Granary_Roof": "T_Granary_Roof_D.png", "M_Granary_Stone": "T_Granary_Stone_D.png",
        "M_Granary_Beam": "T_Granary_Beam_D.png", "M_Granary_Floor": "T_Granary_Floor_D.png", "M_Granary_Sack": "T_Granary_Sack_D.png"}
PLAIN = {"M_LanternGlass": (AMBER, 1), "M_LanternFlame": (AMBER, 1), "M_Lantern_Iron": (lin(0x2A2A33), 0), "M_Lantern_Brass": (lin(0xD1A34D), 0)}
_mats, _models = {}, {}


def game_material(name):
    name = name.split(".")[0]
    if name not in _mats:
        if name in KEEP:
            _mats[name] = material("G_" + name, WOOD, KEEP[name], ink=.35)
            # The granary is already textured in the game, so its plain look is the textured one.
            t = _mats[name].node_tree
            tex = next(n for n in t.nodes if n.type == "OUTPUT_AOV" and n.aov_name == "tex")
            flat = next(n for n in t.nodes if n.type == "OUTPUT_AOV" and n.aov_name == "flat")
            t.links.new(tex.inputs[0].links[0].from_socket, flat.inputs[0])
        else:
            colour, glow = PLAIN.get(name, (WOOD, 0))
            _mats[name] = material("G_" + name, colour, glow=glow, ink=.35)
    return _mats[name]


def model(name, x, y, z, yaw=0):
    if name not in _models:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(args.art, "Granary", name + ".fbx"))
        o = next(o for o in set(bpy.data.objects) - before if o.type == "MESH")
        o.data.transform(o.matrix_world)
        for i, m in enumerate(o.data.materials):
            o.data.materials[i] = game_material(m.name)
        for q in set(bpy.data.objects) - before:
            S.collection.objects.unlink(q)
        _models[name] = o
    return copy(_models[name], U(x, y, z), -math.radians(yaw))


def people():
    """The player's character and the companion where the night begins, for scale."""
    looks = {"M_Skin": 0xF4CBB1, "M_Hair": 0x54392C, "M_Eye": 0x4A5C76, "M_ClothMain": 0x2F5A48, "M_ClothTrim": 0xD1A34D, "M_Fixed": 0x3A2A24,
             "Hair": 0xCCD4E6, "Vest": 0x5C3F30, "Trousers": 0x4A4038, "Boot": 0x3A2A24, "Sole": 0x2A2020, "Shirt": 0xD8D2C6, "Sleeve": 0xD8D2C6}
    for file, at, yaw, skip in (("PC_Partner", (0, GROUND, 17.5), 180, ("_B_", "Face_02", "Hair_01", "Hair_02", "Hair_04")), ("CH_Eren", (1.5, GROUND, 16.4), 195, ())):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(args.art, "Characters", file + ".fbx"))
        new = set(bpy.data.objects) - before
        rig = next(o for o in new if o.type == "ARMATURE")
        idle = next(a for a in bpy.data.actions if a.name.split("|")[-1].startswith("Idle") and a.name.startswith(rig.name.split(".")[0]))
        rig.animation_data_create().action = idle
        if idle.slots:
            rig.animation_data.action_slot = idle.slots[0]
        root = bpy.data.objects.new(file, None)
        S.collection.objects.link(root)
        root.location, root.rotation_euler = U(*at), (0, 0, -math.radians(yaw))
        for o in new:
            if o.parent is None:
                o.parent = root
            if o.type == "MESH":
                if any(s in o.name for s in skip):
                    o.hide_render = True
                for i, m in enumerate(o.data.materials):
                    key = m.name.split(".")[0]
                    short = key.replace("M_Eren_", "")
                    o.data.materials[i] = _mats.setdefault(file + key, material(file + key, lin(looks.get(key, looks.get(short, 0xF4CBB1))), ink=1))


def lamp(at, channel, power, radius=.08, spot=None):
    L = bpy.data.lights.new("Lamp", "SPOT" if spot else "POINT")
    L.color = [1 if i == channel else 0 for i in range(3)]
    L.energy, L.shadow_soft_size = power, radius
    o = bpy.data.objects.new("Lamp", L)
    o.location = at
    if spot:
        L.spot_size, L.spot_blend = math.radians(115), .7
        o.rotation_euler = spot
    S.collection.objects.link(o)

# ------------------------------------------------------------------ scene

CAM, LOOK, FOV = {"wide": ((7.6, 3.0, 31.5), (-3.2, 1.9, 11), 46), "play": ((.8, 1.45, 22.3), (.35, 1.75, 9), 52)}[args.cam]
island()
flagstones() if DRESSED else paving()
house = plain_house() if BASE else timber_house()
for x, z, yaw, k in HOUSES:
    copy(house, U(x, GROUND, z), -math.radians(yaw), k)
    face = Vector((math.sin(math.radians(yaw)), 0, math.cos(math.radians(yaw))))
    right = Vector((face.z, 0, -face.x))
    for s in (-1.9, 1.9):
        p = Vector((x, GROUND + 2.0 * k, z)) + face * 2.95 * k + right * s * k
        lamp(U(*(p - face * .22 * k + Vector((0, .1, 0)))), 1, 5, .2)
        lamp(U(*p), 1, 380, .3, (math.radians(-38), 0, -math.radians(yaw)))
place_plants()
fence()
for part in ("SM_Granary_Shell", "SM_Granary_Frame", "SM_Granary_Roof", "SM_Granary_Door"):
    model(part, 0, 0, 0)
model("SM_Bench", -4, GROUND, 11.2)
model("SM_HandBell", -3.4, .14, 11.2)
for x in (-2.35, 2.35):
    model("SM_LanternBracket", x, 2.35, 9.39)
    for o in (model("SM_Lantern", x, 2.35, 9.39),):
        o.visible_shadow = False
    lamp(U(x, 2.45, 9.79), 0, 160, .06)
b = Build()
b.box((0, 0, 0), (3.3, 1.9, .12), "wood", (math.radians(10.5), 0, 0), along=1)
b.object("Ramp").location = U(0, -.19, 10.1)
people()

# Moon, on the same line as MoonAngles in DemoBuilder.
pitch, yaw = math.radians(42), math.radians(28)
forward = U(math.sin(yaw) * math.cos(pitch), -math.sin(pitch), math.cos(yaw) * math.cos(pitch))
sun = bpy.data.lights.new("Moon", "SUN")
sun.energy, sun.color, sun.angle = math.pi, (0, 0, 1), math.radians(1.2)
o = bpy.data.objects.new("Moon", sun)
o.rotation_euler = forward.to_track_quat("-Z", "Y").to_euler()
S.collection.objects.link(o)

cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
cam.location = U(*CAM)
cam.rotation_euler = (U(*LOOK) - U(*CAM)).to_track_quat("-Z", "Y").to_euler()
cam.data.sensor_fit, cam.data.angle = "VERTICAL", math.radians(FOV)
S.collection.objects.link(cam)
S.camera = cam

S.render.engine = "BLENDER_EEVEE"
S.eevee.taa_render_samples = args.samples
S.eevee.use_raytracing = False
S.view_settings.view_transform = "Raw"
S.render.film_transparent = True
S.render.use_compositing = S.render.use_sequencer = False
S.render.resolution_x, S.render.resolution_y = args.size, args.size * 9 // 16
view = S.view_layers[0]
view.use_pass_normal = view.use_pass_position = True
for n in ("flat", "tex", "info"):
    view.aovs.add().name = n
S.render.image_settings.media_type = "MULTI_LAYER_IMAGE"
S.render.image_settings.file_format = "OPEN_EXR_MULTILAYER"
S.render.image_settings.color_depth = "32"
name = f"{args.cam}_{args.state}"
S.render.filepath = os.path.join(args.out, name + ".exr")
np.save(os.path.join(args.out, args.cam + "_cam.npy"), np.array([[*r] for r in Matrix.LocRotScale(cam.location, cam.rotation_euler, None)]))
print("faces", sum(len(o.data.polygons) for o in S.objects if o.type == "MESH"), "house", len(house.data.polygons))
bpy.ops.render.render(write_still=True)
