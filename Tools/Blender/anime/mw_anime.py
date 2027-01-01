"""Shared helpers for the anime-style assets: lofted meshes, cel material, ink outline.

1 unit = 1 metre, Z up, characters face -Y. The outline is an inverted hull and the cel step is
N.L against a painted mask, because both can be reproduced exactly by a URP shader.
"""
import math
import os

import bpy
from mathutils import Vector
from mathutils.kdtree import KDTree

TEX = ""   # texture folder, set by the build script


def srgb(rgb):
    return tuple((c / 255 / 12.92 if c / 255 <= 0.04045 else ((c / 255 + 0.055) / 1.055) ** 2.4) for c in rgb)


def spline(vals, t):
    """Catmull-Rom through evenly spaced tuples, t in 0..1."""
    n = len(vals) - 1
    f = min(max(t, 0.0), 1.0) * n
    i = min(int(f), n - 1)
    f -= i
    a, b, c, d = (vals[max(i - 1, 0)], vals[i], vals[i + 1], vals[min(i + 2, n)])
    return tuple(0.5 * (2 * q + (r - p) * f + (2 * p - 5 * q + 4 * r - s) * f * f + (3 * q - p - 3 * r + s) * f ** 3)
                 for p, q, r, s in zip(a, b, c, d))


def smooth(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


class Part:
    """Vertices, faces and UVs of one mesh object, built up from grids."""

    def __init__(self):
        self.v, self.f, self.uv, self.uv2 = [], [], [], []
        self.ink = {}   # vertex index -> outline width factor, 1 where absent
        self.zone = {}  # vertex index -> number the rig reads to tell limbs from trunk, 0 where absent

    def grid(self, rows, closed=True, vs=None, cap0=False, cap1=False, flip=False, uv_fn=None):
        """rows: rings of equal length. closed joins each ring's end to its start."""
        n, base = len(rows[0]), len(self.v)
        for r in rows:
            self.v.extend(tuple(p) for p in r)
        span = n if closed else n - 1
        vs = vs or [j / (len(rows) - 1) for j in range(len(rows))]
        us = [i / span for i in range(n + 1)]

        def add(idx, uv):
            if flip:
                idx, uv = idx[::-1], uv[::-1]
            self.f.append(tuple(base + i for i in idx))
            self.uv.append([uv_fn(self.v[base + i]) for i in idx] if uv_fn else uv)
        for j in range(len(rows) - 1):
            for i in range(span):
                k = (i + 1) % n
                add([j * n + i, j * n + k, (j + 1) * n + k, (j + 1) * n + i],
                    [(us[i], vs[j]), (us[i + 1], vs[j]), (us[i + 1], vs[j + 1]), (us[i], vs[j + 1])])
        for on, j in ((cap0, 0), (cap1, len(rows) - 1)):
            if on:
                idx = [j * n + i for i in range(n)]
                add(idx[::-1] if j == 0 else idx, [(0.5, vs[j])] * n)
        return base

    def mirror(self):
        """Adds a copy reflected in X with the same UVs."""
        n = len(self.v)
        self.v += [(-x, y, z) for x, y, z in self.v]
        self.f += [tuple(i + n for i in f[::-1]) for f in self.f]
        self.uv += [u[::-1] for u in self.uv]
        if self.uv2:
            self.uv2 += [u[::-1] for u in self.uv2]
        return self

    def build(self, name, mat, thickness=0.0, outline=0.002, normals=None, weld=True, line=None, keep=1.0, firm=None):
        """keep below 1 thins the triangles for the game; the full mesh still supplies the shading normals. firm(point): whether the mesh
        stays as it is there, as at a joint, where long thin triangles would show as lines once it bends."""
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for layer, data in (("UVMap", self.uv), ("UV2", self.uv2)):
            if data:
                lay = me.uv_layers.new(name=layer)
                flat = [c for face in data for uv in face for c in uv]
                lay.data.foreach_set("uv", flat)
        if self.ink:
            at = me.attributes.new("ink", "FLOAT", "POINT")
            at.data.foreach_set("value", [self.ink.get(i, 1.0) for i in range(len(self.v))])
        if self.zone:
            at = me.attributes.new("zone", "FLOAT", "POINT")
            at.data.foreach_set("value", [float(self.zone.get(i, 0)) for i in range(len(self.v))])
        me.materials.append(mat)
        me.shade_smooth()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        if weld:
            m = ob.modifiers.new("Weld", "WELD")
            m.merge_threshold = 1e-5
        if thickness:
            m = ob.modifiers.new("Thick", "SOLIDIFY")
            m.thickness, m.offset = thickness, -1
        apply_modifiers(ob)
        full = None
        if keep < 1:
            full = [(v.co.copy(), v.normal.copy()) for v in ob.data.vertices]
            m = ob.modifiers.new("Thin", "DECIMATE")
            m.ratio, m.use_symmetry, m.symmetry_axis = keep, min(x for x, _, _ in self.v) < -1e-4, "X"
            if firm:
                g = ob.vertex_groups.new(name="Firm")
                g.add([v.index for v in ob.data.vertices if firm(v.co)], 1, "REPLACE")
                m.vertex_group, m.invert_vertex_group, m.vertex_group_factor = g.name, True, 10
            apply_modifiers(ob)
            ob.vertex_groups.clear()
        if outline:
            hull(ob, outline, line or (38, 30, 32))
        if normals:
            me = ob.data
            me.normals_split_custom_set_from_vertices([normals(v.co, v.normal).normalized() for v in me.vertices])
        elif full:
            tree = KDTree(len(full))
            for i, (co, _) in enumerate(full):
                tree.insert(co, i)
            tree.balance()
            me = ob.data
            me.normals_split_custom_set_from_vertices(
                [next((full[i][1] for _, i, _ in tree.find_n(v.co, 6) if full[i][1].dot(v.normal) > .5), v.normal) for v in me.vertices])
        return ob


def apply_modifiers(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), depsgraph=dg)
    old, ob.data = ob.data, me
    ob.modifiers.clear()
    bpy.data.meshes.remove(old)
    me.name = ob.name


_ink = {}


def ink(color):
    if color not in _ink:
        m = bpy.data.materials.new("M_Ink_%d_%d_%d" % color)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out, em = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeEmission")
        em.inputs[0].default_value = (*srgb(color), 1)
        nt.links.new(em.outputs[0], out.inputs[0])
        m.use_backface_culling = True
        _ink[color] = m
    return _ink[color]


def hull(ob, width, color):
    """Inverted hull. In Unity this is a second shader pass, so hulls are preview-only and never exported."""
    src = ob.data
    me = src.copy()
    me.name = ob.name + "_Ink"
    at = src.attributes.get("ink")
    for i, (v, s) in enumerate(zip(me.vertices, src.vertices)):
        v.co = s.co + s.normal * width * (at.data[i].value if at else 1.0)
    me.flip_normals()
    me.materials.clear()
    me.materials.append(ink(color))
    h = bpy.data.objects.new(me.name, me)
    h.visible_shadow = False
    h["preview_only"] = True
    h.parent = ob
    bpy.context.scene.collection.objects.link(h)
    return h


def image(name, data=False):
    im = bpy.data.images.load(os.path.join(TEX, name), check_existing=True)
    im.colorspace_settings.name = "Non-Color" if data else "sRGB"
    return im


def toon(name, base=None, shade=(128, 128, 128), tex=None, mask=None, band=None, gloss=0.0, threshold=0.36,
         ambient=None, light=None, soft=0.015, cast=False, deep=None, glow=None,
         soften=0.0, falloff=None, tint=False):
    """Two-step cel material. shade is the drawn shadow colour of the lit base, not a multiplier.

    Characters shade from N.L and painted masks only (cast=False), which keeps shadow edges as clean as a
    drawing. Scenery passes cast=True and takes real lights and shadows.
    deep adds a third, darker tone where the surface turns far from the key. glow tints a thin band along the
    edge of the shadow, the warm line that skin gets in illustration. soften (0..1) weakens the shadow, for faces.
    falloff multiplies the lit colour gradually toward the shadow edge, so large lit areas are not one flat tone.
    tint multiplies a near-white texture by base, for colours the player picks.
    """
    m = bpy.data.materials.new(name)
    m["face"] = soften > 0
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new

    def math_(op, a, b=None, c=None):
        n = N("ShaderNodeMath")
        n.operation = op
        for i, x in enumerate((a, b, c)):
            if x is None:
                continue
            if hasattr(x, "links"):
                L(x, n.inputs[i])
            else:
                n.inputs[i].default_value = x
        return n.outputs[0]

    def mix(f, a, b, mode="MIX"):
        n = N("ShaderNodeMix")
        n.data_type, n.blend_type = "RGBA", mode
        for sock, x in ((n.inputs[0], f), (n.inputs[6], a), (n.inputs[7], b)):
            if hasattr(x, "links"):
                L(x, sock)
            else:
                sock.default_value = x
        return n.outputs[2]
    geo = N("ShaderNodeNewGeometry")

    def facing(label, vec):
        v, d = N("ShaderNodeCombineXYZ"), N("ShaderNodeVectorMath")
        v.label, d.operation = label, "DOT_PRODUCT"
        for i in range(3):
            v.inputs[i].default_value = vec[i]
        L(geo.outputs["Normal"], d.inputs[0])
        L(v.outputs[0], d.inputs[1])
        return d.outputs["Value"]
    if cast:
        dif, s2r = N("ShaderNodeBsdfDiffuse"), N("ShaderNodeShaderToRGB")
        dif.inputs[0].default_value = (1, 1, 1, 1)
        L(dif.outputs[0], s2r.inputs[0])
        sep = N("ShaderNodeSeparateColor")
        sep.mode = "HSV"
        L(s2r.outputs[0], sep.inputs[0])
        val = sep.outputs[2]
    else:
        val = facing("KeyDir", Vector((-.38, -.95, .80)).normalized())
    if mask:
        t = N("ShaderNodeTexImage")
        t.image = image(mask, True)
        ms = N("ShaderNodeSeparateColor")
        L(t.outputs[0], ms.inputs[0])
        val = math_("MULTIPLY", val, math_("MULTIPLY", ms.outputs[0], 2.0))
    rng = N("ShaderNodeMapRange")
    rng.interpolation_type = "SMOOTHSTEP"
    L(val, rng.inputs[0])
    rng.inputs[1].default_value, rng.inputs[2].default_value = threshold - soft, threshold + soft
    lit = rng.outputs[0]
    if tex:
        t = N("ShaderNodeTexImage")
        t.image = image(tex)
        col = mix(1.0, t.outputs[0], (*srgb(base), 1), "MULTIPLY") if tint else t.outputs[0]
        ratio = tuple(s / b for s, b in zip(srgb(shade), srgb(base)))
        dark = mix(1.0, col, (*ratio, 1), "MULTIPLY")
    else:
        col, dark = (*srgb(base), 1), (*srgb(shade), 1)
    def ramp(edge, width):
        r = N("ShaderNodeMapRange")
        r.interpolation_type = "SMOOTHSTEP"
        L(val, r.inputs[0])
        r.inputs[1].default_value, r.inputs[2].default_value = edge - width, edge + width
        return r.outputs[0]
    if deep:
        ratio = tuple(d / s for d, s in zip(srgb(deep), srgb(shade)))
        dark = mix(ramp(threshold - 0.42, 0.03), mix(1.0, dark, (*ratio, 1), "MULTIPLY"), dark)
    if falloff:
        col = mix(ramp(threshold + 0.30, 0.30), mix(1.0, col, (*srgb(falloff), 1), "MULTIPLY"), col)
    if soften:
        dark = mix(soften, dark, col)
    c = mix(lit, dark, col)
    if glow:
        near = math_("SUBTRACT", ramp(threshold - 0.035, 0.03), lit)
        c = mix(math_("MULTIPLY", near, 0.8), c, mix(1.0, col, (*srgb(glow), 1), "MULTIPLY"))
    if band:
        uv = N("ShaderNodeUVMap")
        uv.uv_map = "UV2"
        t = N("ShaderNodeTexImage")
        t.image, t.extension = image(band, True), "CLIP"
        L(uv.outputs[0], t.inputs[0])
        c = mix(math_("MULTIPLY", t.outputs[0], lit), c, (1, 1, 1, 1))
    amb = N("ShaderNodeRGB"); amb.label = "ShadeTint"; amb.outputs[0].default_value = (*(ambient or (1, 1, 1)), 1)
    key = N("ShaderNodeRGB"); key.label = "LightTint"; key.outputs[0].default_value = (*(light or (1, 1, 1)), 1)
    c = mix(1.0, c, mix(lit, mix(soften, amb.outputs[0], key.outputs[0]), key.outputs[0]), "MULTIPLY")
    if not cast:
        # rim: a thin band on edges that face the back light
        lw = N("ShaderNodeLayerWeight")
        lw.inputs[0].default_value = 0.5
        edge = math_("GREATER_THAN", lw.outputs["Facing"], 0.70)
        back = math_("GREATER_THAN", facing("RimDir", (0, 1, 0)), 0.25)
        rim = N("ShaderNodeRGB"); rim.label = "RimTint"; rim.outputs[0].default_value = (0, 0, 0, 1)
        c = mix(math_("MULTIPLY", edge, back), c, mix(1.0, c, rim.outputs[0], "ADD"))
    em, out = N("ShaderNodeEmission"), N("ShaderNodeOutputMaterial")
    L(c, em.inputs[0])
    L(em.outputs[0], out.inputs[0])
    return m


def bloom(threshold=1.0, strength=.35, size=.5):
    """Glow around bright pixels, the same job as the Bloom override in a URP volume."""
    sc = bpy.context.scene
    g = bpy.data.node_groups.new("Bloom", "CompositorNodeTree")
    g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    rl, gl, out = g.nodes.new("CompositorNodeRLayers"), g.nodes.new("CompositorNodeGlare"), g.nodes.new("NodeGroupOutput")
    gl.inputs["Type"].default_value = "Bloom"
    for k, v in (("Threshold", threshold), ("Strength", strength), ("Size", size)):
        gl.inputs[k].default_value = v
    g.links.new(rl.outputs["Image"], gl.inputs["Image"])
    g.links.new(gl.outputs["Image"], out.inputs[0])
    sc.compositing_node_group = g
    sc.render.use_compositing = True


def light_characters(light=None, shade=None, key=None, rim=None, rim_dir=None, face=None):
    """Sets the scene lighting on every cel material: tints are linear RGB, directions point at the light.

    face is the way the head looks. Face materials are lit from halfway between it and the key, so the shadow
    stays along the jaw instead of cutting across the cheek.
    """
    for m in bpy.data.materials:
        for n in m.node_tree.nodes if m.use_nodes else ():
            for label, val in (("LightTint", light), ("ShadeTint", shade), ("RimTint", rim)):
                if n.label == label and val:
                    n.outputs[0].default_value = (*val, 1)
            for label, val in (("KeyDir", key), ("RimDir", rim_dir)):
                if n.label == label and val:
                    v = Vector(val).normalized()
                    if face and label == "KeyDir" and m.get("face"):
                        v = v + Vector(face).normalized()
                    for i, x in enumerate(v.normalized()):
                        n.inputs[i].default_value = x


def tube(part, pts, r, sides=8, front=(0, -1, 0), vs=None, cap=True, mod=None):
    """Tube along pts. r is a list of (r_side, r_front). u 0 faces front, u 0.25 faces +X."""
    rows = []
    pts = [Vector(p) for p in pts]
    along = [(pts[min(j + 1, len(pts) - 1)] - pts[max(j - 1, 0)]).normalized() for j in range(len(pts))]
    sides_ = [d.cross(Vector(front)).normalized() for d in along]
    mirror = sum(s.x for s in sides_) < 0      # one choice for the whole tube: a change halfway would turn it inside out
    for j, p in enumerate(pts):
        side = -sides_[j] if mirror else sides_[j]
        fr = along[j].cross(side) if mirror else side.cross(along[j])
        ring = []
        for i in range(sides):
            a = 2 * math.pi * i / sides
            k = mod(a / (2 * math.pi), j / (len(pts) - 1)) if mod else 1.0
            ring.append(p + fr * math.cos(a) * r[j][1] * k + side * math.sin(a) * r[j][0] * k)
        rows.append(ring)
    part.grid(rows, vs=vs, cap0=cap, cap1=cap, flip=mirror)


def scene(res, engine="BLENDER_EEVEE", samples=32, ambient=0.0):
    sc = bpy.context.scene
    sc.render.engine = engine
    sc.eevee.taa_render_samples = samples
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    w = bpy.data.worlds.new("W")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (ambient, ambient, ambient, 1)
    sc.eevee.use_shadows = True
    sc.render.film_transparent = True
    return sc


def aim(ob, target):
    ob.rotation_euler = (Vector(target) - ob.location).to_track_quat("-Z", "Y").to_euler()


def camera(loc, target, lens=50, ortho=None):
    cam = bpy.data.cameras.new("Cam")
    ob = bpy.data.objects.new("Cam", cam)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    aim(ob, target)
    if ortho:
        cam.type, cam.ortho_scale = "ORTHO", ortho
    cam.lens = lens
    cam.clip_start = 0.02
    bpy.context.scene.camera = ob
    return ob


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
