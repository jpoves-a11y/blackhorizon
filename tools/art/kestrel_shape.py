"""Outer shape of the AF-7 Kestrel as functions, in aircraft axes (x forward, y right, h up, metres from the CG).

Each cross-section is the smooth union of simple 2D shapes: forebody, spine, intake trunk, strake, wing root and
tail shelf. That gives a blended body without any manual sculpting, and every number below can be changed.
"""
import math

import numpy as np

from meshkit import pchip, resample

NOSE, TAIL = 8.0, -4.95
WING_ROOT = 1.2
SEMI_SPAN = 4.572
TAN_LE = math.tan(math.radians(36.0))
ROOT_CHORD, TIP_CHORD = 4.9, 1.2
WING_APEX = 2.45

# station:              8.00   7.70   7.00   6.00   5.35   4.60   4.00   3.00   2.30   1.00   0.00  -1.00  -2.00  -3.00  -4.00  -4.95
_X = [8.00, 7.70, 7.00, 6.00, 5.35, 4.60, 4.00, 3.00, 2.30, 1.00, 0.00, -1.00, -2.00, -3.00, -4.00, -4.95]
body_half = pchip(_X, [0.0, .095, .245, .405, .475, .53, .56, .62, .66, .70, .71, .71, .69, .655, .615, .585])
body_top = pchip(_X, [-.14, -.055, .115, .335, .455, .56, .62, .655, .665, .69, .70, .71, .73, .745, .75, .735])
body_bottom = pchip(_X, [-.14, -.225, -.375, -.485, -.495, -.43, -.385, -.36, -.35, -.34, -.33, -.33, -.36, -.40, -.43, -.435])
body_power = pchip([8, 6, 4.6, 2, -1, -3, -4.95], [2.0, 2.1, 2.35, 2.5, 2.5, 2.2, 2.0])
edge_height = pchip([8, 6.5, 5, 3, 1.6, -2.4, -4.95], [-.14, -.07, .0, .05, .07, .05, .10])
edge_half = pchip([8, 7.7, 7, 6, 5.35, 4.6, 4.0, 3.4, 2.8, 2.2, 1.86, 1.6], [.001, .10, .258, .43, .51, .595, .665, .755, .875, 1.03, 1.135, WING_ROOT])
shelf_half = pchip([1.6, -2.35, -2.8, -3.4, -4.6], [WING_ROOT, WING_ROOT, 1.12, 1.03, 0.985])
shelf_thick = pchip([1.6, -0.5, -2.35, -3.4, -4.6], [.0, .02, .075, .085, .075])
SHELF_END = -4.6

spine_half = pchip([2.3, 1.5, .5, -1, -2.5, -4, -4.95], [.47, .435, .375, .315, .27, .24, .22])
spine_top = pchip([2.3, 1.5, .5, -1, -2.5, -4, -4.95], [1.36, 1.315, 1.205, 1.035, .925, .85, .79])
trunk_center = pchip([4.6, 3, 2, .5, -1, -2, -3.2, -4.4], [-.725, -.705, -.66, -.50, -.38, -.25, -.03, .15])
trunk_half = pchip([4.6, 3, 2, .5, -1, -2, -3.2, -4.4], [.50, .565, .625, .675, .68, .665, .635, .60])
trunk_high = pchip([4.6, 3, 2, .5, -1, -2, -3.2, -4.4], [.225, .29, .36, .50, .56, .555, .59, .60])
trunk_power = pchip([4.6, 3, 1, -1, -3, -4.4], [3.4, 3.4, 3.0, 2.7, 2.2, 2.0])
TRUNK_START = 2.42

canopy_top = pchip([5.35, 5.1, 4.8, 4.5, 4.2, 3.9, 3.5, 3.1, 2.7, 2.3], [.455, .74, 1.03, 1.255, 1.405, 1.485, 1.52, 1.505, 1.445, 1.36])
CANOPY_FRONT, CANOPY_REAR, CANOPY_WIDE = 5.35, 2.3, 3.75
SILL = 0.47


def sill_half(x):
    """Half width of the cockpit opening."""
    x = np.asarray(x, float)
    front = SILL * np.sqrt(np.clip(1 - (np.clip(x - CANOPY_WIDE, 0, None) / (CANOPY_FRONT - CANOPY_WIDE)) ** 2, 0, 1))
    return np.where(x > CANOPY_WIDE, front, SILL - 0.012 * np.clip(CANOPY_WIDE - x, 0, None))


def leading_edge(y):
    return WING_APEX - TAN_LE * y


def chord(y):
    return ROOT_CHORD + (TIP_CHORD - ROOT_CHORD) * y / SEMI_SPAN


def wing_plane(y):
    return edge_height(1.0) - 0.006 * (y - WING_ROOT)


def foil(s, thickness=0.042, camber=0.006):
    """Upper and lower surface of a thin section at chord fraction s, in chords."""
    s = np.clip(s, 0, 1)
    half = 5 * thickness * (0.2969 * np.sqrt(s) - 0.1260 * s - 0.3516 * s ** 2 + 0.2843 * s ** 3 - 0.1036 * s ** 4)
    half = half + 0.0004 * np.minimum(1, np.minimum(s, 1 - s) / 0.01)
    mid = 4 * camber * s * (1 - s)
    return mid + half, mid - half


def wing_surface(s, y):
    up, low = foil(s)
    c = chord(y)
    return wing_plane(y) + up * c, wing_plane(y) + low * c


def _smin(a, b, k):
    h = np.clip(k - np.abs(a - b), 0, None) / k
    return np.minimum(a, b) - h * h * k * 0.25


def _oval(y, h, half, top, bottom, power):
    """Approximate distance to a superellipse with different upper and lower heights."""
    c = (top + bottom) / 2
    b = np.maximum((top - bottom) / 2, 1e-4)
    a = np.maximum(half, 1e-4)
    u, v = np.abs(y) / a + 1e-9, np.abs(h - c) / b + 1e-9
    f = (u ** power + v ** power) ** (1 / power)
    gu = (u / f) ** (power - 1) / a
    gv = (v / f) ** (power - 1) / b
    return (f - 1) / np.sqrt(gu * gu + gv * gv)


def section_distance(x, y, h, trunk=True):
    """Signed distance (approximate) from a point to the body section at station x."""
    d = _oval(y, h, body_half(x), body_top(x), body_bottom(x), body_power(x))
    if x < 2.3:
        base = body_top(x) - 0.12
        top = spine_top(x)
        d = _smin(d, _oval(y, h, spine_half(x), top, 2 * base - top, 2.1), 0.34)
    if trunk and x < TRUNK_START:
        c, b = trunk_center(x), trunk_high(x)
        blend = 0.04 + 0.36 * float(np.clip((TRUNK_START - x) / 1.6, 0, 1)) ** 0.7
        d = _smin(d, _oval(y, h, trunk_half(x), c + b, c - b, trunk_power(x)), blend)
    he = edge_height(x)
    if x > 1.6:
        slope = math.radians(9.0 + 5 * float(np.clip((x - 4.5) / 2, 0, 1)))
        wedge = np.abs(h - he) * math.cos(slope) - (edge_half(x) - y) * math.sin(slope) - 0.011
        d = _smin(d, wedge, 0.03 + 0.20 * float(np.clip((6.5 - x) / 3, 0, 1)))
    elif x > SHELF_END:
        s = (leading_edge(y) - x) / chord(y)
        up, low = wing_surface(s, y)
        inside = (s >= 0) & (s <= 1)
        up, low = np.where(inside, up, wing_plane(y)), np.where(inside, low, wing_plane(y))
        d = _smin(d, np.maximum(h - up, low - h), 0.24)
        t = shelf_thick(x)
        if t > 0.004:
            q = np.maximum(np.abs(h - he) - t, y - shelf_half(x) - 0.2)
            d = _smin(d, q, 0.10)
    return d


def edge_limit(x):
    if x > 1.6:
        return float(edge_half(x))
    if x > SHELF_END:
        return float(shelf_half(x))
    return None


def contour(x, trunk=True, rays=480):
    """Upper and lower outline of the right half as (y, h) polylines: top centre to edge, edge to bottom centre."""
    he = float(edge_height(x))
    ang = np.concatenate([np.linspace(90, 12, rays // 3, endpoint=False), np.linspace(12, -12, rays // 3, endpoint=False),
                          np.linspace(-12, -90, rays // 3)])
    ang = np.radians(ang)
    limit = edge_limit(x)

    def inside(r):
        y = np.cos(ang)[:, None] * r
        d = section_distance(x, y, he + np.sin(ang)[:, None] * r, trunk)
        return d if limit is None else np.maximum(d, y - limit)

    # Walk inwards along every ray to the first point inside, then refine that interval twice.
    outer, inner = np.full(len(ang), 1.75), np.zeros(len(ang))
    rows = np.arange(len(ang))
    for count in (90, 14, 14):
        f = np.linspace(0, 1, count)[None, :]
        r = outer[:, None] + (inner - outer)[:, None] * f
        d = inside(r)
        first = np.clip(np.argmax(d <= 0, axis=1), 1, None)
        outer, inner = r[rows, first - 1], r[rows, first]
    d0, d1 = d[rows, first - 1], d[rows, first]
    t = np.clip(d0 / np.where(np.abs(d0 - d1) < 1e-12, 1, d0 - d1), 0, 1)
    rad = outer + (inner - outer) * t
    pts = np.stack([np.cos(ang) * rad, he + np.sin(ang) * rad], axis=1)
    if limit is None or limit < 0.02:
        k = int(np.argmin(np.abs(ang)))
        return pts[:k + 1], pts[k:]
    # Exact corner points where the outline meets the edge plane.
    hs = np.linspace(-0.6, 0.6, 1600)
    line = section_distance(x, np.full_like(hs, limit - 1e-4), he + hs, trunk)
    ok = np.where(line <= 0)[0]
    if len(ok) == 0:
        up = low = np.array([limit, he])
    else:
        up, low = np.array([limit, he + hs[ok[-1]]]), np.array([limit, he + hs[ok[0]]])
    a_up, a_low = math.atan2(up[1] - he, limit), math.atan2(low[1] - he, limit)
    upper = np.vstack([pts[ang > a_up + 1e-4], up])
    lower = np.vstack([low, pts[ang < a_low - 1e-4]])
    return upper, lower


class Body:
    """The blended body tabulated on dense stations, then sampled anywhere.

    upper(x, t): t = 0 top centre, SILL_T cockpit sill, 1 edge.   lower(x, t): t = 0 edge, 1 bottom centre.
    """
    SILL_T = 0.4

    def __init__(self, step=0.025, samples=161):
        self.t = np.linspace(0, 1, samples)
        xs = np.arange(NOSE, TAIL - 1e-9, -step)
        # Stations right before and after every jump keep steps sharp.
        jumps = [TRUNK_START, SHELF_END, 1.6]
        xs = np.unique(np.concatenate([xs, [TAIL], *[[j - 1e-4, j + 1e-4] for j in jumps]]))[::-1]
        up, low, belly = [], [], []
        for x in xs:
            u, l = contour(x)
            up.append(self._upper(x, u))
            low.append(resample(l, self.t))
            belly.append(resample(contour(x, trunk=False)[1], self.t) if x > TRUNK_START - 0.4 else low[-1])
        self.x = xs
        self._up, self._low, self._belly = np.array(up), np.array(low), np.array(belly)

    def _upper(self, x, line):
        target = float(sill_half(np.clip(x, CANOPY_REAR, CANOPY_FRONT - 0.02)))
        if x > CANOPY_FRONT - 0.02:
            target = float(np.interp(x, [CANOPY_FRONT - 0.02, 5.8, NOSE], [target, 0.17, 0.0]))
        elif x < CANOPY_REAR:
            target = float(np.interp(x, [TAIL, -2, 0, CANOPY_REAR], [0.24, 0.30, 0.42, target]))
        limit = 0.5 * line[-1, 0]
        target = min(target, limit) if x > CANOPY_FRONT else min(target, line[-1, 0] * 0.95)
        s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
        k = int(np.argmax(line[:, 0] >= target))
        if k == 0:
            at = 0.0
        else:
            f = (target - line[k - 1, 0]) / max(line[k, 0] - line[k - 1, 0], 1e-9)
            at = s[k - 1] + f * (s[k] - s[k - 1])
        want = np.where(self.t <= self.SILL_T, self.t / self.SILL_T * at,
                        at + (self.t - self.SILL_T) / (1 - self.SILL_T) * (s[-1] - at))
        return np.stack([np.interp(want, s, line[:, 0]), np.interp(want, s, line[:, 1])], axis=1)

    def _sample(self, table, x, t):
        x, t = np.broadcast_arrays(np.asarray(x, float), np.asarray(t, float))
        xs = self.x[::-1]
        i = np.clip(np.searchsorted(xs, x) - 1, 0, len(xs) - 2)
        fx = np.clip((x - xs[i]) / (xs[i + 1] - xs[i]), 0, 1)
        i0, i1 = len(xs) - 1 - i, len(xs) - 2 - i
        ft = np.clip(t, 0, 1) * (len(self.t) - 1)
        j = np.clip(ft.astype(int), 0, len(self.t) - 2)
        ft = ft - j
        def at(k):
            return table[k, j] * (1 - ft)[..., None] + table[k, j + 1] * ft[..., None]
        yh = at(i0) * (1 - fx)[..., None] + at(i1) * fx[..., None]
        return np.concatenate([x[..., None], yh], axis=-1)

    def upper(self, x, t):
        return self._sample(self._up, x, t)

    def lower(self, x, t):
        return self._sample(self._low, x, t)

    def belly(self, x, t):
        return self._sample(self._belly, x, t)


def trunk_ring(x, n, scale=1.0, inset=0.0):
    """Closed outline of the intake trunk at a station, starting at the top and going round by the right side."""
    a, b = float(trunk_half(x)) * scale - inset, float(trunk_high(x)) * scale - inset
    p = float(trunk_power(x))
    ang = np.linspace(0, 2 * np.pi, 721)
    c, s = np.cos(ang), np.sin(ang)
    pts = np.stack([a * np.sign(s) * np.abs(s) ** (2 / p), float(trunk_center(x)) + b * np.sign(c) * np.abs(c) ** (2 / p)], axis=1)
    return resample(pts, np.linspace(0, 1, n))
