"""The places of the story and the things that lie about in them: simple shapes, drawn by `ink`.

Lengths in metres, z up. In the kitchen the table runs away from the camera (+y); the seventh chair is the one nearest to us.
Lamps, windows, flames and screens have numbers of their own (LAMP ..), so a film can dim them without drawing anew.
"""

import numpy as np

import ink
from acting import ease
from body import about, rotation, unit
from people import CLOTH, LAMP, METAL, PLAIN, ball, grid, join, rgb, tube

WINDOW, FLAME, SCREEN, WATER = 10, 11, 12, 13
KINDS = {
    "plain": (PLAIN, {}), "wall": (CLOTH, dict(bump=.25, bump_scale=40.0)), "wood": (CLOTH, dict(bump=.35, bump_scale=22.0)), "cloth": (CLOTH, dict(bump=.5, bump_scale=160.0)),
    "shiny": (METAL, dict(gloss=.35, rough=.18)), "metal": (METAL, dict(gloss=.55, rough=.28)), "china": (PLAIN, dict(gloss=.30, rough=.12)), "glass": (ink.GLASS, dict(gloss=.9, rough=.10)),
    "lamp": (LAMP, dict(emit=1.0)), "window": (WINDOW, dict(emit=1.0)), "flame": (FLAME, dict(emit=1.0)), "screen": (SCREEN, dict(emit=1.0)), "water": (WATER, dict(gloss=.8, rough=.10)),
}


class Group:
    """Things that move together: whatever is put into the scene inside `with Group() as g` belongs to it."""
    open = []

    def __init__(self):
        self.things, self.where = [], None

    def __enter__(self):
        Group.open.append(self)
        return self

    def __exit__(self, *_):
        Group.open.remove(self)

    def place(self, at=(0, 0, 0), turn=None, size=1.0):
        """Everything was made round the origin; now it stands at `at`, turned by the matrix `turn`."""
        from mathutils import Matrix
        m = np.eye(4)
        m[:3, :3] = (np.eye(3) if turn is None else np.asarray(turn, float)) * size
        m[:3, 3] = at
        if self.where is not None and np.allclose(self.where, m, atol=1e-7):
            return self
        self.where = m
        ink.CHANGED["yes"] = True
        for o in self.things:
            o.matrix_world = Matrix(m.tolist())
        return self

    def hide(self, away=True):
        if any(o.hide_render != away for o in self.things):
            ink.CHANGED["yes"] = True
            for o in self.things:
                o.hide_render = bool(away)
        return self


def put(name, shape, color, kind="plain", smooth=True, subdivide=0):
    """Puts a shape (points, faces) into the scene. A colour is a code, or one colour for each point."""
    index, how = KINDS[kind]
    c = rgb(color) if isinstance(color, str) else np.asarray(color)
    o = ink.mesh(name, *shape, c, ink.material(kind, index, **how), smooth=smooth, subdivide=subdivide)
    for g in Group.open:
        g.things.append(o)
    return o


def shift(shape, at=(0, 0, 0), turn=None):
    p, f = shape
    return (p if turn is None else p @ np.asarray(turn).T) + np.asarray(at, float), f


# --- Shapes ------------------------------------------------------------------------------------------------------------

BOX = np.array([(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])


def box(size, at=(0, 0, 0), turn=None, taper=1.0):
    """A box round `at`; `taper` is the size of its top compared with its bottom."""
    x, y, z = np.asarray(size, float) / 2
    p = np.array([(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z), (-x, -y, z), (x, -y, z), (x, y, z), (-x, y, z)])
    p[4:, :2] *= taper
    return shift((p, BOX), at, turn)


def soft(size, at=(0, 0, 0), turn=None, power=.18):
    """A box with round edges."""
    return shift(ball((0, 0, 0), np.asarray(size, float) / 2, 24, 48, (power, power)), at, turn)


def lathe(profile, at=(0, 0, 0), turn=None, sides=48, many=1):
    """A round thing: `profile` is a list of (radius, height)."""
    q = np.asarray(profile, float)
    if many > 1:
        t = np.linspace(0, len(q) - 1, (len(q) - 1) * many + 1)
        q = np.stack([np.interp(t, np.arange(len(q)), q[:, k]) for k in (0, 1)], axis=1)
    a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    p = np.stack((q[:, :1] * np.cos(a), q[:, :1] * np.sin(a), np.repeat(q[:, 1:], sides, axis=1)), axis=-1)
    return shift((p.reshape(-1, 3), grid(p, True)[:, ::-1]), at, turn)


def disc(radius, at=(0, 0, 0), turn=None, sides=48):
    return lathe([(0, 0), (radius, 0)], at, turn, sides)


def bar(a, b, r=.01, sides=12):
    return tube([a, b], r, sides, 2)


def sheet(wide, high, across=24, down=30, at=(0, 0, 0), turn=None, bend=None):
    """Something thin that hangs in the plane y = 0 with its upper edge at z = 0; `bend(u, v)` gives how far it bulges."""
    u, v = np.meshgrid(np.linspace(0, 1, across), np.linspace(0, 1, down))
    y = np.zeros_like(u) if bend is None else bend(u, v)
    p = np.stack(((u - .5) * wide, y, -v * high), axis=-1)
    return shift((p.reshape(-1, 3), grid(p)), at, turn)


def tiles(x, y, size, colors, at=(0, 0, 0), turn=None, gap=.006, rng=None, vary=.03):
    """A floor of squares; every square has points of its own, so that it has a colour of its own."""
    rng = rng or np.random.default_rng(3)
    nx, ny = int(np.ceil((x[1] - x[0]) / size)), int(np.ceil((y[1] - y[0]) / size))
    p, f, c = [], [], []
    for i in range(nx):
        for j in range(ny):
            a, b = x[0] + i * size, y[0] + j * size
            p += [(a + gap, b + gap, 0), (min(a + size, x[1]) - gap, b + gap, 0), (min(a + size, x[1]) - gap, min(b + size, y[1]) - gap, 0), (a + gap, min(b + size, y[1]) - gap, 0)]
            f.append([len(p) - 4, len(p) - 3, len(p) - 2, len(p) - 1])
            c += [rgb(colors[(i + j) % len(colors)]) * (1 + rng.uniform(-vary, vary))] * 4
    return shift((np.array(p, float), np.array(f)), at, turn), np.array(c)


def boards(length, wide, count, thick, color, at=(0, 0, 0), turn=None, rng=None, vary=.10, gap=.003):
    """Boards beside each other along x, each in a shade of its own."""
    rng = rng or np.random.default_rng(5)
    parts, colors = [], []
    w = wide / count
    for i in range(count):
        parts.append(box((length, w - gap, thick), (0, (i + .5) * w - wide / 2, 0)))
        colors += [rgb(color) * (1 + rng.uniform(-vary, vary))] * 8
    return shift(join(*parts), at, turn), np.array(colors)


def picture(image, wide, high, at, turn=None):
    """A picture (array of colours) as a sheet that stands upright and looks to -y."""
    h, w = image.shape[:2]
    p = np.stack(np.meshgrid(np.linspace(-wide / 2, wide / 2, w), [0.0], np.linspace(high / 2, -high / 2, h), indexing="ij"), axis=-1)[:, 0].transpose(1, 0, 2)
    return shift((p.reshape(-1, 3), grid(p)), at, turn), image.reshape(-1, 3)


def flyer(build, at=(0, 0, 0), turn=0.0, kind="plain", smooth=True, name="flyer", without=None):
    """
    An aircraft of the game itself, from the script that makes its model (`story_kit.drover`, for example). `turn` in degrees: with 0 its nose
    points to the right, with 90 away from us. `at` is the middle of its body. It has no wheels: in the game nobody is that close.
    `without`: which of its points (x forward, y right, z up) belong to something that is left away.
    """
    import sys
    from pathlib import Path
    sys.path.append(str(Path(__file__).resolve().parents[1]))
    import airbase_kit
    a = build().arrays()
    c = np.zeros((len(a.points), 3))
    c[a.faces.reshape(-1)] = np.clip(airbase_kit.colors(a)[..., :3], 0, 1).reshape(-1, 3) ** (1 / 2.2)
    faces = a.faces if without is None else a.faces[~without(*a.points.T)[a.faces].all(axis=1)]
    q = np.radians(turn)
    way = np.array([(np.cos(q), np.sin(q), 0), (np.sin(q), -np.cos(q), 0), (0, 0, 1)])          # forward, to the right, up
    return put(name, (a.points @ way + np.asarray(at, float), faces), c, kind, smooth)


# --- Things ------------------------------------------------------------------------------------------------------------

def table(at=(0, 0), wide=1.0, long=2.5, high=.75, color="#9c6b42"):
    s, c = boards(long, wide, 5, .045, color, (at[0], at[1], high - .022), rotation(z=90))
    put("table", s, c, "wood", False)
    x, y = wide / 2 - .09, long / 2 - .12
    put("legs", join(*(box((.07, .07, high - .05), (at[0] + i * x, at[1] + j * y, (high - .05) / 2)) for i in (-1, 1) for j in (-1, 1)), box((2 * x, .03, .09), (at[0], at[1] - y, high - .09)),
                      box((2 * x, .03, .09), (at[0], at[1] + y, high - .09)), box((.03, 2 * y, .09), (at[0] - x, at[1], high - .09)), box((.03, 2 * y, .09), (at[0] + x, at[1], high - .09))), "#7a5233", "wood", False)


def chair(at=(0, 0), turn=0.0, color="#7d5a3c", tilt=None, floor=0.0, name="chair", slats=3):
    """A kitchen chair; somebody who sits on it looks towards -y before it is turned."""
    m = rotation(z=turn) if tilt is None else rotation(z=turn) @ tilt
    parts, tall = [box((.42, .42, .035), (0, 0, .45))], .655 + .135 * (slats - 1)
    for x in (-.18, .18):
        parts += [box((.036, .036, .45), (x, -.18, .225)), box((.036, .040, tall), (x, .19 + (tall - .93) * .026, tall / 2), rotation(x=-3))]
        parts.append(box((.026, .36, .024), (x, 0, .20)))
    parts += [box((.36, .018, .055), (0, .200 + .010 * k, .60 + .135 * k)) for k in range(slats)]
    parts.append(box((.36, .026, .024), (0, -.18, .26)))
    return put(name, shift(join(*parts), (at[0], at[1], floor), m), color, "wood", False)


PLATE = [(0, .004), (.055, .004), (.062, .000), (.066, .002), (.080, .012), (.118, .022), (.120, .025), (.117, .026), (.082, .017), (.066, .009), (0, .008)]
SOUP = [(0, .004), (.05, .004), (.058, 0), (.062, .003), (.078, .022), (.086, .032), (.116, .038), (.118, .041), (.115, .042), (.084, .036), (.072, .020), (0, .012)]


def plate(at, color="#ece7da", soup=None, rim="#5f8f9c", name="plate"):
    """`soup` is the colour of what is in it."""
    put(name, lathe(SOUP if soup else PLATE, at), color, "china")
    if rim:
        r = .104 if soup else .102
        z = .0400 if soup else .0225
        put(name + " rim", lathe([(r - .004, z - .0009), (r, z + .0008), (r + .004, z + .0016)], at), rim, "china")
    if soup:
        put(name + " soup", disc(.081, np.add(at, (0, 0, .031))), soup, "shiny")


def spoon(at, turn=0.0, tilt=None, long=.19, name="spoon"):
    m = rotation(z=turn) if tilt is None else tilt
    bowl = ball((0, 0, 0), (.020, .031, .007), 10, 20)
    put(name, shift(join(bowl, tube([(0, .028, .002), (0, .055, .010), (0, .11, .012), (0, long, .006)], (.0035, .003, .003, .0055), 8)), at, m), "#c9ced2", "metal")


def fork(at, turn=0.0, tilt=None, long=.20, name="fork"):
    m = rotation(z=turn) if tilt is None else tilt
    parts = [tube([(0, .050, .001), (0, .075, .007), (0, .12, .010), (0, long, .005)], (.004, .003, .003, .006), 8), box((.024, .022, .004), (0, .042, .001))]
    parts += [tube([(x, .034, .001), (x, .010, .001), (x, -.014, .006)], (.0022, .0020, .0012), 6) for x in (-.0098, -.0033, .0033, .0098)]
    return put(name, shift(join(*parts), at, m), "#c9ced2", "metal")


def salt(at, turn=None, poured=False, name="salt"):
    """The salt cellar: ribbed glass, white with salt, and a tin lid with holes. `poured`: it is upside down, the salt lies on the lid."""
    ribs = 12
    a = np.linspace(0, 2 * np.pi, ribs * 8, endpoint=False)
    profile = np.array([(.0010, .0005), (.0205, .0005), (.0235, .0040), (.0232, .012), (.0218, .030), (.0190, .048), (.0182, .055)])
    wavy = 1 + .030 * np.cos(a * ribs)
    r = np.where(np.arange(len(profile))[:, None] > 1, profile[:, :1] * wavy, profile[:, :1])
    q = np.stack((r * np.cos(a), r * np.sin(a), np.repeat(profile[:, 1:], len(a), axis=1)), axis=-1)
    put(name, shift((q.reshape(-1, 3), grid(q, True)[:, ::-1]), at, turn), "#dfe9ea", "glass")
    grains = [(0, .014), (.0215, .012), (.0208, .030), (.0180, .048), (.0172, .055), (0, .055)] if poured else [(0, .003), (.0210, .003), (.0216, .010), (.0206, .030), (.0200, .038), (0, .041)]
    put(name + " in", shift(lathe(grains), at, turn), "#f7f5ee", "plain")
    put(name + " lid", shift(lathe([(.0192, .0535), (.0205, .0545), (.0208, .0640), (.0196, .0700), (.0150, .0770), (.0080, .0812), (0, .0822)]), at, turn), "#c3c9cc", "metal")
    holes = [(0, 0)] + [(np.cos(v) * .0078, np.sin(v) * .0078) for v in np.linspace(0, 2 * np.pi, 6, endpoint=False)]
    put(name + " holes", shift(join(*(ball((x, y, .0818 - (x * x + y * y) * 13), (.0015, .0015, .0010), 6, 10) for x, y in holes)), at, turn), "#2b3033", "plain")


def pot(at, color="#a63d2c", soup="#c7672c", size=1.0, lid=None, name="pot"):
    p = lathe([(0, .004), (.118, .004), (.126, .012), (.130, .10), (.130, .150), (.136, .154), (.131, .158), (.124, .152), (.122, .11), (.05, .108), (0, .108)])
    handles = [tube([(s * .128, -.035, .125), (s * .165, -.03, .130), (s * .165, .03, .130), (s * .128, .035, .125)], .008, 10) for s in (-1, 1)]
    q, f = join(p, *handles)
    put(name, (q * size + np.asarray(at), f), color, "shiny")
    put(name + " soup", disc(.123 * size, np.add(at, (0, 0, .128 * size))), soup, "shiny")
    if lid:
        q, f = join(lathe([(.134, 0), (.128, .010), (.08, .026), (.02, .034), (0, .034)]), ball((0, 0, .050), (.016, .016, .013), 12, 20))
        put(name + " lid", shift((q * size, f), lid[0], lid[1]), color, "shiny")


def jar(at, turn=None, full=0.0, jam="#5b1f4a", lid=True, name="jar"):
    """A jam jar. `full` is how much is left in it, 0..1."""
    glass = lathe([(0, .002), (.034, .002), (.040, .008), (.040, .082), (.034, .094), (.033, .108), (.0355, .110), (.0355, .106)])
    if full:
        put(name + " jam", shift(lathe([(0, .004), (.0345, .004), (.0375, .010), (.0375, .010 + .074 * full), (0, .010 + .074 * full)]), at, turn), jam, "shiny")
    put(name, shift(glass, at, turn), "#d8e4e2", "glass")
    q, f = sheet(.052, .040, 10, 6)
    a = q[:, 0] / .0405
    q = np.stack((np.sin(a) * .0408, -np.cos(a) * .0408, q[:, 2] + .064), axis=1)
    put(name + " label", shift((q, f), at, turn), "#efe6cf", "plain")
    if lid:
        put(name + " lid", shift(lathe([(.0365, .100), (.0368, .114), (.034, .117), (0, .118)]), at, turn), "#c8402c", "shiny")


THERMOS = [(0, 0), (.040, 0), (.043, .004), (.043, .205), (.040, .222), (.034, .234), (.034, .240)]


def thermos(at, turn=None, cup=True, color="#2f5e54", name="thermos"):
    put(name, shift(lathe(THERMOS), at, turn), color, "shiny")
    put(name + " rings", shift(join(lathe([(.0445, .012), (.0445, .020)]), lathe([(.0445, .196), (.0445, .204)])), at, turn), "#c8ccd0", "metal")
    if cup:
        put(name + " cup", shift(lathe([(.0395, .232), (.0400, .290), (.037, .297), (0, .298)]), at, turn), "#c8ccd0", "metal")
    else:
        put(name + " mouth", shift(lathe([(.034, .240), (.031, .243), (.028, .238), (.027, .12), (0, .12)]), at, turn), "#1b1f22", "plain")


def glass(at, high=.105, r=.034, water=.55, name="glass"):
    if water:
        put(name + " in", lathe([(0, .008), (r * .84, .008), (r * .92, high * water), (0, high * water)], at), "#a9cbd2", "shiny")
    put(name, lathe([(0, 0), (r * .86, 0), (r, high), (r * .95, high), (r * .82, .008), (0, .008)], at), "#d9eaee", "glass")


def candle(at, high=.10, r=.004, color="#e9e2cf", lean=None):
    """The body of a candle, and the place where its flame begins."""
    m = np.eye(3) if lean is None else lean
    top = np.asarray(at, float) + m @ np.array((0, 0, high))
    return bar(np.asarray(at, float), top, r, 10), top


class Matchbox:
    """A box of matches: `place(at, turn, out)` puts it somewhere, `out` of it pulled out, 0..1. Its long side is y."""
    wide, long, high = .036, .054, .014

    def __init__(self, match=True, bent=.0016):
        x, y, z, w = self.wide, self.long, self.high, .0008
        with Group() as self.sleeve:
            put("sleeve", join(box((x, y, w), (0, 0, z / 2)), box((x, y, w), (0, 0, -z / 2)), box((w, y, z), (x / 2, 0, 0)), box((w, y, z), (-x / 2, 0, 0))), "#c4452d", "plain", False)
            put("striker", join(box((.0006, y * .98, z * .7), (x / 2 + .0006, 0, 0)), box((.0006, y * .98, z * .7), (-x / 2 - .0006, 0, 0))), "#3a2b28", "plain", False)
            put("label", disc(.0125, (0, 0, z / 2 + .0008)), "#efe0b8", "plain", False)
            put("lamp on it", join(box((.004, .010, .0002), (0, .001, z / 2 + .0011)), ball((0, -.0062, z / 2 + .0011), (.0032, .0024, .0002), 8, 14)), "#23282e", "plain", False)
        with Group() as self.drawer:
            put("drawer", join(box((x - .003, y - .002, w), (0, 0, -z / 2 + .002)), box((w, y - .002, z - .004), (x / 2 - .0022, 0, 0)), box((w, y - .002, z - .004), (-x / 2 + .0022, 0, 0)),
                               box((x - .003, w, z - .004), (0, y / 2 - .001, 0)), box((x - .003, w, z - .004), (0, -y / 2 + .001, 0))), "#d8cbab", "plain", False)
        with Group() as self.match:
            if match:
                lay((.002, 0, -.0020), rotation(z=4), bent=bent)

    def place(self, at, turn=None, out=0.0):
        m = np.eye(3) if turn is None else turn
        inside = np.asarray(at, float) + m @ np.array((0, -out * self.long * .82, 0))
        self.sleeve.place(at, m)
        self.drawer.place(inside, m)
        self.match.place(inside, m)
        return inside


def lay(at, turn=None, long=.044, bent=.0016, burnt=0.0, name="match"):
    """One match, a little crooked; its head is at -y. Gives where the head is."""
    m = np.eye(3) if turn is None else turn
    y = np.linspace(-long / 2, long / 2, 9)
    path = np.stack((bent * np.cos(y / long * np.pi), y, np.zeros(9)), axis=1)
    c = rgb("#dcb983") if not burnt else None
    q, f = tube(path, .00115, 8, 24)
    colors = np.repeat(c[None], len(q), axis=0) if c is not None else rgb("#dcb983") * (1 - np.clip((burnt * long - (q[:, 1:2] + long / 2)) / .003, 0, 1)) + rgb("#1c1719") * np.clip((burnt * long - (q[:, 1:2] + long / 2)) / .003, 0, 1)
    put(name, shift((q, f), at, m), colors, "plain")
    put(name + " head", shift(ball((0, -long / 2, 0), (.0021, .0031, .0021), 10, 16), at, m), "#1c1719" if burnt else "#b8311f", "plain")
    return np.asarray(at) + m @ np.array((0, -long / 2, 0))


def cake(at, lean=7.0, count=24, name="cake"):
    """The cake leans to the left. Gives where the flames begin."""
    m = rotation(y=-lean)
    layers = [("#e8c78d", .150, 0, .050), ("#f3e6cf", .154, .050, .062), ("#e8c78d", .148, .062, .108), ("#f7ecd8", .152, .108, .124)]
    for i, (c, r, a, b) in enumerate(layers):
        put(f"{name} {i}", shift(lathe([(0, a), (r - .006, a), (r, a + .005), (r, b - .005), (r - .006, b), (0, b)], (0, 0, 0), None, 64), at, m), c, "plain")
    drops = [ball((.146 * np.cos(a), .146 * np.sin(a), .118 - .010 * (i % 3)), (.013, .013, .020), 8, 12) for i, a in enumerate(np.linspace(0, 2 * np.pi, 26, endpoint=False))]
    put(f"{name} cream", shift(join(*drops), at, m), "#f7ecd8", "plain")
    bars, tops, rng = [], [], np.random.default_rng(4)
    for i in range(count):
        a, r = (2 * np.pi * i / 15, .122) if i < 15 else (2 * np.pi * (i - 15) / 9 + .2, .064)
        q, t = candle((r * np.cos(a), r * np.sin(a), .122), .068 + rng.uniform(-.006, .006), .0032, lean=rotation(x=rng.uniform(-5, 5), y=rng.uniform(-5, 5)))
        bars.append(q)
        tops.append(np.asarray(at) + m @ t)
    for k, c in enumerate(("#8fd6e8", "#e9b52c", "#d8573a")):
        put(f"{name} candles {k}", shift(join(*bars[k::3]), at, m), c, "plain")
    put(f"{name} plate", lathe([(0, -.002), (.17, -.002), (.20, .010), (.202, .013), (.17, .004), (0, .003)], at), "#dfe3e0", "china")
    return np.array(tops)


def frame(at, image=None, wide=.30, high=.40, turn=None, color="#3a2a1f", name="frame"):
    """A picture on the wall, looking to -y."""
    t = .022
    put(name, shift(join(box((wide, .02, t), (0, 0, high / 2 - t / 2)), box((wide, .02, t), (0, 0, -high / 2 + t / 2)), box((t, .02, high), (wide / 2 - t / 2, 0, 0)), box((t, .02, high), (-wide / 2 + t / 2, 0, 0))), at, turn), color, "wood", False)
    if image is not None:
        s, c = picture(image, wide - 2 * t, high - 2 * t, (0, -.002, 0))
        put(name + " picture", shift(s, at, turn), c, "plain")


def television(at, turn=0.0, name="television"):
    m = rotation(z=turn)
    put(name, shift(join(soft((.46, .34, .36), (0, 0, .18)), box((.05, .05, .02), (-.16, 0, -.005)), box((.05, .05, .02), (.16, 0, -.005))), at, m), "#6d5440", "shiny")
    put(name + " front", shift(soft((.41, .03, .31), (0, -.165, .185)), at, m), "#23262a", "shiny")
    q, f = ball((0, 0, 0), (.135, .012, .108), 24, 40, (.35, .35))
    put(name + " glass", shift((q, f), np.asarray(at) + m @ np.array((-.045, -.176, .190)), m), "#8fb6bd", "screen")
    put(name + " knobs", shift(join(*(ball((.150, -.182, .26 - k * .055), (.014, .010, .014), 10, 18) for k in range(3))), at, m), "#c9b27a", "metal")
    put(name + " aerial", shift(join(bar((0, .05, .35), (-.20, .05, .62), .003), bar((0, .05, .35), (.17, .05, .66), .003)), at, m), "#9aa3a8", "metal")


# --- The kitchen -------------------------------------------------------------------------------------------------------

SEATS = [(-.80, .85, 90), (-.80, .05, 90), (-.80, -.75, 90), (.80, .85, -90), (.80, .05, -90), (.80, -.75, -90), (0, -1.62, 180)]       # the last one is the seventh
SKIES = {
    "day": ("#8fc3d6", "#dfeef0", "#5b93a6"), "noon": ("#7fb6cf", "#e9f3f0", "#4f8a9e"), "dawn": ("#6f7fa8", "#f3b483", "#4b5a78"), "evening": ("#33406b", "#e08a5a", "#2c3a55"),
    "night": ("#0d1526", "#1c2b45", "#0b1320"), "storm": ("#4c5a66", "#7f8f96", "#3c4a54"), "dark": ("#05080f", "#0a1020", "#04070d"),
}


def sky(hour, wide=3.0, high=2.0, at=(0, 0, 0), sea=.42, lamps=False, turn=None, apart=None):
    """What one sees through a window: sky, sea, and at night the four lamps (`apart`: how wide they stand)."""
    top, low, water = (rgb(c) for c in SKIES[hour])
    v = np.linspace(1, 0, 60)[:, None, None]
    c = np.where(v > sea, low + (top - low) * np.clip((v - sea) / (1 - sea), 0, 1) ** .7, water * (0.75 + .5 * v / sea))
    s, colors = picture(np.repeat(c, 24, axis=1), wide, high, at, turn)
    put("sky", s, colors, "window")
    if lamps:
        for x, y in ((-.30, .010), (-.02, .018), (.22, .008), (.40, .014)):
            put("far lamp", shift(ball((x * (apart or wide), -.02, (sea - .5 + y) * high), (.014, .004, .014), 10, 14), at, turn), "#ffe9b0", "lamp")


def kitchen(hour="evening", chairs=range(7), photos=None, door="shut", lamps=False, seventh="#8a4b2c", lamp=True, seats=None, near=-1.25, far=1.25):
    """The kitchen of the Lamplighters. Everything else is up to the scene. The table reaches from `near` to `far`."""
    rng = np.random.default_rng(8)
    w, y0, y1, h = 2.15, -4.6, 2.6, 2.75
    s, c = tiles((-w, w), (y0, y1), .36, ("#c9c3ad", "#5d7a78"), rng=rng)
    put("floor", s, c, "wall", False)
    put("under", box((2 * w, y1 - y0, .02), (0, (y0 + y1) / 2, -.014)), "#3b4244", "plain", False)
    # The far wall with its window, the left and the right wall; the lower part is painted.
    x0, x1, z0, z1 = .42, 1.62, 1.02, 2.02
    for name, a, b, color in (("lower", 0, 1.0, "#3f6f6e"), ("upper", 1.0, h, "#d6caa9")):
        parts = [box((x0 + w, .1, b - a), ((x0 - w) / 2, y1 + .05, (a + b) / 2)), box((w - x1, .1, b - a), ((x1 + w) / 2, y1 + .05, (a + b) / 2))]
        lo, hi = min(b, z0), max(a, z1)
        if lo > a:
            parts.append(box((x1 - x0, .1, lo - a), ((x0 + x1) / 2, y1 + .05, (a + lo) / 2)))
        if hi < b:
            parts.append(box((x1 - x0, .1, b - hi), ((x0 + x1) / 2, y1 + .05, (hi + b) / 2)))
        d0, d1, top = .55, 1.45, 2.05         # the door in the right wall
        parts += [box((.1, y1 - y0, b - a), (-w - .05, (y0 + y1) / 2, (a + b) / 2)), box((.1, y1 - d1, b - a), (w + .05, (y1 + d1) / 2, (a + b) / 2)), box((.1, d0 - y0, b - a), (w + .05, (y0 + d0) / 2, (a + b) / 2))]
        if b > top:
            parts.append(box((.1, d1 - d0, b - max(a, top)), (w + .05, (d0 + d1) / 2, (b + max(a, top)) / 2)))
        put(name + " wall", join(*parts), color, "wall", False)
    # The band between the two colours is only a front: the top of a real one would be thinner than a point, and flicker.
    band = lambda long, at, turn: shift((np.array([(-long / 2, 0, -.0175), (long / 2, 0, -.0175), (long / 2, 0, .0175), (-long / 2, 0, .0175)]), np.array([(0, 1, 2, 3)])), (*at, 1.0), rotation(z=turn))
    put("band", join(band(2 * w, (0, y1 - .006), 0), band(y1 - y0, (-w + .006, (y0 + y1) / 2), 90), band(y1 - d1, (w - .006, (y1 + d1) / 2), -90), band(d0 - y0, (w - .006, (y0 + d0) / 2), -90)), "#2b4b4c", "plain", False)
    put("ceiling", box((2 * w, y1 - y0, .05), (0, (y0 + y1) / 2, h + .025)), "#b9b196", "plain", False)
    m = .045
    put("window frame", join(box((x1 - x0 + 2 * m, .06, m), ((x0 + x1) / 2, y1 - .01, z1 + m / 2)), box((x1 - x0 + .16, .16, m), ((x0 + x1) / 2, y1 - .04, z0 - m / 2)), box((m, .06, z1 - z0), (x0 - m / 2, y1 - .01, (z0 + z1) / 2)),
                            box((m, .06, z1 - z0), (x1 + m / 2, y1 - .01, (z0 + z1) / 2)), box((.03, .04, z1 - z0), ((x0 + x1) / 2, y1 + .02, (z0 + z1) / 2)), box((x1 - x0, .04, .03), ((x0 + x1) / 2, y1 + .02, z0 + .64))), "#e8e0c8", "wood", False)
    sky(hour, 3.4, 2.3, ((x0 + x1) / 2, y1 + 1.0, 1.42), lamps=lamps)
    put("door frame", join(box((.14, .06, 2.10), (w + .03, d0 - .026, 1.05)), box((.14, .06, 2.10), (w + .03, d1 + .026, 1.05)), box((.14, d1 - d0 + .12, .06), (w + .03, (d0 + d1) / 2, 2.076))), "#e8e0c8", "wood", False)
    if door == "shut":
        put("door", join(box((.05, d1 - d0, 2.05), (w + .05, (d0 + d1) / 2, 1.025)), box((.02, d1 - d0 - .24, .72), (w + .02, (d0 + d1) / 2, 1.5)), box((.02, d1 - d0 - .24, .72), (w + .02, (d0 + d1) / 2, .55))), "#7c9a95", "wood", False)
        put("handle", ball((w - .02, d0 + .09, 1.02), (.03, .02, .02), 10, 16), "#c9b27a", "metal")
    else:
        put("behind", join(box((.05, 2.6, 2.8), (w + 1.5, 1.0, 1.4)), box((1.5, 2.6, .02), (w + .8, 1.0, -.005))), "#4a5557", "wall", False)
    furniture(photos)
    table((0, (near + far) / 2), long=far - near)
    for i in (chairs if seats is None else ()):
        x, y, turn = SEATS[i]
        chair((x, y), turn, seventh if i == 6 else "#7d5a3c", slats=4 if i == 6 else 3, name=f"chair {i}")
    if lamp:
        ceiling_lamp()


def ceiling_lamp(at=(0, .15), low=1.86, tilt=None, color="#2d5f52"):
    m = np.eye(3) if tilt is None else tilt
    top = np.array((at[0], at[1], 2.75))
    q = lambda s: shift((s[0] - (0, 0, 2.75 - low), s[1]), top, m)
    put("shade", q(lathe([(.030, .185), (.045, .165), (.075, .150), (.215, .030), (.222, 0), (.216, .004), (.070, .142), (.028, .160)], (0, 0, 0), None, 56)), color, "shiny")
    put("cord", (lambda s: shift(s, top, m))(bar((0, 0, 0), (0, 0, low + .18 - 2.75), .005)), "#1c1f22", "plain")
    put("bulb", q(ball((0, 0, .045), (.036, .036, .045), 14, 20)), "#fff2c9", "lamp")
    return top + m @ np.array((0, 0, low - 2.75 - .02))


def furniture(photos=None):
    """Fridge with the old television on it, stove, shelf, the two photographs and the space beside them."""
    put("fridge", join(soft((.68, .66, 1.18), (-1.72, 2.20, .62), power=.14), soft((.68, .66, .44), (-1.72, 2.20, 1.45), power=.14)), "#cfd8c4", "shiny")
    put("fridge handles", join(tube([(-1.47, 1.86, .86), (-1.47, 1.82, .88), (-1.47, 1.82, 1.08), (-1.47, 1.86, 1.10)], .011), tube([(-1.47, 1.86, 1.32), (-1.47, 1.82, 1.34), (-1.47, 1.82, 1.46), (-1.47, 1.86, 1.48)], .011)), "#c8ccd0", "metal")
    television((-1.72, 2.20, 1.68), 12)
    put("stove", soft((.62, .66, .90), (-1.82, .92, .45), power=.10), "#ddd8c8", "shiny")
    put("stove top", box((.60, .64, .02), (-1.82, .92, .905)), "#2a2d30", "shiny", False)
    put("oven", join(box((.02, .46, .34), (-1.505, .92, .44)), ), "#16181a", "shiny", False)
    put("oven bar", tube([(-1.50, .72, .66), (-1.47, .72, .66), (-1.47, 1.12, .66), (-1.50, 1.12, .66)], .010), "#c8ccd0", "metal")
    put("knobs", join(*(shift(lathe([(.020, 0), (.018, .022), (0, .024)], (0, 0, 0), None, 20), (-1.505, .72 + k * .13, .78), rotation(y=90)) for k in range(4))), "#b53a28", "shiny")
    put("shelf", join(box((.24, 1.3, .03), (-2.02, .95, 1.62)), box((.24, 1.3, .03), (-2.02, .95, 1.98))), "#8a6442", "wood", False)
    rng, colors = np.random.default_rng(3), ("#c4452d", "#d8a23a", "#e6decb", "#4f7f86", "#7b4a63", "#8da06a")
    for z in (1.635, 1.995):
        for k, y in enumerate(np.arange(.40, 1.55, .115)):
            r, hi = rng.uniform(.034, .046), rng.uniform(.08, .17)
            put("jars", lathe([(0, 0), (r, 0), (r, hi * .8), (r * .7, hi * .9), (r * .7, hi), (0, hi)], (-2.0 + rng.uniform(-.02, .02), y, z), None, 24), colors[(k * 5 + int(z > 1.8) * 2) % 6], "china")
    if photos is not None:
        for k, image in enumerate(photos):
            frame((-.98 + k * .42, 2.585, 1.66), image, name=f"photo {k}")
        put("nail", ball((-.14, 2.583, 1.80), (.0095, .018, .0095), 10, 16), "#5c6064", "metal")


# --- The laundry, which is also the briefing room ----------------------------------------------------------------------

def washer(at=(0, 0, 0), turn=0.0, moved=0.0, glow=False, name="washer"):
    """The washing machine: front to -y, the porthole .26 m wide at .47 m."""
    m = rotation(z=turn)
    p = lambda s: shift(s, np.asarray(at, float) + (moved, 0, 0), m)
    put(name, p(soft((.62, .60, .87), (0, 0, .445), power=.09)), "#e6e5dc", "shiny")
    put(name + " panel", p(box((.58, .012, .11), (0, -.302, .80))), "#b9c4c2", "shiny", False)
    ring = shift(lathe([(.135, 0), (.150, .030), (.185, .034), (.198, .014), (.200, 0)], (0, 0, 0), None, 64), (0, -.298, .45), rotation(x=90))
    put(name + " ring", p(ring), "#aab2b4", "metal")
    put(name + " porthole", p(shift(ball((0, 0, 0), (.138, .138, .045), 16, 48), (0, -.305, .45), rotation(x=90))), "#28424c" if not glow else "#5b98a6", "shiny")
    put(name + " foam", p(shift(ball((0, 0, 0), (.120, .06, .030), 10, 30), (0, -.325, .39), rotation(x=90))), "#dbe8ea", "plain")
    put(name + " knob", p(shift(lathe([(.036, 0), (.033, .026), (0, .028)], (0, 0, 0), None, 28), (.19, -.306, .80), rotation(x=90))), "#c4452d", "shiny")
    put(name + " buttons", p(join(*(box((.028, .014, .016), (-.20 + k * .05, -.312, .80)) for k in range(4)))), "#5a6568", "shiny", False)


def laundry(hour="day", box_open=False, moved=0.0, line=True, screen=False):
    w, y1, h = 2.3, 1.9, 2.65
    s, c = tiles((-w, w), (-4.2, y1), .30, ("#a9b0a8", "#98a19b"))
    put("floor", s, c, "wall", False)
    x0, x1, z0, z1 = -1.75, -.75, 1.35, 2.05
    parts = [box((x0 + w, .1, h), ((x0 - w) / 2, y1 + .05, h / 2)), box((w - x1, .1, h), ((x1 + w) / 2, y1 + .05, h / 2)), box((x1 - x0, .1, z0), ((x0 + x1) / 2, y1 + .05, z0 / 2)), box((x1 - x0, .1, h - z1), ((x0 + x1) / 2, y1 + .05, (h + z1) / 2)),
             box((.1, 6.1, h), (-w - .05, y1 - 3.05, h / 2)), box((.1, 6.1, h), (w + .05, y1 - 3.05, h / 2))]
    put("wall", join(*parts), "#b7c4bd", "wall", False)
    rows = []
    for z in np.arange(.16, 1.16, .16):
        rows.append(box((2 * w, .006, .010), (0, y1 - .002, z)))
        for x in np.arange(-w + (.15 if int(z / .16) % 2 else 0), w, .30):
            rows.append(box((.010, .006, .15), (x, y1 - .002, z - .08)))
    put("joints", join(*rows), "#7d8d88", "plain", False)
    put("window frame", join(box((x1 - x0 + .1, .06, .045), ((x0 + x1) / 2, y1 - .01, z1 + .02)), box((x1 - x0 + .14, .14, .045), ((x0 + x1) / 2, y1 - .03, z0 - .02)), box((.03, .04, z1 - z0), ((x0 + x1) / 2, y1 + .02, (z0 + z1) / 2))), "#e8e0c8", "wood", False)
    sky(hour, 3.0, 2.0, ((x0 + x1) / 2, y1 + 1.2, 1.8), sea=.1)
    washer((.35, 1.52, 0), moved=moved)
    put("pipes", join(tube([(-.10, 1.86, 0), (-.10, 1.86, 1.2), (-.10, 1.80, 1.28), (.20, 1.80, 1.28), (.22, 1.80, .9)], .020), tube([(2.0, 1.84, 0), (2.0, 1.84, 2.65)], .035), tube([(.75, 1.86, 1.0), (.75, 1.86, 2.65)], .014)), "#93765a", "metal")
    put("grey box", soft((.22, .09, .50), (.42, 1.86, .81), power=.10), "#7d878a", "shiny")           # it looks out from behind the machine, and everybody takes it for the fuse box
    put("its door", join(box((.180, .004, .20), (.42, 1.813, .93)), box((.180, .004, .20), (.42, 1.813, .69))), "#8d979a", "shiny", False)
    put("keyhole", join(shift(disc(.020, (0, 0, 0)), (.42, 1.809, .69), rotation(x=90)), ), "#d8b45a", "metal")
    put("bench", join(box((1.0, .34, .04), (1.55, 1.55, .44)), *(box((.05, .30, .42), (x, 1.55, .21)) for x in (1.12, 1.98))), "#8a6442", "wood", False)
    weave = lathe([(0, .01), (.20, .01), (.27, .26), (.275, .30), (.262, .30), (.25, .27), (.19, .03)], (1.5, .85, 0), None, 40)
    put("basket", weave, "#c49a5e", "cloth")
    put("linen", join(ball((1.46, .85, .27), (.18, .15, .10), 14, 24, (.8, .9)), ball((1.60, .92, .30), (.13, .12, .09), 14, 24, (.8, .9))), "#e9e6da", "cloth")
    if screen:
        put("screen", join(box((1.5, .02, 1.0), (-1.1, 1.70, 1.55))), "#e4e6e2", "plain", False)
        put("screen bars", join(bar((-1.9, 1.69, 2.08), (-.3, 1.69, 2.08), .022), bar((-1.88, 1.69, 1.04), (-.32, 1.69, 1.04), .014)), "#3b4246", "metal")
    if line:
        put("line", tube([(-2.3, .55, 2.22), (-.8, .55, 2.12), (.8, .55, 2.12), (2.3, .55, 2.22)], .004), "#e8e2d0", "plain")


def shirt(at, color="#c9c2ae", seed=0, wide=.50, high=.66, sleeves=True, phase=0.0, name="shirt"):
    """A shirt on the line, held by two pegs at the shoulders. `phase` moves it, once round for 2 pi."""
    rng = np.random.default_rng(seed)
    a, b = rng.uniform(0, 6, 2)

    def out(x, z):                                          # how far the cloth stands out of its plane
        v = np.clip(-z / high, 0, 1)
        return (.014 * np.sin(x * 24 + a) + .030 * np.sin(phase + a + x * 3) * v + .009 * np.sin(v * 9 + b + x * 8)) * (v + .10)
    u, v = np.meshgrid(np.linspace(-1, 1, 41), np.linspace(0, 1, 30))
    side = np.abs(u)
    top = -.060 * np.clip((side - .28) / .72, 0, 1) - .040 * np.clip(1 - side / .28, 0, 1) ** .6
    x = u * wide / 2 * (.88 + .12 * v)
    z = top * (1 - v) - high * v
    q = np.stack((x, out(x, z), z), axis=-1)
    parts = [(q.reshape(-1, 3), grid(q))]
    if sleeves:
        for s in (-1, 1):
            w = np.linspace(0, 1, 26)
            half = wide / 2 * .88
            way = np.stack((s * (half - .055 + .105 * ease(w, 0, .32) + .070 * w), .016 + .012 * np.sin(phase + a + 1) * w, -.105 - .47 * w ** 1.05), axis=1)
            t = np.linspace(0, 2 * np.pi, 20, endpoint=False)
            fat = .064 - .020 * w
            tilt = s * .95 * (1 - ease(w, 0, .30))                       # at the shoulder the opening looks up and out
            ring = np.stack((way[:, None, 0] + np.cos(t) * (fat * np.cos(tilt))[:, None], way[:, None, 1] + np.sin(t) * .011 + .004 * np.sin(w * 20 + b)[:, None], way[:, None, 2] - np.cos(t) * (fat * np.sin(tilt))[:, None]), axis=-1)
            parts.append((ring.reshape(-1, 3), grid(ring, True)))
            end = way[-1]
            cuff = np.stack([np.stack((end[0] + np.cos(t) * .049, end[1] + np.sin(t) * .015, np.full(20, end[2] + h)), axis=-1) for h in (.012, -.030)])
            parts.append((cuff.reshape(-1, 3), grid(cuff, True)))
    here = np.asarray(at, float)
    put(name, shift(join(*parts), here), color, "cloth")
    dark = rgb(color) * .74
    neck = wide / 2 * .88 * .30
    flaps = [tube([(s * neck, -.012, .002), (s * neck * .62, -.020, -.020), (s * .010, -.026, -.050)], .013, 10, 10) for s in (-1, 1)]
    put(name + " collar", shift(join(*flaps), here), dark, "cloth")
    zs = np.linspace(-.075, -high + .06, 6)
    put(name + " buttons", shift(join(*(ball((.004, out(.004, z) - .007, z), (.0062, .0035, .0062), 8, 12) for z in zs)), here), "#f2efe4" if rgb(color).mean() < .5 else "#59646a", "plain")
    put(name + " pegs", shift(join(*(box((.013, .018, .060), (s * wide * .30, -.002, .000)) for s in (-1, 1))), here), "#c49a5e", "wood", False)


# --- Tower, hut, lighthouse --------------------------------------------------------------------------------------------

def tower(hour="night", lamps=True, on=True):
    """The control room: a desk along the windows, a radio and a screen, which are dark when they are not `on`."""
    s, c = boards(5.2, 4.4, 12, .03, "#6a5a48", (0, -.4, -.015))
    put("floor", s, c, "wood", False)
    y1, h = 1.8, 2.5
    put("wall", join(box((5.2, .1, .80), (0, y1 + .05, .40)), box((5.2, .1, .28), (0, y1 + .05, h - .14)), box((.1, 4.4, h), (-2.65, -.4, h / 2)), box((.1, 4.4, h), (2.65, -.4, h / 2))), "#5b6f73", "wall", False)
    put("posts", join(*(box((.07, .10, 1.45), (x, y1 + .03, 1.50)) for x in (-2.5, -1.25, 0, 1.25, 2.5)), box((5.2, .16, .05), (0, y1 - .02, .81)), box((5.2, .12, .05), (0, y1, 2.24))), "#39484c", "plain", False)
    sky(hour, 14.0, 5.0, (0, y1 + 3.0, 1.35), sea=.432, lamps=lamps, apart=9.0)
    put("desk", join(box((4.6, .62, .04), (0, 1.45, .74)), box((4.5, .03, .70), (0, 1.72, .37)), *(box((.05, .58, .72), (x, 1.45, .36)) for x in (-2.25, -.9, .9, 2.25))), "#8b7a5f", "wood", False)
    put("radio", soft((.46, .26, .22), (-1.15, 1.52, .87), power=.12), "#47555a", "shiny")
    put("radio dial", join(shift(disc(.060, (0, 0, 0)), (-1.27, 1.385, .88), rotation(x=90)), ), "#e8c77a" if on else "#7d745c", "lamp" if on else "plain")
    put("radio knobs", join(*(shift(lathe([(.018, 0), (.016, .02), (0, .022)], (0, 0, 0), None, 20), (-1.12 + k * .06, 1.388, .85 + (k % 2) * .05), rotation(x=90)) for k in range(4))), "#c8ccd0", "metal")
    put("microphone", join(tube([(-.78, 1.42, .76), (-.78, 1.42, .90), (-.80, 1.36, .98)], .006), ball((-.805, 1.345, 1.0), (.024, .030, .024), 12, 20), lathe([(.06, 0), (.055, .014), (0, .016)], (-.78, 1.42, .76))), "#2b3135", "metal")
    put("set", soft((.52, .46, .44), (-.15, 1.50, .98), turn=rotation(z=0), power=.16), "#4d5a5e", "shiny")
    put("set screen", shift(ball((0, 0, 0), (.165, .165, .02), 14, 48), (-.15, 1.275, .99), rotation(x=90)), "#0d2622" if on else "#131c1c", "screen" if on else "shiny")


def printer(at=(.95, 1.45, .76), out=.10, turn=-14, lines=9, name="printer"):
    """The old printer, with `out` metres of paper standing out of it."""
    m = rotation(z=turn)
    p = lambda s: shift(s, at, m)
    put(name, p(join(soft((.44, .34, .13), (0, 0, .065), power=.12), box((.40, .10, .05), (0, .03, .135)))), "#b9ae93", "shiny")
    put(name + " slot", p(box((.36, .016, .010), (0, -.022, .163))), "#22262a", "plain", False)
    q, f = sheet(.30, 1, 14, 30)
    v = -q[:, 2]
    s = (1 - v) * out
    curl = np.clip(s - .12, 0, None)
    q = np.stack((q[:, 0], -.020 - curl ** 1.5 * 2.2, .165 + s - curl * .55), axis=1)
    put(name + " paper", p((q, f)), "#f2efe4", "plain")
    n, rng, marks = max(int(out / .024), 0), np.random.default_rng(2), []
    for k in range(min(n, lines)):
        s0 = out - .02 - k * .024
        c0 = max(s0 - .12, 0)
        y, z = -.0225 - c0 ** 1.5 * 2.2, .165 + s0 - c0 * .55
        x = -.13
        while x < (.10 if k % 3 else .02):
            w = rng.uniform(.012, .038)
            marks.append(box((w, .0006, .007), (x + w / 2, y, z)))
            x += w + .008
    if marks:
        put(name + " words", p(join(*marks)), "#33414a", "plain", False)


def hut(hour="storm", pot_at=(1.02, .95, .62)):
    """The alert hut: boards, a stove, two chairs, a pot, one window."""
    w, y1, h = 1.7, 1.5, 2.2
    s, c = boards(3.6, 4.4, 14, .03, "#74593f", (0, -.6, -.015))
    put("floor", s, c, "wood", False)
    x0, x1, z0, z1 = -.95, -.15, 1.00, 1.80
    rng = np.random.default_rng(12)
    for z in np.arange(0, h, .20):
        shade = rgb("#8d7152") * (1 + rng.uniform(-.12, .10))
        inside = z + .20 > z0 and z < z1
        spans = ((-w, x0), (x1, w)) if inside else ((-w, w),)
        put("wall", join(*(box((b - a, .05, .194), ((a + b) / 2, y1 + .025, z + .10)) for a, b in spans), box((.05, 3.4, .194), (-w - .025, y1 - 1.7, z + .10)), box((.05, 3.4, .194), (w + .025, y1 - 1.7, z + .10))), shade, "wood", False)
    put("window frame", join(box((x1 - x0 + .12, .07, .05), ((x0 + x1) / 2, y1 - .01, z1 + .02)), box((x1 - x0 + .16, .12, .05), ((x0 + x1) / 2, y1 - .03, z0 - .02)), box((.05, .07, z1 - z0), (x0 - .02, y1 - .01, (z0 + z1) / 2)), box((.05, .07, z1 - z0), (x1 + .02, y1 - .01, (z0 + z1) / 2)),
                            box((.026, .04, z1 - z0), ((x0 + x1) / 2, y1 + .01, (z0 + z1) / 2)), box((x1 - x0, .04, .026), ((x0 + x1) / 2, y1 + .01, (z0 + z1) / 2))), "#5b4632", "wood", False)
    sky(hour, 3.0, 2.0, ((x0 + x1) / 2, y1 + 1.0, 1.4))
    put("stove", join(lathe([(0, .10), (.21, .10), (.23, .16), (.23, .52), (.21, .58), (.25, .60), (.25, .615), (0, .615)], (pot_at[0], pot_at[1], 0)), *(bar((pot_at[0] + .15 * np.cos(a), pot_at[1] + .15 * np.sin(a), 0), (pot_at[0] + .15 * np.cos(a), pot_at[1] + .15 * np.sin(a), .12), .018) for a in (.7, 2.3, 3.9, 5.5)),
                      tube([(pot_at[0] + .06, pot_at[1] + .16, .60), (pot_at[0] + .06, pot_at[1] + .16, 2.2)], .055)), "#2b2e31", "metal")
    put("fire", join(shift(box((.17, .02, .11), (0, 0, 0)), (pot_at[0] - .10, pot_at[1] - .205, .32), rotation(z=-26))), "#ff9a3c", "flame", False)
    put("fire bars", join(*(shift(box((.012, .02, .13), (x, -.012, 0)), (pot_at[0] - .10, pot_at[1] - .205, .32), rotation(z=-26)) for x in (-.06, -.02, .02, .06))), "#1b1d1f", "metal", False)
    pot(pot_at, "#54708a", size=.9)
    put("shelf", box((.8, .20, .03), (1.05, 1.40, 1.55)), "#74593f", "wood", False)
    for k, c in enumerate(("#c4452d", "#e6decb", "#4f7f86")):
        put("mug", lathe([(0, 0), (.036, 0), (.040, .08), (.036, .08), (.033, .008), (0, .008)], (.80 + k * .16, 1.40, 1.565), None, 24), c, "china")


def lens(at=(0, 0, 0), turn=0.0, sides=8):
    """The great glass of a lighthouse: rings of glass in eight sides round one lamp."""
    parts = []
    for k in range(sides):
        a = np.radians(turn + 360 / sides * k)
        m = rotation(z=np.degrees(a))
        for r in (.07, .13, .19, .25, .31):
            c = np.linspace(0, 2 * np.pi, 41)
            ring = np.stack((r * np.cos(c) * .82, np.full(41, -.46 + r * r * .25), r * np.sin(c) * 1.35), axis=1)
            parts.append(shift(tube(ring, .011, 6, 41), at, m))
        parts.append(shift(tube([(-.19, -.46, -.62), (-.19, -.46, .62)], .012, 8, 4), at, m))
    return join(*parts)


def fence(points, high=1.0, r=.02):
    out = []
    for a, b in zip(points[:-1], points[1:]):
        a, b = np.asarray(a, float), np.asarray(b, float)
        out += [bar(a + (0, 0, z), b + (0, 0, z), r * .8) for z in (high * .5, high)] + [bar(a, a + (0, 0, high), r)]
    return join(*out)


# --- The sea -----------------------------------------------------------------------------------------------------------

def sea(near=1.0, far=60.0, wide=1.2, t=0.0, high=1.0, rows=150, columns=170, seed=1):
    """Water before the camera at the origin; `t` runs 0..1 and ends where it began. Finer near than far."""
    rng = np.random.default_rng(seed)
    y = near * (far / near) ** np.linspace(0, 1, rows)
    x = np.linspace(-1, 1, columns)[None] * (y[:, None] * wide + 1.0)
    y = np.repeat(y[:, None], columns, axis=1)
    z = np.zeros_like(x)
    for k in range(18):
        long = .35 * 1.28 ** k
        a = rng.normal(.4, .7)
        kx, ky = np.sin(a) * 2 * np.pi / long, np.cos(a) * 2 * np.pi / long
        turns = max(1, round(1.6 / np.sqrt(long)))
        z += .012 * long ** .8 * np.sin(kx * x + ky * y + rng.uniform(0, 7) + 2 * np.pi * turns * t) * np.exp(-(y / (long * 46)) ** 2)
    p = np.stack((x, y, z * high), axis=-1)
    return p.reshape(-1, 3), grid(p)
