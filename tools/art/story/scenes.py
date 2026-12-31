"""The films themselves, in the order of the story. Each of them builds its scene and says what happens at the second t."""

import os
from functools import lru_cache
from pathlib import Path

import numpy as np

import sets
from acting import Act
from body import about, rotation
from films import FILMS, RATE, ease, film, flames, glow, rain, shade, steam, swing
from people import rgb
from portraits import MOODS, REST

CACHE = Path(os.environ.get("FILM_CACHE", "/tmp/films"))


def mood(who, name="calm", **more):
    """The face of somebody in a mood, with what is always in that face."""
    f = dict(MOODS[name])
    for k, v in REST.get(who, {}).items():
        f[k] = f.get(k, 0) * .8 + v * (1.0 if name in ("calm", "warm") else .35)
    f.update(more)
    return f


def blink(t, *when, long=.16):
    """How far the lids are down: shut at each of these moments."""
    return max([0.0] + [max(0.0, 1 - abs(t - w) / long) ** .6 for w in when])


@lru_cache(maxsize=None)
def photos():
    """The mother and the brother, as they hang on the wall."""
    file = CACHE / "photos.npy"
    if not file.exists():
        import subprocess
        import sys
        CACHE.mkdir(parents=True, exist_ok=True)
        code = ("import numpy as np, sys; from portraits import Studio; w = sys.argv[1]; s = Studio(w, 2, 2, (126, 170)); a = s.draw('warm', gaze=(-9, 0)); "
                "back = np.array((.62, .57, .47)) if w == 'mother' else np.array((.50, .56, .55)); c = a[..., :3] * a[..., 3:] + back * (1 - a[..., 3:]); "
                "grey = c.mean(axis=2, keepdims=True); np.save(sys.argv[2], c * .55 + grey * np.array((1.06, 1.0, .88)) * .45)")
        for w in ("mother", "paul"):
            subprocess.run([sys.executable, "-W", "ignore", "-c", code, w, str(CACHE / f"{w}.npy")], check=True, stdout=subprocess.DEVNULL)
        np.save(file, np.stack([np.load(CACHE / f"{w}.npy") for w in ("mother", "paul")]))
    return np.load(file)


def lamplight(s, at=(0, .15), low=1.86, power=95, rim=60, fill=26, bounce=.24):
    """The lamp over the table; from the door comes something cooler."""
    s.light("key", (at[0], at[1], low - .02), (at[0], at[1], 0), power, 150, soft=.25)
    s.light("key", (at[0], at[1] - .2, 1.15), power=power * bounce, shadow=False)
    s.light("rim", (1.7, -4.2, 2.5), (.1, -1.5, .8), rim * 2.2, spot=30, soft=.8)
    s.light("rim", (1.0, 2.45, 2.3), (0, .1, .7), rim, spot=62, soft=.8)
    s.light("fill", (-.6, -4.0, 2.2), (0, .5, 1), fill, shadow=False)


def daylight(s, sun=5.0, at=(1.0, 2.6, 1.55), fill=60, rim=30, low=1.0):
    """The sun comes through the window and lies on the table and on the floor."""
    s.sun("key", (-.62, -1.35, -low), sun)
    s.light("key", (0, -.4, 1.6), power=26, shadow=False)
    s.light("rim", (at[0], at[1] - .15, at[2]), (0, -.6, .7), rim * 1.6, spot=62, soft=.9)
    s.light("fill", (0, -3.6, 2.2), (0, .5, 1), fill, shadow=False)


# --- Prologue ----------------------------------------------------------------------------------------------------------

@film(5, loop=2)
def thumb(s):
    """Mercer's thumb over the red button."""
    p = s.who("mercer", hair=None)
    m = np.array((0, -.44, 1.00))                   # the middle of the hand
    sets.put("stick", sets.lathe([(0, .0), (.017, .0), (.015, .06), (.016, .12), (.016, .14)], m - (0, 0, .13)), "#23272c", "shiny")
    sets.put("head", sets.soft((.036, .054, .046), m + (0, -.006, .030), rotation(x=-8), power=.35), "#2c3138", "shiny")
    top = m + (0, -.014, .053)
    sets.put("ring", sets.lathe([(.0125, 0), (.0150, .002), (.0150, .006), (.0120, .007)], top, rotation(x=-8)), "#0f1114", "metal")
    sets.put("button", sets.lathe([(0, .0085), (.0095, .008), (.0110, .0055), (.0110, 0)], top + (0, 0, .001), rotation(x=-8)), "#e0341f", "shiny")
    s.camera(top + (.36, -.13, .115), top + (0, .018, .004), 74)
    s.light("key", top + (.5, -.5, .8), top, 13)
    s.light("rim", top + (-.45, -.25, .12), top, 12)
    s.light("fill", top + (.5, -.3, .1), top, 3, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=2.4, accent=(1.0, .30, .16), key_color=(1.0, .84, .66), fill_power=.55)

    def at(t):
        out = ease(t, .2, 1.7)
        tremble = out * swing(t, 3, (.020, 7, .1), (.016, 11, .4), (.010, 19, .8))
        a = Act(p).around("R", m, (.05, -1, -.04), (1, .05, .05), "grip", elbow=(-.6, .5, -.5), much=.96)
        rest = np.array(((.30, -.85, .42), (.42, -.88, .05), (.45, -.85, -.25)))
        over = np.array(((.16, -.62, .80), (.10, -.98, .34), (.04, -.95, -.10)))
        way = rest * (1 - out) + over * out
        way[1, 2] += tremble
        way[2, 2] += tremble * 2
        a.aim("R", 1, *way).do()
        s.look.accent_power = 1.0 if int(t * 4) % 2 else .35            # the warning lamp
    return at


# --- Act one -----------------------------------------------------------------------------------------------------------

def gate(hour="evening", at=2.2):
    """The open gate of the hangar behind somebody."""
    top, low, _ = (rgb(c) for c in sets.SKIES[hour])
    v = np.linspace(0, 1, 40)[:, None, None]
    image = np.repeat(top * (1 - v) + low * v, 10, axis=1)
    c, colors = sets.picture(image, 7, 3.4, (0, -at - 1.5, 1.7), rotation(z=180))
    sets.put("sky", c, colors, "window")
    sets.put("hills", sets.join(*(sets.ball((x, -at - 1.4, .25), (r, .1, h), 12, 40) for x, r, h in ((-1.9, 1.3, .62), (-.3, 1.4, .46), (1.5, 1.5, .70)))), "#1f2a3a", "plain")
    sets.put("gate", sets.join(*(sets.box((.10, .16, 3.2), (x, -at, 1.6)) for x in (-1.55, 1.55)), sets.box((4.6, .2, .5), (0, -at, 2.85)), *(sets.box((.9, .06, 3.2), (x, -at + .1, 1.6)) for x in (-2.05, 2.05))), "#4c5a60", "plain", False)
    sets.put("floor", sets.box((6, 5, .02), (0, -at + .6, -.01)), "#5b6266", "plain", False)


@film(6, loop=5)
def hands(s):
    """Ruth looks at your hands, and then at you."""
    you = s.who("you_white", hair=None, brows=False)
    ruth = s.who("ruth")
    gate()
    s.camera((.0, -.20, 1.67), (.0, -.86, 1.300), 16.5)
    s.light("key", (.9, -.2, 2.2), (0, -.8, 1.35), 46)
    s.light("rim", (-1.1, -1.9, 1.9), (0, -.8, 1.4), 62)
    s.light("fill", (0, .2, 1.5), (0, -.9, 1.3), 16, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=2.6, accent=(1.0, .62, .34), key_color=(1.0, .93, .84))

    def at(t):
        up = ease(t, 0, .9)
        breath = swing(t, 6, (.004, 2, 0))
        a = Act(you)
        for side, k in (("L", 1), ("R", -1)):
            a.hand(side, (k * .135, -.47, 1.18 + .10 * up + breath), (-k * .16, -1, .12), (-k * .10, .16, 1), "flat", elbow=(k * .5, .4, -.8), much=.8)
        a.do()
        see = ease(t, 2.6, 3.2)
        r = Act(ruth, mood("ruth", "hard", blink=blink(t, 2.75, 4.6), press=.2)).stand((0, -1.10), 180).lean(14 - 5 * see)
        for side, k in (("L", 1), ("R", -1)):       # her hands lie under yours; her left is on your right
            r.hand(side, (-k * .205, -.735, 1.135 + .10 * up + breath), (k * .40, .8, .16), (k * .2, .1, 1), "cup", elbow=(-k * .7, -.3, -.6))
        eyes = np.array((0, -.10, 1.60))
        low = np.array((.03 + .06 * np.sin(t * 1.3), -.58, 1.24))
        r.look(low * (1 - see) + eyes * see, eyes=.35).do()
    return at


@film(4)
def kitchen(s):
    """The kitchen in the evening. Seven chairs."""
    sets.kitchen("night", photos=photos(), lamps=True)
    for x, y in ((-.28, .85), (-.28, .05), (.28, .85), (.28, .05), (-.28, -.75)):
        sets.plate((x, y, .752), soup="#c7702f", name=f"plate {x} {y}")
        sets.spoon((x + .16, y - .03, .757), 180, name=f"spoon {x} {y}")
    sets.pot((.02, .48, .752))
    sets.salt((.10, -.12, .752))
    s.camera((-.10, -3.55, 1.70), (.02, .4, 1.02), 25)
    lamplight(s)
    s.look.fill_power, s.look.key_color = .5, (1.0, .90, .72)
    q = s.spot([(.02, .48, .90)])[0]

    def at(t):
        s.look.exposure = 1.15 * (1 + swing(t, 4, (.012, 3, .1), (.010, 7, .4)))
        s.after = [steam(t, 4, q, 46 * s.small, 170 * s.small, turns=1)]
    return at


@film(6, loop=5.5)
def matchbox(s):
    """One match. He looks at it, and closes the box again."""
    p = s.who("mercer", hair=None)
    m = sets.Matchbox()
    c = np.array((0, -.40, 1.215))
    eye = np.array((0, -.215, 1.60))
    up = (eye - c) / np.linalg.norm(eye - c)
    turn = np.stack((np.cross((1.0, 0, 0), up), (1.0, 0, 0), up), axis=1)       # its long side lies across, its lid looks at him
    s.camera(eye, c + (0, 0, -.004), 74)
    s.light("key", c + (-.45, -.25, .75), c, 11)
    s.light("rim", c + (.5, -.55, .12), c, 13)
    s.light("fill", c + (0, .3, .5), c, 2.5, shadow=False)
    sets.put("dark", sets.box((3, 3, .02), (0, -.5, .55)), "#2b2620", "plain", False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=2.4, accent=(.98, .72, .36), key_color=(1.0, .92, .78))

    def at(t):
        out = ease(t, .5, 1.6) * (1 - ease(t, 4.2, 5.0))
        middle = c + (.012, 0, swing(t, 6, (.0015, 2, 0)))
        m.place(middle, turn, .74 * out)
        grip = middle + (.020, 0, 0)
        end = middle - (sets.Matchbox.long * (.5 + .82 * .74 * out) - .004, 0, 0)
        back = np.cross(up, (1.0, 0, 0))
        a = Act(p, mood("mercer"))
        a.between("L", grip, (-1, -.10, .0), -back + .25 * up, "pinch", elbow=(.8, .2, -.6), much=.80, deep=-.004)
        a.between("R", end, (1, -.10, .0), -back + .25 * up, "pinch", elbow=(-.8, .2, -.6), much=.80, deep=-.002)
        a.do()
    return at


@film(6, loop=4.5)
def plate(s):
    """In the town somebody puts a plate into the oven."""
    p = s.who("mother", hair=None)
    w, d, h = .62, .56, .44
    sets.put("stove", sets.join(sets.box((.90, .60, .30), (0, .30, .93)), sets.box((.14, .60, h), (-.38, .30, .56)), sets.box((.14, .60, h), (.38, .30, .56)), sets.box((.90, .60, .34), (0, .30, .17)), sets.box((.62, .04, h), (0, .58, .56))), "#d9d4c2", "shiny", False)
    sets.put("inside", sets.join(sets.box((.62, .55, .012), (0, .30, .345)), sets.box((.62, .55, .012), (0, .30, .775)), sets.box((.012, .55, h), (-.304, .30, .56)), sets.box((.012, .55, h), (.304, .30, .56)), sets.box((.62, .012, h), (0, .555, .56))), "#6d5038", "plain", False)
    sets.put("rack", sets.join(*(sets.bar((x, .03, .52), (x, .54, .52), .003) for x in np.linspace(-.28, .28, 13)), sets.bar((-.30, .03, .52), (.30, .03, .52), .004)), "#b9bec0", "metal")
    sets.put("knobs", sets.join(*(sets.shift(sets.lathe([(.026, 0), (.024, .022), (0, .024)], (0, 0, 0), None, 24), (x, 0, .98), rotation(x=90)) for x in (-.32, -.16, .16, .32))), "#5f8f8c", "shiny")
    sets.put("clock", sets.shift(sets.disc(.045), (0, -.002, .98), rotation(x=90)), "#efe8d2", "plain")
    sets.put("clock hands", sets.join(sets.box((.004, .002, .034), (0, -.006, .993)), sets.box((.026, .002, .004), (.012, -.006, .98))), "#22262a", "plain", False)
    sets.put("wall", sets.box((5, .05, 3), (0, .66, 1.5)), "#8a9a7c", "wall", False)
    sets.put("floor", sets.box((5, 4, .02), (0, -1.4, -.01)), "#5c4634", "plain", False)
    with sets.Group() as door:
        sets.put("door", sets.join(sets.box((.66, .035, .07), (0, 0, .035)), sets.box((.66, .035, .09), (0, 0, .425)), sets.box((.11, .035, .31), (-.275, 0, .225)), sets.box((.11, .035, .31), (.275, 0, .225))), "#d9d4c2", "shiny", False)
        sets.put("bar", sets.tube([(-.26, -.02, .43), (-.26, -.055, .43), (.26, -.055, .43), (.26, -.02, .43)], .010), "#c8ccd0", "metal")
    with sets.Group() as meal:
        sets.plate((0, 0, 0), soup=None)
        sets.put("potatoes", sets.join(sets.ball((-.030, .015, .030), (.030, .024, .021), 14, 20), sets.ball((.004, .040, .028), (.026, .022, .019), 14, 20), sets.ball((-.022, -.028, .027), (.025, .022, .018), 14, 20)), "#e4c37a", "plain")
        sets.put("meat", sets.ball((.045, -.010, .026), (.034, .045, .015), 14, 24), "#7a3f27", "shiny")
        sets.put("peas", sets.join(*(sets.ball((.010 + .012 * (k % 4), .012 * (k // 4) - .070, .021), (.006, .006, .006), 6, 8) for k in range(11))), "#7f9c4a", "plain")
    s.camera((-.30, -1.32, 1.12), (.03, .05, .62), 38)
    s.light("key", (0, .28, .755), power=9)
    s.light("key", (.12, .06, .70), power=2.6, shadow=False)
    s.light("rim", (-1.6, -.9, 1.9), (0, 0, .7), 40)
    s.light("fill", (.4, -2.2, 1.7), (0, 0, .7), 34, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=2.8, accent=(.55, .68, .95), accent_power=.45, key_color=(1.12, .78, .42), fill_power=.62)

    def at(t):
        into, shut = ease(t, .2, 1.7), ease(t, 2.9, 3.9)
        meal.place(np.array((.02, -.36, .66)) * (1 - into) + np.array((.02, .27, .527)) * into if t < 1.75 else (.02, .27, .527))
        door.place((0, -.012, .345), rotation(x=90 * (1 - shut)))
        a = Act(p).stand((.44, -.60), 150, floor=-.52).lean(14)
        edge = np.array((.110, -.040, .024))
        off = ease(t, 1.8, 2.5)
        where = np.array((.02, -.36, .66)) * (1 - into) + np.array((.02, .27, .527)) * into
        where = where + edge + np.array((.10, -.42, .10)) * off
        if t > 2.45:
            where = np.array((.24, -.012, .345)) + rotation(x=90 * (1 - shut)) @ np.array((0, -.055, .43)) + np.array((.02, -.02, .015)) + np.array((.12, -.30, .10)) * (ease(t, 4.0, 4.5) + 1 - ease(t, 2.45, 2.9))
        a.between("R", where, (-.45, .85, -.20), (-.30, .10, -.95), "pinch", elbow=(.8, -.3, -.3), much=.55)
        a.do()
        warm = 1 + swing(t, 1.5, (.05, 1, .2), (.03, 2, .6))
        s.look.exposure = 2.8 * warm
    return at


def tape(ours):
    """A tape of the third of March: a fat slow point and two fast ones. On ours the two come from the far shore, on theirs from here."""
    def make(s):
        from PIL import Image, ImageDraw, ImageFilter
        import ink
        w, h = s.size
        k = w / 1280 * 2
        color = (244, 182, 60) if ours else (120, 216, 236)

        def at(t):
            img = Image.new("RGB", (w * 2, h * 2), (9, 13, 14))
            d = ImageDraw.Draw(img)
            c = np.array((w, h * .98))
            r = h * .90
            d.rounded_rectangle((c[0] - r * 1.75, c[1] - r * .98, c[0] + r * 1.75, c[1] + r * .98), 90 * k, fill=(34, 46, 46))
            for q in (.25, .5, .75, 1.0):
                d.ellipse((c[0] - r * q, c[1] - r * q, c[0] + r * q, c[1] + r * q), outline=(62, 82, 80), width=int(2 * k))
            for a in np.radians(np.arange(0, 180, 30)):
                d.line((c[0] - r * np.cos(a), c[1] - r * np.sin(a), c[0] + r * np.cos(a), c[1] + r * np.sin(a)), fill=(50, 68, 66), width=int(1.4 * k))
            rng = np.random.default_rng(9)
            for y0, sign in ((-.80, -1), (.82, 1)):                 # the two shores
                x = np.linspace(-1.7, 1.7, 60)
                y = y0 + np.cumsum(rng.normal(0, .016, 60)) + .05 * np.sin(x * 3)
                d.line([tuple(c + np.array((a, b)) * r) for a, b in zip(x, y)], fill=(104, 128, 122), width=int(3 * k), joint="curve")
            d.line([tuple(c + np.array((x, .02)) * r) for x in np.linspace(-1.7, 1.7, 2)], fill=(80, 100, 96), width=int(1.6 * k))
            a = 2 * np.pi * t / 3.5
            sweep = Image.new("L", img.size, 0)
            e = ImageDraw.Draw(sweep)
            for i in range(26):
                e.pieslice((c[0] - r, c[1] - r, c[0] + r, c[1] + r), np.degrees(a) - i * 1.6 - 1.7, np.degrees(a) - i * 1.6, fill=int(74 * (1 - i / 26)))
            img.paste((120, 170, 160), (0, 0), sweep)
            d = ImageDraw.Draw(img)
            end = 5.0
            u = min(t, end) / end
            slow = np.array((-.95 + .87 * u, .20 - .16 * u))
            place = np.array((-.02, .02))                            # where the two are in the same second, on both tapes
            start = np.array(((.62, -.92), (.74, -.86))) if ours else np.array(((.70, .92), (.82, .86)))
            goal = np.array((place + (.10, -.050), place + (.17, .005)))
            v = ease(u, .15, 1.0)
            for i in range(2):
                q = start[i] * (1 - v) + goal[i] * v if v > 0 else start[i]
                if t > end:
                    q = goal[i] + (np.array((.62, -.92 if ours else .92)) - goal[i]) * 0
                for g in range(6):
                    b = c + (q - (goal[i] - start[i]) * .028 * g * (1 if t < end else 0)) * r
                    z = (7.5 - g * .9) * k
                    if v > .01:
                        d.ellipse((b[0] - z, b[1] - z, b[0] + z, b[1] + z), fill=tuple(int(x * (1 - g * .15)) for x in color))
            if t < end or (t < end + .9 and int((t - end) * 9) % 2):
                b = c + slow * r
                z = 15 * k * (1 if t < end else 1 + (t - end) * .5)
                d.ellipse((b[0] - z * 1.25, b[1] - z, b[0] + z * 1.25, b[1] + z), fill=(238, 236, 222))
            digits(d, (c[0] + r * .98, c[1] + r * .70), f"17:38:{int(5 + min(t, end)):02d}", 30 * k, (196, 206, 196))
            soft = img.filter(ImageFilter.GaussianBlur(7 * k))
            a = np.asarray(img, np.float32) / 255 + np.asarray(soft, np.float32) / 255 * .55
            a = a.reshape(h, 2, w, 2, 3).mean(axis=(1, 3))
            y = np.arange(h)[:, None, None]
            a = a * (1 - .10 * (np.sin(y * np.pi / 1.5) > 0)) * (1 + .02 * np.sin(2 * np.pi * (y / h - t / 1.75)))
            return a * (.90 + .20 * (ink.screen((h, w), 5.0)[..., None] > -.1))
        return at
    return make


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


film(7, loop=6, name="radar")(tape(True))
film(7, loop=6, name="radarours")(tape(False))


@film(4)
def laundry(s):
    """The briefing room is also the laundry."""
    sets.laundry("day")
    for k, (x, c) in enumerate(((-1.55, "#c9c2ae"), (-.85, "#3f5563"), (1.05, "#e6e2d4"), (1.75, "#c9c2ae"))):
        with sets.Group() as g:
            sets.shirt((0, 0, 0), c, seed=k + 3, name=f"shirt {k}")
        g.place((x, .55, 2.13))
    s.camera((-.55, -3.0, 1.62), (.05, 1.2, 1.02), 25)
    s.sun("key", (.75, -1.25, -1.05), 4.2)
    s.light("key", (.1, -.5, 1.7), power=62, shadow=False)
    s.light("rim", (1.9, -.4, 1.5), (.35, 1.4, .6), 60, spot=26, soft=.7)
    s.light("fill", (0, -3, 2.2), (0, 1, 1), 60, shadow=False)
    s.look.exposure = 1.35

    def at(t):
        q = s.spot([(.35, 1.21, .46)])[0]
        r = .118 * q[2]
        s.after = [suds(t, 4, q, r)]
    return at


def suds(t, period, at, r, dark=(.16, .30, .35), light=(.84, .91, .93), cloth_color=(.78, .30, .22)):
    """Water that goes round behind the porthole."""
    def lay(img):
        h, w = img.shape[:2]
        x0, x1, y0, y1 = int(max(at[0] - r, 0)), int(min(at[0] + r + 1, w)), int(max(at[1] - r, 0)), int(min(at[1] + r + 1, h))
        y, x = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        x, y = (x - at[0]) / r, (y - at[1]) / r
        a = 2 * np.pi * t / period
        inside = np.clip((1 - np.hypot(x, y)) * r + .5, 0, 1)
        level = .12 + .10 * np.sin(x * 3 + 2 * a) + .05 * np.sin(x * 7 - 3 * a)
        water = np.clip((y - level) * r * .5 + .5, 0, 1)
        u, v = x * np.cos(a) + y * np.sin(a), y * np.cos(a) - x * np.sin(a)
        cloth = np.clip((np.sin(u * 5 + 1.5 * np.sin(v * 4)) - .35) * 3, 0, 1) * (np.hypot(u - .1, v) < .72)
        c = np.array((.09, .14, .17)) * (1 - water[..., None]) + np.array(dark) * water[..., None]
        c = c * (1 - cloth[..., None]) + np.array(cloth_color) * (.6 + .4 * water[..., None]) * cloth[..., None]
        foam = np.clip(1 - np.abs(y - level) * r * .16, 0, 1) * (.6 + .4 * np.sin(x * 23 + a * 2))
        c = c * (1 - foam[..., None]) + np.array(light) * foam[..., None]
        shine = np.clip(1 - np.abs(np.hypot(x + .15, y + .2) - .72) * 14, 0, 1) * (x < -.2) * (y < 0)
        c = c + shine[..., None] * .35
        img[y0:y1, x0:x1] = img[y0:y1, x0:x1] * (1 - inside[..., None]) + c * inside[..., None]
        return img
    return lay


@film(4)
def drum(s):
    """Everybody looks at the washing machine. This is what it sees."""
    who = {n: s.who(n) for n in ("cross", "ruth", "voss", "mercer")}
    a = np.linspace(0, 2 * np.pi, 121)[:-1]
    y = np.linspace(-.27, .34, 46)
    p = np.stack((np.repeat(.235 * np.cos(a)[None], 46, 0), np.repeat(y[:, None], 120, 1), np.repeat(.235 * np.sin(a)[None], 46, 0)), axis=-1)
    c = np.where((((np.arange(46)[:, None] % 4) < 1.5) & ((np.arange(120)[None] + (np.arange(46)[:, None] // 4 % 2) * 3) % 6 < 1.5))[..., None], rgb("#11171a"), rgb("#8b979b"))
    with sets.Group() as barrel:
        sets.put("barrel", (p.reshape(-1, 3), sets.grid(p, True)), c.reshape(-1, 3), "metal")
        for k in range(3):
            m = rotation(y=120 * k)
            sets.put(f"fin {k}", sets.shift(sets.soft((.06, .54, .05), (0, .02, -.215), power=.4), (0, 0, 0), m), "#a5b0b3", "metal")
        sets.put("sock", sets.shift(sets.join(sets.soft((.05, .16, .024), (0, 0, 0), power=.5), sets.soft((.05, .06, .09), (0, -.07, .035), power=.5)), (.10, -.12, -.16), rotation(x=20, y=30, z=40)), "#c8502f", "cloth")
    sets.put("ring", sets.shift(sets.lathe([(.150, -.02), (.146, .0), (.150, .03), (.260, .035), (.40, .035)], (0, 0, 0), None, 72), (0, -.27, 0), rotation(x=90)), "#3a4246", "metal")
    sets.put("room", sets.join(sets.box((6, .05, 4), (0, -3.2, 1)), sets.box((6, 4, .05), (0, -1.6, 2.15))), "#b7c4bd", "wall", False)
    sets.put("tube light", sets.box((1.5, .10, .05), (.3, -1.5, 2.08)), "#f4fbff", "lamp", False)
    s.camera((0, .050, -.035), (0, -.9, .105), 17.5)
    s.light("key", (.3, -1.0, 1.75), (0, -.8, .2), 42)
    s.light("key", (0, -.36, -.02), (0, -1, .1), 1.5, shadow=False)
    s.light("rim", (-1.3, -1.7, .9), (0, -.8, .1), 42)
    s.light("fill", (0, .02, .05), (0, -.9, .1), 5, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=2.6, accent=(.60, .86, .95), key_color=(.96, 1.0, .98), fill_power=.5)
    places = {"ruth": (-.18, -.80, -.02, 180 - 12, "hard"), "cross": (.17, -.86, .06, 180 + 10, "calm"), "voss": (-.40, -1.12, .22, 180 - 18, "calm"), "mercer": (.42, -1.16, .24, 180 + 20, "warm")}
    wave = np.linspace(0, 1, 40)

    def at(t):
        barrel.place((0, 0, 0), rotation(y=360 * t / 4))
        for k, (n, (x, y0, z, turn, m)) in enumerate(places.items()):
            b = swing(t, 4, (.006, 1, k * .27))
            f = mood(n, m, blink=blink(t, .7 + k * .8))
            eye = who[n].mid[2]
            Act(who[n], f).stand((x, y0), turn, floor=z - eye + b).lean(8).look((swing(t, 4, (.05, 1, k * .3)), .04, -.05), eyes=.4, tilt=swing(t, 4, (2.5, 1, .1 + k * .2)) + (4 if k % 2 else -4)).do()
        s.after = [slosh(t, 4)]
    return at


def slosh(t, period):
    """Water in the lower part of the picture, seen from just above it."""
    def lay(img):
        h, w = img.shape[:2]
        y, x = np.mgrid[:h, :w].astype(np.float32)
        u, a = (x - w / 2) / h, 2 * np.pi * t / period
        for k, (base, high, c, much) in enumerate(((.80, .030, (.42, .62, .68), .55), (.87, .035, (.30, .50, .57), .75))):
            level = h * (base + high * np.sin(u * 4 + a * (1 + k) + k) + .012 * np.sin(u * 11 - 2 * a) + .10 * u * np.sin(a + k))
            body = np.clip((y - level) * .8, 0, 1) * much
            img = img * (1 - body[..., None]) + np.array(c) * body[..., None]
            foam = np.clip(1.6 - np.abs(y - level) / h * 90 * (1 + .5 * np.sin(u * 37 + a)), 0, 1) * .9
            img = img * (1 - foam[..., None]) + np.array((.93, .97, .98)) * foam[..., None]
        return img
    return lay


@film(4)
def jam(s):
    """The jar, laid out like a body. Slate points at Mercer, Mercer points at Slate."""
    ruth, slate, mercer = (s.who(n) for n in ("ruth", "slate", "mercer"))
    sets.kitchen("noon", photos=photos(), chairs=(), lamp=False)
    y0 = -.60
    sets.put("cloth", sets.box((.34, .24, .004), (0, y0, .752), rotation(z=4)), "#f1ede0", "cloth", False)
    sets.jar((-.065, y0, .794), rotation(z=8) @ rotation(y=90) @ rotation(z=-60), jam="#5b1f4a", full=.0, lid=False)
    sets.put("jam", sets.shift(sets.ball((0, 0, 0), (.030, .034, .010), 10, 18), (-.040, y0 + .005, .766)), "#5b1f4a", "shiny")
    sets.put("lid", sets.lathe([(.0365, 0), (.0368, .014), (.034, .017), (0, .018)], (.115, y0 - .02, .754)), "#c8402c", "shiny")
    sets.spoon((-.11, y0 - .10, .760), 84)
    s.camera((.02, -2.35, 1.36), (.0, .40, 1.135), 27)
    daylight(s, 4.4)
    s.light("key", (-.5, -1.8, 2.0), (0, 0, 1.1), 90, shadow=False)
    s.look.exposure = 1.15

    def at(t):
        b = lambda k: swing(t, 4, (.004, 1, k))
        Act(ruth, mood("ruth", "hard", blink=blink(t, 1.2))).stand((0, 1.42), 0).lean(20 + 200 * b(0)).hand("L", (.30, .98, .82), (.25, -1, -.05), (0, 0, -1), "fist", elbow=(1, .6, .1)).hand("R", (-.30, .98, .82), (-.25, -1, -.05), (0, 0, -1), "fist", elbow=(-1, .6, .1)) \
            .look((.05, -1.0, .95), eyes=.3).do()
        q = swing(t, 4, (.010, 2, .2))
        Act(slate, mood("slate", "hard", blink=blink(t, 2.6))).stand((-1.02, .40), 78).lean(6).hand("L", (-.52, .12, 1.28 + q), (1, -.15, .02), (0, .2, -1), "point", elbow=(-.2, -.9, -.6)).look((.95, .30, 1.62), eyes=.2).do()
        Act(mercer, mood("mercer", "wide", blink=blink(t, .5, 3.3))).stand((1.04, .40), -78).lean(6).hand("R", (.54, .12, 1.32 - q), (-1, -.15, .02), (0, .2, -1), "point", elbow=(.2, -.9, -.6)).look((-.95, .30, 1.58), eyes=.2).do()
    return at


@film(5)
def mercer(s):
    """Late in the evening. Mercer looks at his thumb."""
    p = s.who("mercer")
    sets.kitchen("night", photos=photos(), chairs=(1, 2, 4, 5, 6))
    m = sets.Matchbox()
    m.place((.20, .66, .760), rotation(z=64))
    sets.plate((-.24, -.35, .752))
    s.camera((-.52, -1.02, 1.30), (.36, .74, 1.04), 40)
    lamplight(s, at=(0, .35), rim=70)
    s.look.exposure = .95
    x, y, turn = sets.SEATS[3]

    def at(t):
        v = swing(t, 5, (6, 1, 0), (2, 3, .3))
        w = np.array((.42, .62, 1.045)) + (0, 0, .004 * np.sin(2 * np.pi * t / 5))
        a = Act(p, mood("mercer", "sad", blink=blink(t, 1.4, 3.9))).sit((x - .06, y - .08), turn + 16).lean(9)
        a.rest("L", .75, ahead=.36).hand("R", w, (-.35, -.10, .93), rotation(z=v) @ np.array((-.80, .52, -.25)), "fist", elbow=(.4, .6, -.8), much=.72)
        a.aim("R", 1, (-.25, -.45, .85), (-.10, -.12, 1), (-.05, .02, 1))
        a.look((.36, .60, 1.18), eyes=.45, tilt=5).do()
    return at


@film(7, loop=3)
def cake(s):
    """She takes a deep breath, and the light goes out. All of it."""
    slate, mercer, ruth, noor = (s.who(n) for n in ("slate", "mercer", "ruth", "noor"))
    sets.kitchen("dark", photos=photos(), chairs=())
    tops = sets.cake((0, -.62, .755))
    s.camera((.0, -2.05, 1.30), (.0, .10, 1.135), 31)
    c = np.array((0, -.62, .755))
    s.light("key", c + (0, 0, .30), power=17)
    s.light("key", c + (0, -.05, .34), power=11, shadow=False)
    s.light("rim", (0, .1, 1.84), (0, .1, 0), 118, 150, soft=.25, shadow=True)
    s.light("rim", (0, -.9, 1.7), power=34, shadow=False)
    s.light("fill", (-.6, -4.0, 2.2), (0, .5, 1), 24, shadow=False)
    q = s.spot(tops)
    middle = s.spot([c + (0, 0, .24)])[0]

    def at(t):
        off = 1.0 if t >= 2.5 else 0.0
        if 2.5 <= t < 2.67:
            off = .55
        breath = ease(t, 1.1, 2.3) * (1 - ease(t, 2.6, 3.2))
        flicker = 1 + swing(t, 4, (.05, 5, .1), (.035, 9, .5), (.025, 13, .8))

        def mix(p):
            light = p["light"].copy()
            light[..., 0] = p["light"][..., 0] * (.55 + .75 * off) * flicker + p["light"][..., 1] * .85 * (1 - off)
            light[..., 1] = 0
            light[..., 2] = p["light"][..., 2] * (1 - .72 * off)
            return dict(p, light=light)
        s.before = mix
        s.emit = {9: 1 - off, 12: 1 - off, 10: 1.0}
        s.look = type(s.look)(line=1.6 * s.small, exposure=1.0, key_color=(1.0, 1 - .12 * off, 1 - .42 * off), fill_power=.45, shadow=tuple(np.array((.17, .19, .29)) * (1 - .55 * off)))
        wide = "wide" if t > 2.6 else "warm"
        k = lambda i: swing(t, 4, (.004, 1, i))
        Act(slate, mood("slate", "calm" if t < 2.6 else "wide", blink=blink(t, .5, 4.6), lips="u" if .1 < breath else "x", how=breath)).stand((0, .22), 0, floor=-.16 + k(0)).lean(10 + 6 * breath).look((0, -.62, .92) if t < 2.7 else (.1, -1.6, 1.45), eyes=.4).do()
        Act(mercer, mood("mercer", wide, blink=blink(t, 1.6, 5.4))).stand((-.56, .30), 26, floor=k(.3) - .26).lean(9).look((-.02, -.5, .95) if t < 2.8 else (.05, -.4, 1.9), eyes=.35).do()
        Act(ruth, mood("ruth", wide, blink=blink(t, 2.0, 6.1))).stand((.58, .28), -26, floor=k(.6) - .16).lean(7).look((0, -.5, .95) if t < 2.9 else (.0, -.2, 1.9), eyes=.35).do()
        Act(noor, mood("noor", wide, blink=blink(t, .9, 3.9))).stand((.27, .80), -8, floor=k(.8) + .02).look((0, -.5, 1.0) if t < 3.0 else (.7, .2, 1.8), eyes=.4).do()
        s.after = [glow(middle, 330 * s.small, (1.0, .62, .26), .30 * flicker * (.35 + .65 * off)), flames(t, 4, q, q[:, 2] * .030)]
    return at


@film(6, loop=3)
def printer(s):
    """The old printer writes down everything that is typed."""
    sets.tower("dark", lamps=False)
    outs = np.linspace(.035, .22, 9)
    pages = []
    for k, out in enumerate(outs):
        with sets.Group() as g:
            sets.printer(out=out, name=f"printer {k}")
        pages.append(g)
    q, top = sets.candle((.42, 1.36, .762), .13, .011, "#efe6cf")
    sets.put("candle", q, "#efe6cf", "plain")
    sets.put("saucer", sets.lathe([(0, 0), (.05, .001), (.065, .012), (.062, .013), (.05, .004), (0, .004)], (.42, 1.36, .760)), "#5f8f9c", "china")
    pen = sets.bar((.60, 1.22, .766), (.73, 1.27, .766), .0038)
    sets.put("pencil", pen, "#e9b52c", "plain")
    s.camera((.28, .42, 1.30), (.70, 1.55, .87), 40)
    s.light("key", top + np.array((0, -.01, .035)), power=5.5)
    s.light("key", top + np.array((.10, -.3, .25)), power=2.0, shadow=False)
    s.light("rim", (2.3, 1.6, 1.9), (.9, 1.4, .8), 14)
    s.light("fill", (0, -1, 2.0), (.6, 1.4, .8), 9, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=2.2, key_color=(1.0, .86, .58), shadow=(.09, .11, .19), fill_power=.4)
    flame = s.spot([top])

    def at(t):
        n = min(int(t / 2.4 * len(outs)), len(outs) - 1)
        for k, g in enumerate(pages):
            g.hide(k != n)
        f = 1 + swing(t, 3, (.05, 4, .1), (.035, 7, .5), (.02, 11, .8))
        s.look.exposure = 2.2 * f
        s.after = [glow(flame[0] - (0, 14, 0), 250 * s.small, (1.0, .66, .28), .42 * f), flames(t, 3, flame, flame[:, 2] * .050)]
    return at


@film(5)
def thermos(s):
    """A thermos, and behind it a man who guards it."""
    p = s.who("brandt")
    sets.kitchen("day", photos=photos(), chairs=(0, 1, 2, 3, 4, 5), lamp=False)
    sets.thermos((0, -.55, .752), rotation(z=20))
    rng = np.random.default_rng(2)
    for k in range(5):
        for i in range(1 + k % 3):
            sets.put("coin", sets.lathe([(0, 0), (.0125, 0), (.0125, .002), (0, .002)], (.13 + .045 * k + rng.uniform(-.004, .004), -.72 + .02 * (k % 2), .754 + i * .0022), None, 28), "#c9a24a" if k % 2 else "#b9bec0", "metal")
    s.camera((-.16, -1.62, 1.13), (.03, .30, 1.075), 35)
    daylight(s, 4.6)
    s.light("key", (-.6, -1.6, 1.9), (0, 0, 1.1), 26, shadow=False)
    s.look.exposure = 1.1

    def at(t):
        b = swing(t, 5, (1.2, 1, 0))
        a = Act(p, mood("brandt", "warm", blink=blink(t, 1.1, 3.6))).sit((0, .28), 0, seat=.50).lean(10 + b)
        a.hand("L", (.175, -.20, .795), (-.95, -.30, 0), (0, 0, -1), "rest", elbow=(.9, .5, -.2)).hand("R", (-.165, -.24, .800), (.95, -.24, 0), (0, 0, -1), "rest", elbow=(-.9, .5, -.2))
        a.look((-.3 + .25 * ease(np.sin(2 * np.pi * t / 5), -.3, .3), -1.7, 1.18), eyes=.5).do()
    return at


@film(6, loop=5)
def empty(s):
    """He unscrews the thermos and shows it to you. This is what there is in it."""
    p = s.who("brandt")
    y = np.linspace(0, .25, 60)
    a = np.linspace(0, 2 * np.pi, 97)[:-1]
    q = np.stack((np.repeat(.028 * np.cos(a)[None], 60, 0), np.repeat(.028 * np.sin(a)[None], 60, 0), np.repeat(y[:, None], 96, 1)), axis=-1)
    shade = (.35 + .65 * (np.sin(y * 420)[:, None, None] * .12 + .5 + .4 * np.cos(a * 3 + 1)[None, :, None]))
    sets.put("tube", (q.reshape(-1, 3), sets.grid(q, True)), (rgb("#6f7c80") * shade).reshape(-1, 3), "metal")
    with sets.Group() as cap:
        sets.put("cap", sets.join(sets.disc(.036), sets.lathe([(.030, .001), (.033, .003), (.036, .001)])), "#6f7a7e", "metal")
        sets.put("seal", sets.lathe([(.022, -.002), (.026, -.004), (.029, -.002)]), "#b5392c", "plain")
        sets.put("mark", sets.box((.020, .003, .001), (0, 0, -.002)), "#3a4246", "plain", False)
    s.camera((0, 0, .172), (0, .0, 1), 21)
    sets.put("sky", sets.box((6, 6, .02), (0, 0, 4)), "#8fc3d6", "window", False)
    s.light("key", (.5, -.9, .9), (0, .1, .55), 13)
    s.light("rim", (-.7, .5, .7), (0, .1, .55), 13)
    s.light("fill", (0, 0, .26), (0, .05, .6), 1.2, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=2.6, accent=(1.0, .72, .46), fill_power=.7)

    def at(t):
        turn, away = ease(t, .1, 1.5), ease(t, 1.4, 2.3)
        cap.place((-.12 * away, .05 * away, .2505 + .010 * turn + .10 * away), rotation(z=-500 * turn, y=-40 * away))
        dark = 1 - ease(t, 1.35, 2.0)
        f = mood("brandt", "calm" if t < 3.4 else "sad", blink=blink(t, 3.2, 4.7))
        # He bends over it, so that his face is straight above.
        e = p.mid
        whole = rotation(z=180) @ rotation(x=86)
        aim = np.array((.0, -.005, .60 + .012 * np.sin(2 * np.pi * t / 6)))
        Act(p, f, gaze=(swing(t, 6, (3, 1, 0)), 0)).do().pose(face=f, root=(whole, aim - whole @ e), gaze=(swing(t, 6, (3, 1, 0)), -2))
        s.look.exposure = 2.6 * (1 - .93 * dark)
        s.emit = {10: 1 - .97 * dark}
        s.dark = .55
    return at


# --- Act two -----------------------------------------------------------------------------------------------------------

@film(4)
def broom(s):
    """Ruth sweeps a place on which nothing stands. It rains sideways."""
    p = s.who("ruth")
    sets.put("ground", sets.box((60, 60, .02), (0, 20, -.01)), "#6d777a", "plain", False)
    line = [sets.box((.16, 7.5, .004), (x, 1.2, .003)) for x in (-3.4, 3.4)] + [sets.box((6.9, .16, .004), (0, 4.9, .003))]
    line += [sets.box((.95, .22, .004), (.3, 2.6, .004)), sets.shift(sets.box((.22, 1.7, .004)), (.45, 1.75, .004), rotation(z=-18))]         # the seven on the ground
    sets.put("paint", sets.join(*line), "#e3c65a", "plain", False)
    sets.put("hangar", sets.join(sets.box((26, 6, 5.4), (6, 25, 2.7)), sets.box((9, 5, 3.4), (-17, 24, 1.7))), "#4c585d", "plain", False)
    sets.put("gate", sets.join(*(sets.box((3.4, .1, 4.4), (x, 21.9, 2.2)) for x in (0, 3.6, 7.2, 10.8))), "#39454a", "plain", False)
    image = np.repeat(np.linspace(0, 1, 30)[:, None, None] * (rgb("#8b989d") - rgb("#525e66")) + rgb("#525e66"), 8, axis=1)
    c, colors = sets.picture(image, 120, 30, (0, 45, 14))
    sets.put("sky", c, colors, "window")
    with sets.Group() as g:
        sets.put("stick", sets.bar((0, 0, .10), (0, 0, 1.45), .013), "#b98d56", "plain")
        sets.put("head", sets.box((.34, .06, .05), (0, 0, .105)), "#c4452d", "plain", False)
        sets.put("hair", sets.join(*(sets.bar((x, y, .09), (x * 1.12, y * 1.6, -.002), .006, 5) for x in np.linspace(-.155, .155, 13) for y in (-.018, .018))), "#cbb489", "plain")
    s.camera((-.5, -4.3, 1.25), (-.35, 1.4, 1.02), 30)
    s.light("key", (-9, -7, 13), (0, 0, 0), 5200)
    s.light("rim", (9, 9, 4), (0, 0, 1), 2600)
    s.light("fill", (0, -9, 6), (0, 0, 0), 2300, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=1.0, accent=(.70, .84, .92), accent_power=.5, fill_power=.62, shadow=(.20, .23, .30))

    def at(t):
        a = 2 * np.pi * t / 2
        reach = .30 * np.sin(a)
        lift = .05 * max(np.cos(a), 0)
        low = np.array((-.50 - reach, .55, lift))
        high = np.array((-.02 - reach * .12, 1.05, 1.34))
        up = (high - low) / np.linalg.norm(high - low)
        side = np.cross((0, 1.0, 0), up)
        side /= np.linalg.norm(side)
        turn = np.stack((side, np.cross(up, side), up), axis=1)
        g.place(low, turn)
        q = Act(p, mood("ruth", "hard", press=.3)).stand((.10, 1.38), -28 + 5 * np.sin(a)).lean(20, side=-2, turn=7 * np.sin(a))
        q.turns["upperleg01.L"], q.turns["upperleg01.R"] = rotation(y=7, x=-9), rotation(y=-7, x=5)
        q.turns["lowerleg01.L"], q.turns["lowerleg01.R"] = rotation(x=9), rotation(x=5)
        q.around("L", low + up * 1.36, (-.75, -.6, .1), (-.3, -.3, -.9), "grip", elbow=(.8, .2, -.4)).around("R", low + up * .92, (.55, -.8, .1), (.5, .5, .5), "grip", elbow=(-.8, .3, -.3))
        q.look((-.8, .2, .2), eyes=.3).do()
        s.after = [rain(t, 2, much=.30, slant=.95, long=(24, 80), size=s.small, count=330, speed=(4, 8)), rain(t, 2, much=.22, slant=.85, long=(10, 26), size=s.small * .6, count=420, speed=(3, 5), seed=6)]
    return at


def hut_table(empty=False):
    sets.hut("storm")
    sets.table((-.15, .10), .72, .98, .72, "#8a6340")
    sets.chair((-.72, .12), 90, "#6d4d33", name="chair a")
    sets.chair((.42, .12), -90, "#6d4d33", name="chair b")


@film(4)
def hut(s):
    """The hut at the end of the runway: a stove, two chairs, a pot."""
    hut_table()
    for k, x in enumerate((-.33, .06)):
        sets.plate((x, .02, .722), soup="#b9803a", name=f"plate {k}")
        sets.spoon((x + .15, -.02, .727), 180, name=f"spoon {k}")
    sets.salt((-.13, .24, .722))
    sets.put("bread", sets.soft((.26, .13, .11), (-.02, .42, .775), rotation(z=22), power=.55), "#a8713a", "cloth")
    sets.put("lamp", sets.join(sets.lathe([(0, 0), (.06, 0), (.065, .03), (.03, .05), (.03, .06)], (-.36, .42, .722)), sets.lathe([(.034, .21), (.040, .23), (.02, .25), (0, .25)], (-.36, .42, .722))), "#c9a24a", "metal")
    sets.put("lamp glass", sets.lathe([(.030, .06), (.048, .10), (.044, .17), (.032, .21)], (-.36, .42, .722)), "#ffd98a", "flame")
    s.camera((-.42, -2.35, 1.42), (.08, .55, .93), 28)
    s.light("key", (-.36, .42, 1.02), power=15)
    s.light("key", (.86, .62, .34), power=9, shadow=False)
    s.light("key", (-.2, -.5, 1.7), power=11, shadow=False)
    s.light("rim", (-.55, 1.35, 1.45), (-.1, 0, .7), 26, spot=70, soft=.9)
    s.light("fill", (0, -2.5, 1.9), (0, .5, 1), 15, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=1.35, key_color=(1.0, .84, .58), accent=(.62, .78, .95), accent_power=.5)
    pot = s.spot([(1.02, .95, .79)])[0]
    plates = s.spot([(-.33, .02, .76), (.06, .02, .76)])

    def at(t):
        f = 1 + swing(t, 4, (.05, 5, .1), (.04, 9, .5), (.03, 14, .8))
        s.look.exposure = 1.35 * f
        s.emit = {11: f}
        s.after = [rain(t, 2, s.mask(10), much=.55, slant=.55, long=(10, 34), size=s.small, count=900, speed=(5, 9)), steam(t, 4, pot, 34 * s.small, 130 * s.small), steam(t, 4, plates[0], 20 * s.small, 70 * s.small, much=.3, seed=3), steam(t, 4, plates[1], 20 * s.small, 70 * s.small, much=.3, seed=5)]
    return at


@film(6, loop=4)
def salting(s):
    """She salts her soup a second time."""
    p = s.who("voss", hair=None)
    sets.hut("storm")
    sets.table((0, .1), .9, 1.2, .72, "#8a6340")
    c = np.array((0, -.10, .722))
    sets.plate(c, soup="#b9803a")
    sets.spoon(c + (.17, .02, .005), 170)
    with sets.Group() as cellar:
        sets.salt((0, 0, 0))
    s.camera(c + (-.36, -.70, .34), c + (.02, .02, .125), 46)
    s.light("key", c + (-.55, .10, .75), c, 11)
    s.light("rim", c + (.6, .5, .35), c, 9)
    s.light("fill", c + (0, -.8, .4), c, 4, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=2.1, key_color=(1.0, .86, .62), accent=(1.0, .60, .26), accent_power=.7)
    grains = np.random.default_rng(4).uniform(0, 1, (46, 4))
    dish = s.spot([c + (0, 0, .035)])[0]

    def at(t):
        going = 1 - ease(t, 2.3, 2.6)
        shake = going * np.sin(2 * np.pi * t * 3)
        q = c + (.018, .006, .235) + np.array((.0, 0, .012)) * shake
        m = rotation(x=8, y=-142 + 6 * shake)
        cellar.place(q, m)
        a = Act(p).stand((.02, .52), 0, floor=-.36).lean(8)
        a.around("R", q + m @ np.array((0, 0, .020)), (.95, -.30, -.10), (.25, .25, -.95) if False else (.18, .62, -.75), "grip", elbow=(-.8, .4, .1), much=.92).do()
        mouth = s.spot([q + m @ np.array((0, 0, .085))])[0]

        def fall(img):
            for u, v, w, o in grains:
                k = (t * 1.5 + u) % 1
                if k * 1.0 / 1.5 > t or t - k / 1.5 > 2.35:         # only what has left the cellar while it was shaken
                    continue
                x, y = mouth[0] + (v - .5) * 16 * s.small * (1 + k), mouth[1] + (dish[1] + (w - .5) * 20 * s.small - mouth[1]) * k * k
                r = max(1.5 * s.small, 1)
                img[int(y - r):int(y + r + 1), int(x - r):int(x + r + 1)] = (.97, .97, .93)
            return img
        s.after = [steam(t, 2, dish, 60 * s.small, 190 * s.small, much=.26), fall]
    return at


def watch(p, side="L"):
    """Her watch: it stands at nineteen past six, and the glass is cracked."""
    b = p.body
    i, j = b.index[f"lowerarm02.{side}"], b.index[f"wrist.{side}"]
    d = unit3(b.head[j] - b.head[i])
    from acting import Hand
    back = -Hand(p, side).palm
    back = unit3(back - d * (back @ d))
    m = np.stack((np.cross(d, back), d, back), axis=1)
    at = b.head[j] - d * .030
    hub = at + back * .0275
    q = lambda shape: sets.shift(shape, hub, m)
    parts = [("case", sets.join(sets.lathe([(.0165, -.004), (.0185, -.002), (.0185, .003), (.0160, .005)]), sets.ball((.0195, 0, 0), (.003, .0025, .0025), 8, 10)), "#c9ced2", 5), ("face", sets.disc(.0162, (0, 0, .0036)), "#efe9d8", 6)]
    short, long = np.radians(90 - (6 + 19 / 60) * 30), np.radians(90 - 19 * 6)
    for a, l, w in ((short, .0085, .0016), (long, .0135, .0011)):
        parts.append(("hand", sets.shift(sets.box((l, w, .0006), (l / 2, 0, 0)), (0, 0, .0044), rotation(z=np.degrees(a))), "#22262a", 6))
    parts.append(("marks", sets.join(*(sets.shift(sets.box((.0024, .0008, .0004), (.0138, 0, .0040)), (0, 0, 0), rotation(z=30 * k)) for k in range(12))), "#22262a", 6))
    parts.append(("crack", sets.join(sets.box((.013, .0005, .0005), (.004, .004, .0052), rotation(z=38)), sets.box((.009, .0005, .0005), (.008, -.001, .0052), rotation(z=-24)), sets.box((.007, .0004, .0005), (.001, .009, .0052), rotation(z=80))), "#8fa3ab", 6))
    for name, shape, color, index in parts:
        pts, f = q(shape)
        p.add(name, pts, f, rgb(color), (name + " mat", index, {}), bones=None, only=None, flat=index == 6)
    a = np.linspace(0, 2 * np.pi, 40, endpoint=False)
    r = .0268
    ring = np.stack([(at + np.outer(np.cos(a) * r * 1.02, back) + np.outer(np.sin(a) * r * 1.12, m[:, 0]) + d * y) for y in np.linspace(-.008, .008, 5)])
    p.add("strap", ring.reshape(-1, 3), sets.grid(ring, True), rgb("#6b3f28"), ("strap mat", 4, {}))


def unit3(v):
    return v / np.linalg.norm(v)


@film(7, loop=6)
def sign(s):
    """The report has one page. You sign."""
    import cast
    from people import Person
    p = Person({k: v for k, v in cast.LOOKS["voss"].items() if k not in ("hair", "hairs")})
    watch(p)
    p.build()
    c = np.array((0, -.46, .76))
    sets.put("table", sets.box((3, 1.6, .05), (0, -.70, .735)), "#5a4330", "wood", False)
    sets.put("sheet", sets.box((.21, .29, .0008), c + (0, .01, .0010), rotation(z=-7)), "#f1eee2", "plain", False)
    rng, m = np.random.default_rng(8), rotation(z=-7)
    words = []
    for k in range(10):
        x = -.082
        y = .115 - k * .0145
        while x < (.075 if k % 4 != 3 else .01):
            w = rng.uniform(.007, .022)
            words.append(sets.shift(sets.box((w, .0030, .0003), (x + w / 2, y, .0020)), c + (0, .01, 0), m))
            x += w + .0045
    words.append(sets.shift(sets.box((.095, .0007, .0003), (.030, -.086, .0020)), c + (0, .01, 0), m))
    sets.put("words", sets.join(*words), "#39424a", "plain", False)
    # The signature, stroke by stroke.
    u = np.linspace(0, 1, 90)
    path = np.stack((-.014 + .082 * u, -.080 + .010 * np.sin(u * 26) * (1 - .55 * u) + .010 * np.exp(-((u - .06) / .05) ** 2), np.full(90, .0022)), axis=1) @ m.T + c + (0, .01, 0)
    strokes = []
    for k in range(0, 87, 3):
        with sets.Group() as g:
            sets.put("ink", sets.tube(path[k:k + 4], .00085, 6, 6), "#20304a", "plain")
        strokes.append(g)
    with sets.Group() as pen:
        sets.put("pen", sets.lathe([(0, .004), (.0030, .018), (.0048, .026), (.0056, .050), (.0060, .10), (.0056, .135), (.003, .142), (0, .143)], (0, 0, 0), None, 24), "#1f2a33", "shiny")
        sets.put("nib", sets.lathe([(0, 0), (.0011, .004), (.0030, .018), (0, .020)], (0, 0, 0), None, 16), "#d8b45a", "metal")
        sets.put("ring", sets.lathe([(.0061, .094), (.0066, .096), (.0066, .100), (.0061, .102)], (0, 0, 0), None, 24), "#d8b45a", "metal")
    s.camera(c + (.10, -.30, .52), c + (.03, -.005, .010), 54)
    s.light("key", c + (-.5, .1, .6), c, 11)
    s.light("rim", c + (.7, .3, .3), c, 8)
    s.light("fill", c + (0, -.5, .7), c, 3, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.45, key_color=(1.0, .90, .72), accent=(.52, .70, .95), accent_power=.5)

    def at(t):
        v = ease(t, 2.6, 4.9) * .999
        for k, g in enumerate(strokes):
            g.hide(k >= v * len(strokes))
        now = path[int(v * 89)]
        up = .030 * (1 - ease(t, .3, 1.3)) + (.006 * (1 - ease(t, 2.4, 2.6)) if t < 2.6 else 0) + .035 * ease(t, 5.1, 5.7)
        nib = now + (0, 0, up) + np.array((swing(t, 1, (.0006, 3, .1)), swing(t, 1, (.0006, 4, .4)), 0)) * (1 if t < 2.5 or t > 5 else .2)
        lean = unit3(np.array((-.38, .42, .82)))
        side = unit3(np.cross((0, 1.0, 0), lean))
        turn = np.stack((side, np.cross(lean, side), lean), axis=1)
        pen.place(nib, turn)
        a = Act(p).sit((0, -.02), 0, seat=.44).lean(12)
        a.hand("L", c + (.215, .075, .030), (-.95, -.30, -.03), (0, .05, -1), "rest", elbow=(.8, .5, .1))
        a.between("R", nib + lean * .030, (.62, -.62, -.42), (.62, .55, -.42), "pen", elbow=(-.7, .5, -.1), much=.82).do()
    return at


@film(8, loop=6)
def left(s):
    """One lamp in black water. The other lights are going the wrong way."""
    p = s.who("harbor", wears=[("suit", dict(color="#4f5f6b", seed=3)), ("float", dict()), ("collar", dict(kind="stand", color="#55666f", gap=30, high=.30))])
    me = np.array((-.62, 2.05, 0))
    with sets.Group():
        water = sets.put("sea", sets.sea(.35, 90, 1.25, 0), "#22364a", "water")
    image = np.repeat(np.linspace(0, 1, 50)[:, None, None] ** 1.6 * (rgb("#22344f") - rgb("#060a14")) + rgb("#060a14"), 12, axis=1)
    c, colors = sets.picture(image, 340, 70, (0, 120, 34))
    sets.put("sky", c, colors, "window")
    lamp = me + (-.115, -.07, .345)
    with sets.Group() as g:
        sets.put("lamp", sets.ball((0, 0, 0), (.020, .020, .026), 12, 18), "#fff3c4", "lamp")
    s.camera((0, 0, .52), (-.05, 9, 1.55), 27)
    k1 = s.light("key", lamp + (-.05, -.16, .10), power=3.0, shadow=False)
    s.light("rim", (-9, 40, 16), (0, 2, 0), 9000)
    s.light("rim", (3, 5, 4), (-.6, 2, .3), 60)
    s.light("fill", (0, -3, 6), (0, 6, 0), 260, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=2.0, key_color=(1.0, .86, .52), accent=(.40, .58, .86), accent_power=.55, fill=(.30, .42, .70), fill_power=.6, shadow=(.07, .09, .16), shine=.5)
    seven = [(-.40, .0), (-.24, .035), (-.08, .07), (.08, .075), (.24, .04), (.40, .005)]
    glints = np.random.default_rng(5)
    marks = glints.uniform(0, 1, (60, 3))

    def at(t):
        ink_move = __import__("ink")
        ink_move.move(water, sets.sea(.35, 90, 1.25, (t % 4) / 4)[0])
        bob = swing(t, 4, (.030, 2, .1), (.012, 3, .4))
        g.place(lamp + (0, 0, bob))
        a = Act(p, mood("harbor", "sad")).stand(me[:2], 176 + swing(t, 4, (2, 1, .2)), floor=.17 - p.mid[2] + .36 + bob).lean(-9)
        a.hand("L", me + (.30, .08, .035 + bob), (.3, -.9, .1), (0, 0, -1), "flat", elbow=(.8, .3, -.3)).hand("R", me + (-.36, .10, .02 + bob), (-.3, -.9, .1), (0, 0, -1), "flat", elbow=(-.8, .3, -.3))
        a.look((.2, 40, 12), eyes=.2).do()
        on = .35 + .65 * (np.sin(2 * np.pi * t / 2) > -.35)
        s.others[k1][3] = 3.0 * on
        s.others[k1][1] = lamp + (-.05, -.16, .10 + bob)
        s.emit = {9: on}
        h, w = s.size[1], s.size[0]
        away = ease(t, 0, 6.2)

        def lights(img):
            for k, (x, y) in enumerate(seven):
                z = 1 / (1 + away * 9)
                at2 = (w * (.56 + x * .55 * z), h * (.32 - (.17 + y) * z * 1.1 + away * .035))
                much = 1 - ease(t, 5.0 + k * .12, 6.0 + k * .06)
                if much <= 0:
                    continue
                r = (9 * z + 1.6) * s.small
                img = glow(at2, r * 7, (.72, .90, 1.0), .75 * much, 4)(img)
                yy, xx = np.mgrid[:h, :w]
                d = np.clip((r - np.hypot(xx - at2[0], yy - at2[1])) + .5, 0, 1)[..., None] * much
                img = img * (1 - d) + d * np.array((.95, 1.0, 1.0))
            return img
        here = s.spot([lamp + (0, 0, bob)])[0]
        s.after = [glow(here, 150 * s.small, (1.0, .80, .42), .65 * on), lights]
    return at


# --- Act three ---------------------------------------------------------------------------------------------------------

def looking_out(hour, storm=False):
    """The tower, by day or by night."""
    def make(s):
        night = hour in ("night", "storm")
        sets.tower(hour, lamps=hour == "night")
        sets.printer(out=.05)
        sets.put("cup", sets.lathe([(0, 0), (.036, 0), (.040, .09), (.036, .09), (.033, .008), (0, .008)], (.52, 1.30, .76)), "#c4452d", "china")
        sets.put("list", sets.box((.21, .29, .002), (.27, 1.28, .762), rotation(z=12)), "#efe9d8", "plain", False)
        sets.put("pencil", sets.bar((.22, 1.24, .768), (.34, 1.31, .768), .0038), "#e9b52c", "plain")
        sets.chair((-.35, .55), 180, "#3f4b50")
        s.camera((.55, -1.65, 1.58), (-.12, 1.5, 1.08), 27)
        if night:
            s.light("key", (-.9, .9, 1.65), (-.6, 1.5, .8), 15)
            s.light("key", (-.15, 1.05, 1.0), power=4, shadow=False)
            s.light("fill", (0, -2, 2), (0, 1, 1), 22, shadow=False)
        else:
            s.sun("key", (.9, -1.1, -.75), 4.4)
            s.light("key", (0, -.6, 1.9), power=30, shadow=False)
            s.light("fill", (0, -2, 2), (0, 1, 1), 60, shadow=False)
        s.light("rim", (0, 1.7, 2.1), (0, .8, .7), 26)
        s.look = type(s.look)(line=1.6 * s.small, exposure=1.5 if night else 1.1, key_color=(1.0, .88, .66) if night else (1, 1, 1), accent=(.45, .85, 1.0))
        screen = s.spot([(-.15, 1.255, .99)])[0]

        def at(t):
            f = 1 + swing(t, 4, (.02, 5, .1), (.02, 9, .5))
            s.emit = {9: f, 12: 1.0}
            s.after = [sweep(t, 4, screen, .150 * screen[2])]
            if hour == "storm":
                s.after.append(rain(t, 2, s.mask(10), much=.45, slant=.6, long=(12, 44), size=s.small, count=900, speed=(5, 9)))
        return at
    return make


def sweep(t, period, at, r, color=(.45, .95, .80)):
    """The turning line on a round screen."""
    def lay(img):
        h, w = img.shape[:2]
        y, x = np.mgrid[:h, :w].astype(np.float32)
        x, y = (x - at[0]) / r, (y - at[1]) / r
        d = np.hypot(x, y)
        a = (np.arctan2(x, -y) / (2 * np.pi) - t / period) % 1
        v = np.clip((1 - d) * r, 0, 1) * (.10 + .55 * (1 - ((-a) % 1)) ** 5 + .30 * (np.abs((d * 3) % 1 - .5) > .5 - .02 * 60 / r))
        return img * (1 - v[..., None] * .5) + np.array(color) * v[..., None]
    return lay


film(4, name="tower")(looking_out("night"))
film(4, name="towerday")(looking_out("day"))
film(4, name="towerstorm")(looking_out("storm"))


STAR = [(np.sin(a) * r, np.cos(a) * r) for a, r in zip(np.radians(np.arange(0, 360, 36)), [1, .42] * 5)]


def inside(poly, x, y):
    """Which points lie in a polygon."""
    out = np.zeros(x.shape, bool)
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        cross = (y0 > y) != (y1 > y)
        out ^= cross & (x < (x1 - x0) * (y - y0) / (y1 - y0 + 1e-12) + x0)
    return out


@film(6, loop=5)
def brush(s):
    """The same aircraft, two tins of paint."""
    import ink
    p = s.who("hunter", hair=None, wears=[("suit", dict(color="#34393d", seed=3)), ("collar", dict(kind="stand", color="#24282c", gap=30, high=.3))])
    nx, nz = 640, 320
    x, z = np.meshgrid(np.linspace(-.75, .75, nx), np.linspace(.40, -.35, nz))
    skin = np.stack((x, .22 * z * z * 1.4 - .10 * np.abs(z), z + 1.2), axis=-1).reshape(-1, 3)
    base = np.repeat(rgb("#8c979c")[None], nx * nz, axis=0)
    fx, fz = x.reshape(-1), z.reshape(-1)
    base[(np.abs(fx + .02 - .02 * fz) < .0016) | (np.abs(fz - .245) < .0016) | (np.abs(fx - .60) < .0016)] = rgb("#5c666b")
    for q in np.arange(-.74, .75, .045):
        base[(np.hypot(fx - q, fz - .232) < .0042) | (np.hypot(fx - .02 * 0 + .035, fz - q) < .0042)] = rgb("#6b767b")
    ring = np.hypot(fx + .44, fz + .02)                                  # the emblem of the other side, half painted over
    cover = fz + .02 < .035 + .02 * np.sin(fx * 60)
    base[(np.abs(ring - .128) < .014) & ~cover] = rgb("#8fd6e8")
    base[(ring < .035) & ~cover] = rgb("#8fd6e8")
    base[(ring < .17) & cover & (np.abs(fx + .44) < .155)] = rgb("#a2adb1")
    skin_object = sets.put("skin", (skin, sets.grid(skin.reshape(nz, nx, 3))), base, "shiny")
    cx, cz, size = .235, .015, .155
    star = [(cx + a * size, cz + b * size) for a, b in STAR]
    of = inside(star, fx, fz)
    angle = (np.degrees(np.arctan2(fx - cx, fz - cz)) % 360) / 360
    far = np.hypot(fx - cx, fz - cz) / size
    tins = [((-.17, -.33, .925), "#8fd6e8"), ((.0, -.36, .925), "#f4b63c")]
    for k, (q, c) in enumerate(tins):
        sets.put(f"tin {k}", sets.lathe([(0, 0), (.055, 0), (.055, .105), (.058, .108), (.052, .108), (.052, .095), (0, .095)], q), "#b7bec1", "metal")
        sets.put(f"paint {k}", sets.disc(.051, np.add(q, (0, 0, .098))), c, "shiny")
        sets.put(f"drop {k}", sets.join(sets.ball(np.add(q, (.030, -.047, .085)), (.012, .006, .030), 10, 14), sets.ball(np.add(q, (.006, -.055, .095)), (.010, .005, .016), 10, 14)), c, "shiny")
    sets.put("board", sets.box((1.8, .34, .03), (0, -.36, .909)), "#7a5a3a", "wood", False)
    with sets.Group() as g:
        sets.put("handle", sets.lathe([(0, .050), (.006, .055), (.005, .10), (.0075, .17), (.004, .235), (0, .238)], (0, 0, 0), None, 20), "#b5392c", "shiny")
        sets.put("tin", sets.lathe([(.0070, .030), (.0074, .058), (.0060, .062)], (0, 0, 0), None, 20), "#c8ccd0", "metal")
        sets.put("hair", sets.lathe([(0, 0), (.0035, .006), (.0070, .018), (.0070, .032), (0, .033)], (0, 0, 0), None, 20), "#f4b63c", "plain")
    s.camera((.02, -1.28, 1.17), (.045, 0, 1.150), 42)
    s.light("key", (-.9, -1.4, 2.2), (.1, 0, 1.2), 60)
    s.light("rim", (1.3, -.5, 1.0), (.1, 0, 1.2), 30)
    s.light("fill", (0, -2, 1.2), (0, 0, 1.2), 16, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.5, accent=(1.0, .72, .30), accent_power=.35)

    state = {}

    def at(t):
        u = np.clip(t / 4.8, 0, 1) * 1.04
        done = of & (angle < u + .02 * np.sin(far * 21))
        c = base.copy()
        c[done] = rgb("#f4b63c")
        if done.sum() != state.get("done"):
            state["done"] = done.sum()
            ink.paint(skin_object.data, c)
            skin_object.data.update()
            ink.CHANGED["yes"] = True
        a = 2 * np.pi * min(u, 1)
        k = .55 + .35 * np.sin(t * 9)
        edge = size * (.42 + .30 * abs(np.cos(2.5 * a)))
        off = ease(t, 4.9, 5.4)
        tip = np.array((cx + np.sin(a) * edge * k, -.006 - .06 * off, 1.2 + cz + np.cos(a) * edge * k)) + np.array((.02, 0, -.01)) * off
        lean = unit3(np.array((.52, -.62, .05)))
        side = unit3(np.cross((0, 0, 1.0), lean))
        g.place(tip, np.stack((side, np.cross(lean, side), lean), axis=1))
        q = Act(p).stand((.62, -.62), 180 + 8, floor=-.12).lean(4)
        q.between("L", tip + lean * .115, (-.80, .55, .18), (-.35, .30, -.85), "pen", elbow=(.7, -.4, -.6), much=.85).do()
    return at


def snapshot(kind, wide=126, high=88):
    """A photograph of the hidden airfield, seen from above: grain, and two aircraft wing to wing."""
    from PIL import Image, ImageDraw
    k = 6
    img = Image.new("RGB", (wide * k, high * k), (62, 74, 78))
    d = ImageDraw.Draw(img)
    turn = {0: 18, 1: -9, 2: 40}[kind]
    zoom = {0: 1.0, 1: 1.9, 2: .75}[kind]
    c = np.array((wide / 2, high / 2 + (4 if kind == 1 else 0)))
    m = rotation(z=turn)[:2, :2]
    q = lambda pts, at=(0, 0): [tuple((c + (m @ (np.array(p) + at)) * zoom) * k) for p in pts]
    rng = np.random.default_rng(kind)
    for _ in range(70):
        x, y = rng.uniform(0, wide), rng.uniform(0, high)
        d.line([(x * k, y * k), ((x + rng.uniform(3, 9)) * k, (y + rng.uniform(-1, 1)) * k)], fill=(74, 88, 92), width=k)
    d.polygon(q([(-90, -17), (90, -17), (90, 17), (-90, 17)]), fill=(150, 152, 146))
    for x in range(-88, 90, 14):
        d.polygon(q([(x, -.8), (x + 7, -.8), (x + 7, .8), (x, .8)]), fill=(222, 220, 208))
    d.polygon(q([(-34, -46), (30, -46), (30, -18), (-34, -18)]), fill=(96, 98, 94))
    plane = [(0, -13), (1.8, -7), (2.3, -2), (10, 5), (10, 7.5), (2.6, 5.5), (2.4, 9), (5.4, 12), (5.4, 13.4), (0, 12), (-5.4, 13.4), (-5.4, 12), (-2.4, 9), (-2.6, 5.5), (-10, 7.5), (-10, 5), (-2.3, -2), (-1.8, -7)]
    for x, color in ((-13, (143, 214, 232)), (11, (244, 182, 60))):
        d.polygon(q([(a + 2.0, b + 2.6) for a, b in plane], (x, 0)), fill=(92, 94, 92))
        d.polygon(q(plane, (x, 0)), fill=(196, 202, 202))
        e = c + (m @ np.array((x + (5.6 if x > 0 else -5.6), 4.6))) * zoom
        r = 2.0 * zoom
        if x < 0:
            d.ellipse(((e[0] - r) * k, (e[1] - r) * k, (e[0] + r) * k, (e[1] + r) * k), outline=color, width=int(1.1 * k * zoom ** .5))
        else:
            d.polygon([tuple((e + np.array((a, -b)) * r * 1.3) * k) for a, b in STAR], fill=color)
    d.ellipse([tuple((c + (m @ np.array((22.5, 1))) * zoom + (-1.2 * zoom, -1.2 * zoom)) * k), tuple((c + (m @ np.array((22.5, 1))) * zoom + (1.2 * zoom, 1.2 * zoom)) * k)], fill=(40, 42, 44))
    a = np.asarray(img.resize((wide, high), Image.LANCZOS), np.float32) / 255
    a = a * .86 + a.mean(axis=2, keepdims=True) * .14
    a = np.clip((a - .5) * 1.15 + .60 + rng.normal(0, .018, (high, wide, 1)), 0, 1)
    out = np.ones((high + 14, wide + 14, 3), np.float32) * np.array((.94, .93, .88))
    out[7:-7, 7:-7] = a
    return out


@film(4)
def photos_line(s):
    """The photographs hang on the line, between the work shirts."""
    sets.laundry("dark", line=False)
    sets.put("line", sets.tube([(-1.6, .1, 1.60), (0, .1, 1.545), (1.6, .1, 1.60)], .003), "#e8e2d0", "plain")
    hang = []
    for k, (x, kind, tilt) in enumerate(((-.36, 0, 3), (-.01, 1, -2), (.34, 2, 2.5))):
        with sets.Group() as g:
            shape, colors = sets.picture(snapshot(kind), .295, .215, (0, 0, -.125))
            sets.put(f"photo {k}", shape, colors, "plain")
            sets.put(f"pegs {k}", sets.join(*(sets.box((.010, .014, .050), (q, 0, -.004)) for q in (-.11, .11))), "#c49a5e", "wood", False)
        hang.append((g, x, tilt))
    for k, (x, c) in enumerate(((-.92, "#c9c2ae"), (.92, "#3f5563"))):
        with sets.Group() as g:
            sets.shirt((0, 0, 0), c, seed=k + 3, name=f"shirt {k}")
        g.place((x, .1, 1.555))
    s.camera((-.06, -1.12, 1.40), (.0, .1, 1.42), 38)
    s.light("key", (-.5, -1.2, 2.1), (0, .1, 1.4), 58, spot=44, soft=.6)
    s.light("rim", (1.2, .9, 1.7), (.3, 1.8, 1.4), 9)
    s.light("fill", (0, -1.4, 1.4), (0, 0, 1.4), 14, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=1.8, key_color=(1.0, .84, .74), accent=(1.0, .26, .16), accent_power=.8, shadow=(.16, .06, .07), fill=(.85, .30, .24), fill_power=.5)

    def at(t):
        for k, (g, x, tilt) in enumerate(hang):
            g.place((x, .1, 1.548 + .02 * abs(x)), rotation(x=swing(t, 4, (3.0, 1, k * .2), (1.0, 2, k * .3)), y=tilt * .4 + swing(t, 4, (.6, 1, k * .4))))
    return at


FILMS["photos"] = dict(FILMS.pop("photos_line"))


@film(5)
def kessler(s):
    """She has eaten four plates of soup. This is the fifth."""
    p = s.who("kessler")
    sets.kitchen("night", photos=photos(), chairs=(0, 2, 3, 4), lamps=True)
    for k in range(4):
        sets.plate((-.10, .52, .752 + k * .011), name=f"empty {k}")
    sets.plate((-.34, -.02, .752))
    sets.spoon((-.17, -.10, .757), 150)
    sets.put("bread", sets.soft((.12, .20, .10), (.02, .16, .800), rotation(z=30), power=.5), "#a8713a", "cloth")
    x, y, turn = sets.SEATS[1]
    s.camera((.62, -1.02, 1.34), (-.46, .26, 1.01), 36)
    lamplight(s, at=(0, .15), rim=66)
    s.look.key_color = (1.0, .92, .78)
    with sets.Group() as crust:
        sets.put("crust", sets.soft((.060, .040, .022), power=.6), "#c9964f", "cloth")

    def at(t):
        a = 2 * np.pi * 2 * t / 5
        r = .062
        c = np.array((-.34 + r * np.cos(a), -.02 + r * np.sin(a), .782))
        crust.place(c, rotation(z=np.degrees(a) * 0 + 20))
        b = swing(t, 5, (.8, 1, 0))
        q = Act(p, mood("kessler", "calm", blink=blink(t, 1.3, 4.1))).sit((x + .02, y - .02), turn - 6).lean(15 + b)
        q.rest("L", .75, out=.24, ahead=.30)
        q.between("R", c + (0, 0, .010), (.82, .30, -.50), (.20, .10, -1), "pinch", elbow=(-.3, -.9, -.4), much=.8)
        up = ease(np.sin(2 * np.pi * t / 5 + .4), .2, .7)
        q.look(np.array((-.30, .0, .80)) * (1 - up) + np.array((.60, -.9, 1.25)) * up, eyes=.5, tilt=3).do()
    return at


PLANE = [(0, -13), (1.8, -7), (2.3, -2), (10, 5), (10, 7.5), (2.6, 5.5), (2.4, 9), (5.4, 12), (5.4, 13.4), (0, 12), (-5.4, 13.4), (-5.4, 12), (-2.4, 9), (-2.6, 5.5), (-10, 7.5), (-10, 5), (-2.3, -2), (-1.8, -7)]


def spectacles(kind):
    """Imagine that you all wear glasses, both armies. `kind`: clear, black, or with fighters painted on them."""
    def make(s):
        import cast
        import ink
        size, square = (.0285, .0255), .92
        people = []
        for who, x, y, turn, color in (("voss", -.150, .0, 7, "#8fd6e8"), ("sokolov", .155, .035, -7, "#f4b63c")):
            p = s.who(who, wears=[w for w in cast.LOOKS[who]["wears"]] + [("glasses", dict(color=color, size=size, square=square, lens=0, bar=.0021, metal=False))])
            people.append((p, x, y, turn))
        s.camera((0, -1.46, 1.655), (0, .0, 1.633), 85)
        s.light("key", (-.9, -1.3, 2.2), (0, 0, 1.6), 44)
        s.light("rim", (1.1, .5, 1.9), (0, 0, 1.6), 40)
        s.light("rim", (-1.1, .6, 1.8), (0, 0, 1.6), 30)
        s.light("fill", (0, -1.6, 1.4), (0, 0, 1.6), 12, shadow=False)
        s.look = type(s.look)(line=2.0 * s.small, exposure=1.15, accent=(.62, .82, .95), accent_power=.7)
        back = np.array(rgb("#26343d")) ** (1 / 2.2)
        a = np.linspace(0, 2 * np.pi, 60, endpoint=False)
        f = lambda v: np.sign(v) * np.abs(v) ** square
        rng = np.random.default_rng(3)
        drip = [(rng.uniform(-.9, .9, 5), rng.uniform(.10, .55, 5), rng.uniform(.05, .10, 5)) for _ in range(4)]

        def at(t):
            rings = []
            for k, (p, x, y, turn) in enumerate(people):
                e = p.mid
                m = "calm" if kind != "fighters" or t < 1.4 + 1.2 * k else "wide"
                w = blink(t, .9 + k * 1.1, 3.4 - k * .6) if kind == "clear" else 0
                Act(p, mood("voss" if k == 0 else "sokolov", m, blink=w), gaze=(0, 0)).stand((x, y), turn, floor=1.635 - e[2]).do()
                for side in (-1, 1):
                    x0 = side * (abs(p.eye["l"][0]) + .001)
                    u = x0 + f(np.cos(a)) * size[0] * .985
                    ring = np.stack((u, p.eye["l"][1] - .026 + u ** 2 * 5.5, e[2] - .003 + f(np.sin(a)) * size[1] * .985), axis=1)
                    rings.append((s.spot(np.array([p.of("head", q) for q in ring]))[:, :2], k))
            s.before = None

            def paint(img):
                from PIL import Image, ImageDraw
                h, w = img.shape[:2]
                for n, (ring, k) in enumerate(rings):
                    x0, y0 = ring.min(axis=0) - 2
                    x1, y1 = ring.max(axis=0) + 2
                    x0, y0, x1, y1 = int(max(x0, 0)), int(max(y0, 0)), int(min(x1, w)), int(min(y1, h))
                    z = 3
                    flat = Image.new("L", ((x1 - x0) * z, (y1 - y0) * z), 0)
                    ImageDraw.Draw(flat).polygon([tuple((q - (x0, y0)) * z) for q in ring], fill=255)
                    inside_it = np.asarray(flat.resize((x1 - x0, y1 - y0), Image.LANCZOS), np.float32)[..., None] / 255
                    v, u = np.mgrid[0:1:(y1 - y0) * 1j, -1:1:(x1 - x0) * 1j].astype(np.float32)
                    part = img[y0:y1, x0:x1]
                    # Clear glass: the sky is in it, and a streak that wanders.
                    sky = np.array((.60, .80, .90)) * (1 - v[..., None]) + np.array((.90, .95, .93)) * v[..., None]
                    go = (t / 4) % 1 if kind == "clear" else .25
                    streak = np.clip(1 - np.abs(u + v * 1.1 - (-1.6 + 4.4 * go)) * 5.5, 0, 1) + .8 * np.clip(1 - np.abs(u + v * 1.1 - (-1.25 + 4.4 * go)) * 13, 0, 1)
                    see = part * .72 + sky * .28
                    see = see + (1 - see) * np.clip(streak, 0, 1)[..., None] * .5
                    if kind != "clear":
                        level = -.15 + 1.45 * ease(t, .35 + .10 * n, 2.0 + .12 * n) if kind == "black" else 2.0
                        edge = np.full(u.shape, level) + .03 * np.sin(u * 5 + n * 2)
                        for x, l, r in zip(*drip[n]):
                            edge += l * .55 * np.exp(-((u - x) / r) ** 2) * ease(level, .0, .5)
                        wet = np.clip((edge - v) * (y1 - y0) * .8, 0, 1)[..., None]
                        black = np.array((.035, .040, .050)) + np.clip(1 - np.abs(u + v * .9 + .30) * 8, 0, 1)[..., None] * .16 * (v < .62)[..., None] + (np.clip(1 - np.abs(edge - v) * (y1 - y0) / 5, 0, 1) * (level < 1.4))[..., None] * .35
                        see = see * (1 - wet) + black * wet
                    if kind == "fighters":
                        color = np.array((.96, .71, .24)) if k == 0 else np.array((.56, .84, .91))
                        mask = Image.new("L", ((x1 - x0) * z, (y1 - y0) * z), 0)
                        d = ImageDraw.Draw(mask)
                        for j, (px, py, big) in enumerate(((-.30, .38, 1.0), (.34, .62, .82))):
                            show = ease(t, .8 + 1.2 * k + (n % 2) * .35 + j * .55, 1.3 + 1.2 * k + (n % 2) * .35 + j * .55)
                            if show <= 0:
                                continue
                            m = rotation(z=-118 if k == 0 else 118)[:2, :2]
                            scale = (x1 - x0) * .021 * big
                            c = np.array(((px * .5 + .5) * (x1 - x0), py * (y1 - y0)))
                            q = [(m @ np.array(b)) * scale + c for b in PLANE]
                            one = Image.new("L", mask.size, 0)
                            ImageDraw.Draw(one).polygon([tuple(b * z) for b in q], fill=255)
                            cut = c[0] + (show * 2 - 1) * 14 * scale        # a brush goes across it
                            o = np.asarray(one).copy()
                            o[:, int(max(cut, 0) * z):] = 0
                            mask = Image.fromarray(np.maximum(np.asarray(mask), o))
                        mk = np.asarray(mask.resize((x1 - x0, y1 - y0), Image.LANCZOS), np.float32)[..., None] / 255
                        see = see * (1 - mk) + color * mk
                    # The line of the frame stays on top.
                    dark = np.clip(1 - part.max(axis=2, keepdims=True) * 9, 0, 1) if kind != "clear" else 0
                    see = see * (1 - dark * .0) if np.ndim(dark) else see
                    img[y0:y1, x0:x1] = part * (1 - inside_it) + see * inside_it
                return img

            def wall(img):
                a0 = s.solid
                h, w = img.shape[:2]
                y, x = np.mgrid[-1:1:h * 1j, -1:1:w * 1j].astype(np.float32)
                g = np.clip(1.05 - np.hypot(x * .8, y * .6), 0, 1)
                b = back[None, None] * (.55 + .75 * ink.step(g + ink.screen((h, w), 7 * s.small * 2 / 2) * .25, .5, .06)[..., None] * .35 + g[..., None] * .35)
                return img + b * (1 - a0[..., None])
            s.after = [wall, paint]
        return at
    return make


film(4, name="glasses")(spectacles("clear"))
film(5, loop=4, name="black")(spectacles("black"))
film(6, loop=5, name="fighters")(spectacles("fighters"))


@film(5)
def doorway(s):
    """Cross stands in the doorway. Nobody knows for how long."""
    p = s.who("cross")
    sets.kitchen("night", photos=None, chairs=(3, 4), door="open", lamp=False)
    s.camera((-.02, -.62, 1.52), (2.05, .98, 1.36), 40)
    s.light("key", (0, .15, 1.95), (1.6, .8, .8), 60, 160, soft=.3)
    s.light("key", (1.2, .1, 1.9), power=16, shadow=False)
    s.light("key", (3.3, 1.55, 2.3), (2.2, .95, .6), 46)
    s.light("rim", (3.35, .55, 2.2), (2.0, 1.0, 1.2), 58)
    s.light("fill", (-.8, -1.8, 1.8), (2, 1, 1), 26, shadow=False)
    sets.put("corridor lamp", sets.ball((3.30, 1.0, 2.48), (.09, .09, .05), 12, 20), "#fff2c9", "lamp")
    s.look = type(s.look)(line=1.6 * s.small, exposure=1.35, key_color=(1.0, .92, .78), accent=(.72, .86, .95), accent_power=.6, fill_power=.42)

    def at(t):
        b = swing(t, 5, (.004, 1, 0))
        a = Act(p, mood("cross", "sad", blink=blink(t, 1.6, 4.2))).stand((2.16, 1.0), -84, floor=b).lean(3 + 100 * b)
        a.hand("R", (1.86, 1.05, .98 + b), (-.55, -.35, -.75), (.2, -.9, .2), "grip", elbow=(.3, .8, -.6), much=.7)
        a.look((-.2, -.75, 1.45), eyes=.4, tilt=-2).do()
    return at


def fish(at, turn=None, long=.56, name="fish"):
    """A large fish that lies on its side: head to -x, belly to -y."""
    n, m = 60, 40
    u = np.linspace(0, 1, n)
    high = np.interp(u, [0, .05, .14, .28, .45, .65, .82, .90, .93], [.004, .038, .062, .078, .080, .058, .026, .020, .022])
    thick = np.interp(u, [0, .05, .14, .28, .45, .65, .82, .93, 1], [.003, .022, .034, .040, .038, .026, .012, .007, .004])
    high = np.where(u > .93, .020, high)
    a = np.linspace(0, 2 * np.pi, m, endpoint=False)
    x = (u - .45) * long
    q = np.stack((np.repeat(x[:, None], m, 1), high[:, None] * np.cos(a), thick[:, None] * np.sin(a) + .040), axis=-1)
    back = (np.cos(a) + 1) / 2
    c = rgb("#e9e4d6") + (rgb("#44606a") - rgb("#e9e4d6")) * np.clip((back[None, :, None] - .42) * 3.2, 0, 1)
    c = np.repeat(c, n, axis=0) if c.shape[0] == 1 else c
    spots = (np.sin(x[:, None] * 190 + 3 * np.cos(a)[None] * 4) * np.sin(np.cos(a)[None] * 14 + x[:, None] * 40) > .72) & (back[None] > .55)
    c = np.where(spots[..., None], rgb("#2c4048"), c)
    gill = np.abs(np.hypot((u[:, None] - .06) * long, high[:, None] * np.cos(a)[None]) - .085) < .0028
    c = np.where(gill[..., None], rgb("#7d5a52"), c)
    put = lambda k, shape, color, kind="shiny", **h: sets.put(f"{name} {k}", sets.shift(shape, at, turn), color, kind, **h)
    put("body", (q.reshape(-1, 3), sets.grid(q, True)), c.reshape(-1, 3))
    tail = np.array([(.93, .020), (1.10, .105), (1.05, .0), (1.10, -.105), (.93, -.020)])
    fan = lambda pts, z=.040, t=.0025: (np.array([((p[0] - .45) * long, p[1], z + k * t) for k in (-1, 1) for p in pts]), np.array([(0, 1, 2, 2), (0, 2, 4, 4), (2, 3, 4, 4), (5, 7, 6, 6), (5, 9, 7, 7), (7, 9, 8, 8)]))
    put("tail", fan(tail), "#4d6870", "plain", smooth=False)
    top = [(u0, h0) for u0, h0 in ((.26, .076), (.32, .128), (.46, .115), (.62, .062), (.44, .078))]
    put("fin", fan(top), "#4d6870", "plain", smooth=False)
    put("side fin", sets.shift(sets.ball((0, 0, 0), (.040, .016, .003), 8, 20), ((.25 - .45) * long, -.010, .080), rotation(z=-24, y=-6)), "#8ba0a2", "plain")
    eye = ((.075 - .45) * long, .014, .040 + .0265)
    put("eye", sets.ball(eye, (.0095, .0095, .004), 12, 20), "#e8d9a0")
    put("pupil", sets.ball(np.add(eye, (0, 0, .003)), (.0050, .0050, .0025), 10, 16), "#14171a")
    put("mouth", sets.tube([((.0 - .45) * long, 0, .046), ((.035 - .45) * long, -.012, .060), ((.055 - .45) * long, -.020, .066)], .0016, 6), "#4d3b36", "plain")


@film(6, loop=5)
def letter(s):
    """Inside the fish is a small bag, and in the bag a sheet of paper."""
    p = s.who("ruth", hair=None)
    c = np.array((0, -.30, .752))
    sets.put("table", sets.box((3.2, 1.8, .05), (0, -.55, .727)), "#9c6b42", "wood", False)
    news = sets.box((.86, .52, .002), c + (.02, .02, .001), rotation(z=4))
    sets.put("newspaper", news, "#d9d3c2", "plain", False)
    rng, m, words = np.random.default_rng(6), rotation(z=4), []
    for col in range(5):
        for row in range(22):
            if row < 3 and col < 3:
                continue
            words.append(sets.shift(sets.box((.145 * rng.uniform(.75, 1), .0065, .0004), (-.34 + col * .17, .23 - row * .0215, .0025)), c + (.02, .02, 0), m))
    words.append(sets.shift(sets.box((.46, .035, .0004), (-.17, .205, .0025)), c + (.02, .02, 0), m))
    sets.put("words", sets.join(*words), "#6f6b62", "plain", False)
    fish(c + (.02, .055, 0), rotation(z=-5))
    slit = np.stack((np.linspace(-.115, .10, 20), -.077 - .004 * np.sin(np.linspace(0, np.pi, 20)), np.full(20, .046)), axis=1)
    sets.put("cut", sets.shift(sets.tube(slit, .0075 * np.sin(np.linspace(.12, np.pi - .12, 20)), 10), c + (.02, .055, 0), rotation(z=-5)), "#7a2f2b", "plain")
    with sets.Group() as knife:
        sets.put("blade", sets.join(sets.shift((np.array([(0, .012, .001), (.21, .012, .001), (.23, -.004, .001), (.20, -.012, .001), (0, -.012, .001), (0, .012, -.001), (.21, .012, -.001), (.23, -.004, -.001), (.20, -.012, -.001), (0, -.012, -.001)], float), np.array([(0, 4, 3, 3), (0, 3, 2, 2), (0, 2, 1, 1), (5, 8, 9, 9), (5, 7, 8, 8), (5, 6, 7, 7)]))), ), "#c9d0d4", "metal", smooth=False)
        sets.put("haft", sets.soft((.13, .026, .018), (-.065, 0, 0), power=.4), "#3a2a1f", "wood")
    knife.place(c + (.30, -.175, .010), rotation(z=168))
    with sets.Group() as bag:
        sets.put("paper", sets.join(sets.box((.060, .042, .004)), sets.box((.060, .001, .0045), (0, .004, .0005))), "#f4efe0", "plain", False)
        sets.put("fold", sets.box((.0008, .042, .0046)), "#b9b2a0", "plain", False)
        q, f = sets.ball((0, 0, 0), (.044, .036, .008), 16, 40, (.5, .4))
        q = q + np.random.default_rng(3).normal(0, .0009, q.shape)
        sets.put("bag", (q, f), "#dfeaec", "glass")
        sets.put("neck", sets.shift(sets.lathe([(.004, 0), (.007, .012), (.013, .026)], (0, 0, 0), None, 14), (0, .034, 0), rotation(x=-90)), "#cfdadd", "glass", False)
        sets.put("knot", sets.shift(sets.lathe([(.0048, 0), (.0062, .002), (.0048, .004)], (0, 0, 0), None, 14), (0, .034, 0), rotation(x=-90)), "#c4452d", "plain")
    s.camera(c + (-.03, -.62, .50), c + (.0, -.055, .040), 40)
    s.light("key", c + (-.6, .15, .85), c, 17)
    s.light("rim", c + (.7, .5, .35), c, 11)
    s.light("fill", c + (0, -.7, .6), c, 5, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.75, key_color=(1.0, .95, .86), accent=(.66, .84, .95), accent_power=.6)

    def at(t):
        out = ease(t, .4, 2.6)
        inside_it, before = c + (.015, .010, .045), c + (.035, -.150, .125)
        where = inside_it * (1 - out) + before * out + (0, 0, swing(t, 5, (.002, 2, .1)) * out)
        turn = rotation(z=170 + 14 * out, x=-28 * out)
        bag.place(where, turn)
        hold = where + turn @ np.array((0, .040, 0))
        a = Act(p).stand((.30, -1.02), 180 + 14, floor=-.40).lean(14)
        a.between("L", hold, (-.10, .86, -.40), (.55, .10, -.85), "pinch", elbow=(-.9, -.3, .1), much=.85).do()
    return at


@film(8, loop=6)
def twoplates(s):
    """The table is the sea, the glass is the airliner. Two plates do not fit in the same place."""
    slate, mercer = s.who("slate", hair=None), s.who("mercer", hair=None)
    s1, c1 = sets.boards(3.4, 1.9, 9, .05, "#9c6b42", (0, 0, .725))
    sets.put("table", s1, c1, "wood", False)
    sets.glass((-.26, .02, .752), high=.120, r=.038)
    spot = np.array((.12, .06, .752))
    with sets.Group() as one:
        sets.plate((0, 0, 0), rim="#e9a92c", name="theirs")
    with sets.Group() as two:
        sets.plate((0, 0, 0), rim="#4aa6c4", name="ours")
    s.camera((-.02, -.62, 1.66), (-.02, .115, .752), 36)
    s.light("key", (-.7, .5, 1.95), (0, 0, .75), 38)
    s.light("rim", (.9, .7, 1.2), (0, 0, .75), 16)
    s.light("fill", (0, -1.0, 1.6), (0, 0, .75), 11, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.45, key_color=(1.0, .92, .76), accent=(1.0, .80, .52), accent_power=.35)

    def at(t):
        # Her plate is put down, and her hand goes.
        down = ease(t, .1, .9)
        a = spot + np.array((-.16, .20, .16)) * (1 - down)
        one.place(a)
        gone = ease(t, 1.1, 1.7)
        rim = a + (-.085, .080, .024) + np.array((-.35, .45, .15)) * gone
        Act(slate).stand((-.42, .78), -28, floor=-.28).lean(10).between("L", rim, (.72, -.66, -.28), (.10, .10, -1), "pinch", elbow=(.6, .5, .1), much=.7).do()
        # His plate looks for the same place, and there is one already.
        if t < 2.0:
            b = np.array((.62, .30, .98))
        else:
            k = np.array([(2.0, .62, .30, .98), (2.9, .34, .20, .86), (3.6, .30, -.08, .85), (4.3, .20, .02, .85), (4.9, .135, .055, .84), (5.3, .122, .060, .800), (5.6, .124, .060, .7815), (6.0, .123, .060, .800), (6.6, .16, .05, .835), (7.2, .128, .062, .800), (7.5, .124, .060, .7815), (8.0, .123, .060, .800)])
            j = min(np.searchsorted(k[:, 0], t, "right") - 1, len(k) - 2)
            v = ease(t, k[j, 0], k[j + 1, 0])
            b = k[j, 1:] * (1 - v) + k[j + 1, 1:] * v
        two.place(b, rotation(y=swing(t, 2, (1.5, 1, .1)) * (b[2] > .79), x=swing(t, 2, (1.2, 1, .4)) * (b[2] > .79)))
        Act(mercer).stand((.80, .52), -62, floor=-.30).lean(12).between("R", b + (.100, .050, .024), (-.86, -.36, -.30), (-.05, .10, -1), "pinch", elbow=(.4, .6, .1), much=.7).do()
    return at


# --- Act four ----------------------------------------------------------------------------------------------------------

@film(9, loop=7)
def crow(s):
    """One scarecrow is not made of straw."""
    from PIL import Image, ImageDraw
    import ink
    w, h = s.size
    z = 2
    k = w / 1280 * z
    rng = np.random.default_rng(12)
    stalks = np.stack((rng.uniform(0, 1280, 260), rng.uniform(0, 1, 260), rng.uniform(.6, 1.3, 260)), axis=1)
    feathers = np.stack((rng.uniform(-40, 60, 7), rng.uniform(0, 1, 7), rng.uniform(.7, 1.2, 7), rng.uniform(0, 6, 7)), axis=1)
    y, x = np.mgrid[0:576:h * 1j, 0:1280:w * 1j].astype(np.float32)
    g = np.clip(1 - y / 430, 0, 1)[..., None]
    sky = rgb("#f3a765") * (1 - g) + rgb("#5b6d8f") * g
    sun = np.hypot(x - 905, y - 352)
    dots = ink.screen((h, w), 9 * k / z)
    base = np.clip(sky, 0, 1) ** (1 / 2.2)
    halo = ink.step(np.exp(-(sun / 260) ** 2) + dots * .22, .45, .06)[..., None]
    base = base * (1 - halo * .55) + np.array((1.0, .82, .52)) * halo * .55
    disk = np.clip(76 - sun, 0, 1)[..., None]
    base = base * (1 - disk) + np.array((1.0, .95, .78)) * disk
    ground = (y > 436 + 12 * np.sin(x / 190) + 5 * np.sin(x / 61))[..., None]
    base = np.where(ground, np.array((.17, .115, .10)) + .05 * (1 - (y[..., None] - 430) / 146), base)
    dark = (28, 20, 22)

    def at(t):
        img = Image.fromarray((np.clip(base, 0, 1) * 255).astype(np.uint8)).resize((w * z, h * z), Image.BILINEAR)
        d = ImageDraw.Draw(img)
        P = lambda q: [tuple(np.asarray(v, float) * k) for v in q]
        wind = lambda a: np.sin(2 * np.pi * t / 2 + a)
        for sx, sy, big in stalks:
            y0 = 440 + 130 * sy
            d.line(P([(sx, y0), (sx + 4 * wind(sx / 200), y0 - 22 * big * (.6 + sy))]), fill=(86, 58, 40) if sy > .5 else (62, 43, 36), width=int(3 * k * (.5 + sy * .6)))
        c = np.array((520.0, 300.0))
        real = ease(t, 4.35, 4.6) * (1 - ease(t, 6.3, 6.8))          # he turns his head
        sway = 2.0 * wind(.3)
        # Legs and coat
        d.polygon(P([c + (-30, 120), c + (-26, 235), c + (-8, 235), c + (0, 140), c + (8, 235), c + (26, 235), c + (30, 120)]), fill=dark)
        coat = [c + (-46, -46), c + (-250, -58), c + (-252, -18), c + (-60, 4)] + [c + (-62 + 6 * wind(a / 3) - a * 1.4, 20 + a * 21) for a in range(8)] + [c + (a * 17 - 50 + 5 * wind(a), 178 + 9 * (-1) ** a) for a in range(7)] + [c + (72 + 7 * wind(2 + a / 3) - a * 1.4, 170 - a * 21) for a in range(8)] + [c + (60, 4), c + (252, -18), c + (250, -58), c + (46, -46)]
        d.polygon(P(coat), fill=dark)
        for side in (-1, 1):                                             # the hands: gloves full of straw
            q = c + (side * 262, -38)
            for a in np.linspace(-.9, .9, 7):
                d.line(P([q, q + (side * 34 * np.cos(a), 30 * np.sin(a) + 4 + 2 * wind(a))]), fill=(70, 50, 38), width=int(4 * k))
            d.ellipse(P([q - (14, 15), q + (14, 15)])[0] + P([q - (14, 15), q + (14, 15)])[1], fill=dark)
        # Head and hat
        hd = c + (sway * .4 + 9 * real, -92)
        box = lambda m, r1, r2: P([m - (r1, r2)])[0] + P([m + (r1, r2)])[0]
        d.ellipse(box(hd, 36, 42), fill=dark)
        d.polygon(P([hd + (-86 + 4 * real, -20), hd + (-40, -36), hd + (-30, -92), hd + (22, -98), hd + (38, -36), hd + (88 + 6 * real, -24), hd + (40, -12), hd + (-40, -10)]), fill=dark)
        for a in range(5):
            d.line(P([hd + (-24 + a * 12, 36), hd + (-30 + a * 15 + 2 * wind(a), 62)]), fill=(86, 62, 44), width=int(4 * k))
        if real > 0:
            for e in (8, 27):
                q = hd + (e, -2)
                d.ellipse(box(q, 8, 8 * real), fill=(250, 240, 214))
                d.ellipse(box(q + (3.5, 0), 3.4, 3.4 * real), fill=dark)
        # The crow
        arm = c + (196, -58)
        fly = None
        if t < 3.0:
            u = ease(t, .3, 3.0)
            fly = np.array((1360, 70.0)) * (1 - u) + (arm + (0, -26)) * u + (0, -70 * np.sin(np.pi * u))
            flap, scared = np.sin(2 * np.pi * t * 3.0), False
        elif t < 4.9:
            hop = 0
            if t > 4.6:
                hop = 7 * abs(np.sin((t - 4.6) * 30))
            fly, flap, scared = arm + (0, -26 - hop), None, t > 4.6
        elif t < 6.4:
            u = (t - 4.9) / 1.5
            fly, flap, scared = arm + (0, -26) + np.array((420 * u, -620 * u ** 1.3)), np.sin(2 * np.pi * t * 6), True
        if fly is not None and fly[0] < 1330:
            q = fly
            face = -1                                                      # it looks towards the hat
            d.polygon(P([q + (-34, -16), q + (-14, -22), q + (22, -4), q + (62, 16), q + (58, 24), q + (18, 18), q + (-12, 16), q + (-28, 4)]), fill=(16, 15, 20))
            d.ellipse(box(q + (-32, -20), 15, 13), fill=(16, 15, 20))
            d.polygon(P([q + (-44, -25), q + (-72, -15 + (6 if scared else 0)), q + (-42, -13)]), fill=(34, 30, 32))
            if scared:
                d.polygon(P([q + (-44, -17), q + (-66, -4), q + (-40, -10)]), fill=(34, 30, 32))
            r = 6.5 if scared else 3
            d.ellipse(box(q + (-35, -23), r, r), fill=(250, 240, 214))
            d.ellipse(box(q + (-36, -23), 2, 2), fill=(16, 15, 20))
            if flap is None:
                d.line(P([q + (-4, 14), q + (-4, 28)]), fill=(16, 15, 20), width=int(4 * k))
                d.line(P([q + (8, 14), q + (8, 28)]), fill=(16, 15, 20), width=int(4 * k))
            else:
                for off in (0, 12):
                    d.polygon(P([q + (-14 + off, -12), q + (6 + off, -20 - 84 * flap), q + (44 + off, -30 - 104 * flap), q + (60 + off, -8 - 58 * flap), q + (30 + off, 2)]), fill=(16, 15, 20) if off == 0 else (30, 28, 34))
        for a, b, big, turn in feathers:
            u = t - 4.95 - b * .25
            if t < 4.0:
                u = t + 9 - 7 + (9 - 4.95) * 0 - 99
            if 0 < u:
                q = arm + (a + 26 * np.sin(u * 2.6 + turn), -40 + 120 * u ** .8 * b + 62 * u)
                m = rotation(z=60 * np.sin(u * 2.6 + turn + .8))[:2, :2]
                if q[1] < 452:
                    d.polygon(P([q + m @ np.array(v) * big for v in ((-13, 0), (-4, -4.5), (13, -1), (15, 1), (-4, 4))]), fill=(16, 15, 20))
        out = np.asarray(img.resize((w, h), Image.LANCZOS), np.float32) / 255
        out = out + (rng_grain[:h, :w, None] - .5) * .03
        return out
    rng_grain = np.random.default_rng(1).uniform(0, 1, (h, w)).astype(np.float32)
    return at


@film(4)
def radio(s):
    """The old set on the kitchen table: a concert from the far shore."""
    sets.kitchen("dark", photos=None, chairs=(), lamp=False)
    c = np.array((0, -.35, .752))
    with sets.Group() as g:
        sets.put("case", sets.soft((.56, .24, .36), (0, 0, .18), power=.12), "#7a4a2b", "wood")
        sets.put("front", sets.soft((.50, .02, .30), (0, -.116, .185), power=.16), "#33241b", "shiny")
        sets.put("cloth", sets.soft((.27, .012, .24), (-.09, -.128, .195), power=.2), "#b08a55", "cloth")
        sets.put("bars", sets.join(*(sets.soft((.27, .010, .010), (-.09, -.138, .115 + .040 * k), power=.3) for k in range(5))), "#5d3a22", "shiny")
        sets.put("dial", sets.soft((.155, .008, .085), (.155, -.128, .245), power=.2), "#ffcf7a", "lamp")
        sets.put("marks", sets.join(*(sets.box((.0022, .002, .016 if k % 4 else .028), (.093 + k * .0078, -.1335, .262)) for k in range(17)), sets.box((.13, .002, .0016), (.155, -.1335, .250))), "#7a4a1a", "plain", False)
        sets.put("eye", sets.shift(sets.disc(.016), (.155, -.129, .170), rotation(x=90)), "#5be08a", "lamp")
        sets.put("knobs", sets.join(*(sets.shift(sets.lathe([(.023, 0), (.021, .022), (0, .024)], (0, 0, 0), None, 28), (x, -.126, .080), rotation(x=90)) for x in (.10, .21))), "#d9c49a", "shiny")
        sets.put("feet", sets.join(*(sets.box((.05, .18, .012), (x, 0, -.004)) for x in (-.2, .2))), "#33241b", "plain", False)
    g.place(c + (0, 0, .010), rotation(z=11))
    with sets.Group() as needle:
        sets.put("needle", sets.box((.0030, .002, .064), (0, 0, 0)), "#c4301f", "plain", False)
    for k, (x, y, color) in enumerate(((-.40, -.02, "#c4452d"), (.44, -.24, "#e6decb"), (.37, .06, "#4f7f86"), (-.37, -.30, "#d8a23a"))):
        sets.put(f"cup {k}", sets.lathe([(0, 0), (.034, 0), (.039, .085), (.035, .085), (.032, .008), (0, .008)], c + (x, y, 0), None, 32), color, "china")
        sets.put(f"tea {k}", sets.disc(.0345, c + (x, y, .070)), "#7a4320", "shiny")
    s.camera(c + (.10, -1.02, .40), c + (.0, .0, .175), 36)
    lit = c + rotation(z=11) @ np.array((.155, -.20, .25))
    s.light("key", lit, power=2.6)
    s.light("key", c + (0, -.75, .55), power=2.4, shadow=False)
    s.light("rim", c + (.8, .7, .9), c + (0, 0, .2), 22)
    s.light("fill", c + (-.5, -1.2, .9), c, 7, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=2.4, key_color=(1.0, .80, .48), accent=(.42, .58, .90), accent_power=.6, shadow=(.10, .10, .17), fill_power=.45)
    cups = s.spot([c + (-.40, -.02, .08), c + (.44, -.24, .08), c + (-.37, -.30, .08)])
    middle = s.spot([c + rotation(z=11) @ np.array((.155, -.14, .25))])[0]

    def at(t):
        f = 1 + swing(t, 4, (.05, 3, .1), (.04, 5, .5), (.03, 11, .2))
        needle.place(c + (0, 0, .010) + rotation(z=11) @ np.array((.172 + swing(t, 4, (.0015, 4, .1)), -.1345, .242)), rotation(z=11))
        s.emit = {9: .94 * f}
        s.look.exposure = 2.4 * (1 + (f - 1) * .5)
        s.after = [glow(middle, 210 * s.small, (1.0, .74, .34), .34 * f)] + [steam(t, 4, q, 26 * s.small, 105 * s.small, much=.30, seed=k + 2) for k, q in enumerate(cups)]
    return at


def loaf(at, turn=0.0, name="bread"):
    m = rotation(z=turn)
    sets.put(name, sets.shift(sets.soft((.27, .14, .12), (0, 0, .058), power=.55), at, m), "#a8713a", "cloth")
    sets.put(name + " cuts", sets.shift(sets.join(*(sets.tube([(x - .015, -.045, .108), (x, 0, .1195), (x + .015, .045, .108)], .0045, 8) for x in (-.07, 0, .07))), at, m), "#e3bd83", "plain")


@film(6, loop=5)
def forks(s):
    """The salt, the bread, and between them four forks. Then the table is empty."""
    left, right = s.who("voss", hair=None), s.who("slate", hair=None)
    s1, c1 = sets.boards(3.6, 1.9, 9, .05, "#9c6b42", (0, 0, .725))
    sets.put("table", s1, c1, "wood", False)
    sets.salt((-.47, .03, .752))
    loaf((.45, .04, .752), 24)
    things = []
    for k, (x, y) in enumerate(((-.165, .05), (-.055, .062), (.055, .05), (.165, .062))):
        with sets.Group() as g:
            sets.fork((0, 0, 0), 180, name=f"fork {k}")
        things.append((g, np.array((x, y + .09, .757))))
    s.camera((.0, -.55, 1.72), (.0, .10, .752), 34)
    s.light("key", (-.5, .55, 1.95), (0, 0, .75), 40)
    s.light("rim", (.9, .7, 1.2), (0, 0, .75), 14)
    s.light("fill", (0, -1.0, 1.6), (0, 0, .75), 11, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.5, key_color=(1.0, .92, .76), accent=(1.0, .80, .52), accent_power=.35)
    # Who takes which fork, and when. Whoever stands beyond the table has the right hand on our left.
    takes = [(0, left, "R", 1.0), (1, left, "L", 2.1), (3, right, "L", 1.55), (2, right, "R", 2.75)]

    def at(t):
        a = {id(left): Act(left).stand((-.27, .66), 10, floor=-.30).lean(20), id(right): Act(right).stand((.29, .66), -10, floor=-.30).lean(20)}
        for k, who, side, when in takes:
            g, home = things[k]
            come, go = ease(t, when - .75, when), ease(t, when + .12, when + 1.0)
            away = np.array((-.10 if k in (0, 2) else .10, .60, .20))
            place = home + away * go + (0, 0, .05 * np.sin(np.pi * min(go * 1.5, 1)))
            g.place(place, rotation(x=-14 * go))
            grip = place + (0, -.105, .010)
            hand = grip + (away + (0, 0, .10)) * (1 - come) + (0, 0, .004)
            a[id(who)].between(side, hand, (.06 if side == "R" else -.06, -.95, -.34), (0, -.3, -1), "pinch", elbow=(.8 if side == "L" else -.8, .4, .2), much=.55 + .35 * come)
        for q in a.values():
            q.do()
    return at


@film(5)
def asleep(s):
    """Slate sleeps between the salt and the bread. Two fingers are still counting."""
    p = s.who("slate")
    sets.kitchen("night", photos=photos(), chairs=(0, 1, 3, 4), lamp=False)
    sets.salt((-.30, -.72, .752))
    loaf((.34, -.70, .752), 30)
    sets.put("list", sets.box((.21, .29, .0016), (.13, -.99, .753), rotation(z=-14)), "#efe9d8", "plain", False)
    rng, m, words = np.random.default_rng(5), rotation(z=-14), []
    for k in range(17):
        words.append(sets.shift(sets.box((rng.uniform(.07, .15), .0036, .0004), (-.085 + .06, .125 - k * .0145, .0018)), (.13, -.99, .753), m))
    sets.put("words", sets.join(*words), "#4a5259", "plain", False)
    sets.put("pencil", sets.bar((-.03, -1.10, .758), (.08, -1.16, .758), .0038), "#e9b52c", "plain")
    s.camera((-.10, -1.86, 1.12), (.03, -.52, .855), 38)
    s.light("key", (-.75, -.95, 1.75), (0, -.7, .8), 26, 120, soft=.4)
    s.light("key", (.2, -1.5, 1.4), power=4.5, shadow=False)
    s.light("rim", (.9, .5, 1.6), (0, -.5, .8), 38)
    s.light("fill", (0, -2.4, 1.8), (0, -.5, .8), 14, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=1.7, key_color=(1.0, .90, .70), accent=(.50, .66, .95), accent_power=.6)

    def at(t):
        b = swing(t, 5, (.0035, 1, 0))
        a = Act(p, dict(mood("slate", "calm"), blink=1.0)).sit((.02, -.07), 0, seat=.44).lean(66 + 260 * b, side=4)
        a.hand("R", (.10, -.70, .795), (.96, -.22, -.10), (0, 0, -1), "rest", elbow=(-.9, .1, -.1))
        a.hand("L", (-.02, -.80, .800), (-.62, -.76, -.08), (.0, .0, -1), "rest", elbow=(.9, -.1, -.1))
        tap = lambda k: max(0.0, np.sin(2 * np.pi * (t / 1.25 + k)))
        for f, k in ((2, 0), (3, .35)):
            a.turns[f"finger{f}-1.L"] = about(a._hand("L").knuckle, -16 * tap(k) + 6) @ a.turns.get(f"finger{f}-1.L", np.eye(3))
        a.turns["neck02"], a.turns["head"] = rotation(x=6, y=-26, z=-22), rotation(x=4, y=-44, z=-30)
        a.do()
    return at


@film(4)
def stew(s):
    """It begins with a chair on the floor and stew on the ceiling."""
    sets.kitchen("noon", photos=photos(), chairs=(0, 1, 3, 4, 5), lamp=False)
    sets.chair((-.56, -1.45), 128, "#8a4b2c", tilt=rotation(x=-90), floor=.215, name="fallen", slats=4)
    rng = np.random.default_rng(7)
    spots = [sets.ball((.30, -.62, 2.742), (.44, .36, .010), 14, 48)] + [sets.ball((.30 + rng.normal(0, .46), -.62 + rng.normal(0, .38), 2.744), np.array((1, rng.uniform(.6, 1), .16)) * rng.uniform(.018, .075), 8, 20) for _ in range(26)]
    sets.put("stew", sets.join(*spots), "#b4501f", "shiny")
    bits = [sets.ball((.30 + rng.normal(0, .15), -.62 + rng.normal(0, .12), 2.728), np.array((.024, .018, .016)) * rng.uniform(.7, 1.3), 8, 12) for _ in range(9)]
    sets.put("carrots", sets.join(*bits), "#f0a63c", "plain")
    hang = [((.22, -.70), .085), ((.47, -.55), .060), ((.06, -.52), .050), ((.38, -.88), .070), ((.60, -.72), .040)]
    sets.put("hanging", sets.join(*(sets.ball((x, y, 2.728 - l * .5), (.017, .017, l), 12, 14) for (x, y), l in hang)), "#b4501f", "shiny")
    sets.put("puddle", sets.join(sets.ball((.22, -.70, .753), (.085, .060, .004), 8, 40), sets.ball((.33, -.62, .753), (.022, .016, .003), 8, 20), sets.ball((.12, -.78, .753), (.016, .013, .003), 8, 20)), "#b4501f", "shiny")
    for k, (x, y) in enumerate(((-.28, .85), (-.28, .05), (.28, .85))):
        sets.plate((x, y, .752), soup="#c7702f", name=f"plate {k}")
    with sets.Group() as drop:
        sets.put("drop", sets.join(sets.ball((0, 0, 0), (.020, .020, .032), 12, 14)), "#b4501f", "shiny")
    with sets.Group() as crown:
        sets.put("crown", sets.join(*(sets.ball((.030 * np.cos(a), .030 * np.sin(a), 0), (.010, .010, .016), 8, 10) for a in np.linspace(0, 6.28, 8)[:-1])), "#b4501f", "shiny")
    s.camera((-.10, -3.15, .66), (.06, .0, 1.47), 17.5)
    daylight(s, 4.4, fill=70)
    s.light("key", (.1, -.9, 1.1), power=22, shadow=False)
    s.look.exposure = 1.1

    def at(t):
        u = (t % 2) / 2
        fall = max(u - .45, 0) * 2                                         # seconds since it let go
        z = 2.66 - .035 * ease(u, 0, .45) - 4.9 * fall ** 2
        drop.place((.22, -.70, max(z, .70))).hide(z < .76)
        since = fall - .62
        up = since > 0 and since < .34
        crown.place((.22, -.70, .762 + (.55 * since - 1.9 * since ** 2 if up else 0)), size=1 + 3.0 * max(since, 0)).hide(not up)
    return at


def wrapped(at, turn=0.0, color="#8c3f35", stripe="#d8cba8", seed=0, name="blanket"):
    """Somebody who sits in a blanket: all one sees of him are his head and his feet."""
    rng = np.random.default_rng(seed)
    #        height, half width, half depth, how far to the front
    rows = np.array([(1.045, .068, .064, .00), (1.020, .100, .085, .00), (.985, .178, .110, .005), (.92, .235, .140, .01), (.80, .280, .180, -.02), (.68, .325, .225, -.08), (.58, .355, .330, -.20), (.50, .365, .380, -.27), (.38, .345, .355, -.30), (.20, .330, .340, -.32), (.07, .350, .345, -.33)])
    v = np.linspace(0, len(rows) - 1, 90)
    q = np.stack([np.interp(v, np.arange(len(rows)), rows[:, k]) for k in range(4)], axis=1)
    a = np.linspace(0, 2 * np.pi, 140, endpoint=False)
    f = lambda w: np.sign(w) * np.abs(w) ** .82
    low = np.clip((1.0 - q[:, :1]) / .6, 0, 1)
    fold = 1 + low * (.035 * np.sin(a * 9 + rng.uniform(0, 6)) + .025 * np.sin(a * 17 + 2 + 4 * low)) * np.clip(1.2 - np.abs(np.sin(a)) * 0, 0, 1)
    x = q[:, 1:2] * f(np.cos(a)) * fold
    y = q[:, 2:3] * f(np.sin(a)) * fold + q[:, 3:4]
    z = np.repeat(q[:, :1], len(a), axis=1) + .012 * low * np.sin(a * 5 + 1)
    p = np.stack((x, y, z), axis=-1)
    u, w = np.meshgrid(np.arange(len(a)) / len(a) * 26, np.arange(len(v)) / len(v) * 17)
    lines = ((u % 2) < .34) | ((w % 2) < .34)
    thin = (np.abs((u % 2) - 1.1) < .07) | (np.abs((w % 2) - 1.1) < .07)
    c = np.where(lines[..., None], rgb(stripe), rgb(color))
    c = np.where((thin & ~lines)[..., None], rgb("#23303a"), c)
    m = rotation(z=turn)
    sets.put(name, sets.shift((p.reshape(-1, 3), sets.grid(p, True)[:, ::-1]), at, m), c.reshape(-1, 3), "cloth")
    for k in (-1, 1):
        sets.put(name + " foot", sets.shift(sets.join(sets.soft((.095, .25, .085), (k * .105, -.70, .045), rotation(z=k * -8), power=.55)), at, m), "#c9c4b4", "cloth")


@film(4)
def blankets(s):
    """Two policemen in blankets. Their uniforms are going round."""
    a, b = s.who("hunter"), s.who("deputy")
    sets.laundry("noon", line=False)
    sets.put("other bench", sets.join(sets.box((2.3, .36, .05), (.35, .62, .43)), *(sets.box((.05, .30, .41), (x, .62, .205)) for x in (-.68, 1.38))), "#8a6442", "wood", False)
    wrapped((-.33, .64, 0), 6, seed=1)
    wrapped((1.03, .64, 0), -6, "#3f6f6e", "#e0d8bd", seed=2, name="blanket b")
    s.camera((.35, -2.45, 1.16), (.35, .8, .76), 31)
    s.light("key", (-1.4, -1.9, 2.4), (.35, .7, .8), 120)
    s.light("key", (.35, -1.0, 1.2), power=16, shadow=False)
    s.light("rim", (1.9, 1.7, 2.3), (.55, .4, .6), 60, spot=44, soft=.8)
    s.light("rim", (-1.5, 1.7, 2.3), (.05, .4, .6), 46, spot=44, soft=.8)
    s.light("fill", (0, -3, 2.2), (0, 1, 1), 60, shadow=False)
    s.look = type(s.look)(line=1.6 * s.small, exposure=1.25)

    def at(t):
        q = s.spot([(.35, 1.21, .46)])[0]
        for k, (p, x, turn) in enumerate(((a, -.33, 6), (b, 1.03, -6))):
            m = mood("hunter" if k == 0 else "deputy", "sad" if k == 0 else "calm", blink=blink(t, .8 + k * 1.3, 3.1 + k * .5))
            e = p.mid[2]
            side = swing(t, 4, (7, 1, k * .5))
            Act(p, m).stand((x, .66), turn, floor=1.180 - e + swing(t, 4, (.004, 2, k * .4))).look(((.35 - x) * .7 + x + side * .01, -2.6, 1.05 + .10 * k), eyes=.4, tilt=3 if k == 0 else -2).do()
        s.after = [suds(t, 4, q, .118 * q[2], cloth_color=(.25, .36, .45))]
    return at


def ladle_shape():
    """A ladle: the bowl at the origin, the handle along +x with a hook."""
    bowl = sets.lathe([(0, -.036), (.020, -.034), (.038, -.022), (.047, 0), (.0445, 0), (.036, -.020), (.019, -.031), (0, -.033)], (0, 0, 0), None, 40)
    return sets.join(bowl, sets.tube([(.045, 0, 0), (.075, 0, .020), (.12, 0, .040), (.33, 0, .062), (.352, 0, .055), (.350, 0, .040)], (.0055, .005, .0045, .0055, .005, .004), 10))


@film(6, loop=4.5)
def ladle(s):
    """That is how long a ladle needs to cross a kitchen."""
    a, b = s.who("hunter"), s.who("deputy")
    sets.kitchen("noon", photos=photos(), chairs=(), lamp=False)
    with sets.Group() as g:
        sets.put("ladle", ladle_shape(), "#c9ced2", "metal")
        sets.put("in it", sets.disc(.043, (0, 0, -.004)), "#b4501f", "shiny")
    rng = np.random.default_rng(5)
    drops = []
    for k in range(20):
        with sets.Group() as d:
            r = rng.uniform(.006, .017)
            sets.put(f"drop {k}", sets.ball((0, 0, 0), (r * rng.uniform(1, 1.7), r, r), 10, 14), "#b4501f" if k % 5 else "#f0a63c", "shiny")
        drops.append((d, rng.uniform(.05, .62), rng.normal(0, .045), rng.normal(0, .055), rng.uniform(-.10, .10)))
    s.camera((.0, -1.95, 1.50), (.0, .5, 1.47), 32)
    daylight(s, 4.2, fill=70)
    s.light("key", (-.8, -1.7, 2.1), (0, .3, 1.3), 60)
    s.look.exposure = 1.1

    def at(t):
        u = t / 3.6
        x = -1.55 + 3.1 * u
        z = 1.43 + .19 * np.sin(np.pi * np.clip(u * .9 + .05, 0, 1))
        here = np.array((x, -.62, z))
        g.place(here, rotation(y=-560 * u + 40) @ rotation(z=14)).hide(t > 4.2)
        for d, far, dy, dz, turn in drops:
            k = u - far * .55 / 1.0
            q = np.array((-1.55 + 3.1 * k + .10, -.62 + dy, 1.43 + .19 * np.sin(np.pi * np.clip(k * .9 + .05, 0, 1)) + dz - .30 * max(far - .1, 0) ** 1.4))
            d.place(q, rotation(y=turn * 200 + 60 * u)).hide(q[0] > 1.6 or k < -.02 or t > 5.2)
        see = here if t < 3.7 else np.array((1.4, -.9, 1.5))
        back = ease(t, 4.2, 4.5) - ease(t, 5.6, 6.0)
        see = see * (1 - back) + np.array((.0, -1.9, 1.5)) * back
        for k, (p, px, turn) in enumerate(((a, -.24, 5), (b, .27, -5))):
            m = mood("hunter" if k == 0 else "deputy", "wide", blink=blink(t, 4.9 + k * .15), lips="o" if k == 0 else "x", how=.5)
            duck = .11 * ease(x, px - .75, px - .10) * (1 - ease(x, px + .35, px + 1.2)) * (1.0 if k == 0 else .55)
            Act(p, m).stand((px, .38), turn, floor=-.07 - duck).lean(3 + 40 * duck).look(see, eyes=.55).do()
    return at


@film(5, loop=2)
def eleven(s):
    """Eleven sheets, one on top of the other, edge to edge."""
    p = s.who("cross", hair=None)
    c = np.array((0, -.42, .752))
    sets.put("table", sets.box((3.2, 1.8, .05), (0, -.60, .727)), "#9c6b42", "wood", False)
    rng = np.random.default_rng(3)
    pages = []
    for k in range(11):
        with sets.Group() as g:
            sets.put(f"sheet {k}", sets.box((.210, .150, .0011)), "#f3efe2" if k % 2 else "#ece7d6", "plain", False)
            if k == 10:
                words, m = [], 0
                for row in range(5):
                    x = -.085
                    while x < (.080 if row < 4 else -.02):
                        w = rng.uniform(.008, .024)
                        words.append(sets.box((w, .0034, .0003), (x + w / 2, .040 - row * .0165, .0008)))
                        x += w + .005
                sets.put("words", sets.join(*words), "#39424a", "plain", False)
        pages.append((g, rng.normal(0, .010, 2), rng.normal(0, 5)))
    s.camera(c + (.02, -.33, .46), c + (.0, .030, .015), 47)
    s.light("key", c + (-.55, .15, .75), c, 14)
    s.light("rim", c + (.7, .35, .3), c, 9)
    s.light("fill", c + (0, -.6, .6), c, 4, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.55, key_color=(1.0, .92, .76), accent=(.60, .76, .95), accent_power=.5)

    def at(t):
        off = 1 - ease(t, .5, 1.6)
        knock = .0035 * max(np.sin(2 * np.pi * (t - 2) / 1.5), 0) if t > 2 else 0
        for k, (g, d, turn) in enumerate(pages):
            g.place(c + (d[0] * off, d[1] * off, .0012 + k * .0013), rotation(z=turn * off))
        wide = .109 + .022 * off + knock
        a = Act(p).sit((0, .10), 0, seat=.44).lean(14)
        for side, k in (("L", 1), ("R", -1)):
            a.hand(side, c + (k * (wide + .035), .150, .040), (-k * .16, -.97, -.18), (-k, -.05, -.25), "flat", elbow=(k * .8, .5, .1), much=.6)
        a.do()
    return at


def sock(at, turn=None, toe=0.0, hole=True, darn=False, flat=False, color="#8b8f92", name="sock"):
    """The General's left sock: heel at the origin, toes to -y. `toe` lifts the front, `darn` closes the hole in blue."""
    if flat:
        path = np.array([(.03, .30, .014), (.02, .21, .015), (.005, .12, .017), (0, .03, .018), (0, -.05, .018), (0, -.12, .018), (0, -.18, .017), (0, -.215, .016), (0, -.236, .014)])
        wide, thick = [.050, .047, .046, .051, .045, .047, .047, .035, .0005], [.012, .013, .014, .016, .017, .017, .016, .012, .0004]
    else:
        path = np.array([(0, .035, .30), (0, .030, .20), (0, .022, .115), (0, .000, .060), (0, -.05, .046), (0, -.11, .038), (0, -.165, .032), (0, -.205, .030), (0, -.228, .028)])
        wide, thick = [.050, .043, .039, .036, .038, .045, .046, .036, .0005], [.055, .048, .043, .044, .040, .034, .029, .023, .0004]
    n, m = 110, 90
    t, k = np.linspace(0, len(path) - 1, n), np.arange(len(path))
    c = np.stack([np.interp(t, k, path[:, j]) for j in range(3)], axis=1)
    for _ in range(14):
        c[1:-1] = (c[:-2] + 2 * c[1:-1] + c[2:]) / 4
    lift = np.clip((-.10 - c[:, 1]) / .13, 0, 1)
    c[:, 2] += toe * lift ** 1.4
    w, h = np.interp(t, k, wide), np.interp(t, k, thick)
    d = np.gradient(c, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    side = np.array((1.0, 0, 0))
    up = np.cross(side, d)
    a = np.linspace(0, 2 * np.pi, m, endpoint=False)
    p = c[:, None] + side * (np.cos(a)[None] * w[:, None])[..., None] + up[:, None] * (np.sin(a)[None] * h[:, None])[..., None]
    v = np.linspace(0, 1, n)[:, None]
    paint = np.repeat(np.repeat(rgb(color)[None, None], n, 0), m, 1)
    ribs = (np.sin(a * 22)[None] > .1) & (v < .20)
    paint = np.where(ribs[..., None], rgb("#6f7376"), paint)
    knit = (np.sin(a * 45)[None] * np.sin(v * 330)) > .55
    paint = np.where((knit & (v >= .20))[..., None], rgb("#7d8184"), paint)
    top = p[..., 2] - c[:, None, 2]
    spot = np.array((.020, -.196))
    r = np.hypot(p[..., 0] - spot[0], (p[..., 1] - spot[1]) * .9) + .0022 * np.sin(a * 13)[None]
    skin = (r < .0185) & (top > 0) & (p[..., 1] < -.12)
    rim = (r < .0220) & (top > 0) & (p[..., 1] < -.12)
    if darn:
        weave = (np.sin(p[..., 0] * 1900) > 0) ^ (np.sin(p[..., 1] * 1900) > 0)
        blue = (r < .0265) & (top > 0) & (p[..., 1] < -.12)
        paint = np.where(blue[..., None], np.where(weave[..., None], rgb("#2f7fae"), rgb("#4fa3cf")), paint)
    elif hole:
        paint = np.where(rim[..., None], rgb("#4c5053"), paint)
        paint = np.where(skin[..., None], rgb("#dfae91"), paint)
        nail = np.hypot(p[..., 0] - spot[0], (p[..., 1] + .206) * 1.3) < .0075
        paint = np.where((nail & skin)[..., None], rgb("#f3d3c2"), paint)
    shape = (p.reshape(-1, 3), sets.grid(p, True))
    return sets.put(name, sets.shift(shape, at, turn), paint.reshape(-1, 3), "cloth"), lambda **more: sets.shift(shape, at, turn)


def shoe(at, turn=0.0, name="shoe"):
    """An old, well polished shoe."""
    m = rotation(z=turn)
    path, wide, thick = [(0, .10, .055), (0, .07, .060), (0, .02, .055), (0, -.05, .045), (0, -.12, .036), (0, -.18, .032), (0, -.215, .028)], [.012, .036, .038, .040, .049, .046, .008], [.040, .052, .050, .044, .034, .028, .010]
    t = np.linspace(0, 6, 60)
    c, w, h = np.stack([np.interp(t, range(7), np.array(path)[:, j]) for j in range(3)], axis=1), np.interp(t, range(7), wide), np.interp(t, range(7), thick)
    for _ in range(8):
        c[1:-1], w[1:-1], h[1:-1] = (c[:-2] + 2 * c[1:-1] + c[2:]) / 4, (w[:-2] + 2 * w[1:-1] + w[2:]) / 4, (h[:-2] + 2 * h[1:-1] + h[2:]) / 4
    a = np.linspace(0, 2 * np.pi, 60, endpoint=False)
    p = np.stack((np.cos(a)[None] * w[:, None], np.repeat(c[:, 1:2], 60, 1), c[:, 2:] + np.sin(a)[None] * h[:, None]), axis=-1)
    p[..., 2] = np.maximum(p[..., 2], .012)
    sets.put(name, sets.shift((p.reshape(-1, 3), sets.grid(p, True)), at, m), "#1c1d21", "shiny")
    sets.put(name + " sole", sets.shift(sets.join(sets.soft((.098, .32, .016), (0, -.055, .008), power=.7), sets.box((.066, .07, .026), (0, .075, .013))), at, m), "#4a3626", "plain")
    sets.put(name + " in", sets.shift(sets.soft((.052, .088, .02), (0, .050, .108), power=.8), at, m), "#0b0b0d", "plain")
    sets.put(name + " laces", sets.shift(sets.join(*(sets.tube([(-.022, -.03 - k * .018, .092 - k * .006), (0, -.032 - k * .018, .097 - k * .006), (.022, -.03 - k * .018, .092 - k * .006)], .0022, 6) for k in range(4))), at, m), "#3a3d42", "plain")


@film(4, name="sock")
def left_sock(s):
    """In the General's left sock there is a hole. Nobody looks. Everybody has seen it."""
    import ink
    q, colors = sets.boards(3.4, 3.0, 16, .03, "#7a5a3f", (0, .2, -.015), rotation(z=90))
    sets.put("floor", q, colors, "wood", False)
    o, at_rest = sock((.055, -.02, 0), rotation(z=-7))
    sock((-.125, .02, 0), rotation(z=6), name="other", hole=False)
    sets.put("wall", sets.box((4, .1, 2), (0, 1.5, 1)), "#5d6f70", "wall", False)
    shoe((-.335, -.02, 0), 14)
    shoe((-.455, .03, 0), 8, name="shoe b")
    trousers = lambda x, y: sets.lathe([(.072, .20), (.076, .24), (.078, .34), (.085, .60)], (x, y, 0), None, 40)
    sets.put("trousers", sets.join(trousers(.055, .015), trousers(-.125, .055)), "#39445a", "cloth")
    sets.put("stripes", sets.join(*(sets.box((.004, .018, .40), (x, y, .42)) for x, y in ((.137, .02), (-.206, .06)))), "#f4b63c", "plain", False)
    sets.put("crate", sets.box((.50, .36, .42), (-.03, .42, .21)), "#8a6a45", "wood", False)
    s.camera((.02, -.90, .26), (-.09, .02, .125), 41)
    s.light("key", (-.8, -.9, 1.3), (-.05, 0, .1), 40)
    s.light("key", (.1, -1.2, .8), power=7, shadow=False)
    s.light("rim", (.9, .5, .7), (0, 0, .1), 12)
    s.light("fill", (.2, -1.2, .7), (0, 0, .1), 14, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.5, key_color=(1.0, .92, .78), accent=(.70, .82, .95), accent_power=.5)

    def at(t):
        up = .020 * max(0, np.sin(2 * np.pi * t / 4)) ** 2 + .010 * max(0, np.sin(2 * np.pi * (t / 1.0))) * (1 if t > 2.4 and t < 3.4 else 0)
        p = at_rest()[0].copy()
        front = np.clip((-.12 - p[:, 1]) / .12, 0, 1)
        p[:, 2] += up * front ** 1.4
        ink.move(o, p)
    return at


@film(5)
def darned(s):
    """The sock is grey. The darn is blue."""
    c = np.array((0, -.50, .752))
    sets.kitchen("night", photos=None, chairs=(0, 1, 3, 4), lamp=False)
    sock(c + (.045, -.015, .003), rotation(z=-68), darn=True, flat=True)
    sets.plate(c + (-.36, .20, 0), soup="#c7702f")
    sets.spoon(c + (-.20, .10, .005), 165)
    with sets.Group():
        q = sets.lathe([(0, 0), (.017, 0), (.017, .004), (.011, .006), (.011, .036), (.017, .038), (.017, .042), (0, .042)], c + (.31, .135, 0), None, 30)
        sets.put("reel", q, "#d8b98a", "wood")
        a = np.linspace(0, 2 * np.pi * 14, 360)
        sets.put("wool", sets.tube(np.stack((.0135 * np.cos(a), .0135 * np.sin(a), np.linspace(.008, .034, 360)), axis=1) + c + (.31, .135, 0), .0014, 6, 360), "#4fa3cf", "cloth")
        u = np.linspace(0, 1, 60)
        thread = np.stack((.30 - .34 * u, .125 + .035 * np.sin(u * 7.5) * (1 - u * .4) + .015 * u, np.full(60, .0025)), axis=1) + c
        sets.put("thread", sets.tube(thread, .0011, 6, 60), "#4fa3cf", "cloth")
        sets.put("needle", sets.tube([thread[-1], thread[-1] + (-.030, .012, .002), thread[-1] + (-.055, .020, .001)], (.0011, .0010, .0003), 8, 12), "#d5dade", "metal")
    s.camera(c + (.02, -.52, .46), c + (-.01, .045, .015), 38)
    s.light("key", c + (-.6, .3, .95), c, 17)
    s.light("rim", c + (.7, .4, .4), c, 9)
    s.light("fill", c + (0, -.8, .6), c, 5, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.7, key_color=(1.0, .90, .72), accent=(.60, .76, .95), accent_power=.5)
    dish = s.spot([c + (-.36, .20, .04)])[0]

    def at(t):
        s.look.exposure = 1.7 * (1 + swing(t, 5, (.015, 3, .1), (.010, 7, .4)))
        s.after = [steam(t, 5, dish, 50 * s.small, 170 * s.small, much=.34)]
    return at


def telephone(at, receiver=True, color="#2b2f33", name="telephone"):
    """A telephone on the wall, looking to -y, with a dial."""
    sets.put(name, sets.shift(sets.soft((.17, .07, .23), (0, -.035, 0), power=.22), at), color, "shiny")
    sets.put(name + " dial", sets.shift(sets.shift(sets.lathe([(0, .008), (.050, .008), (.058, .004), (.058, 0)], (0, 0, 0), None, 44), (0, -.070, -.030), rotation(x=90)), at), "#d8d2c0", "plain")
    holes = [sets.shift(sets.disc(.0072, (0, 0, 0), None, 16), (.041 * np.cos(a), -.0795, -.030 + .041 * np.sin(a)), rotation(x=90)) for a in np.radians(np.arange(-20, 280, 30))]
    sets.put(name + " holes", sets.shift(sets.join(*holes), at), "#22262a", "plain")
    sets.put(name + " hub", sets.shift(sets.shift(sets.disc(.020), (0, -.0797, -.030), rotation(x=90)), at), "#c4452d", "plain")
    sets.put(name + " cradle", sets.shift(sets.join(*(sets.soft((.022, .055, .030), (x, -.070, .098), power=.5) for x in (-.045, .045))), at), "#b9bec0", "metal")
    if receiver:
        sets.put(name + " receiver", sets.shift(handset(), np.asarray(at) + (0, -.088, .125)), color, "shiny")


def handset():
    """The receiver, lying along x, its ear and mouth to -z."""
    grip = sets.tube([(-.085, 0, .0), (-.06, 0, .018), (0, 0, .024), (.06, 0, .018), (.085, 0, .0)], (.015, .014, .013, .014, .015), 16, 30)
    ends = [sets.lathe([(.016, .012), (.029, .000), (.031, -.012), (.029, -.021), (0, -.021)], (x, 0, 0), None, 32) for x in (-.088, .088)]
    return sets.join(grip, *ends)


@film(4)
def phone(s):
    """She holds the receiver away from her, like something that has gone off."""
    p = s.who("ruth")
    sets.put("wall upper", sets.box((5, .1, 1.8), (0, .55, 1.9)), "#d6caa9", "wall", False)
    sets.put("wall lower", sets.box((5, .1, 1.0), (0, .55, .5)), "#3f6f6e", "wall", False)
    sets.put("band", sets.box((5, .02, .035), (0, .495, 1.0)), "#2b4b4c", "plain", False)
    telephone((.20, .50, 1.47), True, "#2b2f33", "ours")
    telephone((.52, .50, 1.47), False, "#5b6b52", "theirs")
    with sets.Group() as g:
        sets.put("held", handset(), "#5b6b52", "shiny")
    n = 260
    u = np.linspace(0, 1, n)
    import ink
    cord = sets.put("cord", sets.tube(np.zeros((n, 3)) + np.linspace(0, 1, n)[:, None], .0032, 6, n), "#4d5b46", "plain")
    s.camera((.10, -1.75, 1.52), (.10, .3, 1.42), 38)
    s.light("key", (-.9, -1.5, 2.3), (.1, .2, 1.4), 72)
    s.light("rim", (1.5, .2, 1.9), (.0, .1, 1.4), 34)
    s.light("fill", (0, -2.0, 1.6), (0, .2, 1.4), 24, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.2, key_color=(1.0, .93, .80), accent=(.70, .84, .95), accent_power=.6)

    def at(t):
        b = swing(t, 4, (.006, 1, 0), (.003, 3, .3))
        hold = np.array((.33, -.12, 1.50 + b))
        turn = rotation(z=62) @ rotation(y=76)
        g.place(hold, turn)
        a = Act(p, mood("ruth", "hard", blink=blink(t, 1.1, 3.0), press=.4)).stand((-.30, .14), 26, floor=.02).lean(-4, side=-7)
        a.around("L", hold + turn @ np.array((0, 0, .022)), (.55, .60, .30), (.62, -.30, -.60), "pinch", elbow=(.5, .4, -.9), much=.8)
        a.look((.40, -.35, 1.48), eyes=.75, tilt=-9).do()
        start, end = hold + turn @ np.array((.090, 0, .010)), np.array((.52, .455, 1.36))
        line = start[None] * (1 - u[:, None]) + end[None] * u[:, None]
        line[:, 2] -= .26 * np.sin(np.pi * u) * (1 + .1 * b)
        w = 2 * np.pi * 34 * u
        coil = line + np.stack((np.cos(w) * .0095, np.sin(w) * .0095, np.sin(w) * .003), axis=1) * np.clip(np.minimum(u, 1 - u) * 14, 0, 1)[:, None]
        ink.move(cord, sets.tube(coil, .0026, 6, n)[0])
        ear = s.spot([hold + turn @ np.array((-.088, 0, -.03))])[0]
        s.after = [talk(t, ear, (-.62, -.30))]
    return at


def talk(t, at, way, color=(.05, .05, .07)):
    """Small arcs that come out of a receiver: somebody is speaking in it."""
    def lay(img):
        from PIL import Image, ImageDraw
        h, w = img.shape[:2]
        k = w / 1280
        layer = Image.new("L", (w * 2, h * 2), 0)
        d = ImageDraw.Draw(layer)
        angle = np.degrees(np.arctan2(way[1], way[0]))
        for i in range(3):
            v = (t * 1.5 + i / 3) % 1
            loud = .5 + .5 * np.sin(2 * np.pi * (t * 2.5 + i * .37))
            r = (22 + 58 * v) * k * 2
            a = 24 + 10 * loud
            show = np.sin(np.pi * v) * (.35 + .65 * loud)
            d.arc((at[0] * 2 - r, at[1] * 2 - r, at[0] * 2 + r, at[1] * 2 + r), angle - a, angle + a, fill=int(255 * show), width=max(int(6 * k * 2 * (.5 + .5 * loud)), 1))
        m = np.asarray(layer.resize((w, h), Image.LANCZOS), np.float32)[..., None] / 255
        return img * (1 - m) + np.array(color) * m
    return lay


# --- Act five ----------------------------------------------------------------------------------------------------------

def coast(wide=170, high=104):
    """Noor's map: both shores, the line between them, and the places."""
    from PIL import Image, ImageDraw
    k = 6
    img = Image.new("RGB", (wide * k, high * k), (229, 219, 190))
    d = ImageDraw.Draw(img)
    rng = np.random.default_rng(6)
    x = np.linspace(0, wide, 90)
    low = 74 + np.cumsum(rng.normal(0, 1.0, 90)) * .8
    up = 25 + np.cumsum(rng.normal(0, 1.0, 90)) * .8
    d.polygon([(a * k, b * k) for a, b in zip(x, low)] + [(wide * k, high * k), (0, high * k)], fill=(143, 176, 172), outline=(60, 80, 84))
    d.polygon([(a * k, b * k) for a, b in zip(x, up)] + [(wide * k, 0), (0, 0)], fill=(214, 178, 112), outline=(96, 76, 44))
    d.line([(a * k, b * k) for a, b in zip(x, low)], fill=(50, 70, 74), width=k)
    d.line([(a * k, b * k) for a, b in zip(x, up)], fill=(90, 70, 40), width=k)
    for a in np.arange(4, wide, 9):
        d.line([(a * k, 50 * k), ((a + 5) * k, 50 * k)], fill=(178, 58, 40), width=k)
    for a in range(1, 6):
        d.line([(a * wide / 6 * k, 0), (a * wide / 6 * k, high * k)], fill=(196, 186, 160), width=2)
    for a, b in ((34, 84), (71, 90), (118, 82), (150, 92), (52, 12), (104, 16), (140, 10)):
        d.ellipse(((a - 1.8) * k, (b - 1.8) * k, (a + 1.8) * k, (b + 1.8) * k), fill=(40, 48, 52))
    d.line([(34 * k, 84 * k), (60 * k, 52 * k), (96 * k, 44 * k), (104 * k, 16 * k)], fill=(60, 110, 150), width=k // 2 + 1)
    for a, b in ((44, 62), (128, 58)):
        d.line([(a * k, (b - 3) * k), (a * k, (b + 3) * k)], fill=(178, 58, 40), width=k)
        d.line([((a - 3) * k, b * k), ((a + 3) * k, b * k)], fill=(178, 58, 40), width=k)
    a = np.asarray(img.resize((wide, high), Image.LANCZOS), np.float32) / 255
    return np.clip(a + rng.normal(0, .012, (high, wide, 1)), 0, 1)


@film(6, loop=4.5)
def nails(s):
    """The map hangs on three nails. One of them is pulled out."""
    p = s.who("kessler", hair=None)
    import ink
    sets.put("wall upper", sets.box((5, .1, 2.2), (0, .55, 2.1)), "#d6caa9", "wall", False)
    sets.put("wall lower", sets.box((5, .1, 1.0), (0, .55, .5)), "#3f6f6e", "wall", False)
    wide, high = .92, .56
    shape, colors = sets.picture(coast(), wide, high, (0, 0, 0))
    paper = sets.put("map", shape, colors, "plain")
    rest = shape[0].copy()
    c = np.array((0, .485, 1.52))
    pins = np.array([(-.42, 0, .25), (.42, 0, .25), (.0, 0, -.245)])
    parts = []
    for k, q in enumerate(pins):
        with sets.Group() as g:
            sets.put(f"nail {k}", sets.join(sets.shift(sets.lathe([(0, -.030), (.0030, -.030), (.0030, .0), (.0095, .001), (.0095, .004), (0, .005)], (0, 0, 0), None, 20), (0, 0, 0), rotation(x=90))), "#c8ccd0", "metal")
        g.place(c + q + (0, -.006, 0))
        parts.append(g)
    s.camera((.02, -1.28, 1.53), (.0, .3, 1.50), 41)
    s.light("key", (-.9, -1.3, 2.4), (.0, .3, 1.5), 62)
    s.light("rim", (1.3, -.1, 1.9), (.0, .5, 1.5), 15)
    s.light("fill", (0, -1.8, 1.6), (0, .2, 1.5), 20, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.25, key_color=(1.0, .92, .76), accent=(.70, .84, .95), accent_power=.45)

    def at(t):
        out = ease(t, 1.0, 1.5)
        away = ease(t, 1.6, 2.5)
        since = max(t - 1.35, 0)
        fall = 1 - np.exp(-since * 2.6) * np.cos(since * 7.5)
        # It turns round the nail on the right; the free corner comes forward.
        a = 11.5 * fall if t > 1.35 else 0.0
        q = rest - pins[1]
        curl = np.clip((-q[:, 0] - .45) / .47, 0, 1) * np.clip((q[:, 2] + .42) / .42, 0, 1)
        q = q @ rotation(y=-a).T + pins[1]
        q[:, 1] -= .085 * curl ** 2 * min(fall, 1.2) if t > 1.35 else 0
        ink.move(paper, q + c)
        low = (pins[2] - pins[1]) @ rotation(y=-a).T + pins[1]
        parts[2].place(c + low + (0, -.006, 0)).hide(t > 1.35)
        n = c + pins[0] + np.array((-.02 * away, -.055 * out - .10 * away, -.30 * away))
        parts[0].place(n + (0, -.006, 0), rotation(x=30 * away))
        come = ease(t, .1, .8)
        hand = n + (0, -.018, 0) + np.array((-.22, -.25, -.40)) * (1 - come)
        Act(p).stand((-.82, .06), 180 - 14, floor=.05).lean(4).between("R", hand, (.55, .70, .45), (.40, .20, -.88), "pinch", elbow=(-.1, -.5, -.9), much=.85).do()
    return at


@film(4)
def tin(s):
    """There is always one left over."""
    p = s.who("ruth", hair=None)
    c = np.array((0, -.42, 1.10))
    m = rotation(x=16)
    with sets.Group() as g:
        x, y, z, w = .20, .145, .062, .0022
        sets.put("tin", sets.join(sets.box((x, y, w), (0, 0, 0)), sets.box((w, y, z), (x / 2, 0, z / 2)), sets.box((w, y, z), (-x / 2, 0, z / 2)), sets.box((x, w, z), (0, y / 2, z / 2)), sets.box((x, w, z), (0, -y / 2, z / 2)),
                                  sets.box((x + .010, .006, .004), (0, y / 2, z)), sets.box((x + .010, .006, .004), (0, -y / 2, z)), sets.box((.006, y, .004), (x / 2, 0, z)), sets.box((.006, y, .004), (-x / 2, 0, z))), "#a9b4b8", "metal", False)
        sets.put("paper", sets.box((x - .010, y - .010, .0014), (0, 0, .003)), "#efe6cf", "plain", False)
        q = lambda shape: sets.shift(shape, (.022, .004, .0), rotation(z=9))
        sets.put("bread", q(sets.join(sets.soft((.105, .095, .013), (0, 0, .012), power=.35), sets.shift(sets.soft((.105, .095, .013), power=.35), (.003, -.002, .036), rotation(y=-3)))), "#e6cb98", "cloth")
        sets.put("crusts", q(sets.join(*(sets.tube([(-.050, y0, z0), (.050, y0, z0)], .0052, 8) for y0 in (-.047, .047) for z0 in (.012, .036)))), "#b07a3f", "plain")
        sets.put("cheese", q(sets.box((.108, .098, .005), (0, .001, .0215))), "#f2b93b", "plain", False)
        rng = np.random.default_rng(4)
        sets.put("leaf", q(sets.join(*(sets.ball((-.05 + .012 * k, -.050 + rng.uniform(-.004, .003), .0265), (.010, .008, .0024), 6, 12) for k in range(9)))), "#7da35a", "plain")
        for k in range(9):
            sets.put("crumb", sets.ball((rng.uniform(-.09, .09), rng.uniform(-.062, .062), .0055), np.array((.0028, .0022, .0018)) * rng.uniform(.6, 1.5), 6, 8), "#d9b87f", "plain")
    s.camera(c + (.0, -.40, .40), c + (0, .012, .018), 45)
    s.light("key", c + (-.6, -.3, .85), c, 17)
    s.light("rim", c + (.7, .4, .3), c, 14)
    s.light("fill", c + (0, -.6, .5), c, 5, shadow=False)
    sets.put("ground", sets.box((4, 4, .02), (0, -.6, .02)), "#59666b", "plain", False)
    sets.put("painted line", sets.box((.18, 4, .02), (.34, -.6, .024), rotation(z=16)), "#e3c65a", "plain", False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.75, key_color=(1.0, .95, .86), accent=(1.0, .76, .44), accent_power=.6)

    def at(t):
        here = c + (0, 0, swing(t, 4, (.0025, 1, 0)))
        g.place(here, m)
        a = Act(p).stand((0, .02), 0, floor=.0)
        for side, k in (("L", 1), ("R", -1)):
            a.around(side, here + m @ np.array((k * .106, .015, .030)), (-k * .10, -.92, .20), (-k, -.05, .15), "cup", elbow=(k * .7, .5, -.6), much=.75)
        a.do()
    return at


def key(half=None, name="key"):
    """The key to HORIZON, as long as a match: two halves that are screwed together, one with a blue edge and one with a grey one."""
    for k, color in ((-1, "#4aa6c4"), (1, "#8d969a")):
        if half not in (None, k):
            continue
        a = np.linspace(-np.pi / 2, np.pi / 2, 24) if k > 0 else np.linspace(np.pi / 2, 3 * np.pi / 2, 24)
        bow = np.stack((.0068 * np.cos(a), .0068 * np.sin(a) + .0170, np.zeros(24)), axis=1)
        teeth = [sets.box((.0052, .0024, .0020), (k * .0038, y, 0)) for y in ((-.0190, -.0135) if k > 0 else (-.0185, -.0115, -.0150))]
        sets.put(f"{name} {k}", sets.join(sets.tube(bow, .0017, 10, 40), sets.box((.0016, .0330, .0030), (k * .00085, -.0055, 0)), *teeth), "#d9c07a" if k < 0 else "#cdbb86", "metal", False)
        sets.put(f"{name} edge {k}", sets.join(sets.box((.0005, .0330, .0032), (k * .0018, -.0055, 0)), sets.tube(bow * (1.0, 1, 1) + (0, 0, .0013), .0009, 8, 40)), color, "plain", False)
    if half is None:
        sets.put(f"{name} screws", sets.join(*(sets.box((.0042, .0022, .0040), (0, y, 0)) for y in (.0060, -.0060))), "#8a6a3a", "metal", False)


@film(6, loop=5)
def halves(s):
    """A key made of two halves, as long as a match. It fits into the matchbox."""
    p = s.who("you_white", hair=None, brows=False)
    box = sets.Matchbox(match=False)
    c = np.array((0, -.42, 1.02))
    sets.put("wing", sets.box((3, 2, .02), (0, -.9, .985)), "#8c979c", "shiny", False)
    sets.put("rivets", sets.join(*(sets.shift(sets.disc(.0022, None if False else (0, 0, 0), None, 12), (x, -.355, .9962)) for x in np.arange(-.20, .21, .022)), sets.box((.5, .0012, .0006), (0, -.367, .9956))), "#5c666b", "plain", False)
    with sets.Group() as g:
        key()
    s.camera(c + (.0, -.215, .190), c + (0, -.012, .004), 57)
    s.light("key", c + (-.35, -.12, .42), c, 5.4)
    s.light("rim", c + (.4, .25, .15), c, 5)
    s.light("fill", c + (0, -.3, .3), c, 1.6, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.9, key_color=(1.0, .95, .84), accent=(.62, .84, .95), accent_power=.5)
    inside_it = box.place(c + (.004, .012, -.0160), rotation(z=0), .84)

    def at(t):
        down, go = ease(t, 2.9, 3.8), ease(t, 4.0, 4.9)
        over = c + np.array((-.004, -.040, .052)) * (1 - ease(t, 2.1, 3.1)) + (inside_it - c + (0, 0, .030)) * ease(t, 2.1, 3.1)
        where = over * (1 - down) + (inside_it + (0, 0, .0032)) * down
        roll = 62 * np.sin(2 * np.pi * min(t, 2.0) / 2.0)
        stand = 34 * (1 - ease(t, 2.1, 3.3))                   # first it is held up, then laid flat
        turn = rotation(x=stand) @ rotation(y=roll)
        g.place(where, turn)
        grip = where + turn @ np.array((0, .0205, 0)) + (0, 0, .001)
        hand = grip + np.array((.02, .20, .10)) * go
        Act(p).stand((.10, .40), 0, floor=-.24).lean(10).between("R", hand, (.05, -.84, -.54), (.45, .30, -.80), "pinch", elbow=(-.8, .4, .1), much=.92, deep=-.002).do()
    return at


@film(7, loop=6)
def crumbs(s):
    """Seen from the lighthouse the town is a handful of crumbs. Somebody wipes them off the table."""
    from PIL import Image, ImageDraw
    import ink
    w, h = s.size
    k = w / 1280
    y, x = np.mgrid[0:576:h * 1j, 0:1280:w * 1j].astype(np.float32)
    g = np.clip(y / 330, 0, 1)[..., None]
    base = np.array((.022, .032, .060)) * (1 - g) + np.array((.10, .145, .22)) * g
    dots = ink.screen((h, w), 8 * k)
    base = base + .028 * ink.step(g[..., 0] + dots * .4, .75, .08)[..., None]
    hills = 330 - 46 * np.exp(-((x - 260) / 210) ** 2) - 30 * np.exp(-((x - 640) / 160) ** 2) - 60 * np.exp(-((x - 1010) / 250) ** 2) - 5 * np.sin(x / 37)
    land = y > hills
    shore = 398 + 6 * np.sin(x / 90) + 3 * np.sin(x / 31)
    sea = y > shore
    base = np.where(land[..., None], np.array((.020, .026, .040)), base)
    base = np.where(sea[..., None], np.array((.030, .048, .078)) + .012 * np.sin(y / 3.1 + np.sin(x / 40))[..., None], base)
    rng = np.random.default_rng(11)
    lights = []
    for middle, wide_, count in ((420, 120, 60), (660, 140, 95), (900, 90, 45), (180, 60, 16), (1120, 50, 14)):
        for _ in range(count):
            a = rng.normal(middle, wide_ * .55)
            top = np.interp(a, x[0], hills[0] + 26)
            low = np.interp(a, x[0], shore[0] - 5)
            b = low - abs(rng.normal(0, .42)) * (low - top)
            lights.append((a, max(b, top), rng.uniform(1.4, 3.1), rng.random(), rng.uniform(0, 6)))
    ships = [(90, 452, 2.4), (350, 470, 2.8), (560, 446, 2.2), (790, 478, 3.0), (980, 452, 2.4), (1190, 466, 2.8)]
    stars = np.stack((rng.uniform(0, 1280, 90), rng.uniform(0, 260, 90), rng.uniform(.15, .55, 90), rng.uniform(0, 6, 90)), axis=1)

    def at(t):
        z = 2
        img = Image.new("RGB", (w * z, h * z), 0)
        d = ImageDraw.Draw(img)
        wipe = -80 + 1460 * ease(t, 1.3, 4.3)               # from left to right, like a hand over a table
        late = -80 + 1460 * ease(t, 3.4, 5.6)
        for a, b, much, p in stars:
            v = int(255 * much * (.75 + .25 * np.sin(2 * np.pi * t / 1.0 + p)))
            d.ellipse([(a - 1) * k * z, (b - 1) * k * z, (a + 1) * k * z, (b + 1) * k * z], fill=(v, v, v))
        for a, b, r, c, p in lights:
            on = np.clip((a - wipe) / 26, 0, 1)
            if on <= 0:
                continue
            f = on * (.86 + .14 * np.sin(2 * np.pi * t * 2 + p))
            color = np.array((255, 214, 132)) if c < .72 else np.array((255, 168, 92)) if c < .9 else np.array((190, 226, 240))
            d.ellipse([(a - r) * k * z, (b - r) * k * z, (a + r) * k * z, (b + r) * k * z], fill=tuple(int(q * f) for q in color))
            edge = np.interp(a, x[0], shore[0])
            for j in range(3):
                q = edge + 8 + j * 11 + (edge - b) * .3
                d.line([(a - 5 + 2 * np.sin(t * 6 + j + p)) * k * z, q * k * z, (a + 5 + 2 * np.sin(t * 6 + j + p)) * k * z, q * k * z], fill=tuple(int(v * f * (.30 - .08 * j)) for v in color), width=int(2 * k * z))
        for a, b, r in ships:
            on = np.clip((a - late) / 20, 0, 1)
            if on > 0:
                f = on * (.9 + .1 * np.sin(2 * np.pi * t + a))
                for dx, c in ((0, (255, 240, 200)), (-13, (255, 90, 70)), (13, (110, 220, 150))):
                    d.ellipse([(a + dx - r * (1 if dx == 0 else .6)) * k * z, (b - r - (9 if dx == 0 else 0)) * k * z, (a + dx + r * (1 if dx == 0 else .6)) * k * z, (b + r - (9 if dx == 0 else 0)) * k * z], fill=tuple(int(v * f) for v in c))
                d.polygon([(q[0] * k * z, q[1] * k * z) for q in ((a - 24, b + 4), (a + 24, b + 4), (a + 18, b + 11), (a - 19, b + 11))], fill=(6, 9, 14))
        spots = np.asarray(img.resize((w, h), Image.LANCZOS), np.float32) / 255
        from scipy.ndimage import gaussian_filter
        halo = np.stack([gaussian_filter(spots[..., j], 9 * k) for j in range(3)], axis=-1)
        ring = np.clip(halo * 5.5, 0, 1)
        ring = ring * (.62 + .38 * ink.step(ring.max(axis=2) + ink.screen((h, w), 5 * k) * .5, .45, .1)[..., None])
        out = base + ring * .75 + spots
        # The edge of the dark that passes: for a moment it is blacker than the night.
        for front, top, low in ((wipe, 250, 440), (late, 420, 500)):
            band = np.exp(-((x - front + 40) / 60) ** 2) * ((y > top) & (y < low))
            out = out * (1 - .75 * band[..., None])
        return np.clip(out, 0, 1)
    return at


@film(4, name="four")
def four_lamps(s):
    """Four lamps on the other side of the water, seen from a dark kitchen."""
    sets.kitchen("night", photos=photos(), chairs=(3, 4), lamp=False)
    import ink
    s.camera((.30, .42, 1.52), (1.02, 2.6, 1.42), 38)
    s.light("rim", (1.02, 3.0, 1.9), (.9, 2.0, 1.2), 20)
    s.light("key", (-.4, .2, 1.3), power=1.6, shadow=False)
    s.light("fill", (0, -.5, 2.0), (.8, 2.4, 1.4), 12, shadow=False)
    with sets.Group():
        sets.put("cup", sets.lathe([(0, 0), (.036, 0), (.040, .088), (.036, .088), (.033, .008), (0, .008)], (.66, 2.50, 1.02), None, 32), "#c4452d", "china")
        sets.plate((1.30, 2.50, 1.021))
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.7, accent=(.50, .66, .98), accent_power=.7, shadow=(.10, .12, .21), key_color=(1.0, .80, .55))
    # They stand on the line where the sea ends.
    places = s.spot([(x, 3.60, 1.42 + (.42 - .5) * 2.3 + dy) for x, dy in ((.66, .035), (1.02, .055), (1.52, .028), (1.92, .046))])

    def at(t):
        inside_window = s.mask(10)

        def lamps(img):
            m = inside_window()[..., None]
            out = img
            for k, (x, y, r) in enumerate(places):
                v = .30 + .70 * max(0.0, np.cos(2 * np.pi * (t / 4 * (1 + (k % 2)) - k * .23))) ** 3
                out = glow((x, y), (52 + 54 * v) * s.small, (1.0, .80, .42), .95 * v, 5)(out)
                yy, xx = np.mgrid[:s.size[1], :s.size[0]]
                d = np.clip((3.4 + 2.2 * v) * s.small - np.hypot(xx - x, yy - y) + .5, 0, 1)[..., None]
                out = out * (1 - d) + d * np.array((1.0, .96, .82))
                path = np.exp(-((xx - x) / (7 * s.small)) ** 2) * np.clip((yy - y - 6 * s.small) / (4 * s.small), 0, 1) * np.exp(-(yy - y) / (60 * s.small)) * (.5 + .5 * np.sin(yy * .9 / s.small + t * 2 * np.pi))
                out = out + path[..., None] * np.array((1.0, .78, .40)) * .5 * v
            return img * (1 - m) + np.clip(out, 0, 1) * m
        s.after = [lamps]
    return at


@film(7, loop=5)
def match(s):
    """Two hundred and eleven steps. One match. No wind, please."""
    p = s.who("mercer")
    m = sets.Matchbox()
    c = np.array((.035, -.235, 1.475))
    with sets.Group() as g:
        sets.lay((0, 0, 0), bent=.0016)
    s.camera((-.10, -.86, 1.555), (.015, -.10, 1.575), 50)
    s.light("key", c + (0, -.012, .020), power=.62)
    s.light("key", c + (0, -.05, .03), power=.20, shadow=False)
    s.light("rim", (.75, .45, 1.95), (0, 0, 1.6), 20)
    s.light("rim", (-.8, .4, 1.7), (0, 0, 1.6), 9)
    s.light("fill", (0, -1.5, 1.9), (0, 0, 1.6), 5, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.0, key_color=(1.0, .74, .40), accent=(.36, .50, .82), accent_power=.55, shadow=(.05, .06, .11), fill=(.30, .40, .66), fill_power=.55)

    def at(t):
        stroke = lambda a: ease(t, a, a + .16) - ease(t, a + .30, a + .75)
        first, second = stroke(1.0), ease(t, 2.9, 3.06)
        settle = ease(t, 3.25, 4.1)
        spark = np.exp(-((t - 1.13) / .06) ** 2) * .75
        fire = ease(t, 3.0, 3.10) * (1 + .75 * np.exp(-max(t - 3.05, 0) * 3.2))
        flicker = 1 + swing(t, 2, (.05, 5, .1), (.035, 7, .5), (.02, 11, .8))
        burn = max(fire * flicker, spark)

        def mix(q):
            light = q["light"].copy()
            light[..., 0] *= burn
            gloss = q["gloss"].copy()
            gloss[..., 0] *= burn
            return dict(q, light=light, gloss=gloss)
        s.before = mix
        box_at = c + np.array((.030, .004, -.052)) + np.array((.03, .02, -.05)) * settle
        box_turn = rotation(z=78, x=0) @ rotation(y=-62)
        m.place(box_at, box_turn, 0)
        slide = .034 * (first + second) - .008
        lifted = np.array((-.012, -.012, .050)) * settle
        way = rotation(z=-60) @ rotation(x=26 + 26 * settle)            # the head of the match is at -y
        head = box_at * (1 - settle) + c * settle + np.array((-.020, .020 - slide, .010)) * (1 - settle) + lifted
        middle = head - way @ np.array((0, -.022, 0))
        g.place(middle, way)
        tail = middle + way @ np.array((0, .013, 0))
        a = Act(p, mood("mercer", "hard" if t < 3.1 else "warm", blink=blink(t, 2.2, 5.9), press=.25 if t < 3 else 0)).stand((.0, .035), -4).lean(6)
        a.between("L", box_at + box_turn @ np.array((0, .012, 0)), (-.55, -.45, .55), (-.30, .55, -.40), "pinch", elbow=(.7, .1, -.8), much=.8)
        a.between("R", tail, (.62, -.40, .30), (.30, .62, -.40), "pinch", elbow=(-.7, .1, -.8), much=.9, deep=-.003)
        a.look(head + (0, -.01, 0) if t < 5.2 else head, eyes=.45, tilt=2).do()
        q = s.spot([head])[0]
        s.after = []
        if burn > .02:
            s.after.append(glow(q, (170 + 50 * min(fire, 1.4)) * s.small, (1.0, .66, .26), min(.75 * burn, .85)))
        if fire > .02:
            s.after.append(flames(t, 2, [q], 44 * s.small * min(fire, 1.35) * (1 + .15 * settle)))
        if spark > .05:
            s.after.append(sparks(q, spark, s.small))
        s.dark = .45
    return at


def sparks(at, much, size, count=16, seed=3):
    rng = np.random.default_rng(seed)
    a, r = rng.uniform(-2.6, .4, count), rng.uniform(16, 74, count)

    def lay(img):
        from PIL import Image, ImageDraw
        h, w = img.shape[:2]
        layer = Image.new("L", (w * 2, h * 2), 0)
        d = ImageDraw.Draw(layer)
        for x, y in zip(a, r):
            p = np.array(at[:2]) + np.array((np.cos(x), np.sin(x))) * y * size
            q = np.array(at[:2]) + np.array((np.cos(x), np.sin(x))) * y * size * .55
            d.line([tuple(p * 2), tuple(q * 2)], fill=int(255 * min(much * 1.4, 1)), width=max(int(4 * size), 1))
        m = np.asarray(layer.resize((w, h), Image.LANCZOS), np.float32)[..., None] / 255
        return img * (1 - m) + np.array((1.0, .84, .48)) * m
    return lay


@film(8, loop=4)
def mercy(s):
    """She opens her eye."""
    c = np.array((0, 0, 1.55))
    with sets.Group() as g:
        sets.put("lens", sets.lens((0, 0, 0)), "#bfe0e2", "shiny")
        sets.put("rings", sets.join(sets.lathe([(.44, -.66), (.52, -.66), (.52, -.60), (.44, -.60)], (0, 0, 0), None, 64), sets.lathe([(.44, .60), (.52, .60), (.52, .66), (.44, .66)], (0, 0, 0), None, 64)), "#c9a24a", "metal")
    g.place(c)
    sets.put("lamp", sets.join(sets.lathe([(0, -.62), (.10, -.62), (.12, -.40), (.05, -.30), (.04, -.12)], c)), "#c9a24a", "metal")
    sets.put("glass", sets.lathe([(.035, -.12), (.060, -.03), (.056, .10), (.034, .20)], c), "#ffe2a0", "flame")
    sets.put("floor", sets.lathe([(0, 0), (1.9, 0), (1.9, -.05)], (0, 0, .74), None, 64), "#7b4433", "metal")
    sets.put("table", sets.lathe([(.30, .74), (.34, .78), (.50, .84), (.52, .89), (0, .89)], (0, 0, 0), None, 48), "#46606a", "shiny")
    posts = [sets.bar((1.75 * np.cos(a), 1.75 * np.sin(a), .74), (1.75 * np.cos(a), 1.75 * np.sin(a), 2.75), .030) for a in np.radians(np.arange(22.5, 360, 45))]
    rail = [sets.tube([(1.75 * np.cos(a), 1.75 * np.sin(a), z) for a in np.linspace(0, 2 * np.pi, 49)], .022, 8, 49) for z in (1.10, 2.70)]
    sets.put("posts", sets.join(*posts, *rail), "#b5402c", "metal")
    sets.put("roof", sets.lathe([(1.85, 2.70), (1.0, 3.05), (.2, 3.2), (0, 3.2)], (0, 0, 0), None, 64), "#5a2c22", "metal")
    image = np.repeat(np.linspace(0, 1, 40)[:, None, None] ** 1.4 * (rgb("#1c2c48") - rgb("#070c18")) + rgb("#070c18"), 10, axis=1)
    q, colors = sets.picture(image, 60, 24, (0, 22, 2.5))
    sets.put("sky", q, colors, "window")
    s.camera((.95, -2.55, 1.20), (.03, .1, 1.62), 25)
    s.light("key", c + (0, 0, .03), power=52)
    s.light("rim", (-2.4, 1.8, 3.0), c, 60)
    s.light("fill", (1.5, -3, 2.2), c, 15, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.0, key_color=(1.0, .80, .46), accent=(.40, .56, .92), accent_power=.6, shadow=(.08, .10, .17), fill_power=.5)
    here = s.spot([c + (0, 0, .03)])[0]

    def at(t):
        on = ease(t, .7, .95) * .35 + .65 * ease(t, 1.3, 3.0)
        flicker = 1 + swing(t, 4, (.03, 9, .1), (.02, 13, .4))
        turn = 0 if t < 1.2 else 45 * ((t - 4) / 4)
        g.place(c, rotation(z=turn))

        def mix(p):
            light = p["light"].copy()
            light[..., 0] *= on * flicker
            return dict(p, light=light)
        s.before = mix
        s.emit = {11: .06 + .94 * on}

        def beams(img):
            h, w = img.shape[:2]
            y, x = np.mgrid[:h, :w].astype(np.float32)
            dx, dy = x - here[0], y - here[1]
            r = np.hypot(dx, dy) + 1e-3
            total = np.zeros((h, w), np.float32)
            for k in range(8):
                a = np.radians(turn + 45 * k - 90 + 22.5)
                ex, ey, depth = np.cos(a), -.16 * np.sin(a), np.sin(a)
                far = np.hypot(ex, ey)
                along = (dx * ex + dy * ey) / far
                off = np.abs(dx * ey - dy * ex) / far
                wide = 10 * s.small + along * (.085 + .10 * max(-depth, 0))
                total += np.clip(1 - off / np.maximum(wide, 1), 0, 1) * (along > 0) * np.exp(-along / (900 * s.small)) * (.35 + .65 * far)
            v = np.clip(total, 0, 1.2) * on * .40 * ease(r, 30 * s.small, 150 * s.small)
            return img + (1 - np.clip(img, 0, 1)) * v[..., None] * np.array((1.0, .86, .55))
        s.after = [beams, glow(here, 260 * s.small, (1.0, .82, .46), .85 * on * flicker)]
    return at


@film(6, loop=4.5)
def lock(s):
    """Behind the washing machine: a grey box, a lock, a key as long as a match."""
    p = s.who("you_white", hair=None, brows=False)
    c = np.array((0, 0, .53))
    sets.put("wall", sets.box((3, .1, 2.4), (0, .06, 1.0)), "#b7c4bd", "wall", False)
    rows = [sets.box((3, .004, .004), (0, .009, z)) for z in np.arange(.16, 1.2, .16)] + [sets.box((.004, .004, .16), (x + (.15 if k % 2 else 0), .009, .08 + .16 * k)) for k in range(7) for x in np.arange(-1.2, 1.3, .30)]
    sets.put("joints", sets.join(*rows), "#7d8d88", "plain", False)
    sets.put("washer", sets.soft((.62, .60, .87), (-.50, -.20, .445), power=.09), "#e6e5dc", "shiny")
    sets.put("hose", sets.tube([(-.20, -.02, .10), (-.12, -.03, .20), (-.10, -.02, .55), (-.10, .0, 1.2)], .017), "#5d6a6e", "plain")
    sets.put("box", sets.soft((.17, .07, .20), c + (0, -.030, 0), power=.12), "#7d878a", "shiny")
    sets.put("door", sets.box((.145, .004, .175), c + (0, -.066, 0)), "#8d979a", "shiny", False)
    sets.put("screws", sets.join(*(sets.shift(sets.disc(.0042), c + (x, -.0705, z), rotation(x=90)) for x in (-.062, .062) for z in (-.076, .076))), "#4d5558", "metal")
    with sets.Group() as barrel:
        sets.put("plate", sets.shift(sets.lathe([(0, .0), (.020, .0), (.022, -.003), (.022, -.006)], (0, 0, 0), None, 48), (0, 0, 0), rotation(x=90) @ rotation(x=180)), "#d8b45a", "metal")
        sets.put("slot", sets.join(sets.box((.0030, .001, .020), (0, -.0012, 0)), sets.shift(sets.disc(.0042), (0, -.0014, .004), rotation(x=90))), "#14171a", "plain", False)
    at0 = c + np.array((0, -.071, .012))
    barrel.place(at0)
    sets.put("lamp ring", sets.shift(sets.lathe([(.0085, 0), (.0085, .004), (.006, .004)], (0, 0, 0), None, 28), c + (0, -.068, .058), rotation(x=90)), "#3c4447", "metal")
    lights = []
    for color in ("#e0341f", "#4fd07a"):
        with sets.Group() as g:
            sets.put("lamp " + color, sets.ball(c + (0, -.0705, .058), (.006, .003, .006), 12, 20), color, "lamp")
        lights.append(g)
    with sets.Group() as g:
        key()
    s.camera(c + (.15, -.46, .13), c + (-.012, -.055, .012), 62)
    s.light("key", c + (.34, -.42, .20), c, 4.6)
    s.light("key", c + (.1, -.5, .2), power=1.0, shadow=False)
    s.light("rim", c + (-.10, -.5, .55), c, 3.0)
    s.light("fill", c + (0, -.6, .3), c, 2, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=1.7, key_color=(1.0, .82, .52), accent=(.52, .70, .95), accent_power=.5, shadow=(.10, .11, .18))
    lamp_at = s.spot([c + (0, -.072, .058)])[0]

    def at(t):
        push, turned = ease(t, .4, 1.5), ease(t, 2.0, 2.9)
        go = ease(t, 3.5, 4.4)
        out = .060 * (1 - push)
        # The shaft points into the wall; the key turns like a clock.
        base = np.stack(((1.0, 0, 0), (0, 0, 1.0), (0, -1.0, 0)), axis=1)     # x stays, its length (y) goes to +z, its height to -y
        into = rotation(x=90)                                                       # +y of the key (the bow) looks to us
        spin = rotation(y=90 * turned)
        m = spin @ rotation(z=180) @ rotation(y=90)
        g.place(at0 + (0, -.0145 - out, .0), m)
        barrel.place(at0, spin)
        lights[0].hide(t >= 2.9)
        lights[1].hide(t < 2.9)
        f = 1 + swing(t, 1.5, (.05, 2, .1), (.03, 3, .5))
        s.look.exposure = 1.7 * f
        grip = at0 + (0, -.0145 - out - .0205, 0)
        hand = grip + np.array((.14, -.13, .06)) * go
        side = spin @ np.array((0, 0, 1.0))
        Act(p).stand((.42, -.46), 180 - 40, floor=-.80).between("L", hand, (-.42, .84, -.28), tuple(np.array((-.75, -.30, -.30)) * (1 - turned) + np.array((-.35, -.25, -.90)) * turned), "pinch", elbow=(.7, -.5, -.3), much=.9, deep=-.004).do()
        s.after = [glow(lamp_at, 60 * s.small, (1.0, .25, .16) if t < 2.9 else (.35, 1.0, .55), .6 if t < 2.9 or t > 3.05 else 1.0, 4)]
    return at


@film(5)
def standing(s):
    """On the washing machine lies a matchbox. Four people are standing round it, and none of them has a weapon."""
    who = {n: s.who(n) for n in ("sokolov", "cross", "voss", "noor")}
    sets.laundry("dawn", line=False)
    c = np.array((.35, 1.28, .885))
    m = sets.Matchbox()
    m.place(c + (0, 0, .007), rotation(z=62), 0)
    s.camera(c + (.0, .235, .075), c + (0, -.55, .43), 19)
    s.light("key", (.35, .75, 2.45), c, 62)
    s.light("key", c + (0, -.05, .55), power=5, shadow=False)
    s.light("rim", (-1.2, 2.0, 1.75), (.3, .6, 1.4), 44, spot=80, soft=.7)
    s.light("rim", (2.1, 1.5, 1.9), (.4, .6, 1.4), 30, spot=80, soft=.7)
    s.light("fill", (.35, 2.2, 1.6), (.35, .5, 1.3), 20, shadow=False)
    s.look = type(s.look)(line=1.7 * s.small, exposure=1.25, accent=(1.0, .72, .48), accent_power=.6, key_color=(1.0, .96, .88))
    places = {"sokolov": (-.52, .86, 128, "hard"), "cross": (.02, .52, 160, "sad"), "voss": (.62, .52, 196, "hard"), "noor": (1.18, .84, 232, "wide")}

    def at(t):
        for k, (n, (x, y, turn, mo)) in enumerate(places.items()):
            b = swing(t, 5, (.004, 1, k * .27))
            look = c + (0, 0, .01)
            up = ease(np.sin(2 * np.pi * (t / 5 + k * .25)), .55, .85) if n in ("cross", "sokolov") else 0
            other = np.array((.62, .52, 1.55))
            Act(who[n], mood(n, mo, blink=blink(t, .6 + k * 1.05, 3.3 + k * .4))).stand((x, y), turn, floor=b - (.10 if n in ("sokolov", "cross") else 0)).lean(9).look(look * (1 - up) + other * up, eyes=.4).do()
    return at


@film(5)
def burning(s):
    """A matchbox burns quickly. The key takes a little longer."""
    c = np.array((0, 0, .30))
    rng = np.random.default_rng(4)
    sets.put("stove", sets.join(sets.box((.62, .02, .60), (0, .30, .45)), sets.box((.02, .50, .60), (-.30, .06, .45)), sets.box((.02, .50, .60), (.30, .06, .45)), sets.box((.62, .50, .02), (0, .06, .74)), sets.box((.62, .50, .02), (0, .06, .20))), "#3a2b25", "wall", False)
    sets.put("front", sets.join(sets.box((.16, .03, .70), (-.31, -.20, .45)), sets.box((.16, .03, .70), (.31, -.20, .45)), sets.box((.62, .03, .12), (0, -.20, .155)), sets.box((.62, .03, .16), (0, -.20, .70))), "#23282c", "metal", False)
    logs = [sets.shift(sets.lathe([(0, -.16), (.034, -.16), (.036, 0), (.033, .16), (0, .16)], (0, 0, 0), None, 14), (x, y, z), rotation(x=90, z=r)) for x, y, z, r in ((-.13, .10, .245, 80), (.05, .13, .246, 97), (.14, .05, .245, 64), (-.05, .06, .292, 40))]
    q, f = sets.join(*logs)
    shade = np.clip(.35 + .65 * rng.random(len(q)), 0, 1)[:, None]
    sets.put("logs", (q, f), rgb("#3b2620") * shade + rgb("#ff7a30") * (rng.random((len(q), 1)) > .86) * .8, "plain", False)
    embers = [sets.ball((rng.uniform(-.24, .24), rng.uniform(-.10, .20), .214), np.array((.018, .014, .010)) * rng.uniform(.6, 1.5), 6, 10) for _ in range(70)]
    sets.put("embers", sets.join(*embers), "#ff8a3a", "flame", False)
    m = sets.Matchbox(match=False)
    inside_it = m.place((.0, -.035, .330), rotation(z=74) @ rotation(x=8), .62)
    with sets.Group() as g:
        key()
    g.place(inside_it + (0, 0, .004), rotation(z=74) @ rotation(x=8))
    s.camera((.015, -.52, .43), (.0, .0, .335), 50)
    s.light("key", (.0, .10, .40), power=1.5)
    s.light("key", (-.02, -.12, .42), power=.8, shadow=False)
    s.light("rim", (.2, -.6, .7), c, 1.4)
    s.light("fill", (0, -.6, .5), c, .8, shadow=False)
    s.look = type(s.look)(line=1.8 * s.small, exposure=2.6, key_color=(1.0, .68, .34), accent=(1.0, .50, .20), accent_power=.7, shadow=(.16, .06, .05))
    base = [(rng.uniform(-.25, .25), rng.uniform(.03, .16), .25) for _ in range(17)]
    near = [(-.030, -.045, .335), (-.012, -.03, .340), (.010, -.040, .336), (.026, -.030, .335), (.0, -.055, .330)]
    back, front = s.spot(base), s.spot(near)
    big, small = rng.uniform(.13, .26, 17), rng.uniform(.045, .085, 5)
    middle = s.spot([(0, .06, .36)])[0]

    def at(t):
        f = 1 + swing(t, 5, (.06, 9, .1), (.05, 13, .5), (.03, 21, .8))
        s.look.exposure = 2.6 * f
        s.emit = {11: .75 + .25 * f}
        away = 1 - s.solid_of(4, 5, 6)
        s.after = [glow(middle, 420 * s.small, (1.0, .52, .18), .55 * f), behind(flames(t, 5, back, back[:, 2] * big, seed=3), away), flames(t, 5, front, front[:, 2] * small, seed=5, much=.9)]
    return at


def behind(lay, open_there):
    """Something that is only seen where nothing stands in front of it."""
    def both(img):
        m = open_there()[..., None] if callable(open_there) else open_there
        return img * (1 - m) + lay(img.copy()) * m
    return both


@film(7, loop=5)
def chair(s):
    """Somebody pulls out the seventh chair."""
    p = s.who("you_white", hair=None, brows=False)
    sets.kitchen("evening", photos=photos(), chairs=(0, 1, 2, 3, 4, 5), lamps=True)
    for x, y in ((-.28, .85), (-.28, .05), (.28, .85), (.28, .05), (-.28, -.75), (.28, -.75), (.0, -1.02)):
        sets.plate((x, y, .752), soup="#c7702f", name=f"plate {x} {y}")
    sets.pot((.02, .48, .752))
    sets.salt((.12, -.10, .752))
    with sets.Group() as g:
        sets.chair((0, 0), 180, "#8a4b2c", slats=4, name="seventh")
    s.camera((-.62, -3.30, 1.30), (.04, -.55, .90), 30)
    lamplight(s, power=110)
    s.look.key_color, s.look.exposure = (1.0, .90, .70), 1.15
    q = s.spot([(.02, .48, .90), (.0, -1.02, .80)])

    def at(t):
        out = ease(t, 1.0, 2.4)
        hold = 1 - ease(t, 3.0, 4.0)
        y = -1.34 - .36 * out
        g.place((0, y, 0), rotation(z=9 * out))
        for_hands = np.array((0, y - .215, .925))
        a = Act(p).stand((0, y - .72), 180, floor=-.02).lean(9)
        for side, k in (("L", -1), ("R", 1)):
            at_rail = for_hands + rotation(z=9 * out) @ np.array((k * .13, 0, 0)) + np.array((k * .30, -.42, -.12)) * (1 - ease(t, .1, .8) * hold)
            a.around(side, at_rail, (k * -.05, .96, -.25), (0, -.2, -1), "grip", elbow=(k * .7, -.3, -.5), much=.8)
        a.do()
        for o in people_of(p):
            o.hide_render = False
        s.look.exposure = 1.15 * (1 + swing(t, 2, (.010, 3, .1)))
        s.after = [steam(t, 2, q[0], 46 * s.small, 170 * s.small), steam(t, 2, q[1], 30 * s.small, 110 * s.small, much=.35, seed=4)]
    return at


def people_of(p):
    return [l.object for l in p.layers]
