"""Sixteen seamless surfaces for buildings and vehicles, laid out side by side so that the engines can read them as a texture array.

Color sheet: rgb = base colour, a = how much of the surface glows at night (windows, lamps).
Detail sheet: rg = normal slope, b = occlusion, a = smoothness.
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

SIZE = 512
OUT = Path(__file__).resolve().parents[2] / "Assets/BlackHorizon/Art/Environment/Buildings"

# name: metres covered by one repeat, horizontally and vertically
TILES = {
    "concrete": (4, 4), "corrugated": (2, 2), "roofing": (4, 4), "curtain": (3, 3), "ribbon": (6, 3.5), "metal": (2, 2), "hangardoor": (4, 4),
    "stripes": (1, 1), "render": (3, 3), "slate": (2, 2), "boards": (3, 3), "interior": (8, 8), "shutter": (4, 4), "dome": (4, 4), "cottage": (3.2, 2.8),
    "lamp": (1, 1),
}
ORDER = list(TILES)


def noise(seed, *scales):
    """Seamless noise, -1..1, as the sum of blurred random fields. Scales are blur widths in pixels."""
    rng = np.random.default_rng(seed)
    out = np.zeros((SIZE, SIZE), np.float32)
    for i, s in enumerate(scales):
        s = (s, s) if np.isscalar(s) else s
        f = ndimage.gaussian_filter(rng.normal(size=(SIZE, SIZE)).astype(np.float32), s, mode="wrap")
        out += f / f.std() * 0.5 ** i
    return np.clip(out / (2.2 * sum(0.5 ** i for i in range(len(scales)))), -1.3, 1.3)


class Tile:
    def __init__(self, name, color, smooth):
        self.name = name
        self.w, self.h = TILES[name]
        self.color = np.ones((SIZE, SIZE, 3), np.float32) * np.array([int(color[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255
        self.height, self.smooth = np.zeros((SIZE, SIZE), np.float32), np.full((SIZE, SIZE), smooth, np.float32)
        self.glow, self.ao = np.zeros((SIZE, SIZE), np.float32), np.ones((SIZE, SIZE), np.float32)
        self.x = (np.arange(SIZE) + .5) / SIZE * self.w
        self.y = (1 - (np.arange(SIZE) + .5) / SIZE) * self.h
        self.xx, self.yy = np.meshgrid(self.x, self.y)

    def tint(self, amount):
        self.color *= (1 + np.asarray(amount, np.float32))[..., None]

    def paint(self, where, color, smooth=None, height=None, amount=1.0):
        a = np.clip(np.asarray(where, np.float32) * amount, 0, 1)
        c = np.array([int(color[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255
        self.color = self.color * (1 - a[..., None]) + c * a[..., None]
        if smooth is not None:
            self.smooth = self.smooth * (1 - a) + smooth * a
        if height is not None:
            self.height = self.height * (1 - a) + height * a
        return a

    def rect(self, x0, x1, y0, y1):
        px = SIZE / self.w
        py = SIZE / self.h
        return (np.clip((self.xx - x0) * px + .5, 0, 1) * np.clip((x1 - self.xx) * px + .5, 0, 1)
                * np.clip((self.yy - y0) * py + .5, 0, 1) * np.clip((y1 - self.yy) * py + .5, 0, 1))

    def joints(self, dx, dy, width, color="#4a4c4c", depth=-.6, ox=0.0, oy=0.0):
        a = np.zeros((SIZE, SIZE), np.float32)
        if dx:
            d = np.abs((self.xx + ox + dx / 2) % dx - dx / 2)
            a = np.maximum(a, np.clip((width / 2 - d) * SIZE / self.w + .5, 0, 1))
        if dy:
            d = np.abs((self.yy + oy + dy / 2) % dy - dy / 2)
            a = np.maximum(a, np.clip((width / 2 - d) * SIZE / self.h + .5, 0, 1))
        self.paint(a, color, height=depth)
        self.ao *= 1 - .35 * ndimage.gaussian_filter(a, 2.0, mode="wrap")
        return a

    def sheets(self, bump=2.0):
        dx = (np.roll(self.height, -1, 1) - np.roll(self.height, 1, 1)) * bump
        dy = (np.roll(self.height, -1, 0) - np.roll(self.height, 1, 0)) * bump
        n = np.stack([-dx, dy, np.ones_like(dx)], axis=-1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        color = np.concatenate([np.clip(self.color, 0, 1), self.glow[..., None]], axis=-1)
        detail = np.stack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, np.clip(self.ao, 0, 1), np.clip(self.smooth, 0, 1)], axis=-1)
        return color, detail


def window(t, x0, x1, y0, y1, lit, frame=.05, glass="#1c262e", rim="#7d8488"):
    t.paint(t.rect(x0 - frame, x1 + frame, y0 - frame, y1 + frame), rim, .4, .5)
    a = t.paint(t.rect(x0, x1, y0, y1), glass, .92, -.8)
    t.glow = np.maximum(t.glow, a * lit)
    t.ao *= 1 - .25 * t.rect(x0, x1, y1 - .12, y1)


def make():
    out = {}
    big, mid, fine = noise(1, 60, 24), noise(2, 9, 4), noise(3, 1.0)
    streaks = noise(4, (60, 3), (24, 1.5))

    t = Tile("concrete", "#9a9b97", .16)
    t.tint(.07 * big + .05 * mid + .05 * fine)
    t.height += .10 * fine + .08 * mid
    t.joints(4, 2, .025)
    t.paint(np.clip(streaks * .8 - .1, 0, 1), "#5f605c", amount=.35)
    out[t.name] = t

    t = Tile("corrugated", "#b7bfc4", .42)
    wave = np.cos(t.xx * 2 * np.pi / .25)
    t.height += wave * 2.2
    t.ao *= .86 + .14 * wave
    t.tint(.035 * big + .05 * np.clip(wave, -1, 0))
    t.paint(np.clip(streaks - .35, 0, 1), "#7d7a72", amount=.30)
    t.joints(0, 2, .02, "#7b8388", -.3)
    out[t.name] = t

    t = Tile("roofing", "#6d7072", .10)
    t.tint(.10 * big + .08 * mid + .14 * fine)
    t.height += .5 * fine
    t.joints(1, 0, .03, "#505355", .25)
    out[t.name] = t

    t = Tile("curtain", "#20303a", .93)
    t.tint(.10 * big)
    for i in range(2):
        for j in range(2):
            a = t.rect(i * 1.5, i * 1.5 + 1.5, j * 1.5, j * 1.5 + 1.5)
            t.tint(a * ((.10, -.12), (-.05, .14))[i][j])
            t.glow = np.maximum(t.glow, a * ((.75, .35), (.9, .55))[i][j])
    j_ = t.joints(1.5, 1.5, .07, "#6f777c", .8)
    t.glow *= 1 - j_
    t.smooth = t.smooth * (1 - j_) + .4 * j_
    out[t.name] = t

    t = Tile("ribbon", "#a9aba8", .18)
    t.tint(.05 * big + .04 * mid + .04 * fine)
    t.height += .08 * fine
    t.joints(3, 3.5, .02)
    for i in range(4):
        window(t, i * 1.5 + .06, i * 1.5 + 1.44, 1.05, 2.65, (.95, .0, .7, .25)[i])
    t.paint(np.clip(streaks, 0, 1) * (t.yy < 1.0), "#6a6b67", amount=.35)
    out[t.name] = t

    t = Tile("metal", "#c4c8ca", .48)
    t.tint(.03 * big + .02 * mid)
    t.joints(2, 2, .012, "#8a8f92", -.4)
    t.paint(np.clip(streaks - .4, 0, 1), "#7e7468", amount=.35)
    out[t.name] = t

    t = Tile("hangardoor", "#8f9aa2", .38)
    t.tint(.05 * big + .03 * mid)
    t.joints(4, 0, .08, "#3b4145", -1.2)
    t.joints(1, 0, .015, "#6d777e", -.4, ox=.5)
    for y in (.6, 1.9, 3.2):
        a = t.rect(0, 4, y, y + .14)
        t.height += a * 1.1
        t.tint(a * .06)
        t.ao *= 1 - .25 * t.rect(0, 4, y - .07, y)
    t.paint(np.clip(streaks - .2, 0, 1), "#5d5f5e", amount=.35)
    out[t.name] = t

    t = Tile("stripes", "#c8a51e", .40)
    a = ((t.xx + t.yy) % 1 < .5).astype(np.float32)
    t.paint(a, "#1b1c1d")
    t.tint(.06 * big + .05 * mid)
    out[t.name] = t

    t = Tile("render", "#cfcabd", .12)
    t.tint(.06 * big + .05 * mid + .05 * fine)
    t.height += .22 * fine + .15 * mid
    worn = np.clip(noise(8, 34, 10) * 1.5 - .7, 0, 1)
    t.paint(worn, "#a39d90", height=-.2, amount=.45)
    t.paint(np.clip(streaks - .1, 0, 1), "#8b8a7e", amount=.4)
    out[t.name] = t

    t = Tile("slate", "#4b5157", .30)
    rng = np.random.default_rng(6)
    rows = 10
    for r in range(rows):
        off = .5 * (r % 2)
        shade = rng.uniform(-.16, .16, 8)
        k = np.floor((t.xx / 2 * 8 + off)).astype(int) % 8
        row = (np.floor(t.yy / 2 * rows).astype(int) == r)
        t.tint(np.where(row, shade[k], 0))
    f = (t.yy / 2 * rows) % 1
    t.height += (1 - f) * 1.3
    t.ao *= .78 + .22 * np.clip((1 - f) * 5, 0, 1)
    edge = np.abs(((t.xx / 2 * 8 + .5 * (np.floor(t.yy / 2 * rows) % 2)) % 1) - .5) > .47
    t.paint(edge, "#2c3034", amount=.7)
    t.tint(.05 * fine)
    t.paint(np.clip(noise(9, 12, 5) - .35, 0, 1), "#6f7352", amount=.5)
    out[t.name] = t

    t = Tile("boards", "#7a3a2c", .16)
    n = 15
    k = np.floor(t.xx / 3 * n).astype(int) % n
    t.tint(np.random.default_rng(4).uniform(-.14, .14, n)[k])
    t.tint(.18 * noise(5, (50, 1.2), (20, .8)))
    t.joints(.2, 0, .016, "#2a1712", -.9)
    out[t.name] = t

    t = Tile("interior", "#3a3d3f", .20)
    t.tint(.05 * big)
    t.joints(4, 4, .20, "#25282a", .4)
    for x in (2, 6):
        for y in (2, 6):
            a = t.paint(t.rect(x - .9, x + .9, y - .12, y + .12), "#e8e6da", .4)
            t.glow = np.maximum(t.glow, a)
    out[t.name] = t

    t = Tile("shutter", "#9d2f25", .42)
    t.tint(.05 * big + .03 * mid)
    f = (t.yy % .5) / .5
    t.height += np.sin(f * np.pi) * 1.4
    t.joints(0, .5, .02, "#561812", -.5)
    t.joints(4, 0, .30, "#c9ccce", .6)
    window(t, .7, 3.3, 2.06, 2.44, .6, .03)
    out[t.name] = t

    t = Tile("dome", "#d9dcdc", .35)
    t.tint(.02 * big)
    for a_, b_ in ((1, 0), (.5, .8660254), (-.5, .8660254)):
        # Three families of lines; the vertical period is stretched slightly so that the pattern closes.
        q = (t.xx * a_ + t.yy * b_ * 1.1547005) / 1.0
        d = np.abs((q + .5) % 1 - .5)
        t.paint(np.clip((.018 - d) * 90, 0, 1), "#a9aeb0", height=.3)
    out[t.name] = t

    t = Tile("cottage", "#d5cfc0", .12)
    t.tint(.05 * big + .04 * mid + .04 * fine)
    t.height += .2 * fine
    window(t, 1.05, 2.15, .95, 2.15, .85, .07, rim="#e4e2da")
    t.paint(t.rect(1.57, 1.63, .95, 2.15) + t.rect(1.05, 2.15, 1.52, 1.57), "#e4e2da", height=.3)
    t.glow *= 1 - np.clip(t.rect(1.57, 1.63, .95, 2.15) + t.rect(1.05, 2.15, 1.52, 1.57), 0, 1)
    t.paint(t.rect(.95, 2.25, .80, .88), "#9a958a", height=.7)
    t.paint(np.clip(streaks - .1, 0, 1), "#8d8a7e", amount=.35)
    out[t.name] = t

    t = Tile("lamp", "#f2f0e6", .55)
    t.glow[:] = 1
    t.joints(.25, .25, .03, "#b9b8b0", -.3)
    out[t.name] = t
    return out


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", type=Path, default=OUT)
    a = p.parse_args()
    a.out.mkdir(parents=True, exist_ok=True)
    tiles = make()
    # One row: the order of the slices is then the same for every tool.
    color, detail = (np.concatenate(parts, axis=1) for parts in zip(*(tiles[name].sheets() for name in ORDER)))
    for name, sheet in (("Buildings_Color", color), ("Buildings_Detail", detail)):
        Image.fromarray((np.clip(sheet, 0, 1) * 255 + .5).astype(np.uint8), "RGBA").save(a.out / f"{name}.png", optimize=True)
    print("written", a.out)


if __name__ == "__main__":
    main()
