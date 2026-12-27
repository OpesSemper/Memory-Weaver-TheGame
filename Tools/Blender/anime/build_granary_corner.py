"""Look test: one corner of the granary with Eren standing in it. Scenery is stylised PBR, characters are cel shaded.

  blender -b -P build_granary_corner.py -- --tex <textures> --out <image.png> [--scale 0.5] [--blend <file>]
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_eren  # noqa: E402
import mw_anime as mw  # noqa: E402
import rig_eren  # noqa: E402
from scenery import beam, card, emit, lantern, light, pbr, planks, rnd, sack  # noqa: E402

LANTERN = Vector((-.62, -.34, 1.80))
ap = argparse.ArgumentParser()
ap.add_argument("--tex", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--scale", type=float, default=1.0)
ap.add_argument("--blend")
ap.add_argument("--close-only", action="store_true")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
mw.TEX = os.path.abspath(a.tex)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = mw.scene((int(2560 * a.scale), int(1440 * a.scale)), samples=48)
sc.render.film_transparent = False
sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.020, .026, .052, 1)

WALL, FLOOR = pbr("M_Granary_Wall", "T_Granary_Wall"), pbr("M_Granary_Floor", "T_Granary_Floor")
BEAM, SACK = pbr("M_Granary_Beam", "T_Granary_Beam"), pbr("M_Granary_Sack", "T_Granary_Sack")
CORD = pbr("M_Granary_Cord", color=(150, 104, 62), rough=.9)
IRON = pbr("M_Lantern_Iron", color=(92, 84, 82), metallic=.9, rough=.42)
BRASS = pbr("M_Lantern_Brass", color=(214, 160, 84), metallic=1.0, rough=.28)

X0, X1, TOP = -2.5, 4.2, 3.0
planks("SM_Wall_Back", (X0, 0, 0), (X1 - X0, 0, 0), (0, 0, TOP), WALL)
planks("SM_Wall_Left", (X0, -6, 0), (0, 6, 0), (0, 0, TOP), WALL)
planks("SM_Floor", (X0, -6, 0), (X1 - X0, 0, 0), (0, 6, 0), FLOOR, 2.8, .28, joints=True)
GAP = (1.95, 2.75)                                   # opening in the loft that the moonlight falls through
planks("SM_Loft_L", (X0, 0, TOP), (GAP[0] - X0, 0, 0), (0, -6, 0), WALL, 2.0)
planks("SM_Loft_R", (GAP[1], 0, TOP), (X1 - GAP[1], 0, 0), (0, -6, 0), WALL, 2.0)
for i, x in enumerate((X0 + .12, .62, 3.2)):
    beam(f"SM_Post_{i}", (x, -.12, 0), (x, -.12, TOP), .24, .22, BEAM, up=(0, 1, 0))
beam("SM_Plate", (X0, -.13, 2.52), (X1, -.13, 2.52), .28, .30, BEAM)
beam("SM_Sill", (X0, -.06, .09), (X1, -.06, .09), .14, .18, BEAM)
for i, y in enumerate((-1.25, -2.9)):
    beam(f"SM_Joist_{i}", (X0, y, 2.86), (X1, y, 2.86), .20, .24, BEAM)
beam("SM_Brace_L", (X0 + .20, -.13, 1.62), (X0 + 1.02, -.13, 2.44), .15, .16, BEAM, up=(0, 1, 0))
beam("SM_Brace_M", (.68, -.13, 1.62), (1.50, -.13, 2.44), .15, .16, BEAM, up=(0, 1, 0))

i = 0
for x, y, z, yaw, r, h, lie in (
        (1.35, -.58, 0, 1.45, .31, .92, True), (2.15, -.62, 0, 1.70, .31, .92, True), (2.95, -.55, 0, 1.5, .31, .92, True),
        (1.72, -.58, .36, 1.62, .30, .90, True), (2.52, -.58, .36, 1.48, .30, .90, True), (2.10, -.56, .71, 1.75, .29, .86, True),
        (-2.02, -.62, 0, .3, .29, .80, False), (-1.42, -.50, 0, 1.2, .27, .74, False), (-1.80, -1.22, 0, 2.2, .28, .76, False),
        (2.05, -1.42, 0, .5, .29, .78, False), (2.68, -1.62, 0, 1.9, .28, .74, False)):
    i += 1
    sack(f"SM_Sack_{i:02d}", SACK, CORD, (x, y, z), yaw, r, h, lie, seed=i)

root, obs = build_eren.build()
rig = rig_eren.rig(root, obs)
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
rig_eren.pose(rig, [
    ("Hips", Y, 2), ("Spine", Y, -4), ("Chest", Z, -5), ("Neck", X, 5), ("Head", Z, -9), ("Head", X, 9), ("Head", Y, -3),
    ("UpperArm_R", X, -16), ("UpperArm_R", Y, 5), ("Forearm_R", X, -86), ("Forearm_R", Z, 24), ("Forearm_R", "twist", 62), ("Hand_R", X, -10),
    ("UpperArm_L", X, 7), ("Forearm_L", X, -17), ("Hand_L", Y, 4),
    ("Thigh_L", Y, -3), ("Thigh_L", X, -5), ("Shin_L", X, 6), ("Thigh_R", X, 2)])
root.location, root.rotation_euler = (.40, -1.75, 0), (0, 0, math.radians(-16))
mw.light_characters(light=(1.0, .88, .73), shade=(.58, .49, .54), key=(-.75, -.80, .62), rim=(.20, .34, .72), rim_dir=(.95, .35, .15),
                    face=(-.50, -.86, -.10))

cam = mw.camera((-.12, -5.45, 1.10), (.02, -1.2, .97), lens=36)
lantern(LANTERN, IRON, BRASS)
card("FX_Glow", LANTERN + Vector((0, -.12, -.02)), cam, .95, emit("M_Glow", (255, 160, 70), .42, "T_Glow.png"))
card("FX_GlowCore", LANTERN + Vector((0, -.13, -.02)), cam, .20, emit("M_GlowCore", (255, 200, 120), .60, "T_Glow.png"))

light("LanternLight", "POINT", LANTERN + Vector((0, -.20, .02)), 46, (1.0, .56, .22), .06)
light("LanternOff", "AREA", (-2.1, -4.6, 2.3), 46, (1.0, .66, .38), .6, (.4, -1, .7))      # second lantern, out of frame
shaft = light("MoonShaft", "SPOT", (3.25, -2.3, 5.6), 3400, (.13, .34, 1.0), .04, (1.50, -1.15, .3))   # through the gap in the roof
shaft.data.spot_size, shaft.data.spot_blend = math.radians(20), .2
shaft.data.volume_factor = 14
light("MoonFill", "AREA", (4.0, -3.6, 2.4), 46, (.20, .34, 1.0), .8, (1.2, -.6, .5))

# haze that the lamp and the moonlight show up in: URP does this with fog cards or a volumetric pass
bpy.ops.mesh.primitive_cube_add(size=1, location=((X0 + X1) / 2, -3, 1.5), scale=(X1 - X0, 6, 3))
haze = bpy.context.object
haze.name = "FX_HazeVolume"
hm = bpy.data.materials.new("M_Haze")
hm.use_nodes = True
hm.node_tree.nodes.clear()
hs, ho = hm.node_tree.nodes.new("ShaderNodeVolumeScatter"), hm.node_tree.nodes.new("ShaderNodeOutputMaterial")
hs.inputs["Density"].default_value, hs.inputs["Anisotropy"].default_value = .022, .25
hm.node_tree.links.new(hs.outputs[0], ho.inputs["Volume"])
haze.data.materials.append(hm)
sc.eevee.volumetric_tile_size, sc.eevee.volumetric_samples = "4", 96
sc.eevee.use_volumetric_shadows = True
dust = mw.Part()
for _ in range(110):
    c, s_ = Vector((rnd.uniform(-1.6, 2.6), rnd.uniform(-2.3, -.4), rnd.uniform(.3, 2.5))), rnd.uniform(.0010, .0026)
    ax, az = cam.matrix_basis.to_3x3() @ Vector((s_, 0, 0)), cam.matrix_basis.to_3x3() @ Vector((0, s_, 0))
    dust.grid([[c - ax, c - az], [c + az, c + ax]], closed=False)
dust.build("FX_Dust", emit("M_Dust", (255, 214, 160), .9), outline=0).visible_shadow = False

# a strand of light over the open palm
bpy.context.view_layer.update()
palm = rig.matrix_world @ rig.pose.bones["Hand_R"].matrix @ Vector((0, .035, 0)) + Vector((0, 0, .03))
print("PALM", palm)
th = mw.Part()
pts = [palm + Vector((math.cos(t * 7 + 1) * (.016 + .050 * t) * (1 - t * .3), math.sin(t * 7 + 1) * .030, -.005 + .27 * t)) for t in [k / 60 for k in range(61)]]
mw.tube(th, pts, [(.0032 * math.sin(math.pi * min(k / 60 + .06, .99)) + .0004,) * 2 for k in range(61)], sides=8, front=(.01, -1, .02))
th.build("FX_Thread", emit("M_Thread", (255, 252, 244), 1.6), outline=0).visible_shadow = False
card("FX_ThreadGlow", palm + Vector((0, -.05, .11)), cam, .26, emit("M_ThreadGlow", (214, 226, 255), .26, "T_Glow.png"))
for o in bpy.data.objects:                       # the lantern's own parts must not black out its light
    if o.name.startswith("SM_Lantern"):
        o.visible_shadow = False
if a.blend:
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.blend))
mw.bloom()
if not a.close_only:
    mw.shoot(os.path.abspath(a.out))
FX = [o for o in bpy.data.objects if o.name.startswith("FX_")]
close = mw.camera((.78, -3.75, 1.30), (.05, -1.5, 1.24), lens=52)
for o in FX:
    if o.name not in ("FX_Thread", "FX_Dust", "FX_HazeVolume"):
        o.rotation_euler = close.rotation_euler
mw.shoot(os.path.abspath(a.out).replace(".png", "_close.png"))
