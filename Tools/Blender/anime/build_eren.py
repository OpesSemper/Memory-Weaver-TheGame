"""Builds the anime-style Eren model from cross-sections.

  blender --background --factory-startup --python Tools/Blender/anime/build_eren.py -- --tex <dir> --out <dir>
"""
import argparse
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anatomy  # noqa: E402
import mw_anime as mw  # noqa: E402

C = Vector((0, 0.010, 1.395))       # head centre
SKULL = (0.079, 0.094, 0.090)


def sheet(cx, cy, y=0.0):
    """Turns a point measured on the front view into metres."""
    return Vector(((cx - 715) * 0.000266, y, (1454 - cy / 4) * 0.001064))


# ---------------------------------------------------------------- head
# Each ring: half contour from the front centre to the back centre (x, y, z). The columns follow landmarks:
# 0 midline, 2 cheekbone, 4 jaw angle and the ramus above it, 5 behind the ear, 8 nape and occiput.
JAW = [
    [(0, -.0400, 1.2610), (.014, -.0360, 1.2625), (.027, -.026, 1.2690), (.037, -.008, 1.278), (.042, .008, 1.289), (.042, .030, 1.304), (.032, .056, 1.312), (.016, .067, 1.315), (0, .070, 1.316)],
    [(0, -.0625, 1.2525), (.011, -.0600, 1.2538), (.027, -.0465, 1.2600), (.0415, -.023, 1.2690), (.0525, .001, 1.2800), (.058, .026, 1.302), (.046, .061, 1.318), (.024, .078, 1.323), (0, .082, 1.324)],
    [(0, -.0715, 1.2620), (.016, -.0680, 1.2635), (.0365, -.0550, 1.2705), (.0500, -.027, 1.2810), (.0605, .002, 1.2940), (.065, .029, 1.315), (.052, .067, 1.330), (.027, .084, 1.334), (0, .088, 1.335)],
    [(0, -.0785, 1.285), (.0225, -.0754, 1.285), (.0470, -.0612, 1.2885), (.0605, -.030, 1.2970), (.0690, .003, 1.310), (.071, .034, 1.329), (.056, .073, 1.342), (.029, .090, 1.346), (0, .094, 1.347)],
    [(0, -.0830, 1.309), (.024, -.0795, 1.309), (.0545, -.0665, 1.3105), (.0700, -.0360, 1.316), (.0745, .004, 1.327), (.0750, .038, 1.343), (.059, .077, 1.354), (.031, .095, 1.358), (0, .099, 1.359)],
    [(0, -.0838, 1.331), (.026, -.081, 1.331), (.0560, -.0672, 1.3315), (.0730, -.0345, 1.335), (.0775, .004, 1.344), (.0752, .040, 1.357), (.0585, .078, 1.366), (.032, .098, 1.370), (0, .102, 1.371)],
    [(0, -.0835, 1.352), (.027, -.0810, 1.352), (.0545, -.0630, 1.352), (.0735, -.034, 1.354), (.0785, .006, 1.361), (.0745, .042, 1.371), (.0578, .078, 1.378), (.033, .099, 1.381), (0, .104, 1.382)],
    [(0, -.0870, 1.376), (.029, -.0838, 1.376), (.0570, -.0650, 1.376), (.0736, -.030, 1.377), (.0788, .008, 1.381), (.0735, .044, 1.386), (.0565, .077, 1.389), (.0308, .098, 1.390), (0, .104, 1.390)],
]


PLAIN = (0.02, 0.98)   # unpainted skin in the face texture


def head(part):
    n = 32
    rings = [list(r) for r in JAW]
    for z in (1.402, 1.426, 1.447, 1.464, 1.477, 1.4835, 1.4849):
        k = math.sqrt(max(0.0, 1 - ((z - C.z) / SKULL[2]) ** 2))
        rings.append([(SKULL[0] * k * math.sin(a), C.y - SKULL[1] * k * math.cos(a), z)
                      for a in (math.pi * i / 8 for i in range(9))])
    dense = 64
    rows = []
    for j in range(dense + 1):
        half = [mw.spline([tuple(r[i]) for r in rings], j / dense) for i in range(9)]
        pts = [Vector(mw.spline(half, i / n)) for i in range(n + 1)]
        ring = pts + [Vector((-p.x, p.y, p.z)) for p in pts[-2:0:-1]]
        for p in ring:
            if p.y < 0:      # small nose, and a slight hollow at the eyes
                dz = p.z - 1.319
                p.y -= 0.0120 * math.exp(-(p.x / 0.0065) ** 2 - (dz / (0.017 if dz > 0 else 0.0065)) ** 2)
                for z, up, down, wide, amp in ((1.2915, .0060, .0035, .012, .0021), (1.2795, .0032, .0055, .010, .0015), (1.2630, .0070, .0070, .013, .0018)):
                    d = p.z - z      # upper lip, lower lip, chin
                    p.y -= amp * math.exp(-(p.x / wide) ** 2 - (d / (up if d > 0 else down)) ** 2)
                p.y += 0.0030 * math.exp(-((abs(p.x) - 0.060) / 0.012) ** 2 - ((p.z - 1.352) / 0.016) ** 2)
                p.y += 0.0022 * math.exp(-((abs(p.x) - 0.040) / 0.016) ** 2 - ((p.z - 1.349) / 0.014) ** 2)
        rows.append(ring)
    part.grid(rows, cap0=True, cap1=True, uv_fn=face_uv)
    # a face half on the painted area would smear the texture across itself
    part.uv = [[PLAIN] * len(f) if PLAIN in f else f for f in part.uv]


def face_uv(p):
    if p[1] > -0.012:
        return PLAIN
    return (p[0] * 10240 / 2048 + 0.5, 1 - ((1454 - p[2] / 0.001064) * 4 - 365) * 2.724 / 2048)


def ellipse(cx, cy, z, rx, ry, n, tilt=0.0, e=2.0):
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n
        s, c = math.sin(a), math.cos(a)
        x = rx * math.copysign(abs(s) ** (2 / e), s)
        y = -ry * math.copysign(abs(c) ** (2 / e), c)
        out.append((cx + x, cy + y, z + y * tilt))
    return out


def neck(part):
    # leans forward from the shoulders up to the base of the skull
    rings = [(.022, 1.100, .070, .042, 0), (.022, 1.150, .062, .044, 0), (.024, 1.185, .040, .037, 0), (.0245, 1.205, .0305, .031, .05),
             (.022, 1.235, .0285, .030, .1), (.018, 1.268, .0290, .034, .2), (.017, 1.300, .034, .042, .3), (.020, 1.335, .040, .046, .3)]
    rows = []
    for j in range(23):
        cy, z, rx, ry, t = mw.spline(rings, j / 22)
        rows.append(ellipse(0, cy, z, rx, ry, 32, t))
    part.grid(rows, uv_fn=None)


def ear(part, inner):
    """Egg-shaped disc turned forward so it reads from the front, with a darker bowl."""
    base = Vector((.0735, .012, 1.334))      # top at the upper eyelid, lobe at the base of the nose
    out = Vector((.60, .80, 0)).normalized()
    up = Vector((.16, .20, 1)).normalized()
    nrm = up.cross(out).normalized()
    if nrm.y > 0:
        nrm = -nrm

    def ring(scale, depth, shift=0.0, drop=0.0):
        pts = []
        for i in range(20):
            a = 2 * math.pi * i / 20
            h = math.sin(a)
            w = math.cos(a) * (.0135 + .0040 * h) - .0030 * max(0, -h)
            pts.append(base + out * (.0095 + shift + w * scale) + up * (h * .0255 * scale - drop) + nrm * depth)
        return pts
    part.grid([ring(s, d) for s, d in ((.55, -.006), (.92, -.004), (1.0, -.001), (.97, .002), (.86, .0032), (.74, .001))], cap0=True, cap1=True,
              uv_fn=lambda q: (0.02, 0.98))
    inner.grid([ring(s, d, -.0025, .0035) for s, d in ((.50, .0014), (.25, .0016), (.02, .0016))], cap1=True, uv_fn=lambda q: (0.02, 0.98))
    rim = [ring(.74, .0016)[i % 20] for i in range(9, -4, -1)]      # fold of the helix: over the top and down the back
    mw.tube(inner, rim, [(.0011 * math.sin(math.pi * (i + .6) / 13.2),) * 2 for i in range(13)], sides=6, front=tuple(nrm))
    part.mirror(); inner.mirror()


# ---------------------------------------------------------------- hair
WHORL = Vector((0.018, 0.004, 0.090)).normalized()


HAIR = (0.106, 0.119, 0.103)   # outer volume of the hair, much wider than the skull


def hair_r(d):
    r = 1 / math.sqrt(sum((c / r) ** 2 for c, r in zip(d, HAIR)))
    low = mw.smooth((-d.z - 0.25) / 0.6)      # gathers in toward the neck
    return r * (1 - low) + skull_r(d) * 1.04 * low


def skull_r(d):
    return 1 / math.sqrt(sum((c / r) ** 2 for c, r in zip(d, SKULL)))


def slerp(a, b, t):
    ang = a.angle(b)
    if ang < 1e-4:
        return a.copy()
    return (a * math.sin((1 - t) * ang) + b * math.sin(t * ang)) / math.sin(ang)


def lock(part, tip, width, root=None, layer=1.0, thick=0.30, leave=0.45, bow=0.0, sag=0.0, steps=22, shape=0.42, start=0.45, power=1.5, flick=0.0):
    """A tapered lock that follows the hair volume from root and leaves it on the way to tip."""
    tip = Vector(tip)
    d1 = tip - C
    d0 = Vector(root).normalized() if root else WHORL
    u1 = d1.normalized()
    r1, end = d1.length, hair_r(u1) * layer
    axis = d0.cross(u1).normalized()
    path = []
    for j in range(steps + 1):
        t = j / steps
        e = t + flick * math.sin(math.pi * mw.smooth((t - .25) / .75)) if t > .25 else t
        d = slerp(d0, u1, e)
        k = max(0.0, (t - leave) / (1 - leave)) ** 1.7
        p = C + d * (hair_r(d) * (layer - 0.10 * (1 - t) ** 3) + (r1 - end) * k)
        p += axis * bow * math.sin(math.pi * t) + Vector((0, 0, -sag * math.sin(math.pi * t) ** 2))
        path.append(p)
    path[-1] = tip
    rows, vs = [], []
    prof = [(-1, 0), (-.72, .50), (-.3, .86), (0, 1), (.3, .86), (.72, .50), (1, 0), (.5, -.35), (0, -.5), (-.5, -.35)]
    first = len(part.v)
    for j, p in enumerate(path):
        t = j / steps
        tan = (path[min(j + 1, steps)] - path[max(j - 1, 0)]).normalized()
        out = (p - C).normalized()
        side = tan.cross(out).normalized()
        nrm = side.cross(tan).normalized()
        w = start + (1 - start) * mw.smooth(t / shape) if t < shape else 1 - ((t - shape) / (1 - shape)) ** power
        w = max(w * width / 2, 0.00008)
        h = max(min(w * thick * 2, 0.011), 0.00008)
        rows.append([p + side * (a * w) + nrm * (b * h) for a, b in prof])
        vs.append(t)
        for i in range(len(prof)):
            part.ink[first + j * len(prof) + i] = min(1.0, (1 - t) * 5 + 0.05)
    base = len(part.f)
    part.grid(rows, vs=vs, cap0=True)
    for face in part.f[base:]:
        # the highlight follows world height, so it reads as one ring around the head
        az = [math.atan2(part.v[i][0], -(part.v[i][1] - C.y)) / (2 * math.pi) + 0.5 for i in face]
        if max(az) - min(az) > 0.5:
            az = [a + 1 if a < 0.5 else a for a in az]
        part.uv2.append([(a, (part.v[i][2] - band_z(part.v[i])) / 0.075 + 0.5) for a, i in zip(az, face)])


def band_z(p):
    return 1.440 - 0.012 * (p[0] / 0.09) ** 2


def cap(part):
    """Scalp shell under the locks, open over the face and ears."""
    rows = []
    n = 48
    for j in range(17):
        t = j / 16
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            back = 0.5 - 0.5 * math.cos(a)
            low = 1.432 - 0.165 * mw.smooth(back * 1.45) ** 1.0
            zt = 1 - t
            phi = math.acos(max(-1, min(1, (low - C.z) / 0.096))) * zt + 0.02
            d = Vector((math.sin(phi) * math.sin(a), -math.sin(phi) * math.cos(a), math.cos(phi)))
            k = mw.smooth(t * 2.2)
            ring.append(C + d * (skull_r(d) * 1.01 * (1 - k) + hair_r(d) * 0.90 * k))
        rows.append(ring)
    base = len(part.f)
    part.grid(rows, cap1=True, uv_fn=lambda p: (0.05, 0.02))
    for face in part.f[base:]:
        part.uv2.append([(0.0, -2.0)] * len(face))


def hair(front, back):
    s = sheet
    # fringe, in drawing order from the parting outward: tip on the sheet, depth, width
    L = [
        (736, 792, -.101, .060, dict(layer=1.0, bow=-.010, root=(.012, -.030, .085))),
        (648, 762, -.102, .046, dict(layer=1.045, bow=.020, root=(.004, -.030, .085))),
        (560, 664, -.097, .052, dict(layer=1.02, bow=.016, root=(-.004, -.024, .085))),
        (500, 730, -.090, .052, dict(layer=1.0, bow=.016, root=(-.010, -.018, .085))),
        (474, 890, -.070, .050, dict(layer=1.03, bow=.022)),
        (424, 846, -.058, .046, dict(layer=.98, bow=.012)),
        (806, 676, -.101, .042, dict(layer=1.02, bow=-.010, root=(.018, -.030, .085))),
        (918, 706, -.097, .056, dict(layer=1.035, bow=-.022, root=(.026, -.026, .085))),
        (984, 752, -.086, .052, dict(layer=1.0, bow=-.018, root=(.028, -.020, .085))),
        (950, 892, -.072, .048, dict(layer=1.03, bow=-.022)),
        (996, 846, -.058, .046, dict(layer=.98, bow=-.012)),
    ]
    for x, y, d, w, o in L:
        lock(front, s(x, y, d), w, **{**dict(thick=.22), **o})
    # silhouette: a few broad clumps each side, flicking out at the tip
    S = [
        (178, 362, -.012, .090, dict(layer=1.02, leave=.52)), (143, 577, .020, .094, dict(layer=1.0, leave=.56)),
        (214, 760, .014, .082, dict(layer=.98, leave=.62)), (300, 208, .026, .080, dict(layer=1.03, leave=.42)),
        (1230, 375, -.012, .090, dict(layer=1.02, leave=.52)), (1264, 585, .020, .094, dict(layer=1.0, leave=.56)),
        (1200, 760, .014, .082, dict(layer=.98, leave=.62)), (1132, 255, .026, .080, dict(layer=1.03, leave=.42)),
        (330, 892, .040, .070, dict(layer=.96, leave=.68)), (1085, 892, .040, .070, dict(layer=.96, leave=.68)),
        (430, 985, .052, .060, dict(layer=.93, leave=.7)), (985, 990, .052, .060, dict(layer=.93, leave=.7)),
        (520, 1050, .062, .054, dict(layer=.92, leave=.7)), (890, 1062, .064, .054, dict(layer=.92, leave=.7)),
    ]
    for x, y, d, w, o in S:
        lock(back, s(x, y, d), w, **{**dict(flick=.14 if y < 900 else .06, thick=.20), **o})
    # temples and sideburns, so the scalp never shows from the side
    for m in (-1, 1):
        for x, y, z, w, lay in ((.080, -.058, 1.366, .050, .97), (.0870, -.034, 1.330, .058, .985), (.0905, -.008, 1.346, .056, .96), (.0890, .016, 1.350, .054, .97)):
            lock(back, (m * x, y, z), w, layer=lay, leave=.6, bow=-.006 * m, thick=.22)
    # crown tufts
    for x, y, d, w, rt in ((462, 86, .010, .054, (.030, .020, .085)), (650, 66, .000, .040, (.034, .006, .085)),
                           (992, 156, .004, .046, (-.010, .010, .085)), (920, 122, .044, .040, (-.004, .0, .085))):
        lock(back, s(x, y, d), w, root=rt, layer=.97, leave=.10, thick=.24, shape=.30, start=.75)
    # crown clumps seen from behind and from the side
    for tip, w in (((.0, .150, 1.440), .092), ((.066, .128, 1.456), .084), ((-.066, .130, 1.452), .084)):
        lock(back, tip, w, layer=1.03, leave=.46, flick=.10, thick=.18)
    # back of the head: three overlapping tiers of broad locks, longest at the nape
    rng = random.Random(11)
    for z, out, count, width, lay, span in ((1.250, .074, 5, .076, .92, 100), (1.296, .106, 6, .088, .95, 146), (1.362, .134, 6, .098, .99, 160)):
        for i in range(count):
            a = math.radians(-span / 2 + span * (i + rng.uniform(-.12, .12)) / (count - 1))
            zz = z + rng.uniform(-.010, .010) + 0.012 * abs(math.sin(a)) ** 2
            r = out * rng.uniform(.95, 1.05)
            tip = (r * 0.90 * math.sin(a), C.y + r * math.cos(a), zz)
            lock(back, tip, width * rng.uniform(.92, 1.08), layer=lay, leave=.62, bow=rng.uniform(-.006, .006), flick=.06, power=1.9, thick=.18)


def hair_normal(co, n):
    d = co - C
    e = Vector((d.x / SKULL[0] ** 2, d.y / SKULL[1] ** 2, d.z / SKULL[2] ** 2)).normalized()
    return n * 0.22 + e * 0.80      # shade the head of hair as one volume, not lock by lock


def face_normal(co, n):
    """Flattened normals keep one clean shadow edge on the cheek instead of modelling noise."""
    d = co - Vector((0, 0.03, 1.36))
    e = Vector((d.x * 1.0, d.y * 1.35, d.z * 0.55)).normalized()
    if co.y >= 0.03:
        return n
    # below the jaw line every normal turns steadily down, so the shade is one even band along the bone
    line = [(p[1], p[2]) for p in JAW[1]]
    z = line[0][1]
    for (y0, z0), (y1, z1) in zip(line, line[1:]):
        if co.y >= y0:
            z = z0 + (z1 - z0) * min(1.0, (co.y - y0) / (y1 - y0))
    k = 1 - mw.smooth((co.z - z) / 0.013)
    face = (n * 0.06 + e * 0.94).normalized()
    return (face * (1 - k) + Vector((0, 0.35, -0.94)) * k).normalized()


# ---------------------------------------------------------------- clothes
TORSO = [  # z, rx, ry, cy, squareness
    (.774, .1300, .086, .014, 2.4), (.827, .1240, .082, .014, 2.4), (.900, .1130, .076, .014, 2.4), (.980, .1045, .072, .014, 2.4),
    (1.060, .1050, .074, .014, 2.4), (1.120, .1110, .075, .014, 2.4), (1.160, .1120, .068, .015, 2.2), (1.183, .1070, .060, .016, 2.1),
    (1.197, .0930, .054, .016, 2.05), (1.209, .0740, .049, .016, 2.0), (1.219, .0530, .045, .016, 2.0)]


def torso_at(z, grow=0.0):
    zs = [r[0] for r in TORSO]
    i = max(j for j in range(len(zs) - 1) if zs[j] <= z + 1e-9)
    f = (z - zs[i]) / (zs[i + 1] - zs[i])
    rx, ry, cy, e = mw.spline([r[1:] for r in TORSO], (i + f) / (len(zs) - 1))
    return rx + grow, ry + grow, cy, e


def wrap(z, open_x, n, grow, rise=lambda u: 0.0):
    """One ring from the opening's left edge, round the back, to its right edge."""
    rx, ry, cy, e = torso_at(z, grow)

    def at(a):
        s, c = math.sin(a), math.cos(a)
        return rx * math.copysign(abs(s) ** (2 / e), s), cy - ry * math.copysign(abs(c) ** (2 / e), c)
    lo, hi = 0.0, math.pi / 2
    for _ in range(30):
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if at(mid)[0] < open_x else (lo, mid)
    a0 = lo if open_x > 1e-5 else 0.0
    out = []
    for i in range(n + 1):
        u = i / n
        a = a0 + (2 * math.pi - 2 * a0) * u
        x, y = at(a)
        out.append((x, y, z + rise(u)))
    return out


def lerp_table(tab, z):
    for (z0, a), (z1, b) in zip(tab, tab[1:]):
        if z <= z1:
            return a + (b - a) * max(0.0, (z - z0) / (z1 - z0))
    return tab[-1][1]


def shirt(part):
    z0, z1 = .774, 1.2185
    rows, vs = [], []
    slit = [(.774, .0165), (.853, 0), (1.133, 0), (1.200, .0085), (1.22, .0095)]
    zs = sorted(set([z0 + (z1 - z0) * i / 44 for i in range(45)] + [.853, 1.133]))
    for z in zs:
        dip = 0.010 * (1 - mw.smooth((z - z0) / .10))
        rows.append(wrap(z, lerp_table(slit, z), 72, 0.0, lambda u: -dip * math.cos(2 * math.pi * u) ** 2 * (1 if u < .25 or u > .75 else .4)))
        vs.append((z - z0) / (z1 - z0))
    part.grid(rows, closed=False, vs=vs)


def vest(part):
    z0, z1 = .827, 1.2185
    rows, vs = [], []
    gap = [(.827, .0405), (.90, .034), (1.00, .0275), (1.122, .0265), (1.17, .036), (1.2185, .0478)]
    for i in range(41):
        z = z0 + (z1 - z0) * i / 40
        rows.append(wrap(z, lerp_table(gap, z), 72, 0.0075 + .002 * (i / 40) ** 4, lambda u: -0.004 * math.cos(2 * math.pi * u) ** 2 * (1 - i / 40)))
        vs.append(i / 40)
    part.grid(rows, closed=False, vs=vs)


def collar(part):
    rows = []
    for j in range(7):
        t = j / 6
        ring = []
        for i in range(49):
            u = i / 48
            a0 = mw.math.radians(12 + 8 * t)
            a = a0 + (2 * math.pi - 2 * a0) * u
            front = math.cos(a)
            rx, ry = .0485 - .001 * t, .0470 - .001 * t
            z = (1.2135 - .016 * max(front, 0) ** 2) + (.036 - .003 * front) * t
            ring.append((rx * math.sin(a), .0145 - ry * front, z))
        rows.append(ring)
    part.grid(rows, closed=False, uv_fn=lambda p: (0.4, 0.93))


TALL = 1.459                        # from the soles to the top of the skull, without boot soles and hair
SHOULDER = Vector((.092, .014, 1.160))
ELBOW = SHOULDER + Vector((.0645, 0, -.259)).normalized() * anatomy.CHILD["upper_arm"] * TALL
WRIST = ELBOW + Vector((.048, -.014, -.170)).normalized() * anatomy.CHILD["forearm"] * TALL


ROLLED = .038               # the sleeves are rolled up to this far above the elbow, so that it bends free of the cuff


def arm_pts(a, b, n, bow=0.0):
    return [a.lerp(b, i / n) + Vector((bow * math.sin(math.pi * i / n), 0, 0)) for i in range(n + 1)]


def sleeve(part, cuff):
    prof = [(.018, .020), (.0325, .038), (.0355, .042), (.0360, .042), (.0365, .041), (.039, .042), (.042, .045)]
    d = (ELBOW - SHOULDER).normalized()
    pts = arm_pts(SHOULDER, ELBOW + Vector((-.003, 0, .012)) - d * ROLLED, 24, .010)

    def crease(u, t):
        return 1 + 0.030 * math.sin(2 * math.pi * (u * 2 + t * 1.3)) * mw.smooth(t * 2) + 0.045 * math.sin(t * 24 + u * 9) * mw.smooth((t - .62) * 3)
    mw.tube(part, pts, [mw.spline(prof, i / 24) for i in range(25)], 28, mod=crease)
    # rolled cuff: a thick band folded over, wider at its lower lip
    c = ELBOW + Vector((0, 0, .004)) - d * ROLLED
    prof = [(.036, -.020), (.0445, -.026), (.0490, -.022), (.0505, -.006), (.0500, .010), (.0480, .020), (.0410, .023), (.0330, .018), (.0320, .004)]
    pts = [c + d * p[1] for p in prof]
    side = Vector((d.z, 0, -d.x)).normalized() * -1
    rows = []
    for (r, _), p in zip(prof, pts):
        ring = []
        for i in range(28):
            a = 2 * math.pi * i / 28
            k = 1 + 0.035 * math.sin(3 * a + 1) + 0.02 * math.sin(5 * a)
            lift = d * (0.005 * math.sin(2 * a + .6))
            ring.append(p + lift + Vector((0, -1, 0)) * math.cos(a) * r * k * 1.02 + side * math.sin(a) * r * k)
        rows.append(ring)
    cuff.grid(rows, flip=True, uv_fn=lambda q: (0.62, 0.02))


def forearm(part):
    a, b = ELBOW + Vector((-.004, 0, .02)), WRIST
    prof = [(.0275, .0290), (.0305, .0315), (.0280, .0290), (.0225, .0240), (.0180, .0200), (.0160, .0190)]      # full where the bellies lie, tendons at the wrist
    up = (SHOULDER - ELBOW).normalized()
    into = [a + up * ROLLED * i / 4 for i in (4, 3, 2, 1)]              # the end of the upper arm, up to inside the cuff
    rows = [i for i in range(29) if not i % 2 or i < 9]                 # closer together where the elbow bends
    line = arm_pts(a, b + (b - a) * .04, 28, .002)
    mw.tube(part, into + [line[i] for i in rows], [prof[0]] * 4 + [mw.spline(prof, i / 28) for i in rows], 20, cap=False)


def bandage(part):
    a, b = ELBOW + Vector((-.004, 0, .02)), WRIST
    prof = [(.0275, .0288), (.0238, .0252), (.0208, .0227), (.0186, .0209)]
    pts = [a.lerp(b, .47 + .50 * i / 20) + Vector((.002 * math.sin(math.pi * (.47 + .5 * i / 20)), 0, 0)) for i in range(21)]
    r = [tuple(c + (.0020 if i % 3 else .0014) for c in mw.spline(prof, i / 20)) for i in range(21)]
    mw.tube(part, pts, r, 24)


def hand_mesh(keep=.30, grip=1.0):
    """Relaxed hand: palm and curled fingers fused with a voxel remesh, then smoothed. grip above 1 closes the fingers."""
    p = mw.Part()
    d = (WRIST - ELBOW).normalized()
    d = (d + Vector((-.22, 0, 0))).normalized()
    inn = Vector((-1, 0, 0)); inn = (inn - d * inn.dot(d)).normalized()   # palm side, facing the thigh
    fr = inn.cross(d).normalized()
    if fr.y > 0:
        fr = -fr

    def w(along, front, inward):
        return WRIST + d * along + fr * front + inn * inward
    rings = [(-.016, .0182, .0152, 0), (.002, .0182, .0140, 0), (.022, .0225, .0130, .001), (.040, .0245, .0125, .002), (.056, .0235, .0105, .004), (.062, .020, .007, .005)]
    rows = [[w(a, math.cos(t) * rf, math.sin(t) * ri + o) for t in (2 * math.pi * i / 18 for i in range(18))] for a, rf, ri, o in rings]
    p.grid(rows, cap0=True, cap1=True)

    def digit(base, dirs, lens, r):
        pts, q = [Vector(base)], Vector(base)
        for v, l in zip(dirs, lens):
            for _ in range(3):
                q = q + v * (l / 3)
                pts.append(q.copy())
        n = len(pts)
        ring = []
        for j, c in enumerate(pts):
            t = (pts[min(j + 1, n - 1)] - pts[max(j - 1, 0)]).normalized()
            s = t.cross(fr if abs(t.dot(fr)) < .9 else inn).normalized()
            o = s.cross(t)
            k = r * (1.0 - .22 * j / (n - 1)) * (0.55 if j == n - 1 else 1)
            ring.append([c + (s * math.cos(a) + o * math.sin(a)) * k for a in (2 * math.pi * i / 12 for i in range(12))])
        p.grid(ring, cap0=True, cap1=True)
    for i, (off, l) in enumerate(((.0170, .92), (.0058, 1.0), (-.0054, .95), (-.0160, .78))):
        curl = (.30 + .16 * i) if grip == 1 else grip * (.36 + .04 * i)
        dirs = [(d * math.cos(c) + inn * math.sin(c) + fr * (.10 - .06 * i)).normalized() for c in (curl * .6, curl * 1.7, curl * 2.7)]
        digit(w(.052, off, .003), dirs, (.030 * l, .020 * l, .016 * l), .0073 - .0004 * i)
    digit(w(.012, .014, .006), [(d * .62 + fr * .62 + inn * .40).normalized(), (d * .92 + fr * .22 + inn * .36).normalized(), (d * .98 + inn * .30).normalized()],
          (.026, .018, .015), .0084)
    ob = p.build("hand_src", bpy.data.materials.new("tmp"), outline=0)
    m = ob.modifiers.new("r", "REMESH"); m.mode, m.voxel_size = "VOXEL", .0016
    m = ob.modifiers.new("s", "SMOOTH"); m.factor, m.iterations = .5, 5
    m = ob.modifiers.new("d", "DECIMATE"); m.ratio = keep
    mw.apply_modifiers(ob)
    out = mw.Part()
    out.v = [tuple(v.co) for v in ob.data.vertices]
    out.f = [tuple(f.vertices) for f in ob.data.polygons]
    out.uv = [[(.02, .98)] * len(f) for f in out.f]
    bpy.data.objects.remove(ob)
    return out.mirror()


def leg(part):
    prof = [  # centre x, y, z, rx, ry
        (.0540, .014, .872, .0540, .062), (.0590, .014, .800, .0600, .066), (.0620, .014, .735, .0635, .071), (.0680, .014, .660, .0605, .070), (.0730, .012, .560, .0560, .066),
        (.0785, .010, .450, .0500, .059), (.0835, .010, .370, .0490, .056), (.0910, .012, .280, .0500, .057), (.0985, .014, .198, .0530, .060)]
    pts, rs = [], []
    steps = [i / 80 for i in range(81) if not i % 2 or 42 < i < 58]           # closer together where the knee bends
    for t in steps:
        x, y, z, rx, ry = mw.spline(prof, t)
        pts.append((x, y, z)); rs.append((rx, ry))

    def crease(u, row):
        t, front = steps[round(row * (len(steps) - 1))], max(0, math.cos(2 * math.pi * u))
        press = .035 * front ** 14 + .025 * max(0, -math.cos(2 * math.pi * u)) ** 14
        return 1 + press + .022 * math.sin(4 * math.pi * u + t * 40) * math.exp(-((t - .57) / .09) ** 2)
    mw.tube(part, pts, rs, 36, vs=[1 - t for t in steps], cap=False, mod=crease)


def sock(part):
    mw.tube(part, [(.0960, .014, .26), (.0985, .014, .20), (.1000, .014, .13)], [(.030, .032), (.028, .030), (.029, .031)], 20, cap=False)


FOOT_X, TOE_OUT = .1010, math.radians(13)


def foot(p):
    """Foot space (toe toward -Y) to world, turned outward."""
    v = Matrix.Rotation(TOE_OUT, 3, "Z") @ Vector(p)
    return Vector((v.x + FOOT_X, v.y + .012, v.z))


def boot(part, tongue):
    # lower point, upper point (y, z) of each cross-section, half width
    prof = [((.040, .162), (-.036, .168), .0350), ((.040, .140), (-.036, .148), .0340), ((.039, .112), (-.038, .124), .0335), ((.043, .078), (-.044, .108), .0350),
            ((.053, .024), (-.056, .094), .0365), ((.034, .012), (-.076, .080), .0390), ((-.010, .012), (-.098, .073), .0435),
            ((-.060, .012), (-.122, .070), .0465), ((-.115, .012), (-.146, .064), .0450), ((-.150, .014), (-.163, .049), .0350), ((-.166, .022), (-.168, .036), .0150)]
    rows = []
    for j in range(45):
        q = mw.spline([(a[0], a[1], b[0], b[1], w) for a, b, w in prof], j / 44)
        low, up, w = Vector((0, q[0], q[1])), Vector((0, q[2], q[3])), q[4]
        mid, half = (low + up) / 2, (up - low) / 2
        ring = []
        for i in range(28):
            a = 2 * math.pi * i / 28
            s, c = math.sin(a), math.cos(a)
            e = 2 / 2.5
            pnt = mid + half * math.copysign(abs(c) ** e, c) + Vector((w * math.copysign(abs(s) ** e, s), 0, 0))
            pnt.z = max(pnt.z, .020)
            ring.append(foot(pnt))
        rows.append(ring)
    part.grid(rows, cap1=True)
    rows = []
    for j in range(9):   # tongue: rises out of the shaft and rounds off at the top
        t = j / 8
        w = .019 * math.sqrt(max(0.02, 1 - max(0, (t - .55) / .45) ** 2))
        rows.append([foot((w * k, -.0335 + .010 * k * k - .003 * t, .140 + .044 * t)) for k in (-1, -.6, -.2, .2, .6, 1)])
    tongue.grid(rows, closed=False)


def sole(part):
    out = []
    for i in range(48):
        a = 2 * math.pi * i / 48
        s, c = math.sin(a), math.cos(a)
        y = -.058 - .117 * c if c > 0 else -.058 - .114 * c
        w = .0435 + .0085 * max(c, 0) ** .5 - .004 * max(-c, 0)
        out.append((w * math.copysign(abs(s) ** .72, s), y))

    def slab(sel, z0, z1):
        for k, g in ((0, 1.0),):
            rows = [[foot((x * g2, max(min(y, sel[1]), sel[0]), z)) for x, y in out] for z, g2 in ((z0, .97), (z0 + .002, 1.0), (z1 - .001, 1.0), (z1, .98))]
            part.grid(rows, cap0=True, cap1=True)
    slab((-1, 1), .013, .026)
    slab((-1, -.045), 0, .014)
    slab((.005, 1), 0, .014)


def laces(part, boots):
    bvh = BVHTree.FromPolygons(boots.v, boots.f)

    def on(x, z, lift=.0018):
        o = foot((x, -.30, z))
        d = Matrix.Rotation(TOE_OUT, 3, "Z") @ Vector((0, 1, -.35)).normalized()
        o = o + Vector((0, 0, .09))
        hit = bvh.ray_cast(o, d)
        return (hit[0] - hit[1] * lift * math.copysign(1, hit[1].dot(d))) if hit[0] else foot((x, -.05, z))

    def cord(pts, r=.0017, n=14):
        dense = [Vector(mw.spline([tuple(p) for p in pts], i / n)) for i in range(n + 1)]
        mw.tube(part, dense, [(r, r)] * (n + 1), 6, front=(0, -.6, .8))
    zs = [.082, .094, .106, .119, .133]
    for z0, z1 in zip(zs, zs[1:]):
        w0, w1 = .017 - (z0 - .08) * .06, .017 - (z1 - .08) * .06
        for m in (-1, 1):
            cord([on(m * w0, z0), on(0, (z0 + z1) / 2, .0028), on(-m * w1, z1)], n=8)
    k = on(0, .142, .004)
    for m in (-1, 1):
        def q(x, y, z):
            return k + Matrix.Rotation(TOE_OUT, 3, "Z") @ Vector((m * x, y, z))
        cord([q(0, 0, 0), q(.014, -.008, .006), q(.027, -.010, -.004), q(.027, -.010, -.020), q(.013, -.007, -.013), q(0, -.002, 0)], .0019, 20)
        cord([q(0, 0, 0), q(.007, -.007, -.010), q(.013, -.009, -.030)], .0017, 10)


def bake_fringe(parts, path, size=512):
    """Writes the fringe's shadow into the face mask, as the drawn shadow under the hair. Same light for every scene."""
    bv = BVHTree.FromPolygons(parts["bangs"].v + parts["cap"].v,
                              parts["bangs"].f + [tuple(i + len(parts["bangs"].v) for i in f) for f in parts["cap"].f])
    fc = BVHTree.FromPolygons(parts["head"].v, parts["head"].f)
    to_light = Vector((-.12, -.96, .24)).normalized()
    im = bpy.data.images.new("fringe", size, size)
    im.colorspace_settings.name = "Non-Color"   # before the pixels: changing it later clears them
    px = [0.5, 0.0, 0.0, 1.0] * (size * size)
    for j in range(size):
        z = (1454 - ((1 - (j + .5) / size) * 2048 / 2.724 + 365) / 4) * .001064
        if z < 1.27:
            continue
        for i in range(size):
            x = ((i + .5) / size - .5) * .2
            if abs(x) > .078 or ((abs(x) - .042) / .020) ** 2 + ((z - 1.346) / .018) ** 2 < 1:   # eyes stay clear
                continue
            hit = fc.ray_cast(Vector((x, -.3, z)), Vector((0, 1, 0)))
            if hit[0] and hit[0].y < -.01 and bv.ray_cast(hit[0] + to_light * .0015, to_light, .10)[0]:
                px[(j * size + i) * 4] = 0.0
    # smooth the stair-steps, then let the material threshold it again
    r = px[0::4]
    for _ in range(3):
        r = [(r[k - 1] + 2 * r[k] + r[(k + 1) % len(r)]) / 4 for k in range(len(r))]
        r = [(r[k - size] + 2 * r[k] + r[(k + size) % len(r)]) / 4 for k in range(len(r))]
    px[0::4] = r
    im.pixels.foreach_set(px)
    im.filepath_raw, im.file_format = path, "PNG"
    im.save()
    bpy.data.images.remove(im)


# ---------------------------------------------------------------- assembly
SKIN_LINE = (112, 62, 52)      # each outline is a dark version of its own material, not black
LINES = {"face": SKIN_LINE, "neck": SKIN_LINE, "arm": SKIN_LINE, "hair": (78, 70, 90), "shirt": (98, 80, 72), "sleeve": (98, 80, 72),
         "vest": (54, 40, 40), "leg": (46, 40, 46), "band": (98, 94, 112), "boot": (46, 30, 28), "sole": (36, 28, 28), "lace": (46, 30, 28)}


# Share of triangles each piece keeps in the game. The small hidden pieces go lowest; the silhouette of the hair stays.
GAME = {"Head": .85, "Neck": .40, "Ears": .35, "EarsInner": .40, "HairFront": .90, "HairBack": .50, "HairCap": .30, "Shirt": .30, "Collar": .35,
        "Vest": .30, "Sleeves": .40, "Cuffs": .40, "Forearms": 1.0, "Bandage": 1.0, "Trousers": .55, "Socks": .40, "Boots": .30, "Tongues": .30,
        "Soles": .35, "Laces": .22, "Hands": .45}


def build(game=False):
    """game=True thins every piece by GAME; the shading normals still come from the full mesh."""
    P = mw.Part
    keep = GAME if game else dict.fromkeys(GAME, 1.0)
    parts = {k: P() for k in ("head", "neck", "ear", "ear_in", "bangs", "back", "cap", "shirt", "vest", "collar", "sleeve", "cuff",
                              "arm", "band", "leg", "sock", "boot", "tongue", "sole", "lace")}
    head(parts["head"]); neck(parts["neck"]); ear(parts["ear"], parts["ear_in"])
    hair(parts["bangs"], parts["back"]); cap(parts["cap"])
    bake_fringe(parts, os.path.join(mw.TEX, "T_Eren_Face_M.png"))
    skin_c, skin_s = (252, 223, 206), (204, 159, 142)
    M = {
        "face": mw.toon("M_Eren_Skin", skin_c, skin_s, "T_Eren_Face_D.png", "T_Eren_Face_M.png", threshold=.21, soft=.03, glow=(255, 206, 186), soften=.42),
        "hand": mw.toon("M_Eren_SkinHand", skin_c, skin_s, threshold=.30, soft=.03, glow=(255, 206, 186)),
        "neck": mw.toon("M_Eren_SkinNeck", skin_c, skin_s, mask="T_Eren_Neck_M.png", threshold=.30, soft=.03, glow=(255, 206, 186)),
        "arm": mw.toon("M_Eren_SkinArm", skin_c, skin_s, mask="T_Eren_Arm_M.png", threshold=.30, soft=.03, glow=(255, 206, 186)),
        "ear_in": mw.toon("M_Eren_SkinInner", (214, 168, 150), (190, 140, 124)),
        "hair": mw.toon("M_Eren_Hair", (220, 216, 223), (156, 149, 158), "T_Eren_Hair_D.png", "T_Eren_Hair_M.png", band="T_Eren_HairBand_M.png", threshold=.20, deep=(134, 125, 139), falloff=(238, 237, 244)),
        "shirt": mw.toon("M_Eren_Shirt", (241, 232, 219), (186, 175, 167), "T_Eren_Shirt_D.png", "T_Eren_Shirt_M.png", deep=(164, 152, 149), falloff=(232, 226, 232)),
        "sleeve": mw.toon("M_Eren_Sleeve", (241, 232, 219), (186, 175, 167), "T_Eren_Sleeve_D.png", "T_Eren_Sleeve_M.png", deep=(164, 152, 149), falloff=(232, 226, 232)),
        "vest": mw.toon("M_Eren_Vest", (143, 125, 117), (103, 88, 83), "T_Eren_Vest_D.png", "T_Eren_Vest_M.png", deep=(78, 64, 63), falloff=(232, 226, 232)),
        "leg": mw.toon("M_Eren_Trousers", (138, 131, 129), (98, 92, 92), "T_Eren_Leg_D.png", "T_Eren_Leg_M.png", deep=(74, 68, 73), falloff=(232, 226, 232)),
        "band": mw.toon("M_Eren_Bandage", (248, 248, 250), (196, 196, 206), "T_Eren_Bandage_D.png", "T_Eren_Bandage_M.png"),
        "sock": mw.toon("M_Eren_Sock", (170, 168, 168), (124, 120, 125), mask="T_Eren_Sock_M.png"),
        "boot": mw.toon("M_Eren_Boot", (122, 95, 83), (82, 65, 58)),
        "sole": mw.toon("M_Eren_Sole", (86, 75, 69), (58, 50, 47)),
        "lace": mw.toon("M_Eren_Lace", (98, 74, 64), (66, 50, 45)),
    }
    shirt(parts["shirt"]); vest(parts["vest"]); collar(parts["collar"])
    sleeve(parts["sleeve"], parts["cuff"]); forearm(parts["arm"]); bandage(parts["band"])
    leg(parts["leg"]); sock(parts["sock"]); boot(parts["boot"], parts["tongue"]); sole(parts["sole"]); laces(parts["lace"], parts["boot"])
    for k in ("sleeve", "cuff", "arm", "leg", "sock", "boot", "tongue", "sole", "lace"):
        parts[k].mirror()
    hand = hand_mesh()
    spec = [
        ("Head", "head", "face", dict(normals=face_normal, outline=.0012)), ("Neck", "neck", "neck", dict(outline=.0012)),
        ("Ears", "ear", "face", dict(outline=.0010)), ("EarsInner", "ear_in", "ear_in", dict(outline=0)),
        ("HairFront", "bangs", "hair", dict(normals=hair_normal, outline=.0010)),
        ("HairBack", "back", "hair", dict(normals=hair_normal, outline=.0010)),
        ("HairCap", "cap", "hair", dict(normals=hair_normal, outline=0)),
        ("Shirt", "shirt", "shirt", dict(thickness=.003, outline=.0014)), ("Collar", "collar", "shirt", dict(thickness=.0035, outline=.0012)),
        ("Vest", "vest", "vest", dict(thickness=.003)), ("Sleeves", "sleeve", "sleeve", {}), ("Cuffs", "cuff", "sleeve", {}),
        ("Forearms", "arm", "arm", dict(outline=.0017)), ("Bandage", "band", "band", dict(outline=.0016)),
        ("Trousers", "leg", "leg", dict(thickness=.003, firm=lambda p: abs(p.z - .43) < .07)), ("Socks", "sock", "sock", {}),
        ("Boots", "boot", "boot", dict(thickness=.003)), ("Tongues", "tongue", "boot", dict(thickness=.002, outline=.0014)),
        ("Soles", "sole", "sole", {}), ("Laces", "lace", "lace", dict(outline=.0007))]
    obs = [parts[p].build("SM_Eren_" + n, M[m], line=LINES.get(m), keep=keep[n], **kw) for n, p, m, kw in spec]
    obs.append(hand.build("SM_Eren_Hands", M["hand"], outline=.0015, line=LINES["face"], keep=keep["Hands"]))
    root = bpy.data.objects.new("Eren", None)
    bpy.context.scene.collection.objects.link(root)
    for o in obs:
        o.parent = root
    return root, obs


def sun(direction, strength=math.pi, angle=0.0, color=(1, 1, 1)):
    l = bpy.data.lights.new("Key", "SUN")
    l.energy, l.angle, l.color = strength, math.radians(angle), color
    l.shadow_filter_radius, l.shadow_maximum_resolution = 0.0, 0.0003
    o = bpy.data.objects.new("Key", l)
    bpy.context.scene.collection.objects.link(o)
    o.rotation_euler = (-Vector(direction)).to_track_quat("-Z", "Y").to_euler()
    return o


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--tex", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--views", default="front,head")
    ap.add_argument("--blend")
    ap.add_argument("--game", action="store_true", help="the thinned meshes the game uses")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    os.makedirs(a.out, exist_ok=True)
    mw.TEX = os.path.abspath(a.tex)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    root, obs = build(a.game)
    print("TRIS", sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons))
    mw.scene((1000, 1500))
    sun((-.38, -.95, .80))
    V = {"front": ((0, -4, .765), (0, 0, .765), 1.60, (1000, 1500)), "back": ((0, 4, .765), (0, 0, .765), 1.60, (1000, 1500)),
         "side": ((-4, 0, .765), (0, 0, .765), 1.60, (1000, 1500)), "q": ((-2.6, -3, .9), (0, 0, .765), 1.60, (1000, 1500)),
         "head": ((0, -4, 1.375), (0, 0, 1.375), .47, (1440, 1760)), "headq": ((-1.0, -1.35, 1.40), (.0, 0, 1.36), .44, (1500, 1200)),
         "heads": ((-4, 0, 1.38), (0, 0, 1.38), .42, (1200, 1200)), "headb": ((.8, 1.6, 1.5), (0, 0, 1.37), .44, (1200, 1200)),
         "foot": ((-.6, -2, .7), (0, 0, .09), .42, (1400, 900)), "hand": ((-.7, -2, .9), (0, 0, .90), .60, (1400, 1000))}
    if a.blend:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.blend))
    for v in a.views.split(","):
        loc, tgt, scale, res = V[v]
        bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = res
        mw.camera(loc, tgt, ortho=scale)
        mw.shoot(os.path.join(a.out, f"eren_{v}.png"))
