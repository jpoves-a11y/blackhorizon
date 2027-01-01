"""What only the story needs: friends in the air, the aircraft without marks, drones, a raft, a ferry, the platform Vesper, and a hidden airfield.

Made up for this game like everything else here. Each is one mesh with the surfaces of the buildings (`surface_tiles.py`), seen from fifty metres
or more. Axes as for the aircraft: x forward, y right, h up. Aircraft have their origin in the middle; whatever swims or stands has it at the
water line.
"""
import math

import numpy as np

import kestrel_airframe as air
from airbase_kit import UP, WHITE, surface, upright
from combat_kit import DARK, Kit
from kestrel_airframe import Foil
from korshun import FORWARD, Airframe, ring
from meshkit import Model, Patch

GREY, PALE, CYAN = (.40, .45, .49), (.60, .65, .68), (.10, .56, .66)
GRAPHITE, COAL, SLIT = (.060, .064, .070), (.035, .037, .041), (.75, .85, 1.0)
CLOTH, SUNNY, WINDOW = (.93, .93, .90), (.97, .56, .10), (.02, .035, .045)
RUST, OLD, DECK = (.45, .21, .12), (.62, .58, .48), (.33, .34, .34)
# Metres from the sea to the top of the airfield on piles.
QUAY = 9.0


def planar(q, tile=2.0):
    """Texture coordinates from the place in space, for surfaces that were made for another texture."""
    n = np.abs(q.face_normals().sum(axis=(0, 1)))
    a, b = ((0, 1) if n[2] >= max(n[0], n[1]) else (0, 2) if n[1] >= n[0] else (1, 2))
    q.uv, q.uv_exact, q.island = q.p[..., [a, b]] / tile, True, None
    return upright(q)


def kestrel():
    """A friend: the player's own aircraft with the wheels up, in few triangles."""
    lofts, d, m = air.Lofts(), air.Detail(2), Model()
    air.add_body(m, lofts, d)
    air.add_intake(m, lofts, d)
    air.add_canopy(m, lofts, d)
    for side in (1, -1):
        air.add_wing(m, d, side)
    air.add_tail(m, lofts, d)
    air.add_nozzle(m, d)
    air.add_tail_ring(m, lofts, d)
    tints = {"glass": (.02, .03, .035), "dark": (.05, .055, .06), "nozzle": (.15, .15, .16), "burner": (1.0, .46, .14), "flameholder": (.9, .4, .15),
             "duct": (.30, .32, .33), "fan": (.05, .05, .05), "metal": (.42, .44, .46), "well": (.20, .21, .2), "hinge": (.33, .37, .40)}
    out = Kit()
    for q in m.patches:
        up = q.face_normals().sum(axis=(0, 1))[2] * (-1 if q.flip else 1)
        size = np.abs(q.face_normals()).sum()
        tint = tints.get(q.material, PALE if up < -.25 * size else GREY)
        q.material, q.bone, q.weights, q.density = surface("metal", tint), "Body", None, 1.0
        out.add(planar(q))
    # A cyan band round the top of the fin, and one on each wing tip.
    fin = air.fin_foil()
    for face in (1, -1):
        s, v = np.meshgrid(np.array([.02, .3, .66]), np.array([.80, .93]), indexing="ij")
        p = fin.point(s, v, face) + np.array([0, face * .012, 0])
        out.add(planar(Patch(p, facing=(0, face, 0), material=surface("metal", CYAN))))
    for side in (1, -1):
        w = air.WingFoil(side)
        for face in (1, -1):
            y = np.array([3.55, 3.95])
            s, v = np.meshgrid(np.array([.14, .4, .7]), y, indexing="ij")
            try:
                p = w.point(s, v, face)
            except TypeError:
                continue
            out.add(planar(Patch(p + np.array([0, 0, face * .012]), facing=(0, 0, face), material=surface("metal", CYAN))))
    return out


SHAPE = [
    (8.8, -.06, .02, .02, .02), (8.1, -.04, .26, .13, .11), (7.0, .00, .60, .32, .22), (5.8, .05, .90, .52, .30), (4.4, .10, 1.10, .72, .36),
    (2.8, .14, 1.32, .80, .42), (1.0, .14, 1.52, .74, .46), (-1.2, .12, 1.58, .64, .46), (-3.4, .10, 1.44, .52, .40), (-5.4, .08, 1.18, .38, .30),
    (-6.8, .06, .98, .27, .22),
]
SWEPT = Foil((-.4, 1.15, .10), (2.35, 5.35, .02), (4.3, 1.35), (.045, .04), (0, 0, 1))
CANARD = Foil((5.3, .80, .16), (4.1, 2.75, .30), (1.7, .7), (.05, .04), (0, -.06, 1))
LEANING = Foil((-3.1, 1.02, .34), (-5.6, 2.55, 2.45), (3.1, 1.25), (.045, .04), (0, .80, -.60))


def wraith(top=GRAPHITE, below=COAL, band=None):
    """The aircraft without marks. The wings point forward: nobody who has seen that outline once takes it for another."""
    m = Airframe()
    edge = COAL if top == GRAPHITE else below
    # An edge runs all the way round the body, as if it had been folded from two sheets.
    m.shell([ring(x, 0, h, w, up, down, square=1.35, sides=16) for x, h, w, up, down in SHAPE], lambda c: c * [1, 0, 0] + [0, 0, .1], top, below)
    glass = [(6.3, .42, .02, .02), (5.8, .52, .25, .22), (5.0, .66, .35, .36), (4.0, .74, .36, .40), (3.0, .80, .27, .28), (2.1, .84, .03, .03)]
    m.shell([ring(x, 0, h, w, t, .1, square=1.7, sides=14)[:8] for x, h, w, t in glass], lambda c: c * [1, 0, 0] + [0, 0, .5], (.012, .012, .016))
    for side in (1, -1):
        mirror = np.array([1, side, 1])
        # Air goes in above the wings, where nobody on the ground can see it.
        lip = np.array([(3.0, .55, .70), (3.0, 1.12, .52), (2.7, 1.12, .92), (2.7, .60, 1.04)]) * mirror
        back = np.array([(-1.6, .40, .62), (-1.6, 1.24, .42), (-1.6, 1.18, .56), (-1.6, .46, .72)]) * mirror
        for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)):
            m.plate([lip[a], lip[b], back[a], back[b]], tint=top)
        m.plate([lip[0] - [.05, 0, 0], lip[1] - [.05, 0, 0], lip[3] - [.05, 0, 0], lip[2] - [.05, 0, 0]], tint=(.006, .006, .007))
        m.skin(SWEPT, side, [(.86, top), (1, edge)])
        m.skin(CANARD, side, [(1, top)])
        m.skin(LEANING, side, [(.55, top), (.85, band), (1, top)] if band else [(.9, top), (1, edge)])
        # The engine shows as a thin pale slit.
        c = np.array([-6.86, .50 * side, .07])
        m.plate([c + [0, -.40, -.10], c + [0, .40, -.10], c + [0, -.40, .10], c + [0, .40, .10]], tint=SLIT)
        m.oblique((-6.7, .50 * side, .22), (.5, 1.0, .06), np.eye(3), tint=COAL)
        m.oblique((-6.7, .50 * side, -.09), (.5, 1.0, .06), np.eye(3), tint=COAL)
    return m


def drone():
    """No bigger than a car: a wing with a nose, and a propeller that pushes."""
    m = Airframe()
    body = [(1.9, 0, .02, .02), (1.7, 0, .20, .16), (1.0, .02, .30, .26), (0, .03, .31, .28), (-1.1, .03, .24, .22), (-1.7, .03, .14, .14), (-1.75, .03, .01, .01)]
    m.shell([ring(x, 0, h, w, t, t, sides=10) for x, h, w, t in body], lambda c: c * [1, 0, 0], (.22, .24, .25), (.30, .32, .33))
    m.shell([ring(x, 0, 0, w, t, t, sides=10) for x, w, t in ((1.72, .205, .165), (1.60, .235, .195))], lambda c: c * [1, 0, 0], (.95, .27, .07))
    wing, fin = Foil((.9, .18, .02), (-1.1, 2.0, .06), (2.4, .6), (.06, .05), (0, 0, 1)), Foil((-.9, 1.85, .06), (-1.35, 1.95, .75), (.8, .45), (.05, .05), (0, 1, 0))
    for side in (1, -1):
        m.skin(wing, side, [(.72, (.20, .22, .23)), (.90, (.95, .27, .07)), (1, (.20, .22, .23))])
        m.skin(fin, side, [(1, (.20, .22, .23))])
    # The propeller, as a thin disc.
    m.turned((0, 0, .03), [(-1.95, 0.0), (-1.95, .62), (-1.92, .62), (-1.92, 0.0)], "metal", 12, (.30, .31, .32), axis=FORWARD, repeat=1)
    return m


def drover():
    """The transport of the relief flights: a barn with wings. White once, and patched since."""
    m = Airframe()
    body = [(12.0, -.55, .05, .05, .05), (11.5, -.45, .62, .55, .55), (10.4, -.20, 1.25, 1.10, 1.10), (8.8, .0, 1.68, 1.62, 1.45), (6.5, .05, 1.85, 1.90, 1.65),
            (1.0, .05, 1.85, 1.90, 1.70), (-4.0, .05, 1.85, 1.90, 1.68), (-6.8, .42, 1.68, 1.58, 1.35), (-9.6, 1.02, 1.16, 1.02, .82), (-12.4, 1.52, .50, .52, .42),
            (-13.6, 1.70, .04, .04, .04)]
    m.shell([ring(x, 0, h, w, up, down, square=2.4, sides=16) for x, h, w, up, down in body], lambda c: c * [1, 0, 0] + [0, 0, .3], CLOTH, (.74, .75, .74))
    # A band in the colour of the sun round the body, and a patch that somebody has put on with other paint.
    m.shell([ring(x, 0, .05, 1.875, 1.925, 1.72, square=2.4, sides=16) for x in (-1.6, -3.1)], lambda c: c * [1, 0, 0] + [0, 0, .1], SUNNY)
    m.plate([(4.6, 1.885, .1), (2.9, 1.885, .1), (4.6, 1.80, 1.0), (2.9, 1.80, 1.0)], tint=(.80, .82, .84))
    # Windows of the cockpit and a few along the side.
    front = [ring(x, 0, h, w + .015, t + .015, .1, square=2.2, sides=16)[1:8] for x, h, w, t in ((10.55, -.05, 1.20, 1.03), (9.75, .0, 1.46, 1.34))]
    m.shell(front, lambda c: c * [1, 0, 0] + [0, 0, .2], WINDOW)
    for side in (1, -1):
        for x in (6.6, 5.4, 1.6, .4, -.8, -4.6):
            m.plate([(x + .22, 1.868 * side, .55), (x - .22, 1.868 * side, .55), (x + .22, 1.85 * side, 1.0), (x - .22, 1.85 * side, 1.0)], tint=WINDOW)
    wing = Foil((2.6, 0.0, 1.98), (1.35, 14.6, 2.35), (3.9, 1.9), (.15, .12), (0, 0, 1))
    tail, fin = Foil((-10.6, 0.0, 6.0), (-11.5, 5.0, 6.05), (2.6, 1.4), (.09, .09), (0, 0, 1)), Foil((-7.2, 0, 1.6), (-10.4, 0, 6.05), (5.0, 2.7), (.10, .10), (0, 1, 0))
    m.skin(fin, 1, [(.55, CLOTH), (.80, SUNNY), (1, CLOTH)])
    # Two open hands would not be seen from here, but the colour is.
    m.oblique((.9, 0, 2.05), (4.2, 1.9, .7), np.eye(3), tint=CLOTH)
    for side in (1, -1):
        m.skin(wing, side, [(.72, CLOTH), (.90, SUNNY), (1, CLOTH)])
        m.skin(tail, side, [(1, CLOTH)])
        # An engine with a disc of blades, and the bulge for the wheels.
        e = np.array([0, 5.3 * side, 1.95])
        m.turned(e, [(-1.6, 0.0), (-1.5, .22), (.6, .62), (3.0, .66), (4.1, .46), (4.75, .22), (4.95, 0.0)], "metal", 12, CLOTH, axis=FORWARD, repeat=3)
        m.turned(e, [(3.15, .672), (3.6, .60)], "metal", 12, SUNNY, axis=FORWARD, repeat=3)
        for k in range(6):
            q = math.radians(60 * k + 15)
            way, off = np.array([0, math.cos(q), math.sin(q)]), np.array([.10, -math.sin(q) * .16, math.cos(q) * .16])
            hub = e + [4.45, 0, 0]
            m.plate([hub + way * .3 - off, hub + way * .3 + off, hub + way * 2.0 - off * .6, hub + way * 2.0 + off * .6], tint=(.16, .16, .17))
        m.oblique((.4, 2.1 * side, -1.15), (6.0, .95, 1.1), np.eye(3), tint=(.74, .75, .74))
    return m


def raft():
    """A ring full of air with a roof on it. Two people fit in, or one and his bad mood."""
    m = Kit()
    a = np.linspace(0, 2 * math.pi, 13)
    for h, r, tint in ((.20, .24, (.98, .36, .05)), (.58, .21, (.98, .46, .07))):
        b = np.linspace(0, 2 * math.pi, 9)
        rows = [[((1.55 + r * math.cos(v)) * math.cos(u), (1.55 + r * math.cos(v)) * math.sin(u), h + r * math.sin(v)) for v in b] for u in a]
        m.grid(rows, "metal", lambda c, h=h: c - np.concatenate([1.55 * c[..., :2] / np.linalg.norm(c[..., :2], axis=-1, keepdims=True),
                                                                np.full(c.shape[:-1] + (1,), h)], axis=-1), tint)
    m.turned((0, 0, .60), [(0, 1.50), (.55, 1.25), (.95, .62), (1.05, 0.0)], "metal", 12, (.99, .72, .08), repeat=4)
    m.plate([(1.52, -.45, .64), (1.52, .45, .64), (1.20, -.40, 1.24), (1.20, .40, 1.24)], tint=(.05, .05, .06))
    m.rod((0, 0, 1.6), (0, 0, 2.5), .03, tint=(.9, .9, .9), sides=5)
    return m


SHIP = [(-41, 6.6, 5.6), (-34, 7.4, 5.5), (-18, 7.8, 5.5), (4, 7.8, 5.6), (20, 7.2, 5.9), (31, 5.0, 6.5), (38, 2.4, 7.1), (43, .10, 7.6)]


def ferry():
    """Ninety metres of white steel with a funnel in the colour of the sun."""
    m = Kit()

    def strake(low, high, tint):
        for s in (1, -1):
            rows = [[(x - max(0, x - 22) * .16 * (1 - t) * 2, s * w * (.62 + .38 * min(1, t * 1.5) ** .6), -2.0 + (d + 2.0) * t) for t in np.linspace(low, high, 3)]
                    for x, w, d in SHIP]
            m.grid(rows, "metal", (0, s, -.05), tint)
    strake(0, .36, (.36, .12, .09))
    strake(.36, .62, (.10, .24, .38))
    strake(.62, 1.0, (.93, .94, .93))
    m.grid([[(x, y * w, d) for y in (-1, 1)] for x, w, d in SHIP], "metal", UP, (.42, .50, .46))
    x, w, d = SHIP[0]
    m.quad((x, 0, (d - 2) / 2), (0, 1, 0), UP, 2 * w * .97, d + 2, "metal", (.93, .94, .93))
    m.quad((x - .06, 0, 2.6), (0, 1, 0), UP, 8.6, 4.2, "shutter", (.75, .78, .8))
    white = (.95, .95, .93)
    m.block(-34, 24, -6.6, 6.6, 5.5, 8.4, "ribbon", None, white, fit=True, shade=False)
    m.block(-34.4, 24.6, -7.0, 7.0, 8.4, 8.8, "metal", "metal", white, (.52, .58, .55), bottom=True, shade=False)
    m.block(-27, 20, -5.6, 5.6, 8.8, 11.6, "ribbon", None, white, fit=True, shade=False)
    m.block(-27.6, 21, -6.2, 6.2, 11.6, 12.0, "metal", "metal", white, (.52, .58, .55), bottom=True, shade=False)
    m.block(11, 19, -6.6, 6.6, 12.0, 14.9, "curtain", None, white, fit=True, shade=False)
    m.block(10.5, 19.7, -6.9, 6.9, 14.9, 15.3, "metal", "metal", white, white, bottom=True, shade=False)
    m.block(-14, -7, -2.2, 2.2, 12.0, 18.5, "metal", "metal", SUNNY, DARK, shade=False)
    m.block(-14.1, -6.9, -2.3, 2.3, 15.4, 16.9, "metal", None, white, shade=False)
    m.rod((14, 0, 15.3), (13, 0, 22.5), .22, r1=.08, tint=white)
    m.rod((13.4, -2.4, 19.0), (13.4, 2.4, 19.0), .09, tint=white, sides=4)
    for s in (1, -1):
        for x in (-22, -16, 0, 6):
            m.turned((x - 2.0, s * 6.7, 13.0), [(0, 0.0), (.4, .7), (3.6, .7), (4.0, 0.0)], "metal", 8, (.98, .42, .08), axis=FORWARD, repeat=1)
    return m


def vesper():
    """The old platform on the line: four legs, one deck on another, a tower, and more antennas than a gas field needs."""
    m = Kit()
    for x in (-22, 22):
        for y in (-16, 16):
            m.turned((x, y, -8), [(0, 3.6), (12, 3.6), (12.6, 2.9), (32, 2.9)], "metal", 12, OLD, repeat=5)
            m.turned((x, y, -1.5), [(0, 3.68), (4.2, 3.68)], "metal", 12, RUST, repeat=5)
    for x0, y0, x1, y1 in ((-22, -16, 22, -16), (-22, 16, 22, 16), (-22, -16, -22, 16), (22, -16, 22, 16)):
        m.rod((x0, y0, 6), (x1, y1, 6), .8, tint=RUST, sides=6)
        m.rod((x0, y0, 7), (x1, y1, 21), .55, tint=OLD, sides=6)
        m.rod((x1, y1, 7), (x0, y0, 21), .55, tint=OLD, sides=6)
    m.block(-28, 28, -21, 21, 21.5, 24.5, "corrugated", "metal", OLD, DECK, bottom=True, shade=False)
    m.block(-27, 27, -20, 20, 24.5, 30.5, "corrugated", None, (.50, .47, .40), shade=False, sides="fblr")
    m.block(-28, 28, -21.5, 21.5, 30.5, 32.0, "metal", "metal", (.92, .70, .16), DECK, bottom=True, shade=False)
    # Houses on the top deck. They are the newest thing here.
    m.block(-26, -8, -18, -4, 32, 41, "ribbon", "roofing", (.80, .80, .76), (.4, .4, .4), fit=True, shade=False)
    m.block(-24, -10, -16, -6, 41, 45, "curtain", "roofing", (.70, .72, .72), (.4, .4, .4), fit=True, shade=False)
    m.block(8, 25, -19, -7, 32, 38, "corrugated", "metal", GRAPHITE, GRAPHITE, shade=False)
    m.block(10, 23, 8, 18, 32, 37, "corrugated", "metal", (.55, .30, .16), RUST, shade=False)
    for x, y, r, h in ((-19, 13, 4.2, 9.5), (-10, 14, 3.4, 8.0)):
        m.turned((x, y, 32), [(0, r), (h, r), (h + 1.0, r * .55), (h + 1.2, 0.0)], "metal", 14, (.72, .71, .66), repeat=6)
    # The tower. Its red lamp is the one that flight 117 has seen.
    foot, top = 5.2, 1.3
    corner = [(-1, -1), (1, -1), (1, 1), (-1, 1)]

    def at(k, h):
        w = foot + (top - foot) * (h - 32) / 62
        return np.array([corner[k % 4][0] * w, corner[k % 4][1] * w, h])
    levels = np.linspace(32, 94, 9)
    for k in range(4):
        m.rod(at(k, 32), at(k, 94), .42, tint=RUST, sides=5)
        for i, (a, b) in enumerate(zip(levels[:-1], levels[1:])):
            m.rod(at(k, a), at(k + 1, b) if i % 2 else at(k + 1, a), .20, tint=OLD, sides=4)
            m.rod(at(k + (i + k) % 2, a), at(k + (i + k + 1) % 2, b), .22, tint=OLD, sides=4)
    m.block(-1.9, 1.9, -1.9, 1.9, 93.6, 94.6, "metal", "metal", DARK, DARK, bottom=True, shade=False)
    m.rod((0, 0, 94.6), (0, 0, 97), .12, tint=DARK, sides=5)
    # A boom for the flame that has not burnt for years, a crane, and a round deck for helicopters that says H to nobody.
    m.rod((26, 14, 32), (47, 26, 52), .6, r1=.4, tint=RUST, sides=6)
    m.rod((26, 18, 31), (47, 26, 52), .35, tint=OLD, sides=5)
    m.turned((14, 0, 32), [(0, 1.5), (9, 1.5), (9.6, 1.9), (11.5, 1.9), (12, 0.0)], "metal", 10, (.92, .70, .16), repeat=3)
    m.rod((14, 0, 42), (14, -26, 57), .55, r1=.3, tint=(.92, .70, .16), sides=6)
    m.turned((-34, 0, 33.5), [(0, 0.0), (0, 11.5), (.8, 11.5), (.8, 0.0)], "metal", 20, (.36, .40, .38), repeat=8)
    m.turned((-34, 0, 34.31), [(0, 7.2), (.02, 6.4)], "metal", 20, (.90, .88, .80), repeat=8)
    for y in (-7, 7):
        m.rod((-34, y, 33.6), (-26, y * .8, 24), .45, tint=OLD, sides=5)
    # What does not belong on a gas platform: dishes and domes, matt and new.
    for x, y, h, r in ((16, -13, 38, 4.0), (22, -10, 38, 2.6), (-17, -11, 45, 3.2)):
        m.turned((x, y, h), [(0, r * .75), (r * .55, r), (r * 1.15, r * .86), (r * 1.62, r * .45), (r * 1.78, 0.0)], "dome", 14, (.20, .21, .22), repeat=6)
    for x, y, h in ((9, -18, 38), (24, -18, 38), (-9, -17, 41)):
        m.rod((x, y, h), (x, y, h + 14), .14, r1=.05, tint=DARK, sides=5)
    return m


def put(m, model, at, turn):
    """Another model inside this one, turned to the right by so many degrees."""
    a = math.radians(turn)
    spin = np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])
    for q in model.patches:
        q.p = q.p @ spin.T + np.asarray(at, float)
        m.add(q)


def painted(ring_or_star, paint):
    """The aircraft without marks, on its wheels, with a coat of grey and the marks of whoever is to blame today."""
    m = wraith((.50, .54, .56), (.40, .43, .45), paint)
    for x, y, r in ((5.2, 0, .24), (-1.7, 1.25, .36), (-1.7, -1.25, .36)):
        m.rod((x, y, -.2), (x, y, -1.45), .08, tint=(.8, .8, .78), sides=5)
        m.turned((x, y - .13, r - 1.72), [(0, 0.0), (0, r), (.26, r), (.26, 0.0)], "metal", 10, (.06, .06, .065), axis=(0, 1, 0), repeat=1)
    for y in (3.04, -3.04):
        at = np.array([-.65, y, .20])
        if ring_or_star == "ring":
            m.turned(at, [(0, .96), (.01, .62)], "metal", 20, paint, repeat=1)
            m.turned(at, [(0, .27), (.01, 0.0)], "metal", 10, paint, repeat=1)
        else:
            a, r = np.radians(np.arange(0, 361, 36)), np.array([1.05, .44] * 5 + [1.05])
            out = at + np.stack([np.cos(a) * r, np.sin(a) * r, np.zeros(11)], axis=1)
            m.add(planar(Patch(np.stack([np.repeat(at[None], 11, axis=0), out]), facing=UP, material=surface("metal", paint))))
    return m


def strip():
    """The airfield that is on no map: a runway on piles at the end of the fjord, and two steel doors in the rock.

    The origin is the sea below the place in front of the doors. The runway goes by on its left, and on its right is the rock.
    """
    m = Kit()
    old, tar, pale, rock = (.55, .55, .52), (.15, .16, .17), (.88, .88, .84), (.43, .43, .39)
    top, x0, x1 = QUAY, -330, 230
    # The runway with its edges, and a square of concrete before the doors.
    m.block(x0, x1, -62, -12, 7.4, top, "concrete", None, old, bottom=True, shade=False)
    for y0, y1, tint in ((-62, -54, old), (-54, -20, tar), (-20, -12, old)):
        m.quad(((x0 + x1) / 2, (y0 + y1) / 2, top), (0, 1, 0), (1, 0, 0), y1 - y0, x1 - x0, "concrete", tint)
    m.block(-62, 62, -12, 14, 7.4, top, "concrete", "concrete", old, old, bottom=True, sides="fbr", shade=False)
    for x in np.arange(x0 + 10, x1, 30):
        for y in (-56, -37, -18):
            m.turned((x, y, -10), [(0, 1.05), (17.4, 1.05)], "concrete", 6, (.42, .42, .39), repeat=2)
        m.block(x - .8, x + .8, -60, -14, 6.2, 7.4, "concrete", None, (.42, .42, .39), bottom=True, shade=False)
    for x in (-54, -18, 18, 54):
        m.turned((x, 2, -10), [(0, 1.05), (17.4, 1.05)], "concrete", 6, (.42, .42, .39), repeat=2)
    # Paint on the runway. It is the only thing here that is put on afresh every year.
    mark = top + .08
    for x in np.arange(x0 + 62, x1 - 50, 36):
        m.quad((x, -37, mark), (0, 1, 0), (1, 0, 0), .9, 18, "metal", pale)
    for y in (-52.6, -21.4):
        m.quad(((x0 + x1) / 2, y, mark), (0, 1, 0), (1, 0, 0), .9, x1 - x0 - 8, "metal", pale)
    for x in (x0 + 20, x1 - 20):
        for y in (-50, -46.4, -42.8, -39.2, -34.8, -31.2, -27.6, -24):
            m.quad((x, y, mark), (0, 1, 0), (1, 0, 0), 1.7, 22, "metal", pale)
    for x in (-7.6, 7.6):
        m.quad((x, -14.6, mark), (0, 1, 0), (1, 0, 0), 11.4, .5, "metal", (.90, .66, .12))
    # A front of concrete before the rock, green with age on top, and the two doors.
    for a, b in ((-34, -24), (24, 34)):
        m.block(a, b, 12, 34, -6, 25, "concrete", None, rock, sides="fbl", shade=False)
    m.block(-24, 24, 12, 34, 20.5, 25, "concrete", None, rock, bottom=True, sides="l", shade=False)
    m.quad((0, 23, 25), (0, 1, 0), (1, 0, 0), 22, 68, "concrete", (.25, .28, .20))
    for a, b, edge in ((-24, 0, -1), (0, 24, 0)):
        m.block(a, b, 13.0, 13.5, top, 20.5, "shutter", None, (.40, .44, .46), sides="l", fit=True, shade=False)
        m.block(edge, edge + 1, 12.9, 13.0, top, 20.5, "stripes", None, WHITE, sides="fbl", shade=False)
    # Boxes that came over the sea, and a mast.
    for x, h, tint in ((-52, 0, (.42, .20, .12)), (-38.4, 0, (.20, .30, .33)), (-46, 2.7, (.47, .43, .30))):
        m.block(x - 6, x + 6, 6.5, 9.0, top + h, top + h + 2.6, "corrugated", "metal", tint, tint, shade=False)
    levels = np.linspace(top, 41, 6)
    for i, (a, b) in enumerate(zip(levels[:-1], levels[1:])):
        m.rod((54, 9, a), (54, 9, b), .42 - .05 * i, tint=(.70, .16, .09) if i % 2 == 0 else pale, sides=6, r1=.37 - .05 * i)
    for h, wide in ((30, 2.6), (35, 1.9), (39, 1.2)):
        m.rod((54 - wide, 9, h), (54 + wide, 9, h), .09, tint=DARK, sides=4)
    return m


def twins():
    """What is going on there before breakfast: the doors stand open, before them stands the same aircraft twice, with two tins of paint, and behind them the 117.

    Goes onto the airfield, with the same origin.
    """
    m, top, amber, cyan = Kit(), QUAY, (.93, .58, .07), (.28, .70, .84)
    # The gap between the doors is as dark as the rock behind it, but for a few lamps.
    m.wall("left", -12.8, -8.6, 8.6, top, 20.4, "metal", (.012, .014, .017), shade=False)
    for x in (-4.6, 0, 4.6):
        m.quad((x, 12.7, 18.2), (-1, 0, 0), UP, 2.2, .5, "lamp", (1.0, .86, .58))
    # Behind them stands something long and white with all its windows dark. One sees only the middle of it.
    dim = (.50, .50, .47)
    parts = [(0, 17.0, .55, 4.15, dim), (0, 17.0, .55, 1.05, (.26, .27, .28)), (1.8, 5.4, 4.15, 4.6, dim), (-4.9, 1.8, .9, 4.15, (.62, .34, .07)), (1.0, 7.0, .75, 2.0, (.40, .41, .39))]
    parts += [(x, .55, 2.55, 3.1, WINDOW) for x in (-7.4, -2.8, -1.0, .8, 2.6, 4.4, 6.2)] + [(x, 1.1, 0, 1.1, DARK) for x in (-.2, 2.1)]
    for k, (x, wide, low, high, tint) in enumerate(parts):
        m.quad((x, 12.78 - .008 * k, top + (low + high) / 2), (-1, 0, 0), UP, wide, high - low, "metal", tint)
    for x in (-8.6, 8.6):
        m.block(x - .5, x + .5, 12.6, 12.9, top, 20.5, "stripes", None, WHITE, sides="fbl", shade=False)
    put(m, painted("ring", cyan), (-7.6, -1.5, top + 1.72), -90)
    put(m, painted("star", amber), (7.6, -1.5, top + 1.72), -90)
    m.block(-1.5, 1.5, 2.2, 3.8, top + .35, top + .55, "metal", "metal", DARK, DARK, bottom=True, shade=False)
    for x, tint in ((-.72, cyan), (.72, amber)):
        m.turned((x, 3.0, top + .55), [(0, .55), (1.15, .55), (1.15, .46), (1.02, .46)], "metal", 10, (.66, .68, .69), repeat=1)
        m.turned((x, 3.0, top + 1.6), [(0, .46), (.01, 0.0)], "metal", 10, tint, repeat=1)
    for x in (-1.1, 1.1):
        for y in (2.35, 3.65):
            m.turned((x, y - .08, top + .2), [(0, 0.0), (0, .2), (.16, .2), (.16, 0.0)], "metal", 8, DARK, axis=(0, 1, 0), repeat=1)
    # The man with the brush stands on a box behind a wing.
    at = np.array([10.7, 1.45, top + .6])
    m.block(at[0] - .9, at[0] + .9, .95, 1.95, top, at[2], "metal", "metal", (.45, .33, .20), (.50, .38, .24), shade=False)
    cloth, skin = (.16, .19, .22), (.66, .46, .34)
    for s in (-.13, .13):
        m.rod(at + [s, 0, 0], at + [s * .8, 0, .88], .085, tint=cloth, sides=6)
    m.oblique(at + [0, -.03, 1.17], (.44, .26, .62), np.eye(3), tint=cloth)
    m.turned(at + [0, -.05, 1.50], [(0, 0.0), (.05, .10), (.15, .125), (.25, .10), (.30, 0.0)], "metal", 8, skin, repeat=1)
    m.rod(at + [-.27, -.02, 1.42], at + [-.40, -.50, 1.24], .05, tint=cloth, sides=5)
    m.rod(at + [-.40, -.50, 1.24], at + [-.42, -.95, 1.30], .02, tint=(.70, .22, .17), sides=4)
    m.rod(at + [.27, 0, 1.42], at + [.34, -.06, .86], .05, tint=cloth, sides=5)
    # A tractor.
    m.block(24, 28, -3.2, -1.0, top + .5, top + 1.5, "metal", "metal", (.90, .66, .12), (.90, .66, .12), bottom=True, shade=False)
    m.block(24.1, 25.6, -3.0, -1.2, top + 1.5, top + 2.5, "metal", "metal", DARK, (.90, .66, .12), shade=False)
    for x in (24.9, 27.3):
        for y in (-3.35, -1.05):
            m.turned((x, y, top + .5), [(0, 0.0), (0, .5), (.2, .5), (.2, 0.0)], "metal", 10, DARK, axis=(0, 1, 0), repeat=1)
    return m


MODELS = {"Kestrel": kestrel, "Drover": drover, "Wraith": wraith, "Drone": drone, "Raft": raft, "Ferry": ferry, "Vesper": vesper, "Strip": strip,
          "Twins": twins}
