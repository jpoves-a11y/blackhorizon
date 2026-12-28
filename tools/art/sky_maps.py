"""Tileable noise for clouds, haze, sea and ground, and the painted runway numbers.

  Noise.png        512 x 512   r soft fractal noise, g cumulus cover, b cell noise, a blue noise for dithering
                               (r and g are spread evenly over 0..1, so a threshold of 0.7 covers 30 % of the sky)
  CloudNoise.png   64 slices of 64 x 64 in one row   r billows, g fine billows
  WaterNormal.png  512 x 512   rg slope of a wind sea (east, north) as 0.5 + slope, b height
  RunwayNumbers.png  "09" and "27" as distance fields, 0.5 on the outline
"""

import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/BlackHorizon/Art"
OUT = ART / "Environment/Sky"
SLICES = 64


def even(a):
    """Replaces every value by its rank, 0..1."""
    order = np.argsort(a, axis=None, kind="stable")
    ranks = np.empty(a.size, np.float32)
    ranks[order] = np.linspace(0, 1, a.size, dtype=np.float32)
    return ranks.reshape(a.shape)


def gradient_noise(shape, cells, rng):
    """Periodic Perlin noise with `cells` lattice cells along every axis."""
    dims = len(shape)
    gradients = rng.normal(size=(cells,) * dims + (dims,))
    gradients /= np.linalg.norm(gradients, axis=-1, keepdims=True)
    axes = [(np.arange(n) + 0.5) / n * cells for n in shape]
    grid = np.meshgrid(*axes, indexing="ij")
    base = [np.floor(g).astype(int) for g in grid]
    part = [g - b for g, b in zip(grid, base)]
    fade = [p * p * p * (p * (p * 6 - 15) + 10) for p in part]
    total = np.zeros(shape)
    for corner in range(1 << dims):
        bits = [(corner >> d) & 1 for d in range(dims)]
        g = gradients[tuple((b + o) % cells for b, o in zip(base, bits))]
        dot = sum((p - o) * g[..., d] for d, (p, o) in enumerate(zip(part, bits)))
        weight = np.ones(shape)
        for f, o in zip(fade, bits):
            weight = weight * (f if o else 1 - f)
        total += dot * weight
    return total


def cell_noise(shape, cells, rng):
    """Periodic distance to the nearest of one random point per cell, in cell sizes."""
    dims = len(shape)
    points = rng.random((cells,) * dims + (dims,))
    axes = [(np.arange(n) + 0.5) / n * cells for n in shape]
    grid = np.meshgrid(*axes, indexing="ij")
    base = [np.floor(g).astype(int) for g in grid]
    part = [g - b for g, b in zip(grid, base)]
    best = np.full(shape, 9.0)
    for offset in np.ndindex(*(3,) * dims):
        o = [k - 1 for k in offset]
        p = points[tuple((b + k) % cells for b, k in zip(base, o))]
        d = sum((p[..., i] + o[i] - part[i]) ** 2 for i in range(dims))
        best = np.minimum(best, d)
    return np.sqrt(best)


def fractal(make, shape, cells, octaves, rng, gain=0.5):
    return sum(make(shape, cells << i, rng) * gain**i for i in range(octaves))


def blue_noise(size, rng, rounds=14):
    """White noise with its slow variations removed again and again, evened out in between."""
    a = rng.random((size, size))
    for _ in range(rounds):
        a = even(a - ndimage.gaussian_filter(a, 1.6, mode="wrap"))
    return a


def noise_map():
    rng = np.random.default_rng(3)
    size = (512, 512)
    soft = even(fractal(gradient_noise, size, 4, 6, rng))
    billows = 1 - fractal(cell_noise, size, 5, 4, rng, 0.55) / 1.6
    cover = even(billows + 0.55 * fractal(gradient_noise, size, 3, 4, rng))
    cells = np.clip(1 - fractal(cell_noise, size, 16, 3, rng) / 1.35, 0, 1)
    dither = np.tile(blue_noise(128, rng), (4, 4))
    return np.stack([soft, cover, cells, dither], -1)


def cloud_noise():
    rng = np.random.default_rng(11)
    shape = (SLICES,) * 3
    large = np.clip(1 - fractal(cell_noise, shape, 4, 3, rng) / 1.35, 0, 1)
    soft = fractal(gradient_noise, shape, 4, 3, rng)
    billows = np.clip(large + 0.35 * soft, 0, 1)
    fine = np.clip(1 - fractal(cell_noise, shape, 9, 2, rng) / 1.2, 0, 1)
    spread = lambda a: np.clip((a - np.quantile(a, 0.01)) / np.ptp(np.quantile(a, [0.01, 0.99])), 0, 1)
    strip = np.concatenate([np.stack([spread(billows)[k], spread(fine)[k]], -1) for k in range(SLICES)], 1)
    return np.concatenate([strip, np.zeros(strip.shape[:2] + (1,))], -1)


def water():
    """One moment of a wind sea on a 24 m tile, from a directional wave spectrum."""
    rng = np.random.default_rng(5)
    n, length = 512, 24.0
    k = 2 * np.pi * np.fft.fftfreq(n, length / n)
    kn, ke = np.meshgrid(k, k, indexing="ij")
    mag = np.hypot(kn, ke)
    mag[0, 0] = 1
    peak = 2 * np.pi / 9.0
    direction = np.clip(ke / mag, 0, 1) ** 2 + 0.12
    spectrum = np.exp(-1.25 * (peak / mag) ** 2) / mag**3.6 * direction * np.exp(-((mag * 0.035) ** 2))
    spectrum[0, 0] = 0
    phase = np.exp(2j * np.pi * rng.random((n, n)))
    waves = np.sqrt(spectrum) * phase
    height = np.real(np.fft.ifft2(waves))
    east, north = np.real(np.fft.ifft2(1j * ke * waves)), np.real(np.fft.ifft2(1j * kn * waves))
    scale = 0.17 / np.sqrt((east**2 + north**2).mean())
    height = height / np.abs(height).max()
    return np.stack([0.5 + scale * east, 0.5 + scale * north, 0.5 + 0.5 * height], -1)


def runway_numbers():
    """Condensed upright digits like those painted on runways, 9 m tall and 3 m wide each."""
    w, h, over = 128, 128, 4
    font = ImageFont.truetype(str(ART / "Fonts/BarlowCondensed-SemiBold.ttf"), 150 * over)
    cells = []
    for text in ("09", "27"):
        im = Image.new("L", (w * over, h * over), 0)
        ImageDraw.Draw(im).text((w * over / 2, h * over / 2), text, 255, font=font, anchor="mm", stroke_width=over)
        box = im.getbbox()
        glyph = im.crop(box).resize((int(w * over * 0.88), int(h * over * 0.88)), Image.LANCZOS)
        im = Image.new("L", (w * over, h * over), 0)
        im.paste(glyph, ((w * over - glyph.width) // 2, (h * over - glyph.height) // 2))
        solid = np.asarray(im) > 127
        distance = ndimage.distance_transform_edt(solid) - ndimage.distance_transform_edt(~solid)
        distance = distance.reshape(h, over, w, over).mean((1, 3)) / over
        cells.append(np.clip(0.5 + distance / 16, 0, 1))
    return np.repeat(np.concatenate(cells, 1)[..., None], 3, -1)


def save(name, a, north_up=True):
    """Images have their first row at the top; maps have north at the top."""
    a = a[::-1] if north_up else a
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(OUT / name, optimize=True)


if __name__ == "__main__":
    start = time.time()
    OUT.mkdir(parents=True, exist_ok=True)
    for name, make, north_up in (("Noise.png", noise_map, True), ("CloudNoise.png", cloud_noise, True),
                                 ("WaterNormal.png", water, True), ("RunwayNumbers.png", runway_numbers, False)):
        if len(sys.argv) < 2 or name in sys.argv[1:]:
            save(name, make(), north_up)
            print(f"{time.time() - start:5.1f}s {name}", flush=True)
