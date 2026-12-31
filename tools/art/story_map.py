"""Draws the map of the story, Art/Story/Map.jpg: the region as the staff of an air base would print it.

    python3 tools/art/story_map.py [size]

It is made from the two pictures that WorldBake writes, so it always shows the ground that the game has. North is up, and the edges lie at
32,768 m from the middle of the runway, as in LandCover.MapSize. Needs numpy, scipy and pillow.
"""

import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ART = Path(__file__).resolve().parents[2] / "Assets/BlackHorizon/Art"
SEA, DEEP, LAND, HIGH = (np.array(c, float) for c in [(24, 42, 52), (15, 27, 35), (58, 70, 70), (104, 112, 102)])
RUNWAY = 2500
COAST, ROAD, PAPER = np.array((168, 205, 208), float), np.array((150, 150, 132), float), np.array((190, 200, 190), float)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def draw(size):
    Image.MAX_IMAGE_PIXELS = None
    region = ART / "Environment/Region"
    shape = np.asarray(Image.open(region / "CalderCoast_Shape.png").resize((size, size), Image.BOX), float) / 255
    cover = np.asarray(Image.open(region / "CalderCoast_Cover.png").convert("RGBA").resize((size, size), Image.BOX), float) / 255
    # How the ground rises to the east and to the north.
    east, north, sky = 1 - 2 * shape[..., 0], 1 - 2 * shape[..., 1], shape[..., 2]
    height, road = cover[..., 2] * 32 - 24, 1 - cover[..., 3]
    land = smooth(-0.6, 0.6, height)

    # Light from the upper left, as on every printed map, and steep ground is pale like rock.
    steep = np.clip(np.hypot(east, north), 0, 1)
    light = 0.5 + 0.54 * (east - north)
    colour = LAND + (HIGH - LAND) * smooth(0.1, 0.55, steep)[..., None]
    colour = colour * (0.55 + 0.62 * np.clip(light, 0, 1.2) * (0.45 + 0.55 * sky))[..., None]
    colour += (ROAD - colour) * (0.55 * smooth(0.15, 0.6, road) * land)[..., None]

    # The sea gets darker away from the coast, with two lines that follow it.
    away = ndimage.distance_transform_edt(land < 0.5) * (65536 / size)
    sea = SEA + (DEEP - SEA) * smooth(0, 5200, away)[..., None]
    for metres, strength in ((420, 0.20), (1100, 0.11)):
        sea += (COAST - sea) * (strength * np.exp(-((away - metres) / (0.75 * 65536 / size)) ** 2))[..., None]
    out = sea + (colour - sea) * land[..., None]
    edge = np.clip(ndimage.gaussian_gradient_magnitude(land, 0.8) * 2.6, 0, 1)
    out += (COAST - out) * (0.8 * edge)[..., None]

    # The runway, and a thin grid of ten kilometres.
    metres = (np.arange(size) + 0.5) / size * 65536 - 32768
    runway = (np.abs(metres)[None, :] < RUNWAY / 2) & (np.abs(metres)[:, None] < 0.8 * 65536 / size)
    out[runway] = COAST
    line = np.exp(-((np.abs((metres + 5000) % 10000 - 5000)) / (0.55 * 65536 / size)) ** 2) * 0.13
    grid = np.maximum(line[:, None], line[None, :])
    out += (PAPER - out) * grid[..., None]
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))


if __name__ == "__main__":
    folder = ART / "Story"
    folder.mkdir(exist_ok=True)
    draw(int(sys.argv[1]) if len(sys.argv) > 1 else 2048).save(folder / "Map.jpg", quality=88, optimize=True)
    print(f"Map.jpg {(folder / 'Map.jpg').stat().st_size / 1024:.0f} KB")
