"""Packs the glTF models written by tools/art into one small binary for the browser preview.

    python3 preview/pack_models.py <folder with Kestrel.glb, KestrelParked.glb, AirbaseKit.glb, Trees.glb, CombatKit.glb>

Writes preview/assets/models.bin and models.json, which are committed: rebuilding the preview needs no Blender. Also writes the size and
place of every model to Assets/BlackHorizon/Game/Editor/ModelBounds.json, against which Unity checks what it imported.
Coordinates change from glTF (right-handed, nose towards +z, v down) to Unity's (left-handed, v up), and triangles from
counter-clockwise to clockwise.
"""

import json
import struct
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent / "Assets/BlackHorizon"
RIG = ROOT / "Data/Aircraft/kestrel_rig.json"
# The same models as FBX files, for Unity.
FILES = {
    "Kestrel": "Art/Aircraft/Kestrel/Kestrel.fbx", "KestrelParked": "Art/Aircraft/Kestrel/KestrelParked.fbx",
    "AirbaseKit": "Art/Environment/Buildings/AirbaseKit.fbx", "Trees": "Art/Environment/Vegetation/Trees.fbx",
    "CombatKit": "Art/Combat/CombatKit.fbx",
}
TYPES = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
SIZE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    def __init__(self, path):
        data = path.read_bytes()
        length = struct.unpack("<I", data[12:16])[0]
        self.json = json.loads(data[20:20 + length])
        self.binary = data[20 + length + 8:]

    def read(self, index):
        a = self.json["accessors"][index]
        view = self.json["bufferViews"][a["bufferView"]]
        kind, width = TYPES[a["componentType"]], SIZE[a["type"]]
        assert "byteStride" not in view, "interleaved accessors are not expected from Blender"
        start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(self.binary, kind, a["count"] * width, start).reshape(a["count"], width)


def signed(v):
    return np.clip(np.round(v * 32767), -32767, 32767).astype(np.int16)


def main():
    source = Path(sys.argv[1])
    bones = [b["name"] for b in json.loads(RIG.read_text())["bones"]]
    blob, meshes, bounds = bytearray(), {}, []

    def put(array):
        while len(blob) % 4:
            blob.append(0)
        at = len(blob)
        blob.extend(array.tobytes())
        return at

    for name, file in FILES.items():
        glb = Glb(source / f"{name}.glb")
        joints = [glb.json["nodes"][n]["name"] for n in glb.json["skins"][0]["joints"]] if glb.json.get("skins") else []
        to_bone = np.array([bones.index(j) for j in joints], np.uint16) if joints else None
        for mesh in glb.json["meshes"]:
            corners = []
            for p in mesh["primitives"]:
                a = p["attributes"]
                position = glb.read(a["POSITION"]) * np.float32([-1, 1, 1])
                corners += [position.min(axis=0), position.max(axis=0)]
                normal = glb.read(a["NORMAL"]) * np.float32([-1, 1, 1])
                uv = glb.read(a["TEXCOORD_0"]).copy()
                uv[:, 1] = 1 - uv[:, 1]
                count = len(position)
                # Position, normal, share of the first bone, texture coordinate, then two bones or a colour.
                fields = [("p", "<f4", 3), ("n", "<i2", 3), ("w", "<u2"), ("t", "<f4", 2)]
                if to_bone is not None:
                    fields.append(("b", "u1", 4))
                if "COLOR_0" in a:
                    fields.append(("c", "<u2", 4))
                vertices = np.zeros(count, np.dtype(fields))
                vertices["p"], vertices["n"], vertices["w"], vertices["t"] = position, signed(normal), 65535, uv
                if to_bone is not None:
                    weights = glb.read(a["WEIGHTS_0"])
                    assert np.all(weights[:, 2:] == 0), f"{mesh['name']}: at most two bones per vertex"
                    share = weights[:, 0] / (weights[:, 0] + weights[:, 1])
                    pair = to_bone[glb.read(a["JOINTS_0"])[:, :2]]
                    pair[share > 0.9999, 1] = pair[share > 0.9999, 0]
                    vertices["w"], vertices["b"][:, :2] = np.round(share * 65535), pair
                if "COLOR_0" in a:
                    vertices["c"] = glb.read(a["COLOR_0"])
                indices = glb.read(p["indices"]).reshape(-1, 3)[:, ::-1].reshape(-1)
                assert count < 65536
                material = glb.json["materials"][p["material"]]["name"] if "material" in p else ""
                key = mesh["name"] if len(mesh["primitives"]) == 1 else f"{mesh['name']}.{material}"
                meshes[key] = {
                    "vertices": count, "stride": vertices.dtype.itemsize, "vertexAt": put(vertices),
                    "indices": len(indices), "indexAt": put(indices.astype(np.uint16)),
                    "low": [round(float(v), 3) for v in position.min(axis=0)], "high": [round(float(v), 3) for v in position.max(axis=0)],
                }
            low, high = (dict(zip("xyz", (round(float(v), 3) for v in f(corners, axis=0)))) for f in (np.min, np.max))
            bounds.append({"file": file, "name": mesh["name"], "low": low, "high": high})
    out = HERE / "assets"
    out.mkdir(exist_ok=True)
    (out / "models.bin").write_bytes(blob)
    (out / "models.json").write_text(json.dumps(meshes, indent=1) + "\n")
    lines = ",\n".join("  " + json.dumps(b) for b in bounds)
    (ROOT / "Game/Editor/ModelBounds.json").write_text(f'{{"models": [\n{lines}\n]}}\n')
    print(f"{len(meshes)} meshes, {len(blob) / 1e6:.2f} MB")


if __name__ == "__main__":
    main()
