"""Skeleton, clips and FBX export shared by every character.

Poses use the game's own convention (Game/Assets/MemoryWeaver/Runtime/Game/Poses.cs): thirteen joints, Unity Euler
angles, limbs that hang straight down at zero. That way a pose tuned in the game can be pasted here and the other way
round. This module adds what the coded poses leave out: feet that stay flat and on the floor, a bending spine and neck,
collar bones and shoulder blades that rise with the arms, a pelvis that tips when a leg goes further back than a hip can, and
muscles that swell and stretch.
"""
import math
import os

import bpy
from mathutils import Matrix, Quaternion, Vector

import anatomy

FPS = 60
P = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))      # Unity axes (x right, y up, z forward) to Blender's, facing -Y
JOINTS = {"Hips": None, "Chest": "Hips", "Head": "Chest", "ArmR": "Chest", "ForeR": "ArmR", "HandR": "ForeR", "ArmL": "Chest", "ForeL": "ArmL",
          "HandL": "ForeL", "LegR": "Hips", "ShinR": "LegR", "LegL": "Hips", "ShinL": "LegL"}
BONE = {"ArmR": "UpperArm_R", "ForeR": "Forearm_R", "HandR": "Hand_R", "ArmL": "UpperArm_L", "ForeL": "Forearm_L", "HandL": "Hand_L",
        "LegR": "Thigh_R", "ShinR": "Shin_R", "LegL": "Thigh_L", "ShinL": "Shin_L", "Hips": "Hips", "Chest": "Chest", "Head": "Head"}


def smooth(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- skeleton
def skeleton(name, spine, limbs):
    """spine: (bone, parent, head, tail). limbs: (bone, parent, head, tail) of the left side (+X); the right is mirrored.
    Muscles have a fifth value, the way they thicken, which becomes the bone's Z axis."""
    arm = bpy.data.armatures.new(name)
    ob = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    at = {l[0]: Vector(l[2]) for l in limbs}
    limbs = [*limbs, *((half, a, at[b], at[b] + Vector((0, -.04, 0))) for half, (a, b, _) in anatomy.HALVES.items() if a in at and b in at)]
    paired = {l[0] for l in limbs}
    spec = list(spine)
    for side, m in (("_L", 1), ("_R", -1)):
        for n, p, *vs in limbs:
            spec.append((n + side, p + side if p in paired else p, *((v[0] * m, v[1], v[2]) for v in vs)))
    for n, p, h, t, *out in spec:
        b = arm.edit_bones.new(n)
        b.head, b.tail = h, t
        if out:
            b.align_roll(Vector(out[0]))
        b.parent = arm.edit_bones[p] if p else None
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob


def hinged(rig):
    """A function (weights, place) that shares out what a point has on "Elbow" and "Knee" between the three bones of the joint."""
    bones, joints = rig.data.bones, {}
    for half, (upper, lower, corner) in anatomy.HALVES.items():
        for s in ("_L", "_R"):
            if half + s in bones:
                a, b = bones[upper + s], bones[lower + s]
                down = ((a.tail_local - a.head_local).normalized() + (b.tail_local - b.head_local).normalized()).normalized()
                out = Vector((0, corner, 0))
                joints[half + s] = b.head_local, down, (out - down * out.dot(down)).normalized(), (upper + s, half + s, lower + s)

    def share(w, co):
        for half in joints.keys() & w.keys():
            at, down, out, names = joints[half]
            whole = w.pop(half)
            for n, x in zip(names, anatomy.fold((co - at).dot(down), (co - at).dot(out))):
                w[n] = w.get(n, 0) + x * whole
        fifth = sorted(w.values())[-5] if len(w) > 4 else 0         # the game reads four bones a point, and no jump where one drops out
        return {n: x - fifth for n, x in w.items() if x - fifth > .004}
    return share


def bind(rig, obs, weights):
    """weights(object, vertex, zone) gives {bone: weight}. zone is the value the build script stored, 0 where it stored none.
    What it gives to Elbow or Knee is for the whole limb on both sides of the joint (see anatomy.fold)."""
    share = hinged(rig)
    for o in obs:
        zone = o.data.attributes.get("zone")
        groups = {}
        for v in o.data.vertices:
            w = share(dict(weights(o, v.co, round(zone.data[v.index].value) if zone else 0)), v.co)
            total = sum(w.values())
            for n, x in w.items():
                groups.setdefault(n, []).append((v.index, x / total))
        for n, vs in groups.items():
            g = o.vertex_groups.new(name=n)
            for i, x in vs:
                g.add([i], x, "REPLACE")
        for x in (o, *o.children):
            if x is not o:
                for n in groups:            # the preview outline moves with its mesh: same vertices in the same order
                    g = x.vertex_groups.new(name=n)
                    for i, w in groups[n]:
                        g.add([i], w, "REPLACE")
            x.modifiers.new("Rig", "ARMATURE").object = rig


def ramp(x, a, b):
    return smooth((x - a) / (b - a))


# ---------------------------------------------------------------- poses
def euler(x, y, z):
    """Unity's Quaternion.Euler as a matrix in Unity's axes."""
    x, y, z = (math.radians(a) for a in (x, y, z))
    return Matrix.Rotation(y, 3, "Y") @ Matrix.Rotation(x, 3, "X") @ Matrix.Rotation(z, 3, "Z")


def pose(hip=(0, 0, 0), **joints):
    """hip is an offset in leg lengths (right, up, forward). Joints that are not named keep the pose underneath."""
    return Vector(hip), {j: euler(*a).to_quaternion() for j, a in joints.items()}


def over(base, top):
    """top laid over base."""
    return top[0], {**base[1], **top[1]}


def turn(p, joint, x, y=0.0, z=0.0):
    p[1][joint] = p[1].get(joint, Quaternion()) @ euler(x, y, z).to_quaternion()


def mix(a, b, t):
    q = {}
    for j in {**a[1], **b[1]}:
        q[j] = a[1].get(j, Quaternion()).slerp(b[1].get(j, Quaternion()), t)
    return a[0].lerp(b[0], t), q


def keyed(base, *keys):
    """A clip from (time in seconds, pose) keys over a base pose, eased between keys."""
    keys = [(t, over(base, p)) for t, p in keys]

    def at(time):
        for (t0, a), (t1, b) in zip(keys, keys[1:]):
            if time <= t1:
                return mix(a, b, smooth((time - t0) / max(t1 - t0, 1e-6)))
        return keys[-1][1]
    return at


FLIP = Matrix.Diagonal((-1, 1, 1, 1))


class Mover:
    """Turns poses into bone keys on one skeleton."""

    def __init__(self, rig, arms_down=.75, foot=.10, knee=.065, reach=1.0, muscles=None, grown=1.0):
        """muscles: those the rig was built with. grown: how much the rig was scaled after that."""
        self.muscles, self.grown = muscles, grown
        self.rig, self.foot, self.knee, self.reach = rig, foot, knee, reach
        self.bones = rig.data.bones
        self.rest = {b.name: b.matrix_local.to_3x3() for b in self.bones}
        self.head = {b.name: b.head_local.copy() for b in self.bones}
        self.leg = self.head["Hips"].z
        self.align = {}
        for side in "LR":
            for n in ("UpperArm_", "Forearm_", "Hand_"):
                n += side
                d = (self.bones[n].tail_local - self.bones[n].head_local).normalized()
                self.align[n] = Quaternion().slerp(d.rotation_difference(Vector((0, 0, -1))), arms_down).to_matrix()

    def solve(self, p, grounded=True, drop=9.0):
        """World rotation per bone and the offset of the hips. drop limits how far, in leg lengths, the hips may sink
        to reach the floor: past it both feet leave the ground, which is the airborne part of a run."""
        hip, q = p
        F = {}
        for j, parent in JOINTS.items():
            local = P @ q.get(j, Quaternion()).to_matrix() @ P.transposed()
            F[j] = (F[parent] if parent else Matrix.Identity(3)) @ local
        half = lambda j: (P @ Quaternion().slerp(q.get(j, Quaternion()), .5).to_matrix() @ P.transposed())      # noqa: E731
        turned = {BONE[j]: m @ self.align.get(BONE[j], Matrix.Identity(3)) for j, m in F.items()}
        turned["Spine"], turned["Neck"] = F["Hips"] @ half("Chest"), F["Chest"] @ half("Head")
        if "Scapula_L" in self.bones:
            for s in "LR":
                self.shoulder(turned, s)
            self.pelvis(turned)
        self.hinges(turned)
        G = {n: m @ self.rest[n] for n, m in turned.items()}
        offset = Vector((-hip.x, -hip.z, hip.y)) * self.leg
        place = self.positions(G, offset)
        if grounded:
            # the lowest of ankles and knees rests on the floor, whatever the hips were asked to do
            low = min(min(place["Foot_" + s].z - self.foot, place["Shin_" + s].z - self.knee) for s in "LR")
            low = min(low, offset.z + drop * self.leg)
            offset.z -= low
            for v in place.values():
                v.z -= low
        for s in "LR":
            lift = max(0.0, place["Foot_" + s].z - self.foot)
            shin = turned["Shin_" + s]
            front, across = shin @ Vector((0, -1, 0)), shin @ Vector((1, 0, 0))
            yaw, level = math.atan2(across.y, across.x), smooth(((shin @ Vector((0, 0, 1))).z - .25) / .35)
            # the shin's front says where the toes point, until a bent knee lifts the shin level and its front would point backward
            yaw += level * math.remainder(math.atan2(front.x, -front.y) - yaw, math.tau)
            down = math.radians(62) * smooth(lift / .40)      # toes trail when the foot is off the floor
            G["Foot_" + s] = Matrix.Rotation(yaw, 3, "Z") @ Matrix.Rotation(down, 3, "X") @ self.rest["Foot_" + s]
        return G, offset

    def hinges(self, turned):
        for half, (*pair, _) in anatomy.HALVES.items():
            for s in "LR":
                if f"{half}_{s}" in self.bones:
                    turned[f"{half}_{s}"] = anatomy.halfway(*(turned[f"{n}_{s}"] for n in pair))

    def pelvis(self, turned):
        """Tips the pelvis forward when a thigh is further back than a hip goes. Legs and chest stay where the pose put them."""
        back = 0
        for s in "LR":
            d = turned["Hips"].transposed() @ turned["Thigh_" + s] @ (self.bones["Thigh_" + s].tail_local - self.bones["Thigh_" + s].head_local)
            back = max(back, math.degrees(math.atan2(d.y, -d.z)))
        tip = min(max(back - anatomy.LIMITS["hip_extend"], 0), anatomy.PELVIS)
        turned["Hips"] = turned["Hips"] @ Matrix.Rotation(math.radians(tip), 3, "X")
        turned["Spine"] = anatomy.halfway(turned["Hips"], turned["Chest"])

    def shoulder(self, turned, s):
        """The girdle follows from where the arm points, so no pose can raise an arm out of a shoulder that stays down."""
        chest, arm = turned["Chest"], turned["UpperArm_" + s]
        b = self.bones["UpperArm_" + s]
        rest, local = b.tail_local - b.head_local, chest.transposed() @ arm
        side = anatomy.mirrored if s == "R" else (lambda m: m)          # everything below is worked out for a left arm
        if s == "R":
            rest.x = -rest.x
        local = side(local)
        collar, blade = anatomy.girdle(local @ rest, self.reach)
        over, roll = anatomy.carry(rest, blade, local)
        for bone, m in (("Clavicle_", collar), ("Scapula_", blade), ("Deltoid_", over), ("UpperArmRoll_", roll)):
            turned[bone + s] = chest @ side(m)

    def positions(self, G, offset):
        out = {}
        for b in self.bones:
            if b.parent is None:
                out[b.name] = self.head[b.name] + offset
            elif b.parent.name in G:
                a = b.parent.name
                out[b.name] = out[a] + G[a] @ self.rest[a].transposed() @ (self.head[b.name] - self.head[a])
        return out

    def key(self, p, frame, last, grounded=True, drop=9.0):
        self.write(*self.solve(p, grounded, drop), frame, last)

    def write(self, G, offset, frame, last):
        """Keys the world rotations and the offset of the hips that solve() gives."""
        for b in self.bones:
            if b.name not in G:
                continue
            pb = self.rig.pose.bones[b.name]
            local = self.rest[b.name] if b.parent is None else self.rest[b.parent.name].transposed() @ self.rest[b.name]
            now = G[b.name] if b.parent is None else G[b.parent.name].transposed() @ G[b.name]
            q = (local.transposed() @ now).to_quaternion()
            if b.name in last and last[b.name].dot(q) < 0:
                q.negate()
            last[b.name] = q.copy()
            pb.rotation_mode, pb.rotation_quaternion = "QUATERNION", q
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if b.parent is None:
                pb.location = self.rest[b.name].transposed() @ offset
                pb.keyframe_insert("location", frame=frame)
        if self.muscles:
            self.flex(G, offset, frame, last)

    def turns(self, G, offset):
        """Matrix of every bone from its place at rest to its place in the pose."""
        place = self.positions(G, offset)
        return {n: Matrix.Translation(place[n]) @ (m @ self.rest[n].transposed()).to_4x4() @ Matrix.Translation(-self.head[n]) for n, m in G.items()}

    def beside(self, turns, s):
        """Those of one side as the muscles take them: for a left side, at the size the muscles were made in."""
        near = {}
        for n, m in turns.items():
            if n[-2:] in ("_L", "_R") and n[-1] != s:
                continue
            m = FLIP @ m @ FLIP if s == "R" else m.copy()
            m.translation /= self.grown
            near[n.removesuffix("_" + s)] = m
        return near

    def flex(self, G, offset, frame, last):
        """Keys the muscle bones: place, turn, length and thickness, all from where the other bones are."""
        turns = self.turns(G, offset)
        for s in "LR":
            for g, m in self.muscles.move(self.beside(turns, s)).items():
                m.translation *= self.grown
                m, pb = FLIP @ m @ FLIP if s == "R" else m, self.rig.pose.bones[g + "_" + s]
                at = pb.bone.matrix_local
                pb.location, q, pb.scale = (at.inverted() @ turns[pb.bone.parent.name].inverted() @ m @ at).decompose()
                if pb.name in last and last[pb.name].dot(q) < 0:
                    q.negate()
                last[pb.name] = q.copy()
                pb.rotation_mode, pb.rotation_quaternion = "QUATERNION", q
                for what in ("location", "rotation_quaternion", "scale"):
                    pb.keyframe_insert(what, frame=frame)

    def clip(self, name, frames, at, grounded=True, loop=False, drop=9.0):
        """at(time in seconds) gives a pose. A loop repeats its first pose on the last frame."""
        self.rig.animation_data_create()
        act = bpy.data.actions.new(name)
        self.rig.animation_data.action = act
        last = {}
        for f in range(frames + 1):
            self.key(at((f % frames if loop else f) / FPS), f, last, grounded, drop)
        act.use_fake_user = True
        act.use_frame_range, act.frame_start, act.frame_end = True, 0, frames
        self.rig.animation_data.action = None
        return act


def gait(stance, frames, run, arms=1.0, sword=True):
    """A walk (run=0) or run (run=1) cycle of the given length, over a stance."""
    def at(time):
        a = 2 * math.pi * time * FPS / frames
        s, c = math.sin(a), math.cos(a)
        hip, q = stance
        p = (hip.copy(), {j: r.copy() for j, r in q.items()})
        swing = 25 + 21 * run
        for side, k in (("R", 1), ("L", -1)):
            p[1]["Leg" + side] = euler(-k * s * swing - 6 * run, 0, 0).to_quaternion()
            p[1]["Shin" + side] = euler(max(0, k * c) * (42 + 46 * run) + 7 + 5 * run, 0, 0).to_quaternion()
        turn(p, "ArmL", -s * swing * .95 * arms)
        turn(p, "ArmR", s * swing * (.50 if sword else .95) * arms)
        turn(p, "ForeL", -(12 + 52 * run) * arms)
        turn(p, "ForeR", -(8 + (22 if sword else 52) * run) * arms)
        turn(p, "Hips", 0, -s * (4 + 5 * run), c * 1.5)
        turn(p, "Chest", 2 + 11 * run, s * (8 + 8 * run), 0)
        turn(p, "Head", -(1 + 7 * run), -s * (4 + 3 * run), 0)
        return p
    return at


def breathing(stance, frames, sway=1.0):
    """An idle loop: slow breath through the chest and arms, a slight drift of the head."""
    def at(time):
        a = 2 * math.pi * time * FPS / frames
        b, late = math.sin(a), math.sin(a - .7)
        p = (stance[0].copy(), {j: r.copy() for j, r in stance[1].items()})
        turn(p, "Chest", 1.3 * b * sway)
        turn(p, "Head", -.9 * late * sway, 1.6 * math.sin(a + 1) * sway)
        for side, k in (("R", 1), ("L", -1)):
            turn(p, "Arm" + side, .8 * late * sway, 0, k * 1.5 * b * sway)
            turn(p, "Fore" + side, -1.6 * late * sway)
        return p
    return at


# ---------------------------------------------------------------- export
def export(path, rig, obs, root=None):
    """One FBX with the armature, its meshes and every action as a take. The preview outlines are left out."""
    bpy.ops.object.select_all(action="DESELECT")
    keep = [rig, *obs] if rig else list(obs)
    for o in keep:
        world = o.matrix_world.copy()
        o.parent = rig if rig and o is not rig else None
        o.matrix_world = world
        o.hide_render = o.hide_viewport = False
        o.select_set(True)
    # even with path_mode STRIP the exporter writes each image's absolute path, which names the user's account
    linked = [(n, n.image) for m in bpy.data.materials if m.node_tree for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image]
    for n, _ in linked:
        n.image = None
    try:
        bpy.ops.export_scene.fbx(
            filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
            bake_space_transform=not rig, apply_scale_options="FBX_SCALE_ALL", use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False,
            use_armature_deform_only=False, bake_anim=bool(rig), bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
            bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    finally:
        for n, image in linked:
            n.image = image
    with open(path, "rb") as f:
        if os.path.basename(os.path.expanduser("~")).encode() in f.read():
            raise RuntimeError("the user's account name is in " + os.path.basename(path))
