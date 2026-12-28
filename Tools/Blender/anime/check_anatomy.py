"""Checks that bodies and clips keep to human anatomy (see ANATOMY.md). Builds skeletons only, so it takes seconds.

  blender --background --factory-startup --python-exit-code 1 --python Tools/Blender/anime/check_anatomy.py
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anatomy  # noqa: E402
import build_partner as bp  # noqa: E402
import clips  # noqa: E402
import export_partner as ep  # noqa: E402
import motion  # noqa: E402

wrong = []


def check(ok, text):
    print("ok   " if ok else "WRONG", text)
    if not ok:
        wrong.append(text)


def angle(a, b):
    return math.degrees(a.angle(b))


def joints(mover, p):
    """Angles of every joint in one pose, in degrees."""
    G, _ = mover.solve(p)
    along = {n: G[n] @ Vector((0, 1, 0)) for n in G}
    body = {n: G[n] @ mover.rest[n].transposed() for n in ("Hips", "Chest")}
    out = {}
    for s in "LR":
        arm, thigh = body["Chest"].transposed() @ along["UpperArm_" + s], body["Hips"].transposed() @ along["Thigh_" + s]
        if s == "R":
            arm.x = -arm.x
        high, side, front = anatomy.place(arm)
        out["shoulder", s] = high
        out["behind", s] = high if front < -.7 and high < 120 else 0          # higher up it is an arm raised beside the head
        out["elbow", s] = angle(along["UpperArm_" + s], along["Forearm_" + s])
        flex = math.degrees(math.atan2(-thigh.y, -thigh.z))
        out["hip_flex", s], out["hip_extend", s] = flex, -flex
        out["knee", s] = angle(along["Thigh_" + s], along["Shin_" + s])
    return out


def body(name, kind, height, make):
    S, E, W = bp.joints(kind)
    shoulder = anatomy.Shoulder(S, E, W, ep.BASE)
    upper, fore = (E - S).length / ep.BASE, (W - E).length / ep.BASE
    check(abs(upper - anatomy.UPPER_ARM) < .006, f"{name}: upper arm {upper:.3f} of the height (people {anatomy.UPPER_ARM})")
    check(abs(fore - anatomy.FOREARM) < .006, f"{name}: forearm {fore:.3f} of the height (people {anatomy.FOREARM})")
    for front, way in ((0, "sideways"), (90, "in front")):
        s = shoulder.raised(170, front)
        rise = (s["UpperArm"] @ S).z - S.z
        elbow, top = (s["UpperArm"] @ E).z, ep.BASE
        check(.02 < rise < .07, f"{name}: arm straight up, {way}: the shoulder rises {rise * 100:.1f} cm")
        check(abs(elbow - top) < .10, f"{name}: arm straight up, {way}: elbow {100 * (elbow - top):+.1f} cm from the top of the head")
    rig = motion.skeleton("RIG_" + name, ep.SPINE, [*shoulder.bones(), *ep.LIMBS[-3:]])
    rig.data.transform(Matrix.Scale(height / ep.BASE, 4))
    mover, most = motion.Mover(rig, foot=.10 * height / ep.BASE, knee=.065 * height / ep.BASE), {}
    mover.clip = lambda clip, frames, at, *a, **k: watch(mover, most, clip, frames, at)
    make(mover)
    for joint, limit in {**anatomy.LIMITS, "behind": anatomy.BEHIND}.items():
        value, where = most[joint]
        check(value <= limit + .5, f"{name}: {joint} at most {value:.0f} of {limit}, in {where}")


def watch(mover, most, clip, frames, at):
    for f in range(0, frames + 1, 2):
        for (joint, s), x in joints(mover, at(f / motion.FPS)).items():
            if x > most.get(joint, (-999,))[0]:
                most[joint] = x, f"{clip} frame {f} {s}"


def rhythm():
    """Of every three degrees an arm rises, the shoulder blade gives about one (2.1 : 1 to 2.4 : 1 at 30 to 120 degrees)."""
    for front in (0, 45, 90):
        def blade(high):
            a, b = math.radians(high), math.radians(front)
            m = anatomy.girdle(Vector((math.sin(a) * math.cos(b), -math.sin(a) * math.sin(b), -math.cos(a))))[1]
            glenoid = m @ Vector((math.cos(math.radians(anatomy.BLADE_PLANE)), -math.sin(math.radians(anatomy.BLADE_PLANE)), 0))
            return math.degrees(math.asin(glenoid.z))
        turn = blade(120) - blade(30)
        ratio = (90 - turn) / turn
        check(1.6 <= ratio <= 2.5, f"rhythm {front} degrees forward: {ratio:.1f} to 1")


def shares():
    """Weights for finished bodies: they add up, the head stays out of it, and the shoulder top goes with the girdle."""
    s = anatomy.Shoulder((.150, .016, 1.366), (.210, .022, 1.050), (.250, -.004, .810), 1.72)
    spots = [Vector((x * .02, y * .03, z * .05)) for x in range(16) for y in range(-3, 4) for z in range(16, 35)]
    check(all(abs(sum(s.share(p, n).values()) - 1) < 1e-6 for p in spots for n in (-.1, 0, .1)), "shares add up to 1")
    check(all(s.share(p, -.1)["Chest"] > .999 for p in spots if p.z > 1.5), "shares leave the head alone")
    top = s.share(Vector((.11, .02, 1.40)), 0)
    check(top["Clavicle"] + top["Scapula"] > .8, "shares give the slope of the shoulder to the girdle")


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rhythm()
    shares()
    body("Partner", "A", 1.72, clips.partner)
    body("Villager", "V", 1.76, clips.villager)
    print("ANATOMY", "WRONG " + str(len(wrong)) if wrong else "OK")
    if wrong:
        raise SystemExit(1)
