"""Builds the whole granary and its props for the game: 12 x 18 m inside, door toward -Y, a hole in the roof near the back.

  blender --background --factory-startup --python Tools/Blender/anime/build_granary.py -- --tex <dir> [--fbx <dir>] [--out <dir>]

File names, origins and sizes match the first low-poly set, so each FBX replaces the old one in place.
Materials are plain lit PBR (URP/Lit). Every prop is one mesh with one slot per material.
"""
import argparse
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import motion  # noqa: E402
import mw_anime as mw  # noqa: E402
import scenery as sc  # noqa: E402
from scenery import beam, emit, light, pbr, planks, sack  # noqa: E402

W, L = 6.0, 9.0                 # half width and half length
WALL_H, RIDGE = 4.2, 8.0
DOOR_W, DOOR_H = 3.2, 3.2
HOLE_X, HOLE_Y = (1.1, 3.3), (4.0, 6.6)      # opening in the +X slope, over the back of the room


def join(name, before):
    """Everything made since `before` becomes one object with its origin at the world origin."""
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH" and o not in before]
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        world = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = world
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(obs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    return ob


def asset(fn):
    def run(*args):
        before = set(bpy.context.scene.objects)
        fn(*args)
        return join(fn.__doc__.split()[0], before)
    return run


def roof_z(x):
    return WALL_H + (RIDGE - WALL_H) * (1 - abs(x) / W)


@asset
def shell(M):
    """SM_Granary_Shell floor, walls inside and out, footing and door frame"""
    planks("floor", (-W, -L, 0), (2 * W, 0, 0), (0, 2 * L, 0), M["Floor"], 2.8, .34, joints=True, spans=lambda s: floor_cuts())
    for m in (-1, 1):
        # u x v is the side a panel faces, so inside and outside run in opposite directions
        y0, y1 = (L, -L) if m > 0 else (-L, L)
        planks("in", (m * (W - .06), y0, 0), (0, y1 - y0, 0), (0, 0, WALL_H), M["Wall"], 2.4, .32)
        planks("out", (m * (W + .06), y1, 0), (0, y0 - y1, 0), (0, 0, WALL_H), M["Wall"], 2.4, .32)
        beam("foot", (m * (W + .02), -L - .16, .14), (m * (W + .02), L + .16, .14), .40, .46, M["Stone"], wobble=.012, step=.9)
    for end in (-1, 1):
        def spans(s, sign):
            x = (-W + s) * sign
            top = roof_z(x)
            return [(DOOR_H, top)] if end < 0 and abs(x) < DOOR_W / 2 else [(0, top)]
        for face in (-1, 1):                        # face: the way the panel looks along Y
            sign = -face
            x0 = -W * sign
            planks("end", (x0, end * L + face * .06, 0), (2 * W * sign, 0, 0), (0, 0, RIDGE), M["Wall"], 2.4, .32, spans=lambda s, g=sign: spans(s, g))
        for a, b in (((-W - .2, -DOOR_W / 2 - .1), (DOOR_W / 2 + .1, W + .2)) if end < 0 else ((-W - .2, W + .2),)):
            beam("foot", (a, end * (L + .02), .14), (b, end * (L + .02), .14), .40, .46, M["Stone"], wobble=.012, step=.9)
    for m in (-1, 1):
        beam("jamb", (m * (DOOR_W / 2 + .1), -L, 0), (m * (DOOR_W / 2 + .1), -L, DOOR_H + .22), .28, .40, M["Beam"], up=(0, 1, 0), step=.5)
    beam("lintel", (-DOOR_W / 2 - .5, -L, DOOR_H + .14), (DOOR_W / 2 + .5, -L, DOOR_H + .14), .42, .30, M["Beam"], step=.5)
    beam("step", (-DOOR_W / 2, -L, -.05), (DOOR_W / 2, -L, -.05), .42, .12, M["Stone"], wobble=.004, step=.8)


def floor_cuts():
    cuts = [0, sc.rnd.uniform(3, 7), sc.rnd.uniform(10, 15), 2 * L]
    return list(zip(cuts, cuts[1:]))


@asset
def frame(M):
    """SM_Granary_Frame posts, tie beams, braces, rafters and ridge"""
    B = M["Beam"]
    for y in range(-8, 9, 4):
        for m in (-1, 1):
            beam("post", (m * (W - .30), y, 0), (m * (W - .30), y, WALL_H), .32, .32, B, up=(0, 1, 0), step=.6, wobble=.010)
            beam("pad", (m * (W - .30), y, -.02), (m * (W - .30), y, .20), .46, .46, M["Stone"], up=(0, 1, 0), wobble=.010)
            beam("brace", (m * (W - .42), y, WALL_H - 1.25), (m * (W - 1.55), y, WALL_H - .20), .17, .18, B, up=(0, 1, 0), step=.5)
            beam("strut", (m * .16, y, WALL_H + 1.35), (m * 2.1, y, WALL_H + .10), .15, .16, B, up=(0, 1, 0), step=.5)
        beam("tie", (-W + .1, y, WALL_H - .10), (W - .1, y, WALL_H - .10), .32, .38, B, step=.6, wobble=.010)
        beam("king", (0, y, WALL_H), (0, y, RIDGE - .3), .24, .24, B, up=(0, 1, 0), step=.6)
    beam("ridge", (0, -L - .5, RIDGE - .24), (0, L + .5, RIDGE - .24), .26, .30, B, step=.9)
    for m in (-1, 1):
        beam("plate", (m * (W - .26), -L, WALL_H - .02), (m * (W - .26), L, WALL_H - .02), .28, .24, B, step=.9)
        beam("sill", (m * (W - .14), -L, .10), (m * (W - .14), L, .10), .16, .20, B, step=.9)
        beam("rail", (m * (W - .12), -L, 1.55), (m * (W - .12), L, 1.55), .12, .16, B, step=.9)
        x = 3.0
        beam("purlin", (m * x, -L - .5, roof_z(x) - .30), (m * x, L + .5, roof_z(x) - .30), .20, .22, B, step=.9)
        for i in range(19):
            y = -L + i
            if m > 0 and HOLE_Y[0] < y < HOLE_Y[1]:        # two rafters are snapped at the hole
                j = .25 * (i % 2)
                beam("rafter", (m * .12, y, RIDGE - .20), (m * (HOLE_X[0] + j), y, roof_z(HOLE_X[0] + j) - .11), .12, .15, B, step=.7)
                beam("rafter", (m * (HOLE_X[1] - j), y, roof_z(HOLE_X[1] - j) - .11), (m * (W + .5), y, roof_z(W + .5) - .11), .12, .15, B, step=.7)
            else:
                beam("rafter", (m * .12, y, RIDGE - .20), (m * (W + .5), y, roof_z(W + .5) - .11), .12, .15, B, step=.7)


@asset
def roof(M):
    """SM_Granary_Roof boards seen from inside, shakes outside, and the hole"""
    run = W + .7
    g = random.Random(5)
    rise = (RIDGE - WALL_H) / W
    slope = math.hypot(1, rise)
    n0, n1 = -L - .6, L + .6
    for m in (-1, 1):
        ridge, eave = Vector((0, 0, RIDGE - .02)), Vector((m * run, 0, RIDGE - .02 - run * rise))
        along = eave - ridge
        a, b = (n0, n1) if m > 0 else (n1, n0)

        def spans(s, m=m, a=a, b=b):
            y = a + math.copysign(s, b - a)
            whole = along.length
            if m > 0 and HOLE_Y[0] < y < HOLE_Y[1]:
                return [(0, (HOLE_X[0] + g.uniform(-.15, .30)) * slope), ((HOLE_X[1] + g.uniform(-.40, .12)) * slope, whole)]
            return [(0, whole)]
        planks("under", ridge + Vector((0, a, 0)), (0, b - a, 0), along, M["Wall"], 2.4, .30, spans=spans)
        # shakes: short overlapping boards in courses, each tipped up at its lower edge
        d = along.normalized()
        up = Vector((-d.z * m, 0, d.x * m)) if d.x * m > 0 else Vector((d.z * m, 0, -d.x * m))
        rows, step = 17, along.length / 17
        p = mw.Part()
        for r in range(rows):
            y = n0 - g.uniform(0, .2)
            while y < n1:
                w = g.uniform(.26, .42)
                mid, x = y + w / 2, (r + .5) * step / slope
                hole = m > 0 and HOLE_Y[0] - .1 < mid < HOLE_Y[1] + .1 and HOLE_X[0] - .1 < x < HOLE_X[1] + .15
                if not hole:
                    l, lift, strip, off = step * g.uniform(1.25, 1.40), g.uniform(.045, .065), g.randrange(8), g.random()
                    o = ridge + d * (r * step) + Vector((0, 0, 0))
                    top0, top1 = o + up * .035, o + d * l + up * lift
                    ya, yb = max(y + .006, n0), min(y + w - .006, n1)
                    pts = [[top0, top1, top1 - up * .035], [top0, top1, top1 - up * .035]]
                    rws = [[Vector((q.x, yy, q.z)) for yy in (ya, yb)] for q in pts[0]]
                    f0 = len(p.f)
                    p.grid(rws, closed=False, flip=m > 0)
                    for k in range(f0, len(p.f)):
                        p.uv[k] = [((strip + .04 + .92 * u) / 8, off + v * .45) for u, v in p.uv[k]]
                y += w
        ob = p.build("shakes", M["Roof"], outline=0, weld=False)
        ob.data.shade_flat()
    beam("cap", (0, n0 - .05, RIDGE + .06), (0, n1 + .05, RIDGE + .06), .46, .14, M["Beam"], step=.8)
    for y in (n0, n1):
        for m in (-1, 1):
            beam("barge", (0, y, RIDGE + .01), (m * run, y, RIDGE + .01 - run * rise), .07, .28, M["Beam"], step=.8)


@asset
def door(M):
    """SM_Granary_Door both leaves, closed"""
    for m in (-1, 1):
        x0, x1 = (0.01, DOOR_W / 2 - .03) if m > 0 else (-DOOR_W / 2 + .03, -.01)
        planks("leaf", (x0, -L - .05, .02), (x1 - x0, 0, 0), (0, 0, DOOR_H - .05), M["Wall"], 2.4, .26)
        planks("leaf", (x1, -L + .05, .02), (x0 - x1, 0, 0), (0, 0, DOOR_H - .05), M["Wall"], 2.4, .26)
        for z in (.45, 1.6, 2.75):
            beam("strap", (x0 + .04, -L - .075, z), (x1 - .02, -L - .075, z), .03, .09, M["Iron"], wobble=.001, step=.6)
            beam("ledge", (x0 + .04, -L + .09, z), (x1 - .02, -L + .09, z), .08, .18, M["Beam"], step=.5)
        ring = [Vector((m * .16 + .07 * math.cos(t), -L - .115 - .012 * math.sin(t), 1.18 + .07 * math.sin(t))) for t in (2 * math.pi * i / 16 for i in range(17))]
        p = mw.Part()
        mw.tube(p, ring, [(.008, .008)] * 17, 6, front=(0, -1, .01))
        p.build("ring", M["Iron"], outline=0)


def one_sack(M, *args, **kw):
    sack("sack", M["Sack"], M["Cord"], *args, sides=28, **kw)


@asset
def single(M):
    """SM_Sack one full sack standing up"""
    one_sack(M, (0, 0, 0), .4, .29, .80, seed=3)


@asset
def pile(M):
    """SM_SackPile three layers, 3.5 x 1.2 m on the floor"""
    g = random.Random(8)
    k = 0
    for layer, n in enumerate((4, 3, 2)):
        for i in range(n):
            for row in (-1, 1):
                k += 1
                one_sack(M, ((i - (n - 1) / 2) * .86 + g.uniform(-.03, .03), row * .29 + g.uniform(-.02, .02), layer * .345),
                         math.pi / 2 * (1 if g.random() < .5 else -1) + g.uniform(-.10, .10), .30, .84, True, seed=k)


@asset
def lantern(M):
    """SM_Lantern origin under the base, no bracket"""
    at = Vector((0, 0, .155))
    keep = set(bpy.context.scene.objects)
    sc.lantern(at, M["Iron"], M["Brass"], front=0, cover=.45)
    for o in list(bpy.context.scene.objects):
        if o not in keep and o.name.startswith(("SM_Lantern_Bracket", "SM_Lantern_Plate")):
            bpy.data.objects.remove(o)


@asset
def bracket(M):
    """SM_LanternBracket same origin as the lantern, wall plate .33 m behind it"""
    keep = set(bpy.context.scene.objects)
    sc.lantern(Vector((0, 0, .155)), M["Iron"], M["Brass"])
    for o in list(bpy.context.scene.objects):
        if o not in keep and not o.name.startswith(("SM_Lantern_Bracket", "SM_Lantern_Plate")):
            bpy.data.objects.remove(o)


@asset
def bench(M):
    """SM_Bench 1.8 m long, seat at .50 m"""
    for y in (-.11, .11):
        beam("seat", (-.9, y, .46), (.9, y, .46), .205, .07, M["Beam"], step=.3, wobble=.004)
    for x in (-.66, .66):
        for y in (-.12, .12):
            beam("leg", (x * 1.06, y * 1.35, 0), (x, y, .43), .075, .075, M["Beam"], up=(0, 1, 0), wobble=.003)
        beam("rail", (x, -.17, .40), (x, .17, .40), .07, .06, M["Beam"], wobble=.002)
    beam("stretcher", (-.68, 0, .17), (.68, 0, .17), .05, .07, M["Beam"], step=.3, wobble=.003)


def turned(prof, mat, n=28):
    p = sc.lathe(prof, Vector((0, 0, 0)), n)
    return p.build("turned", mat, outline=0)


@asset
def handbell(M):
    """SM_HandBell standing on its mouth, handle up, rope loop on the handle"""
    turned([(.098, .004), (.112, .000), (.118, .006), (.110, .020), (.094, .045), (.082, .080), (.074, .112), (.058, .132), (.026, .142), (.016, .150)], M["Brass"])
    turned([(.015, .146), (.020, .152), (.014, .166), (.017, .200), (.021, .235), (.017, .262), (.022, .276), (.014, .288), (.002, .291)], M["Beam"], 14)
    p = mw.Part()
    pts = [Vector((.030 * math.sin(t) + .018 * t / 9, -.034 * math.cos(t) - .010 * max(0, t - 6), .172 - .010 * t / 6)) for t in (i * .42 for i in range(22))]
    end = pts[-1]
    pts += [end + Vector((.05 * k, -.03 * k, -.045 * k - .012 * k * k)) for k in (1, 2, 2.6)]
    mw.tube(p, pts, [(.006, .006)] * len(pts), 7, front=(.01, .02, 1))
    p.build("rope", M["Cord"], outline=0)


@asset
def nametag(M):
    """SM_NameTag thin wooden slip, 7 x 11 cm, front toward -Y, on a cord"""
    g = random.Random(2)
    ring = [(-.034, 0), (.034, 0), (.0352, .05), (.034, .098), (.026, .110), (-.026, .110), (-.0345, .098), (-.0352, .05)]
    ring = [(x + g.uniform(-.0008, .0008), z + g.uniform(-.0008, .0008)) for x, z in ring]
    p = mw.Part()
    p.grid([[(x * k, y, .055 + (z - .055) * k) for x, z in ring] for y, k in ((-.005, .95), (-.0035, 1), (.0035, 1), (.005, .95))],
           cap0=True, cap1=True, flip=True, uv_fn=lambda q: (.06 + (q[0] + .036) * .9, .2 + q[2] * 1.1))
    p.build("slip", M["Tag"], outline=0).data.shade_flat()
    c = mw.Part()
    mw.tube(c, [(0, -.0065, .098), (.004, -.007, .106), (.010, 0, .128), (.006, .003, .150), (-.006, .003, .150), (-.010, 0, .128), (-.004, .007, .106), (0, .0065, .098)], [(.0022, .0022)] * 8, 6, front=(0, -1, .01))
    c.build("cord", M["Cord"], outline=0)
    rows = []                                           # inked border, so the slip reads as a written label
    for k in (.80, .765):
        rows.append([(x * k, -.0053, .050 + (z - .055) * k) for x, z in ring])
    b = mw.Part()
    b.grid(rows)
    b.build("ink", M["InkBrown"], outline=0)


@asset
def notebook(M):
    """SM_Notebook closed, lying flat, spine toward -X"""
    def slab(x0, x1, y0, y1, z0, z1, mat, r=.004):
        p = mw.Part()
        ring = [(x0 + r, y0), (x1 - r, y0), (x1, y0 + r), (x1, y1 - r), (x1 - r, y1), (x0 + r, y1), (x0, y1 - r), (x0, y0 + r)]
        p.grid([[(x, y, z) for x, y in ring] for z in (z0, z1)], cap0=True, cap1=True)
        p.build("slab", mat, outline=0).data.shade_flat()
    slab(-.074, .074, -.104, .104, 0, .004, M["Leather"])
    slab(-.068, .070, -.100, .100, .004, .024, M["Paper"], .002)
    slab(-.074, .074, -.104, .104, .024, .028, M["Leather"])
    slab(-.078, -.068, -.104, .104, .001, .027, M["Leather"])
    slab(.030, .040, -.1052, .1052, -.0004, .0290, M["Cord"], .001)


SET = {"SM_Granary_Shell": shell, "SM_Granary_Frame": frame, "SM_Granary_Roof": roof, "SM_Granary_Door": door, "SM_Sack": single, "SM_SackPile": pile, "SM_Lantern": lantern,
       "SM_LanternBracket": bracket, "SM_Bench": bench, "SM_HandBell": handbell, "SM_NameTag": nametag, "SM_Notebook": notebook}


def materials():
    T = lambda n: pbr("M_Granary_" + n, "T_Granary_" + n)      # noqa: E731
    return {**{n: T(n) for n in ("Wall", "Floor", "Beam", "Sack", "Roof", "Stone")},
            "Cord": pbr("M_Granary_Cord", color=(150, 104, 62), rough=.9), "Iron": pbr("M_Lantern_Iron", color=(92, 84, 82), metallic=.9, rough=.42),
            "Brass": pbr("M_Lantern_Brass", color=(214, 160, 84), metallic=1.0, rough=.28), "Tag": pbr("M_NameTag", color=(214, 176, 124), rough=.7),
            "InkBrown": pbr("M_NameTag_Ink", color=(74, 46, 38), rough=.8), "Leather": pbr("M_Notebook_Leather", color=(116, 62, 44), rough=.55),
            "Paper": pbr("M_Notebook_Paper", color=(232, 218, 190), rough=.9)}


def place(ob, at, yaw=0.0):
    o = bpy.data.objects.new(ob.name + "_i", ob.data)
    o.location, o.rotation_euler = at, (0, 0, math.radians(yaw))
    bpy.context.scene.collection.objects.link(o)
    return o


def preview(A, out):
    """The room as the demo lays it out, by lantern and moonlight."""
    for n, o in A.items():
        o.hide_render = not n.startswith("SM_Granary")
    for y in (-5.8, -2.0, 2.0, 6.0):
        place(A["SM_SackPile"], (-4.95, y, 0), 90)
        place(A["SM_SackPile"], (4.95, y + .4, 0), 90)
    for x in (-2, 2):
        place(A["SM_SackPile"], (x, 8.2, 0))
    place(A["SM_Sack"], (-3.6, -4.3, 0), 25); place(A["SM_Sack"], (3.7, 3.9, 0), 70)
    for x, y, yaw in ((-5.21, -4, 90), (5.21, 0, -90), (-5.21, 4, 90), (5.21, 8, -90), (2.35, -9.39, 0), (-2.35, -9.39, 0)):
        place(A["SM_Lantern"], (x, y, 2.35), yaw); place(A["SM_LanternBracket"], (x, y, 2.35), yaw)
        light("Lamp", "POINT", (x - math.copysign(.30, x) if abs(y) < 9 else x, y - (.3 if abs(y) > 9 else 0), 2.45), 120, (1.0, .58, .26), .08)
    for o in bpy.context.scene.objects:
        if o.name.startswith("SM_Lantern"):
            o.visible_shadow = False
    s = mw.scene((1600, 900), samples=32)
    s.render.film_transparent = False
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (.030, .040, .085, 1)
    moon = light("Moon", "SPOT", (5.4, 4.6, 12), 26000, (.30, .46, 1.0), .05, (.6, 3.4, 0))
    moon.data.spot_size = math.radians(34)
    fill = light("Fill", "POINT", (0, -1.5, 3.6), 110, (.38, .48, 1.0), 1.2)
    fill.data.use_shadow = False
    A["SM_Granary_Door"].hide_render = True
    mw.camera((.9, -8.2, 1.75), (-.2, 3.0, 2.0), lens=20)
    mw.shoot(os.path.join(out, "granary_inside.png"))
    mw.camera((-2.8, 6.2, 1.6), (1.6, -3.0, 1.9), lens=20)
    mw.shoot(os.path.join(out, "granary_inside_back.png"))
    A["SM_Granary_Door"].hide_render = False
    light("Sun", "SUN", (0, 0, 20), 2.4, (1.0, .74, .52), target=(6, 9, 8))
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (.40, .32, .34, 1)
    mw.camera((9.5, -23, 4.4), (.6, -3, 3.2), lens=32)
    mw.shoot(os.path.join(out, "granary_outside.png"))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--tex", required=True)
    ap.add_argument("--fbx")
    ap.add_argument("--out")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    mw.TEX = os.path.abspath(a.tex)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    M = materials()
    A = {}
    for n, f in SET.items():
        A[n] = f(M)
        assert A[n].name == n, (A[n].name, n)
        d = A[n].dimensions
        print("ASSET", n, "tris", sum(len(p.vertices) - 2 for p in A[n].data.polygons), "size %.2f x %.2f x %.2f" % tuple(d), [m.name for m in A[n].data.materials])
    if a.fbx:
        os.makedirs(a.fbx, exist_ok=True)
        for n, o in A.items():
            motion.export(os.path.join(a.fbx, n + ".fbx"), None, [o])
    if a.out:
        os.makedirs(a.out, exist_ok=True)
        preview(A, a.out)
