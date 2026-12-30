"""Writes the muscles of a body as a table for the game, which moves them itself (Game/Assets/MemoryWeaver/Runtime/Game/Flesh.cs).

  blender --background --factory-startup --python Tools/Blender/anime/export_muscles.py -- --out <Game/Assets/MemoryWeaver/Art/Characters>

One file per model, left side only, in the game's axes and at the size of the model.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def write(path, flesh, grown):
    """flesh: the muscles.Muscles a rig was built with. grown: how much that rig was scaled afterwards."""
    def place(v, scale=1.0):
        return dict(zip("xyz", (round(c * scale, 5) for c in (-v.x, v.z, -v.y))))
    rows = [{"group": m.group, "lead": m.lead, "volume": round(m.volume * 1e6, 2), "tendon": [round(t * grown, 5) for t in m.tendon], "outward": place(m.outward),
             "points": [{"bone": bone, "at": place(p, grown)} for bone, p in m.points]} for m in flesh.all]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"muscles": rows}, f, indent=1)
        f.write("\n")
    print("MUSCLES", os.path.basename(path), len(rows))


if __name__ == "__main__":
    import build_partner as bp
    out = sys.argv[sys.argv.index("--out") + 1]
    write(os.path.join(out, "PC_Partner_Muscles.json"), bp.flesh("A"), 1.72 / bp.HEIGHT)
    write(os.path.join(out, "CH_Villager_Muscles.json"), bp.flesh("V"), 1.76 / bp.HEIGHT)
