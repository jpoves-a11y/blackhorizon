"""Renders the app icon: the Kestrel above a dark sea, flying towards the last light on the horizon.

    python app_icon.py [--size 1024]

Uses the finished model and textures from Assets. Run with a Python that has Blender's bpy module; see tools/art/README.md.
"""
import argparse
import math
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler, Vector
from PIL import Image, ImageFilter

import render

ART = Path(__file__).resolve().parents[2] / "Assets/BlackHorizon/Art"
KESTREL = ART / "Aircraft/Kestrel"
WARM, COOL = (1.0, .50, .20), (.34, .55, .78)


def light(scene, name, direction, color, strength, angle):
    """A distant light. Direction: where it comes from, in Blender's axes (x right, y forward, z up)."""
    o = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
    o.data.color, o.data.energy, o.data.angle = color, strength, math.radians(angle)
    o.rotation_euler = Vector(direction).to_track_quat("Z", "Y").to_euler()
    scene.collection.objects.link(o)


def aircraft(size):
    """The fighter from behind and above, on a transparent background."""
    s = render.scene(size, size, 96)
    s.render.film_transparent = True
    s.view_settings.view_transform = "Standard"
    s.render.image_settings.color_mode = "RGBA"
    bpy.data.objects.remove(bpy.data.objects["sun"])
    background = s.world.node_tree.nodes["Background"]
    background.inputs[0].default_value, background.inputs[1].default_value = (*COOL, 1), .11

    bpy.ops.wm.fbx_import(filepath=str(KESTREL / "Kestrel.fbx"))
    paint = render.mapped_material(str(KESTREL), "Kestrel")
    glass = render.flat_material("visor", check_back=False)
    keep = {"Airframe_LOD0": paint, "Canopy_LOD0": glass}
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o.name not in keep:
            bpy.data.objects.remove(o)
        elif o.type == "MESH":
            for slot in o.material_slots:
                if slot.material and slot.material.name.startswith("KestrelBurner"):
                    slot.material = burner()
                else:
                    slot.material = keep[o.name]
    root = bpy.data.objects.new("attitude", None)
    s.collection.objects.link(root)
    for o in bpy.data.objects:
        if o.parent is None and o.type in ("ARMATURE", "MESH"):
            o.parent = root
    return s, root


def burner():
    m = bpy.data.materials.new("glow")
    n = m.node_tree.nodes
    e = n.new("ShaderNodeEmission")
    e.inputs[0].default_value, e.inputs[1].default_value = (1, .55, .22, 1), 1.3
    m.node_tree.links.new(e.outputs[0], n["Material Output"].inputs[0])
    return m


def evening(size):
    """Sky, sun and sea as linear light. The horizon lies above the aircraft's nose."""
    y, x = np.mgrid[0:size, 0:size] / size
    horizon, sun = .235, .5
    up, below = np.clip((horizon - y) / horizon, 0, 1)[..., None], np.clip((y - horizon) / (1 - horizon), 0, 1)[..., None]
    away = np.abs(x - sun)[..., None]
    warm, cool = np.array(WARM), np.array(COOL)
    glow = np.exp(-(up * 3.4) ** 1.3 - (away * 2.3) ** 2)
    sky = cool * (.018 + .05 * np.exp(-up * 2.2)) + warm * glow * 1.05 + np.array([1, .8, .5]) * np.exp(-(up * 9) ** 2 - (away * 6) ** 2) * 1.1
    # The path of light on the water gets wider and weaker towards the eye.
    path = np.exp(-(away / (.10 + .30 * below)) ** 2) * np.exp(-below * 3.6)
    sea = cool * (.006 + .011 * np.exp(-below * 5)) + warm * path * .36
    return np.where(y[..., None] < horizon, sky, sea)


def main():
    options = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    options.add_argument("--size", type=int, default=1024)
    options.add_argument("--samples", type=int, default=96)
    options.add_argument("--out", type=Path, default=ART / "Interface/AppIcon.png")
    options = options.parse_args()

    s, root = aircraft(options.size)
    s.cycles.samples = options.samples
    # The model looks towards -y. Turned round, and banked so that one wing catches more of the light.
    root.rotation_euler = Euler((math.radians(-6), math.radians(16), math.radians(180 - 14)), "XYZ")
    light(s, "last light", (.05, 1, .30), WARM, 11, 6)
    light(s, "sky", (-.6, .1, 1), COOL, 2.4, 60)
    c = render.camera(s, (0, 0, 0), (0, 0, -1), 97)
    target, eye = Vector((0, -.15, 0)), Vector((0, -23, 27))
    c.location, c.rotation_euler = eye, (target - eye).to_track_quat("-Z", "Y").to_euler()
    with tempfile.TemporaryDirectory() as folder:
        render.shot(s, folder + "/aircraft.png")
        picture = Image.open(folder + "/aircraft.png").convert("RGBA")

    size = options.size
    back = evening(size)
    # Dithering keeps the dark gradients free of bands.
    noise = np.random.default_rng(1).uniform(-.5, .5, (size, size, 1)) / 255
    back = np.where(back < .0031308, back * 12.92, 1.055 * np.clip(back, 0, 1) ** (1 / 2.4) - .055) + noise
    plane = np.asarray(picture, dtype=np.float32) / 255
    alpha = plane[..., 3:]
    colour = back * (1 - alpha) + plane[..., :3] * alpha
    glow = Image.fromarray((np.clip(colour - .72, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(size / 60))
    colour = colour + np.asarray(glow, dtype=np.float32) / 255 * .8
    options.out.parent.mkdir(parents=True, exist_ok=True)
    # No alpha: the App Store refuses icons that have one, and rounds the corners itself.
    Image.fromarray((np.clip(colour, 0, 1) * 255).round().astype(np.uint8), "RGB").save(options.out, optimize=True)
    print("wrote", options.out)


if __name__ == "__main__":
    main()
