#!/usr/bin/env python3
"""Writes Assets/BlackHorizon/Data/Aircraft/kestrel.json.

The aerodynamic and engine tables are typed in exactly as published (imperial units, table
orientation as printed) and converted here, so a reviewer can compare them with the source.

Sources
  [1] Nguyen et al., NASA TP-1538 (1979), "Simulator Study of Stall/Post-Stall Characteristics
      of a Fighter Airplane With Relaxed Longitudinal Static Stability". US public domain.
  [2] Stevens & Lewis, "Aircraft Control and Simulation", appendix A: the reduced table set
      derived from [1], valid below Mach 0.6.
Anything not covered by those (Mach effects, gear, flaps, thrust above Mach 1) is an
engineering estimate and is marked EST below.

Every table was compared entry by entry with the reduction of the same report distributed with
JSBSim. Three entries of the commonly copied listing of [2] stand out from their neighbours and
differ there; the cross-checked value is used and marked XCHK.
"""
import json
import pathlib

FT = 0.3048
SLUG_FT2 = 1.3558179483
LB_PER_LBF_HOUR = 0.45359237 / (4.4482216152605 * 3600.0)

alpha = [-10, -5, 0, 5, 10, 15, 20, 25, 30, 35, 40, 45]
elevator = [-24, -12, 0, 12, 24]
beta_abs = [0, 5, 10, 15, 20, 25, 30]
beta = [-30, -20, -10, 0, 10, 20, 30]

cx = [
    [-.099, -.081, -.081, -.063, -.025, .044, .097, .113, .145, .167, .174, .166],
    [-.048, -.038, -.040, -.021, .016, .083, .127, .137, .162, .177, .179, .167],
    [-.022, -.020, -.021, -.004, .032, .094, .128, .130, .154, .161, .155, .138],
    [-.040, -.038, -.039, -.025, .006, .062, .087, .085, .100, .110, .104, .091],
    [-.083, -.073, -.076, -.072, -.046, .012, .024, .025, .043, .053, .047, .040],
]
cz = [.770, .241, -.100, -.416, -.731, -1.053, -1.366, -1.646, -1.917, -2.120, -2.248, -2.229]
cm = [
    [.205, .168, .186, .196, .213, .251, .245, .238, .252, .231, .198, .192],
    [.081, .077, .107, .110, .110, .141, .127, .119, .133, .108, .081, .093],
    [-.046, -.020, -.009, -.005, -.006, .010, .006, -.001, .014, .000, -.013, .032],
    [-.174, -.145, -.121, -.127, -.129, -.102, -.097, -.113, -.087, -.084, -.069, -.006],
    [-.259, -.202, -.184, -.193, -.199, -.150, -.160, -.167, -.104, -.076, -.041, -.005],
]
cl = [
    [0] * 12,
    [-.001, -.004, -.008, -.012, -.016, -.022, -.022, -.021, -.015, -.008, -.013, -.015],
    [-.003, -.009, -.017, -.024, -.030, -.041, -.045, -.040, -.016, -.002, -.010, -.019],
    [-.001, -.010, -.020, -.030, -.039, -.054, -.057, -.054, -.023, -.006, -.014, -.027],
    [.000, -.010, -.022, -.034, -.047, -.060, -.069, -.067, -.033, -.036, -.035, -.035],
    [.007, -.010, -.023, -.034, -.049, -.063, -.081, -.079, -.060, -.058, -.062, -.059],
    [.009, -.011, -.023, -.037, -.050, -.068, -.089, -.088, -.091, -.076, -.077, -.076],
]
cn = [
    [0] * 12,
    [.018, .019, .018, .019, .019, .018, .013, .007, .004, -.014, -.017, -.033],
    [.038, .042, .042, .042, .043, .039, .030, .017, .004, -.035, -.047, -.057],
    [.056, .057, .059, .058, .058, .053, .032, .012, .002, -.046, -.071, -.073],
    [.064, .077, .076, .074, .073, .057, .029, .007, .012, -.034, -.065, -.041],
    [.074, .086, .093, .089, .080, .062, .049, .022, .028, -.012, -.002, -.013],
    [.079, .090, .106, .106, .096, .080, .068, .030, .064, .015, .011, -.001],
]
cl_aileron = [
    [-.041, -.052, -.053, -.056, -.050, -.056, -.082, -.059, -.042, -.038, -.027, -.017],
    [-.041, -.053, -.053, -.053, -.050, -.051, -.066, -.043, -.038, -.027, -.023, -.016],
    [-.042, -.053, -.052, -.051, -.049, -.049, -.043, -.035, -.026, -.016, -.018, -.014],
    [-.040, -.052, -.051, -.052, -.048, -.048, -.042, -.037, -.031, -.026, -.017, -.012],
    [-.043, -.049, -.048, -.049, -.043, -.042, -.042, -.036, -.025, -.021, -.016, -.011],
    [-.044, -.048, -.048, -.047, -.042, -.041, -.020, -.028, -.013, -.014, -.011, -.010],
    [-.043, -.049, -.047, -.045, -.042, -.037, -.003, -.013, -.010, -.003, -.007, -.008],
]
cl_rudder = [
    [.005, .017, .014, .010, -.005, .009, .019, .005, .000, -.005, -.011, .008],
    [.007, .016, .014, .014, .013, .009, .012, .005, .000, .004, .009, .007],
    [.013, .013, .011, .012, .011, .009, .008, .005, .000, .005, .003, .005],  # XCHK 30 deg: listing has -.002
    [.018, .015, .015, .014, .014, .014, .014, .015, .013, .011, .006, .001],
    [.015, .014, .013, .013, .012, .011, .011, .010, .008, .008, .007, .003],
    [.021, .011, .010, .011, .010, .009, .008, .010, .006, .005, .000, .001],
    [.023, .010, .011, .011, .011, .010, .008, .010, .006, .014, .020, .000],
]
cn_aileron = [
    [.001, -.027, -.017, -.013, -.012, -.016, .001, .017, .011, .017, .008, .016],
    [.002, -.014, -.016, -.016, -.014, -.019, -.021, .002, .012, .015, .015, .011],
    [-.006, -.008, -.006, -.006, -.005, -.008, -.005, .007, .004, .007, .006, .006],
    [-.011, -.011, -.010, -.009, -.008, -.006, .000, .004, .007, .010, .004, .010],
    [-.015, -.015, -.014, -.012, -.011, -.008, -.002, .002, .006, .012, .011, .011],
    [-.024, -.010, -.004, -.002, -.001, .003, .014, .006, -.001, .004, .004, .006],
    [-.022, .002, -.003, -.005, -.003, -.001, -.009, -.009, -.001, .003, -.002, .001],
]
cn_rudder = [
    [-.018, -.052, -.052, -.052, -.054, -.049, -.059, -.051, -.030, -.037, -.026, -.013],
    [-.028, -.051, -.043, -.046, -.045, -.049, -.057, -.052, -.030, -.033, -.030, -.008],
    [-.037, -.041, -.038, -.040, -.040, -.038, -.037, -.030, -.027, -.024, -.019, -.013],
    [-.048, -.045, -.045, -.045, -.044, -.045, -.047, -.048, -.049, -.045, -.033, -.016],
    [-.043, -.044, -.041, -.041, -.040, -.038, -.034, -.035, -.035, -.029, -.022, -.009],
    [-.052, -.034, -.036, -.036, -.035, -.028, -.024, -.023, -.020, -.016, -.010, -.014],
    [-.062, -.034, -.027, -.028, -.027, -.027, -.023, -.023, -.019, -.009, -.025, -.010],
]
damping = {
    "cxq": [-.267, -.110, .308, 1.34, 2.08, 2.91, 2.76, 2.05, 1.50, 1.49, 1.83, 1.21],
    "cyr": [.882, .852, .876, .958, .962, .974, .819, .483, .590, 1.21, -.493, -1.04],
    "cyp": [-.108, -.108, -.188, .110, .258, .226, .344, .362, .611, .529, .298, -.227],  # XCHK 45 deg: listing has -2.27
    "czq": [-8.80, -25.8, -28.9, -31.4, -31.2, -30.7, -27.7, -28.2, -29.0, -29.8, -38.3, -35.3],
    "clr": [-.126, -.026, .063, .113, .208, .230, .319, .437, .680, .100, .447, -.330],
    "clp": [-.360, -.359, -.443, -.420, -.383, -.375, -.329, -.294, -.230, -.210, -.120, -.100],
    "cmq": [-7.21, -5.40, -5.23, -5.26, -6.11, -6.64, -5.69, -6.00, -6.20, -6.40, -6.60, -6.00],  # XCHK -5 deg: listing has -.540
    "cnr": [-.380, -.363, -.378, -.386, -.370, -.453, -.550, -.582, -.595, -.637, -1.02, -.840],
    "cnp": [.061, .052, .052, -.012, -.013, -.024, .050, .150, .130, .158, .240, .150],
}

# Thrust in lbf, printed [mach][altitude]. Rows above Mach 1.0 are EST.
altitude_ft = [0, 10000, 20000, 30000, 40000, 50000]
mach_thrust = [0, 0.2, 0.4, 0.6, 0.8, 1.0, 1.2, 1.4, 1.6, 1.8, 2.0]
idle = [
    [1060, 670, 880, 1140, 1500, 1860],
    [635, 425, 690, 1010, 1330, 1700],
    [60, 25, 345, 755, 1130, 1525],
    [-1020, -170, -300, 350, 910, 1360],
    [-2700, -1900, -1300, -247, 600, 1100],
    [-3600, -1400, -595, -342, -200, 700],
    [-4800, -2300, -1200, -700, -400, 300],
    [-6000, -3300, -1900, -1100, -650, 0],
    [-7200, -4300, -2600, -1500, -900, -250],
    [-8400, -5300, -3300, -1900, -1150, -450],
    [-9600, -6300, -4000, -2300, -1400, -600],
]
military = [
    [12680, 9150, 6200, 3950, 2450, 1400],
    [12680, 9150, 6313, 4040, 2470, 1400],
    [12610, 9312, 6610, 4290, 2600, 1560],
    [12640, 9839, 7090, 4660, 2840, 1660],
    [12390, 10176, 7750, 5320, 3250, 1930],
    [11680, 9848, 8050, 6100, 3800, 2310],
    [10600, 9300, 7900, 6300, 4000, 2450],
    [9000, 8300, 7400, 6200, 4050, 2500],
    [7200, 7000, 6500, 5700, 3850, 2400],
    [5200, 5400, 5300, 4900, 3400, 2150],
    [3200, 3700, 3900, 3800, 2800, 1800],
]
maximum = [
    [20000, 15000, 10800, 7000, 4000, 2500],
    [21420, 15700, 11225, 7323, 4435, 2600],
    [22700, 16860, 12250, 8154, 5000, 2835],
    [24240, 18910, 13760, 9285, 5700, 3215],
    [26070, 21075, 15975, 11115, 6860, 3950],
    [28886, 23319, 18300, 13484, 8642, 5057],
    [30500, 26500, 21600, 16100, 10400, 6200],
    [30500, 28500, 24300, 18700, 12100, 7250],
    [29000, 29000, 26200, 20900, 13500, 8100],
    [26500, 28000, 27000, 22200, 14300, 8600],
    [23500, 26000, 26500, 22400, 14400, 8700],
]


def flat(rows):
    return [float(v) for row in rows for v in row]


def by_altitude(rows):
    return [float(rows[m][a]) for a in range(len(altitude_ft)) for m in range(len(mach_thrust))]


def vec(x, y, z):
    return {"x": x, "y": y, "z": z}


def hull(name, part_name, position, tolerance):
    """A point that should not touch the ground, the part it belongs to and the closing speed that only scratches it, m/s."""
    return {"name": name, "part": part_name, "position": vec(*position), "toleranceSpeed": tolerance}


def part(name, start, end, size, mass, break_speed, wear, toughness, on="", lift=0.0, arm=0.0, drag=0.0):
    """A part that can break: its middle line and half its width and height, metres, then its strength and what goes with it."""
    return {"part": name, "on": on, "from": vec(*start), "to": vec(*end), "halfWidth": size[0], "halfHeight": size[1], "massKg": mass,
            "breakSpeed": break_speed, "wear": wear, "toughness": toughness, "lift": lift, "arm": arm, "tornDrag": drag}


def panel(name, on, holds_to, start, end, size, mass, drag):
    """A small part that hangs on another one and falls off by itself once that one has less than this share of its strength left."""
    p = part(name, start, end, size, mass, 3.0, 0.60, 3.0, on=on, drag=drag)
    return {"part": p.pop("part"), "on": p.pop("on"), "holdsTo": holds_to, **p}


def both(parts):
    """Adds the left side of everything on the right. A pair of numbers holds one for the right side and one for the left."""
    out = []
    for p in parts:
        holds = p.get("holdsTo")
        out.append(dict(p, holdsTo=holds[0]) if isinstance(holds, tuple) else p)
        if p["part"].startswith("Right"):
            left = dict(p, part=p["part"].replace("Right", "Left"), on=p["on"].replace("Right", "Left"))
            if isinstance(holds, tuple):
                left["holdsTo"] = holds[1]
            for end in ("from", "to"):
                left[end] = vec(p[end]["x"], -p[end]["y"], p[end]["z"])
            out.append(left)
    return out


# Inertia published for 20,500 lb. That is this aircraft with 798 kg of fuel on board (EST split).
FUEL_KG, EMPTY_KG = 3100.0, 8500.0
reference_share = (20500 * 0.45359237 - EMPTY_KG) / FUEL_KG
fuel_inertia = {"x": 1400.0, "y": 9000.0, "z": 9800.0}
ixx = 9496 * SLUG_FT2 - reference_share * fuel_inertia["x"]
iyy = 55814 * SLUG_FT2 - reference_share * fuel_inertia["y"]
izz = 63100 * SLUG_FT2 - reference_share * fuel_inertia["z"]

config = {
    "id": "kestrel",
    "displayName": "AF-7 Kestrel",
    "aeroModel": "tabulated",
    "sources": [
        "NASA TP-1538 (1979), public domain: aerodynamic and thrust data below Mach 0.6 / 1.0",
        "Stevens & Lewis, Aircraft Control and Simulation, app. A: reduced table set and check case",
        "Estimates: Mach corrections, gear/flap/speed-brake increments, thrust above Mach 1, gear struts",
    ],
    "mass": {
        "emptyKg": EMPTY_KG, "fuelCapacityKg": FUEL_KG,
        "ixx": round(ixx, 1), "iyy": round(iyy, 1), "izz": round(izz, 1), "ixz": round(982 * SLUG_FT2, 1),
        "fuelIxx": fuel_inertia["x"], "fuelIyy": fuel_inertia["y"], "fuelIzz": fuel_inertia["z"],
        "cgEmpty": 0.345, "cgFull": 0.355,
    },
    "geometry": {
        "wingArea": round(300 * FT * FT, 5), "wingSpan": round(30 * FT, 5), "meanChord": round(11.32 * FT, 5),
        "referenceCg": 0.35, "wingHeight": 1.65, "oswaldEfficiency": 0.85,
        "pilotEye": vec(3.95, 0.0, -1.18),
    },
    "aero": {
        "alpha": [float(a) for a in alpha], "elevator": [float(e) for e in elevator],
        "betaAbs": [float(b) for b in beta_abs], "beta": [float(b) for b in beta],
        "cx": flat(cx), "cz": cz, "cm": flat(cm), "cl": flat(cl), "cn": flat(cn),
        "clAileron": flat(cl_aileron), "clRudder": flat(cl_rudder),
        "cnAileron": flat(cn_aileron), "cnRudder": flat(cn_rudder),
        **damping,
        "cyBetaPerDeg": -0.02, "cyAileronFull": 0.021, "cyRudderFull": 0.086, "czElevatorFull": -0.19,
        "elevatorFullDeg": 25.0, "aileronFullDeg": 20.0, "rudderFullDeg": 30.0,
        "compressibility": {  # EST
            "mach": [0, 0.6, 0.8, 0.9, 0.95, 1.0, 1.05, 1.1, 1.2, 1.4, 1.6, 1.8, 2.0, 2.2],
            "waveDrag": [0, 0, .0010, .0045, .0135, .0235, .0265, .0270, .0262, .0245, .0220, .0205, .0195, .0190],
            "liftFactor": [1, 1, 1.07, 1.13, 1.16, 1.16, 1.13, 1.09, 1.0, .86, .75, .66, .59, .53],
            "acShift": [0, 0, .005, .015, .035, .065, .095, .115, .130, .140, .140, .135, .130, .125],
            "controlFactor": [1, 1, 1.0, .96, .90, .82, .74, .68, .60, .50, .43, .38, .34, .31],
            "dampingFactor": [1, 1, 1.05, 1.10, 1.05, 1.0, .92, .85, .75, .62, .52, .46, .42, .40],
        },
        "increments": {  # EST
            "gearDrag": .028, "gearPitch": -.005, "flapLift": .24, "flapDrag": .022, "flapPitch": -.020,
            "speedBrakeDrag": .150, "speedBrakePitch": .0, "storesDrag": .001,
        },
    },
    "engine": {
        "altitudeFt": [float(a) for a in altitude_ft], "mach": [float(m) for m in mach_thrust],
        "idle": by_altitude(idle), "military": by_altitude(military), "maximum": by_altitude(maximum),
        "militaryDetent": 0.77, "angularMomentum": round(160 * SLUG_FT2, 2), "thrustLineOffset": 0.0,
        "tsfcMilitary": round(0.73 * LB_PER_LBF_HOUR, 9), "tsfcAfterburner": round(2.2 * LB_PER_LBF_HOUR, 9),
        "idleFuelFlow": 0.11, "thrustScale": 1.0,
    },
    "gear": {  # EST, sized for a 3 m/s limit sink rate
        "struts": [
            {"name": "nose", "contact": vec(3.45, 0.0, 1.77), "stroke": 0.28, "spring": 128000.0,
             "damperCompression": 10000.0, "damperRebound": 15000.0, "brakeFactor": 0.0, "steerable": True,
             "side": 0, "tyreRadius": 0.23},
            {"name": "mainLeft", "contact": vec(-0.55, -1.18, 1.80), "stroke": 0.30, "spring": 320000.0,
             "damperCompression": 27000.0, "damperRebound": 42000.0, "brakeFactor": 0.60, "steerable": False,
             "side": -1, "tyreRadius": 0.35},
            {"name": "mainRight", "contact": vec(-0.55, 1.18, 1.80), "stroke": 0.30, "spring": 320000.0,
             "damperCompression": 27000.0, "damperRebound": 42000.0, "brakeFactor": 0.60, "steerable": False,
             "side": 1, "tyreRadius": 0.35},
        ],
        "extendSeconds": 5.0, "maxExtendSpeedKnots": 300.0, "limitSinkRate": 3.0, "ultimateSinkRate": 5.5,
        "steeringMaxDeg": 32.0, "steeringHighSpeedDeg": 3.0,
    },
    "actuators": {
        "elevatorLimit": 25.0, "elevatorRate": 60.0, "aileronLimit": 21.5, "aileronRate": 80.0,
        "rudderLimit": 30.0, "rudderRate": 120.0, "bandwidth": 20.2, "leadingEdgeLimit": 25.0,
        "leadingEdgeRate": 25.0, "flapLimit": 20.0, "flapSeconds": 3.0, "speedBrakeSeconds": 0.9,
    },
    "control": {
        "maxLoadFactor": 9.0, "minLoadFactor": -3.0, "maxLoadFactorGearDown": 1.9, "minLoadFactorGearDown": 0.4,
        "alphaLimitDeg": 25.0, "alphaLimitGearDownDeg": 18.0, "negativeAlphaLimitDeg": -8.0,
        "alphaBandwidth": 3.2, "pitchRateBandwidth": 9.0, "maxPitchRateDeg": 45.0,
        "maxRollRateDeg": 280.0, "maxRollRateGearDownDeg": 110.0, "rollBandwidth": 5.5,
        "maxSideslipDeg": 10.0, "sideslipBandwidth": 1.6, "yawRateBandwidth": 4.5,
        "tailStrikePitchDeg": 13.0,
    },
    "limits": {
        "maxCalibratedKnots": 800.0, "maxMach": 2.0, "structuralLoadFactor": 11.5,
        "serviceCeilingFt": 50000.0, "approachAlphaDeg": 13.0,
    },
    "hullPoints": [
        hull("radome", "Nose", (7.6, 0.0, 0.25), 1.5),
        hull("intake", "Fuselage", (2.6, 0.0, 1.02), 2.5),
        hull("bulkhead", "Fuselage", (5.3, 0.0, 0.55), 2.5),
        hull("nozzle", "Fuselage", (-5.9, 0.0, 0.30), 2.5),
        hull("leftVentralFin", "Fuselage", (-4.6, -0.75, 0.60), 2.5),
        hull("rightVentralFin", "Fuselage", (-4.6, 0.75, 0.60), 2.5),
        hull("leftWingtip", "LeftTip", (-1.1, -4.75, -0.05), 1.5),
        hull("rightWingtip", "RightTip", (-1.1, 4.75, -0.05), 1.5),
        hull("leftWing", "LeftWing", (-1.0, -3.25, 0.0), 2.0),
        hull("rightWing", "RightWing", (-1.0, 3.25, 0.0), 2.0),
        hull("leftStabilator", "LeftTail", (-5.5, -2.8, 0.20), 1.5),
        hull("rightStabilator", "RightTail", (-5.5, 2.8, 0.20), 1.5),
        hull("canopy", "Fuselage", (3.6, 0.0, -1.25), 0.5),
        hull("finTip", "Fin", (-5.4, 0.0, -3.35), 0.5),
        hull("spine", "Fuselage", (-3.6, 0.0, -0.95), 0.5),
    ],
    # EST throughout: masses from the usual shares of a fighter of this size, strengths chosen so that a brush can be survived
    # and a blow cannot. The lift shares follow the area of each panel, moved inwards for an elliptic load.
    "parts": both([
        part("Fuselage", (5.5, 0.0, 0.1), (-5.9, 0.0, 0.05), (0.75, 0.85), 4470.0, 13.0, 0.11, 26.0),
        part("Nose", (8.0, 0.0, 0.25), (5.5, 0.0, 0.10), (0.35, 0.40), 350.0, 6.0, 0.20, 8.0, drag=0.030),
        part("RightWing", (-0.4, 1.2, 0.0), (-1.05, 3.3, 0.0), (1.55, 0.15), 460.0, 9.0, 0.28, 14.0, lift=0.23, arm=2.3, drag=0.022),
        part("RightTip", (-1.05, 3.3, 0.0), (-1.45, 4.7, -0.05), (0.85, 0.10), 150.0, 4.0, 0.60, 6.0, on="RightWing", lift=0.065, arm=3.95,
             drag=0.005),
        part("RightTail", (-4.6, 1.0, -0.04), (-5.45, 2.85, 0.21), (0.80, 0.08), 110.0, 5.0, 0.45, 6.0, drag=0.006, arm=1.0),
        part("Fin", (-3.5, 0.0, -0.9), (-4.9, 0.0, -3.3), (0.95, 0.08), 155.0, 5.0, 0.60, 8.0, drag=0.004),
        part("Engine", (-1.8, 0.0, -0.1), (-5.8, 0.0, -0.15), (0.50, 0.50), 1470.0, 13.0, 0.10, 9.0),
        part("NoseGear", (3.5, 0.0, 0.8), (3.45, 0.0, 1.7), (0.25, 0.20), 90.0, 6.0, 0.60, 5.0),
        part("RightGear", (-0.4, 0.75, 0.6), (-0.55, 1.18, 1.7), (0.30, 0.25), 170.0, 6.0, 0.60, 6.0),
        # Panels: one sees them go before the part that carries them does. The aircraft flies on without them.
        panel("RightFlap", "RightWing", 0.72, (-1.9, 1.3, -0.08), (-1.9, 3.25, -0.08), (0.42, 0.05), 40.0, 0.004),
        panel("RightSlat", "RightWing", 0.45, (1.05, 1.65, -0.08), (-0.1, 3.2, -0.08), (0.16, 0.06), 20.0, 0.002),
        panel("Rudder", "Fin", 0.72, (-4.6, 0.0, -1.1), (-5.35, 0.0, -2.8), (0.30, 0.05), 35.0, 0.003),
        panel("RightBrake", "Engine", (0.72, 0.5), (-4.7, 0.75, -0.1), (-5.6, 0.75, -0.1), (0.25, 0.06), 15.0, 0.001),
    ]),
}


def dump(value, indent=0):
    """JSON with one table row per line instead of one number per line."""
    pad = "  " * indent
    if isinstance(value, dict):
        if set(value) == {"x", "y", "z"}:
            return json.dumps(value)
        body = ",\n".join(f'{pad}  {json.dumps(k)}: {dump(v, indent + 1)}' for k, v in value.items())
        return "{\n" + body + "\n" + pad + "}"
    if isinstance(value, list) and value and isinstance(value[0], (int, float)):
        width = 12 if len(value) % 12 == 0 else 11 if len(value) % 11 == 0 else 14
        rows = [", ".join(repr(v) for v in value[i:i + width]) for i in range(0, len(value), width)]
        return "[" + rows[0] + "]" if len(rows) == 1 else \
            "[\n" + ",\n".join(f"{pad}  {r}" for r in rows) + "\n" + pad + "]"
    if isinstance(value, list):
        return "[\n" + ",\n".join(f"{pad}  {dump(v, indent + 1)}" for v in value) + "\n" + pad + "]"
    return json.dumps(value)


target = pathlib.Path(__file__).resolve().parents[2] / "Assets/BlackHorizon/Data/Aircraft/kestrel.json"
target.parent.mkdir(parents=True, exist_ok=True)
target.write_text(dump(config) + "\n")
json.loads(target.read_text())
print(f"wrote {target} ({target.stat().st_size} bytes)")
