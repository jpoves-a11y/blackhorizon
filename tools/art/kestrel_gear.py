"""Landing gear, wells and doors of the Kestrel, modelled in the extended position."""
import math

import numpy as np

import kestrel_shape as k
from kestrel_airframe import MAIN_WELL, MAIN_WELL_T, NOSE_WELL, on, side_kw
from meshkit import Patch, box, lathe, slab, tube

NOSE_PIVOT = np.array([3.55, 0.0, -0.80])
NOSE_AXLE = np.array([3.45, 0.0, -1.54])
NOSE_TYRE, MAIN_TYRE = 0.23, 0.35
MAIN_PIVOT = np.array([-0.30, 0.60, -0.50])
MAIN_KNEE = np.array([-0.55, 0.99, -1.02])
MAIN_AXLE = np.array([-0.55, 0.99, -1.45])
MAIN_WHEEL = np.array([-0.55, 1.18, -1.45])

# Leg and axle directions when stowed. The nose wheel lies flat under the duct, the main wheels stand beside it.
# `check_stowed` proves that they fit inside the skin.
NOSE_STOWED = ((-0.995, 0.0, -0.075), (0.0, 0.0, 1.0))
MAIN_STOWED = ((0.851, -0.335, 0.405), (0.176, 0.908, 0.381))


def basis(leg, axle):
    a = np.asarray(leg, float)
    a = a / np.linalg.norm(a)
    b = np.asarray(axle, float)
    b = b - a * (a @ b)
    b /= np.linalg.norm(b)
    return np.stack([a, b, np.cross(a, b)], axis=1)


def stowing_rotation(leg, axle, stowed):
    return basis(*stowed) @ basis(leg, axle).T


def wheel(center, radius, width, d, bone, side=0):
    r, w = radius, width / 2
    tyre = [(-w * .80, r * .56), (-w * .98, r * .70), (-w * 1.0, r * .84), (-w * .82, r * .95), (-w * .45, r * .995), (0, r),
            (w * .45, r * .995), (w * .82, r * .95), (w * 1.0, r * .84), (w * .98, r * .70), (w * .80, r * .56)]
    if d.level:
        tyre = tyre[::2] if d.level == 1 else [tyre[0], tyre[2], tyre[5], tyre[8], tyre[-1]]
    sides = d.n(28, 9)
    out = [lathe(center, (0, 1, 0), tyre, sides, material="tyre", bone=bone, island=f"tyre{bone}", density=0.6)]
    rim = [(0, 0.0), (0.004, r * .10), (-0.012, r * .14), (-0.030, r * .34), (-0.006, r * .50), (0.012, r * .545), (0.004, r * .565), (-0.02, r * .57)]
    for s in (1, -1):
        face = np.asarray(center) + [0, s * w * .80, 0]
        out.append(lathe(face, (0, s, 0), rim if d.level == 0 else [rim[0], rim[3], rim[-1]], sides, material="rim", bone=bone,
                         island=f"rim{bone}{'a' if s > 0 else 'b'}", density=0.8, facing=lambda c, s=s: np.array([0.0, s, 0])))
    return out


def link(a, b, width, thick, across, **kw):
    a, b = np.asarray(a, float), np.asarray(b, float)
    e = b - a
    length = np.linalg.norm(e)
    e /= length
    across = np.asarray(across, float)
    n = np.cross(e, across)
    return box((a + b) / 2, (length, width, thick), (e, across, n), **kw)


def add_nose_gear(m, d):
    strut, oleo = dict(bone="NoseStrut", density=0.5), dict(bone="NoseOleo", density=0.5)
    u = (NOSE_AXLE - NOSE_PIVOT) / np.linalg.norm(NOSE_AXLE - NOSE_PIVOT)
    p = NOSE_PIVOT
    n = d.n(12, 5)
    m.add(tube(p - u * .02, p + u * .36, .050, .046, n, material="gear", **strut))
    m.add(lathe(p + u * .32, u, [(0, .046), (.005, .058), (.05, .058), (.055, .046)], n, material="gear", **strut))
    m.add(tube(p + u * .30, p + u * .58, .030, sides=n, material="chrome", **oleo))
    m.add(tube(p + [0, -.17, 0], p + [0, .17, 0], .034, sides=n, material="gear", **strut))
    if d.level < 2:
        m.add(tube((3.02, 0, -.83), p + u * .24, .022, sides=d.n(8, 4), material="gear", **strut))
        m.add(*box(p + u * .585, (.09, .20, .05), material="gear", **oleo))
        for s in (1, -1):
            m.add(*link(p + u * .58 + [0, s * .095, 0], NOSE_AXLE + [0, s * .095, 0], .05, .022, (1, 0, 0), material="gear", **oleo))
            knee = p + u * .47 + [-.13, 0, 0]
            m.add(*link(p + u * .36 + [-.045, s * .02, 0], knee + [0, s * .02, 0], .018, .014, (0, 1, 0), material="gear", **oleo))
            m.add(*link(knee + [0, s * .02, 0], p + u * .575 + [-.045, s * .02, 0], .018, .014, (0, 1, 0), material="gear", **oleo))
        lamp = p + u * .24 + [.055, 0, 0]
        m.add(lathe(lamp, (1, 0, -.10), [(-.03, .03), (0, .052), (.022, .055), (.018, .048)], 12, material="gear", **strut))
        m.add(lathe(lamp + np.array([.018, 0, 0]), (1, 0, -.10), [(0, .052), (.012, .03), (.016, 0)], 12, material="lightLanding", **strut))
    m.add(tube(NOSE_AXLE + [0, -.12, 0], NOSE_AXLE + [0, .12, 0], .024, sides=8, material="metal", **oleo))
    m.add(*wheel(NOSE_AXLE, NOSE_TYRE, .14, d, "NoseWheel"))


def add_main_gear(m, d, side):
    t = side_kw(side)
    def at(p):
        return np.asarray(p, float) * [1, side, 1]
    strut, oleo = dict(bone="MainStrut" + t, density=0.5), dict(bone="MainOleo" + t, density=0.5)
    n = d.n(12, 5)
    P, K, A = at(MAIN_PIVOT), at(MAIN_KNEE), at(MAIN_AXLE)
    m.add(tube(P, K, .066, .056, n, material="gear", **strut))
    m.add(tube(P + [-.13, 0, 0], P + [.13, 0, 0], .05, sides=n, material="gear", **strut))
    m.add(tube(K + [0, 0, .09], K + [0, 0, -.20], .058, .054, n, material="gear", **strut))
    m.add(tube(K + [0, 0, -.12], A + [0, 0, .02], .036, sides=n, material="chrome", **oleo))
    if d.level < 2:
        m.add(tube(at((.24, .52, -.62)), K + [.03, 0, .02], .026, sides=d.n(8, 4), material="gear", **strut))
        m.add(tube(at((-.32, .36, -.80)), K + [0, 0, -.05], .026, sides=d.n(8, 4), material="gear", **strut))
        for s in (1, -1):
            knee = K + [.15, 0, -.29]
            m.add(*link(K + [.05, s * .022, -.18], knee + [0, s * .022, 0], .02, .016, (0, 1, 0), material="gear", **oleo))
            m.add(*link(knee + [0, s * .022, 0], A + [.04, s * .022, .03], .02, .016, (0, 1, 0), material="gear", **oleo))
        m.add(lathe(A + [0, .035 * side, 0], (0, side, 0), [(0, .0), (.001, .15), (.05, .16), (.10, .16), (.101, .05)], d.n(18, 8), material="metal", **oleo))
    m.add(tube(A + [0, -.05 * side, 0], at(MAIN_WHEEL) + [0, .07 * side, 0], .046, sides=n, material="gear", **oleo))
    m.add(*wheel(at(MAIN_WHEEL), MAIN_TYRE, .20, d, "MainWheel" + t))


def liner(edge_grid, inner_grid, **kw):
    """Dark box behind a door opening."""
    middle = inner_grid.mean(axis=(0, 1))
    out = [Patch(inner_grid, material="well", density=0.3, facing=lambda c: edge_grid.mean(axis=(0, 1)) - middle)]
    for a, b in ((edge_grid[0], inner_grid[0]), (edge_grid[-1], inner_grid[-1]), (edge_grid[:, 0], inner_grid[:, 0]),
                 (edge_grid[:, -1], inner_grid[:, -1])):
        q = np.stack([a, b])
        center = (edge_grid.mean(axis=(0, 1)) + middle) / 2
        out.append(Patch(q, material="well", density=0.3, facing=lambda c, center=center: center - c))
    return out


def add_wells(m, lofts, d, nose_fractions):
    """Doors in the closed position, with the wells behind them."""
    right, left = nose_fractions
    xs = d.lin(*NOSE_WELL, 5)
    for side, a, b in ((1, right, 0.5), (-1, 0.5, left)):
        n = side_kw(side)
        f = np.linspace(a, b, 5)
        outer, uv = lofts.trunk(xs[:, None], f[None, :])
        inner = outer + [0, 0, 0.018]
        parts = slab(outer, inner, (0, 0, -1), material_in="door", island=None, bone="NoseDoor" + n)
        parts[0].uv, parts[0].island = uv, "trunk"
        m.add(*parts)
    f = np.linspace(right, left, 9)
    edge, _ = lofts.trunk(xs[:, None], f[None, :])
    deep = edge.copy()
    deep[..., 1] *= 0.92
    deep[..., 2] = -0.735
    if d.level < 2:
        m.add(*liner(edge, deep))

    xs = d.lin(*MAIN_WELL, 7)
    ts = d.lin(*MAIN_WELL_T, 5)
    edge, uv = lofts.lower(xs, ts)
    center = np.stack(np.broadcast_arrays(xs[:, None], 0.10, -0.42), axis=-1)
    inward = center - edge
    inward /= np.linalg.norm(inward, axis=-1, keepdims=True)
    for side in (1, -1):
        n = side_kw(side)
        parts = slab(on(edge, side), on(edge + inward * 0.02, side), (0, side, -1), material_in="door", bone="MainDoor" + n)
        parts[0].uv, parts[0].island = uv, f"bodyLow{n}"
        m.add(*parts)
        if d.level < 2:
            m.add(*liner(on(edge, side), on(edge + inward * 0.30, side)))


def main_door_hinge(lofts, side):
    a, _ = lofts.lower(np.array(MAIN_WELL), np.array([MAIN_WELL_T[1]]))
    return on(a[:, 0], side)


def add_gear(m, lofts, d, nose_fractions):
    add_nose_gear(m, d)
    for side in (1, -1):
        add_main_gear(m, d, side)
    add_wells(m, lofts, d, nose_fractions)


def check_stowed(limit=0.0):
    """Fails when any part of the retracted gear reaches through the skin."""
    from kestrel_airframe import Detail
    from meshkit import Model
    worst = -1.0
    for build, pivot, axle, stowed in ((lambda m: add_nose_gear(m, Detail(1)), NOSE_PIVOT, NOSE_AXLE, NOSE_STOWED),
                                       (lambda m: add_main_gear(m, Detail(1), 1), MAIN_PIVOT, MAIN_AXLE, MAIN_STOWED)):
        m = Model()
        build(m)
        p = np.unique(np.concatenate([q.p.reshape(-1, 3) for q in m.patches]).round(3), axis=0)
        p = (p - pivot) @ stowing_rotation(axle - pivot, (0, 1, 0), stowed).T + pivot
        for x, y, h in p:
            if x > k.TRUNK_START:
                a, b, n = float(k.trunk_half(x)), float(k.trunk_high(x)), float(k.trunk_power(x))
                e = (((abs(y) / a) ** n + (abs(h - float(k.trunk_center(x))) / b) ** n) ** (1 / n) - 1) * min(a, b)
            else:
                e = float(k.section_distance(x, np.array([abs(y)]), np.array([h]))[0])
            worst = max(worst, e)
    assert worst < limit, f"the retracted gear sticks out by {worst:.3f} m"
    return worst
