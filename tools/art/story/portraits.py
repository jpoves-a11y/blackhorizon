"""Draws the faces that speak in the story: one sheet for each person, with everything the face can do.

    MPFB_DATA=... python3 tools/art/story/portraits.py <folder> [who ...]       draws them, about three minutes each
    python3 tools/art/story/portraits.py <folder> pack [who ...]                puts what has been drawn into the project

A sheet holds five moods. Each of them is a whole picture of the person with the mouth closed, seven mouths, and three pairs
of eyes; the small ones are laid over the big one, at the place that Faces.json gives. So a face can speak, blink and change
its mood with one picture in memory. Small.png has everybody once more in small, for lists.
"""

import json
import os
import sys
import time
from pathlib import Path

import numpy as np

HOME = Path(__file__).resolve().parents[3] / "Assets/BlackHorizon/Art/Story/Faces"
SMALL = (160, 200, 7)                   # width and height of a small picture, and how many stand in a row
if "pack" not in sys.argv[2:3]:         # packing needs neither Blender nor the base mesh
    import cast
    import ink
    from body import rotation
    from people import rgb

WIDE, HIGH = 576, 720
MOUTHS = "maeiouf"
MOODS = {
    "calm": {},
    "warm": dict(smile=.55, squint=.35, **{"raise": .15}),
    "hard": dict(frown=.95, squint=.45, press=.12, flare=.4),
    "sad": dict(worry=1.0, sad=.45, squint=.15),
    "wide": dict(wide=.9, **{"raise": .9}, open=.05),
}
# The mood that a person has when nothing else is said about it.
REST = {"mercer": dict(smile=.18), "reave": dict(smile=.30, **{"raise": .1}), "voss": dict(frown=.15), "sokolov": dict(frown=.10), "vesna": {"raise.L": .25, "frown": .15}, "kessler": {"raise.R": .35, "smile": .10},
        "ruth": {"raise.L": .3, "squint": .15}, "slate": dict(squint=.2), "cross": {"raise.R": .15}, "brandt": dict(smile=.15), "boy": dict(wide=.3)}
GAP = 10                                # what lies around a mouth on the sheet belongs to it as well: otherwise its neighbours bleed into it when the sheet is squeezed
RIM, FADE = 4, 12                       # so much around a mouth is the big picture itself, and on this way one becomes the other: nobody sees where it has been laid on
LOOKS = [(1.0, (-9, 0)), (0.45, (-9, -2)), (None, (17, -3))]            # shut, half shut, looking away
masked = lambda who: who.startswith("you_") or who == "reed_mask"


class Studio:
    def __init__(self, who, samples=4, scale=2, size=(WIDE, HIGH)):
        self.who, self.scale, self.size = who, scale, size
        ink.scene(size[0] * scale, size[1] * scale, samples)
        self.person = p = cast.make(who)
        self.pose = dict(turns={"clavicle.L": rotation(y=5), "clavicle.R": rotation(y=-5), "upperarm01.L": rotation(y=33, x=6), "upperarm01.R": rotation(y=-33, x=6),
                                "neck02": rotation(z=-4), "head": rotation(z=-7, x=p.look.get("chin", 0))}, root=(rotation(z=22), np.zeros(3)))
        c = p.mid
        zoom = p.look.get("zoom", 1.0) * 1.26
        ink.camera((.02, -2.2, c[2] + .01), (.02, 0, c[2] - .036), 176 * zoom)
        ink.light("key", (1.35, -1.35, c[2] + .95), (0, 0, c[2] - .05), 70)
        ink.light("rim", (-1.1, 1.05, c[2] + .45), (0, 0, c[2] - .1), 75)
        ink.light("fill", (-1.4, -1.8, c[2] + .1), (0, 0, c[2] - .1), 40, shadow=False)
        self.look = ink.Look(exposure=4.2, accent=tuple(rgb(cast.SIDE[p.look["side"]])))

    def face(self, mood, lips="x", eyes=None):
        f = dict(MOODS[mood])
        for k, v in REST.get(self.who.split("_")[0], {}).items():
            f[k] = f.get(k, 0) * .8 + v * (1.0 if mood in ("calm", "warm") else .35)
        if lips != "x":
            f.update(lips=lips, how=.95)
        if eyes is not None:
            f["blink"] = eyes
            f["wide"] = f.get("wide", 0) * (1 - eyes)
            f["squint"] = f.get("squint", 0) * (1 - eyes)
        return f

    def draw(self, mood="calm", lips="x", eyes=None, gaze=(-9, 0), border=None):
        """Colour with the cover as a fourth channel, 0..1. A border is (left, top, right, bottom) in points of the picture."""
        self.person.pose(face=self.face(mood, lips, eyes), gaze=gaze, **self.pose)
        w, h = self.size
        if border is None:
            c, a = ink.page(ink.shoot(), self.look, self.scale)
            return np.dstack((c, a))
        m = 6                                           # a margin, because ink lines end at the edge of what is measured
        l, t, r, b = max(border[0] - m, 0), max(border[1] - m, 0), min(border[2] + m, w), min(border[3] + m, h)
        c, a = ink.page(ink.shoot((l / w, t / h, r / w, b / h)), self.look, self.scale, at=(l * self.scale, t * self.scale))
        cut = np.dstack((c, a))
        return cut[border[1] - t:border[1] - t + border[3] - border[1], border[0] - l:border[0] - l + border[2] - border[0]]

    def spot(self, points):
        """Where points of the world are in the picture."""
        import bpy
        from bpy_extras.object_utils import world_to_camera_view
        from mathutils import Vector
        s = bpy.context.scene
        q = np.array([world_to_camera_view(s, s.camera, Vector(p))[:2] for p in points])
        return np.stack((q[:, 0] * self.size[0], (1 - q[:, 1]) * self.size[1]), axis=1)

    def windows(self):
        """The places of the mouth and of the eyes, large enough for everything they do."""
        p, b = self.person, self.person.body
        self.person.pose(**self.pose)
        r = b.rest
        lips = [(0, 1.595), (0, 1.520), (.046, 1.575), (-.046, 1.575), (.040, 1.545), (-.040, 1.545)]
        eyes = [(.060, 1.672), (-.060, 1.672), (.062, 1.622), (-.062, 1.622), (0, 1.672)]
        out = []
        for places in (lips, eyes):
            at = p.n.at(r, p.n.front(places))
            q = self.spot([p.of("head", v) for v in at])
            lo, hi = np.floor(q.min(axis=0) - 6).astype(int), np.ceil(q.max(axis=0) + 6).astype(int)
            out.append((max(int(lo[0]), 0), max(int(lo[1]), 0), min(int(hi[0]), self.size[0]), min(int(hi[1]), self.size[1])))
        return out


def trial(who, folder):
    """A small sheet to judge the faces by: moods down, mouths across."""
    s = Studio(who, 2, 2, (224, 280))
    s.person.pose(**s.pose)
    rows = []
    for mood in MOODS:
        rows.append(np.concatenate([s.draw(mood, l) for l in "x" + MOUTHS] + [s.draw(mood, "x", 1.0)], axis=1))
    sheet = np.concatenate(rows)
    a = sheet[..., 3:]
    ink.save(folder / f"trial_{who}.png", sheet[..., :3] * a + np.array((.13, .15, .19)) * (1 - a))


def sheet(who, folder):
    """Everything on one picture, and where it is."""
    start, s = time.time(), Studio(who)
    if masked(who):
        ink.save(folder / f"{who}.png", *[(a := s.draw())[..., :3], a[..., 3]])
        return dict(id=who, wide=WIDE, high=HIGH, moods=1, mouth=[], eyes=[], mouths=[], looks=[])
    mouth, eyes = ((l - GAP, t - GAP, r + GAP, b + GAP) for l, t, r, b in s.windows())
    size = lambda w: (w[2] - w[0], w[3] - w[1])
    inside = lambda w: [w[0] + GAP, w[1] + GAP, w[2] - w[0] - 2 * GAP, w[3] - w[1] - 2 * GAP]
    many = WIDE // size(mouth)[0]
    rows = -(-len(MOUTHS) // many)
    wide = WIDE // size(eyes)[0]
    lines = -(-len(LOOKS) // wide)
    out = np.zeros((HIGH + rows * size(mouth)[1] + lines * size(eyes)[1], WIDE * len(MOODS), 4), np.float32)
    mouths, looks = [], []
    for m, mood in enumerate(MOODS):
        out[:HIGH, m * WIDE:(m + 1) * WIDE] = s.draw(mood)
        for k, letter in enumerate(MOUTHS):
            x, y = m * WIDE + k % many * size(mouth)[0], HIGH + k // many * size(mouth)[1]
            out[y:y + size(mouth)[1], x:x + size(mouth)[0]] = s.draw(mood, letter, border=mouth)
            mouths += [x + GAP, y + GAP]
        for k, (shut, gaze) in enumerate(LOOKS):
            x, y = m * WIDE + k % wide * size(eyes)[0], HIGH + rows * size(mouth)[1] + k // wide * size(eyes)[1]
            out[y:y + size(eyes)[1], x:x + size(eyes)[0]] = s.draw(mood, "x", shut, gaze, border=eyes)
            looks += [x + GAP, y + GAP]
    ink.save(folder / f"{who}.png", out[..., :3], out[..., 3])
    print(f"{who}: {out.shape[1]} x {out.shape[0]} in {time.time() - start:.0f} s", flush=True)
    return dict(id=who, wide=WIDE, high=HIGH, moods=len(MOODS), mouth=inside(mouth), eyes=inside(eyes), mouths=mouths, looks=looks)


def few_colours(rgba, count=256, rounds=14, seed=5):
    """A picture with a palette that fits it, by k-means: a fifth of the size, and one has to look for the difference."""
    from PIL import Image
    from scipy.spatial import cKDTree
    a = rgba[..., 3:].astype(np.float32) / 255
    flat = np.concatenate((rgba[..., :3] * a, a * 255 * 1.2), axis=2).reshape(-1, 4)
    seen, times = np.unique(np.round(flat / 4).astype(np.int32), axis=0, return_counts=True)
    seen, weight = seen * 4.0, times ** .55                       # rare colours are the small bright ones that one looks at
    r = np.random.default_rng(seed)
    centre = seen[r.choice(len(seen), count, replace=False, p=weight / weight.sum())]
    for _ in range(rounds):
        near = cKDTree(centre).query(seen)[1]
        total = np.bincount(near, weight, count)
        for k in range(4):
            centre[:, k] = np.where(total > 0, np.bincount(near, weight * seen[:, k], count) / np.maximum(total, 1e-9), centre[:, k])
        lost = np.flatnonzero(total == 0)
        if len(lost):
            far = ((seen - centre[near]) ** 2).sum(1) * weight
            centre[lost] = seen[np.argsort(far)[-len(lost):]]
    centre[np.argmin(centre[:, 3])] = 0                          # nothing at all is one of the colours
    index = cKDTree(centre).query(flat, workers=2)[1].astype(np.uint8).reshape(rgba.shape[:2])
    cover = np.clip(centre[:, 3] / 1.2, 0, 255)
    colour = np.clip(centre[:, :3] / np.maximum(cover[:, None] / 255, 1e-3), 0, 255)
    image = Image.fromarray(index, "P")
    image.putpalette(np.round(colour).astype(np.uint8).tobytes())
    image.info["transparency"] = np.round(cover).astype(np.uint8).tobytes()
    return image


def soften(sheet, entry):
    """Lets every mouth and every look become the big picture towards its edge. Returns where they are now: a little larger than before."""
    grow = GAP - RIM
    new = {k: entry[k] for k in ("id", "moods", "mouth", "eyes", "mouths", "looks")}
    for place, spots, count in (("mouth", "mouths", len(MOUTHS)), ("eyes", "looks", len(LOOKS))):
        if not entry[place]:
            continue
        x, y, w, h = entry[place]
        across, down = (np.minimum(np.arange(n), np.arange(n)[::-1]) for n in (w + 2 * GAP, h + 2 * GAP))
        t = np.clip((np.minimum(across[None], down[:, None]) - RIM + .5) / FADE, 0, 1)[..., None]
        share = t * t * (3 - 2 * t)
        for k in range(entry["moods"] * count):
            left, top = entry[spots][2 * k] - GAP, entry[spots][2 * k + 1] - GAP
            part = sheet[top:top + h + 2 * GAP, left:left + w + 2 * GAP]
            under = sheet[y - GAP:y + h + GAP, k // count * WIDE + x - GAP:k // count * WIDE + x + w + GAP]
            part[:] = under + (part - under) * share
        new[place] = [x - grow, y - grow, w + 2 * grow, h + 2 * grow]
        new[spots] = [v - grow for v in entry[spots]]
    return new


def pack(folder, names):
    from concurrent.futures import ProcessPoolExecutor
    from PIL import Image
    HOME.mkdir(parents=True, exist_ok=True)
    index = HOME / "Faces.json"
    known = {f["id"]: f for f in json.loads(index.read_text())["faces"]} if index.exists() else {}
    names = names or sorted(f.stem for f in folder.glob("*.json"))
    with ProcessPoolExecutor(2) as pool:
        for who, (entry, size) in zip(names, pool.map(pack_one, [(folder, n) for n in names])):
            known[who] = entry
            print(f"{who}: {size // 1000} KB", flush=True)
    faces = [known[k] for k in sorted(known)]
    small = Image.new("RGBA", (SMALL[0] * SMALL[2], SMALL[1] * -(-len(faces) // SMALL[2])))
    for i, f in enumerate(faces):
        with Image.open(HOME / f"{f['id']}.png") as sheet:
            head = sheet.convert("RGBA").crop((0, 0, WIDE, HIGH)).crop((52, 60, 52 + 472, 60 + 590)).resize(SMALL[:2], Image.LANCZOS)
        small.paste(head, (i % SMALL[2] * SMALL[0], i // SMALL[2] * SMALL[1]))
    small.save(HOME / "Small.png", optimize=True)
    rows = ",\n".join(json.dumps(f, separators=(",", ":")) for f in faces)
    index.write_text(f'{{"wide":{WIDE},"high":{HIGH},"small":{json.dumps(SMALL)},"faces":[\n{rows}\n]}}\n')
    print(f"{len(faces)} faces")


def pack_one(job):
    from PIL import Image
    folder, who = job
    sheet = np.asarray(Image.open(folder / f"{who}.png").convert("RGBA")).astype(np.float32)
    sheet[..., :3] *= sheet[..., 3:] / 255
    entry = soften(sheet, json.loads((folder / f"{who}.json").read_text()))
    sheet[..., :3] /= np.maximum(sheet[..., 3:], 1) / 255
    image = few_colours(np.round(np.clip(sheet, 0, 255)).astype(np.uint8))
    image.save(HOME / f"{who}.png", optimize=True, transparency=image.info["transparency"])
    return entry, (HOME / f"{who}.png").stat().st_size


if __name__ == "__main__":
    out, names = Path(sys.argv[1]), sys.argv[2:]
    if names and names[0] == "pack":
        pack(out, names[1:])
        sys.exit()
    if names and names[0] == "base":
        for n in names[1:]:
            a = Studio(n).draw()
            ink.save(out / f"{n}.png", a[..., :3] * a[..., 3:] + np.array((.13, .15, .19)) * (1 - a[..., 3:]))
        sys.exit()
    if not names or names[0] != "trial":
        for n in names or cast.LOOKS:
            (out / f"{n}.json").write_text(json.dumps(sheet(n, out)))
        sys.exit()
    if names and names[0] == "trial":
        for n in names[1:]:
            trial(n, out)
