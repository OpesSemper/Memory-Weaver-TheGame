"""How a human body is measured and how its joints move together, for people and for races built like people.

Sources (read 2026-12-28; details and limits of each in ANATOMY.md):
  LUD  Ludewig et al. 2009, bone pins in 12 adults: clavicle, shoulder blade and arm while the arm rises. PMC2657311
  MCC  McClure et al. 2001, bone pins in 8 adults: the same for the shoulder blade.
  CDC  CDC Normal Joint Range of Motion Study, ages 20-44, larger of the two means.
  OPL  Contini, Body Segment Parameters II: arm segments as a share of height.
  PHY  Physiopedia, sternoclavicular joint: how far the collar bone can go at all.
  HEA  Healthline, normal shoulder range of motion.
  SCH  Schache et al. 2000: runners whose hips extend less tip the pelvis further forward. PMC1724219 gives no angle; 22 is ours.
  NHA  NHANES III: upper arm 32.3 cm at 155.5 cm for boys of 12, 37.4 cm at 176.1 cm for men of 20 to 29.
  SHI  Forearm 20.2 cm at 146.6 cm for Chinese boys of 11 and 12 (PMC5454107), .14 of the height for Chinese men (PMC9225906).
  CLA  Clavicle length in 100 adults: 156 mm at 1.71 m, 143 mm at 1.60 m. PMC5405352

Characters face -Y, Z is up, their left is +X. Angles are degrees.
"""
import math

from mathutils import Matrix, Quaternion, Vector

# share of the height without hair volume
UPPER_ARM, FOREARM, CLAVICLE = .187, .145, .090     # OPL gives .189, the usual engineering table .186; CLA
CHILD = {"upper_arm": .183, "forearm": .143}        # at 12 both are 98 % of an adult's share (NHA, SHI)
# the most a joint does on its own muscles
LIMITS = {"shoulder": 172, "elbow": 150, "hip_flex": 134, "hip_extend": 18, "knee": 142}      # CDC
BEHIND = 60                                         # an arm swung straight back stops at 45 to 60 (HEA)
PELVIS = 22                                         # past the hip's own limit the pelvis tips forward, this far at most (SCH)
ROLL = 45                                           # outward roll of a raised upper arm (LUD)
BLADE_PLANE = 35                                    # the shoulder blade faces this far forward of straight sideways (LUD 35-41)

# Bones between the two that meet in a hinge, and which way its corner points at rest, along Y: the tip of the elbow back, the
# kneecap forward. They turn half way. A weight given to one of them stands for the whole limb: fold() shares it out.
HALVES = {"Elbow": ("UpperArm", "Forearm", 1), "Knee": ("Thigh", "Shin", -1)}
CORNER, CREASE = 55, 80         # degrees from the line that halves the joint to where the limb is straight again, outside and inside
DEEP = .065                     # but inside no further along the limb than this, or the whole calf would go soft
ROUND = .65                     # the most that the bone between holds outside. With all of it the corner would stand out as a point


def fold(past, out):
    """Shares (upper bone, the one between, lower bone) of a point by a hinge, metres past the joint along the limb and out toward the corner.

    Skin that two bones pull at cuts across the corner, and a limb bent by an angle keeps only cos(angle / 2) of its thickness there. Around
    the corner it has to stretch and inside to gather. Shared out by the angle round the joint, and evenly inside, it gathers instead of
    folding over itself up to a bend of about 100 degrees.
    """
    turn = math.degrees(math.atan2(past, abs(out)))
    if out > 0:
        low, most = smooth(.5 + turn / (2 * CORNER)), ROUND
    else:
        low, most = min(max(.5 + turn / (2 * min(CREASE, math.degrees(math.atan2(DEEP, -out)))), 0), 1), 1
    half = min(2 * low, 2 - 2 * low, most)
    return 1 - low - half / 2, half, low - half / 2


def smooth(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def table(rows, x):
    if x <= rows[0][0]:
        return rows[0][1]
    for (a, p), (b, q) in zip(rows, rows[1:]):
        if x <= b:
            return p + (q - p) * (x - a) / (b - a)
    return rows[-1][1]


# How far the girdle has turned from hanging arms, by how high the arm is. About a third of the way up belongs to the shoulder
# blade (LUD 2.1 to 2.4 : 1, MCC 1.7 : 1), and hardly any of the first 30 degrees.
UPWARD = [(0, 0), (15, 1), (30, 5), (60, 16), (90, 27), (120, 38), (150, 47), (175, 54)]
TILT = [(0, 0), (30, 2), (90, 10), (150, 21), (175, 25)]                     # its lower tip comes forward
LIFT = [(0, 0), (30, 2), (90, 7), (150, 11), (175, 13)]                      # outer end of the collar bone, up
BACK_SIDE = [(0, 0), (30, 3), (90, 11), (150, 18), (175, 20)]                # and back, arm raised sideways
BACK_FRONT = [(0, 0), (30, -2), (90, -4), (130, 6), (150, 14), (175, 20)]    # arm raised in front: first forward, then back


def place(d):
    """How high an arm points (0 hangs, 180 straight up) and shares of sideways and forward. d is in the chest's axes, for the left arm."""
    d = d.normalized()
    flat = math.hypot(d.x, d.y) or 1e-9
    return math.degrees(math.acos(max(-1, min(1, -d.z)))), d.x / flat, -d.y / flat


def girdle(d, reach=1.0):
    """Turns of the left collar bone and shoulder blade against the chest when the upper arm points along d.

    reach scales the whole girdle for races whose shoulders are looser or stiffer than ours.
    """
    high, side, front = place(d)
    f, behind, across = smooth(front), smooth(-front), smooth(-side * 1.2) * smooth(front + .3)
    ends = smooth((165 - high) / 40)                # straight up is one place, however the arm got there
    up = table(UPWARD, high) * (1 - .55 * behind * ends)
    back = table(BACK_SIDE, high) * (1 - f) + table(BACK_FRONT, high) * f - 12 * across * smooth(high / 70) * ends
    a = [math.radians(x * reach) for x in (table(LIFT, high), back, up, table(TILT, high) * (1 - behind * ends))]
    collar = Matrix.Rotation(a[1], 3, "Z") @ Matrix.Rotation(-a[0], 3, "Y")
    p = math.radians(BLADE_PLANE)
    outward = Vector((math.cos(p), -math.sin(p), 0))
    blade = Matrix.Rotation(a[1], 3, "Z") @ Matrix.Rotation(a[2], 3, outward.cross(Vector((0, 0, 1)))) @ Matrix.Rotation(-a[3], 3, outward)
    return collar, blade


def mirrored(m):
    """The same turn for the other side of the body."""
    f = Matrix.Diagonal((-1, 1, 1))
    return f @ m @ f


def halfway(a, b):
    return a.to_quaternion().slerp(b.to_quaternion(), .5).to_matrix()


def carry(rest, blade, arm):
    """Turns of the flesh between shoulder blade and elbow, for the left arm: (over the joint, along the upper arm).

    The joint bends half way over the ball of the shoulder. An arm also rolls about its own length, outward as it rises (LUD, 10
    to 51 degrees), and skin takes up any further roll little by little on the way to the elbow, never at the shoulder.
    rest is the direction of the arm at rest; all turns are in the chest's axes.
    """
    rest = rest.normalized()
    d = blade.transposed() @ arm @ rest
    high = math.degrees(rest.angle(d))
    bend = rest.rotation_difference(d).to_matrix() @ Matrix.Rotation(-math.radians(ROLL * smooth(high / 110)), 3, rest)
    natural = blade @ bend
    return halfway(blade, natural), halfway(natural, arm)


class Shoulder:
    """The joints of the left arm at rest: collar bone at the breast bone, its outer end, shoulder, elbow, wrist."""

    def __init__(self, shoulder, elbow, wrist, height, reach=1.0):
        self.s, self.e, self.w, self.height, self.reach = Vector(shoulder), Vector(elbow), Vector(wrist), height, reach
        k = height / 1.72
        self.outer = self.s + Vector((-.006, .006, .040)) * k           # the roof over the joint
        self.inner = Vector((.018, -.042, self.s.z + .012 * k))         # beside the pit of the neck

    def bones(self):
        """(bone, parent, head, tail) for the left side."""
        s, e, w = self.s, self.e, self.w
        return [("Clavicle", "Chest", self.inner, self.outer), ("Scapula", "Clavicle", self.outer, s), ("UpperArm", "Scapula", s, e),
                ("Deltoid", "Scapula", s, s.lerp(e, .3)), ("UpperArmRoll", "Scapula", s, s.lerp(e, .6)),
                ("Forearm", "UpperArm", e, w), ("Hand", "Forearm", w, w + (w - e).normalized() * .09)]

    def share(self, p, nearer):
        """Weights near the left shoulder for a finished body whose arms hang, one not made by upper_body.py. nearer is how much
        closer p is to the arm's surface than to the trunk's, in metres. What stays with the trunk comes back as "Chest"."""
        upper, k, top = (self.e - self.s).length, self.height / 1.72, self.inner.z
        from_joint = p - self.s
        down = from_joint.dot(self.e - self.s) / upper
        outward = (from_joint.x - from_joint.z) / max(from_joint.length * math.sqrt(2), 1e-6)
        over = smooth((from_joint.z / k + .020) / .040)               # over the joint: outer side to the arm, inner side to the girdle
        leave = smooth(nearer / (.070 * k) + .5) * (1 - over * (1 - smooth((outward + .45) / 1.0)))
        onto, rolled = leave * smooth(down / (.095 * k)), smooth((down / upper - .30) / .55)
        lift = smooth((p.x / k - .020) / .085) * smooth((p.z - top) / (.120 * k) + 1.42) * smooth(((top - p.z) / k + .095) / .050)      # not the head
        rear = smooth((from_joint.y / k + .020) / .060) * smooth(((top - p.z) / k + .010) / .080)
        blade = max(rear, smooth(((p.x - self.outer.x) / k + .028) / .040))
        return {"Chest": (1 - leave) * (1 - lift), "Clavicle": (1 - leave) * lift * (1 - blade), "Scapula": (1 - leave) * lift * blade,
                "Deltoid": leave - onto, "UpperArmRoll": onto * (1 - rolled), "UpperArm": onto * rolled}

    def raised(self, high, front):
        """Place of every arm bone, as 4x4 matrices from rest, with a straight arm this high and this far forward of sideways."""
        a, b = math.radians(high), math.radians(front)
        d = Vector((math.sin(a) * math.cos(b), -math.sin(a) * math.sin(b), -math.cos(a)))
        arm = (self.e - self.s).rotation_difference(d).to_matrix()
        collar, blade = girdle(d, self.reach)

        def about(m, was, now):
            return Matrix.Translation(now) @ m.to_4x4() @ Matrix.Translation(-was)
        outer = self.inner + collar @ (self.outer - self.inner)
        s = outer + blade @ (self.s - self.outer)
        over, roll = carry(self.e - self.s, blade, arm)
        e = s + arm @ (self.e - self.s)
        return {"Chest": Matrix.Identity(4), "Clavicle": about(collar, self.inner, self.inner), "Scapula": about(blade, self.outer, outer),
                "Deltoid": about(over, self.s, s), "UpperArmRoll": about(roll, self.s, s), "UpperArm": about(arm, self.s, s), "Forearm": about(arm, self.e, e)}
