"""Preview renders for checking models. Not part of the asset build."""
import math
import os

import bpy
import numpy as np

from meshkit import to_blender

COLORS = {"paint": (.42, .46, .50), "glass": (.05, .07, .08), "dark": (.03, .03, .035), "tyre": (.02, .02, .02), "gear": (.75, .77, .78),
          "chrome": (.8, .8, .82), "metal": (.4, .4, .42), "nozzle": (.16, .15, .15), "burner": (.25, .22, .2), "duct": (.5, .5, .5),
          "fan": (.1, .1, .1), "rim": (.7, .7, .72), "well": (.6, .62, .55), "door": (.6, .62, .6), "hinge": (.3, .32, .35),
          "pod": (.55, .57, .6), "brake": (.6, .62, .6), "lightRed": (1, .05, .02), "lightGreen": (.05, 1, .2), "lightWhite": (1, 1, 1),
          "lightBeacon": (1, .1, .02), "lightLanding": (1, 1, .9), "flameholder": (.2, .15, .12), "coaming": (.03, .03, .032), "panel": (.09, .095, .10), "bezel": (.03, .03, .033), "screen": (.01, .015, .015),
          "key": (.16, .16, .165), "knob": (.02, .02, .02), "gearknob": (.7, .7, .7), "dial": (.01, .01, .01), "tub": (.16, .175, .18), "boot": (.02, .02, .02),
          "grip": (.02, .02, .022), "redkey": (.6, .03, .02), "cushion": (.10, .12, .10), "seat": (.05, .055, .06), "rubber": (.02, .02, .02),
          "strap": (.22, .22, .18), "handle": (.7, .55, .03), "lens": (.02, .05, .04), "combiner": (.3, .5, .4), "suit": (.12, .15, .13),
          "break": (.04, .035, .03), "spar": (.35, .35, .36), "glove": (.05, .06, .05), "vest": (.09, .11, .10), "helmet": (.55, .58, .6), "visor": (.01, .012, .015), "mask": (.04, .04, .045)}


def scene(width=1280, height=720, samples=24, sun=(55, 35), strength=3.5):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.render.threads_mode = "FIXED"
    s.render.threads = int(os.environ.get("PREVIEW_THREADS", 2))
    s.render.resolution_x, s.render.resolution_y = width, height
    s.view_settings.view_transform = "AgX"
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .68, .85, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    s.world = w
    light = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    light.data.energy = strength
    light.data.angle = 0.02
    light.rotation_euler = (math.radians(90 - sun[0]), 0, math.radians(sun[1]))
    s.collection.objects.link(light)
    return s


def camera(s, eye, target, lens=50):
    """Eye and target in aircraft axes."""
    from mathutils import Vector
    e, t = Vector(to_blender(np.array(eye, float))), Vector(to_blender(np.array(target, float)))
    c = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    c.data.lens = lens
    c.data.clip_start = 0.02
    c.location = e
    c.rotation_euler = (t - e).to_track_quat("-Z", "Y").to_euler()
    s.collection.objects.link(c)
    s.camera = c
    return c


def flat_material(name, check_back=True):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*COLORS.get(name, (.5, .5, .5)), 1)
    b.inputs["Roughness"].default_value = .08 if name in ("glass", "visor", "combiner") else .5
    if name in ("chrome", "metal", "nozzle", "rim"):
        b.inputs["Metallic"].default_value = .9
        b.inputs["Roughness"].default_value = .3
    if name in ("glass", "combiner"):
        b.inputs["Alpha"].default_value = .12
    elif check_back:
        e, x, g = n.new("ShaderNodeEmission"), n.new("ShaderNodeMixShader"), n.new("ShaderNodeNewGeometry")
        e.inputs[0].default_value = (1, 0, 0, 1)
        e.inputs[1].default_value = 3
        l.new(g.outputs["Backfacing"], x.inputs[0])
        l.new(b.outputs[0], x.inputs[1])
        l.new(e.outputs[0], x.inputs[2])
        l.new(x.outputs[0], n["Material Output"].inputs[0])
    return m


def mapped_material(folder, name):
    """Principled material from the painted maps."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]

    def image(part, ext, color):
        t = n.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(f"{folder}/{name}_{part}.{ext}")
        t.image.colorspace_settings.name = "sRGB" if color else "Non-Color"
        if part == "Mask":
            t.image.alpha_mode = "CHANNEL_PACKED"
        return t
    base, mask, normal, light = image("BaseColor", "jpg", True), image("Mask", "png", False), image("Normal", "png", False), image("Emission", "png", True)
    sep, inv, bump, mul = n.new("ShaderNodeSeparateColor"), n.new("ShaderNodeInvert"), n.new("ShaderNodeNormalMap"), n.new("ShaderNodeMix")
    mul.data_type, mul.blend_type = "RGBA", "MULTIPLY"
    mul.inputs[0].default_value = 1
    l.new(mask.outputs[0], sep.inputs[0])
    l.new(base.outputs[0], mul.inputs[6])
    l.new(sep.outputs[1], mul.inputs[7])
    l.new(mul.outputs[2], b.inputs["Base Color"])
    l.new(sep.outputs[0], b.inputs["Metallic"])
    l.new(mask.outputs[1], inv.inputs[1])
    l.new(inv.outputs[0], b.inputs["Roughness"])
    l.new(normal.outputs[0], bump.inputs[1])
    l.new(bump.outputs[0], b.inputs["Normal"])
    l.new(light.outputs[0], b.inputs["Emission Color"])
    b.inputs["Emission Strength"].default_value = 1.0
    return m


def add_arrays(s, name, a, points=None, normals=True, material=flat_material, corners=None, shared=None):
    p = to_blender(a.points if points is None else points)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(p.tolist(), [], a.faces.tolist())
    if shared:
        mesh.materials.append(shared)
        layer = mesh.uv_layers.new(name="uv")
        layer.data.foreach_set("uv", corners.reshape(-1).astype(np.float32))
    else:
        kinds = sorted(set(a.materials))
        for k in kinds:
            mesh.materials.append(bpy.data.materials.get(k) or material(k))
        index = {k: i for i, k in enumerate(kinds)}
        mesh.polygons.foreach_set("material_index", [index[k] for k in a.materials])
    if normals:
        mesh.normals_split_custom_set(to_blender(a.normals).reshape(-1, 3).tolist())
    else:
        mesh.shade_smooth()
    o = bpy.data.objects.new(name, mesh)
    s.collection.objects.link(o)
    return o


def shot(s, path):
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
