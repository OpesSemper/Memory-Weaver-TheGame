"""Shapes given as distances: tables of level cuts, melted joins and a mesher that makes one closed skin of them.

The method is adapted from anime-pilot (MIT, see THIRD_PARTY.md) and rewritten for numpy and Blender. Metres, Z up, front
toward -Y. A field takes an (n, 3) array and gives n distances, negative inside.
"""
import numpy as np


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def melt(a, b, k):
    """Smooth union of two distances over k metres."""
    h = np.maximum(0, k - np.abs(a - b)) / k
    return np.minimum(a, b) - h * h * k * .25


def table(rows, x):
    """Rows of (where, value, value...) eased without overshoot at the ends. Gives one array per value column."""
    rows = np.array(rows, float)
    X, V = rows[:, 0], rows[:, 1:]
    x = np.clip(x, X[0], X[-1])
    i = np.clip(np.searchsorted(X, x, side="right") - 1, 0, len(X) - 2)
    lo, hi = np.maximum(np.arange(len(X)) - 1, 0), np.minimum(np.arange(len(X)) + 1, len(X) - 1)
    slope = (V[hi] - V[lo]) / (X[hi] - X[lo])[:, None]
    h = (X[i + 1] - X[i])[:, None]
    t = (x - X[i])[:, None] / h
    t2, t3 = t * t, t * t * t
    return (V[i] * (2 * t3 - 3 * t2 + 1) + slope[i] * h * (t3 - 2 * t2 + t) + V[i + 1] * (3 * t2 - 2 * t3) + slope[i + 1] * h * (t3 - t2)).T


def limb(p, a, b):
    """Distance to the line a-b, and how far along it (0..1) the nearest place is."""
    a, d = np.array(a), np.array(b) - np.array(a)
    t = np.clip((p - a) @ d / max(d @ d, 1e-12), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * d, axis=1), t


def trunk(rows):
    """Solid through level cuts: height, half width, half depth, middle in Y, squareness (2 is an ellipse)."""
    lo, hi = rows[0][0], rows[-1][0]

    def f(p):
        z = np.clip(p[:, 2], lo, hi)
        w, d, mid, e = table(rows, z)
        a, b = np.abs(p[:, 0]) / w, np.abs(p[:, 1] - mid) / d
        l = np.maximum((a ** e + b ** e) ** (1 / e), 1e-4)
        g = l ** (1 - e) * np.hypot(a ** (e - 1) / w, b ** (e - 1) / d)
        out = np.maximum((l - 1) / np.maximum(g, 1e-6), -np.minimum(w, d))
        over = p[:, 2] - z
        return np.where(over == 0, out, np.hypot(np.maximum(out, 0), over) + np.minimum(out, 0))
    return f


def slope(f, p, e=6e-4):
    g = np.stack([f(p + o) - f(p - o) for o in np.eye(3) * e], 1) / (2 * e)
    l = np.maximum(np.linalg.norm(g, axis=1), 1e-6)
    return g / l[:, None], l


def settle(f, p, out=0.0, rounds=6):
    """Moves points to `out` metres outside the solid."""
    p = np.array(p, float)
    for _ in range(rounds):
        n, l = slope(f, p)
        p -= n * ((f(p) - out) / np.maximum(l, .5))[:, None]
    return p


def carve(f, lo, hi, cell):
    """Surface nets: vertices, outward normals and quads (outside is counter-clockwise)."""
    axes = [np.arange(a, b + cell, cell) for a, b in zip(lo, hi)]
    shape = tuple(len(a) for a in axes)
    d = np.concatenate([f(np.stack(np.meshgrid(x, axes[1], axes[2], indexing="ij"), -1).reshape(-1, 3)) for x in np.array_split(axes[0], 16)]).reshape(shape)
    inside = d < 0
    corners = [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    cut = lambda a, o: a[tuple(slice(c, n - 1 + c) for c, n in zip(o, shape))]        # noqa: E731
    count = sum(cut(inside, o).astype(np.int8) for o in corners)
    cells = np.argwhere((count > 0) & (count < 8))
    total, hits = np.zeros((len(cells), 3)), np.zeros(len(cells))
    for a in corners:
        for ax in range(3):
            if a[ax]:
                continue
            b = tuple(1 if i == ax else c for i, c in enumerate(a))
            da, db = d[tuple((cells + a).T)], d[tuple((cells + b).T)]
            on = (da < 0) != (db < 0)
            at = np.tile(np.array(a, float), (len(cells), 1))
            at[on, ax] = da[on] / (da[on] - db[on])
            total[on] += at[on]
            hits[on] += 1
    v = np.array(lo) + (cells + total / hits[:, None]) * cell
    v = settle(f, v, rounds=3)
    index = -np.ones(shape, int)
    index[tuple(cells.T)] = np.arange(len(cells))
    quads = []
    for ax in range(3):
        u, w = (ax + 1) % 3, (ax + 2) % 3
        a, b = np.take(inside, range(shape[ax] - 1), ax), np.take(inside, range(1, shape[ax]), ax)
        e = np.argwhere(a != b)
        e = e[(e[:, u] > 0) & (e[:, w] > 0)]
        du, dw = np.eye(3, dtype=int)[u], np.eye(3, dtype=int)[w]
        q = np.stack([index[tuple((e - o).T)] for o in (du + dw, dw, 0 * du, du)], 1)
        out = inside[tuple(e.T)]
        quads.append(np.where(out[:, None], q, q[:, ::-1]))
    q = np.concatenate(quads)
    return v, slope(f, v)[0], q[(q >= 0).all(1)]


def whole(q, count):
    """Which faces belong to the biggest connected piece."""
    label = np.arange(count)
    while True:
        low = label[q].min(1)
        new = label.copy()
        for i in range(q.shape[1]):
            np.minimum.at(new, q[:, i], low)
        new = new[new]
        if (new == label).all():
            break
        label = new
    names, size = np.unique(label[q[:, 0]], return_counts=True)
    return label[q[:, 0]] == names[size.argmax()]
