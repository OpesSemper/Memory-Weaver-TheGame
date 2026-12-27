"""Building blocks for scenery: lit materials, planks, hewn beams, sacks and lanterns."""
import math
import random

import bpy
from mathutils import Matrix, Vector

import mw_anime as mw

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


def emit(name, color, strength=1.0, tex=None, cover=1.0):
    """Flat glow. With tex it is additive. cover below 1 lets what is behind show through."""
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
    elif cover < 1:
        tr, mix = N("ShaderNodeBsdfTransparent"), N("ShaderNodeMixShader")
        mix.inputs[0].default_value = cover
        L(tr.outputs[0], mix.inputs[1]); L(em.outputs[0], mix.inputs[2]); L(mix.outputs[0], out.inputs[0])
        m.surface_render_method = "BLENDED"
    else:
        L(em.outputs[0], out.inputs[0])
    return m


def planks(name, origin, u, v, mat, metres=2.4, width=.30, joints=False, spans=None):
    """A panel of separate boards running along v, each a little out of line, facing u x v.
    spans(distance along u) lists the (start, end) pieces of a board, for gables, doorways and holes."""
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
        for a, b in spans(w * (i + .5)) if spans else zip(cuts, cuts[1:]):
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


def beam(name, a, b, w, h, mat, up=(0, 0, 1), wobble=.006, step=.22):
    """Hewn timber from a to b: chamfered section that wanders a little, so no edge is ruler straight."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = d.cross(Vector(up)).normalized()
    t = s.cross(d)
    c = .16 * min(w, h)
    sec = [(-w / 2 + c, -h / 2), (w / 2 - c, -h / 2), (w / 2, -h / 2 + c), (w / 2, h / 2 - c),
           (w / 2 - c, h / 2), (-w / 2 + c, h / 2), (-w / 2, h / 2 - c), (-w / 2, -h / 2 + c)]
    n = max(3, int((b - a).length / step))
    rows = []
    for j in range(n + 1):
        k = 1 - (.05 if j in (0, n) else 0)
        rows.append([a.lerp(b, j / n) + s * (x * k + rnd.uniform(-wobble, wobble)) + t * (y * k + rnd.uniform(-wobble, wobble)) for x, y in sec])
    p = mw.Part()
    off = rnd.random()
    p.grid(rows, cap0=True, cap1=True, flip=True, uv_fn=None, vs=[off + j / n * (b - a).length / 2.2 for j in range(n + 1)])
    ob = p.build(name, mat, outline=0)
    ob.data.shade_flat()
    return ob


PROFILE = [(0, .02), (.02, .62), (.07, .90), (.18, 1.0), (.38, 1.04), (.56, .99), (.70, .84), (.79, .54), (.835, .27),
           (.85, .235), (.87, .27), (.93, .42), (1.0, .50)]


def sack(name, mat, cord, loc, yaw=0, r=.27, h=.74, lying=False, seed=0, squash=.62, sides=64):
    g = random.Random(seed)
    ph = [g.uniform(0, 6.28) for _ in range(5)]
    M = Matrix.Translation(loc) @ Matrix.Rotation(yaw, 4, "Z")
    rows = []
    for v, k in PROFILE:
        ring = []
        for i in range(sides):
            a = 2 * math.pi * i / sides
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
    tie.build(name + "_Tie", cord, outline=0).parent = ob
    return ob


def lathe(prof, at, n=28):
    p = mw.Part()
    p.grid([[(at.x + r * math.cos(2 * math.pi * i / n), at.y + r * math.sin(2 * math.pi * i / n), at.z + z) for i in range(n)] for r, z in prof],
           cap0=True, cap1=True)
    return p


def lantern(at, iron, brass, front=.06, cover=1.0):
    """front moves the flame out toward the camera for a picture; the game's lantern has it inside see-through glass."""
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
    pts = [at + Vector((.058, 0, .088)), *pts, at + Vector((-.058, 0, .088))]     # both ends reach the hood
    mw.tube(p, pts, [(.004, .004)] * 15, sides=6)
    p.build("SM_Lantern_Wires", iron, outline=0)
    q = mw.Part()                                         # wall bracket
    mw.tube(q, [hook + Vector((0, y, z)) for y, z in ((-.004, .022), (-.026, .010), (-.018, -.012), (.006, -.012), (.03, .012), (.12, .030), (.29, .030))],
            [(.009, .009)] * 7, sides=8, front=(1, .01, 0))
    mw.tube(q, [hook + Vector((0, .30, -.13)), hook + Vector((0, .12, .02))], [(.007, .007)] * 2, sides=8, front=(1, .01, 0))
    q.build("SM_Lantern_Bracket", iron, outline=0)
    beam("SM_Lantern_Plate", hook + Vector((0, .315, -.17)), hook + Vector((0, .315, .09)), .085, .022, iron, up=(0, 1, 0), wobble=0)
    lathe([(.030, -.088), (.052, -.055), (.057, -.02), (.046, .025), (.036, .066)], at).build("SM_Lantern_Glass", emit("M_LanternGlass", (255, 205, 118), 1.0, cover=cover), outline=0)
    return lathe([(.004, -.070), (.016, -.050), (.017, -.035), (.009, -.005), (.001, .022)], at - Vector((0, front, 0))).build("SM_Lantern_Flame", emit("M_LanternFlame", (255, 250, 222), 1.3), outline=0)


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
