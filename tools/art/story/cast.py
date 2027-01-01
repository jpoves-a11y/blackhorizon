"""Who looks like what. Everybody here is invented."""

import numpy as np

from people import Person, ease, neutral

# Colours of the sides: AERIS cool greys and cyan, VARKOS blue-grey and amber, CIVITAS white and orange, SPECTRE graphite.
SIDE = {"aeris": "#8fd6e8", "varkos": "#f4b63c", "civitas": "#ff8d50", "spectre": "#ccd6da"}


def sides(top, side, back):
    """Length of hair by where it grows: a function of the direction from the middle of the head."""
    def cut(u):
        low = ease(-u[:, 2], -0.55, -0.15)
        behind = ease(u[:, 1], 0.1, 0.6)
        return top * (1 - low) + (side * (1 - behind) + back * behind) * low
    return cut


temple = lambda x, y: lambda r: np.clip(1.3 - np.hypot(np.abs(r[:, 0]) - x, r[:, 1] + y) / 0.03, 0, 1)

REED = {"head/head-rectangular": .35, "chin/chin-prominent-incr": .3, "chin/chin-width-incr": .1, "nose/nose-scale-vert-incr": .2, "nose/nose-hump-incr": .25, "nose/nose-scale-horiz-decr": .2, "cheek/*-cheek-bones-incr": .5,
        "eyebrows/eyebrows-trans-down": .3, "eyes/*-eye-corner2-down": .25}

LOOKS = {
    # Commander of the Lamplighters, 52. Dark hair cut to the jaw, going grey from the temples; collar up.
    "voss": dict(
        side="aeris", man=0.12, age=62, muscle=.55, weight=.36, seed=11,
        shape={"head/head-oval": .5, "cheek/*-cheek-bones-incr": .7, "cheek/*-cheek-volume-decr": .35, "chin/chin-width-decr": .15, "nose/nose-hump-incr": .35, "nose/nose-point-width-decr": .4,
               "nose/nose-scale-horiz-decr": .3, "mouth/mouth-scale-horiz-incr": .2, "mouth/mouth-lowerlip-volume-decr": .3, "eyes/*-eye-scale-decr": .15, "eyebrows/eyebrows-trans-down": .15,
               "mouth/mouth-laugh-lines-in": .5, "eyes/*-eye-bag-incr": .4},
        skin="#e9bda2", lips="#a9635c", iris="#7d97a5", brow="#3b332f", sockets=.55, tired=.55, lash="#241a1a", lashes=.7,
        brows=dict(thick=.95, arch=.85),
        hair=dict(kind="part-0.02", color="#3a3431", length=.165, cut=sides(1.0, .98, .85), count=17000, lift=.62, volume=(.002, .017), weight=.55, clump=.55, clumps=340, grey=.14,
                  streak=("#cfd2d4", lambda r: np.clip(1.25 - np.abs(r[:, 0] + .052) / .022, 0, 1) * (r[:, 1] < .02) * .85)),
        wears=[("suit", dict(color="#4f5f6b", seed=3)), ("jacket", dict(color="#2f3942", opening=((1.18, .0), (1.36, .036), (1.45, .055)), seed=4)), ("collar", dict(kind="stand", color="#55666f", gap=30, high=.30)),
               ("lapel", dict(color="#3a4650", width=.052, notch=False)), ("patch", dict(x=.100, z=1.335, color="#8fd6e8", inner="#1d2830")),
               ("line", dict(xz=[(-.072, 1.330), (-.118, 1.328)], width=.016, color="#c9d3d8"))]),
    # Your wingman, 26. Everything about him is a little too fast, his hair as well.
    "mercer": dict(
        side="aeris", man=1, age=25, muscle=.55, weight=.42, seed=21,
        shape={"head/head-rectangular": .25, "chin/chin-prominent-incr": .2, "chin/chin-width-incr": .15, "nose/nose-scale-vert-decr": .1, "nose/nose-point-up": .35, "mouth/mouth-scale-horiz-incr": .45,
               "mouth/mouth-angles-up": .35, "ears/*-ear-wing-incr": .35, "eyes/*-eye-scale-incr": .15, "cheek/*-cheek-bones-incr": .3},
        skin="#e6ab86", lips="#bb7563", iris="#7a5a34", brow="#4a3020", stubble=.28, blush=.4, sockets=.3,
        brows=dict(thick=1.25, arch=1.1),
        hair=dict(kind="forward", color="#5b3a22", length=.058, cut=sides(1.15, .42, .5), count=15000, lift=.85, volume=(.003, .022), weight=.10, clump=.72, clumps=150, wild=.30, curl=.0022, turns=1.2,
                  line=dict(forehead=1.708, temple=1.688)),
        wears=[("suit", dict(color="#5f7683", seed=7)), ("collar", dict(kind="fold", color="#6d8593", gap=54, high=.24)), ("zip", dict(top=1.428)), ("headset", dict(neck=True, mic=False)),
               ("patch", dict(x=.092, z=1.335, color="#8fd6e8", inner="#1d2830")), ("line", dict(xz=[(-.068, 1.330), (-.114, 1.328)], width=.016, color="#d5dde1"))]),

    # Crew chief, 61. A bright cloth round her hair, goggles on it, and oil on everything else.
    "ruth": dict(
        side="aeris", man=.18, age=66, muscle=.6, weight=.66, race={"african": 1}, seed=31,
        shape={"head/head-round": .45, "cheek/*-cheek-volume-incr": .4, "mouth/mouth-laugh-lines-in": .6, "eyes/*-eye-bag-incr": .5, "chin/chin-jaw-drop-incr": .15, "nose/nose-scale-horiz-incr": .1, "neck/neck-double-incr": .2},
        skin="#8a5638", lips="#7a3f34", iris="#3b2415", brow="#1f1714", blush=.15, sockets=.5, tired=.4, lashes=.6,
        brows=dict(thick=.75, arch=1.2),
        hair=dict(kind="out", color="#6e6a68", length=.022, count=5000, lift=1.0, curl=.004, turns=3.5, clump=.3, wild=.5, grey=.45, under=lambda p: (p[:, 2] < 1.70) * 1.0, volume=(.002, .008)),
        wears=[("suit", dict(color="#c9c2ae", seed=9)), ("jacket", dict(color="#3f5563", opening=((1.16, .0), (1.34, .040), (1.45, .054)), seed=5, low=.24)), ("collar", dict(kind="fold", color="#4b6373", gap=60, high=.22, over=True)),
               ("lapel", dict(color="#4b6373", width=.038, notch=False)), ("scarf", dict(color="#d2542c")),
               ("patch", dict(x=.098, z=1.325, color="#8fd6e8", inner="#1d2830"))]),

    # The voice of the tower, 31.
    "noor": dict(
        side="aeris", man=.05, age=29, muscle=.45, weight=.42, race={"caucasian": .75, "asian": .25}, seed=41,
        shape={"head/head-oval": .4, "eyes/*-eye-scale-incr": .30, "nose/nose-hump-incr": .30, "nose/nose-scale-horiz-decr": .25, "mouth/mouth-lowerlip-volume-incr": .3, "mouth/mouth-upperlip-volume-incr": .2, "chin/chin-width-decr": .2},
        skin="#d79f78", lips="#a85a50", iris="#4a2f1a", brow="#1d1412", blush=.35, sockets=.6, lid="#8a5a48", lash="#120c0c", lashes=1.15,
        brows=dict(thick=1.25, arch=1.35),
        hair=dict(kind="back", color="#1d1517", length=.150, count=15000, lift=.25, volume=(.001, .011), weight=.1, clump=.35, tie=(0, .100, -.006), much=.18, wild=.04, steps=12),
        hairs=[dict(kind="part0.01", color="#1d1517", length=.105, count=420, lift=.45, volume=(.004, .014), weight=.7, clump=.6, clumps=12, name="loose",
                    under=lambda p: ((np.abs(p[:, 0]) > .040) & (p[:, 1] < -.085)) * 1.0)],
        wears=[("suit", dict(color="#2c5a64", seed=13, bump=.5)), ("collar", dict(kind="turtle", color="#32656f")), ("bun", dict(color="#1d1517")), ("headset", dict(side=-1)),
               ("patch", dict(x=.095, z=1.325, size=(.019, .019), color="#8fd6e8", inner="#1d2830"))]),

    # Iris Falk, 34, the best shot of the wing. Not a hair out of place, and freckles that she would rather not have.
    "slate": dict(
        side="aeris", man=.12, age=31, muscle=.55, weight=.34, seed=51,
        shape={"head/head-rectangular": .3, "cheek/*-cheek-bones-incr": .8, "cheek/*-cheek-volume-decr": .4, "chin/chin-width-decr": .05, "nose/nose-scale-horiz-decr": .45, "nose/nose-point-width-decr": .4, "mouth/mouth-scale-horiz-decr": .15,
               "mouth/mouth-lowerlip-volume-decr": .35, "mouth/mouth-angles-down": .2, "eyes/*-eye-height2-decr": .25, "forehead/forehead-scale-vert-incr": .15},
        skin="#f2cdb6", lips="#c07b72", iris="#8fc0d2", brow="#a58a66", blush=.35, sockets=.35, lash="#4a3830", lashes=.8, freckles=.8,
        brows=dict(thick=.75, arch=.55),
        hair=dict(kind="down", color="#e6d9b4", length=.128, cut=lambda u: np.where((u[:, 1] < -.35) & (u[:, 2] > .2), .60, 1.0), count=20000, lift=.22, volume=(.002, .009), weight=1.1, clump=.22, much=.07, wild=.02, vary=(.95, 1.03),
                  line=dict(forehead=1.706)),
        wears=[("suit", dict(color="#566c79", seed=17)), ("collar", dict(kind="stand", color="#647b89", gap=16, high=.36)), ("zip", dict(top=1.428)),
               ("strap", dict(width=.034, color="#22292e")),
               ("patch", dict(x=.110, z=1.335, size=(.020, .020), color="#8fd6e8", inner="#1d2830")), ("line", dict(xz=[(-.092, 1.330), (-.128, 1.327)], width=.015, color="#d5dde1"))]),

    # Intelligence, 53. Not a pilot.
    "cross": dict(
        side="aeris", man=1, age=52, muscle=.38, weight=.36, race={"caucasian": .55, "asian": .45}, seed=61,
        shape={"head/head-oval": .5, "head/head-scale-horiz-decr": .3, "cheek/*-cheek-volume-decr": .45, "chin/chin-width-decr": .3, "nose/nose-scale-horiz-decr": .35, "nose/nose-scale-vert-incr": .25, "mouth/mouth-scale-horiz-incr": .1,
               "mouth/mouth-lowerlip-volume-decr": .3, "eyes/*-eye-bag-incr": .35, "forehead/forehead-scale-vert-incr": .3},
        skin="#dcb18c", lips="#a96f5f", iris="#3a3330", brow="#2a2422", blush=.12, sockets=.45, tired=.55, stubble=.10,
        brows=dict(thick=.9, arch=.7),
        hair=dict(kind="part0.030", color="#1f1d20", length=.066, cut=sides(1.0, .30, .35), count=16000, lift=.32, volume=(.001, .010), weight=.25, clump=.45, clumps=300, grey=.10, wild=.03,
                  streak=("#b9bdc2", temple(.070, .02)), line=dict(forehead=1.716, temple=1.690, recede=.007)),
        wears=[("suit", dict(color="#aebac2", seed=19, wrinkle=.0022, bump=.25)), ("jacket", dict(color="#6d757b", opening=((1.12, .0), (1.32, .040), (1.45, .055)), seed=6, bump=.55, low=.10, offset=.012)), ("collar", dict(kind="shirt", color="#bcc7ce", gap=20)),
               ("tie", dict(color="#3b5866")), ("lapel", dict(color="#7b838a", width=.072)), ("glasses", dict(color="#1b1f24", lens=0))]),

    # General of VARKOS, 71.
    "sokolov": dict(
        side="varkos", man=1, age=80, muscle=.45, weight=.52, seed=71,
        shape={"head/head-square": .45, "chin/chin-width-incr": .3, "chin/chin-jaw-drop-incr": .2, "nose/nose-scale-vert-incr": .3, "nose/nose-hump-incr": .35, "nose/nose-volume-incr": .3, "ears/*-ear-scale-incr": .45, "eyes/*-eye-bag-incr": .7,
               "mouth/mouth-laugh-lines-in": .7, "mouth/mouth-upperlip-volume-decr": .4, "eyebrows/eyebrows-trans-down": .4, "eyes/*-eye-eyefold-down": .3},
        skin="#dfae91", lips="#a5695c", iris="#6f97a8", brow="#d8d8d4", blush=.45, sockets=.6, tired=.6,
        brows=dict(thick=1.9, arch=.8, long=.0125, count=420),
        hair=dict(kind="back", color="#cfd0ce", length=.034, cut=sides(.9, .75, .7), count=9500, lift=.42, volume=(.001, .006), weight=.1, clump=.35, much=.08, line=dict(forehead=1.728, temple=1.694, recede=.012)),
        beard=dict(color="#cfcfca", long=.013, count=1500, moustache=1.0, chin=0.0, hang=.8, radius=.00034),
        wears=[("suit", dict(color="#3f4b5c", seed=23, wrinkle=.002)), ("collar", dict(kind="stand", color="#48566a", gap=14, high=.44)),
               ("line", dict(xz=[(.0, 1.43), (.0, 1.25), (.0, .95)], width=.006, color="#2c3542", name="seam")),
               *[("patch", dict(x=0.0, z=z, size=(.0065, .0065), color="#f4b63c")) for z in (1.40, 1.335, 1.27, 1.205)],
               ("line", dict(xz=[(.055, 1.348), (.125, 1.345)], width=.011, color="#f4b63c")), ("line", dict(xz=[(.055, 1.334), (.125, 1.331)], width=.011, color="#9aa7b5")), ("boards", dict(color="#2c3542", band="#f4b63c"))]),

    # Anya Reznik, 27, pilot of VARKOS.
    "vesna": dict(
        side="varkos", man=.08, age=24, muscle=.55, weight=.36, race={"caucasian": .8, "asian": .2}, seed=81,
        shape={"head/head-invertedtriangular": .4, "cheek/*-cheek-bones-incr": 1.0, "eyes/*-eye-corner2-up": .5, "eyes/*-eye-scale-incr": .2, "nose/nose-scale-vert-decr": .15, "nose/nose-point-up": .2, "mouth/mouth-upperlip-volume-incr": .3,
               "mouth/mouth-scale-horiz-decr": .1, "chin/chin-prominent-incr": .2, "eyebrows/eyebrows-angle-up": .5},
        skin="#eebfa0", lips="#b7463f", lipstick=.9, iris="#c08a2e", brow="#19130f", blush=.35, sockets=.45, lid="#7a4a3c", lash="#0e0a0a", lashes=1.2,
        brows=dict(thick=1.05, arch=1.5),
        hair=dict(kind="back", color="#16131a", length=.165, count=16000, lift=.18, volume=(.001, .009), weight=.1, clump=.35, tie=(.030, .092, -.050), much=.2, wild=.03),
        wears=[("suit", dict(color="#4d5c70", seed=27)), ("collar", dict(kind="stand", color="#f4b63c", gap=30, high=.26)),
               ("zip", dict(top=1.428)), ("strap", dict(width=.034, color="#1f242b")), ("braid", {}),
               ("patch", dict(x=-.105, z=1.335, size=(.020, .020), color="#f4b63c", inner="#232c3a"))]),

    # Pilot of CIVITAS, 57. A big man who has never been in a hurry.
    "brandt": dict(
        side="civitas", man=1, age=60, muscle=.6, weight=.72, height=.7, seed=91,
        shape={"head/head-square": .3, "head/head-fat-incr": .2, "nose/nose-volume-incr": .45, "nose/nose-scale-horiz-incr": .2, "cheek/*-cheek-volume-incr": .3, "mouth/mouth-laugh-lines-in": .6, "eyes/*-eye-bag-incr": .5, "eyes/*-eye-corner2-down": .4},
        skin="#e0a184", lips="#a8655a", iris="#5f8f8a", brow="#a88a60", blush=.85, sockets=.4, tired=.4,
        brows=dict(thick=1.5, arch=.7, long=.010),
        hair=dict(kind="down", color="#a98f69", length=.050, count=6000, lift=.4, weight=.5, clump=.4, grey=.35, under=lambda p: (p[:, 2] < 1.69) * 1.0),
        beard=dict(color="#a98d66", long=.034, count=9000, moustache=1.0, cheek=1.612, hang=.72, spread=.30, radius=.00034),
        wears=[("suit", dict(color="#d9dad4", seed=29, bump=.5)), ("jacket", dict(color="#e2662f", opening=((1.22, .0), (1.38, .040), (1.45, .056)), seed=8, offset=.015)), ("collar", dict(kind="turtle", color="#c9cac4")),
               ("lapel", dict(color="#f0ece2", width=.040, notch=False)), ("knit", dict(color="#34424f", band="#2b3742")), ("line", dict(xz=[(.070, 1.300), (.150, 1.296)], width=.030, color="#f4f2ec"))]),

    # Test pilot, 44. Has left six aircraft before they landed.
    "kessler": dict(
        side="spectre", man=.15, age=46, muscle=.6, weight=.28, seed=101,
        shape={"head/head-diamond": .5, "cheek/*-cheek-bones-incr": .9, "cheek/*-cheek-volume-decr": .8, "chin/chin-width-decr": .15, "nose/nose-hump-incr": .55, "nose/nose-scale-horiz-decr": .2, "mouth/mouth-scale-horiz-incr": .25,
               "mouth/mouth-lowerlip-volume-decr": .25, "eyes/*-eye-bag-incr": .5, "eyebrows/eyebrows-angle-down": .2},
        skin="#e5bda6", lips="#9b6158", iris="#9ab08a", brow="#6b5a4a", blush=.2, sockets=.8, tired=.9, lash="#2a2020", lashes=.6, scar=True,
        brows=dict(thick=.9, arch=.9),
        hair=dict(kind="forward", color="#ded9cb", length=.026, cut=sides(1.25, .25, .3), count=15000, lift=1.0, volume=(.002, .012), weight=.0, clump=.55, clumps=420, wild=.34, much=.10),
        grey=dict(color="#6d635a", much=.55),
        wears=[("suit", dict(color="#4a5055", seed=33)), ("collar", dict(kind="stand", color="#3a4045", gap=34, high=.30)), ("zip", dict(top=1.428)), ("strap", dict(width=.030, color="#23272b")),
               ("patch", dict(x=.108, z=1.330, size=(.022, .022), color="#5c6368", shape="square"))]),

    # Jonah Reed, 40, eight years after everybody stopped looking for him.
    "reed": dict(
        side="spectre", man=1, age=44, muscle=.45, weight=.22, height=.65, seed=111, shape=dict(REED, **{"cheek/*-cheek-volume-decr": .9, "eyes/*-eye-bag-incr": .5}),
        skin="#d3a68c", lips="#97695f", iris="#7fa3b8", brow="#3c2d25", blush=.1, sockets=.85, tired=.9,
        brows=dict(thick=1.15, arch=.8),
        hair=dict(kind="part0.005", color="#40312a", length=.150, cut=sides(1.0, 1.0, .95), count=15000, lift=.35, volume=(.002, .013), weight=.8, clump=.72, clumps=170, grey=.16, wild=.08, curl=.0022, turns=1.6),
        beard=dict(color="#443229", long=.024, count=8000, cheek=1.606, hang=.75, spread=.26, radius=.00032),
        wears=[("suit", dict(color="#3d4246", seed=37)), ("collar", dict(kind="stand", color="#33383c", gap=30, high=.34)), ("strap", dict(width=.032, color="#1d2023")),
               ("patch", dict(x=.108, z=1.330, size=(.022, .022), color="#ccd6da", inner="#3d4246"))]),

    # The same man in 2026.
    "harbor": dict(
        side="aeris", man=1, age=27, muscle=.6, weight=.42, height=.65, seed=111, shape=dict(REED, **{"mouth/mouth-angles-up": .3}),
        skin="#e0ab8a", lips="#ad7466", iris="#7fa3b8", brow="#3c2d25", blush=.35, sockets=.3, stubble=.18,
        brows=dict(thick=1.15, arch=.95),
        hair=dict(kind="part0.030", color="#49352a", length=.056, cut=sides(1.0, .20, .3), count=15000, lift=.34, volume=(.002, .006), weight=.55, clump=.6, clumps=220, wild=.08),
        wears=[("suit", dict(color="#65808e", seed=39)), ("collar", dict(kind="fold", color="#7690a0", gap=50, high=.24)), ("zip", dict(top=1.428)),
               ("patch", dict(x=.098, z=1.335, color="#8fd6e8", inner="#1d2830")), ("line", dict(xz=[(-.068, 1.330), (-.114, 1.328)], width=.016, color="#d5dde1"))]),

    # Director of SPECTRE, 63. Like the manager of a good hotel.
    "reave": dict(
        side="spectre", man=1, age=58, muscle=.45, weight=.46, seed=121,
        shape={"head/head-oval": .6, "chin/chin-prominent-incr": .25, "chin/chin-cleft-incr": .3, "nose/nose-scale-horiz-decr": .3, "nose/nose-scale-vert-incr": .15, "mouth/mouth-scale-horiz-incr": .25, "mouth/mouth-angles-up": .45,
               "mouth/mouth-dimples-in": .4, "eyes/*-eye-height2-decr": .3, "cheek/*-cheek-bones-incr": .35},
        skin="#e3b08f", lips="#b37566", iris="#a9b4b8", brow="#8e8d8c", blush=.25, sockets=.3,
        brows=dict(thick=1.0, arch=1.15),
        hair=dict(kind="back", color="#c6c8ca", length=.105, cut=sides(1.0, .72, .75), count=18000, lift=.30, volume=(.001, .012), weight=.05, clump=.42, clumps=420, much=.10, wild=.02, line=dict(forehead=1.718, temple=1.690, recede=.008)),
        wears=[("suit", dict(color="#eceae4", seed=43, wrinkle=.001, bump=.1)), ("jacket", dict(color="#2a2d31", opening=((1.06, .0), (1.26, .046), (1.45, .058)), seed=10, bump=.2, wrinkle=.0015, low=.10)), ("collar", dict(kind="shirt", color="#f3f1ec", gap=20)), ("tie", dict(color="#7a1f26")),
               ("lapel", dict(color="#33373c", width=.064)), ("line", dict(xz=[(.098, 1.318), (.136, 1.322)], width=.018, color="#f3f1ec", name="square"))]),

    # Captain of relief flight 117, 59.
    "brenner": dict(
        side="civitas", man=1, age=62, muscle=.42, weight=.70, seed=131,
        shape={"head/head-round": .5, "head/head-fat-incr": .3, "neck/neck-double-incr": .5, "nose/nose-volume-incr": .35, "cheek/*-cheek-volume-incr": .35, "mouth/mouth-laugh-lines-in": .4, "eyes/*-eye-bag-incr": .4},
        skin="#e6ad8e", lips="#ad6c5e", iris="#5b4632", brow="#77726c", blush=.7, sockets=.35,
        brows=dict(thick=1.3, arch=1.0),
        hair=dict(kind="down", color="#8b8781", length=.022, count=5000, lift=.4, weight=.4, grey=.4, under=lambda p: (p[:, 2] < 1.70) * 1.0),
        beard=dict(color="#7d7872", long=.017, count=2600, moustache=1.0, chin=0.0, hang=.85, radius=.00036),
        wears=[("suit", dict(color="#f0f1ee", seed=47, wrinkle=.0015, bump=.12)), ("jacket", dict(color="#27313d", opening=((1.12, .0), (1.32, .040), (1.45, .055)), seed=12, bump=.2, low=.10)), ("collar", dict(kind="shirt", color="#f5f5f2", gap=20)),
               ("tie", dict(color="#d8622c")), ("lapel", dict(color="#303c4a", width=.056)), ("cap", {})]),

    # Radio operator, 24. Sixteen hours in the water.
    "pike": dict(
        side="aeris", man=1, age=21, muscle=.35, weight=.28, seed=141,
        shape={"head/head-oval": .6, "ears/*-ear-wing-incr": .9, "ears/*-ear-scale-incr": .4, "nose/nose-scale-vert-incr": .2, "nose/nose-point-up": .3, "chin/chin-width-decr": .35, "chin/chin-prominent-decr": .3, "neck/neck-scale-horiz-decr": .3, "eyes/*-eye-scale-incr": .2},
        skin="#f0c3a8", lips="#a87c80", iris="#6a8f62", brow="#a5562a", blush=.75, sockets=.6, tired=.7, freckles=1.0,
        brows=dict(thick=.9, arch=1.3),
        hair=dict(kind="forward", color="#a34e22", length=.062, cut=sides(1.0, .55, .6), count=12000, lift=.25, volume=(.001, .006), weight=.75, clump=.92, clumps=95, wild=.10),
        wears=[("suit", dict(color="#4b606c", seed=51)), ("collar", dict(kind="fold", color="#5b7380", gap=44, high=.22)), ("zip", dict(top=1.428)), ("float", {})]),

    # Keeps a lighthouse, 78.
    "keeper": dict(
        side="civitas", man=1, age=88, muscle=.4, weight=.45, seed=151,
        shape={"head/head-rectangular": .3, "nose/nose-volume-incr": .5, "nose/nose-hump-incr": .3, "ears/*-ear-scale-incr": .6, "eyes/*-eye-bag-incr": .8, "mouth/mouth-laugh-lines-in": .8, "mouth/mouth-upperlip-volume-decr": .4},
        skin="#cf9470", lips="#96604f", iris="#7da0a6", brow="#e2e1db", blush=.8, sockets=.6, tired=.7,
        brows=dict(thick=1.9, arch=.9, long=.013, count=420),
        hair=dict(kind="down", color="#dddbd4", length=.045, count=5500, lift=.5, weight=.5, clump=.5, under=lambda p: (p[:, 2] < 1.70) * 1.0, much=.07),
        beard=dict(color="#e0ded6", long=.040, count=9000, cheek=1.610, hang=.70, spread=.30, radius=.00036),
        wears=[("suit", dict(color="#27343f", seed=57, bump=.6)), ("collar", dict(kind="turtle", color="#2f3e4a")), ("cap", dict(color="#2a3743", band="#1f2932", badge=None, soft=True, peak="#151b21")),
               ("jacket", dict(color="#c9962c", opening=((1.10, .0), (1.34, .050), (1.45, .062)), offset=.014, seed=15)), ("lapel", dict(color="#d8a53a", width=.036, notch=False)),
               ("ring", dict(heights=(-.62, -.40, -.05, .16, .20, .10), offs=(.046, .034, .026, .026, .020, .012), color="#d8a53a", name="hoodcollar", gap=70, back=.01))]),

    # The new man on the white transport, 22. The cap was Brandt's, and it is too big for him.
    "boy": dict(
        side="civitas", man=1, age=20, muscle=.38, weight=.34, seed=161,
        shape={"head/head-oval": .5, "ears/*-ear-wing-incr": .7, "nose/nose-point-up": .3, "nose/nose-scale-horiz-incr": .1, "chin/chin-width-decr": .2, "eyes/*-eye-scale-incr": .25, "mouth/mouth-upperlip-volume-incr": .2},
        skin="#d9a27c", lips="#a5665a", iris="#4a3524", brow="#33241a", blush=.6, sockets=.35, freckles=.5,
        brows=dict(thick=1.0, arch=1.25),
        hair=dict(kind="forward", color="#3a291e", length=.050, count=7000, lift=.4, volume=(.001, .006), weight=.8, clump=.7, clumps=140, wild=.15, curl=.002, turns=1.4, under=lambda p: (p[:, 2] < 1.700) * 1.0),
        wears=[("suit", dict(color="#d9dad4", seed=61, bump=.5)), ("jacket", dict(color="#e2662f", opening=((1.22, .0), (1.38, .040), (1.45, .056)), seed=8, offset=.019)), ("collar", dict(kind="fold", color="#c9cac4", gap=44, high=.22)),
               ("lapel", dict(color="#f0ece2", width=.040, notch=False)), ("knit", dict(color="#34424f", band="#2b3742", line=1.674))]),

    # Military police since Monday. Before that he was in the band.
    "hunter": dict(
        side="aeris", man=1, age=24, muscle=.42, weight=.62, seed=171,
        shape={"head/head-round": .7, "head/head-fat-incr": .25, "cheek/*-cheek-volume-incr": .5, "nose/nose-volume-incr": .2, "nose/nose-scale-vert-decr": .2, "eyes/*-eye-scale-incr": .3, "chin/chin-width-decr": .1},
        skin="#e9b79a", lips="#b06a5c", iris="#5d7f94", brow="#8a6238", blush=.9, sockets=.2,
        brows=dict(thick=.9, arch=1.4),
        hair=dict(kind="down", color="#8a6238", length=.020, count=5000, lift=.4, weight=.4, under=lambda p: (p[:, 2] < 1.70) * 1.0),
        wears=[("suit", dict(color="#3b4a55", seed=71)), ("collar", dict(kind="fold", color="#465662", gap=40, high=.24)), ("zip", dict(top=1.428)), ("cap", dict(color="#33414c", band="#e9ecec", badge="#8fd6e8")),
               ("line", dict(xz=[(.060, 1.345), (.125, 1.342)], width=.018, color="#e9ecec"))]),
    "deputy": dict(
        side="aeris", man=1, age=38, muscle=.4, weight=.30, seed=181,
        shape={"head/head-rectangular": .6, "cheek/*-cheek-volume-decr": .5, "nose/nose-scale-vert-incr": .4, "nose/nose-hump-incr": .4, "ears/*-ear-scale-incr": .3, "chin/chin-jaw-drop-incr": .3},
        skin="#b98463", lips="#8f5b4d", iris="#3d2a1c", brow="#241a16", blush=.2, sockets=.5, stubble=.25,
        brows=dict(thick=1.3, arch=.7),
        hair=dict(kind="down", color="#231a17", length=.018, count=5000, lift=.4, weight=.4, under=lambda p: (p[:, 2] < 1.70) * 1.0),
        beard=dict(color="#2a1f1a", long=.011, count=1500, moustache=1.0, chin=0.0, hang=.8, radius=.00034),
        wears=[("suit", dict(color="#3b4a55", seed=73)), ("collar", dict(kind="fold", color="#465662", gap=40, high=.24)), ("zip", dict(top=1.428)), ("cap", dict(color="#33414c", band="#e9ecec", badge="#8fd6e8")),
               ("line", dict(xz=[(.060, 1.345), (.125, 1.342)], width=.018, color="#e9ecec"))]),

    # Captain of a patrol boat of VARKOS. Has soup.
    "tern": dict(
        side="varkos", man=1, age=48, muscle=.6, weight=.66, seed=191,
        shape={"head/head-square": .5, "nose/nose-volume-incr": .4, "cheek/*-cheek-volume-incr": .3, "eyes/*-eye-corner2-down": .3, "eyes/*-eye-bag-incr": .3},
        skin="#cf987a", lips="#96604f", iris="#5e6f5a", brow="#2b211c", blush=.8, sockets=.45,
        brows=dict(thick=1.6, arch=.8),
        hair=dict(kind="down", color="#2b211c", length=.024, count=5000, lift=.4, weight=.4, under=lambda p: (p[:, 2] < 1.70) * 1.0),
        beard=dict(color="#33271f", long=.022, count=9000, cheek=1.604, hang=.6, spread=.24, radius=.00033),
        wears=[("suit", dict(color="#2c3a4e", seed=77, bump=.5)), ("collar", dict(kind="turtle", color="#34445a")), ("cap", dict(color="#2c3a4e", band="#1d2734", badge="#f4b63c", soft=True, peak="#12161c")),
               ("patch", dict(x=.100, z=1.330, color="#f4b63c", inner="#232c3a"))]),

    # On the wall of the kitchen: she had eleven medals and one match.
    "mother": dict(
        side="aeris", man=.12, age=48, muscle=.5, weight=.45, seed=201,
        shape={"head/head-rectangular": .2, "nose/nose-point-up": .3, "mouth/mouth-scale-horiz-incr": .4, "mouth/mouth-angles-up": .3, "cheek/*-cheek-bones-incr": .4, "ears/*-ear-wing-incr": .2},
        skin="#e4ab88", lips="#b3675a", iris="#7a5a34", brow="#4a3020", blush=.4, sockets=.3,
        brows=dict(thick=.95, arch=1.3),
        hair=dict(kind="back", color="#6a452a", length=.120, count=14000, lift=.6, volume=(.003, .020), weight=.3, clump=.55, clumps=200, curl=.002, turns=1.4, wild=.12),
        wears=[("suit", dict(color="#5a5244", seed=81)), ("jacket", dict(color="#5b3a26", opening=((1.18, .0), (1.36, .045), (1.45, .058)), seed=4)), ("collar", dict(kind="fold", color="#6d4a30", gap=52, high=.26, over=True)),
               ("lapel", dict(color="#6d4a30", width=.050, notch=False)), ("goggles", {})]),
    # Somebody in the town who keeps a plate warm. Nobody asks her name.
    "neighbour": dict(
        side="civitas", man=.05, age=72, muscle=.4, weight=.62, seed=221,
        shape={"head/head-round": .3, "nose/nose-point-up": .2, "cheek/*-cheek-volume-incr": .4, "mouth/mouth-laugh-lines-in": .7, "eyes/*-eye-bag-incr": .5, "mouth/mouth-angles-up": .3},
        skin="#dca183", lips="#a5665a", iris="#6f7f86", brow="#a9a49c", blush=.6, sockets=.45, tired=.4,
        brows=dict(thick=.8, arch=1.2),
        hair=dict(kind="back", color="#bdb9b2", length=.128, count=15000, lift=.25, volume=(.001, .011), weight=.1, clump=.35, tie=(0, .100, -.006), much=.18, wild=.04, steps=12),
        wears=[("suit", dict(color="#7d4a55", seed=91, bump=.5)), ("jacket", dict(color="#6f8068", opening=((1.12, .0), (1.32, .040), (1.45, .055)), seed=14, bump=.6, low=.22)), ("collar", dict(kind="fold", color="#ece7da", gap=40, high=.20)),
               ("bun", dict(color="#bdb9b2"))]),

    # Her elder son. The one with the teeth.
    "paul": dict(
        side="aeris", man=1, age=31, muscle=.7, weight=.48, seed=211,
        shape={"head/head-rectangular": .45, "chin/chin-prominent-incr": .5, "chin/chin-width-incr": .35, "nose/nose-point-up": .15, "mouth/mouth-scale-horiz-incr": .7, "mouth/mouth-angles-up": .5, "cheek/*-cheek-bones-incr": .5, "ears/*-ear-wing-incr": .2},
        skin="#e2a47e", lips="#b3705f", iris="#7a5a34", brow="#4a3020", blush=.35, sockets=.3,
        brows=dict(thick=1.35, arch=1.0),
        hair=dict(kind="back", color="#5b3a22", length=.075, cut=sides(1.1, .45, .5), count=15000, lift=.75, volume=(.003, .018), weight=.1, clump=.6, clumps=200, wild=.08),
        wears=[("suit", dict(color="#5f7683", seed=83)), ("collar", dict(kind="fold", color="#6d8593", gap=50, high=.24)), ("zip", dict(top=1.428)), ("patch", dict(x=.092, z=1.335, color="#8fd6e8", inner="#1d2830"))]),
}

# Nobody's face: only helmets.
def pilot(side, suit, helmet, stripe=None, visor="#141a22", mark=None, seed=5):
    return dict(side=side, man=.6, age=30, muscle=.55, weight=.40, seed=seed, skin="#c79a80", brows=False,
                wears=[("suit", dict(color=suit, seed=seed)), ("collar", dict(kind="stand", color=suit, gap=20, high=.30)), ("zip", dict(top=1.428)), ("strap", dict(width=.036, color="#1f2428")),
                       ("helmet", dict(color=helmet, stripe=stripe, visor=visor, mark=mark)), ("patch", dict(x=.108, z=1.335, color=SIDE[side], inner="#1d2830"))])


# The same people at other moments of the story: Cross once he has left his grey coat behind, the general as a guest who came under a hood, and Mercer after
# three days at the lighthouse.
LOOKS["cross_shirt"] = {**LOOKS["cross"], "wears": [w for w in LOOKS["cross"]["wears"] if w[0] not in ("jacket", "lapel")]}
LOOKS["sokolov_guest"] = {**LOOKS["sokolov"], "wears": [
    ("suit", dict(color="#b9bab2", seed=23, wrinkle=.002, bump=.25)), ("jacket", dict(color="#54463a", opening=((1.14, .0), (1.33, .038), (1.45, .054)), seed=16, bump=.55, low=.10, offset=.012)),
    ("collar", dict(kind="shirt", color="#c6c7bf", gap=18)), ("tie", dict(color="#8c6a2c")), ("lapel", dict(color="#604f42", width=.066))]}
LOOKS["mercer_beard"] = {**LOOKS["mercer"], "stubble": .8, "sockets": .5, "tired": .5, "beard": dict(color="#4a3020", long=.0045, count=4200, moustache=.8, chin=.8, radius=.00022)}
LOOKS.update({
    "you_white": pilot("aeris", "#5f7683", "#eceeee", "#6fb7cc"), "you_blue": pilot("aeris", "#5f7683", "#2f6fae", "#e9ecee"), "you_red": pilot("aeris", "#5f7683", "#c23a2c", "#f1eee6"),
    "you_green": pilot("aeris", "#5f7683", "#3f7a4e", "#e9e6cf"), "you_yellow": pilot("aeris", "#5f7683", "#e9b52c", "#23282e"),
    "reed_mask": pilot("spectre", "#34393d", "#1e2226", None, "#0a0c10", "#ccd6da", 9),
})


def make(who):
    return Person(LOOKS[who]).build()
