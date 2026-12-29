"""Outside of the AF-7 Kestrel: every visible surface, split where something moves."""
import hashlib
import math
import os
import pickle
import tempfile
from pathlib import Path

import numpy as np

import kestrel_shape as k
import meshkit
from meshkit import Model, Patch, arclength, box, cap, lathe, pchip, resample, slab, sweep, tube

# Openings for the landing gear, as (front, rear) stations and outline fractions.
LIP = 4.22  # station of the lower intake lip
NOSE_WELL = (3.70, 2.50)
NOSE_WELL_HALF = 0.245
MAIN_WELL = (1.20, -0.78)
MAIN_WELL_T = (0.52, 0.80)
FLAP_HINGE, SLAT_HINGE = 0.78, 0.16
FLAP_SPAN, SLAT_SPAN = (1.235, 3.30), (1.62, 4.50)
RUDDER_HINGE, RUDDER_SPAN = 0.72, (0.14, 0.83)
# Where the aircraft breaks: stations of the nose, the wing root and the wing tip, share of the height of the fin.
NOSE_BREAK, WING_BREAK, TIP_BREAK, FIN_BREAK = 5.5, k.WING_ROOT, FLAP_SPAN[1], RUDDER_SPAN[0]
FIN_ROOT, FIN_TIP, FIN_LEAN = 0.70, 3.30, math.tan(math.radians(47))
STAB_PIVOT_X = -4.45
AXIS_H = 0.15  # height of the engine axis


class Detail:
    """Scales segment counts for the levels of detail."""

    def __init__(self, level=0):
        self.level = level
        self.f = (1.0, 0.5, 0.26)[level]

    def n(self, count, least=2):
        return max(least, int(round(count * self.f)))

    def lin(self, a, b, count, least=2):
        return np.linspace(a, b, self.n(count, least - 1) + 1)

    def through(self, marks, spacing):
        """Values from the first to the last mark, passing through all of them."""
        out = [marks[0]]
        for a, b in zip(marks[:-1], marks[1:]):
            n = max(1, int(round(abs(b - a) / spacing * self.f)))
            out.extend(np.linspace(a, b, n + 1)[1:])
        return np.array(out)


def parted(stations, at, near, far):
    """Stations of a surface that two parts share, and the bone of each. The one nearest to `at` is there twice, so that the
    parts have no vertex in common and can come apart. No face changes, and with that no place in the texture."""
    stations = np.asarray(stations, float)
    i = int(np.argmin(np.abs(stations - at)))
    return np.insert(stations, i, stations[i]), [near] * (i + 1) + [far] * (len(stations) - i)


def bones_along(count, names, columns=True):
    """Weights for a grid whose stations belong to one bone each. `count` is the number of points in the other direction."""
    rows = [((name, 1.0),) for name in names]
    return rows * count if columns else [row for row in rows for _ in range(count)]


def cached_body():
    """The body table takes a few seconds, so it is kept in the temporary folder until its source changes."""
    source = Path(k.__file__).read_bytes() + Path(meshkit.__file__).read_bytes()
    path = Path(tempfile.gettempdir()) / f"kestrel-body-{hashlib.sha256(source).hexdigest()[:16]}.pickle"
    if path.exists():
        return pickle.loads(path.read_bytes())
    body = k.Body()
    part = path.with_suffix(f".{os.getpid()}")
    part.write_bytes(pickle.dumps(body))
    part.replace(path)
    return body


class Lofts:
    """The body as surfaces with texture coordinates measured along them."""

    def __init__(self):
        self.body = cached_body()
        self.arc = {}
        for name in ("_up", "_low", "_belly"):
            table = getattr(self.body, name)
            step = np.linalg.norm(np.diff(table, axis=1), axis=2)
            self.arc[name] = np.concatenate([np.zeros((len(table), 1)), np.cumsum(step, axis=1)], axis=1)
        # Intake trunk, dense in x and round the outline.
        self.tx = np.linspace(5.0, 1.85, 127)
        self.ring = np.array([k.trunk_ring(x, 361) for x in self.tx])
        d = np.linalg.norm(np.diff(self.ring, axis=1), axis=2)
        self.ring_arc = np.concatenate([np.zeros((len(self.tx), 1)), np.cumsum(d, axis=1)], axis=1)

    def _arc(self, name, x, t):
        table = self.arc[name]
        xs = self.body.x
        fi = np.interp(-np.asarray(x, float), -xs, np.arange(len(xs)))
        fj = np.asarray(t, float) * (table.shape[1] - 1)
        i, j = np.clip(fi.astype(int), 0, len(xs) - 2), np.clip(fj.astype(int), 0, table.shape[1] - 2)
        a, b = fi - i, fj - j
        return ((table[i, j] * (1 - b) + table[i, j + 1] * b) * (1 - a)
                + (table[i + 1, j] * (1 - b) + table[i + 1, j + 1] * b) * a)

    def upper(self, x, t):
        x, t = np.meshgrid(x, t, indexing="ij")
        return self.body.upper(x, t), np.stack([k.NOSE - x, self._arc("_up", x, t)], axis=-1)

    def lower(self, x, t, belly=False):
        x, t = np.meshgrid(x, t, indexing="ij")
        name = "_belly" if belly else "_low"
        p = self.body.belly(x, t) if belly else self.body.lower(x, t)
        return p, np.stack([k.NOSE - x, self._arc(name, x, t) - self._arc(name, x, np.ones_like(t))], axis=-1)

    def trunk(self, x, f, inset=0.0):
        """x is a grid of stations, f the fraction round the outline from the top over the right side."""
        x, f = np.broadcast_arrays(np.asarray(x, float), np.asarray(f, float))
        fi = np.clip(np.interp(-x, -self.tx, np.arange(len(self.tx))), 0, len(self.tx) - 1.001)
        fj = np.clip(f, 0, 1) * 360
        i, j = fi.astype(int), np.clip(fj.astype(int), 0, 359)
        a, b = (fi - i)[..., None], (fj - j)[..., None]
        yh = ((self.ring[i, j] * (1 - b) + self.ring[i, j + 1] * b) * (1 - a)
              + (self.ring[i + 1, j] * (1 - b) + self.ring[i + 1, j + 1] * b) * a)
        c = np.stack([np.zeros_like(x), k.trunk_center(x)], axis=-1)
        half = np.stack([k.trunk_half(x), k.trunk_high(x)], axis=-1)
        yh = c + (yh - c) * (1 - np.asarray(inset)[..., None] / half) if np.ndim(inset) or inset else yh
        arc = self.ring_arc[i, j] * (1 - b[..., 0]) + self.ring_arc[i, j + 1] * b[..., 0]
        total = self.ring_arc[i, -1]
        return np.concatenate([x[..., None], yh], axis=-1), np.stack([5.0 - x, arc - total / 2], axis=-1)


def side_kw(side):
    return "R" if side > 0 else "L"


def on(points, side):
    return points if side > 0 else np.asarray(points) * [1, -1, 1]


class Foil:
    """A thin lifting surface between two leading edge points."""

    def __init__(self, root, tip, chords, thickness, normal, sweep_tip=0.0):
        self.root, self.tip = np.asarray(root, float), np.asarray(tip, float)
        self.chords, self.thickness = chords, thickness
        n = np.asarray(normal, float)
        self.normal = n / np.linalg.norm(n)
        self.span = np.linalg.norm((self.tip - self.root)[1:])

    def chord(self, v):
        return self.chords[0] + (self.chords[1] - self.chords[0]) * v

    def mid(self, s, v):
        s, v = np.asarray(s, float), np.asarray(v, float)
        p = self.root + (self.tip - self.root) * v[..., None]
        return p - np.stack([s * self.chord(v), np.zeros_like(s * v), np.zeros_like(s * v)], axis=-1)

    def half(self, s, v):
        t = self.thickness[0] + (self.thickness[1] - self.thickness[0]) * np.asarray(v, float)
        up, low = k.foil(np.asarray(s, float), t, 0.0)
        return (up - low) / 2 * self.chord(np.asarray(v, float))

    def point(self, s, v, side):
        return self.mid(s, v) + self.normal * (side * self.half(s, v))[..., None]

    def skin(self, s, v, side, **kw):
        s, v = np.meshgrid(s, v, indexing="ij")
        p = self.point(s, v, side)
        q = Patch(p, facing=self.normal * side, **kw)
        # Planar coordinates: aft along the chord, and along the span with the sign that keeps the picture unmirrored.
        q.uv = np.stack([-self.mid(s, v)[..., 0], v * self.span * (-1 if q.flip else 1)], axis=-1)
        q.uv_exact = True
        return q

    def rib(self, s, v, outwards, **kw):
        s = np.asarray(s, float)
        vv = np.full_like(s, v)
        return Patch(np.stack([self.point(s, vv, 1), self.point(s, vv, -1)]), facing=outwards, density=0.4, **kw)

    def hinge_arc(self, s, v, extra, facing, steps=6, **kw):
        v = np.asarray(v, float)
        b = np.linspace(0, math.pi, steps + 1)[:, None]
        ss = np.full_like(v, s)
        r = self.half(ss, v) + extra
        m = self.mid(ss, v)
        p = (m[None] + np.array([1.0, 0, 0]) * (np.sin(b) * r)[..., None]
             + self.normal * (np.cos(b) * (r - extra))[..., None])
        return Patch(p, facing=facing, density=0.4, **kw)


class WingFoil(Foil):
    """The wing uses its own section so that the root matches the blended body exactly."""

    def __init__(self, side):
        self.side = side
        self.normal = np.array([0, 0, 1.0])
        self.span = 1.0

    def _yh(self, s, y):
        up, low = k.wing_surface(np.asarray(s, float), np.asarray(y, float))
        return up, low

    def mid(self, s, y):
        s, y = np.broadcast_arrays(np.asarray(s, float), np.asarray(y, float))
        up, low = self._yh(s, y)
        return np.stack([k.leading_edge(y) - s * k.chord(y), y * self.side, (up + low) / 2], axis=-1)

    def half(self, s, y):
        up, low = self._yh(s, y)
        return (up - low) / 2


def body_stations(d, extra=()):
    nose = [k.NOSE, 7.95, 7.86, 7.72, 7.5, 7.2, 6.85, 6.45, 6.05, 5.72, 5.5]
    if d.level:
        nose = [k.NOSE, 7.9, 7.6, 6.9, 6.2, NOSE_BREAK] if d.level == 1 else [k.NOSE, 7.6, 6.4, NOSE_BREAK]
    canopy = k.CANOPY_WIDE + (k.CANOPY_FRONT - k.CANOPY_WIDE) * np.sin(np.linspace(math.pi / 2, 0, d.n(9, 4) + 1))
    rest = d.through([k.CANOPY_WIDE, k.CANOPY_REAR, 1.6, k.WING_APEX * 0, -2.35, k.SHELF_END], 0.36)[1:]
    tail = [k.SHELF_END - 1e-4, k.TAIL]
    return np.unique(np.round(np.concatenate([nose, canopy, rest, tail, list(extra)]), 6))[::-1]


def add_body(m, lofts, d):
    x, parts = parted(body_stations(d), NOSE_BREAK, "Nose", "Body")
    s = k.Body.SILL_T
    t = np.concatenate([np.linspace(0, s, d.n(5) + 1), s + (1 - s) * np.linspace(0, 1, d.n(13, 4) + 1)[1:]])
    p, uv = lofts.upper(x, t)
    lower_x = np.unique(np.concatenate([x[x < k.TRUNK_START - 0.01], [k.TRUNK_START - 1e-4], MAIN_WELL]))[::-1]
    lt = np.unique(np.concatenate([d.through([0, *MAIN_WELL_T, 1.0], 0.0625), MAIN_WELL_T]))
    lp, luv = lofts.lower(lower_x, lt)
    belly_x = np.concatenate([x[x > 2.3], [2.2]])
    bt = np.linspace(0, 1, d.n(12, 4) + 1)
    bp, buv = lofts.lower(belly_x, bt, belly=True)
    for side in (1, -1):
        n = side_kw(side)
        top = m.add(Patch(on(p, side), uv, island=f"bodyTop{n}", facing=(0, 0, 1), weights=bones_along(len(t), parts, False)))
        i, j = np.meshgrid(np.arange(len(x) - 1), np.arange(len(t) - 1), indexing="ij")
        cockpit = (x[i] <= k.CANOPY_FRONT + 1e-6) & (x[i + 1] >= k.CANOPY_REAR - 1e-6) & (t[j + 1] <= s + 1e-9)
        top.keep[cockpit] = False
        low = m.add(Patch(on(lp, side), luv, island=f"bodyLow{n}", facing=(0, 0, -1)))
        i, j = np.meshgrid(np.arange(len(lower_x) - 1), np.arange(len(lt) - 1), indexing="ij")
        well = ((lower_x[i] <= MAIN_WELL[0] + 1e-6) & (lower_x[i + 1] >= MAIN_WELL[1] - 1e-6)
                & (lt[j] >= MAIN_WELL_T[0] - 1e-6) & (lt[j + 1] <= MAIN_WELL_T[1] + 1e-6))
        low.keep[well] = False
        m.add(Patch(on(bp, side), buv, island=f"belly{n}", facing=(0, 0, -1), weights=bones_along(len(bt), parts[:len(belly_x) - 1] + ["Body"], False)))
        # The thin face between the upper and the lower edge.
        a, _ = lofts.upper(x, [1.0])
        b, _ = lofts.lower(x, [0.0])
        m.add(Patch(np.stack([on(a[:, 0], side), on(b[:, 0], side)], axis=1), facing=(0, side, 0), density=0.5, weights=bones_along(2, parts, False)))


def add_intake(m, lofts, d):
    def lip_station(f):
        # Raked: the upper lip leads the lower one.
        return LIP + 0.34 * (0.5 + 0.5 * np.cos(2 * math.pi * f)) ** 0.8

    around = d.n(40, 14)
    half = NOSE_WELL_HALF
    # Outline fractions where the nose gear doors begin and end.
    ring = lofts.ring[int(np.argmin(np.abs(lofts.tx - 3.1)))]
    low = ring[:, 1] < k.trunk_center(3.1)
    f = np.linspace(0, 1, 361)
    right = f[low & (ring[:, 0] <= half)][0]
    left = 1 - right
    fs = np.unique(np.round(np.concatenate([np.linspace(0, right, around // 2 - 2), [0.5], np.linspace(right, 0.5, 4),
                                            np.linspace(0.5, left, 4), np.linspace(left, 1, around // 2 - 2)]), 7))
    xs = np.unique(np.concatenate([d.through([LIP - 0.035, NOSE_WELL[0], NOSE_WELL[1], 2.2], 0.26), NOSE_WELL]))[::-1]
    fade = np.clip((xs - 3.05) / (xs[0] - 3.05), 0, 1) ** 1.5
    x = xs[:, None] + (lip_station(fs) - LIP)[None, :] * fade[:, None]
    p, uv = lofts.trunk(x, fs[None, :])
    end, _ = lofts.trunk(np.full_like(fs, 2.17), fs, np.full_like(fs, 0.03))
    m.add(Patch(np.stack([p[-1], end]), material="dark", density=0.4, facing=(-1, 0, 0)))
    shell = m.add(Patch(p, uv, island="trunk", facing=lambda c: c * [0, 1, 1] - [0, 0, -0.7]))
    i, j = np.meshgrid(np.arange(len(xs) - 1), np.arange(len(fs) - 1), indexing="ij")
    well = ((xs[i] <= NOSE_WELL[0] + 1e-6) & (xs[i + 1] >= NOSE_WELL[1] - 1e-6) & (fs[j] >= right - 1e-6) & (fs[j + 1] <= left + 1e-6))
    shell.keep[well] = False

    lip = x[0]
    rows, material = [], "paint"
    for dx, inset in ((0, 0.0), (0.022, 0.004), (0.034, 0.013), (0.026, 0.024), (0.0, 0.032)):
        rows.append(lofts.trunk(lip + dx, fs, np.full_like(fs, inset))[0])
    lip_grid = np.array(rows)
    m.add(Patch(lip_grid, island="lip", facing=lambda c: np.array([1.0, 0, 0])))
    # Duct: follows the shell over the nose gear well, then climbs to the round engine face.
    end_x, end_r, end_h, turn_x, floor = 0.4, 0.43, 0.02, 2.4, -0.715
    ang = 2 * math.pi * fs
    circle = np.stack([np.full_like(fs, end_x), end_r * np.sin(ang), end_h + end_r * np.cos(ang)], axis=1)
    duct = [lip_grid[-1]]
    for a in np.linspace(0, 1, d.n(8, 4))[1:]:
        q = lofts.trunk(lip * (1 - a) + turn_x * a, fs, np.full_like(fs, 0.032))[0]
        ramp = np.clip((LIP - 0.03 - q[:, 0]) / 0.45, 0, 1)
        q[:, 2] += np.maximum(0, floor - q[:, 2]) * ramp * ramp * (3 - 2 * ramp)
        duct.append(q)
    last = duct[-1]
    for a in np.linspace(0, 1, d.n(8, 4))[1:]:
        e = a * a * (3 - 2 * a)
        row = last * (1 - e) + circle * e
        row[:, 0] = last[:, 0] * (1 - a) + end_x * a
        duct.append(row)
    m.add(Patch(np.array(duct), island="duct", material="duct", density=0.35,
                facing=lambda c: (c.mean(axis=1, keepdims=True) - c) * [0, 1, 1]))
    m.add(lathe((end_x, 0, end_h), (1, 0, 0), [(0.0, end_r), (0.001, 0.13), (0.10, 0.10), (0.2, 0.0)], d.n(24, 10), island="fan",
                material="fan", density=0.8))
    if d.level < 2:
        # Splitter plate and the diverter behind it.
        px = np.linspace(4.92, 4.42, d.n(6) + 1)
        w = 0.44 * np.sqrt(np.clip(1 - ((px - 4.42) / 0.56) ** 4, 0, 1))
        span = np.linspace(-1, 1, d.n(8) + 1)
        h = k.trunk_center(4.5) + k.trunk_high(4.5) - 0.004
        top = np.stack(np.broadcast_arrays(px[:, None], w[:, None] * span[None, :], h - 0.02 * span[None, :] ** 4), axis=-1)
        m.add(*slab(top + [0, 0, 0.012], top - [0, 0, 0.004], (0, 0, 1), density=0.7))
    # Front face of the trunk where it takes over from the intake shell.
    t = np.linspace(0, 1, d.n(16, 6) + 1)
    a, _ = lofts.lower([k.TRUNK_START + 0.002], t, belly=True)
    b, _ = lofts.lower([k.TRUNK_START - 1e-4], t)
    for side in (1, -1):
        m.add(Patch(np.stack([on(a[0], side), on(b[0], side)]), material="dark", density=0.4, facing=(1, 0, 0)))
    px = np.array([4.35, 3.9, 3.3, 2.7, 2.3])
    w = np.array([0.03, 0.17, 0.30, 0.38, 0.42])
    up = np.stack([px, w, k.body_bottom(px) + 0.12], axis=1)
    lo = np.stack([px, w, k.trunk_center(px) + k.trunk_high(px) - 0.045], axis=1)
    for side in (1, -1):
        m.add(Patch(np.stack([on(up, side), on(lo, side)], axis=1), material="dark", density=0.4, facing=(0.3, side, 0)))
    return right, left


def add_canopy(m, lofts, d):
    x = k.CANOPY_WIDE + (k.CANOPY_FRONT - k.CANOPY_WIDE) * np.sin(np.linspace(math.pi / 2, 0, d.n(12, 6) + 1))
    x = np.concatenate([x, d.lin(k.CANOPY_WIDE, k.CANOPY_REAR, 7, 3)[1:]])
    base = lofts.body.upper(x, np.full_like(x, k.Body.SILL_T))
    ang = np.linspace(0, math.pi, d.n(22, 9) + 1)
    c, s = np.cos(ang), np.sin(ang)
    power = 2 / 2.25
    grid = np.zeros((len(x), len(ang), 3))
    for i, xx in enumerate(x):
        half, foot, top = base[i, 1], base[i, 2], float(k.canopy_top(xx))
        grid[i, :, 0] = xx
        grid[i, :, 1] = half * np.sign(c) * np.abs(c) ** power
        grid[i, :, 2] = foot + max(top - foot, 0.0) * np.abs(s) ** power
    glass = Patch(grid, island="canopy", material="glass", bone="Canopy", facing=lambda q: q * [0, 1, 1] - [0, 0, 0.4])
    m.add(glass)
    # Sill frame: a strip round the opening, and the bow that closes the canopy at the back.
    right = base[::-1]
    path = np.concatenate([right, base[1:] * [1, -1, 1]])
    out = []
    for q in path:
        lean = np.array([0.25 * max(0.0, (q[0] - k.CANOPY_WIDE) / 1.6), np.sign(q[1]) * 1.0, 0.0])
        out.append(lean / max(np.linalg.norm(lean), 1e-6))
    out = np.array(out)
    out[len(right) - 1] = [1, 0, 0]
    rows = []
    for o, u in ((0.030, -0.012), (0.026, 0.010), (0.006, 0.030), (-0.020, 0.030), (-0.030, -0.02)):
        rows.append(path + out * o + np.array([0, 0, u]))
    m.add(Patch(np.array(rows), island="sill", bone="Canopy", facing=(0, 0, 1)))
    arch = grid[-1]
    mid = np.array([k.CANOPY_REAR, 0, 0.55])
    radial = (arch - mid) * [0, 1, 1]
    radial /= np.linalg.norm(radial, axis=1, keepdims=True)
    rows = [arch + radial * r + np.array([dx, 0, 0]) for dx, r in ((0.07, -0.02), (0.065, 0.004), (0.045, 0.011), (-0.045, 0.012), (-0.07, -0.02))]
    m.add(Patch(np.array(rows), island="bow", facing=lambda q: (q - mid) * [0, 1, 1]))


def slat_stations(d, n):
    return parted(d.lin(SLAT_SPAN[0] + .006, SLAT_SPAN[1] - .006, 9, 2), TIP_BREAK, "Slat" + n, "SlatTip" + n)


def add_wing(m, d, side):
    n = side_kw(side)
    w = WingFoil(side)
    s_all = np.array([0, .0025, .010, .028, .06, .11, SLAT_HINGE, .25, .37, .49, .61, .70, FLAP_HINGE, .84, .90, .955, 1.0])
    if d.level == 1:
        s_all = np.array([0, .006, .04, SLAT_HINGE, .35, .58, FLAP_HINGE, .9, 1.0])
    elif d.level == 2:
        s_all = np.array([0, .03, SLAT_HINGE, .45, FLAP_HINGE, 1.0])
    def s(a, b):
        return s_all[(s_all >= a - 1e-9) & (s_all <= b + 1e-9)]
    def y(a, b, count):
        return d.lin(a, b, count, 2)
    wing, tip = "Wing" + n, "WingTip" + n
    yy_slat, slats = slat_stations(d, n)
    blocks = [
        (wing, s(0, FLAP_HINGE), y(1.17, SLAT_SPAN[0], 2)),
        (wing, s(SLAT_HINGE, FLAP_HINGE), y(SLAT_SPAN[0], TIP_BREAK, 5)),
        (tip, s(SLAT_HINGE, 1), y(TIP_BREAK, SLAT_SPAN[1], 4)),
        (tip, s(0, 1), y(SLAT_SPAN[1], k.SEMI_SPAN, 1)),
        ("Slat", s(0, SLAT_HINGE - 0.002), yy_slat),
        ("Flaperon" + n, s(FLAP_HINGE, 1), y(FLAP_SPAN[0], FLAP_SPAN[1] - .008, 5)),
    ]
    for bone, ss, yy in blocks:
        kw, ends = dict(bone=bone), (bone, bone)
        if bone == "Slat":
            ss, ends = np.append(ss, SLAT_HINGE - 0.001), slats
            kw = dict(weights=bones_along(len(ss), slats))
        if bone.startswith("Flap"):
            ss = np.concatenate([[FLAP_HINGE + 0.0012], ss[1:]])
        for face, tag in ((1, "Up"), (-1, "Low")):
            m.add(w.skin(ss, yy, face, island=f"wing{tag}{n}", **kw))
        if bone not in (wing, tip):
            for v, o, end in ((yy[0], -side, ends[0]), (yy[-1], side, ends[-1])):
                m.add(w.rib(ss, v, (0, o, 0), bone=end, material="dark"))
    yy, owners = parted(y(SLAT_SPAN[0], SLAT_SPAN[1], 9), TIP_BREAK, wing, tip)
    m.add(w.hinge_arc(SLAT_HINGE, yy, 0.0, (1, 0, 0), 6, material="hinge", weights=bones_along(7, owners)))
    m.add(w.hinge_arc(SLAT_HINGE - 0.001, yy, 0.003, (-1, 0, 0), 6, material="dark", weights=bones_along(7, slats)))
    yy = y(*FLAP_SPAN, 5)
    m.add(w.hinge_arc(FLAP_HINGE, yy, 0.004, (-1, 0, 0), bone=wing, material="dark"))
    m.add(w.hinge_arc(FLAP_HINGE + 0.0012, yy, 0.0, (1, 0, 0), bone="Flaperon" + n, material="hinge"))
    m.add(w.rib(s(0, SLAT_HINGE), SLAT_SPAN[0], (0, side, 0), bone=wing, material="dark"))
    m.add(w.rib(s(0, SLAT_HINGE), SLAT_SPAN[1], (0, -side, 0), bone=tip, material="dark"))
    m.add(w.rib(s(FLAP_HINGE, 1), FLAP_SPAN[1], (0, -side, 0), bone=tip, material="dark"))
    m.add(w.rib(s(0, 1), k.SEMI_SPAN, (0, side, 0), bone=tip))
    # Tip rail with an instrument pod. The pod is a training store: it records the flight and carries nothing.
    h = float(k.wing_plane(k.SEMI_SPAN))
    c = (k.SEMI_SPAN + 0.035) * side
    if d.level < 2:
        m.add(*box((-1.52, c, h), (2.05, 0.075, 0.105), density=0.8, bone=tip))
        m.add(lathe((-0.495, c, h), (1, 0, 0), [(0, 0.05), (0.16, 0.0)], 4, density=0.8, bone=tip))
    r = 0.062
    nose = [(0.0, 0.0), (0.03, 0.022), (0.10, 0.040), (0.22, 0.055), (0.38, r), (2.62, r), (2.75, 0.045), (2.76, 0.0)]
    m.add(lathe((0.33, (k.SEMI_SPAN + 0.13) * side, h - 0.005), (-1, 0, 0), nose, d.n(14, 5), island=f"pod{n}", material="pod", bone=tip))
    # Position light in the leading edge of the tip.
    m.add(lathe((-0.86, (k.SEMI_SPAN - 0.035) * side, h + 0.004), (1, 0, 0), [(-0.05, 0.02), (0.0, 0.022), (0.03, 0.014), (0.045, 0.0)], 8,
                material="lightGreen" if side > 0 else "lightRed", density=0.6, bone=tip))


def fin_foil():
    return Foil((-1.79, 0, FIN_ROOT), (-1.79 - (FIN_TIP - FIN_ROOT) * FIN_LEAN, 0, FIN_TIP), (3.30, 1.10), (0.052, 0.040), (0, 1, 0))


def dorsal_foil():
    return Foil((-0.55, 0, 0.86), (-2.55, 0, 1.44), (2.6, 0.5), (0.030, 0.12), (0, 1, 0))


def stab_foil(side):
    drop = math.tan(math.radians(8))
    return Foil((-3.48, 1.012 * side, 0.044), (-5.04, 2.85 * side, 0.044 - 1.838 * drop), (2.27, 0.82), (0.047, 0.036), (0, 0, 1))


def add_tail(m, lofts, d):
    ss = np.array([0, .004, .02, .06, .14, .27, .42, .58, .75, .9, 1.0]) if d.level == 0 else (
        np.array([0, .02, .12, .4, .75, 1.0]) if d.level == 1 else np.array([0, .1, .5, 1.0]))
    for side in (1, -1):
        n = side_kw(side)
        stab = stab_foil(side)
        v = d.lin(0, 1, 6)
        for face, tag in ((1, "Up"), (-1, "Low")):
            m.add(stab.skin(ss, v, face, island=f"stab{tag}{n}", bone="Stabilator" + n))
        m.add(stab.rib(ss, 0.0, (0, -side, 0), bone="Stabilator" + n))
        m.add(stab.rib(ss, 1.0, (0, side, 0), bone="Stabilator" + n))
        if d.level < 2:
            m.add(tube((STAB_PIVOT_X, 0.93 * side, 0.046), (STAB_PIVOT_X, 1.05 * side, 0.04), 0.045, sides=10, material="metal",
                       bone="Stabilator" + n))
        # Ventral fin.
        out = np.array([0, 0.62 * side, -0.785])
        root = np.array([-3.10, 0.40 * side, -0.33])
        fin = Foil(root, root + np.array([-0.52, 0, 0]) + out * 0.46, (1.42, 0.92), (0.022, 0.018), (0, 0.785 * side, 0.62))
        for face, tag in ((1, "Out"), (-1, "In")):
            m.add(fin.skin(ss, d.lin(0, 1, 2), face, island=f"ventral{tag}{n}"))
        m.add(fin.rib(ss, 1.0, out))

    # Fin, rudder and their fairings.
    fin = fin_foil()
    hinge = RUDDER_HINGE
    s_all = np.unique(np.concatenate([ss, [hinge]]))
    front, back = s_all[s_all <= hinge + 1e-9], s_all[s_all >= hinge - 1e-9]
    v0, v1 = RUDDER_SPAN
    for face, tag in ((1, "R"), (-1, "L")):
        kw = dict(island=f"fin{tag}", bone="Fin")
        # The foot stays with the body when the fin breaks off.
        m.add(fin.skin(s_all, d.lin(0, v0, 2), face, island=f"fin{tag}"))
        m.add(fin.skin(front, d.lin(v0, v1, 6), face, **kw))
        m.add(fin.skin(s_all, d.lin(v1, 1, 2), face, **kw))
        m.add(fin.skin(np.concatenate([[hinge + 0.002], back[1:]]), d.lin(v0 + .004, v1 - .004, 5), face, island=f"fin{tag}", bone="Rudder"))
    m.add(fin.rib(s_all, 1.0, (0, 0, 1), bone="Fin"))
    vv = d.lin(v0, v1, 5)
    m.add(fin.hinge_arc(hinge, vv, 0.004, (-1, 0, 0), bone="Fin", material="dark"))
    m.add(fin.hinge_arc(hinge + 0.002, vv, 0.0, (1, 0, 0), bone="Rudder", material="hinge"))
    m.add(fin.rib(back, v0, (0, 0, 1), material="dark"))
    m.add(fin.rib(back, v1, (0, 0, -1), bone="Fin", material="dark"))
    m.add(fin.rib(back, v0 + .004, (0, 0, -1), bone="Rudder", material="dark"))
    m.add(fin.rib(back, v1 - .004, (0, 0, 1), bone="Rudder", material="dark"))
    # Dorsal fillet in front of the fin.
    dorsal = dorsal_foil()
    for face, tag in ((1, "R"), (-1, "L")):
        m.add(dorsal.skin(ss, d.lin(0, 1, 3), face, island=f"dorsal{tag}"))
    # Housing at the foot of the fin and the slim pod on its tip.
    sides = d.n(14, 6)
    house = [(0, 0.0), (0.25, 0.05), (0.7, 0.10), (1.3, 0.128), (2.35, 0.120), (2.50, 0.10), (2.505, 0.0)]
    m.add(lathe((-3.05, 0, 0.93), (-1, 0, 0), house, sides, island="house"))
    m.add(lathe((-5.55, 0, 0.93), (-1, 0, 0), [(0, 0.045), (0.02, 0.04), (0.035, 0.0)], 8, material="lightWhite", density=0.6))
    pod = [(0, 0.0), (0.05, 0.018), (0.16, 0.032), (0.40, 0.041), (1.20, 0.041), (1.34, 0.028), (1.345, 0.0)]
    m.add(lathe((-4.42, 0, FIN_TIP), (-1, 0, 0), pod, d.n(12, 5), island="tippod", material="pod", bone="Fin"))


def nozzle_weights(x):
    w = np.clip((-5.12 - x) / 0.88, 0, 1)
    return w


def add_nozzle(m, d):
    petals = 16
    sides = petals * (4 if d.level == 0 else 2 if d.level == 1 else 1)
    ang = np.linspace(0, 2 * math.pi, sides + 1)
    scallop = 0.5 - 0.5 * np.cos(petals * ang)

    def rings(rows, amount, **kw):
        pts, weights = [], []
        for x, r, a in rows:
            rr = r * (1 - 0.022 * scallop * a * amount)
            pts.append(np.stack([np.full_like(ang, x), np.sin(ang) * rr, AXIS_H + np.cos(ang) * rr], axis=1))
            w = float(nozzle_weights(x))
            weights += [(("Body", 1 - w), ("NozzleExit", w)) if 0 < w < 1 else (("NozzleExit" if w else "Body", 1.0),)] * len(ang)
        return Patch(np.array(pts), weights=weights, **kw)

    outer = [(-4.93, .588, 0), (-4.99, .592, 0), (-5.05, .586, 0), (-5.12, .578, .2), (-5.3, .555, .7), (-5.5, .518, 1), (-5.7, .470, 1), (-5.88, .418, 1), (-5.99, .384, 1)]
    if d.level == 2:
        outer = [outer[0], outer[3], outer[-1]]
    m.add(rings(outer, 1, island="nozzle", material="nozzle", facing=lambda c: c * [0, 1, 1] - [0, 0, AXIS_H]))
    lip = [(-5.99, .384, 1), (-6.0, .376, 1), (-5.99, .366, 1)]
    m.add(rings(lip, 1, material="nozzle", density=0.5, facing=(-1, 0, 0)))
    inner = [(-5.99, .366, 1), (-5.75, .352, 1), (-5.5, .335, .8), (-5.38, .33, .5), (-5.2, .37, .2), (-4.9, .46, 0), (-4.3, .49, 0), (-3.66, .49, 0)]
    if d.level == 2:
        inner = [inner[0], inner[4], inner[-1]]
    m.add(rings(inner, 1, island="burner", material="burner", density=0.6, facing=lambda c: [0, 0, AXIS_H] - c * [0, 1, 1]))
    # A little wider than the pipe: the two have different corners, and light would shine through the gaps between them.
    m.add(lathe((-3.7, 0, AXIS_H), (-1, 0, 0), [(0.0, .52), (0.001, .30), (0.05, .27), (0.06, .16), (0.02, .13), (0.16, 0.0)], d.n(28, 8),
                island="flameholder", material="flameholder"))


def add_tail_ring(m, lofts, d):
    """Closes the gap between the end of the body and the nozzle."""
    t = np.linspace(0, 1, d.n(12, 5) + 1)
    up, _ = lofts.upper([k.TAIL], t)
    low, _ = lofts.lower([k.TAIL], t)
    for side in (1, -1):
        for edge in (up[0], low[0]):
            e = on(edge, side)
            v = (e - [k.TAIL, 0, AXIS_H]) * [0, 1, 1]
            r = np.linalg.norm(v, axis=1, keepdims=True)
            m.add(Patch(np.stack([e, [k.TAIL + 0.02, 0, AXIS_H] + v / r * 0.55]), material="dark", density=0.4, facing=(-1, 0, 0)))


def add_brakes(m, d):
    for side in (1, -1):
        n = side_kw(side)
        x = d.lin(k.SHELF_END - 0.004, -5.70, 5)
        h0 = float(k.edge_height(k.SHELF_END))
        f = (x - x[0]) / (x[-1] - x[0])
        y_out = 0.985 - 0.03 * f
        r = np.interp(x, [-5.99, -5.5, -5.05, -4.6], [.40, .535, .60, .63])
        y_in = r + 0.022
        for up, tag in ((1, "Up"), (-1, "Low")):
            j = np.linspace(0, 1, 4)
            y = y_in[:, None] * (1 - j) + y_out[:, None] * j
            thick = 0.075 * (1 - f) ** 0.8 + 0.010
            edge = np.array([0.75, 1, 1, 0.72])
            outer = np.stack([np.repeat(x[:, None], 4, 1), y * side, h0 + up * thick[:, None] * edge], axis=-1)
            inner = np.stack([np.repeat(x[:, None], 4, 1), y * side, np.full_like(y, h0 + up * 0.003)], axis=-1)
            m.add(*slab(outer, inner, (0, 0, up), material_in="brake", island=f"brake{tag}{n}", bone=f"Brake{tag}{n}"))


def add_details(m, d):
    if d.level == 2:
        return
    m.add(lathe((7.93, 0, -0.14), (1, 0, 0), [(0, 0.028), (0.10, 0.020), (0.12, 0.014), (0.62, 0.009), (0.67, 0.003), (0.675, 0.0)], 8,
                material="metal", density=0.6, bone="Nose"))
    for side in (1, -1):
        m.add(lathe((6.72, 0.30 * side, -0.16), (0.12, side, -0.05), [(0, 0.022), (0.05, 0.016), (0.11, 0.004), (0.112, 0)], 8, material="metal", density=0.6,
                    bone="Nose"))
    for x, h, up, chord, tall in ((1.05, 1.24, 1, 0.26, 0.16), (-0.2, -0.955, -1, 0.24, 0.13), (5.75, -0.51, -1, 0.17, 0.09)):
        a = Foil((x, 0, h), (x - 0.10, 0, h + up * tall), (chord, chord * 0.6), (0.09, 0.08), (0, 1, 0))
        s, bone = np.array([0, .05, .3, .7, 1.0]), "Nose" if x > NOSE_BREAK else "Body"
        for face in (1, -1):
            m.add(a.skin(s, np.array([0, 1.0]), face, material="dark", density=0.6, bone=bone))
        m.add(a.rib(s, 1.0, (0, 0, up), material="dark", bone=bone))
    # Arrester hook.
    m.add(tube((-3.35, 0, -0.60), (-4.86, 0, -0.49), 0.032, 0.026, 8, material="metal", density=0.5))
    m.add(*box((-4.90, 0, -0.50), (0.10, 0.09, 0.07), material="metal", density=0.5))
    # Anti-collision lights.
    m.add(lathe((-0.35, 0, 1.108), (0, 0, 1), [(0, 0.045), (0.03, 0.04), (0.05, 0.02), (0.055, 0)], 10, material="lightBeacon", density=0.6))
    m.add(lathe((0.6, 0, -0.985), (0, 0, -1), [(0, 0.045), (0.03, 0.04), (0.05, 0.02), (0.055, 0)], 10, material="lightBeacon", density=0.6))


def torn(m, d, edge, ahead, bone, seed):
    """Scraps of skin that stick out of a break. `edge` is the closed outline of the section there and `ahead` the outline as far
    beyond it as the longest scrap reaches. They stay inside the neighbouring part as long as the aircraft is whole."""
    if d.level:
        return
    random = np.random.default_rng(seed)
    along = arclength(edge)
    steps = max(8, int(along[-1] / 0.1))
    t = np.linspace(0, along[-1], steps + 1)
    foot, far = (np.stack([np.interp(t, along, q[:, i]) for i in range(3)], axis=1) for q in (edge, ahead))
    share = random.uniform(0, 1, steps + 1) ** 2
    share[-1] = share[0]
    _, high, wide = np.sort(np.ptp(edge, axis=0))
    # A wing or a fin is bent towards its own middle plane, a fuselage towards its axis.
    inwards = (foot[::-1] - foot) / 2 if high < 0.2 * wide else edge.mean(axis=0) - foot
    room = np.maximum(np.linalg.norm(inwards, axis=1), 1e-6)
    inwards /= room[:, None]
    foot = foot + inwards * np.minimum(0.004, room * 0.3)[:, None]
    length = np.linalg.norm(far - foot, axis=1) * share
    tips = foot + (far - foot) * share[:, None] + inwards * np.minimum(random.uniform(0.05, 0.3, steps + 1) * length, room * 0.8)[:, None]
    for flip in (False, True):
        m.add(Patch(np.stack([foot, tips]), material="break", bone=bone, flip=flip))


def add_breaks(m, lofts, d):
    """Closes both sides of every place where the aircraft can break. They stay last: the texture is packed by the order of the others."""
    rib = dict(material="break")
    # Flaps, slats and the rudder have ribs of their own, and nothing may stand in the gaps where they move.
    box_root = np.array([0, .01, .04, .1, .2, .35, .55, .70, FLAP_HINGE])
    box_tip = np.array([SLAT_HINGE, .20, .28, .37, .49, .61, .73, FLAP_HINGE])

    def outline(foil, s, v):
        v = np.full_like(s, v)
        return np.concatenate([foil.point(s, v, 1), foil.point(s[::-1], v, -1)])

    for side in (1, -1):
        n = side_kw(side)
        w = WingFoil(side)
        out, back = (0, side, 0), (0, -side, 0)
        m.add(w.rib(np.append(box_root, [.9, 1]), WING_BREAK + 0.003, out, **rib), w.rib(box_root, 1.17, back, bone="Wing" + n, **rib))
        m.add(w.rib(box_tip, TIP_BREAK, out, bone="Wing" + n, **rib), w.rib(box_tip, TIP_BREAK, back, bone="WingTip" + n, **rib))
        yy, slats = slat_stations(d, n)
        cut, front = yy[slats.index("SlatTip" + n)], np.array([0, .01, .03, .07, .11, SLAT_HINGE - 0.001])
        m.add(w.rib(front, cut, out, bone="Slat" + n, **rib), w.rib(front, cut, back, bone="SlatTip" + n, **rib))
        for y, s, reach, inner, outer, seed in ((WING_BREAK, box_root[1:-1], 0.20, "Body", "Wing" + n, 11),
                                                (TIP_BREAK, box_tip[1:-1], 0.13, "Wing" + n, "WingTip" + n, 23)):
            torn(m, d, outline(w, s, y), outline(w, s, y + reach), inner, seed + side)
            torn(m, d, outline(w, s, y), outline(w, s, y - reach), outer, seed + 5 + side)
            # Ends of the spars.
            for i, share in enumerate((0.27, 0.47, 0.68) if d.level == 0 else ()):
                tall = float(w.half(share, y)) * 1.5
                for bone, way, grow in ((inner, side, 0.8), (outer, -side, 0.55)):
                    long = reach * grow * (1.35 - 0.3 * i)
                    m.add(*box(w.mid(share, y) + [0, way * long / 2, 0], (0.035, long, tall), material="spar", bone=bone))

    def nose(x):
        t = np.linspace(0, 1, d.n(16, 6) + 1)
        return lofts.upper([x], t)[0][0], lofts.lower([x], t, belly=True)[0][0][::-1]

    def round_nose(x):
        top, low = nose(x)
        return np.concatenate([top, low[::-1][1:], on(low, -1)[1:], on(top[::-1], -1)[1:]])

    for side in (1, -1):
        section = np.stack([on(q, side) for q in nose(NOSE_BREAK)])
        m.add(Patch(section, facing=(1, 0, 0), **rib), Patch(section, facing=(-1, 0, 0), bone="Nose", **rib))
    torn(m, d, round_nose(NOSE_BREAK), round_nose(NOSE_BREAK + 0.16), "Body", 41)
    torn(m, d, round_nose(NOSE_BREAK), round_nose(NOSE_BREAK - 0.10), "Nose", 42)
    fin = fin_foil()
    m.add(dorsal_foil().rib(np.array([0, .02, .1, .3, .6, 1.0]), 1.0, (0, 0, 1), **rib))
    s = np.array([0, .01, .05, .14, .3, .5, .68, RUDDER_HINGE])
    m.add(fin.rib(s, FIN_BREAK, (0, 0, 1), **rib), fin.rib(s, FIN_BREAK, (0, 0, -1), bone="Fin", **rib))
    torn(m, d, outline(fin, s[1:-1], FIN_BREAK), outline(fin, s[1:-1], FIN_BREAK + 0.06), "Body", 51)
    torn(m, d, outline(fin, s[1:-1], FIN_BREAK), outline(fin, s[1:-1], FIN_BREAK - 0.04), "Fin", 52)


def check_breaks(lofts):
    """Fails when a scrap or a spar reaches through the skin of the whole aircraft. Returns the least room, in metres."""
    m = Model()
    add_breaks(m, lofts, Detail(0))
    p = np.concatenate([q.p.reshape(-1, 3) for q in m.patches])
    x, y, h = p[:, 0], np.abs(p[:, 1]), p[:, 2]
    room = np.full(len(p), -np.inf)
    wing = y > k.WING_ROOT
    share = (k.leading_edge(y) - x) / k.chord(y)
    up, low = k.wing_surface(share, y)
    room[wing] = np.minimum(up - h, h - low)[wing]
    for foil in (fin_foil(), dorsal_foil()):
        v = (h - foil.root[2]) / (foil.tip[2] - foil.root[2])
        ahead = foil.mid(np.zeros_like(v), v)[:, 0]
        s = (ahead - x) / foil.chord(v)
        on_it = (s > -1e-6) & (s < 1 + 1e-6) & (v > -1e-6) & (v < 1 + 1e-6) & ~wing
        room[on_it] = np.maximum(room, foil.half(np.clip(s, 0, 1), np.clip(v, 0, 1)) - y)[on_it]
    for i in np.nonzero(room < 0)[0]:
        room[i] = max(room[i], -float(k.section_distance(x[i], y[i:i + 1], h[i:i + 1])[0]))
    worst = int(np.argmin(room))
    assert room[worst] > -0.002, f"a break sticks out by {-room[worst]:.3f} m at {p[worst].round(2)}"
    return room[worst]
