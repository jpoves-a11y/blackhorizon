"""
The films of the radar: two recordings of the same minute. On theirs two of our fighters come up from our coast, on ours two of theirs come
down from the other one, and both are one drawing that somebody has turned over. All of this is drawn flat, without Blender.

A place on the screen is x to the right and y downwards, both in radii from the middle; the border runs across at BORDER. A recording lasts
END seconds (17:38:05 to 17:38:10), and `tau` is a moment in it. Where a film goes round, the beam has gone round once (TURN).
"""

import numpy as np

import ink
from films import ease, film

WHITE, OURS, THEIRS, MARKER, SHOT = (238, 236, 222), (120, 216, 236), (244, 182, 60), (255, 104, 78), (255, 128, 96)
GLASS, GRID, BEAM, CLOCK = (34, 46, 46), (62, 82, 80), (120, 170, 160), (196, 206, 196)
BORDER, TURN, END = .0, 3.5, 5.0
SEGMENTS = {"0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc", "7": "abc", "8": "abcdefg", "9": "abcdfg"}


def digits(d, at, text, size, color):
    """Numbers made of seven bars, as old machines show them."""
    x, y = at
    w = size * .52
    for ch in text:
        if ch == ":":
            for q in (.3, .7):
                d.ellipse((x + w * .2, y + size * q - size * .06, x + w * .2 + size * .12, y + size * q + size * .06), fill=color)
            x += w * .62
            continue
        p = {"a": ((0, 0), (1, 0)), "b": ((1, 0), (1, .5)), "c": ((1, .5), (1, 1)), "d": ((0, 1), (1, 1)), "e": ((0, .5), (0, 1)), "f": ((0, 0), (0, .5)), "g": ((0, .5), (1, .5))}
        for q in SEGMENTS[ch]:
            (a, b), (c, e) = p[q]
            d.line((x + a * w, y + b * size, x + c * w, y + e * size), fill=color, width=max(int(size * .11), 1))
        x += w * 1.42


def flight(tau, side):
    """Where everybody is at a moment of the recording: the white aircraft, the left fighter and the right one. With `side` 1 they come from below."""
    u = np.clip(tau / END, 0, 1)
    v = ease(u, .15, 1.0)
    two = [np.array((a + (c - a) * v, BORDER + side * (b + (e - b) * v))) for a, b, c, e in ((.62, .94, .01, .060), (.76, .88, .13, -.012))]
    return np.array((-.95 + .87 * u, BORDER)), two


class Scope:
    """One screen of wide × high points, drawn twice as large. `view`: how much closer, and which place lies in the middle then."""

    def __init__(self, wide, high, k, view=(1.0, 0.0, 0.0), shores=True, level=.98):
        from PIL import Image, ImageDraw
        self.size, self.k, self.level = (wide, high), k, level
        self.img = Image.new("RGB", (wide * 2, high * 2), GLASS)
        self.d = ImageDraw.Draw(self.img)
        near, x, y = view
        self.whole = high * .90                                     # the radius of the screen, and with `near` that of what is drawn on it
        self.r = self.whole * near
        self.c = np.array((wide, high * (level - .10 * np.clip(near - 1, 0, 1)))) - np.array((x, y)) * self.r
        for q in (.25, .5, .75, 1.0):
            self.round((0, 0), self.r * q, outline=GRID, width=int(2 * k))
        for a in np.radians(np.arange(0, 180, 30)):
            self.line(((-np.cos(a), -np.sin(a)), (np.cos(a), np.sin(a))), (50, 68, 66), 1.4)
        if shores:
            rng = np.random.default_rng(9)
            for y0 in (-.80, .82):
                x = np.linspace(-1.7, 1.7, 60)
                self.line(zip(x, y0 + np.cumsum(rng.normal(0, .016, 60)) + .05 * np.sin(x * 3)), (104, 128, 122), 3)
        self.line(((-1.95, BORDER), (1.95, BORDER)), (80, 100, 96), 1.6)

    def spot(self, p):
        return self.c + np.asarray(p, float) * self.r

    def round(self, p, r, **how):
        x, y = self.spot(p)
        self.d.ellipse((x - r, y - r, x + r, y + r), **how)

    def line(self, points, color, width):
        self.d.line([tuple(self.spot(p)) for p in points], fill=color, width=max(int(width * self.k), 1), joint="curve")

    def beam(self, t):
        """The light that goes round, with what it leaves behind."""
        from PIL import Image, ImageDraw
        a, (x, y), r = np.degrees(2 * np.pi * t / TURN), self.c, self.r
        sweep = Image.new("L", self.img.size, 0)
        e = ImageDraw.Draw(sweep)
        for i in range(26):
            e.pieslice((x - r, y - r, x + r, y + r), a - i * 1.6 - 1.7, a - i * 1.6, fill=int(74 * (1 - i / 26)))
        self.img.paste(BEAM, (0, 0), sweep)
        self.d = ImageDraw.Draw(self.img)

    def fighters(self, tau, side, color, tail=True):
        """Both of them, and where they were before: whoever stands still has nothing behind."""
        for i in range(2):
            for g in range(5 if tail else 0, -1, -1):
                if tau - .24 * g > .15 * END + .05:
                    self.round(flight(tau - .24 * g, side)[1][i], (7.5 - g * .9) * self.k * (self.r / self.whole) ** .5, fill=tuple(int(c * (1 - g * .15)) for c in color))

    def white(self, tau, size=1.0):
        x, y = self.spot(flight(tau, 1)[0])
        z = 15 * self.k * size
        self.d.ellipse((x - z * 1.25, y - z, x + z * 1.25, y + z), fill=WHITE)

    def shot(self, tau, side):
        """On both recordings it comes from the one on the left."""
        q = np.clip((tau - 4.25) / (END - 4.25), 0, 1)
        if 0 < q < 1:
            a, b = flight(tau, side)[1][0], flight(tau, side)[0]
            self.line((a + (b - a) * max(q - .30, 0), a + (b - a) * q), SHOT, 4)
            self.round(a + (b - a) * q, 4.5 * self.k, fill=(255, 236, 214))

    def ring(self, p, wide, high, much, color=MARKER):
        """Somebody draws a ring round it with a thick pencil."""
        if much > .02:
            a = np.radians(-115 + 385 * np.linspace(0, min(much, 1), 70))
            x, y = self.spot(p)
            out = 1 + .05 * np.sin(a * 2 + 1) + .045 * np.linspace(0, much, 70)
            self.d.line([(x + np.cos(b) * o * wide * self.k, y + np.sin(b) * o * high * self.k) for b, o in zip(a, out)], fill=color, width=int(6 * self.k), joint="curve")

    def clock(self, text):
        x, y = self.size[0], self.size[1] * self.level
        digits(self.d, (x + self.whole * 1.05, y - self.whole * .88), text, 30 * self.k, CLOCK)

    def glass(self, corner=90):
        """The picture as it lies behind its round corners: the colours, and where there is any screen at all."""
        from PIL import Image, ImageDraw
        x, y, r = self.size[0], self.size[1] * self.level, self.whole
        mask = Image.new("L", self.img.size, 0)
        ImageDraw.Draw(mask).rounded_rectangle((x - r * 1.75, y - r * .98, x + r * 1.75, y + r * .98), corner * self.k, fill=255)
        return np.asarray(self.img, np.float32) / 255, np.asarray(mask, np.float32)[..., None] / 255


NIGHT = np.array((9, 13, 14), np.float32) / 255


def shine(a, t, k):
    """What an old tube does to a picture: a glow, lines, and the dots of this book. `a` is twice as large as the film."""
    from PIL import Image, ImageFilter
    h, w = a.shape[0] // 2, a.shape[1] // 2
    soft = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(7 * k))
    a = (a + np.asarray(soft, np.float32) / 255 * .55).reshape(h, 2, w, 2, 3).mean(axis=(1, 3))
    y = np.arange(h)[:, None, None]
    a = a * (1 - .10 * (np.sin(y * np.pi / 1.5) > 0)) * (1 + .02 * np.sin(2 * np.pi * (y / h - t / 1.75)))
    return a * (.90 + .20 * (ink.screen((h, w), 5.0)[..., None] > -.1))


def recording(t, *views):
    """How close the camera is at t: between each two of (second, closer, x, y) it moves quietly."""
    q = np.array([v[1:] for v in views], float)
    at = q[0]
    for a, b, v, w in zip(views, views[1:], q, q[1:]):
        if t > a[0]:
            at = v + (w - v) * ease(t, a[0], b[0])
    return at


def whole(mine):
    """A tape from its beginning to its end. On ours the two come from the far shore, on theirs from here."""
    side, color = (-1, THEIRS) if mine else (1, OURS)

    def make(s):
        w, h = s.size
        k = w / 1280 * 2

        def at(t):
            q = Scope(w, h, k)
            q.beam(t)
            tau = min(t, END)
            q.fighters(tau, side, color, tail=t < END)
            q.shot(tau, side)
            if t < END or (t < END + .9 and int((t - END) * 9) % 2):
                q.white(tau, 1 + max(t - END, 0) * .5)
            q.clock(f"17:38:{int(5 + tau):02d}")
            a, glass = q.glass()
            return shine(a * glass + NIGHT * (1 - glass), t, k)
        return at
    return make


film(9.5, loop=6, name="radar")(whole(True))
film(9.5, loop=6, name="radarours")(whole(False))


def told(tape, views, ring=None, gone=None, two=True):
    """
    A piece of their tape, with a pencil in hand: `tape` is ((second, tau), …), `ring` is (what, from, to) with "white", "two" or "left",
    and from `gone` on the white point flickers and is not there any more.
    """
    def make(s):
        w, h = s.size
        k = w / 1280 * 2

        def at(t):
            tau = float(np.interp(t, [a for a, _ in tape], [b for _, b in tape]))
            q = Scope(w, h, k, recording(t, *views))
            q.beam(t)
            white, (left, right) = flight(tau, 1)
            if two:
                q.fighters(tau, 1, OURS, tail=t < tape[-1][0] and tape[0][1] < tape[-1][1])
                q.shot(tau, 1)
            if gone is None or t < gone or (t < gone + .9 and int((t - gone) * 9) % 2):
                q.white(tau, 1 + max(t - gone, 0) * .5 if gone is not None else 1)
            if ring:
                much, near = ease(t, *ring[1:]), q.r / q.whole
                if ring[0] == "white":
                    q.ring(white, 44, 36, much)
                elif ring[0] == "two":
                    q.ring((left + right) / 2, 40 + 34 * near, 34 + 20 * near, much)
                else:
                    q.ring(left, 31, 31, much)
            q.clock(f"17:38:{int(5 + tau):02d}")
            a, glass = q.glass()
            return shine(a * glass + NIGHT * (1 - glass), t, k)
        return at
    return make


film(6.5, loop=3, name="radarwhite")(told(((0, 0), (1.5, 1.35)), ((.2, 1, 0, 0), (2.4, 1.45, -.48, .02)), ("white", 1.5, 2.1), two=False))
film(7, loop=3.5, name="radarpair")(told(((0, 1.35), (2.6, 3.4)), ((0, 1.45, -.48, .02), (2.4, 1.35, .02, .17)), ("two", 2.7, 3.4)))
film(6.5, loop=3, name="radargone")(told(((0, 3.4), (2.0, END)), ((0, 1.35, .02, .17), (2.2, 1.9, .0, .03)), gone=2.0))
film(5, loop=1.5, name="radarleft")(told(((0, END), (1, END)), ((0, 1.9, .0, .03), (1.2, 2.4, .05, .05)), ("left", .3, .9), gone=-9))


@film(7.5, loop=4)
def radarmissile(s):
    """Five in a row along the border, and something that comes towards them. It is on the tape, so everybody has seen it."""
    w, h = s.size
    k = w / 1280 * 2

    def at(t):
        q = Scope(w, h, k, recording(t, (.4, 1.15, 0, 0), (3.8, 1.5, -.16, .02)))
        q.beam(t)
        u = min(t, 4)
        for g in range(5 if t < 4 else 0, -1, -1):
            x = -.62 + .055 * (u - .24 * g)
            for a, b, c in ((0, .055, OURS), (-.045, .125, OURS), (-.09, .195, OURS), (0, -.060, THEIRS), (-.045, -.130, THEIRS)):
                q.round((x + a, BORDER + b), (7.5 - g * .9) * k, fill=tuple(int(v * (1 - g * .15)) for v in c))
        x = 1.45 - .415 * u
        q.line(((x + .30, BORDER), (x, BORDER)), (128, 62, 48), 4)
        q.line(((x + .12, BORDER), (x, BORDER)), SHOT, 5)
        q.round((x, BORDER), (7 + 1.5 * (int(t * 6) % 2)) * k, fill=(255, 232, 208))
        q.ring((x, BORDER), 34, 30, ease(t, 3.2, 3.8))
        q.clock(f"17:52:{int(41 + u):02d}")
        a, glass = q.glass()
        return shine(a * glass + NIGHT * (1 - glass), t, k)
    return at


@film(12, loop=6.5)
def radarsame(s):
    """Both recordings beside each other. Then theirs is turned over and laid on ours, and nothing sticks out."""
    w, h = s.size
    k = w / 1280 * 2
    wide, high = int(w * .405) // 2 * 2, int(h * .50) // 2 * 2

    def one(side, color, tau):
        q = Scope(wide, high, k * .80, shores=False, level=1.0)
        for i in range(2):                                          # the whole of their way, as a row of small points
            for g in np.linspace(.8, END, 24):
                q.round(flight(g, side)[1][i], 2.6 * k, fill=tuple(int(c * .62) for c in color))
        for g in np.linspace(0, END, 16):
            q.round(flight(g, side)[0], 2.4 * k, fill=tuple(int(c * .5) for c in WHITE))
        q.fighters(tau, side, color)
        q.white(tau, .8)
        return q.glass(70)

    def lay(page, part, x, y, near, squeeze=1.0):
        """Puts a screen with its middle at (x, y) into the page; what lies there already shines through."""
        from PIL import Image
        a, m = part
        over, tall = int(a.shape[1] * near), max(int(a.shape[0] * near * abs(squeeze)), 2)
        if squeeze < 0:
            a, m = a[::-1], m[::-1]
        a = np.asarray(Image.fromarray((a * m * 255).astype(np.uint8)).resize((over, tall), Image.BILINEAR), np.float32) / 255
        m = np.asarray(Image.fromarray((m[..., 0] * 255).astype(np.uint8)).resize((over, tall), Image.BILINEAR), np.float32)[..., None] / 255
        left, top = int(x * w * 2) - over // 2, int(y * h * 2) - tall // 2
        there = page[top:top + tall, left:left + over]
        glass = np.array(GLASS, np.float32) / 255
        there[:] = np.maximum(there, a) * m + there * (1 - m) if m.size and there.max() > glass.max() + .02 else a + there * (1 - m)

    def at(t):
        page = np.ones((h * 2, w * 2, 3), np.float32) * NIGHT
        both = ease(t, 3.6, 5.0)
        tau = 3.9 if t < 5.6 else np.clip((t - 6.5) * 1.15, 0, END)
        turn = np.cos(np.pi * ease(t, 1.7, 2.9))
        near = 1 + .56 * both
        lay(page, one(-1, THEIRS, tau), .27 + .23 * both, .36 + .07 * both, near)
        lay(page, one(1, OURS, tau), .73 - .23 * both, .36 + .07 * both, near, turn)
        return shine(page, t, k)
    return at
