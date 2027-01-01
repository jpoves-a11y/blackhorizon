"""The human being that everybody in the story is made from: shape, face, skeleton and poses, as plain arrays.

The neutral mesh and its shapes ("targets") are the MakeHuman core assets, released as CC0. They are not in this project:
get the MPFB extension from https://extensions.blender.org/add-ons/mpfb/ (2.0.18), unpack it anywhere, and set MPFB_DATA to
its folder `data`. Only shapes and joint positions are read, none of its code.

Metres, x to the person's left, y backwards, z up; the person looks towards -y, as Blender's front view has it.
"""

import gzip
import json
import os
from functools import lru_cache
from pathlib import Path

import numpy as np

DATA = Path(os.environ.get("MPFB_DATA", "mpfb/data"))
SCALE = 0.1
UNITS = "expression/units/caucasian/"


def _to_blender(p):
    return np.stack((p[..., 0], -p[..., 2], p[..., 1]), axis=-1) * SCALE


@lru_cache(maxsize=None)
def _target(name):
    rows = [l.split() for l in gzip.open(DATA / "targets" / f"{name}.target.gz", "rt") if l.strip() and l[0] != "#"]
    return np.array([int(r[0]) for r in rows], int), _to_blender(np.array([[float(v) for v in r[1:4]] for r in rows]).reshape(-1, 3))


@lru_cache(maxsize=None)
def _mesh():
    points, faces, names, uvs, face_uvs, group = [], [], [], [], [], ""
    for line in open(DATA / "3dobjs/base.obj"):
        w = line.split()
        if not w:
            continue
        if w[0] == "v":
            points.append([float(v) for v in w[1:4]])
        elif w[0] == "vt":
            uvs.append([float(v) for v in w[1:3]])
        elif w[0] == "g":
            group = w[1]
        elif w[0] == "f":
            corner = [c.split("/") for c in w[1:]]
            corner = corner if len(corner) == 4 else corner + corner[-1:]
            faces.append([int(c[0]) - 1 for c in corner])
            face_uvs.append([int(c[1]) - 1 for c in corner])
            names.append(group)
    return _to_blender(np.array(points)), np.array(faces), np.array(names), np.array(uvs), np.array(face_uvs)


@lru_cache(maxsize=None)
def _skeleton():
    bones = json.loads((DATA / "rigs/standard/rig.default.json").read_text())
    groups = json.loads((DATA / "mesh_metadata/basemesh_vertex_groups.json").read_text())
    weights = json.loads((DATA / "rigs/standard/weights.default.json").read_text())["weights"]
    names = []

    def put(name):
        if name in names:
            return
        if bones[name]["parent"]:
            put(bones[name]["parent"])
        names.append(name)

    for name in bones:
        put(name)
    parent = np.array([names.index(bones[n]["parent"]) if bones[n]["parent"] else -1 for n in names])

    def where(end):
        if end["strategy"] == "CUBE":
            return np.concatenate([np.arange(a, b + 1) for a, b in groups[end["cube_name"]]])
        if end["strategy"] == "MEAN":
            return np.array(end["vertex_indices"])
        return np.array([end["vertex_index"]])

    ends = [(where(bones[n]["head"]), where(bones[n]["tail"])) for n in names]
    count = len(_mesh()[0])
    full = np.zeros((count, len(names)), np.float32)
    for name, pairs in weights.items():
        if name in names and pairs:
            i, w = np.array([p[0] for p in pairs], int), np.array([p[1] for p in pairs])
            full[i, names.index(name)] = w
    full /= np.maximum(full.sum(axis=1, keepdims=True), 1e-9)
    best = np.argsort(-full, axis=1)[:, :5]
    top = np.take_along_axis(full, best, axis=1)
    top /= np.maximum(top.sum(axis=1, keepdims=True), 1e-9)
    return names, parent, ends, best, top


def group(name):
    """Numbers of the points of one part, such as 'helper-l-eye' or 'body'."""
    groups = json.loads((DATA / "mesh_metadata/basemesh_vertex_groups.json").read_text())
    return np.concatenate([np.arange(a, b + 1) for a, b in groups[name]])


def macro(gender, age, muscle, weight, race, height=0.5, ideal=0.5):
    """The big shape of a body: gender 0 woman .. 1 man, age in years, the rest 0..1, race as three shares."""
    a = np.clip((age - 25) / 65, 0, 1) if age >= 25 else 0.0
    if age >= 25:
        ages = {"young": 1 - a, "old": a}
    else:
        c = np.clip((25 - age) / 15, 0, 1)
        ages = {"young": 1 - c, "child": c}
    kinds = {"female": 1 - gender, "male": gender}
    muscles = {"maxmuscle": max(0, muscle * 2 - 1), "minmuscle": max(0, 1 - muscle * 2)}
    muscles["averagemuscle"] = 1 - sum(muscles.values())
    weights = {"maxweight": max(0, weight * 2 - 1), "minweight": max(0, 1 - weight * 2)}
    weights["averageweight"] = 1 - sum(weights.values())
    total = sum(race.values())
    parts = {}
    for g, gw in kinds.items():
        for y, yw in ages.items():
            for r, rw in race.items():
                parts[f"macrodetails/{r}-{g}-{y}"] = gw * yw * rw / total
            for m, mw in muscles.items():
                for w, ww in weights.items():
                    k = gw * yw * mw * ww
                    parts[f"macrodetails/universal-{g}-{y}-{m}-{w}"] = k
                    side = "maxheight" if height > 0.5 else "minheight"
                    parts[f"macrodetails/height/{g}-{y}-{m}-{w}-{side}"] = k * abs(height * 2 - 1)
                    # Nobody here is drawn without clothes; under them the chest is kept as plain as the shapes allow.
                    if g == "female":
                        parts[f"breast/{g}-{y}-{m}-{w}-mincup-averagefirmness"] = k
                    shape = "idealproportions" if ideal > 0.5 else "uncommonproportions"
                    parts[f"macrodetails/proportions/{g}-{y}-{m}-{w}-{shape}"] = k * abs(ideal * 2 - 1)
    return {k: v for k, v in parts.items() if v > 1e-4 and (DATA / "targets" / f"{k}.target.gz").exists()}


FACE = {  # What a face can do, as parts of the units there are. Sides are written out where they can differ.
    "blink": {"eye-left-closure": 1, "eye-right-closure": 1},
    "squint": {"eye-left-slit": 1, "eye-right-slit": 1},
    "wide": {"eye-left-opened-up": 1, "eye-right-opened-up": 1},
    "frown": {"eyebrows-left-down": 1, "eyebrows-right-down": 1},
    "worry": {"eyebrows-left-inner-up": 1, "eyebrows-right-inner-up": 1},
    "raise": {"eyebrows-left-up": 1, "eyebrows-right-up": 1, "eyebrows-left-extern-up": .6, "eyebrows-right-extern-up": .6},
    "raise.L": {"eyebrows-left-up": 1, "eyebrows-left-extern-up": 1},
    "raise.R": {"eyebrows-right-up": 1, "eyebrows-right-extern-up": 1},
    "smile": {"mouth-corner-puller": 1},
    "sad": {"mouth-depression": 1},
    "sneer": {"nose-left-elevation": 1, "nose-right-elevation": 1, "mouth-upward-retraction": .5},
    "press": {"mouth-compression": 1},
    "open": {"mouth-open": 1},
    "stretch": {"mouth-retraction": 1},
    "pucker": {"mouth-pursing": 1},
    "funnel": {"mouth-protusion": 1},
    "part": {"mouth-parling": 1},
    "show": {"mouth-part-later": 1},
    "lift": {"mouth-elevation": 1},
    "turnout": {"mouth-eversion": 1},
    "flare": {"nose-left-dilatation": 1, "nose-right-dilatation": 1},
    "neck": {"neck-platysma": 1},
}

LIPS = {  # The shapes of a mouth that speaks, by the letters that Narration.cs gives them.
    "x": {},
    "m": {"press": .55},
    "a": {"open": .62, "show": .25},
    "e": {"open": .34, "stretch": .35, "show": .25},
    "i": {"open": .13, "stretch": .6, "part": .8, "show": .35},
    "o": {"open": .42, "funnel": .5, "pucker": .3},
    "u": {"open": .16, "pucker": .7, "funnel": .5},
    "f": {"open": .1, "lift": .3, "part": .5, "show": .2},
}


def rotation(x=0.0, y=0.0, z=0.0):
    """Degrees about the axes of the world: x nods, y tilts the head to a shoulder, z turns it."""
    a, b, c = np.radians((x, y, z))
    rx = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    ry = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    rz = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return rz @ ry @ rx


def unit(v):
    return v / np.linalg.norm(v)


def about(axis, angle):
    """A turn of so many degrees about any axis."""
    x, y, z = unit(np.asarray(axis, float))
    k, a = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]), np.radians(angle)
    return np.eye(3) + np.sin(a) * k + (1 - np.cos(a)) * k @ k


def between(a, b):
    """The shortest turn that brings direction a onto direction b."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    v, c = np.cross(a, b), float(a @ b)
    if c < -0.9999:
        side = np.cross(a, [1, 0, 0]) if abs(a[0]) < 0.9 else np.cross(a, [0, 1, 0])
        side /= np.linalg.norm(side)
        return 2 * np.outer(side, side) - np.eye(3)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k / (1 + c)


class Body:
    """One person at rest: `rest` are the points without any expression, `joint` the places of the bones."""

    def __init__(self, shape):
        base, self.faces, self.parts, self.uvs, self.face_uvs = _mesh()
        rest = base.copy()
        for name, w in shape.items():
            for n in ([name.replace("*", s) for s in "lr"] if "*" in name else [name]):
                i, d = _target(n)
                rest[i] += w * d
        self.names, self.parent, self.ends, self.bone, self.share = _skeleton()
        self.rest = rest
        self.settle()

    def settle(self):
        """After the points at rest were changed: feet on the floor, bones in their places."""
        body = group("body")
        self.rest = self.rest - [0, 0, self.rest[body, 2].min()]
        self.head = np.array([self.rest[h].mean(axis=0) for h, _ in self.ends])
        self.tail = np.array([self.rest[t].mean(axis=0) for _, t in self.ends])
        self.index = {n: i for i, n in enumerate(self.names)}
        self.eye = {s: self.rest[group(f"helper-{s}-eye")].mean(axis=0) for s in "lr"}

    def face(self, **parts):
        """The points with an expression; the parts are names of FACE, 0..1, and `lips` one letter of LIPS with `how` strong."""
        points = self.rest.copy()
        lips, how = parts.pop("lips", "x"), parts.pop("how", 1.0)
        for name, w in LIPS[lips].items():
            parts[name] = parts.get(name, 0) * (1 - 0.5 * how) + w * how
        for name, w in parts.items():
            for unit, share in FACE[name].items():
                i, d = _target(UNITS + unit)
                points[i] += w * share * d
        return points

    def matrices(self, turns=None, root=None, reach=None, hold=None):
        """
        One 3x4 matrix for each bone. `turns` are rotations about the world's axes, by the name of the bone, which its
        children follow; `root` is (matrix 3x3, offset) for the whole person; `reach` puts a wrist in a place:
        {'L': (point, elbow direction)}, and `hold` turns the hand there: {'L': matrix 3x3}, counted from the hand at rest.
        """
        turns, n = turns or {}, len(self.names)
        turn, place = np.zeros((n, 3, 3)), np.zeros((n, 3))
        whole, offset = root if root is not None else (np.eye(3), np.zeros(3))
        for i, name in enumerate(self.names):
            p = self.parent[i]
            local = turns.get(name)
            if p < 0:
                turn[i] = whole @ (local if local is not None else np.eye(3))
                place[i] = whole @ self.head[i] + offset
            else:
                turn[i] = turn[p] if local is None else turn[p] @ local
                place[i] = place[p] + turn[p] @ (self.head[i] - self.head[p])
        for side, (goal, elbow) in (reach or {}).items():
            self._reach(side, np.asarray(goal, float), np.asarray(elbow, float), turn, place, turns, (hold or {}).get(side))
        return turn, place

    def _reach(self, side, goal, elbow, turn, place, turns, hold=None):
        a, b, c = (self.index[f"{n}.{side}"] for n in ("upperarm01", "lowerarm01", "wrist"))
        upper, lower = np.linalg.norm(self.head[b] - self.head[a]), np.linalg.norm(self.head[c] - self.head[b])
        way = goal - place[a]
        far = np.clip(np.linalg.norm(way), 0.1, (upper + lower) * 0.998)
        way /= np.linalg.norm(way)
        along = (upper**2 - lower**2 + far**2) / (2 * far)
        out = elbow - way * (elbow @ way)
        bend = place[a] + way * along + out / np.linalg.norm(out) * np.sqrt(max(upper**2 - along**2, 0))
        first = between(turn[a] @ (self.head[b] - self.head[a]), bend - place[a]) @ turn[a]
        second = between(first @ (self.head[c] - self.head[b]), place[a] + way * far - bend) @ first
        half = second
        if hold is not None:            # the lower half of the forearm turns half as far as the hand, as in life
            d = unit(second @ (self.head[c] - self.head[b]))
            v = unit(np.cross(d, (0.3, 0.5, 0.8)))
            w = hold @ second.T @ v
            w = unit(w - d * (w @ d))
            half = about(d, np.degrees(np.arctan2(np.cross(v, w) @ d, v @ w)) * .5) @ second
        for i, name in enumerate(self.names):
            chain, p = [], i
            while p >= 0 and p != a:
                chain.append(p)
                p = self.parent[p]
            if p != a:
                continue
            if i == a:
                turn[i] = first
                continue
            p = self.parent[i]
            place[i] = place[p] + turn[p] @ (self.head[i] - self.head[p])
            local = turns.get(name)
            if i == b:
                turn[i] = second
            elif name == f"lowerarm02.{side}":
                turn[i] = half
            elif i == c and hold is not None:
                turn[i] = hold
            else:
                turn[i] = turn[p] if local is None else turn[p] @ local

    def skin(self, points, turn, place, bone=None, share=None):
        """Moves points that belong to bones; without `bone` they are the points of the body itself."""
        bone, share = (self.bone, self.share) if bone is None else (bone, share)
        out = np.zeros_like(points)
        for k in range(bone.shape[1]):
            b = bone[:, k]
            out += share[:, k:k + 1] * (np.einsum("nij,nj->ni", turn[b], points - self.head[b]) + place[b])
        return out

    def look(self, points, turn, place, gaze):
        """Turns the eyeballs: gaze is degrees to the person's left and up. Points after `skin`."""
        h = self.index["head"]
        r = turn[h] @ rotation(x=-gaze[1], z=gaze[0]) @ turn[h].T
        for s in "lr":
            i = group(f"helper-{s}-eye")
            c = points[i].mean(axis=0)
            points[i] = (points[i] - c) @ r.T + c
        return points
