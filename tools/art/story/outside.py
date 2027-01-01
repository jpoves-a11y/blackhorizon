"""Places outdoors, drawn flat like a print: the quay with the fisherman's boat, the meadow beside Mercy by night, and the field when the lights come back.

Everything is given in the units of a picture that is 1280 wide and 576 high. People stand in front of it on the right, and the words below.
"""

import numpy as np

from body import rotation
from films import ease, film, swing

WIDE, HIGH = 1280, 576


class Paper:
    """A picture to draw on with flat shapes: twice as large as it will be, so that the edges become smooth."""

    def __init__(self, base, size):
        from PIL import Image, ImageDraw
        self.size = size
        self.k = size[0] / WIDE * 2
        whole = (np.clip(base, 0, 1) * 255).astype(np.uint8)
        self.image = Image.fromarray(whole).resize((size[0] * 2, size[1] * 2), Image.BILINEAR)
        self.pen = ImageDraw.Draw(self.image)
        self.move = lambda p: p

    def _spots(self, points):
        return [tuple(v) for v in self.move(np.asarray(points, float)) * self.k]

    def shape(self, points, color, line=None, width=2.0):
        p = self._spots(points)
        self.pen.polygon(p, fill=ink_of(color))
        if line:
            self.pen.line(p + [p[0], p[1]], fill=ink_of(line), width=max(1, int(width * self.k)), joint="curve")

    def line(self, points, color, width=2.0):
        self.pen.line(self._spots(points), fill=ink_of(color), width=max(1, int(round(width * self.k))), joint="curve")

    def round(self, at, r, color, line=None, width=2.0, turn=0.0):
        """An ellipse: `r` is one radius or two."""
        rx, ry = (r, r) if np.isscalar(r) else r
        a = np.linspace(0, 2 * np.pi, 40, endpoint=False)
        p = np.stack((np.cos(a) * rx, np.sin(a) * ry), axis=1)
        if turn:
            p = p @ rotation(z=turn)[:2, :2].T
        self.shape(p + np.asarray(at, float), color, line, width)

    def at(self, place, turn=0.0, size=1.0):
        """What follows is drawn round this place. Without one it is the whole picture again."""
        if place is None:
            self.move = lambda p: p
        else:
            m, c = rotation(z=turn)[:2, :2].T * size, np.asarray(place, float)
            self.move = lambda p: p @ m + c
        return self

    def done(self):
        from PIL import Image
        return np.asarray(self.image.resize(self.size, Image.LANCZOS), np.float32) / 255


def ink_of(color):
    return tuple(int(v * 255 + .5) for v in tone(color))


def tone(color):
    """The three parts of a colour, from a code or as they are."""
    return np.array([int(color[a:a + 2], 16) for a in (1, 3, 5)]) / 255 if isinstance(color, str) else np.asarray(color, float)


def smooth(points, many=40):
    """A curve through a few points."""
    from scipy.interpolate import CubicSpline
    p = np.asarray(points, float)
    return CubicSpline(np.linspace(0, 1, len(p)), p)(np.linspace(0, 1, many))


def field(s):
    w, h = s.size
    y, x = np.mgrid[0:HIGH:h * 1j, 0:WIDE:w * 1j].astype(np.float32)
    return x, y


def grain(s, seed=1):
    w, h = s.size
    return (np.random.default_rng(seed).uniform(0, 1, (h, w, 1)).astype(np.float32) - .5) * .028


# --- The quay ------------------------------------------------------------------------------------------------------------------------------

@film(4, stage=True)
def quay(s):
    """Late in the afternoon: a boat with a pot of paint in it, a gull, and far out the lighthouse without a light."""
    import ink
    x, y = field(s)
    w, h = s.size
    k = w / WIDE
    shore, sun = 250.0, np.array((338.0, 176.0))
    dots = ink.screen((h, w), 8 * k)
    g = np.clip(y / shore, 0, 1)[..., None]
    base = tone("#5f8fb0") * (1 - g) + tone("#f6d3a0") * g
    far = np.hypot(x - sun[0], y - sun[1])
    halo = np.exp(-(far / 210) ** 2)
    step = ink.step(halo + dots * .22, .46, .07)[..., None]
    base = base + (tone("#fff0c4") - base) * (halo[..., None] * .55 + step * .22)
    disk = np.clip(34 - far, 0, 1)[..., None]
    base = base * (1 - disk) + np.array((1.0, .98, .88)) * disk
    deep = np.clip((y - shore) / 250, 0, 1)[..., None]
    water = tone("#e9c89a") * (1 - deep ** .55) + tone("#2c5c6e") * deep ** .55
    water = water * (1 - .10 * ink.step(deep[..., 0] + dots * .35, .55, .08)[..., None])
    base = np.where((y > shore)[..., None], water, base)

    rng = np.random.default_rng(8)
    gold = [(rng.normal(0, 1), rng.uniform(0, 1) ** 1.5, rng.uniform(.5, 1), rng.integers(1, 4), rng.uniform(0, 1)) for _ in range(300)]
    waves = [(rng.uniform(-40, 1320), rng.uniform(0, 1) ** 1.3, rng.uniform(.5, 1.2), rng.integers(1, 3), rng.uniform(0, 1)) for _ in range(210)]
    clouds = [((640, 84), 150, 13), ((742, 72), 90, 15), ((960, 128), 190, 12), ((1076, 116), 100, 14), ((120, 60), 130, 11), ((70, 52), 70, 12)]
    speck = grain(s)

    def boat(p, t):
        """A rowing boat from the side, its bow to the right."""
        near = smooth([(-168, -32), (-90, -16), (0, -11), (90, -20), (150, -42), (178, -64)])
        back = smooth([(-168, -32), (-100, -44), (0, -47), (100, -52), (178, -64)])
        keel = smooth([(178, -64), (164, -18), (128, 20), (40, 34), (-70, 33), (-140, 20), (-160, -6), (-168, -32)])
        dark = "#1d1a1c"
        p.shape(np.concatenate((back, near[::-1])), "#4b3526", dark, 2.6)
        for a, b in ((-104, 15), (-8, 17), (84, 14)):                                  # the benches
            p.shape([(a, -42), (a + b * 1.5, -43), (a + b * 1.5 + 6, -14), (a + 6, -13)], "#a5794c", dark, 1.8)
        for off in (0, 9):                                                            # two oars
            p.line([(-206 + off, -36 - off * .4), (96 + off, -60 - off * .5)], dark, 8.5)
            p.line([(-206 + off, -36 - off * .4), (96 + off, -60 - off * .5)], "#c99a5f", 5)
            p.shape([(-204 + off, -43 - off * .4), (-252 + off, -46 - off * .4), (-262 + off, -35 - off * .4), (-252 + off, -26 - off * .4), (-204 + off, -30 - off * .4)], "#d7cdb6", dark, 2)
        p.shape(np.concatenate((near, keel)), "#e9e0cb", dark, 3.2)
        planks = []
        for a in (.30, .58, .82):
            low = smooth([(172 - 10 * a, -56 + 34 * a), (128, -30 + 48 * a), (40, -12 + 46 * a), (-70, -14 + 46 * a), (-142, -24 + 42 * a), (-165, -32 + 24 * a)])
            planks.append(low)
        top = np.concatenate((near, planks[0]))
        p.shape(top, "#2f7f86", dark, 2.0)
        for low in planks[1:]:
            p.line(low, "#8c8370", 2.2)
        p.shape(np.concatenate((planks[2], smooth([(-160, -8), (-140, 19), (-70, 32), (40, 33), (128, 19), (162, -16)]))), "#b9ae97")
        p.line(near, dark, 5.5)
        p.line(near + (0, -1), "#e8b25a", 2.6)
        # The pot, and what has run down: it is the man who paints lines on the water.
        for a, long in ((18, 30), (27, 46), (35, 22)):
            p.line([(a, -11), (a - 1, -11 + long)], "#f3bd12", 5)
            p.round((a - 1, -11 + long), 3.2, "#f3bd12")
        p.shape([(8, -62), (46, -62), (42, -18), (12, -18)], "#b7bec1", dark, 2.4)
        p.shape([(9, -62), (45, -62), (44, -52), (38, -47), (33, -53), (26, -42), (20, -52), (13, -49)], "#f3bd12")
        p.round((27, -62), (19, 4.6), "#f3bd12", dark, 2.2)
        p.line(smooth([(8, -60), (10, -82), (27, -90), (44, -82), (46, -60)]), dark, 2.2)
        p.line([(28, -64), (70, -100)], dark, 7.5)                                       # the brush
        p.line([(40, -74), (70, -100)], "#b5392c", 4.5)

    def gull(p, t):
        """It looks at the boat, and then at you."""
        dark = "#1d1a1c"
        turned = ease(t, 1.1, 1.25) * (1 - ease(t, 2.7, 2.85))
        bob = 2.2 * np.sin(2 * np.pi * t / 2)
        for a in (-5, 5):
            p.line([(a, 0), (a + 1, -15)], "#d98a2b", 3)
        p.shape(smooth([(-46, -24), (-20, -40), (6, -46), (24, -38), (20, -20), (0, -12), (-22, -16), (-46, -24)]), "#eef0ec", dark, 2.4)
        p.shape(smooth([(-54, -27), (-20, -41), (4, -40), (-4, -27), (-28, -22), (-54, -27)]), "#8fa0aa", dark, 2.0)
        head = np.array((22 - 5 * turned, -55 + bob))
        p.shape([(8, -40), (29, -38), head + (11, 4), head + (-11, 2)], "#eef0ec")
        p.round(head, 12.5, "#eef0ec", dark, 2.4)
        way = 1 - 2 * turned
        p.shape([head + (way * 10, -3), head + (way * 29, 3), head + (way * 10, 6)], "#f3bd12", dark, 1.8)
        p.round(head + (way * 4.5, -3), 2.2, dark)

    def at(t):
        p = Paper(base, s.size)
        drift = 5 * np.sin(2 * np.pi * t / 4)
        for (cx, cy), long, thick in clouds:
            for a, r in ((-.55, .5), (-.2, .9), (.15, 1.0), (.5, .6)):
                p.round((cx + a * long + drift * .4, cy - r * thick * .5), (long * .32, thick * r), "#fbe6c6")
        # Islands, and Mercy on the nearer one.
        p.shape(np.concatenate((smooth([(560, shore + 2), (640, 232), (720, 226), (800, 236), (900, shore + 2)]), [(560, shore + 2)])), "#a9a59c")
        p.shape(np.concatenate((smooth([(36, shore + 3), (96, 226), (170, 211), (236, 214), (300, 232), (372, shore + 3)]), [(36, shore + 3)])), "#6d7a80")
        p.shape([(184, 212), (187, 158), (199, 158), (202, 212)], "#4f5d66")
        p.shape([(182, 158), (204, 158), (204, 154), (182, 154)], "#3c4850")
        p.shape([(188, 154), (198, 154), (198, 143), (188, 143)], "#8b979b")
        p.shape([(185, 143), (201, 143), (193, 134)], "#3c4850")
        # The breakwater with two boats behind it.
        for bx, big in ((1010, 1.0), (838, .8)):
            p.line([(bx, 262), (bx, 262 - 82 * big)], "#54646b", 3)
            p.line([(bx, 262 - 70 * big), (bx + 46 * big, 262 - 16 * big)], "#54646b", 2)
            p.shape([(bx - 48 * big, 250), (bx + 50 * big, 248), (bx + 40 * big, 266), (bx - 38 * big, 266)], "#47565e")
            p.shape([(bx - 30 * big, 250), (bx - 30 * big, 234), (bx - 6 * big, 234), (bx - 6 * big, 250)], "#5c6b72")
        p.shape([(770, 268), (1280, 252), (1280, 300), (760, 282)], "#57564f")
        p.line([(770, 268), (1280, 252)], "#d9b27b", 3)
        for bx, by, much, often, when in waves:
            q = shore + 14 + 300 * by
            big = .25 + by
            a = bx + 10 * big * np.sin(2 * np.pi * (t / 4 * often + when))
            p.line([(a - 26 * big, q), (a + 26 * big, q + 1.5 * np.sin(2 * np.pi * (t / 4 + when)))], tone("#21495a") * (1 - .35 * (1 - by)) + .30 * (1 - by), 2.6 * big * much)
        for off, by, much, often, when in gold:
            on = .5 + .5 * np.sin(2 * np.pi * (t / 4 * often + when))
            if on > .35:
                q = shore + 5 + 250 * by
                big = .2 + by
                a = sun[0] + off * (12 + 74 * by)
                p.line([(a - 22 * big * on, q), (a + 22 * big * on, q)], "#fff2c8" if on > .7 else "#f8cf8d", 3.4 * big * much)
        # The boat and its mirror image.
        rock, lift = 1.7 * np.sin(2 * np.pi * t / 4), 5 * np.sin(2 * np.pi * t / 2 + .8)
        place = np.array((452 + 3 * np.sin(2 * np.pi * t / 4 + 1.2), 398 + lift))
        mirror = np.array([(a + 7 * np.sin(b * .55 + 2 * np.pi * t / 2), b) for a, b in smooth([(-150, 24), (-120, 52), (-20, 66), (90, 58), (150, 26)], 60)])
        p.at(place).shape(np.concatenate((mirror, [(150, 10), (-150, 10)])), "#1f4250")
        p.at(place, rock)
        boat(p, t)
        p.at(None)
        # The jetty, its posts, and the rope.
        dark, wood = "#1f1815", "#6b4d38"
        ring = place + rotation(z=rock)[:2, :2] @ np.array((174.0, -50.0))
        post = np.array((742.0, 372.0))
        sag = 26 + 7 * np.sin(2 * np.pi * t / 4 + 1.2)
        rope = smooth([ring, (ring + post) / 2 + (0, sag), post], 24)
        p.line(rope, dark, 7.5)
        p.line(rope, "#d9c08a", 4.2)
        for px, py, wide in ((60, 424, 34), (742, 340, 40), (1120, 380, 40)):
            p.shape([(px - wide / 2, py), (px + wide / 2, py), (px + wide / 2 + 2, 560), (px - wide / 2 - 2, 560)], wood, dark, 3)
            p.shape([(px - wide / 2 + 2, py), (px - wide / 2 + 11, py), (px - wide / 2 + 10, 560), (px - wide / 2, 560)], "#e0a767")
            p.round((px, py), (wide / 2, 6), "#8d6a4c", dark, 2.6)
        for j in range(3):
            p.line(smooth([(721, 372 + j * 9), (742, 380 + j * 9), (763, 372 + j * 9)], 12), dark, 8)
            p.line(smooth([(721, 372 + j * 9), (742, 380 + j * 9), (763, 372 + j * 9)], 12), "#d9c08a", 5)
        p.shape([(0, 486), (1280, 470), (1280, 576), (0, 576)], wood)
        for a in range(-3, 23):
            p.line([(640 + (a * 64 - 640) * .86, 484 - a * .7), (640 + (a * 64 - 640) * 1.18, 576)], "#3a2a20", 3)
        p.line([(0, 486), (1280, 470)], "#e0a767", 4.5)
        p.line([(0, 491), (1280, 475)], dark, 3)
        # A basket with a net, and two floats.
        p.shape([(112, 452), (232, 450), (222, 512), (124, 514)], "#8a6a3c", dark, 3)
        for a in range(5):
            p.line([(116 + a * 2, 464 + a * 11), (230 - a * 2, 462 + a * 11)], "#5d4526", 2.4)
        p.shape(smooth([(106, 452), (130, 432), (165, 438), (196, 426), (238, 450), (200, 458), (150, 460), (106, 452)], 30), "#3f5e57", dark, 2.6)
        for q, r in (((246, 498), 17), ((136, 436), 12)):
            p.round(q, r, "#e8622e", dark, 2.6)
            p.round(np.add(q, (-r * .35, -r * .35)), r * .28, "#ffd0a8")
        gull(p.at((742, 336)), t)
        p.at(None)
        return np.clip(p.done() + speck, 0, 1)
    return at


# --- The meadow ----------------------------------------------------------------------------------------------------------------------------

def meadow(torch=False, lit=False, town=False):
    """The old strip beside Mercy: aircraft of both sides in the grass, a shed, and sheep that do not care."""
    def make(s):
        import ink
        x, y = field(s)
        w, h = s.size
        k = w / WIDE
        ground = 388 + 7 * np.sin(x / 210) + 3 * np.sin(x / 73)
        dots = ink.screen((h, w), 8 * k)
        g = np.clip(y / 380, 0, 1)[..., None]
        top, low = ("#0a1430", "#3d5688") if lit else ("#091126", "#2b4070")
        base = tone(top) * (1 - g ** 1.5) + tone(low) * g ** 1.5
        base = base * (1 - .07 * ink.step(1 - g[..., 0] + dots * .4, .8, .08)[..., None])
        base = np.where(((y > 344) & (y < 352 + 0 * x))[..., None], base * .78, base)
        base = np.where((y > 352)[..., None], tone("#14233f"), base)                       # the sea
        lamp, fire = np.array((412.0, 92.0)), np.array((616.0, 470.0))
        near = np.exp(-(((x - fire[0]) / 250) ** 2 + ((y - fire[1]) / 74) ** 2)) if torch else 0 * x
        pool = (near * .75 + ink.step(near + dots * .30, .42, .08) * .25)[..., None]
        grass = tone("#0f1d1b") * (1 - pool) + tone("#8f8a3c") * pool
        base = np.where((y > ground)[..., None], grass, base)
        rng = np.random.default_rng(21)
        stars = np.stack((rng.uniform(0, WIDE, 170), rng.uniform(0, 330, 170), rng.uniform(.25, 1, 170) ** 2, rng.uniform(0, 1, 170), rng.integers(1, 4, 170)), axis=1)
        blades = np.stack((rng.uniform(-10, 1290, 520), rng.uniform(0, 1, 520), rng.uniform(.6, 1.3, 520)), axis=1)
        blades = blades[np.argsort(blades[:, 1])]
        crumbs = [(rng.normal(170, 62), rng.uniform(341, 350), rng.uniform(1.0, 2.0), rng.uniform(0, 1)) for _ in range(34)]
        speck = grain(s, 4)

        def warm(at, color, much=1.0):
            """The side of a thing that looks at the torch takes some of its colour."""
            if not torch:
                return tone(color)
            v = np.exp(-(((at[0] - fire[0]) / 260) ** 2 + ((at[1] - fire[1]) / 120) ** 2)) * much
            return tone(color) * (1 - .62 * v) + tone("#ffc35e") * .62 * v

        def tower(p):
            dark, pale, rim = ("#111a31", "#33466f", "#5f7bb0")
            edge = lambda q: 47 - 17 * (428 - q) / 320                                   # half as wide as the tower is there
            cx = lamp[0]
            for n, (a, b) in enumerate(((428, 364), (364, 300), (300, 236), (236, 172), (172, 112))):
                p.shape([(cx - edge(a), a), (cx + edge(a), a), (cx + edge(b), b), (cx - edge(b), b)], warm((cx + 30, a), pale if n % 2 else "#1c2947", .9 if n < 2 else .3))
            p.shape([(cx - edge(428), 428), (cx - edge(112), 112), (cx - edge(112) + 7, 112), (cx - edge(428) + 9, 428)], rim if not lit else "#86a0cf")
            p.shape([(cx + edge(428) - 17, 428), (cx + edge(428), 428), (cx + edge(112), 112), (cx + edge(112) - 11, 112)], dark)
            p.shape([(cx - 40, 112), (cx + 40, 112), (cx + 36, 120), (cx - 36, 120)], dark)
            for a in range(-38, 39, 11):
                p.line([(cx + a, 112), (cx + a, 97)], dark, 2.2)
            p.line([(cx - 40, 97), (cx + 40, 97)], dark, 2.6)
            p.shape([(cx - 21, 110), (cx + 21, 110), (cx + 21, 72), (cx - 21, 72)], "#fff1b8" if lit else "#3b5688")
            for a in (-21, -7, 7, 21):
                p.line([(cx + a, 110), (cx + a, 72)], dark, 2.6)
            p.shape([(cx - 29, 73), (cx + 29, 73), (cx + 8, 46), (cx - 8, 46)], dark)
            p.round((cx, 43), 6, dark)
            p.shape([(cx - 12, 428), (cx - 12, 396), (cx, 388), (cx + 12, 396), (cx + 12, 428)], "#ffc35e" if lit else "#0b1122", dark, 2.5)
            for a, b in ((-3, 336), (4, 262), (-2, 196)):
                p.shape([(cx + a - 5, b), (cx + a + 5, b), (cx + a + 5, b - 15), (cx + a - 5, b - 15)], "#ffc35e" if lit else "#0b1122")

        def shed(p):
            dark = "#0d1426"
            p.at((792, 412))
            p.shape([(-60, 0), (-60, -74), (0, -108), (60, -74), (60, 0)], warm((742, 412), "#22304f", .8), dark, 3)
            for a in range(-44, 58, 17):
                p.line([(a, -2), (a, -70 - (34 - abs(a) * .56) * .9)], dark, 2)
            p.shape([(-74, -68), (0, -112), (74, -68), (70, -60), (0, -101), (-70, -60)], "#40557f", dark, 2)
            p.shape([(-18, 0), (-18, -54), (20, -54), (20, 0)], "#090e1c")
            p.at(None)

        def aircraft(p, side, back):
            """From the side, its nose to the right. Those of the other side have two fins and a lower nose."""
            body = warm((back[0] + 60, 440), "#1d2a49" if side else "#253454", .5)
            dark, rim = "#0c1326", "#56709f"
            p.at(back[:2], 0, back[2])
            if side:
                p.shape(smooth([(-120, -24), (-60, -36), (0, -44), (40, -52), (66, -46), (110, -30), (150, -20), (110, -16), (0, -14), (-120, -18), (-120, -24)], 60), body, dark, 2.4)
                for off in (0, 13):
                    p.shape([(-112 + off, -28), (-136 + off, -80), (-110 + off, -80), (-70 + off, -34)], body, dark, 2.4)
            else:
                p.shape(smooth([(-118, -26), (-60, -40), (-10, -46), (26, -60), (54, -56), (84, -42), (146, -26), (100, -18), (0, -14), (-118, -18), (-118, -26)], 60), body, dark, 2.4)
                p.shape([(-112, -30), (-128, -92), (-98, -92), (-46, -40)], body, dark, 2.4)
            p.shape(smooth([(20, -50), (34, -62), (52, -60), (72, -46), (46, -45), (20, -50)], 24), "#6f8fc2", dark, 2)
            p.shape([(-64, -24), (-96, -16), (-20, -12), (34, -18)], "#111a31", dark, 2)
            p.line([(-60, -41), (0, -47)], rim, 2.6)
            for a in (-36, 74):
                p.line([(a, -18), (a + 2, 0)], dark, 5)
                p.round((a + 2, 2), 8, dark)
            p.at(None)

        def sheep(p, place, size, t, awake, way=1):
            """Lying in the grass. One of them chews, and one lifts its head once to see whether it is morning."""
            dark = "#10131c"
            up = awake * ease(t, 1.7, 2.1) * (1 - ease(t, 3.2, 3.6))
            wool = warm(place, "#8a93a6", 1.0)
            p.at(place, 0, size)
            a = np.linspace(0, 2 * np.pi, 120, endpoint=False)
            r = 1 + .055 * np.abs(np.sin(a * 7)) * 2 - .05
            p.shape(np.stack((np.cos(a) * 40 * r, np.sin(a) * 23 * r - 20), axis=1), wool, dark, 2.6)
            chew = 1.6 * np.sin(2 * np.pi * t * 2) * (1 - awake)
            head = np.array((way * (40 + 3 * up), -24 - 17 * up + chew * .4))
            p.shape(smooth([head + (-way * 9, -11), head + (way * 8, -12), head + (way * 19, 5 + chew), head + (way * 12, 13 + chew), head + (-way * 6, 9), head + (-way * 9, -11)], 30), "#2b2f3c", dark, 2.4)
            p.shape([head + (-way * 6, -9), head + (-way * 19, -6 + 2 * np.sin(2 * np.pi * t / 4 * 3) * awake), head + (-way * 8, -2)], "#2b2f3c", dark, 2)
            if up > .4:
                p.round(head + (way * 6, -3), 2.6, "#e8edf5")
            else:
                p.line([head + (way * 3, -3), head + (way * 9, -2)], "#6a7183", 2)
            p.at(None)

        def at(t):
            p = Paper(base, s.size)
            for a, b, much, when, often in stars:
                v = much * (.72 + .28 * np.sin(2 * np.pi * (t / 4 * often + when)))
                r = .9 + 1.1 * much
                p.round((a, b), r, tone("#0a1430") * (1 - v) + np.array((.93, .96, 1.0)) * v)
            if town:
                for a, b, r, when in crumbs:
                    p.round((a, b), r, np.array((1.0, .84, .52)) * (.80 + .20 * np.sin(2 * np.pi * (t / 2 + when))))
            p.shape(np.concatenate((smooth([(690, 353), (790, 330), (900, 322), (1040, 334), (1290, 318)]), [(1290, 360), (690, 360)])), "#101b33")
            tower(p)
            shed(p)
            for side, back in ((1, (-22, 428, .96)), (0, (196, 442, 1.02)), (1, (1046, 438, .94)), (0, (1210, 456, 1.06))):
                aircraft(p, side, back)
            for a, b, big in blades:
                q = 398 + 178 * b
                lean = 5 * np.sin(2 * np.pi * (t / 4 + a / 330))
                v = float(np.exp(-(((a - fire[0]) / 230) ** 2 + ((q - fire[1]) / 78) ** 2))) if torch else 0.0
                color = tone("#1d3430") * (1 - v) + tone("#e6cf6a") * v
                p.line([(a, q), (a + lean, q - 20 * big * (.45 + .8 * b))], color, 1.3 + 2.0 * b)
            for place, size, awake, way in (((520, 452), .62, 0, -1), ((150, 492), .92, 1, 1), ((322, 512), 1.06, 0, 1), ((786, 482), .80, 0, -1)):
                sheep(p, place, size, t, awake, way)
            if torch:
                dark = "#0c0f18"
                p.shape([(fire[0] - 8, 484), (fire[0] - 7, 452), (fire[0] - 12, 438), (fire[0] + 12, 438), (fire[0] + 7, 452), (fire[0] + 8, 484)], "#c4452d", dark, 2.6)
                p.round((fire[0], 438), (12, 4), "#fff6d2", dark, 2)
            out = p.done()
            if torch:
                # It stands on its end and shines up into the night.
                up = np.clip((438 - y) / 250, 0, 1)
                wide = 11 + 74 * up
                beam = np.clip(1 - np.abs(x - fire[0]) / wide, 0, 1) ** .6 * (1 - up) ** 1.6 * (y < 438)
                beam = beam * (.86 + .14 * np.sin(2 * np.pi * t / 2)) * (.8 + .2 * ink.step(beam + dots * .3, .4, .1))
                out = out + (1 - out) * np.array((1.0, .86, .55)) * (.58 * beam)[..., None]
                for n in range(5):                                                       # moths
                    a = 2 * np.pi * (t / 4 * (1 + n % 2) + n * .21)
                    q = fire + (26 * np.sin(a * 2 + n) + 9 * np.sin(a * 5), -74 - 30 * n * .7 + 20 * np.cos(a * 3))
                    spot = np.clip(2.5 - np.hypot(x - q[0], (y - q[1]) * (1.2 + .9 * np.sin(a * 24))), 0, 1)
                    out = out * (1 - spot[..., None]) + np.array((1.0, .96, .82)) * spot[..., None]
            if lit:
                # Two beams, opposite to each other, that go round once. Towards us they are short and blind us.
                turn = 2 * np.pi * (t / 8 + .06)
                for side in (0, np.pi):
                    c, d = np.cos(turn + side), np.sin(turn + side)
                    reach = x - lamp[0]
                    far = reach / (c if abs(c) > .05 else .05 * np.sign(c or 1))             # how far along the beam this place lies
                    middle = lamp[1] - .10 * far * d
                    wide = 7 + .055 * np.abs(far)
                    v = np.clip(1 - np.abs(y - middle) / wide, 0, 1) ** .7 * (far > 0) * np.exp(-far / 900) * np.clip(abs(c) * 1.6, 0, 1)
                    v = v * (.82 + .18 * ink.step(v + dots * .3, .5, .1))
                    out = out + (1 - out) * np.array((1.0, .93, .70)) * (.60 * v)[..., None]
                flash = np.abs(np.sin(turn)) ** 8
                r = np.hypot(x - lamp[0], y - lamp[1])
                v = np.exp(-(r / (46 + 90 * flash)) ** 2)
                v = v * .8 + .2 * ink.step(v + dots * .3, .45, .1)
                out = out + (1 - out) * np.array((1.0, .92, .68)) * (v * (.55 + .40 * flash))[..., None]
            return np.clip(out + speck, 0, 1)
        return at
    return make


film(4, name="meadow", stage=True)(meadow(torch=True, town=True))
film(4, name="meadownight", stage=True)(meadow(town=True))
film(4, name="meadowdark", stage=True)(meadow())
film(4, name="meadowlit", stage=True)(meadow(lit=True))


# --- The lights come back ------------------------------------------------------------------------------------------------------------------

@film(13, loop=7, stage=True)
def lightsback(s):
    """From the tower, before sunrise: the runway, the town, the ships from north to south. Then everybody comes in."""
    import ink
    x, y = field(s)
    w, h = s.size
    k = w / WIDE
    sea, land = 246.0, 330.0
    dots = ink.screen((h, w), 8 * k)
    g = np.clip(y / sea, 0, 1)[..., None]
    steps = (("#0c1633", 0.0), ("#26407c", .52), ("#7d7aa6", .82), ("#f0a87c", 1.0))
    base = np.zeros((h, w, 3), np.float32)
    for (a, u), (b, v) in zip(steps, steps[1:]):
        m = np.clip((g - u) / (v - u), 0, 1)
        base = np.where(g >= u, tone(a) * (1 - m) + tone(b) * m, base)
    warm = ink.step(g[..., 0] + dots * .20, .90, .05)[..., None]
    base = base * (1 - .10 * warm) + tone("#ffc08c") * .10 * warm
    deep = np.clip((y - sea) / (land - sea), 0, 1)[..., None]
    water = tone("#8f7f9a") * (1 - deep ** .5) + tone("#1c2f54") * deep ** .5
    base = np.where((y > sea)[..., None], water, base)
    coast = land - 26 * np.exp(-((x - 120) / 230) ** 2) + 8 * np.sin(x / 190) + 3 * np.sin(x / 61)
    fade = np.clip((y - coast) / 240, 0, 1)[..., None]
    base = np.where((y > coast)[..., None], tone("#18263a") * (1 - fade) + tone("#0c131f") * fade, base)

    rng = np.random.default_rng(31)
    stars = [(rng.uniform(0, WIDE), rng.uniform(0, 1) ** 1.4 * 150, rng.uniform(.2, .9) ** 2, rng.uniform(0, 1), rng.integers(1, 4)) for _ in range(70)]
    waves = [(rng.uniform(-30, 1310), rng.uniform(0, 1), rng.uniform(0, 1), rng.integers(1, 3)) for _ in range(90)]
    speck = grain(s, 9)
    # The runway goes away from us, to the sea; a place on it is given by its side (-1..1) and how far it is (0 near, 1 at its end).
    far, near = np.array((560.0, 336.0)), np.array((470.0, 640.0))

    def strip(side, v):
        z = 1 / (1 + 6.2 * v)                                                            # what is far is small
        u = (z - 1 / 7.2) / (1 - 1 / 7.2)
        q = far + (near - far) * u
        return np.array((q[0] + side * (11 + 260 * u), q[1])), .16 + .84 * u

    lamps = [(*strip(side, v), .30 + 1.1 * v) for v in np.linspace(0, 1, 15) ** 1.15 for side in (-1, 1)]
    lamps += [(*strip(side, 1.0), 1.42) for side in (-.6, -.2, .2, .6)]
    # The town stands on the coast at the left: houses, windows, a church.
    houses, windows = [], []
    bx = 8.0
    while bx < 300:
        wide, high = rng.uniform(15, 31), rng.uniform(12, 29)
        foot = float(np.interp(bx + wide / 2, x[0], coast[0])) + rng.uniform(4, 17)
        houses.append((bx, foot, wide, high, rng.uniform(0, 1)))
        for a in np.arange(4, wide - 3, 7.5):
            for b in np.arange(7, high - 1, 8.5):
                if rng.uniform() < .62:
                    windows.append(((bx + a + 1, foot - b), 1.75 + .65 * (bx + wide * .5) / 300 * 1.45 + rng.uniform(-.25, .3)))
        bx += wide * rng.uniform(.72, 1.02)
    houses.sort(key=lambda q: q[1])
    ships = [(330 + 78 * n + rng.uniform(-10, 10), sea + 5 + 9 * abs(np.sin(n * 2.3)), 3.0 + .30 * n) for n in range(12)]
    sheds = [(905, 408, 250, 74), (1120, 430, 230, 92)]

    def light(out, at, r, color, much):
        """A small light with a halo; only the part of the picture round it is touched."""
        cx, cy, q = at[0] * k, at[1] * k, r * k * 4.5
        x0, x1, y0, y1 = int(max(cx - q, 0)), int(min(cx + q + 1, w)), int(max(cy - q, 0)), int(min(cy + q + 1, h))
        if x1 <= x0 or y1 <= y0 or much <= 0:
            return
        yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        d = np.hypot(xx - cx, yy - cy) / (r * k)
        v = (np.clip(1.5 - d, 0, 1) + .42 * np.exp(-(d / 2.1) ** 2)) * much
        out[y0:y1, x0:x1] += (1 - np.clip(out[y0:y1, x0:x1], 0, 1)) * np.clip(v, 0, 1)[..., None] * np.array(color)

    def coming(u):
        """Where somebody is who comes in: 0 far out over the sea, 1 on the ground at the far end, 1.5 almost in front of us."""
        if u < 1:
            a, b = np.array((812.0, 92.0)), strip(0, 1.0)[0] - (0, 3)
            v = u ** 1.5
            return a + (b - a) * np.array((v, u ** .8 * .45 + v * .55)), 1.7 + 1.9 * u
        q, size = strip(0, 1.0 - (u - 1) * 1.35)
        return q - (0, 5 * size), 3.2 + 4.5 * size

    def at(t):
        p = Paper(base, s.size)
        for a, b, much, when, often in stars:
            v = much * (.7 + .3 * np.sin(2 * np.pi * (t / 6 * often + when)))
            p.round((a, b), .8 + much, np.array((.86, .91, 1.0)) * (.45 + .55 * v))
        for a, b, when, often in waves:
            q = sea + 6 + (land - 30 - sea) * b
            long = 7 + 26 * b
            off = 6 * np.sin(2 * np.pi * (t / 6 * often + when))
            p.line([(a - long + off, q), (a + long + off, q)], tone("#5f6b93") * (1 - .5 * b) + tone("#20365f") * .5 * b, 1.2 + 1.2 * b)
        # Islands far out, and the ships that were there all night.
        p.shape(np.concatenate((smooth([(1010, sea + 2), (1080, 232), (1160, 225), (1230, 229), (1300, 221)]), [(1300, sea + 2)])), "#4a5076")
        for a, b, _ in ships:
            p.shape([(a - 13, b - 3), (a + 15, b - 3), (a + 11, b + 2), (a - 10, b + 2)], "#26304f")
            p.shape([(a - 5, b - 3), (a - 5, b - 9), (a + 4, b - 9), (a + 4, b - 3)], "#26304f")
        edge = np.arange(-4, 1290, 8.0)
        p.line([(a, float(np.interp(a, x[0], coast[0]))) for a in edge], "#0a1120", 2.5)
        for hx, foot, wide, high, v in houses:
            wall = tone("#22304a") * (.8 + .5 * v)
            p.shape([(hx, foot), (hx, foot - high), (hx + wide, foot - high), (hx + wide, foot)], wall, "#0b1220", 1.6)
            p.shape([(hx - 2, foot - high), (hx + wide / 2, foot - high - 6 - 5 * v), (hx + wide + 2, foot - high)], tone("#31425f") * (.8 + .4 * v), "#0b1220", 1.6)
        p.shape([(196, 318), (196, 268), (203, 248), (210, 268), (210, 318)], "#22304a", "#0b1220", 1.8)
        # The field: the runway, the hangars, and somebody's old lorry.
        side = lambda q, v: tuple(strip(q, v)[0])
        p.shape([side(-1.15, 0), side(-1.15, 1), side(1.15, 1), side(1.15, 0)], "#27344a")
        for v in np.linspace(0, .93, 11):
            p.shape([side(-.045, v), side(-.045, v + .035), side(.045, v + .035), side(.045, v)], "#6d7d99")
        for hx, foot, wide, high in sheds:
            p.shape([(hx, foot), (hx, foot - high), (hx + wide * .5, foot - high - 20), (hx + wide, foot - high), (hx + wide, foot)], "#17223a", "#090e1a", 2.6)
            for a in range(1, 6):
                p.line([(hx + wide * a / 6, foot), (hx + wide * a / 6, foot - high + 14)], "#0d1526", 2)
        out = p.done()
        for spot, size, when in lamps:
            on = ease(t, when * .78 + .1, when * .78 + .28)
            light(out, spot, 1.5 + 4.4 * size, (1.0, .93, .72), on)
        for n, (spot, when) in enumerate(windows):
            on = ease(t, when, when + .10) * (1 if n % 9 else .6 + .4 * np.sin(2 * np.pi * (t / 6 * 2 + n)))
            light(out, spot, 2.2, (1.0, .78, .42), on)
        light(out, (203, 262), 1.9, (1.0, .78, .42), ease(t, 2.6, 2.7))
        for n, (a, b, when) in enumerate(ships):
            on = ease(t, when, when + .18)
            light(out, (a, b - 11), 2.9, (1.0, .90, .66), on)
            for m in range(3):                                                           # and what the water makes of it
                light(out, (a + 2 * np.sin(2 * np.pi * (t / 6 * 2 + m * .3 + n * .17)), b + 7 + 7 * m), 1.7, (1.0, .84, .58), on * (.42 - .11 * m))
        first = ease(t, 5.4, 6.6)
        for n in range(6):
            u = (n + (t - 7) / 6) * .30
            if 0 < u < 1.55:
                spot, r = coming(u)
                seen = first * ease(u, 0, .12) * (1 - ease(u, 1.40, 1.54))
                light(out, spot, r, (1.0, .97, .86), seen)
                if u < 1:
                    light(out, spot + (r * 1.5, -r * .4), r * .36, (1.0, .25, .18), seen * .9)
        return np.clip(out + speck, 0, 1)
    return at
