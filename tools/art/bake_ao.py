"""Ambient occlusion of a model, baked with Cycles into its atlas."""
import sys

import bpy
import numpy as np

from meshkit import to_blender


def bake(points, faces, corner_uv, visible, size, samples=48, distance=1.2, occluders=None, threads=4):
    """Returns the occlusion image (rows downwards) for the visible faces. Hidden faces are left out entirely."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device, s.cycles.samples = "CPU", samples
    s.render.threads_mode, s.render.threads = "FIXED", threads
    w = bpy.data.worlds.new("w")
    s.world = w
    w.light_settings.distance = distance
    faces, corner_uv = faces[visible], corner_uv[visible]
    mesh = bpy.data.meshes.new("m")
    mesh.from_pydata(to_blender(points).tolist(), [], faces.tolist())
    layer = mesh.uv_layers.new(name="uv")
    layer.data.foreach_set("uv", corner_uv.reshape(-1).astype(np.float32))
    mesh.shade_smooth()
    o = bpy.data.objects.new("m", mesh)
    s.collection.objects.link(o)
    image = bpy.data.images.new("ao", size, size, float_buffer=True)
    m = bpy.data.materials.new("m")
    m.use_nodes = True
    n = m.node_tree.nodes.new("ShaderNodeTexImage")
    n.image = image
    m.node_tree.nodes.active = n
    mesh.materials.append(m)
    if occluders is not None:
        q = bpy.data.meshes.new("q")
        q.from_pydata(to_blender(occluders[0]).tolist(), [], occluders[1].tolist())
        s.collection.objects.link(bpy.data.objects.new("q", q))
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    s.render.bake.margin = 0
    bpy.ops.object.bake(type="AO")
    a = np.empty(size * size * 4, np.float32)
    image.pixels.foreach_get(a)
    return a.reshape(size, size, 4)[::-1, :, 0].copy()
