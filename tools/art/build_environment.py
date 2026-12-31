"""Exports buildings, trees and what belongs to the fight as static meshes for Unity (FBX) and the browser preview (GLB)."""
import argparse
from pathlib import Path

import bpy
import numpy as np

import airbase_kit
import combat_kit
import korshun
import story_kit
import vegetation
from meshkit import polygons, to_blender

ROOT = Path(__file__).resolve().parents[2]


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system, s.unit_settings.scale_length = "METRIC", 1.0


def add(name, a, colors, material, corners=None):
    """A mesh with shared vertices, texture coordinates and, if given, raw corner colours for the shaders."""
    used, index = np.unique(a.faces.reshape(-1), return_inverse=True)
    faces, keep = polygons(a, index.reshape(-1, 4))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(to_blender(a.points[used]).tolist(), [], faces)
    mesh.materials.append(bpy.data.materials.get(material) or bpy.data.materials.new(material))
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", (a.uvs[a.faces] if corners is None else corners)[keep].reshape(-1).astype(np.float32))
    if colors is not None:
        layer = mesh.color_attributes.new("Color", "FLOAT_COLOR", "CORNER")
        layer.data.foreach_set("color", np.clip(colors, 0, 1)[keep].reshape(-1).astype(np.float32))
    mesh.normals_split_custom_set(to_blender(a.normals)[keep].tolist())
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    o.modifiers.new("Triangulate", "TRIANGULATE").keep_custom_normals = True
    return sum(len(f) - 2 for f in faces)


def export(folder, name, glb):
    folder.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(folder / f"{name}.fbx"), object_types={"MESH"}, use_mesh_modifiers=True, bake_anim=False,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="OFF", colors_type="LINEAR", path_mode="STRIP")
    if glb:
        glb.mkdir(parents=True, exist_ok=True)
        bpy.ops.export_scene.gltf(filepath=str(glb / f"{name}.glb"), export_format="GLB", export_apply=True, export_animations=False, export_yup=True,
                                  export_vertex_color="ACTIVE", export_all_vertex_colors=True, export_materials="EXPORT")


def painted(make):
    a = make().arrays()
    return a, airbase_kit.colors(a)


def grown(make):
    a = vegetation.oriented(make())
    return a, a.colors


# File, where it goes below the art folder, its models, how one is made, and the name of the material.
KITS = (
    ("AirbaseKit", "Environment/Buildings", airbase_kit.PROPS, painted, "Buildings"),
    ("Trees", "Environment/Vegetation", vegetation.TREES, grown, "Vegetation"),
    ("CombatKit", "Combat", {**combat_kit.MODELS, **korshun.MODELS, **story_kit.MODELS}, painted, "Buildings"),
)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", type=Path, default=ROOT / "Assets/BlackHorizon/Art")
    p.add_argument("--glb", type=Path)
    p.add_argument("--only", choices=[k[0] for k in KITS])
    args = p.parse_args()
    for file, folder, models, build, material in KITS:
        if args.only in (None, file):
            fresh()
            for name, make in models.items():
                print(f"{name}: {add(name, *build(make), material)} triangles")
            export(args.out / folder, file, args.glb)


if __name__ == "__main__":
    main()
