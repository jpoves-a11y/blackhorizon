"""Draws the films of the story: short scenes with the same people, the same ink and the same dots as the portraits.

    MPFB_DATA=... python3 tools/art/story/films.py <folder> look <name> [second ...]     one picture for each moment, small and quick
    MPFB_DATA=... python3 tools/art/story/films.py <folder> draw <name> [part of parts]  all pictures of a film
    python3 tools/art/story/films.py <folder> pack [name ...]                            puts what has been drawn into the project

A film first runs from its beginning to `loop`, and from there it goes round and round until the page is turned. Where nothing
moves but steam, light or rain, the scene is measured once and only printed anew, so such a film takes a minute. Otherwise only the
parts of the picture are measured again in which something has changed, and the whole of it when the camera moves. The films are
silent: what is to be heard, and when, stands in sounds.py and is written into the list beside them.
"""

import json
import subprocess
import sys
from pathlib import Path

import numpy as np

import sounds

HOME = Path(__file__).resolve().parents[3] / "Assets/BlackHorizon/Art/Story/Films"
WIDE, HIGH, RATE = 1280, 576, 12
CELL, SMALL = 32, 25                    # what has changed is measured anew in squares of so many points; a picture of so many percent shows where that is
NEAR = 8                                # and so many points of that one around it, because the edge of a shadow may move by less than one of them
FILMS = {}


def film(seconds, loop=0.0, size=(WIDE, HIGH), name=None, stage=False):
    """`loop`: from here on it goes round and round. `stage`: only a place, and the portraits of people stand in front of it."""
    def keep(f):
        FILMS[name or f.__name__] = dict(make=f, seconds=seconds, loop=loop, size=size, stage=stage)
        return f
    return keep


class Share:
    """A mask that is asked for later, because the picture has not been measured yet."""

    def __init__(self, ask, turned=False):
        self.ask, self.turned = ask, turned

    def __rsub__(self, one):
        return Share(self.ask, not self.turned)

    def __call__(self):
        return 1 - self.ask() if self.turned else self.ask()


class Stage:
    """
    The scene of one film, and how it is printed. A film changes `look`, `emit`, `after` and moves things; the rest is done here.

    Only lamps that throw shadows are left to Cycles, one after the other and with a single ray, so there is no grain; what
    the others give is worked out from the places and the directions of the surfaces.
    """

    def __init__(self, name, scale=2, small=1.0):
        import ink
        import people
        f = FILMS[name]
        self.ink, self.scale = ink, scale
        self.size = tuple(int(round(v * small / 2)) * 2 for v in f["size"])
        self.small = small
        people.FINEST = 1                   # nobody is as close here as on a portrait
        scene = ink.scene(self.size[0] * scale, self.size[1] * scale, 1)
        scene.view_layers[0].use_pass_position = True
        scene.cycles.pixel_filter_type = "BOX"
        self.lamps, self.others = [], []
        self.look, self.emit, self.after, self.before = ink.Look(line=1.6 * small), {}, [], None
        self.dark, self.measured, self.shine, self.people, self.kept = .30, None, None, {}, {}
        self.at = f["make"](self)

    def light(self, kind, at, to=(0, 0, 0), power=100.0, spot=None, shadow=None, soft=.3):
        """A lamp of the key, rim or fill light; key lamps throw shadows unless told otherwise. Gives a number for `move`."""
        if kind == "key" if shadow is None else shadow:
            self.lamps.append(self.ink.light(kind, at, to, power, 0, spot, True, soft))
            return None
        self.others.append([kind, np.asarray(at, float), np.asarray(to, float), power, spot, soft])
        return len(self.others) - 1

    def sun(self, kind, towards, power=3.0):
        self.lamps.append(self.ink.sun(kind, towards, power))

    def measure(self):
        """Glass is left away first and measured on its own, so that the printer can lay it over the rest."""
        import bpy
        glass = [o for o in bpy.data.objects if o.type == "MESH" and not o.hide_render and o.active_material and o.active_material.pass_index == self.ink.GLASS]
        for o in glass:
            o.hide_render = True
        p = self.lit()
        for o in glass:
            o.hide_render = False
        if glass:
            for lamp in self.lamps[1:]:
                lamp.hide_render = True
            for lamp in self.lamps[:1]:
                lamp.hide_render = False
            p["glass"] = self.shot("glass", self.ink.GLASS)
        return p

    def shot(self, key, only=None):
        """
        The measurements of the scene as it stands now. They are kept under `key`, and the next time only those squares are measured anew
        in which a small picture shows a difference; with `only`, those that have things with this index in them or close by.
        """
        from scipy.ndimage import binary_dilation
        small = self.ink.shoot(percent=SMALL)
        full, before = self.kept.get(key, (None, None))
        if full is not None:
            other = self.ink.differs(before, small)
            if only:
                other &= binary_dilation((np.round(small["index"]) == only) | (np.round(before["index"]) == only), iterations=CELL * SMALL // 100)
            h, w = full["depth"].shape
            y, x = np.nonzero(binary_dilation(other, iterations=NEAR))
            cells = np.zeros((-(-h // CELL), -(-w // CELL)), bool)
            cells[y * 100 // SMALL // CELL, x * 100 // SMALL // CELL] = True
            parts = self.ink.boxes(cells, cells.size // 36) if cells.mean() < .7 else [(0, 0, *cells.shape[::-1])]
            if sum((r - l) * (b - t) for l, t, r, b in parts) > .85 * cells.size:
                full = None
            else:
                for l, t, r, b in parts:
                    l, t, r, b = l * CELL, t * CELL, min(r * CELL, w), min(b * CELL, h)
                    # Half a point more keeps Blender from cutting one off. It counts from below, so up and down it is half a point less.
                    part = self.ink.shoot(((l + .5) / w, max(t - .5, 0) / h, min((r + .5) / w, 1), (b - .5) / h))
                    for k, v in part.items():
                        full[k][t:b, l:r] = v
        if full is None:
            full = self.ink.shoot()
        self.kept[key] = full, small
        return full

    def lit(self):
        p = None
        for i, lamp in enumerate(self.lamps or [None]):
            for other in self.lamps:
                other.hide_render = other is not lamp
            q = self.shot(i)
            p = {**q, "light": q["light"] + 0, "gloss": q["gloss"] + 0} if p is None else {**p, "light": p["light"] + q["light"], "gloss": p["gloss"] + q["gloss"]}
        n = p["normal"]
        for kind, at, to, power, spot, soft in self.others:
            way = at.astype(np.float32) - p["place"]
            far = np.einsum("hwk,hwk->hw", way, way)
            much = np.clip(np.einsum("hwk,hwk->hw", way, n), 0, None) / np.maximum(far, 1e-6) ** 1.5 * (power / (4 * np.pi ** 2))
            if spot:
                axis = (to - at) / np.linalg.norm(to - at)
                along = -np.einsum("hwk,k->hw", way, axis.astype(np.float32)) / np.sqrt(np.maximum(far, 1e-9))
                edge = np.cos(np.radians(spot) / 2)
                much = much * ease(along, edge, edge + (1 - edge) * soft + 1e-4)
            p["light"][..., "key rim fill".split().index(kind)] += np.where(p["alpha"] > 0, much, 0).astype(np.float32)
        return p

    def camera(self, *how, **more):
        return self.ink.camera(*how, **more)

    def who(self, name, thin=.5, **less):
        """Somebody from the cast, with fewer but thicker hairs. With `hair=None` and so on, parts are left away that nobody will see."""
        import cast
        from people import Person
        look = {k: v for k, v in {**cast.LOOKS[name], **less}.items() if v is not None}
        fewer = lambda h, count, radius: {**h, "count": int(h.get("count", count) * thin), "radius": h.get("radius", radius) * thin ** -.6}
        if "hair" in look:
            look["hair"] = fewer(look["hair"], 15000, .00042)
        if "hairs" in look:
            look["hairs"] = [fewer(h, 15000, .00042) for h in look["hairs"]]
        if "beard" in look:
            look["beard"] = fewer(look["beard"], 5200, .00028)
        # Seen from this far, a knot of hairs as thin as in a portrait would be all outline.
        look["wears"] = [(n, {**how, "count": 700, "radius": .0016}) if n in ("bun", "braid") else (n, how) for n, how in look["wears"]]
        p = Person(look)
        p.cuffs()
        p.button()
        self.people[name] = p.build()
        return p

    def mask(self, *index):
        """Where things of a kind are in the picture, 0..1: windows, for example, so that it rains behind them only. To be asked once the picture is measured."""
        def where():
            k = self.scale
            m = np.isin(np.round(self.measured["index"]), index).astype(np.float32)
            h, w = m.shape[0] // k, m.shape[1] // k
            return m[:h * k, :w * k].reshape(h, k, w, k).mean(axis=(1, 3))
        return where

    def where(self, test):
        """Like `mask`, but asks where the points of the picture are in the world: for something drawn flat that has other things before it."""
        def ask():
            k = self.scale
            m = np.asarray(test(self.measured["place"]), np.float32)
            h, w = m.shape[0] // k, m.shape[1] // k
            return m[:h * k, :w * k].reshape(h, k, w, k).mean(axis=(1, 3))
        return ask

    def solid_of(self, *index):
        """Like `mask`, as something that can be taken from one: 1 - s.solid_of(4) is everywhere but on cloth."""
        return Share(self.mask(*index))

    def spot(self, points):
        """Where points of the world are in the picture, and how large a metre is there."""
        import bpy
        from bpy_extras.object_utils import world_to_camera_view
        from mathutils import Vector
        s = bpy.context.scene
        bpy.context.view_layer.update()
        q = np.array([tuple(world_to_camera_view(s, s.camera, Vector(tuple(map(float, p))))) for p in np.atleast_2d(points)])
        metre = s.camera.data.lens / s.camera.data.sensor_width * self.size[0] / q[:, 2]
        return np.stack((q[:, 0] * self.size[0], (1 - q[:, 1]) * self.size[1], metre), axis=1)

    def frame(self, t):
        self.after = []
        drawn = self.at(t)
        if drawn is not None:               # a film that is drawn flat gives its picture itself
            out = drawn
        else:
            shine = [(*at, *to, power) for _, at, to, power, *_ in self.others]
            if self.measured is None or self.ink.CHANGED["yes"] or shine != self.shine:         # a lamp that goes out moves nothing
                self.measured, self.shine = self.measure(), shine
            p = dict(self.measured)
            if self.emit:
                index, emit = np.round(p["index"]), p["emit"].copy()
                for k, v in self.emit.items():
                    emit[index == k] *= np.asarray(v, np.float32)
                p["emit"] = emit
            if self.before:
                p = self.before(p)
            c, self.solid = self.ink.page(p, self.look, self.scale)       # `solid`: where there is something at all
            out = c * self.solid[..., None]
            if "glass" in p:
                out = self.ink.glaze(out, p["glass"], self.look, self.scale)
        for f in self.after:
            out = f(out)
        if self.dark:
            h, w = out.shape[:2]
            y, x = np.mgrid[-1:1:h * 1j, -1:1:w * 1j]
            out = out * (1 - self.dark * np.clip((x * x * .62 + y * y * .55) ** 1.3, 0, 1))[..., None]
        return np.clip(out, 0, 1)


# --- What is laid over a picture ---------------------------------------------------------------------------------------

def ease(x, a=0.0, b=1.0):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def steam(t, period, at, wide, high, color=(.93, .94, .91), much=.42, seed=0, turns=1):
    """Wisps that rise from a place in the picture; after `period` seconds everything is where it was."""
    rng = np.random.default_rng(seed)
    how = rng.uniform(0, 1, (4, 3))

    def lay(img):
        h, w = img.shape[:2]
        x0, x1, y0, y1 = int(max(at[0] - wide * 1.3, 0)), int(min(at[0] + wide * 1.3, w)), int(max(at[1] - high, 0)), int(min(at[1], h))
        if x1 <= x0 or y1 <= y0:
            return img
        y, x = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        v = (at[1] - y) / high
        total = np.zeros_like(v)
        for k, (a, b, c) in enumerate(how):
            middle = at[0] + wide * ((k - 1.5) * .26 * (.6 + v) + (.10 + .34 * v) * np.sin(2 * np.pi * (v * (1.0 + .5 * b) - turns * t / period + a)))
            body = np.exp(-((x - middle) / (wide * (.055 + .15 * v))) ** 2)
            total += body * (.62 + .38 * np.sin(2 * np.pi * (v * 1.7 - 2 * turns * t / period + c)))
        a = ease(total, .32, .75) * ease(v, 0, .12) * (1 - ease(v, .45, 1.0)) * much
        img[y0:y1, x0:x1] = img[y0:y1, x0:x1] * (1 - a[..., None]) + np.array(color) * a[..., None]
        return img
    return lay


def flames(t, period, spots, size, seed=1, much=1.0, color=((1.0, .56, .18), (1.0, .93, .66))):
    """Small flames that stand on places of the picture; `size` is their height in points."""
    rng = np.random.default_rng(seed)
    n = len(spots)
    phase, k = rng.uniform(0, 2 * np.pi, (n, 3)), rng.integers(2, 6, (n, 3))
    size = np.broadcast_to(size, (n,))

    def lay(img):
        h, w = img.shape[:2]
        for i, (x0, y0) in enumerate(np.asarray(spots)[:, :2]):
            s = size[i] * much * (1 + .11 * np.sin(2 * np.pi * k[i, 0] * t / period + phase[i, 0]) + .06 * np.sin(2 * np.pi * k[i, 1] * t / period + phase[i, 1]))
            if s < 1:
                continue
            lean = .10 * np.sin(2 * np.pi * k[i, 2] * t / period + phase[i, 2])
            a, b, c, d = int(max(x0 - s, 0)), int(min(x0 + s, w)), int(max(y0 - s * 1.15, 0)), int(min(y0 + s * .15, h))
            if b <= a or d <= c:
                continue
            y, x = np.mgrid[c:d, a:b].astype(np.float32)
            v = (y0 + s * .06 - y) / s
            u = np.clip(v, 0, 1)
            half = s * .62 * u ** .5 * (1 - u) ** .85
            off = np.abs(x + .5 - x0 - lean * s * u * u)
            outer = np.clip((half - off) * 1.4 + .5, 0, 1) * (v > 0) * (v < 1)
            inner = np.clip((half * .55 - off) * 1.4 + .5, 0, 1) * (v > .02) * (v < .72)
            part = img[c:d, a:b]
            part = part * (1 - outer[..., None]) + np.array(color[0]) * outer[..., None]
            img[c:d, a:b] = part * (1 - inner[..., None]) + np.array(color[1]) * inner[..., None]
        return img
    return lay


def blaze(t, period, at, wide, high, seed=1, much=1.0, fine=1.0, foot=.16, colors=((.80, .17, .06), (.98, .46, .12), (1.0, .76, .28), (1.0, .95, .72))):
    """A fire in layers of flat colour that rises out of a noise: `at` is the middle of its foot in the picture, `wide` and `high` are points,
    `foot` is the share of its height over which it grows out of what burns."""
    rng = np.random.default_rng(seed)
    maps = [rng.random((16 * k, 48)).astype(np.float32) for k in (1, 2)]              # they repeat, so that the fire does too

    def noise(m, a, b):
        i, j = np.floor(a).astype(int), np.floor(b).astype(int)
        f, g = a - i, b - j
        f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g)
        q = lambda di, dj: m[(j + dj) % m.shape[0], (i + di) % m.shape[1]]
        return (q(0, 0) * (1 - f) + q(1, 0) * f) * (1 - g) + (q(0, 1) * (1 - f) + q(1, 1) * f) * g

    def lay(img):
        h, w = img.shape[:2]
        x0, x1, y0, y1 = int(max(at[0] - wide * .8, 0)), int(min(at[0] + wide * .8, w)), int(max(at[1] - high * 2.1, 0)), int(min(at[1] + high * .06, h))
        if x1 <= x0 or y1 <= y0:
            return img
        y, x = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        u, v, turn = (x - at[0]) / (wide * .5), (at[1] - y) / high, t / period
        a, b = (x - at[0]) / (high * .17) * fine + 24, v * 1.5 * fine
        a = a + (noise(maps[0], a * .45 + 7, b * .8 - 16 * turn) - .5) * 2.4 * np.clip(v, 0, 1)
        n = .68 * noise(maps[0], a, b - 16 * turn) + .32 * noise(maps[1], a * 2.1 + 3, b * 2 - 32 * turn)
        level = (1.02 - v / much) - .50 * np.abs(u) ** 3 - 6 * np.clip(np.abs(u) - 1, 0, None) + (n - .5) * 2.1 * np.clip(v * 2.4 + .12, 0, 1)
        rises = ease(v + .05 - .10 * u * u, 0, max(foot, .01))
        out = img[y0:y1, x0:x1]
        for edge, color in zip((.0, .20, .44, .74), colors):
            m = (np.clip((level - edge) * high * .16 + .5, 0, 1) * rises)[..., None]
            out = out * (1 - m) + np.array(color) * m
        img[y0:y1, x0:x1] = out
        return img
    return lay


def glow(at, radius, color, much=.5, dots=6.0):
    """Light round a place, in rings of dots like the rest of the print."""
    def lay(img):
        import ink
        h, w = img.shape[:2]
        y, x = np.mgrid[:h, :w].astype(np.float32)
        r = np.hypot(x - at[0], y - at[1]) / radius
        v = np.exp(-r * r * 2.2)
        a = np.clip(v * .72 + ink.step(v + ink.screen((h, w), dots) * .30, .42, .10) * .28, 0, 1) * much
        return img + (1 - np.clip(img, 0, 1)) * np.array(color) * a[..., None]
    return lay


def rain(t, period, mask=None, much=.35, slant=.12, seed=2, color=(.80, .88, .95), long=(18, 60), count=260, speed=(5, 9), size=1.0):
    """Streaks that fall through the picture (or where `mask` is 1) and are back where they were after `period`."""
    rng = np.random.default_rng(seed)
    start, length, turns, bright = rng.uniform(0, 1, (count, 2)), rng.uniform(*long, count) * size, rng.integers(speed[0], speed[1] + 1, count), rng.uniform(.4, 1, count)

    def lay(img):
        from PIL import Image, ImageDraw
        h, w = img.shape[:2]
        layer = Image.new("L", (w * 2, h * 2), 0)
        d = ImageDraw.Draw(layer)
        for i in range(count):
            y = ((start[i, 1] + turns[i] * t / period) % 1) * (h + length[i] * 2) - length[i]
            x = start[i, 0] * (w + h * slant * 2) - h * slant + (y - h / 2) * -slant
            d.line([(x * 2, y * 2), ((x + length[i] * slant) * 2, (y - length[i]) * 2)], fill=int(255 * bright[i]), width=max(int(2 * size), 1))
        a = np.asarray(layer.resize((w, h), Image.BILINEAR), np.float32) / 255 * much
        if mask is not None:
            a = a * mask()
        return img * (1 - a[..., None]) + np.array(color) * a[..., None]
    return lay


def shade(amount, color=(0, 0, 0)):
    """Fades the whole picture to a colour."""
    return lambda img: img * (1 - amount) + np.array(color) * amount


def swing(t, period, *parts):
    """A quiet movement that repeats: parts are (how much, how often in a period, where it begins)."""
    return sum(m * np.sin(2 * np.pi * (n * t / period + p)) for m, n, p in parts)


# --- Doing it ----------------------------------------------------------------------------------------------------------

def moments(f):
    return np.arange(int(round(f["seconds"] * RATE))) / RATE


def look(folder, name, times):
    s = Stage(name, 2, .5)
    cuts = [s.frame(t) for t in times]
    rows = [np.concatenate(cuts[i:i + 3] + [np.zeros_like(cuts[0])] * (3 - len(cuts[i:i + 3])), axis=1) if len(cuts) > 1 else cuts[0] for i in range(0, len(cuts), 3)]
    s.ink.save(folder / f"look_{name}.png", np.concatenate(rows))


def draw(folder, name, part=0, parts=1):
    from PIL import Image
    f, s = FILMS[name], Stage(name)
    place = folder / name
    place.mkdir(parents=True, exist_ok=True)
    for k, t in enumerate(moments(f)):
        file = place / f"{k:04d}.jpg"
        if k * parts // len(moments(f)) != part or file.exists():
            continue
        Image.fromarray((s.frame(t) * 255 + .5).astype(np.uint8)).save(file, quality=95, subsampling=0)
        print(f"{name} {k + 1}/{len(moments(f))}", flush=True)


def pack(folder, names):
    """One silent film for each scene, and a list of how long they are and where they go round."""
    HOME.mkdir(parents=True, exist_ok=True)
    index = HOME / "Films.json"
    old = {f["name"]: f for f in json.loads(index.read_text())["films"]} if index.exists() else {}
    for name in names or [n for n in FILMS if (folder / n).is_dir()]:
        f, count = FILMS[name], len(moments(FILMS[name]))
        if len(list((folder / name).glob("*.jpg"))) != count:
            print(f"{name}: not finished")
            continue
        first = int(f["loop"] * RATE + .01)                    # the picture where it begins again: one that needs none of those before it
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", str(RATE), "-i", str(folder / name / "%04d.jpg"), "-an", "-c:v", "libx264", "-preset", "veryslow", "-tune", "animation", "-crf", "25",
                        "-pix_fmt", "yuv420p", "-profile:v", "high", "-level", "4.0", "-bf", "2", "-force_key_frames", f"{first / RATE - .01:.4f}", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709",
                        "-vf", "scale=out_color_matrix=bt709:out_range=tv", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:v", "+bitexact", "-movflags", "+faststart", str(HOME / f"{name}.mp4")], check=True)
        old[name] = dict(name=name, seconds=round(count / RATE, 4), loop=round(first / RATE, 4), stage=f["stage"])
        print(f"{name}: {count} pictures, {(HOME / f'{name}.mp4').stat().st_size // 1024} KB")
    lines = ",\n".join("  " + json.dumps({**old[n], **sounds.heard(n, old[n]["seconds"])}) for n in sorted(old))
    index.write_text(f'{{ "wide": {WIDE}, "high": {HIGH}, "rate": {RATE}, "films": [\n{lines}\n] }}\n')


if __name__ == "__main__":
    sys.modules.setdefault("films", sys.modules["__main__"])
    import apron  # noqa: F401  the films themselves
    import inserts  # noqa: F401
    import outside  # noqa: F401
    import radar  # noqa: F401
    import scenes  # noqa: F401
    where, what, rest = Path(sys.argv[1]), sys.argv[2], sys.argv[3:]
    if what == "look":
        look(where, rest[0], [float(v) for v in rest[1:]] or [0])
    elif what == "draw":
        draw(where, rest[0], *(int(v) for v in rest[1:3]))
    elif what == "pack":
        pack(where, rest)
    else:
        print("\n".join(f"{n:14s} {f['seconds']:5.1f} s, round from {f['loop']:.1f}" for n, f in FILMS.items()))
