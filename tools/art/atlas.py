"""Packs texture islands and gives every texel its place on the model."""
import math

import numpy as np
from PIL import Image, ImageDraw


class Layout:
    """Where each island sits: uv = turn * (metric - origin) * scale + corner, in 0..1."""

    def __init__(self, scale, places):
        self.scale, self.places = scale, places

    def apply(self, metric, islands_of_faces, faces):
        """Texture coordinates for every face corner."""
        out = np.zeros((len(faces), 4, 2))
        names, index = np.unique(np.array(islands_of_faces), return_inverse=True)
        for k, name in enumerate(names):
            rows = index == k
            out[rows] = self.place(name, metric[faces[rows]])
        return out

    def place(self, name, metric):
        origin, turned, corner = self.places[name]
        q = np.asarray(metric, float) - origin
        if turned:
            q = np.stack([-q[..., 1], q[..., 0]], axis=-1)
        return q * self.scale + corner


def polygon_area(q):
    d1, d2 = q[:, 2] - q[:, 0], q[:, 3] - q[:, 1]
    return np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2


def pack(arrays, cells=384, margin=1):
    """Greedy placement of island bitmaps, largest first, at the biggest scale that fits."""
    from scipy.signal import fftconvolve
    keys, index = np.unique(np.array(arrays.islands), return_inverse=True)
    quads = arrays.uvs[arrays.faces]
    shapes = []
    for k in range(len(keys)):
        q = quads[index == k]
        lo = q.reshape(-1, 2).min(axis=0)
        shapes.append((q - lo, lo))

    def bitmap(q, scale, turned):
        p = q * scale * cells
        if turned:
            p = np.stack([-p[..., 1], p[..., 0]], axis=-1)
            p = p - p.reshape(-1, 2).min(axis=0)
        w, h = np.ceil(p.reshape(-1, 2).max(axis=0)).astype(int) + 1 + 2 * margin
        im = Image.new("1", (int(w), int(h)))
        d = ImageDraw.Draw(im)
        for quad in p + margin:
            d.polygon([tuple(v) for v in quad], fill=1, outline=1)
        b = np.array(im, bool)
        g = b.copy()
        for dx in range(-margin, margin + 1):
            for dy in range(-margin, margin + 1):
                g |= np.roll(np.roll(b, dx, 0), dy, 1)
        return g

    order = sorted(range(len(keys)), key=lambda k: -np.ptp(shapes[k][0].reshape(-1, 2), axis=0).max())

    def attempt(scale):
        field = np.zeros((cells, cells), bool)
        places = {}
        for k in order:
            q, lo = shapes[k]
            best = None
            for turned in (False, True):
                b = bitmap(q, scale, turned)
                h, w = b.shape
                if h > cells or w > cells:
                    continue
                hits = fftconvolve(field.astype(np.float32), b[::-1, ::-1].astype(np.float32), mode="valid")
                free = hits < 0.5
                if not free.any():
                    continue
                y, x = np.nonzero(free)
                cost = (y + h) + (x + w) * 0.35
                i = int(np.argmin(cost))
                if best is None or cost[i] < best[0]:
                    best = (cost[i], int(x[i]), int(y[i]), turned, b)
            if best is None:
                return None
            _, x, y, turned, b = best
            field[y:y + b.shape[0], x:x + b.shape[1]] |= b
            corner = np.array([x + margin, y + margin], float) / cells
            if turned:
                corner[0] += np.ptp(q.reshape(-1, 2), axis=0)[1] * scale
            places[str(keys[k])] = (lo, turned, corner)
        return places, field.mean()

    area = sum(polygon_area(q).sum() for q, _ in shapes)
    scale = math.sqrt(1 / area) * 0.5
    step, result, good = scale * 0.5, None, scale
    for _ in range(7):
        r = attempt(scale)
        if r:
            result, good = r, scale
            scale += step
        else:
            scale -= step
        step /= 2
    assert result, "the islands do not fit"
    out = Layout(good, result[0])
    out.fill = float(result[1])
    return out


class Raster:
    """Position, normal, island and material of every texel. Rows run downwards, as in image files."""

    def __init__(self, arrays, corners_uv, size):
        self.size = size
        first = np.arange(len(arrays.faces))[:, None] * 4
        tri = np.stack([first + [0, 1, 2], first + [0, 2, 3]], axis=1).reshape(-1, 3)
        uv = corners_uv.reshape(-1, 2)[tri]
        p = np.stack([uv[..., 0] * size - 0.5, (1 - uv[..., 1]) * size - 0.5], axis=-1)
        im = Image.new("I", (size, size), 0)
        d = ImageDraw.Draw(im)
        for i, t in enumerate(p.reshape(-1, 6).tolist()):
            d.polygon(t, fill=i + 1, outline=i + 1)
        hit = np.array(im)
        self.mask = hit > 0
        self.rows, self.cols = np.nonzero(self.mask)
        t = hit[self.mask] - 1
        a, b, c = p[t, 0], p[t, 1], p[t, 2]
        x, y = self.cols.astype(float), self.rows.astype(float)
        det = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1])
        det = np.where(np.abs(det) < 1e-9, 1e-9, det)
        w0 = ((b[:, 1] - c[:, 1]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (y - c[:, 1])) / det
        w1 = ((c[:, 1] - a[:, 1]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (y - c[:, 1])) / det
        w = np.stack([w0, w1, 1 - w0 - w1], axis=1).clip(-0.2, 1.2).astype(np.float32)
        w /= w.sum(axis=1, keepdims=True)
        corner_points = arrays.points[arrays.faces.reshape(-1)].astype(np.float32)
        corner_normals = arrays.normals.reshape(-1, 3).astype(np.float32)
        self.position = sum(w[:, k:k + 1] * corner_points[tri[t, k]] for k in range(3))
        n = sum(w[:, k:k + 1] * corner_normals[tri[t, k]] for k in range(3))
        self.normal = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        face = t // 2
        self.island_names, index = np.unique(np.array(arrays.islands), return_inverse=True)
        self.island = index[face].astype(np.int32)
        self.material_names, index = np.unique(np.array(arrays.materials), return_inverse=True)
        self.material = index[face].astype(np.int32)

    def image(self, values, fill=0.0):
        values = np.asarray(values, np.float32)
        out = np.full((self.size, self.size) + values.shape[1:], fill, np.float32)
        out[self.mask] = values
        return out

    def of_island(self, *prefixes):
        ok = np.array([any(n.startswith(p) for p in prefixes) for n in self.island_names])
        return ok[self.island]

    def of_material(self, *names):
        ok = np.array([n in names for n in self.material_names])
        return ok[self.material]


def nearest_filled(mask):
    """For every texel the row and column of the closest one that belongs to an island."""
    from scipy.ndimage import distance_transform_edt
    return distance_transform_edt(~mask, return_distances=False, return_indices=True)


class Pen:
    """Draws lines and dots on an island in metres."""

    def __init__(self, layout, size, over=2):
        self.layout, self.size, self.over = layout, size, over
        n = size * over
        self.groove, self.rivet = Image.new("L", (n, n), 0), Image.new("L", (n, n), 0)
        self.px_per_metre = layout.scale * n

    def _px(self, island, metric):
        uv = self.layout.place(island, np.asarray(metric, float))
        n = self.size * self.over
        return np.stack([uv[..., 0] * n, (1 - uv[..., 1]) * n], axis=-1)

    def line(self, island, metric, width=0.0045, depth=255, rivets=0, offset=0.022, spacing=0.042, size=0.0032):
        p = self._px(island, metric)
        w = max(1, int(round(width * self.px_per_metre)))
        ImageDraw.Draw(self.groove).line([tuple(v) for v in p], fill=depth, width=w, joint="curve")
        if rivets:
            self.rivets(island, metric, offset, spacing, size, both=rivets > 1)

    def rivets(self, island, metric, offset=0.022, spacing=0.042, size=0.0032, both=True):
        m = np.asarray(metric, float)
        seg = np.diff(m, axis=0)
        length = np.linalg.norm(seg, axis=1)
        s = np.concatenate([[0], np.cumsum(length)])
        if s[-1] < spacing:
            return
        t = np.arange(spacing / 2, s[-1], spacing)
        i = np.clip(np.searchsorted(s, t) - 1, 0, len(seg) - 1)
        e = seg[i] / np.maximum(length[i], 1e-9)[:, None]
        c = m[i] + e * (t - s[i])[:, None]
        n = np.stack([-e[:, 1], e[:, 0]], axis=1)
        d = ImageDraw.Draw(self.rivet)
        r = max(0.8, size * self.px_per_metre)
        for sign in ((1, -1) if both else (1,)):
            for x, y in self._px(island, c + n * offset * sign):
                d.ellipse((x - r, y - r, x + r, y + r), fill=255)

    def panel(self, island, center, w, h, corner=0.02, **kw):
        """A closed access panel with rounded corners."""
        a = np.linspace(0, math.pi / 2, 5)
        pts = []
        for sx, sy, start in ((1, 1, 0), (-1, 1, 1), (-1, -1, 2), (1, -1, 3)):
            t = a + start * math.pi / 2
            pts.append(np.stack([sx * (w / 2 - corner) + corner * np.cos(t), sy * (h / 2 - corner) + corner * np.sin(t)], axis=1))
        pts = np.concatenate(pts)
        pts = np.vstack([pts, pts[:1]]) + np.asarray(center, float)
        self.line(island, pts, **{"width": 0.0035, **kw})

    def shrink(self, image):
        n = self.size
        a = np.asarray(image, np.uint8).reshape(n, self.over, n, self.over)
        return a.mean(axis=(1, 3)).astype(np.float32) / 255
