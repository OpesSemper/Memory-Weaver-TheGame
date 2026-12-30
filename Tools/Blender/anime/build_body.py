"""A body of bones and muscles in training clothes: the pattern for people and for races built like people.

  blender --background --factory-startup --python Tools/Blender/anime/build_body.py -- --tex <dir> [--sheet <dir>] [--fbx <dir>] [--poses Curl:q+Squat:s]
      [--name Body] [--height 1.72] [--mass 1] [--girth 1] [--arm 1] [--reach 1]

--sheet writes every pose twice, with skin and without (see muscle_view.py); --fbx the rigged body with the partner's clips.
mass is the size of the muscles, girth the width of the trunk, arm the length of the arms, each 1 for a person. reach: see anatomy.girdle.
"""
import argparse
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anatomy  # noqa: E402
import build_partner as bp  # noqa: E402
import clips  # noqa: E402
import export_partner as ep  # noqa: E402
import motion  # noqa: E402
import muscle_view  # noqa: E402
import muscles as mu  # noqa: E402
import mw_anime as mw  # noqa: E402
import solid as so  # noqa: E402
import upper_body as ub  # noqa: E402

# rib cage and pelvis without the muscles on them: height, half width, half depth, centre y, squareness
FRAME = [(.862, .098, .070, .016, 2.0), (.900, .122, .082, .014, 2.1), (.960, .118, .080, .012, 2.2), (1.030, .110, .070, .008, 2.2), (1.090, .096, .070, .004, 2.2),
         (1.160, .106, .078, .004, 2.3), (1.250, .124, .088, .004, 2.3), (1.320, .122, .080, .010, 2.2), (1.370, .102, .062, .018, 2.1), (1.410, .074, .050, .022, 2.0),
         (1.450, .050, .047, .021, 2.0), (1.490, .047, .047, .019, 2.0), (1.560, .046, .047, .017, 2.0)]
SLEEVE = [(0, .042), (.3, .042), (.56, .036), (.66, .040), (.85, .030), (1, .026), (1.1, .026)]       # only to tell arm from trunk
SOFT, SKIN = .016, .0035                         # how far furrows are filled, and skin with what lies under it
GRIP = .85


class Body(ub.UpperBody):
    """The whole body as one skin, neck to toes, hands left out."""
    plain, even, belt = ub.BONES + ("Thigh", "Shin", "Foot"), 6, (-2, -1)
    flank = .024
    fans = {"Trapezius": .3, "Pectoral": .7, "Latissimus": .6, "DeltoidMuscle": .7}

    def __init__(self, shoulder, legs, height, mass=1.0, girth=1.0):
        self.joints, self.legs, self.k = shoulder, [np.array(p) for p in legs], height / 1.72
        cuts = [(z, w * (girth + (1 - girth) * mw.smooth((z - 1.36) / .08)), d, y, e) for z, w, d, y, e in FRAME]
        super().__init__(cuts, SLEEVE, shoulder, (shoulder.s, shoulder.e, shoulder.w), girth, mu.Muscles(shoulder, legs, height, mass, girth), GRIP)

    def field(self, p):
        q, k = np.column_stack([np.abs(p[:, 0]), p[:, 1:]]), self.k
        H, K, A = self.legs
        line = lambda a, b, r: so.limb(q, a, b)[0] - r                                       # noqa: E731
        d = self.trunk(p)
        flesh, _ = self.muscles.near(q, self.move, SOFT * k)
        def thin(a, b, ra, rb):                                                             # noqa: E306
            e, t = so.limb(q, a, b)
            return e - (ra + (rb - ra) * t)
        side = np.array((1, 0, 0)) * k
        at = lambda bone, v: np.array(self.move[bone] @ v)                                   # noqa: E731
        j = self.joints
        collar, roof = at("Clavicle", j.inner), at("Clavicle", j.outer)
        blade = at("Scapula", j.outer + Vector((-.082, .054, -.030)) * k)
        for b in (thin(collar, roof, .011 * k, .013 * k), thin(blade, roof, .010 * k, .015 * k), line(self.s, self.s, .034 * k), line(roof, self.s, .022 * k),
                  line(j.inner + Vector((.022, .064, .046)) * k, at("Clavicle", j.outer + Vector((-.048, .004, -.012)) * k), .027 * k),
                  thin(self.s, self.e, .024 * k, .021 * k), line(self.e - side * .013, self.e + side * .010, .024 * k), thin(self.e, self.w, .023 * k, .014 * k),
                  thin(self.w - (self.w - self.e) * .10 - side * .006, self.w + side * .004, .015 * k, .0165 * k),
                  thin(H, K, .040 * k, .034 * k), thin(H + (.030 * k, .004 * k, .040 * k), H + (.038 * k, .004 * k, -.040 * k), .024 * k, .029 * k),
                  thin(H + (.038 * k, .004 * k, -.040 * k), (H + K) / 2 + (.020 * k, 0, 0), .029 * k, .030 * k), line(K + (0, -.006 * k, .012 * k), K + (0, -.008 * k, -.026 * k), .043 * k), thin(K, A, .034 * k, .026 * k),
                  line(A + side * -.008, A + side * .008, .029 * k), line(A + (0, .034 * k, -.062 * k), A + (0, .010 * k, -.055 * k), .034 * k),
                  thin(A + (0, .0, -.040 * k), A + (.014 * k, -.105 * k, -.074 * k), .036 * k, .024 * k), thin(A + (.004 * k, -.06 * k, -.070 * k), A + (.020 * k, -.140 * k, -.080 * k), .034 * k, .017 * k)):
            flesh = so.melt(flesh, b, SOFT * k * 1.3)
        d = so.melt(d, flesh, .020 * k) - SKIN * k
        return np.maximum(d, -p[:, 2])                                                       # flat soles

    def share(self, p):
        w = super().share(p)
        H, K, A = self.legs
        z, y, x, k = p[:, 2], p[:, 1], np.abs(p[:, 0]), self.k
        # a leg starts at a line from the crotch up to the outer hip, lower at the back
        line = H[2] - .030 * k + (x - H[0]) * .55 - np.maximum(y - H[1], 0) * .55
        thigh = np.maximum(so.step(.055 * k, -.060 * k, z - line) * so.step(-.001, .024 * k, x), so.step(H[2] - .060 * k, H[2] - .110 * k, z)) * (w[:, 0] > .5)
        shin, foot = so.step(K[2] + .048 * k, K[2] - .048 * k, z), so.step(A[2] + .030 * k, A[2] - .030 * k, z)
        hips = w[:, 0].copy()
        w[:, 0] *= 1 - thigh
        return np.column_stack([w, hips * thigh * (1 - shin), hips * thigh * shin * (1 - foot), hips * thigh * shin * foot])


def suit(p):
    """How far inside the training clothes a point lies, in metres, with the arms held out: a sleeveless top and shorts."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    hem = z - .705
    sides = .112 + .070 * so.step(1.275, 1.225, z) - x
    neck = np.sqrt(x ** 2 + ((y + .030) * .8) ** 2 + (z - 1.478) ** 2) - .088
    return np.minimum(np.minimum(hem, sides + (z < 1.02) * .5), np.where(z > 1.36, np.minimum(neck, 1.505 - z), 1))


def hem(v, n, q, inside):
    """Cuts a skin along the edge of a garment. inside(points): how deep they lie in it. Returns the points, the faces in and out of
    it, and the points added on cut edges as (a, b, t)."""
    d = inside(v)
    g = np.stack([inside(v + o) - inside(v - o) for o in np.eye(3) * 1e-3], 1) / 2e-3
    g -= n * (g * n).sum(1)[:, None]
    move = g * (d / np.maximum((g * g).sum(1), .2))[:, None]
    near = np.linalg.norm(move, axis=1) < .0030                                              # those beside it slide onto it
    v = np.where(near[:, None], v - move, v)
    d = np.where(near, 0, d)
    new, cuts, sides = {}, [], ([], [])
    for r in q:
        for side, sign in zip(sides, (1, -1)):
            if (d[r] * sign <= 0).all() and (sign < 0 or (d[r] < 0).any()):
                continue
            face = []
            for a, b in zip(r, np.roll(r, -1)):
                if d[a] * sign >= 0:
                    face.append(int(a))
                if d[a] * d[b] < 0:
                    key = (min(a, b), max(a, b))
                    if key not in new:
                        new[key] = len(v) + len(cuts)
                        cuts.append((*key, d[key[0]] / (d[key[0]] - d[key[1]])))
                    face.append(new[key])
            if len(face) > 2:
                side.append(tuple(face))
    a, b, t = zip(*cuts)
    return v, sides[0], sides[1], (np.array(a), np.array(b), np.array(t))


def make(name, height=1.72, mass=1.0, girth=1.0, arm=1.0, reach=1.0, face="01", hair="01", colors=None):
    """The rigged body: objects, rig and the Body. Its joints are the partner's, with the arms made longer or shorter."""
    colors = {"ClothMain": (92, 108, 146), **(colors or {})}
    mats = bp.materials(colors, "_" + name)
    s, e, w = bp.joints("A")
    S = Vector((s.x * (1 + (girth - 1) * .8), s.y, s.z))
    E, W = S + (e - s) * arm, S + (w - s) * arm
    shoulder = anatomy.Shoulder(S, E, W, bp.HEIGHT, reach)
    body = Body(shoulder, bp.LEGS, bp.HEIGHT, mass, girth)
    v, n, f = body.surface(-1, 1.525, .0105, cuff=.006)
    v, cloth, bare, cuts = hem(v, n, f, suit)
    p = body.hang(v, n, f, cuts)
    parts = {"Skin": mw.Part(), "ClothMain": mw.Part(), "Hands": mw.Part()}
    for slot, faces in (("Skin", bare), ("ClothMain", cloth)):
        part, used = parts[slot], sorted({i for r in faces for i in r})
        new = {i: k for k, i in enumerate(used)}
        part.v, part.f = [tuple(p[i]) for i in used], [tuple(new[i] for i in r) for r in faces]
        bp.mark(part, 0, bp.CLOTH)
    bp.hands(parts["Hands"], E, W, 1.12, 1.0)
    obs = []
    for slot, part in parts.items():
        slot_ = "Skin" if slot == "Hands" else slot
        part.uv = [[(.5, .5) if slot == "ClothMain" else bp.swatch(bp.SKIN, "skin")(None)] * len(r) for r in part.f]
        ob = part.build(f"{name}_{slot}", mats[slot_], outline=.0015, line=tuple(int(x * bp.LINE[slot_]) for x in colors.get(slot_, bp.DEFAULT[slot_])))
        if slot != "Hands":
            bp.keep_normals(ob, body)
        obs.append(ob)
    head = bp.make(f"{name}_Face", bp.face(face), mats, colors) + bp.make(f"{name}_Hair", bp.hair(hair), mats, colors)
    rig = motion.skeleton("RIG_" + name, ep.SPINE, [*shoulder.bones(), *ep.LEGS, *body.muscles.bones()])

    def weights(o, co, zone):
        return {"Head": 1} if o in head else {"Hand_" + "RL"[co.x > 0]: 1} if zone == bp.HAND else body.near(co)[2]
    motion.bind(rig, obs + head, weights)
    grow = Matrix.Scale(height / bp.HEIGHT, 4)
    for o in (*obs, *head, *(c for o in obs + head for c in o.children), rig):
        o.data.transform(grow)
    return obs, head, rig, body


P = motion.pose
POSES = {"Rest": P(), "Curl": P(ForeR=(-135, 0, 0), ForeL=(-135, 0, 0), ArmR=(0, 0, 14), ArmL=(0, 0, -14)),
         "Flex": P(ArmR=(0, 0, 95), ArmL=(0, 0, -95), ForeR=(0, 0, 115), ForeL=(0, 0, -115)),
         "Out": P(ArmR=(0, 0, 45), ArmL=(0, 0, -45)), "Up": P(ArmR=(0, 0, 150), ArmL=(0, 0, -150)), "Front": P(ArmR=(-90, 0, 0), ArmL=(-90, 0, 0)),
         "Squat": P((0, -.3, 0), Chest=(30, 0, 0), LegR=(-85, 10, 0), LegL=(-85, -10, 0), ShinR=(95, 0, 0), ShinL=(95, 0, 0), ArmR=(-70, 0, 0), ArmL=(-70, 0, 0)),
         "Overhead": clips.OVERHEAD, "Cleave": clips.CLEAVE}
VIEWS = {"f": (0, -4), "b": (0, 4), "q": (-2.6, -3), "s": (-4, 0), "bq": (-2.6, 3)}


def pictures(out, shots, obs, rig, mover, body, size):
    """shots: pose:view, or pose:view:near for the upper body only."""
    sc = mw.scene((560, 760), samples=8)
    for shot in shots:
        name, view, *near = shot.split(":")
        if name not in bpy.data.actions:
            mover.clip(name, 1, lambda t: POSES[name])
        act = bpy.data.actions[name]
        rig.animation_data.action, rig.animation_data.action_slot = act, act.slots[0]
        sc.frame_set(0)
        mw.camera((*VIEWS[view], 1.1), (0, 0, 1.25 if near else 1.0), ortho=1.45 if near else 2.2)
        path = os.path.join(out, f"{name}_{view}")
        mw.shoot(path + ".png")
        inside = muscle_view.draw(rig, body, size)
        skin = [c for o in obs if "Hands" not in o.name for c in (o, *o.children)]
        for o in skin:
            o.hide_render = True
        mw.shoot(path + "_muscles.png")
        for o in skin:
            o.hide_render = False
        for o in [c for o in inside for c in (*o.children, o)]:
            bpy.data.objects.remove(o)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--tex", required=True)
    ap.add_argument("--sheet")
    ap.add_argument("--fbx")
    ap.add_argument("--poses", default="Rest:q+Curl:q+Flex:f+Up:b+Squat:s+Cleave:q")
    ap.add_argument("--name", default="Body")
    for what, usual in (("height", 1.72), ("mass", 1), ("girth", 1), ("arm", 1), ("reach", 1)):
        ap.add_argument("--" + what, type=float, default=usual)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    mw.TEX = os.path.abspath(a.tex)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = motion.FPS
    obs, head, rig, body = make(a.name, a.height, a.mass, a.girth, a.arm, a.reach)
    size = a.height / bp.HEIGHT
    mover = motion.Mover(rig, foot=.10 * size, knee=.065 * size, muscles=body.muscles, grown=size)
    print("TRIS", bp.tris(obs + head), "BONES", len(rig.data.bones))
    if a.sheet:
        os.makedirs(a.sheet, exist_ok=True)
        pictures(a.sheet, a.poses.split("+"), obs, rig, mover, body, size)
        for act in [x for x in bpy.data.actions]:
            bpy.data.actions.remove(act)
    if a.fbx:
        os.makedirs(a.fbx, exist_ok=True)
        clips.partner(mover)
        rig.animation_data.action = None
        for pb in rig.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
        bp.shade_for_game(obs)
        motion.export(os.path.join(a.fbx, f"CH_{a.name}.fbx"), rig, obs + head)
