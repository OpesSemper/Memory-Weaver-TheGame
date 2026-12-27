"""Paints the granary look-test textures: hand-painted planks, timber, sackcloth and a lantern glow.

  python paint_granary.py <output folder>
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(12)


def noise(w, h, cx, cy, seed):
    """Smooth noise with cx by cy cells, 0..1."""
    r = np.random.default_rng(seed)
    a = Image.fromarray((r.random((max(cy, 2), max(cx, 2))) * 255).astype("uint8"))
    return np.asarray(a.resize((w, h), Image.BICUBIC), dtype="float32") / 255


def wood(name, size, planks, base, line, contrast=1.0):
    """Boards run along v. Tone in broad brush bands, then thin grain strokes, then inked seams."""
    w, h = size
    tone = np.zeros((h, w), "float32")
    edges = [0]
    for i in range(planks):
        edges.append(edges[-1] + 1 + rng.uniform(-.14, .14))
    edges = [int(e / edges[-1] * w) for e in edges]
    for i in range(planks):
        a, b = edges[i], edges[i + 1]
        pw = b - a
        t = rng.uniform(-.09, .09)
        broad = noise(pw, h, 4, 7, 100 + i) - .5
        streak = noise(pw, h, max(3, pw // 16), 5, 200 + i) - .5
        fine = noise(pw, h, max(3, pw // 5), 9, 300 + i) - .5
        # quantising the brush bands gives flat strokes with an edge, instead of airbrushed noise
        bands = np.round((broad * .55 + streak * .75) * 7) / 7
        tone[:, a:b] = t + (bands * .30 + fine * .11) * contrast
        x = np.arange(pw)
        tone[:, a:b] += np.exp(-((x - 9) / 6.0) ** 2) * .13 - np.exp(-((x - pw + 6) / 10.0) ** 2) * .16
    rgb = np.array(base, "float32")[None, None] * (1 + tone[..., None])
    rgb[..., 0] += tone * 16          # lights lean warm, darks lean cool
    rgb[..., 2] -= tone * 14
    img = Image.fromarray(np.clip(rgb, 0, 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1.3))
    d = ImageDraw.Draw(img, "RGBA")
    for i in range(planks):
        a, b = edges[i], edges[i + 1]
        for _ in range(int(9 * h / 2048 * max(1, (b - a) / 220))):      # grain strokes
            x, y = rng.uniform(a + 14, b - 14), rng.uniform(0, h)
            n, amp, ph = int(rng.uniform(150, 700)), rng.uniform(1, 5), rng.uniform(0, 6)
            for k in range(n):
                f = k / n
                r = 1.7 * np.sin(np.pi * f) ** .6
                px = x + amp * np.sin(ph + f * 5)
                d.ellipse((px - r, y + k - r, px + r, y + k + r), fill=(*line, 105))
        if rng.random() < .65:                                          # knot
            x, y, s = rng.uniform(a + 40, b - 40), rng.uniform(100, h - 100), rng.uniform(9, 17)
            for r, al in ((1.9, 45), (1.35, 80), (.75, 170)):
                d.ellipse((x - s * r, y - s * r * 2.1, x + s * r, y + s * r * 2.1), outline=(*line, al), width=3)
            d.ellipse((x - s * .5, y - s, x + s * .5, y + s), fill=(*line, 150))
        off = noise(8, h, 2, 40, 400 + i)[:, 0]                          # seam with varying weight
        for y in range(h):
            r = 2.2 + 3.4 * off[y]
            d.line((a - r, y, a + r, y), fill=(*line, 235))
    img.save(os.path.join(OUT, f"T_Granary_{name}_D.png"))


def sack():
    """u around, v from the closed bottom to the ruffle past the tied neck."""
    w, h = 1024, 1024
    base = np.array((216, 187, 142), "float32")
    weave = (np.sin(np.arange(w) * .75)[None] * np.sin(np.arange(h) * .75)[:, None]) * .020
    n = np.round((noise(w, h, 7, 6, 5) - .5) * 5) / 5 * .10
    img = Image.fromarray(np.clip(base * (1 + (weave + n)[..., None]), 0, 255).astype("uint8"))
    d = ImageDraw.Draw(img, "RGBA")
    ink = (104, 74, 52)
    m = Image.new("RGB", (w, h), (128, 0, 0))
    md = ImageDraw.Draw(m)
    for i in range(20):                                                 # gathers radiating from the neck
        u, l = (i + rng.uniform(-.3, .3)) / 20, rng.uniform(.10, .34)
        y0 = (1 - .84) * h
        ww = rng.uniform(.006, .017) * w
        md.polygon([(u * w - ww, y0), (u * w + ww, y0), (u * w + rng.uniform(-12, 12), y0 + l * h)], fill=(0, 0, 0))
        d.line((u * w + ww, y0, u * w + rng.uniform(-6, 6), y0 + l * h * .8), fill=(*ink, 170), width=4)
        md.polygon([(u * w - ww, y0 - 30), (u * w + ww, y0 - 30), (u * w, 0)], fill=(0, 0, 0))
    for _ in range(9):                                                  # slack folds in the body
        u, v, l = rng.uniform(0, 1) * w, rng.uniform(.35, .9) * h, rng.uniform(70, 190)
        md.polygon([(u, v), (u + l * .5, v + 16), (u + l, v - 8), (u + l * .5, v + 34)], fill=(0, 0, 0))
    y = .93 * h                                                         # stitched bottom seam
    for x in range(0, w, 46):
        d.line((x, y - 13, x + 18, y + 13), fill=(*ink, 210), width=5)
    d.line((0, y, w, y), fill=(*ink, 150), width=3)
    img.save(os.path.join(OUT, "T_Granary_Sack_D.png"))
    m.save(os.path.join(OUT, "T_Granary_Sack_M.png"))


def glow():
    n = 512
    y, x = np.mgrid[-1:1:n * 1j, -1:1:n * 1j]
    r = np.sqrt(x * x + y * y)
    a = np.clip(1 - r, 0, 1) ** 2.4
    Image.fromarray((np.dstack([a] * 3) * 255).astype("uint8")).save(os.path.join(OUT, "T_Glow.png"))


wood("Wall", (2048, 2048), 9, (178, 128, 82), (72, 46, 32))
wood("Floor", (2048, 2048), 7, (160, 113, 74), (62, 40, 30))
wood("Beam", (1024, 2048), 1, (150, 104, 66), (66, 42, 30), 1.25)
sack(); glow()
