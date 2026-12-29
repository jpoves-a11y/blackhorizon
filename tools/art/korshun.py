"""The VK-27 Korshun, the opponent in the air, whole and shot down.

An aircraft of this game that copies no real one. What counts is the outline: two engines far apart, two tall square fins and the orange-red
marks of the other side tell it from the Kestrel from far away. Up close there is little detail. It uses the surfaces of the buildings
(`surface_tiles.py`). Axes as for the aircraft: x forward, y right, h up, origin in its middle.
"""
import math

import numpy as np

from airbase_kit import surface, upright
from combat_kit import DARK, MARK, Kit
from kestrel_airframe import Foil
from meshkit import Patch

TOP, BELLY, GLASS, FIRE = (.105, .15, .185), (.50, .55, .56), (.012, .02, .028), (1.0, .42, .10)
FORWARD = (1, 0, 0)
# x, height of the middle, half width, half height above and below it.
BODY = [
    (8.3, -.12, .02, .02, .02), (7.9, -.10, .15, .14, .14), (7.2, -.06, .31, .29, .28), (6.2, .00, .49, .48, .44), (5.0, .07, .64, .66, .56),
    (3.6, .12, .80, .84, .64), (2.0, .15, .98, .90, .68), (.2, .16, 1.10, .80, .64), (-1.8, .14, 1.04, .66, .56), (-3.8, .12, .84, .50, .46),
    (-5.8, .10, .52, .34, .32), (-7.4, .08, .22, .17, .17), (-8.1, .07, .02, .02, .02),
]
CANOPY = [(5.9, .52, .03), (5.55, .60, .24), (5.0, .70, .37), (4.2, .78, .42), (3.3, .82, .38), (2.5, .84, .24), (1.8, .84, .03)]
CANOPY_HEIGHT = [.02, .24, .44, .54, .44, .26, .02]
# x, half width, half height, and how square: 2 is round.
NACELLE = [(2.0, .55, .60, 7), (.8, .60, .64, 5), (-1.0, .68, .68, 3.6), (-3.2, .76, .73, 2.8), (-5.6, .78, .75, 2.3), (-7.2, .70, .70, 2), (-7.9, .60, .60, 2)]
APART, ENGINE = 1.95, -.15
WING = Foil((2.5, 1.0, .44), (-2.7, 5.6, .22), (6.4, 1.9), (.045, .04), (0, .05, 1))
FIN = Foil((-3.5, 2.25, .40), (-4.6, 2.45, 3.75), (3.5, 2.9), (.05, .045), (0, 1, -.06))
TAIL = Foil((-5.8, 2.5, -.10), (-7.4, 4.75, -.28), (2.6, 1.3), (.045, .04), (0, .08, 1))
CHORDWISE = np.array([0, .012, .05, .16, .38, .68, 1.0])
# Share of the span at which the left wing breaks off, right beside the engine.
TORN = .43


class Airframe(Kit):
    def skin(self, foil, side, bands, start=0.0):
        """Both faces and the tip of a wing or fin. `bands` are shares of the span with the colour that ends there; `side` 1 is right."""
        mirror = np.array([1, side, 1])
        with self.whole():
            for end, tint in bands:
                for face in (1, -1):
                    s, v = np.meshgrid(CHORDWISE, np.linspace(start, end, 3), indexing="ij")
                    q = Patch(foil.point(s, v, face) * mirror, facing=foil.normal * mirror * face, material=surface("metal", tint), uv_exact=True)
                    q.uv = np.stack([-foil.mid(s, v)[..., 0], v * foil.span], axis=-1) / 2
                    self.add(upright(q))
                start = end
            self.rib(foil, side, bands[-1][0], bands[-1][1])

    def rib(self, foil, side, v, tint, inwards=False):
        """A cut through a wing, seen from its tip, or from the body."""
        mirror, across = np.array([1, side, 1]), np.full(len(CHORDWISE), float(v))
        outwards = (foil.tip - foil.root) * [0, 1, 1] * mirror * (-1 if inwards else 1)
        q = Patch(np.stack([foil.point(CHORDWISE, across, 1), foil.point(CHORDWISE, across, -1)]) * mirror, facing=outwards, material=surface("metal", tint))
        q.uv, q.uv_exact = q.uv / 2, True
        self.add(upright(q))

    def shell(self, rows, middle, tint, belly=None, outside=True):
        """A body from rings of points. The lower half can have a colour of its own."""
        rows = np.asarray(rows, float)
        half = rows.shape[1] // 2

        def out(c):
            return (c - middle(c)) * (1 if outside else -1)
        with self.whole():
            for part, colour in ((rows[:, :half + 1], tint), (rows[:, half:], belly or tint)):
                self.grid(part, "metal", out, colour)

    def wing(self, side, start=0.0):
        self.skin(WING, side, [(.50, TOP), (.66, MARK), (1, TOP)], start)
        # A slim pod at the tip, and two missiles under the wing.
        tip = WING.tip * [1, side, 1]
        self.turned(tip, [(-2.5, 0.0), (-2.3, .09), (.7, .09), (1.1, 0.0)], "metal", 8, MARK, axis=FORWARD, repeat=1)
        for v, x in ((.42, .2), (.72, -1.0)):
            y, h = WING.root[1:] + (WING.tip - WING.root)[1:] * v
            at = np.array([x, side * y, h - .42])
            self.turned(at, [(-1.6, 0.0), (-1.6, .11), (1.0, .11)], "metal", 8, (.9, .9, .88), axis=FORWARD, repeat=1)
            self.turned(at, [(1.0, .11), (1.35, .08), (1.6, 0.0)], "metal", 8, MARK, axis=FORWARD, repeat=1)
            self.plate([at + [-.7, 0, .08], at + [.5, 0, .08], at + [-.7, 0, .42], at + [.3, 0, .42]], tint=DARK)
            for d in ((0, .34, 0), (0, -.34, 0), (0, 0, -.34)):
                self.plate([at + [-1.55, 0, 0], at + [-1.0, 0, 0], at + d + [-1.65, 0, 0], at + d + [-1.35, 0, 0]], tint=DARK)


def ring(x, y, h, wide, up, down, square=2.0, sides=16):
    """Points around a body, over the top first: a circle for `square` 2 and nearly a box for 8."""
    a = np.linspace(0, 2 * math.pi, sides + 1)
    c, s = np.cos(a), np.sin(a)
    r = (np.abs(c) ** square + np.abs(s) ** square) ** (-1 / square)
    return np.stack([np.full_like(a, x), y + c * r * wide, h + s * r * np.where(s > 0, up, down)], axis=-1)


def fighter(left=True):
    m = Airframe()
    m.shell([ring(x, 0, h, w, up, down) for x, h, w, up, down in BODY], lambda c: c * [1, 0, 0] + [0, 0, .1], TOP, BELLY)
    m.shell([ring(x, 0, h, w, w, w) for x, h, w in ((7.35, -.07, .29), (7.0, -.05, .355))], lambda c: c * [1, 0, 0], MARK)
    m.rod((8.2, 0, -.12), (8.8, 0, -.12), .03, tint=DARK, sides=5)
    m.shell([ring(x, 0, h, w, t, .1, sides=14)[:8] for (x, h, w), t in zip(CANOPY, CANOPY_HEIGHT)], lambda c: c * [1, 0, 0] + [0, 0, .5], GLASS)
    # The frame of the canopy, a gun on the left, and a mast behind.
    m.shell([ring(x, 0, h, w + .015, t + .02, .1, sides=14)[:8] for x, h, w, t in ((4.75, .73, .395, .485), (4.55, .75, .405, .51))],
            lambda c: c * [1, 0, 0] + [0, 0, .5], DARK)
    m.oblique((4.2, -.66, .42), (1.6, .16, .16), np.eye(3), tint=DARK)
    m.plate([(.6, 0, .9), (1.2, 0, .9), (.5, 0, 1.3), (.8, 0, 1.3)], tint=DARK)
    for side in (1, -1):
        y = side * APART
        rows = [ring(x, y, ENGINE, w, h, h, square) for x, w, h, square in NACELLE]
        # The upper lip of the intake reaches further forward than the lower one.
        rows[0][:, 0] += .55 * (rows[0][:, 2] - ENGINE)

        def middle(c, y=y):
            return c * [1, 0, 0] + [0, y, ENGINE]
        m.shell(rows, middle, TOP, BELLY)
        lip = rows[0]
        inner = (lip - [0, y, ENGINE]) * [1, .86, .86] + [0, y, ENGINE]
        deep = inner - [1.1, 0, 0]
        m.shell([lip, inner], lambda c: c - [1, 0, 0], MARK)
        m.shell([inner, deep], middle, DARK, outside=False)
        m.shell([deep, deep * [1, 0, 0] + [0, y, ENGINE]], lambda c: c - [1, 0, 0], (.02, .02, .02))
        # Nozzle, and the hot end of the engine deep inside.
        out = (0, y, ENGINE)
        m.turned(out, [(-8.5, .53), (-8.1, .62), (-7.75, .64)], "metal", 14, (.16, .16, .17), axis=FORWARD, repeat=4)
        m.turned(out, [(-8.5, .53), (-8.42, .49), (-7.7, .50)], "metal", 14, (.10, .09, .09), axis=FORWARD, repeat=4)
        m.patches[-1].flip = not m.patches[-1].flip
        upright(m.patches[-1])
        m.shell([ring(-7.7, y, ENGINE, .50, .50, .50, sides=14), ring(-7.72, y, ENGINE, .01, .01, .01, sides=14)], lambda c: c + [1, 0, 0], FIRE)
        # The root of the wing runs far forward over the intake.
        root = [(5.1, .60, .36), (3.6, 1.35, .47), (2.2, 2.45, .46), (-.5, 2.45, .42), (-.5, .60, .46)]
        m.plate([np.array(p) * [1, side, 1] for p in (root[0], root[1], root[4], root[4])], tint=TOP)
        m.plate([np.array(p) * [1, side, 1] for p in (root[1], root[2], root[4], root[3])], tint=TOP)
        m.skin(FIN, side, [(.60, TOP), (.90, MARK), (1, TOP)])
        m.skin(TAIL, side, [(1, TOP)])
        if side > 0 or left:
            m.wing(side)
    return m


def burnt(m, seed):
    rng = np.random.default_rng(seed)
    soot = {}
    for q in m.patches:
        s = soot.setdefault(q.piece, rng.uniform(.09, .22))
        q.material = surface("metal", (s * 1.08, s, s * .94))
    return m


def fighter_wreck():
    """Shot down: burnt, and the left wing is gone. Where it broke there is still fire."""
    m = fighter(left=False)
    m.skin(WING, -1, [(TORN, TOP)])
    burnt(m, 21)
    m.rib(WING, -1, TORN + .002, FIRE)
    return m


def fighter_wing():
    """The left wing on its own, around its middle."""
    m = Airframe()
    m.wing(-1, start=TORN)
    burnt(m, 22)
    m.rib(WING, -1, TORN, FIRE, inwards=True)
    points = np.concatenate([q.p.reshape(-1, 3) for q in m.patches])
    middle = (points.min(axis=0) + points.max(axis=0)) / 2
    for q in m.patches:
        q.p = q.p - middle
    return m


MODELS = {"Fighter": fighter, "FighterWreck": fighter_wreck, "FighterWing": fighter_wing}
