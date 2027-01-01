"""Rigs and animates the partner, writes the FBX files for the game and, on request, pictures of the clips.

  blender --background --factory-startup --python Tools/Blender/anime/export_partner.py -- --tex <dir> [--fbx <dir>] [--sheet <dir>]
"""
import argparse
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anatomy  # noqa: E402
import build_partner as bp  # noqa: E402
import clips  # noqa: E402
import motion  # noqa: E402
import muscles  # noqa: E402
import mw_anime as mw  # noqa: E402
from motion import ramp  # noqa: E402

BASE = bp.HEIGHT                            # height of the model as built, hair included
TALL = 1.72 / BASE
W = bp.joints("A")[2]
SPINE = [("Hips", None, (0, .012, .930), (0, .012, 1.030)), ("Spine", "Hips", (0, .012, 1.030), (0, .010, 1.180)), ("Chest", "Spine", (0, .010, 1.180), (0, .022, 1.430)),
         ("Neck", "Chest", (0, .022, 1.430), (0, .020, 1.500)), ("Head", "Neck", (0, .020, 1.500), (0, .012, 1.700))]
HIP, KNEE, ANKLE = bp.LEGS
LEGS = [("Thigh", "Hips", HIP, KNEE), ("Shin", "Thigh", KNEE, ANKLE), ("Foot", "Shin", ANKLE, Vector((.128, -.100, .020)))]
GRIP = .7                                   # trousers lie closer to the muscles than a coat


def limbs(kind):
    """Every bone of the left side for a body of this kind, muscles last."""
    return [*anatomy.Shoulder(*bp.joints(kind), BASE).bones(), *LEGS, *bp.flesh(kind).bones()]


def weights(o, co, zone):
    name = o.name
    s = "_L" if co.x > 0 else "_R"
    z = co.z
    if "Face" in name or "Hair" in name:
        return {"Head": 1}
    if zone == bp.HAND:
        return {"Hand" + s: 1}
    if "Body" in name:
        a, b = ramp(z, 1.40, 1.45), ramp(z, 1.47, 1.53)
        return {"Chest": 1 - a, "Neck": a * (1 - b), "Head": a * b}
    if zone in (bp.CLOTH, bp.LAID):
        return bp.upper(name.split("_")[3][0]).near(co, "cloth" if zone == bp.CLOTH else "laid")[2]
    if zone == bp.SLEEVE:
        return {"Forearm" + s: 1}
    if zone == bp.FOOT:
        a = ramp(-z, -.175, -.115)
        return {"Shin" + s: 1 - a, "Foot" + s: a}
    if zone == bp.LEG:
        a, b = ramp(-z, -.945, -.830), anatomy.below_knee(co, KNEE + Vector((0, 0, .008)))
        return {"Hips": 1 - a, "Thigh" + s: a * (1 - b), "Shin" + s: a * b}
    if zone == bp.RIGID:
        return {"Hips": .6, "Spine": .4} if z > 1.02 else {"Hips": 1}
    a, b = ramp(z, .97, 1.07), ramp(z, 1.10, 1.23)
    w = {"Hips": 1 - a, "Spine": a * (1 - b), "Chest": a * b}
    if z < 1.0:                     # the skirt follows the legs, more so toward the hem
        k, left = ramp(-z, -.99, -.76), ramp(co.x, -.09, .09)
        w = {"Hips": 1 - k, "Thigh_L": k * left, "Thigh_R": k * (1 - left)}
    return w


def make(**kw):
    root, obs = bp.build(**kw)
    kind = kw.get("bodies", "A")[0]
    rig = motion.skeleton("RIG_Partner", SPINE, limbs(kind))
    motion.bind(rig, obs, muscles.gripped(weights, bp.flesh(kind), GRIP, lambda o, zone: zone == bp.LEG))
    grow = Matrix.Scale(TALL, 4)            # the game's partner is 1.72 m
    for o in (*obs, *(c for o in obs for c in o.children), rig):
        o.data.transform(grow)
    return root, obs, rig


def held_sword(mats):
    """The sword as the game holds it: grip across the palm, blade along the hand's forward axis."""
    ob = bp.sword().build("SM_Sword", mats["Fixed"], outline=.0012, line=(60, 56, 66))
    return ob


def grip(rig, mover, sword):
    """Moves the sword to the right hand of the current frame."""
    pb = rig.pose.bones["Hand_R"]
    turn = pb.matrix.to_3x3() @ mover.rest["Hand_R"].transposed() @ mover.align["Hand_R"].transposed()
    palm = Vector((-W.x + .020, W.y - .004, W.z - .062)) * TALL
    at = pb.matrix @ (rig.data.bones["Hand_R"].matrix_local.inverted() @ palm)
    sword.matrix_world = Matrix.Translation(at) @ turn.to_4x4()


def sheet(out, rig, mover, sword, clip_frames, tag=""):
    """One picture per clip: chosen frames side by side."""
    sc = bpy.context.scene
    mw.scene((360, 420), samples=8)
    mw.camera((-2.6, -3.6, 1.25), (0, 0, .86), ortho=2.15)
    for name, frames in clip_frames:
        rig.animation_data.action = bpy.data.actions[name]
        rig.animation_data.action_slot = bpy.data.actions[name].slots[0]
        for f in frames:
            sc.frame_set(f)
            if sword:
                grip(rig, mover, sword)
            mw.shoot(os.path.join(out, f"{tag}{name}_{f:03d}.png"))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--tex", required=True)
    ap.add_argument("--fbx")
    ap.add_argument("--sheet")
    ap.add_argument("--only", default="", help="body, face and hair to build, such as A:01:01, for quick pictures")
    ap.add_argument("--clips", default="", help="pictures of these only, such as Run:0,10+Kneel:30")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    mw.TEX = os.path.abspath(a.tex)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = motion.FPS
    pick = a.only.split(":") if a.only else None
    root, obs, rig = make(**(dict(bodies=pick[0], faces=(pick[1],), hairs=(pick[2],)) if pick else {}))
    m = motion.Mover(rig, foot=.10 * TALL, knee=.065 * TALL, muscles=bp.flesh("A"), grown=TALL)
    clips.partner(m)
    sword = held_sword({"Fixed": bpy.data.materials["M_Fixed"]})
    print("TRIS", bp.tris(obs), "OBJECTS", len(obs), "ACTIONS", len(bpy.data.actions))
    if a.sheet:
        os.makedirs(a.sheet, exist_ok=True)
        chosen = [(c.split(":")[0], [int(f) for f in c.split(":")[1].split(",")]) for c in a.clips.split("+") if c]
        sheet(a.sheet, rig, m, sword, chosen or [("Idle", (0,)), ("Guard", (0,)), ("Walk", (0, 16)), ("Run", (0, 10)), ("Attack1", (2, 10, 13)), ("Attack2", (4, 10, 13)),
                                       ("Attack3", (8, 17, 22)), ("Dodge", (8,)), ("Hurt", (6,)), ("Reach", (21,)), ("Kneel", (30,))])
    if a.fbx:
        os.makedirs(a.fbx, exist_ok=True)
        sword.matrix_world = Matrix.Identity(4)
        motion.export(os.path.join(a.fbx, "SM_Sword.fbx"), None, [sword])
        rig.animation_data.action = None
        for pb in rig.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
        bp.shade_for_game(obs)
        motion.export(os.path.join(a.fbx, "PC_Partner.fbx"), rig, obs)
