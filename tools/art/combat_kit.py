"""Targets on the ground, their wrecks, and the missile and the bomb of the arcade fight.

Everything is made up for this game: simple shapes that tell each other apart from far away, all with the same orange-red marks, so that
one sees at a glance what belongs to the other side. They use the surfaces of the buildings (`surface_tiles.py`) and the same axes: x to the
front, y to the right, h up. Targets stand on the origin; missile and bomb have it in their middle.
"""
import math
from contextlib import contextmanager

import numpy as np

import surface_tiles
from airbase_kit import Prop, UP, WHITE, arch, gable, surface, upright
from meshkit import Patch, lathe

SAND, STEEL, DARK, MARK = (.78, .73, .62), (.56, .62, .66), (.17, .18, .19), (.95, .27, .07)


class Kit(Prop):
    """Remembers which patches belong to one piece: a wreck bends pieces, not their sides."""

    def __init__(self):
        super().__init__()
        self.piece, self.open = 0, 0

    def add(self, *patches):
        if not self.open:
            self.piece += 1
        for q in patches:
            q.piece = self.piece
        return super().add(*patches)

    @contextmanager
    def whole(self):
        """Everything built inside is one piece."""
        self.piece += not self.open
        self.open += 1
        yield
        self.open -= 1

    def oblique(self, center, size, axes, tile="metal", tint=WHITE):
        """A box in any position. `axes` are its three directions: length, width, height."""
        c, ax = np.asarray(center, float), [np.asarray(a, float) / np.linalg.norm(a) for a in axes]
        with self.whole():
            for k in range(3):
                i, j = (k + 1) % 3, (k + 2) % 3
                for sign in (1, -1):
                    n = ax[k] * sign
                    self.quad(c + n * size[k] / 2, np.cross(n, ax[j]), ax[j], size[i], size[j], tile, tint)

    def plate(self, corners, tile="metal", tint=WHITE):
        """A thin sheet between four corners, seen from both sides."""
        p = np.asarray(corners, float).reshape(2, 2, 3)
        tw, th = surface_tiles.TILES[tile]
        w, h = np.linalg.norm(p[1, 0] - p[0, 0]), np.linalg.norm(p[0, 1] - p[0, 0])
        uv = np.array([[(0, 0), (0, h / th)], [(w / tw, 0), (w / tw, h / th)]])
        n = np.cross(p[1, 0] - p[0, 0], p[0, 1] - p[0, 0]) + np.cross(p[1, 1] - p[1, 0], p[1, 1] - p[0, 1])
        with self.whole():
            for side in (1, -1):
                self.add(upright(Patch(p, uv=uv, uv_exact=True, facing=n * side, material=surface(tile, tint))))

    def inside(self):
        """The last solid of revolution once more, seen from within."""
        q = self.patches[-1]
        r = upright(Patch(q.p.copy(), uv=q.uv.copy(), uv_exact=True, material=q.material, flip=not q.flip))
        self.add(r)
        r.piece = q.piece

    def wheels(self, stops, half, radius):
        for x in stops:
            for s in (1, -1):
                axis = np.array([0, s * 1.0, 0])
                self.turned((x, s * (half - .45), radius), [(0, 0.0), (0, radius), (.45, radius), (.45, radius * .55), (.40, 0.0)], "metal", 12, (.11, .11, .115),
                            axis=axis, repeat=2)
                self.turned((x, s * half, radius), [(0, radius * .5), (.05, .0)], "metal", 8, STEEL, axis=axis, repeat=1)


def radar():
    m = Kit()
    m.block(-4.5, 4.5, -4.5, 4.5, 0, .9, "concrete", "concrete", (.86, .86, .84))
    m.block(-4.1, -.9, -2.3, 2.3, .9, 3.9, "corrugated", "roofing", SAND, shade=False)
    m.wall("back", 4.12, -.7, .7, .95, 3.1, "shutter", DARK, fit=True, shade=False)
    m.block(-4.15, -.85, -2.35, 2.35, 3.5, 3.95, "metal", "metal", MARK, MARK, shade=False)
    m.turned((1.0, 0, .9), [(0, 1.9), (.5, 1.9), (.5, 1.25), (4.4, .85), (5.2, 1.2), (5.9, 1.2), (5.9, 0.0)], "metal", 12, STEEL, repeat=6)
    tilt = math.radians(24)
    axis = np.array([math.cos(tilt), 0, math.sin(tilt)])
    hub, focus = np.array([1.5, 0, 7.2]), 2.5
    rings = [(r * r / (4 * focus) + .4, r) for r in np.linspace(.0, 4.15, 7)]
    edge = rings[-1][0]
    a, u, v = axis, np.array([0, 1.0, 0]), np.cross(axis, [0, 1.0, 0])
    with m.whole():
        m.turned(hub, [(0, .9), rings[1], *rings[2:]], "metal", 20, (.92, .93, .92), axis=axis, repeat=12)
        m.turned(hub, rings, "metal", 20, (.80, .82, .82), axis=axis, repeat=12)
        front = m.patches[-1]
        front.flip = not front.flip
        upright(front)
        m.turned(hub, [(edge - .30, 4.12), (edge - .1, 4.32), (edge + .12, 4.32), (edge + .12, 4.10)], "metal", 20, MARK, axis=axis, repeat=12)
        tip = hub + a * (focus + .9)
        for k in range(3):
            q = math.radians(90 + 120 * k)
            m.rod(hub + a * edge + (math.cos(q) * u + math.sin(q) * v) * 4.0, tip, .07, tint=DARK, sides=4)
        m.turned(tip - a * .35, [(0, 0.0), (0, .42), (.6, .30), (.6, 0.0)], "metal", 8, MARK, axis=axis, repeat=1)
        m.oblique(hub - a * .5 - [0, 0, .5], (1.5, 1.6, 1.3), (a, u, v), tint=DARK)
    return m


def launcher():
    m = Kit()
    m.block(-6, 6, -1.35, 1.35, .95, 1.45, "metal", "metal", DARK, DARK, bottom=True, shade=False)
    m.wheels((-4.9, -3.3, 2.7, 4.7), 1.75, .68)
    m.block(3.2, 5.9, -1.7, 1.7, 1.1, 2.2, "metal", None, SAND, bottom=True, shade=False)
    for (x0, z0), (x1, z1) in (((5.9, 2.2), (5.35, 3.3)),):
        up = np.array([x1 - x0, 0, z1 - z0])
        run = np.linalg.norm(up)
        m.fitted(((x0 + x1) / 2, 0, (z0 + z1) / 2), (0, -1, 0), up / run, 3.4, run, "curtain", 1, 1)
    for s in (1, -1):
        p = np.array([[(3.2, 1.7 * s, 2.2), (3.2, 1.7 * s, 3.3)], [(5.9, 1.7 * s, 2.2), (5.35, 1.7 * s, 3.3)]])
        m.add(upright(Patch(p, uv=np.array([[(0, 0), (0, .5)], [(1, 0), (1, .5)]]), uv_exact=True, facing=(0, s, 0), material=surface("metal", SAND))))
    m.quad((3.2, 0, 2.2), (0, 1, 0), UP, 3.4, 2.2, "metal", SAND)
    m.quad((4.28, 0, 3.3), (0, 1, 0), (1, 0, 0), 3.4, 2.15, "metal", MARK)
    m.block(5.9, 6.05, -1.75, 1.75, .8, 1.3, "metal", "metal", MARK, MARK, bottom=True, shade=False)
    m.turned((-1.9, 0, 1.45), [(0, 1.55), (.45, 1.4), (.45, 0.0)], "metal", 12, STEEL, repeat=4)
    tilt = math.radians(30)
    a, u, v = np.array([math.cos(tilt), 0, math.sin(tilt)]), np.array([0, 1.0, 0]), np.array([-math.sin(tilt), 0, math.cos(tilt)])
    foot = np.array([-4.3, 0, 1.85])
    m.oblique(foot + a * 2.2 - v * .15, (4.0, 1.2, .5), (a, u, v), tint=DARK)
    for y in (-.95, .95):
        for z in (.52, 1.62):
            c = foot + u * y + v * z
            with m.whole():
                m.turned(c, [(0, 0.0), (0, .50), (4.9, .50), (4.9, .40), (4.6, .40), (4.6, 0.0)], "metal", 12, SAND, axis=a, repeat=2)
                m.turned(c, [(3.9, .53), (4.5, .53)], "metal", 12, MARK, axis=a, repeat=2)
                m.turned(c, [(4.5, .36), (4.95, .30), (5.35, 0.0)], "metal", 8, WHITE, axis=a, repeat=1)
    for x in (.8, 3.4):
        m.oblique(foot + a * x + v * 1.07, (.35, 3.1, 2.35), (a, u, v), tint=STEEL)
    return m


def gun():
    m = Kit()
    m.turned((0, 0, 0), [(0, 3.0), (.6, 3.0), (1.15, 2.75), (1.15, 2.3), (.1, 2.2)], "concrete", 14, SAND, repeat=5, shade=True)
    m.turned((0, 0, .05), [(0, 2.4), (.12, 0.0)], "concrete", 14, (.6, .6, .58), repeat=4)
    m.turned((0, 0, .1), [(0, 1.35), (.7, 1.2), (.7, 0.0)], "metal", 12, DARK, repeat=4)
    m.turned((0, 0, .8), [(0, 1.55), (.9, 1.45), (1.5, .95), (1.65, 0.0)], "metal", 12, STEEL, repeat=4)
    m.turned((0, 0, 1.05), [(0, 1.60), (.35, 1.56)], "metal", 12, MARK, repeat=4)
    tilt = math.radians(34)
    a, u, v = np.array([math.cos(tilt), 0, math.sin(tilt)]), np.array([0, 1.0, 0]), np.array([-math.sin(tilt), 0, math.cos(tilt)])
    for y in (-.62, .62):
        c = np.array([.75, y, 1.72])
        with m.whole():
            m.oblique(c, (1.5, .55, .55), (a, u, v), tint=DARK)
            m.rod(c, c + a * 3.3, .13, tint=DARK, sides=8)
            m.rod(c + a * 2.6, c + a * 3.35, .20, tint=MARK, sides=8)
    m.plate([np.array([1.25, -1.5, 1.35]), np.array([1.05, -1.3, 2.65]), np.array([1.25, 1.5, 1.35]), np.array([1.05, 1.3, 2.65])], tint=SAND)
    return m


def depot():
    m = Kit()
    m.block(-13, 13, -8, 8, 0, .35, "concrete", "concrete", (.80, .80, .77))
    w, h, x0, x1, mid = 10.0, 6.6, -12.2, 3.4, -2.4
    out = arch(w, h, 1.6, 10)
    m.grid([[(x, y + mid, z + .35) for y, z in out] for x in (x0, x1)], "corrugated", lambda c: c - [0, mid, 2.0], (.72, .76, .70), True)
    for x, sign in ((x0, -1), (x1, 1)):
        before = len(m.patches)
        for (y0, h0), (y1, h1) in zip(out[1:-2], out[2:-1]):
            gable(m, x, y0, y1, 0, h0, h1, sign, "corrugated", (.62, .66, .62))
        for q in m.patches[before:]:
            q.p = q.p + [0, mid, .35]
    m.quad((x1 + .07, mid, 2.35), (0, -1, 0), UP, 5.4, 4.0, "hangardoor", MARK)
    m.quad((x0 - .07, mid, 2.0), (0, 1, 0), UP, 3.0, 3.2, "shutter", DARK)
    # Two round tanks with a mark round the top, and a pipe to the hall.
    for y in (-3.9, 3.6):
        m.turned((8.7, y, .35), [(0, 3.1), (6.2, 3.1), (7.1, 0.0)], "metal", 18, (.93, .94, .92), repeat=9)
        m.turned((8.7, y, 5.0), [(0, 3.14), (1.1, 3.14)], "metal", 18, MARK, repeat=9)
        m.rod((8.7, y, 1.0), (3.4, y * .4 + mid * .6, 1.0), .16, tint=(.85, .74, .20), sides=6)
    m.rod((8.7, -3.9, 7.6), (8.7, 3.6, 7.6), .14, tint=STEEL, sides=6)
    for x, y, s, z in ((-10.5, 5.4, 2.3, 0), (-7.9, 5.6, 2.3, 0), (-9.2, 5.5, 2.0, 2.3), (-4.8, 5.3, 2.6, 0), (-1.9, 5.7, 1.9, 0), (1.0, 5.6, 2.2, 0)):
        m.block(x - s / 2, x + s / 2, y - s / 2, y + s / 2, .35 + z, .35 + z + s, "boards", "boards", (1.0, .92, .78), (1.0, .92, .78), shade=False)
    return m


# Half width and height of the deck of the boat, from stern to bow.
HULL = [(-16, 2.7, 2.0), (-12, 3.1, 2.0), (-6, 3.4, 2.05), (0, 3.5, 2.15), (5, 3.25, 2.4), (9, 2.6, 2.75), (12.5, 1.6, 3.15), (15, .65, 3.5), (16, .05, 3.65)]


def boat():
    m = Kit()

    def strake(low, high, tile, tint, out=1.0):
        """A band of the hull between two shares of its height, on both sides."""
        for s in (1, -1):
            rows = []
            for x, w, d in HULL:
                rake = max(0, x - 9) * .12
                rows.append([(x - rake * (1 - t) * 2, s * w * out * (.50 + .50 * min(1, t * 1.35) ** .7), -1.1 + (d + 1.1) * t) for t in np.linspace(low, high, 3 if high - low > .3 else 2)])
            m.grid(rows, tile, (0, s, -.05), tint)
    strake(0, .42, "metal", (.42, .13, .10))
    strake(.42, .80, "metal", (.46, .52, .56))
    strake(.80, .90, "metal", MARK, 1.004)
    strake(.90, 1.0, "metal", (.46, .52, .56))
    m.grid([[(x, y * w, d) for y in (-1, 1)] for x, w, d in HULL], "metal", UP, (.38, .41, .42))
    x, w, d = HULL[0]
    m.quad((x, 0, (d - 1.1) / 2), (0, 1, 0), UP, 2 * w * .97, d + 1.1, "metal", (.46, .52, .56))
    grey = (.74, .78, .80)
    m.block(-8.5, 2.5, -2.2, 2.2, 2.0, 4.5, "metal", "metal", grey, (.55, .58, .60), shade=False)
    m.block(-4.0, 2.0, -1.9, 1.9, 4.5, 5.5, "metal", None, grey, shade=False)
    m.block(-4.0, 2.0, -1.9, 1.9, 5.5, 6.5, "curtain", None, fit=True, shade=False)
    m.block(-4.4, 2.5, -2.15, 2.15, 6.5, 6.8, "metal", "metal", MARK, MARK, bottom=True, shade=False)
    m.block(-7.9, -5.6, -1.0, 1.0, 4.5, 6.0, "metal", "metal", DARK, DARK, shade=False)
    m.rod((-2.6, 0, 6.8), (-3.4, 0, 9.8), .13, r1=.06, tint=STEEL)
    m.rod((-3.0, -1.2, 8.3), (-3.0, 1.2, 8.3), .06, tint=STEEL, sides=4)
    m.turned((-1.2, 0, 6.8), [(0, .55), (.7, .75), (1.2, .5), (1.4, 0.0)], "dome", 10, repeat=4)
    # A turret on the bow and one at the stern.
    for at, deck, face in ((7.4, 2.6, 1), (-11.6, 2.0, -1)):
        m.turned((at, 0, deck), [(0, 1.25), (.3, 1.2), (.9, 1.1), (1.35, .6), (1.4, 0.0)], "metal", 12, STEEL, repeat=4)
        for y in (-.3, .3):
            m.rod((at + .5 * face, y, deck + .85), (at + 3.2 * face, y, deck + 1.6), .11, tint=DARK, sides=6)
    for s in (1, -1):
        for x in (-14.5, -9.5, 3.8, 5.6):
            m.rod((x, s * 2.75, 2.1), (x, s * 2.75, 3.1), .05, tint=STEEL, sides=4)
    return m


def missile():
    m = Kit()
    a = (1, 0, 0)
    m.turned((0, 0, 0), [(-1.9, 0.0), (-1.9, .16), (-1.75, .19), (.95, .19)], "metal", 12, WHITE, axis=a, repeat=1)
    m.turned((0, 0, 0), [(.95, .19), (1.35, .165), (1.7, .10), (1.95, 0.0)], "metal", 12, MARK, axis=a, repeat=1)
    m.turned((0, 0, 0), [(-.95, .197), (-.70, .197)], "metal", 12, DARK, axis=a, repeat=1)
    for k in range(4):
        q = math.radians(45 + 90 * k)
        d = np.array([0, math.cos(q), math.sin(q)])
        m.plate([d * .15 + [-1.85, 0, 0], d * .62 + [-1.95, 0, 0], d * .15 + [-1.05, 0, 0], d * .62 + [-1.55, 0, 0]], tint=DARK)
        m.plate([d * .15 + [.10, 0, 0], d * .42 + [.05, 0, 0], d * .15 + [.60, 0, 0], d * .42 + [.25, 0, 0]], tint=(.8, .82, .83))
    return m


def bomb():
    m = Kit()
    a = (1, 0, 0)
    m.turned((0, 0, 0), [(-1.35, 0.0), (-1.35, .12), (-.75, .24), (-.1, .34), (.55, .34)], "metal", 12, (.30, .36, .30), axis=a, repeat=2)
    m.turned((0, 0, 0), [(.55, .34), (.95, .27), (1.2, .15), (1.3, 0.0)], "metal", 12, (.30, .36, .30), axis=a, repeat=2)
    m.turned((0, 0, 0), [(.35, .348), (.55, .348)], "metal", 12, MARK, axis=a, repeat=2)
    for k in range(4):
        q = math.radians(45 + 90 * k)
        d = np.array([0, math.cos(q), math.sin(q)])
        m.plate([d * .10 + [-1.45, 0, 0], d * .42 + [-1.55, 0, 0], d * .20 + [-.70, 0, 0], d * .42 + [-1.10, 0, 0]], tint=(.24, .28, .24))
    m.turned((0, 0, 0), [(-1.55, .42), (-1.12, .42)], "metal", 12, MARK, axis=a, repeat=2)
    m.inside()
    return m


def wreck(build, seed, bend=9.0, low=.42, high=.95, roll=0.0, pitch=0.0, sink=0.0):
    """What is left: the same thing burnt black, each part bent and pressed down a little on its own."""
    rng = np.random.default_rng(seed)
    m = build()

    def turn(degrees, axis):
        a = math.radians(degrees)
        c, s = math.cos(a), math.sin(a)
        return np.array([[1, 0, 0], [0, c, -s], [0, s, c]]) if axis == 0 else np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])
    whole = turn(roll, 0) @ turn(pitch, 1)
    top = max(q.p[..., 2].max() for q in m.patches)
    pieces = {}
    for q in m.patches:
        pieces.setdefault(q.piece, []).append(q)
    for piece in pieces.values():
        points = np.concatenate([q.p.reshape(-1, 3) for q in piece])
        foot = np.array([*points[:, :2].mean(axis=0), points[:, 2].min()])
        share = min(1, points[:, 2].max() / top * 1.4)
        bent = turn(rng.normal(0, bend * share), 0) @ turn(rng.normal(0, bend * share), 1)
        crush = 1 - (1 - rng.uniform(low, high)) * share
        for q in piece:
            tile, _, shade = q.material.split("|")
            soot = rng.uniform(.10, .24)
            q.material = surface("metal" if tile in ("lamp", "curtain", "ribbon", "dome") else tile, (soot * 1.08, soot, soot * .94), shade == "1")
            q.p = (((q.p - foot) @ bent.T + foot) * [1, 1, crush]) @ whole.T + [0, 0, sink]
            if not sink:
                q.p[..., 2] = np.maximum(q.p[..., 2], -.05)
    return m


def scrap(m, seed, reach, count=9):
    """Pieces that lie around a wreck on land."""
    rng = np.random.default_rng(seed)
    for _ in range(count):
        a, r, s = rng.uniform(0, 2 * math.pi), reach * rng.uniform(.75, 1.35), rng.uniform(.5, 1.5)
        axes = np.linalg.qr(rng.normal(size=(3, 3)))[0]
        if np.linalg.det(axes) < 0:
            axes[2] = -axes[2]
        soot = rng.uniform(.08, .2)
        m.oblique((r * math.cos(a), r * math.sin(a), .15 * s), (s, s * .7, .18), axes, tint=(soot, soot, soot))
    return m


MODELS = {
    "Missile": missile, "Bomb": bomb,
    "Radar": radar, "Launcher": launcher, "Gun": gun, "Depot": depot, "Boat": boat,
    "RadarWreck": lambda: scrap(wreck(radar, 3, 13, .32, .62), 13, 5.5),
    "LauncherWreck": lambda: scrap(wreck(launcher, 4, 8, .42, .75), 14, 5.5),
    "GunWreck": lambda: scrap(wreck(gun, 5, 10, .45, .8), 15, 3.8),
    "DepotWreck": lambda: scrap(wreck(depot, 6, 8, .25, .65), 16, 10, 14),
    "BoatWreck": lambda: wreck(boat, 7, 2.5, .85, 1.0, roll=27, pitch=9, sink=-1.6),
}
