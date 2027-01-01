"""Skeleton, muscles and skin weights for Eren, who is 12."""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

import anatomy
import motion
import muscles
import mw_anime as mw
from build_eren import ELBOW, SHOULDER, TALL, TORSO, WRIST, torso_at

HIP, KNEE, ANKLE = Vector((.068, .010, .760)), Vector((.086, .004, .430)), Vector((.101, .012, .100))
BONES = [  # name, parent, head, tail
    ("Hips", None, (0, .01, .78), (0, .01, .88)), ("Spine", "Hips", (0, .01, .88), (0, .012, 1.02)),
    ("Chest", "Spine", (0, .012, 1.02), (0, .018, 1.19)), ("Neck", "Chest", (0, .018, 1.19), (0, .022, 1.28)),
    ("Head", "Neck", (0, .022, 1.28), (0, .012, 1.49))]
ARM = anatomy.Shoulder(SHOULDER, ELBOW, WRIST, TALL)
FLESH = muscles.Muscles(ARM, (HIP, KNEE, ANKLE), TALL, mass=muscles.CHILD_MASS, girth=.88, build=muscles.CHILD)
LIMBS = [*ARM.bones(), ("Thigh", "Hips", HIP, KNEE), ("Shin", "Thigh", KNEE, ANKLE), ("Foot", "Shin", ANKLE, ANKLE + Vector((.02, -.12, -.07))), *FLESH.bones()]
# how much of the muscles comes through. The vest hangs loose from the shoulders.
GRIP = {**dict.fromkeys(("Forearms", "Bandage"), .85), "Trousers": .7, "Sleeves": .6, **dict.fromkeys(("Shirt", "Vest"), .15)}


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
        return girdle(p, 1, s)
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
        a, b = ramp(-z, -.79, -.70), anatomy.below_knee(p, KNEE)
        return {"Hips": 1 - a, "Thigh" + s: a * (1 - b), "Shin" + s: a * b}
    if part == "Socks":
        return {"Shin" + s: 1}
    if part in ("Boots", "Tongues", "Soles", "Laces"):
        a = ramp(-z, -.13, -.08) if part != "Soles" else 1
        return {"Shin" + s: 1 - a, "Foot" + s: a}
    a, b = ramp(z, .84, .92), ramp(z, .98, 1.06)          # shirt, vest, collar
    if z > 1.06 and part != "Collar":
        w = girdle(p, -1, s)                                # the vest has no sleeves: it rides on the shoulder and the arm moves in its hole
        blade = w.get("Scapula" + s, 0)                     # and the blade slides under it
        return {**w, "Scapula" + s: blade * .4, "Clavicle" + s: w.get("Clavicle" + s, 0) + blade * .6}
    return {"Hips": 1 - a, "Spine": a * (1 - b), "Chest": a * b}


def girdle(p, nearer, s):
    return {n + s * (n != "Chest"): w for n, w in ARM.share(p, nearer).items() if w > 0}


def under(part, co):
    """Where a point of the shirt or the vest lies on the trunk itself, or one of the bandage on the forearm. Both layers take their weights
    from there, or one would come through the other."""
    if part in ("Forearms", "Bandage"):
        flat = Vector((abs(co.x), co.y, co.z))
        d = (WRIST - ELBOW).normalized()
        axis = ELBOW + d * (flat - ELBOW).dot(d)
        p = axis + (flat - axis).normalized() * .024
        return Vector((math.copysign(p.x, co.x), p.y, p.z))
    if part not in ("Shirt", "Vest"):
        return co
    rx, ry, cy, e = torso_at(min(max(co.z, TORSO[0][0]), TORSO[-1][0]))
    k = (abs(co.x / rx) ** e + abs((co.y - cy) / ry) ** e) ** (-1 / e)
    return Vector((co.x * k, cy + (co.y - cy) * k, co.z))


def rig(root, obs):
    """The skeleton with the whole body bound to it, muscles included."""
    ob = motion.skeleton("RIG_Eren", BONES, LIMBS)
    ob.parent, ob.hide_render = root, True
    part = lambda o: o.name.removeprefix("SM_Eren_")        # noqa: E731
    w = lambda o, co, zone: weights(part(o), under(part(o), co))             # noqa: E731
    for grip in sorted(set(GRIP.values())):
        w = muscles.gripped(w, FLESH, grip, lambda o, zone, grip=grip: GRIP.get(part(o)) == grip, lambda o, co: under(part(o), co))
    motion.bind(ob, obs, w)
    return ob


def pose(rig, spec):
    """For stills. spec: (bone, axis, degrees) in order, parents first. Axes are in the character's space, about the bone's head.
    Shoulders and muscles then follow, as they do in the clips."""
    for name, axis, deg in spec:
        bpy.context.view_layer.update()
        pb = rig.pose.bones[name]
        h = Matrix.Translation(pb.head)
        ax = (pb.tail - pb.head).normalized() if axis == "twist" else Vector(axis)
        pb.matrix = h @ Quaternion(ax, math.radians(deg)).to_matrix().to_4x4() @ h.inverted() @ pb.matrix
    bpy.context.view_layer.update()
    m = motion.Mover(rig, muscles=FLESH)
    turned = {b.name: rig.pose.bones[b.name].matrix.to_3x3() @ m.rest[b.name].transposed() for b in m.bones if b.name[:-2] not in muscles.GROUPS}
    for s in "LR":
        m.shoulder(turned, s)
    m.hinges(turned)
    m.write({n: t @ m.rest[n] for n, t in turned.items()}, rig.pose.bones["Hips"].head - m.head["Hips"], bpy.context.scene.frame_current, {})
    bpy.context.view_layer.update()
