"""Small mesh toolkit shared by the art scripts.

Everything is modelled in aircraft axes: x forward, y right, h up, metres. `to_blender` turns that into Blender
axes with the nose along -Y, which both the FBX and the glTF exporter map to "forward" in the engines.
"""
import math

import numpy as np


def pchip(xs, ys):
    """Monotone cubic through the points; xs may run in either direction."""
    xs, ys = np.asarray(xs, float), np.asarray(ys, float)
    if xs[0] > xs[-1]:
        xs, ys = xs[::-1], ys[::-1]
    h = np.diff(xs)
    d = np.diff(ys) / h
    m = np.zeros_like(ys)
    for i in range(1, len(xs) - 1):
        if d[i - 1] * d[i] > 0:
            w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
    m[0], m[-1] = d[0], d[-1]

    def f(x):
        x = np.clip(np.asarray(x, float), xs[0], xs[-1])
        i = np.clip(np.searchsorted(xs, x) - 1, 0, len(xs) - 2)
        t = (x - xs[i]) / h[i]
        return ((1 + 2 * t) * (1 - t) ** 2 * ys[i] + t * (1 - t) ** 2 * h[i] * m[i]
                + t * t * (3 - 2 * t) * ys[i + 1] + t * t * (t - 1) * h[i] * m[i + 1])

    return f


def arclength(points):
    d = np.linalg.norm(np.diff(points, axis=0), axis=1)
    return np.concatenate([[0], np.cumsum(d)])


def resample(points, fractions):
    s = arclength(points)
    if s[-1] < 1e-9:
        return np.repeat(points[:1], len(fractions), axis=0)
    t = np.asarray(fractions) * s[-1]
    return np.stack([np.interp(t, s, points[:, k]) for k in range(points.shape[1])], axis=1)


class Patch:
    """A grid of points with metric texture coordinates. `island` names the texture island it belongs to."""

    def __init__(self, points, uv=None, island=None, material="paint", bone="Body", flip=False, density=1.0,
                 weights=None, facing=None, uv_exact=False):
        self.p = np.asarray(points, float)
        self.nu, self.nv = self.p.shape[:2]
        self.uv = grid_uv(self.p) if uv is None else np.asarray(uv, float)
        self.island, self.material, self.bone, self.flip = island, material, bone, flip
        self.density, self.weights, self.uv_exact = density, weights, uv_exact
        self.keep = np.ones((self.nu - 1, self.nv - 1), bool)
        if facing is not None:
            n = self.face_normals()
            f = np.asarray(facing(self.centers()) if callable(facing) else facing, float)
            self.flip = float((n * f).sum()) < 0

    def centers(self):
        p = self.p
        return (p[:-1, :-1] + p[1:, :-1] + p[1:, 1:] + p[:-1, 1:]) / 4

    def face_normals(self):
        """Area vectors of the unflipped faces, pointing out of the side from which they are counter-clockwise."""
        p = self.p
        return np.cross(p[:-1, 1:] - p[1:, :-1], p[1:, 1:] - p[:-1, :-1]) / 2


def grid_uv(p):
    """Unrolls a grid: u along the first index, v along the second, both measured on the surface."""
    nu, nv = p.shape[:2]
    mid = nv // 2
    along = arclength(p[:, mid])
    uv = np.zeros((nu, nv, 2))
    for i in range(nu):
        s = arclength(p[i])
        uv[i, :, 0] = along[i]
        uv[i, :, 1] = s - s[mid]
    return uv


class Model:
    """Collects patches and turns them into one vertex/face list."""

    def __init__(self):
        self.patches = []

    def add(self, *patches):
        self.patches.extend(patches)
        return patches[0]

    def mirrored(self, build):
        """Builds a right-hand part and its left-hand copy. `build` gets the side (+1 right, -1 left)."""
        for side in (1, -1):
            build(side)

    def arrays(self):
        """Welded vertices, faces and per-corner data. Hidden faces still shape the normals around them."""
        points, uvs, faces, mats, islands, bones, shown = [], [], [], [], [], [], []
        base = 0
        for index, q in enumerate(self.patches):
            n = q.nu * q.nv
            points.append(q.p.reshape(-1, 3))
            uv = q.uv.reshape(-1, 2) * q.density
            uvs.append(uv * [1, -1] if q.flip and not q.uv_exact else uv)
            bones.extend(q.weights if q.weights is not None else [((q.bone, 1.0),)] * n)
            i, j = np.meshgrid(np.arange(q.nu - 1), np.arange(q.nv - 1), indexing="ij")
            a = base + i * q.nv + j
            quad = np.stack([a, a + q.nv, a + q.nv + 1, a + 1], axis=-1).reshape(-1, 4)
            faces.append(quad[:, ::-1] if q.flip else quad)
            shown.append(q.keep.reshape(-1))
            mats += [q.material] * len(quad)
            islands += [q.island if q.island is not None else f"#{index}"] * len(quad)
            base += n
        points, uvs, faces, shown = (np.concatenate(v) for v in (points, uvs, faces, shown))
        check_uv(uvs, faces, islands)
        normals = corner_normals(points, faces)
        shown &= polygon_area(points, faces) > 1e-10
        return Arrays(points, uvs, faces[shown], normals[shown], [m for m, k in zip(mats, shown) if k],
                      [m for m, k in zip(islands, shown) if k], bones)


def check_uv(uvs, faces, islands):
    """Every texture island must be seen from outside: a mirrored one would invert its normal map and its text."""
    p = uvs[faces]
    d1, d2 = p[:, 2] - p[:, 0], p[:, 3] - p[:, 1]
    area = (d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2
    names, index = np.unique(np.array(islands), return_inverse=True)
    total = np.bincount(index, area)
    wrong = [n for n, a in zip(names, total) if a < -1e-9]
    assert not wrong, f"mirrored texture islands: {wrong[:12]} ({len(wrong)})"


class Arrays:
    def __init__(self, points, uvs, faces, normals, materials, islands, bones):
        self.points, self.uvs, self.faces, self.normals = points, uvs, faces, normals
        self.materials, self.islands, self.bones = materials, islands, bones


def polygon_area(points, faces):
    a, b, c, d = (points[faces[:, k]] for k in range(4))
    return np.linalg.norm(np.cross(c - a, d - b), axis=1) / 2


def polygons(a, index):
    """The quads as lists of vertices, without corners that lie on top of another one, as at the tip of a cone.
    `index` numbers the corners of every face. Also returns which corners stayed."""
    spot = np.round(a.points[a.faces] * 1e5)
    same = (spot[:, :, None] == spot[:, None, :]).all(axis=-1)
    keep = ~np.tril(same, -1).any(axis=2)
    return [[v for v, stays in zip(f, row) if stays] for f, row in zip(index.tolist(), keep.tolist())], keep


def corner_normals(points, faces, sharp_deg=38.0):
    """Normal of every face corner: the average of the faces that meet there at less than the sharp angle."""
    p = points[faces]
    n = np.cross(p[:, 3] - p[:, 1], p[:, 2] - p[:, 0])
    size = np.linalg.norm(n, axis=1, keepdims=True)
    unit = n / np.maximum(size, 1e-12)
    key = np.round(points * 5000).astype(np.int64)
    _, spot = np.unique(key, axis=0, return_inverse=True)
    corner_spot = spot.reshape(-1)[faces.reshape(-1)]
    corner_face = np.repeat(np.arange(len(faces)), 4)
    order = np.argsort(corner_spot, kind="stable")
    cs, cf = corner_spot[order], corner_face[order]
    start = np.searchsorted(cs, np.arange(cs[-1] + 2))
    total = np.zeros((len(cs), 3))
    limit = math.cos(math.radians(sharp_deg))
    count = np.diff(start)
    for m in np.unique(count):
        if m == 0:
            continue
        rows = start[:-1][count == m][:, None] + np.arange(m)
        f = cf[rows]
        u, w = unit[f], n[f]
        near = np.einsum("aik,ajk->aij", u, u) > limit
        total[rows] = np.einsum("aij,ajk->aik", near, w)
    out = np.zeros_like(total)
    out[order] = total
    out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)
    return out.reshape(-1, 4, 3)


def to_blender(p):
    p = np.asarray(p, float)
    return np.stack([-p[..., 1], -p[..., 0], p[..., 2]], axis=-1)


def plate(center, right, up, width, height, nx=1, ny=1, **kw):
    """A flat rectangle whose texture coordinates are metres to the right of and above its centre."""
    c, r, u = (np.asarray(v, float) for v in (center, right, up))
    r, u = r / np.linalg.norm(r), u / np.linalg.norm(u)
    a, b = np.linspace(-width / 2, width / 2, nx + 1), np.linspace(-height / 2, height / 2, ny + 1)
    a, b = np.meshgrid(a, b, indexing="ij")
    p = c + r * a[..., None] + u * b[..., None]
    # Right and up as seen from outside: in these left-handed axes the outside is up x right.
    return Patch(p, uv=np.stack([a, b], axis=-1), uv_exact=True, facing=np.cross(u, r), **kw)


def slab(outer, inner, facing, material_in=None, island=None, **kw):
    """A plate from two matching grids: both faces and the four rims."""
    outer, inner = np.asarray(outer, float), np.asarray(inner, float)
    back = dict(kw)
    if material_in:
        back["material"] = material_in
    parts = [Patch(outer, facing=facing, island=island, **kw), Patch(inner, facing=-np.asarray(facing, float), **back)]
    middle = (outer.mean(axis=(0, 1)) + inner.mean(axis=(0, 1))) / 2
    for a, b in ((outer[0], inner[0]), (outer[-1], inner[-1]), (outer[:, 0], inner[:, 0]), (outer[:, -1], inner[:, -1])):
        parts.append(Patch(np.stack([a, b]), facing=lambda c: c - middle, **back))
    return parts


def mirror(points):
    return np.asarray(points, float) * [1, -1, 1]


def frame(axis):
    a = np.asarray(axis, float)
    a = a / np.linalg.norm(a)
    ref = np.array([0, 0, 1.0]) if abs(a[2]) < 0.9 else np.array([1.0, 0, 0])
    u = np.cross(ref, a)
    u /= np.linalg.norm(u)
    return a, u, np.cross(a, u)


def lathe(origin, axis, profile, sides=16, **kw):
    """Revolves (distance along the axis, radius) points. The surface faces outwards for increasing distance."""
    a, u, v = frame(axis)
    ang = np.linspace(0, 2 * math.pi, sides + 1)
    ring = np.cos(ang)[:, None] * u + np.sin(ang)[:, None] * v
    pts = np.array([[np.asarray(origin) + a * d + r * ring[k] for k in range(sides + 1)] for d, r in profile])
    s = arclength(np.asarray(profile, float))
    r_mean = max(np.mean([r for _, r in profile]), 1e-3)
    uv = np.stack(np.broadcast_arrays(s[:, None], ang[None, :] * r_mean), axis=-1)
    return Patch(pts, uv=uv, **kw)


def tube(p0, p1, r0, r1=None, sides=10, caps=True, **kw):
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    r1 = r0 if r1 is None else r1
    length = np.linalg.norm(p1 - p0)
    profile = [(0, r0), (length, r1)]
    if caps:
        profile = [(0, 0.0)] + profile + [(length, 0.0)]
    return lathe(p0, p1 - p0, profile, sides, **kw)


def box(center, size, axes=None, bevel=0.0, **kw):
    """Six patches. `axes` are three orthogonal unit vectors for the box directions."""
    c = np.asarray(center, float)
    ax = np.eye(3) if axes is None else np.asarray(axes, float)
    hx, hy, hz = np.asarray(size, float) / 2
    out = []
    half = [hx, hy, hz]
    for k in range(3):
        for sgn in (1, -1):
            i, j = (k + 1) % 3, (k + 2) % 3
            n = ax[k] * half[k] * sgn
            pts = np.array([[c + n + ax[i] * half[i] * s + ax[j] * half[j] * t for t in (-1, 1)] for s in (-1, 1)])
            out.append(Patch(pts, facing=n, **kw))
    return out


def sweep(path, section, up=(0, 0, 1), closed=True, **kw):
    """Sweeps a 2D section (side, up) along a path of points."""
    path = np.asarray(path, float)
    section = np.asarray(section, float)
    if closed:
        section = np.vstack([section, section[:1]])
    tang = np.gradient(path, axis=0)
    rows = []
    for p, t in zip(path, tang):
        t = t / np.linalg.norm(t)
        s = np.cross(t, up)
        s /= np.linalg.norm(s)
        n = np.cross(s, t)
        rows.append([p + s * a + n * b for a, b in section])
    return Patch(np.array(rows), **kw)


def cap(ring, inward=0.0, **kw):
    """Fan from a closed or open ring to its centre, as a two-row grid."""
    ring = np.asarray(ring, float)
    c = ring.mean(axis=0)
    pts = np.stack([ring, np.repeat(c[None], len(ring), axis=0)])
    a, u, v = frame(np.cross(ring[1] - ring[0], c - ring[0]) + 1e-12)
    d = pts - c
    return Patch(pts, uv=np.stack([d @ u, d @ v], axis=-1), **kw)
