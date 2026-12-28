"""Texture painting shared by all models: one value per covered texel, exported as PBR maps."""
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

import atlas

FONTS = Path(__file__).resolve().parents[2] / "Assets/BlackHorizon/Art/Fonts"


def font(size, name="BarlowCondensed-SemiBold"):
    return ImageFont.truetype(str(FONTS / f"{name}.ttf"), size)


def rgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255


class Noise3:
    """Smooth tiling noise in space, so that patterns continue across texture seams. Values are about -1..1."""

    def __init__(self, seed, n=48):
        rng = np.random.default_rng(seed)
        v = ndimage.gaussian_filter(rng.normal(size=(n, n, n)).astype(np.float32), 0.85, mode="wrap")
        self.v, self.n = np.clip(v / v.std() / 2.2, -1.4, 1.4), n

    def __call__(self, p, size):
        q = (np.asarray(p, np.float32) / np.asarray(size, np.float32)).T % self.n
        return ndimage.map_coordinates(self.v, q, order=1, mode="grid-wrap")


class Coat:
    """Colour, roughness, metal and light of all covered texels of one atlas."""

    def __init__(self, raster):
        self.r = raster
        n = len(raster.rows)
        self.color = np.zeros((n, 3), np.float32)
        self.rough = np.full(n, 0.6, np.float32)
        self.metal = np.zeros(n, np.float32)
        self.light = np.zeros((n, 3), np.float32)
        self.height = np.zeros((raster.size, raster.size), np.float32)

    def base(self, materials):
        for name, (color, rough, metal) in materials.items():
            at = self.r.of_material(name)
            self.color[at], self.rough[at], self.metal[at] = rgb(color), rough, metal

    def mix(self, where, color, amount=1.0, rough=None, metal=None):
        a = np.asarray(where, np.float32) * amount
        i = np.nonzero(a > 0.002)[0]
        w = a[i][:, None]
        self.color[i] = self.color[i] * (1 - w) + np.asarray(color, np.float32) * w
        if rough is not None:
            self.rough[i] += (rough - self.rough[i]) * w[:, 0]
        if metal is not None:
            self.metal[i] += (metal - self.metal[i]) * w[:, 0]

    def decal(self, image, center, right, up, width, islands=None, depth=0.35, facing=0.25, tint=None, opacity=1.0, light=0.0, rough=None):
        """Projects a picture from outside. `right` and `up` are the directions of the picture on the model."""
        im = np.asarray(image.convert("RGBA"), np.float32) / 255
        h, w = im.shape[:2]
        right, up = np.asarray(right, np.float32), np.asarray(up, np.float32)
        right, up = right / np.linalg.norm(right), up / np.linalg.norm(up)
        out = np.cross(up, right)  # left-handed model axes
        height = width * h / w
        sel = np.arange(len(self.color)) if islands is None else np.nonzero(self.r.of_island(*islands))[0]
        d = self.r.position[sel] - np.asarray(center, np.float32)
        x, y, z = d @ right / width + 0.5, 0.5 - d @ up / height, d @ out
        ok = (x > 0) & (x < 1) & (y > 0) & (y < 1) & (np.abs(z) < depth) & (self.r.normal[sel] @ out > facing)
        sel, x, y = sel[ok], x[ok] * w - 0.5, y[ok] * h - 0.5
        # Average over the texel footprint so that small print does not break up.
        shrink = max(1.0, w / width / (self.r_scale if hasattr(self, "r_scale") else 270.0))
        if shrink > 1.3:
            im = np.stack([ndimage.gaussian_filter(im[..., c], shrink * 0.42) for c in range(4)], axis=-1)
        px = np.stack([ndimage.map_coordinates(im[..., c], [y, x], order=1, mode="constant") for c in range(4)], axis=1)
        a = px[:, 3] * opacity
        c = px[:, :3] if tint is None else np.broadcast_to(np.asarray(tint, np.float32), (len(sel), 3))
        self.color[sel] = self.color[sel] * (1 - a[:, None]) + c * a[:, None]
        if rough is not None:
            self.rough[sel] += (rough - self.rough[sel]) * a
        if light:
            self.light[sel] = self.light[sel] * (1 - a[:, None]) + c * a[:, None] * light

    def pen_layers(self, pen, groove_depth=1.0, rivet_height=0.35):
        g, v = pen.shrink(pen.groove), pen.shrink(pen.rivet)
        self.height += -groove_depth * g + rivet_height * v
        self.groove, self.rivet = g[self.r.mask], v[self.r.mask]
        soft = ndimage.gaussian_filter(g, 3.5)
        self.grime = np.clip(soft[self.r.mask] * 3.0, 0, 1)
        # Panels never sit perfectly flush: give each its own tone.
        labels, n = ndimage.label((g < 0.35) & self.r.mask)
        rng = np.random.default_rng(11)
        self.panel_tone = rng.uniform(-1, 1, n + 1).astype(np.float32)[labels][self.r.mask]
        self.panel_gloss = rng.uniform(-1, 1, n + 1).astype(np.float32)[labels][self.r.mask]
        self.panel_tone[labels[self.r.mask] == 0] = 0

    def normal_map(self, strength=1.0):
        h = self.height
        near = atlas.nearest_filled(self.r.mask)
        h = h[near[0], near[1]]
        dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
        dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
        # Image rows run down, texture v runs up.
        n = np.stack([-dx, dy, np.ones_like(h)], axis=-1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        n[~self.r.mask] = (0, 0, 1)
        return n

    def save(self, folder, name, occlusion, sizes, normal_strength=1.0, light_size=1024):
        """sizes: {suffix: pixels}. Writes BaseColor, Normal, Mask (metal, occlusion, -, smoothness), Emission."""
        folder = Path(folder)
        folder.mkdir(parents=True, exist_ok=True)
        near = atlas.nearest_filled(self.r.mask)

        def full(values):
            return self.r.image(values)[near[0], near[1]]

        def resized(a, size, mode):
            im = Image.fromarray(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8), mode)
            return im if im.size[0] == size else im.resize((size, size), Image.LANCZOS)

        color = full(self.color)
        mask = np.stack([full(self.metal), full(occlusion), np.zeros_like(color[..., 0]), 1 - full(self.rough)], axis=-1)
        normal = self.normal_map(normal_strength) * 0.5 + 0.5
        out = []
        for suffix, size in sizes.items():
            for part, a, mode, ext in (("BaseColor", color, "RGB", "jpg"), ("Normal", normal, "RGB", "png"), ("Mask", mask, "RGBA", "png")):
                s = size if part != "Mask" else size // 2
                path = folder / f"{name}_{part}{suffix}.{ext}"
                resized(a, s, mode).save(path, **({"quality": 93, "subsampling": 0} if ext == "jpg" else {"optimize": True}))
                out.append(path)
        if self.light.max() > 0:
            path = folder / f"{name}_Emission.png"
            resized(full(self.light), light_size, "RGB").save(path, optimize=True)
            out.append(path)
        return out


def text_image(lines, size=64, name="BarlowCondensed-SemiBold", color=(255, 255, 255, 255), align="center", spacing=0.12, pad=0.15):
    lines = [lines] if isinstance(lines, str) else lines
    f = font(size, name)
    boxes = [f.getbbox(t) for t in lines]
    w = max(b[2] - b[0] for b in boxes)
    step = int(size * (0.78 + spacing))
    p = int(size * pad)
    im = Image.new("RGBA", (w + 2 * p, step * len(lines) + 2 * p), (*color[:3], 0))
    d = ImageDraw.Draw(im)
    for i, (t, b) in enumerate(zip(lines, boxes)):
        x = p - b[0] + ((w - (b[2] - b[0])) // 2 if align == "center" else 0)
        d.text((x, p + i * step - int(size * 0.22)), t, font=f, fill=color)
    return im


def shape_image(size, draw):
    """Draws with 4x supersampling; `draw` gets the drawing object and a function from -1..1 to pixels."""
    n = size * 4
    im = Image.new("L", (n, n), 0)
    d = ImageDraw.Draw(im)
    draw(d, lambda pts: [((x * 0.5 + 0.5) * n, (0.5 - y * 0.5) * n) for x, y in pts], n)
    a = im.resize((size, size), Image.LANCZOS)
    out = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    out.putalpha(a)
    return out


def arc(r, a0, a1, n=48):
    return [(r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a in np.linspace(a0, a1, n)]


def insignia(size=512):
    """AERIS: an open ring broken by a rising chevron."""
    def draw(d, px, n):
        d.polygon(px(arc(.92, 122, 418, 90) + arc(.74, 418, 122, 90)), fill=255)
        d.polygon(px([(0, .98), (.60, .06), (.60, -.30), (0, .58), (-.60, -.30), (-.60, .06)]), fill=255)
    return shape_image(size, draw)


def lantern(size=512):
    """Squadron badge of the Lamplighters: a storm lantern throwing three rays each way."""
    def draw(d, px, n):
        d.polygon(px([(-.24, .46), (.24, .46), (.34, .30), (-.34, .30)]), fill=255)
        d.polygon(px([(-.34, .26), (.34, .26), (.28, -.42), (-.28, -.42)]), fill=255)
        d.polygon(px([(-.24, .18), (.24, .18), (.20, -.34), (-.20, -.34)]), fill=0)
        d.polygon(px([(0, .10), (.10, -.10), (.07, -.24), (0, -.29), (-.07, -.24), (-.10, -.10)]), fill=255)
        d.polygon(px([(-.38, -.46), (.38, -.46), (.38, -.58), (-.38, -.58)]), fill=255)
        d.line(px([(x, y + .52) for x, y in arc(.20, 0, 180, 24)]), fill=255, width=int(n * .028), joint="curve")
        for s in (1, -1):
            for a in (-28, 0, 28):
                c, q = math.cos(math.radians(a)), math.sin(math.radians(a))
                d.line(px([(s * (.46 * c), -.08 + .46 * q), (s * (.80 * c), -.08 + .80 * q)]), fill=255, width=int(n * .022))
    return shape_image(size, draw)


def triangle(size=256):
    def draw(d, px, n):
        d.polygon(px([(0, .9), (.92, -.75), (-.92, -.75)]), fill=255)
        d.polygon(px([(0, .52), (.58, -.55), (-.58, -.55)]), fill=0)
        d.polygon(px([(-.09, .22), (.09, .22), (.05, -.22), (-.05, -.22)]), fill=255)
        d.ellipse([*px([(-.08, -.30)])[0], *px([(.08, -.46)])[0]], fill=255)
    return shape_image(size, draw)
