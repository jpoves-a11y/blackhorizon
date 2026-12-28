"""Buildings, vehicles and landmarks of Calder Point and its coast.

Every prop is one mesh that shares one material: the surface comes from a texture array (`surface_tiles.py`).
Vertex colour rgb is a tint with baked contact shading, vertex colour alpha is the number of the surface.
Axes as for the aircraft: x to the front of the building, y to its right, h up, origin on the ground. The front faces the heading
of the prop in `AirfieldLayout`.
"""
import math

import numpy as np

import surface_tiles
from meshkit import Model, Patch, lathe, tube

UP = np.array([0, 0, 1.0])
WHITE = (1.0, 1.0, 1.0)
SIDES = {"front": ((1, 0, 0), (0, -1, 0)), "back": ((-1, 0, 0), (0, 1, 0)), "right": ((0, 1, 0), (1, 0, 0)), "left": ((0, -1, 0), (-1, 0, 0))}


def surface(tile, tint=WHITE, shade=False):
    """Name of a material: tile, tint, and whether the foot of the part gets contact shading."""
    return f"{tile}|{tint[0]:.3f},{tint[1]:.3f},{tint[2]:.3f}|{int(shade)}"


class Prop(Model):
    """Adds textured building parts. Sizes in metres; u and v are repeats of the surface."""

    def quad(self, center, right, up, width, height, tile, tint=WHITE, shade=False, u0=None, v0=None):
        """A rectangle seen from outside; `u0`/`v0` give the surface position of its lower left corner."""
        c, r, u = (np.asarray(v, float) for v in (center, right, up))
        tw, th = surface_tiles.TILES[tile]
        rows = [0.0, 1.0]
        if shade and height > 3:
            rows = [0.0, 1.4 / height, 1.0]
        a, b = np.meshgrid([0.0, 1.0], rows, indexing="ij")
        p = c + r * ((a - .5) * width)[..., None] + u * ((b - .5) * height)[..., None]
        uv = np.stack([((0 if u0 is None else u0) + a * width) / tw, ((0 if v0 is None else v0) + b * height) / th], axis=-1)
        # Out of the wall: these axes are left-handed, so it is up x right.
        self.add(Patch(p, uv=uv, uv_exact=True, facing=np.cross(u, r), material=surface(tile, tint, shade)))

    def wall(self, side, distance, left, right, bottom, top, tile, tint=WHITE, shade=True, fit=False, **kw):
        """A wall on one side of the prop, from `left` to `right` as seen from outside, `distance` from the centre."""
        n, r = (np.asarray(v, float) for v in SIDES[side])
        width, height = right - left, top - bottom
        if fit:
            # Whole repeats, so that windows are never cut.
            tw, th = surface_tiles.TILES[tile]
            self.fitted(n * distance + r * (left + right) / 2 + UP * (bottom + top) / 2, r, UP, width, height, tile, max(1, round(width / tw)),
                        max(1, round(height / th)), tint, shade)
        else:
            self.quad(n * distance + r * (left + right) / 2 + UP * (bottom + top) / 2, r, UP, width, height, tile, tint, shade, **kw)

    def fitted(self, center, right, up, width, height, tile, nu, nv, tint=WHITE, shade=False):
        c, r, u = (np.asarray(v, float) for v in (center, right, up))
        rows = [0.0, 1.4 / height, 1.0] if shade and height > 3 else [0.0, 1.0]
        a, b = np.meshgrid([0.0, 1.0], rows, indexing="ij")
        p = c + r * ((a - .5) * width)[..., None] + u * ((b - .5) * height)[..., None]
        self.add(Patch(p, uv=np.stack([a * nu, b * nv], axis=-1), uv_exact=True, facing=np.cross(u, r), material=surface(tile, tint, shade)))

    def block(self, x0, x1, y0, y1, h0, h1, tile, roof="roofing", tint=WHITE, roof_tint=WHITE, fit=False, bottom=False, sides="fblr", shade=True):
        """A box. x runs to the front, y to the right-hand side as seen by somebody looking out of the front."""
        for key, side, distance, left, right in (("f", "front", x1, -y1, -y0), ("b", "back", -x0, y0, y1), ("r", "right", y1, x0, x1), ("l", "left", -y0, -x1, -x0)):
            if key in sides:
                self.wall(side, distance, left, right, h0, h1, tile, tint, shade and h0 < .5, fit)
        if roof:
            self.quad(((x0 + x1) / 2, (y0 + y1) / 2, h1), (0, 1, 0), (1, 0, 0), y1 - y0, x1 - x0, roof, roof_tint)
        if bottom:
            self.quad(((x0 + x1) / 2, (y0 + y1) / 2, h0), (0, -1, 0), (1, 0, 0), y1 - y0, x1 - x0, tile, tint)

    def grid(self, points, tile, facing, tint=WHITE, shade=False):
        """A curved surface; u along the second index, v along the first."""
        p = np.asarray(points, float)
        tw, th = surface_tiles.TILES[tile]
        across = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p[0], axis=0), axis=1))]) / tw
        along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p[:, 0], axis=0), axis=1))]) / th
        v, u = np.meshgrid(along, across, indexing="ij")
        q = Patch(p, uv=np.stack([u, v], axis=-1), uv_exact=True, facing=facing, material=surface(tile, tint, shade))
        self.add(upright(q))

    def turned(self, origin, profile, tile, sides=16, tint=WHITE, repeat=None, axis=(0, 0, 1), shade=False):
        """A solid of revolution from (height, radius) points."""
        q = lathe(origin, axis, profile, sides, material=surface(tile, tint, shade), uv_exact=True)
        tw, th = surface_tiles.TILES[tile]
        q.uv = q.uv[..., ::-1].copy()
        around = q.uv[0, -1, 0]
        q.uv[..., 0] *= (repeat if repeat else max(1, round(around / tw))) / around
        q.uv[..., 1] /= th
        a = np.asarray(axis, float)
        o = np.asarray(origin, float)

        def outside(c):
            d = c - o
            return d - (d @ a)[..., None] * a + 1e-6 * a
        flat = all(abs(r) < 1e-9 or i == 0 for i, (_, r) in enumerate(profile))
        n = q.face_normals()
        f = outside(q.centers()) if not flat else a
        q.flip = float((n * f).sum()) < 0
        self.add(upright(q))

    def rod(self, p0, p1, r, tile="metal", tint=WHITE, sides=6, r1=None):
        q = tube(p0, p1, r, r1, sides, material=surface(tile, tint), uv_exact=True)
        q.uv = q.uv[..., ::-1] / surface_tiles.TILES[tile][0]
        mid = (np.asarray(p0, float) + np.asarray(p1, float)) / 2
        a = np.asarray(p1, float) - np.asarray(p0, float)
        a /= np.linalg.norm(a)

        def outside(c):
            d = c - mid
            return d - (d @ a)[..., None] * a
        q.flip = float((q.face_normals() * outside(q.centers())).sum()) < 0
        self.add(upright(q))


def upright(q):
    """Mirrors the texture of a patch whose outside shows it back to front."""
    p = q.uv
    d1, d2 = p[1:, 1:] - p[:-1, :-1], p[:-1, 1:] - p[1:, :-1]
    area = (d1[..., 0] * d2[..., 1] - d1[..., 1] * d2[..., 0]).sum() * (-1 if q.flip else 1)
    if area < 0:
        q.uv = q.uv * [-1, 1]
    return q


def arch(width, height, spring, n):
    """Half-ellipse from the left foot over the top to the right foot: (y, h) points."""
    a = np.linspace(math.pi, 0, n + 1)
    pts = np.stack([np.cos(a) * width / 2, spring + np.sin(a) * (height - spring)], axis=1)
    return np.vstack([[[-width / 2, 0]], pts, [[width / 2, 0]]]) if spring > 0 else pts


def doors(m, x, width, height, open_fraction, leaves, tint, tile="hangardoor"):
    """Sliding doors on two rails in front of the opening, stacked to both sides."""
    leaf = width / leaves
    for i in range(leaves):
        closed = -width / 2 + leaf * (i + .5)
        side = -1 if closed < 0 else 1
        limit = width / 2 - leaf / 2
        y = closed + side * open_fraction * width / 2
        y = side * min(abs(y), limit + leaf * .9)
        rail = .35 * (i % 3) + .2
        m.block(x + rail, x + rail + .25, y - leaf / 2 - .12, y + leaf / 2 + .12, .02, height, tile, None, tint, shade=True)
    m.block(x, x + 1.4, -width / 2 - leaf, width / 2 + leaf, height, height + .7, "metal", "metal", (.55, .58, .60), (.55, .58, .60), bottom=True)
    m.quad((x + .7, 0, .03), (0, 1, 0), (1, 0, 0), width + 2 * leaf, 1.5, "metal", (.42, .43, .44))


def hangar():
    m = Prop()
    w, d, h, spring = 62.0, 52.0, 17.0, 7.0
    outline = arch(w, h, spring, 12)
    x = np.array([-d / 2, d / 2])
    m.grid([[(xx, y, z) for y, z in outline] for xx in x], "corrugated", lambda c: c - [0, 0, 2.0], (.80, .86, .88), True)
    # End walls: a strip under the arch for every segment, front with an opening.
    door_w, door_h = 44.0, 11.5
    for s, sign in (("back", -1), ("front", 1)):
        for (y0, h0), (y1, h1) in zip(outline[1:-2], outline[2:-1]):
            low = door_h if sign > 0 and max(abs(y0), abs(y1)) < door_w / 2 + 6 else 0.0
            gable(m, sign * d / 2, y0, y1, low, h0, h1, sign)
    cut = door_w / 2 + 6
    for side in (1, -1):
        m.wall("front", d / 2, *sorted((side * door_w / 2, side * cut)), 0, door_h, "corrugated", (.72, .78, .80))
    # Interior: floor, walls and lamps seen through the open doors.
    t = 1.0
    inner = arch(w - 1, h - .7, spring, 12)
    m.grid([[(xx, y, z) for y, z in inner] for xx in (x + [.4, -.4])], "interior", lambda c: [0, 0, 4.0] - c)
    m.quad((0, 0, .04), (0, 1, 0), (1, 0, 0), w - 1, d - 1, "concrete", (.72, .74, .74))
    m.wall("front", -d / 2 + .5, -w / 2 + .5, w / 2 - .5, 0, h - 2, "interior", shade=False)
    doors(m, d / 2, door_w, door_h, .78, 6, (.62, .72, .78))
    m.wall("front", d / 2 + .06, -7, 7, 12.6, 14.4, "stripes")
    for y in (-18, 0, 18):
        m.block(-6, 6, y - 1.5, y + 1.5, h - 2.4 - (2.6 if y else 0), h + .9 - (2.6 if y else 0), "metal", "roofing", (.7, .72, .73))
    m.block(-16, 6, w / 2, w / 2 + 7, 0, 4.2, "ribbon", fit=True)
    for y in (-26, 26):
        m.block(d / 2 + .1, d / 2 + .7, y - .5, y + .5, 9.8, 10.3, "lamp", "metal")
    return m


def gable(m, x, y0, y1, low, h0, h1, sign, tile="corrugated", tint=(.72, .78, .80)):
    """A vertical strip of an end wall under a sloping edge."""
    tw, th = surface_tiles.TILES[tile]
    lo0, lo1 = min(low, h0), min(low, h1)
    p = np.array([[(x, y0, lo0), (x, y0, h0)], [(x, y1, lo1), (x, y1, h1)]], float)
    s = -1 if sign > 0 else 1
    uv = np.array([[(s * y0 / tw, lo0 / th), (s * y0 / tw, h0 / th)], [(s * y1 / tw, lo1 / th), (s * y1 / tw, h1 / th)]])
    m.add(Patch(p, uv=uv, uv_exact=True, facing=(sign, 0, 0), material=surface(tile, tint, low == 0)))


def maintenance_hangar():
    m = Prop()
    w, d, h = 84.0, 64.0, 18.2
    grey, dark = (.88, .92, .94), (.55, .62, .68)
    m.block(-d / 2, d / 2, -w / 2, w / 2, 0, h - 3, "corrugated", None, grey, sides="blr")
    m.wall("front", d / 2, -w / 2, -30, 0, h - 3, "corrugated", grey)
    m.wall("front", d / 2, 30, w / 2, 0, h - 3, "corrugated", grey)
    m.wall("front", d / 2, -30, 30, 13, h - 3, "corrugated", grey)
    # A band of windows under the roof on every side.
    m.block(-d / 2, d / 2, -w / 2, w / 2, h - 3, h - .6, "curtain", None, fit=True, shade=False)
    m.block(-d / 2 - .6, d / 2 + .6, -w / 2 - .6, w / 2 + .6, h - .6, h, "metal", "roofing", dark, bottom=True)
    doors(m, d / 2, 60, 13, 0.0, 8, dark)
    m.wall("front", d / 2 + 1.3, -30, 30, 0.06, .5, "stripes")
    for y in (-30, -10, 10, 30):
        m.block(-20, 20, y - 2.5, y + 2.5, h, h + 1.6, "curtain", "roofing", fit=True, shade=False)
    for x_, y in ((24, -20), (24, 0), (24, 20), (-26, -36)):
        m.block(x_ - 2, x_ + 2, y - 1.6, y + 1.6, h, h + 2.0, "metal", "metal", (.7, .72, .72), (.7, .72, .72))
    m.block(-d / 2 + 4, d / 2 - 14, -w / 2 - 12, -w / 2, 0, 7, "ribbon", fit=True)
    m.block(-d / 2 + 6, -d / 2 + 26, w / 2, w / 2 + 9, 0, 5, "concrete")
    m.wall("right", w / 2 + 9.05, -d / 2 + 9, -d / 2 + 13, 0, 4, "shutter", (.55, .62, .68), fit=True)
    for y in (-36, 36):
        m.block(d / 2 + .1, d / 2 + .8, y - .6, y + .6, 12, 12.6, "lamp", "metal")
    return m


def control_tower():
    m = Prop()
    m.block(-9, 9, -15, 15, 0, 7, "ribbon", fit=True)
    m.block(-9.3, 9.3, -15.3, 15.3, 7, 7.7, "concrete", "roofing", (.92, .92, .92), shade=False, bottom=True)
    m.block(4, 9.02, -3, 3, 0, 3.4, "curtain", None, fit=True, sides="f")
    m.block(9, 12.5, -3.6, 3.6, 3.4, 3.8, "metal", "metal", (.6, .63, .66), (.6, .63, .66), bottom=True)
    for y in (-3.3, 3.3):
        m.rod((12.2, y, 0), (12.2, y, 3.4), .10)
    ang = lambda r, n=8: [(r * math.cos(a), r * math.sin(a)) for a in np.linspace(math.pi / 8, 2 * math.pi + math.pi / 8, n + 1)]

    def drum(h0, r0, h1, r1, tile, tint=WHITE, repeats=None, cx=0.0):
        """An eight-sided ring; each side shows whole repeats of its surface."""
        a, b = ang(r0), ang(r1)
        tw, th = surface_tiles.TILES[tile]
        for (x0, y0), (x1, y1), (x2, y2), (x3, y3) in zip(a[:-1], a[1:], b[:-1], b[1:]):
            wide = math.dist((x0, y0), (x1, y1))
            k = repeats or max(1, round(wide / tw))
            tall = math.hypot(h1 - h0, r1 - r0)
            kv = max(1, round(tall / th)) if repeats else tall / th
            p = np.array([[(x0 + cx, y0, h0), (x2 + cx, y2, h1)], [(x1 + cx, y1, h0), (x3 + cx, y3, h1)]])
            q = Patch(p, uv=np.array([[(0, 0), (0, kv)], [(k, 0), (k, kv)]], float), uv_exact=True, material=surface(tile, tint),
                      facing=((x0 + x1) / 2, (y0 + y1) / 2, 1e-3 if h1 > h0 else 0) if h1 != h0 else (0, 0, 1 if r1 < r0 else -1))
            m.add(upright(q))
    drum(7.7, 4.2, 28.5, 3.8, "concrete", (.98, .98, .97))
    for i in range(4):
        m.wall("front", 3.62, -.6, .6, 10.5 + i * 4.6, 12.7 + i * 4.6, "curtain", fit=True, shade=False)
    drum(28.5, 3.8, 30.0, 6.4, "concrete", (.86, .87, .88))
    drum(30.0, 6.4, 31.4, 6.4, "metal", (.62, .67, .72))
    drum(31.4, 6.4, 31.4, 5.2, "metal", (.5, .52, .54))
    drum(31.4, 5.2, 35.2, 6.3, "curtain", WHITE, 2)
    drum(35.2, 6.3, 35.2, 7.1, "metal", (.45, .48, .5))
    drum(35.2, 7.1, 36.0, 7.1, "metal", (.85, .87, .88))
    drum(36.0, 7.1, 36.6, .01, "roofing")
    a = ang(6.35)
    for (x0, y0), (x1, y1) in zip(a[:-1], a[1:]):
        for z in (31.95, 32.5):
            m.rod((x0, y0, z), (x1, y1, z), .03, tint=(.8, .82, .83), sides=4)
        m.rod((x0, y0, 31.4), (x0, y0, 32.5), .035, tint=(.8, .82, .83), sides=4)
    m.rod((0, 0, 36.4), (0, 0, 38.6), .14)
    m.turned((0, 0, 38.5), [(0, 0.0), (0, .35), (.6, .35), (.75, 0.0)], "lamp", 8, repeat=2)
    for x_, y, t in ((-2.5, 2.5, 41.5), (-2.5, -2.5, 40.0), (2.6, -2.2, 39.5)):
        m.rod((x_, y, 36.2), (x_, y, t), .05, r1=.02, sides=5)
    return m


def squadron_building():
    m = Prop()
    m.block(-9, 9, -24, 24, 0, 7, "ribbon", fit=True)
    m.block(-9.3, 9.3, -24.3, 24.3, 7, 7.8, "concrete", "roofing", (.92, .92, .92), shade=False, bottom=True)
    m.block(9, 10.2, -5, 5, 0, 8.6, "concrete", "concrete", (.52, .57, .62))
    m.wall("front", 10.23, -1.6, 1.6, .02, 3.1, "curtain", fit=True)
    m.block(10.2, 13.2, -3.5, 3.5, 3.2, 3.55, "metal", "metal", (.32, .36, .40), (.32, .36, .40), bottom=True)
    # The lamp over the door that the Lamplighters keep burning.
    m.rod((10.2, 0, 6.6), (11.1, 0, 6.6), .06, tint=(.3, .32, .34))
    m.turned((11.1, 0, 5.2), [(0, 0.0), (0, .34), (.9, .42), (.9, 0.0)], "lamp", 8, tint=(1.0, .78, .42), repeat=1)
    m.turned((11.1, 0, 6.1), [(0, .52), (.35, .12), (.5, 0.0)], "metal", 8, (.25, .27, .29))
    m.turned((11.1, 0, 5.05), [(0, 0.0), (0, .40), (.15, .40), (.15, 0.0)], "metal", 8, (.25, .27, .29))
    for x_, y in ((-3, -16), (-3, 14), (3, 8)):
        m.block(x_ - 1.6, x_ + 1.6, y - 2, y + 2, 7.8, 9.4, "metal", "metal", (.74, .76, .77), (.6, .62, .63))
    m.rod((14, -9, 0), (14, -9, 11), .07, r1=.045, tint=(.95, .95, .95))
    m.quad((13.98, -7.55, 9.9), (0, 1, 0), (0, 0, 1), 2.7, 1.6, "metal", (.20, .62, .72))
    m.quad((14, -7.55, 9.9), (0, -1, 0), (0, 0, 1), 2.7, 1.6, "metal", (.20, .62, .72))
    return m


def shelter():
    m = Prop()
    w, d, h = 25.0, 40.0, 9.4
    out, inn = arch(w, h, 0, 12), arch(w - 2.4, h - 1.2, 0, 12)
    x = np.array([-d / 2, d / 2 - 2])
    m.grid([[(xx, y, z) for y, z in out] for xx in x], "concrete", lambda c: c, (.78, .80, .74), True)
    m.grid([[(xx, y, z) for y, z in inn] for xx in (x + [1, 0])], "interior", lambda c: -c)
    # Thick front rim and closed back.
    f = d / 2 - 2
    rim = np.array([[(f, y, z) for y, z in out], [(f, y, z) for y, z in inn]])
    m.grid(rim, "concrete", (1, 0, 0), (.86, .88, .84))
    for (y0, h0), (y1, h1) in zip(out[:-1], out[1:]):
        gable(m, -d / 2, y0, y1, 0, h0, h1, -1, "concrete", (.72, .74, .70))
        gable(m, -d / 2 + 1, y0 * .9, y1 * .9, 0, h0 * .87, h1 * .87, 1, "interior", WHITE)
    m.quad((-.5, 0, .05), (0, 1, 0), (1, 0, 0), w - 2.4, d - 2, "concrete", (.66, .68, .68))
    # Two heavy doors rolled aside on their rail.
    for side in (1, -1):
        m.block(f + .3, f + 1.5, *sorted((side * 10.8, side * 19.6)), .1, 7.6, "hangardoor", "metal", (.55, .60, .58), (.5, .52, .5))
    m.quad((f + .9, 0, .04), (0, 1, 0), (1, 0, 0), 40, 1.2, "metal", (.4, .41, .42))
    m.block(-d / 2 - 3, -d / 2, -4, 4, 0, 4.5, "concrete", tint=(.72, .74, .70))
    return m


def fuel_tank():
    m = Prop()
    r, h = 9.0, 10.5
    m.turned((0, 0, 0), [(0, r), (h, r), (h + 1.2, 0.0)], "metal", 24, (.95, .96, .95), repeat=24)
    m.turned((0, 0, h - 1.1), [(0, r + .04), (.8, r + .04)], "metal", 24, (.20, .62, .72), repeat=24)
    # Steps wind round a third of the wall.
    a = np.linspace(-.6, 1.5, 15)
    for i in range(14):
        rows = []
        for ang, k in ((a[i], i), (a[i + 1], i + 1)):
            z = h * k / 14
            rows.append([(rr * math.cos(ang), rr * math.sin(ang), z) for rr in (r + .05, r + 1.0)])
        m.grid(rows, "metal", (0, 0, 1), (.55, .57, .58))
        m.grid(np.array(rows) - [0, 0, .06], "metal", (0, 0, -1), (.35, .37, .38))
    for i in range(0, 15, 2):
        c, s = math.cos(a[i]) * (r + 1), math.sin(a[i]) * (r + 1)
        m.rod((c, s, h * i / 14 - .05), (c, s, h * i / 14 + 1.0), .035, tint=(.85, .74, .20), sides=4)
    for i in range(0, 13, 2):
        q = [(math.cos(a[k]) * (r + 1), math.sin(a[k]) * (r + 1), h * k / 14 + 1.0) for k in (i, i + 2)]
        m.rod(*q, .035, tint=(.85, .74, .20), sides=4)
    # Bund wall, kept clear of the neighbouring tanks.
    for s in ("front", "back", "left", "right"):
        m.wall(s, 13, -13, 13, 0, 1.3, "concrete")
        m.wall({"front": "back", "back": "front", "left": "right", "right": "left"}[s], -12.7, -12.7, 12.7, 0, 1.3, "concrete", shade=False)
    for c, size in (((12.85, 0), (.3, 26)), ((-12.85, 0), (.3, 26)), ((0, 12.85), (25.4, .3)), ((0, -12.85), (25.4, .3))):
        m.quad((*c, 1.3), (0, 1, 0), (1, 0, 0), size[1], size[0], "concrete", WHITE)
    m.quad((0, 0, .06), (0, 1, 0), (1, 0, 0), 25.6, 25.6, "concrete", (.72, .72, .70))
    m.rod((9.0, 2.5, .7), (13.4, 2.5, .7), .20, tint=(.85, .74, .20), sides=8)
    return m


def fire_station():
    m = Prop()
    m.block(-9, 9, -18, 8, 0, 6.4, "concrete", tint=(1.0, .96, .90))
    for i in range(4):
        y = -14.75 + i * 6.3
        m.wall("front", 9.04, -y - 2.5, -y + 2.5, .03, 4.6, "shutter", fit=True, shade=False)
    m.wall("front", 9.05, -8, 18, 5.2, 6.0, "metal", (.62, .14, .11), shade=False)
    m.block(-9, 7, 8, 20, 0, 7, "ribbon", fit=True)
    m.block(-9.2, 9.2, -18.2, 8, 6.4, 6.9, "metal", "roofing", (.7, .72, .73), shade=False, bottom=True)
    m.block(-9.2, 7.2, 8, 20.2, 7, 7.5, "metal", "roofing", (.7, .72, .73), shade=False, bottom=True)
    m.block(-9, -4, -18, -13, 6.4, 15, "concrete", tint=(1.0, .96, .90), shade=False)
    m.block(-9.3, -3.7, -18.3, -12.7, 15, 15.5, "metal", "roofing", (.62, .14, .11), bottom=True, shade=False)
    for y in (-11, 0):
        m.block(9.1, 9.6, y - .4, y + .4, 5.0, 5.3, "lamp", "metal", shade=False)
    m.quad((13, -5, .05), (0, 1, 0), (1, 0, 0), 26, 8, "concrete", (.8, .8, .8))
    return m


def radar_dome():
    m = Prop()
    m.block(-6, 6, -6, 6, 0, 6.6, "concrete", tint=(.95, .96, .95))
    m.block(-6.6, 6.6, -6.6, 6.6, 6.6, 7.2, "concrete", "roofing", (.86, .88, .88), bottom=True, shade=False)
    m.wall("front", 6.04, -1.2, 1.2, .02, 2.6, "shutter", (.6, .68, .74), fit=True, shade=False)
    r, c = 7.1, 13.4
    a = np.linspace(-62, 90, 10)
    m.turned((0, 0, c), [(r * math.sin(math.radians(q)), r * math.cos(math.radians(q))) for q in a], "dome", 20, repeat=10)
    for x_ in (-6.4, 6.4):
        for y in (-6.4, 6.4):
            m.rod((x_, y, 7.2), (x_, y, 8.3), .04, tint=(.85, .74, .20), sides=4)
    for z in (7.8, 8.3):
        for p, q in (((-6.4, -6.4), (6.4, -6.4)), ((6.4, -6.4), (6.4, 6.4)), ((6.4, 6.4), (-6.4, 6.4)), ((-6.4, 6.4), (-6.4, -6.4))):
            m.rod((*p, z), (*q, z), .03, tint=(.85, .74, .20), sides=4)
    m.rod((0, 0, 20.4), (0, 0, 21.0), .10)
    m.block(-10, -6, -4, 4, 0, 3.4, "corrugated", "roofing", (.7, .76, .78))
    return m


def windsock():
    m = Prop()
    m.turned((0, 0, 0), [(0, .8), (.25, .8), (.25, 0.0)], "concrete", 10, repeat=1)
    m.rod((0, 0, .2), (0, 0, 7.6), .11, r1=.07, tint=(.95, .95, .95), sides=8)
    for z in (1.6, 4.0):
        m.rod((0, 0, z), (0, 0, z + 1.2), .125, tint=(.85, .28, .10), sides=8)
    m.rod((0, 0, 7.6), (0, 0, 7.95), .16, "lamp", sides=6)
    return m


def windsock_cloth():
    """The sock alone: its mouth at the origin, blowing towards the front. The game turns and droops it."""
    m = Prop()
    stops = np.linspace(0, 1, 6)
    for i, (a, b) in enumerate(zip(stops[:-1], stops[1:])):
        tint = (1.0, .34, .10) if i % 2 == 0 else WHITE
        radius = lambda s: .46 - .26 * s
        m.turned((0, 0, 0), [(a * 3.6, radius(a)), (b * 3.6, radius(b))], "metal", 12, tint, axis=(1, 0, 0), repeat=1)
        q = lathe((0, 0, 0), (1, 0, 0), [(a * 3.6, radius(a) * .97), (b * 3.6, radius(b) * .97)], 12, material=surface("metal", tuple(.45 * t for t in tint)), uv_exact=True)
        q.flip = not m.patches[-1].flip
        m.add(upright(q))
    return m


LIGHTHOUSE_LAMP = 25.2


def lighthouse():
    m = Prop()
    m.turned((0, 0, -3), [(0, 6.4), (3.2, 6.0), (3.2, 0.0)], "concrete", 16, (.8, .8, .78), repeat=8)
    h = np.linspace(0, 1, 7)
    radius = lambda t: 3.7 - 1.7 * t ** .75
    bands = [WHITE, WHITE, (.16, .50, .58), (.16, .50, .58), WHITE, WHITE]
    for a, b, tint in zip(h[:-1], h[1:], bands):
        m.turned((0, 0, .2), [(a * 21.5, radius(a)), (b * 21.5, radius(b))], "render", 16, tint, repeat=6)
    for z, turn in ((4.5, 0), (10, 2), (16, 0)):
        t = z / 21.5
        s = ("front", "right", "back")[turn]
        m.wall(s, radius(t) + .03, -.4, .4, z, z + 1.4, "curtain", fit=True, shade=False)
    m.turned((0, 0, 21.7), [(0, 2.0), (.5, 3.1), (.8, 3.1), (.8, 0.0)], "concrete", 16, repeat=6)
    for k in range(16):
        a, b = (2 * math.pi * q / 16 for q in (k, k + 1))
        p, q = (np.array([3.0 * math.cos(v), 3.0 * math.sin(v), 0]) for v in (a, b))
        m.rod(p + [0, 0, 22.4], p + [0, 0, 23.5], .035, tint=(.25, .28, .30), sides=4)
        m.rod(p + [0, 0, 23.5], q + [0, 0, 23.5], .035, tint=(.25, .28, .30), sides=4)
    m.turned((0, 0, 22.5), [(0, 1.75), (1.1, 1.75)], "metal", 12, (.25, .30, .33), repeat=4)
    m.turned((0, 0, 23.6), [(0, .0), (0, .55), (.8, .85), (2.2, .85), (3.0, .55), (3.0, .0)], "lamp", 10, (1.0, .93, .78), repeat=4)
    for k in range(8):
        a = 2 * math.pi * k / 8
        m.rod((1.7 * math.cos(a), 1.7 * math.sin(a), 23.5), (1.7 * math.cos(a), 1.7 * math.sin(a), 26.8), .05, tint=(.25, .30, .33), sides=4)
    m.turned((0, 0, 26.8), [(0, 2.1), (.25, 2.1), (1.5, .35), (1.7, .0)], "metal", 16, (.16, .42, .50), repeat=4)
    m.turned((0, 0, 28.3), [(0, .0), (.25, .25), (.5, .0)], "metal", 8, (.16, .42, .50), repeat=1)
    # Keeper's cottage beside the tower.
    house_body(m, (-9.5, 0), 8.0, 6.4, 2.8, 2.6, 1)
    m.block(-6, -2.8, -1.2, 1.2, 0, 2.6, "render", "slate")
    return m


def house_body(m, center, length, width, floor_h, rise, floors, wall="cottage", roof="slate", tint=WHITE, roof_tint=WHITE, gable_tile="render", overhang=.35):
    """A gabled house; the ridge runs from left to right (along y)."""
    cx, cy = center
    top = floor_h * floors
    n = max(1, round(length / 3.2))
    for side, sign in (("front", 1), ("back", -1)):
        nn, r = (np.asarray(v, float) for v in SIDES[side])
        c = np.array([cx, cy, 0]) + nn * width / 2 + UP * top / 2
        m.fitted(c, r, UP, length, top, wall, n, floors, tint)
    for sign in (1, -1):
        y = cy + sign * length / 2
        tw, th = surface_tiles.TILES[gable_tile]
        p = np.array([[(cx - width / 2, y, 0), (cx - width / 2, y, top)], [(cx, y, 0), (cx, y, top + rise)], [(cx + width / 2, y, 0), (cx + width / 2, y, top)]])
        uv = np.stack([p[..., 0] * sign / tw, p[..., 2] / th], axis=-1)
        m.add(Patch(p, uv=uv, uv_exact=True, facing=(0, sign, 0), material=surface(gable_tile, tint)))
    slope = math.hypot(width / 2, rise)
    o = overhang
    for sign in (1, -1):
        eave = np.array([cx + sign * (width / 2 + o), 0, top - rise * o / (width / 2)])
        ridge = np.array([cx, 0, top + rise])
        up = (ridge - eave) / np.linalg.norm(ridge - eave)
        right = np.array([0, -sign * 1.0, 0])
        mid = (eave + ridge) / 2 + [0, cy, .06]
        run = np.linalg.norm(ridge - eave)
        m.quad(mid, right, up, length + 2 * o, run, roof, roof_tint)
        m.quad(mid - UP * .14, -right, up, length + 2 * o, run, "boards", (.45, .40, .36))
        # Edge boards at the eaves and up the gables.
        m.quad(eave + [sign * .01, cy, -.01], right, UP, length + 2 * o, .15, "metal", (.86, .85, .80))
        for end in (1, -1):
            y = cy + end * (length / 2 + o)
            a, b = eave + [0, y, 0], ridge + [0, y, 0]
            p = np.array([[a - UP * .10, a + UP * .07], [b - UP * .10, b + UP * .07]])
            uv = np.array([[(0, 0), (0, .08)], [(run / 2, 0), (run / 2, .08)]])
            m.add(upright(Patch(p, uv=uv, uv_exact=True, facing=(0, end, 0), material=surface("metal", (.86, .85, .80)))))


def house():
    m = Prop()
    house_body(m, (0, 0), 11.2, 7.6, 2.8, 3.0, 2)
    house_body(m, (-1.0, 8.2), 5.2, 5.4, 2.8, 1.9, 1)
    m.block(-.6, .6, -4.9, -4.1, 7, 10.0, "render", "roofing", (.75, .62, .55), shade=False)
    m.quad((3.84, 1.6, 1.05), (0, -1, 0), (0, 0, 1), 1.0, 2.1, "boards", (.30, .62, .72))
    m.block(3.8, 4.9, .7, 2.5, 2.3, 2.42, "metal", "slate", (.8, .8, .8), bottom=True, shade=False)
    # A low garden wall.
    for y0, y1 in ((-7.5, .6), (2.6, 11)):
        m.block(8.6, 8.95, y0, y1, 0, .8, "render", "concrete", (.82, .80, .76), shade=False)
    return m


def barn():
    m = Prop()
    house_body(m, (0, 0), 18, 10.5, 4.2, 3.6, 1, "boards", "corrugated", gable_tile="boards", roof_tint=(.62, .60, .58), overhang=.5)
    m.quad((5.3, 0, 1.9), (0, -1, 0), (0, 0, 1), 4.2, 3.8, "boards", (.55, .55, .55))
    m.quad((5.31, 0, 1.9), (0, -1, 0), (0, 0, 1), .15, 3.8, "metal", (.9, .9, .88))
    m.turned((-2, 12.4, 0), [(0, 2.1), (8.5, 2.1), (9.6, 1.4), (10.0, .0)], "metal", 14, (.80, .82, .82), repeat=7)
    return m


def fuel_truck():
    m = Prop()
    olive, dark = (.44, .48, .42), (.16, .17, .17)
    for y in (-.45, .45):
        m.block(-4.3, 4.4, y - .09, y + .09, .75, .98, "metal", "metal", dark, dark, bottom=True, shade=False)
    # Cab with sloping windscreen.
    m.block(2.5, 4.5, -1.2, 1.2, .62, 1.75, "metal", None, olive, sides="flr", shade=False)
    m.quad((3.5, 0, .62), (0, -1, 0), (1, 0, 0), 2.4, 2.0, "metal", dark)
    front = [(4.5, 1.75), (4.05, 2.75)]
    for (x0, h0), (x1, h1) in zip(front[:-1], front[1:]):
        u = np.array([x1 - x0, 0, h1 - h0])
        run = np.linalg.norm(u)
        m.fitted(((x0 + x1) / 2, 0, (h0 + h1) / 2), (0, -1, 0), u / run, 2.4, run, "curtain", 1, 1)
    for s, side in ((1, "right"), (-1, "left")):
        p = np.array([[(2.5, 1.2 * s, 1.75), (2.5, 1.2 * s, 2.75)], [(4.5, 1.2 * s, 1.75), (4.05, 1.2 * s, 2.75)]])
        uv = np.array([[(0, 0), (0, .5)], [(.5, 0), (.5, .5)]])
        m.add(upright(Patch(p, uv=uv, uv_exact=True, facing=(0, s, 0), material=surface("curtain"))))
    m.quad((2.5, 0, 1.7), (0, 1, 0), (0, 0, 1), 2.4, 2.1, "metal", olive)
    m.quad((3.28, 0, 2.75), (0, 1, 0), (1, 0, 0), 2.4, 1.55, "metal", olive)
    m.block(4.5, 4.62, -1.25, 1.25, .45, .85, "metal", "metal", dark, dark, shade=False)
    for y in (-.95, .95):
        m.block(4.5, 4.56, y - .17, y + .17, .95, 1.2, "lamp", None, shade=False)
        m.rod((3.9, y * 1.45, 1.7), (3.9, y * 1.45, 2.3), .07, tint=dark, sides=4)
    m.block(3.0, 3.3, -.5, .5, 2.75, 2.92, "lamp", "lamp", (1.0, .55, .12), (1.0, .55, .12), shade=False)
    # Tank: an ellipse along the frame.
    n = 14
    a = np.linspace(0, 2 * math.pi, n + 1)
    ring = lambda x_, k=1.0: [(x_, 1.18 * k * math.sin(q), 1.95 + .92 * k * math.cos(q)) for q in a]
    centre = np.array([0, 0, 1.95])
    m.grid([ring(-4.2), ring(2.2)], "metal", lambda c: (c - centre) * [0, 1, 1], (.92, .93, .91))
    m.grid([ring(2.2), ring(2.35, .01)], "metal", (1, 0, 0), (.85, .86, .85))
    m.grid([ring(-4.35, .01), ring(-4.2)], "metal", (-1, 0, 0), (.85, .86, .85))
    m.block(-4.0, 2.0, -.35, .35, 2.84, 2.98, "metal", "metal", dark, (.4, .41, .42), shade=False)
    for s in (1, -1):
        m.wall("right" if s > 0 else "left", 1.17, *((-4.0, 2.0) if s > 0 else (-2.0, 4.0)), 1.78, 1.98, "stripes", shade=False)
    m.block(-4.2, -2.4, -1.2, 1.2, .55, 1.05, "metal", "metal", olive, olive, bottom=True, shade=False)
    for x_ in (3.3, -1.7, -3.1):
        for s in (1, -1):
            axis = np.array([0, s * 1.0, 0])
            m.turned((x_, s * .80, .52), [(0, 0.0), (0, .52), (.38, .52), (.38, .30), (.34, 0.0)], "metal", 12, (.11, .11, .115), axis=axis, repeat=2)
            m.turned((x_, s * 1.15, .52), [(0, .26), (.05, .0)], "metal", 8, (.7, .7, .68), axis=axis, repeat=1)
    return m


def flood_light():
    m = Prop()
    m.turned((0, 0, 0), [(0, .7), (.4, .7), (.4, 0.0)], "concrete", 8, repeat=1)
    m.rod((0, 0, .3), (0, 0, 18), .24, r1=.12, tint=(.80, .82, .83), sides=8)
    m.block(-.25, .25, -2.2, 2.2, 17.9, 18.15, "metal", "metal", (.5, .52, .53), (.5, .52, .53), bottom=True, shade=False)
    tilt = math.radians(32)
    fwd = np.array([math.cos(tilt), 0, -math.sin(tilt)])
    up = np.array([math.sin(tilt), 0, math.cos(tilt)])
    for row, z in enumerate((17.4, 18.7)):
        for y in (-1.7, -.6, .6, 1.7):
            c = np.array([.35, y, z])
            m.quad(c + fwd * .18, (0, -1, 0), up, .85, .75, "lamp")
            m.quad(c - fwd * .10, (0, 1, 0), up, .85, .75, "metal", (.35, .37, .38))
            for s in (1, -1):
                r = np.array([-.28 * s, 0, 0]) @ np.eye(3)
                m.quad(c + fwd * .04 + np.array([0, .425 * s, 0]), fwd * s, up, .28, .75, "metal", (.35, .37, .38))
            m.quad(c + fwd * .04 + up * .375, (0, 1, 0), fwd, .85, .28, "metal", (.4, .42, .43))
    return m


PROPS = {
    "ControlTower": control_tower, "Hangar": hangar, "MaintenanceHangar": maintenance_hangar, "SquadronBuilding": squadron_building, "Shelter": shelter,
    "FuelTank": fuel_tank, "FireStation": fire_station, "RadarDome": radar_dome, "Windsock": windsock, "WindsockCloth": windsock_cloth,
    "Lighthouse": lighthouse, "House": house, "Barn": barn, "FuelTruck": fuel_truck, "FloodLight": flood_light,
}


def colors(a):
    """Per-corner colours of a finished prop: rgb tint with contact shading, alpha the number of the surface."""
    out = np.ones((len(a.faces), 4, 4))
    h = a.points[a.faces][..., 2]
    for i, name in enumerate(a.materials):
        tile, tint, shade = name.split("|")
        out[i, :, :3] = [float(v) for v in tint.split(",")]
        if shade == "1":
            out[i, :, :3] *= np.where(h[i] < .3, .72, 1.0)[:, None]
        out[i, :, 3] = surface_tiles.ORDER.index(tile) / 15
    return out
