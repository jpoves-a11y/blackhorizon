"""The sounds of the story: of its pages, of the radio, of the films and of the places they show. Needs numpy, and ffmpeg.

    python3 tools/audio/build_scenes.py [name …]

Everything here is synthesised and so a placeholder: a recording under the same name in Assets/BlackHorizon/Audio/Story takes
its place. What is to be heard in a film, and when, stands in tools/art/story/sounds.py.

    Page…   a chapter begins, somebody is introduced, something is learned
    Air…    a place, as a loop: a kitchen, rain on a roof, a washing machine. Quiet, because people talk over it
    others  single things: a match, a plate, a key
"""

import subprocess
import sys

import numpy as np

import build_songs as band_room
import build_sounds as kit
from build_sounds import RATE, TAU, band, bell, clack, decay, filtered, glide, noise, outdoors, put, rush, save, sway, time, tone
from build_songs import OUT, bow, drum, string

blank = lambda s: np.zeros(int(s * RATE))
hump = lambda t, at, wide: np.exp(-((t - at) / wide) ** 2)
any_ = lambda low, high: kit.rng.uniform(low, high)


def ring(partials, s, attack=.0006):
    """Something hard that has been struck: (hertz, loudness, half-life)."""
    return sum(g * np.sin(TAU * f * time(s) + f) * decay(s, h, attack) for f, g, h in partials)


def springs(a, wet=.5, s=1.5):
    """The echo of a guitar amplifier, for a sound that does not go round."""
    desk = band_room.Desk(60, a.size / RATE + s)
    whole = np.zeros((1, desk.n))
    whole[0, : a.size] = a
    out = whole[0] + desk.spring(whole, 1.4).mean(axis=0) * wet
    return out * np.clip((desk.n - np.arange(desk.n)) / RATE / .4, 0, 1)


def twang(notes, s, bright=1.05, apart=.012, drive=1.8, wet=.6, bend=0.0):
    a = blank(s)
    for i, m in enumerate(notes):
        put(a, string(m, s - .1, bright, bend), apart * i)
    a = np.tanh(a * drive)
    return springs(filtered(a, band(95, 4200, 12, 18)), wet)


# --- Pages ---------------------------------------------------------------------------------------------------------------

def page_title():
    """The name of the game: one chord, as loud as a guitar can."""
    a = twang((40, 47, 52, 55, 59, 64), 3.0, wet=.7)
    put(a, drum("tom"), 0, .9)
    return put(a, drum("crash"), 0, .5)


def page_card():
    """A chapter: two strokes, and a string that is let go."""
    a = twang((28 + 12, 40), 1.1, .9, .09, wet=.5, bend=1)
    put(a, drum("kick"), 0, .9)
    return put(a, drum("rim"), .09, .8)


def page_meet():
    """The picture stands still: a shutter, and a chord with a splinter in it."""
    a = twang((40, 52, 56, 62, 67), 1.2, 1.1, .008, 2.2, .55)
    return put(a, photo(), 0, .7)


def page_proof():
    """Something is put down in writing: paper, three keys, and the bell at the end of the line."""
    a = blank(1.5)
    put(a, paper(.35), 0, .35)
    for at in (.26, .36, .50):
        put(a, clack(any_(330, 420), .09), at, .8)
    return put(a, bell(2093, .9, .16), .64, .28)


def page_remember():
    """Somebody will not forget this."""
    a = blank(2.2)
    put(a, band_room.bars(71, 1.8), 0, .7)
    return put(a, band_room.bars(78, 1.9), .22, .6)


def page_dark():
    """Under the floor something moves."""
    s = 2.8
    a = np.stack([bow(m, s, 1.3).mean(axis=0) for m in (28, 34, 40, 41)]).sum(axis=0)
    a = a / np.abs(a).max() + .5 * noise(s, (1.0, band(30, 90, 18, 18))) * .3 * hump(time(s), .5, .6)
    return put(a, drum("tom"), .02, .9)


# --- Radio and radar -------------------------------------------------------------------------------------------------------

def radio():
    """Somebody presses a button before they speak."""
    a = noise(.26, (1.0, band(650, 2900, 24, 24))) * decay(.26, .06, .002) * .45
    return put(a, clack(420, .06), 0, .5)


def vanished():
    """One echo less."""
    a = blank(.9)
    for k, at in enumerate((0, .16, .32)):
        t = time(.11)
        put(a, np.sin(TAU * (980 - 210 * k) * t) * np.sin(np.pi * t / .11) ** .7, at, .8 - .22 * k)
    return put(a, noise(.45, (1.0, band(500, 2400, 12, 12))) * decay(.45, .08, .02), .42, .10)


def photo():
    """A shutter, and the film goes on by one picture."""
    a = blank(.42)
    put(a, clack(610, .05), 0, .9)
    put(a, clack(430, .05), .055, .8)
    t = time(.20)
    return put(a, np.sin(TAU * np.cumsum(150 + 260 * t / .2) / RATE) ** 3 * np.sin(np.pi * t / .2) * .35 + .05 * noise(.20, (1.0, band(1500, 5000))), .13)


def signal():
    """It is still there, and it says so."""
    a = blank(1.3)
    for at, loud in ((0, 1.0), (.42, .30), (.84, .10)):
        put(a, np.sin(TAU * 1244.5 * time(.42)) * decay(.42, .075, .004), at, loud)
    return a


# --- Things ----------------------------------------------------------------------------------------------------------------

def paper(s=.55):
    t = time(s)
    crackle = np.maximum(noise(s, (1.0, band(1800, 8500, 9, 12))) * (1 + 1.2 * np.maximum(noise(s, (1.0, band(5, 40))), 0)) - 1.0, 0)
    return (crackle + .22 * noise(s, (1.0, band(900, 6000, 9, 12)))) * np.sin(np.pi * np.clip(t / s, 0, 1)) ** .6


def box(opens):
    """The little drawer of a matchbox."""
    a, t = blank(.34), time(.20)
    slide = noise(.20, (1.0, band(1100, 5200, 9, 9))) * hump(t, .11 if opens else .08, .055) * (1 + .5 * noise(.20, (1.0, band(30, 160))))
    put(a, slide, 0, .5)
    return put(a, clack(520, .08), .19 if opens else .15, .35 if opens else .8)


def plate(on_another=False):
    china = [(1172, .5, .030), (2215, .8, .042), (3404, .6, .034), (4731, .4, .022), (6120, .25, .012)]
    a = blank(.7)
    put(a, ring([(f, g, h * (1.7 if on_another else 1)) for f, g, h in china], .6), 0, .8)
    put(a, clack(170, .12), 0, .45 if on_another else 1.0)
    put(a, ring([(f * 1.017, g, h) for f, g, h in china], .4), .062, .30)
    return put(a, ring([(f * .985, g, h) for f, g, h in china], .4), .105, .16)


def switch():
    a = blank(.35)
    put(a, clack(640, .06), 0, .9)
    put(a, clack(310, .08), .018, .8)
    return put(a, ring([(3120, .3, .020), (4870, .2, .014)], .2), .05, .35)


def unscrew(s=2.3):
    """Three turns of a dry thread, and then what an empty thermos has to say."""
    a = blank(s)
    for k in range(3):
        t = time(.36)
        squeak = sum(g * np.sin(TAU * np.cumsum(f * (1 + .10 * k + .16 * t)) / RATE + .8 * noise(.36, (1.0, band(30, 300)))) for f, g in ((870, .4), (1730, .3), (2610, .2)))
        put(a, (squeak * .35 + noise(.36, (1.0, band(1500, 6500, 9, 9))) * .5) * np.sin(np.pi * t / .36) ** .8, .42 * k, .5)
    t = time(.6)
    put(a, np.sin(TAU * np.cumsum(210 + 190 * np.exp(-t * 30)) / RATE) * decay(.6, .055, .002) * 1.1, 1.38)
    return put(a, noise(.6, (1.0, band(330, 460, 36, 36))) * decay(.6, .11, .01) * .45, 1.40)


def sweep(s=1.0):
    t = time(s)
    return noise(s, (1.0, band(1100, 5600, 9, 9))) * hump(t, .5, .21) * (1 + .45 * np.maximum(noise(s, (1.0, band(20, 120))), -1))


def brush(s=4.9):
    """In and out, in and out, once round the star."""
    t = time(s)
    wet = noise(s, (1.0, band(500, 3400, 9, 9))) * (.25 + np.abs(np.cos(9 * t)) ** 1.6) + .35 * noise(s, (1.0, band(2600, 7000, 9, 9))) * np.abs(np.cos(9 * t)) ** 5
    return wet * np.minimum(1, np.minimum(t, s - t) / .08)


def salting(s=2.5):
    a = blank(s)
    for k in range(7):
        put(a, noise(.12, (1.0, band(3800, 9800, 12, 12))) * hump(time(.12), .05, .026), .02 + k / 3, any_(.7, 1.0))
        put(a, ring([(2350, .3, .012), (3890, .2, .008)], .08), .05 + k / 3, .16)
    return a


def pen(s=2.35):
    """A signature: up and down, up and down."""
    t = time(s)
    strokes = np.abs(np.sin(TAU * 1.9 * t + .7 * np.sin(TAU * .6 * t))) ** 1.4
    return noise(s, (1.0, band(1900, 7000, 9, 12))) * (.18 + strokes) * (1 + .4 * noise(s, (1.0, band(60, 400)))) * np.minimum(1, np.minimum(t, s - t) / .05)


def wings(s=1.3):
    a = blank(s)
    for k in range(9):
        t = time(.13)
        put(a, noise(.13, (1.0, band(260, 1900, 9, 9))) * hump(t, .045, .024), .115 * k, (1 - k / 11) * any_(.85, 1.1))
    return a


def caw(high=1.0, s=.38):
    """A crow, in one syllable."""
    t = time(s)
    f = high * (505 + 130 * np.sin(np.pi * np.clip(t / s, 0, 1)) - 90 * t / s)
    phase = TAU * np.cumsum(f * (1 + .045 * noise(s, (1.0, band(30, 170))))) / RATE
    voice = sum(np.sin(k * phase) / k ** .35 for k in range(1, 13))
    voice = filtered(voice, lambda q: .12 + np.exp(-((q - 1250 * high) / 260) ** 2) + .8 * np.exp(-((q - 2050 * high) / 380) ** 2) + .3 * np.exp(-((q - 3300) / 600) ** 2))
    return (voice / voice.std() + .30 * noise(s, (1.0, band(900, 4200)))) * np.minimum(1, t / .025) * np.clip((s - t) / .11, 0, 1)


def frightened():
    a = blank(1.1)
    for at, high in ((0, 1.18), (.27, 1.30), (.58, 1.22)):
        put(a, caw(high, .24), at)
    return a


def fork():
    a = blank(.5)
    put(a, ring([(2760, .7, .045), (4130, .6, .055), (5890, .4, .040), (7340, .25, .022)], .45), 0, .8)
    return put(a, noise(.12, (1.0, band(1800, 6200, 9, 9))) * hump(time(.12), .05, .03), .03, .20)


def snore(s=3.4):
    """Somebody who sleeps, politely."""
    a, t = blank(s), time(1.25)
    rattle = np.maximum(np.sin(TAU * np.cumsum(27 + 3 * np.sin(TAU * .8 * t)) / RATE), 0) ** 3
    put(a, noise(1.25, (1.0, band(230, 950, 12, 12))) * (.25 + rattle) * np.sin(np.pi * t / 1.25) ** 1.4, 0, .8)
    t = time(1.5)
    return put(a, noise(1.5, (1.0, band(520, 1500, 12, 12))) * np.minimum(1, t / .12) * .5 ** (t / .35), 1.65, .30)


def drop():
    """A drop of stew, from the ceiling."""
    t = time(.25)
    a = np.sin(TAU * np.cumsum(330 + 900 * np.clip(t / .05, 0, 1) ** 2) / RATE) * decay(.25, .020, .002)
    return a + noise(.25, (1.0, band(400, 2600))) * decay(.25, .010, .0008) * .5


def ladle_flies(s=3.2):
    """It turns as it goes past, and it goes past very slowly."""
    t = time(s)
    turning = .55 + .45 * np.sin(TAU * (.6 * t + .42 * t * t / s) * 2.2)
    return rush(s, 420, 1500, .8) * np.sin(np.pi * t / s) ** 1.2 * turning


def splat():
    s = .6
    a = noise(s, (1.0, band(180, 2400, 9, 9))) * decay(s, .030, .002) + np.sin(TAU * np.cumsum(80 + 170 * np.exp(-time(s) * 40)) / RATE) * decay(s, .035, .001) * .8
    for at in (.09, .15, .26):
        put(a, drop(), at, .22)
    return a


def ladle_lands():
    a = blank(1.1)
    metal = [(521, .5, .10), (1243, .8, .12), (2188, .6, .09), (3307, .4, .06), (4720, .25, .04)]
    for at, loud in ((0, 1.0), (.19, .55), (.32, .34), (.41, .2), (.47, .12)):
        put(a, ring([(f * any_(.985, 1.015), g, h) for f, g, h in metal], .7), at, loud)
        put(a, clack(150, .1), at, loud * .5)
    return a


def knock():
    """Eleven sheets of paper meet a table with their edges."""
    return put(noise(.16, (1.0, band(700, 4200, 9, 9))) * decay(.16, .012, .0008) * .7, clack(190, .14), 0, .9)


def nail_out():
    a, t = blank(.85), time(.42)
    pull = np.maximum(np.sin(TAU * np.cumsum(38 + 160 * (t / .42) ** 2) / RATE), 0) ** 6
    put(a, filtered(pull - pull.mean(), lambda q: np.exp(-((q - 760) / 160) ** 2) + .8 * np.exp(-((q - 1490) / 260) ** 2) + .4 * np.exp(-((q - 2700) / 400) ** 2)) * np.sin(np.pi * t / .42) ** .5, 0, 5.5)
    put(a, clack(330, .1), .43, .9)
    return put(a, ring([(3480, .4, .05), (5210, .3, .04)], .3), .44, .30)


def key_drop():
    a = blank(.5)
    for at, loud in ((0, 1.0), (.07, .45), (.115, .22)):
        put(a, ring([(3910, .5, .022), (5630, .5, .026), (7890, .3, .015)], .2), at, loud * .7)
        put(a, clack(610, .05), at, loud * .6)
    return a


def key_click():
    return put(ring([(2980, .4, .016), (4420, .3, .012)], .2), clack(760, .05), 0, .9)


def wipe(s=3.0):
    """A hand goes across a table, and crumbs go before it."""
    a = noise(s, (1.0, band(380, 2600, 9, 9))) * np.sin(np.pi * time(s) / s) ** .8 * .35
    for at in np.sort(kit.rng.uniform(.2, s - .3, 46)):
        put(a, noise(.02, (1.0, band(2500, 9000))) * decay(.02, .003, .0003), at, any_(.2, .8))
    return a


def prints(lines=9, line=2.5 / 9):
    """Two needles write a page, line by line, and nobody is sitting there."""
    s = lines * line + .2
    a, t = .06 * noise(s, (1.0, band(200, 1200))), time(s)
    buzz = np.maximum(np.sin(TAU * 190 * t), 0) ** 4 * (.7 + .3 * np.sign(np.sin(TAU * 31 * t))) * (t % line < line * .70) * (t < lines * line)
    a += filtered(buzz, lambda q: np.exp(-((q - 1500) / 700) ** 2) + .5 * np.exp(-((q - 3300) / 900) ** 2)) * 4.5
    for k in range(lines):
        put(a, clack(240, .1), (k + .72) * line, .40)
        put(a, scratch(.05), (k + .80) * line, .12)
    return a * np.minimum(1, (s - t) / .15)


def scratch(s):
    t = time(s)
    return noise(s, (1.0, band(1900, 8800, 9, 9))) * (.55 + .45 * np.maximum(noise(s, (1.0, band(60, 420))), -1)) * np.sin(np.pi * t / s) ** .5


def strike():
    """It does not catch."""
    a = blank(.5)
    put(a, scratch(.17), 0, .8)
    return put(a, noise(.12, (1.0, band(3000, 9500))) * decay(.12, .018, .002), .13, .30)


def match_lit(s=1.7):
    """This time it does."""
    a, t = blank(s), time(s - .12)
    put(a, scratch(.15), 0, .75)
    flare = noise(t.size / RATE, (1.0, band(800, 7800, 6, 9)))[: t.size] * np.minimum(1, t / .03) * .5 ** (t / .17)
    put(a, flare + .8 * noise(t.size / RATE, (1.0, band(80, 420, 12, 9)))[: t.size] * np.minimum(1, t / .05) * .5 ** (t / .22), .12, .8)
    return a


def awake(s=3.4):
    """An old aircraft opens an eye."""
    t = time(s)
    a = np.sin(TAU * np.cumsum(70 + 130 * np.clip(t / 2.2, 0, 1) ** 1.5) / RATE) * .5
    a += sum(g * np.sin(TAU * np.cumsum((f0 + (f1 - f0) * np.clip(t / 2.6, 0, 1) ** 1.3)) / RATE) for f0, f1, g in ((310, 1180, .22), (623, 2370, .12), (940, 3560, .05)))
    a *= np.minimum(1, t / .5) * np.clip((s - t) / 1.1, 0, 1)
    put(a, clack(96, .3), 0, 1.3)
    return put(a, clack(150, .2), .62, .7)


def lock_turn():
    a = blank(1.3)
    for at in (0, .11, .20, .30, .43):
        put(a, clack(any_(480, 640), .06), at, .35)
    put(a, clack(92, .3), .86, 1.3)
    return put(a, clack(230, .1), .90, .6)


def chair_out(s=1.45):
    """Four wooden legs on a tiled floor."""
    a, t = blank(s + .2), time(s)
    grip = np.maximum(np.sin(TAU * np.cumsum(58 + 42 * np.sin(np.pi * t / s) + 6 * noise(s, (1.0, band(3, 20)))) / RATE), 0) ** 5
    wood = filtered(grip - grip.mean(), lambda q: np.exp(-((q - 410) / 90) ** 2) + .7 * np.exp(-((q - 930) / 170) ** 2) + .35 * np.exp(-((q - 1850) / 350) ** 2))
    put(a, (wood / wood.std() * .8 + .25 * noise(s, (1.0, band(500, 2600)))) * np.minimum(1, t / .08) * np.clip((s - t) / .25, 0, 1), 0)
    return put(a, clack(130, .2), s - .04, 2.4)


def tick(loud=1.0, tries=False):
    """One step of a small old clockwork; or a clockwork that would like to take one."""
    a = blank(.16)
    put(a, ring([(3260, .5, .0035), (5140, .8, .0030), (7420, .4, .0022)], .05), 0, loud)
    if not tries:
        put(a, ring([(2890, .6, .0040), (4630, .7, .0034), (6710, .3, .0024)], .05), .030, loud * .8)
    return a


def tries():
    """Three times it would like to, and does not."""
    a = blank(3.3)
    for k in range(3):
        put(a, tick(.9, True), k)
        put(a, tick(.4, True), k + .06)
    return a


def ticks(s=7.0):
    """It goes."""
    a = blank(s)
    for k in range(int(s)):
        put(a, tick(1.0 if k % 2 else .85), k)
    put(a, clack(1500, .05), 3, .5)                                                            # the long hand takes a whole minute at once
    return a


def bleat(high=1.0, s=.85):
    """A goat, and it is of a different opinion."""
    t = time(s)
    shake = np.sin(TAU * np.cumsum(8.5 + 1.5 * t / s) / RATE)
    f = high * (355 + 60 * np.sin(np.pi * np.clip(t / s, 0, 1) ** .7) - 70 * t / s) * (1 + .045 * shake)
    phase = TAU * np.cumsum(f * (1 + .012 * noise(s, (1.0, band(20, 120))))) / RATE
    voice = sum(np.sin(k * phase) / k ** .55 for k in range(1, 16))
    voice = filtered(voice, lambda q: .10 + np.exp(-((q - 760 * high) / 210) ** 2) + .9 * np.exp(-((q - 1720 * high) / 330) ** 2) + .35 * np.exp(-((q - 2900) / 600) ** 2))
    return (voice / voice.std() + .16 * noise(s, (1.0, band(900, 5200)))) * (.62 + .38 * shake) * np.minimum(1, t / .035) * np.clip((s - t) / .22, 0, 1)


def goats():
    a = blank(2.6)
    put(a, bleat(1.0, .80), 0, 1.0)
    put(a, bleat(1.24, .55), .98, .62)
    return put(a, bleat(1.03, .62), 1.72, .8)


def car_stops(s=4.5):
    """Tyres on concrete, a motor that is switched off, and a good while later a door."""
    a, t = blank(s), time(2.0)
    put(a, noise(2.0, (1.0, band(70, 420, 9, 9)), (.25, band(900, 3600, 9, 9))) * np.clip((1.6 - t) / 1.4, 0, 1) ** 1.3 * np.minimum(1, t / .3), 0, .40)
    t = time(2.9)
    runs = motor(3.0)[: t.size]
    put(a, runs / runs.std() * np.minimum(1, t / .5) * np.clip((2.62 - t) / .16, 0, 1), 0, .22)
    put(a, clack(74, .3), 3.72, 1.5)
    return put(a, noise(.12, (1.0, band(160, 1500, 9, 9))) * decay(.12, .022, .001), 3.72, .55)


def rolls_in(s=8.2):
    """A black aircraft, very slowly: tyres on old concrete, and an engine that runs down and sighs."""
    t = time(s)
    slower = np.clip((5.5 - t) / 5.5, 0, 1)
    rolling = noise(s, (1.0, band(60, 330, 9, 9)), (.20, band(700, 2600, 9, 9))) * slower ** .7
    down = .5 ** (np.maximum(t - 5.6, 0) / .95)                                                # switched off, the pitch and the loudness fall together
    f = (880 + 90 * slower) * down
    sings = sum(g * np.sin(TAU * k * np.cumsum(f) / RATE + .4 * sway(s, 4)) for k, g in ((1, .5), (2, .34), (3, .14), (5.01, .07)))
    breath = noise(s, (1.0, band(180, 1500, 9, 9)))
    a = (.55 * rolling + (.55 * sings + .45 * breath) * down ** 1.3) * np.minimum(1, t / .9) * np.clip((s - t) / .8, 0, 1)
    return put(a, clack(62, .4), 5.42, .9)


def bag_down():
    """Leather, paper, and a spoon that has heard it all."""
    a = blank(.9)
    put(a, clack(88, .3), 0, 1.6)
    put(a, noise(.25, (1.0, band(130, 900, 9, 12))) * decay(.25, .035, .002), 0, .8)
    put(a, paper(.45), .03, .22)
    return put(a, ring([(2980, .6, .05), (4460, .4, .04), (6320, .2, .03)], .5), .07, .22)


def fish_moves(s=2.9):
    """It comes off the ice, and it goes down again a little further on."""
    a = blank(s)
    for at in np.sort(kit.rng.uniform(0, .55, 26)):
        put(a, noise(.03, (1.0, band(any_(1800, 3200), any_(5000, 9000)))) * decay(.03, .0022, .0003), at, any_(.15, .6))
    t = time(1.3)
    put(a, noise(1.3, (1.0, band(300, 1600, 9, 9))) * hump(t, .6, .32), .35, .10)
    slap = noise(.4, (1.0, band(140, 1500, 9, 9))) * decay(.4, .022, .001) + np.sin(TAU * np.cumsum(70 + 110 * np.exp(-time(.4) * 35)) / RATE) * decay(.4, .035, .001)
    put(a, slap, 2.15, 1.0)
    return put(a, slap, 2.26, .32)


# --- Places: loops, quiet enough to talk over ----------------------------------------------------------------------------------

def hum(s, *partials):
    return sum(g * tone(s, f, .12, 2) for f, g in partials)


def kitchen(s=8.0):
    """An old fridge, a clock, and a window that does not quite close."""
    a = hum(s, (50, .5), (100, 1.0), (150, .35), (200, .42), (300, .20), (400, .10)) + .8 * noise(s, (1.0, band(90, 420, 12, 9)))
    a += .55 * noise(s, (1.0, band(260, 900, 12, 12))) * np.maximum(sway(s, .7), 0)
    for k in range(8):
        put(a, clack(1350 if k % 2 else 1090, .05), k + .3, 1.5, wrap=True)
    return a


def drops(s, count, low, high, loud):
    a = blank(s)
    for at in kit.rng.uniform(0, s, count):
        f = any_(low, high)
        put(a, np.sin(TAU * f * time(.03)) * decay(.03, .003, .0004) + .5 * noise(.03, (1.0, band(1500, 7000))) * decay(.03, .002, .0003), at, any_(.2, 1) ** 2 * loud, wrap=True)
    return a


def crackling(s, count, loud=1.0):
    a = blank(s)
    for at in kit.rng.uniform(0, s, count):
        put(a, noise(.05, (1.0, band(any_(600, 1500), any_(2500, 7000)))) * decay(.05, any_(.002, .009), .0004), at, any_(.15, 1) ** 2 * loud, wrap=True)
    return a


def rain(s=8.0):
    """Rain on concrete and glass, sideways."""
    gusts = 1 + .30 * sway(s, .8)
    return noise(s, (1.0, band(900, 7200, 6, 9))) * gusts + .9 * noise(s, (1.0, band(90, 420, 12, 9))) * gusts + drops(s, 500, 1200, 5200, 1.6)


def hut(s=8.0):
    """The same rain from under a roof of planks, and a stove."""
    return .55 * noise(s, (1.0, band(260, 2300, 9, 9))) * (1 + .22 * sway(s, .8)) + .6 * noise(s, (1.0, band(70, 260, 12, 9))) + drops(s, 260, 380, 1500, 2.2) + crackling(s, 34, 2.0)


def stove(s=8.0):
    return .30 * noise(s, (1.0, band(70, 420, 12, 9))) * (1 + .3 * sway(s, 3)) + crackling(s, 60, 1.6)


def fire(s=5.0):
    """Something small burns quickly."""
    return .7 * noise(s, (1.0, band(120, 1200, 9, 9))) * (1 + .45 * sway(s, 9)) + .25 * noise(s, (1.0, band(2000, 7000))) * (1 + .5 * sway(s, 12)) + crackling(s, 90, 2.2)


def sea(s=10.0):
    """Two swells that do not agree with each other."""
    t = time(s)
    one, two = (.5 + .5 * np.sin(TAU * k * t / s + p) for k, p in ((2, 0), (3, 1.9)))
    return noise(s, (1.0, band(130, 1100, 9, 9))) * (.35 + .8 * one ** 2) + .45 * noise(s, (1.0, band(1200, 6500, 6, 9))) * (.08 + one ** 5 + .7 * two ** 5) + .6 * noise(s, (1.0, band(40, 130, 12, 12)))


def washer(s=6.0):
    """The drum turns one and a half times a second, and something with buttons is in it."""
    t = time(s)
    turn = 1.5 * t
    a = hum(s, (50, .6), (100, .9), (149.5, .4), (200, .3)) * .5 + .8 * noise(s, (1.0, band(60, 260, 12, 9)))
    a += 1.1 * noise(s, (1.0, band(320, 2100, 9, 9))) * (.5 + .5 * np.sin(TAU * turn)) ** 2.5
    for k in range(int(1.5 * s)):
        put(a, clack(any_(150, 210), .12), k / 1.5 + any_(.22, .30), any_(1.0, 2.0), wrap=True)
        if k % 2:
            put(a, clack(1500, .04), k / 1.5 + any_(.4, .5), any_(.4, .9), wrap=True)
    return a


def cellar(s=9.0):
    """A tap that nobody has ever repaired, behind a machine that is silent for once."""
    a = .5 * noise(s, (1.0, band(60, 230, 12, 9))) + .18 * noise(s, (1.0, band(300, 1200, 9, 9))) * (1 + .5 * sway(s, .8))
    for at in (.7, 3.75, 6.9):
        t = time(.22)
        drip = np.sin(TAU * np.cumsum(620 + 1250 * np.clip(t / .035, 0, 1) ** 2) / RATE) * decay(.22, .016, .001)
        for later, loud in ((0, 1), (.061, .34), (.103, .24), (.171, .15), (.262, .09)):
            put(a, drip, at + later, 5.5 * loud, wrap=True)
    return a


def tower(s=8.0):
    """A room full of old sets that are all switched on."""
    a = hum(s, (100, 1.0), (200, .5), (300, .35), (400, .5), (800, .12)) * .7 + noise(s, (1.0, band(180, 1300, 9, 9)))
    static = noise(s, (1.0, band(900, 3000, 18, 18))) * np.maximum(sway(s, 2.5) - .9, 0) * .8
    for at, f in ((1.7, 1480), (1.86, 1480), (5.4, 1110)):
        put(a, np.sin(TAU * f * time(.09)) * np.sin(np.pi * time(.09) / .09), at, .55, wrap=True)
    return a + static


def field(s=8.0):
    """An evening with crickets in it."""
    a, t = .55 * noise(s, (1.0, band(120, 620, 9, 9))) * (1 + .35 * sway(s, .6)), time(s)
    for f, rate, loud, start in ((4180, 3.0, .50, 0), (4520, 2.75, .30, .2), (3890, 3.25, .22, .55)):
        beat = (t * rate + start) % 1
        a += np.sin(TAU * round(f * s) / s * t) * np.where(beat < .42, np.sin(np.pi * beat / .42), 0) * (.5 + .5 * np.sin(TAU * 27 * t)) * loud
    return a


def wind_outside(s=8.0):
    """A big empty place, and a rope that knocks against a pole."""
    a = noise(s, (1.0, band(110, 700, 9, 9))) * (1 + .40 * sway(s, .7)) + .30 * noise(s, (1.0, band(430, 560, 36, 36))) * np.maximum(sway(s, .8), 0)
    for at in (1.2, 1.55, 4.7, 6.1, 6.38):
        put(a, ring([(1630, .5, .07), (2710, .4, .05), (4380, .2, .03)], .5), at, any_(.25, .5), wrap=True)
    return a


def motor(s=6.0):
    """A car that waits with its engine on, in a big empty place at night."""
    t, rate = time(s), 26.0                                                                    # strokes a second, and a whole number of them in the loop
    stroke = (t * rate) % 1
    a = sum(g * np.sin(TAU * rate * k * t + .25 * sway(s, 4) + k) for k, g in ((1, .8), (2, 1.0), (3, .45), (4, .5), (6, .25), (8, .12)))
    a *= .72 + .28 * np.cos(TAU * stroke)
    a += .55 * noise(s, (1.0, band(160, 1100, 9, 9))) * (.5 + .5 * np.cos(TAU * stroke)) ** 2 + .22 * noise(s, (1.0, band(1200, 4200, 9, 9)))
    return filtered(np.tile(a, 2), band(48, 1500, 12, 9))[a.size:] + .30 * noise(s, (1.0, band(110, 700, 9, 9))) * (1 + .4 * sway(s, .7))


def projector(s=6.0):
    """Sixteen pictures a second, and a fan."""
    a = .55 * noise(s, (1.0, band(240, 1500, 9, 12))) + .35 * tone(s, 100) + .2 * tone(s, 200)
    for k in range(int(s * 16)):
        put(a, clack(820 if k % 2 else 760, .05), k / 16, any_(.9, 1.15) * 1.25, wrap=True)
        put(a, ring([(2450, .3, .004), (3900, .2, .003)], .03), k / 16 + .012, .8, wrap=True)
    return a


def chatter(s=6.0):
    """A voice in a receiver that somebody holds away from her ear: angry, small, and without a single word."""
    t = time(s)
    speak = np.zeros(t.size)
    at = .15
    pitch_, open_ = np.full(t.size, 150.0), np.full(t.size, 700.0)
    while at < s - .5:
        long = any_(.10, .24)
        on = hump(t, at + long / 2, long * .46)
        speak = np.maximum(speak, on * any_(.6, 1))
        near = np.abs(t - at - long / 2) < long * .75
        pitch_[near], open_[near] = any_(135, 215), any_(480, 1150)
        at += long + (any_(.03, .08) if kit.rng.random() > .2 else any_(.25, .45))
    smooth = lambda v, w: np.convolve(np.r_[v[-w:], v, v[:w]], np.hanning(2 * w + 1) / np.hanning(2 * w + 1).sum(), "same")[w:-w]
    pitch_, open_ = smooth(pitch_, 900), smooth(open_, 1100)
    phase = TAU * np.cumsum(pitch_) / RATE
    a = sum(np.sin(k * phase) * (np.exp(-((k * pitch_ - open_) / 170) ** 2) + .6 * np.exp(-((k * pitch_ - 1000 - open_) / 260) ** 2) + .05) for k in range(1, 20))
    a = filtered(a * speak * np.minimum(1, np.minimum(t, s - t) / .05), band(520, 2900, 24, 24))
    return a / a.std() + .05 * noise(s, (1.0, band(600, 2800)))


def concert(s=16.0):
    """
    Forty-four people play on the far shore, and an old set on a kitchen table hears them. A choral, written for this.
    Twice the voice on top is missing for a chord. Then the others go on.
    """
    desk = band_room.Desk(60, s)
    chords = [(51, 58, 63, 67, 70), (50, 58, 65, 74), (48, 55, 63, 72, 75), (47, 55, 62, 74), (44, 56, 63, 72), (43, 55, 63, 70), (41, 56, 60, 68, 72), (46, 53, 62, 68, 74)]
    for k, chord in enumerate(chords):
        for j, m in enumerate(chord):
            if j < len(chord) - 1 or k not in (3, 6):
                desk.put("strings", bow(m, 2.7, 1.0), 2 * k, 1.35 if j == len(chord) - 1 else .8, 0, True)
    a = desk.tracks["strings"] / desk.tracks["strings"].std()
    a = (a + desk.hall(a, 2.8) * .8).mean(axis=0)
    a = np.tanh(filtered(np.tile(a, 2), band(330, 2700, 24, 24))[a.size:] / a.std() * .7)
    return a + .10 * noise(s, (1.0, band(700, 3000))) * (1 + .8 * np.maximum(sway(s, 3), 0)) + .5 * crackling(s, 40, .8)


SHOTS = {
    "PageTitle": (page_title, .80), "PageCard": (page_card, .62), "PageMeet": (page_meet, .62), "PageProof": (page_proof, .40), "PageRemember": (page_remember, .34), "PageDark": (page_dark, .60),
    "Radio": (radio, .20), "Vanished": (vanished, .34), "Photo": (photo, .45), "Signal": (signal, .32),
    "BoxOpen": (lambda: box(True), .26), "BoxClose": (lambda: box(False), .32), "PlateDown": (plate, .34), "PlateOnPlate": (lambda: plate(True), .40), "Switch": (switch, .42), "Unscrew": (unscrew, .30),
    "Sweep": (sweep, .22), "Brush": (brush, .16), "Salting": (salting, .22), "Pen": (pen, .16), "Paper": (paper, .24), "Wings": (wings, .34), "Caw": (caw, .30), "Frightened": (frightened, .38), "Fork": (fork, .24),
    "Snore": (snore, .20), "Drop": (drop, .26), "LadleFlies": (ladle_flies, .30), "Splat": (splat, .46), "LadleLands": (ladle_lands, .48), "Knock": (knock, .26), "NailOut": (nail_out, .40),
    "KeyDrop": (key_drop, .30), "KeyClick": (key_click, .30), "Wipe": (wipe, .20), "Strike": (strike, .30), "MatchLit": (match_lit, .44), "Awake": (awake, .46), "LockTurn": (lock_turn, .46), "ChairOut": (chair_out, .40),
    "Tries": (tries, .13), "Ticks": (ticks, .22), "Prints": (prints, .20), "Goats": (goats, .30), "CarStops": (car_stops, .40), "RollsIn": (rolls_in, .22), "BagDown": (bag_down, .42), "FishMoves": (fish_moves, .36),
}
PLACES = {
    "AirCabin": (lambda: kit.cabin(6.0), .022), "AirCellar": (cellar, .020), "AirKitchen": (kitchen, .020), "AirRain": (rain, .050), "AirHut": (hut, .042), "AirStove": (stove, .026), "AirFire": (fire, .050), "AirSea": (sea, .055), "AirWasher": (washer, .050), "AirTower": (tower, .020),
    "AirField": (field, .026), "AirWind": (wind_outside, .036), "AirChatter": (chatter, .045), "AirConcert": (concert, .075),
    "AirMotor": (motor, .036), "AirProjector": (projector, .030),
}


def main():
    OUT.mkdir(exist_ok=True)
    for name in sys.argv[1:] or [*SHOTS, *PLACES]:
        kit.rng = np.random.default_rng([2034, *name.encode()])
        for made in (string, bow, drum, band_room.bars):
            made.cache_clear()
        if name in SHOTS:
            make, peak = SHOTS[name]
            a = make()
            a = a / np.abs(a).max() * peak
            fade = min(a.size, int(.012 * RATE))
            a[-fade:] *= np.linspace(1, 0, fade)
            save(OUT / f"{name}.wav", a)
            print(f"{name:13} {a.size / RATE:5.2f} s, peak {peak:.2f}, loudness {20 * np.log10(a.std()):.1f} dB")
        elif name in PLACES:
            make, loud = PLACES[name]
            a = make()
            a = np.tanh(a / a.std() * loud / .5) * .5
            raw = OUT / f"{name}.wav"
            save(raw, a)
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(raw), "-c:a", "libvorbis", "-q:a", "3", "-map_metadata", "-1", str(OUT / f"{name}.ogg")], check=True)
            raw.unlink()
            seam = abs(a[0] - a[-1]) / np.abs(np.diff(a)).max()
            print(f"{name:13} {a.size / RATE:5.2f} s round, loudness {20 * np.log10(a.std()):.1f} dB, peak {np.abs(a).max():.2f}, step at the seam {seam:.2f} of the largest inside, {(OUT / f'{name}.ogg').stat().st_size // 1024} KB")
        else:
            raise SystemExit(f"No sound is called {name}.")


if __name__ == "__main__":
    main()
