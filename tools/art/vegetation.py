"""Two tree species as solid low-poly shapes, one metre tall, in two levels of detail.

Solid geometry instead of alpha-tested cards: tile-based phone GPUs lose their early depth rejection with alpha test.
Vertex colour rgb is the linear leaf or bark colour with inner shading, alpha is how far the wind moves the vertex.
"""
import math

import numpy as np

from meshkit import Arrays


def pack(points, faces, normals, colors):
    a = Arrays(np.asarray(points, float), np.zeros((len(points), 2)), np.asarray(faces), None, ["tree"] * len(faces), ["tree"] * len(faces), None)
    a.normals = np.asarray(normals, float)[a.faces]
    a.colors = np.asarray(colors, float)[a.faces]
    return a


class Builder:
    def __init__(self):
        self.p, self.n, self.c, self.f = [], [], [], []

    def ring(self, points, normals, color, alpha):
        base = len(self.p)
        for q, n in zip(points, normals):
            self.p.append(q)
            n = np.asarray(n, float)
            self.n.append(n / np.linalg.norm(n))
            self.c.append((*color, alpha))
        return base


def conifer(level):
    """Stacked skirts with ragged edges."""
    b, rng = Builder(), np.random.default_rng(3)
    sides, tiers = ((9, 5), (5, 2))[level]
    bark, dark, light = (.055, .038, .026), np.array((.010, .020, .011)), np.array((.036, .062, .024))
    # Trunk
    n = 5 if level == 0 else 3
    ang = [2 * math.pi * k / n for k in range(n + 1)]
    ring = [(math.cos(q), math.sin(q)) for q in ang]
    lo = b.ring([(.024 * x, .024 * y, -.04) for x, y in ring], [(x, y, 0) for x, y in ring], bark, 0)
    hi = b.ring([(.018 * x, .018 * y, .22) for x, y in ring], [(x, y, 0) for x, y in ring], bark, 0)
    for k in range(n):
        b.f.append((lo + k, hi + k, hi + k + 1, lo + k + 1))
    for t in range(tiers):
        u = t / tiers
        z0 = .11 + .74 * u
        z1 = min(1.0, z0 + (.36 if level == 0 else .62) * (1 - .35 * u))
        r = .215 * (1 - u) ** .85 + .035
        if level:
            r *= 1.1
        turn = rng.uniform(0, 6)
        rim, normals, colors = [], [], []
        for k in range(sides + 1):
            q = turn + 2 * math.pi * (k % sides) / sides
            wob = 1 + (.16 if level == 0 else .06) * (1 if k % sides % 2 else -1)
            rim.append((r * wob * math.cos(q), r * wob * math.sin(q), z0 - (.030 if k % sides % 2 else 0)))
            normals.append((math.cos(q), math.sin(q), .55))
        tone = light * (.80 + .35 * u)
        a = b.ring(rim, normals, tone, .25 + .55 * u)
        top = b.ring([(0, 0, z1)] * (sides + 1), [(math.cos(turn + 2 * math.pi * (k + .5) / sides), math.sin(turn + 2 * math.pi * (k + .5) / sides), 1.1) for k in range(sides + 1)],
                     dark * 1.5 + light * .35 * u, .35 + .65 * u)
        for k in range(sides):
            b.f.append((a + k, top + k, top + k, a + k + 1))
        if level == 0:
            # Dark underside.
            c = b.ring([(0, 0, z0 + .05)], [(0, 0, -1)], dark * .6, .2)
            low = b.ring(rim, [(n_[0], n_[1], -1.2) for n_ in normals], dark * .8, .25 + .55 * u)
            for k in range(sides):
                b.f.append((low + k + 1, c, c, low + k))
    return pack(b.p, b.f, b.n, b.c)


def sphere(level):
    """Vertices and quads (triangles stored as degenerate quads) of a subdivided octahedron or icosahedron."""
    t = (1 + 5 ** .5) / 2
    v = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
    v = [np.array(q) / np.linalg.norm(q) for q in v]
    f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8),
         (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    for _ in range(level):
        cache, out = {}, []

        def mid(i, j):
            key = (min(i, j), max(i, j))
            if key not in cache:
                m = v[i] + v[j]
                v.append(m / np.linalg.norm(m))
                cache[key] = len(v) - 1
            return cache[key]
        for i, j, k in f:
            a_, b_, c_ = mid(i, j), mid(j, k), mid(k, i)
            out += [(i, a_, c_), (j, b_, a_), (k, c_, b_), (a_, b_, c_)]
        f = out
    return np.array(v), f


def broadleaf(level):
    """A few leaf masses on a short trunk."""
    b, rng = Builder(), np.random.default_rng(12)
    bark, dark, light = (.070, .052, .038), np.array((.015, .026, .008)), np.array((.072, .105, .028))
    n = 5 if level == 0 else 3
    ring = [(math.cos(2 * math.pi * k / n), math.sin(2 * math.pi * k / n)) for k in range(n + 1)]
    lo = b.ring([(.036 * x, .036 * y, -.04) for x, y in ring], [(x, y, 0) for x, y in ring], bark, 0)
    hi = b.ring([(.024 * x, .024 * y, .42) for x, y in ring], [(x, y, 0) for x, y in ring], bark, .1)
    for k in range(n):
        b.f.append((lo + k, hi + k, hi + k + 1, lo + k + 1))
    blobs = [((.0, .0, .66), (.30, .30, .33), 1), ((.17, .08, .50), (.20, .20, .19), 0), ((-.13, .14, .52), (.21, .20, .20), 0), ((-.03, -.18, .53), (.22, .19, .20), 0)]
    if level:
        blobs = [((.0, .0, .60), (.35, .35, .38), 0)]
    for centre, radius, detail in blobs:
        v, f = sphere(detail)
        w = v * (1 + rng.uniform(-.13, .13, len(v)))[:, None] * radius + centre
        base = len(b.p)
        for q, unit in zip(w, v):
            # Light from the whole crown's shape rather than each blob, and dark pockets towards the inside.
            crown = np.array([q[0], q[1], (q[2] - .55) * .9])
            depth = np.clip(np.linalg.norm(crown / (.36, .36, .36)), 0, 1.2)
            t = np.clip(.15 + .55 * depth + .35 * unit[2], 0, 1)
            b.p.append(tuple(q))
            m = unit * .55 + crown / max(np.linalg.norm(crown), 1e-6) * .45 + [0, 0, .12]
            b.n.append(m / np.linalg.norm(m))
            b.c.append((*(dark + (light - dark) * t), .3 + .7 * np.clip(q[2], 0, 1)))
        for i, j, k in f:
            b.f.append((base + i, base + j, base + k, base + k))
    return pack(b.p, b.f, b.n, b.c)


TREES = {"Conifer_LOD0": lambda: conifer(0), "Conifer_LOD1": lambda: conifer(1), "Broadleaf_LOD0": lambda: broadleaf(0), "Broadleaf_LOD1": lambda: broadleaf(1)}


def oriented(a):
    """Turns every triangle so that it agrees with its shading normals (these axes are left-handed)."""
    p = a.points[a.faces]
    out = np.cross(p[:, 3] - p[:, 1], p[:, 2] - p[:, 0])
    wrong = np.einsum("ij,ij->i", out, a.normals.sum(axis=1)) < 0
    a.faces[wrong] = a.faces[wrong][:, ::-1]
    a.normals[wrong] = a.normals[wrong][:, ::-1]
    a.colors[wrong] = a.colors[wrong][:, ::-1]
    return a


if __name__ == "__main__":
    for name, make in TREES.items():
        a = oriented(make())
        t = sum(len(set(f)) - 2 for f in a.faces.tolist())
        print(name, t, "triangles", a.points.min(0).round(2), a.points.max(0).round(2))
