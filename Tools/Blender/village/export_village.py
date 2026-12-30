"""Builds the village around the granary and exports it for Unity.

Run from the repository root:
  blender --background --factory-startup --python Tools/Blender/village/export_village.py -- --out Game/Assets/MemoryWeaver/Art/Village

Shapes and places come from the scene study in build_village.py; SCENE_LAYERS.md tells the order in which a scene is
dressed. Positions in this file are those of Unity: (x, y, z) there is (-x, -z, y) in Blender.
Colours of vertices hold the shade of each piece, divided by SHADE because a file keeps nothing above 1.
"""
import argparse, math, os, random, struct, sys
import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector, noise

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
os.makedirs(args.out, exist_ok=True)

GROUND, SHADE = -0.36, 1.5
HOUSES = [(-15, 13), (15.5, 10), (13, 25), (-13.5, 27)]
GLADE = (18.7, -8.3)        # where the player's character takes shape
rnd = random.Random(4)
R = rnd.uniform
bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
MATERIALS = {}


def U(x, y, z):
    return Vector((-x, -z, y))


def ease(a, b, v):
    t = min(max((v - a) / (b - a), 0), 1)
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ mesh builder

class Build:
    def __init__(self):
        self.v, self.f, self.uv, self.m, self.shade, self.smooth, self.slots = [], [], [], [], [], [], []

    def face(self, points, mat, uv=None, shade=(1, 1, 1), smooth=False, inside=None):
        """One polygon. It is turned to look away from the point `inside`, if that is given."""
        if inside is not None:
            n = (Vector(points[1]) - Vector(points[0])).cross(Vector(points[2]) - Vector(points[0]))
            if n.dot(sum((Vector(p) for p in points), Vector()) / len(points) - inside) < 0:
                points, uv = points[::-1], uv and uv[::-1]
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
        self.shade += [(*(min(c / SHADE, 1) for c in shade), 1)] * len(points)
        self.smooth.append(smooth)

    def box(self, centre, size, mat, turn=(0, 0, 0), jitter=0, shade=(1, 1, 1), along=None, at=Vector()):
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
            self.face([r @ c[i] + Vector(centre) + at for i in q], mat, uv, shade, inside=Vector(centre) + at)

    def object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for s in self.slots:
            me.materials.append(MATERIALS.setdefault(s, bpy.data.materials.new("M_Village_" + s)))
        me.polygons.foreach_set("material_index", self.m)
        me.polygons.foreach_set("use_smooth", self.smooth)
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(self.uv, float).ravel())
        me.color_attributes.new("shade", "FLOAT_COLOR", "CORNER").data.foreach_set("color", np.array(self.shade, float).ravel())
        if any(self.smooth):
            b = bmesh.new()
            b.from_mesh(me)
            bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-4)
            b.to_mesh(me)
            b.free()
        me.update()
        o = bpy.data.objects.new(name, me)
        S.collection.objects.link(o)
        return o


def frustum(b, r0, r1, h, sides, mat, shade=(1, 1, 1)):
    ring = lambda r, z: [Vector((math.cos(a) * r, math.sin(a) * r, z)) for a in (i * 2 * math.pi / sides for i in range(sides))]
    lo, hi = ring(r0, 0), ring(r1, h)
    for i in range(sides):
        j = (i + 1) % sides
        b.face([lo[i], lo[j], hi[j], hi[i]], mat, shade=shade, smooth=True)


def export(name, *objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(args.out, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", path_mode="STRIP", colors_type="LINEAR")
    print("made", name, [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objects], "triangles")

# ------------------------------------------------------------------ ground


def beyond(x, z, x0, x1, z0, z1):
    return math.hypot(max(x0 - x, x - x1, 0), max(z0 - z, z - z1, 0))


def height(x, z):
    """Rise of the ground above its level. It stays flat where people walk, because their floor is a plain box."""
    outside = min(beyond(x, z, -8.6, 8.6, 9, 26), beyond(x, z, -7.2, 7.2, -10.5, 10))
    glade = ease(4.5, 8.5, math.hypot(x - GLADE[0], z - GLADE[1]))
    n = noise.noise(Vector((x * .11, z * .11, 3.1))) + .45 * noise.noise(Vector((x * .31, z * .31, 9.7)))
    rise = ease(0, 9, outside) * (.55 + 1.5 * n) * glade
    small = noise.noise(Vector((x * .8, z * .8, 1.2)))
    wild = ease(0, 2.5, outside) * glade
    small = .05 * small * wild + (.008 * small - .010) * (1 - wild)
    # The earth of the path lies lower, so that its stones end where the feet are.
    dip = -.055 * (1 - ease(1.0, 1.45, abs(x))) * ease(9.6, 11, z) * (1 - ease(27, 32, z))
    for hx, hz in HOUSES:
        rise *= ease(3.5, 7, math.hypot(x - hx, z - hz))
    edge = math.hypot(x, z - 8)
    return rise + small + dip - 1.2 * ease(34, 38, edge)


def island():
    b = Build()
    rings, spokes = 104, 176
    radius = [38 * (i / rings) ** .92 for i in range(rings + 1)] + [38.4, 37]
    P = [[(math.sin(a) * r, 8 + math.cos(a) * r) for a in (k * 2 * math.pi / spokes for k in range(spokes))] for r in radius]
    H = [[U(x, GROUND + height(x, z), z) for x, z in row] for row in P[:-1]]
    H[-1] = [p - Vector((0, 0, .5 + .5 * noise.noise(p * .6))) for p in H[-1]]
    H.append([U(x, GROUND - 5 + 2 * noise.noise(Vector((x * .3, z * .3, 0))), z) for x, z in P[-1]])
    for i in range(len(radius) - 1):
        for k in range(spokes):
            j = (k + 1) % spokes
            q = [H[i][k], H[i][j], H[i + 1][j], H[i + 1][k]]
            b.face(q[1:] if i == 0 else q, "Ground", smooth=True)
    o = b.object("SM_Island")
    if o.data.polygons[500].normal.z < 0:
        o.data.flip_normals()
    return o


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
                top = GROUND + height(0, cz) + .064 + R(-.012, .012)
                pts = [(math.cos(a), math.sin(a)) for a in (i * 2 * math.pi / n + R(-.22, .22) for i in range(n))]
                # Pulled toward the corners of its cell, so neighbours almost meet.
                pts = [(px * min(1 / max(abs(px), abs(py)), 1.22), py * min(1 / max(abs(px), abs(py)), 1.22)) for px, py in pts]
                tilt = (R(-.008, .008), R(-.008, .008))
                ring = lambda k, y: [U(cx + px * w * .465 * k, y + px * tilt[0] + py * tilt[1], cz + py * depth * .46 * k) for px, py in pts]
                s, t, u = ring(1, top - .1), ring(1, top - .015), ring(.93, top)
                shade, du, g = R(0, 9), R(0, 9), R(.86, 1.12)
                middle = U(cx, top - .05, cz)
                b.face(u, "Path", [(p.x * .45 + shade, p.y * .45 + du) for p in u], (g, g, g), inside=middle)
                for i in range(n):
                    j = (i + 1) % n
                    for lo, hi in ((s, t), (t, u)):
                        q = (lo[i], lo[j], hi[j], hi[i])
                        b.face(q, "Path", [(p.x * .45 + shade, p.y * .45 + du + p.z) for p in q], (g, g, g), inside=middle)
            x += w
        z += depth
    return b.object("SM_Flagstones")

# ------------------------------------------------------------------ houses


def house(name, far):
    """Stone foot, timber frame, plaster, tiled gable roof. The front looks toward -Y. `far` leaves out what is small."""
    b = Build()
    grey = lambda lo=.84, hi=1.12: (lambda g: (g, g, g))(R(lo, hi))
    for side in range(4):
        long, reach = (6.3, 2.6) if side % 2 == 0 else (5.3, 3.1)
        turn = side * math.pi / 2
        if far:
            b.box(Matrix.Rotation(turn, 3, "Z") @ Vector((0, -reach, .3)), (long, .28, .6), "Stone", (0, 0, turn))
            continue
        for row in range(2):
            p = -long / 2
            while p < long / 2:
                w = min(R(.4, .8), long / 2 - p + .05)
                c = Matrix.Rotation(turn, 3, "Z") @ Vector((p + w / 2, -reach, .15 + row * .3))
                b.box(c, (w - .03, .28 + R(-.04, .04), .285), "Stone", (0, 0, turn), .018, grey())
                p += w
    warm = lambda: (lambda g: (g, g * .97, g * .92))(R(.9, 1.05))
    b.box((0, 0, 2.0), (5.8, 4.8, 2.9), "Plaster", shade=warm())
    rise, half = 2.65, 2.4
    for s in (-1, 1):
        t = [Vector((s * 2.9, -half, 3.4)), Vector((s * 2.9, half, 3.4)), Vector((s * 2.9, 0, 3.4 + rise * .93))]
        b.face(t if s > 0 else t[::-1], "Plaster", shade=warm())
    T = lambda c, s, turn=(0, 0, 0): b.box(c, s, "Wood", turn, 0 if far else .012, grey())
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
    slope = math.atan2(rise, half)
    run = math.hypot(rise, half) + .75
    for s in (-1, 1):
        d = Vector((0, s * math.cos(slope), -math.sin(slope)))
        up = Vector((0, s * math.sin(slope), math.cos(slope)))
        top = Vector((0, 0, 3.52 + rise))
        turn = (-s * slope, 0, 0)
        b.box(top + d * run / 2, (7.3, run, .07), "Wood", turn, along=0)
        rows = 12
        for r in range(rows):
            x, wide = -3.75 + (r % 2) * .17, .335
            if far:
                x, wide = -3.72, 1.24
            while x < 3.70:
                b.box(top + d * ((r + .5) * run / rows + .05 + (0 if far else R(-.02, .02))) + up * (.075 + R(0, .018)) + Vector((x + wide / 2, 0, 0)),
                      (wide - (0 if far else .022), run / rows * 1.28, .045), "Roof", (turn[0] + s * -.075, 0 if far else R(-.02, .02), 0), 0 if far else .006, grey(.88, 1.16), 1)
                x += wide
        for x in (-3.72, 3.72):
            b.box(top + d * run / 2 + Vector((x, 0, 0)) - up * .02, (.1, run + .05, .24), "Wood", turn, along=1)
        if not far:
            for i in range(9):
                b.box(top + d * (run - .33) - up * .1 + Vector((-3.4 + i * .85, 0, 0)), (.1, .62, .12), "Wood", turn, along=1)
    for i in range(1 if far else 16):
        b.box((0, 0, 3.66 + rise) if far else (-3.6 + i * .48, 0, 3.66 + rise), (7.7 if far else .5, .3, .17), "Roof", (0, 0 if far else R(-.03, .03), 0), 0 if far else .012, along=0)
    if far:
        b.box((-1.6, .75, 5.65), (.8, .8, 1.95), "Stone")
    else:
        for r in range(8):
            for q in ((-.2, -.2), (.2, -.2), (.2, .2), (-.2, .2)):
                b.box((-1.6 + q[0], .75 + q[1], 4.75 + r * .24), (.4, .4, .225), "Stone", (0, 0, R(-.05, .05)), .02, grey())
    b.box((-1.6, .75, 6.7), (.98, .98, .13), "Stone", jitter=.02)
    for i in range(1 if far else 5):
        b.box((0, -2.5, 1.65) if far else (-.42 + i * .21, -2.5, 1.65), (1.05 if far else .2, .08, 2.0), "Wood", along=2, shade=grey())
    if not far:
        for z in (1.05, 2.25):
            b.box((0, -2.56, z), (1.0, .04, .12), "Wood")
    for x in (-.62, .62):
        T((x, -2.52, 1.7), (.16, .2, 2.2))
    T((0, -2.54, 2.82), (1.6, .26, .2))
    b.box((0, -2.95, .22), (1.6, .7, .22), "Stone", jitter=.02)
    b.box((0, -3.4, .08), (1.9, .6, .2), "Stone", jitter=.03)
    for x in (-1.9, 1.9):
        b.box((x, -2.46, 2.1), (.86, .05, .98), "Window")
        for dx in (-.47, 0, .47):
            T((x + dx, -2.5, 2.1), (.07 if dx == 0 else .1, .1, 1.1))
        for z in (1.58, 2.1, 2.62):
            T((x, -2.5, z), (1.02, .1, .06 if z == 2.1 else .1))
        T((x, -2.58, 1.5), (1.24, .28, .08))
        for s in (-1, 1):
            for k in range(1 if far else 3):
                b.box((x + s * (.75 if far else .62 + k * .13), -2.53, 2.1), (.385 if far else .125, .05, 1.08), "Wood", along=2, shade=grey())
    return b.object(name)

# ------------------------------------------------------------------ trees, fence, stones


def pine(name, seed, far):
    """Skirts of drooping boughs, each a flat pointed leaf shape, darker inside than at the tips."""
    r = random.Random(seed)
    b = Build()
    frustum(b, .26, .05, 6.6, 5 if far else 8, "Bark")
    tiers = 11
    for t in range(tiers):
        k = t / (tiers - 1)
        z, reach = .95 + 5.6 * k ** .93, (1 - k) ** .85 * 2.0 + .22
        n = int((13 - 6 * k) * (.62 if far else 1))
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
            leaf = ((root, side[0], mid), .62), ((root, mid, side[1]), .70), ((mid, side[0], notch[0]), .9), ((mid, notch[0], tip), 1.12), ((mid, tip, notch[1]), 1.2), ((mid, notch[1], side[1]), .95)
            if far:
                leaf = ((root, side[0], tip), .92), ((root, tip, side[1]), .98)
            for pts, m in leaf:
                b.face(pts, "Pine", shade=(m * g * .95, m * g, m * g * .98))
    top = Vector((0, 0, 7.35))
    for i in range(5):
        a, c = i * 1.257, (i + 1) * 1.257
        b.face((Vector((math.cos(a) * .2, math.sin(a) * .2, 6.3)), Vector((math.cos(c) * .2, math.sin(c) * .2, 6.3)), top), "Pine")
    o = b.object(name)
    # Normals point away from the trunk, so the light falls on the tree as one mass and not on every leaf.
    me = o.data
    me.normals_split_custom_set([(Vector((*me.vertices[l.vertex_index].co.xy, 0)) * .8 + Vector((0, 0, .55))).normalized() for l in me.loops])
    return o


def fence():
    b = Build()
    grey = lambda: (lambda g: (g, g, g))(R(.85, 1.15))
    for side in (-1, 1):
        for i in range(8):
            x, z = side * 8.6, 10.5 + i * 2
            b.box((0, 0, .45), (.15, .15, 1.4), "Wood", (R(-.05, .05), R(-.05, .05), R(-.3, .3)), .018, grey(), at=U(x, GROUND, z))
            if i < 7:
                for y in (.42, .10):
                    b.box((R(-.03, .03), 0, 0), (.07, 2.25, .13), "Wood", (R(-.035, .035), 0, R(-.03, .03)), .016, grey(), at=U(x, y, z + 1))
    return b.object("SM_Fence")


g = random.Random(21)


def pebbles():
    b = Build()
    for _ in range(170):
        x, z = g.uniform(-20, 20), g.uniform(9.5, 31)
        if abs(x) < 1.4 or (abs(x) < 7 and z < 10):
            continue
        if g.random() < .6:
            x = math.copysign(g.uniform(1.4, 1.9), x)
        s, k = g.uniform(.05, .17), g.uniform(.8, 1.1)
        b.box((0, 0, 0), (s * 1.5, s, s * .8), "Path", (g.uniform(-.3, .3), g.uniform(-.3, .3), g.uniform(0, 3)), s * .22, (k, k, k), at=U(x, GROUND + height(x, z) + s * .15, z))
    return b.object("SM_Pebbles")


def red_rocks():
    """The rocks behind the glade: worn layers, wider at the foot."""
    b = Build()
    for i, (x, z, size) in enumerate(((10.6, -16.5, 1.9), (13.2, -18.2, 2.6), (17.4, -18.6, 1.6), (19.6, -17.6, 1.1), (9.4, -13.4, 1.1), (21.8, -18.4, .8))):
        r = random.Random(40 + i)
        rows, spokes = 8, 11
        lean, turn = Vector((r.uniform(-.25, .25), r.uniform(-.25, .25), 0)), r.uniform(0, 6.28)
        base = U(x, GROUND + height(x, z) - .3 * size, z)
        ring = []
        for k in range(rows + 1):
            t = k / rows
            # Each layer steps in a little, and some stand out again.
            wide = (1.02 - .52 * t ** 1.6) * (1 + (.09 if k % 2 else -.05)) * (0 if k > rows else 1)
            points = []
            for s in range(spokes):
                a = s * 2 * math.pi / spokes + turn
                way = Vector((math.cos(a), math.sin(a) * .8, 0))
                rough = 1 + .30 * noise.noise(way * 1.3 + Vector((i * 7, 0, t * 1.1))) + r.uniform(-.045, .045)
                points.append(base + (way * wide * rough + lean * t + Vector((0, 0, t * 1.75 + r.uniform(-.03, .03)))) * size)
            ring.append(points)
        middle = [sum(p, Vector()) / spokes for p in ring]
        for k in range(rows):
            tone = r.uniform(.80, 1.18)
            for s in range(spokes):
                q = (ring[k][s], ring[k][(s + 1) % spokes], ring[k + 1][(s + 1) % spokes], ring[k + 1][s])
                b.face(q, "RedRock", [((s + (c in (1, 2))) * .3, p.z * .5) for c, p in enumerate(q)], (tone, tone, tone), inside=(middle[k] + middle[k + 1]) / 2)
        for s in range(spokes):
            q = (ring[rows][s], ring[rows][(s + 1) % spokes], middle[rows] + Vector((0, 0, .12 * size)))
            b.face(q, "RedRock", [(p.x * .4, p.y * .4) for p in q], (1.2, 1.2, 1.2), inside=middle[0])
    return b.object("SM_RedRocks")


def places():
    """Where every pine and tuft of grass stands. The game makes the grass itself."""
    pines = []
    spots = random.Random(11)
    for i in range(52):
        a, d = spots.uniform(0, 6.283), spots.uniform(20.5, 35)
        x, z, k, yaw = math.sin(a) * d, 8 + math.cos(a) * d, spots.uniform(.8, 1.5), spots.uniform(0, 6.28)
        if (abs(x) < 4 and z > 0) or math.hypot(x - GLADE[0], z - GLADE[1]) < 6 or any(math.hypot(x - hx, z - hz) < 5.5 for hx, hz in HOUSES):
            continue
        pines.append((x, GROUND + height(x, z) - .05, z, math.degrees(yaw), k))
    tufts = []
    while len(tufts) < 7500:
        x, z = g.uniform(-24, 25), g.uniform(-15, 33)
        if beyond(x, z, -6.5, 6.5, -9.4, 9.9) < .1 or (abs(x) < 1.35 and z > 9.6) or any(math.hypot(x - hx, z - hz) < 2.9 for hx, hz in HOUSES):
            continue
        near_edge = min(abs(abs(x) - 1.5) if z > 9.6 else 9, abs(abs(x) - 8.6) if 10 < z < 25 else 9, abs(z - 10.1) if abs(x) < 7 else 9,
                        min(abs(max(abs(x - hx), abs(z - hz)) - 3.4) for hx, hz in HOUSES))
        patch = noise.noise(Vector((x * .35, z * .35, 5))) + .5 * noise.noise(Vector((x * 1.1, z * 1.1, 2)))
        # Grass gathers at edges and in patches. The walked ground between stays open.
        want = .95 * math.exp(-near_edge * 3.2) + max(0, patch - .26) * (1.7 if abs(x) > 3 else .5)
        # Behind the granary only the glade is ever seen.
        if z < 4:
            want *= ease(13, 9, math.hypot(x - GLADE[0], z - GLADE[1])) if x > 0 else 0
        if g.random() < want:
            tufts.append((x, GROUND + height(x, z) - .01, z, g.uniform(0, 6.28), g.choice((.22, .3, .4)) * g.uniform(.6, 1.25)))
    for name, rows in (("Pines", pines), ("Grass", tufts)):
        with open(os.path.join(args.out, name + ".bytes"), "wb") as f:
            f.write(struct.pack(f"<{len(rows) * 5}f", *(v for row in rows for v in row)))
    print("made", len(pines), "pines and", len(tufts), "tufts")


export("SM_Island", island())
export("SM_Flagstones", flagstones())
export("SM_House", house("SM_House_LOD0", False), house("SM_House_LOD1", True))
for i in range(4):
    export(f"SM_Pine{i}", pine(f"SM_Pine{i}_LOD0", i, False), pine(f"SM_Pine{i}_LOD1", i, True))
export("SM_Fence", fence())
export("SM_Pebbles", pebbles())
export("SM_RedRocks", red_rocks())
places()
print("ground at the marks", {k: round(height(*k), 3) for k in ((0, 17.5), (1.5, 16.4), (-4, 11.3), (18, -9), (19.3, -9.6), (3.4, 19.5), (8, 20), (0, 25))})
