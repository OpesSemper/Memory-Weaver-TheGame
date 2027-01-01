"""Trunk, shoulders and sleeves of an adult as one skin, laid over the muscles that shape them.

It is made with the arms held out, where chest and arm are apart, and every point is then carried back to the skeleton's rest
pose by the same bones that will move it. So the shape made here is exactly what the game shows when the arm is held out.
"""
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

import solid as so
from muscles import GROUPS

HELD, FORWARD = 62, 30          # how the arms are held while the shape is made: height from hanging, and forward of sideways
BONES = ("Hips", "Spine", "Chest", "Clavicle", "Scapula", "Deltoid", "UpperArmRoll", "Elbow")           # Elbow: the arm on both sides of it
MIDDLE = {"Hips", "Spine", "Chest"}             # one of each, all others come in pairs


def few(w):
    """At most four bones a point, as the game reads them, without a jump where one drops out."""
    w = np.maximum(w - np.maximum(np.sort(w, 1)[:, -5], .002)[:, None], 0)
    return w / w.sum(1)[:, None]


class UpperBody:
    plain = BONES               # those besides muscles, in the order share() gives them
    fans = {"Trapezius": .1, "Pectoral": .4, "Latissimus": .2, "DeltoidMuscle": .2, "Abdominal": .25}      # these share what lies on them with the girdle, a coat more than skin
    even = 1                    # rounds of evening out the weights over neighbouring points
    flank = 0                   # how thick the muscles lie on the trunk's own shape beside the arm
    belt = (1.06, 1.15)         # below this a coat is held by its belt and does not follow the muscles

    def __init__(self, cuts, sleeve, shoulder, arm, girth=1.0, muscles=None, grip=.8):
        """cuts: level cuts of the trunk (see solid.trunk). sleeve: (share of the arm from shoulder to wrist, radius).
        shoulder: the joints of the skeleton. arm: shoulder, elbow and wrist of this body, a little off them if it shares a skeleton.
        muscles: moves the skin over them (see muscles.py). grip: how much of that comes through, less under loose cloth."""
        self.trunk, self.sleeve, self.g = so.trunk(cuts), sleeve, girth
        self.move, self.muscles, self.grip = shoulder.raised(HELD, FORWARD), muscles, grip
        self.move["Elbow"] = self.move["UpperArm"]                   # held straight
        self.bones = self.plain + (tuple(GROUPS) if muscles else ())
        if muscles:
            self.move.update(muscles.move(self.move))
        at = lambda bone, p: np.array(self.move[bone] @ p)         # noqa: E731
        self.neck, self.roof = np.array(shoulder.inner), at("Clavicle", shoulder.outer + arm[0] - shoulder.s)
        self.s, self.e, self.w = at("UpperArm", arm[0]), at("UpperArm", arm[1]), at("Forearm", arm[2])
        self.upper, self.lower = np.linalg.norm(self.e - self.s), np.linalg.norm(self.w - self.e)
        self.known, self.tree = {"cloth": [], "laid": []}, {}

    def arm(self, p):
        """Distance to the nearer sleeve and how many metres down it from the shoulder joint, negative toward the neck."""
        q = np.column_stack([np.abs(p[:, 0]), p[:, 1:]])
        past = self.w + (self.w - self.e) * .08
        a, ta = so.limb(q, self.s, self.e)
        b, tb = so.limb(q, self.e, past)
        whole = self.upper + self.lower
        da, db = ta * self.upper, self.upper + tb * self.lower * 1.08
        r = lambda d: so.table(self.sleeve, d / whole)[0]          # noqa: E731
        gap = so.melt(a - r(da), b - r(db), .005)
        along = (q - self.s) @ (self.e - self.s) / self.upper
        return gap, np.where((a < b) & (along < 0), along, np.where(a < b, da, db))

    def core(self, p):
        """The trunk with the muscles that run from it to the arm."""
        q, g = np.column_stack([np.abs(p[:, 0]), p[:, 1:]]), self.g
        on = lambda t: self.s + (self.e - self.s) * t              # noqa: E731
        d = self.trunk(p)
        trapezius = so.limb(q, (.030, .034, self.neck[2] + .062), self.roof + (-.012, .004, -.022))[0] - .029
        pectoral = so.limb(q, (.082 * g, -.040, self.neck[2] - .092), on(.20) + (0, -.012, -.004))[0] - .031 * g
        latissimus = so.limb(q, (.100 * g, .048, self.neck[2] - .185), on(.17) + (0, .014, -.006))[0] - .029 * g
        d = so.melt(d, trapezius, .045)
        d = so.melt(d, pectoral, .050)
        return so.melt(d, latissimus, .050)

    def field(self, p):
        q = np.column_stack([np.abs(p[:, 0]), p[:, 1:]])
        muscle, t = so.limb(q, self.s, self.s + (self.e - self.s) * .45)
        deltoid = muscle - (.0385 - .016 * t) * (1 + (self.g - 1) * .8)              # it thins toward its hold half way down
        return so.melt(so.melt(self.core(p), self.arm(p)[0], .030), deltoid, .022)

    def weights(self, p):
        """Share of each bone, by place alone, so the cloth and all that lies on it move as one. Columns as in self.bones."""
        return few(self.loose(p))

    def loose(self, p):
        w = self.share(p)
        if self.muscles:
            _, hold = self.muscles.near(np.column_stack([np.abs(p[:, 0]), p[:, 1:]]), self.move)
            hold = np.stack([hold[g] * self.fans.get(g, 1) for g in GROUPS], 1) * so.step(.0, .022, np.abs(p[:, 0]))[:, None]
            total = hold.sum(1)
            hold *= (self.grip * so.step(*self.belt, p[:, 2]) / np.maximum(total, 1))[:, None]
            w = np.column_stack([w * (1 - hold.sum(1))[:, None], hold])
        return w

    def share(self, p):
        """The same without muscles."""
        step = so.step
        gap, down = self.arm(p)
        x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
        top = self.neck[2]
        # from trunk to arm: wide under the arm, where skin and cloth have to stretch most
        low = step(top - .030, top - .110, z)
        leave = 1 - step(-.030, .030 + .035 * low, gap - self.trunk(p) + self.flank)
        # on top the arm starts at the joint itself: whatever turns with it nearer the neck would be pushed down into a notch
        q = np.column_stack([x, y, z]) - self.s
        d = (self.e - self.s) / self.upper
        up = np.array((0, 0, 1)) - d[2] * d
        along, above = q @ d, step(-.005, .025, q @ up / np.linalg.norm(up))
        leave = leave * (1 - above * (1 - step(-.035, .025, along)))
        onto = step(-.010, .095, down) * leave
        rolled = step(self.upper * .30, self.upper * .85, down)
        # What moves with the girdle: the collar bone in front, the blade behind. The slope from neck to shoulder follows the collar
        # bone right up to the roof, for the inner edge of the blade sinks under it as the outer one rises.
        lift = step(.020, .105, x) * step(top - .170, top - .050, z)
        rear = step(-.015, .045, y) * step(top + .010, top - .070, z)
        roof = step(self.roof[0] - .028, self.roof[0] + .012, x)
        blade = np.maximum(rear, roof)
        a, b = step(.97, 1.07, z), step(1.10, 1.23, z)
        still = (1 - leave) * (1 - lift)
        out = np.stack([still * (1 - a), still * a * (1 - b), still * a * b, (1 - leave) * lift * (1 - blade), (1 - leave) * lift * blade,
                        leave - onto, onto * (1 - rolled), onto * rolled], 1)
        return out / out.sum(1)[:, None]

    def rest(self, p, n, layer="cloth", w=None):
        """Points and normals of the shape as they lie in the skeleton's rest pose."""
        w = self.weights(p) if w is None else w
        still = Matrix.Identity(4)
        flip = Matrix.Diagonal((-1, 1, 1, 1))
        left = np.array([np.array(self.move.get(b, still)) for b in self.bones])
        right = np.array([np.array(flip @ self.move.get(b, still) @ flip) for b in self.bones])
        m = np.where((p[:, 0] >= 0)[:, None, None], np.einsum("nb,bij->nij", w, left), np.einsum("nb,bij->nij", w, right))
        q = np.linalg.solve(m[:, :3, :3], (p - m[:, :3, 3])[:, :, None])[:, :, 0]
        k = np.einsum("nji,nj->ni", m[:, :3, :3], n)               # a normal goes back by the transpose
        k /= np.linalg.norm(k, axis=1)[:, None]
        for a, b, c, s in zip(q, k, w, p[:, 0]):
            tag = "_L" if s >= 0 else "_R"
            self.known[layer].append((Vector(a), Vector(b), {b + tag * (b not in MIDDLE): x for b, x in zip(self.bones, c) if x}))
        self.tree.pop(layer, None)
        return q, k

    def near(self, co, layer="cloth"):
        """(place, normal, weights) of the known point closest to co, in the rest pose. What lies on the cloth is a layer of its
        own, because a hanging arm touches the side and its points would be mistaken for those of the trunk."""
        if layer not in self.tree:
            tree = self.tree[layer] = KDTree(len(self.known[layer]))
            for i, k in enumerate(self.known[layer]):
                tree.insert(k[0], i)
            tree.balance()
        return self.known[layer][self.tree[layer].find(co)[1]]

    def lay(self, points, out):
        """Moves points near the trunk to `out` metres above the cloth, then to the rest pose."""
        p = so.settle(self.field, points, out)
        return self.rest(p, so.slope(self.field, p)[0], "laid")

    def surface(self, waist, collar, cell, cuff=-.012):
        """The whole skin from waist to collar and down to the cuffs, with the arms held out: points, normals, faces."""
        reach = np.abs([self.s, self.e, self.w]).max(0) + .09
        v, n, q = so.carve(self.field, (-reach[0], min(self.w[1], -.12) - .07, min(waist - .03, self.w[2] - .07)), (reach[0], .19, collar + .05), cell)
        d = (self.w - self.e) / self.lower
        past = (np.column_stack([np.abs(v[:, 0]), v[:, 1:]]) - self.w) @ d
        arm = self.arm(v)[0] < .02
        ok = ((v[:, 2] > waist) | arm) & (v[:, 2] < collar + .010) & ~(arm & (past > cuff))
        q = q[ok[q].all(1)]
        q = q[so.whole(q, len(v))]                                      # no pockets closed in between the muscles
        used = np.unique(q)
        new = -np.ones(len(v), int)
        new[used] = np.arange(len(used))
        v = v[used]
        v[:, 2] = np.where(v[:, 2] > collar, collar, v[:, 2])          # an even edge under the collar
        return v, n[used], new[q]

    def hang(self, v, n, q, cuts=None):
        """Lets the arms of such a skin hang. Weights are evened out along it first, so neighbours never part.
        cuts: (a, b, t) of points to add between two others."""
        w, count = self.loose(v), np.zeros(len(v))
        ring = np.concatenate([q[:, [i, (i + 1) % 4]] for i in range(4)] + [q[:, [(i + 1) % 4, i]] for i in range(4)])
        np.add.at(count, ring[:, 0], 1)
        for _ in range(self.even):
            total = np.zeros_like(w)
            np.add.at(total, ring[:, 0], w[ring[:, 1]])
            w = w * .4 + total / count[:, None] * .6
        if cuts:
            a, b, t = cuts
            v, n, w = (np.concatenate([x, x[a] + (x[b] - x[a]) * t[:, None]]) for x in (v, n, w))
        return self.rest(v, n, w=few(w))[0]

    def skin(self, waist, collar, cell):
        """The same in the rest pose: points, faces."""
        v, n, q = self.surface(waist, collar, cell)
        return [tuple(x) for x in self.hang(v, n, q)], [tuple(int(i) for i in f) for f in q]
