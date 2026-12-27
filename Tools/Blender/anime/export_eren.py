"""Thins, rigs and animates Eren for the game and writes his FBX. Same options as export_partner.py.

  blender --background --factory-startup --python Tools/Blender/anime/export_eren.py -- --tex <dir> [--fbx <dir>] [--sheet <dir>]
"""
import argparse
import os
import sys

import bpy
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_eren as be  # noqa: E402
import clips  # noqa: E402
import export_partner as ep  # noqa: E402
import motion  # noqa: E402
import mw_anime as mw  # noqa: E402
import rig_eren as re_  # noqa: E402

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--tex", required=True)
    ap.add_argument("--fbx")
    ap.add_argument("--sheet")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    mw.TEX = os.path.abspath(a.tex)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = motion.FPS
    root, obs = be.build(game=True)
    rig = motion.skeleton("RIG_Eren", re_.BONES, re_.LIMBS)
    motion.bind(rig, obs, lambda o, co, zone: re_.weights(o.name.removeprefix("SM_Eren_"), co))
    m = motion.Mover(rig, foot=.10, knee=.055)
    clips.eren(m)
    print("TRIS", sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons), "OBJECTS", len(obs), "ACTIONS", len(bpy.data.actions))
    if a.sheet:
        os.makedirs(a.sheet, exist_ok=True)
        ep.sheet(a.sheet, rig, m, None, [("Idle", (0,)), ("Walk", (14,)), ("Run", (0, 9)), ("Cast", (12, 40)), ("Worried", (0,)), ("GiveHand", (40,))])
    if a.fbx:
        os.makedirs(a.fbx, exist_ok=True)
        rig.animation_data.action = None
        for pb in rig.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
        motion.export(os.path.join(a.fbx, "CH_Eren.fbx"), rig, obs)
