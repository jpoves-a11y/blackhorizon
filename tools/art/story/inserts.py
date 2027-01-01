"""Close looks at things that somebody talks about: a note on a seat, a bag, a freezer, a film that says something, and a plate in the dust of a window."""

import numpy as np

import ink
import sets
from acting import Act
from body import rotation
from films import ease, film
from people import grid, rgb
from scenes import blink, fish, mood, snapshot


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
    p = s.who("cross", wears=[("suit", dict(color="#aebac2", seed=19, wrinkle=.0022, bump=.25, paint=[(dark, "#2b3037")])), ("collar", dict(kind="shirt", color="#bcc7ce", gap=20)), ("tie", dict(color="#3b5866")),
                              ("glasses", dict(color="#1b1f24", lens=0))])
    c = np.array((0, 0, .95))                                                                # two crates, one on the other
    aside = np.array((-.13, .05, 0))                                                         # where the bag stands
    q, colors = sets.boards(.98, .62, 5, .024, "#9a7448", c + (0, 0, -.012))
    sets.put("lid", q, colors, "wood", False)
    sets.put("crate", sets.join(*(sets.box((.94, .02, .085), c + (0, -.29, -.075 - .10 * k)) for k in range(9)), sets.box((.05, .03, .92), c + (-.44, -.305, -.48)), sets.box((.05, .03, .92), c + (.44, -.305, -.48))), "#86633c", "wood", False)
    sets.put("ground", sets.box((60, 60, .02), (0, 20, -.01)), "#5f676c", "plain", False)
    sets.put("hall", sets.join(sets.box((16, 4, 4.6), (-9, 26, 2.3)), sets.box((9, 4, 3.4), (9, 27, 1.7))), "#39434c", "plain", False)
    image = np.repeat(np.linspace(0, 1, 40)[:, None, None] ** .8 * (rgb("#33416a") - rgb("#0a1124")) + rgb("#0a1124"), 8, axis=1)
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
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.35, key_color=(1.0, .86, .62), accent=(.46, .62, .94), accent_power=.55, shadow=(.11, .13, .22), fill=(.36, .45, .72), fill_power=.5)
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
    p = s.who("iris", hair=None, brows=False)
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

def footage(fired):
    """What the camera in the nose has seen: sky and sea, and one thin trail that leaves if somebody `fired`. Then the strip begins again."""
    return lambda s: strip(s, fired)


def strip(s, fired):
    from PIL import Image, ImageDraw, ImageFilter
    from outside import field
    from radar import digits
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
        if u > 0 and fired:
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
        digits(d, (300 * k, 410 * k), f"17:52:{int(41 + t):02d}", 24 * k, 238)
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


film(7, name="footage")(footage(True))
film(7, name="emptysky")(footage(False))


# --- The window ----------------------------------------------------------------------------------------------------------------------------

@film(5.5, loop=2.5)
def dish(s):
    """The last enlargement of the photograph: in the dust of a window somebody has drawn a ring and two lines with a finger."""
    from PIL import Image, ImageDraw, ImageFilter
    from scipy.ndimage import gaussian_filter
    from apron import photograph
    wide, high, n = .56, .50, 1500                                   # the window in metres, and points of the picture for one metre
    w, h = int(wide * n), int(high * n)
    rng = np.random.default_rng(4)
    wiped = Image.new("L", (w * 2, h * 2), 0)
    d = ImageDraw.Draw(wiped)
    cx, cy, r, thick = w * 1.0, h * .84, .088 * n * 2, int(.0150 * n * 2)

    def stroke(points, much=255):
        for (a, b), (c, e) in zip(points, points[1:]):
            d.line((a, b, c, e), fill=much, width=thick)
        for a, b in points:
            d.ellipse((a - thick / 2, b - thick / 2, a + thick / 2, b + thick / 2), fill=much)

    a = np.linspace(-1.9, 2 * np.pi - 1.66, 90)                       # not quite where it began: a finger on the other side of a window
    stroke([(cx + np.cos(q) * r * (1 + .035 * np.sin(q * 2 + .6) + .010 * k / 90), cy + np.sin(q) * r * (1 + .03 * np.cos(q * 3))) for k, q in enumerate(a)])
    for side, lean in ((-1, .018), (1, -.012)):
        x = cx + side * r * 1.62
        stroke([(x + lean * n * 2 * v + 5 * np.sin(v * 7 + side), cy + (v - .5) * r * 2.25) for v in np.linspace(0, 1, 40)])
    clear = np.asarray(wiped.filter(ImageFilter.GaussianBlur(3)).resize((w, h), Image.LANCZOS), np.float32) / 255
    heap = np.clip(gaussian_filter(clear, 5.5) * 1.5 - clear * 2.2, 0, 1)            # what the finger has pushed aside
    y, x = np.mgrid[:h, :w].astype(np.float32)
    dust = .80 + .15 * gaussian_filter(rng.normal(0, 1, (h, w)), 26) * 26 + .10 * (y / h) + gaussian_filter(rng.normal(0, 1, (h, w)), 1.6) * .22
    for _ in range(16):                                              # rain has run down here once
        q, top, long = rng.uniform(0, w), rng.uniform(-.1, .5) * h, rng.uniform(.2, .6) * h
        dust -= .15 * np.exp(-((x - q - 4 * np.sin(y / 37 + q)) / rng.uniform(3, 7)) ** 2) * (y > top) * (y < top + long)
    dust = np.clip(dust, 0, 1) * (1 - clear * .94) + heap * .38
    inside = np.array((.085, .105, .135)) * (1.35 - .6 * (y / h))[..., None]
    seat = np.clip((y / h - .80 + .10 * np.cos((x / w - .5) * 5)) * 12, 0, 1)[..., None]               # the back of a seat, in the dark
    inside = inside * (1 - seat * .45)
    image = inside * (1 - dust[..., None] * .80) + np.array((.98, .91, .76)) * dust[..., None] * .80
    shape, colors = sets.picture(np.clip(image, 0, 1) ** (1 / 1.35), wide, high, (0, .012, 1.2))
    sets.put("glass", shape, colors, "plain")

    def border(a, b, corner, many=14):
        """A rectangle with round corners, as points all round."""
        out = []
        for k, (sx, sz) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            for q in np.linspace(0, np.pi / 2, many):
                q = q + k * np.pi / 2
                out.append((sx * (a / 2 - corner) + np.cos(q) * corner, sz * (b / 2 - corner) + np.sin(q) * corner))
        return np.array(out)

    def band(rings):
        """A surface from ring to ring: each is (wide, high, corner, y)."""
        rows = [np.column_stack((b[:, 0], np.full(len(b), q), b[:, 1] + 1.2)) for a_, h_, c_, q in rings for b in [border(a_, h_, c_)]]
        m = len(rows[0])
        faces = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(len(rows) - 1) for k in range(m)]
        return np.concatenate(rows), np.array(faces)

    sets.put("rubber", band([(wide - .10, high - .10, .115, .006), (wide - .085, high - .085, .12, -.010), (wide - .055, high - .055, .13, -.010), (wide - .045, high - .045, .135, .0)]), "#1b1e22", "shiny")
    sets.put("rim", band([(wide - .046, high - .046, .135, .0), (wide - .030, high - .030, .14, -.014), (wide + .045, high + .045, .17, -.014), (wide + .060, high + .060, .175, .0)]), "#c3c8c4", "metal")
    sets.put("skin", band([(wide + .058, high + .058, .175, .0), (1.0, .94, .22, .001), (2.9, 2.3, .01, .02)]), "#f1f0e6", "plain", False)
    screws = []
    for p in border(wide + .008, high + .008, .155, 4):
        screws.append(sets.ball((p[0], -.014, p[1] + 1.2), (.0075, .004, .0075), 8, 12))
    for q in np.arange(-1.2, 1.21, .075):
        screws += [sets.ball((q, .0, 1.2 + z), (.006, .004, .006), 6, 10) for z in (-.47, .47)]
    sets.put("screws", sets.join(*screws), "#9aa19e", "metal")
    sets.put("seam", sets.join(*(sets.box((2.9, .004, .004), (0, .004, 1.2 + z)) for z in (-.44, .44)), *(sets.box((.004, .004, 1.0), (x, .004, 1.2)) for x in (-.62, .62))), "#8d938f", "plain", False)
    s.camera((.10, -1.5, 1.265), (.0, 0, 1.213), 50)
    s.light("key", (-1.3, -1.5, 2.3), (0, 0, 1.2), 62)
    s.light("fill", (.6, -2, 1.2), (0, 0, 1.2), 15, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.5, key_color=(1.0, .95, .86), fill_power=.55)
    develop = photograph(s, 8)

    def at(t):
        soft = 15 * s.small * (1 - ease(t, .2, 1.9)) + 5 * s.small * np.sin(np.pi * ease(t, 1.8, 2.5))         # it takes a moment until it is sharp
        s.after = [lambda img: gaussian_filter(img, (soft, soft, 0)) if soft > .3 else img, develop]
    return at
