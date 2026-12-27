"""Armature and analytic skin weights for Eren, plus a helper that poses bones by world-space rotations."""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

import mw_anime as mw
from build_eren import ELBOW, SHOULDER, WRIST

HIP, KNEE, ANKLE = Vector((.068, .010, .760)), Vector((.086, .004, .430)), Vector((.101, .012, .100))
BONES = [  # name, parent, head, tail
    ("Hips", None, (0, .01, .78), (0, .01, .88)), ("Spine", "Hips", (0, .01, .88), (0, .012, 1.02)),
    ("Chest", "Spine", (0, .012, 1.02), (0, .018, 1.19)), ("Neck", "Chest", (0, .018, 1.19), (0, .022, 1.28)),
    ("Head", "Neck", (0, .022, 1.28), (0, .012, 1.49))]
LIMBS = [("UpperArm", "Chest", SHOULDER, ELBOW), ("Forearm", "UpperArm", ELBOW, WRIST), ("Hand", "Forearm", WRIST, WRIST + (WRIST - ELBOW) * .5),
         ("Thigh", "Hips", HIP, KNEE), ("Shin", "Thigh", KNEE, ANKLE), ("Foot", "Shin", ANKLE, ANKLE + Vector((.02, -.12, -.07)))]


def ramp(x, a, b):
    return mw.smooth((x - a) / (b - a))


def weights(part, co):
    """Bone weights of one vertex, by the object it belongs to."""
    s = "_L" if co.x > 0 else "_R"
    p, z = Vector((abs(co.x), co.y, co.z)), co.z
    if part in ("Head", "Ears", "EarsInner", "HairFront", "HairBack", "HairCap"):
        return {"Head": 1}
    if part == "Neck":
        a, b = ramp(z, 1.18, 1.22), ramp(z, 1.24, 1.31)
        return {"Chest": 1 - a, "Neck": a * (1 - b), "Head": a * b}
    if part == "Sleeves":
        d = ELBOW - SHOULDER
        a = ramp((p - SHOULDER).dot(d) / d.length_squared, -.02, .22)
        return {"Chest": 1 - a, "UpperArm" + s: a}
    if part == "Cuffs":
        return {"UpperArm" + s: 1}
    if part in ("Forearms", "Bandage"):
        d = WRIST - ELBOW
        t = (p - ELBOW).dot(d) / d.length_squared
        a, b = ramp(t, -.10, .08), ramp(t, .92, 1.05)
        return {"UpperArm" + s: 1 - a, "Forearm" + s: a * (1 - b), "Hand" + s: a * b}
    if part == "Hands":
        return {"Hand" + s: 1}
    if part == "Trousers":
        a, b = ramp(-z, -.79, -.70), ramp(-z, -.47, -.39)
        return {"Hips": 1 - a, "Thigh" + s: a * (1 - b), "Shin" + s: a * b}
    if part == "Socks":
        return {"Shin" + s: 1}
    if part in ("Boots", "Tongues", "Soles", "Laces"):
        a = ramp(-z, -.13, -.08) if part != "Soles" else 1
        return {"Shin" + s: 1 - a, "Foot" + s: a}
    a, b = ramp(z, .84, .92), ramp(z, .98, 1.06)          # shirt, vest, collar
    return {"Hips": 1 - a, "Spine": a * (1 - b), "Chest": a * b}


def rig(root, obs):
    arm = bpy.data.armatures.new("RIG_Eren")
    ob = bpy.data.objects.new("RIG_Eren", arm)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = root
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    spec = list(BONES)
    for side, m in (("_L", 1), ("_R", -1)):
        for n, p, h, t in LIMBS:
            spec.append((n + side, p + side if p in ("UpperArm", "Forearm", "Thigh", "Shin") else p, (h.x * m, h.y, h.z), (t.x * m, t.y, t.z)))
    for n, p, h, t in spec:
        b = arm.edit_bones.new(n)
        b.head, b.tail = h, t
        if p:
            b.parent = arm.edit_bones[p]
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.hide_render = True
    for o in [x for o in obs for x in (o, *o.children)]:
        part = o.name.replace("SM_Eren_", "").replace("_Ink", "")
        groups = {}
        for v in o.data.vertices:
            for n, w in weights(part, v.co).items():
                if w > 1e-4:
                    groups.setdefault(n, []).append((v.index, w))
        for n, vs in groups.items():
            g = o.vertex_groups.new(name=n)
            for i, w in vs:
                g.add([i], w, "REPLACE")
        o.modifiers.new("Rig", "ARMATURE").object = ob
    return ob


def pose(rig_ob, spec):
    """spec: (bone, axis, degrees) in order, parents first. Axes are in the character's space, about the bone's head."""
    for name, axis, deg in spec:
        bpy.context.view_layer.update()
        pb = rig_ob.pose.bones[name]
        h = Matrix.Translation(pb.head)
        ax = (pb.tail - pb.head).normalized() if axis == "twist" else Vector(axis)
        pb.matrix = h @ Quaternion(ax, math.radians(deg)).to_matrix().to_4x4() @ h.inverted() @ pb.matrix
    bpy.context.view_layer.update()
