"""Look test: one corner of the granary in the anime style, with Eren standing in it.

  blender -b -P build_granary_corner.py -- --tex <textures> --out <image.png> [--scale 0.5] [--blend <file>]
"""
import argparse
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_eren  # noqa: E402
import mw_anime as mw  # noqa: E402
import rig_eren  # noqa: E402

LINE = (49, 32, 25)
LANTERN = Vector((-.62, -.34, 1.80))
rnd = random.Random(4)


def painted(name, tex, mask=None, bands=5.0, amount=.35):
    """Painted texture times real light, with the light partly posterised so it reads as brush steps."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new

    def math_(op, a, b):
        n = N("ShaderNodeMath")
        n.operation = op
        for i, x in enumerate((a, b)):
            if hasattr(x, "links"):
                L(x, n.inputs[i])
            else:
                n.inputs[i].default_value = x
        return n.outputs[0]
    dif, s2r, sep = N("ShaderNodeBsdfDiffuse"), N("ShaderNodeShaderToRGB"), N("ShaderNodeSeparateColor")
    dif.inputs[0].default_value = (1, 1, 1, 1)
    sep.mode = "HSV"
    L(dif.outputs[0], s2r.inputs[0])
    L(s2r.outputs[0], sep.inputs[0])
    root = math_("POWER", sep.outputs[2], .5)          # even steps to the eye, not in linear light
    uv, mp, nz = N("ShaderNodeUVMap"), N("ShaderNodeMapping"), N("ShaderNodeTexNoise")
    mp.inputs["Scale"].default_value = (26, 2.2, 1)    # step edges break up along the grain like dry brush
    nz.inputs["Scale"].default_value = 1
    L(uv.outputs[0], mp.inputs[0]); L(mp.outputs[0], nz.inputs["Vector"])
    jit = math_("MULTIPLY", math_("SUBTRACT", nz.outputs[0], .5), 2.4 if not mask else .5)
    step = math_("DIVIDE", math_("FLOOR", math_("ADD", math_("ADD", math_("MULTIPLY", root, bands), .5), jit), 0), bands)
    v = math_("ADD", math_("MULTIPLY", step, amount), math_("MULTIPLY", root, 1 - amount))
    com = N("ShaderNodeCombineColor")
    com.mode = "HSV"
    L(sep.outputs[0], com.inputs[0]); L(sep.outputs[1], com.inputs[1]); L(math_("MULTIPLY", v, v), com.inputs[2])
    t = N("ShaderNodeTexImage")
    t.image, t.extension = mw.image(tex), "MIRROR"      # textures do not tile, so runs longer than one mirror

    def mul(a, b, f=1.0):
        n = N("ShaderNodeMix")
        n.data_type, n.blend_type = "RGBA", "MULTIPLY"
        for s, x in ((n.inputs[0], f), (n.inputs[6], a), (n.inputs[7], b)):
            if hasattr(x, "links"):
                L(x, s)
            else:
                s.default_value = x
        return n.outputs[2]
    c = mul(t.outputs[0], com.outputs[0])
    if mask:
        k = N("ShaderNodeTexImage")
        k.image = mw.image(mask, True)
        ks = N("ShaderNodeSeparateColor")
        L(k.outputs[0], ks.inputs[0])
        c = mul(c, (.54, .42, .40, 1), math_("LESS_THAN", ks.outputs[0], .25))
    ao = N("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = .22
    c = mul(c, ao.outputs["Color"], .75)
    em, out = N("ShaderNodeEmission"), N("ShaderNodeOutputMaterial")
    L(c, em.inputs[0]); L(em.outputs[0], out.inputs[0])
    return m


def emit(name, color, strength=1.0, tex=None):
    """Flat glow. With tex it is additive."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new
    em, out = N("ShaderNodeEmission"), N("ShaderNodeOutputMaterial")
    em.inputs[0].default_value, em.inputs[1].default_value = (*mw.srgb(color), 1), strength
    if tex:
        t, s, tr, add = N("ShaderNodeTexImage"), N("ShaderNodeMath"), N("ShaderNodeBsdfTransparent"), N("ShaderNodeAddShader")
        t.image = mw.image(tex, True)
        s.operation = "MULTIPLY"
        s.inputs[1].default_value = strength
        L(t.outputs[0], s.inputs[0]); L(s.outputs[0], em.inputs[1])
        L(em.outputs[0], add.inputs[0]); L(tr.outputs[0], add.inputs[1]); L(add.outputs[0], out.inputs[0])
        m.surface_render_method = "BLENDED"
    else:
        L(em.outputs[0], out.inputs[0])
    return m


def sheet(name, origin, u, v, mat, metres=2.4, rot=False):
    """Flat plank panel. Boards run along v, or along u when rot."""
    p = mw.Part()
    o, u, v = Vector(origin), Vector(u), Vector(v)
    p.grid([[o, o + u], [o + v, o + u + v]], closed=False)
    a, b = u.length / metres, v.length / metres
    p.uv = [[(y * b, x * a) if rot else (x * a, y * b) for x, y in f] for f in p.uv]
    return p.build(name, mat, outline=0)


def beam(name, a, b, w, h, mat, up=(0, 0, 1), wobble=.006, outline=.005):
    """Hewn timber from a to b: chamfered section that wanders a little, so no edge is ruler straight."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = d.cross(Vector(up)).normalized()
    t = s.cross(d)
    c = .16 * min(w, h)
    sec = [(-w / 2 + c, -h / 2), (w / 2 - c, -h / 2), (w / 2, -h / 2 + c), (w / 2, h / 2 - c),
           (w / 2 - c, h / 2), (-w / 2 + c, h / 2), (-w / 2, h / 2 - c), (-w / 2, -h / 2 + c)]
    n = max(3, int((b - a).length / .22))
    rows = []
    for j in range(n + 1):
        k = 1 - (.05 if j in (0, n) else 0)
        rows.append([a.lerp(b, j / n) + s * (x * k + rnd.uniform(-wobble, wobble)) + t * (y * k + rnd.uniform(-wobble, wobble)) for x, y in sec])
    p = mw.Part()
    off = rnd.random()
    p.grid(rows, cap0=True, cap1=True, vs=[off + j / n * (b - a).length / 2.2 for j in range(n + 1)])
    ob = p.build(name, mat, outline=0)
    ob.data.shade_flat()
    ob.data.update()
    hull_from_smooth(ob, outline)
    return ob


def hull_from_smooth(ob, w):
    mw.hull(ob, w, LINE).data.shade_smooth()


PROFILE = [(0, .02), (.02, .62), (.07, .90), (.18, 1.0), (.38, 1.04), (.56, .99), (.70, .84), (.79, .54), (.835, .27),
           (.85, .235), (.87, .27), (.93, .42), (1.0, .50)]


def sack(name, mat, loc, yaw=0, r=.27, h=.74, lying=False, seed=0, squash=.62):
    g = random.Random(seed)
    ph = [g.uniform(0, 6.28) for _ in range(5)]
    M = Matrix.Translation(loc) @ Matrix.Rotation(yaw, 4, "Z")
    rows = []
    for v, k in PROFILE:
        ring = []
        for i in range(40):
            a = 2 * math.pi * i / 40
            c, s = math.cos(a), math.sin(a)
            q = (abs(c) ** 3 + abs(s) ** 3) ** (-1 / 3) if v < .72 else 1      # boxy belly, round neck
            q = 1 + (q - 1) * .55
            lump = 1 + .035 * math.sin(3 * a + ph[0] + 4 * v) + .025 * math.sin(5 * a + ph[1] - 7 * v)
            if v > .72:
                lump += (.10 + .22 * max(0, v - .85) / .15) * math.sin(10 * a + ph[2]) * (1 if v != .85 else .3)
            x, y, z = r * k * q * lump * c, r * k * q * lump * s * .84, h * v
            if lying:
                x, y, z = x, z - h * .42, y * squash / .84 + r * squash
                z += .05 * r * math.sin(2 * a + ph[3])
                if v > .8:
                    z -= (v - .8) * .30
                z = max(z, .004)
            else:
                x += .05 * math.sin(ph[4]) * max(0, v - .6) * 3
            ring.append(M @ Vector((x, y, z)))
        rows.append(ring)
    p = mw.Part()
    p.grid(rows, cap0=True, vs=[x[0] for x in PROFILE], flip=lying)
    ob = p.build(name, mat, outline=.0045, line=LINE)
    # the tie: two turns of cord around the neck
    tie = mw.Part()
    for dv in (-.012, .012):
        ring = []
        for i in range(25):
            a = 2 * math.pi * i / 24
            x, y, z = r * .285 * math.cos(a), r * .285 * math.sin(a) * .84, h * (.85 + dv)
            if lying:
                x, y, z = x, z - h * .42, y * squash / .84 + r * squash - .015
            else:
                x += .05 * math.sin(ph[4]) * .75
            ring.append(M @ Vector((x, y, z)))
        mw.tube(tie, ring, [(.0085, .0085)] * 25, sides=6, front=(.01, .02, 1), cap=False)
    tie.build(name + "_Tie", CORD, outline=.0022, line=LINE).parent = ob
    return ob


def lathe(prof, at, n=28):
    p = mw.Part()
    p.grid([[(at.x + r * math.cos(2 * math.pi * i / n), at.y + r * math.sin(2 * math.pi * i / n), at.z + z) for i in range(n)] for r, z in prof],
           cap0=True, cap1=True)
    return p


def lantern(at, iron, brass):
    lathe([(.062, -.155), (.068, -.150), (.068, -.122), (.056, -.112), (.050, -.100), (.050, -.092)], at).build("SM_Lantern_Base", iron, outline=.0032, line=LINE)
    lathe([(.030, -.094), (.034, -.090), (.034, -.078), (.016, -.070)], at).build("SM_Lantern_Burner", brass, outline=.002, line=LINE)
    lathe([(.092, .066), (.090, .074), (.050, .100), (.036, .104), (.036, .122), (.026, .130), (.010, .134)], at).build("SM_Lantern_Hood", iron, outline=.0032, line=LINE)
    p = mw.Part()                                         # cage wires bulge round the glass
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        pts = [at + Vector((math.cos(a) * r, math.sin(a) * r, z)) for r, z in ((.050, -.115), (.074, -.075), (.080, -.02), (.068, .035), (.062, .072))]
        mw.tube(p, pts, [(.0045, .0045)] * 5, sides=6, front=(math.cos(a), math.sin(a), .01))
    hook = at + Vector((0, 0, .235))
    pts = [at + Vector((.058 * math.cos(t), 0, .118 + .108 * math.sin(t))) for t in [math.pi * k / 12 for k in range(13)]]
    mw.tube(p, pts, [(.004, .004)] * 13, sides=6)
    p.build("SM_Lantern_Wires", iron, outline=.0022, line=LINE)
    q = mw.Part()                                         # wall bracket
    mw.tube(q, [hook + Vector((0, y, z)) for y, z in ((-.004, .022), (-.026, .010), (-.018, -.012), (.006, -.012), (.03, .012), (.12, .030), (.29, .030))],
            [(.009, .009)] * 7, sides=8, front=(1, .01, 0))
    mw.tube(q, [hook + Vector((0, .30, -.13)), hook + Vector((0, .12, .02))], [(.007, .007)] * 2, sides=8, front=(1, .01, 0))
    q.build("SM_Lantern_Bracket", iron, outline=.003, line=LINE)
    beam("SM_Lantern_Plate", hook + Vector((0, .315, -.17)), hook + Vector((0, .315, .09)), .085, .022, iron, up=(0, 1, 0), wobble=0, outline=.003)
    lathe([(.030, -.088), (.052, -.055), (.057, -.02), (.046, .025), (.036, .066)], at).build("SM_Lantern_Glass", emit("M_LanternGlass", (255, 205, 118), 1.0), outline=0)
    return lathe([(.004, -.070), (.016, -.050), (.017, -.035), (.009, -.005), (.001, .022)], at - Vector((0, .06, 0))).build("SM_Lantern_Flame", emit("M_LanternFlame", (255, 250, 222), 1.3), outline=0)


def card(name, at, cam, size, mat):
    p = mw.Part()
    p.grid([[(-size, -size, 0), (size, -size, 0)], [(-size, size, 0), (size, size, 0)]], closed=False)
    ob = p.build(name, mat, outline=0)
    ob.location = at
    ob.rotation_euler = cam.rotation_euler
    ob.visible_shadow = False
    return ob


def light(name, kind, loc, energy, color, size=.03, target=None):
    l = bpy.data.lights.new(name, kind)
    l.energy, l.color = energy, color
    if kind == "AREA":
        l.size = size
    else:
        l.shadow_soft_size = size
    o = bpy.data.objects.new(name, l)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    if target:
        mw.aim(o, target)
    return o


ap = argparse.ArgumentParser()
ap.add_argument("--tex", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--scale", type=float, default=1.0)
ap.add_argument("--blend")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
mw.TEX = os.path.abspath(a.tex)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = mw.scene((int(2560 * a.scale), int(1440 * a.scale)), samples=48)
sc.render.film_transparent = False
sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.070, .060, .082, 1)

WALL = painted("M_Granary_Wall", "T_Granary_Wall_D.png")
FLOOR = painted("M_Granary_Floor", "T_Granary_Floor_D.png")
BEAM = painted("M_Granary_Beam", "T_Granary_Beam_D.png", bands=4)
SACK = painted("M_Granary_Sack", "T_Granary_Sack_D.png", "T_Granary_Sack_M.png", bands=4, amount=.8)
warm = dict(ambient=(.42, .40, .52), light=(1.0, .80, .55))
CORD = mw.toon("M_Granary_Cord", (150, 104, 62), (96, 64, 42), **warm)
IRON = mw.toon("M_Lantern_Iron", (84, 70, 62), (50, 40, 38), threshold=.62, **warm)
BRASS = mw.toon("M_Lantern_Brass", (190, 140, 74), (120, 82, 46))

X0, X1, TOP = -2.5, 4.2, 3.0
sheet("SM_Wall_Back", (X0, 0, 0), (X1 - X0, 0, 0), (0, 0, TOP), WALL)
sheet("SM_Wall_Left", (X0, -6, 0), (0, 6, 0), (0, 0, TOP), WALL)
sheet("SM_Floor", (X0, -6, 0), (X1 - X0, 0, 0), (0, 6, 0), FLOOR, 2.8)
sheet("SM_Loft", (X0, 0, TOP), (X1 - X0, 0, 0), (0, -6, 0), WALL, 2.0)
for i, x in enumerate((X0 + .12, .62, 3.2)):
    beam(f"SM_Post_{i}", (x, -.12, 0), (x, -.12, TOP), .24, .22, BEAM, up=(0, 1, 0))
beam("SM_Plate", (X0, -.13, 2.52), (X1, -.13, 2.52), .28, .30, BEAM)
beam("SM_Sill", (X0, -.06, .09), (X1, -.06, .09), .14, .18, BEAM)
for i, y in enumerate((-1.25, -2.9)):
    beam(f"SM_Joist_{i}", (X0, y, 2.86), (X1, y, 2.86), .20, .24, BEAM)
beam("SM_Brace_L", (X0 + .20, -.13, 1.62), (X0 + 1.02, -.13, 2.44), .15, .16, BEAM, up=(0, 1, 0))
beam("SM_Brace_M", (.68, -.13, 1.62), (1.50, -.13, 2.44), .15, .16, BEAM, up=(0, 1, 0))

i = 0
for x, y, z, yaw, r, h, lie in (
        (1.35, -.58, 0, 1.45, .31, .92, True), (2.15, -.62, 0, 1.70, .31, .92, True), (2.95, -.55, 0, 1.5, .31, .92, True),
        (1.72, -.58, .36, 1.62, .30, .90, True), (2.52, -.58, .36, 1.48, .30, .90, True), (2.10, -.56, .71, 1.75, .29, .86, True),
        (-2.02, -.62, 0, .3, .29, .80, False), (-1.42, -.50, 0, 1.2, .27, .74, False), (-1.80, -1.22, 0, 2.2, .28, .76, False),
        (2.05, -1.42, 0, .5, .29, .78, False), (2.68, -1.62, 0, 1.9, .28, .74, False)):
    i += 1
    sack(f"SM_Sack_{i:02d}", SACK, (x, y, z), yaw, r, h, lie, seed=i)

root, obs = build_eren.build()
rig = rig_eren.rig(root, obs)
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
rig_eren.pose(rig, [
    ("Hips", Y, 2), ("Spine", Y, -4), ("Chest", Z, -5), ("Neck", X, 5), ("Head", Z, -9), ("Head", X, 9), ("Head", Y, -3),
    ("UpperArm_R", X, -16), ("UpperArm_R", Y, 5), ("Forearm_R", X, -86), ("Forearm_R", Z, 24), ("Forearm_R", "twist", 62), ("Hand_R", X, -10),
    ("UpperArm_L", X, 7), ("Forearm_L", X, -17), ("Hand_L", Y, 4),
    ("Thigh_L", Y, -3), ("Thigh_L", X, -5), ("Shin_L", X, 6), ("Thigh_R", X, 2)])
root.location, root.rotation_euler = (.40, -1.75, 0), (0, 0, math.radians(-16))
mw.light_characters(light=(1.0, .88, .73), shade=(.58, .49, .54), key=(-.75, -.80, .62), rim=(.20, .28, .48), rim_dir=(.95, .35, .15))

cam = mw.camera((-.12, -5.45, 1.10), (.02, -1.2, .97), lens=36)
IRON_KEY = Vector((-.5, -.8, -.25)).normalized()
for m in (IRON, CORD):
    for n in m.node_tree.nodes:
        if n.label == "KeyDir":
            for k in range(3):
                n.inputs[k].default_value = IRON_KEY[k] if m is IRON else Vector((-.6, -.5, .7)).normalized()[k]
lantern(LANTERN, IRON, BRASS)
card("FX_Glow", LANTERN + Vector((0, -.12, -.02)), cam, .95, emit("M_Glow", (255, 160, 70), .42, "T_Glow.png"))
card("FX_GlowCore", LANTERN + Vector((0, -.13, -.02)), cam, .20, emit("M_GlowCore", (255, 200, 120), .60, "T_Glow.png"))

light("LanternLight", "POINT", LANTERN + Vector((0, -.16, .02)), 34, (1.0, .66, .32), .05)
light("LanternOff", "AREA", (-2.1, -4.6, 2.3), 84, (1.0, .74, .46), .5, (.4, -1, .7))      # second lantern, out of frame
light("Moon", "AREA", (4.0, -3.6, 2.7), 18, (.50, .52, 1.0), .5, (1.2, -.6, .5))

# a strand of light over the open palm
bpy.context.view_layer.update()
palm = rig.matrix_world @ rig.pose.bones["Hand_R"].matrix @ Vector((0, .035, 0)) + Vector((0, 0, .03))
print("PALM", palm)
th = mw.Part()
pts = [palm + Vector((math.cos(t * 7 + 1) * (.016 + .050 * t) * (1 - t * .3), math.sin(t * 7 + 1) * .030, -.005 + .27 * t)) for t in [k / 60 for k in range(61)]]
mw.tube(th, pts, [(.0032 * math.sin(math.pi * min(k / 60 + .06, .99)) + .0004,) * 2 for k in range(61)], sides=8, front=(.01, -1, .02))
th.build("FX_Thread", emit("M_Thread", (255, 252, 244), 1.6), outline=0).visible_shadow = False
card("FX_ThreadGlow", palm + Vector((0, -.05, .11)), cam, .26, emit("M_ThreadGlow", (214, 226, 255), .26, "T_Glow.png"))
for o in bpy.data.objects:                       # the lantern's own parts must not black out its light
    if o.name.startswith("SM_Lantern"):
        o.visible_shadow = False
if a.blend:
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.blend))
mw.bloom()
mw.shoot(os.path.abspath(a.out))
FX = [o for o in bpy.data.objects if o.name.startswith("FX_")]
close = mw.camera((.78, -3.75, 1.30), (.05, -1.5, 1.24), lens=52)
for o in FX:
    if o.name != "FX_Thread":
        o.rotation_euler = close.rotation_euler
mw.shoot(os.path.abspath(a.out).replace(".png", "_close.png"))
