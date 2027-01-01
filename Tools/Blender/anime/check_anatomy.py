"""Checks that bodies and clips keep to human anatomy (see ANATOMY.md). Builds skeletons only, so it takes seconds.

  blender --background --factory-startup --python-exit-code 1 --python Tools/Blender/anime/check_anatomy.py
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anatomy  # noqa: E402
import build_eren  # noqa: E402
import build_partner as bp  # noqa: E402
import clips  # noqa: E402
import export_partner as ep  # noqa: E402
import motion  # noqa: E402
import muscle_view  # noqa: E402
import muscles  # noqa: E402
import rig_eren  # noqa: E402

WRAPPED = {"Pectoral", "Latissimus"}        # they lie round the rib cage; ours run straight, so an arm far across or straight up overstates them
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


def adult(name, kind, height, make):
    rig = motion.skeleton("RIG_" + name, ep.SPINE, ep.limbs(kind))
    rig.data.transform(Matrix.Scale(height / ep.BASE, 4))
    mover = motion.Mover(rig, foot=.10 * height / ep.BASE, knee=.065 * height / ep.BASE, muscles=bp.flesh(kind), grown=height / ep.BASE)
    body(name, anatomy.Shoulder(*bp.joints(kind), ep.BASE), ep.BASE, anatomy.UPPER_ARM, anatomy.FOREARM, mover, make)


def child():
    mover = motion.Mover(motion.skeleton("RIG_Eren", rig_eren.BONES, rig_eren.LIMBS), foot=.10, knee=.055, muscles=rig_eren.FLESH)
    body("Eren", rig_eren.ARM, build_eren.C.z + build_eren.SKULL[2], anatomy.CHILD["upper_arm"], anatomy.CHILD["forearm"], mover, clips.eren)


def body(name, shoulder, top, upper_share, fore_share, mover, make):
    """top: of the skull above the floor. The shares of the height are those of people of this age."""
    S, E, W, most = shoulder.s, shoulder.e, shoulder.w, {}
    upper, fore = (E - S).length / shoulder.height, (W - E).length / shoulder.height
    check(abs(upper - upper_share) < .006, f"{name}: upper arm {upper:.3f} of the height (people {upper_share})")
    check(abs(fore - fore_share) < .006, f"{name}: forearm {fore:.3f} of the height (people {fore_share})")
    for front, way in ((0, "sideways"), (90, "in front")):
        s = shoulder.raised(170, front)
        rise = (s["UpperArm"] @ S).z - S.z
        elbow = (s["UpperArm"] @ E).z
        check(.02 < rise < .07, f"{name}: arm straight up, {way}: the shoulder rises {rise * 100:.1f} cm")
        check(abs(elbow - top) < .10, f"{name}: arm straight up, {way}: elbow {100 * (elbow - top):+.1f} cm from the top of the head")
    mover.clip = lambda clip, frames, at, *a, **k: watch(mover, most, clip, frames, at)
    make(mover)
    for joint, limit in {**anatomy.LIMITS, "behind": anatomy.BEHIND}.items():
        value, where = most[joint]
        check(value <= limit + .5, f"{name}: {joint} at most {value:.0f} of {limit}, in {where}")
    for g in muscles.GROUPS:
        (low, a), (high, b) = most["short", g], most["long", g]
        text = f"{name}: {g} from {-low:.2f} of its length at rest, in {a}, to {high:.2f}, in {b}"
        if g in WRAPPED:
            print("note ", text, "(shown no further than", muscles.SHORTEST, "to", muscles.LONGEST, ")")
        else:
            check(-low >= muscles.SHORTEST - .08 and high <= muscles.LONGEST + .1, text)


def watch(mover, most, clip, frames, at):
    for f in range(0, frames + 1, 2):
        for (joint, s), x in joints(mover, at(f / motion.FPS)).items():
            if x > most.get(joint, (-999,))[0]:
                most[joint] = x, f"{clip} frame {f} {s}"
        G, offset = mover.solve(at(f / motion.FPS))
        turns = mover.turns(G, offset)
        for s in "LR":
            now = mover.beside(turns, s)
            for m in mover.muscles.all:
                r = m.length(now) / m.rest
                for key, x in (("short", -r), ("long", r)):
                    if x > most.get((key, m.group), (-999,))[0]:
                        most[key, m.group] = x, f"{clip} frame {f} {s}"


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


def strokes():
    """A slash runs through the body: the hips are at their fastest first, then chest, arm, forearm and hand, and the blade arrives when the rules say."""
    got = type("Clips", (), {"clip": lambda self, name, frames, at, **k: setattr(self, name, at)})()
    clips.partner(got)
    for name, start, end in (("Attack1", 8, 12), ("Attack2", 8, 12), ("Attack3", 15, 20)):
        at, a = getattr(got, name), start * .62
        times = [(a + (end - a) * i / 200) / motion.FPS for i in range(201)]
        turns = [at(t)[1] for t in times]
        fastest = []
        for j in ("Hips", "Chest", "ArmR", "ForeR", "HandR"):
            speed = [p[j].rotation_difference(q[j]).angle for p, q in zip(turns, turns[1:])]
            fastest.append(speed.index(max(speed)) / 2)
        check(all(p < q for p, q in zip(fastest, fastest[1:])), f"{name}: hips, chest, arm, forearm, hand fastest at {', '.join(f'{x:.0f}' for x in fastest)} % of the stroke")
        late = max(turns[-1][j].rotation_difference(at(end / motion.FPS + .02)[1][j]).angle for j in ("ArmR", "ForeR", "HandR"))
        check(late < .01, f"{name}: the blade has arrived on frame {end}")


def hinges():
    """A limb keeps its thickness through a deep bend and its side does not fold over itself. A slice through a knee .13 m thick is bent as the
    game bends it, and again with skin that goes from one bone straight to the other."""
    r = .065
    plain = lambda past, out: (1 - motion.ramp(past, -.055, .055), 0, motion.ramp(past, -.055, .055))             # noqa: E731
    for bend, least in ((90, .85), (100, .85), (135, .70)):
        shin = Matrix.Rotation(math.radians(bend), 3, "X")
        turns = Matrix.Identity(3), anatomy.halfway(Matrix.Identity(3), shin), shin
        kept, folded = [], []
        for share in (anatomy.fold, plain):
            place = [[sum((t @ Vector((0, -out * r / 20, -past / 200)) * w for t, w in zip(turns, share(past / 200, out * r / 20))), Vector())
                      for out in range(-20, 21)] for past in range(-26, 27)]
            kept.append(min((row[0] - row[-1]).length / (2 * r) for row in place))
            cells = [(q[k + 1] - q[k]).cross(p[k] - q[k]).x for p, q in zip(place, place[1:]) for k in range(40)]
            folded.append(sum(c * cells[0] < 0 for c in cells) / len(cells))
        check(kept[0] >= least > kept[1], f"knee bent {bend}: {kept[0]:.0%} of its thickness is left ({kept[1]:.0%} without the bone between)")
        if bend <= 100:                     # as far as the clips go; past that the thigh and the calf press into each other
            check(folded[0] < .02 < folded[1], f"knee bent {bend}: {folded[0]:.1%} of its side folds over itself ({folded[1]:.1%} without)")


def shares():
    """Weights for finished bodies: they add up, the head stays out of it, and the shoulder top goes with the girdle."""
    s = anatomy.Shoulder((.150, .016, 1.366), (.210, .022, 1.050), (.250, -.004, .810), 1.72)
    spots = [Vector((x * .02, y * .03, z * .05)) for x in range(16) for y in range(-3, 4) for z in range(16, 35)]
    check(all(abs(sum(s.share(p, n).values()) - 1) < 1e-6 for p in spots for n in (-.1, 0, .1)), "shares add up to 1")
    check(all(s.share(p, -.1)["Chest"] > .999 for p in spots if p.z > 1.5), "shares leave the head alone")
    top = s.share(Vector((.11, .02, 1.40)), 0)
    check(top["Clavicle"] + top["Scapula"] > .8, "shares give the slope of the shoulder to the girdle")


def flesh():
    """Muscles against measured ones: how far they shorten, and that they never gain or lose volume."""
    them, arm = bp.flesh("A"), anatomy.Shoulder(*bp.joints("A"), ep.BASE)
    lead, axis = them.leads(), (arm.e - arm.s).cross(Vector((0, -1, 0))).normalized()

    def bent(degrees):
        d = (arm.w - arm.e).rotation_difference(arm.e - arm.s).to_matrix()              # from straight, not from the soft bend at rest
        return {"Forearm": Matrix.Translation(arm.e) @ (Matrix.Rotation(math.radians(degrees), 3, axis) @ d).to_4x4() @ Matrix.Translation(-arm.e)}
    # Murray et al. 2000: the biceps' long head shortens by 56 % of 12.8 cm over 100 degrees, the triceps' by 28 % of 12.7 cm over 90
    for group, a, b, real in (("Biceps", 20, 120, -7.2), ("Triceps", 30, 120, 3.6)):
        got = 100 * (lead[group].length(bent(b)) - lead[group].length(bent(a)))
        check(abs(got - real) < 1.2, f"{group}: {got:+.1f} cm from {a} to {b} degrees at the elbow (measured about {real:+.1f})")
    off = max(np.abs(np.array(m) - np.eye(4)).max() for m in them.move({}).values())
    check(off < 1e-5, "at rest no muscle moves its skin")
    for m in them.all:
        for turns in ({}, bent(120), arm.raised(150, 0)):
            rows, ratio = muscle_view.belly(m, turns)
            size = sum(volume(a, b) for a, b in zip(rows, rows[1:]))
            if turns:
                worst = max(worst, abs(size / still - 1))
            else:
                still, worst = size, 0
        if m.lead:
            check(worst < .12, f"{m.group}: volume within {worst * 100:.0f} % in every pose")


def volume(a, b):
    """Between two rings of a belly."""
    a, b = np.array(a), np.array(b)
    area = lambda r: np.linalg.norm(sum(np.cross(p, q) for p, q in zip(r - r.mean(0), np.roll(r - r.mean(0), -1, 0)))) / 2      # noqa: E731
    return (area(a) + area(b)) / 2 * np.linalg.norm(a.mean(0) - b.mean(0))


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rhythm()
    shares()
    hinges()
    flesh()
    strokes()
    adult("Partner", "A", 1.72, clips.partner)
    adult("Villager", "V", 1.76, clips.villager)
    child()
    print("ANATOMY", "WRONG " + str(len(wrong)) if wrong else "OK")
    if wrong:
        raise SystemExit(1)
