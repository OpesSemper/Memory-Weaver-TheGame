"""Look test: one corner of the granary with Eren standing in it. Scenery is stylised PBR, characters are cel shaded.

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

LANTERN = Vector((-.62, -.34, 1.80))
rnd = random.Random(4)


def pbr(name, tex=None, color=(255, 255, 255), metallic=0.0, rough=0.5, bump=1.0):
    """Plain lit surface, the same inputs as URP/Lit: base colour, normal and a mask map (G occlusion, A smoothness)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    N, L = nt.nodes.new, nt.links.new
    bs = nt.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = (*mw.srgb(color), 1)
    bs.inputs["Metallic"].default_value, bs.inputs["Roughness"].default_value = metallic, rough
    if tex:
        d, n, k = (N("ShaderNodeTexImage") for _ in range(3))
        d.image, n.image, k.image = mw.image(tex + "_D.png"), mw.image(tex + "_N.png", True), mw.image(tex + "_M.png", True)
        k.image.alpha_mode = "CHANNEL_PACKED"
        nm, sep, inv, ao = N("ShaderNodeNormalMap"), N("ShaderNodeSeparateColor"), N("ShaderNodeMath"), N("ShaderNodeMix")
        nm.inputs["Strength"].default_value = bump
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1
        ao.data_type, ao.blend_type = "RGBA", "MULTIPLY"
        ao.inputs[0].default_value = 1
        L(n.outputs[0], nm.inputs["Color"]); L(nm.outputs[0], bs.inputs["Normal"])
        L(k.outputs[0], sep.inputs[0]); L(k.outputs["Alpha"], inv.inputs[1]); L(inv.outputs[0], bs.inputs["Roughness"])
        L(d.outputs[0], ao.inputs[6]); L(sep.outputs[1], ao.inputs[7]); L(ao.outputs[2], bs.inputs["Base Color"])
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


def planks(name, origin, u, v, mat, metres=2.4, width=.30, joints=False):
    """A panel of separate boards running along v, each a little out of line, facing u x v."""
    o, u, v = Vector(origin), Vector(u), Vector(v)
    eu, ev = u.normalized(), v.normalized()
    n = eu.cross(ev)
    count = max(1, round(u.length / width))
    w = u.length / count
    p = mw.Part()
    last = -1
    prof = [(0, -.030), (.004, -.006), (.014, 0), (.5, 0), (.986, 0), (.996, -.006), (1, -.030)]
    for i in range(count):
        cuts = [0, v.length]
        if joints:
            c = rnd.uniform(.25, .75) * v.length
            cuts = [0, c, v.length]
        for a, b in zip(cuts, cuts[1:]):
            strip = rnd.choice([k for k in range(8) if k != last])
            last, turned = strip, rnd.random() < .5
            off, lift, tilt = rnd.random(), rnd.uniform(-.006, .006), rnd.uniform(-.004, .004)
            rows, vs = [], []
            for y, drop in ((a, -.02), (a + .006, 0), (b - .006, 0), (b, -.02)):
                rows.append([o + eu * (w * (i + .012 + .976 * k)) + ev * y + n * (lift + tilt * (k - .5) + d + drop) for k, d in prof])
                vs.append(off + y / metres)
            q = len(p.f)
            p.grid(rows, closed=False, vs=vs)
            for f in range(q, len(p.f)):
                ks = [prof[round(x * (len(prof) - 1))][0] for x, _ in p.uv[f]]
                p.uv[f] = [((strip + .02 + .96 * (1 - k if turned else k)) / 8, y) for k, (_, y) in zip(ks, p.uv[f])]
    ob = p.build(name, mat, outline=0)
    ob.data.shade_smooth_by_angle(angle=math.radians(35)) if hasattr(ob.data, "shade_smooth_by_angle") else ob.data.shade_flat()
    return ob


def beam(name, a, b, w, h, mat, up=(0, 0, 1), wobble=.006):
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
    p.grid(rows, cap0=True, cap1=True, uv_fn=None, vs=[off + j / n * (b - a).length / 2.2 for j in range(n + 1)])
    ob = p.build(name, mat, outline=0)
    ob.data.shade_flat()
    return ob


PROFILE = [(0, .02), (.02, .62), (.07, .90), (.18, 1.0), (.38, 1.04), (.56, .99), (.70, .84), (.79, .54), (.835, .27),
           (.85, .235), (.87, .27), (.93, .42), (1.0, .50)]


def sack(name, mat, loc, yaw=0, r=.27, h=.74, lying=False, seed=0, squash=.62):
    g = random.Random(seed)
    ph = [g.uniform(0, 6.28) for _ in range(5)]
    M = Matrix.Translation(loc) @ Matrix.Rotation(yaw, 4, "Z")
    rows = []
    for v, k in PROFILE:
        ring = []
        for i in range(64):
            a = 2 * math.pi * i / 64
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
    ob = p.build(name, mat, outline=0)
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
    tie.build(name + "_Tie", CORD, outline=0).parent = ob
    return ob


def lathe(prof, at, n=28):
    p = mw.Part()
    p.grid([[(at.x + r * math.cos(2 * math.pi * i / n), at.y + r * math.sin(2 * math.pi * i / n), at.z + z) for i in range(n)] for r, z in prof],
           cap0=True, cap1=True)
    return p


def lantern(at, iron, brass):
    lathe([(.062, -.155), (.068, -.150), (.068, -.122), (.056, -.112), (.050, -.100), (.050, -.092)], at).build("SM_Lantern_Base", iron, outline=0)
    lathe([(.030, -.094), (.034, -.090), (.034, -.078), (.016, -.070)], at).build("SM_Lantern_Burner", brass, outline=0)
    lathe([(.092, .066), (.090, .074), (.050, .100), (.036, .104), (.036, .122), (.026, .130), (.010, .134)], at).build("SM_Lantern_Hood", iron, outline=0)
    p = mw.Part()                                         # cage wires bulge round the glass
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        pts = [at + Vector((math.cos(a) * r, math.sin(a) * r, z)) for r, z in ((.050, -.115), (.074, -.075), (.080, -.02), (.068, .035), (.062, .072))]
        mw.tube(p, pts, [(.0045, .0045)] * 5, sides=6, front=(math.cos(a), math.sin(a), .01))
    hook = at + Vector((0, 0, .235))
    pts = [at + Vector((.058 * math.cos(t), 0, .118 + .108 * math.sin(t))) for t in [math.pi * k / 12 for k in range(13)]]
    mw.tube(p, pts, [(.004, .004)] * 13, sides=6)
    p.build("SM_Lantern_Wires", iron, outline=0)
    q = mw.Part()                                         # wall bracket
    mw.tube(q, [hook + Vector((0, y, z)) for y, z in ((-.004, .022), (-.026, .010), (-.018, -.012), (.006, -.012), (.03, .012), (.12, .030), (.29, .030))],
            [(.009, .009)] * 7, sides=8, front=(1, .01, 0))
    mw.tube(q, [hook + Vector((0, .30, -.13)), hook + Vector((0, .12, .02))], [(.007, .007)] * 2, sides=8, front=(1, .01, 0))
    q.build("SM_Lantern_Bracket", iron, outline=0)
    beam("SM_Lantern_Plate", hook + Vector((0, .315, -.17)), hook + Vector((0, .315, .09)), .085, .022, iron, up=(0, 1, 0), wobble=0)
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
ap.add_argument("--close-only", action="store_true")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
mw.TEX = os.path.abspath(a.tex)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = mw.scene((int(2560 * a.scale), int(1440 * a.scale)), samples=48)
sc.render.film_transparent = False
sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.020, .026, .052, 1)

WALL, FLOOR = pbr("M_Granary_Wall", "T_Granary_Wall"), pbr("M_Granary_Floor", "T_Granary_Floor")
BEAM, SACK = pbr("M_Granary_Beam", "T_Granary_Beam"), pbr("M_Granary_Sack", "T_Granary_Sack")
CORD = pbr("M_Granary_Cord", color=(150, 104, 62), rough=.9)
IRON = pbr("M_Lantern_Iron", color=(92, 84, 82), metallic=.9, rough=.42)
BRASS = pbr("M_Lantern_Brass", color=(214, 160, 84), metallic=1.0, rough=.28)

X0, X1, TOP = -2.5, 4.2, 3.0
planks("SM_Wall_Back", (X0, 0, 0), (X1 - X0, 0, 0), (0, 0, TOP), WALL)
planks("SM_Wall_Left", (X0, -6, 0), (0, 6, 0), (0, 0, TOP), WALL)
planks("SM_Floor", (X0, -6, 0), (X1 - X0, 0, 0), (0, 6, 0), FLOOR, 2.8, .28, joints=True)
GAP = (1.95, 2.75)                                   # opening in the loft that the moonlight falls through
planks("SM_Loft_L", (X0, 0, TOP), (GAP[0] - X0, 0, 0), (0, -6, 0), WALL, 2.0)
planks("SM_Loft_R", (GAP[1], 0, TOP), (X1 - GAP[1], 0, 0), (0, -6, 0), WALL, 2.0)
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
mw.light_characters(light=(1.0, .88, .73), shade=(.58, .49, .54), key=(-.75, -.80, .62), rim=(.20, .34, .72), rim_dir=(.95, .35, .15),
                    face=(-.50, -.86, -.10))

cam = mw.camera((-.12, -5.45, 1.10), (.02, -1.2, .97), lens=36)
lantern(LANTERN, IRON, BRASS)
card("FX_Glow", LANTERN + Vector((0, -.12, -.02)), cam, .95, emit("M_Glow", (255, 160, 70), .42, "T_Glow.png"))
card("FX_GlowCore", LANTERN + Vector((0, -.13, -.02)), cam, .20, emit("M_GlowCore", (255, 200, 120), .60, "T_Glow.png"))

light("LanternLight", "POINT", LANTERN + Vector((0, -.20, .02)), 46, (1.0, .56, .22), .06)
light("LanternOff", "AREA", (-2.1, -4.6, 2.3), 46, (1.0, .66, .38), .6, (.4, -1, .7))      # second lantern, out of frame
shaft = light("MoonShaft", "SPOT", (3.25, -2.3, 5.6), 3400, (.13, .34, 1.0), .04, (1.50, -1.15, .3))   # through the gap in the roof
shaft.data.spot_size, shaft.data.spot_blend = math.radians(20), .2
shaft.data.volume_factor = 14
light("MoonFill", "AREA", (4.0, -3.6, 2.4), 46, (.20, .34, 1.0), .8, (1.2, -.6, .5))

# haze that the lamp and the moonlight show up in: URP does this with fog cards or a volumetric pass
bpy.ops.mesh.primitive_cube_add(size=1, location=((X0 + X1) / 2, -3, 1.5), scale=(X1 - X0, 6, 3))
haze = bpy.context.object
haze.name = "FX_HazeVolume"
hm = bpy.data.materials.new("M_Haze")
hm.use_nodes = True
hm.node_tree.nodes.clear()
hs, ho = hm.node_tree.nodes.new("ShaderNodeVolumeScatter"), hm.node_tree.nodes.new("ShaderNodeOutputMaterial")
hs.inputs["Density"].default_value, hs.inputs["Anisotropy"].default_value = .022, .25
hm.node_tree.links.new(hs.outputs[0], ho.inputs["Volume"])
haze.data.materials.append(hm)
sc.eevee.volumetric_tile_size, sc.eevee.volumetric_samples = "4", 96
sc.eevee.use_volumetric_shadows = True
dust = mw.Part()
for _ in range(110):
    c, s_ = Vector((rnd.uniform(-1.6, 2.6), rnd.uniform(-2.3, -.4), rnd.uniform(.3, 2.5))), rnd.uniform(.0010, .0026)
    ax, az = cam.matrix_basis.to_3x3() @ Vector((s_, 0, 0)), cam.matrix_basis.to_3x3() @ Vector((0, s_, 0))
    dust.grid([[c - ax, c - az], [c + az, c + ax]], closed=False)
dust.build("FX_Dust", emit("M_Dust", (255, 214, 160), .9), outline=0).visible_shadow = False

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
if not a.close_only:
    mw.shoot(os.path.abspath(a.out))
FX = [o for o in bpy.data.objects if o.name.startswith("FX_")]
close = mw.camera((.78, -3.75, 1.30), (.05, -1.5, 1.24), lens=52)
for o in FX:
    if o.name not in ("FX_Thread", "FX_Dust", "FX_HazeVolume"):
        o.rotation_euler = close.rotation_euler
mw.shoot(os.path.abspath(a.out).replace(".png", "_close.png"))
