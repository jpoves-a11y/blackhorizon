"""Builds the Kestrel: meshes, skeleton, textures and rig data for Unity (FBX) and the browser preview (GLB).

Run with a Python that has Blender's bpy module; see tools/art/README.md.
    python build_kestrel.py [--size 4096] [--only maps|mesh]
"""
import argparse
import hashlib
import json
import pickle
import tempfile
import time
from pathlib import Path

import numpy as np

import atlas
import bake_ao
import kestrel_airframe as air
import kestrel_cockpit as cockpit
import kestrel_gear as gear
import kestrel_rig as rig
from meshkit import Model

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/BlackHorizon/Art/Aircraft/Kestrel"
CLEAR = ("glass", "combiner")
# Height of the centre of gravity above the ground with the wheels on it, metres.
STANDS = 1.785
# Faces that are not in the texture and take a clean spot of one that is.
BROKEN = {"break": "dark", "spar": "metal"}
GEAR_BONES = ("NoseStrut", "NoseOleo", "NoseWheel", "MainStrut", "MainOleo", "MainWheel")


def exterior(lofts, level):
    d = air.Detail(level)
    m = Model()
    air.add_body(m, lofts, d)
    nose = air.add_intake(m, lofts, d)
    air.add_canopy(m, lofts, d)
    for side in (1, -1):
        air.add_wing(m, d, side)
    air.add_tail(m, lofts, d)
    air.add_nozzle(m, d)
    air.add_tail_ring(m, lofts, d)
    air.add_brakes(m, d)
    air.add_details(m, d)
    gear.add_gear(m, lofts, d, nose)
    air.add_breaks(m, lofts, d)
    return m


def split(a, test):
    """The faces whose material passes the test."""
    from meshkit import Arrays
    keep = np.array([test(m) for m in a.materials])
    return Arrays(a.points, a.uvs, a.faces[keep], a.normals[keep], [m for m, k in zip(a.materials, keep) if k],
                  [m for m, k in zip(a.islands, keep) if k], a.bones)


def solid(a):
    return split(a, lambda m: m not in CLEAR and m not in BROKEN and m not in ("burner", "flameholder"))


def leading_bone(a):
    first = np.array([max(w, key=lambda q: q[1])[0] for w in a.bones])
    return first[a.faces[:, 0]]


def cached(key, make):
    """Slow bakes are kept in the temporary folder until their input changes."""
    path = Path(tempfile.gettempdir()) / f"kestrel-{hashlib.sha256(key).hexdigest()[:20]}.npy"
    if not path.exists():
        np.save(path, make())
    return np.load(path)


def packed(a):
    """The atlas layout, kept in the temporary folder like the bakes."""
    key = a.uvs.tobytes() + a.faces.tobytes() + "".join(a.islands).encode() + Path(atlas.__file__).read_bytes()
    path = Path(tempfile.gettempdir()) / f"kestrel-{hashlib.sha256(key).hexdigest()[:20]}.pickle"
    if not path.exists():
        path.write_bytes(pickle.dumps(atlas.pack(a)))
    return pickle.loads(path.read_bytes())


def airframe_occlusion(lofts, a, corners, size):
    """Two bakes: the closed aircraft for the skin, gear and brakes out for everything behind doors."""
    bones = rig.bones(lofts)
    owner = leading_bone(a)
    gear_face = np.array([b.startswith(GEAR_BONES) for b in owner])
    hidden = np.isin(a.materials, ["well", "door", "brake"])
    open_pose = rig.apply_pose(a.points, a.bones, rig.pose_matrices(bones, dict(gearDoors=1, gearStruts=1, speedBrake=58)))
    key = a.points.tobytes() + a.faces.tobytes() + corners.tobytes() + str(size).encode()
    skin = cached(key + b"skin", lambda: bake_ao.bake(a.points, a.faces, corners, ~gear_face & ~hidden, size))
    deep = cached(key + b"open", lambda: bake_ao.bake(open_pose, a.faces, corners, np.ones(len(a.faces), bool), size, distance=.7))
    chosen = atlas.Raster(a, corners, size)
    face_kind = np.isin(chosen.material_names[chosen.material], ["well", "door", "brake", "gear", "tyre", "rim", "chrome", "lightLanding"])
    out = np.ones((size, size), np.float32)
    out[chosen.mask] = np.where(face_kind, deep[chosen.mask], skin[chosen.mask])
    near = atlas.nearest_filled(chosen.mask)
    return out[near[0], near[1]]


def enlarge(image, size):
    from scipy.ndimage import zoom
    return image if image.shape[0] == size else np.clip(zoom(image, size / image.shape[0], order=1), 0, 1)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--size", type=int, default=4096)
    p.add_argument("--only", choices=["maps", "mesh"])
    p.add_argument("--out", type=Path, default=OUT)
    p.add_argument("--part", choices=["airframe", "interior"])
    p.add_argument("--glb", type=Path, help="folder for the browser preview's copies of the models")
    args = p.parse_args()
    t = time.time()

    def say(text):
        print(f"{time.time() - t:6.1f}s {text}", flush=True)

    lofts = air.Lofts()
    say(f"gear stowed with {-gear.check_stowed() * 1000:.0f} mm to spare")
    air.check_breaks(lofts)
    outside = exterior(lofts, 0).arrays()
    skin = solid(outside)
    inside = solid(merge(cockpit.interior(lofts, air.Detail(0)), cockpit.figure(air.Detail(0))))
    skin_layout, inside_layout = packed(skin), packed(inside)
    say(f"packed: airframe {skin_layout.scale * args.size:.0f} px/m, cockpit {inside_layout.scale * args.size / 2:.0f} px/m")
    if args.only != "mesh":
        import paint_kestrel
        if args.part != "interior":
            corners = skin_layout.apply(skin.uvs, skin.islands, skin.faces)
            ao = airframe_occlusion(lofts, skin, corners, args.size // 2)
            say("airframe occlusion")
            coat, ao = paint_kestrel.airframe(lofts, skin, corners, skin_layout, args.size, enlarge(ao, args.size))
            coat.save(args.out, "Kestrel", ao, {"": args.size}, normal_strength=.9)
            say("airframe painted")
        if args.part != "airframe":
            half = args.size // 2
            corners = inside_layout.apply(inside.uvs, inside.islands, inside.faces)
            key = inside.points.tobytes() + inside.faces.tobytes() + corners.tobytes() + str(half).encode()
            ao = cached(key, lambda: bake_ao.bake(inside.points, inside.faces, corners, np.ones(len(inside.faces), bool), half, distance=.35,
                                                  occluders=(skin.points, skin.faces)))
            coat, ao = paint_kestrel.interior(inside, corners, inside_layout, half, ao)
            coat.save(args.out, "KestrelCockpit", ao, {"": half}, normal_strength=.35)
            say("cockpit painted")
    if args.only != "maps":
        bones = export_meshes(lofts, skin_layout, inside_layout, say)
        import bpy
        args.out.mkdir(parents=True, exist_ok=True)
        bpy.ops.export_scene.fbx(filepath=str(args.out / "Kestrel.fbx"), object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=True, add_leaf_bones=False,
                                 bake_anim=False, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="OFF",
                                 primary_bone_axis="Y", secondary_bone_axis="X", path_mode="STRIP")
        if args.glb:
            args.glb.mkdir(parents=True, exist_ok=True)
            bpy.ops.export_scene.gltf(filepath=str(args.glb / "Kestrel.glb"), export_format="GLB", export_apply=True, export_animations=False, export_materials="EXPORT",
                                      export_yup=True, export_skins=True, export_tangents=False)
        write_rig(ROOT / "Assets/BlackHorizon/Data/Aircraft/kestrel_rig.json", bones)
        export_parked(lofts, skin_layout, args.out, args.glb, say)
        say(f"written {args.out / 'Kestrel.fbx'}")


# Places that effects, lights and sounds attach to, in aircraft axes (h up).
POINTS = {
    "WingtipLeft": (-1.9, -4.60, .05), "WingtipRight": (-1.9, 4.60, .05), "NavLeft": (-.83, -4.54, .054), "NavRight": (-.83, 4.54, .054),
    "NavTail": (-5.58, 0, .93), "StrobeTop": (-.35, 0, 1.15), "StrobeBelly": (.60, 0, -1.03), "LandingLight": (3.62, 0, -.98),
    "NozzleExit": (-6.0, 0, .15), "Intake": (4.3, 0, -.72), "VapourLeft": (1.0, -1.35, .16), "VapourRight": (1.0, 1.35, .16),
    "TyreNose": (3.45, 0, -1.77), "TyreLeft": (-.55, -1.18, -1.80), "TyreRight": (-.55, 1.18, -1.80),
}


def xyz(v, digits=5):
    return {k: round(float(q), digits) + 0.0 for k, q in zip("xyz", v)}


def write_rig(path, bones):
    """The skeleton as data in simulation axes (x forward, y right, z down)."""
    data = {
        "bones": [{"name": b["name"], "parent": b["parent"], "pivot": xyz(b["pivot"]),
                   "part": b["part"], "motions": [{"kind": q["kind"], "channel": q["channel"], "axis": xyz(q["axis"], 6), "gain": round(float(q["gain"]), 5),
                                "offset": round(float(q["offset"]), 5)} for q in b["motions"]]} for b in bones],
        "screens": [{"name": n, "center": xyz(c * rig.FRD), "right": xyz(r * rig.FRD, 6), "up": xyz(u * rig.FRD, 6), "size": s}
                    for n, (c, r, u, s) in cockpit.screen_frames().items()],
        "points": [{"name": n, "position": xyz(np.array(v) * rig.FRD)} for n, v in POINTS.items()],
    }

    low, high, half = cockpit.GLASS
    corners = [(*low[[0]], -half, low[2]), (*low[[0]], half, low[2]), (*high[[0]], half, high[2]), (*high[[0]], -half, high[2])]
    data["glass"] = [xyz(np.array(v) * rig.FRD) for v in corners]

    def row(value):
        return json.dumps(value, separators=(", ", ": "))
    parts = [f'  "{key}": [\n    ' + ",\n    ".join(row(v) for v in items) + "\n  ]" for key, items in data.items()]
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("{\n" + ",\n".join(parts) + "\n}\n")


def swatches(a, corners):
    """A clean spot of every material in the atlas, for simplified parts that have no island of their own."""
    size = atlas.polygon_area(corners)
    out = {}
    for name in set(a.materials):
        rows = np.nonzero(np.array(a.materials) == name)[0]
        out[name] = corners[rows[np.argmax(size[rows])]].mean(axis=0)
    return out | {name: out[of] for name, of in BROKEN.items() if of in out}


def lower_corners(a, layout, spots):
    """Atlas coordinates of a simplified model: named islands keep their place, the rest takes a swatch."""
    named = np.array([n in layout.places and not n.startswith("#") for n in a.islands])
    out = np.zeros((len(a.faces), 4, 2))
    if named.any():
        out[named] = layout.apply(a.uvs, [n for n, k in zip(a.islands, named) if k], a.faces[named])
    for i in np.nonzero(~named)[0]:
        out[i] = spots.get(a.materials[i], next(iter(spots.values())))
    return out


def export_meshes(lofts, skin_layout, inside_layout, say):
    import bpy
    from mathutils import Vector

    from meshkit import polygons, to_blender

    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system, s.unit_settings.scale_length = "METRIC", 1.0
    bones = rig.bones(lofts)

    armature = bpy.data.armatures.new("KestrelRig")
    holder = bpy.data.objects.new("KestrelRig", armature)
    s.collection.objects.link(holder)
    bpy.context.view_layer.objects.active = holder
    bpy.ops.object.mode_set(mode="EDIT")
    for b in bones:
        # Every bone points the same way, so its rest orientation is the model's own.
        e = armature.edit_bones.new(b["name"])
        e.head = to_blender(b["pivot"] * rig.FRD)
        e.tail = e.head + Vector((0, .25, 0))
        e.roll = 0
        if b["parent"]:
            e.parent = armature.edit_bones[b["parent"]]
    bpy.ops.object.mode_set(mode="OBJECT")

    def material(name):
        return bpy.data.materials.get(name) or bpy.data.materials.new(name)

    def add(name, a, corners, slots):
        used, index = np.unique(a.faces.reshape(-1), return_inverse=True)
        faces, keep = polygons(a, index.reshape(-1, 4))
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(to_blender(a.points[used]).tolist(), [], faces)
        order = list(dict.fromkeys(slots(m) for m in a.materials))
        order.sort()
        for q in order:
            mesh.materials.append(material(q))
        mesh.polygons.foreach_set("material_index", [order.index(slots(m)) for m in a.materials])
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", corners[keep].reshape(-1).astype(np.float32))
        mesh.normals_split_custom_set(to_blender(a.normals)[keep].tolist())
        o = bpy.data.objects.new(name, mesh)
        s.collection.objects.link(o)
        groups = {}
        for i, v in enumerate(used):
            for bone, w in a.bones[v]:
                groups.setdefault((bone, round(float(w), 4)), []).append(i)
        for (bone, w), rows in groups.items():
            (o.vertex_groups.get(bone) or o.vertex_groups.new(name=bone)).add(rows, w, "REPLACE")
        t = o.modifiers.new("Triangulate", "TRIANGULATE")
        t.keep_custom_normals = True
        k = o.modifiers.new("Armature", "ARMATURE")
        k.object = holder
        o.parent = holder
        say(f"{name}: {sum(len(f) - 2 for f in faces)} triangles, {len(groups)} weight groups")
        return o

    def outer(m):
        return "KestrelBurner" if m in ("burner", "flameholder") else "Kestrel"

    base = exterior(lofts, 0).arrays()
    skin = solid(base)
    spots = swatches(skin, skin_layout.apply(skin.uvs, skin.islands, skin.faces))
    for level in range(3):
        a = exterior(lofts, level).arrays() if level else base
        opaque = split(a, lambda m: m not in CLEAR)
        glass = split(a, lambda m: m == "glass")
        corners = lower_corners(opaque, skin_layout, spots) if level else whole_corners(opaque, skin, skin_layout, spots)
        add(f"Airframe_LOD{level}", opaque, unit_burner(opaque, corners), outer)
        if level < 2:
            add(f"Canopy_LOD{level}", glass, np.stack([glass.uvs[glass.faces][..., 0] * .3, glass.uvs[glass.faces][..., 1] * .3], axis=-1), lambda m: "KestrelGlass")
    inside = solid(merge(cockpit.interior(lofts, air.Detail(0)), cockpit.figure(air.Detail(0))))
    spots = swatches(inside, inside_layout.apply(inside.uvs, inside.islands, inside.faces))
    room = cockpit.interior(lofts, air.Detail(0)).arrays()
    clear = split(room, lambda m: m == "combiner")
    add("Cockpit", split(room, lambda m: m not in CLEAR), inside_part(split(room, lambda m: m not in CLEAR), inside, inside_layout), lambda m: "KestrelCockpit")
    add("Combiner", clear, np.clip(clear.uvs[clear.faces] + .5, 0, 1), lambda m: "KestrelCombiner")
    figure = cockpit.figure(air.Detail(0)).arrays()
    add("Pilot", figure, inside_part(figure, inside, inside_layout), lambda m: "KestrelCockpit")
    simple = merge(cockpit.interior(lofts, air.Detail(1)), cockpit.figure(air.Detail(1)))
    add("Cockpit_LOD1", split(simple, lambda m: m not in CLEAR), lower_corners(split(simple, lambda m: m not in CLEAR), inside_layout, spots), lambda m: "KestrelCockpit")
    return bones


def export_parked(lofts, skin_layout, out, glb, say):
    """The aircraft on the apron: wheels down and a cover over the canopy, as static meshes with the airframe's material. Unlike the
    one that flies it has its origin on the ground."""
    import build_environment as env

    env.fresh()
    skin = solid(exterior(lofts, 0).arrays())
    spots = swatches(skin, skin_layout.apply(skin.uvs, skin.islands, skin.faces))
    for level in (1, 2):
        a = split(exterior(lofts, level).arrays(), lambda m: m not in BROKEN)
        a.points = a.points + [0, 0, STANDS]
        covered = np.isin(a.materials, [*CLEAR, "burner", "flameholder"])
        a.materials = ["dark" if c else m for c, m in zip(covered, a.materials)]
        a.islands = ["#cover" if c else n for c, n in zip(covered, a.islands)]
        count = env.add(f"KestrelParked_LOD{level - 1}", a, None, "Kestrel", lower_corners(a, skin_layout, spots))
        say(f"KestrelParked_LOD{level - 1}: {count} triangles")
    env.export(out, "KestrelParked", glb)


def whole_corners(a, skin, layout, spots):
    """Corners for the full airframe. The burner is not in the atlas and gets its own coordinates afterwards."""
    out = np.zeros((len(a.faces), 4, 2))
    out[np.array([m not in BROKEN and m not in ("burner", "flameholder") for m in a.materials])] = layout.apply(skin.uvs, skin.islands, skin.faces)
    for name in BROKEN:
        out[np.array(a.materials) == name] = spots[name]
    return out


def unit_burner(a, corners):
    """The burner has its own material: u runs along the pipe, v round it."""
    rows = np.isin(a.materials, ["burner", "flameholder"])
    p = a.points[a.faces[rows]]
    around = np.arctan2(p[..., 1], p[..., 2] - air.AXIS_H) / (2 * np.pi) + .5
    # Keep quads that cross the seam together.
    around = np.where((np.ptp(around, axis=1)[:, None] > .5) & (around < .5), around + 1, around)
    corners[rows] = np.stack([(-3.6 - p[..., 0]) / 2.4, around], axis=-1)
    return corners


def inside_part(a, whole, layout):
    """Corners for a subset of the cockpit: anonymous islands are matched by their position."""
    corners = layout.apply(whole.uvs, whole.islands, whole.faces)
    lookup = {(m, *np.round(whole.points[f].mean(axis=0), 4)): c for m, f, c in zip(whole.materials, whole.faces, corners)}
    return np.array([lookup[(m, *np.round(a.points[f].mean(axis=0), 4))] for m, f in zip(a.materials, a.faces)])


def merge(*models):
    m = Model()
    for q in models:
        m.patches += q.patches
    return m.arrays()


if __name__ == "__main__":
    main()
