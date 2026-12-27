"""Paints Eren's textures (system Python with Pillow, not Blender's Python).

  python paint_eren.py <output folder>

*_D = lit colour with drawn lines. *_M = cel mask read by the toon shader:
R 128 normal, 0 always in shadow, 255 always lit; G = highlight.
"""
import math
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)

SKIN, SKIN_SH = (252, 223, 206), (204, 159, 142)
HAIR, SHIRT, VEST = (220, 216, 223), (241, 232, 219), (143, 125, 117)
TROUSER, BANDAGE = (138, 131, 129), (248, 248, 250)
LINE = (38, 32, 34)
SS = 2


def bezier(pts, n=24):
    """Catmull-Rom through pts, so outlines can be listed as points on the curve."""
    out = []
    p = [pts[0]] + list(pts) + [pts[-1]]
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1:i + 3]
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * ((2 * b[j]) + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t
                                    + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t ** 3) for j in (0, 1)))
    out.append(tuple(pts[-1]))
    return out


def oval(cx, cy, rx, ry):
    return [(cx + rx * math.cos(i * math.pi / 8), cy + ry * math.sin(i * math.pi / 8)) for i in range(17)]


class Sheet:
    def __init__(self, size, base, to_px):
        self.size, self.to_px = size, to_px
        self.d = Image.new("RGB", (size[0] * SS, size[1] * SS), base)
        self.m = Image.new("RGB", self.d.size, (128, 0, 0))

    def px(self, pts):
        return [tuple(c * SS for c in self.to_px(*p)) for p in pts]

    def fill(self, pts, color, smooth=True, target="d", blur=0):
        shape = Image.new("L", self.d.size, 0)
        ImageDraw.Draw(shape).polygon(self.px(bezier(pts) if smooth else pts), fill=255)
        if blur:
            shape = shape.filter(ImageFilter.GaussianBlur(blur * SS))
        getattr(self, target).paste(color, (0, 0), shape)

    def stroke(self, pts, width, color=LINE, taper=(0.15, 0.15), target="d"):
        """Brush line that thins toward both ends, as an inked line does."""
        dr = ImageDraw.Draw(getattr(self, target))
        path = self.px(bezier(pts))
        n = len(path) - 1
        for i in range(n):
            t = i / n
            w = width * SS
            if t < taper[0]:
                w *= t / taper[0]
            if 1 - t < taper[1]:
                w *= (1 - t) / taper[1]
            r = max(w / 2, 0.6)
            (x0, y0), (x1, y1) = path[i], path[i + 1]
            steps = max(1, int(math.hypot(x1 - x0, y1 - y0)))
            for s in range(steps):
                x, y = x0 + (x1 - x0) * s / steps, y0 + (y1 - y0) * s / steps
                dr.ellipse((x - r, y - r, x + r, y + r), fill=color)

    def save(self, name):
        for img, tag in ((self.d, "D"), (self.m, "M")):
            img.resize(self.size, Image.LANCZOS).save(os.path.join(OUT, f"T_Eren_{name}_{tag}.png"))


def face():
    """Front-projected. Drawn in sheet units: x from the face centre, y down; 1 unit = 0.266 mm."""
    k = 2.724
    s = Sheet((2048, 2048), SKIN, lambda x, y: (x * k + 1024, (y - 365) * k))
    for side in (1, -1):
        def f(*pts):
            return [((x - 715) * side * 0.95, y) for x, y in pts]
        # crease shadow under the brow, white of the eye
        s.fill(f((792, 700), (800, 684), (822, 674), (850, 671), (826, 690), (806, 702)), SKIN_SH)
        s.fill(f((812, 742), (826, 716), (880, 706), (935, 706), (968, 716), (962, 745), (948, 768), (925, 792),
                 (900, 806), (850, 808), (826, 795), (811, 770)), (247, 247, 249))
        s.fill(f((820, 716), (880, 700), (968, 706), (966, 742), (945, 738), (900, 733), (820, 738)), (186, 184, 192), smooth=False)
        # iris: rim, dark top, pale bottom
        s.fill(f((822, 735), (823, 765), (834, 790), (852, 806), (875, 810), (900, 807), (918, 790), (927, 765),
                 (929, 735), (925, 700), (826, 712)), (38, 38, 46))
        s.fill(f((829, 735), (831, 765), (841, 788), (856, 801), (876, 804), (895, 801), (910, 787), (918, 765),
                 (920, 735), (916, 700), (832, 710)), (96, 101, 122))
        s.fill(f((830, 744), (834, 772), (846, 791), (876, 802), (906, 790), (917, 770), (919, 744), (876, 750)), (144, 152, 174), blur=7)
        s.fill(f((830, 758), (846, 764), (854, 776), (875, 786), (896, 776), (904, 764), (918, 756), (912, 784),
                 (896, 800), (876, 804), (856, 801), (840, 787)), (208, 217, 234), blur=3)
        s.fill(f((852, 794), (875, 788), (898, 794), (876, 804)), (246, 250, 255))
        s.stroke(f((853, 748), (856, 766), (876, 778), (896, 766), (899, 746)), 2.2, (92, 94, 108), (0.2, 0.2))
        s.fill(oval(152 * side, 753, 9, 14), (26, 27, 36))
        # upper lash with the outer wing, inner lash, lower lash
        lash = bezier(f((797, 742), (814, 723), (838, 709), (880, 697), (925, 693), (965, 698), (1003, 706))) + \
            bezier(f((1003, 706), (984, 722), (966, 748), (950, 768))) + bezier(f((950, 768), (960, 740), (965, 720))) + \
            bezier(f((965, 720), (930, 712), (880, 711), (838, 722), (797, 742)))
        s.fill(lash, LINE, smooth=False)
        s.stroke(f((799, 728), (815, 718), (832, 712)), 3, LINE, (0.5, 0.1))
        s.stroke(f((800, 706), (822, 692), (850, 686), (884, 684)), 2.6, (96, 66, 62), (0.2, 0.4))
        s.stroke(f((848, 808), (876, 811), (903, 808)), 3.2, LINE, (0.3, 0.3))
        s.stroke(f((906, 805), (926, 796)), 2.4, LINE, (0.2, 0.7))
        s.stroke(f((902, 807), (912, 808)), 2.2, LINE, (0.2, 0.7))
        # brow
        brow = f((770, 686), (800, 664), (850, 645), (905, 636), (955, 634), (900, 645), (850, 660), (800, 678), (770, 686))
        s.fill(brow, (158, 155, 168))
        s.stroke(brow, 2.2, (60, 56, 64), (0.02, 0.02))
        s.stroke(f((790, 674), (840, 655), (900, 642)), 1.6, (92, 88, 98))
        for i in range(5):
            x = 862 + i * 13
            s.stroke(f((x, 862), (x + 9, 846)), 3.0, (247, 178, 168), (0.4, 0.4))
        # mouth, broken at the centre
        s.stroke(f((722, 981), (742, 981), (765, 988)), 4.2, (84, 48, 46), (0.4, 0.4))
    # highlights sit on the same side in both eyes
    for cx in (557, 873):
        d = (cx - 715) * 0.95
        s.fill(oval(d - 31, 745, 16, 15), (255, 255, 255))
        s.fill(oval(d, 737, 6, 8), (255, 255, 255))
        s.fill([(d + 30, 768), (d + 35, 760), (d + 41, 772), (d + 34, 779), (d + 30, 768)], (228, 229, 236))
    s.fill([(-8, 855), (0, 846), (5, 854), (0, 864), (-8, 855)], (255, 241, 230), blur=0.6)
    s.stroke([(3, 866), (4, 876), (2, 888)], 5.0, (120, 74, 66), (0.5, 0.5))
    s.save("Face")


def cloth(name, base, size=(2048, 1024)):
    return Sheet(size, base, lambda u, v: (u * size[0], (1 - v) * size[1]))


def fold(s, tip, a, b, line=True):
    """A cel fold: a long shadow wedge with one inked edge."""
    s.fill([a, tip, b], (0, 0, 0), smooth=False, target="m")
    if line:
        s.stroke([a, ((a[0] + tip[0]) / 2, (a[1] + tip[1]) / 2), tip], 3.0, tuple(int(c * 0.45) for c in s.base), (0.02, 0.8))


def garments():
    # u runs around the body: 0 and 1 meet at the front, 0.25 is the character's left, 0.5 the back. v is height.
    s = cloth("Shirt", SHIRT); s.base = SHIRT
    for m in (0, 1):
        g = (lambda u: 1 - u) if m else (lambda u: u)
        fold(s, (g(0.055), .70), (g(0.075), .80), (g(0.10), .80))
        fold(s, (g(0.10), .02), (g(0.16), .16), (g(0.19), .16), False)
        fold(s, (g(0.03), .42), (g(0.012), .30), (g(0.022), .28), False)
    s.save("Shirt")

    s = cloth("Vest", VEST); s.base = VEST
    for m in (0, 1):
        g = (lambda u: 1 - u) if m else (lambda u: u)
        fold(s, (g(0.120), .84), (g(0.150), .50), (g(0.170), .50))
        fold(s, (g(0.105), .22), (g(0.150), .56), (g(0.165), .50))
        fold(s, (g(0.42), .30), (g(0.33), .66), (g(0.345), .56))
    s.save("Vest")

    # sleeve: v 0 shoulder, 1 cuff. leg: v 0 waist, 1 hem. u 0 front, 0.25 outer side
    s = cloth("Sleeve", SHIRT); s.base = SHIRT
    fold(s, (.08, .22), (.90, .98), (1.02, .98)); fold(s, (1.08, .22), (.90, .98), (1.0, .98), False)
    fold(s, (.20, .30), (.30, .0), (.36, .0)); fold(s, (.55, .35), (.47, .95), (.56, .95))
    fold(s, (.78, .20), (.68, .80), (.76, .80)); fold(s, (.33, .55), (.40, .95), (.47, .95))
    s.save("Sleeve")

    s = cloth("Leg", TROUSER, (1024, 2048)); s.base = TROUSER
    s.stroke([(0.02, .985), (0.02, .52), (0.02, .06)], 3.2, (92, 87, 86), (0.1, 0.3))
    s.stroke([(0.98, .985), (0.985, .85)], 2.4, (92, 87, 86))
    fold(s, (.10, .43), (-.03, .54), (.0, .47)); fold(s, (.94, .43), (1.03, .54), (1.0, .47), False)
    fold(s, (.17, .54), (.10, .40), (.13, .46), False)
    fold(s, (.92, .80), (.80, .97), (.72, .90)); fold(s, (.55, .40), (.42, .52), (.44, .46))
    s.fill([(.0, 1.0), (1, 1.0), (1, .955), (.5, .965), (0, .955)], (0, 0, 0), smooth=False, target="m")
    # inner side of the leg stays in shadow, as on the sheet
    s.fill([(.70, .84), (.78, .84), (.80, 0), (.66, 0)], (0, 0, 0), smooth=False, target="m")
    s.save("Leg")

    s = cloth("Bandage", BANDAGE, (1024, 1024)); s.base = BANDAGE
    for i in range(7):
        v = i / 6.2
        s.stroke([(0, v), (.25, v + .05), (.5, v + .02), (.75, v + .09), (1.0, v)], 4, (120, 120, 132), (0, 0))
    for u, v in ((.05, .15), (.3, .5), (.62, .25), (.85, .62), (.15, .78)):
        s.stroke([(u, v), (u + .1, v + .1), (u + .16, v + .2)], 4, (120, 120, 132), (0.05, 0.3))
        s.fill([(u, v), (u + .16, v + .2), (u + .05, v + .02)], (0, 0, 0), smooth=False, target="m")
    s.save("Bandage")


def skin_masks():
    """Shadows the sheet draws on skin and socks: under the jaw, below the cuff, below the trouser hem."""
    s = cloth("Neck", SKIN, (512, 512))
    s.fill([(0, .50), (.06, .52), (.14, .62), (.22, .72), (.30, .72), (.70, .72), (.78, .72), (.86, .62), (.94, .52), (1, .50), (1, 1), (0, 1)],
           (0, 0, 0), smooth=False, target="m")
    s.save("Neck")
    s = cloth("Arm", SKIN, (512, 512))   # v 0 at the cuff
    s.fill([(0, 0), (1, 0), (1, .27), (.75, .33), (.5, .25), (.25, .20), (0, .27)], (0, 0, 0), smooth=False, target="m")
    s.save("Arm")
    s = cloth("Sock", SKIN, (256, 256))
    s.fill([(0, 0), (1, 0), (1, .62), (0, .62)], (0, 0, 0), smooth=False, target="m")
    s.save("Sock")


def hair():
    """u across the lock, v along it (0 root, 1 tip). The highlight sits at a fixed height in the mesh UV2."""
    rng = random.Random(4)
    s = cloth("Hair", HAIR, (1024, 1024)); s.base = HAIR
    # roots are lighter and tips cooler, so each clump reads as a painted gradient
    for y in range(s.d.size[1]):
        v = 1 - y / s.d.size[1]
        k = max(0.0, min(1.0, (v - .30) / .65))
        ImageDraw.Draw(s.d).line([(0, y), (s.d.size[0], y)], fill=tuple(int(a + (b - a) * k) for a, b in zip((228, 225, 230), (205, 203, 217))))
    # the outer face of a lock spans u 0..0.6; the far edge carries a drawn shadow
    for u, a, b in ((.17, .20, .80), (.30, .45, .95), (.40, .12, .70)):
        s.stroke([(u, a), (u + .015, (a + b) / 2), (.3 + (u - .3) * .4, b)], 5, (150, 143, 154), (0.5, 0.4))
    s.fill([(.60, .30), (.53, .45), (.47, .70), (.38, 1.0), (.60, 1.0)], (0, 0, 0), smooth=False, target="m")
    s.fill([(.62, 0), (.98, 0), (.98, 1), (.62, 1)], (0, 0, 0), smooth=False, target="m")
    s.save("Hair")
    # highlight: a broad ring cut into strands, thick in the middle of each cluster. u wraps around the head
    w = Image.new("L", (4096, 512), 0)
    d = ImageDraw.Draw(w)
    x = 30
    while x < 3950:
        span, mid = rng.randint(200, 420), 256 + rng.randint(-10, 10)
        end = x + span
        x0 = x
        while x < end:
            sw = rng.randint(14, 40)
            env = math.sin(math.pi * min(1, (x + sw / 2 - x0) / span)) ** .6
            up, down = env * rng.uniform(22, 40), env * rng.uniform(26, 84)
            d.polygon([(x, mid - up * .8), (x + sw / 2, mid - up), (x + sw, mid - up * .8), (x + sw * .80, mid + down * .5),
                       (x + sw / 2, mid + down), (x + sw * .20, mid + down * .5)], fill=255)
            x += sw - 1
        x = end + rng.randint(30, 110)
    w.filter(ImageFilter.GaussianBlur(1.2)).save(os.path.join(OUT, "T_Eren_HairBand_M.png"))


face(); garments(); skin_masks(); hair()
