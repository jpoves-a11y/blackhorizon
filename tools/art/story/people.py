"""Makes somebody out of a body: painted skin, eyes, brows, hair, beard, clothes; then poses, looks and speaks with them.

Everything hangs on numbers of points of the base mesh, which stay the same for every shape of body. So a brow is always on
the brow and a collar always round the neck, whoever wears it. `cast.py` says who looks like what.
"""

from functools import lru_cache

import numpy as np
from scipy.interpolate import PchipInterpolator, griddata
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree

import body as human
import ink
from body import between, group, macro, rotation

SKIN, EYE, HAIR, CLOTH, METAL, PLAIN, LAMP = 1, 2, 3, 4, 5, 6, 9
FINEST = 9              # how often a surface may be divided at most; films need less than portraits


def rgb(code):
    """A colour as three numbers from 0 to 1; what is already one stays as it is."""
    return np.array([int(code[i:i + 2], 16) for i in (1, 3, 5)]) / 255 if isinstance(code, str) else np.asarray(code, float)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def normals(points, faces):
    a, b, c, d = (points[faces[:, k]] for k in range(4))
    n = np.cross(c - a, d - b)
    out = np.zeros_like(points)
    for k in range(4):
        np.add.at(out, faces[:, k], n)
    return unit(out)


def ease(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# --- Places on the face that everybody has -----------------------------------------------------------------------------

class Neutral:
    """The mean body, on which places are named by their coordinates. Eyes at 1.635 high, chin at 1.54, crown at 1.748."""

    def __init__(self):
        self.body = b = human.Body(macro(0.5, 30, 0.5, 0.5, {"caucasian": 1}))
        lift = 1.635 - b.eye["l"][2]
        move = np.array((0, -0.13 - b.eye["l"][1], lift))
        self.points = b.rest + move
        self.neck = b.head[b.index["neck01"]] + move
        self.up = unit(b.head[b.index["head"]] - b.head[b.index["neck01"]])
        self.faces = b.faces[b.parts == "body"]
        self.tri = np.concatenate((self.faces[:, [0, 1, 2]], self.faces[:, [0, 2, 3]]))
        self.normal = normals(self.points, self.faces)
        share = lambda *words: (np.isin(b.bone, [i for i, n in enumerate(b.names) if any(w in n for w in words)]) * b.share).sum(axis=1)
        self.of_head = self.of_neck = None
        self.of_head = share("head", "jaw", "oris", "risorius", "levator", "orbic", "oculi", "tempor", "special", "eye", "tongue")
        self.of_neck = share("neck")
        self.trunk = self.tri[(self.of_head + self.of_neck)[self.tri].max(axis=1) < 0.35]
        self.of_hand = {s: share(*(f"{w}.{s}" for w in ("wrist", "metacarpal1", "metacarpal2", "metacarpal3", "metacarpal4")), *(f"finger{i}-{j}.{s}" for i in range(1, 6) for j in range(1, 4))) for s in "LR"}
        self.of_arm = {s: share(f"upperarm01.{s}", f"upperarm02.{s}", f"lowerarm01.{s}", f"lowerarm02.{s}") + self.of_hand[s] for s in "LR"}
        self.of_leg = {s: share(f"upperleg01.{s}", f"upperleg02.{s}", f"lowerleg01.{s}", f"lowerleg02.{s}", f"foot.{s}", f"toe") for s in "LR"}
        self.of_foot = {s: share(f"foot.{s}", *(f"toe{i}-{j}.{s}" for i in range(1, 6) for j in range(1, 4))) for s in "LR"}

    def below_neck(self, p):
        """How far below a ring round the root of the neck something is: a plane, higher behind than in front."""
        return .0055 - (p - self.neck) @ self.up

    def size(self, target):
        i, d = human._target(target)
        m = np.zeros(len(self.points))
        m[i] = np.linalg.norm(d, axis=1)
        return m / m.max()

    def front(self, xz):
        """Where the lines from the front meet the skin, as triangle and shares of its corners."""
        t = self.points[self.tri]
        facing = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])[:, 1] < 0
        t, ids = t[facing], np.flatnonzero(facing)
        a, b, c = t[:, 0], t[:, 1], t[:, 2]
        area = (b[:, 0] - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (b[:, 2] - a[:, 2])
        area = np.where(np.abs(area) < 1e-12, 1e-12, area)
        found, shares = [], []
        for x, z in np.asarray(xz, float):
            v = ((x - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (z - a[:, 2])) / area
            w = ((b[:, 0] - a[:, 0]) * (z - a[:, 2]) - (x - a[:, 0]) * (b[:, 2] - a[:, 2])) / area
            u = 1 - v - w
            inside = (u > -1e-4) & (v > -1e-4) & (w > -1e-4)
            depth = np.where(inside, u * a[:, 1] + v * b[:, 1] + w * c[:, 1], 9)
            k = int(np.argmin(depth))
            found.append(ids[k])
            shares.append((u[k], v[k], w[k]))
        return np.array(found), np.array(shares)

    def scatter(self, mask, count, rng):
        """Random places where `mask` (one number for each point, 0..1) is large."""
        t = self.points[self.tri]
        weight = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1) * mask[self.tri].min(axis=1)
        k = rng.choice(len(weight), count, p=weight / weight.sum())
        r = np.sort(rng.random((count, 2)), axis=1)
        return k, np.stack((r[:, 0], r[:, 1] - r[:, 0], 1 - r[:, 1]), axis=1)

    def at(self, values, spot, tri=None):
        k, w = spot
        return np.einsum("nij,ni->nj", values[(self.tri if tri is None else tri)[k]], w)


@lru_cache(maxsize=None)
def neutral():
    return Neutral()


@lru_cache(maxsize=None)
def marks():
    """Shares of the skin, 0..1 for each point: lips, brows, cheeks and so on."""
    n = neutral()
    p = n.points
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    front = ease(-n.normal[:, 1], -0.1, 0.4) * (n.of_head > 0.5)
    ball = lambda cx, cz, rx, rz: np.exp(-((x - cx) / rx) ** 2 - ((z - cz) / rz) ** 2) * front
    lips = np.maximum(n.size("mouth/mouth-lowerlip-volume-incr"), n.size("mouth/mouth-upperlip-volume-incr"))
    ear = np.maximum(n.size("ears/l-ear-scale-incr"), n.size("ears/r-ear-scale-incr")) > 0.12
    around = np.degrees(np.arctan2(x, -(y + 0.035)))        # 0 in front, 180 behind
    head = n.of_head > 0.5
    return {
        "lips": ease(lips, 0.18, 0.55), "ear": ear, "around": around, "head": head,
        "cheek": ball(0.048, 1.598, 0.018, 0.016), "nose": ball(0.0, 1.604, 0.013, 0.010),
        "socket": ball(0.031, 1.637, 0.022, 0.012), "under": ball(0.030, 1.622, 0.017, 0.007),
        "lid": ball(0.032, 1.646, 0.018, 0.006),
        "jaw": front * ease(1.612 - z, 0, 0.02) * (1 - ease(lips, 0.1, 0.3)),
    }


# --- Hair --------------------------------------------------------------------------------------------------------------

def hairline(forehead=1.712, temple=1.690, side=1.640, nape=1.578, recede=0.0):
    """How much of each point carries hair: heights of the line in front, at the temples, before the ears, and behind."""
    m, z = marks(), neutral().points[:, 2]
    a = m["around"]
    line = np.interp(a, [0, 18, 34, 47, 58, 70, 84, 96, 125, 180],
                     [forehead, forehead + recede * .3, forehead - .005 + recede, temple - .004 + recede * .6, temple - .024 + recede * .4, temple - .046, side - .014, side, nape + .03, nape])
    return ease(z - line, -0.002, 0.006) * m["head"] * ~m["ear"]


class Skull:
    """Keeps hair out of the head and off the shoulders."""

    def __init__(self, points, normal, keep, extra=None):
        self.points, self.normal = points[keep], normal[keep]
        if extra is not None:
            self.points = np.concatenate((self.points, extra[0]))
            self.normal = np.concatenate((self.normal, extra[1]))
        self.tree = cKDTree(self.points)

    def push(self, p, margin):
        _, i = self.tree.query(p, k=3)
        d = ((p[:, None] - self.points[i]) * self.normal[i]).sum(axis=-1).mean(axis=1)
        n = unit(self.normal[i].sum(axis=1))
        return p + n * np.maximum(margin - d, 0)[:, None]


def comb(kind, u, root):
    """Which way the hair lies at a direction `u` from the middle of the head."""
    tangent = lambda v: unit(v - u * (u * v).sum(axis=1, keepdims=True))
    if kind == "back":
        return tangent(np.broadcast_to(np.array((0, 1.0, 0.15)), u.shape) + np.stack((u[:, 0] * .3, 0 * u[:, 0], -np.abs(u[:, 0]) * .5), axis=1))
    if kind == "down":
        crown = unit(np.array((0.0, 0.30, 0.95)))
        return tangent(u - crown)
    if kind == "forward":
        crown = unit(np.array((0.1, 0.62, 0.78)))
        return tangent(u - crown)
    if kind.startswith("part"):
        at = float(kind[4:] or 0.018)
        side = np.where(root[:, 0] > at, 1.0, -1.0)
        fall = np.clip(np.abs(u[:, 0]) * 1.3, 0, 1)
        return tangent(np.stack((side * (1 - fall * .8), 0.38 - .30 * fall, -0.20 - 1.3 * fall), axis=1))
    if kind == "out":
        return u
    raise KeyError(kind)


def grow(points, normal, mask, count, kind, length, rng, lift=0.5, volume=(0.002, 0.012), stiff=0.72, weight=0.35, curl=0.0,
         turns=3.0, clump=0.5, clumps=260, steps=12, wild=0.10, skull=None, goal=None, center=None, vary=(0.82, 1.08)):
    """
    Strands of hair on points at rest. `length` may be a function of the direction from the middle of the head;
    `goal` is a place where they are tied together.
    """
    n = neutral()
    spot = n.scatter(mask, count, rng)
    root, up = n.at(points, spot), unit(n.at(normal, spot))
    u = unit(root - center)
    long = length(u, root) if callable(length) else np.full(count, length)
    long = long * rng.uniform(*vary, count)
    margin = rng.uniform(volume[0], volume[1], count)
    p, d = root.copy(), unit(up * lift + comb(kind, u, root) * (1 - lift * 0.5))
    path = [root - up * 0.002]
    seed = rng.normal(size=(count, 3))
    phase = rng.random(count) * 6.28
    size = long / (steps - 1)
    for i in range(1, steps):
        u = unit(p - center)
        flow = comb(kind, u, root)
        if goal is not None:
            flow = unit(goal - p)
        d = unit(d * stiff + flow * (1 - stiff) + np.array((0, 0, -1.0)) * weight * (0 if goal is not None else i / steps) + seed * wild * 0.3)
        p = p + d * size[:, None]
        if skull is not None:
            p = skull.push(p, margin * min(1, i / 2.5))
        path.append(p)
    path = np.stack(path, axis=1)
    # Locks: every strand bends towards the leader of its lock, the more the nearer to the tip.
    if clump:
        leader = rng.choice(count, min(clumps, count), replace=False)
        near = leader[cKDTree(root[leader]).query(root)[1]]
        t = np.linspace(0, 1, steps)[None, :, None] ** 1.2
        path = path + (path[near] - path) * t * clump
        phase = phase[near] + rng.normal(size=count) * 0.35
    if curl:
        t = np.linspace(0, 1, steps)
        a = phase[:, None] + t[None] * turns * 6.28
        side = unit(np.cross(d, np.array((0, 0, 1.0)) + 1e-3))
        other = np.cross(d, side)
        grow_ = np.clip(t * 3, 0, 1)[None, :, None] * curl
        path = path + (np.cos(a)[..., None] * side[:, None] + np.sin(a)[..., None] * other[:, None]) * grow_
    return spot, path


# --- Clothes -----------------------------------------------------------------------------------------------------------

def smooth(points, faces, times, keep=None):
    """Lets every point move to the middle of its neighbours, so that cloth hangs over the body instead of showing it."""
    e = np.concatenate([faces[:, [k, (k + 1) % 4]] for k in range(4)])
    e = np.unique(np.sort(e[e[:, 0] != e[:, 1]], axis=1), axis=0)
    e = np.concatenate((e, e[:, ::-1]))
    many = np.maximum(np.bincount(e[:, 0], minlength=len(points)), 1)[:, None]
    p = points.copy()
    for _ in range(times):
        s = np.zeros_like(p)
        np.add.at(s, e[:, 0], p[e[:, 1]])
        q = p * 0.4 + s / many * 0.6
        p = q if keep is None else np.where(keep[:, None], p, q)
    return p


@lru_cache(None)
def fine():
    """Where the front of the trunk is made of much smaller faces than the rest of it."""
    n = neutral()
    e = np.concatenate([n.faces[:, [k, (k + 1) % 4]] for k in range(4)])
    e = np.unique(np.sort(e[e[:, 0] != e[:, 1]], axis=1), axis=0)
    a, b, p = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]], n.points
    long = np.bincount(a, np.linalg.norm(p[a] - p[b], axis=1), len(p)) / np.maximum(np.bincount(a, minlength=len(p)), 1)
    small = (long < .010) & (p[:, 1] < -.10) & (np.abs(p[:, 0]) < .15) & (p[:, 2] > 1.0) & (p[:, 2] < 1.42)
    return small | (np.bincount(a, small[b], len(p)) > 0)


def folds(points, size, seed, scale=(14, 14, 7)):
    """Soft noise for wrinkles: a few waves in random directions."""
    rng = np.random.default_rng(seed)
    out = np.zeros(len(points))
    for k in range(9):
        w = rng.normal(size=3) * np.array(scale) * (1 + k * 0.35)
        out += np.sin(points @ w + rng.random() * 6.28 + 1.4 * np.sin(points @ w[[1, 2, 0]] * 0.6)) / (1 + k * 0.4)
    return out * size / 2.2


# --- Rays, ribbons, rings and tubes ------------------------------------------------------------------------------------

def hit(points, tri, origin, direction):
    """The first triangle each ray meets: number and shares of the corners, and how far away (9 for a miss)."""
    a, b, c = points[tri[:, 0]], points[tri[:, 1]], points[tri[:, 2]]
    ab, ac = b - a, c - a
    found, shares, way = [], [], []
    for o, d in zip(np.asarray(origin, float), np.asarray(direction, float)):
        h = np.cross(d, ac)
        det = (ab * h).sum(axis=1)
        inv = 1 / np.where(np.abs(det) < 1e-14, 1e-14, det)
        s = o - a
        v = (s * h).sum(axis=1) * inv
        q = np.cross(s, ab)
        w = (q @ d) * inv
        t = (ac * q).sum(axis=1) * inv
        t = np.where((v > -1e-5) & (w > -1e-5) & (v + w < 1 + 1e-5) & (t > 0), t, 9.0)
        k = int(np.argmin(t))
        found.append(k)
        shares.append((1 - v[k] - w[k], v[k], w[k]))
        way.append(t[k])
    return np.array(found), np.array(shares), np.array(way)


def resample(path, count):
    """The same way with `count` points, all as far from each other along it, rounded at the corners."""
    from scipy.interpolate import PchipInterpolator
    path = np.asarray(path, float)
    along = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))))
    if along[-1] < 1e-9:
        return np.repeat(path[:1], count, axis=0)
    return PchipInterpolator(along, path)(np.linspace(0, along[-1], count))


def grid(points, closed=False):
    """Fours of numbers for a sheet of points (rows, columns, 3)."""
    r, c = points.shape[:2]
    i = np.arange(r * c).reshape(r, c)
    j = np.concatenate((i, i[:, :1]), axis=1) if closed else i
    return np.stack((j[:-1, :-1], j[:-1, 1:], j[1:, 1:], j[1:, :-1]), axis=-1).reshape(-1, 4)


def tube(path, radius, sides=10, count=None):
    """A round bar along a way; the radius may change along it."""
    path = resample(path, count or max(12, len(path) * 4))
    d = unit(np.gradient(path, axis=0))
    side = unit(np.cross(d, np.array((0.13, 0.31, 0.94))))
    other = np.cross(d, side)
    a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    r = np.broadcast_to(np.interp(np.linspace(0, 1, len(path)), np.linspace(0, 1, np.size(radius)), np.atleast_1d(radius)), (len(path),))
    p = path[:, None] + r[:, None, None] * (np.cos(a)[None, :, None] * side[:, None] + np.sin(a)[None, :, None] * other[:, None])
    ends = np.stack((path[0], path[-1]))
    faces = grid(p, True)
    n = len(p) * sides
    first = np.arange(sides)
    last = n - sides + first
    caps = [np.stack((np.full(sides, n), np.roll(first, -1), first, first), axis=1), np.stack((np.full(sides, n + 1), last, np.roll(last, -1), np.roll(last, -1)), axis=1)]
    return np.concatenate((p.reshape(-1, 3), ends)), np.concatenate([faces] + caps)


def ball(center, radii, rows=24, columns=36, power=(1.0, 1.0)):
    """A sphere, or something between a sphere and a box when the power is below 1."""
    v, u = np.linspace(-np.pi / 2, np.pi / 2, rows), np.linspace(0, 2 * np.pi, columns, endpoint=False)
    f = lambda x, e: np.sign(x) * np.abs(x) ** e
    out = np.cos(v)
    out[[0, -1]] = 0                    # not quite nothing would leave a hole at the poles of a box
    p = np.stack((f(out, power[0])[:, None] * f(np.cos(u), power[1])[None], f(out, power[0])[:, None] * f(np.sin(u), power[1])[None],
                  np.repeat(f(np.sin(v), power[0])[:, None], columns, axis=1)), axis=-1)
    return p.reshape(-1, 3) * np.asarray(radii) + center, grid(p, True)


def cut(faces, field):
    """
    Cuts a mesh cleanly where `field` (one number for each point) goes through zero, and keeps what is above it. Gives the
    faces, and for every new point the two points between which it lies and how far it is from the first.
    """
    inside = field > 0
    many = inside[faces].sum(axis=1)
    kept, new, number = [tuple(f) for f in faces[many == 4]], [], {}
    for f in faces[(many > 0) & (many < 4)]:
        ring, out = [a for i, a in enumerate(f) if a != f[i - 1]], []
        for i, a in enumerate(ring):
            b = ring[(i + 1) % len(ring)]
            if inside[a]:
                out.append(a)
            if inside[a] != inside[b]:
                p, q = min(a, b), max(a, b)
                k = field[p] / (field[p] - field[q])
                if min(k, 1 - k) < .10:                     # no slivers: a point so near is taken itself
                    out.append(p if k < .5 else q)
                    continue
                if (p, q) not in number:
                    number[p, q] = len(field) + len(new)
                    new.append((p, q, k))
                out.append(number[p, q])
        out = [a for i, a in enumerate(out) if a != out[i - 1]]
        for i in range(1, len(out) - 1, 2):
            kept.append((out[0], out[i], out[i + 1], out[min(i + 2, len(out) - 1)]))
    return np.array(kept, faces.dtype), new


def even(points, faces, first, times=12):
    """A cut edge as a tailor would make it: its points (those from `first` on) are drawn into a smooth line that is as long as before."""
    e = np.sort(np.concatenate([np.stack((faces[:, i], faces[:, i - 1]), axis=1) for i in range(faces.shape[1])]), axis=1)
    e, uses = np.unique(e[e[:, 0] != e[:, 1]], axis=0, return_counts=True)
    e = e[(uses == 1) & (e[:, 0] >= first)]
    p, q = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
    inner = np.bincount(p, minlength=len(points)) == 2
    for much in (.5, -.53) * times:
        mean = np.stack([np.bincount(p, points[q, i], len(points)) for i in range(3)], axis=1) / 2
        points = np.where(inner[:, None], points + (mean - points) * much, points)
    return points


def join(*parts):
    points, faces, n = [], [], 0
    for p, f in parts:
        points.append(p)
        faces.append(np.asarray(f) + n)
        n += len(p)
    return np.concatenate(points), np.concatenate(faces)


# --- Somebody ----------------------------------------------------------------------------------------------------------

class Layer:
    """Something that is drawn. `rest` are its points, `bone` and `share` say what it follows."""

    def __init__(self, name, rest, faces, color, material, bone=None, share=None, subdivide=0, follow=None, plain=False):
        self.name, self.rest, self.faces, self.color, self.material = name, np.asarray(rest, float), faces, color, material
        self.bone, self.share, self.subdivide, self.follow, self.object, self.flat, self.shadow = bone, share, subdivide, follow, None, plain, True


class Person:
    def __init__(self, look):
        self.look = look
        shape = macro(look.get("man", 0), look.get("age", 35), look.get("muscle", .5), look.get("weight", .5), look.get("race", {"caucasian": 1}),
                      look.get("height", .5), look.get("ideal", .6))
        shape.update(look.get("shape", {}))
        self.body = b = human.Body(shape)
        self.n = neutral()
        self.faces, self.tri = self.n.faces, self.n.tri
        self.normal = normals(b.rest, self.faces)
        self.tree = cKDTree(b.rest[: len(group("body"))])
        self.rng = np.random.default_rng(look.get("seed", 1))
        self.layers, self.hairs, self.sleeves = [], [], []
        self.eye = {s: b.eye[s] for s in "lr"}
        self.mid = (self.eye["l"] + self.eye["r"]) / 2
        self.center = self.mid + (0, 0.085, 0.022)          # the middle of the skull
        self.chest = None
        self.skin()
        self.eyes()
        for part in look.get("wears", ()):
            getattr(self, part[0])(**(part[1] if len(part) > 1 else {}))
        if look.get("hair"):
            self.hair(**look["hair"])
        for extra in look.get("hairs", ()):
            self.hair(**extra)
        if look.get("brows", True):
            self.brows(**(look["brows"] if isinstance(look.get("brows"), dict) else {}))
        if look.get("beard"):
            self.beard(**look["beard"])

    # .. what hangs on what ..

    def weights(self, points, only=None):
        """The bones that the nearest skin follows; or one bone alone."""
        if only is not None:
            return np.full((len(points), 1), self.body.index[only]), np.ones((len(points), 1), np.float32)
        d, i = self.tree.query(points, k=4)
        w = 1 / (d + 0.004) ** 2
        w /= w.sum(axis=1, keepdims=True)
        full = np.zeros((len(points), len(self.body.names)), np.float32)
        for k in range(4):
            np.add.at(full, (np.arange(len(points))[:, None], self.body.bone[i[:, k]]), self.body.share[i[:, k]] * w[:, k:k + 1])
        best = np.argsort(-full, axis=1)[:, :5]
        top = np.take_along_axis(full, best, axis=1)
        return best, top / top.sum(axis=1, keepdims=True)

    def add(self, name, points, faces, color, mat, only=None, subdivide=0, bones=None, flat=False):
        bone, share = bones if bones is not None else self.weights(points, only)
        self.layers.append(Layer(name, points, faces, color, mat, bone, share, subdivide, plain=flat))
        return self.layers[-1]

    # .. skin and eyes ..

    def skin(self):
        look, m, n = self.look, marks(), self.n
        base = rgb(look.get("skin", "#e8b496"))
        lips = rgb(look["lips"]) if "lips" in look else base * (0.86, 0.62, 0.60)
        c = np.repeat(base[None], len(self.body.rest), axis=0)
        mix = lambda c, share, to: c + (np.asarray(to) - c) * np.clip(share, 0, 1)[:, None]
        blush = look.get("blush", 0.35)
        c = mix(c, m["cheek"] * blush, base * (1.02, 0.74, 0.70))
        c = mix(c, m["nose"] * blush, base * (1.0, 0.78, 0.74))
        c = mix(c, m["socket"] * look.get("sockets", 0.35), base * (0.72, 0.60, 0.62))
        c = mix(c, m["under"] * look.get("tired", 0.2), base * (0.62, 0.50, 0.56))
        if "lid" in look:
            c = mix(c, m["lid"] * 0.9, rgb(look["lid"]))
        if "stubble" in look:
            jaw = m["jaw"] * ease(marks()["around"], 118, 92) + 0
            c = mix(c, jaw * look["stubble"], base * 0.52 + 0.03)
        c = mix(c, m["lips"] * look.get("lipstick", 0.75), lips)
        if look.get("hair") and "under" not in look["hair"]:        # the skin below the hair is darker, or every gap would shine
            c = mix(c, hairline(**(look["hair"].get("line") or {})) * .72, rgb(look["hair"]["color"]) * .8)
        if "grey" in look:                     # a short shadow of hair on a shaved head
            c = mix(c, hairline(**look["grey"].get("line", {})) * look["grey"].get("much", 0.5), rgb(look["grey"]["color"]))
        shown = (n.of_head + n.of_neck)[self.faces].min(axis=1) > 0.30
        for s in "LR":
            shown |= n.of_hand[s][self.faces].min(axis=1) > 0.35
        self.shown = shown
        self.layers.append(Layer("skin", self.body.rest, self.faces[shown], c, ("skin", SKIN, dict(gloss=.05, rough=.36)), follow="skin", subdivide=1))
        if look.get("freckles"):
            self.freckles(base * (.74, .53, .43), int(64 * look["freckles"]))
        if look.get("scar"):                   # through the left brow and down the cheek
            for way in (((.0265, 1.6860), (.0305, 1.6720), (.0350, 1.6590)), ((.0410, 1.6190), (.0440, 1.6080), (.0465, 1.5970))):
                self.scratch(way, .0026, base * (1.05, .76, .73))
        dark = rgb("#c9b8ae")
        for part, color in (("helper-upper-teeth", (.90, .88, .82)), ("helper-lower-teeth", (.80, .78, .74)), ("helper-tongue", (.62, .28, .28))):
            self.layers.append(Layer(part, self.body.rest, self.body.faces[self.body.parts == part], color, ("teeth", PLAIN, {}), follow="skin"))

    def mark(self, name, xz, faces, color, off=.0007):
        """Something small that is painted on the face and moves with it; its corners by their coordinates on the front of the neutral body."""
        spot = self.n.front(xz)
        rest = self.n.at(self.body.rest, spot) + unit(self.n.at(self.normal, spot)) * off
        self.layers.append(Layer(name, rest, faces, color, ("skin", SKIN, dict(gloss=.05, rough=.36)), follow="mark"))
        self.layers[-1].spot, self.layers[-1].off = spot, off

    def freckles(self, color, count):
        rng, m, n = np.random.default_rng(4), marks(), self.n
        front = ease(-n.normal[:, 1], .25, .55)
        at = n.scatter(np.clip(m["cheek"] * .8 + m["nose"] + m["under"] * .5, 0, 1) * front, count, rng)
        root, up = n.at(n.points, at), unit(n.at(n.normal, at))
        u = unit(np.cross(up, (0, 0, 1.0)))
        a = np.linspace(0, 2 * np.pi, 9)[:-1]
        size = rng.uniform(.00045, .00105, count)
        ring = root[:, None] + (np.cos(a)[None, :, None] * u[:, None] + np.sin(a)[None, :, None] * np.cross(up, u)[:, None] * rng.uniform(.7, 1, count)[:, None, None]) * size[:, None, None]
        points = np.concatenate([root[:, None], ring], axis=1)
        fan = np.array([(0, 1, 2, 3), (0, 3, 4, 5), (0, 5, 6, 7), (0, 7, 8, 1)])
        self.mark("freckles", points.reshape(-1, 3)[:, [0, 2]], (fan[None] + np.arange(count)[:, None, None] * 9).reshape(-1, 4), color)

    def scratch(self, way, wide, color):
        """A thin line on the skin that gets thinner towards its ends."""
        p = resample(np.c_[np.asarray(way, float), np.zeros(len(way))], 16)[:, :2]
        side = np.gradient(p, axis=0) @ np.array(((0, 1.0), (-1.0, 0)))
        half = unit(side) * (wide / 2 * np.sin(np.linspace(.12, np.pi - .12, 16)) ** .6)[:, None]
        rows = np.stack((p - half, p, p + half), axis=1)
        self.mark("scar", rows.reshape(-1, 2), grid(np.zeros((16, 3, 3))), color)

    def eyes(self):
        look = self.look
        iris, r = rgb(look.get("iris", "#6b8fa6")), 0.0163
        rows, columns = 40, 40
        a = np.concatenate((np.linspace(0, 0.62, 26), np.linspace(0.70, np.pi, 14)))       # angle from the pupil
        u = np.linspace(0, 2 * np.pi, columns, endpoint=False)
        p = np.stack((np.sin(a)[:, None] * np.cos(u), -np.repeat(np.cos(a)[:, None], columns, axis=1), np.sin(a)[:, None] * np.sin(u)), axis=-1).reshape(-1, 3)
        angle = np.repeat(a, columns)
        ray = 0.85 + 0.15 * np.sin(np.tile(u, len(a)) * 17)
        white = np.array((.95, .94, .92))
        c = np.where((angle < 0.165)[:, None], 0.02, np.where((angle < 0.40)[:, None], (iris * 0.75 + 0.5 * iris * ease(angle, .16, .36)[:, None]) * ray[:, None],
                     np.where((angle < 0.455)[:, None], iris * 0.22, white * (1 - 0.16 * ease(angle, .5, 1.1))[:, None])))
        for s in "lr":
            self.layers.append(Layer(f"eye-{s}", p * r + self.eye[s], grid(p.reshape(len(a), columns, 3), True), c, ("eye", EYE, {}), follow=f"eye-{s}"))
            glint, faces = ball((0, 0, 0), (0.0021, 0.0008, 0.0026), 8, 12)
            self.layers.append(Layer(f"glint-{s}", glint, faces, (1, 1, 1), ("glint", LAMP, dict(emit=1.0)), follow=f"glint-{s}"))
        lash = look.get("lashes", 0.35 if look.get("man", 0) > .5 else 1.0)
        for s in "lr":
            part = f"helper-{s}-eyelashes-2"
            i = group(part)
            rest = self.body.rest.copy()
            near = cKDTree(self.body.rest[: len(group("body"))]).query(rest[i])[1]
            rest[i] = rest[near] + (rest[i] - rest[near]) * lash + (0, -0.0006, 0)
            self.layers.append(Layer(part, rest, self.body.faces[self.body.parts == part], rgb(look.get("lash", "#1a1213")), ("lash", PLAIN, {}), follow="lash"))

    def brows(self, color=None, thick=1.0, arch=1.0, count=260, long=0.0085, low=0.0):
        """Two brows of short hair, each along a line on the skin that moves with the face."""
        color = rgb(color or self.look.get("brow", "#3a2a22"))
        way = np.array([(0.0115, 1.6485), (0.020, 1.6520), (0.031, 1.6555), (0.042, 1.6560), (0.052, 1.6520), (0.0585, 1.6465)])
        way[:, 1] = 1.6485 + (way[:, 1] - 1.6485) * arch - low
        for side in (1, -1):
            t = self.rng.random(count)
            line = resample(np.c_[way, np.zeros(len(way))], 60)[(t * 59).astype(int), :2]
            width = 0.0031 * thick * np.interp(t, [0, .15, .6, 1], [.75, 1, .8, .35])
            xz = line + np.c_[np.zeros(count), self.rng.uniform(-1, 1, count) * width]
            xz[:, 0] *= side
            spot = self.n.front(xz)
            lie = np.stack((side * np.interp(t, [0, .2, 1], [.35, .9, 1]), np.full(count, -0.10), np.interp(t, [0, .2, 1], [1.0, .5, -.35])), axis=1)
            self.hairs.append(dict(spot=spot, lie=unit(lie + self.rng.normal(size=(count, 3)) * .12), long=long * self.rng.uniform(.6, 1.1, count), steps=4,
                                   radius=0.00034 * (0.7 + 0.3 * thick), color=self.shades(color, count, .10), name=f"brow{side}", follow="face", lift=.10))

    def beard(self, color=None, long=0.006, count=5200, radius=0.00028, moustache=1.0, cheek=1.606, chin=1.0, sides=True, hang=0.55, spread=.25):
        """Hair on the jaw and the upper lip, which moves with the mouth."""
        color = rgb(color or self.look.get("brow", "#3a2a22"))
        m, p = marks(), self.n.points
        x, z = np.abs(p[:, 0]), p[:, 2]
        front = ease(-self.n.normal[:, 1] + 0.55, 0, .3)
        lips = 1 - ease(m["lips"], 0.05, 0.3)
        line = np.interp(x, [0, .02, .045, .062, .075], [1.560, 1.566, cheek - .018, cheek, cheek + .02])
        jaw = ease(line - z, -0.002, 0.008) * ease(z, 1.522, 1.538) * (m["around"] < (100 if sides else 40)) * chin
        lip = ease(z, 1.5765, 1.580) * ease(1.5905 - z, 0, 0.004) * (x < 0.030) * moustache
        mask = np.clip(jaw + lip, 0, 1) * lips * m["head"] * front
        spot = self.n.scatter(mask, count, self.rng)
        root = self.n.at(p, spot)
        down = np.stack((np.sign(root[:, 0]) * .25, np.full(count, -.15), np.full(count, -1.0)), axis=1)
        lie = unit(down * hang + self.n.at(self.n.normal, spot) * (1 - hang) + self.rng.normal(size=(count, 3)) * spread)
        size = long * self.rng.uniform(.6, 1.1, count) * np.interp(root[:, 2], [1.535, 1.56, 1.60], [1.15, 1.0, .55])
        self.hairs.append(dict(spot=spot, lie=lie, long=size, steps=6, radius=radius, color=self.shades(color, count, .14), name="beard", follow="face", lift=.05))

    def shades(self, color, count, much=0.14, grey=0.0, silver="#c9ccd0"):
        c = color * self.rng.normal(1, much, (count, 1))
        white = self.rng.random(count) < grey
        c[white] = rgb(silver) * self.rng.normal(1, .08, (white.sum(), 1))
        return np.clip(c, 0, 1)

    def hair(self, kind="down", color="#3a2a22", count=15000, length=0.08, line=None, radius=0.00042, grey=0.0, streak=None, much=0.13, tie=None, name="hair", cut=None,
             under=None, **how):
        """The hair of the head. `cut` is a function of (x, y, z at rest) that says how long, `streak` one that says how grey."""
        p = self.body.rest
        mask = hairline(**(line or {}))
        n = self.n.points
        a = marks()["around"]
        mask = mask * (1 + 2.4 * ease(a, 46, 60) * (1 - ease(a, 94, 106)))      # denser at the temples, where it is short
        if under is not None:
            mask = mask * under(n)
        extra = None
        if self.chest is not None:
            i = np.flatnonzero((self.n.of_head + self.n.of_neck) < 0.6)
            extra = (self.chest[i] + self.normal[i] * 0.004, self.normal[i])
        skull = Skull(p, self.normal, np.flatnonzero((self.n.of_head + self.n.of_neck) >= 0.6), extra)
        long = (lambda u, root: cut(u) * length) if cut else length
        goal = None if tie is None else self.center + np.array(tie)
        spot, path = grow(p, self.normal, mask, count, kind, long, self.rng, skull=skull, goal=goal, center=self.center, **how)
        c = self.shades(rgb(color), count, much, grey)
        if streak:
            root = path[:, 0] - self.center
            s = streak[1](root) if callable(streak[1]) else np.full(count, streak[1])
            c = c + (rgb(streak[0]) * self.rng.normal(1, .08, (count, 1)) - c) * (self.rng.random(count) < s)[:, None]
        self.hairs.append(dict(path=path, radius=radius, color=np.clip(c, 0, 1), name=name, follow="head"))

    # .. clothes ..

    def drape(self, points, deep=.004, fall=.22):
        """
        In front, cloth goes straight across from one side of the chest to the other, and from there it falls: `fall` says
        how much it comes back to the body on its way down (0 = like a curtain, 1 = at 45 degrees). It is as smooth as a
        map of it with a point every five millimetres, however fine the body is made there; nothing sinks by more than `deep`.
        """
        n = self.n.points
        free = (np.abs(n[:, 0]) < .20) & (n[:, 2] > .79) & (n[:, 2] < 1.47) & (self.n.of_head + self.n.of_neck < .5)
        plain = smooth(points, self.faces, 200, keep=~(free & fine()))                               # what the body has there in small folds is ironed out
        ny = normals(smooth(plain, self.faces, 60, keep=~free), self.faces)[:, 1]                    # whether a place is in front, whatever small things there look to
        ny = np.where(fine(), np.minimum(ny, -.6), ny)
        used = free & (ny < -.10)
        used[len(group("body")):] = False
        x, z = np.linspace(-.24, .24, 97), np.linspace(points[used, 2].max(), points[used, 2].min(), 130)
        gx, gz = np.meshgrid(x, z)
        flat = np.stack((points[used, 0], points[used, 2]), axis=1)
        first = griddata(flat, -points[used, 1], (gx, gz), "linear")
        near = griddata(flat, -points[used, 1], (gx, gz), "nearest")
        known = ~np.isnan(first)
        first = np.where(known, first, near - .05)
        d = first.copy()
        for k in range(1, len(z)):
            d[k] = np.maximum(d[k], d[k - 1] - fall * (z[k - 1] - z[k]))
        for row in d:                                            # the shortest way round: nothing hangs into a hollow
            top = [0]
            for k in range(1, len(x)):
                while len(top) > 1 and (row[top[-1]] - row[top[-2]]) * (k - top[-2]) <= (row[k] - row[top[-2]]) * (top[-1] - top[-2]):
                    top.pop()
                top.append(k)
            row[:] = np.interp(np.arange(len(x)), top, row[top])
        soft = gaussian_filter(d, 4, mode="nearest")
        inner = known & (np.abs(gx) < .14) & (gz > z.min() + .06) & (gz < z.max() - .06)
        soft = soft + max((first - soft)[inner].max() - deep, 0)
        plain[:, 1] = -map_coordinates(soft, [np.interp(plain[:, 2], z[::-1], np.arange(len(z))[::-1]), np.interp(plain[:, 0], x, np.arange(len(x)))], order=1, mode="nearest")
        much = ease(-ny, .12, .45) * free * ease(-np.abs(n[:, 0]), -.20, -.15) * ease(n[:, 2], .80, .91) * ease(-n[:, 2], -1.46, -1.38)
        return points + (plain - points) * much[:, None]

    def cloth(self, name, color, offset, where, times=10, wrinkle=0.0035, seed=1, bump=0.35, subdivide=2, gloss=0.0, paint=None, rough=.5, fall=.22):
        """
        The body once more, larger and smoothed until only cloth is left of it. `where` chooses the points; if it is not only
        yes or no but a distance from the edge, the edge is cut cleanly there.
        """
        b, body = self.body, len(group("body"))
        away = self.n.of_head + self.n.of_neck
        base = self.chest if self.chest is not None else b.rest
        z, x = self.n.points[:, 2], np.abs(self.n.points[:, 0])
        trunk = (x < 0.17) & (z > 0.95) & (z < 1.40) & (away < .1)
        s = smooth(b.rest, self.faces, 90, keep=~trunk)
        s = smooth(s, self.faces, times, keep=away > 0.8)
        s = s + folds(b.rest, wrinkle, seed)[:, None] * self.normal
        d = ((s - base) * self.normal).sum(axis=1)
        s = self.drape(s + self.normal * np.maximum(offset - d, 0)[:, None], offset * .6, fall)
        if where.dtype == bool:
            faces, new = self.faces[where[self.faces].min(axis=1)], []
        else:
            faces, new = cut(self.faces, where)
            where = where > 0
        c = np.repeat(rgb(color)[None], len(s), axis=0)
        if paint:
            for share, to in paint:
                share = share(self.n.points) if callable(share) else share
                c = c + (rgb(to) - c) * np.clip(share, 0, 1)[:, None]
        rest, bone, share = s, b.bone, b.share
        if new:
            p, q, k = (np.array(v) for v in zip(*new))
            between_ = lambda v: np.concatenate([v, v[p] * (1 - k[:, None]) + v[q] * k[:, None]])
            rest, c = even(between_(s), faces, len(s)), between_(c)
            more, part = self.weights(rest[len(s):])
            bone, share = np.concatenate([bone, more]), np.concatenate([share, part])
        self.layers.append(Layer(name, rest, faces, c, (f"cloth{bump}{gloss}", CLOTH, dict(bump=bump, bump_scale=38.0, gloss=gloss, rough=rough)), bone, share, subdivide))
        if name not in ("gloves", "boots"):
            self.sleeves.append((self.layers[-1], where, color))
        keep = np.zeros(len(rest), bool)
        keep[np.unique(faces)] = True
        keep = keep[:len(s)]
        self.chest = np.where(keep[:, None], s, base)
        self.over = normals(self.chest, self.faces)
        return s

    def suit(self, color="#5d6d78", offset=0.007, legs=True, boots="#1b1c20", gloves=None, sleeve=1.0, **how):
        n = self.n
        hands = n.of_hand["L"] + n.of_hand["R"]
        where = np.where(hands < 0.5, n.below_neck(n.points) + .012, -1.0)              # a clean edge at the neck; the cuffs hide the one at the wrists
        if not legs:
            where = np.minimum(where, n.points[:, 2] - 0.86)
        self.cloth("suit", color, offset, where, **how)
        if legs and boots:
            self.cloth("boots", boots, 0.012, n.points[:, 2] < 0.25, times=6, wrinkle=0, bump=0, gloss=.25, subdivide=1)
        if gloves:
            self.cloth("gloves", gloves, 0.003, hands > 0.3, times=1, wrinkle=0, bump=0, subdivide=1)

    def jacket(self, color="#39434c", offset=0.009, opening=((1.20, 0.0), (1.40, 0.045), (1.44, 0.07)), low=0.86, name="jacket", **how):
        """Open in front: `opening` says how far from the middle its edge is, by height on the neutral body."""
        n = self.n
        p = n.points
        z, w = np.array([o[0] for o in opening]), np.array([o[1] for o in opening])
        gap = np.interp(p[:, 2], z, w, left=-1)
        open_ = np.abs(p[:, 0]) - gap + np.clip(p[:, 1] + .045, 0, None) * 1.2          # only in front
        edge = np.minimum(np.minimum(n.below_neck(p), p[:, 2] - low), open_)
        where = np.where(n.of_hand["L"] + n.of_hand["R"] < 0.35, edge, -1.0)
        self.cloth(name, color, offset, where, **how)
        self.lapels, self.low, self.coat = (z, w), low, self.layers[-1]
        for layer in self.layers:
            if layer.name == "collar":
                self.tuck(layer)

    def tuck(self, layer, gap=.004):
        """A collar goes under the jacket: two cloths that go through each other have no clean edge."""
        coat = self.coat
        a, b, c = (coat.faces[:, k] for k in range(3))
        k = np.array([(i, j) for i in range(6) for j in range(6 - i)]) / 5
        mix_ = lambda v: (v[a][:, None] * (1 - k.sum(axis=1))[None, :, None] + v[b][:, None] * k[None, :, :1] + v[c][:, None] * k[None, :, 1:]).reshape(-1, 3)
        spots, up = mix_(coat.rest), unit(mix_(smooth(normals(coat.rest, coat.faces), coat.faces, 6)))
        p, q = np.concatenate([np.stack((layer.faces[:, i], layer.faces[:, i - 1]), axis=1) for i in range(layer.faces.shape[1])]).T
        p, q = np.r_[p, q], np.r_[q, p]
        count = np.maximum(np.bincount(p, minlength=len(layer.rest)), 1)
        round_ = lambda v: np.stack([np.bincount(p, v[q, i], len(v)) / count for i in range(v.shape[1])], axis=1)
        tree = cKDTree(spots)
        for _ in range(3):
            away, at = tree.query(layer.rest)
            u = up[at]
            h = ((layer.rest - spots[at]) * u).sum(axis=1)
            beside = np.sqrt(np.maximum(away ** 2 - h ** 2, 0))
            need = np.where((beside < .012) & (np.abs(h) < .05), np.clip(h + gap - np.clip(beside - .004, 0, None) * .8, 0, None), 0)
            much = need[:, None]
            for _ in range(40):
                much = np.maximum(need[:, None], (much + round_(much)) / 2)
            push = -u * much
            for _ in range(12):
                push = (push + round_(push)) / 2
            layer.rest = layer.rest + push * ease(-away, -.05, -.02)[:, None]
        return float(np.where(beside < .002, h, -1).max())

    def cuffs(self, long=.046):
        """
        Closes the sleeves at the wrists with a band each, in the colour of what is worn there; where a shirt is under a
        jacket, a little of its cuff is seen. Portraits end above the hands, so only films ask for them.
        """
        b, body, columns = self.body, len(group("body")), 44
        rest = b.rest[:body]
        for side in "LR":
            wrist, elbow = b.head[b.index[f"wrist.{side}"]], b.head[b.index[f"lowerarm01.{side}"]]
            axis = unit(wrist - elbow)
            u = unit(np.cross(axis, (0, 1.0, 0)))
            v = np.cross(axis, u)
            way = b.rest - wrist
            high = way @ axis
            near = (np.linalg.norm(way - high[:, None] * axis, axis=1) < .075) & (high > -.12)
            here = near[self.tri].all(axis=1) & (high[self.tri].max(axis=1) < .05)
            a = np.linspace(0, 2 * np.pi, columns, endpoint=False)
            out = np.cos(a)[:, None] * u + np.sin(a)[:, None] * v

            def round_it(points, h):
                _, _, d = hit(points, self.tri[here], wrist + axis * h + out * .3, -out)
                r = np.where(d < .3, .3 - d, np.nan)
                r = np.where(np.isnan(r), np.nanmean(r), r)
                return np.convolve(np.r_[r[-4:], r, r[:4]], np.ones(9) / 9, "valid")

            worn = [q for q in self.sleeves if q[1][near & (np.abs(high + .05) < .02)].mean() > .5]
            skin = {h: round_it(b.rest, h) for h in (-long, -long / 2, 0.0, .012)}
            for k, (layer, _, color) in enumerate(worn):
                end = .004 if k == len(worn) - 1 else .015           # what is worn under something else looks out of it
                thick = .0035 + .0025 * k
                cloth = [np.maximum(round_it(layer.rest, h), skin[h]) for h in (-long, -long / 2)]
                r = np.maximum(np.maximum(cloth[1], skin[0.0] + .003), skin[.012] + .001)
                rows = [(-long, cloth[0] - .001), (-long, cloth[0] + thick * .8), (-long + .004, cloth[0] + thick), (-long / 2, (cloth[1] + r) / 2 + thick), (end - .004, r + thick), (end, r + thick * .75), (end, r - .001), (end - .002, skin[0.0] - .004)]
                p = np.concatenate([wrist + axis * h + out * q[:, None] for h, q in rows])
                arm = np.full((len(p), 1), b.index[f"lowerarm02.{side}"]), np.ones((len(p), 1))         # stiff: the hand turns inside of it
                self.add("cuff", p, grid(p.reshape(len(rows), columns, 3), True), rgb(color) * (.80 if k == len(worn) - 1 else 1.0), layer.material, subdivide=1, bones=arm)
                beyond = near & (high > -.030)                  # what lies there would follow the hand and look out
                beyond = np.r_[beyond, np.zeros(len(layer.rest) - len(beyond), bool)]
                layer.faces = layer.faces[~beyond[layer.faces].any(axis=1)]
            self.shown |= (near & (high > -.032) & (high < .03))[self.faces].all(axis=1)
        for layer in self.layers:
            if layer.name == "skin":                                # it goes on inside the cuffs
                layer.faces = self.faces[self.shown]

    def button(self):
        """Closes an open jacket at the lower end of its opening: clean edges, a button, and the line where it overlaps. Portraits end above it."""
        if not hasattr(self, "lapels"):
            return
        (z, w), color = self.lapels, rgb(self.sleeves[-1][2])
        heights, across = np.linspace(z[0] - .06, z[0] + .13, 20), np.linspace(0, 1, 7)
        for s in (1, -1):
            xz = np.array([(s * (np.interp(h, z, w) - .004 + .052 * k), h) for h in heights for k in across])
            p, u = self.on_chest(xz, 0)
            for _ in range(3):
                q = p.reshape(20, 7, 3)
                q = np.pad(q, ((1, 1), (0, 0), (0, 0)), "edge")
                p = ((q[:-2] + q[1:-1] + q[2:]) / 3).reshape(-1, 3)
            lift = np.interp(across, (0, .2, .8, 1), (.0045, .0062, .0045, -.003)) - .010 * np.clip(1 - np.arange(20) / 3, 0, 1)[:, None]
            self.add("edge", p + u * lift.reshape(-1, 1), grid(p.reshape(20, 7, 3)), color, self.sleeves[-1][0].material, subdivide=1)
        self.line([(.004, z[0] + .004), (.004, z[0] - .10), (.004, max(self.low + .012, z[0] - .24))], .0034, color * .28, off=.0082, name="overlap", thick=.0016)
        p, u = self.on_chest([(-.006, z[0] - .016)], .0072)
        q, f = ball((0, 0, 0), (.0085, .0085, .0035), 8, 20)
        self.add("button", q @ between(np.array((0, 0, 1.0)), u[0]).T + p[0], f, color * .45, ("badge", PLAIN, {}))

    def on_chest(self, xz, off=0.0):
        """Places on whatever is worn, by their coordinates on the front of the neutral body."""
        spot = self.n.front(xz)
        base = self.chest if self.chest is not None else self.body.rest
        over = self.over if self.chest is not None else self.normal
        up = unit(self.n.at(over, spot))
        return self.n.at(base, spot) + up * off, up

    def around(self, across, low, count=72, off=0.0):
        """A way over the shoulder, from the height `low` in front to the same height behind; `across` is its x below and on the shoulder in front, on the shoulder and below behind."""
        n, third = self.n, count // 3
        a = np.linspace(0, np.pi, count - 2 * third)
        x = np.interp(np.arange(count), (0, third, count - third - 1, count - 1), across)
        z = np.concatenate((np.linspace(low, 1.36, third, endpoint=False), 1.36 + np.sin(a) * .6, np.linspace(1.36, low, third + 1)[1:]))
        far = np.stack((x, np.concatenate((np.full(third, -.6), -np.cos(a) * .6, np.full(third, .6))), z), axis=1)
        aim = np.stack((x, np.concatenate((np.zeros(third), np.full(len(a), -.02), np.zeros(third))), np.minimum(z, 1.36)), axis=1)
        k, w, _ = hit(n.points, n.trunk, far, unit(aim - far))
        base, over = (self.chest, self.over) if self.chest is not None else (self.body.rest, self.normal)
        up, on = unit(n.at(over, (k, w), n.trunk)), n.at(base, (k, w), n.trunk)
        step = np.linalg.norm(np.diff(on, axis=0), axis=1)
        if step.max() > .05:                   # through the hole where the neck is, for example
            raise ValueError(f"the way over the shoulder is broken at x {x[step.argmax()]:.3f}, z {z[step.argmax()]:.2f}")
        return on + up * off, up

    def ribbon(self, path, up, width, color, name="ribbon", thick=0.0025, count=40, ends=None, index=CLOTH, only=None, gloss=0.0):
        """A band that lies on something: `up` are the directions away from it."""
        p, u = resample(path, count), unit(resample(up, count) if len(up) > 2 else np.repeat(up[:1], count, axis=0))
        d = unit(np.gradient(p, axis=0))
        side = unit(np.cross(d, u))
        w = np.broadcast_to(width if np.ndim(width) == 0 else np.interp(np.linspace(0, 1, count), np.linspace(0, 1, len(width)), width), (count,))[:, None] / 2
        rows = np.stack((p - side * w - u * thick, p - side * w * .94 + u * thick, p + u * thick * 1.3, p + side * w * .94 + u * thick, p + side * w - u * thick), axis=1)
        return self.add(name, rows.reshape(-1, 3), grid(rows), rgb(color), (f"band{gloss}", index, dict(gloss=gloss)), only=only, flat=False)

    def band(self, name, ways, color, thick=.0035, closed=False):
        """A belt with its whole width on the clothes: `ways` are lines beside each other (places, directions outwards). It is taut: it bridges hollows."""
        p, u = (np.stack([w[k] for w in ways], axis=1) for k in (0, 1))
        q = p.copy()
        for _ in range(60):
            m = np.concatenate((q[-1:], q, q[:1])) if closed else np.concatenate((q[:1], q, q[-1:]))
            q = (m[:-2] + 2 * q + m[2:]) / 4
            q = q + u * np.maximum(((p - q) * u).sum(axis=2, keepdims=True), 0)
        rows = np.concatenate((q[:, :1] - u[:, :1] * .004, q + u * thick * np.array((.8, 1.15, 1.25, 1.15, .8))[:, None], q[:, -1:] - u[:, -1:] * .004), axis=1)
        faces = grid(rows.transpose(1, 0, 2), True)[:, ::-1] if closed else grid(rows)
        if closed:
            rows = rows.transpose(1, 0, 2)
        return self.add(name, rows.reshape(-1, 3), faces, rgb(color), ("band0.0", CLOTH, dict(gloss=0.0)))

    def strap(self, across=(.078, .116, .116, .066), width=0.040, color="#24282c", belt=1.035):
        """A harness: a strap over each shoulder, and a belt round the waist that they are sewn to."""
        beside = (-.5, -.25, 0, .25, .5)
        for s in (1, -1):
            self.band(f"strap{s}", [self.around([s * x + k * width for x in across], belt) for k in beside], color)
        n, a = self.n, np.linspace(0, 2 * np.pi, 96, endpoint=False)
        out = np.stack((np.sin(a), -np.cos(a), 0 * a), axis=1)
        base, over = (self.chest, self.over) if self.chest is not None else (self.body.rest, self.normal)
        ways = []
        for k in beside:
            t, w, _ = hit(n.points, n.trunk, out * .3 + (0, 0, belt + k * width), -out)
            ways.append((n.at(base, (t, w), n.trunk), unit(n.at(over, (t, w), n.trunk))))
        self.band("belt", ways, color, .0045, closed=True)

    def line(self, xz, width, color, off=0.003, **how):
        p, u = self.on_chest(resample(np.c_[np.array(xz, float), np.zeros(len(xz))], 14)[:, :2], off)
        return self.ribbon(p, u, width, color, **how)

    def zip(self, top=1.425, bottom=0.95, color="#c8ccd0", width=0.010, x=0.0):
        self.line([(x, top), (x, (top + bottom) / 2), (x, bottom)], width * 2.4, "#1d2024", off=.002, name="flap")
        self.line([(x, top), (x, (top + bottom) / 2), (x, bottom)], width * .55, color, off=.0055, name="zip", index=METAL, gloss=.4)

    def patch(self, x=0.09, z=1.33, size=(0.021, 0.021), color="#8fd6e8", inner=None, shape="round", off=0.003, angle=0.0):
        """A badge that is sewn on: round or square, flat, with a lamp in the middle when it has an inside."""
        p, u = self.on_chest([(x, z), (x + .018, z), (x - .018, z), (x, z + .018), (x, z - .018)], 0)
        up, mid = unit(u.mean(axis=0)), p.mean(axis=0)
        mid = mid + up * (max(0, ((p - mid) @ up).max()) + off)
        side = unit(np.cross(np.array((0, 0, 1.0)), up))
        top = np.cross(up, side)
        a = np.linspace(0, 2 * np.pi, 48, endpoint=False)
        f = lambda v: np.sign(v) * np.abs(v) ** (1.0 if shape == "round" else 0.25)
        t = np.radians(angle)
        disc = [(1.0, color, 0.0)] + ([(0.74, inner, .0012), (0.20, color, .0024)] if inner else [])
        for scale, c, o in disc:
            q = np.array([mid + up * o + (side * (f(np.cos(v)) * np.cos(t) - f(np.sin(v)) * np.sin(t)) + top * (f(np.cos(v)) * np.sin(t) + f(np.sin(v)) * np.cos(t))) * size[0] * scale for v in a] + [mid + up * o])
            i = np.arange(48)
            self.add("patch", q, np.stack((i, np.roll(i, -1), np.full(48, 48), np.full(48, 48)), axis=1), rgb(c), ("badge", PLAIN, {}), flat=True)

    def ring(self, heights, offs, color, name="collar", gap=0.0, lean=0.0, columns=72, points=None, mat=None, bones=None, bulge=None, back=0.0):
        """
        Something round the neck: rows of points at `heights` along the neck (0 at its root, 1 under the chin) and `offs`
        metres outside of the skin. `gap` degrees stay open in front; `points` pulls the corners of a collar down.
        """
        b = self.body
        fine_ = hasattr(self, "coat")                            # what has to go under a jacket is finely woven, or it comes out at the edge in teeth
        columns *= 2 if fine_ else 1
        low, high = b.head[b.index["neck01"]], b.head[b.index["head"]]
        axis = unit(high - low)
        a = np.radians(np.linspace(gap / 2, 360 - gap / 2, columns) if gap else np.linspace(0, 360, columns, endpoint=False))
        flat = np.stack((np.sin(a), -np.cos(a), np.zeros(columns)), axis=1)              # 0 in front
        keep = (self.n.of_neck + self.n.of_head) > 0.05
        tri = self.tri[keep[self.tri].all(axis=1)]
        rows = []
        for h, off in zip(heights, offs):
            mid = low + axis * h * np.linalg.norm(high - low) + (0, 0, 0)
            out = unit(flat - axis * (flat @ axis)[:, None])
            _, _, way = hit(b.rest, tri, mid + out * 0.4, -out)
            r = np.where(way < 0.399, 0.4 - way, 0.055)
            r = np.minimum(np.convolve(np.r_[r[-3:], r, r[:3]], np.ones(7) / 7, "valid"), 0.085)
            extra = np.zeros(columns) if bulge is None else bulge(np.degrees(a), h)
            lift = np.interp(np.abs(np.degrees(a) - 180), [0, 60, 180], [back, back * .5, 0])
            rows.append(mid + out * (r + off + extra)[:, None] + axis * lift[:, None])
        rows = np.stack(rows)
        if points:
            fall = np.exp(-(np.minimum(np.degrees(a), 360 - np.degrees(a)) - gap / 2) / points[1])
            grow_ = np.linspace(0, 1, len(rows))[:, None]
            rows[..., 2] -= fall[None] * points[0] * np.where(grow_ > .5, (grow_ - .5) * 2, 0)
        if fine_:
            rows = PchipInterpolator(np.arange(len(rows)), rows, axis=0)(np.linspace(0, len(rows) - 1, len(rows) * 5 - 4))
        p = rows.reshape(-1, 3)
        self.open = rows[:, [0, -1]] if gap else None            # the two edges in front, from the inside over the fold to the points
        return self.add(name, p, grid(rows, closed=not gap), rgb(color), mat or ("collar", CLOTH, dict(bump=.2, bump_scale=60.0)), bones=bones or self.weights(p), subdivide=1)

    def collar(self, kind="stand", color="#4a5863", gap=26.0, high=0.42, over=False, **how):
        if kind == "stand":
            self.ring((-.42, -.1, high * .6, high, high * 1.02, high * .6), (.030, .012, .010, .012, .007, .003), color, gap=gap, **how)
        elif kind == "fold":
            off = np.array((.012, .007, .007, .011, .017, .024, .036)) + (np.array((0, 0, .003, .005, .010, .012, .012)) if over else 0)       # the jacket's own collar lies on the jacket
            self.ring((-.30, .05, high, high + .05, high - .02, .0, -.28), off, color, gap=gap, points=(.020, 22.0), **how)
        elif kind == "turtle":
            wave = lambda a, h: 0.0009 * np.sin(np.radians(a) * 60)
            self.ring((-.45, -.05, .25, .52, .62, .58, .40, .15, .02, .0), (.026, .010, .008, .009, .013, .018, .019, .018, .013, .006), color, bulge=wave, columns=240, **how)
        elif kind == "scarf":
            rng = np.random.default_rng(5)
            wave = lambda a, h: 0.006 * np.sin(np.radians(a) * 3 + h * 9) + 0.004 * np.sin(np.radians(a) * 7 + h * 17)
            self.ring((-.75, -.55, -.2, .0, .06, -.02, .18, .40, .46, .36), (.050, .040, .034, .030, .022, .030, .030, .022, .012, .006), color, bulge=wave, back=.012, **how)
        elif kind == "shirt":
            self.ring((-.30, .05, .34, .38, .31, .06, -.10), (.008, .005, .005, .008, .011, .014, .019), color, gap=gap, points=(.030, 13.0), **how)
        if hasattr(self, "coat") and not over:
            self.tuck(self.layers[-1])

    def lapel(self, color="#30373f", width=0.060, notch=True):
        """The turned edges of a jacket that is open in front."""
        z, w = self.lapels
        for s in (1, -1):
            rows = []
            hs = np.linspace(z[0] - 0.01, z[-1] + 0.004, 22)
            for h in hs:
                t = (h - z[0]) / (z[-1] - z[0])
                wide = width * np.interp(t, [0, .15, .62, .74, .76, 1], [.12, .55, 1.0, 1.0, .62 if notch else .95, .75])
                inner = np.interp(h, z, w) - 0.006
                rows.append([(s * (inner + wide * k), h + wide * k * .22 * t) for k in (0, .25, .5, .75, 1.0)])
            xz = np.array(rows)
            p, u = self.on_chest(xz.reshape(-1, 2), 0.0)
            soft = lambda v: np.stack([np.convolve(np.pad(v.reshape(len(rows), 5, 3)[:, a, b], 3, "edge"), np.ones(7) / 7, "valid") for a in range(5) for b in range(3)], axis=1).reshape(-1, 3)
            p, u = soft(p), unit(soft(u))
            lift = np.tile((.006, .013, .012, .010, .005), len(rows))
            self.add(f"lapel{s}", p + u * lift[:, None], grid(p.reshape(len(rows), 5, 3)), rgb(color), ("lapel", CLOTH, {}))

    def boards(self, color="#2c3542", band="#f4b63c", width=0.046):
        """Boards on the shoulders."""
        n = self.n
        for s in (1, -1):
            way = np.linspace(.078, .152, 9) * s
            k, w, _ = hit(n.points, n.trunk, np.stack((way, np.full(9, -.028), np.full(9, 1.9)), axis=1), np.repeat([[0, 0, -1.0]], 9, axis=0))
            up = unit(n.at(self.over, (k, w), n.trunk) + (0, 0, 1.0))
            p = n.at(self.chest, (k, w), n.trunk) + up * .006
            self.ribbon(p, up, width, color, name=f"board{s}", thick=.004, count=20)
            for t in (.25, .5):
                q = p[0] + (p[-1] - p[0]) * t
                b, f = ball((0, 0, 0), (.0065, .0065, .004), 8, 16)
                self.add("star", b @ between(np.array((0, 0, 1.0)), up[4]).T + p[int(t * 8)] + up[4] * .006, f, rgb(band), ("badge", CLOTH, {}))

    def tie(self, color="#7c2f2a", top=1.415, bottom=1.12, width=0.056):
        """Its knot closes the collar that was put on before; from there it hangs down over the shirt."""
        fold = self.open[self.open[:, 0, 2].argmax()].mean(axis=0)
        c = fold + (0, -.0015, -.0215)
        z = np.linspace(top, bottom, 9)
        p, u = self.on_chest([(0, h) for h in z])
        off = np.interp(np.interp(z, *self.lapels), (.012, .030), (-.002, .009)) if hasattr(self, "lapels") else np.full(9, .009)      # it goes under the jacket where that closes
        p = np.concatenate(([c + (0, .001, -.010)], p + u * off[:, None]))
        self.ribbon(p, np.concatenate(([(0, -1.0, 0)], u)), (width * .46, width * .60, width * .8, width), color, name="tie", thick=.0016)
        knot, faces = ball((0, 0, 0), (.0190, .0085, .0195), 14, 24, (.55, .7))
        knot[:, 0] *= np.interp(knot[:, 2], [-.0195, .0195], [.62, 1.0])
        self.add("knot", knot + c, faces, rgb(color) * 1.05, ("lapel", CLOTH, {}))

    def spill(self, spots, color="#b4501f", beans="#f0a63c"):
        """Stew on what is worn: `spots` are (x, z, size) on the front of the neutral body. Each is a layer of its own, `spill 0` and so on, so that a film can let them come one after the other."""
        rng = np.random.default_rng(7)
        out, a = np.array((0, .35, .7, .9, 1.0)), np.linspace(0, 2 * np.pi, 41)[:-1]
        for k, (x, z, r) in enumerate(spots):
            edge = r * (1 + sum(rng.uniform(.04, .13) * np.sin(n * a + rng.uniform(0, 6)) for n in (2, 3, 5, 7)))
            edge = edge * (1 + 1.1 * rng.uniform(.3, 1) * np.clip(-np.sin(a + rng.uniform(-.25, .25)), 0, 1) ** 14)          # it runs down a little
            ring = out[:, None] * edge
            p, u = self.on_chest(np.stack((x + ring * np.cos(a), z + ring * np.sin(a)), axis=-1).reshape(-1, 2))
            p = p + u * np.repeat(.0012 + .0050 * (1 - out ** 4), len(a))[:, None] * min(1, r / .02)
            self.add(f"spill {k}", p, grid(p.reshape(len(out), len(a), 3), True), rgb(color), ("spill", CLOTH, dict(gloss=.35)))
            for n in range(int(r / .009)):
                b, w = rng.uniform(0, 2 * np.pi), rng.uniform(.15, .62) * r
                c, u = self.on_chest([(x + w * np.cos(b), z + w * np.sin(b))], .006)
                q, f = ball((0, 0, 0), (.0070, .0044, .0042), 10, 14)
                self.add(f"spill {k}", q @ rotation(z=rng.uniform(0, 180)).T @ between(np.array((0, 0, 1.0)), u[0]).T + c[0], f, rgb(beans), ("spill", CLOTH, dict(gloss=.35)))

    # .. on the head ..

    def shell(self, name, color, off, where, mat=None, times=8, wrinkle=0.0, seed=3, subdivide=1, bump=0.0, shape=None):
        """The skin of the head once more, larger: a knitted cap, a scarf round the hair, a hood."""
        b = self.body
        s = smooth(b.rest, self.faces, times, keep=(self.n.of_head + self.n.of_neck) < 0.3)
        s = s + self.normal * (off + folds(b.rest, wrinkle, seed, (40, 40, 40)))[:, None]
        if shape is not None:
            s = s + shape(s - self.center)
        faces = self.faces[where[self.faces].min(axis=1)]
        color = np.repeat(rgb(color)[None], len(s), axis=0) if isinstance(color, str) else color
        self.layers.append(Layer(name, s, faces, color, mat or (f"shell{bump}", CLOTH, dict(bump=bump, bump_scale=120.0)), b.bone, b.share, subdivide))
        return s

    def crown(self, name, edge, heights, offs, color, mat=("collar", CLOTH, dict(bump=.2, bump_scale=60.0)), columns=96, ribs=0):
        """Rows round the head: `edge` is the height on the neutral head by the angle (0 in front, 180 behind)."""
        b = self.body
        scale = (b.rest[:len(self.normal), 2].max() - self.mid[2]) / (neutral().points[:, 2].max() - 1.635)
        a = np.linspace(0, 360, columns, endpoint=False)
        z = np.interp(np.minimum(a, 360 - a), [0, 60, 100, 180], edge)
        out = np.stack((np.sin(np.radians(a)), -np.cos(np.radians(a)), np.zeros(columns)), axis=1)
        tri = self.tri[(self.n.of_head[self.tri].min(axis=1) > .4) & ~marks()["ear"][self.tri].any(axis=1)]
        rows = []
        for h, off in zip(heights, offs):
            mid = np.stack((np.zeros(columns), np.full(columns, self.center[1]), self.mid[2] + (z - 1.635 + h) * scale), axis=1)
            _, _, way = hit(b.rest, tri, mid + out * 0.4, -out)
            r = np.where(way < 0.399, 0.4 - way, np.nan)
            r = np.where(np.isnan(r), np.nanmedian(r), r)
            r = np.convolve(np.r_[r[-4:], r, r[:4]], np.ones(9) / 9, "valid")
            rows.append(mid + out * (r + off + (ribs * np.sin(np.radians(a) * 48) if ribs else 0))[:, None])
        rows = np.stack(rows)
        return self.add(name, rows.reshape(-1, 3), grid(rows, True), rgb(color), mat, only="head", subdivide=1)

    def knit(self, color="#2f3a46", band="#26303a", line=1.688):
        """A woollen cap: ribs all round and a turned edge."""
        n = self.n
        p, a = n.points, np.degrees(np.arctan2(n.points[:, 0], -(n.points[:, 1] + 0.035)))
        edge = np.interp(np.abs(a), [0, 60, 100, 180], [line, line - .012, line - .040, line - .078])
        rib = 1 + 0.10 * np.sin(np.radians(a) * 46)
        full = lambda u: unit(u) * 0.006 * ease(u[:, 2], 0.05, 0.12)[:, None] + np.outer(ease(u[:, 2], .06, .12) * .010, (0, .4, 1))
        self.shell("knit", rgb(color)[None] * rib[:, None], .010, (p[:, 2] > edge) & (n.of_head > .5), shape=full, subdivide=2, bump=.5)
        self.crown("band", (line - .006, line - .018, line - .046, line - .084), (-.002, .000, .012, .024, .034, .036, .030), (.004, .015, .018, .018, .015, .010, .006), band, columns=288, ribs=.0012)
        self.crown("lining", (line - .006, line - .018, line - .046, line - .084), (.008, .010), (-.030, .012), rgb(band) * .6)          # the ears hold it away from the head

    def scarf(self, color="#c8502f"):
        """A cloth tied round the hair, with a knot above the forehead."""
        n = self.n
        p = n.points
        a = np.abs(np.degrees(np.arctan2(p[:, 0], -(p[:, 1] + 0.035))))
        line = (1.690, 1.678, 1.640, 1.570)
        edge = np.interp(a, [0, 60, 100, 180], line)
        full = lambda u: unit(u) * 0.020 * ease(u[:, 2], -0.02, 0.09)[:, None] + np.outer(ease(u[:, 1], .0, .10) * .016, (0, 1, .1))
        self.shell("headscarf", color, .010, (p[:, 2] > edge - .001) & (n.of_head > .5) & ~marks()["ear"], shape=full, wrinkle=.0024, subdivide=2, bump=.3)
        self.crown("roll", line, (-.006, -.004, .003, .012, .018, .016), (.002, .012, .018, .018, .012, .004), color)
        top = self.center + np.array((0, -0.112, 0.046))
        parts = [ball(top, (.017, .013, .014), 12, 18, (.8, .9))]
        for s in (1, -1):
            loop, faces = ball((0, 0, 0), (.030, .008, .015), 12, 18, (.9, .7))
            loop[:, 2] *= 0.35 + 0.65 * ease(loop[:, 0] * s, -.03, .02)
            parts.append((loop @ rotation(y=-s * 32, z=s * 12).T + top + (s * .032, .004, .014), faces))
        q, f = join(*parts)
        self.add("knot", q, f, rgb(color) * 1.04, ("collar", CLOTH, dict(bump=.2, bump_scale=60.0)), only="head", subdivide=1)

    def glasses(self, color="#22262b", size=(0.0222, 0.0168), bar=0.0010, square=0.72, tilt=0.0, lens=0.05, up=0.0, metal=True, out=0.0):
        """Two rings before the eyes, a bridge, and two arms to the ears. Large ones have to stand a little further `out`, before the nose."""
        parts, front = [], self.eye["l"][1] - 0.026 - out
        a = np.linspace(0, 2 * np.pi, 40)
        f = lambda v: np.sign(v) * np.abs(v) ** square
        z0 = self.mid[2] - 0.003 + up
        for s in (1, -1):
            x0 = s * (abs(self.eye["l"][0]) + .001)
            ring = np.stack((x0 + f(np.cos(a)) * size[0], front + np.abs(x0 + f(np.cos(a)) * size[0]) ** 2 * 5.5, z0 + f(np.sin(a)) * size[1]), axis=1)
            parts.append(tube(ring, bar, 8, 80))
            edge = np.array((x0 + s * size[0], front + abs(x0 + s * size[0]) ** 2 * 5.5, z0 + .006))
            ear = np.array((s * 0.074, self.center[1] - .008, self.mid[2] - .002 + up * .6))
            parts.append(tube([edge, edge + (s * .003, .012, 0), ear, ear + (0, .018, -.012)], bar * 1.1, 8, 40))
            if lens:
                q, g = ball((0, 0, 0), (size[0] * .97, .0004, size[1] * .97), 14, 40, (1, square))
                q = np.stack((x0 + q[:, 0], front + (x0 + q[:, 0]) ** 2 * 5.5 + q[:, 1], z0 + q[:, 2]), axis=1)
                self.add(f"lens{s}", q, g, (.75, .85, .9), ("lens", PLAIN, dict(alpha=lens, gloss=.9, rough=.05)), only="head")
        x1 = abs(self.eye["l"][0]) - size[0]
        parts.append(tube([(-x1, front, z0 + .004), (0, front - .002, z0 + .008), (x1, front, z0 + .004)], bar, 8, 20))
        q, g = join(*parts)
        self.add("glasses", q, g, rgb(color), ("frame", METAL, dict(gloss=.5 if metal else .15)), only="head")

    def goggles(self, color="#d8a23a", band="#23262b", up=0.052):
        """Pushed up on the forehead."""
        c = self.mid + (0, -.022, up)
        a = np.linspace(0, 2 * np.pi, 48, endpoint=False)
        rows = []
        for k, (w, h, y) in enumerate(((.062, .021, .012), (.066, .025, .002), (.062, .021, -.010), (.056, .016, -.011))):
            f = lambda v, e: np.sign(v) * np.abs(v) ** e
            x = f(np.cos(a), .6) * w
            rows.append(np.stack((x, c[1] + y + x ** 2 * 7.0, c[2] + f(np.sin(a), .7) * h), axis=1))
        rows = np.stack(rows)
        self.add("goggles", rows.reshape(-1, 3), grid(rows, True), rgb(band), ("frame", METAL, dict(gloss=.2)), only="head")
        p = np.concatenate((rows[-1], [rows[-1].mean(axis=0) - (0, .004, 0)]))
        i = np.arange(48)
        self.add("glass", p, np.stack((np.roll(i, -1), i, np.full(48, 48), np.full(48, 48)), axis=1), rgb(color), ("glass", METAL, dict(gloss=.8, rough=.1)), only="head")
        way = [(np.sin(t) * .088, self.center[1] - np.cos(t) * .104, c[2] - .004 - .012 * (1 - np.cos(t))) for t in np.radians(np.linspace(40, 320, 24))]
        out = unit(np.array(way) - (0, self.center[1], c[2]))
        self.ribbon(np.array(way), out, .020, band, name="band", only="head", thick=.002)

    def headset(self, color="#2a2e34", accent="#8fd6e8", mic=True, neck=False, side=1):
        """Two cups, a band over the head, and a microphone on a bar. With `neck` it hangs round the neck."""
        c = np.array((0, self.center[1] - .006, self.mid[2] - .012))
        parts, marks_ = [], []
        for s in (1, -1):
            q, f = ball((0, 0, 0), (.015, .029, .036), 16, 24, (.6, .9))
            parts.append((q + c + (s * .086, 0, 0), f))
            q, f = ball((0, 0, 0), (.004, .017, .021), 12, 20, (.6, .9))
            marks_.append((q + c + (s * .101, 0, 0), f))
        a = np.radians(np.linspace(-88, 88, 25))
        arch = np.stack((np.sin(a) * .094, np.full(25, c[1] + .004), c[2] + .012 + np.cos(a) * .110), axis=1)
        parts.append(tube(arch, .0052, 10, 50))
        if mic:
            m = np.array((side * .018, self.mid[1] - .050, self.mid[2] - .072))
            parts.append(tube([c + (side * .098, -.012, -.010), c + (side * .094, -.055, -.040), m + (side * .022, .006, -.002), m], .0022, 8, 40))
            q, f = ball(m, (.010, .008, .008), 12, 16)
            parts.append((q, f))
        q, f = join(*parts)
        r, g = join(*marks_)
        if neck:
            turn = rotation(x=-74)
            to = self.body.head[self.body.index["neck01"]] + (0, -.050, -.004)
            q, r = ((v - c) @ turn.T * (.92, 1.0, 1.0) + to for v in (q, r))
        only = "spine01" if neck else "head"
        parts = [self.add("headset", q, f, rgb(color), ("frame", METAL, dict(gloss=.25)), only=only), self.add("cups", r, g, rgb(accent), ("frame", METAL, dict(gloss=.25)), only=only)]
        if not neck:
            for p in parts:                                    # the shadow of a cup would lie on the shoulder all by itself, like a hole
                p.shadow = False

    def cap(self, color="#f1f0ea", band="#22262c", peak="#15171a", badge="#f08a4b", tilt=-6.0, soft=False):
        """A captain's cap, or with `soft` that of a fisherman."""
        c = self.center + np.array((0, -.004, .044))
        a = np.linspace(0, 2 * np.pi, 56, endpoint=False)
        ring = lambda rx, ry, z, y=0.0: np.stack((np.sin(a) * rx, -np.cos(a) * ry + y, np.full(56, z)), axis=1)
        crown = [ring(.083, .102, -.004), ring(.086, .106, .030), ring(.112, .128, .056, -.004), ring(.110, .126, .064, -.004), ring(.060, .070, .074, .006), ring(.004, .004, .072, .006)]
        if soft:
            crown = [ring(.083, .102, -.004), ring(.088, .108, .026), ring(.098, .116, .042, .002), ring(.088, .100, .060, .006), ring(.045, .050, .068, .008), ring(.004, .004, .068, .008)]
        crown = np.stack(crown)
        r = rotation(x=tilt)
        only = dict(only="head")
        self.add("cap", crown.reshape(-1, 3) @ r.T + c, grid(crown, True), rgb(color), ("collar", CLOTH, dict(bump=.2, bump_scale=60.0)), subdivide=1, **only)
        b = np.stack((ring(.085, .1045, -.006), ring(.0885, .1085, .026)))
        self.add("capband", b.reshape(-1, 3) @ r.T + c, grid(b, True), rgb(band), ("lapel", CLOTH, {}), **only)
        t = np.radians(np.linspace(-62, 62, 32))
        rows = []
        for k, (out, down) in enumerate(((.0, .0), (.022, -.005), (.042, -.016), (.048, -.024))):
            wide = np.cos(t / np.radians(62) * np.pi / 2) ** .6
            rows.append(np.stack((np.sin(t) * (.086 + out * .35), -np.cos(t) * .106 - out * wide, -.002 + down * wide), axis=1))
        rows = np.stack(rows)
        self.add("peak", rows.reshape(-1, 3) @ r.T + c, grid(rows), rgb(peak), ("frame", METAL, dict(gloss=.45, rough=.25)), **only)
        if badge:
            q, f = ball((0, -.110, .034), (.012, .004, .013), 10, 20, (.7, .7))
            self.add("capbadge", q @ r.T + c, f, rgb(badge), ("badge", CLOTH, {}), **only)

    def helmet(self, color="#e9ecee", stripe=None, visor="#141a22", visor_down=True, mask=True, mark=None):
        """A pilot's helmet. With the visor down and the mask on nobody can see who it is."""
        c = self.center + np.array((0, -.004, -.006))
        v, u = np.radians(np.linspace(-62, 90, 56)), np.radians(np.linspace(0, 360, 96, endpoint=False))      # u 0 in front
        V, U = np.meshgrid(v, u, indexing="ij")
        shell = np.stack((np.cos(V) * np.sin(U) * .119, -np.cos(V) * np.cos(U) * .146 + .006, np.sin(V) * .139), axis=-1)
        shell[..., 0] *= 1 + .07 * np.exp(-((V + .25) / .35) ** 2) * np.abs(np.sin(U)) ** 6
        turn, height = np.degrees(np.where(U > np.pi, U - 2 * np.pi, U)), np.degrees(V)
        face = (np.abs(turn) < 62 - np.clip(-height - 5, 0, 60) * .35) & (height < 27)
        i = grid(shell, True)
        flat = ~face.reshape(-1)[i].any(axis=1)
        tone = np.repeat(rgb(color)[None], shell.size // 3, axis=0)
        if stripe:
            tone[(np.abs(shell[..., 0]) < .013).reshape(-1) & (shell[..., 2] > .02).reshape(-1)] = rgb(stripe)
        only = dict(only="head")
        self.add("helmet", shell.reshape(-1, 3) + c, i[flat], tone, ("helmet", METAL, dict(gloss=.35, rough=.25)), subdivide=1, **only)
        # The edge of the opening
        edge = [(62, 27), (40, 28), (0, 28.5), (-40, 28), (-62, 27), (-62, 5), (-57, -20), (-48, -45), (-44, -60)]
        full = [(-a, h) for a, h in reversed(edge[4:])] + edge[1:]
        place = lambda a, h, k=1.0: np.array((np.cos(np.radians(h)) * np.sin(np.radians(a)) * .119 * k, -np.cos(np.radians(h)) * np.cos(np.radians(a)) * .146 * k + .006, np.sin(np.radians(h)) * .139 * k)) + c
        self.add("rim", *tube([place(a, h, 1.005) for a, h in full], .0045, 8, 120), rgb("#1c1f24"), ("frame", METAL, dict(gloss=.2)), **only)
        v, u = np.radians(np.linspace(-13, 34, 30) if visor_down else np.linspace(22, 66, 30)), np.radians(np.linspace(-68, 68, 60))
        V, U = np.meshgrid(v, u, indexing="ij")
        k = 1.055 + .02 * np.cos(U)
        glass = np.stack((np.cos(V) * np.sin(U) * .119 * k, -np.cos(V) * np.cos(U) * .146 * k + .006, np.sin(V) * .139 * k), axis=-1)
        cut = np.exp(-(U / .28) ** 2) * ease(-V, .02, .24) * .016
        glass[..., 2] += cut
        self.add("visor", glass.reshape(-1, 3) + c, grid(glass)[:, ::-1], rgb(visor), ("visor", METAL, dict(gloss=1.0, rough=.06)), **only)
        if mask:
            m = self.mid + np.array((0, -.022, -.066))
            q, f = ball((0, 0, 0), (.040, .040, .046), 28, 40, (.8, .85))
            q[:, 0] *= np.interp(q[:, 2], [-.046, 0, .046], [.80, 1.0, .62])
            q[:, 1] -= np.interp(q[:, 2], [-.046, .046], [-.004, .008])
            self.add("mask", q + m, f, rgb("#2b3036"), ("mask", METAL, dict(gloss=.12, rough=.5)), **only)
            q, f = ball((0, -.040, -.012), (.015, .011, .015), 14, 24, (.6, .9))
            self.add("valve", q + m, f, rgb("#4a525a"), ("mask", METAL, dict(gloss=.12, rough=.5)), **only)
            chest = self.on_chest([(0.055, 1.30)], .02)[0][0]
            hose = tube([m + (.010, -.030, -.034), m + (.024, -.046, -.080), chest + (-.004, -.05, .07), chest], .0125, 14, 90)
            ripple = np.repeat(1 + .10 * np.sin(np.arange(90) * 1.5), 14)
            p = hose[0].copy()
            mids = p[:-2].reshape(90, 14, 3).mean(axis=1).repeat(14, axis=0)
            p[:-2] = mids + (p[:-2] - mids) * ripple[:, None]
            self.add("hose", p, hose[1], rgb("#22262b"), ("mask", METAL, dict(gloss=.12, rough=.5)), **only)
            for s in (1, -1):
                self.add("hook", *tube([m + (s * .036, .004, .006), m + (s * .058, .030, .010), place(s * 60, -14, 1.02)], .004, 8, 24), rgb("#8a9299"), ("frame", METAL, dict(gloss=.4)), **only)
        if mark:
            q, f = ball((0, 0, 0), (.019, .003, .019), 10, 32)
            spot = place(0, 58, 1.0)
            self.add("mark", (q @ rotation(x=-52).T) + spot, f, rgb(mark), ("badge", CLOTH, {}), **only)

    def bun(self, color="#2a1f1c", at=(0, 0.118, -0.012), size=0.036, count=2600, radius=0.0005):
        """Hair wound into a knot at the back of the head."""
        r = self.rng
        a, t = r.random(count) * 6.28, r.normal(0, .55, count)
        steps = np.linspace(0, 2.6, 14)
        ang = a[:, None] + steps[None]
        tilt = t[:, None] + .25 * np.sin(ang * 2)
        rad = size * r.uniform(.72, 1.0, count)[:, None]
        p = np.stack((np.cos(ang) * np.cos(tilt) * rad, np.sin(tilt) * rad * .8, np.sin(ang) * np.cos(tilt) * rad), axis=-1) + self.center + np.array(at)
        if radius > .001:                       # few thick hairs, seen from afar: something has to be under them
            q, f = ball((0, 0, 0), (size * .96, size * .80, size * .96), 18, 28)
            self.add("knot of hair", q + self.center + np.array(at), f, rgb(color) * .82, ("lapel", CLOTH, {}), only="head")
        self.hairs.append(dict(path=p, radius=radius, color=self.shades(rgb(color), count, .14), name="bun", follow="head"))

    def braid(self, color="#141216", start=(0.055, 0.070, -0.075), end=(0.075, -0.115, -0.330), size=0.017, count=900, radius=0.0005, band="#f4b63c"):
        """A plait that comes over the shoulder: three locks round each other."""
        way = np.array([start, (start[0] + .038, start[1] - .035, start[2] - .085), (end[0] + .012, end[1] + .055, end[2] + .150), (end[0], end[1], end[2] + .07), end]) + self.center
        line = resample(way, 60)
        d = unit(np.gradient(line, axis=0))
        side = unit(np.cross(d, (0, 1.0, 0.1)))
        out = np.cross(side, d)
        r, t = self.rng, np.linspace(0, 1, 60)
        for k in range(3):
            ph = t * 2 * np.pi * 6.5 + k * 2 * np.pi / 3
            mid = line + side * (np.cos(ph) * size * .62)[:, None] + out * (np.sin(2 * ph) * size * .34)[:, None]
            a, rad = r.random(count) * 6.28, np.sqrt(r.random(count)) * size * .60
            fade = np.interp(t, [0, .1, .85, 1], [1.05, 1, .8, .45])[None, :, None]
            p = mid[None] + (np.cos(a)[:, None, None] * side[None] + np.sin(a)[:, None, None] * out[None]) * rad[:, None, None] * fade
            self.hairs.append(dict(path=p[:, ::2], radius=radius, color=self.shades(rgb(color), count, .16), name=f"braid{k}", follow="head"))
        q, f = ball(line[-7], (size * .62, size * .62, .006), 10, 20)
        self.add("tie", q, f, rgb(band), ("badge", CLOTH, {}), bones=None)

    def float(self, color="#ff7a2a", band="#22272b"):
        """An inflated collar for the water: down both sides of the chest and round the neck behind."""
        half = [(.088, 1.105), (.090, 1.180), (.088, 1.260), (.090, 1.335), (.098, 1.395)]
        p, u = self.on_chest(half, .026)
        neck = self.body.head[self.body.index["neck01"]]
        side = neck + np.array([(.092, .010, .010), (.074, .062, .022), (0, .094, .028)])
        left = np.concatenate((p, side))
        way = np.concatenate((left, (left * (-1, 1, 1))[-2::-1]))
        self.add("float", *tube(way, (.030, .037, .038, .038, .036, .034, .036, .038, .038, .037, .030), 20, 120), rgb(color), ("collar", CLOTH, dict(bump=.2, bump_scale=60.0)))
        for s in (1, -1):
            for z in (1.17, 1.30):
                q, v = self.on_chest([(s * .088, z)], .026)
                a = np.linspace(0, 2 * np.pi, 25)
                out, across = v[0], unit(np.cross(v[0], (0, 0, 1.0)))
                ring = q[0] + (np.cos(a)[:, None] * out + np.sin(a)[:, None] * across) * .0395
                self.add("belt", *tube(ring, .0042, 6, 40), rgb(band), ("lapel", CLOTH, {}))

    def tube(self, path, radius, color, name="tube", only=None, sides=12, count=None, gloss=0.2):
        self.add(name, *tube(np.array(path), radius, sides, count), rgb(color), (f"tube{gloss}", METAL, dict(gloss=gloss)), only=only)

    # .. drawing, moving, speaking ..

    def build(self):
        """Puts everything into the scene. The points stay where the pose puts them."""
        body = self.body
        loose = body.share.sum(axis=1) < 0.5
        body.bone, body.share = body.bone.copy(), body.share.copy()
        body.bone[loose, 0], body.share[loose] = body.index["head"], (1, 0, 0, 0, 0)
        lower = np.concatenate([group("helper-lower-teeth"), group("helper-tongue")])
        for l in self.layers:
            name, index, how = l.material
            l.pick, faces = np.unique(l.faces, return_inverse=True)
            l.faces = faces.reshape(l.faces.shape)
            l.rest = l.rest[l.pick]
            if l.follow is None and len(l.bone) != len(l.pick):
                l.bone, l.share = l.bone[l.pick], l.share[l.pick]
            color = np.asarray(l.color)
            color = color[l.pick] if color.ndim == 2 and len(color) > len(l.pick) else color
            l.object = ink.mesh(l.name, l.rest, l.faces, color, ink.material(name, index, **how), smooth=not l.flat, subdivide=min(l.subdivide, FINEST))
            l.object.visible_shadow = l.shadow
        for h in self.hairs:
            if "spot" in h:
                k = h["steps"]
                up = unit(self.n.at(self.normal, h["spot"]))
                along = np.linspace(0, 1, k)[None, :, None] * h["long"][:, None, None]
                h["base"] = h["lie"][:, None] * along * (1 - h["lift"]) + up[:, None] * (along * h["lift"] * 2.2 * (1.15 - along / h["long"][:, None, None]) + .0003)
                h["path"] = h["base"] + self.n.at(body.rest, h["spot"])[:, None]
            if h["follow"] == "head":
                low = body.head[body.index["neck01"]][2]
                h["free"] = ease(h["path"][..., 2], low - .03, low + .05)[..., None]
            h["object"] = ink.strands(h["name"], h["path"], h["radius"], h["color"], ink.material("hair", HAIR, gloss=.25, rough=.35))
        self.pose()
        return self

    def pose(self, face=None, turns=None, root=None, reach=None, gaze=(0, 0), hold=None):
        b = self.body
        points = b.face(**(face or {}))
        turn, place = b.matrices(turns, root, reach, hold)
        self.turn, self.place = turn, place
        skin = b.skin(points, turn, place)
        moved = points - b.rest
        h, c = b.index["head"], b.index["spine01"]
        rigid = lambda p, i: (p - b.head[i]) @ turn[i].T + place[i]
        look = turn[h] @ rotation(x=-gaze[1], z=gaze[0])
        for l in self.layers:
            if l.follow == "skin":
                p = skin[l.pick]
            elif l.follow == "mark":
                p = self.n.at(skin, l.spot) + unit(self.n.at(normals(skin, self.faces), l.spot)) * l.off
            elif l.follow == "lash":
                p = b.skin(l.rest + moved[l.pick], turn, place, b.bone[l.pick], b.share[l.pick])
            elif l.follow and l.follow.startswith("eye"):
                eye = self.eye[l.follow[-1]]
                p = (l.rest - eye) @ look.T + rigid(eye[None], h)
            elif l.follow and l.follow.startswith("glint"):
                eye = self.eye[l.follow[-1]]
                way = unit(look @ np.array((0, -1.0, 0)) * 1.0 + turn[h] @ np.array(self.look.get("glint", (0.16, 0, 0.26))))
                p = l.rest @ between(np.array((0, -1.0, 0)), way).T + rigid(eye[None], h) + way * 0.0166
            else:
                p = b.skin(l.rest, turn, place, l.bone, l.share)
            ink.move(l.object, p)
        for s in self.hairs:
            path = s["path"]
            if s["follow"] == "face":
                path = path + self.n.at(moved, s["spot"])[:, None]
                q = rigid(path.reshape(-1, 3), h).reshape(path.shape)
            else:
                q = rigid(path.reshape(-1, 3), h).reshape(path.shape)
                if s["free"].min() < 1:
                    q = q * s["free"] + rigid(path.reshape(-1, 3), c).reshape(path.shape) * (1 - s["free"])
            ink.move_strands(s["object"], q)
        return self

    def of(self, bone, point):
        """Where a point at rest is now, if it hangs on this bone."""
        i = self.body.index[bone]
        return self.turn[i] @ (np.asarray(point) - self.body.head[i]) + self.place[i]
