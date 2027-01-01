"""On the apron, with the aircraft of the game: who gets out of a white one, a car at midnight, and somebody who comes home to stand seven.

Small people and animals are drawn flat over the measured picture, with the same ink; whoever is close to us is somebody from the cast.
"""

import numpy as np

import sets
from acting import Act
from body import rotation
from films import ease, film, glow
from outside import Paper, smooth, tone
from people import rgb

INK = "#16141a"


class Over(Paper):
    """Something to draw on that lies over a picture that is finished already."""

    def __init__(self, size):
        from PIL import Image, ImageDraw
        self.size, self.k = size, 2.0
        self.image = Image.new("RGBA", (size[0] * 2, size[1] * 2), (0, 0, 0, 0))
        self.pen = ImageDraw.Draw(self.image)
        self.move = lambda p: p

    def on(self, img, much=1.0):
        """`much`: how solid it is, for shadows."""
        a = np.asarray(self.image, np.float32) / 255
        h, w = a.shape[0] // 2, a.shape[1] // 2
        a = np.concatenate((a[..., :3] * a[..., 3:], a[..., 3:]), axis=2).reshape(h, 2, w, 2, 4).mean(axis=(1, 3)) * much
        return img * (1 - a[..., 3:]) + a[..., :3]


def ground(color="#8d918c", lines="#e3c65a"):
    sets.put("ground", sets.box((300, 300, .02), (0, 60, -.01)), color, "plain", False)
    sets.put("joints", sets.join(*(sets.box((.05, 130, .002), (x, 45, .001)) for x in np.arange(-60, 61, 7.5)), *(sets.box((130, .05, .002), (0, y, .001)) for y in np.arange(-15, 100, 7.5))), "#6f746f", "plain", False)


def heaven(top, low, at=150, high=70, bend=1.6, clouds=None, seed=1, many=9, middle=None):
    """
    The sky behind everything, from its colour at the top to the one over the ground, with flat clouds if they have a colour. `middle` is
    a colour between the two: blue and orange alone make grey.
    """
    wide, tall = 560, 110
    v = np.linspace(0, 1, tall)[:, None, None]
    u = (1 - v) ** (1 / bend)
    line = rgb(low) + (rgb(top) - rgb(low)) * u
    if middle:
        line = np.where(u < .5, rgb(low) + (rgb(middle) - rgb(low)) * u * 2, rgb(middle) + (rgb(top) - rgb(middle)) * (u * 2 - 1))
    image = np.repeat(line, wide, axis=1)
    if clouds:
        y, x = np.mgrid[:tall, :wide]
        rng = np.random.default_rng(seed)
        for _ in range(many):
            cx, cy, long = rng.uniform(150, 410), rng.uniform(.30, .80) * tall, rng.uniform(16, 46)
            m = np.zeros((tall, wide))
            for a, r in ((-.6, .45), (-.25, .9), (.15, 1.0), (.55, .55)):
                m = np.maximum(m, np.clip(1.5 - np.hypot((x - cx - a * long) / (long * .36), (y - cy + r * 1.2) / (r * 1.9 + .3)) * 1.0, 0, 1))
            m = np.clip(m * 3, 0, 1)[..., None]
            image = image * (1 - m * .8) + rgb(clouds) * m * .8
    c, colors = sets.picture(image, 420, high, (0, at, high / 2 - 1))
    sets.put("sky", c, colors, "window")


def transport(at, turn, door=True, lit=False, low=2.35):
    """The white aircraft of the relief flights on its wheels, with its door open and a few steps under it. Gives the way from a place on it to the world."""
    import story_kit
    at = np.array((*at, low), float)
    sets.flyer(story_kit.drover, at, turn, "plain", True, "drover", lambda x, y, z: (np.abs(y) > 1.55) & (z < -.58) & (x > -2.7) & (x < 3.5))
    q = np.radians(turn)
    way = np.array([(np.cos(q), np.sin(q), 0), (np.sin(q), -np.cos(q), 0), (0, 0, 1)])
    world = lambda p: np.asarray(p, float) @ way + at
    m = way.T
    wheel = lambda p, r, wide: sets.shift(sets.lathe([(0, -wide / 2), (r, -wide / 2), (r, wide / 2), (0, wide / 2)], (0, 0, 0), rotation(x=90), 24), world(p), rotation(z=turn))
    for side in (1, -1):                                                                 # where the wheels are folded away
        sets.put("bulge", sets.shift(sets.soft((6.4, 1.25, 1.15), power=.45), world((.5, 1.85 * side, -1.05)), rotation(z=turn)), "#d4d6d0", "plain")
    legs = [sets.bar(world((x, y, -1.5)), world((x, y, .55 - low)), .09) for x, y in ((8.6, 0), (1.6, 2.1), (1.6, -2.1), (-.6, 2.1), (-.6, -2.1))]
    sets.put("legs", sets.join(*legs), "#5c6468", "metal")
    sets.put("wheels", sets.join(*(wheel((x, y, .55 - low), .55, .34) for x, y in ((8.6, .25), (8.6, -.25), (1.6, 2.3), (1.6, -2.3), (-.6, 2.3), (-.6, -2.3)))), "#23262a", "plain")
    if door:
        for side in (1,):
            sets.put("door", sets.shift(sets.box((1.10, .03, 1.85), (0, 0, 0)), world((-5.62, side * 1.80, .0)), rotation(z=turn)), "#ffcf86" if lit else "#22282c", "lamp" if lit else "plain", False)
            sets.put("frame", sets.join(*(sets.shift(sets.box(size, off), world((-5.62, side * 1.82, .0)), rotation(z=turn)) for size, off in (((1.30, .05, .10), (0, 0, .97)), ((.10, .05, 2.0), (-.60, 0, 0)), ((.10, .05, 2.0), (.60, 0, 0))))), "#b9beb9", "plain", False)
            sets.put("leaf", sets.shift(sets.box((1.05, .06, 1.9)), world((-6.87, side * 1.90, .0)), rotation(z=turn)), "#dfe2dd", "plain", False)
            steps = []
            for k in range(5):
                z = low - .95 - (k + 1) * .235
                steps.append(sets.shift(sets.box((1.15, .30, .05)), world((-5.62, side * (2.02 + k * .30), z - low)), rotation(z=turn)))
            rails = [sets.bar(world((-5.62 + a, side * 1.95, -.95 - .1)), world((-5.62 + a, side * 3.45, .06 - low)), .035) for a in (-.58, .58)]
            sets.put("steps", sets.join(*steps), "#c9a24a", "metal", False)
            sets.put("rails", sets.join(*rails), "#8d7434", "metal")
    return world


# --- Small people ----------------------------------------------------------------------------------------------------------------------------

SKIN = ("#c98d63", "#8a5a3c", "#e0ab80", "#6d452f", "#d79b70")
#        coat       trousers   hat or hair      what it is   what they carry   how tall
LOOKS = [("#7b3f3a", "#2c2a33", "#c9b27c", "scarf", "bundle", .94), ("#3d5467", "#2b3038", "#3a2c22", "cap", "case", 1.04), ("#8a6b2f", "#3a2f2a", "#2c1f1a", "long", "child", .98),
         ("#56704f", "#2d2f2b", "#4a3326", "short", "cage", 1.06), ("#a8502f", "#39424c", "#8f3a3a", "scarf", "baby", .96), ("#54485f", "#26232c", "#b9b6b0", "short", "stick", .97),
         ("#2f6f74", "#2a3138", "#1f1a18", "short", "pack", .80), ("#9a8f78", "#35322e", "#5d4a8a", "scarf", "case", .95)]


def person(p, at, metre, look, step=0.0, way=-1, shade=.72, warm=None):
    """Somebody from afar. `step` turns the legs, one whole round for two steps; `way` is where they look: -1 to the left."""
    coat, legs, top, kind, thing, tall = look
    k = metre / 100 * tall
    skin = SKIN[sum(map(ord, coat)) % len(SKIN)]
    swingy = np.sin(2 * np.pi * step)
    lift = abs(np.cos(2 * np.pi * step)) * 2.2 if step else 0
    dark = lambda c: tone(c) * shade * (.9, .92, 1.0)
    p.move = lambda q: np.asarray(q, float) * (k * way * -1, k) + np.asarray(at, float) + (0, -lift * k)
    pen = 2.0 / 2 * max(metre / 60, .7)
    line = lambda a, c, w: p.line(a, c, w * k)
    small = thing == "pack"
    for side, c in ((-1, dark(legs)), (1, tone(legs))):                                  # legs and shoes
        foot = side * 15 * swingy
        up = max(0, side * np.cos(2 * np.pi * step)) * 5 if step else 0
        line([(-side * 1.5, -78), (foot * .5 - 1, -40), (foot, -6 - up)], INK, 16)
        line([(-side * 1.5, -78), (foot * .5 - 1, -40), (foot, -6 - up)], c, 11.5)
        p.shape([(foot - 11, -1 - up), (foot + 5, -1 - up), (foot + 5, -9 - up), (foot - 5, -9 - up)], "#1b181b")
    if thing == "shirt":                                                                 # no coat: a shirt, and a tie that has had a long day
        p.shape(smooth([(-12, -142), (-15, -112), (-12, -84), (11, -84), (14, -112), (11, -142), (-12, -142)], 30), coat, INK, pen)
        p.shape([(3, -141), (10, -141), (13, -112), (10, -86), (3, -86), (5, -110)], dark(coat))
        p.shape([(-9, -142), (-5, -142), (-6, -108), (-10, -104), (-13, -110)], "#2b3a4a")
        p.line([(-12, -85), (11, -85)], "#1b181b", 4 * k)
    else:
        skirt = 62 if kind == "scarf" or kind == "long" else 74
        p.shape(smooth([(-13, -142), (-19, -110), (-21 - 2 * swingy, -skirt), (20 - 2 * swingy, -skirt), (18, -112), (12, -142), (-13, -142)], 30), coat, INK, pen)
        p.shape([(4, -141), (11, -141), (17, -112), (19 - 2 * swingy, -skirt - 1), (8 - 2 * swingy, -skirt - 1), (6, -110)], dark(coat))
    if thing in ("bundle", "baby"):
        c = "#d9c9a5" if thing == "bundle" else "#e9dfd0"
        p.round((-14, -110), (19, 13) if thing == "bundle" else (16, 9), c, INK, pen, -12)
        if thing == "baby":
            p.round((-25, -113), 6.5, skin, INK, pen)
        line([(2, -132), (-4, -112), (-20, -104)], INK, 13)
        line([(2, -132), (-4, -112), (-20, -104)], coat, 9)
    else:
        hand = np.array((-12 - 9 * swingy, -80)) if thing not in ("case", "cage", "child") else np.array((-9 - 3 * swingy, -78))
        line([(0, -133), (-6 - 4 * swingy, -106), hand], INK, 13)
        line([(0, -133), (-6 - 4 * swingy, -106), hand], dark(coat) * 1.12, 9)
        p.round(hand, 4.2, skin, INK, pen)
        if thing == "case":
            p.shape([hand + (-22, 4), hand + (20, 4), hand + (20, 32), hand + (-22, 32)], "#6a4428", INK, pen)
            p.line([hand + (-22, 14), hand + (20, 14)], "#c9a24a", 2.2 * k)
        elif thing == "cage":
            p.shape(smooth([hand + (-13, 36), hand + (-14, 14), hand + (0, 3), hand + (14, 14), hand + (13, 36)], 20), "#3c4a4f", INK, pen)
            for a in (-7, 0, 7):
                p.line([hand + (a, 6), hand + (a, 36)], "#d8b45a", 1.5 * k)
            p.round(hand + (2, 27), (6, 5), "#f3bd12")
        elif thing == "child":
            c = hand + (-9, 0)
            for side in (-1, 1):
                line([c + (side * 2, 36), c + (side * 6 * swingy, 75)], INK, 11)
                line([c + (side * 2, 36), c + (side * 6 * swingy, 75)], "#31404a", 7)
            bright = ("#c9463a", "#d9a441", "#3f8f8a", "#7a5aa0")[sum(map(ord, coat)) // 3 % 4]
            p.shape(smooth([c + (-8, 0), c + (-13, 42), c + (13, 42), c + (8, 0), c + (-8, 0)], 20), bright, INK, pen)
            line([c + (4, 6), hand], INK, 8)
            line([c + (4, 6), hand], bright, 5)
            p.round(c + (0, -12), 11.5, skin, INK, pen)
            p.shape(smooth([c + (-11, -14), c + (0, -25), c + (12, -12), c + (4, -16), c + (-11, -14)], 20), "#2b1c16")
        elif thing == "stick":
            p.line([hand, (hand[0] - 7, -1)], INK, 5.0 * k)
            p.line([hand, (hand[0] - 7, -1)], "#a5794c", 2.4 * k)
        elif thing == "pack":
            p.round((15, -118), (12, 17), "#c9762e", INK, pen)
    head = np.array((-2.0, -156.0))
    p.shape([head + (-4, 8), head + (5, 8), head + (6, 18), head + (-6, 18)], skin)
    p.round(head, (10.5, 12.5), skin, INK, pen)
    p.shape([head + (-10, 1), head + (-14, 4), head + (-9, 6)], skin, INK, pen * .8)
    if kind == "scarf":
        p.shape(smooth([head + (-7, -11), head + (4, -15), head + (14, -4), head + (14, 14), head + (2, 17), head + (1, 4), head + (-7, -11)], 30), top, INK, pen)
    elif kind == "cap":
        p.shape(smooth([head + (-12, -6), head + (-4, -15), head + (9, -12), head + (12, -3), head + (-12, -6)], 24), top, INK, pen)
        p.line([head + (-17, -4), head + (-4, -6)], INK, 4 * k)
    elif kind == "long":
        p.shape(smooth([head + (-9, -9), head + (2, -16), head + (13, -6), head + (15, 18), head + (4, 16), head + (3, -2), head + (-9, -9)], 30), top, INK, pen)
    else:
        p.shape(smooth([head + (-10, -7), head + (1, -15), head + (12, -5), head + (11, 5), head + (4, -3), head + (-10, -7)], 24), top, INK, pen)
    p.at(None)


def goat(p, at, metre, way=-1, step=0.0, color="#e8e2d4", chew=None, glove=0.0, seed=0, look=0.0):
    """A goat. With `chew` (seconds) it works on a glove, of which the share `glove` is still to be seen."""
    k = metre / 100
    p.move = lambda q: np.asarray(q, float) * (k * way * -1, k) + np.asarray(at, float)
    pen = 2.0 / 2 * max(metre / 60, .7)
    dark = tone(color) * (.60, .62, .72)
    a = 2 * np.pi * step
    for x, off, c in ((-25, .0, dark), (20, .5, dark), (-20, .5, tone(color)), (26, .0, tone(color))):
        b = 9 * np.sin(a + 2 * np.pi * off) if step else 0
        up = max(0, np.cos(a + 2 * np.pi * off)) * 5 if step else 0
        leg = [(x, -38), (x + b * .4 + 1, -20), (x + b, -3 - up)]
        p.line(leg, INK, 10.5 * k)
        p.line(leg, c, 7 * k)
        p.line([(x + b - 2, -2 - up), (x + b + 2, -2 - up)], INK, 8 * k)
    nod = (0 if chew is None else 1.2 * np.sin(2 * np.pi * chew * 2)) - 9 * look
    p.shape(smooth([(-36, -62), (-10, -66), (20, -67), (36, -62), (37, -46), (24, -34), (0, -30), (-26, -33), (-37, -46), (-36, -62)], 50), color, INK, pen)
    p.shape(smooth([(-34, -44), (-26, -34), (0, -31), (24, -35), (36, -46), (20, -40), (-10, -38), (-34, -44)], 40), dark)
    p.shape(smooth([(36, -62), (46, -72), (43, -60), (37, -54), (36, -62)], 16), color, INK, pen)           # the tail
    for x, y in ((8, -60), (16, -50), (-4, -52)):
        p.round((x + seed * 3, y), (7, 5), tone("#8a5a3c") if seed else tone(color) * .93)
    head = np.array((-55.0, -88.0 + nod))
    p.shape([(-26, -64), (-38, -46), (head[0] + 2, head[1] + 12), (head[0] + 15, head[1] - 4)], color, INK, pen)
    p.shape([(-27, -62), (-37, -48), (head[0] + 3, head[1] + 9), (head[0] + 13, head[1] - 2)], color)
    for off in (0, 6):
        p.line(smooth([head + (8 + off, -9), head + (12 + off, -24), head + (23 + off, -32)], 14), INK, 6.5 * k)
        p.line(smooth([head + (8 + off, -9), head + (12 + off, -24), head + (23 + off, -32)], 14), "#8d8574", 3.6 * k)
    jaw = 0 if chew is None else 2.4 * np.sin(2 * np.pi * chew * 2)
    if glove > 0:
        g = head + (-17, 8 + jaw * .4)
        fall = np.array((2.5 * np.sin(2 * np.pi * (chew or 0) * 2 + .6), 0))
        long = 12 + 26 * glove
        p.shape(smooth([g + (-7, -2), g + (-10, long * .5) + fall * .5, g + (-9, long) + fall, g + (9, long) + fall, g + (10, long * .5) + fall * .5, g + (7, -2), g + (-7, -2)], 30), "#7a4a26", INK, pen)
        for q in (-7, -1.5, 4, 9):
            f = g + fall + (q - 1, long - 3)
            p.line([f, f + (q * .18 + fall[0] * .4, 13)], INK, 8 * k)
            p.line([f, f + (q * .18 + fall[0] * .4, 13)], "#7a4a26", 4.6 * k)
        p.line([g + (-9, long * .42) + fall * .4, g + (9, long * .42) + fall * .4], "#c99a5f", 2.4 * k)
    p.shape(smooth([head + (12, -10), head + (-4, -11), head + (-20, 2), head + (-21, 9), head + (-10, 12 + jaw), head + (6, 10), head + (14, 2), head + (12, -10)], 40), color, INK, pen)
    p.line([head + (-20, 7 + jaw * .5), head + (-9, 7 + jaw * .6)], INK, 2 * k)
    p.shape(smooth([head + (-8, 11 + jaw), head + (-6, 26 + jaw), head + (-1, 11 + jaw)], 14), dark, INK, pen * .8)     # the beard
    p.shape(smooth([head + (9, -6), head + (24, -4), head + (28, 3), head + (16, 3), head + (9, -6)], 20), dark, INK, pen)
    p.round(head + (0, -4), 2.6, INK)
    p.round(head + (-.6, -4.8), .9, "#ffffff")
    p.at(None)


def drop_shadow(p, feet, metre, tall=1.7, slant=(.95, -.16), wide=.22):
    """What lies on the ground behind somebody who stands in the low sun."""
    a = np.asarray(feet, float)
    b = a + np.asarray(slant) * metre * tall
    side = np.array((0, metre * wide * .5))
    p.shape(smooth([a - side * .6, (a + b) / 2 - side, b - side * .5, b + side * .5, (a + b) / 2 + side * .8, a + side * .8, a - side * .6], 30), INK)


def arrived(before):
    """`before`: with the seconds in which the last of ninety people climb down; otherwise they have all got out."""
    def make(s):
        turn = -9
        ground()
        sets.put("hall", sets.join(sets.box((34, 16, 9.5), (-46, 82, 4.75)), sets.box((30, 16, 8), (-8, 92, 4.0))), "#7d8a8c", "plain", False)
        sets.put("roofs", sets.join(sets.box((35, 17, 1.0), (-46, 82, 10)), sets.box((31, 17, .9), (-8, 92, 8.4))), "#3f7f86", "plain", False)
        sets.put("gates", sets.join(*(sets.box((6.6, .2, 7), (-58 + 8 * k, 73.8, 3.5)) for k in range(4))), "#59656a", "plain", False)
        sets.put("hills", sets.join(*(sets.ball((x, 135, -2), (w, 6, h), 16, 40) for x, w, h in ((-90, 60, 15), (-20, 70, 11), (60, 66, 17), (120, 50, 12)))), "#8e8f9c", "plain")
        heaven("#6f9dba", "#f6cf98", clouds="#fbe3bd")
        world = transport((6.6, 22.5), turn)
        s.camera((-1.0, -2.2, 2.55), (-.7, 20, .15), 24)
        s.sun("key", (.62, .55, -.46), 5.5)
        s.light("fill", (0, -12, 14), (0, 20, 0), 9000, shadow=False)
        s.light("rim", (-26, 40, 9), (4, 22, 3), 9000, shadow=False)
        s.look = type(s.look)(line=1.6 * s.small, exposure=1.0, key_color=(1.0, .88, .68), accent=(1.0, .78, .46), accent_power=.55, shadow=(.24, .25, .36), fill=(.46, .54, .72), fill_power=.55)
        sill = world((-5.62, 1.9, -.95))
        foot = world((-5.62, 3.6, -2.35))

        def along(path, d):
            """A place on a way, and whether it ends there."""
            far = np.concatenate(([0], np.cumsum([np.linalg.norm(np.subtract(b, a)) for a, b in zip(path, path[1:])])))
            return np.array([np.interp(d, far, [q[i] for q in path]) for i in range(3)]), d >= far[-1]
        rng = np.random.default_rng(12)
        # Those who are out already stand together and wait. From back to front, so that nobody in front is covered.
        crowd = sorted(((rng.uniform(-14.5, -5.0), rng.uniform(13.5, 24.0), int(rng.integers(0, len(LOOKS))), rng.uniform(0, 1), rng.choice((-1, 1))) for _ in range(46)), key=lambda c: -c[1])
        crowd = [(x, y, *rest) for x, y, *rest in crowd if x < -5.4 - (24 - y) * .12]
        coats, tops = ("#7b3f3a", "#3d5467", "#8a6b2f", "#56704f", "#a8502f", "#54485f", "#2f6f74", "#9a8f78", "#6b4a3a", "#46586a"), ("#c9b27c", "#3a2c22", "#8f3a3a", "#b9b6b0", "#5d4a8a", "#2b1c16", "#47714f")
        pick = lambda v: v[int(rng.integers(0, len(v)))]
        people = [(pick(coats), pick(("#2c2a33", "#3a2f2a", "#39424c")), pick(tops), *pick((("scarf", "bundle"), ("scarf", "case"), ("cap", "case"), ("cap", "stick"), ("long", "child"), ("long", "baby"), ("short", "stick"), ("short", "pack"), ("short", "case"), ("cap", "none"), ("scarf", "none"))),
                   float(rng.uniform(.90, 1.06))) for _ in crowd]
        people = [(*v[:5], .80) if v[4] == "pack" else v for v in people]
        last = [(-3.0, 0, (-7.7, 13.0, 0)), (-1.5, 1, (-5.7, 15.4, 0)), (.0, 2, (-6.3, 12.2, 0)), (1.5, 3, (-4.7, 17.2, 0))]      # when they come out, who it is, where they stop
        near = np.array((-.35, 9.3, 0))                                                 # where the goat stops, closer to us
        second = np.array((-4.1, 11.6, 0))

        def at(t):
            shadows, p = Over(s.size), Over(s.size)
            see = lambda q: s.spot([q])[0]
            things = []
            for who, (x, y, _, when, side) in zip(people, crowd):
                things.append((y, (x, y, 0), who, 0.0, side, 1 + .012 * np.sin(2 * np.pi * (t / 4 + when))))
            now = t if before else 99.0
            for start, n, goal in last:
                if now > start:
                    q, there = along([sill, foot, goal], (now - start) * 1.5)
                    things.append((q[1], q, LOOKS[n], 0.0 if there else t * 1.05 + n * .3, -1, 1.0))
            goats = []
            for start, goal, k in ((3.7, near, 0), (4.5, second, 1)):
                if now > start:
                    q, there = along([sill, foot, goal], (now - start) * 3.9)
                    goats.append((q[1], q, k, 0.0 if there else t * 2.1 + k * .4))
            for y, q, n, step, side, tall in things:
                f = see(q)
                if q[2] < .05:
                    drop_shadow(shadows, f[:2], f[2])
            for y, q, k, step in goats:
                f = see(q)
                if q[2] < .05:
                    drop_shadow(shadows, f[:2], f[2], 1.0, (.95, -.16), .30)
            for y, q, n, step, side, tall in sorted(things + [(g[0], g, None, 0, 0, 0) for g in goats], key=lambda v: -v[0]):
                if n is None:
                    _, where, k, step = q
                    f = see(where)
                    goat(p, f[:2], f[2], -1 if step else (1 if k else -1), step, "#e8e2d4" if k == 0 else "#a58a6a", chew=t if k == 0 and not step else None, glove=(.62 + .38 * (not step)) if k == 0 and not step else 0, seed=k, look=.5 + .5 * np.sin(2 * np.pi * t / 4) if k and not step else 0)
                else:
                    f = see(q)
                    person(p, f[:2], f[2] * tall, n, step, side)
            s.after = [lambda img: shadows.on(img, .34), p.on]
        return at
    return make


# --- By night ----------------------------------------------------------------------------------------------------------------------------------

def stars(s, t, many=150, seed=4, low=.55):
    """Over the sky, where nothing stands before it. `low`: how far down they reach."""
    rng = np.random.default_rng(seed)
    dots = np.stack((rng.uniform(0, 1, many), rng.uniform(0, low, many), rng.uniform(.25, 1, many) ** 2, rng.uniform(0, 1, many), rng.integers(1, 4, many)), axis=1)
    sky = s.mask(10)

    def lay(img):
        p = Over(s.size)
        for x, y, much, when, often in dots:
            v = much * (.75 + .25 * np.sin(2 * np.pi * (t / 4 * often + when)))
            p.round((x * s.size[0], y * s.size[1]), (.7 + .9 * much) * s.small, np.array((.90, .95, 1.0)) * (.35 + .65 * v))
        m = sky()[..., None]
        return img * (1 - m) + p.on(img) * m
    return lay


def puffs(t, period, at, size, color, much=.34, drift=(-1.0, -.35), many=7):
    """What comes out of an exhaust in the cold: small clouds that grow, wander off and are gone."""
    def lay(img):
        h, w = img.shape[:2]
        y, x = np.mgrid[:h, :w].astype(np.float32)
        total = np.zeros((h, w), np.float32)
        for k in range(many):
            u = (t / period + k / many) % 1
            q = np.asarray(at[:2], float) + np.array(drift) * size * 2.6 * u ** .8 + np.array((0, .10 * size * np.sin(k * 2.4)))
            r = size * (.10 + .42 * u)
            total = np.maximum(total, np.exp(-(((x - q[0]) ** 2 + ((y - q[1]) * 1.35) ** 2) / r ** 2)) * np.sin(np.pi * min(u * 1.15, 1)) ** .8)
        from ink import screen, step
        a = np.clip(total * .6 + step(total + screen((h, w), 6.0) * .25, .45, .12) * .4, 0, 1) * much
        return img * (1 - a[..., None]) + np.array(color) * a[..., None]
    return lay


def saloon(color="#2b333a"):
    """A dark car, its nose to the right: made round the middle between its wheels. Nobody would remember it."""
    with sets.Group() as g:
        side = [(-2.18, .40), (-2.22, .72), (-2.05, .92), (-1.55, .97), (-1.02, 1.38), (-.10, 1.43), (.48, 1.36), (1.02, .98), (1.95, .86), (2.16, .70), (2.20, .40)]
        across = ((-.84, .93), (-.88, 1.0), (.88, 1.0), (.84, .93))
        p = np.array([[(x * (1 if k in (1, 2) else .985), y * (1 - .22 * max(z - .95, 0) / .45), .40 + (z - .40) * f) for x, z in side] for k, (y, f) in enumerate(across)])
        sets.put("body", (p.reshape(-1, 3), sets.grid(p)[:, ::-1]), color, "shiny", False)
        for y in (-.845, .845):                                                          # its sides are flat
            q = np.array([(x, y * (1 - .22 * max(z - .95, 0) / .45), z) for x, z in side])
            n = len(q)
            fan = [(0, i, i + 1, i + 1) for i in range(1, n - 1)]
            sets.put("side", (q, np.array(fan)), color, "shiny", False)
            glass = np.array([(-1.28, .99), (-.96, 1.31), (-.12, 1.36), (-.12, .99)]), np.array([(-.02, .99), (-.02, 1.36), (.42, 1.30), (.80, .99)])
            for g4 in glass:
                sets.put("window", (np.array([(x, y * 1.012 * (1 - .22 * max(z - .95, 0) / .45), z) for x, z in g4]), np.array([(0, 1, 2, 3)])), "#10161b", "shiny", False)
            sets.put("arches", sets.join(*(sets.shift(sets.disc(.40), (x, y * 1.006, .36), rotation(x=90)) for x in (-1.38, 1.38))), "#0c0e11", "plain", False)
        sets.put("wheels", sets.join(*(sets.shift(sets.lathe([(0, -.1), (.33, -.1), (.33, .1), (0, .1)], (0, 0, 0), None, 24), (x, y, .33), rotation(x=90)) for x in (-1.38, 1.38) for y in (-.78, .78))), "#15171a", "plain")
        sets.put("hubs", sets.join(*(sets.shift(sets.lathe([(0, -.11), (.17, -.11), (.17, .11), (0, .11)], (0, 0, 0), None, 20), (x, y, .33), rotation(x=90)) for x in (-1.38, 1.38) for y in (-.79, .79))), "#9aa3a8", "metal")
        sets.put("bumpers", sets.join(sets.box((.12, 1.72, .13), (2.22, 0, .47)), sets.box((.12, 1.72, .13), (-2.22, 0, .47))), "#8b9499", "metal", False)
        sets.put("lamps", sets.join(*(sets.ball((2.13, y, .71), (.07, .13, .085), 12, 18) for y in (-.62, .62))), "#fff0c0", "lamp")
        sets.put("tail lamps", sets.join(*(sets.ball((-2.19, y, .76), (.04, .16, .07), 10, 14) for y in (-.62, .62))), "#e0341f", "flame")
    return g


def beam(a, b, wide, much, color=(1.0, .90, .66)):
    """The light of a headlamp in the damp air, from `a` to `b` in the picture."""
    a, b = np.asarray(a[:2], float), np.asarray(b[:2], float)

    def lay(img):
        h, w = img.shape[:2]
        y, x = np.mgrid[:h, :w].astype(np.float32)
        d = b - a
        long = np.hypot(*d)
        u = ((x - a[0]) * d[0] + (y - a[1]) * d[1]) / long ** 2
        off = np.abs((x - a[0]) * d[1] - (y - a[1]) * d[0]) / long
        v = np.clip(1 - off / (wide[0] + (wide[1] - wide[0]) * np.clip(u, 0, 1)), 0, 1) ** .8 * np.clip(1 - u, 0, 1) ** 1.3 * (u > 0) * much
        return img + (1 - np.clip(img, 0, 1)) * v[..., None] * np.array(color)
    return lay


def night(white=True):
    """
    Shortly before midnight: a car with its engine running on one side, a white aircraft with a light in its door on the other. Or nine in the
    evening: a car comes, its lights go out, and somebody gets out.
    """
    def make(s):
        ground("#7c8288")
        sets.put("hall", sets.join(sets.box((34, 16, 9.5), (-46, 82, 4.75)), sets.box((30, 16, 8), (-8, 92, 4.0))), "#6a7682", "plain", False)
        sets.put("gates", sets.join(*(sets.box((6.6, .2, 7), (-58 + 8 * k, 73.8, 3.5)) for k in range(4))), "#4d5862", "plain", False)
        heaven(*(("#070c1c", "#2b3b64") if white else ("#080d1f", "#36446f")), bend=1.1, clouds=None if white else "#3a4670", seed=6)
        q = (-4.6, 11.4, 0)
        g = saloon()
        s.camera((-1.0, -2.2, 2.55), (-.7, 20, .15), 24)
        front = lambda x: np.array((x + 2.2, q[1] + .55, .71))
        if white:
            world = transport((7.6, 24.5), -9, lit=True)
            g.place(q, rotation(z=14))
            sill = world((-5.62, 1.7, .2))
            s.light("key", sill + (0, -.6, .5), sill + (-.4, -8, -2.6), 900, spot=95, soft=.5)
            nose = np.array(q) + rotation(z=14) @ np.array((2.25, 0, .71))
            s.light("key", nose + (0, 0, .05), nose + rotation(z=14) @ np.array((9, 0, -.95)), 1500, spot=52, soft=.6)
            s.light("rim", (-40, 64, 12), (0, 16, 1), 26000, shadow=False)
            s.light("rim", (20, 44, 12), (6, 22, 3), 30000, shadow=False)
        else:
            lit = [(x, z) for z in (2.6, 5.4) for x in (-19, -15.6, -12.2, -4.6, -1.2, 2.2) if (x, z) not in ((-15.6, 5.4), (-1.2, 2.6))]           # somebody is still up
            sets.put("lit", sets.join(*(sets.box((1.5, .1, 1.1), (x, 83.9, z)) for x, z in lit)), "#e8c583", "window", False)
            s.light("rim", (-30, 60, 14), (0, 16, 1), 30000, shadow=False)
            s.light("rim", (26, 60, 9), (0, 12, 1), 26000, shadow=False)
            g.place(q)
            ahead = s.light("key", front(q[0]), front(q[0]) + (9, 0, -.95), 1500, spot=52, soft=.6, shadow=False)
        s.light("rim", (q[0] - 2, q[1] + 7.5, 5.5), (q[0], q[1], .9), 2600, shadow=False)      # the edges of a dark car
        s.light("rim", (q[0] + 7, q[1] + 5.5, 3.0), (q[0], q[1], .9), 1100, shadow=False)
        s.light("fill", (0, -12, 14), (0, 20, 0), 15000, shadow=False)
        s.look = type(s.look)(line=1.6 * s.small, exposure=1.0, key_color=(1.0, .84, .58), accent=(.42, .58, .92), accent_power=.5, shadow=(.10, .12, .21), fill=(.30, .40, .68), fill_power=.62)
        s.dark = .42
        who = ("#3a4a5c", "#23262e", "#22262e", "cap", "none", 1.04)
        cross = ("#d9dcd8", "#39414a", "#2a2220", "short", "shirt", 1.06)

        def at(t):
            s.after = [stars(s, t, 150 if white else 110, low=.4 if white else .18)]
            p, see = Over(s.size), lambda v: s.spot([v])[0]
            shake = .006 * np.sin(2 * np.pi * t * 6)                                      # its engine is running
            if white:
                stands = world((-4.3, 3.9, -2.35))
                f = see(stands)
                person(p, f[:2], f[2], who, 0, -1, .55)
                tail = np.array(q) + rotation(z=14) @ np.array((-2.3, -.5, .30))
                a = see(nose)
                s.after += [beam(a, see(nose + rotation(z=14) @ np.array((9, 0, -.9))), (8 * s.small, 120 * s.small), .34), glow(a, 62 * s.small, (1.0, .88, .58), .75),
                            glow(see(sill + (0, -.2, 0)), 150 * s.small, (1.0, .74, .38), .55), p.on]
                s.after.append(puffs(t, 2, see(tail), 74 * s.small, (.55, .62, .78)))
                return
            come = 1 - (1 - min(t / 3.4, 1)) ** 2
            x = q[0] - 13.5 * (1 - come)
            dip = -1.1 * np.exp(-((t - 3.35) / .22) ** 2)
            g.place((x, q[1], 0), rotation(y=-dip))
            s.others[ahead][1], s.others[ahead][2] = front(x), front(x) + (9, 0, -.95)
            on = 1 - ease(t, 4.3, 4.45)
            s.others[ahead][3] = 1500 * on
            s.emit = {9: .25 + .75 * on, 11: .35 + .65 * (on if t < 3.0 else max(on, .0))}
            if on:
                a = see(front(x))
                s.after += [beam(a, see(front(x) + (9, 0, -.9)), (8 * s.small, 120 * s.small), .34 * on), glow(a, 62 * s.small, (1.0, .88, .58), .75 * on)]
            # He gets out on the other side and comes round in front of it.
            out = ease(t, 5.0, 5.5)
            if out:
                walk = np.clip((t - 5.5) / 2.3, 0, 1)
                path = [np.array((q[0] + .2, q[1] + 1.35, 0)), np.array((q[0] + 3.3, q[1] + 1.1, 0)), np.array((q[0] + 4.0, q[1] - .6, 0))]
                w = np.array([np.interp(walk * 2, (0, 1.3, 2), [v[i] for v in path]) for i in range(3)])
                f = see(w + (0, 0, -.45 * (1 - out)))
                person(p, f[:2], f[2], cross, (t * 1.05 if 0 < walk < 1 else 0), -1 if walk >= 1 else 1, .60)
                open_there = s.where(lambda place: place[..., 1] > w[1])

                def lay(img):
                    m = open_there()[..., None]
                    return img * (1 - m) + p.on(img) * m
                s.after.append(lay)
        return at
    return make


# --- Stand seven -------------------------------------------------------------------------------------------------------------------------------

def wheels(world, turn, places, low):
    """Legs with wheels: places are (forward, right, radius, where the leg begins)."""
    roll = lambda p, r, wide: sets.shift(sets.lathe([(0, -wide / 2), (r, -wide / 2), (r, wide / 2), (0, wide / 2)], (0, 0, 0), rotation(x=90), 24), world(p), rotation(z=turn))
    sets.put("legs", sets.join(*(sets.bar(world((x, y * .8, top)), world((x, y, r - low)), .065) for x, y, r, top in places)), "#8b9499", "metal")
    sets.put("wheels", sets.join(*(roll((x, y + side, r - low), r, .17) for x, y, r, top in places for side in ((-.13, .13) if not y else (0,)))), "#1a1c1f", "plain")


def broomstick(hair="#cbb489", head="#c4452d"):
    with sets.Group() as g:
        sets.put("stick", sets.bar((0, 0, .10), (0, 0, 1.45), .013), "#b98d56", "plain")
        sets.put("head", sets.box((.34, .06, .05), (0, 0, .105)), head, "plain", False)
        sets.put("hair", sets.join(*(sets.bar((x, y, .09), (x * 1.12, y * 1.6, -.002), .006, 5) for x in np.linspace(-.155, .155, 13) for y in (-.018, .018))), hair, "plain")
    return g


@film(14, loop=10)
def aside(s):
    """Dawn. A black aircraft comes home to a stand that has been swept for seven years."""
    import story_kit
    from acting import unit
    from scenes import blink, mood
    sets.put("ground", sets.box((160, 160, .02), (0, 50, -.01)), "#7d8486", "plain", False)
    line = [sets.box((.20, 15, .004), (x, 7.6, .003)) for x in (-6.2, 6.2)] + [sets.box((12.6, .20, .004), (0, .2, .003))]
    line += [sets.box((1.5, .30, .004), (-.05, 3.25, .004)), sets.shift(sets.box((.30, 2.5, .004)), (.22, 2.05, .004), rotation(z=-18))]
    sets.put("paint", sets.join(*line), "#e3c65a", "plain", False)
    sets.put("hangar", sets.join(sets.box((30, 8, 6.4), (17, 47, 3.2)), sets.box((14, 7, 4.2), (-27, 46, 2.1))), "#4f5d68", "plain", False)
    sets.put("gate", sets.join(*(sets.box((3.6, .1, 5.0), (x, 42.9, 2.5)) for x in (7, 11, 15, 19, 23))), "#3b4852", "plain", False)
    heaven("#41649a", "#ffc48c", bend=1.25, clouds="#f09a7c", seed=9, many=12, middle="#c99bb0")
    # What stands beside it: a box with tools, and the second broom.
    box = np.array((-4.6, 3.3, 0))
    sets.put("locker", sets.join(sets.box((.95, .55, 1.02), box + (0, 0, .51)), sets.box((1.0, .60, .05), box + (0, 0, 1.045))), "#a8442f", "shiny", False)
    sets.put("drawers", sets.join(*(sets.box((.84, .02, .012), box + (0, -.285, z)) for z in (.25, .50, .75))), "#5d2419", "plain", False)
    second = broomstick("#d8c79c", "#2f6b66")
    second.place(box + (.90, -.52, 0), rotation(y=-17, x=-9))
    # The aircraft: nose to us, on its wheels.
    low, turn = 1.62, -90
    ahead = np.array((.15, 9.6, low))                                              # where it stops; its nose is 8.8 m nearer
    with sets.Group() as g:
        sets.flyer(story_kit.wraith, (0, 0, 0), turn, "shiny", False, "wraith")
        way = np.array([(0, -1, 0), (-1, 0, 0), (0, 0, 1)], float)
        own = lambda p: np.asarray(p, float) @ way
        wheels(own, turn, [(5.2, 0, .26, -.2), (-1.6, 1.5, .33, -.1), (-1.6, -1.5, .33, -.1)], low)
        sets.put("lamp", sets.ball(own((5.35, 0, -.75)), (.10, .07, .10), 12, 18), "#fff3d0", "lamp")
    s.camera((.4, -6.6, 1.35), (.1, 6, .74), 27)
    s.sun("key", (.78, .42, -.30), 3.6)
    with sets.Group() as oil:
        sets.put("oil", sets.shift(sets.disc(.42), (.10, 8.4, .004), np.diag((1.0, 1.25, 1.0))), "#1c1d22", "plain", False)
    s.light("rim", (-16, 30, 8), (0, 8, 2), 5200, shadow=False)
    s.light("rim", (15, 26, 6), (0, 8, 2), 3600, shadow=False)
    s.light("fill", (0, -12, 9), (0, 8, 0), 3600, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=1.0, key_color=(1.0, .80, .60), accent=(1.0, .66, .44), accent_power=.6, shadow=(.19, .21, .33), fill=(.42, .50, .74), fill_power=.6)
    p = s.who("ruth")
    stick = broomstick()
    cut = 4.0
    stops = cut + 5.4

    def at(t):
        v = np.clip((t - cut) / (stops - cut), 0, 1)
        come = 1 - (1 - v) ** 1.9                                                    # it gets slower and slower
        far = 21 * (1 - come)
        nod = 0 if t < stops - .1 else .9 * np.exp(-(t - stops) * 5.5) * np.sin((t - stops) * 9)          # over before the part that goes round
        here = t >= cut
        g.hide(not here)
        g.place(ahead + (0, far if here else 60, 0), rotation(x=nod))
        lamp = s.spot([ahead + (0, far, 0) + np.array(own((5.5, 0, -.75)))])[0]
        on = 1 - ease(t, stops + .35, stops + .55)
        s.emit = {9: .25 + .75 * on}
        s.after = [glow(lamp, max(lamp[2], 20) * 1.1, (1.0, .92, .70), .8 * on)] if here and on else []
        oil.hide(t < stops + .55)
        fall = (t - stops) % 2 - 1.2
        if t > stops + .55 and 0 < fall < .5:                                         # one drop every two seconds
            p_ = Over(s.size)
            a, b = (s.spot([(.10, 8.4, 1.26 - 4.9 * f ** 2)])[0] for f in (max(fall - .05, 0), fall))
            p_.line([a[:2], b[:2] + (0, 1)], "#101014", max(.035 * a[2], 2 * s.small))
            s.after.append(p_.on)
        if t < cut:
            a = 2 * np.pi * t / 2
            reach, lift = .24 * np.sin(a), .05 * max(np.cos(a), 0)
            low_, high = np.array((-.58 - reach, .70, lift)), np.array((-.02 - reach * .10, 1.13, 1.18))
            up = unit(high - low_)
            side = unit(np.cross((0, 1.0, 0), up))
            off = np.array((.35, .35, 0))
            stick.place(low_ + off, np.stack((side, np.cross(up, side), up), axis=1))
            q = Act(p, mood("ruth", "hard", press=.3)).stand((.10 + off[0], 1.40 + off[1]), -28 + 4 * np.sin(a)).lean(20, turn=5 + 5 * np.sin(a))
            q.turns["upperleg01.L"], q.turns["upperleg01.R"] = rotation(y=7, x=-9), rotation(y=-7, x=5)
            q.turns["lowerleg01.L"], q.turns["lowerleg01.R"] = rotation(x=9), rotation(x=5)
            q.grip("L", high + off, up, (-.80, -.45, -.10), .013, elbow=(.8, .2, -.4)).grip("R", high + off - up * .24, up, (-.47, -.88, 0), .013, elbow=(.2, 1, -.4))
            q.look((-.8, .2, .2), eyes=.3).do()
            return
        # Aside. The broom stands beside her like a guard's.
        feet = np.array((-2.35, .9, 0))
        nose = ahead + (0, far - 7.5, .1)
        hold = feet + (.36, -.18, 0)
        stick.place(hold, rotation(z=20))
        b = .004 * np.sin(2 * np.pi * (t - cut) / 4)
        q = Act(p, mood("ruth", "hard" if t < stops + .4 else "sad", blink=blink(t, 5.6, 8.3, 11.2, 12.9))).stand(feet[:2], 72, floor=b).lean(2)
        q.grip("L", hold + (0, 0, 1.16), (0, 0, 1.0), (.75, -.10, .0), .013, elbow=(.6, .5, -.7)).hang("R")
        q.look(nose, eyes=.35).do()
    return at


film(4, name="midnight", stage=True)(night())
film(12, loop=8, name="car", stage=True)(night(False))
film(13, loop=9, name="arrival", stage=True)(arrived(True))
film(4, name="arrived", stage=True)(arrived(False))


# --- Behind the steel door -------------------------------------------------------------------------------------------------------------------

def photograph(s, seed=5):
    """What the camera under the aircraft makes of a picture: less colour, and a grain that stays where it is."""
    w, h = s.size
    rng = np.random.default_rng(seed)
    grain = np.repeat(np.repeat(rng.normal(0, 1, (h // 2 + 1, w // 2 + 1)), 2, 0), 2, 1)[:h, :w, None].astype(np.float32)

    def develop(img):
        grey = img.mean(axis=2, keepdims=True)
        return np.clip((img * .55 + grey * np.array((1.04, 1.0, .90)) * .45 - .5) * 1.10 + .52 + grain * .022, 0, 1)
    return develop


@film(6.5, loop=4.5)
def behind(s):
    """A steel door that is almost shut, and what stands behind it: white, with all its windows dark."""
    ground("#6d716d", "#8a8456")
    world = transport((.0, 15), 0, door=False)
    gap = 3.9
    for side in (-1, 1):
        sets.put("leaf", sets.box((30, .5, 11), (side * (gap + 15), 0, 5.5)), "#7b858a", "plain", False)
        sets.put("ribs", sets.join(*(sets.box((.16, .12, 11), (side * (gap + .25 + k * 1.5), -.30, 5.5)) for k in range(14)), *(sets.box((30, .12, .18), (side * (gap + 15), -.30, z)) for z in (.5, 3.6, 7.0, 10.4))), "#626c70", "plain", False)
        sets.put("warning", sets.join(*(sets.shift(sets.box((.42, .02, .13)), (side * (gap + .36), -.30, z), rotation(y=35 * side)) for z in np.arange(.4, 6.5, .46))), "#d9a62c", "plain", False)
    sets.put("lintel", sets.box((70, 1.2, 6), (0, .6, 13.6)), "#525b5f", "plain", False)
    sets.put("back", sets.box((70, .3, 20), (0, 34, 10)), "#39424a", "plain", False)
    sets.put("beams", sets.join(*(sets.box((.5, .5, 20), (x, 33.6, 10)) for x in np.arange(-30, 31, 6))), "#2e363d", "plain", False)
    s.sun("key", (.34, 1.0, -.42), 4.6)
    s.light("key", (0, 6, 9), (0, 15, 3), 900, shadow=False)
    s.light("fill", (0, -16, 6), (0, 10, 3), 2600, shadow=False)
    s.look = type(s.look)(line=1.5 * s.small, exposure=1.35, key_color=(1.0, .93, .80), accent=(.62, .74, .95), accent_power=.5, fill_power=.62, shadow=(.10, .12, .19))
    window = world((.35, 1.8, .42))
    develop = photograph(s)

    def at(t):
        u = ease(t, .5, 4.3)
        eye = np.array((.9, -17.5, 2.6)) * (1 - u) + np.array((window[0] + .2, 2.0, window[2] + .10)) * u
        to = np.array((.0, 15, 3.4)) * (1 - u) + (window - (0, 0, .30)) * u
        s.camera(eye, to, 30 + 14 * u)
        s.after = [develop]
    return at
