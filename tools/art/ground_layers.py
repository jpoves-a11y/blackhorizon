"""Eight ground surfaces from CC0 scans by Poly Haven (polyhaven.com), side by side for a texture array.

Ground_Color.jpg   base colour; its brightness doubles as height when surfaces are blended
Ground_Detail.jpg  red/green = normal slope (+Y up), blue = roughness
Every surface is shifted to a target tone so that the region has one palette.
"""
import argparse
import io
import json
import tempfile
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[2] / "Assets/BlackHorizon/Art/Environment/Ground"
SIZE = 1024
# name: (Poly Haven asset, width of the scan in metres, target mean colour, share of the original colour variation)
LAYERS = {
    "meadow": ("aerial_grass_rock", 15, "#626b40", .8),
    "farmland": ("dirt_aerial_03", 25, "#8a8060", .8),
    "forest": ("forrest_ground_01", 2, "#41432e", .8),
    "rock": ("marble_cliff_05", 20, "#7d7a74", 1.0),
    "beach": ("coast_sand_01", 15, "#a89a7e", .9),
    "upland": ("aerial_rocks_04", 80, "#6c6647", .9),
    "asphalt": ("aerial_asphalt_01", 30, "#4b4c4e", .9),
    "concrete": ("concrete_floor_worn_001", 3, "#8f8e89", 1.0),
}


def fetch(url):
    path = Path(tempfile.gettempdir()) / ("ph-" + url.split("/")[-1])
    if not path.exists():
        request = urllib.request.Request(url, headers={"User-Agent": "ground-texture-fetch/1.0"})
        with urllib.request.urlopen(request, timeout=60) as r:
            path.write_bytes(r.read())
    return path.read_bytes()


def picture(asset, kind):
    files = json.loads(fetch(f"https://api.polyhaven.com/files/{asset}"))
    return Image.open(io.BytesIO(fetch(files[kind]["1k"]["jpg"]["url"]))).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)


def linear(c):
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def layer(item):
    name, (asset, _, target, variation) = item
    color = linear(np.asarray(picture(asset, "Diffuse"), np.float32) / 255)
    want = linear(np.array([int(target[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255)
    mean = color.reshape(-1, 3).mean(axis=0)
    light = color @ np.array([.2126, .7152, .0722], np.float32)
    light = (light / light.mean())[..., None]
    # Full contrast, but only part of the hue changes: scaling channels alone turns weak ones garish.
    hue = np.clip(color / mean / np.maximum(light, .05), .6, 1.6)
    color = want * (1 + (light - 1) * variation) * (1 + (hue - 1) * .45)
    normal = np.asarray(picture(asset, "nor_gl"), np.float32) / 255
    rough = np.asarray(picture(asset, "Rough"), np.float32) / 255
    detail = np.stack([normal[..., 0], normal[..., 1], rough[..., 0]], axis=-1)
    return srgb(color), detail


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", type=Path, default=OUT)
    a = p.parse_args()
    a.out.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(8) as pool:
        parts = list(pool.map(layer, LAYERS.items()))
    for name, sheet, q in (("Ground_Color", np.concatenate([c for c, _ in parts], axis=1), 90), ("Ground_Detail", np.concatenate([d for _, d in parts], axis=1), 91)):
        Image.fromarray((np.clip(sheet, 0, 1) * 255 + .5).astype(np.uint8)).save(a.out / f"{name}.jpg", quality=q, subsampling=0)
        print(name, (a.out / f"{name}.jpg").stat().st_size // 1024, "KiB")


if __name__ == "__main__":
    main()
