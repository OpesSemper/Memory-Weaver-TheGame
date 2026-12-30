"""Paints the raw layers from build_village.py the way the game's shaders do, one step at a time.

python paint_layers.py <raw folder> <out folder> <wide|play> [step ...]

Step 0 follows Sky.shader, Toon.shader and the night look in DemoBuilder.cs. Every later step adds one thing and is
written as per-pixel arithmetic, so that it can move to a shader.
"""
import sys
import numpy as np
import OpenEXR
from PIL import Image
from scipy.ndimage import gaussian_filter

RAW, OUT, CAM = sys.argv[1:4]
STEPS = [int(a) for a in sys.argv[4:]] or list(range(13))
FOV = {"wide": 46, "play": 52}[CAM]


def lin(c):
    c = np.array(c, float)
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def ease(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    t = np.asarray(t)
    return a + (b - a) * (t[..., None] if t.ndim and np.ndim(a) != t.ndim else t)


rng = np.random.default_rng(3)
TABLE = rng.random((256, 256))


def noise(x, y):
    xi, yi = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - xi, y - yi
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    g = lambda i, j: TABLE[(xi + i) & 255, (yi + j) & 255]
    return (g(0, 0) * (1 - fx) + g(1, 0) * fx) * (1 - fy) + (g(0, 1) * (1 - fx) + g(1, 1) * fx) * fy


def fbm(x, y, n=5):
    v, a = 0, .5
    for _ in range(n):
        v, x, y, a = v + a * noise(x, y), x * 2.03 + 17.1, y * 2.03 + 17.1, a * .5
    return v


def load(state):
    parts = OpenEXR.File(f"{RAW}/{CAM}_{state}.exr", separate_channels=True).parts
    ch = {k: c for part in parts for k, c in part.channels.items()}
    out = {}
    for name, c in ch.items():
        _, *layer, axis = name.split(".")
        out[".".join(layer) + "." + axis] = np.nan_to_num(c.pixels.astype(np.float32), posinf=0, neginf=0)
    pick = lambda n, axes: np.stack([out[f"{n}.{a}"] for a in axes], -1)
    alpha = out["Combined.A"]
    P, N = pick("Position", "XYZ"), pick("Normal", "XYZ")
    unity = lambda v: np.stack([-v[..., 0], v[..., 2], -v[..., 1]], -1)
    N = unity(N)
    return dict(alpha=alpha, light=pick("Combined", "RGB"), flat=pick("flat", "RGB"), tex=pick("tex", "RGB"),
                glow=out["info.R"], ink=out["info.G"], ground=out["info.B"], P=unity(P), N=N / np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-4))


matrix = np.load(f"{RAW}/{CAM}_cam.npy")
data = {}


def get(state):
    if state not in data:
        data[state] = load(state)
    return data[state]


first = get("base")
H, W = first["alpha"].shape
SCALE = H / 1080
yy, xx = np.mgrid[0:H, 0:W]
t = np.tan(np.radians(FOV / 2))
ray = np.stack([(xx + .5 - W / 2) / (H / 2) * t, -(yy + .5 - H / 2) / (H / 2) * t, -np.ones((H, W))], -1) @ matrix[:3, :3].T
ray = np.stack([-ray[..., 0], ray[..., 2], -ray[..., 1]], -1)
ray /= np.linalg.norm(ray, axis=-1, keepdims=True)
eye = np.array([-matrix[0, 3], matrix[2, 3], -matrix[1, 3]])
AMBER = lin([1, .77, .42])
MOON = np.array([-.35, .67, -.66])          # toward the light, as MoonAngles


# ------------------------------------------------------------------ sky

def moon_disc(sky, to, size, colour):
    d = np.linalg.norm(ray - to / np.linalg.norm(to), axis=-1)
    sky = sky + np.array(colour) * np.exp(-d * 9)[..., None] * .3
    spots = ease(.42, .62, fbm(ray[..., 0] * 26 + 40, ray[..., 1] * 26 + 40)) * .18
    return mix(sky, np.array(colour) * (1.15 - spots)[..., None], 1 - ease(size * .97, size, d))


def sky_now():
    h = ray[..., 1]
    top, mid, low, cloud, shade = (lin(c) for c in ([.05, .07, .17], [.12, .17, .34], [.27, .34, .54], [.40, .48, .70], [.15, .19, .36]))
    s = mix(mix(low + 0 * ray, mid + 0 * ray, ease(-.02, .22, h)), top + 0 * ray, ease(.15, .75, h))
    s = stars(s)
    x, z = (ray[..., i] / np.maximum(h + .18, .05) * .55 + 90 for i in (0, 2))
    w = fbm(x * 2.4, z * 2.4) * .6
    n = fbm(x * 1.6 + w, z * 1.6 + w)
    edge = .74 + (.40 - .74) * .45
    cover = ease(edge, edge + .03, n) * ease(-.01, .1, h) * (1 - ease(.55, .95, h))
    return mix(s, mix(cloud + 0 * ray, shade + 0 * ray, ease(edge + .09, edge + .12, n)), cover * .85)


def stars(s):
    h = ray[..., 1]
    cx, cz = (np.floor(ray[..., i] / (np.abs(h) + .35) * 130).astype(int) for i in (0, 2))
    r = TABLE[cx & 255, (cz * 7 + cx // 3) & 255]
    return s + ((r > .9965) * (r - .9965) / .0035 * ease(.05, .4, h) * .9)[..., None]


def sky_new():
    """Heavy clouds with a bright opening toward the moon. Three painted steps, and a lit rim on the side that faces it."""
    h = ray[..., 1]
    toward = MOON / np.linalg.norm(MOON)          # the light and the moon are in one place
    near = np.clip(ray @ toward, 0, 1)
    top, mid, low = lin([.045, .065, .17]), lin([.08, .13, .29]), lin([.24, .33, .54])
    s = mix(mix(low + 0 * ray, mid + 0 * ray, ease(-.02, .20, h)), top + 0 * ray, ease(.12, .6, h))
    s = stars(s) + lin([.42, .56, .82]) * ((near ** 6 * .80 + ease(.80, .83, near + .05 * fbm(ray[..., 0] * 5 + 9, h * 9 + 9)) * .06))[..., None]
    bank = fbm(np.arctan2(ray[..., 0], -ray[..., 2]) * 5 + 70, h * 16 + 70)
    s = mix(s, lin([.40, .50, .72]) + 0 * ray, ease(.0, .02, bank * .26 - h - .02) * .75)
    s = mix(s, lin([.27, .36, .58]) + 0 * ray, ease(.0, .02, bank * .20 - h - .035) * .85)
    s = moon_disc(s, toward + [.03, .045, 0], .048, [1.0, .98, .93])
    s = moon_disc(s, toward + [-.17, .10, 0], .028, [.66, .82, 1.0])

    def cover(dx=0, dy=0):
        x = np.arctan2(ray[..., 0], -ray[..., 2]) * 2.1 + 50 + dx
        y = (h + dy) * 5.2 + 30
        w = fbm(x * 1.3 + 9, y * 1.3)
        return fbm(x + w * 1.1, y + w * .7) - .17 * near ** 7 + .10 * ease(.35, .0, h)
    n = cover()
    lit = np.clip((n - cover(toward[0] * -.16, .022)) * 9, -1, 1)
    dark, body, rim = lin([.085, .11, .23]), lin([.17, .22, .39]), lin([.55, .66, .88])
    c = mix(body + 0 * ray, dark + 0 * ray, ease(.52, .56, n))
    c = mix(c, rim + 0 * ray, ease(.06, .22, lit) * (.12 + .95 * near ** 2.5))
    return mix(s, c, ease(.425, .455, n) * .94)


# ------------------------------------------------------------------ surfaces

def shaded(d, texture, ground_paint, window_light, contact):
    n, p = d["N"], d["P"]
    blade = (d["ground"] > .2) & (d["ground"] < .8)
    albedo = (d["tex"] if texture else d["flat"]).copy()
    if ground_paint:
        g = (d["ground"] > .2) * 1.0
        x, z = p[..., 0], p[..., 2]
        a, b = fbm(x * .22 + 60, z * .22 + 60), fbm(x * .9 + 60, z * .9 + 60)
        moss, earth, straw = lin([.27, .39, .33]), lin([.37, .35, .30]), lin([.37, .47, .38])
        paint = mix(moss + 0 * p, straw + 0 * p, ease(.47, .52, a * .6 + b * .4))
        worn = (np.exp(-np.maximum(np.abs(x) - 1.5, 0) * 1.7) * (z > 9) + .3 * ease(.52, .66, a) * (np.abs(x) < 8.6)) * (1 - blade)
        paint = mix(paint, earth + 0 * p, ease(.38, .66, worn + (b - .5) * .7))
        albedo = mix(albedo, paint * (.86 + .28 * noise(x * 7 + 60, z * 7 + 60))[..., None], g)
        tone = d["tex"][..., 1] / np.maximum(d["flat"][..., 1], 1e-3)
        albedo = np.where(blade[..., None], albedo * (tone * 1.15)[..., None], albedo)
    moon_raw, lamp_raw, window_raw = d["light"][..., 2], d["light"][..., 0], d["light"][..., 1]
    lit = ease(.10, .20, moon_raw)
    # A blade of grass takes the light of the ground it stands on.
    if blade.any():
        flat = ((d["ground"] >= .8) | (n[..., 1] > .9) & ~blade & (p[..., 1] < .1)) * 1.0
        s = 22 * SCALE
        share = np.maximum(gaussian_filter(flat, s), 1e-3)
        ground_light = lambda v: np.where(blade, gaussian_filter(v * flat, s) / share, v)
        lit = np.where(share > .004, ground_light(lit), np.where(blade, .8, lit))
        lamp_raw, window_raw = ground_light(lamp_raw), ground_light(window_raw)
        n = np.where(blade[..., None], np.array([0, 1.0, 0]), n)
    up = n[..., 1]
    sky_a, side_a, low_a = lin([.40, .47, .76]), lin([.34, .37, .60]), lin([.24, .24, .40])
    ambient = np.where(up[..., None] > 0, mix(side_a + 0 * n, sky_a + 0 * n, np.abs(up)), mix(side_a + 0 * n, low_a + 0 * n, np.abs(up)))
    wrapped = n @ (MOON / np.linalg.norm(MOON)) * .5 + .5
    shade = mix(lin([.55, .56, .78]) + 0 * n, lin([.36, .36, .58]) + 0 * n, 1 - ease(.47, .53, wrapped + .28))
    level_top = (up > .9) & (p[..., 1] < .1)
    amount = np.where((d["ground"] > .2) | level_top, 1.7, 1.25)[..., None]
    light = ambient * amount * mix(shade, np.ones_like(n), lit) + lin([.56, .68, 1.0]) * .85 * lit[..., None]

    if window_light:
        # A lamp only shows where the night around it is darker.
        light = light * np.array([.60, .63, .70])
        # And only near it: like the range of a light in the game, the far tail is cut.
        lamp_raw, window_raw = (np.maximum(v - np.where(up > .5, c, .004), 0) for v, c in ((lamp_raw, .010), (window_raw, .055)))

    def lamp(raw, reach):
        level = np.sqrt(np.clip(raw * reach, 0, 1)) * 5
        level = np.maximum(level + (noise(p[..., 0] * 5 + 50, (p[..., 2] + p[..., 1]) * 5 + 50) - .5) * .5 * np.clip(level, 0, 1), 0)
        steps = np.floor(level) + ease(.25, .75, level % 1)
        return (level * .4 + steps * .6)[..., None] * .2
    light = light + AMBER * lamp(lamp_raw, np.where(up > .5, 3.0, .5) if window_light else .55) * (1.35 if window_light else 1.6)
    if window_light:
        light = light + lin([1, .72, .40]) * lamp(window_raw, 1.3) * 1.5
        # Worn stone gives some of the lamp back toward the eye.
        half = (lamp_raw + window_raw) * d["ink"] * (up > .8) * (p[..., 1] < 0)
        light = light + (AMBER * (np.clip(half, 0, 1) ** .7 * np.clip(1 + ray[..., 1] * 3, 0, 1) * .8)[..., None])
    if contact:
        light = light * occlusion(d)[..., None]
    colour = albedo * light
    rim = ease(.62, .70, 1 - np.abs((n * -ray).sum(-1))) * np.maximum(np.clip(wrapped + .15, 0, 1), .35) * (d["ground"] < .2) * ~level_top * d["ink"]
    colour = colour + (rim * .25)[..., None] * lin([.75, .8, 1]) * (ambient + lin([.56, .68, 1]) * .42)
    return mix(colour, AMBER * (2.6 if window_light else 1.5) + 0 * colour, d["glow"])


def depth(d):
    return np.where(d["alpha"] > .02, np.linalg.norm(d["P"] - eye, axis=-1), 400)


def occlusion(d):
    """Dark where surfaces meet: compares each point with its neighbours on screen."""
    z, p, n = depth(d), d["P"], d["N"]
    total = 0
    r = np.clip(.55 * H / (2 * t * z), 2, 90 * SCALE)
    for i in range(16):
        a, k = i * 2.4, ((i + .5) / 16) ** .6
        qy = np.clip(yy + np.sin(a) * r * k, 0, H - 1).astype(int)
        qx = np.clip(xx + np.cos(a) * r * k, 0, W - 1).astype(int)
        v = p[qy, qx] - p
        l = np.linalg.norm(v, axis=-1)
        total = total + np.clip((v * n).sum(-1) / np.maximum(l, 1e-3) - .12, 0, 1) * (l < 1.1)
    return 1 - np.clip(gaussian_filter(total / 16, 1.6 * SCALE) * 1.9, 0, .62)


def ink(d, colour):
    """The drawn line. In the game it is the hull of each model."""
    z, n, k = depth(d), d["N"], d["ink"]
    w = max(1, round(1.5 * SCALE))
    e = 0
    for a, b in ((0, w), (w, 0)):
        q = lambda v: np.roll(v, (a, b), (0, 1))
        e = np.maximum(e, np.maximum(ease(.03, .06, np.abs(z - q(z)) / np.minimum(z, q(z))), ease(.35, .6, 1 - (n * q(n)).sum(-1)) * .8) * np.maximum(k, q(k)))
    e = gaussian_filter(e, .5 * SCALE) * np.clip(1.1 - (z - 8) / 60, .25, 1)
    return mix(colour, colour * lin([.42, .40, .55]) * .5, np.clip(e, 0, 1))


def air(d, colour, sky):
    z = depth(d)
    f = 1 - np.exp(-(z * .014) ** 2)
    return mix(colour, lin([.12, .16, .30]) + 0 * colour, f)


def mist(d, colour):
    """Two parts: distance takes the colour of the sky behind it, and a thin blue layer lies on the ground, thicker further out."""
    z, y = np.minimum(depth(d), 120), np.where(d["alpha"] > .02, d["P"][..., 1], eye[1] + ray[..., 1] * 90)
    f = np.clip(1 - np.exp(-np.maximum(z - 14, 0) * .013), 0, 1) * np.exp(-np.maximum(y - 1.5, 0) * .10)
    colour = mix(colour, lin([.19, .28, .47]) + 0 * colour, f * .75)
    x, w = eye[0] + ray[..., 0] * z, eye[2] + ray[..., 2] * z
    drift = fbm(x * .13 + 70, w * .34 + 70)
    low = np.exp(-np.maximum(y + .36, 0) * 1.35) * (1 - np.exp(-np.maximum(z - 7, 0) * .06)) * ease(.36, .66, drift)
    return mix(colour, lin([.31, .42, .64]) + 0 * colour, low * .50)


def dust(d, colour):
    """Specks in the air. They show where a lamp lights them and stay faint in the moonlight."""
    r = np.random.default_rng(8)
    layer = np.zeros((H, W, 3))
    z = depth(d)
    lamps = np.array([[-2.35, 2.4, 9.8], [2.35, 2.4, 9.8]])
    points = np.concatenate([np.stack([r.uniform(-9, 9, 420), r.uniform(-.2, 4, 420), r.uniform(9, eye[2] - 2.5, 420)], 1),
                             (lamps[r.integers(0, 2, 90)] + r.normal(0, [.9, .8, .7], (90, 3)))])
    v = points - eye
    back = np.stack([-v[:, 0], -v[:, 2], v[:, 1]], 1) @ matrix[:3, :3]
    for p, c in zip(points, back):
        if c[2] > -.5:
            continue
        px, py = c[0] / -c[2] / t * H / 2 + W / 2, -c[1] / -c[2] / t * H / 2 + H / 2
        if not (3 < px < W - 4 and 3 < py < H - 4) or z[int(py), int(px)] < -c[2] or p[2] < 9.45:
            continue
        near = np.exp(-np.min(np.linalg.norm(lamps - p, axis=1)) * 1.1)
        s = np.clip(9 / -c[2], .7, 1.7) * SCALE
        q = int(np.ceil(s * 3))
        gy, gx = np.mgrid[int(py) - q:int(py) + q + 1, int(px) - q:int(px) + q + 1]
        ok = (gy >= 0) & (gy < H) & (gx >= 0) & (gx < W)
        b = np.exp(-((gx - px) ** 2 + (gy - py) ** 2) / (2 * s * s))
        layer[gy[ok], gx[ok]] += b[ok][:, None] * (AMBER * near * .8 + lin([.55, .66, .9]) * .13)
    return colour + layer


def lens(d, colour):
    z = depth(d)
    far = np.clip((z - 34) / 40, 0, 1) * d["alpha"] * 2.2 * SCALE
    soft = np.stack([gaussian_filter(colour[..., i], 2.2 * SCALE) for i in range(3)], -1)
    colour = mix(colour, soft, far / (2.2 * SCALE))
    return glow(colour, .8, .55, (5, 14, 38))


def glow(colour, above, strength, sizes):
    peak = colour.max(-1, keepdims=True)
    bright = colour * np.clip((peak - above) / np.maximum(peak, 1e-3), 0, 1)
    for s in sizes:
        colour = colour + np.stack([gaussian_filter(bright[..., i], s * SCALE) for i in range(3)], -1) * strength
    return colour


def grade(c):
    """Shadows lean to indigo, lights to amber; the middle keeps its colour. Applied to the picture as shown."""
    y = (c @ [.2126, .7152, .0722])[..., None]
    c = c + (1 - ease(0, .45, y)) * np.array([-.006, .004, .030]) + ease(.45, 1, y) * np.array([.030, .010, -.035])
    c = np.clip(c, 0, 1)
    c = c + (c * c * (3 - 2 * c) - c) * .30
    y = (c @ [.2126, .7152, .0722])[..., None]
    c = y + (c - y) * 1.10
    r = np.hypot((xx - W / 2) / W, (yy - H / 2) / H)
    return c * (1 - .42 * ease(.36, .78, r))[..., None]


def step(k):
    d = get("base" if k == 0 else "models" if k < 4 else "terrain" if k < 6 else "dressed")
    sky = sky_new() if k >= 3 else sky_now()
    c = shaded(d, k >= 2, k >= 5, k >= 7, k >= 9)
    c = ink(d, c)
    if k < 10:
        c = air(d, c, sky)
    c = mix(sky, c, d["alpha"])
    if k >= 10:
        c = mist(d, c)
    if k >= 8:
        c = dust(d, c)
    c = lens(d, c) if k >= 11 else glow(c, .95, .16, (4, 12))
    c = srgb(c)
    if k >= 12:
        c = grade(c)
    else:
        # The game's present contrast +8 and saturation +10.
        c = np.clip((c - .41) * 1.08 + .41, 0, 1)
        y = (c @ [.2126, .7152, .0722])[..., None]
        c = y + (c - y) * 1.10
        r = np.hypot((xx - W / 2) / W, (yy - H / 2) / H)
        c = c * (1 - .22 * ease(.36, .78, r))[..., None]
    return Image.fromarray((np.clip(c, 0, 1) * 255 + .5).astype(np.uint8))


for k in STEPS:
    step(k).save(f"{OUT}/{CAM}_{k:02d}.png")
