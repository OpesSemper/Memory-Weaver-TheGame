"""Paints the partner's textures. They are near white, so the game multiplies them by the colour the player picks.

  python Tools/Blender/anime/paint_partner.py <texture folder>
"""
import os
import sys

import numpy as np

# One swatch per fixed colour, in a row. build_partner.py looks them up by position in this dict.
FIXED = {"white": (246, 246, 250), "lash": (44, 34, 42), "lip": (150, 84, 80), "glint": (255, 255, 255), "trousers": (74, 70, 80),
         "boot": (92, 66, 52), "bootcuff": (122, 90, 68), "sole": (46, 38, 38), "leather": (104, 72, 52), "brass": (206, 164, 92),
         "steel": (206, 212, 224), "grip": (62, 46, 44), "scabbard": (58, 50, 58), "shirt": (238, 232, 224), "eyeshade": (196, 198, 214), "linen": (204, 186, 158)}
SKIN = {"skin": (255, 255, 255), "inner": (222, 186, 178), "nose": (226, 190, 178)}


def swatches(table):
    row = np.array(list(table.values()), np.uint8)
    return np.repeat(np.repeat(row[None], 8, 0), 8, 1)


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def iris(n=128):
    y, x = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    r = np.hypot(x, y)
    v = 0.50 + 0.50 * smooth(y, -0.5, 0.75)                       # dark under the lid, bright at the bottom
    v = v * (1 - 0.72 * smooth(r, 0.80, 0.92))                    # ring
    v = v * (1 - 0.82 * (1 - smooth(np.hypot(x / 0.36, (y + 0.04) / 0.42), 0.86, 1.06)))   # pupil
    return np.repeat((np.clip(v, 0, 1) * 255).astype(np.uint8)[..., None], 3, 2)


def hair(w=512, h=512):
    """u runs across a lock, v from the root (bottom of the image) to the tip."""
    rng = np.random.default_rng(4)
    v = 1 - np.arange(h)[:, None] / (h - 1)
    u = np.arange(w)[None] / w
    strands = sum(np.sin(2 * np.pi * (u * f + p)) * a for f, p, a in ((9, .1, .5), (17, .6, .3), (31, .3, .2)))
    tone = 0.90 - 0.10 * smooth(v, 0.55, 1.0) - 0.07 * (1 - smooth(v, 0.0, 0.22)) + 0.012 * strands
    edge = np.exp(-(np.minimum(np.abs(u - .60), np.minimum(u, 1 - u)) / .055) ** 2)      # locks separate where their sides fall away
    tone = tone - 0.17 * edge * smooth(v, 0.10, 0.45)
    jag = 0.012 * np.interp(np.arange(w), np.arange(0, w + 16, 8), rng.uniform(-1, 1, w // 8 + 2))[None]
    band = smooth(v, 0.330 + jag, 0.345 + jag) * (1 - smooth(v, 0.395 + jag * 2, 0.410 + jag * 2))
    tone = tone + (1.0 - tone) * band
    return np.repeat((np.clip(tone, 0, 1) * 255).astype(np.uint8)[..., None], 3, 2)


def cloth(w=512, h=512):
    """Soft vertical folds. u runs round the body, v from the top (1) to the hem (0)."""
    u, v = np.arange(w)[None] / w, 1 - np.arange(h)[:, None] / (h - 1)
    wave = np.sin(2 * np.pi * (6 * u + 0.18 * np.sin(5 * v)))
    fold = smooth(wave, 0.72, 0.86) * (1 - smooth(v, 0.30, 0.62))
    tone = 0.97 - 0.11 * fold - 0.05 * (1 - smooth(v, 0.0, 0.35))
    return np.repeat((np.clip(tone * np.ones((h, w)), 0, 1) * 255).astype(np.uint8)[..., None], 3, 2)


if __name__ == "__main__":
    from PIL import Image      # Blender, which only reads the tables above, has no Pillow
    out = sys.argv[1]
    for name, img in (("Fixed", swatches(FIXED)), ("Skin", swatches(SKIN)), ("Iris", iris()), ("Hair", hair()), ("Cloth", cloth())):
        Image.fromarray(img).save(os.path.join(out, f"T_PC_{name}.png"))
