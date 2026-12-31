"""Composes and plays the music of the story: four pieces that go round without a seam. Needs numpy, and ffmpeg for the files.

    python3 tools/audio/build_songs.py [SongCalm SongDark SongSad SongHope]

    SongCalm   a kitchen at night: brushes, a double bass that walks in twos, a guitar that says little
    SongDark   something is wrong: a low guitar that keeps coming back to one note a semitone too high
    SongSad    a plate in the oven: a plucked guitar in six eight, somebody whistling, strings from the second half on
    SongHope   seven chairs: a surf beat, a twang guitar, and a trumpet that joins in when the tune comes back

All of it is written for this game, note by note, below. The instruments are synthesised and so are placeholders for
players: replace a file in Assets/BlackHorizon/Audio/Story by a recording that goes round just as well, and nothing else
has to change.

Everything is mixed on a ring: what is still sounding at the end runs over into the beginning, echoes included.
"""

import subprocess
import sys
from functools import lru_cache

import numpy as np

import build_sounds as kit
from build_sounds import OUT as SOUNDS, RATE, TAU, band, decay, noise, save, time

OUT = SOUNDS / "Story"
pitch = lambda m: 440 * 2 ** ((m - 69) / 12)
ease = lambda t, seconds: np.clip(t / seconds, 0, 1) ** 2 * (3 - 2 * np.clip(t / seconds, 0, 1))


# --- Instruments ---------------------------------------------------------------------------------------------------------

@lru_cache(None)
def string(m, seconds, bright=1.0, bend=0.0, vibrato=0.0, muted=0.0):
    """
    A steel string, plucked near the bridge before a pickup: every partial dies away at its own speed. `bend` is from how
    many semitones below the finger pushes it up, `vibrato` how much the note sings after a while, `muted` a hand on it.
    """
    f, t = pitch(m), time(seconds)
    k = np.arange(1, max(2, min(int(5600 / f), 48)) + 1)
    drift = 2 ** ((-bend * (1 - ease(t, .11)) + .05 * np.exp(-t / .05) + vibrato * np.sin(TAU * 5.1 * t) * ease(t - .28, .5)) / 12)
    phase = TAU * np.cumsum(f * drift) / RATE
    stiff = 3e-5 if m > 55 else 9e-5
    loud = np.abs(np.sin(np.pi * k * .13) * np.sin(np.pi * k * .085 + .25)) / k ** (1.05 / bright)
    life = (1.15 - .010 * (m - 40)) / (1 + (k * f / (1100 * bright)) ** 1.2)
    life = 1 / (1 / np.maximum(life, .02) + muted * (14 + 5 * k))
    a = np.zeros(t.size)
    for i, n in enumerate(k):
        beat = 1 + .22 * np.cos(TAU * (.35 + .13 * i) * t + 2.4 * i)              # two directions of swinging, slightly out of tune
        a += loud[i] * beat * np.sin(n * np.sqrt(1 + stiff * n * n) * phase + .7 * i) * .5 ** (t / life[i])
    pick = noise(.02, (1.0, band(1500, 5200, 9, 12))) * decay(.02, .0022, .0004)
    a[: pick.size] += pick * .05 * bright
    a *= np.minimum(1, t / .0014) * np.clip((seconds - t) / .07, 0, 1)
    return a / 1.4


@lru_cache(None)
def bass(m, seconds):
    """A double bass, plucked: round, short, with the thump of the finger."""
    f, t = pitch(m), time(seconds)
    phase = TAU * np.cumsum(f * 2 ** (.10 * np.exp(-t / .03) / 12)) / RATE
    a = sum(g * np.sin(n * phase + .5 * n) * .5 ** (t / h) for n, g, h in [(1, 1.0, .42), (2, .62, .26), (3, .30, .15), (4, .16, .10), (5, .08, .06), (6, .04, .05)])
    thump = noise(.05, (1.0, band(70, 420, 12, 9))) * decay(.05, .009, .001)
    a[: thump.size] += thump * .14
    return a * np.minimum(1, t / .006) * np.clip((seconds - t) / .06, 0, 1)


@lru_cache(None)
def bars(m, seconds):
    """A vibraphone, with its motor on."""
    f, t = pitch(m), time(seconds)
    a = np.sin(TAU * f * t) * .5 ** (t / .75) + .26 * np.sin(TAU * 3.99 * f * t) * .5 ** (t / .16) + .07 * np.sin(TAU * 9.9 * f * t) * .5 ** (t / .035)
    return a * (1 + .28 * np.sin(TAU * 4.6 * t)) * np.minimum(1, t / .003) * np.clip((seconds - t) / .12, 0, 1)


def sung(notes, beat, shape, slide=.055):
    """
    A line that is not plucked: (start, length, note) in beats; notes that touch each other are slurred. Gives the pitch
    in hertz and the loudness for every moment from the first note to the end of the last one, and where it begins.
    """
    first, last = notes[0][0] * beat, max(s + d for s, d, _ in notes) * beat
    t = time(last - first + .35)
    f, loud = np.full(t.size, float(notes[0][2])), np.zeros(t.size)
    for i, (s, d, m) in enumerate(notes):
        a, e = s * beat - first, (s + d) * beat - first
        if i:
            tied = abs(notes[i - 1][0] + notes[i - 1][1] - s) < .01
            f += (m - notes[i - 1][2]) * ease(t - a + (slide * .6 if tied else .12), slide if tied else .02)
        rise, fall = shape
        loud = np.maximum(loud, ease(t - a, rise) * (1 - ease(t - e + fall * .5, fall)))
    since = np.zeros(t.size)
    for s, d, _ in notes:
        a = s * beat - first
        since = np.where(t >= a, t - a, since)
    return first, f, loud, since


def whistle(notes, beat):
    """Somebody whistles: nearly a pure tone, breath round it, and a vibrato that comes with long notes."""
    first, m, loud, since = sung(notes, beat, (.05, .12), .075)
    n = m.size
    wave = m + .16 * np.sin(TAU * 5.4 * np.arange(n) / RATE) * ease(since - .25, .5) + .035 * kit.sway(n / RATE, 6)[:n]
    phase = TAU * np.cumsum(pitch(wave)) / RATE
    breath = noise(n / RATE, (1.0, band(900, 3600, 9, 12)))[:n]
    return first, (np.sin(phase) + .035 * np.sin(2 * phase) + .022 * breath) * loud * (1 + .06 * np.sin(TAU * 5.4 * np.arange(n) / RATE) * ease(since - .25, .5))


def trumpet(notes, beat):
    """Brass that opens with loudness."""
    first, m, loud, since = sung(notes, beat, (.045, .09), .03)
    t = np.arange(m.size) / RATE
    wave = m - .35 * np.exp(-since / .022) + .13 * np.sin(TAU * 5.6 * t) * ease(since - .22, .35)
    phase = TAU * np.cumsum(pitch(wave)) / RATE
    press = loud * (.80 + .20 * np.exp(-since / .10))
    a = np.zeros(m.size)
    for k in range(1, 13):
        a += np.sin(k * phase + .4 * k) * press ** (.7 + .16 * k) * np.exp(-((k - 2.6) / 4.2) ** 2) / (1 + .10 * k)
    return first, a / 3.2


@lru_cache(None)
def bow(m, seconds, dark=1.0):
    """Six strings on one note."""
    t = time(seconds)
    a = np.zeros((2, t.size))
    shape = ease(t, min(.9, seconds * .4)) * (1 - ease(t - seconds + min(.9, seconds * .4), min(.9, seconds * .4)))
    for v in range(6):
        f = pitch(m + kit.rng.normal(0, .045)) * (1 + .0022 * np.sin(TAU * kit.rng.uniform(4.6, 5.6) * t + kit.rng.uniform(0, TAU)) * ease(t - .4, .8))
        phase = TAU * np.cumsum(f) / RATE + kit.rng.uniform(0, TAU)
        one = np.zeros(t.size)
        for k in range(1, max(2, min(int(4200 / pitch(m)), 12)) + 1):
            one += np.sin(k * phase + kit.rng.uniform(0, 1)) / k ** (1.35 * dark)
        side = (v + .5) / 6
        a[0] += one * np.cos(side * np.pi / 2)
        a[1] += one * np.sin(side * np.pi / 2)
    return a * shape / 6


@lru_cache(None)
def drum(kind):
    """The parts of a small kit."""
    if kind == "kick":
        t = time(.34)
        return np.sin(TAU * np.cumsum(47 + 62 * np.exp(-t * 34)) / RATE) * decay(.34, .060, .002) + .05 * noise(.34, (1.0, band(900, 3000))) * decay(.34, .004)
    if kind == "snare":
        return .55 * noise(.30, (1.0, band(1500, 7500, 9, 9))) * decay(.30, .040, .001) + (np.sin(TAU * 188 * time(.30)) + .6 * np.sin(TAU * 331 * time(.30))) * decay(.30, .030, .001) * .7
    if kind == "brush":
        t = time(.32)
        return noise(.32, (1.0, band(1300, 6500, 6, 9))) * ease(t, .018) * (.5 ** (t / .045) + .25 * np.exp(-((t - .13) / .06) ** 2)) * .45
    if kind == "stir":
        t = time(.62)
        return noise(.62, (1.0, band(1700, 6000, 6, 9))) * np.sin(np.pi * t / .62) ** 1.6 * .16
    if kind == "hat":
        return noise(.09, (1.0, band(5200, 12000, 18, 12))) * decay(.09, .012, .0008) * .30
    if kind == "shaker":
        t = time(.10)
        return noise(.10, (1.0, band(4200, 10500, 12, 12))) * np.exp(-((t - .035) / .018) ** 2) * .22
    if kind == "ride":
        t = time(1.1)
        ring = sum(np.sin(TAU * f * t + i) for i, f in enumerate((3170, 4110, 5230, 5870, 6990, 8230))) / 6
        return (ring * decay(1.1, .16, .001) + .5 * noise(1.1, (1.0, band(5000, 12000, 12, 12))) * decay(1.1, .07, .001)) * .30
    if kind == "tom":
        t = time(.9)
        return np.sin(TAU * np.cumsum(72 + 34 * np.exp(-t * 14)) / RATE) * decay(.9, .13, .002) + .10 * noise(.9, (1.0, band(200, 1400))) * decay(.9, .02)
    if kind == "rim":
        return (np.sin(TAU * 1720 * time(.06)) + .7 * np.sin(TAU * 2480 * time(.06))) * decay(.06, .006, .0004) * .5
    if kind == "crash":
        t = time(2.4)
        return noise(2.4, (1.0, band(3200, 11000, 9, 12))) * decay(2.4, .36, .003) * .34
    raise KeyError(kind)


@lru_cache(None)
def knell(m, seconds=4.5):
    """A large bell far away."""
    f, t = pitch(m), time(seconds)
    return sum(g * np.sin(TAU * f * r * t + r) * .5 ** (t / h) for r, g, h in [(.5, .45, 1.6), (1, .7, 1.1), (1.19, .5, .8), (1.5, .35, .6), (2, .5, .5), (2.52, .22, .3), (3.01, .16, .2)]) * np.minimum(1, t / .004) * np.clip((seconds - t) / .5, 0, 1)


# --- The desk ------------------------------------------------------------------------------------------------------------

class Desk:
    """A ring as long as the piece, with a track for each instrument. Times are in beats."""

    def __init__(self, tempo, beats, swing=.5):
        self.beat, self.swing = 60 / tempo, swing
        self.n = int(round(beats * self.beat * RATE))
        self.tracks = {}

    def when(self, beats):
        """Eighths between the beats come late if the piece swings."""
        whole, part = divmod(beats, 1)
        return (whole + (part * 2 * self.swing if part <= .5 else self.swing + (part - .5) * 2 * (1 - self.swing))) * self.beat

    def put(self, track, sound, beats, gain=1.0, loose=.004, exact=False):
        a = self.tracks.setdefault(track, np.zeros((sound.shape[0] if sound.ndim > 1 else 1, self.n)))
        at = beats * self.beat if exact else self.when(beats)
        start = int(round((at + (kit.rng.normal(0, loose) if loose else 0)) * RATE))
        index = (start + np.arange(sound.shape[-1])) % self.n
        for side in range(a.shape[0]):
            np.add.at(a[side], index, (sound if sound.ndim == 1 else sound[side]) * gain * (1 + (kit.rng.normal(0, .05) if loose else 0)))

    def line(self, track, sound, gain=1.0):
        """Something from `sung`, which begins at a time in seconds."""
        first, a = sound
        self.put(track, a, first / self.beat, gain, 0, True)

    def through(self, track, shape):
        """A filter, on the ring."""
        a = self.tracks[track]
        f = np.maximum(np.fft.rfftfreq(self.n, 1 / RATE), .5)
        self.tracks[track] = np.fft.irfft(np.fft.rfft(a) * shape(f), self.n)

    def amp(self, track, drive=1.6, tremble=0.0, rate=5.2):
        """An old guitar amplifier: a little too loud, a small loudspeaker, and a circuit that makes the note tremble."""
        self.through(track, band(70, 6000, 12, 12))
        a = self.tracks[track]
        a = np.tanh(a * drive + .06) - np.tanh(.06)
        turns = round(rate * self.n / RATE) / self.n                               # a whole number of times round the ring
        self.tracks[track] = a * (1 - tremble * (.5 + .5 * np.sin(TAU * turns * np.arange(self.n))))
        self.through(track, lambda f: band(105, 3900, 12, 24)(f) * (1 + .7 * np.exp(-(np.log(f / 2300) / .45) ** 2)))

    def spring(self, a, seconds=1.7):
        """The echo of three steel springs in a tin box: each time round, high notes come later than low ones."""
        f = np.fft.rfftfreq(self.n, 1 / RATE)
        out = []
        for side, lengths in enumerate(((.0331, .0412, .0373), (.0347, .0398, .0386))):
            h = 0
            for i, round_ in enumerate(lengths):
                late = round_ * (1 + .34 * (f / 3600) ** 2)
                z = 10 ** (-3 * round_ / seconds) / (1 + (f / 3500) ** 10) * np.exp(-1j * TAU * f * late)
                h = h + (-1) ** (i * side) * z / (1 - z)
            out.append(np.fft.irfft(np.fft.rfft(a.mean(axis=0)) * h * band(210, 3300, 12, 24)(np.maximum(f, .5)), self.n))
        out = np.stack(out)
        return out * a.std() / max(out.std(), 1e-9)

    def hall(self, a, seconds=2.6, high=3600):
        """A large room."""
        tail = np.zeros((2, self.n))
        for side in range(2):
            t = noise(seconds, (1.0, band(170, high, 6, 9))) * decay(seconds, seconds / 7, .018)
            tail[side, : t.size] = t[: self.n]
        a = a if a.shape[0] == 2 else np.repeat(a, 2, axis=0)
        out = np.fft.irfft(np.fft.rfft(a) * np.fft.rfft(tail), self.n)
        return out * a.std() / max(out.std(), 1e-9)

    def mix(self, levels):
        """Each track at (loudness in decibels, place from -1 left to 1 right, spring, hall): loudness is that of the track itself while it plays."""
        out = np.zeros((2, self.n))
        for name, (loud, place, spring, hall) in levels.items():
            a = self.tracks[name]
            sounding = np.abs(a).max(axis=0) > np.abs(a).max() * .02
            a = a * 10 ** (loud / 20) / max(np.sqrt((a[:, sounding] ** 2).mean()), 1e-9)
            if a.shape[0] == 1:
                angle = (place + 1) * np.pi / 4
                dry = np.concatenate((a * np.cos(angle), a * np.sin(angle))) * np.sqrt(2) ** .5
            else:
                dry = a
            out += dry
            if spring:
                out += self.spring(a) * spring
            if hall:
                out += self.hall(a) * hall
        f = np.maximum(np.fft.rfftfreq(self.n, 1 / RATE), .5)
        return np.fft.irfft(np.fft.rfft(out) * band(34, 14000, 24, 6)(f), self.n)


def bars_of(chords):
    """Chords written as (bars, bass note, notes…): gives (first bar, bars, bass, notes)."""
    at = 0
    for length, root, *notes in chords:
        yield at, length, root, notes
        at += length


# --- The pieces: notes are numbers of keys, 60 is the C in the middle of a piano ----------------------------------------------

def calm():
    """D minor that would rather be major. Sixteen bars of four, 88 beats a minute, swung."""
    d = Desk(88, 64, .62)
    chords = [(1, 38, 53, 57, 60, 65), (1, 43, 53, 57, 59, 65), (1, 38, 53, 57, 60, 65), (1, 43, 53, 57, 59, 64),
              (1, 46, 53, 57, 62, 65), (1, 45, 52, 55, 61, 64), (2, 38, 53, 57, 60, 64),
              (1, 43, 53, 58, 62, 65), (1, 36, 52, 58, 62, 64), (1, 41, 52, 57, 60, 65), (1, 46, 53, 57, 62, 65),
              (1, 40, 50, 55, 58, 62), (1, 45, 52, 55, 61, 65), (1, 38, 53, 57, 60, 65), (1, 45, 52, 55, 58, 61)]
    walk = {38: (38, 45), 43: (43, 38), 46: (46, 41), 45: (45, 40), 36: (36, 43), 41: (41, 36), 40: (40, 46)}
    plan = list(bars_of(chords))
    for i, (at, length, root, notes) in enumerate(plan):
        following = plan[(i + 1) % len(plan)][2]
        for b in range(length):
            low, high = walk[root]
            d.put("bass", bass(low, 1.35), 4 * (at + b), 1.0)
            d.put("bass", bass(high, 1.1), 4 * (at + b) + 2, .82)
            if b == length - 1:                                                      # the last eighth leans towards the next chord
                d.put("bass", bass(following + (1 if following < high else -1), .32), 4 * (at + b) + 3.5, .55)
            strum = 4 * (at + b) + (0 if (at + b) % 2 == 0 else 1.5)
            for j, m in enumerate(notes):
                d.put("chords", string(m, 2.6 if strum % 4 == 0 else 1.7, .72), strum + .035 * j, .8, .002)
    for b in range(16):
        for q in range(4):
            d.put("brushes", drum("stir"), 4 * b + q, 1.0, .006)
            if q % 2:
                d.put("brushes", drum("brush"), 4 * b + q, 1.0)
                d.put("hat", drum("hat"), 4 * b + q, .7)
            d.put("ride", drum("ride"), 4 * b + q, .55 if q % 2 == 0 else .75)
            if q % 2:
                d.put("ride", drum("ride"), 4 * b + q + .5, .38)
        d.put("kick", drum("kick"), 4 * b, .8)
        if b % 4 == 3:
            d.put("kick", drum("kick"), 4 * b + 2.5, .55)
            d.put("brushes", drum("brush"), 4 * b + 3.5, .55)
    # The guitar: (bar, beat, length, note, from how far below it is pushed up)
    for b, q, long, m, bend in [(2, 2, 1, 69, 0), (2, 3, .5, 72, 0), (2, 3.5, .5, 69, 0), (3, 0, 1.5, 71, 1), (3, 1.5, .5, 69, 0), (3, 2, 2, 67, 0),
                                (6, 0, 1, 65, 0), (6, 1, .5, 67, 0), (6, 1.5, 1.5, 69, 0), (6, 3, 1, 72, 0), (7, 0, 2.6, 74, 2), (7, 3, 1, 69, 0),
                                (10, 1, .5, 72, 0), (10, 1.5, .5, 69, 0), (10, 2, .5, 67, 0), (10, 2.5, 1.5, 65, 0), (11, 0, 3, 62, 0),
                                (14, 1, .5, 62, 0), (14, 1.5, .5, 65, 0), (14, 2, .5, 69, 1), (14, 2.5, .5, 67, 0), (14, 3, 1, 65, 0), (15, 0, 3.2, 64, 1)]:
        d.put("guitar", string(m, long * d.beat + .5, 1.0, bend, .22 if long > 1.4 else 0), 4 * b + q, 1.0)
    # The vibraphone answers where the guitar is silent.
    for b, q, m in [(0, 2.5, 72), (0, 3.5, 76), (1, 1.5, 71), (4, 1, 74), (4, 1.5, 77), (4, 2.5, 81), (5, 1, 73), (5, 1.5, 76), (5, 2.5, 79),
                    (8, 1, 70), (8, 1.5, 74), (8, 2.5, 77), (9, 1, 70), (9, 1.5, 76), (12, 1, 70), (12, 1.5, 74), (12, 2.5, 79), (13, 1.5, 73), (13, 2.5, 77)]:
        d.put("vibes", bars(m, 2.2), 4 * b + q, 1.0)
    d.amp("chords", 1.1, .42, 4.4)
    d.amp("guitar", 1.7, .16)
    return d.mix({"bass": (-24, 0, 0, .04), "chords": (-28, -.45, .35, 0), "guitar": (-22.5, .28, .55, .10), "vibes": (-29, .5, 0, .45), "brushes": (-35, .15, 0, .12),
                  "hat": (-40, .3, 0, .1), "ride": (-41, .4, 0, .15), "kick": (-28, 0, 0, .05)})


def dark():
    """E minor with an F that does not belong. Sixteen bars of four, 74 beats a minute, straight."""
    d = Desk(74, 64)
    figure = [(0, 40, 1), (.5, 40, .55), (1.5, 41, .9), (2, 40, .75), (3, 38, .7), (3.5, 35, .8)]
    turn = [(0, 40, 1), (.5, 40, .55), (1.5, 43, .9), (2, 41, .8), (3, 40, .8)]
    under = {8: 45, 9: 45, 12: 36, 13: 36, 14: 35, 15: 35}
    for b in range(16):
        for q, m, loud in turn if b % 4 == 3 else figure:
            if b == 15 and q > 1.6:
                continue
            m = m + {45: 5, 36: 8, 35: 7}.get(under.get(b), 0)
            d.put("low", string(m, .55, .85, 0, 0, .30), 4 * b + q, loud)
        d.put("drum", drum("kick"), 4 * b, 1.0)
        d.put("drum", drum("kick"), 4 * b + 2.5, .55)
        if b % 2:
            d.put("drum", drum("tom"), 4 * b + 3, .60)
        if b % 4 == 3:
            for q, loud in ((3.25, .4), (3.5, .55), (3.75, .7)):
                d.put("drum", drum("tom"), 4 * b + q, loud)
        for q in range(8):
            d.put("shaker", drum("shaker"), 4 * b + q / 2, 1.0 if q % 4 == 2 else .45)
        if b >= 4:
            d.put("rim", drum("rim"), 4 * b + 2, .8)
    for at, length, notes in [(0, 4, (40, 47, 52)), (4, 2, (41, 48, 52)), (6, 2, (40, 47, 55)), (8, 2, (45, 52, 57)), (10, 2, (40, 47, 55)), (12, 2, (36, 48, 52, 58)), (14, 2, (35, 47, 51, 57))]:
        for m in notes:
            d.put("strings", bow(m, 4 * length * d.beat + 1.0, 1.25), 4 * at, 1.0, 0)
    # High up, somebody picks one note very fast and lets it slide.
    for b, m, up in ((3, 71, 1), (11, 76, -1)):
        for k in range(24):
            d.put("nerves", string(m + (up if k > 15 else 0), .24, .9), 4 * b + k / 8, .35 + .65 * np.sin(np.pi * (k + 1) / 25), .003)
    for b, q, long, m, bend in [(4, 2, 1, 60, 0), (4, 3, 1, 59, 0), (5, 0, 3, 57, 0), (6, 0, 1.5, 55, 0), (6, 1.5, .5, 53, 0), (6, 2, 2, 52, 0),
                                (12, 0, 1.5, 64, 1), (12, 1.5, .5, 62, 0), (12, 2, 2, 60, 0), (13, 0, 2, 58, 0), (13, 2, 2, 55, 0), (14, 0, 1.5, 57, 0), (14, 1.5, .5, 55, 0), (14, 2, 2, 54, 0), (15, 0, 3, 51, 0)]:
        d.put("guitar", string(m, long * d.beat + .6, 1.05, bend, .2 if long > 1.4 else 0), 4 * b + q, 1.0)
    for b in (0, 8):
        d.put("bell", knell(52), 4 * b, 1.0, 0)
    d.amp("low", 2.2)
    d.amp("guitar", 2.0, .30, 5.6)
    d.amp("nerves", 1.5)
    return d.mix({"low": (-22, -.25, .22, 0), "drum": (-24, 0, 0, .30), "shaker": (-42, .45, 0, .12), "rim": (-38, -.35, 0, .55), "strings": (-29, 0, 0, .35),
                  "nerves": (-34, .6, .9, .25), "guitar": (-23, .20, .65, .15), "bell": (-31, -.2, 0, .9)})


def sad():
    """G minor in six eight, twenty bars; a beat here is an eighth, 150 of them a minute."""
    d = Desk(150, 120)
    chords = [(1, 43, 50, 55, 58, 62), (1, 39, 51, 55, 58, 63), (1, 46, 53, 58, 62, 65), (1, 41, 53, 57, 60, 65),
              (1, 43, 50, 55, 58, 62), (1, 39, 51, 55, 58, 63), (1, 48, 51, 55, 60, 63), (1, 38, 50, 54, 57, 62),
              (1, 43, 50, 55, 58, 62), (1, 46, 53, 58, 62, 65), (1, 39, 51, 55, 58, 63), (1, 46, 53, 58, 62, 65),
              (1, 48, 51, 55, 60, 63), (1, 43, 50, 55, 58, 62), (1, 38, 50, 54, 57, 60), (1, 38, 50, 54, 57, 62),
              (1, 43, 50, 55, 58, 62), (1, 39, 51, 55, 58, 63), (1, 48, 51, 57, 60, 63), (1, 38, 50, 54, 57, 62)]
    plan = list(bars_of(chords))
    for at, _, root, (a, b, c, e) in plan:
        for q, m, loud in ((0, root, 1.0), (1, a, .55), (2, b, .60), (3, e, .85), (4, c, .55), (5, b, .50)):
            d.put("picked", string(m, 2.3, .66), 6 * at + q, loud, .007)
        if at >= 8:
            d.put("bass", bass(root if root < 45 else root - 12, 1.9), 6 * at, .9)
    tune = [(24, 3, 74), (27, 2, 70), (29, 1, 72), (30, 3, 70), (33, 2.6, 67), (36, 3, 75), (39, 2, 74), (41, 1, 72), (42, 5, 69),
            (48, 3, 74), (51, 3, 79), (54, 3, 77), (57, 2, 74), (59, 1, 75), (60, 2, 79), (62, 1, 77), (63, 3, 75), (66, 5, 74),
            (72, 3, 72), (75, 3, 75), (78, 3, 74), (81, 2.6, 70), (84, 2, 69), (86, 1, 70), (87, 3, 72), (90, 5, 69)]
    for part in (tune[:9], tune[9:18], tune[18:]):                                   # a breath between them
        d.line("whistle", whistle(part, d.beat))
    for at, length, notes in [(8, 1, (55, 62, 70)), (9, 1, (53, 62, 70)), (10, 1, (55, 63, 70)), (11, 1, (53, 62, 70)), (12, 1, (55, 60, 67)), (13, 1, (55, 62, 67)),
                              (14, 2, (54, 60, 66)), (16, 1, (55, 62, 70)), (17, 1, (55, 63, 70)), (18, 1, (57, 63, 72)), (19, 1, (57, 62, 66))]:
        for m in notes:
            d.put("strings", bow(m, 6 * length * d.beat + .9, 1.1), 6 * at - .5, 1.0 if at < 16 else .75, 0, True)
    for q, m in ((96, 70), (99, 74), (102, 70), (105, 67), (108, 72), (111, 69), (114, 66)):   # and at the end only a few notes of glass
        d.put("vibes", bars(m + 12, 2.6), q, .8)
    d.through("picked", band(90, 4300, 12, 18))
    return d.mix({"picked": (-23, -.15, .14, .16), "bass": (-25, 0, 0, .05), "whistle": (-25, .18, .10, .55), "strings": (-29, 0, 0, .45), "vibes": (-34, .4, 0, .7)})


def hope():
    """A minor that finds its way to C. Twenty-four bars of four, 132 beats a minute."""
    d = Desk(132, 96)
    am, f, c, g, e, em = (45, 57, 60, 64, 69), (41, 57, 60, 65, 69), (36, 55, 60, 64, 67), (43, 55, 59, 62, 67), (40, 56, 59, 64, 68), (40, 55, 59, 64, 67)
    chords = [am, f, c, g, am, f, e, e, c, g, am, em, f, c, g, g, am, f, c, g, f, g, e, e]
    for b, (root, *notes) in enumerate(chords):
        second = b >= 16
        for q in range(8):
            m = root + (7 if q in (3, 7) and root + 7 < 50 else 0)
            d.put("bass", bass(m, .30), 4 * b + q / 2, 1.0 if q % 4 == 0 else .72, .003)
        for q, loud, down in ((0, .9, True), (1, .6, True), (1.5, .5, False), (2, .8, True), (3, .6, True), (3.25, .35, False), (3.5, .55, False), (3.75, .35, False)):
            for j, m in enumerate(notes if down else notes[::-1]):
                d.put("chords", string(m, .34 if q % 1 else .46, .8, 0, 0, .22), 4 * b + q + .012 * j, loud, .002)
        d.put("drum", drum("kick"), 4 * b, 1.0)
        d.put("drum", drum("kick"), 4 * b + 2, .9)
        d.put("drum", drum("snare"), 4 * b + 1, .8)
        d.put("drum", drum("snare"), 4 * b + 2.5, .6)
        d.put("drum", drum("snare"), 4 * b + 3, .8)
        for q in range(8):
            d.put("ride" if second or 8 <= b < 16 else "hat", drum("ride" if second or 8 <= b < 16 else "hat"), 4 * b + q / 2, .9 if q % 2 == 0 else .5)
        if b % 8 == 7:
            for k in range(8):
                d.put("drum", drum("snare" if k < 5 else "tom"), 4 * b + 2 + k / 4, .35 + .07 * k)
        if b % 8 == 0:
            d.put("crash", drum("crash"), 4 * b, .9)
    tune = {0: [(0, 1.5, 64), (1.5, .5, 69), (2, 1, 72), (3, 1, 71)], 1: [(0, 2, 69), (2, 1, 72), (3, 1, 69)], 2: [(0, 1.5, 67), (1.5, .5, 64), (2, 2, 67)], 3: [(0, 1.5, 74), (1.5, .5, 71), (2, 2, 67)],
            4: [(0, 1.5, 72), (1.5, .5, 74), (2, 2, 76)], 5: [(0, 1, 77), (1, 1, 76), (2, 1, 72), (3, 1, 69)], 6: [(0, 1.5, 71), (1.5, .5, 68), (2, 2, 64)], 7: [(0, 1.8, 76)],
            8: [(0, 1, 67), (1, 1, 72), (2, 2, 76)], 9: [(0, 1.5, 74), (1.5, .5, 72), (2, 2, 71)], 10: [(0, 1, 72), (1, 1, 76), (2, 2, 81)], 11: [(0, 1.5, 79), (1.5, .5, 77), (2, 2, 76)],
            12: [(0, 1, 77), (1, .5, 76), (1.5, .5, 74), (2, 1, 72), (3, 1, 69)], 13: [(0, 1, 67), (1, 1, 72), (2, 2, 76)], 14: [(0, 2, 74), (2, .5, 76), (2.5, .5, 74), (3, 1, 71)], 15: [(0, 1.8, 74)],
            20: [(0, 1, 69), (1, 1, 72), (2, 2, 77)], 21: [(0, 1, 79), (1, .5, 77), (1.5, .5, 76), (2, 2, 74)], 22: [(0, 1.5, 76), (1.5, .5, 74), (2, 1, 71), (3, 1, 68)], 23: [(0, 1.8, 64)]}
    tune.update({b + 16: tune[b] for b in range(4)})
    for b, notes in tune.items():
        for q, long, m in notes:
            d.put("lead", string(m, long * d.beat + .35, 1.12, 1 if long >= 1.5 and q == 0 else 0, .22 if long >= 1.8 else 0), 4 * b + q, 1.0)
    # In the middle somebody whistles along, an octave higher; when the tune comes back, a trumpet has it, and a second one a third above.
    d.line("whistle", whistle([(4 * b + q, long, m + 12 if m < 74 else m) for b in range(8, 16) for q, long, m in tune[b]], d.beat))
    brass = [(4 * b + q, long * .92, m) for b in range(16, 24) for q, long, m in tune[b]]
    above = {64: 69, 69: 72, 72: 76, 71: 74, 67: 71, 74: 77, 77: 81, 79: 83, 76: 79, 68: 71}
    d.line("trumpet", trumpet(brass, d.beat))
    second = [(s, long, 68 if int(s) // 4 in (22, 23) and m == 64 else 80 if int(s) // 4 == 22 and m == 76 else 72 if int(s) // 4 == 18 and m == 67 else 67 if int(s) // 4 == 18 and m == 64 else above[m]) for s, long, m in brass]
    d.line("second", trumpet(second, d.beat))
    d.amp("chords", 1.4)
    d.amp("lead", 2.1, .12)
    return d.mix({"bass": (-24, 0, 0, .03), "chords": (-28, -.55, .30, 0), "drum": (-23, .05, 0, .14), "hat": (-39, .35, 0, .08), "ride": (-38, .35, 0, .12), "crash": (-36, -.2, 0, .3),
                  "lead": (-21, .12, .60, .06), "whistle": (-29, -.25, .12, .55), "trumpet": (-27, -.30, 0, .30), "second": (-30, -.45, 0, .32)})


SONGS = {"SongCalm": (calm, -26), "SongDark": (dark, -26), "SongSad": (sad, -26), "SongHope": (hope, -24)}


def heard(a):
    """How loud a piece is on the small loudspeaker of a phone, which leaves out what is low."""
    f = np.maximum(np.fft.rfftfreq(a.shape[1], 1 / RATE), .5)
    return np.fft.irfft(np.fft.rfft(a) * band(220, 8000, 12, 12)(f), a.shape[1]).std()


def main():
    for name in sys.argv[1:] or SONGS:
        make, loud = SONGS[name]
        kit.rng = np.random.default_rng([2034, *name.encode()])
        for made in (string, bass, bars, bow, drum, knell):
            made.cache_clear()
        a = make()
        a = a * 10 ** (loud / 20) / heard(a)
        a = np.tanh(a / .8) * .8
        raw = OUT / f"{name}.wav"
        save(raw, a)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(raw), "-c:a", "libvorbis", "-q:a", "4", "-map_metadata", "-1", str(OUT / f"{name}.ogg")], check=True)
        raw.unlink()
        print(f"{name}: goes round in {a.shape[1] / RATE:.4f} s, loudness {20 * np.log10(a.std()):.1f} dB, on a phone {20 * np.log10(heard(a)):.1f} dB, peak {np.abs(a).max():.2f}, {(OUT / f'{name}.ogg').stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
