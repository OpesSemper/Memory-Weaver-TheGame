"""The muscles that shape a body, and how each one shortens, thickens and stretches when the joints under it move.

A muscle is a string from bone to bone over the points it bends around. Tendons keep their length, so the belly between them takes
up the whole change. Its volume never changes: what it loses in length it gains in thickness, hardly in width (RAI). A body is
these bellies over simple bones, with skin melted over them, so the same table gives the shape at rest and the movement.

Sources (read 2026-12-30; details in ANATOMY.md):
  HOL  Holzbaur et al. 2007: volumes of the arm and shoulder muscles in 5 women and 5 men.
  BAR  Volumes of the hip and leg muscles in 11 women, for the shares inside each group. PMC7707470
  KNE  Volume of the knee extensors in 18 active men. PMC6858406
  CAL  Volumes of the calf and shin muscles in 12 young adults. PMC3274550
  RAI  Tibialis anterior in contraction: volume constant within 1 to 5 %, thickness grows, width does not. PMC4974924
  MUR  Murray et al. 2000: how far the elbow muscles shorten over the range of the elbow.
  RAB  Sanchis-Moysi et al. 2012: volumes of deltoid, triceps and elbow flexors in 7 boys of 11, 1.46 m. PMC3302769
  OBR  O'Brien et al. 2010: volume of the quadriceps in 9 boys of 9, 1.38 m, and 10 men. PMC2871999
  ROU  Roussellet et al. 2018: muscles as distance fields that keep their volume.
"""
import math

import numpy as np
from mathutils import Matrix, Vector

import solid as so

# cubic centimetres on one side of an average adult of 1.70 m. Those marked * were not in a source and are set by eye.
VOLUME = {"Deltoid": 380, "Pectoral": 290, "Latissimus": 262, "Infraspinatus": 118, "Trapezius": 170, "Biceps": 144, "Brachialis": 144, "Triceps": 372,
          "ForearmOut": 170, "ForearmIn": 238, "Abdominal": 150, "Oblique": 190, "Back": 200, "Glute": 1040, "GluteSide": 440, "Quad": 1650,
          "Hamstring": 700, "Adductor": 870, "Calf": 375, "Soleus": 425, "Shin": 240}       # * Trapezius, Abdominal, Oblique, Back
# the bones that carry a belly in the rig, and the bone each hangs on. A group may hold more than one muscle.
GROUPS = {"Pectoral": "Chest", "Latissimus": "Chest", "Trapezius": "Clavicle", "DeltoidMuscle": "Scapula", "Biceps": "UpperArm", "Triceps": "UpperArm",
          "ForearmOut": "Forearm", "ForearmIn": "Forearm", "Abdominal": "Spine", "Glute": "Hips", "Quad": "Thigh", "Hamstring": "Thigh", "Calf": "Shin"}
# A boy of 12 against an adult of the same build scaled down to his height. RAB for the arm, OBR for the thigh; the rest gets the mean.
CHILD, CHILD_MASS = {"Deltoid": .55, "Triceps": .72, "Biceps": .80, "Brachialis": .80, "Quad": .80}, .72
# whose skin a group may move: the arm hangs beside the trunk, and neither must pull at the other
ARM, LEG = {"Scapula", "Deltoid", "UpperArmRoll", "UpperArm", "Forearm", "Elbow"}, {"Hips", "Thigh", "Shin", "Foot", "Knee"}
TRUNK = {"Hips", "Spine", "Chest", "Neck", "Clavicle", "Scapula", "Deltoid"}
REGION = {**{g: TRUNK for g in ("Pectoral", "Latissimus", "Trapezius", "Abdominal")}, **{g: ARM for g in ("DeltoidMuscle", "Biceps", "Triceps", "ForearmOut", "ForearmIn")},
          **{g: LEG for g in ("Glute", "Quad", "Hamstring", "Calf")}}
SHORTEST, LONGEST = .62, 1.45                       # past these a belly folds or a real one would tear


class Muscle:
    """points: (bone, place at rest) from origin to insertion. tendon: length without flesh at either end, in metres.
    outward: which way it thickens. wide: width over thickness. peak: where along the belly it is thickest."""

    def __init__(self, group, volume, points, tendon, outward, wide=1.3, peak=.5, lead=False):
        self.group, self.volume, self.points, self.tendon = group, volume, [(b, Vector(p)) for b, p in points], tendon
        self.outward, self.wide, self.lead = Vector(outward).normalized(), wide, lead
        a = 1 + 2 * peak
        s = np.linspace(0, 1, 201)
        f = s ** (a * .8) * (1 - s) ** ((4 - a) * .8)
        self.shape = np.column_stack([s[::10], (f / math.sqrt(np.trapezoid(f * f, s)))[::10]])       # radius along the belly for a volume of one
        self.rest = self.length({})

    def path(self, turns):
        return [turns[b] @ p if b in turns else p.copy() for b, p in self.points]

    def length(self, turns):
        p = self.path(turns)
        return sum((b - a).length for a, b in zip(p, p[1:])) - sum(self.tendon)

    def ratio(self, turns):
        """Length of the belly against its length at rest."""
        return min(max(self.length(turns) / self.rest, SHORTEST), LONGEST)

    def belly(self, turns, n=13):
        """Places along the belly, bending softly where the path has corners."""
        p = self.path(turns)
        run = np.concatenate([[0], np.cumsum([(b - a).length for a, b in zip(p, p[1:])])])
        at = np.linspace(self.tendon[0], run[-1] - self.tendon[1], n)
        line = np.stack([np.interp(at, run, [q[i] for q in p]) for i in range(3)], 1)
        for _ in range(4):
            line[1:-1] = line[1:-1] * .5 + (line[:-2] + line[2:]) * .25
        return line

    def frame(self, turns, host):
        """Middle, direction and outward side of the belly, and its length ratio. host is the bone it lies on."""
        line = self.belly(turns)
        along = Vector(line[-1] - line[0]).normalized()
        out = turns[host].to_3x3() @ self.outward if host in turns else self.outward.copy()
        return Vector(line[0]), Vector(line[-1]), along, (out - along * out.dot(along)).normalized(), self.ratio(turns)

    def near(self, q, turns, host, margin=.07):
        """Distance of every point to the belly, and how far along it the point lies. Beyond the margin the distance is only a floor."""
        line = self.belly(turns)
        d, s = np.full(len(q), margin), np.full(len(q), -1.0)
        on = np.where(((q > line.min(0) - margin) & (q < line.max(0) + margin)).all(1))[0]
        if not len(on):
            return d, s
        p = q[on]
        _, _, along, out, ratio = self.frame(turns, host)
        out, side = np.array(out), np.array(along.cross(out))
        long = np.linalg.norm(np.diff(line, axis=0), axis=1).sum()
        best, where, off = np.full(len(p), 9.0), np.zeros(len(p)), np.zeros((len(p), 3))
        for i in range(len(line) - 1):
            e, t = so.limb(p, line[i], line[i + 1])
            m = e < best
            best[m], where[m] = e[m], (i + t[m]) / (len(line) - 1)
            off[m] = (p - line[i] - t[:, None] * (line[i + 1] - line[i]))[m]
        size = so.table(self.shape, where)[0] * math.sqrt(self.volume / (math.pi * self.rest))
        thick = np.maximum(size / math.sqrt(self.wide) / ratio, 1e-3)                  # shorter belly, thicker, same width
        width = np.maximum(size * math.sqrt(self.wide), 1e-3)
        z, x = off @ out, off @ side
        rest = np.sqrt(np.maximum(best ** 2 - z ** 2 - x ** 2, 0))                      # past the ends
        l = np.maximum(np.hypot(z / thick, x / width), 1e-4)
        slope = np.hypot(z / thick ** 2, x / width ** 2) / l
        d[on] = np.minimum(np.hypot(np.maximum((l - 1) / np.maximum(slope, 1 / width.max()), 0), rest)
                           + np.minimum((l - 1) * np.minimum(thick, width), 0), margin)
        s[on] = where
        return d, s


class Muscles:
    """All muscles of the left side, hung on the joints of one body.

    arm: an anatomy.Shoulder. legs: hip, knee and ankle. mass scales every volume, 1 for an average adult; build holds muscles with a
    scale of their own, by their name in VOLUME. girth widens the trunk.
    groups: only these, for a body whose trunk is not like ours.
    """

    def __init__(self, arm, legs, height, mass=1.0, girth=1.0, groups=tuple(GROUPS), build=None):
        k, g = height / 1.72, girth
        self.k, vol = k, lambda n, share=1.0: VOLUME[n] * 1e-6 * (height / 1.70) ** 3 * (build or {}).get(n, mass) * share      # noqa: E731
        S, E, W, (H, K, A) = arm.s, arm.e, arm.w, [Vector(p) for p in legs]
        d, f2 = (E - S).normalized(), (W - E).normalized()
        front = (Vector((0, -1, 0)) - d * -d.y).normalized()
        side = front.cross(d)
        side = side if side.x > 0 else -side
        low = (W - E).length
        up = lambda t, f=0, s=0: S.lerp(E, t) + (front * f + side * s) * k              # noqa: E731
        fore = lambda t, f=0, s=0: E + f2 * low * t + (front * f + side * s) * k        # noqa: E731
        T = lambda x, y, z: Vector((x * k * g, y * k, S.z + (z - 1.366) * k))            # noqa: E731    trunk, as drawn on a body of 1.72 m
        ball = lambda f, s, z: S + (front * f + side * s) * k + Vector((0, 0, z * k))    # noqa: E731
        m, o = [], self.k
        add = lambda *a, **kw: m.append(Muscle(*a, **kw))                                # noqa: E731
        # chest and back: fans of strands from the trunk to the upper arm
        for i, (bone, org, via, t) in enumerate((("Clavicle", T(.062, -.052, 1.372), T(.104, -.052, 1.355), .23), ("Chest", T(.018, -.074, 1.325), T(.092, -.072, 1.315), .18),
                                                 ("Chest", T(.026, -.078, 1.262), T(.098, -.070, 1.275), .13))):
            add("Pectoral", vol("Pectoral", (.28, .38, .34)[i]), [(bone, org), ("Chest", via), ("UpperArm", up(t, .012, .004))], (.004 * o, .030 * o), (.25, -1, 0), 2.6, .45, i == 1)
        for i, (bone, org, via) in enumerate((("Chest", T(.022, .082, 1.255), T(.108, .066, 1.285)), ("Spine", T(.040, .070, 1.050), T(.106, .036, 1.170)))):
            add("Latissimus", vol("Latissimus", .5), [(bone, org), ("Chest", via), ("UpperArm", up(.12, -.006, -.010))], (.020 * o, .030 * o), (.75, .6, 0), 2.8, .55, i == 1)
        add("Latissimus", vol("Infraspinatus"), [("Scapula", T(.060, .078, 1.285)), ("Scapula", T(.110, .070, 1.335)), ("UpperArm", up(.02, -.022, .010))], (.004 * o, .016 * o), (.1, 1, .1), 1.9, .4)
        for i, (bone, org, to, end, share) in enumerate((("Neck", T(.020, .040, 1.475), "Clavicle", arm.outer + Vector((-.012, .006, .002)) * k, .40),
                                                         ("Chest", T(.010, .082, 1.360), "Scapula", T(.112, .062, 1.378), .36), ("Chest", T(.010, .084, 1.225), "Scapula", T(.066, .074, 1.345), .24))):
            add("Trapezius", vol("Trapezius", share), [(bone, org), (to, end)], (.004 * o, .008 * o), ((.3, .3, 1), (0, 1, .5), (0, 1, 0))[i], 3.4, .5, i == 0)
        # cap of the shoulder: three heads round the ball of the joint
        for i, (bone, org, over, t) in enumerate((("Clavicle", ball(.030, -.034, .030), ball(.040, .018, -.004), .44), ("Scapula", ball(.0, .006, .036), ball(.0, .040, .002), .50),
                                                  ("Scapula", ball(-.034, -.028, .024), ball(-.038, .020, -.006), .44))):
            add("DeltoidMuscle", vol("Deltoid", 1 / 3), [(bone, org), ("Deltoid", over), ("UpperArm", up(t, (.008, 0, -.008)[i], .016))], (.004 * o, .034 * o),
                front * (.8, 0, -.8)[i] + side, 1.5, .42, i == 1)
        # upper arm
        add("Biceps", vol("Biceps"), [("Scapula", ball(.016, .0, .012)), ("UpperArm", up(.24, .026)), ("UpperArm", up(.72, .034, -.002)), ("Forearm", fore(.165, .014))], (.062 * o, .058 * o),
            front, 1.25, .55, True)
        add("Biceps", vol("Brachialis"), [("UpperArm", up(.44, .012, .004)), ("UpperArm", up(.80, .018, .004)), ("Forearm", fore(.12, .012))], (.004 * o, .018 * o), front, 1.8, .5)
        for i, s in enumerate((.013, -.013)):
            add("Triceps", vol("Triceps", .5), [("Scapula" if i else "UpperArm", ball(-.016, -.006, -.020) if i else up(.10, -.014, .012)), ("UpperArm", up(.34, -.026, s)),
                                               ("UpperArm", up(.90, -.026, s * .4)), ("UpperArm", up(1, -.027)), ("Forearm", fore(.04, -.024))], (.014 * o, .086 * o), -front + side * s * 30, 1.3, .42, i == 0)
        # forearm: thick below the elbow, only tendons at the wrist
        add("ForearmOut", vol("ForearmOut"), [("UpperArm", up(.84, .006, .020)), ("Forearm", fore(.10, .010, .024)), ("Forearm", fore(.45, .006, .018)), ("Forearm", fore(.95, .0, .008))], (.002, .115 * o),
            side + front * .3, 1.5, .42, True)
        add("ForearmIn", vol("ForearmIn"), [("UpperArm", up(.95, .0, -.022)), ("Forearm", fore(.12, .004, -.022)), ("Forearm", fore(.45, .002, -.016)), ("Forearm", fore(.95, .0, -.006))], (.002, .105 * o),
            -side + front * .2, 1.7, .42, True)
        # belly and lower back
        add("Abdominal", vol("Abdominal"), [("Hips", T(.022, -.066, .900)), ("Spine", T(.032, -.080, 1.060)), ("Chest", T(.036, -.084, 1.245))], (.010, .004), (.1, -1, 0), 2.6, .55, True)
        add("Abdominal", vol("Oblique"), [("Hips", T(.112, -.004, .975)), ("Spine", T(.102, -.012, 1.070)), ("Chest", T(.122, .004, 1.190))], (.004, .004), (1, -.2, 0), 3.2, .4)
        add("Latissimus", vol("Back"), [("Hips", T(.030, .074, .945)), ("Spine", T(.030, .070, 1.080)), ("Chest", T(.034, .080, 1.300))], (.020, .010), (0, 1, 0), 1.7, .4)
        # legs
        ax = (K - H).normalized()
        ff = (Vector((0, -1, 0)) - ax * -ax.y).normalized()
        sh = (A - K).normalized()
        out = Vector((1, 0, 0)) - ax * ax.x
        th = lambda t, f=0, s=0: H.lerp(K, t) + (ff * f + out * s) * k                  # noqa: E731
        cr = lambda t, f=0, s=0: K.lerp(A, t) + (ff * f + out * s) * k                  # noqa: E731
        heel = A + Vector((0, .044, -.030)) * k
        P = lambda x, y, z: H + Vector((x - .076, y - .012, z - .900)) * k               # noqa: E731   pelvis
        for i, (x, z, t) in enumerate(((.040, 1.000, .11), (.030, .955, .19), (.024, .910, .29))):
            add("Glute", vol("Glute", 1 / 3), [("Hips", P(x, .062, z)), ("Hips", P(.074, .062, z - .040)), ("Thigh", th(t, -.020, .028))], (.004, .020 * o), (.25, 1, .0), 1.5, .45, i == 1)
        for y in (-.014, .038):
            add("Glute", vol("GluteSide", .5), [("Hips", P(.074, y, 1.030)), ("Hips", P(.104, y * .6, .940)), ("Thigh", th(.15, -.004 - y * .2, .044))], (.002, .006 * o), (1, y * 9, 0), 3.0, .5)
        knee, shin = th(.94, .040), cr(.10, .036)
        add("Quad", vol("Quad", .42), [("Hips", P(.082, -.022, .955)), ("Thigh", th(.22, .036, .002)), ("Thigh", th(.60, .040)), ("Thigh", knee), ("Shin", shin)], (.050 * o, .112 * o), ff, 1.35, .48, True)
        add("Quad", vol("Quad", .35), [("Thigh", th(.05, .010, .036)), ("Thigh", th(.45, .020, .027)), ("Thigh", th(.92, .034, .014)), ("Shin", shin)], (.010, .090 * o), ff * .6 + out, 1.4, .42)
        add("Quad", vol("Quad", .23), [("Thigh", th(.25, .012, -.022)), ("Thigh", th(.70, .026, -.030)), ("Thigh", th(.94, .034, -.014)), ("Shin", shin)], (.010, .068 * o), ff * .7 - out, 1.3, .68)
        for i, s in enumerate((.018, -.018)):
            add("Hamstring", vol("Hamstring", .5), [("Hips", P(.062, .040, .862)), ("Thigh", th(.40, -.036, s)), ("Thigh", th(.86, -.034, s * 1.3)), ("Shin", cr(.09, -.022, s * 1.1))], (.030 * o, .085 * o),
                -ff + out * s * 14, 1.35, .45, i == 0)
        for f, t in ((.010, .62), (-.016, .80)):
            add("Hamstring", vol("Adductor", .5), [("Hips", P(.034, .012 - f, .885)), ("Thigh", th(.30, f, -.022)), ("Thigh", th(t, f * .5, -.022))], (.010, .030 * o), -out, 1.7, .32)
        for i, (s, share, t) in enumerate(((-.018, .64, .30), (.018, .36, .26))):
            add("Calf", vol("Calf", share), [("Thigh", th(.97, -.020, s)), ("Shin", cr(t, -.036, s)), ("Shin", cr(.62, -.030, s * .3)), ("Foot", heel)], (.004, .225 * o), -ff + out * s * 16, 1.5, .5, i == 0)
        add("Calf", vol("Soleus"), [("Shin", cr(.08, -.012)), ("Shin", cr(.42, -.024)), ("Shin", cr(.72, -.026)), ("Foot", heel)], (.010, .115 * o), -ff, 1.8, .42)
        add("Calf", vol("Shin"), [("Shin", cr(.05, .010, .020)), ("Shin", cr(.40, .012, .016)), ("Shin", cr(.93, .020, .0))], (.004, .130 * o), ff + out * 1.2, 1.4, .38)
        self.all = m = [x for x in m if x.group in groups]
        self.still = {x.group: x.frame({}, GROUPS[x.group]) for x in m if x.lead}

    def ratio(self, group, turns):
        """Length of a group's bellies against rest, the bigger ones counting more."""
        them = [m for m in self.all if m.group == group]
        return sum(m.ratio(turns) * m.volume for m in them) / sum(m.volume for m in them)

    def leads(self):
        """The muscle that stands for each group in the rig."""
        return {m.group: m for m in self.all if m.lead}

    def bones(self):
        """(bone, parent, head, tail, outward) for the left side."""
        out = []
        for g, m in self.leads().items():
            head, tail, _, side, _ = m.frame({}, GROUPS[g])
            out.append((g, GROUPS[g], head, tail, side))
        return out

    def move(self, turns):
        """Matrix of every muscle bone from its place at rest, given those of the bones around it."""
        out = {}
        for g, m in self.leads().items():
            (h0, t0, a0, o0, _), (h1, t1, a1, o1, _) = self.still[g], m.frame(turns, GROUPS[g])
            r, long = self.ratio(g, turns), min(max((t1 - h1).length / (t0 - h0).length, SHORTEST), LONGEST)
            was, now = basis(a0, o0), basis(a1, o1)
            out[g] = Matrix.Translation((h1 + t1) / 2) @ (now @ Matrix.Diagonal((1, long, 1 / r)) @ was.transposed()).to_4x4() @ Matrix.Translation(-(h0 + t0) / 2)
        return out

    def near(self, p, turns, soft=.012):
        """Distance to the bellies for every point of the left side, and each group's hold on it, 0 to 1. soft is how far the
        furrows between muscles are filled."""
        d, hold = np.full(len(p), .07), {g: np.zeros(len(p)) for g in GROUPS}
        for m in self.all:
            e, s = m.near(p, turns, GROUPS[m.group])
            d = so.melt(d, e, soft)
            hold[m.group] = np.maximum(hold[m.group], so.step(.0, .24, s) * so.step(1.0, .76, s) * so.step(.030, .004, e))
        return d, hold


def gripped(weights, muscles, grip, where=lambda o, zone: True, at=lambda o, co: co):
    """weights(object, vertex, zone) as motion.bind takes it, with the muscles' hold on the skin added. For finished bodies in the
    rest pose, not made by upper_body.py. where: which objects and zones lie over muscles. grip: see upper_body.UpperBody.
    at(object, vertex): where on the body a point counts as lying, so that clothes worn over each other move as one."""
    known = {}

    def out(o, co, zone):
        w = weights(o, co, zone)
        if not where(o, zone):
            return w
        if o.name not in known:
            p = np.array([at(o, v.co) for v in o.data.vertices])
            _, hold = muscles.near(np.column_stack([np.abs(p[:, 0]), p[:, 1:]]), {})
            for g in hold:
                if REGION[g] is TRUNK:                                                  # or left and right would part along the spine
                    hold[g] = hold[g] * so.step(.0, .022, np.abs(p[:, 0]))
            known[o.name] = {tuple(v.co): i for i, v in enumerate(o.data.vertices)}, hold
        index, hold = known[o.name]
        i, tag = index[tuple(co)], "_L" if co.x > 0 else "_R"
        plain = {n.removesuffix(tag): x for n, x in w.items()}
        h = {g: a[i] * sum(plain.get(b, 0) for b in REGION[g]) for g, a in hold.items() if a[i] > 0}
        k = grip / max(sum(h.values()), 1)
        w = {**{n: x * (1 - k * sum(h.values())) for n, x in w.items()}, **{g + tag: x * k for g, x in h.items()}}
        fifth = sorted(w.values())[-5] if len(w) > 4 else 0                            # four bones a point, and no jump where one drops out
        return {n: x - fifth for n, x in w.items() if x > fifth}
    return out


def basis(along, out):
    """Axes of a muscle bone: X across, Y along, Z outward."""
    return Matrix((along.cross(out), along, out)).transposed()
