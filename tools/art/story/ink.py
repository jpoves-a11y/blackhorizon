"""Draws a scene as a page of a graphic novel: hard light in a few tones, halftone where they meet, ink lines, one accent.

Cycles only measures: the key light is pure red, the light from behind green and the fill blue, so one picture holds the
three of them apart, next to the plain colours, the reflections, the distance and the directions of the surfaces. `Page`
then prints it. That is why light can change its colour, flicker or go out without rendering again.
"""

import math
import os
import tempfile

import bpy
import numpy as np

THREADS = int(os.environ.get("PREVIEW_THREADS", 2))


MATERIALS = {}


# --- The scene ---------------------------------------------------------------------------------------------------------

def scene(width, height, samples=16):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    LAST.clear()
    MATERIALS.clear()
    s = bpy.context.scene
    r, c = s.render, s.cycles
    r.engine = "CYCLES"
    c.device, c.samples, c.use_denoising, c.use_adaptive_sampling = "CPU", samples, False, False
    c.max_bounces = c.diffuse_bounces = c.glossy_bounces = c.transmission_bounces = c.volume_bounces = 0
    c.transparent_max_bounces = 6
    c.caustics_reflective = c.caustics_refractive = False
    c.pixel_filter_type, c.filter_width = "BLACKMAN_HARRIS", 1.5
    r.threads_mode, r.threads = "FIXED", THREADS
    r.resolution_x, r.resolution_y, r.resolution_percentage = width, height, 100
    r.use_persistent_data = True         # what has not moved is not prepared again
    r.film_transparent = True
    r.hair_type = "STRIP"
    s.view_settings.view_transform = "Raw"
    i = r.image_settings
    i.media_type = "MULTI_LAYER_IMAGE"
    i.file_format, i.color_depth, i.exr_codec = "OPEN_EXR_MULTILAYER", "16", "NONE"
    l = s.view_layers[0]
    l.use_pass_z = l.use_pass_normal = l.use_pass_material_index = True
    l.use_pass_diffuse_direct = l.use_pass_diffuse_color = l.use_pass_glossy_direct = l.use_pass_glossy_color = l.use_pass_emit = True
    s.world = bpy.data.worlds.new("world")
    s.world.use_nodes = True
    for node in s.world.node_tree.nodes:
        if node.bl_idname == "ShaderNodeBackground":
            node.inputs["Strength"].default_value = 0
    return s


CHANNEL = {"key": (1, 0, 0), "rim": (0, 1, 0), "fill": (0, 0, 1)}


def light(kind, at, to=(0, 0, 0), power=100.0, size=0.0, spot=None, shadow=True, soft=0.3, name=None):
    """A lamp of the key, rim or fill light. With `spot` (degrees) it shines in a cone, otherwise to all sides."""
    from mathutils import Vector
    d = bpy.data.lights.new(name or kind, "SPOT" if spot else "POINT")
    d.energy, d.color, d.shadow_soft_size, d.use_shadow = power, CHANNEL[kind], size, shadow
    if spot:
        d.spot_size, d.spot_blend = math.radians(spot), soft
    o = bpy.data.objects.new(name or kind, d)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)
    return o


def sun(kind, towards, power=3.0, angle=0.0, shadow=True):
    """Parallel light that shines in the direction `towards`."""
    from mathutils import Vector
    d = bpy.data.lights.new(kind, "SUN")
    d.energy, d.color, d.angle, d.use_shadow = power, CHANNEL[kind], angle, shadow
    o = bpy.data.objects.new(kind, d)
    o.rotation_euler = Vector(towards).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)
    return o


def camera(eye, target, lens=85, roll=0.0, shift=(0, 0)):
    from mathutils import Matrix, Vector
    s = bpy.context.scene
    if s.camera is None:
        s.camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
        s.collection.objects.link(s.camera)
    c = s.camera
    c.data.lens, c.data.sensor_width, c.data.clip_start, c.data.clip_end = lens, 36, 0.01, 2000
    c.data.sensor_fit = "HORIZONTAL"
    c.data.shift_x, c.data.shift_y = shift
    turn = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_matrix() @ Matrix.Rotation(math.radians(roll), 3, "Z")
    place = Matrix.Translation(Vector(eye)) @ turn.to_4x4()
    if place != c.matrix_world:
        CHANGED["yes"] = True
    c.matrix_world = place
    return c


def material(name, index, gloss=0.0, rough=0.4, emit=0.0, alpha=1.0, bump=0.0, bump_scale=300.0):
    """The colours come from the mesh (the attribute "paint"); the index tells the printer what kind of thing it is."""
    key = (name, bpy.context.scene.as_pointer())
    if key in MATERIALS:
        return MATERIALS[key]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.pass_index = index
    n, l = m.node_tree.nodes, m.node_tree.links
    n.clear()
    out, color = n.new("ShaderNodeOutputMaterial"), n.new("ShaderNodeAttribute")
    color.attribute_name = "paint"
    if emit:
        shader = n.new("ShaderNodeEmission")
        shader.inputs["Strength"].default_value = emit
        l.new(color.outputs["Color"], shader.inputs["Color"])
        last = shader
    else:
        last = n.new("ShaderNodeBsdfDiffuse")
        l.new(color.outputs["Color"], last.inputs["Color"])
        normal = None
        if bump:
            noise, b = n.new("ShaderNodeTexNoise"), n.new("ShaderNodeBump")
            noise.inputs["Scale"].default_value = bump_scale
            b.inputs["Strength"].default_value = bump
            b.inputs["Distance"].default_value = 0.002
            l.new(noise.outputs[0], b.inputs["Height"])
            normal = b.outputs[0]
            l.new(normal, last.inputs["Normal"])
        if gloss:
            g, a = n.new("ShaderNodeBsdfGlossy"), n.new("ShaderNodeAddShader")
            g.inputs["Color"].default_value = (gloss, gloss, gloss, 1)
            g.inputs["Roughness"].default_value = rough
            if normal:
                l.new(normal, g.inputs["Normal"])
            l.new(last.outputs[0], a.inputs[0])
            l.new(g.outputs[0], a.inputs[1])
            last = a
    if alpha < 1:
        t, x = n.new("ShaderNodeBsdfTransparent"), n.new("ShaderNodeMixShader")
        x.inputs[0].default_value = alpha
        l.new(t.outputs[0], x.inputs[1])
        l.new(last.outputs[0], x.inputs[2])
        last = x
    l.new(last.outputs[0], out.inputs["Surface"])
    MATERIALS[key] = m
    return m


def mesh(name, points, faces, colors, mat, smooth=True, subdivide=0, uvs=None):
    """Faces are fours of numbers (a triangle repeats its last). Colours are one for each point, or one for all."""
    points, faces = np.asarray(points, np.float32), np.asarray(faces, np.int32)
    me = bpy.data.meshes.new(name)
    three = faces[:, 2] == faces[:, 3]
    count = np.where(three, 3, 4)
    loops = np.concatenate([f[:c] for f, c in zip(faces, count)]) if three.any() else faces.reshape(-1)
    start = np.concatenate(([0], np.cumsum(count)[:-1]))
    me.vertices.add(len(points))
    me.vertices.foreach_set("co", points.reshape(-1))
    me.loops.add(len(loops))
    me.loops.foreach_set("vertex_index", loops.astype(np.int32))
    me.polygons.add(len(faces))
    me.polygons.foreach_set("loop_start", start.astype(np.int32))
    me.polygons.foreach_set("use_smooth", np.full(len(faces), smooth))
    me.update(calc_edges=True)
    paint(me, colors)
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    if subdivide:
        d = o.modifiers.new("smooth", "SUBSURF")
        d.levels = d.render_levels = subdivide
    return o


def paint(me, colors):
    c = np.ones((len(me.vertices), 4), np.float32)
    c[:, :3] = colors
    a = me.attributes.get("paint") or me.attributes.new("paint", "FLOAT_COLOR", "POINT")
    a.data.foreach_set("color", c.reshape(-1))


LAST = {}
CHANGED = {"yes": True}         # whether anything has moved since the last time that `shoot` measured


def still(obj, points):
    """Whether this thing is already there; then Cycles need not look at it again."""
    old = LAST.get(obj.name_full)
    if old is not None and old.shape == points.shape and np.array_equal(old, points):
        return True
    LAST[obj.name_full] = points.copy()
    CHANGED["yes"] = True
    return False


def move(obj, points):
    points = np.asarray(points, np.float32)
    if still(obj, points):
        return
    obj.data.vertices.foreach_set("co", np.asarray(points, np.float32).reshape(-1))
    obj.data.update()


def strands(name, paths, radius, colors, mat):
    """Hair: `paths` (strands, points, 3), thinner towards the end; one colour for each strand."""
    paths = np.asarray(paths, np.float32)
    n, k = paths.shape[:2]
    h = bpy.data.hair_curves.new(name)
    h.add_curves([k] * n)
    h.points.foreach_set("position", paths.reshape(-1))
    thin = np.linspace(1, 0.25, k)[None, :] * np.broadcast_to(np.asarray(radius, np.float32).reshape(-1, 1), (n, 1))
    h.points.foreach_set("radius", thin.astype(np.float32).reshape(-1))
    a = h.attributes.new("paint", "FLOAT_COLOR", "CURVE")
    c = np.ones((n, 4), np.float32)
    c[:, :3] = colors
    a.data.foreach_set("color", c.reshape(-1))
    h.materials.append(mat)
    o = bpy.data.objects.new(name, h)
    bpy.context.scene.collection.objects.link(o)
    return o


def move_strands(obj, paths):
    paths = np.asarray(paths, np.float32)
    if still(obj, paths):
        return
    obj.data.points.foreach_set("position", np.asarray(paths, np.float32).reshape(-1))
    obj.data.update_tag()


def shoot(border=None, percent=100):
    """Renders, and gives the measurements as arrays. `border` is (left, top, right, bottom) in shares of the picture, `percent` its size."""
    import OpenEXR
    s = bpy.context.scene
    CHANGED["yes"] = False
    s.render.resolution_percentage = percent
    s.render.use_border = s.render.use_crop_to_border = border is not None
    if border:
        s.render.border_min_x, s.render.border_max_x = border[0], border[2]
        s.render.border_min_y, s.render.border_max_y = 1 - border[3], 1 - border[1]
    with tempfile.TemporaryDirectory() as folder:
        s.render.filepath = os.path.join(folder, "page")
        bpy.ops.render.render(write_still=True)
        file = os.path.join(folder, os.listdir(folder)[0])
        at = {}
        for part in OpenEXR.File(file, separate_channels=True).parts:
            at.update({k.split(".", 1)[1]: v.pixels.astype(np.float32) for k, v in part.channels.items()})

    def three(name, letters="RGB"):
        return np.stack([at[f"{name}.{l}"] for l in letters], axis=-1)

    more = {"place": three("Position", "XYZ")} if "Position.X" in at else {}
    return {**more, "light": three("Diffuse Direct"), "color": three("Diffuse Color"), "gloss": three("Glossy Direct") * three("Glossy Color"), "emit": three("Emission"), "normal": three("Normal", "XYZ"),
            "depth": at["Depth.Z"], "index": at["Material Index.X"], "alpha": at["Combined.A"]}


def differs(a, b):
    """Where two measurements are not the same. There is no chance in them: where nothing has happened, they give the same numbers."""
    other = np.zeros(a["depth"].shape, bool)
    for k in a:
        d = a[k] != b[k]
        other |= d.any(axis=-1) if d.ndim == 3 else d
    return other


def boxes(cells, call):
    """Rectangles (left, top, right, bottom) that cover all marked cells of a grid. Each costs as much as `call` cells more, so near ones are joined."""
    left, found = cells.copy(), []
    for y, x in np.argwhere(cells):
        if left[y, x]:
            r, b = x + 1, y + 1
            while r < cells.shape[1] and left[y, r]:
                r += 1
            while b < cells.shape[0] and left[b, x:r].all():
                b += 1
            left[y:b, x:r] = False
            found.append((x, y, r, b))
    size = lambda a: (a[2] - a[0]) * (a[3] - a[1])
    both = lambda a, b: (min(a[0], b[0]), min(a[1], b[1]), max(a[2], b[2]), max(a[3], b[3]))
    while len(found) > 1:
        gain, i, j = max((size(a) + size(b) + call - size(both(a, b)), i, j) for i, a in enumerate(found) for j, b in enumerate(found[:i]))
        if gain <= 0:
            break
        found = [f for k, f in enumerate(found) if k not in (i, j)] + [both(found[i], found[j])]
    return found


# --- Printing ----------------------------------------------------------------------------------------------------------

def step(x, at, soft):
    t = np.clip((x - at) / soft + 0.5, 0, 1)
    return t * t * (3 - 2 * t)


def screen(shape, cell, angle=45.0, phase=(0.0, 0.0)):
    """The dots of a printed picture, -0.5 .. 0.5."""
    y, x = np.mgrid[:shape[0], :shape[1]].astype(np.float32)
    a = math.radians(angle)
    u, v = (x + phase[0]) * math.cos(a) + (y + phase[1]) * math.sin(a), (y + phase[1]) * math.cos(a) - (x + phase[0]) * math.sin(a)
    return (np.cos(2 * np.pi * u / cell) * np.cos(2 * np.pi * v / cell)) * 0.5


def spread(a, by):
    """The largest value within `by` pixels."""
    from scipy.ndimage import maximum_filter
    return maximum_filter(a, footprint=np.hypot(*np.mgrid[-by:by + 1, -by:by + 1]) <= by + 0.4) if by >= 1 else a


class Look:
    """How a picture is printed. Colours are shares of red, green and blue as they are shown."""
    shadow, middle, light, bright = (.17, .19, .29), (.60, .58, .62), (.99, .96, .90), (1.14, 1.10, 1.02)
    accent, accent_power = (.45, .85, 1.0), 0.9
    fill, fill_power = (.42, .50, .72), 0.42
    ink, line = (.035, .03, .05), 1.6
    steps = (0.09, 0.40, 0.92)
    dots, cell = 0.22, 7.0
    exposure = 1.0
    shine = 0.55
    key_color = (1, 1, 1)

    def __init__(self, **changes):
        for k, v in changes.items():
            assert hasattr(type(self), k), k
            setattr(self, k, v)


def page(p, look, scale=2, at=(0, 0)):
    """
    Prints the measurements; they are `scale` times as large as the picture. Gives colour (0..1) and how much is covered.
    `at` is the corner of a cut-out, so that its dots fit to the whole. Index 1 is skin, 2 eyes and teeth, 3 hair, 4 cloth, 5 metal and glass, 6 things without lines inside them, 9 lamps.
    """
    color, shape = p["color"], p["depth"].shape
    key, rim, fill = (p["light"][..., i] * look.exposure for i in range(3))
    dots = screen(shape, look.cell * scale, phase=at) if look.dots else 0
    index = np.round(p["index"])
    hair = index == 3
    if hair.any():                  # the light on hair is evened out, or it would sparkle strand by strand
        from scipy.ndimage import gaussian_filter
        among = gaussian_filter(hair.astype(np.float32), 2.0 * scale) + 1e-4
        key = np.where(hair, key * .35 + .65 * gaussian_filter(key * hair, 2.0 * scale) / among, key)
    # The dots only grow where the light fades; full light and full shadow stay clean.
    toned = key + dots * look.dots * np.where(hair, 0.0, 1.0) * np.clip(key * 5, 0, 1)
    a, b, c = (step(toned, s, 0.06) for s in look.steps)
    # Hair is drawn softer, or every strand would break up into dots.
    a, b, c = (np.where(hair, step(key, s + .06, w), v) for v, s, w in zip((a, b, c), look.steps, (.30, .55, .7)))
    s0, s1, s2, s3 = (np.array(x) for x in (look.shadow, look.middle, look.light, look.bright))
    tone = s0 + a[..., None] * (s1 - s0) + b[..., None] * (s2 - s1) + c[..., None] * (s3 - s2)
    tone = tone * (1 + (np.array(look.key_color) - 1) * a[..., None])
    # Eyes stay readable in the dark, and skin glows a little where the light ends.
    tone = np.where((index == 2)[..., None], np.maximum(tone, 0.62), tone)
    tone = tone + np.array((.16, .0, -.03)) * (a * (1 - b) * (index == 1))[..., None]
    out = color * (tone + np.array(look.fill) * look.fill_power * np.clip(fill, 0, 1.2)[..., None] * (1 - 0.6 * a[..., None]))
    edge = step(rim, 0.16, 0.10) * np.where(index == 1, .72, np.where((index >= 9) & (index <= 12), 0.0, 1.0))      # lamps, windows, flames and screens have their own light
    out += np.array(look.accent) * (edge * look.accent_power)[..., None] * np.where((index == 1)[..., None], 0.05 + 0.95 * color, 0.30 + 0.70 * color)
    shine = step(p["gloss"][..., 0] * look.exposure, 0.50, 0.12) * look.shine * np.where(index == 1, .15, np.where(hair, .3, 1.0))
    glint = step(p["gloss"][..., 1] * look.exposure, 0.50, 0.12) * look.shine
    out += shine[..., None] * np.array((1.0, .97, .90)) + glint[..., None] * np.array(look.accent) * 0.8
    out += p["emit"]
    lines = outline(p, look.line * scale / 2, index)
    out = out * (1 - lines[..., None]) + np.array(look.ink) * lines[..., None]
    alpha = np.clip(p["alpha"], 0, 1)
    out = np.clip(out, 0, 1) * alpha[..., None]
    if scale > 1:
        h, w = shape[0] // scale, shape[1] // scale
        box = lambda x: x[:h * scale, :w * scale].reshape(h, scale, w, scale, -1).mean(axis=(1, 3))
        out, alpha = box(out), box(alpha)[..., 0]
    return np.where(alpha[..., None] > 1e-3, out / np.maximum(alpha[..., None], 1e-3), 0), alpha


def outline(p, width, index):
    """Ink where one thing ends in front of another, and where a surface turns sharply."""
    z = np.minimum(p["depth"], 1e4)
    n = p["normal"]
    far = np.zeros(z.shape, np.float32)
    bend = np.zeros(z.shape, np.float32)
    for axis in (0, 1):
        a, b = np.roll(z, 1, axis), np.roll(z, -1, axis)
        # The second difference is nothing on a plane, however steep; divided by the distance it counts the same everywhere.
        far = np.maximum(far, np.clip(a + b - 2 * z, 0, None) / np.minimum(z, np.minimum(a, b)))
        bend = np.maximum(bend, 1 - (np.roll(n, 1, axis) * np.roll(n, -1, axis)).sum(axis=-1))
    line = step(far, 0.012, 0.012)
    soft = np.isin(index, (3, 6))
    line = np.where(index == 3, step(far, 0.05, 0.04), line)
    line = np.maximum(line, np.where(soft | (index == 1), 0, step(bend, 0.75, 0.3) * 0.8))
    line[[0, -1]] = 0
    line[:, [0, -1]] = 0
    return spread(line, int(round(width)))


GLASS = 14


def glaze(img, q, look, scale=2):
    """Lays clear glass over a printed picture: `q` are the measurements with the glass in it. It is hardly there where one looks straight through, and thick at its edges."""
    m = (np.round(q["index"]) == GLASS) & (q["alpha"] > 0)
    if not m.any():
        return img
    way = np.array(bpy.context.scene.camera.matrix_world.translation, np.float32) - q["place"]
    facing = np.abs((way * q["normal"]).sum(axis=-1)) / np.maximum(np.linalg.norm(way, axis=-1), 1e-6)
    body = m * (.12 + .60 * (1 - np.clip(facing, 0, 1)) ** 2.2)
    tint = q["color"] * (.40 + .60 * np.clip(q["light"][..., 0] * look.exposure, 0, 1))[..., None] * body[..., None]
    shine = m * step(q["gloss"][..., 0] * look.exposure, .45, .15) * .85
    width = look.line * scale / 2
    lines = outline(q, width, np.round(q["index"])) * (spread(m.astype(np.float32), int(round(width)) + 1) > 0) * .85
    h, w = img.shape[:2]
    box = lambda x: x[:h * scale, :w * scale].reshape(h, scale, w, scale, -1).mean(axis=(1, 3))
    img = img * (1 - box(body[..., None])) + box(tint)
    img = img + (1 - img) * box(shine[..., None])
    lines = box(lines[..., None])
    return img * (1 - lines) + np.array(look.ink) * lines


def save(path, color, alpha=None):
    from PIL import Image
    a = (np.clip(color, 0, 1) * 255 + 0.5).astype(np.uint8)
    if alpha is not None:
        a = np.dstack((a, (np.clip(alpha, 0, 1) * 255 + 0.5).astype(np.uint8)))
    Image.fromarray(a).save(path)
