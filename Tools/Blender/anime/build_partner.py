"""Builds the player's character: two bodies, two faces and four hair styles on one skeleton, an adult of 1.72 m.

  blender --background --factory-startup --python Tools/Blender/anime/build_partner.py -- --tex <dir> --out <dir>

Every object is one colour slot of one option (PC_Hair_02_Hair), because the game tints whole renderers.
The head is modelled in Eren's head space with the shared helpers, then moved and lengthened to adult proportions.
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anatomy  # noqa: E402
import build_eren as be  # noqa: E402
import mw_anime as mw  # noqa: E402
from muscles import Muscles  # noqa: E402
from paint_partner import FIXED, SKIN  # noqa: E402
from upper_body import UpperBody  # noqa: E402

UP = 0.215              # from Eren's head height to the partner's
NOSE_Z, LONG = 1.309, 1.13   # an adult's lower face is longer, so everything below the nose is stretched

# bodies A and B belong to the player's character, V is the heavier villager
GIRTH = {"A": 1.0, "B": 1.13, "V": 1.24}
SHOULDER = {"A": Vector((.146, .016, 1.366)), "B": Vector((.160, .016, 1.366)), "V": Vector((.174, .016, 1.366))}
HEIGHT = 1.717                                      # as built, hair included
ELBOW = {k: s + Vector((.058, .006, -.265)).normalized() * anatomy.UPPER_ARM * HEIGHT for k, s in SHOULDER.items()}
WRIST = {k: e + Vector((.044, -.026, -.244)).normalized() * anatomy.FOREARM * HEIGHT for k, e in ELBOW.items()}
SLEEVE, LEG, RIGID, FOOT, HAND, CLOTH, LAID = 1, 2, 3, 4, 5, 6, 7      # zones for the rig


def swatch(table, name):
    u = (list(table).index(name) + .5) / len(table)
    return lambda p: (u, .5)


# ---------------------------------------------------------------- head space
def to_adult(p):
    x, y, z = p
    if z < NOSE_Z:
        z = NOSE_Z - (NOSE_Z - z) * LONG
    return (x * .985, y, z + UP)


def from_adult(p):
    z = p[2] - UP
    if z < NOSE_Z:
        z = NOSE_Z - (NOSE_Z - z) / LONG
    return Vector((p[0] / .985, p[1], z))


def adult(part):
    part.v = [to_adult(p) for p in part.v]
    return part


def raise_up(part, grow=1.0):
    part.v = [(x * grow, (y - .02) * grow + .02, z + UP) for x, y, z in part.v]
    return part


FACES = {
    # w: eye width; top and bottom: lid heights from the inner to the outer corner; iris radii; lift of the outer corner
    "01": dict(w=.0455, x=.0400, z=1.3480, top=(-.0015, .0078, .0112, .0098, .0040), bottom=(-.0030, -.0092, -.0108, -.0078, .0026),
               iris=(.0105, .0140), brow=(.0205, .0262, .0232), brow_h=.0042, mouth=(.0125, .0004), jaw=1.0),
    "02": dict(w=.0450, x=.0405, z=1.3460, top=(-.0010, .0108, .0150, .0122, .0016), bottom=(-.0030, -.0116, -.0136, -.0102, -.0010),
               iris=(.0120, .0168), brow=(.0262, .0290, .0232), brow_h=.0032, mouth=(.0115, -.0016), jaw=1.035),
    "V": dict(w=.0400, x=.0400, z=1.3460, top=(-.0010, .0070, .0096, .0072, -.0014), bottom=(-.0030, -.0082, -.0092, -.0070, -.0020),
              iris=(.0088, .0112), brow=(.0215, .0238, .0180), brow_h=.0062, mouth=(.0135, .0006), jaw=1.07),
}


def curve(vals, s):
    return mw.spline([(v,) for v in vals], s)[0]


def face(key):
    """Skin, eyes, brows and the fixed colours (whites, lashes, mouth) of one face."""
    F = FACES[key]
    skin, eye, brow, fixed = mw.Part(), mw.Part(), mw.Part(), mw.Part()
    be.head(skin)
    skin.v = [(x * (1 + (F["jaw"] - 1) * mw.smooth((1.32 - z) / .04)), y, z) for x, y, z in skin.v]
    skin.uv = [[(swatch(SKIN, "skin")(None))] * len(f) for f in skin.f]
    bvh = BVHTree.FromPolygons(skin.v, skin.f)

    def on(x, z, lift):
        hit = bvh.ray_cast(Vector((x, -.3, z)), Vector((0, 1, 0)))
        return tuple(hit[0] + Vector((hit[1].x * .4, -1, 0)).normalized() * lift) if hit[0] else (x, 0, z)

    def ribbon(part, xs, top, bottom, lift, uv, m=4):
        """Strip on the face between two height curves, one row per step from the bottom to the top."""
        rows = [[on(x, b + (t - b) * j / m, lift) for x, t, b in zip(xs, top, bottom)] for j in range(m + 1)]
        base = len(part.f)
        part.grid(rows, closed=False, uv_fn=uv)
        return base
    w, cx, cz = F["w"], F["x"], F["z"]
    n = 18
    S = [i / n for i in range(n + 1)]
    X = [cx + (s - .5) * w for s in S]
    top, bottom = [cz + curve(F["top"], s) for s in S], [cz + curve(F["bottom"], s) for s in S]
    ribbon(fixed, X, top, bottom, .0003, swatch(FIXED, "white"), 6)
    ribbon(fixed, X, top, [max(b, t - .0042) for t, b in zip(top, bottom)], .0005, swatch(FIXED, "eyeshade"), 2)    # shadow of the lid
    # iris: a disc cut off by the lids
    rx, rz = F["iris"]
    ix, iz = cx - .0012, cz + .0006

    def lid(x, vals):
        return cz + curve(vals, (x - cx) / w + .5)
    xs = [ix + rx * math.sin(math.pi * (i / 16 - .5)) for i in range(17)]
    arc = [rz * math.sqrt(max(0, 1 - ((x - ix) / rx) ** 2)) for x in xs]
    ribbon(eye, xs, [min(iz + a, lid(x, F["top"])) for x, a in zip(xs, arc)], [max(iz - a, lid(x, F["bottom"])) for x, a in zip(xs, arc)], .0008,
           lambda p: ((abs(p[0]) - ix) / rx * .5 + .5, (p[2] - iz) / rz * .5 + .5), 8)
    for dx, dz, r in ((-.0036, .0052, .0029), (.0040, -.0060, .0015)):        # glints
        gx = [ix + dx + r * math.sin(math.pi * (i / 8 - .5)) for i in range(9)]
        ga = [r * 1.25 * math.sqrt(max(0, 1 - ((x - ix - dx) / r) ** 2)) for x in gx]
        ribbon(fixed, gx, [iz + dz + a for a in ga], [iz + dz - a for a in ga], .0012, swatch(FIXED, "glint"), 2)
    # upper lash, heavier outward, with a short wing
    L = [i / 20 * 1.14 - .02 for i in range(21)]
    lx = [cx + (s - .5) * w for s in L]
    base = [cz + (curve(F["top"], s) if s <= 1 else F["top"][-1] + (s - 1) * .010) for s in L]
    heavy = [(.0010 + .0036 * mw.smooth(s * 1.15)) * (1 - mw.smooth((s - .98) / .14)) + .0001 for s in L]
    ribbon(fixed, lx, [b + h * .75 for b, h in zip(base, heavy)], [b - h * .55 for b, h in zip(base, heavy)], .0010, swatch(FIXED, "lash"), 2)
    lo = [i / 10 * .50 + .46 for i in range(11)]           # lower lash, outer half only
    lb = [cz + curve(F["bottom"], s) for s in lo]
    ribbon(fixed, [cx + (s - .5) * w for s in lo], [b + .0004 for b in lb], [b - .0009 * math.sin(math.pi * i / 10) for i, b in enumerate(lb)], .0009, swatch(FIXED, "lash"), 1)
    cr = [i / 12 * .74 + .16 for i in range(13)]           # crease of the lid
    cb = [cz + curve(F["top"], s) + .0052 for s in cr]
    ribbon(skin, [cx + (s - .5) * w for s in cr], [b + .0006 * math.sin(math.pi * i / 12) for i, b in enumerate(cb)], [b - .0004 for b in cb], .0004, swatch(SKIN, "nose"), 1)
    bs = [i / 14 for i in range(15)]
    bz = [cz + curve((F["brow"][0], F["brow"][1], F["brow"][2]), s) for s in bs]
    bh = [F["brow_h"] * (.55 + .45 * mw.smooth(s * 4)) * (1 - mw.smooth((s - .45) / .55)) + .0003 for s in bs]
    ribbon(brow, [cx - .023 + .050 * s for s in bs], [z + h / 2 for z, h in zip(bz, bh)], [z - h / 2 for z, h in zip(bz, bh)], .0010, lambda p: (.5, .6), 2)
    for part in (eye, brow, fixed):
        part.mirror()
    crease = mw.Part()                                      # the crease went into the skin part, so mirror just that strip
    k = 12
    crease.v, crease.f, crease.uv = skin.v[-(k + 1) * 2:], [tuple(i - (len(skin.v) - (k + 1) * 2) for i in f) for f in skin.f[-k:]], skin.uv[-k:]
    b0 = len(skin.v)
    skin.v += [(-x, y, z) for x, y, z in crease.v]
    skin.f += [tuple(i + b0 for i in f[::-1]) for f in crease.f]
    skin.uv += [u[::-1] for u in crease.uv]
    half, smile = F["mouth"]
    ms = [i / 12 * 2 - 1 for i in range(13)]
    mz = [1.2795 - smile * s * s * 1.0 for s in ms]
    mh = [.00085 * (1 - .75 * abs(s)) for s in ms]
    ribbon(fixed, [half * s for s in ms], [z + h for z, h in zip(mz, mh)], [z - h * .5 for z, h in zip(mz, mh)], .0006, swatch(FIXED, "lip"), 1)
    ns = [i / 6 for i in range(7)]                          # shade under the tip of the nose
    ribbon(skin, [.0002 + .0050 * s for s in ns], [1.3135 - .0030 * s for s in ns], [1.3095 + .0010 * s for s in ns], .0005, swatch(SKIN, "nose"), 1)
    ear, inner = mw.Part(), mw.Part()
    be.ear(ear, inner)
    for p, name in ((ear, "skin"), (inner, "inner")):
        b0 = len(skin.v)
        skin.v += p.v
        skin.f += [tuple(i + b0 for i in f) for f in p.f]
        skin.uv += [[swatch(SKIN, name)(None)] * len(f) for f in p.f]
    return {"Skin": adult(skin), "Eye": adult(eye), "Hair": adult(brow), "Fixed": adult(fixed)}


# ---------------------------------------------------------------- hair
def lock(part, tip, width, **kw):
    be.lock(part, tip, width, **{**dict(steps=13, thick=.20), **kw})


def both(part, tip, width, **kw):
    for m in (-1, 1):
        o = dict(kw)
        if "root" in o:
            o["root"] = (o["root"][0] * m, *o["root"][1:])
        if "bow" in o:
            o["bow"] *= m
        lock(part, (tip[0] * m, tip[1], tip[2]), width, **o)


def fringe(part, tips):
    """tips: x, z, width. Each lock starts at the parting and lies on the forehead."""
    for i, (x, z, w) in enumerate(tips):
        y = be.C.y - .112 * math.sqrt(max(.05, 1 - (x / .108) ** 2))
        lock(part, (x, y, z), w, root=(x * .16, -.026, .085), layer=1.0 + .02 * (i % 2), bow=-x * .16)


def shell(part, low, tiers, seed_flick=.05):
    """Back of the head: tiers of (tip height, radius, count, lock width, layer, span in degrees)."""
    for j, (z, r, count, w, lay, span) in enumerate(tiers):
        for i in range(count):
            a = math.radians(-span / 2 + span * (i + .5 * (j % 2) * (1 if i < count - 1 else 0)) / (count - 1))
            zz = z + .010 * math.sin(i * 2.4 + j) + .010 * abs(math.sin(a)) ** 2
            lock(part, (r * .92 * math.sin(a), be.C.y + r * math.cos(a), zz), w, layer=lay, leave=.62, flick=seed_flick, power=1.8)


def sides(part, z, w=.052, layer=.97):
    for y in (-.056, -.032, -.006, .018):
        both(part, (.082 + .008 * mw.smooth((y + .06) / .05), y, z + .02 * mw.smooth((-y - .02) / .04)), w, layer=layer, leave=.6, bow=-.005)


def hair_01(p):
    """Short and tousled."""
    fringe(p, ((.006, 1.366, .046), (-.022, 1.360, .046), (.034, 1.362, .044), (-.048, 1.352, .044), (.060, 1.350, .042), (-.070, 1.342, .038), (.078, 1.340, .036)))
    sides(p, 1.340)
    shell(p, 0, ((1.286, .104, 5, .076, .94, 130), (1.332, .134, 6, .090, .97, 170), (1.392, .150, 6, .094, 1.0, 190)), .12)
    for tip, w in (((.126, -.006, 1.408), .076), ((.132, .026, 1.366), .080), ((.116, .016, 1.314), .066), ((.112, .036, 1.456), .070)):
        both(p, tip, w, layer=1.01, leave=.48, flick=.14)
    for tip, w in (((.098, .010, 1.468), .056), ((-.102, .022, 1.456), .056), ((.060, .060, 1.500), .056), ((-.052, .056, 1.504), .056), ((.012, -.030, 1.506), .044), ((.010, .096, 1.492), .058)):
        lock(p, tip, w, layer=1.0, leave=.36, flick=.10)


def hair_02(p):
    """Bob that brushes the shoulders, curling in."""
    fringe(p, ((.004, 1.362, .050), (-.026, 1.358, .050), (.036, 1.358, .050), (-.054, 1.350, .046), (.062, 1.350, .046)))
    for y, z, w in ((-.072, 1.262, .046), (-.052, 1.246, .060), (-.022, 1.238, .066), (.010, 1.236, .066)):
        both(p, (.088 - .010 * mw.smooth((-y - .04) / .03), y, z), w, layer=1.0, leave=.45, bow=.010, start=.6, power=3.0)
    shell(p, 0, ((1.236, .100, 7, .074, .98, 170), (1.262, .112, 7, .082, 1.0, 175), (1.330, .124, 6, .084, 1.02, 180)), -.03)


def hair_03(p):
    """Long, gathered low at the back."""
    fringe(p, ((.010, 1.350, .048), (-.040, 1.352, .052), (.046, 1.346, .048), (-.064, 1.336, .044)))
    both(p, (.080, -.062, 1.250), .036, layer=1.0, leave=.45, bow=.008, power=2.2)
    sides(p, 1.336, .056)
    shell(p, 0, ((1.300, .090, 6, .078, .96, 150), (1.345, .112, 7, .086, .99, 185)), 0)
    # the tail, in the head's space so it follows the head
    for dx, w, l in ((0, .058, 0), (.016, .044, .03), (-.016, .044, .05)):
        path = [(dx * .3, .092, 1.330), (dx * .8, .128, 1.300), (dx, .136, 1.230), (dx, .126, 1.150), (dx * .7, .120, 1.075 + l)]
        pts = [mw.spline(path, i / 14) for i in range(15)]
        r = [mw.spline([(.012, .012), (w * .42, w * .34), (w * .52, w * .38), (w * .40, w * .30), (.0004, .0004)], i / 14) for i in range(15)]
        tail(p, pts, r)


def tail(part, pts, r):
    b, f0 = len(part.v), len(part.f)
    mw.tube(part, pts, r, 10, front=(0, 1, 0))
    part.uv2 += [[(0, -2)] * len(f) for f in part.f[f0:]]


def hair_04(p):
    """Short waves with a side parting."""
    for i, (x, z, w) in enumerate(((-.010, 1.372, .046), (-.036, 1.360, .046), (-.058, 1.348, .044), (.020, 1.380, .044), (.050, 1.364, .044), (.074, 1.348, .040))):
        y = be.C.y - .114 * math.sqrt(max(.05, 1 - (x / .108) ** 2))
        lock(p, (x, y, z), w, root=(.026, -.030, .085), layer=1.02 + .02 * (i % 2), bow=.022 * (1 if i % 2 else -1), flick=.12, power=2.4)
    for j, z in enumerate((1.326, 1.352)):
        for y in (-.052, -.022, .010):
            both(p, (.090 + .006 * j, y + .012 * j, z), .050, layer=.98 + .03 * j, leave=.5, bow=.014 * (-1) ** j, flick=.12, power=2.4)
    for j, (z, r, count) in enumerate(((1.288, .102, 6), (1.326, .120, 7), (1.372, .130, 7), (1.420, .132, 6))):
        for i in range(count):
            a = math.radians(-85 + 170 * i / (count - 1))
            lock(p, (r * .92 * math.sin(a), be.C.y + r * math.cos(a), z), .066, layer=.96 + .025 * j, leave=.55, bow=.018 * (-1) ** (i + j), flick=.14, power=2.4)


HAIR = {"01": hair_01, "02": hair_02, "03": hair_03, "04": hair_04}


def hair(key):
    p, c = mw.Part(), mw.Part()
    HAIR[key](p)
    be.cap(c)
    b0 = len(p.v)
    p.v += c.v
    p.f += [tuple(i + b0 for i in f) for f in c.f]
    p.uv += [[(.5, .05)] * len(f) for f in c.f]
    for i in range(b0, len(p.v)):
        p.ink[i] = 0.0
    p.uv2 = []
    out = {"Hair": raise_up(p)}
    if key == "03":
        tie = mw.Part()
        mw.tube(tie, [(0, .104, 1.330), (0, .124, 1.312)], [(.019, .018)] * 2, 12, front=(0, 1, 0))
        tie.uv = [[(.5, .9)] * len(f) for f in tie.f]
        out["ClothTrim"] = raise_up(tie)
    return out


# ---------------------------------------------------------------- body
TORSO = [  # z, half width, half depth, centre y, squareness
    (.600, .232, .178, .022, 2.0), (.760, .194, .146, .017, 2.1), (.900, .160, .117, .012, 2.2), (1.000, .131, .097, .010, 2.2), (1.060, .119, .087, .010, 2.2),
    (1.150, .131, .094, .008, 2.3), (1.260, .150, .105, .008, 2.4), (1.330, .159, .100, .012, 2.4), (1.380, .152, .083, .018, 2.2), (1.415, .116, .066, .022, 2.1),
    (1.440, .076, .056, .024, 2.0), (1.456, .060, .053, .024, 2.0)]
TOP, HEM, WAIST = 1.450, .600, 1.050
NU = 44                  # columns of the coat's sheets


def coat(kind, u, z, grow=0.0, closed=False):
    """A point on the coat. u runs from the front opening round the back to the opening again. closed ignores the opening."""
    i = max((j for j in range(len(TORSO) - 1) if TORSO[j][0] <= z), default=0)
    f = (z - TORSO[i][0]) / (TORSO[i + 1][0] - TORSO[i][0])
    rx, ry, cy, e = mw.spline([r[1:] for r in TORSO], (i + f) / (len(TORSO) - 1))
    g = GIRTH[kind]
    neck = mw.smooth((z - 1.39) / .05)                 # both bodies share the neckline
    rx, ry = rx * (g + (1 - g) * neck), ry * (1 + (g - 1) * .7 * (1 - neck))
    low = mw.smooth((WAIST - .02 - z) / (WAIST - HEM))
    a0 = 0 if closed else .42 * low
    a = a0 + (2 * math.pi - 2 * a0) * u
    k = 1 + .030 * low * math.sin(7 * a + 1.2) + .020 * low * math.sin(12 * a)
    s, c = math.sin(a), math.cos(a)
    lift = 0 if closed else .055 * low * max(0, math.cos(a)) ** 2       # the front corners rise a little
    return Vector((((rx + grow) * k) * math.copysign(abs(s) ** (2 / e), s), cy - ((ry + grow) * k) * math.copysign(abs(c) ** (2 / e), c), z + lift))


# Trunk under the coat: height, half width, half depth, centre y, squareness. Shoulders are not in it: they are muscle and bone of their own.
TRUNK = [(.98, .138, .102, .010, 2.2), (1.060, .119, .087, .010, 2.2), (1.150, .130, .094, .008, 2.3), (1.250, .143, .102, .008, 2.3), (1.320, .137, .095, .010, 2.2),
         (1.370, .110, .078, .016, 2.1), (1.410, .080, .061, .021, 2.0), (1.440, .064, .055, .024, 2.0), (1.470, .057, .050, .024, 2.0)]
ARM = [(0, .0350), (.12, .0375), (.28, .0390), (.48, .0372), (.56, .0366), (.66, .0375), (.80, .0360), (1, .0348), (1.1, .0348)]
CELL = .013                                         # size of the coat's squares
_upper, _flesh = {}, {}
LEGS = Vector((.076, .012, .900)), Vector((.093, .006, .500)), Vector((.104, .014, .100))       # hip, knee and ankle


def joints(kind):
    """Shoulder, elbow and wrist of the skeleton that wears this body. A and B share one, between the two."""
    return tuple(t["V"] if kind == "V" else t["A"].lerp(t["B"], .5) for t in (SHOULDER, ELBOW, WRIST))


def flesh(kind):
    """The muscles in the rig that wears this body. A and B share one rig, so they share these too."""
    kind = "V" if kind == "V" else "A"
    if kind not in _flesh:
        _flesh[kind] = Muscles(anatomy.Shoulder(*joints(kind), HEIGHT), LEGS, HEIGHT, girth=GIRTH[kind] if kind == "V" else 1)
    return _flesh[kind]


def upper(kind):
    """The upper half of the coat as a solid, kept because the rig asks it for its weights."""
    if kind not in _upper:
        g = GIRTH[kind]
        cuts = []
        for z, w, d, y, e in TRUNK:
            neck = mw.smooth((z - 1.36) / .08)
            cuts.append((z, w * (g + (1 - g) * neck), d * (1 + (g - 1) * .7 * (1 - neck)), y, e))
        _upper[kind] = UpperBody(cuts, [(t, r * (1 + (g - 1) * .8)) for t, r in ARM], anatomy.Shoulder(*joints(kind), HEIGHT), arm_axis(kind), g, flesh(kind))
    return _upper[kind]


def patch(part, kind, u0, u1, z0, z1, grow, n, m, uv=None):
    rows = [[coat(kind, u0 + (u1 - u0) * i / n, z0 + (z1 - z0) * j / m, grow) for i in range(n + 1)] for j in range(m + 1)]
    b0 = len(part.f)
    part.grid(rows, closed=False, uv_fn=uv)
    if not uv:
        for k, face_ in enumerate(part.f[b0:]):
            part.uv[b0 + k] = [(a, (part.v[i][2] - HEM) / (TOP - HEM)) for (a, _), i in zip(part.uv[b0 + k], face_)]


def lining(part, thick):
    """The inner side of a sheet, so that only the skirt is doubled and not the closed skin above it."""
    n, m = len(part.v), len(part.f)
    normal = [Vector() for _ in part.v]
    for f in part.f:
        a, b, c = (Vector(part.v[i]) for i in f[:3])
        for i in f:
            normal[i] += (b - a).cross(c - a)
    part.v += [tuple(Vector(v) - k.normalized() * thick) for v, k in zip(part.v, normal)]
    part.f += [tuple(i + n for i in f[::-1]) for f in part.f[:m]]
    part.uv += [u[::-1] for u in part.uv[:m]]


def box(part, centre, size, uv, turn=0.0):
    r = Matrix.Rotation(turn, 3, "Z")
    x, y, z = (s / 2 for s in size)
    ring = [(-x, -y), (x, -y), (x, y), (-x, y)]
    rows = [[Vector(centre) + r @ Vector((a * k, b * k, h)) for a, b in ring] for h, k in ((-z, .86), (-z * .8, 1), (z * .8, 1), (z, .86))]
    part.grid(rows, cap0=True, cap1=True, uv_fn=uv)


def arm_axis(kind):
    return SHOULDER[kind], ELBOW[kind], WRIST[kind]


def beard():
    """Short full beard: the lower face lifted off the skin, plus a moustache."""
    skin, out = mw.Part(), mw.Part()
    be.head(skin)
    skin.v = [(x * (1 + (FACES["V"]["jaw"] - 1) * mw.smooth((1.32 - z) / .04)), y, z) for x, y, z in skin.v]
    bvh = BVHTree.FromPolygons(skin.v, skin.f)

    def line(a):        # upper edge: under the lip in front, climbing to the ear
        return 1.2725 + .056 * mw.smooth((abs(a) - .62) / .75)
    rows = []
    for j in range(9):
        row = []
        for i in range(49):
            a = -1.62 + 3.24 * i / 48
            z = line(a) - (line(a) - (1.2525 + .024 * mw.smooth((abs(a) - .45) / .9))) * j / 8
            d = Vector((math.sin(a), -math.cos(a), 0))
            hit = bvh.ray_cast(Vector((0, .02, z)) + d * .3, -d)
            q = hit[0] if hit[0] else Vector((0, .02, z)) + d * .05
            full = math.sin(math.pi * min(1, (j + .4) / 6)) if j < 6 else 1
            row.append(q + d * (.0008 + .0058 * full * (1 - .7 * mw.smooth((abs(a) - .9) / .7))) + Vector((0, 0, -.004 * j / 8)))
        rows.append(row)
    out.grid(rows, closed=False, flip=True, uv_fn=lambda p: (.3 + p[0] * 3, .62 + (1.30 - p[2]) * 2.5))
    for m in (-1, 1):
        pts = [bvh.ray_cast(Vector((m * x, -.3, z)), Vector((0, 1, 0)))[0] + Vector((0, -.0022, 0)) for x, z in ((.0005, 1.2890), (.008, 1.2885), (.016, 1.2840), (.022, 1.2760))]
        dense = [Vector(mw.spline([tuple(p) for p in pts], i / 10)) for i in range(11)]
        mw.tube(out, dense, [mw.spline([(.0030, .0026), (.0040, .0030), (.0032, .0026), (.0004, .0004)], i / 10) for i in range(11)], 8, front=(0, -1, .01))
    out.uv = [[(u % 1, v) for u, v in f] for f in out.uv]
    return adult(out)


def apron(part, kind):
    """Work apron from the chest to the knees, held by the belt."""
    n, rows = 22, []
    for j in range(19):
        z = 1.300 - .630 * j / 18
        half = .070 + .055 * mw.smooth((1.300 - z) / .20)
        row = []
        for i in range(n + 1):
            u = -half + 2 * half * i / n
            t = max(0, WAIST - .03 - z) / (WAIST - .03 - .67)
            row.append(coat(kind, u, z, .0062 + .012 * mw.smooth(t * 5) + .004 * t * math.cos(i * 1.15), closed=True))
        rows.append(row)
    part.grid(rows, closed=False, flip=True, uv_fn=swatch(FIXED, "linen"))


def hands(skin, e, w, size, grip):
    """Both hands on their wrists. grip closes the right one, round a sword at 2.3."""
    d0, d1 = (be.WRIST - be.ELBOW).normalized(), (w - e).normalized()
    rot = d0.rotation_difference(d1).to_matrix()
    for side, curl in ((1, 1.0), (-1, grip)):
        hand = be.hand_mesh(.13, curl)
        half = len(hand.v) // 2
        moved = [w + rot @ (Vector(p) - be.WRIST) * size for p in hand.v[:half]]
        c0 = len(skin.v)
        skin.v += [(p.x * side, p.y, p.z) for p in moved]
        skin.f += [tuple(i + c0 for i in (f if side > 0 else f[::-1])) for f in hand.f[:len(hand.f) // 2]]
        mark(skin, c0, HAND)


def body(kind):
    g = GIRTH[kind]
    worker = kind == "V"
    main, trim, fixed, skin = (mw.Part() for _ in range(4))
    F = lambda n: swatch(FIXED, n)      # noqa: E731
    flat = lambda p: (.5, .9)           # noqa: E731
    # coat: the upper part is one skin with the sleeves, the skirt is a sheet open at the front
    cloth = upper(kind)
    patch(main, kind, 0, 1, HEM, WAIST + .012, 0, NU, 16)
    patch(trim, kind, 0, 1, HEM - .002, HEM + .030, .0040, NU, 2, flat)
    for u0, u1 in ((0, .030), (.970, 1)):
        patch(trim, kind, u0, u1, HEM - .002, WAIST - .02, .0042, 3, 18, flat)
    if not worker:
        patch(trim, kind, .020, .036, WAIST + .02, 1.425, .0036, 2, 16, flat)      # placket, a little to one side
    for z in () if worker else (1.120, 1.200, 1.280, 1.360):
        (q,), _ = cloth.lay([coat(kind, .046, z)], .0045)
        box(fixed, q, (.013, .007, .013), F("brass"))
        mark(fixed, len(fixed.v) - 16, LAID)
    # shoulder seams and a back yoke, so the back is not one flat field
    patch(trim, kind, .22, .78, 1.300, 1.308, .0034, 24, 1, flat)
    # collar
    rows = []
    for j in range(5):
        t = j / 4
        a0 = math.radians(16 + 10 * t)
        rows.append([Vector(((.0600 + .0030 * t) * math.sin(a), .0245 - (.0560 + .0030 * t) * math.cos(a), 1.440 + (.046 - .010 * math.cos(a)) * t * (.45 if worker else 1)))
                     for a in (a0 + (2 * math.pi - 2 * a0) * i / 32 for i in range(33))])
    trim.grid(rows, closed=False, uv_fn=flat)
    # belt, buckle, pouch, scabbard
    patch(fixed, kind, 0, 1, WAIST - .024, WAIST + .024, .0130 if worker else .0070, 48, 2, F("leather"))
    q = coat(kind, 0, WAIST, .016 if worker else .010)
    box(fixed, q, (.046, .010, .050), F("brass"))
    q = coat(kind, .80, WAIST - .050, .030)                    # on the character's right hip
    box(fixed, q, (.075, .045, .080), F("leather"), math.radians(-62))
    box(fixed, q + Vector((-.020, -.010, .016)), (.030, .030, .012), F("brass"), math.radians(-62))
    lining(main, .003)
    b0, v0 = len(main.f), len(main.v)
    v, f = cloth.skin(WAIST - .014, 1.443, CELL)
    main.v += v
    main.f += [tuple(i + v0 for i in q) for q in f]
    main.uv += [[(.5, min(1, max(0, (main.v[i][2] - HEM) / (TOP - HEM)))) for i in q] for q in main.f[b0:]]
    mark(main, v0, CLOTH)
    # what is sewn to the upper part lies on the cloth and moves with it; the seam on the back stops short of the sleeves
    on = [i for i, q in enumerate(trim.v) if WAIST + .015 < q[2] < 1.430]
    for i, q in zip(on, cloth.lay([trim.v[i] for i in on], .0040)[0]):
        trim.v[i], trim.zone[i] = tuple(q), LAID
    far = {i for i in on if abs(trim.v[i][0]) > .096}
    kept = [i for i, q in enumerate(trim.f) if not far & set(q)]
    trim.f, trim.uv = [trim.f[i] for i in kept], [trim.uv[i] for i in kept]
    # cuffs
    s, e, w = arm_axis(kind)
    d = (w - e).normalized()
    ca, cb = w - d * .060, w + d * .006
    mw.tube(trim, [ca.lerp(cb, i / 4) for i in range(5)], [((.0400 + .0060 * i / 4) * (1 + (g - 1) * .8),) * 2 for i in range(5)], 20, cap=False)
    b0 = len(trim.f) - 4 * 20
    trim.uv[b0:] = [[(.5, .9)] * len(f) for f in trim.f[b0:]]
    mark(trim, len(trim.v) - 5 * 20, SLEEVE)
    mirror_from(trim, b0, len(trim.v) - 5 * 20)
    for i in range(len(fixed.v)):
        fixed.zone.setdefault(i, RIGID)
    # trousers and boots
    b0, v0 = len(fixed.f), len(fixed.v)
    legs = [(.066, .012, .930), (.074, .012, .840), (.086, .010, .700), (.092, .006, .520), (.097, .010, .400), (.101, .014, .260)]
    rad = [(.062, .076), (.074, .084), (.069, .078), (.0540, .0610), (.0540, .0600), (.044, .048)]
    k = 1 + (g - 1) * .7
    steps = [i / 54 for i in range(55) if not i % 3 or 27 < i < 39]           # closer together where the knee bends
    mw.tube(fixed, [mw.spline(legs, t) for t in steps], [tuple(c * k for c in mw.spline(rad, t)) for t in steps], 20, cap=False)
    fixed.uv[b0:] = [[F("trousers")(None)] * len(f) for f in fixed.f[b0:]]

    def shaft(z0, z1, r0, r1, name, m=8):
        f0 = len(fixed.f)
        a, b = Vector((.0965, .010, z0)), Vector((.0965 + .008 * (z0 - z1) / .28, .010 - .003 * (z0 - z1) / .28, z1))
        mw.tube(fixed, [a.lerp(b, i / m) for i in range(m + 1)], [tuple((x + (y - x) * i / m) * k for x, y in zip(r0, r1)) for i in range(m + 1)], 20, cap=False)
        fixed.uv[f0:] = [[F(name)(None)] * len(f) for f in fixed.f[f0:]]
    shaft(.440, .150, (.0590, .0650), (.0450, .0505), "boot")
    shaft(.450, .398, (.0635, .0700), (.0615, .0680), "bootcuff", 2)
    mark(fixed, v0, LEG)
    shoe, tongue, sole = mw.Part(), mw.Part(), mw.Part()
    be.boot(shoe, tongue); be.sole(sole)
    for p, name in ((shoe, "boot"), (sole, "sole")):
        c0 = len(fixed.v)
        fixed.v += [((x - be.FOOT_X) * 1.12 * k + .1045, (y - .012) * 1.10 + .014, z * 1.06) for x, y, z in p.v]
        # Eren's shoe is a shell made to be thickened, so its faces point inward until turned
        fixed.f += [tuple(i + c0 for i in (f[::-1] if name == "boot" else f)) for f in p.f]
        fixed.uv += [[F(name)(None)] * len(f) for f in p.f]
        mark(fixed, c0, FOOT)
    mirror_from(fixed, b0, v0)
    if worker:
        apron(fixed, kind)
    v0 = len(fixed.v)
    # scabbard on the left hip, added after mirroring because there is only one
    if not worker:
        a, b = coat(kind, .22, WAIST - .02, .026), coat(kind, .22, WAIST - .02, .026) + Vector((.035, .300, -.560))
        f0 = len(fixed.f)
        mw.tube(fixed, [a.lerp(b, i / 8) for i in range(9)], [(.011, .024)] * 8 + [(.006, .012)], 10, front=(0, -1, -.6))
        fixed.uv[f0:] = [[F("scabbard")(None)] * len(f) for f in fixed.f[f0:]]
        for t0, t1 in ((0, .05), (.90, 1.0)):
            f0 = len(fixed.f)
            mw.tube(fixed, [a.lerp(b, t0), a.lerp(b, t1)], [(.0135, .0265)] * 2, 10, front=(0, -1, -.6))
            fixed.uv[f0:] = [[F("brass")(None)] * len(f) for f in fixed.f[f0:]]
    mark(fixed, v0, RIGID)
    # skin: neck and hands
    be.neck(skin)
    raise_up(skin, 1.10)
    hands(skin, e, w, 1.12 * (1 + (g - 1) * .5), 1.0 if worker else 2.3)
    skin.uv = [[swatch(SKIN, "skin")(None)] * len(f) for f in skin.f]
    return {"Skin": skin}, {"ClothMain": main, "ClothTrim": trim, "Fixed": fixed}


def mark(part, v0, zone):
    for i in range(v0, len(part.v)):
        part.zone[i] = zone


def mirror_from(part, f0, v0):
    """Mirrors what was added after face f0 and vertex v0."""
    n = len(part.v) - v0
    part.zone.update({i + n: z for i, z in part.zone.items() if i >= v0})
    faces, uvs = part.f[f0:], part.uv[f0:]
    part.v += [(-p[0], p[1], p[2]) for p in part.v[v0:]]
    part.f += [tuple(i + n for i in f[::-1]) for f in faces]
    part.uv += [u[::-1] for u in uvs]


def sword():
    """Origin in the grip, blade toward -Y, so it lies along the hand's forward axis in the game."""
    p = mw.Part()
    F = lambda n: swatch(FIXED, n)      # noqa: E731
    rows = []
    for y, w in ((-.105, .024), (-.12, .0225), (-.80, .0165), (-.905, .0105), (-.965, .0004)):
        rows.append([(0, y, w), (.0042, y, 0), (0, y, -w), (-.0042, y, 0)])
    p.grid(rows, cap0=True, cap1=True, flip=True, uv_fn=F("steel"))
    def rod(pts, r, name, n=10):
        f0 = len(p.f)
        mw.tube(p, pts, r, n, front=(0, 0, 1))
        p.uv[f0:] = [[F(name)(None)] * len(f) for f in p.f[f0:]]
    rod([(0, -.095, 0), (0, .085, 0)], [(.0125, .0155)] * 2, "grip")
    rod([(0, .080, 0), (0, .092, 0), (0, .108, 0), (0, .116, 0)], [(.012, .012), (.020, .020), (.019, .019), (.006, .006)], "brass")
    f0 = len(p.f)
    mw.tube(p, [(0, -.086 - .022 * abs(t) ** 2, .095 * t) for t in (-1, -.6, -.2, .2, .6, 1)], [(.007, .009), (.009, .011), (.013, .013), (.013, .013), (.009, .011), (.007, .009)], 8)
    p.uv[f0:] = [[F("brass")(None)] * len(f) for f in p.f[f0:]]
    return p


# ---------------------------------------------------------------- materials and assembly
SHADE = {"Skin": (.81, .71, .69), "Hair": (.70, .68, .74), "Eye": (.80, .80, .86), "ClothMain": (.70, .67, .74), "ClothTrim": (.74, .71, .76), "Fixed": (.72, .69, .75)}
LINE = {"Skin": .46, "Hair": .42, "ClothMain": .42, "ClothTrim": .42, "Fixed": .40}
DEFAULT = {"Skin": (251, 227, 211), "Hair": (85, 55, 38), "Eye": (217, 144, 47), "ClothMain": (72, 96, 74), "ClothTrim": (198, 161, 91), "Fixed": (255, 255, 255)}


def rgb(html):
    return tuple(int(html[i:i + 2], 16) for i in (1, 3, 5))


def materials(colors, tag=""):
    """The six slots. Shade and outline are fixed ratios of the picked colour, so any new swatch works."""
    out = {}
    for slot, tex in (("Skin", "Skin"), ("Hair", "Hair"), ("Eye", "Iris"), ("ClothMain", "Cloth"), ("ClothTrim", "Cloth"), ("Fixed", "Fixed")):
        c = colors.get(slot, DEFAULT[slot])
        kw = dict(tex=f"T_PC_{tex}.png", tint=True)
        if slot == "Skin":
            kw.update(threshold=.21, soft=.03, soften=.42, glow=(255, 206, 186))
        elif slot in ("ClothMain", "ClothTrim", "Hair"):
            kw.update(threshold=.22 if slot == "Hair" else .30, falloff=(236, 232, 240))
        out[slot] = mw.toon("M_" + slot + tag, c, tuple(a * b for a, b in zip(c, SHADE[slot])), **kw)
    return out


def head_normal(co, n):
    return be.face_normal(from_adult(co), n)


def hair_normal(co, n):
    return be.hair_normal(Vector((co.x, co.y, co.z - UP)), n)


def keep_normals(ob, cloth):
    """Remembers how the shape itself faces at every point. The folds under a hanging arm say nothing true about that."""
    me = ob.data
    at = me.attributes.new("shape_normal", "FLOAT_VECTOR", "POINT")
    for v in me.vertices:
        q, k, _ = cloth.near(v.co)
        at.data[v.index].vector = k if (q - v.co).length < 1e-4 else v.normal


def shade_for_game(obs):
    """Sets those normals, for the game, which turns them with the bones. Blender works its own out again in every pose."""
    for me in (o.data for o in obs):
        at = me.attributes.get("shape_normal")
        if at:
            normals = [Vector(d.vector) for d in at.data]
            me.attributes.remove(at)
            me.normals_split_custom_set_from_vertices(normals)


def make(name, parts, mats, colors):
    obs = []
    for slot, p in parts.items():
        kw = dict(outline=0 if slot == "Eye" else .0015)
        if slot != "Eye":
            c = colors.get(slot, DEFAULT[slot])
            kw["line"] = tuple(int(v * LINE[slot]) for v in ((150, 130, 130) if slot == "Fixed" else c))
        if "Face" in name:
            kw["normals"] = head_normal
            if slot != "Skin":
                kw["outline"] = 0
        elif slot == "Hair":
            kw["normals"] = hair_normal
        elif slot in ("ClothMain", "ClothTrim") and "Outfit" in name:
            kw["thickness"] = 0 if slot == "ClothMain" else .003
        ob = p.build(f"{name}_{slot}", mats[slot], **kw)
        if "Outfit" in name and slot == "ClothMain":
            keep_normals(ob, upper(name.split("_")[3][0]))
        obs.append(ob)
    return obs


def build(bodies="AB", faces=("01", "02"), hairs=("01", "02", "03", "04"), colors=None, tag=""):
    colors = colors or {}
    mats = materials(colors, tag)
    root = bpy.data.objects.new("Partner" + tag, None)
    bpy.context.scene.collection.objects.link(root)
    obs = []
    for k in bodies:
        skin, cloth = body(k)
        obs += make("PC_Body_" + k + tag, skin, mats, colors) + make("PC_Outfit_01_" + k + tag, cloth, mats, colors)
    for k in faces:
        parts = face(k)
        if k == "V":
            b, h = beard(), parts["Hair"]
            h.f += [tuple(i + len(h.v) for i in f) for f in b.f]
            h.v += b.v
            h.uv += b.uv
        obs += make("PC_Face_" + k + tag, parts, mats, colors)
    for k in hairs:
        obs += make("PC_Hair_" + k + tag, hair(k), mats, colors)
    for o in obs:
        o.parent = root
    return root, obs


def tris(obs):
    return sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--tex", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    mw.TEX = os.path.abspath(a.tex)
    os.makedirs(a.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # four looks side by side: each hair once, each face and body twice
    looks = [("A", "01", "01", "#FBE3D3", "#553726", "#D9902F", "#48604A", "#C6A15B"), ("B", "02", "04", "#DDAA82", "#25222B", "#4E9A6B", "#3D5678", "#D9DDE3"),
             ("A", "02", "03", "#F2CDB0", "#9C4234", "#4C8FD0", "#7C3A36", "#2E2A2C"), ("B", "01", "02", "#8A5638", "#D8D4CC", "#A33A45", "#48604A", "#C6A15B")]
    mw.scene((1800, 1000), samples=16)
    for i, (b, f, h, *c) in enumerate(looks):
        colors = dict(zip(("Skin", "Hair", "Eye", "ClothMain", "ClothTrim"), map(rgb, c)))
        root, obs = build(b, (f,), (h,), colors, f"_{i}")
        root.location.x = (i - 1.5) * .80
        print("TRIS", b, f, h, tris(obs), {o.name: tris([o]) for o in obs})
    for v, (loc, tgt, scale, res) in {"front": ((0, -6, .90), (0, 0, .90), 3.2, (1800, 1040)), "q": ((-2.4, -5, 1.0), (0, 0, .90), 3.2, (1800, 1040)),
                                      "back": ((0, 6, .90), (0, 0, .90), 3.2, (1800, 1040)), "heads": ((0, -6, 1.57), (0, 0, 1.57), 3.0, (2600, 420))}.items():
        bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = res
        mw.camera(loc, tgt, ortho=scale)
        mw.shoot(os.path.join(a.out, f"partner_{v}.png"))
