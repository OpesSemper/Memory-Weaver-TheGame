"""Rigs and animates the villager, a heavier adult built from the partner's parts. Same options as export_partner.py.

  blender --background --factory-startup --python Tools/Blender/anime/export_villager.py -- --tex <dir> [--fbx <dir>] [--sheet <dir>]
"""
import argparse
import os
import sys

import bpy
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_partner as bp  # noqa: E402
import clips  # noqa: E402
import export_partner as ep  # noqa: E402
import motion  # noqa: E402
import mw_anime as mw  # noqa: E402

COLORS = {"Skin": (232, 190, 158), "Hair": (104, 70, 48), "Eye": (122, 88, 58), "ClothMain": (112, 112, 74), "ClothTrim": (142, 82, 56)}
HEIGHT = 1.76

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--tex", required=True)
    ap.add_argument("--fbx")
    ap.add_argument("--sheet")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    mw.TEX = os.path.abspath(a.tex)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = motion.FPS
    ep.S, ep.E, ep.W, ep.TALL = bp.SHOULDER["V"], bp.ELBOW["V"], bp.WRIST["V"], HEIGHT / ep.BASE
    ep.LIMBS[:3] = [("UpperArm", "Chest", ep.S, ep.E), ("Forearm", "UpperArm", ep.E, ep.W), ("Hand", "Forearm", ep.W, ep.W + (ep.W - ep.E).normalized() * .09)]
    root, obs, rig = ep.make(bodies="V", faces=("V",), hairs=("04",), colors=COLORS)
    rig.name = rig.data.name = "RIG_Villager"
    for o in obs:
        o.name = o.data.name = o.name.replace("PC_", "SM_Villager_").replace("_V_", "_").replace("_01_", "_").replace("_04_", "_")
    m = motion.Mover(rig, foot=.10 * ep.TALL, knee=.065 * ep.TALL)
    clips.villager(m)
    print("TRIS", bp.tris(obs), "OBJECTS", [o.name for o in obs], "ACTIONS", len(bpy.data.actions))
    if a.sheet:
        os.makedirs(a.sheet, exist_ok=True)
        ep.sheet(a.sheet, rig, m, None, [("Idle", (0,)), ("Walk", (16,)), ("SitTie", (0,)), ("Shout", (40,))])
        bpy.context.scene.frame_set(0)
        rig.animation_data.action = bpy.data.actions["Idle"]
        rig.animation_data.action_slot = rig.animation_data.action.slots[0]
        bpy.context.scene.frame_set(1)
        mw.camera((-1.6, -4, 1.7), (0, 0, 1.62), ortho=.62)
        mw.shoot(os.path.join(a.sheet, "head.png"))
        mw.camera((0, -4, .9), (0, 0, .9), ortho=2.0)
        mw.shoot(os.path.join(a.sheet, "front.png"))
    if a.fbx:
        os.makedirs(a.fbx, exist_ok=True)
        rig.animation_data.action = None
        for pb in rig.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
        motion.export(os.path.join(a.fbx, "CH_Villager.fbx"), rig, obs)
