"""Cockpit, seat and pilot of the Kestrel."""
import math

import numpy as np

import kestrel_shape as k
from kestrel_airframe import on
from meshkit import Patch, arclength, box, lathe, pchip, plate, slab, sweep, tube

EYE = np.array([3.95, 0.0, 1.18])
# Instrument panel: a plane through this point, leaning back towards the windshield at the top.
PANEL_TOP, PANEL_FOOT = np.array([4.535, 0, 1.015]), np.array([4.450, 0, 0.36])
PANEL_UP = (PANEL_TOP - PANEL_FOOT) / np.linalg.norm(PANEL_TOP - PANEL_FOOT)
RIGHT = np.array([0, 1.0, 0])
PANEL_OUT = np.cross(PANEL_UP, RIGHT)
PANEL_OUT = PANEL_OUT if PANEL_OUT[0] < 0 else -PANEL_OUT
CONSOLE_H = 0.58
STICK, THROTTLE, THROTTLE_TRAVEL = np.array([4.08, 0.345, CONSOLE_H]), np.array([3.93, -0.345, CONSOLE_H]), 0.20
SCREENS = {"Left": (-0.155, 0.885, 0.150), "Right": (0.155, 0.885, 0.150), "Standby": (0.0, 0.795, 0.086)}
HUD_DISTANCE = 0.62


def on_panel(y, h, out=0.0):
    f = (h - PANEL_FOOT[2]) / (PANEL_TOP[2] - PANEL_FOOT[2])
    return PANEL_FOOT + (PANEL_TOP - PANEL_FOOT) * f + RIGHT * y + PANEL_OUT * out


def screen_frames():
    """Centre, right and up vectors and size of every display, for the line pages drawn on them."""
    return {n: (on_panel(y, h, 0.0065), RIGHT, PANEL_UP, size) for n, (y, h, size) in SCREENS.items()}


_brow_w = pchip([5.22, 5.1, 4.9, 4.7, 4.5], [.13, .20, .28, .335, .365])
_brow_top = pchip([5.22, 5.1, 4.9, 4.7, 4.5], [.565, .655, .80, .93, 1.035])
_brow_foot = pchip([5.22, 5.1, 4.9, 4.7, 4.5], [.49, .50, .53, .57, .60])


def brow(x, j, drop=0.0, shrink=0.0):
    x, j = np.broadcast_arrays(np.asarray(x, float), np.asarray(j, float))
    top, foot = _brow_top(x) - drop, _brow_foot(x)
    return np.stack([x, (_brow_w(x) - shrink) * j, foot + (top - foot) * (1 - np.abs(j) ** 5)], axis=-1)


def add_panel(m, d):
    # Coaming with a rolled edge, and the panel face below it.
    x = np.array([5.22, 5.1, 4.98, 4.84, 4.7, 4.58, 4.50])
    j = np.sin(np.linspace(-1, 1, d.n(22, 8) + 1) * math.pi / 2)
    m.add(Patch(brow(x[:, None], j[None, :]), island="coaming", material="coaming", facing=(0, 0, 1)))
    lip = [brow(4.50, j), brow(4.488, j, 0.004), brow(4.482, j, 0.012, 0.004), brow(4.490, j, 0.020, 0.010), brow(4.535, j, 0.022, 0.012)]
    m.add(Patch(np.array(lip), material="coaming", facing=(-1, 0, 0)))
    rows = np.linspace(0, 1, 9)
    grid = []
    for r in rows:
        h = 0.36 + (1.012 - 0.36) * r
        half = 0.366 * (1 - np.clip((h - 0.60) / 0.435, 0, 1)) ** 0.2
        grid.append([on_panel(half * t, h) for t in np.linspace(-1, 1, 13)])
    grid = np.array(grid)
    uv = np.stack([grid[..., 1], (grid[..., 2] - 0.7) * 1.0085], axis=-1)
    m.add(Patch(grid, uv=uv, uv_exact=True, island="panel", material="panel", facing=PANEL_OUT))
    if d.level:
        return
    axes = (RIGHT, PANEL_UP, PANEL_OUT)
    for name, (y, h, size) in SCREENS.items():
        big = name != "Standby"
        rim, depth = (0.014, 0.016) if big else (0.007, 0.012)
        for sx, sy, w, t in ((0, 1, size + 2 * rim, rim), (0, -1, size + 2 * rim, rim), (1, 0, rim, size), (-1, 0, rim, size)):
            c = on_panel(y, h, depth / 2) + RIGHT * sx * (size + rim) / 2 + PANEL_UP * sy * (size + rim) / 2
            m.add(*box(c, (w, t, depth), axes, material="bezel"))
        m.add(plate(on_panel(y, h, 0.005), RIGHT, PANEL_UP, size, size, material="screen", island=f"screen{name}", density=0.5))
        if big:
            for n in range(5):
                o = (n - 2) * 0.025
                for sx, sy in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                    edge = (size + rim) / 2
                    c = on_panel(y, h, depth) + RIGHT * (sx * edge + (o if sy else 0)) + PANEL_UP * (sy * edge + (o if sx else 0))
                    m.add(*box(c, (.0135 if sy else .008, .0135 if sx else .008, .007), axes, material="key"))
    # Up-front controls between the displays.
    m.add(*box(on_panel(0, 0.925, 0.014), (0.116, 0.150, 0.028), axes, material="bezel"))
    m.add(plate(on_panel(0, 0.925, 0.0285), RIGHT, PANEL_UP, 0.112, 0.146, island="upfront", material="bezel", density=1.6))
    for r in range(4):
        for c in range(3):
            m.add(*box(on_panel((c - 1) * 0.024 - 0.012, 0.935 - r * 0.0185, 0.031), (0.019, 0.0135, 0.006), axes, material="key"))
    for r in range(3):
        m.add(*box(on_panel(0.044, 0.930 - r * 0.024, 0.031), (0.016, 0.015, 0.006), axes, material="key"))
    for s in (1, -1):
        m.add(lathe(on_panel(0.040 * s, 0.862, 0.028), PANEL_OUT, [(0, .009), (.012, .008), (.013, 0)], 12, material="knob"))
    # Gear handle, on the left where a hand on the throttle finds it.
    base = on_panel(-0.275, 0.665, 0.0)
    m.add(*box(base + PANEL_OUT * .008, (0.052, 0.105, 0.016), axes, material="bezel"))
    m.add(tube(base + PANEL_OUT * .012 + PANEL_UP * .02, base + PANEL_OUT * .062 - PANEL_UP * .012, .0055, sides=8, material="chrome"))
    m.add(lathe(base + PANEL_OUT * .066 - PANEL_UP * .012 - RIGHT * .011, RIGHT, [(0, 0), (.001, .017), (.021, .017), (.022, 0)], 16, material="gearknob"))
    # Rows of switches and round gauges under the displays.
    for n in range(4):
        gauge(m, on_panel(0.20 + 0.062 * (n % 2), 0.70 - 0.062 * (n // 2)), 0.026)
    for n in range(6):
        toggle(m, on_panel(-0.21 + 0.026 * n, 0.70), PANEL_OUT, PANEL_UP)
    for n in range(5):
        toggle(m, on_panel(-0.19 + 0.026 * n, 0.635), PANEL_OUT, PANEL_UP)
    for n in range(4):
        m.add(lathe(on_panel(0.02 + 0.036 * n, 0.665), PANEL_OUT, [(0, .012), (.004, .012), (.004, .0095), (.016, .0085), (.017, 0)], 14, material="knob"))


def gauge(m, center, radius):
    m.add(lathe(center, PANEL_OUT, [(0, radius), (.010, radius), (.012, radius * .93), (.007, radius * .86)], 20, material="bezel"))
    m.add(plate(center + PANEL_OUT * .0065, RIGHT, PANEL_UP, radius * 1.74, radius * 1.74, material="dial", island=f"dial{len(m.patches)}", density=2.0))


def toggle(m, base, out, up):
    out, up = np.asarray(out, float), np.asarray(up, float)
    m.add(lathe(base, out, [(0, .007), (.004, .007), (.0045, .0045), (.006, .0045), (.0061, 0)], 6, material="chrome"))
    tip = base + out * .020 + up * .007
    m.add(tube(base + out * .004, tip, .0018, .0030, 6, material="chrome"))


CONSOLE_PANELS = {
    # name: (front station, length, title, rows of switches)
    "R": [(4.40, .17, "NAV LIGHTS", 8), (3.86, .15, "OXYGEN", 5), (3.70, .15, "ENV", 6), (3.54, .14, "COMM 2", 5)],
    "L": [(4.40, .16, "FUEL", 6), (3.86, .15, "ENGINE", 6), (3.70, .15, "TRIM", 4), (3.54, .14, "COMM 1", 6)],
}


def add_consoles(m, d):
    x0, x1, inner, outer = 4.60, 3.10, 0.235, 0.44
    for side in (1, -1):
        n = "R" if side > 0 else "L"
        c = np.array([(x0 + x1) / 2, side * (inner + outer) / 2, CONSOLE_H])
        m.add(plate(c, RIGHT, (1, 0, 0), outer - inner, x0 - x1, 2, 6, island=f"console{n}", material="panel"))
        m.add(plate((4.045, side * inner, CONSOLE_H - 0.24), (-side, 0, 0), (0, 0, 1), 1.89, 0.48, 6, 2, material="tub", island=f"tubside{n}"))
        x = d.lin(4.98, 3.10, 11)
        sill = k.sill_half(x)
        top = np.stack([x, (sill - 0.018) * side, np.full_like(x, 0.655)], axis=1)
        low = np.stack([x, np.minimum(sill, outer) * side, np.full_like(x, CONSOLE_H - 0.03)], axis=1)
        m.add(Patch(np.stack([low, top], axis=1), material="tub", facing=(0, -side, 0)))
        x = d.lin(5.05, 2.35, 14)
        sill = k.sill_half(x)
        top = np.stack([x, (sill - 0.018) * side, np.full_like(x, 0.655)], axis=1)
        low = np.stack([x, (sill + 0.004) * side, np.full_like(x, 0.50)], axis=1)
        m.add(Patch(np.stack([low, top], axis=1), material="tub", facing=(0, side, 0)))
        if d.level:
            continue
        rng = np.random.default_rng(5 if side > 0 else 9)
        for front, length, _, count in CONSOLE_PANELS[n]:
            for a in range(count):
                px = front - 0.035 - (a // 3) * 0.045
                py = side * (inner + 0.045 + 0.050 * (a % 3))
                if px < front - length + 0.02:
                    break
                kind = rng.integers(0, 3)
                p = np.array([px, py, CONSOLE_H])
                if kind == 0:
                    m.add(lathe(p, (0, 0, 1), [(0, .014), (.004, .014), (.004, .011), (.018, .0095), (.019, 0)], 14, material="knob"))
                elif kind == 1:
                    toggle(m, p, (0, 0, 1), (1, 0, 0))
                else:
                    m.add(*box(p + [0, 0, .004], (.018, .018, .008), material="key"))
    # Stick and wrist rest.
    p = STICK
    m.add(lathe(p, (0, 0, 1), [(0, .042), (.006, .042), (.020, .026), (.030, .018)], d.n(18, 8), material="boot"))
    grip = [(0.020, .016), (.040, .017), (.075, .0185), (.105, .019), (.130, .022), (.150, .024), (.165, .020), (.172, .0)]
    m.add(lathe(p + [0, 0, .0], (0.10, 0, 1), grip, d.n(14, 7), material="grip", bone="Stick"))
    if d.level == 0:
        m.add(*box(p + [.032, 0, .135], (.016, .012, .034), material="key", bone="Stick"))
        m.add(lathe(p + [.004, -.006, .170], (-0.35, 0, 1), [(0, .007), (.006, .0085), (.010, .006), (.011, 0)], 10, material="key", bone="Stick"))
        m.add(lathe(p + [-.012, .010, .160], (-0.8, 0.3, .6), [(0, .005), (.012, .005), (.013, 0)], 8, material="redkey", bone="Stick"))
        m.add(*box(p + [-.20, 0, .030], (.17, .085, .035), material="cushion"))
    # Throttle on its rail.
    t = THROTTLE
    m.add(*box(t + [.10, 0, .008], (.34, .075, .016), material="bezel"))
    m.add(*box(t + [0, 0, .045], (.016, .020, .075), material="chrome", bone="Throttle"))
    m.add(*slab(*throttle_grip(t), (0, 0, 1), material="grip", bone="Throttle"))
    if d.level == 0:
        for n in range(3):
            m.add(lathe(t + [.030 - .022 * n, .031, .098], (0, 1, .2), [(0, .006), (.006, .0055), (.007, 0)], 8, material="key", bone="Throttle"))


def throttle_grip(t):
    x, y = np.linspace(-.052, .052, 7), np.linspace(-.030, .030, 5)
    gx, gy = np.meshgrid(x, y, indexing="ij")
    round_ = np.sqrt(np.clip(1 - (gx / .058) ** 4, 0, 1)) * np.sqrt(np.clip(1 - (gy / .034) ** 4, 0, 1))
    top = np.stack([gx, gy, .088 + .034 * round_], axis=-1) + t
    low = np.stack([gx, gy, np.full_like(gx, .078)], axis=-1) + t
    return top, low


def add_tub(m, d):
    m.add(plate((4.10, 0, .10), RIGHT, (1, 0, 0), .47, 1.75, 2, 4, material="tub", island="floor"))
    m.add(plate((4.97, 0, .32), RIGHT, (0, 0, 1), .47, .46, material="tub"))
    # Deck behind the seat and the wall under the canopy bow.
    x = np.array([3.12, 2.9, 2.6, 2.31])
    half = k.sill_half(x) - 0.012
    j = np.linspace(-1, 1, 7)
    deck = np.stack(np.broadcast_arrays(x[:, None], half[:, None] * j[None, :], 0.66), axis=-1)
    m.add(Patch(deck, material="tub", facing=(0, 0, 1), island="deck"))
    m.add(plate((3.12, 0, .38), -RIGHT, (0, 0, 1), .92, .56, material="tub"))
    ang = np.linspace(0, math.pi, d.n(18, 8) + 1)
    h0, h1, w = 0.60, float(k.canopy_top(2.31)) - 0.012, float(k.sill_half(2.31)) - 0.012
    arch = np.stack([np.full_like(ang, 2.312), w * np.sign(np.cos(ang)) * np.abs(np.cos(ang)) ** .889, h0 + (h1 - h0) * np.abs(np.sin(ang)) ** .889], axis=1)
    m.add(Patch(np.stack([arch, np.tile([2.312, 0, h0], (len(ang), 1))]), material="tub", facing=(1, 0, 0)))
    if d.level == 0:
        for side in (1, -1):
            m.add(*box((2.75, .20 * side, .72), (.34, .16, .11), material="bezel"))
            m.add(tube((2.5, .06 * side, .70), (3.05, .10 * side, .72), .012, sides=8, material="rubber"))
        # Pedals.
        for side in (1, -1):
            m.add(*box((4.80, .11 * side, .26), (.03, .10, .14), material="metal", bone="Pedal" + ("R" if side > 0 else "L")))
        # Inside rail of the canopy with its handles.
        xs = np.linspace(4.75, 2.5, 10)
        for side in (1, -1):
            path = np.stack([xs, (k.sill_half(xs) - .024) * side, np.full_like(xs, .672)], axis=1)
            m.add(sweep(path, [(-.012, -.010), (.012, -.010), (.012, .012), (-.012, .012)], material="tub", facing=lambda c, s=side: c - [3.6, .435 * s, .672]))


def add_seat(m, d):
    back = np.array([-.42, 0, .91])
    back /= np.linalg.norm(back)
    front = np.array([back[2], 0, -back[0]])
    foot = np.array([3.62, 0, .36])
    axes = (RIGHT, back, front)
    m.add(*box(foot + back * .36 - front * .07, (.40, .84, .08), axes, material="seat"))
    m.add(*box(foot + back * .33 + front * .005, (.34, .58, .075), axes, material="cushion"))
    m.add(*box(foot + back * .82 - front * .015, (.27, .20, .14), axes, material="seat"))
    m.add(*box(foot + back * .81 + front * .062, (.20, .14, .03), axes, material="cushion"))
    m.add(*box((3.83, 0, .40), (.44, .38, .10), material="cushion"))
    m.add(*box((3.80, 0, .26), (.50, .42, .20), material="seat"))
    for s in (1, -1):
        m.add(*box(foot + back * .40 + front * .02 + RIGHT * .195 * s, (.024, .80, .16), axes, material="seat"))
        m.add(*box((3.82, .205 * s, .43), (.42, .022, .12), material="seat"))
        if d.level == 0:
            m.add(*box(foot + back * .34 + front * .050 + RIGHT * .085 * s, (.042, .58, .010), axes, material="strap"))
            m.add(tube(foot + back * .92 - front * .03 + RIGHT * .10 * s, foot + back * 1.02 - front * .05 + RIGHT * .10 * s, .016, sides=8, material="metal"))
    if d.level == 0:
        ring = [(4.045, .045 * math.cos(a), .47 + .040 * math.sin(a)) for a in np.linspace(0, math.pi, 9)]
        sect = [(.007 * math.cos(a), .007 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 7)[:-1]]
        m.add(sweep(ring, sect, up=(1, 0, 0), material="handle", facing=lambda c: c - [4.045, 0, .47] - (c - [4.045, 0, .47]) / np.maximum(np.linalg.norm(c - [4.045, 0, .47], axis=-1, keepdims=True), 1e-6) * .043))


# Lower and upper edge of the combiner glass, and half its width.
GLASS = np.array([4.602, 0, 1.015]), np.array([4.545, 0, 1.272]), .172


def add_sight(m, d):
    """Projector and combiner glass of the flight display."""
    m.add(*box((4.665, 0, .975), (.17, .165, .085), material="bezel"))
    m.add(plate((4.645, 0, 1.0185), RIGHT, (1, 0, 0), .125, .10, material="lens", island="lens"))
    low, high, y = GLASS
    up = (high - low) / np.linalg.norm(high - low)
    out = np.array([-up[2], 0, up[0]])
    for s in (1, -1):
        m.add(*box((low + high) / 2 + RIGHT * y * s, (np.linalg.norm(high - low), .006, .014), (up, RIGHT, out), material="bezel"))
        m.add(*box(low + RIGHT * (y - .03) * s - up * .005, (.02, .075, .022), (up, RIGHT, out), material="bezel"))
    m.add(plate((low + high) / 2, RIGHT, up, 2 * y, np.linalg.norm(high - low), material="combiner", island="combiner", density=0.2))


def limb(points, radii, sides, bones=None, **kw):
    """A soft tube through several points. `bones` gives one weight list per point."""
    points = np.asarray(points, float)
    s = arclength(points)
    f = np.linspace(0, s[-1], 3 * (len(points) - 1) + 1)
    path = np.stack([pchip(s, points[:, i])(f) for i in range(3)], axis=1)
    r = pchip(s, radii)(f)
    tang = np.gradient(path, axis=0)
    ang = np.linspace(0, 2 * math.pi, sides + 1)
    rows, weights = [], []
    for i, (p, t) in enumerate(zip(path, tang)):
        t = t / np.linalg.norm(t)
        u = np.cross(t, (0, 0, 1.0)) if abs(t[2]) < .9 else np.cross(t, (0, 1.0, 0))
        u /= np.linalg.norm(u)
        v = np.cross(u, t)
        rows.append(p + r[i] * (np.cos(ang)[:, None] * u + np.sin(ang)[:, None] * v))
        if bones:
            at = np.interp(f[i], s, np.arange(len(points)))
            a = int(min(at, len(points) - 2))
            w = at - a
            merged = {}
            for name, value in bones[a]:
                merged[name] = merged.get(name, 0) + value * (1 - w)
            for name, value in bones[a + 1]:
                merged[name] = merged.get(name, 0) + value * w
            weights += [tuple((n, x) for n, x in merged.items() if x > 1e-3)] * (sides + 1)
    c = path[:, None, :]
    return Patch(np.array(rows), weights=weights or None, facing=lambda q: q - (c[:-1] + c[1:]) / 2, **kw)


def add_pilot(m, d):
    """Body first, head last: the head and the torso are hidden when the camera sits in their place."""
    n = d.n(12, 6)
    body = [("Body", 1.0)]
    for side in (1, -1):
        hand = "Stick" if side > 0 else "Throttle"
        reach = (STICK + [-.012, -.006, .105]) if side > 0 else (THROTTLE + [-.005, .012, .125])
        shoulder, elbow = (3.50, .225 * side, .955), (3.64, .375 * side, .70)
        wrist = reach + np.array([-.115, .012 * side, -.012])
        w = [body, body, [(hand, .75), ("Body", .25)], [(hand, 1.0)]]
        m.add(limb([shoulder, elbow, wrist, wrist + [.03, 0, 0]], [.072, .056, .040, .038], n, w, material="suit", island=f"arm{side}"))
        m.add(limb([wrist + [.015, 0, 0], reach + [-.03, 0, .004], reach + [.032, 0, -.004], reach + [.050, 0, -.030]], [.038, .046, .038, .018], n,
                   [[(hand, 1.0)]] * 4, material="glove", island=f"glove{side}"))
        m.add(limb([(3.72, .105 * side, .47), (4.02, .150 * side, .565), (4.27, .165 * side, .60), (4.50, .140 * side, .40), (4.73, .115 * side, .20)],
                   [.092, .088, .074, .062, .052], n, material="suit", island=f"leg{side}"))
        m.add(*box((4.79, .115 * side, .185), (.14, .095, .09), material="boot"))


def add_pilot_head(m, d):
    # Torso: a loft of ovals from the lap to the collar.
    rows = [(3.70, .44, .165, .12), (3.62, .60, .175, .125), (3.55, .76, .195, .13), (3.50, .90, .205, .125), (3.49, 1.00, .165, .10), (3.52, 1.065, .070, .065), (3.53, 1.07, .0, .0)]
    ang = np.linspace(0, 2 * math.pi, d.n(18, 9) + 1)
    grid = np.array([[(x + b * math.cos(t), a * math.sin(t), h) for t in ang] for x, h, a, b in rows])
    c = np.array([(x, 0, h) for x, h, _, _ in rows])[:, None, :]
    m.add(Patch(grid, material="vest", island="torso", facing=lambda q: q - (c[:-1] + c[1:]) / 2))
    head = np.array([3.84, 0, 1.215]) + [-.10, 0, 0]
    m.add(tube((3.56, 0, 1.02), head + [-.01, 0, -.05], .062, sides=d.n(12, 6), material="suit", bone="PilotHead"))
    u = np.linspace(0, math.pi, d.n(14, 7) + 1)
    v = np.linspace(0, 2 * math.pi, d.n(22, 9) + 1)
    uu, vv = np.meshgrid(u, v, indexing="ij")
    size = np.array([.155, .128, .148])
    p = np.stack([np.sin(uu) * np.cos(vv), np.sin(uu) * np.sin(vv), np.cos(uu)], axis=-1)
    p = p * size
    p[..., 0] += np.where(p[..., 2] < -.05, (-.05 - p[..., 2]) * .25, 0)
    m.add(Patch(head + p, material="helmet", island="helmet", bone="PilotHead", facing=lambda q: q - head,
                uv=np.stack([uu * .148, (vv - math.pi) * .13], axis=-1)))
    vv = np.linspace(-1.15, 1.15, d.n(14, 6) + 1)
    uu = np.linspace(1.12, 1.92, d.n(6, 3) + 1)
    a, b = np.meshgrid(uu, vv, indexing="ij")
    q = np.stack([np.sin(a) * np.cos(b), np.sin(a) * np.sin(b), np.cos(a)], axis=-1) * (size + .005)
    m.add(Patch(head + q, material="visor", island="visor", bone="PilotHead", facing=lambda c: c - head))
    m.add(lathe(head + [.10, 0, -.082], (.92, 0, -.35), [(0, .062), (.035, .055), (.060, .036), (.066, .0)], d.n(12, 6), material="mask", bone="PilotHead"))
    if d.level == 0:
        hose = [head + [.145, 0, -.115], head + [.13, .03, -.22], (3.80, .10, .86), (3.72, .19, .72)]
        m.add(limb(hose, [.017] * 4, 8, [[("PilotHead", 1.0)], [("PilotHead", .6), ("Body", .4)], [("Body", 1.0)], [("Body", 1.0)]], material="rubber", island="hose"))


def interior(lofts, d):
    from meshkit import Model
    m = Model()
    add_tub(m, d)
    add_consoles(m, d)
    add_panel(m, d)
    add_seat(m, d)
    if d.level == 0:
        add_sight(m, d)
    add_pilot(m, d)
    return m


def figure(d):
    from meshkit import Model
    m = Model()
    add_pilot_head(m, d)
    return m
