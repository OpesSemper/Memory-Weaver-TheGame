# Dressing a scene in twelve layers

Every outdoor scene is dressed in this order, one layer at a time, and looked at after each one. The order comes from a short GameSlash video that shows a scene by Astrocade; the scripts, models and numbers here are our own.

A layer that does not make the picture better on its own is changed or dropped before the next one starts.

| # | Layer | In this scene | In Unity |
|---|---|---|---|
| 0 | Blockout | Plain shapes, flat colour, final places | `StandInArt`, `DemoBuilder` |
| 1 | Models | Timber house, layered pines, uneven fence | FBX in place of the stand-ins |
| 2 | Surfaces | Wood, stone and roof textures shared with the granary | Toon material with a base map |
| 3 | Sky | Heavy clouds, open and bright toward the moon | `Sky.shader`: moon direction, lit cloud edge, far bank |
| 4 | Broken ground | Hills outside the fence, paving in rows. Walked ground stays flat, so colliders do not change | Mesh in place of the disc |
| 5 | Ground colour | Moss, dry grass, bare earth beside the path | World-space noise in the ground material |
| 6 | Edges | Grass and stones gather at the path, fence and walls | GPU instancing, no shadow casting |
| 7 | Lamp light | Moonlight goes down first, then warm pools with a short reach | Look values, one light per lit window |
| 8 | Air | Specks that show near a lamp | One particle system |
| 9 | Contact | Dark where things meet the ground | URP ambient occlusion; dust at the feet, grass that bends |
| 10 | Mist | Far things take the sky's colour, thin layer on the ground | Height and distance fog in the shaders |
| 11 | Lens | Lamps glow, far things soften a little | Bloom, light depth of field |
| 12 | Grade | Shadows to indigo, lights to amber | Shadows Midtones Highlights in the volume |

## What we learned

- Lamps look weak because the night around them is bright. Turning the moon down did more than turning the lamps up.
- Grass takes the colour and light of the ground under it. With its own shading it turns into black noise.
- Flat ground gets no rim light. At a low angle the whole surface turns lilac.
- Detail belongs at edges. The open middle stays calm, so a fight stays readable.
- Mist, blur and grading come last. They hide faults of the earlier layers, so those are fixed first.

## Making the pictures again

Needs Python 3.13 with `bpy==5.3.1 numpy scipy pillow OpenEXR`, and `git lfs pull` for the models.

```
for s in base models terrain dressed; do
  python build_village.py -- --art <repo>/Game/Assets/MemoryWeaver/Art --out <raw> --state $s --cam wide
done
python paint_layers.py <raw> <out> wide
```

`--cam play` is the game's own camera behind the player.

## Limits

- The pictures are made in Blender and numpy after the game's shaders. They are not screenshots of the game. Step 0 is a copy of the present scene, and the trees do not stand in exactly the same places.
- Nothing here has run in Unity, and its cost per frame is not measured.
- The new models have no FBX, LOD or collider yet.
