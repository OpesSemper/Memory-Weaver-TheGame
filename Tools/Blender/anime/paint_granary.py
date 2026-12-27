"""Makes the granary's tiling PBR textures: stylised planks, timber, sackcloth, plus a glow sprite.

  python paint_granary.py <output folder>

Each set is built from one height field, so colour, normal and roughness always agree:
  *_D  base colour (sRGB)
  *_N  tangent normal, OpenGL (+Y up), as Unity expects
  *_M  URP mask map (linear): R metallic, G occlusion, B unused, A smoothness
"""
import os
import sys

import numpy as np
from PIL import Image

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)


def noise(w, h, cx, cy, seed):
    """Smooth noise with cx by cy cells that wraps on both axes, about -1..1."""
    a = np.random.default_rng(seed).uniform(-1, 1, (cy, cx)).astype("float32")
    p = 3
    a = np.pad(a, p, mode="wrap")
    W, H = round(w * (cx + 2 * p) / cx), round(h * (cy + 2 * p) / cy)
    im = np.asarray(Image.fromarray(a).resize((W, H), Image.BICUBIC))
    x, y = round(w * p / cx), round(h * p / cy)
    return im[y:y + h, x:x + w]


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, k):
    return a + (b - a) * k[..., None]


def save(name, rgb, height, depth, ao, smooth):
    """depth: how many pixels tall a height of 1 is."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * depth / 2
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * depth / 2
    n = np.dstack([-dx, dy, np.ones_like(dx)])      # image rows run down, V runs up
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    u8 = lambda a: np.clip(a * 255 + .5, 0, 255).astype("uint8")
    Image.fromarray(np.clip(rgb, 0, 255).astype("uint8")).save(os.path.join(OUT, f"T_Granary_{name}_D.png"))
    Image.fromarray(u8(n * .5 + .5)).save(os.path.join(OUT, f"T_Granary_{name}_N.png"))
    Image.fromarray(np.dstack([u8(ao * 0), u8(ao), u8(ao * 0), u8(smooth)]), "RGBA").save(os.path.join(OUT, f"T_Granary_{name}_M.png"))


def wood(name, w, h, planks, base, seed, rough=1.0):
    """planks boards side by side, grain along v. Meshes map one board to one strip."""
    rng = np.random.default_rng(seed)
    pw = w // planks
    H, C, A, G = [], [], [], []
    base = np.array(base, "float32")
    yy, xx = np.mgrid[0:h, 0:pw].astype("float32")
    for i in range(planks):
        s = seed * 100 + i * 10
        # grain lines bend round the knots
        bend = xx + noise(pw, h, 2, 4, s) * pw * .10
        knot = np.zeros((h, pw), "float32")
        for _ in range(rng.integers(0, 3)):
            kx, ky, r = rng.uniform(.25, .75) * pw, rng.uniform(0, h), rng.uniform(.05, .09) * pw
            dy = (yy - ky + h / 2) % h - h / 2
            d2 = ((xx - kx) / r) ** 2 + (dy / (r * 2.4)) ** 2
            bend += np.sign(xx - kx) * -r * 1.5 * np.exp(-d2 / 5)
            knot = np.maximum(knot, np.exp(-d2 / 1.3))
        ring = np.sin(bend / pw * rng.uniform(34, 46) + noise(pw, h, 3, 5, s + 1) * 2.2)
        fibre = noise(pw, h, pw // 5, 10, s + 2)
        swell = noise(pw, h, 2, 5, s + 3)
        grain = ring * .5 + fibre * .35
        # long drying cracks where a stretched noise crosses zero
        c = noise(pw, h, 7, 3, s + 4)
        gx, gy = np.abs(np.roll(c, -1, 1) - np.roll(c, 1, 1)), np.abs(np.roll(c, -1, 0) - np.roll(c, 1, 0))
        along = step(4, 9, gx / (gy + 1e-5))            # keep only the stretches that follow the grain
        crack = along * (1 - step(0, .035, np.abs(c))) * step(.25, .55, noise(pw, h, 3, 4, s + 5))
        edge = np.minimum(xx, pw - 1 - xx) + noise(pw, h, 2, 26, s + 6) * 3
        worn = np.exp(-((edge - 9) / 7) ** 2)
        lip = step(0, 9, edge)
        height = grain * .16 * rough + swell * .35 + knot * .35 - crack * 1.1 + lip * .8
        tone = noise(pw, h, 2, 3, s + 7) * .5 + noise(pw, h, 5, 7, s + 8) * .3
        col = np.ones((h, pw, 3), "float32") * base * rng.uniform(.86, 1.10) * np.array((1, rng.uniform(.96, 1.03), rng.uniform(.92, 1.06)))
        col = mix(col, base * (1.22, 1.14, 1.02), step(0, .9, tone) * .75)
        col = mix(col, base * (.66, .64, .78), step(0, .9, -tone) * .70)
        col = mix(col, base * (.60, .52, .52), step(.15, .95, -grain * 1.3) * .42)
        col = mix(col, base * (.40, .32, .32), step(.35, .9, knot) * .75)
        col = mix(col, base * (.24, .19, .24), crack)
        col = mix(col, base * (1.42, 1.34, 1.18), worn * .50)
        col = mix(col, base * (.30, .24, .28), 1 - lip)
        H.append(height); C.append(col)
        A.append(np.clip(1 - crack * .7 - (1 - lip) * .6 - step(.3, 1, -grain) * .15, 0, 1))
        G.append(np.clip(.30 + worn * .16 + tone * .10 - crack * .2 + ring * .04, .05, .7))
    save(name, np.concatenate(C, 1), np.concatenate(H, 1), 5.5, np.concatenate(A, 1), np.concatenate(G, 1))


def sack():
    """u around, v from the closed bottom to the ruffle past the tied neck (v .85)."""
    w = h = 2048
    rng = np.random.default_rng(12)
    yy, xx = np.mgrid[0:h, 0:w].astype("float32")
    v, u = 1 - yy / h, xx / w
    wob = noise(w, h, 40, 40, 1) * 2.0
    th = 2 * np.pi / 16                                  # one thread is 16 px, 128 threads round the sack
    warp, weft = np.sin((xx + wob) * th), np.sin((yy + wob) * th)
    over = np.sin(xx * th / 2) * np.sin(yy * th / 2) > 0
    weave = np.where(over, np.abs(warp), np.abs(weft)) * (1 + noise(w, h, 128, 128, 2) * .35)
    fold = np.zeros((h, w), "float32")
    for i in range(18):                                  # gathers running out from the tie
        u0, ww, l = (i + rng.uniform(-.3, .3)) / 18, rng.uniform(.010, .020), rng.uniform(.16, .46)
        d = np.abs((u - u0 + rng.uniform(-.03, .03) * (.85 - v) + .5) % 1 - .5)
        k = np.clip((.86 - v) / l, 0, 1)
        fold -= np.exp(-(d / (ww * (.6 + 1.4 * k))) ** 2) * (1 - k) ** 1.2 * (v < .86) * 1.0
        fold -= np.exp(-(d / ww) ** 2) * step(.86, .90, v) * .8
    slack = noise(w, h, 5, 7, 3) * .6 + noise(w, h, 11, 13, 4) * .25
    crease = -np.exp(-(noise(w, h, 5, 9, 5) / .07) ** 2) * step(.2, .5, noise(w, h, 4, 5, 6)) * (v < .7)
    form = fold * 1.0 + slack * .5 + crease * .35
    base = np.array((186, 150, 104), "float32")
    tone = noise(w, h, 3, 3, 7) * .6 + noise(w, h, 9, 9, 8) * .3
    col = np.ones((h, w, 3), "float32") * base
    col = mix(col, base * (1.20, 1.15, 1.06), step(0, .9, tone) * .7)
    col = mix(col, base * (.72, .68, .74), step(0, .9, -tone) * .6)
    col = mix(col, base * (.55, .46, .48), step(.15, .9, -form) * .75)
    col = mix(col, base * (.62, .56, .55), (1 - weave) ** 2 * .55)
    seam = np.exp(-((v - .07) / .004) ** 2)
    stitch = np.exp(-((v - .07) / .012) ** 2) * (np.sin(xx * 2 * np.pi / 64 + yy * .10) > .45)
    col = mix(col, base * (.45, .36, .36), np.clip(seam * .8, 0, 1))
    col = mix(col, base * (1.28, 1.22, 1.10), stitch * .9)
    save("Sack", col, form * 9 + weave * .55 + stitch * 1.6 - seam * 1.2, 2.6,
         np.clip(1 + form * .45 - (1 - weave) * .18, 0, 1), .10 + weave * .06)


def stone(w=1024, h=1024, rows=4):
    """Rough blocks in courses, two or three to a row."""
    rng = np.random.default_rng(21)
    yy, xx = np.mgrid[0:h, 0:w].astype("float32")
    X, Y = xx + noise(w, h, 9, 9, 31) * 9, yy + noise(w, h, 9, 9, 32) * 7
    row = np.floor(Y / h * rows) % rows
    fy = (Y / h * rows) % 1
    edge, tone = np.zeros((h, w), "float32"), np.zeros((h, w), "float32")
    for r in range(rows):
        n = rng.integers(2, 4)
        cuts = np.sort((np.arange(n) + rng.uniform(-.22, .22, n) + rng.uniform(0, 1)) / n % 1) * w
        x = X % w
        d = np.min([np.abs((x - c + w / 2) % w - w / 2) for c in cuts], axis=0)
        k = np.searchsorted(cuts, x) % n
        on = row == r
        edge = np.where(on, np.minimum(d, np.minimum(fy, 1 - fy) * h / rows), edge)
        tone = np.where(on, rng.uniform(-1, 1, n)[k], tone)
    lip = step(2, 20, edge)
    rough = noise(w, h, 14, 14, 33) * .5 + noise(w, h, 60, 60, 34) * .25
    base = np.array((122, 122, 134), "float32")
    col = np.ones((h, w, 3), "float32") * base * (1 + tone * .12)[..., None]
    col = mix(col, base * (1.25, 1.22, 1.14), step(0, .8, rough) * .5)
    col = mix(col, base * (.62, .60, .70), step(0, .8, -rough) * .5)
    col = mix(col, base * (.34, .31, .36), 1 - lip)
    save("Stone", col, rough * .5 + lip * 1.6, 5, np.clip(.35 + lip * .65, 0, 1), .16 + lip * .08)


def glow():
    n = 512
    y, x = np.mgrid[-1:1:n * 1j, -1:1:n * 1j]
    a = np.clip(1 - np.sqrt(x * x + y * y), 0, 1) ** 2.4
    Image.fromarray((np.dstack([a] * 3) * 255).astype("uint8")).save(os.path.join(OUT, "T_Glow.png"))


wood("Wall", 2048, 2048, 8, (142, 92, 58), 3)
wood("Floor", 2048, 2048, 8, (126, 84, 56), 5, 1.2)
wood("Beam", 1024, 2048, 2, (112, 72, 46), 7, 1.6)
wood("Roof", 1024, 1024, 8, (74, 88, 124), 9, 1.3)
stone(); sack(); glow()
