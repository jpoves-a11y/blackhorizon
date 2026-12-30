"""Bones of the Kestrel and what drives them.

Pivots and axes are written in simulation axes (x forward, y right, z down). Every motion is applied to the bind pose
as offset + gain * channel: degrees for turns, metres for moves, relative size for growth. The channel names are the
fields of AirframePose, so the same file drives the model in every front end.
"""
import math

import numpy as np

import kestrel_cockpit as c
import kestrel_gear as g
import kestrel_shape as k
from kestrel_airframe import (AXIS_H, FIN_BREAK, FLAP_HINGE, FLAP_SPAN, NOSE_BREAK, RUDDER_HINGE, SLAT_HINGE, SLAT_SPAN, STAB_PIVOT_X, TIP_BREAK,
                              WING_BREAK, WingFoil, fin_foil)

FRD = np.array([1.0, 1.0, -1.0])


def axis_angle(r):
    angle = math.acos(np.clip((np.trace(r) - 1) / 2, -1, 1))
    v = np.array([r[2, 1] - r[1, 2], r[0, 2] - r[2, 0], r[1, 0] - r[0, 1]])
    return v / np.linalg.norm(v), math.degrees(angle)


def stowing(leg, axle, stowed):
    r = g.stowing_rotation(leg, axle, stowed)
    f = np.diag(FRD)
    return axis_angle(f @ r @ f)


def bones(lofts):
    out = []

    def bone(name, pivot, parent="Body", *motions):
        out.append({"name": name, "parent": parent, "pivot": np.asarray(pivot, float) * FRD, "motions": list(motions)})

    def turn(channel, axis, gain, offset=0.0):
        a = np.asarray(axis, float)
        return {"kind": "turn", "channel": channel, "axis": a / np.linalg.norm(a), "gain": gain, "offset": offset}

    def move(channel, axis, gain, offset=0.0):
        return {"kind": "move", "channel": channel, "axis": np.asarray(axis, float), "gain": gain, "offset": offset}

    y = (0, 1, 0)
    out.append({"name": "Body", "parent": "", "pivot": np.zeros(3), "motions": []})
    for side, n, word in ((1, "R", "Right"), (-1, "L", "Left")):
        w = WingFoil(side)
        for name, s, span, channel, gain in (("Flaperon", FLAP_HINGE, FLAP_SPAN, "flaperon" + word, 1), ("Slat", SLAT_HINGE, SLAT_SPAN, "leadingEdge", -1)):
            a, b = w.mid(s, span[0]), w.mid(s, span[1])
            bone(name + n, a, "Body", turn(channel, (b - a) * side * FRD, gain))
        drop = math.radians(8)
        bone("Stabilator" + n, (STAB_PIVOT_X, 1.0 * side, 0.042), "Body",
             turn("stabilator" + word, (0, math.cos(drop), math.sin(drop) * side), 1))
        for tag, sign in (("Up", 1), ("Low", -1)):
            bone(f"Brake{tag}{n}", (k.SHELF_END, 0.8 * side, float(k.edge_height(k.SHELF_END)) + 0.03 * sign), "Body", turn("speedBrake", y, -sign))
    lean = math.tan(math.radians(47))
    bone("Rudder", (-1.79 - 0.36 * lean - RUDDER_HINGE * 3.0, 0, 1.06), "Body",
         turn("rudder", (-(lean * 2.6 + RUDDER_HINGE * (1.10 - 3.30)), 0, -2.6), 1))
    out.append({"name": "NozzleExit", "parent": "Body", "pivot": np.array([-6.0, 0, -AXIS_H]),
                "motions": [{"kind": "grow", "channel": "nozzle", "axis": np.array([1.0, 0, 0]), "gain": 0.36, "offset": 0.0}]})
    bone("Canopy", (k.CANOPY_REAR - 0.05, 0, 0.70))
    bone("Stick", c.STICK, "Body", turn("stickPitch", y, 7), turn("stickRoll", (1, 0, 0), 7))
    bone("Throttle", c.THROTTLE, "Body", move("throttle", (1, 0, 0), c.THROTTLE_TRAVEL))
    bone("PedalR", (4.80, 0.11, 0.26), "Body", move("pedals", (1, 0, 0), 0.05))
    bone("PedalL", (4.80, -0.11, 0.26), "Body", move("pedals", (1, 0, 0), -0.05))
    bone("PilotHead", (3.60, 0, 1.05), "Body")

    up = (0, 0, -1)
    axis, angle = stowing(g.NOSE_AXLE - g.NOSE_PIVOT, y, g.NOSE_STOWED)
    bone("NoseStrut", g.NOSE_PIVOT, "Body", turn("gearStruts", axis, -angle, angle))
    leg = (g.NOSE_AXLE - g.NOSE_PIVOT) * FRD
    bone("NoseOleo", g.NOSE_PIVOT + (g.NOSE_AXLE - g.NOSE_PIVOT) * 0.6, "NoseStrut", turn("noseSteer", leg, 1), move("noseCompression", up, 1))
    bone("NoseWheel", g.NOSE_AXLE, "NoseOleo", turn("noseWheel", y, -1))
    for side, n, word in ((1, "R", "right"), (-1, "L", "left")):
        s = np.array([1, side, 1])
        # Mirroring the directions mirrors the axle as well, so the left axle points inwards; the turn is the same.
        stowed = tuple(np.asarray(v) * s for v in g.MAIN_STOWED)
        r = g.stowing_rotation(g.MAIN_AXLE - g.MAIN_PIVOT, y, g.MAIN_STOWED)
        r = np.diag(s) @ r @ np.diag(s)
        f = np.diag(FRD)
        axis, angle = axis_angle(f @ r @ f)
        bone("MainStrut" + n, g.MAIN_PIVOT * s, "Body", turn("gearStruts", axis, -angle, angle))
        bone("MainOleo" + n, g.MAIN_KNEE * s, "MainStrut" + n, move(word + "Compression", up, 1))
        bone("MainWheel" + n, g.MAIN_WHEEL * s, "MainOleo" + n, turn(word + "Wheel", y, -1))
        a, b = g.main_door_hinge(lofts, side)
        bone("MainDoor" + n, a, "Body", turn("gearDoors", (a - b) * FRD, 105 * side))
        hinge = lofts.trunk(np.array([3.70, 2.50]), np.full(2, 0.5))[0]
        bone("NoseDoor" + n, (3.70, g_nose_half() * side, hinge[0, 2] + 0.004), "Body", turn("gearDoors", (1, 0, 0), -96 * side))

    # What only moves once it has come off, and the outer slats, which go with the wing tips.
    for side, n in ((1, "R"), (-1, "L")):
        w = WingFoil(side)
        bone("Wing" + n, w.mid(0.45, WING_BREAK))
        bone("WingTip" + n, w.mid(0.45, TIP_BREAK))
        a, b = w.mid(SLAT_HINGE, SLAT_SPAN[0]), w.mid(SLAT_HINGE, SLAT_SPAN[1])
        bone("SlatTip" + n, a, "Body", turn("leadingEdge", (b - a) * side * FRD, -1))
    bone("Fin", fin_foil().mid(np.array(0.45), np.array(FIN_BREAK)))
    bone("Nose", (NOSE_BREAK, 0, 0))
    for b in out:
        b["part"] = part_of(b["name"])
    return out


def part_of(name):
    """The part of the aircraft, as the flight data name it, that a bone goes with when it breaks. The rest is the fuselage."""
    side = {"R": "Right", "L": "Left"}.get(name[-1], "")
    stem = name[:-1] if side else name
    return {"Wing": side + "Wing", "Flaperon": side + "Flap", "Slat": side + "Slat", "WingTip": side + "Tip", "SlatTip": side + "Tip",
            "Stabilator": side + "Tail", "Fin": "Fin", "Rudder": "Rudder", "Nose": "Nose", "NoseStrut": "NoseGear", "NoseOleo": "NoseGear",
            "NoseWheel": "NoseGear", "MainStrut": side + "Gear", "MainOleo": side + "Gear", "MainWheel": side + "Gear",
            "BrakeUp": side + "Brake", "BrakeLow": side + "Brake"}.get(stem, "")


def g_nose_half():
    from kestrel_airframe import NOSE_WELL_HALF
    return NOSE_WELL_HALF


def rotation(axis, degrees):
    a = np.asarray(axis, float)
    t = math.radians(degrees)
    c = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(t) * c + (1 - math.cos(t)) * c @ c


def pose_matrices(rig, channels):
    """4x4 matrices in simulation axes that move bind-pose points, for a dictionary of channel values."""
    out = {}
    for b in rig:
        m = np.eye(4)
        r, t, s = np.eye(3), np.zeros(3), 1.0
        for q in b["motions"]:
            value = q["offset"] + q["gain"] * channels.get(q["channel"], 0.0)
            if q["kind"] == "turn":
                r = rotation(q["axis"], value) @ r
            elif q["kind"] == "move":
                t = t + q["axis"] * value
            else:
                s *= 1 + value
        m[:3, :3] = r * s
        m[:3, 3] = b["pivot"] + t - m[:3, :3] @ b["pivot"]
        out[b["name"]] = (out[b["parent"]] @ m) if b["parent"] else m
    return out


def apply_pose(points, bones_of, matrices):
    """Linear blend skinning of model-axis points."""
    p = np.asarray(points) * FRD
    h = np.concatenate([p, np.ones((len(p), 1))], axis=1)
    out = np.zeros_like(p)
    groups = {}
    for i, weights in enumerate(bones_of):
        for name, w in weights:
            groups.setdefault(name, []).append((i, w))
    for name, items in groups.items():
        idx = np.array([i for i, _ in items])
        w = np.array([v for _, v in items])[:, None]
        out[idx] += (h[idx] @ matrices[name].T)[:, :3] * w
    return out * FRD
