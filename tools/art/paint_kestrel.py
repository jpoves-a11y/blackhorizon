"""Paint of the Kestrel: AERIS two-tone cool greys with the markings of the Lamplighters."""
import math

import numpy as np
from scipy import ndimage

import kestrel_airframe as air
import kestrel_cockpit as cockpit
import kestrel_shape as k
from atlas import Pen, Raster
from paint import Coat, Noise3, insignia, lantern, rgb, text_image, triangle

UPPER, SADDLE, LOWER, RADOME = rgb("#79848E"), rgb("#5C6771"), rgb("#A3ADB5"), rgb("#6B747B")
INK, PALE, CYAN = rgb("#3D464E"), rgb("#B4BDC4"), rgb("#2FA9BD")

AIRFRAME = {
    # material: (colour, roughness, metal)
    "paint": ("#79848E", .50, 0), "dark": ("#202427", .80, 0), "hinge": ("#59636C", .55, 0), "metal": ("#8E9194", .36, 1),
    "nozzle": ("#5F5954", .40, .92), "duct": ("#C3C8CB", .45, 0), "fan": ("#3A3C3F", .38, .85), "well": ("#A9B0A4", .62, 0),
    "door": ("#B9BFB6", .55, 0), "brake": ("#BFC5BC", .55, 0), "gear": ("#CDD1D3", .34, 0), "chrome": ("#D6D7DA", .12, 1),
    "tyre": ("#1D1D1F", .86, 0), "rim": ("#C2C6C9", .34, .25), "pod": ("#8F9AA3", .48, 0),
    "lightRed": ("#7A1512", .15, 0), "lightGreen": ("#0E6A3A", .15, 0), "lightWhite": ("#D9DCDC", .15, 0),
    "lightBeacon": ("#8A1D12", .15, 0), "lightLanding": ("#E6E8E6", .10, 0),
}
LAMPS = {"lightRed": (1.0, .10, .06), "lightGreen": (.06, 1.0, .42), "lightWhite": (1.0, .98, .92), "lightBeacon": (1.0, .16, .08),
         "lightLanding": (1.0, .97, .88)}


class Sheets:
    """Turns stations and fractions, or points in space, into the metric coordinates of an island."""

    def __init__(self, lofts, arrays):
        self.lofts, self.arrays = lofts, arrays
        names = np.array(arrays.islands)
        self.fits = {}
        for name in np.unique(names):
            if not name.startswith(("wing", "stab", "fin", "dorsal", "ventral")):
                continue
            corners = arrays.faces[names == name].reshape(-1)
            p = np.concatenate([arrays.points[corners], np.ones((len(corners), 1))], axis=1)
            self.fits[name] = np.linalg.lstsq(p, arrays.uvs[corners], rcond=None)[0]

    def flat(self, island, points):
        p = np.atleast_2d(np.asarray(points, float))
        return np.concatenate([p, np.ones((len(p), 1))], axis=1) @ self.fits[island]

    def body(self, kind, side, x, t):
        x, t = np.broadcast_arrays(np.asarray(x, float), np.asarray(t, float))
        if kind == "bodyTop":
            uv = np.stack([k.NOSE - x, self.lofts._arc("_up", x, t)], axis=-1)
        else:
            name = "_belly" if kind == "belly" else "_low"
            uv = np.stack([k.NOSE - x, self.lofts._arc(name, x, t) - self.lofts._arc(name, x, np.ones_like(t))], axis=-1)
        return uv * [1, 1 if side > 0 else -1]


def panel_lines(pen, s):
    seam = dict(width=.0050, rivets=2)
    light = dict(width=.0040, rivets=1, spacing=.05)
    fr = np.linspace(0, 1, 30)
    for side in (1, -1):
        n = air.side_kw(side)
        # Body: frames at stations, longerons along constant fractions of the outline.
        for x, a, b in ((6.98, 0, 1), (6.42, .35, 1), (5.88, 0, 1), (5.42, .55, 1), (4.62, .42, 1), (3.86, .42, 1), (3.10, .42, 1), (2.16, 0, 1),
                        (1.55, 0, .8), (.92, 0, 1), (.30, 0, .75), (-.32, .0, 1), (-.95, 0, .7), (-1.58, .2, 1), (-2.35, .15, 1), (-2.95, .1, .82),
                        (-3.55, .1, 1), (-4.20, .1, 1), (-4.60, .1, .8)):
            t = a + (b - a) * fr
            pen.line(f"bodyTop{n}", s.body("bodyTop", side, x, t), **(seam if abs(x - 6.98) > .1 else dict(width=.007)))
        for t, a, b in ((.66, 6.98, 5.42), (.60, 4.62, 2.16), (.80, 5.88, 1.55), (.55, 2.16, -.95), (.72, 1.55, -2.35), (.30, .92, -1.58),
                        (.86, .92, -.32), (.55, -1.58, -4.60), (.78, -2.35, -4.20)):
            x = np.linspace(a, b, 40)
            pen.line(f"bodyTop{n}", s.body("bodyTop", side, x, t), **light)
        for x, t, w, h in ((6.15, .55, .30, .16), (5.05, .74, .34, .15), (4.22, .68, .26, .14), (3.45, .72, .30, .15), (2.60, .70, .30, .18),
                           (1.85, .42, .22, .22), (1.20, .30, .26, .20), (.60, .62, .34, .20), (0.0, .42, .24, .24), (-.62, .55, .30, .18),
                           (-1.25, .36, .26, .18), (-1.95, .66, .40, .22), (-2.62, .45, .30, .22), (-3.25, .66, .32, .18), (-3.90, .40, .30, .24)):
            c = s.body("bodyTop", side, x, t)
            pen.panel(f"bodyTop{n}", c, w, h)
            pen.rivets(f"bodyTop{n}", np.array([[-w / 2 + .03, -h / 2 + .018], [w / 2 - .03, -h / 2 + .018]]) + c, 0, .035, .0030, False)
            pen.rivets(f"bodyTop{n}", np.array([[-w / 2 + .03, h / 2 - .018], [w / 2 - .03, h / 2 - .018]]) + c, 0, .035, .0030, False)
        for x, a, b in ((1.70, 0, 1), (-.95, 0, 1), (-1.60, .15, 1), (-2.35, .1, 1), (-3.05, .15, 1), (-3.75, .15, 1), (-4.45, .15, 1)):
            pen.line(f"bodyLow{n}", s.body("bodyLow", side, x, a + (b - a) * fr), **seam)
        for t, a, b in ((.40, 1.70, -4.45), (.88, 2.30, 1.30), (.88, -.95, -3.75), (.62, -1.60, -4.45)):
            pen.line(f"bodyLow{n}", s.body("bodyLow", side, np.linspace(a, b, 40), t), **light)
        for x, t, w, h in ((2.05, .48, .28, .18), (1.45, .30, .24, .16), (-1.28, .62, .30, .20), (-1.95, .50, .34, .20), (-2.70, .74, .36, .22), (-3.40, .50, .30, .20), (-4.10, .74, .28, .22)):
            pen.panel(f"bodyLow{n}", s.body("bodyLow", side, x, t), w, h, rivets=0)
        for x in (6.98, 6.10, 5.40, 4.60, 3.80):
            pen.line(f"belly{n}", s.body("belly", side, x, fr), **(seam if x < 6.9 else dict(width=.007)))
        for t, a, b in ((.45, 6.98, 3.2), (.80, 6.1, 4.6)):
            pen.line(f"belly{n}", s.body("belly", side, np.linspace(a, b, 30), t), **light)
        # Wing: spars at constant chord fraction, ribs along the airstream.
        for tag, face in (("Up", 1), ("Low", -1)):
            island = f"wing{tag}{n}"
            def w(c, y):
                y = np.asarray(y, float)
                return s.flat(island, np.stack([k.leading_edge(y) - np.asarray(c) * k.chord(y), y * side, np.full_like(y * c, .07)], axis=-1))
            for c, a, b in ((.30, 1.18, 4.5), (.46, 1.18, 3.95), (.62, 1.18, 4.5)):
                pen.line(island, w(c, np.linspace(a, b, 12)), **seam)
            for y, a, b in ((1.62, .16, .78), (2.18, .16, .62), (2.74, .16, .78), (3.30, .16, .78), (3.92, .16, 1.0), (4.42, .0, 1.0)):
                c = np.linspace(a, b, 12)
                pen.line(island, w(c, np.full(12, y)), **seam)
            for y in (2.25, 2.9):
                pen.line(island, w(np.linspace(.79, .99, 4), np.full(4, y)), width=.0035)
            for y in (2.2, 2.9, 3.6, 4.1):
                pen.line(island, w(np.linspace(.004, .155, 5), np.full(5, y)), width=.0035)
            for y, c, a, b in ((1.95, .38, .34, .2), (2.45, .54, .3, .2), (3.0, .38, .3, .2), (3.6, .46, .26, .2)):
                pen.panel(island, w(np.array([c]), np.array([y]))[0], a, b)
            island = f"stab{tag}{n}"
            stab = lambda c, v: s.flat(island, np.stack([-3.48 - 1.56 * v - c * (2.27 - 1.45 * v), side * (1.012 + 1.838 * v), .044 - .258 * v], axis=-1))
            v = np.linspace(.02, .98, 8)
            for c in (.12, .40, .72):
                pen.line(island, stab(c, v), **seam)
            for q in (.33, .66, .92):
                pen.line(island, stab(np.linspace(.02, .98, 8), np.full(8, q)), **light)
        # Fin.
        island = f"fin{n}"
        lean = math.tan(math.radians(47))
        fin = lambda c, v: s.flat(island, np.stack([-1.79 - 2.6 * v * lean - c * (3.30 - 2.20 * v), np.zeros_like(c * v), .70 + 2.6 * v], axis=-1))
        for c, a, b in ((.10, .06, .97), (.34, .06, .97), (.55, .06, .83)):
            pen.line(island, fin(c, np.linspace(a, b, 10)), **seam)
        for v, a, b in ((.14, .0, .72), (.34, .1, .72), (.55, .1, .72), (.83, .0, 1.0), (.92, .0, 1.0)):
            pen.line(island, fin(np.linspace(a, b, 10), np.full(10, v)), **seam)
        for v in (.36, .6):
            pen.line(island, fin(np.linspace(.74, .99, 5), np.full(5, v)), width=.0035)
    for x in (4.05, 3.80, 2.42):
        f = np.linspace(0, 1, 60)
        _, uv = s.lofts.trunk(np.full(60, x), f)
        pen.line("trunk", uv, **seam)
    for f, a, b in ((.18, 4.05, 2.25), (.82, 4.05, 2.25), (.31, 3.8, 2.42), (.69, 3.8, 2.42)):
        _, uv = s.lofts.trunk(np.linspace(a, b, 30), np.full(30, f))
        pen.line("trunk", uv, **light)


def markings(coat):
    ring, badge, warn = insignia(512), lantern(512), triangle(192)
    dark, pale = INK, PALE
    fwd, up, right = np.array([1.0, 0, 0]), np.array([0, 0, 1.0]), np.array([0, 1.0, 0])
    # Insignia: left wing above, right wing below, both sides of the forward body.
    coat.decal(ring, (-.70, -3.05, .1), right, fwd, .98, ("wingUp",), tint=dark, opacity=.80)
    coat.decal(ring, (-.70, 3.05, .1), -right, fwd, .98, ("wingLow",), tint=rgb("#6B757E"), opacity=.75)
    for side in (1, -1):
        out = side * right
        # On the right-hand side the nose is to the right of somebody looking at it.
        r = fwd * side
        n = "R" if side > 0 else "L"
        lean = np.array([0, 0, 1.0])
        coat.decal(ring, (1.05, .75 * side, .42), r, lean, .46, (f"bodyTop{n}",), tint=dark, opacity=.8, facing=.12)
        coat.decal(text_image("107", 200), (5.72, .4 * side, .10), r, up, .40, (f"bodyTop{n}",), tint=dark, opacity=.85, facing=.1)
        # Tail: code, serial, badge, and the one cyan line of the squadron.
        coat.decal(text_image("CP", 300), (-4.10, 0, 1.92), r, up, .86, (f"fin{n}",), tint=dark, opacity=.88)
        coat.decal(text_image("AF 34-107", 120, "BarlowCondensed-Medium"), (-3.86, 0, 1.50), r, up, .66, (f"fin{n}",), tint=dark, opacity=.85)
        coat.decal(badge, (-4.62, 0, 2.52), r, up, .60, (f"fin{n}",), tint=pale, opacity=.80)
        coat.decal(ring, (-3.35, 0, 1.16), r, up, .001, (f"fin{n}",))
        coat.decal(text_image("LAMPLIGHTERS", 120), (-5.05, 0, 3.085), r, up, .62, (f"fin{n}",), tint=pale, opacity=.85)
        # Small print, readable only up close.
        for text, c, w in ((["DANGER", "JET INTAKE"], (4.02, .5 * side, -.72), .24), (["RESCUE", "PULL HANDLE"], (4.35, .5 * side, .36), .22),
                           (["GROUND", "POWER"], (2.05, .7 * side, .30), .15), (["HYDRAULIC", "SERVICE"], (-1.95, .7 * side, .36), .17),
                           (["FUEL", "GROUNDING HERE"], (.05, .74 * side, .32), .19), (["OXYGEN"], (3.05, .6 * side, .30), .12),
                           (["ARRESTER HOOK", "KEEP CLEAR"], (-3.6, .6 * side, .30), .2)):
            coat.decal(text_image(text, 72, "BarlowCondensed-Medium"), c, r, up, w, ("bodyTop" + n, "trunk", "bodyLow" + n), tint=dark, opacity=.75, facing=.15)
        coat.decal(warn, (4.02, .5 * side, -.55), r, up, .13, ("trunk",), tint=rgb("#A8322B"), opacity=.85, facing=.15)
        coat.decal(warn, (4.62, .48 * side, .34), r, up, .12, ("bodyTop" + n,), tint=rgb("#A8322B"), opacity=.8, facing=.1)
        for x, y in ((-1.55, 1.65), (-1.75, 2.6), (.85, 1.35)):
            coat.decal(text_image("NO STEP", 80, "BarlowCondensed-Medium"), (x, y * side, .1), right, fwd, .20, (f"wingUp{n}", f"bodyTop{n}"), tint=dark, opacity=.7)
        coat.decal(text_image("NO PUSH", 80, "BarlowCondensed-Medium"), (-5.45, 2.1 * side, 0), right, fwd, .20, (f"stabUp{n}",), tint=dark, opacity=.7)


def airframe(lofts, arrays, corners, layout, size, occlusion):
    r = Raster(arrays, corners, size)
    pen = Pen(layout, size)
    s = Sheets(lofts, arrays)
    panel_lines(pen, s)
    coat = Coat(r)
    coat.r_scale = layout.scale * size
    coat.base(AIRFRAME)
    coat.pen_layers(pen)
    p, n = r.position, r.normal
    x, y, h = p[:, 0], np.abs(p[:, 1]), p[:, 2]
    soft, fine = Noise3(1), Noise3(2)
    big = soft(p, (.55, .55, .55))
    small = fine(p, (.055, .055, .055))
    streak = fine(p, (.50, .022, .022))

    paint = r.of_material("paint", "hinge", "pod")
    body = r.of_material("paint", "hinge")
    # Two tones: the light underside climbs the body sides to a soft waterline.
    line = np.interp(x, [-5, -2, 1.6, 4, 6, 8], [.16, .10, .10, .02, -.06, -.12]) + big * .05
    under = np.clip((line - h) / .10 + .5, 0, 1)
    # Whatever faces the sky belongs to the upper scheme, even the low strakes.
    under *= np.clip((.62 - n[:, 2]) / .22, 0, 1)
    flat = r.of_island("wing", "stab", "ventral")
    under = np.where(flat, np.clip(-n[:, 2] * 4 + .5, 0, 1), under)
    under = np.where(r.of_island("fin", "dorsal", "house", "tippod"), 0, under)
    coat.color[body] = (UPPER + (LOWER - UPPER) * under[:, None])[body]
    # Darker saddle over the spine and inner wings.
    edge = 1.45 + .75 * np.exp(-((x + .2) / 1.7) ** 2) - .85 * np.clip((x - 2.2) / 3.2, 0, 1) - .55 * np.clip((-x - 2.6) / 2, 0, 1)
    saddle = np.clip((edge + big * .16 - y) / .16 + .5, 0, 1) * np.clip((6.15 + big * .2 - x) / .2, 0, 1) * (1 - under)
    saddle = np.where(r.of_island("fin"), np.clip((1.75 + big * .1 - h) / .15, 0, 1), saddle)
    coat.mix(np.where(body, saddle, 0), SADDLE)
    coat.mix(np.where(r.of_island("fin") & body & (h > 3.0), 1, 0), SADDLE)
    coat.mix(np.where(r.of_island("fin") & body & (h > 2.955) & (h < 3.0), 1, 0), CYAN, .9)
    coat.mix(np.where(body & (x > 6.98) & r.of_island("body", "belly"), 1, 0), RADOME, 1, rough=.42)
    coat.mix(np.where(r.of_island("pod") & (np.abs(x + .35) < .05), 1, 0), CYAN, .85)
    coat.mix(np.where(r.of_island("pod") & (x > .02), 1, 0), INK, .9)
    # Dark anti-glare panel ahead of the windshield.
    glare = body & r.of_island("bodyTop") & (x > 5.25) & (x < 6.98)
    coat.mix(np.where(glare, np.clip((.20 + .05 * (6.98 - x) - y) / .012 + .5, 0, 1), 0), rgb("#30363B"), .92, rough=.78)
    # Walkway lines on the wing roots.
    walk = r.of_island("wingUp", "bodyTop") & body
    for a, b in ((.95, .965), (1.98, 1.995)):
        coat.mix(np.where(walk & (y > a) & (y < b) & (x < .75) & (x > -1.95), 1, 0), INK, .7)
    # Formation strips glow faintly at night.
    strips = [(("fin",), (-4.45, 0, 2.70), .52, .05), (("bodyTop",), (5.05, .5, .24), .46, .042), (("bodyTop",), (-1.55, .7, .30), .60, .045)]
    for islands, c, w, t in strips:
        a = r.of_island(*islands) & (np.abs(x - c[0]) < w / 2) & (np.abs(h - c[2]) < t / 2) & (np.abs(n[:, 1]) > .12) & (y > (c[1] - .4))
        coat.mix(a, rgb("#9DA68C"), .95, rough=.35)
        coat.light[a] = np.array([.50, .72, .34], np.float32) * .30

    markings(coat)

    # Wear. Everything is low contrast: the bible says clean, maintained, slightly worn at the edges.
    tone = 1 + .040 * coat.panel_tone + .035 * big + .020 * small + .030 * streak * np.where(under > .5, 1.2, .7)
    coat.color[paint] *= tone[paint][:, None]
    coat.rough[paint] += (.055 * coat.panel_gloss + .06 * big + .04 * small)[paint]
    coat.mix(np.where(paint, coat.grime, 0), rgb("#3B4148"), .34, rough=.66)
    coat.mix(np.where(paint, coat.groove, 0), rgb("#262B30"), .72, rough=.8)
    coat.mix(np.where(paint, coat.rivet, 0), rgb("#4B545C"), .42)
    chord = np.where(r.of_island("wing"), (k.leading_edge(y) - x) / k.chord(np.minimum(y, 4.6)), 1)
    lead = np.clip(1 - chord / .016, 0, 1) * r.of_island("wing")
    lead = np.maximum(lead, np.where(r.of_island("lip"), .8, 0))
    chips = np.clip((small + .5 * big - .55) * 4, 0, 1) * lead
    coat.mix(np.where(paint, lead * .5, 0), LOWER, .5)
    coat.mix(np.where(paint, chips, 0), rgb("#A9ABAC"), .8, rough=.4, metal=.8)
    # Soot and heat towards the exhaust, streaks of fluid under the belly.
    heat = np.clip((-3.6 - x) / 1.4, 0, 1) * r.of_island("body", "house", "brake", "ventral")
    coat.mix(np.where(paint, heat * np.clip(.55 + .5 * streak, 0, 1), 0), rgb("#4A4844"), .55, rough=.7)
    drip = np.clip(streak - .35, 0, 1) * np.clip((1.0 - x) / 2, 0, 1) * (n[:, 2] < -.35) * r.of_island("bodyLow")
    coat.mix(np.where(paint, drip, 0), rgb("#4B4A46"), .6, rough=.45)

    # Bare parts.
    a = r.of_material("nozzle")
    ang = np.arctan2(p[:, 1], h - air.AXIS_H)
    leaf = np.abs(((ang * 16 / (2 * math.pi)) % 1) - .5) * 2
    tint = np.clip((-x - 5.0) / 1.0, 0, 1)
    coat.color[a] = (rgb("#6E6660") * (1 - tint[:, None]) + rgb("#46423F") * tint[:, None])[a]
    coat.mix(np.where(a, np.clip((leaf - .90) * 12, 0, 1), 0), rgb("#1E1C1B"), .8, rough=.7, metal=.4)
    coat.mix(np.where(a, np.clip(1 - np.abs(x + 5.22) / .16, 0, 1) * .6, 0), rgb("#6B5A72"), .5)
    coat.mix(np.where(a, np.clip(1 - np.abs(x + 5.50) / .20, 0, 1) * .6, 0), rgb("#8A6B45"), .5)
    coat.rough[a] += (.10 * small + .10 * streak)[a]
    a = r.of_material("fan")
    rad = np.hypot(p[:, 1], h - .02)
    blade = (np.arctan2(p[:, 1], h - .02) * 23 / (2 * math.pi) + rad * 1.6) % 1
    coat.mix(np.where(a & (rad > .13), np.clip((blade - .55) * 6, 0, 1), 0), rgb("#0A0B0C"), .92, rough=.6)
    coat.mix(np.where(r.of_material("duct"), np.clip((3.4 - x) / 2.6, 0, 1), 0), rgb("#3A3D40"), .8)
    a = r.of_material("tyre")
    centre = np.where(x > 1, 0.0, 1.18)
    tread = np.abs(y - centre)
    coat.mix(np.where(a & (np.abs((tread * 38) % 1 - .5) < .10) & (tread < .062), 1, 0), rgb("#0B0B0C"), .9)
    coat.mix(np.where(a, np.clip(.4 + small, 0, 1), 0), rgb("#4A4642"), .22)
    a = r.of_material("gear", "well", "door", "brake", "rim")
    coat.mix(np.where(a, np.clip(streak * .8 + small * .5, 0, 1), 0), rgb("#5A5650"), .30, rough=.7)
    for name, light in LAMPS.items():
        coat.light[r.of_material(name)] = light

    dirt = np.clip((.80 - occlusion[r.mask]) * 1.2, 0, 1)
    coat.mix(np.where(r.of_material("well", "gear", "door", "brake", "rim", "paint"), dirt, 0), rgb("#35383A"), .35)
    # The occlusion bake is slightly soft on edges; the grooves add their own.
    ao = np.clip(occlusion[r.mask] * (1 - .45 * coat.groove), 0, 1)
    h_map = ndimage.gaussian_filter(coat.height, .6) + ndimage.gaussian_filter(coat.height, 9) * .35
    coat.height = h_map
    return coat, ao


INTERIOR = {
    "coaming": ("#1F2123", .82, 0), "panel": ("#43484C", .62, 0), "bezel": ("#232629", .58, 0), "screen": ("#07090A", .10, 0), "key": ("#54595D", .55, 0),
    "knob": ("#17181A", .45, 0), "gearknob": ("#C9CCCD", .30, 0), "dial": ("#0E1011", .25, 0), "tub": ("#565E63", .62, 0), "boot": ("#1B1C1D", .75, 0),
    "grip": ("#1A1B1D", .60, 0), "redkey": ("#A3211B", .40, 0), "cushion": ("#3F4A40", .92, 0), "seat": ("#33373A", .55, 0), "rubber": ("#151617", .70, 0),
    "strap": ("#6B6A58", .88, 0), "handle": ("#C9A019", .50, 0), "lens": ("#0B2219", .06, 0), "suit": ("#4B5446", .90, 0), "glove": ("#3A4038", .80, 0),
    "vest": ("#3C443B", .88, 0), "helmet": ("#A9B2B8", .30, 0), "visor": ("#0B0D10", .06, 0), "mask": ("#2A2D2F", .65, 0), "chrome": ("#C9CACC", .20, 1),
    "metal": ("#8E9194", .36, 1),
}


def interior(arrays, corners, layout, size, occlusion):
    r = Raster(arrays, corners, size)
    coat = Coat(r)
    coat.r_scale = layout.scale * size
    coat.base(INTERIOR)
    p = r.position
    right, up, fwd = np.array([0, 1.0, 0]), cockpit.PANEL_UP, np.array([1.0, 0, 0])
    soft, fine = Noise3(3), Noise3(4)
    big, small = soft(p, (.12,) * 3), fine(p, (.010,) * 3)
    white, amber = rgb("#D8DDDF"), rgb("#D99A2B")

    def label(text, center, width, r_, u_, tint=white, islands=("panel", "console", "upfront"), light=.35, size_=64):
        coat.decal(text_image(text, size_, "BarlowCondensed-SemiBold"), center, r_, u_, width, islands, depth=.03, facing=.5, tint=tint, light=light, opacity=.95)

    def on(y, h):
        return cockpit.on_panel(y, h)

    for text, y, h, w in (("GEAR", -.275, .728, .030), ("LANDING LIGHT", -.200, .722, .036), ("ANTI-ICE", -.130, .722, .024), ("MASTER", -.190, .612, .024),
                          ("HOOK", -.112, .612, .016), ("DISPLAY", .074, .636, .024), ("FUEL FLOW", .200, .7335, .030), ("OIL", .262, .7335, .010),
                          ("HYD", .200, .6715, .013), ("CABIN", .262, .6715, .018)):
        label(text, on(y, h), w, right, up)
    label("BRIGHT", on(-.040, .845), .017, right, up, islands=("upfront",))
    label("VOLUME", on(.040, .845), .018, right, up, islands=("upfront",))
    # Read-out above the keypad.
    y, h = p[:, 1], (p - cockpit.PANEL_FOOT) @ up
    face = r.of_island("upfront")
    centre = (on(0, .976) - cockpit.PANEL_FOOT) @ up
    window = face & (np.abs(y) < .047) & (np.abs(h - centre) < .0125)
    coat.mix(window, rgb("#06120D"), 1, rough=.12)
    coat.decal(text_image("CP 118.60   109.90", 90, "B612Mono-Regular"), on(0, .976), right, up, .084, ("upfront",), depth=.05, tint=rgb("#68E59A"), light=1.0)
    # Consoles: outlined groups with titles, lines between them.
    for n, side in (("R", 1), ("L", -1)):
        top = r.of_island(f"console{n}")
        for front, length, title, _ in cockpit.CONSOLE_PANELS[n]:
            c = np.array([front - .012, side * .335, cockpit.CONSOLE_H])
            label(title, c, .0075 * len(title), right, fwd, islands=(f"console{n}",))
            x = p[:, 0]
            frame = top & (np.abs(np.abs(x - (front - length / 2)) - (length / 2 - .004)) < .0012) & (np.abs(y) < .43) & (np.abs(y) > .245)
            frame |= top & (np.abs(x - (front - length / 2)) < length / 2 - .004) & (np.abs(np.abs(np.abs(y) - .3375) - .0925) < .0012)
            coat.mix(frame, white, .45)
            label("ON        OFF", c + [-.036, 0, 0], .11, right, fwd, islands=(f"console{n}",), light=.2, tint=rgb("#A8AEB1"))
    # Instrument faces.
    for name in np.unique(np.array(arrays.islands)):
        if not name.startswith("dial"):
            continue
        a = r.of_island(name)
        c = (p[a].max(axis=0) + p[a].min(axis=0)) / 2
        u, v = p[a][:, 1] - c[1], (p[a] - c) @ up
        rad, ang = np.hypot(u, v), np.degrees(np.arctan2(u, v))
        ticks = (rad > .0165) & (rad < .0205) & (np.abs((ang + 7.5) % 15 - 7.5) < 1.6) & (np.abs(ang) < 140)
        big_t = (rad > .0145) & (rad < .0205) & (np.abs((ang + 22.5) % 45 - 22.5) < 2.2) & (np.abs(ang) < 140)
        green = (rad > .0207) & (rad < .0220) & (ang > -40) & (ang < 90)
        needle = (np.abs(u * math.cos(.5) - v * math.sin(.5)) < .0011) & (u * math.sin(.5) + v * math.cos(.5) > -.003) & (rad < .0165)
        idx = np.nonzero(a)[0]
        for m, col in ((ticks | big_t, white), (green, rgb("#4FB36B")), (needle, white)):
            w = np.zeros(len(p), np.float32)
            w[idx[m]] = 1
            coat.mix(w, col)
            coat.light[idx[m]] = col * .35
    # Yellow and black on the ejection handle, a cyan band and the badge on the helmet.
    a = r.of_material("handle")
    coat.mix(a & ((np.arctan2(p[:, 1], p[:, 2] - .47) * 5) % 2 < 1), rgb("#151515"), 1)
    a = r.of_island("helmet")
    coat.mix(a & (np.abs(p[:, 1]) < .011), CYAN, .9)
    for side in (1, -1):
        coat.decal(lantern(256), (3.72, .13 * side, 1.27), np.array([1.0 * side, 0, 0]), (0, 0, 1), .085, ("helmet",), tint=INK, depth=.08, opacity=.85)
        coat.decal(insignia(256), (3.55, .36 * side, .80), np.array([1.0 * side, 0, 0]), (0, 0, 1), .06, (f"arm{side}",), tint=INK, depth=.08, opacity=.8)
    cloth = r.of_material("suit", "vest", "cushion", "strap", "glove")
    weave = np.sin(p[:, 0] * 2300) * np.sin(p[:, 1] * 2300 + p[:, 2] * 2300)
    coat.color *= (1 + .05 * big + .03 * small)[:, None]
    coat.color[cloth] *= (1 + .10 * big + .06 * weave)[cloth][:, None]
    coat.rough = np.clip(coat.rough + .05 * big + .05 * small, .04, 1)
    # Bare edges where hands and boots pass.
    ao = occlusion[r.mask]
    worn = np.clip((ao - .93) * 14, 0, 1) * np.clip(small * 1.4 + big * .6 - .2, 0, 1)
    coat.mix(np.where(r.of_material("panel", "tub", "bezel", "seat"), worn, 0), rgb("#8B9093"), .16, rough=.45)
    crumple = r.image(np.where(cloth, big * 1.2 + small * .5, small * .10))
    coat.height = crumple
    return coat, ao
