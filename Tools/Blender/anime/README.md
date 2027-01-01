# Anime character and scenery scripts

Every model is built from code, so any file here can be made again. Needs Blender 5.3 and a system Python with Pillow and numpy.

```
python paint_partner.py <tex>      python paint_eren.py <tex>      python paint_granary.py <tex>
blender -b --factory-startup -P export_partner.py  -- --tex <tex> --fbx <out>
blender -b --factory-startup -P export_eren.py     -- --tex <tex> --fbx <out>
blender -b --factory-startup -P export_villager.py -- --tex <tex> --fbx <out>
blender -b --factory-startup -P build_granary.py   -- --tex <tex> --fbx <out>
blender -b --factory-startup -P build_body.py      -- --tex <tex> --sheet <out>     a body with and without skin, to try proportions
```

## Rules for a new model

- Bodies and poses follow [ANATOMY.md](ANATOMY.md). Run `check_anatomy.py` after changing a skeleton or a clip.
- 1 unit is 1 m, origin on the floor, front toward -Y. Scenery is exported with its axes baked, so it has no root rotation in Unity.
- Blender (x, y, z) is Unity (-x, z, -y).
- Unity draws one side of a face and Blender both. Check a new model with back faces coloured before calling it done.
- Preview outlines are never exported. The game draws its own.

## Using the files in Unity

Checked in Unity 6000.7.1f1 with URP: scale 1, no root rotation, clips and lengths as listed. The shoulder, muscle, elbow and knee bones came later; the game has all of them since demo 0.6.0. Models changed after that have only been checked by importing the FBX into Blender again.

**Import.** Characters (`PC_*`, `CH_*`): Generic rig, animation on, normals imported, 4 bones per vertex. A clip is named `RIG_X|RIG_X|Clip`: keep the part after the last `|`. Loop Idle, Guard, Walk, Run, Worried, SitTie. Scenery (`SM_*`): no rig, no animation. `*_N.png` is a normal map, `*_M.png` is not sRGB, `T_PC_Fixed` and `T_PC_Skin` are swatches (point filter, no mips, no compression).

| File | Height | Triangles | Clips (60 fps, frames) |
|---|---|---|---|
| PC_Partner | 1.72 m | about 58k for one look, 136k in the file | Idle 180, Walk 64, Run 40, Guard 120, Attack1 30, Attack2 32, Attack3 48, Dodge 26, Hurt 25, Reach 21, Kneel 30 |
| CH_Eren | 1.53 m | 53k | Idle 180, Walk 58, Run 36, Cast 84, Worried 150, GiveHand 102 |
| CH_Villager | 1.76 m | 61k | Idle 200, Walk 66, SitTie 120, Shout 120 |

Clips play in place. All characters have the same 55 bones: 17 of the body (`Hips`, `Spine`, `Chest`, `Neck`, `Head`, and `UpperArm`, `Forearm`, `Hand`, `Thigh`, `Shin`, `Foot` with `_L` or `_R`) and 19 more on each side: `Clavicle`, `Scapula`, `Deltoid`, `UpperArmRoll`, `Elbow`, `Knee` and the 13 muscles listed in [ANATOMY.md](ANATOMY.md). Clips move them; those of the muscles have scale curves, so keep scale on when importing. Code that poses the bones itself has to move them too, as `Mover.shoulder`, `Mover.hinges` and `Mover.flex` in `motion.py` do. Without the first the shoulders stay down; without the second knees and elbows break, because their skin hangs on `Knee` and `Elbow`; without the third the muscles stay as they are at rest and nothing breaks. Unity's prefab pose is the first clip, not the bind pose.

**Partner's parts.** One renderer per part and colour slot: `PC_Body_A`, `PC_Face_01`, `PC_Hair_03`, `PC_Outfit_01_A`, then `_Skin`, `_Hair`, `_Eye`, `_ClothMain`, `_ClothTrim` or `_Fixed`. The outfit's letter follows the body. Set the picked colour as the material's base colour over `T_PC_Skin`, `T_PC_Hair`, `T_PC_Iris` or `T_PC_Cloth`; `_Fixed` stays white over `T_PC_Fixed`.

**Sword.** Child of `Hand_R`: local position (-0.0306, 0.0577, -0.0035), local rotation (-0.9953, -0.0233, -0.0937, 0.0110).

**Granary.** Same names and origins as the first set, with `SM_Granary_Door`, `SM_LanternBracket`, `SM_Notebook` added. Use URP/Lit: `_D` base map, `_N` normal, `_M` for metallic (R), occlusion (G) and smoothness (A). Lantern glass is transparent and glowing. A lantern hangs 5.21 m from the centre line, on the posts at z -8, -4, 0, 4, 8, with its bracket turned to the wall (yaw -90 on the +X side, 90 on the -X side). Turn off shadows on lanterns so they do not block their own light.
