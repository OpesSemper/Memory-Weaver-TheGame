"""The body without its skin: every belly and tendon over simple bones, in whatever pose the rig is in. For pictures only.

The redder a belly, the shorter it is; the paler, the more it is stretched. At rest it is the colour in between.
"""
import numpy as np
from mathutils import Vector

import mw_anime as mw
import solid as so
from motion import FLIP
from muscles import GROUPS

TENDON, BONE = (238, 226, 206), (246, 240, 224)
REDS = [(.66, (168, 26, 34)), (.85, (190, 50, 50)), (1.0, (206, 84, 78)), (1.2, (226, 138, 126)), (1.42, (242, 188, 174))]       # by length against rest


def turns(rig, side, size=1.0):
    """Matrix of every bone from rest to the rig's present pose, as seen on the left side. size: how much the rig was scaled."""
    out = {}
    for pb in rig.pose.bones:
        if pb.name[-2:] in ("_L", "_R") and pb.name[-1] != side:
            continue
        m = pb.matrix @ pb.bone.matrix_local.inverted()
        m.translation /= size
        out[pb.name.removesuffix("_" + side)] = FLIP @ m @ FLIP if side == "R" else m
    return out


def belly(m, now):
    """Rings of one muscle from end to end, and its length ratio."""
    line = m.belly(now)
    _, _, _, out, ratio = m.frame(now, GROUPS[m.group])
    share = np.linspace(0, 1, len(line))
    size = so.table(m.shape, share)[0] * np.sqrt(m.volume / (np.pi * m.rest))
    along, out, ring = np.gradient(line, axis=0), np.array(out), np.linspace(0, 2 * np.pi, 14, endpoint=False)
    rows = []
    for p, a, r in zip(line, along, size):
        a = a / np.linalg.norm(a)
        z = out - a * (out @ a)
        z /= np.linalg.norm(z)
        x = np.cross(a, z)
        thick, wide = max(r / np.sqrt(m.wide) / ratio, .0022), max(r * np.sqrt(m.wide), .0022)
        rows.append([p + z * thick * np.cos(t) + x * wide * np.sin(t) for t in ring])
    return rows, ratio


def colour(ratio):
    return tuple(int(np.interp(ratio, [r for r, _ in REDS], [c[i] for _, c in REDS])) for i in range(3))


def draw(rig, body, size=1.0):
    """Objects of the whole body in the present pose."""
    k, j = body.k, body.joints
    H, K, A = body.legs
    X, Y, Z = np.eye(3) * k
    bones = [("Clavicle", j.inner, j.outer, .007, .008), ("Scapula", j.outer, j.outer + Vector((-.082, .054, -.030)) * k, .009, .007),
             ("Scapula", j.outer + Vector((-.076, .056, -.030)) * k, j.outer + Vector((-.066, .066, -.150)) * k, .008, .006),
             ("UpperArm", j.s, j.s, .023, .023), ("UpperArm", j.s, j.e, .013, .012), ("UpperArm", np.array(j.e) - X * .018, np.array(j.e) + X * .016, .014, .013),
             ("Forearm", j.e, j.w, .013, .010), ("Forearm", np.array(j.w) - X * .012, np.array(j.w) + X * .010, .012, .012),
             ("Hips", H, H, .025, .025), ("Thigh", H, H + X * .040 - Z * .02, .016, .020), ("Thigh", H + X * .034 - Z * .02, K, .017, .017), ("Thigh", K - X * .022, K + X * .022, .024, .024),
             ("Shin", K - Z * .045, A, .019, .013), ("Shin", K - X * .018 - Z * .035, K + X * .018 - Z * .035, .021, .021), ("Shin", A - X * .02, A + X * .02, .016, .014),
             ("Foot", A - Z * .03, A + Y * .035 - Z * .062, .022, .026), ("Foot", A - Z * .03, A + X * .016 - Y * .150 - Z * .084, .024, .011)]
    made, mats = [], {}

    def show(name, c, part, side):
        if side == "R":
            part.v = [(-x, y, z) for x, y, z in part.v]
            part.f = [f[::-1] for f in part.f]
        part.v = [tuple(x * size for x in v) for v in part.v]
        if c not in mats:
            mats[c] = mw.toon(f"M_Flesh_{len(mats)}", c, tuple(x * .72 for x in c), threshold=.30)
        made.append(part.build(name, mats[c], outline=.0013, line=tuple(int(x * .35) for x in c)))

    for side in "LR":
        now = turns(rig, side, size)
        for i, (b, p, q, r0, r1) in enumerate(bones):
            show(f"Bone_{i}_{side}", BONE, capsule(p, q, r0 * k, r1 * k, now[b]), side)
        for i, m in enumerate(body.muscles.all):
            rows, ratio = belly(m, now)
            part = mw.Part()
            part.grid(rows, cap0=True, cap1=True, flip=True)
            show(f"Muscle_{i}_{side}", colour(ratio), part, side)
            path = [np.array(p) for p in m.path(now)]
            for p, q in ((path[0], np.mean(rows[0], 0)), (np.mean(rows[-1], 0), path[-1])):
                if np.linalg.norm(p - q) > .012:
                    show(f"Tendon_{i}_{side}", TENDON, capsule(p, q, .0042 * k, .0042 * k), side)
    now = turns(rig, "L", size)
    rib = [(z, w * f, d * f, y) for z, w, d, y, f in ((1.115, .096, .070, .004, .80), (1.16, .108, .078, .004, .86), (1.25, .124, .088, .004, .84), (1.32, .116, .080, .010, .82), (1.375, .080, .058, .018, .8), (1.41, .045, .040, .020, .8))]
    hips = [(.862, .060, .045, .020), (.90, .100, .066, .014), (.96, .108, .070, .012), (1.015, .106, .062, .010), (1.03, .080, .045, .012)]
    for b, cuts in (("Chest", rib), ("Hips", hips)):
        part = mw.Part()
        part.grid([[tuple(now[b] @ Vector((np.sin(t) * w * (body.g if b == "Chest" else 1), y - np.cos(t) * d, z))) for t in np.linspace(0, 2 * np.pi, 28, endpoint=False)] for z, w, d, y in cuts],
                  cap0=True, cap1=True)
        show("Bone_" + b, BONE, part, "L")
    for i, (b, p, q, r) in enumerate((("Spine", (0, .030, 1.0), (0, .030, 1.15), .026), ("Neck", (0, .022, 1.40), (0, .016, 1.50), .030), ("Head", (0, .014, 1.50), (0, .0, 1.60), .036))):
        show(f"Bone_Mid_{i}", BONE, capsule(p, q, r, r, now[b]), "L")
    return made


def capsule(a, b, ra, rb, turn=None):
    """A bone from a to b with round ends."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a if np.linalg.norm(b - a) > 1e-6 else np.array((0, 0, 1e-6))
    d = d / np.linalg.norm(d)
    x = np.cross(d, (0, 1, 0) if abs(d[1]) < .9 else (1, 0, 0))
    x /= np.linalg.norm(x)
    y, rows = np.cross(d, x), []
    for c, r, angles in ((a, ra, (-88, -60, -30, 0)), (b, rb, (0, 30, 60, 88))):
        for t in np.radians(angles):
            rows.append([c + d * r * np.sin(t) + (x * np.cos(s) + y * np.sin(s)) * r * np.cos(t) for s in np.linspace(0, 2 * np.pi, 14, endpoint=False)])
    if turn is not None:
        m = np.array(turn)
        rows = [[m[:3, :3] @ p + m[:3, 3] for p in r] for r in rows]
    part = mw.Part()
    part.grid(rows, cap0=True, cap1=True)
    return part
