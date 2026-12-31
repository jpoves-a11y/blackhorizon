"""How people sit, stand, look and hold things. Lengths in metres, angles in degrees.

Someone at rest stands on the origin and looks towards -y; their left hand is at +x. A pose is what `Person.pose` takes:
turns of bones, the place of the whole body, where the wrists are, and how the hands are held.
"""

import numpy as np

from body import about, between, rotation, unit


def ease(x, a=0.0, b=1.0):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# How far the joints of the fingers bend, from the palm to the tip; a hand at rest is already a little bent.
# For each hand: thumb, forefinger, middle finger, ring finger, little finger.
HANDS = {
    "rest": [(0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0)],
    "loose": [(22, 12, 10), (12, 16, 10), (15, 20, 12), (18, 23, 14), (22, 25, 16)],
    "open": [(-14, -8, 0), (-14, -18, -14), (-16, -18, -14), (-14, -18, -14), (-10, -16, -12)],
    "flat": [(4, -4, 0), (-16, -22, -18), (-18, -22, -18), (-16, -22, -18), (-12, -20, -16)],
    "cup": [(6, 6, 8), (10, 12, 10), (12, 14, 10), (14, 16, 12), (14, 18, 12)],
    "grip": [(18, 22, 24), (42, 48, 28), (44, 50, 30), (46, 52, 32), (48, 52, 32)],
    "thin": [(20, 26, 30), (56, 66, 40), (60, 68, 42), (62, 70, 44), (62, 70, 44)],
    "fist": [(26, 38, 40), (66, 78, 52), (68, 80, 54), (68, 80, 54), (66, 78, 52)],
    "pinch": [(20, 16, 16), (36, 30, 14), (48, 44, 26), (54, 56, 34), (54, 58, 36)],
    "pen": [(22, 18, 14), (34, 24, 8), (44, 38, 22), (58, 62, 40), (60, 66, 42)],
    "tray": [(4, 0, 0), (-10, -8, -6), (-10, -8, -6), (-8, -7, -6), (-5, -5, -5)],
    "key": [(8, 4, 0), (56, 58, 26), (60, 68, 38), (62, 72, 44), (60, 70, 44)],
    "point": [(22, 30, 34), (-8, -14, -10), (60, 72, 46), (64, 76, 50), (64, 76, 50)],
}


class Hand:
    """Directions of a hand at rest: along the fingers, out of the palm, and how it has to turn to point elsewhere."""

    def __init__(self, person, side):
        b = person.body
        at = lambda n: b.head[b.index[f"{n}.{side}"]]
        self.body, self.side = b, side
        self.wrist = at("wrist")
        self.along = unit(at("finger3-1") - self.wrist)
        across = at("finger5-1") - at("finger2-1")
        self.across = unit(across - self.along * (across @ self.along))
        n = np.cross(self.along, self.across)
        curl = b.tail[b.index[f"finger3-3.{side}"]] - at("finger3-1")
        self.palm = n if n @ curl > 0 else -n
        thumb = unit(at("finger1-3") - at("finger1-1"))
        self.thumb = unit(np.cross(thumb, self.across + .55 * self.palm))
        self.knuckle = np.cross(self.along, self.palm)
        self.closed, self.axis = {}, {}

    def turn(self, to, palm):
        """The matrix that lets the fingers point to `to` and the palm look to `palm`."""
        to = unit(np.asarray(to, float))
        palm = np.asarray(palm, float)
        palm = unit(palm - to * (palm @ to))
        frame = lambda a, p: np.stack((a, p, np.cross(a, p)), axis=1)
        return frame(to, palm) @ frame(self.along, self.palm).T

    def bend(self, how, much=1.0, spread=0.0):
        """Turns for the joints of the fingers; `how` is a name of HANDS, or two names and how far from one to the other."""
        if isinstance(how, tuple):
            a, b, t = how
            angles = np.array(HANDS[a], float) * (1 - t) + np.array(HANDS[b], float) * t
        else:
            angles = np.array(HANDS[how], float)
        out = {}
        for f in range(5):
            for j in range(3):
                axis = self.thumb if f == 0 else self.knuckle
                m = about(axis, angles[f, j] * much)
                if j == 0 and f > 0 and spread:
                    m = about(self.palm, (f - 2.5) * -spread * np.sign(np.cross(self.palm, self.along) @ self.across)) @ m
                out[f"finger{f + 1}-{j + 1}.{self.side}"] = m
        return out

    def _tip(self, finger, ways):
        """The pad of a finger whose joints are turned by three matrices: its place, where it looks, and where the finger points."""
        b, last = self.body, np.eye(3)
        bones = [b.index[f"finger{finger}-{j}.{self.side}"] for j in (1, 2, 3)]
        place = b.head[bones[0]]
        for j, i in enumerate(bones):
            last = last @ ways[j]
            place = place + last @ ((b.tail[i] if j == 2 else b.head[bones[j + 1]]) - b.head[i])
        d = unit(b.tail[bones[2]] - b.head[bones[2]])
        looks = unit(np.cross(self.thumb if finger == 1 else self.knuckle, d))
        size = np.linalg.norm(b.head[b.index[f"finger3-1.{self.side}"]] - self.wrist) / .095
        back, thick = (.009, .0085) if finger == 1 else (.007, .0068)
        return place - last @ d * back * size + last @ looks * thick * size, last @ looks, last @ d

    def close(self, how="pinch", much=1.0, gap=.006, finger=2):
        """
        Like `bend`, but the thumb and a finger meet, only as far from each other as something is thick that is held there.
        Gives the turns, the middle between the two pads as seen from the wrist of a hand at rest, and what is left between them.
        """
        from scipy.optimize import least_squares
        key = (how, round(float(much), 3), round(float(gap), 4), finger)
        if key not in self.closed and how == "tray":
            return self._lay(key, much, gap)
        if key not in self.closed and how == "key":
            return self._side(key, much, gap)
        if key not in self.closed:
            b = self.body
            angles = np.array(HANDS[how], float) * much
            i = b.index[f"finger1-1.{self.side}"]
            d = unit(b.tail[i] - b.head[i])
            aside = unit(np.cross(d, self.thumb))
            thumb = lambda x: [about(self.thumb, x[0]) @ about(aside, x[1]) @ about(d, x[2]), about(self.thumb, x[3]), about(self.thumb, x[4])]
            other = lambda x: [about(self.palm, x[8]) @ about(self.knuckle, x[5]), about(self.knuckle, x[6]), about(self.knuckle, x[7])]
            first = np.array([angles[0, 0], 0, 0, angles[0, 1], angles[0, 2], *angles[finger - 1], 0])
            low, high = np.array([-32, -40, -50, -10, -14, -20, -4, -4, -8.0]), np.array([60, 40, 50, 60, 62, 78, 84, 52, 8.0])

            def off(x):
                (p, sees, _), (q, looks, _) = self._tip(1, thumb(x)), self._tip(finger, other(x))
                return np.concatenate(((p - q - looks * gap) / .0012, (sees + looks) * 1.3, (x - first) / (55, 40, 45, 60, 50, 45, 45, 45, 8)))
            x = least_squares(off, np.clip(first, low + 1, high - 1), bounds=(low, high), diff_step=1e-3).x
            turns = {}
            for f in range(5):                      # the fingers beside it bend with it
                more = (x[5:8] - first[5:8]) * (.75 if f == finger else .5)
                for j in range(3):
                    turns[f"finger{f + 1}-{j + 1}.{self.side}"] = about(self.knuckle, angles[f, j] + more[j])
            for f, ways in ((1, thumb(x)), (finger, other(x))):
                for j, m in enumerate(ways):
                    turns[f"finger{f}-{j + 1}.{self.side}"] = m
            p, q = self._tip(1, thumb(x))[0], self._tip(finger, other(x))[0]
            self.closed[key] = (turns, (p + q) / 2 - self.wrist, float(np.linalg.norm(p - q)))
            self.axis[key] = unit(p - q)
        return self.closed[key]

    def _side(self, key, much, gap):
        """The hand of somebody who turns a key: a fist, and the thumb presses against the side of the forefinger."""
        b = self.body
        turns = self.bend("key", much)
        bones = [b.index[f"finger2-{j}.{self.side}"] for j in (1, 2, 3)]
        last, place = turns[f"finger2-1.{self.side}"], b.head[bones[0]]
        place = place + last @ (b.head[bones[1]] - b.head[bones[0]])
        bone = last @ turns[f"finger2-2.{self.side}"] @ (b.head[bones[2]] - b.head[bones[1]])
        size = np.linalg.norm(b.head[b.index[f"finger3-1.{self.side}"]] - self.wrist) / .095
        looks = -self.across - unit(bone) * (-self.across @ unit(bone))
        return self._press(key, turns, place + bone * .55 + unit(looks) * .0082 * size, unit(looks), gap)

    def _lay(self, key, much, gap):
        """The hand of somebody who carries a plate: the fingers lie flat under it, and the thumb comes down on them."""
        b = self.body
        turns = self.bend("tray", much)
        bones = [b.index[f"finger2-{j}.{self.side}"] for j in (1, 2, 3)]
        last, place = np.eye(3), b.head[bones[0]]
        for j in (0, 1):
            last = last @ turns[f"finger2-{j + 1}.{self.side}"]
            bone = last @ (b.head[bones[j + 1]] - b.head[bones[j]])
            place = place + bone * (1 if j == 0 else .55)
        size = np.linalg.norm(b.head[b.index[f"finger3-1.{self.side}"]] - self.wrist) / .095
        looks = unit(np.cross(last @ self.knuckle, unit(bone)))
        return self._press(key, turns, place + looks * .0078 * size, looks, gap)

    def _press(self, key, turns, q, looks, gap):
        """Brings the thumb to a place of the hand from the side to which it `looks`, up to `gap`."""
        from scipy.optimize import least_squares
        b = self.body
        i = b.index[f"finger1-1.{self.side}"]
        d = unit(b.tail[i] - b.head[i])
        aside = unit(np.cross(d, self.thumb))
        ways = lambda x: [about(self.thumb, x[0]) @ about(aside, x[1]) @ about(d, x[2]), about(self.thumb, x[3]), about(self.thumb, x[4])]
        first = np.array([12, 0, 0, 10, 14.0])

        def off(x):
            p, sees, _ = self._tip(1, ways(x))
            return np.concatenate(((p - q - looks * gap) / .0012, (sees + looks) * 1.3, (x - first) / (45, 40, 45, 50, 45)))
        x = least_squares(off, first, bounds=([-32, -40, -50, -14, -20], [64, 40, 50, 62, 66]), diff_step=1e-3).x
        for j, m in enumerate(ways(x)):
            turns[f"finger1-{j + 1}.{self.side}"] = m
        p = self._tip(1, ways(x))[0]
        self.closed[key] = (turns, (p + q) / 2 - self.wrist, float(np.linalg.norm(p - q)))
        self.axis[key] = looks
        return self.closed[key]

    def wrap(self, radius=.013, thumb=.9, open=0.0):
        """
        Closes the hand round a bar that lies across the palm: every joint bends until its bone touches the bar, and the
        thumb goes round the other way. `thumb` is how far it goes (0 along the bar, 1 across the fingers), `open` straightens
        all of them a little. Gives the turns and the middle of the bar as seen from the wrist.
        """
        from scipy.optimize import least_squares
        key = ("wrap", round(radius, 4), round(thumb, 2), round(float(open), 3))
        if key in self.closed:
            return self.closed[key]
        b = self.body
        at = lambda n: b.index[f"{n}.{self.side}"]
        size = np.linalg.norm(b.head[at("finger3-1")] - self.wrist) / .095
        flesh = np.array((.0105, .0088, .0072)) * size
        across = unit(b.head[at("finger5-1")] - b.head[at("finger2-1")])       # the bar lies as the knuckles lie
        base = (b.head[at("finger3-1")] + b.head[at("finger4-1")]) / 2
        axis = base + self.along * .010 * size + self.palm * (radius + flesh[0])
        flat = lambda v: v - across * (np.asarray(v) @ across)[..., None]
        turns = {}
        for f in range(2, 6):
            bones = [at(f"finger{f}-{j}") for j in (1, 2, 3)]
            last, place = np.eye(3), b.head[bones[0]]
            for j, i in enumerate(bones):
                bone = (b.tail[i] if j == 2 else b.head[bones[j + 1]]) - b.head[i]
                best = 0.0
                for angle in np.arange(-14, (92, 104, 72)[j], 2.0):
                    m = last @ about(self.knuckle, angle)
                    way = place + np.linspace(.15, 1, 8)[:, None] * (m @ bone)
                    if np.linalg.norm(flat(way - axis), axis=1).min() < radius + flesh[j] - .0006 and angle > (-14 if j == 0 else 0):
                        break
                    best = angle
                best = best * (1 - open) - 4 * open
                turns[f"finger{f}-{j + 1}.{self.side}"] = about(self.knuckle, best)
                last = last @ about(self.knuckle, best)
                place = place + last @ bone
        i = at("finger1-1")
        d = unit(b.tail[i] - b.head[i])
        aside = unit(np.cross(d, self.thumb))
        ways = lambda x: [about(self.thumb, x[0]) @ about(aside, x[1]) @ about(d, x[2]), about(self.thumb, x[3]), about(self.thumb, x[4])]
        fore = (b.head[at("finger2-1")] - axis) @ across
        front = unit(self.palm * (.55 + .45 * thumb) - self.along * (.75 - .45 * thumb))
        more = flesh[1] * 1.7 * ease(thumb, .5, .9)                    # it lies on the fingers, not in them
        goal = axis + across * (fore - (.030 - .034 * thumb) * size) + front * (radius + more)
        low, high = np.array([-32, -40, -50, -14, -20.0]), np.array([64, 40, 50, 66, 70])
        first = np.array([18, 0, 0, 20, 22.0])

        def off(x):
            q, sees, _ = self._tip(1, ways(x))
            return np.concatenate(((q - goal) / .0025, (sees + front) * 1.2, (x - first) / (45, 35, 40, 50, 50)))
        x = least_squares(off, first, bounds=(low, high), diff_step=1e-3).x
        for j, m in enumerate(ways(x * (1 - open) + first * .3 * open)):
            turns[f"finger1-{j + 1}.{self.side}"] = m
        self.closed[key], self.axis[key] = (turns, axis - self.wrist, 0.0), -across
        return self.closed[key]


class Act:
    """A pose that is put together step by step, and then handed to somebody: `Act(voss).sit(...).look(...).do()`."""

    def __init__(self, person, face=None, gaze=(0, 0)):
        self.p, self.face, self.gaze = person, dict(face or {}), gaze
        self.turns, self.root = {}, (np.eye(3), np.zeros(3))
        self.reach, self.hold = {}, {}
        for s, k in (("L", 1), ("R", -1)):
            self.turns[f"clavicle.{s}"] = rotation(y=k * 5)
            self.turns[f"upperarm01.{s}"] = rotation(y=k * 33, x=6)

    def _hand(self, side):
        hands = self.p.__dict__.setdefault("hands", {})
        if side not in hands:
            hands[side] = Hand(self.p, side)
        return hands[side]

    def stand(self, at=(0, 0), turn=0.0, floor=0.0):
        self.root = (rotation(z=turn), np.array((at[0], at[1], floor), float))
        return self

    def sit(self, at=(0, 0), turn=0.0, seat=.46, knees=0.0, apart=4.0):
        b = self.p.body
        hip = b.head[b.index["upperleg01.L"]]
        whole = rotation(z=turn)
        self.root = (whole, np.array((at[0], at[1], seat + .085 - hip[2]), float) - whole @ np.array((0, hip[1], 0)))
        for s, k in (("L", 1), ("R", -1)):
            self.turns[f"upperleg01.{s}"] = rotation(x=-84, z=k * apart)
            self.turns[f"lowerleg01.{s}"] = rotation(x=84 + knees)
        return self

    def lean(self, forward=0.0, side=0.0, turn=0.0):
        """Bends the back; positive is forward and to the person's left."""
        for n in ("spine04", "spine03", "spine02"):
            self.turns[n] = rotation(x=forward / 3, y=side / 3, z=turn / 3)
        return self

    def nod(self, x=0.0, y=0.0, z=0.0):
        """Turns the head by angles: down, to a shoulder, to the person's left."""
        self.turns["neck02"] = rotation(x=x * .35, y=y * .4, z=z * .35)
        self.turns["head"] = rotation(x=x * .65, y=y * .6, z=z * .65)
        return self

    def look(self, at, eyes=.3, tilt=0.0, limit=62):
        """Turns the head to a place, and the eyes the rest of the way."""
        b = self.p.body
        turn, place = b.matrices(self.turns, self.root)
        h = b.index["head"]
        d = turn[b.index["spine01"]].T @ (np.asarray(at, float) - (turn[h] @ (self.p.mid - b.head[h]) + place[h]))
        yaw, pitch = np.degrees(np.arctan2(d[0], -d[1])), -np.degrees(np.arcsin(d[2] / np.linalg.norm(d)))
        far = np.clip(yaw, -limit, limit)
        up = np.clip(-pitch * eyes, -24, 7)          # looking up is done with the head: eyes that roll up look dead
        self.gaze = (np.clip(yaw - far * (1 - eyes), -30, 30), up)
        return self.nod(pitch + up if up == 7 else pitch * (1 - eyes), tilt, far * (1 - eyes))

    def hand(self, side, wrist, to, palm, how="rest", elbow=None, much=1.0, spread=0.0):
        """Puts a hand somewhere: the place of the wrist, where the fingers point, where the palm looks, what they do."""
        h, whole = self._hand(side), self.root[0]
        k = 1 if side == "L" else -1
        self.reach[side] = (np.asarray(wrist, float), whole @ np.array((k * .55, .25, -.8)) if elbow is None else np.asarray(elbow, float))
        self.hold[side] = h.turn(to, palm)
        self.turns.update(h.bend(how, much, spread))
        return self

    def between(self, side, point, to, palm, how="pinch", elbow=None, much=1.0, deep=0.0, gap=.006, finger=2):
        """Puts a hand so that the thing at `point`, which is `gap` thick, is held between the thumb and the forefinger."""
        h = self._hand(side)
        self.hand(side, point, to, palm, how, elbow, much)
        turns, middle, _ = h.close(how, much, gap, finger)
        self.turns.update(turns)
        goal, elbow = self.reach[side]
        self.reach[side] = (np.asarray(point, float) - self.hold[side] @ (middle + h.along * deep), elbow)
        return self

    def take(self, side, point, axis, towards, gap=.006, much=.8, elbow=None, how="pinch", finger=2, deep=0.0):
        """
        Lets thumb and finger hold a thing at `point`. `axis` is the direction in which it is thin (`gap`), from the finger to
        the thumb; `towards` is where the hand comes along, as far as the axis allows.
        """
        h = self._hand(side)
        turns, middle, _ = h.close(how, much, gap, finger)
        key = (how, round(float(much), 3), round(float(gap), 4), finger)
        self._bring(side, point, middle + h.along * deep, (h.axis[key], h.along), (axis, towards), elbow)
        self.turns.update(turns)
        return self

    def touch(self, side, point, to, palm, how="point", elbow=None, much=1.0, finger=2):
        """Lays the pad of a finger on `point`; `to` and `palm` as in `hand`."""
        self.hand(side, point, to, palm, how, elbow, much)
        h = self._hand(side)
        pad = h._tip(finger, [self.turns[f"finger{finger}-{j}.{side}"] for j in (1, 2, 3)])[0] - h.wrist
        self.reach[side] = (np.asarray(point, float) - self.hold[side] @ pad, self.reach[side][1])
        return self

    def dish(self, side, middle, away, gap=.009, elbow=None, r=.117, high=.019):
        """Holds a plate whose middle is at `middle` by the rim, on the side that `away` points to: the fingers slope with its underside."""
        away = unit(np.array((away[0], away[1], 0.0)))
        return self.take(side, np.asarray(middle, float) + away * r + (0, 0, high), (-away[0] * .27, -away[1] * .27, 1), -away - (0, 0, .28), gap, 1.0, elbow, "tray")

    def grip(self, side, point, axis, towards, radius=.013, elbow=None, thumb=.9, open=0.0):
        """
        Closes a hand round a bar at `point`. `axis` is the direction of the bar, from the little finger to the forefinger;
        `towards` is where the open hand would point.
        """
        h = self._hand(side)
        turns, middle, _ = h.wrap(radius, thumb, open)
        self._bring(side, point, middle, (h.axis["wrap", round(radius, 4), round(thumb, 2), round(float(open), 3)], h.along), (axis, towards), elbow)
        self.turns.update(turns)
        return self

    def pen(self, side, tip, to, palm, high=.034, much=.82, thick=.010, elbow=None):
        """
        Lets a hand write: thumb and finger hold a pen `high` above its tip, and it leans on the root of the forefinger.
        Gives the direction in which the pen stands.
        """
        h, b = self._hand(side), self.p.body
        self.hand(side, tip, to, palm, "pen", elbow, much)
        turns, middle, _ = h.close("pen", much, thick)
        self.turns.update(turns)
        at = lambda n: b.head[b.index[f"{n}.{side}"]] - h.wrist
        web = at("finger2-1") * .62 + at("finger1-2") * .38 - h.palm * .004 + unit(at("finger1-2") - at("finger2-1")) * .012
        m = self.hold[side]
        lean = m @ unit(web - middle)
        self.reach[side] = (np.asarray(tip, float) + lean * high - m @ middle, self.reach[side][1])
        return lean

    def mix(self, other, v):
        """Goes over into another pose of the same person: `v` is 0 for this one, 1 for the other. Whatever only one of them says stays."""
        from scipy.spatial.transform import Rotation, Slerp
        v = float(np.clip(v, 0, 1))
        turn = lambda a, b: Slerp([0, 1], Rotation.from_matrix(np.stack((a, b))))(v).as_matrix()
        for n, m in other.turns.items():
            self.turns[n] = turn(self.turns.get(n, np.eye(3)), m)
        for s, (w, e) in other.reach.items():
            if s in self.reach:
                w0, e0 = self.reach[s]
                self.reach[s] = (w0 * (1 - v) + w * v, unit(e0) * (1 - v) + unit(e) * v)
                self.hold[s] = turn(self.hold[s], other.hold[s])
            else:
                self.reach[s], self.hold[s] = (w, e), other.hold[s]
        self.root = (turn(self.root[0], other.root[0]), self.root[1] * (1 - v) + other.root[1] * v)
        self.gaze = tuple(np.array(self.gaze, float) * (1 - v) + np.array(other.gaze, float) * v)
        return self

    def _bring(self, side, point, middle, own, goal, elbow):
        """Turns and moves a hand so that its own two directions become those of the world, the first of them exactly."""
        def frame(a, b):
            a, b = unit(np.asarray(a, float)), np.asarray(b, float)
            b = unit(b - a * (b @ a))
            return np.stack((a, b, np.cross(a, b)), axis=1)
        m = frame(*goal) @ frame(*own).T
        k = 1 if side == "L" else -1
        self.hold[side] = m
        self.reach[side] = (np.asarray(point, float) - m @ middle, self.root[0] @ np.array((k * .55, .25, -.8)) if elbow is None else np.asarray(elbow, float))

    def around(self, side, point, to, palm, how="grip", elbow=None, much=1.0, deep=0.0):
        """Puts a hand round something thick whose middle is at `point`."""
        self.hand(side, point, to, palm, how, elbow, much)
        return self._shift(side, point, self._hand(side), ("finger1-2", "finger3-2", "finger3-3", "metacarpal2"), deep)

    def _shift(self, side, point, h, names, deep):
        b = self.p.body
        turn, place = b.matrices({k: v for k, v in self.turns.items() if k.endswith("." + side) and "finger" in k})
        w = b.index[f"wrist.{side}"]
        tips = np.array([turn[b.index[f"{n}.{side}"]] @ (b.tail[b.index[f"{n}.{side}"]] - b.head[b.index[f"{n}.{side}"]]) + place[b.index[f"{n}.{side}"]] for n in names])
        middle = tips.mean(axis=0) - b.head[w] + h.along * deep
        goal, elbow = self.reach[side]
        self.reach[side] = (np.asarray(point, float) - self.hold[side] @ middle, elbow)
        return self

    def aim(self, side, finger, *ways):
        """Lets the bones of one finger (1 is the thumb) point to these directions of the world, from the palm to the tip."""
        b, last = self.p.body, self.hold[side]
        for j, way in enumerate(ways):
            n = f"finger{finger}-{j + 1}.{side}"
            i = b.index[n]
            now = between(last @ unit(b.tail[i] - b.head[i]), unit(np.asarray(way, float))) @ last
            self.turns[n] = last.T @ now
            last = now
        return self

    def rest(self, side, on, out=.16, ahead=.30, palm=(0, 0, -1), how="rest"):
        """Lays a forearm on something as high as `on`, before the person: the lowest point of the hand touches it."""
        whole, off = self.root
        k = 1 if side == "L" else -1
        way, elbow = whole @ np.array((-k * .55, -.8, -.02)), whole @ np.array((k * .9, .3, -.25))
        p = whole @ np.array((k * out, -ahead, 0)) + off * (1, 1, 0)
        self.hand(side, p + (0, 0, on), way, palm, how, elbow)
        b, wrist, turn = self.p.body, np.asarray(self.reach[side][0], float), self.hold[side]
        low = np.inf
        for j in range(1, 6):                                       # every joint and tip, with the flesh round it
            at, last = b.head[b.index[f"finger{j}-1.{side}"]], np.eye(3)
            for i in (1, 2, 3):
                m = b.index[f"finger{j}-{i}.{side}"]
                last = last @ self.turns.get(f"finger{j}-{i}.{side}", np.eye(3))
                end = b.head[b.index[f"finger{j}-{i + 1}.{side}"]] if i < 3 else b.tail[m]
                low = min(low, (wrist + turn @ (at - b.head[b.index[f"wrist.{side}"]]))[2] - (.011 if i == 1 else .009))
                at = at + last @ (end - b.head[m])
            low = min(low, (wrist + turn @ (at - b.head[b.index[f"wrist.{side}"]]))[2] - .006)
        low = min(low, wrist[2] - .026)
        return self.hand(side, p + (0, 0, 2 * on - low), way, palm, how, elbow)

    def hang(self, side, out=.05, ahead=.05):
        """Lets an arm hang down, whatever the back does, with the hand at the thigh. Arms that have nothing to do hang by themselves."""
        b, whole = self.p.body, self.root[0]
        k = 1 if side == "L" else -1
        a, e, w = (b.index[f"{n}.{side}"] for n in ("upperarm01", "lowerarm01", "wrist"))
        long = np.linalg.norm(b.head[e] - b.head[a]) + np.linalg.norm(b.head[w] - b.head[e])
        aside, front = whole @ np.array((k, 0, 0)), whole @ np.array((0, -1.0, 0))
        shoulder = b.matrices(self.turns, self.root)[1][a]
        self.hand(side, shoulder + aside * out + front * ahead - (0, 0, long * .985), front * .16 - aside * .05 - (0, 0, 1), -aside - front * .22, "loose", aside * .4 - front, .85, -9)
        return self

    def do(self):
        for side in "LR":
            if side not in self.reach:
                self.hang(side)
        self.p.pose(face=self.face, turns=self.turns, root=self.root, reach=self.reach, gaze=self.gaze, hold=self.hold)
        return self.p
