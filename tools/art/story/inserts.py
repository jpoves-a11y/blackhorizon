"""Close looks at things that somebody talks about: a watch that stands still, a note on a seat, a bag, a freezer, and a film that says nothing."""

import numpy as np

import ink
import sets
from acting import Act, unit
from body import rotation
from films import ease, film, glow, swing
from people import grid, rgb
from scenes import blink, fish, mood, snapshot


# --- The watch -----------------------------------------------------------------------------------------------------------------------------

class Watch:
    """Her watch: nineteen past six, and the glass is cracked. `place` puts it on a wrist, `show` sets its hands."""

    def __init__(self, strap):
        """`strap`: the points of a ring round the middle of the wrist, as (across, along, up)."""
        r = .0195
        with sets.Group() as self.body:
            sets.put("strap", (strap.reshape(-1, 3), grid(strap, True)), "#7a4427", "cloth")
            sets.put("lugs", sets.join(*(sets.box((.004, .0045, .0045), (a * .0165, b * .0105, .0012)) for a in (-1, 1) for b in (-1, 1))), "#aab2b6", "metal", False)
            sets.put("case", sets.lathe([(.0165, -.0045), (r, -.002), (r, .0030), (.0182, .0050), (.0170, .0052), (.0166, .0040)]), "#c9ced2", "metal")
            sets.put("crown", sets.shift(sets.lathe([(.0018, 0), (.0026, .0008), (.0026, .0030), (.0018, .0036)], (0, 0, 0), None, 16), (0, r - .0002, .0004), rotation(x=-90)), "#aab2b6", "metal")
            sets.put("face", sets.disc(.0168, (0, 0, .0036)), "#efe7d2", "plain", False)
            marks = [sets.shift(sets.box((.0042 if k % 3 == 0 else .0026, .0016 if k % 3 == 0 else .0009, .0003), (.0138 if k % 3 == 0 else .0145, 0, .0039)), (0, 0, 0), rotation(z=30 * k)) for k in range(12)]
            marks += [sets.shift(sets.box((.0009, .00035, .0002), (.0157, 0, .0039)), (0, 0, 0), rotation(z=6 * k)) for k in range(60) if k % 5]
            sets.put("marks", sets.join(*marks), "#2a2d31", "plain", False)
            sets.put("name", sets.join(sets.box((.0006, .0062, .0002), (-.0062, 0, .0039)), sets.box((.0005, .0036, .0002), (-.0076, 0, .0039))), "#7d7a70", "plain", False)
            sets.put("pin", sets.lathe([(0, .0062), (.0012, .0060), (.0013, .0040)], (0, 0, 0), None, 16), "#8a2f22", "plain")
            # The glass has met a cockpit once: rays from one place, and a piece of a ring round it.
            hit, rays = np.array((.0062, .0066)), []
            for a, long in ((15, .0078), (62, .0060), (118, .0070), (165, .0115), (208, .0165), (252, .0120), (300, .0102), (338, .0068)):
                w = np.radians(a)
                way = np.array([(0, 0), (.45, .05), (.75, -.04), (1, .03)]) * long
                p = hit + np.stack((way[:, 0] * np.cos(w) - way[:, 1] * np.sin(w), way[:, 0] * np.sin(w) + way[:, 1] * np.cos(w)), axis=1)
                p = p[np.hypot(*p.T) < .0166]
                if len(p) > 1:
                    rays.append(sets.tube(np.c_[p, np.full(len(p), .0067)], np.linspace(.00022, .00009, len(p)), 5, len(p)))
            a = np.radians(np.linspace(150, 300, 14))
            rays.append(sets.tube(np.stack((hit[0] + .0044 * np.cos(a), hit[1] + .0044 * np.sin(a), np.full(14, .0067)), axis=1), .00013, 5, 14))
            sets.put("crack", sets.join(*rays), "#6f868f", "plain", False)
            shine = np.radians(np.linspace(100, 150, 20))
            band = np.array([[(q * np.cos(a), q * np.sin(a), .0066) for a in shine] for q in (.0136, .0152)])
            sets.put("shine", (band.reshape(-1, 3), grid(band)), "#ffffff", "window", False)
        self.hands = []
        for long, wide, back, high, color in ((.0088, .0021, .0022, .0044, "#1f2327"), (.0138, .0015, .0026, .0049, "#1f2327"), (.0146, .0006, .0042, .0055, "#c4351f")):
            with sets.Group() as g:
                sets.put("hand", sets.box((long + back, wide, .0004), ((long - back) / 2, 0, high)), color, "plain", False)
            self.hands.append(g)

    def place(self, at, m):
        self.at, self.m = np.asarray(at, float), m
        self.body.place(self.at, m)

    def show(self, minute, second):
        """Twelve lies across the arm, on the side that is away from her."""
        for g, turns in zip(self.hands, ((6 + minute / 60) / 12, minute / 60, second / 60)):
            g.place(self.at, self.m @ rotation(z=180 - 360 * turns))


def wrist(goes):
    """She looks at it. Every second the thin hand tries to get on, and every second it falls back. Once it does not."""
    def make(s):
        clothes = [("suit", dict(color="#4f5f6b" if goes else "#36424c", seed=3)), ("collar", dict(kind="stand", color="#55666f", gap=30, high=.30))]
        p = s.who("voss", hair=None, brows=False, wears=clothes)
        b = p.body
        sets.put("below", sets.box((6, 6, .02), (0, -1, -.01 if not goes else .62)), "#6f7572" if not goes else "#20262b", "plain", False)
        if goes:                                                                         # the bottom of a cockpit: a few dials and switches
            sets.put("panel", sets.box((.60, .52, .02), (.02, -.66, .84)), "#2b3338", "metal", False)
            dials = [(-.085, -.575, .034), (-.170, -.640, .034), (-.065, -.680, .026), (.190, -.520, .030), (.235, -.600, .030)]
            sets.put("rims", sets.join(*(sets.lathe([(r, 0), (r, .008), (r * .88, .008), (r * .88, .002)], (x, y, .851), None, 32) for x, y, r in dials)), "#5d676c", "metal")
            sets.put("dials", sets.join(*(sets.disc(r * .9, (x, y, .854)) for x, y, r in dials)), "#12171a", "plain", False)
            sets.put("needles", sets.join(*(sets.shift(sets.box((r * .8, .0022, .0004), (r * .3, 0, 0)), (x, y, .8555), rotation(z=40 + 67 * k)) for k, (x, y, r) in enumerate(dials)),
                                          *(sets.shift(sets.box((.004, .0012, .0004), (r * .74, 0, 0)), (x, y, .8555), rotation(z=30 * j)) for x, y, r in dials for j in range(10))), "#f0e2b4", "plain", False)
            sets.put("switches", sets.join(*(sets.bar((x, -.50 - .03 * k, .85), (x + .004, -.50 - .03 * k + .010, .873), .0036, 10) for x in (-.235, .135) for k in range(6))), "#c9ced2", "metal")
        else:
            sets.put("joint", sets.join(sets.box((.02, 6, .002), (-.42, -1, .001)), sets.box((6, .02, .002), (0, -.86, .001))), "#565c5a", "plain", False)
        eye = np.array((-.01, -.235, 1.62))
        hold = np.array((.030, -.445, 1.245))                                             # where her wrist is
        i, j = b.index["lowerarm02.L"], b.index["wrist.L"]
        out = unit(hold - eye)

        def arm(sway=0.0):
            Act(p).stand((0, 0), 0).hand("L", hold + np.array((0, 0, sway)), (-1.0, .04, .05), out, "rest", elbow=(.65, -.75, -.10)).do()
            d = unit(p.place[j] - p.place[i])
            back = -(p.turn[j] @ (b_palm))
            back = unit(back - d * (back @ d))
            return p.place[j] - d * .024, np.stack((unit(np.cross(d, back)), d, back), axis=1)

        from acting import Hand
        b_palm = Hand(p, "L").palm
        at0, m0 = arm()
        # The strap lies on the cuff, whatever shape that has here.
        worn = np.concatenate([(b.skin(l.rest, p.turn, p.place, l.bone, l.share) - at0) @ m0 for l in p.layers if l.name in ("cuff", "suit")])
        worn = worn[np.hypot(worn[:, 0], worn[:, 2]) < .075]
        a = np.linspace(0, 2 * np.pi, 56, endpoint=False)

        def hull(y, deep=.011, more=.0006):
            """A line round everything that is worn at this place of the arm."""
            q = worn[np.abs(worn[:, 1] - y) < deep]
            r = np.array([(q[:, 0] * np.cos(w) + q[:, 2] * np.sin(w)).max() for w in a]) + more
            ring = []
            for k in range(len(a)):                                                     # the corner between two neighbours
                n = (k + 1) % len(a)
                ring.append(np.linalg.solve(np.array([(np.cos(a[k]), np.sin(a[k])), (np.cos(a[n]), np.sin(a[n]))]), np.array((r[k], r[n]))))
            ring = np.array(ring)
            for _ in range(3):
                ring = (np.roll(ring, 1, 0) + 2 * ring + np.roll(ring, -1, 0)) / 4
            return ring

        # Seen from this near, sleeve and cuff are one: a piece of cloth without a gap, with a few folds.
        rows = []
        for n, y in enumerate(np.linspace(-.222, .0235, 58)):
            fold = .0011 * np.sin(y * 210 + 1.9 * np.sin(a)) * np.clip((-.02 - y) / .03, 0, 1)
            q = hull(y, .009, .0012 + .0030 * np.clip((-.03 - y) / .05, 0, 1))
            rows.append(np.stack((q[:, 0], np.full(len(a), y), q[:, 1]), axis=1) * np.stack((1 + fold / .03, np.ones(len(a)), 1 + fold / .03), axis=1))
        rows = np.array(rows)
        for _ in range(4):
            rows[1:-1] = (rows[:-2] + 2 * rows[1:-1] + rows[2:]) / 4
        edge = rows[-1] * (.90, 1, .90) - (0, .003, 0)
        rows = np.concatenate((rows, edge[None]))
        ring = hull(0) * 1.03
        top = ring[14, 1] + .0030
        with sets.Group() as sleeve:
            sets.put("sleeve", (rows.reshape(-1, 3), grid(rows, True)), "#4f5f6b" if goes else "#36424c", "cloth")
            sets.put("hem", sets.tube(rows[-6] * (1.012, 1, 1.012), .0007, 5, 60), "#2b353d", "plain")
        strap = np.stack([np.stack((ring[:, 0] * (1 + e), np.full(len(ring), y), ring[:, 1] * (1 + e)), axis=1) for y, e in ((-.0088, .0), (-.0086, .045), (-.0040, .062), (.0040, .062), (.0086, .045), (.0088, .0))])
        strap[..., 2] -= top
        w = Watch(strap)
        mid = at0 + m0 @ np.array((0, 0, top))
        s.camera(eye, mid, 66, roll=32, shift=(.055, -.055))
        if goes:
            s.light("key", mid + (-.55, -.62, .62), mid, 19)
            s.light("key", eye + (-.25, .0, .2), power=1.1, shadow=False)
            s.light("rim", mid + (.5, -.8, .25), mid, 9)
        else:
            s.light("key", mid + (-.55, -.50, .85), mid, 17)
            s.light("rim", mid + (.6, -.55, .25), mid, 7)
        s.light("fill", eye + (0, .05, .1), mid, 2.4, shadow=False)
        s.look = type(s.look)(line=1.8 * s.small, exposure=1.9 if goes else 1.7, key_color=(1.0, .80, .56) if goes else (1.0, .93, .80), accent=(1.0, .58, .34) if goes else (.66, .80, .95), accent_power=.55,
                              shadow=(.17, .13, .24) if goes else (.17, .19, .25))

        def at(t):
            at1, m = arm(swing(t, 5, (.0012, 1, 0)) if not goes else .0012 * np.sin(t * 1.3))
            w.place(at1 + m @ np.array((0, 0, top)), m)
            sleeve.place(at1, m)
            part = t % 1
            tries = .85 * np.exp(-((part - .07) / .05) ** 2) - .22 * np.exp(-((part - .20) / .05) ** 2)          # it gets on, and falls back
            second, minute = 56 + tries, 19
            if goes and t >= 2.95:
                n = int(t - 2.95 + 1e-6)
                part = (t - 2.95) - n
                second = 57 + n - np.exp(-part * 30) + .18 * np.exp(-((part - .12) / .05) ** 2)
                minute = 19 + (1 - np.exp(-max(t - 5.95, 0) * 14) * np.cos(max(t - 5.95, 0) * 30)) * (t >= 5.95)
            w.show(minute, second)
            s.dark = .30 if not goes else .36
            if goes:
                off = ease(t, 8.7, 9.6)
                s.after = [lambda img: img * (1 - off)]
        return at
    return make


film(5, name="watch")(wrist(False))
film(10.5, loop=10, name="twenty")(wrist(True))


# --- The note ------------------------------------------------------------------------------------------------------------------------------

def scribble(long, at, high=.0036, seed=1, thick=.00038, z=.0004, loops=None):
    """Something written by hand that nobody can read: up, down, and a few loops. Gives a shape, lying flat; it begins at `at` and runs to +x."""
    rng = np.random.default_rng(seed)
    n = loops or max(int(long / (high * .72)), 2)
    u = np.linspace(0, 1, n * 12)
    w = np.interp(u, np.linspace(0, 1, n + 1), rng.uniform(.45, 1.15, n + 1))
    a = 2 * np.pi * u * n
    x = u * long + high * .30 * np.sin(a) * w
    y = high * (.5 - .5 * np.cos(a)) * w + high * .06 * np.sin(u * 9 + seed)
    return sets.tube(np.stack((x + at[0], y + at[1], np.full(len(x), z)), axis=1), thick, 5, len(x))


@film(12, loop=8)
def note(s):
    """On the seat lies a matchbox, and under it a sheet of paper. Then we see its other side."""
    c = np.array((0, 0, .0))
    # The seat: a cushion, its back, the straps laid open, and what is beside it.
    sets.put("cushion", sets.soft((.44, .46, .10), c + (0, .02, -.050), power=.30), "#5b6144", "cloth")
    sets.put("seams", sets.join(*(sets.tube([c + (x, -.19, .0012), c + (x, .05, .0016), c + (x, .20, .0012)], .0016, 6, 14) for x in (-.105, .105))), "#454a33", "plain")
    sets.put("back", sets.shift(sets.soft((.44, .10, .70), (0, .05, .34), power=.28), c + (0, .215, 0), rotation(x=-14)), "#545a3f", "cloth")
    sets.put("sides", sets.join(sets.box((.05, .62, .16), c + (-.265, .02, -.04)), sets.box((.05, .62, .16), c + (.265, .02, -.04))), "#3a4247", "metal", False)
    sets.put("floor", sets.box((1.6, 1.6, .02), c + (0, 0, -.30)), "#22282c", "plain", False)
    for k, (way, turn) in enumerate((([(-.235, .10, .040), (-.17, .075, .012), (-.13, .01, .006), (-.155, -.07, .006)], 20), ([(.235, .12, .040), (.19, .10, .014), (.165, .03, .006), (.15, -.045, .006)], -14))):
        path = np.array(way) + c
        u = np.linspace(0, 1, 40)
        line = np.stack([np.interp(u, np.linspace(0, 1, len(path)), path[:, i]) for i in range(3)], axis=1)
        for _ in range(40):
            line[1:-1] = (line[:-2] + 2 * line[1:-1] + line[2:]) / 4
        d = np.gradient(line, axis=0)
        side = np.cross(d, (0, 0, 1.0))
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        q = np.stack((line - side * .020, line + side * .020 + (0, 0, .0006)))
        sets.put(f"strap {k}", (q.reshape(-1, 3), grid(q)), "#c9b98c", "plain")
        sets.put(f"buckle {k}", sets.shift(sets.soft((.050, .040, .010), power=.35), line[-1] + (0, 0, .004), rotation(z=turn)), "#aab2b6", "metal")
    m = sets.Matchbox(match=False)
    turn = rotation(z=-8)
    wide, high = .112, .150
    # A sheet of paper whose near corner moves in the wind.
    u, v = np.meshgrid(np.linspace(-.5, .5, 26), np.linspace(-.5, .5, 34))
    flat = np.stack((u * wide, v * high, np.full_like(u, .0016)), axis=-1).reshape(-1, 3)
    page = sets.put("page", (flat @ turn.T + c, grid(flat.reshape(34, 26, 3))), "#f2eddb", "plain")
    free = np.clip((-flat[:, 0] * .8 - flat[:, 1] - .070) / .045, 0, 1)                    # how far from what holds it, at the lower left
    with sets.Group() as front:
        rows, ticks = [], []
        for k, long in enumerate((.021, .017, .046)):                                      # two short words and a long one
            y = .012 - k * .024
            ticks.append(sets.tube([(-.038, y, .0024), (-.030, y + .0002, .0024), (-.0302, y + .0082, .0024), (-.0382, y + .0080, .0024), (-.038, y, .0024)], .0005, 5, 30))
            rows.append(scribble(long, (-.022, y + .0005), .0078, seed=4 + k, thick=.00075, z=.0024))
        sets.put("words", sets.join(*rows, *ticks), "#26324a", "plain", False)
    with sets.Group() as other:
        rows = [scribble(long, (-.044, .050 - k * .0185), .0066, seed=20 + k, thick=.00055, z=.0024) for k, long in enumerate((.034, .080, .066, .074))]
        rows.append(sets.tube(np.stack((.024 + .0105 * np.array((0, 0, 0, .8, 1.15, 1.15, .8, 0)), -.040 + .0165 * np.array((0, .5, 1, .93, .68, .32, .07, 0)), np.full(8, .0024)), axis=1), .00085, 6, 50))     # his letter
        rows.append(sets.ball((.0420, -.0392, .0024), (.0013, .0013, .0005), 6, 10))
        sets.put("pencil", sets.join(*rows), "#70747a", "plain", False)
    for g in (front, other):
        g.place(c, turn)
    s.camera(c + (-.05, -.335, .385), c + (.0, .012, -.030), 37)
    s.light("key", c + (-.75, .10, .85), c, 15)
    s.light("rim", c + (.7, .2, .25), c, 6)
    s.light("fill", c + (0, -.5, .6), c, 3, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.65, key_color=(1.0, .95, .84), accent=(.66, .82, .95), accent_power=.5)

    def at(t):
        back_ = t >= 6.6
        front.hide(back_)
        other.hide(not back_)
        m.place(c + turn @ np.array((.026, .050, .0092) if not back_ else (.060, .060, .0092)), turn @ rotation(z=78 if not back_ else 24), 0)
        wind = .5 + .5 * np.sin(2 * np.pi * t / 4 * 2) * np.sin(2 * np.pi * t / 4 + .4)
        lift = free ** 1.6 * (.006 + .012 * wind)
        q = flat + np.stack((lift * .25, lift * .25, lift), axis=1)
        ink.move(page, q @ turn.T + c)
    return at


# --- The bag -------------------------------------------------------------------------------------------------------------------------------

def reel(at, turn, r=.062, color="#a9b3b7"):
    """A reel of tape: two discs with three holes, and the tape between them."""
    side = lambda z: sets.lathe([(.010, z), (r, z), (r, z + .0016), (.010, z + .0016)], (0, 0, 0), None, 40)
    holes = [sets.disc(r * .22, (r * .55 * np.cos(a), r * .55 * np.sin(a), z)) for a in np.radians((90, 210, 330)) for z in (.0100, -.0004)]
    put = lambda k, shape, color_, kind="metal", **h: sets.put("reel " + k, sets.shift(shape, at, turn), color_, kind, **h)
    put("sides", sets.join(side(0), side(.008)), color)
    put("tape", sets.lathe([(.0, .0018), (r * .86, .0018), (r * .86, .0078), (.0, .0078)], (0, 0, 0), None, 40), "#3a2a22", "plain")
    put("holes", sets.join(*holes), "#3a2a22", "plain", smooth=False)


def papers(at, turn, wide=.20, high=.27, color="#eee9d8", lines=12, seed=1, name="sheet"):
    """A sheet that stands upright (x across, z up) with lines on it."""
    rng = np.random.default_rng(seed)
    sets.put(name, sets.shift(sets.box((wide, .0012, high)), at, turn), color, "plain", False)
    rows = [sets.box((wide * .72 * rng.uniform(.55, 1), .0006, .0042), (-wide * .04, -.0010, high * .42 - k * .0185)) for k in range(lines)]
    sets.put(name + " lines", sets.shift(sets.join(*rows), at, turn), "#6d747a", "plain", False)


@film(10, loop=6)
def bag(s):
    """A bag is put on the crate. Everything is in it, and a spoon that does not belong to him."""
    dark = lambda points: np.clip((1.02 - points[:, 2]) / .004, 0, 1)                       # a shirt, and trousers below it
    p = s.who("cross", wears=[("suit", dict(color="#d9dcd8", seed=19, wrinkle=.0015, bump=.15, paint=[(dark, "#2b3037")])), ("collar", dict(kind="shirt", color="#e9ecec", gap=20)), ("tie", dict(color="#3b5866")),
                              ("glasses", dict(color="#1b1f24", lens=0))])
    c = np.array((0, 0, .95))                                                                # two crates, one on the other
    aside = np.array((-.13, .05, 0))                                                         # where the bag stands
    q, colors = sets.boards(.98, .62, 5, .024, "#9a7448", c + (0, 0, -.012))
    sets.put("lid", q, colors, "wood", False)
    sets.put("crate", sets.join(*(sets.box((.94, .02, .085), c + (0, -.29, -.075 - .10 * k)) for k in range(9)), sets.box((.05, .03, .92), c + (-.44, -.305, -.48)), sets.box((.05, .03, .92), c + (.44, -.305, -.48))), "#86633c", "wood", False)
    sets.put("ground", sets.box((60, 60, .02), (0, 20, -.01)), "#5f676c", "plain", False)
    sets.put("hall", sets.join(sets.box((16, 4, 4.6), (-9, 26, 2.3)), sets.box((9, 4, 3.4), (9, 27, 1.7))), "#39434c", "plain", False)
    image = np.repeat(np.linspace(0, 1, 40)[:, None, None] ** .8 * (rgb("#c9805c") - rgb("#2a3157")) + rgb("#2a3157"), 8, axis=1)
    sky, sky_colors = sets.picture(image, 90, 16, (0, 34, 7.2))
    sets.put("sky", sky, sky_colors, "window")
    with sets.Group() as g:
        leather, dark = "#7a4a2b", "#3b2417"
        front, back = -.082, .082
        sets.put("body", sets.soft((.40, .165, .255), (0, 0, .128), power=.22), leather, "shiny")
        sets.put("mouth", sets.soft((.355, .118, .020), (0, 0, .2525), power=.35), "#1a1210", "plain")
        sets.put("rim", sets.join(sets.box((.37, .012, .020), (0, front + .010, .250)), sets.box((.37, .012, .020), (0, back - .010, .250))), "#8f5a35", "plain", False)
        sets.put("pocket", sets.soft((.25, .030, .125), (-.035, front - .012, .088), power=.25), "#8a5532", "shiny")
        sets.put("seam", sets.tube([(-.15, front - .029, .140), (.08, front - .029, .140)], .0016, 6, 20), dark, "plain")
        sets.put("straps", sets.join(sets.box((.022, .010, .200), (-.135, front - .0035, .150)), sets.box((.022, .010, .200), (.135, front - .0035, .150))), dark, "plain", False)
        sets.put("buckles", sets.join(sets.box((.030, .006, .024), (-.135, front - .012, .185)), sets.box((.030, .006, .024), (.135, front - .012, .185))), "#c9a24a", "metal", False)
        handle = np.stack((np.linspace(-.085, .085, 30), np.full(30, front + .004), .258 + .105 * np.sin(np.linspace(0, np.pi, 30)) ** .55), axis=1)
        sets.put("handle", sets.tube(handle, .0085, 12, 40), dark, "plain")
        papers((-.085, .030, .300), rotation(z=4, y=-5), seed=3, name="sheet a")
        papers((-.020, .046, .285), rotation(z=-3, y=4), color="#dfe5e2", seed=5, name="sheet b")
        shape, photo = sets.picture(snapshot(0), .15, .11, (.095, .012, .315), rotation(z=-5) @ rotation(y=9))
        sets.put("photo", shape, photo, "plain")
        reel((.045, -.012, .285), rotation(z=9) @ rotation(x=84), r=.066)
        spoon_at = np.array((-.060, front - .027, .212))                                       # it stands in the pocket, its bowl up
        sets.spoon(spoon_at, 0, rotation(y=-9) @ np.array([(-1.0, 0, 0), (0, 0, -1.0), (0, -1.0, 0)]), name="spoon")
    s.light("key", c + (-.95, -1.05, .85), c + (0, 0, .15), 76)
    s.light("rim", c + (1.0, .9, .8), c + (0, 0, .2), 46)
    s.light("rim", c + (-1.2, 1.0, .9), c + (0, 0, .2), 30)
    s.light("key", c + (1.25, -1.5, 1.05), c + (.10, .45, .40), 46, shadow=False)            # and he is not to stand in its shadow
    s.light("fill", c + (0, -1.4, .6), c, 16, shadow=False)
    s.light("fill", (0, 2, 12), (0, 22, 0), 5200, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.35, key_color=(1.0, .86, .62), accent=(1.0, .62, .42), accent_power=.55, shadow=(.13, .13, .21), fill=(.42, .48, .72), fill_power=.5)
    s.dark = .34

    def at(t):
        down = ease(t, .25, 1.05)
        high = .30 * (1 - down) + .006 * np.exp(-max(t - 1.05, 0) * 9) * abs(np.sin(max(t - 1.05, 0) * 16)) * (t > 1.05)
        where = c + aside + np.array((.06 * (1 - down), 0, high))
        g.place(where, rotation(y=4 * (1 - down)))
        go = ease(t, 1.5, 2.5)
        loose = ease(t, 1.2, 1.55)
        top = where + np.array((0, -.078, .363)) + np.array((.04, .16, .10)) * go
        near = t >= 2.7                                                                  # before one wonders what his hand is still doing there
        if near:
            s.camera(c + (.05, -.96, .34), c + (-.03, .03, .176), 41)
            Act(p).stand((9, 9), 0).do()
        else:
            s.camera(c + (.12, -2.20, .42), c + (.07, .1, .285), 36)
            q = Act(p, mood("cross", "sad" if t < 2.4 else "warm", blink=blink(t, 1.4, 2.9))).stand((.06, .47), 0).lean(13 - 9 * go)
            q.grip("R", top, (-1.0, .0, .0), (.05, -.80, -.60), .0095, elbow=(-.7, .5, -.5), open=.55 * loose)
            q.look((1 - go) * (where + (0, 0, .25)) + go * np.array((.55, -2.2, 1.60)), eyes=.35).do()
        here = s.spot([where + spoon_at + (0, -.006, .004)])[0]
        shine = max(0, np.sin(np.pi * np.clip((t - 6.3) / .9, 0, 1))) + max(0, np.sin(np.pi * np.clip((t - 8.6) / .7, 0, 1))) * .7
        s.after = [sparkle(here, 46 * s.small * shine, t)] if shine > .02 else []
    return at


def sparkle(at, r, turn=0.0, color=(1.0, .98, .90)):
    """A star of light on something that has been polished."""
    def lay(img):
        h, w = img.shape[:2]
        y, x = np.mgrid[:h, :w].astype(np.float32)
        a = np.radians(12)
        dx, dy = x - at[0], y - at[1]
        u, v = np.abs(dx * np.cos(a) + dy * np.sin(a)) / r, np.abs(-dx * np.sin(a) + dy * np.cos(a)) / r
        m = np.clip((1 - (np.sqrt(u) + np.sqrt(v))) * 6, 0, 1) + .35 * np.exp(-((u * u + v * v) * 9))
        return img + (1 - np.clip(img, 0, 1)) * np.clip(m, 0, 1)[..., None] * np.array(color)
    return lay


# --- The freezer ---------------------------------------------------------------------------------------------------------------------------

def package(at, turn, long, wide, high, color, label=None, name="package", seed=0):
    """Something frozen in a bag."""
    q, f = sets.ball((0, 0, 0), (long / 2, wide / 2, high / 2), 18, 36, (.5, .45))
    q = q + np.random.default_rng(seed).normal(0, .0012, q.shape)
    sets.put(name, sets.shift((q, f), at, turn), color, "plain")
    if label:
        sets.put(name + " label", sets.shift(sets.box((long * .46, wide * .42, .002), (0, 0, high / 2)), at, turn), label, "plain", False)


@film(9, loop=6)
def freezer(s):
    """Somebody lifts a fish out of the way. Under it lies a second set of everything."""
    p = s.who("slate", hair=None, brows=False)
    c = np.array((0, 0, .46))                                                              # the bottom of what one sees
    wide, deep, up = .92, .52, .34
    wall = "#dfeaf0"
    sets.put("inside", sets.join(sets.box((wide, deep, .02), c + (0, 0, -.01)), sets.box((.03, deep, up), c + (-wide / 2, 0, up / 2)), sets.box((.03, deep, up), c + (wide / 2, 0, up / 2)),
                                 sets.box((wide, .03, up), c + (0, deep / 2, up / 2)), sets.box((wide, .03, up), c + (0, -deep / 2, up / 2))), wall, "wall", False)
    rim = [sets.box((wide + .16, .08, .05), c + (0, sign * (deep / 2 + .05), up + .01)) for sign in (-1, 1)] + [sets.box((.08, deep + .18, .05), c + (sign * (wide / 2 + .05), 0, up + .01)) for sign in (-1, 1)]
    sets.put("rim", sets.join(*rim), "#f2f0e6", "shiny", False)
    sets.put("seal", sets.join(*(sets.tube([c + (sx * (wide / 2 + .045), -deep / 2 - .045, up + .036), c + (sx * (wide / 2 + .045), deep / 2 + .045, up + .036)], .006, 8, 6) for sx in (-1, 1)),
                               *(sets.tube([c + (-wide / 2 - .045, sy * (deep / 2 + .045), up + .036), c + (wide / 2 + .045, sy * (deep / 2 + .045), up + .036)], .006, 8, 6) for sy in (-1, 1))), "#8e979b", "plain")
    rng = np.random.default_rng(5)
    frost = [sets.ball(c + (rng.uniform(-wide / 2, wide / 2), sign * (deep / 2 - .017), rng.uniform(.10, up - .03)), np.array((.05, .012, .020)) * rng.uniform(.5, 1.3), 8, 12) for sign in (1,) for _ in range(34)]
    sets.put("frost", sets.join(*frost), "#ffffff", "plain")
    # What everybody has in there, round the edge.
    for k, (x, y, r, long, w, color, label) in enumerate(((-.33, .13, 12, .22, .15, "#5f9a56", "#f2efe2"), (-.35, -.11, -8, .20, .16, "#c9573a", "#f5d77a"), (.35, .14, -14, .21, .15, "#4f7fb5", "#f2efe2"), (.36, -.10, 6, .19, .15, "#d9a441", "#8f3a2c"))):
        package(c + (x, y, .055), rotation(z=r), long, w, .09, color, label, f"bag {k}", k)
    # And what only one of them has.
    lie = rotation(x=90)                                                                     # sheets that stand are laid on their backs
    papers(c + (-.105, .055, .022), rotation(z=9) @ rotation(x=-90), .19, .25, seed=8, name="list")
    shape, photo = sets.picture(snapshot(1), .165, .120, (0, 0, 0), rotation(x=-90))
    sets.put("photo a", sets.shift(shape, c + (.055, .115, .030), rotation(z=-11)), photo, "plain")
    shape, photo = sets.picture(snapshot(2), .165, .120, (0, 0, 0), rotation(x=-90))
    sets.put("photo b", sets.shift(shape, c + (.150, .030, .034), rotation(z=7)), photo, "plain")
    reel(c + (-.030, -.105, .032), rotation(z=20), r=.070)
    reel(c + (.105, -.110, .028), rotation(z=-30), r=.064, color="#c9a24a")
    with sets.Group() as g:
        fish((0, 0, 0), None, long=.66)
    s.camera(c + (.0, -.44, 1.02), c + (.0, -.012, .09), 41)
    s.light("key", c + (-.30, .30, .95), c, 17)
    s.light("key", c + (.0, -.2, .9), power=5, shadow=False)
    s.light("rim", c + (.7, .4, .8), c, 10)
    s.light("fill", c + (0, -.6, 1.0), c, 7, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.45, key_color=(.92, .98, 1.0), accent=(.60, .84, 1.0), accent_power=.5, shadow=(.20, .26, .36), shine=.3)

    def at(t):
        go = ease(t, 1.1, 3.2)
        lift = np.sin(np.pi * np.clip((t - 1.0) / 2.5, 0, 1)) * .030
        turn = rotation(z=-8 + 15 * go) @ rotation(y=5 * np.sin(np.pi * np.clip((t - 1.0) / 2.5, 0, 1)))
        where = c + np.array((-.02 - .05 * go, -.02 + .215 * go, .085 + lift + .055 * go))
        g.place(where, turn)
        root = where + turn @ np.array((.455 * .66, 0, .040))                                 # the thin place before its tail
        reach = ease(t, .15, .95)
        away = ease(t, 3.7, 4.7)
        hand = root + np.array((.16, -.16, .14)) * (1 - reach) + np.array((.30, -.14, .22)) * away
        loose = max(1 - reach, ease(t, 3.4, 3.8))
        side = turn @ np.array((1.0, 0, 0))
        a = Act(p).stand((.64, -.40), -122, floor=-.10).lean(30)
        a.grip("R", hand, tuple(-side), (-.35, .62, -.55), .016, elbow=(.7, .5, .3), open=.6 * loose).do()
        cold = s.spot([c + (-.30, -.10, .10), c + (.30, .10, .10)])
        s.after = [mist(t, 3, cold[0][:2], 210 * s.small, .22), mist(t, 3, cold[1][:2], 190 * s.small, .18, 4)]
    return at


def mist(t, period, at, size, much, seed=2, color=(.93, .97, 1.0)):
    """Cold air that creeps over the edge: wide soft clouds that come and go."""
    rng = np.random.default_rng(seed)
    clouds = rng.uniform(0, 1, (6, 4))

    def lay(img):
        h, w = img.shape[:2]
        y, x = np.mgrid[:h, :w].astype(np.float32)
        total = np.zeros((h, w), np.float32)
        for a, b, when, big in clouds:
            u = (t / period + when) % 1
            q = at[0] + (a - .5) * size * 1.6 + u * size * .35, at[1] + (b - .5) * size * .9 - u * size * .20
            r = size * (.28 + .30 * big)
            total += np.exp(-(((x - q[0]) / r) ** 2 + ((y - q[1]) / (r * .62)) ** 2)) * np.sin(np.pi * u)
        a = np.clip(total * .55 + ink.step(total + ink.screen((h, w), 6.0) * .3, .55, .2) * .25, 0, 1) * much
        return img * (1 - a[..., None]) + np.array(color) * a[..., None]
    return lay


# --- The film in the camera ----------------------------------------------------------------------------------------------------------------

@film(7)
def footage(s):
    """What the camera in the nose has seen: sky, sea, and one thin trail that leaves. Then the strip begins again."""
    from PIL import Image, ImageDraw, ImageFilter
    from outside import field
    from scenes import digits
    w, h = s.size
    x, y = field(s)
    k = w / 1280 * 2
    rng = np.random.default_rng(3)
    clouds = [(rng.uniform(-100, 1400), rng.uniform(60, 290), rng.uniform(60, 200), rng.uniform(8, 22)) for _ in range(16)]
    dust = [(rng.uniform(0, 1), rng.uniform(0, 1), rng.uniform(1, 4.5), rng.integers(0, 84)) for _ in range(90)]
    scratches = [(rng.uniform(.06, .94), rng.uniform(.4, 1.5), rng.integers(0, 84), rng.integers(6, 30)) for _ in range(9)]
    noise = np.repeat(np.repeat(rng.normal(0, 1, (12, h // 2 + 1, w // 2 + 1)), 2, 1), 2, 2)[:, :h, :w].astype(np.float32)          # coarse grain: fine grain is all that a video of this size would be busy with

    def at(t):
        n = int(round(t * 12)) % 84
        # The picture shakes a little in its window, and jumps where the strip has been glued.
        jump = np.array((np.sin(n * 2.1) * 1.6 + np.sin(n * .7) * 1.2, np.sin(n * 1.7 + 1) * 2.0 + np.sin(n * .9) * 1.4))
        if n < 2:
            jump += (0, 130 - 65 * n)
        roll = np.radians(1.6 * np.sin(2 * np.pi * t / 7) + 1.1 * np.sin(2 * np.pi * t / 7 * 2 + 1))
        level = 366 + 9 * np.sin(2 * np.pi * t / 7 + .5) + (x - 640) * np.tan(roll) + jump[1]
        g = np.clip(y / 380, 0, 1)
        v = np.where(y < level, .50 + .30 * g, .40 - .16 * np.clip((y - level) / 210, 0, 1))
        glitter = np.sin(x * .21 + np.sin(y * .5 + n)) * np.sin(y * .9 + x * .03 + n * 1.3)
        v = v + np.where((y > level + 4) & (glitter > .93), .16, 0)
        for cx, cy, long, thick in clouds:
            u = ((x - cx - jump[0] + t * 3) / long) ** 2 + ((y - cy - (level - 366) * .8) / thick) ** 2
            v = v + .13 * np.clip(1.3 - u, 0, 1) * (y < level)
        img = Image.fromarray((np.clip(v, 0, 1) * 255).astype(np.uint8)).resize((w * 2, h * 2), Image.BILINEAR)
        d = ImageDraw.Draw(img)
        # One trail: from under the nose away into the haze. What made it becomes a dot.
        u = np.clip((t - 1.0) / 3.4, 0, 1)
        path = lambda q: np.array((700 + 96 * (1 - (1 - q) ** 2.0) - 10 * q ** 3, 590 - 300 * (1 - (1 - q) ** 2.6) + 10 * np.sin(q * 5)))
        if u > 0:
            smoke = Image.new("L", img.size, 0)
            e = ImageDraw.Draw(smoke)
            for j, q in enumerate(np.linspace(0, u, 260)):
                old = (u - q) + max(t - 4.4, 0) * .22
                near = (1 - q) ** 1.7
                c = (path(q) + jump + (-(20 * old) ** 1.2 * .8 + near * 5 * np.sin(j * 1.9), near * 4 * np.sin(j * 2.7) + 5 * np.sin(q * 13) * old)) * k
                r = ((8.5 * near + 1.1) * (.55 + .95 * min(old * 2.2, 1)) * (.8 + .2 * np.sin(j * 1.3))) * k
                e.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=int(215 * (1 - .55 * min(old, 1))))
            img.paste(246, (0, 0), smoke.filter(ImageFilter.GaussianBlur(1.6 * k)))
            d = ImageDraw.Draw(img)
            c, r = (path(u) + jump) * k, (6 * (1 - u) ** 1.4 + 1.2) * k
            if t < 4.6:
                d.ellipse((c[0] - r * 2.0, c[1] - r * 2.0, c[0] + r * 2.0, c[1] + r * 2.0), fill=255)
                d.ellipse((c[0] - r * .8, c[1] - r * 1.4, c[0] + r * .8, c[1] + r * .2), fill=36)
        # Marks in the corners of the window, and the clock of the camera.
        for a, b in ((270, 96), (1010, 96), (270, 452), (1010, 452)):
            sx, sy = np.sign(640 - a), np.sign(274 - b)
            d.line([(a * k, (b + sy * 30) * k), (a * k, b * k), ((a + sx * 30) * k, b * k)], fill=238, width=int(3 * k))
        digits(d, (300 * k, 410 * k), f"19:04:{int(11 + t):02d}", 24 * k, 238)
        img = img.filter(ImageFilter.GaussianBlur(1.1 * k))
        d = ImageDraw.Draw(img)
        for a, b, r, when in dust:
            if abs(n - when) < 1:
                d.ellipse(((a * w * 2) - r * k, (b * h * 2) - r * k * .7, (a * w * 2) + r * k, (b * h * 2) + r * k * .7), fill=30 if r < 3 else 245)
        for a, r, when, long in scratches:
            if 0 <= (n - when) % 84 < long:
                q = (a * w + 3 * np.sin(n * .4 + a * 9)) * 2
                d.line([(q, 0), (q + 6, h * 2)], fill=235, width=max(int(r * k), 1))
        v = np.asarray(img, np.float32).reshape(h, 2, w, 2).mean(axis=(1, 3)) / 255
        v = (v - .5) * 1.22 + .5 + noise[n // 2 % 12] * .020
        v = v + (.45 if n == 0 else .18 if n == 1 else .0) + .018 * np.sin(n * 2.9)
        # The window of the projector: round corners, darker towards the edge, and the wall round it.
        qx, qy = np.abs(x - 640) - 470, np.abs(y - 274) - 232
        edge = np.hypot(np.clip(qx, -40, None) + 40, np.clip(qy, -40, None) + 40) - 40
        inside = np.clip(.5 - edge * .8, 0, 1)
        fall = 1 - .38 * np.clip(np.hypot((x - 640) / 620, (y - 274) / 330), 0, 1.3) ** 2.2
        light = np.exp(-np.clip(edge, 0, None) / 46) * .10 * (1 - inside)
        tint = np.array((1.02, .96, .82))
        a = (np.clip(v, 0, 1) * fall * inside)[..., None] * tint + (light[..., None] + .030 * (1 - inside[..., None])) * np.array((1.0, .92, .78))
        return np.clip(a * (.95 + .10 * (ink.screen((h, w), 5.0)[..., None] > -.1)), 0, 1)
    return at
