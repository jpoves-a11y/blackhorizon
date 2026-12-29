"""Synthesises every sound of the flight prototype. Needs only numpy, and ffmpeg for the theme.

    python3 tools/audio/build_sounds.py [name ...]

All of them are placeholders: they follow the engine and the airflow correctly, but they are not recordings. Replace a
file in Assets/BlackHorizon/Audio by one of the same name and nothing else has to change. The loops must stay seamless
and mono, because the game places them in space.

Loops (Roar, Whine, Burner, Wind, Tyres, Cabin) are built from the frequencies that fit a whole number of times into
the file, so they have no seam. FlightSoundscape.cs changes their volume, pitch and brightness while flying.
"""

import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/BlackHorizon/Audio"
RATE = 32000
TAU = 2 * np.pi
rng = np.random.default_rng(2034)


# --- Building blocks ---------------------------------------------------------------------------------------------------

def time(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def band(low, high, below=12, above=12):
    """Amplitude over frequency: flat between two corners, falling by so many decibels per octave outside."""
    return lambda f: 1 / np.sqrt((1 + (low / f) ** (below / 3.01)) * (1 + (f / high) ** (above / 3.01)))


def noise(seconds, *shapes):
    """Noise that repeats without a seam, one standard deviation loud. Each shape is (gain, band)."""
    n = int(seconds * RATE)
    f = np.maximum(np.fft.rfftfreq(n, 1 / RATE), 0.5)
    amplitude = sum(gain * shape(f) for gain, shape in shapes)
    spectrum = amplitude * rng.normal(size=f.size) * np.exp(1j * TAU * rng.random(f.size))
    spectrum[0] = 0
    a = np.fft.irfft(spectrum, n)
    return a / a.std()


def sway(seconds, rate):
    """Slow, seamless and irregular movement, one standard deviation large."""
    return noise(seconds, (1.0, band(0.2, rate, 0, 24)))


def tone(seconds, frequency, wobble=0.0, rate=3.0):
    """A sine that fits the loop, its phase drifting by `wobble` radians."""
    whole = round(frequency * seconds) / seconds
    phase = wobble * sway(seconds, rate) if wobble else 0.0
    return np.sin(TAU * whole * time(seconds) + phase + TAU * rng.random())


def decay(seconds, half_life, attack=0.002):
    t = time(seconds)
    return 0.5 ** (t / half_life) * np.minimum(1, t / attack)


def glide(seconds, start, end, curve=1.0):
    """A sine whose pitch moves from one frequency to another."""
    t = time(seconds)
    f = start + (end - start) * (t / seconds) ** curve
    return np.sin(TAU * np.cumsum(f) / RATE)


def put(target, sound, at, gain=1.0, wrap=False):
    """Mixes a sound into another from a point in time on; `wrap` lets it run over the end into the beginning."""
    start = int(at * RATE)
    if wrap:
        index = (start + np.arange(sound.shape[-1])) % target.shape[-1]
        np.add.at(target, (..., index), sound * gain)
        return target
    end = min(target.shape[-1], start + sound.shape[-1])
    target[..., start:end] += sound[..., : end - start] * gain
    return target


def filtered(a, shape):
    n = a.shape[-1]
    f = np.maximum(np.fft.rfftfreq(2 * n, 1 / RATE), 0.5)
    return np.fft.irfft(np.fft.rfft(a, 2 * n) * shape(f), 2 * n)[..., :n]


def outdoors(a, seconds=1.2, wet=0.3):
    """Echoes from a wide open place."""
    tail = noise(seconds, (1.0, band(120, 2500, 6, 9))) * decay(seconds, seconds / 6, 0.03)
    n = a.size + tail.size
    b = np.fft.irfft(np.fft.rfft(a, n) * np.fft.rfft(tail, n), n)
    out = np.zeros(n)
    out[: a.size] = a
    return out + b * (wet * np.abs(a).max() / max(np.abs(b).max(), 1e-9))


# --- Loops: engine, air, ground, cabin -----------------------------------------------------------------------------------

def roar(s=5.0):
    """Jet noise: a broad hump around 200 Hz with the crackle of steepened pressure waves."""
    body = noise(s, (1.0, band(95, 330, 9, 6)), (0.16, band(900, 5200, 6, 9)))
    body *= 1 + 0.16 * sway(s, 7)
    crackle = np.maximum(noise(s, (1.0, band(260, 3800, 6, 9))) * (1 + 0.3 * sway(s, 11)) - 1.7, 0) ** 1.2
    return np.tanh((body + 0.55 * crackle + 0.35 * noise(s, (1.0, band(28, 62, 24, 18)))) * 0.55)


def whine(s=5.0):
    """Fan and compressor: blade tones over a faint comb of shaft harmonics."""
    a = sum(gain * tone(s, f, 0.5) * (1 + 0.18 * sway(s, 4)) for f, gain in
            [(1130, .30), (2260, .62), (2712, .24), (3390, .30), (4520, .22), (5650, .10), (6780, .07)])
    a += sum(0.030 * tone(s, 226 * k, 0.3) for k in range(2, 22))
    return a + 0.30 * noise(s, (1.0, band(1700, 7000, 12, 12))) * (1 + 0.15 * sway(s, 9))


def burner(s=5.0):
    """Afterburner: deep, dense and rough."""
    rumble = noise(s, (1.0, band(38, 135, 12, 6)), (0.22, band(300, 2400, 6, 6)))
    rumble *= 1 + 0.30 * sway(s, 18)
    tear = np.maximum(noise(s, (1.0, band(120, 2600, 6, 6))) - 1.25, 0) ** 1.1
    return np.tanh((rumble + 0.85 * tear) * 0.80)


def wind(s=5.0):
    """Air over the canopy."""
    a = noise(s, (1.0, band(240, 900, 6, 6)), (0.30, band(2200, 6500, 9, 9)))
    whistle = noise(s, (1.0, band(1040, 1120, 60, 60)), (0.6, band(1710, 1790, 60, 60)))
    return a * (1 + 0.20 * sway(s, 2.2)) + 0.13 * whistle * (1 + 0.5 * sway(s, 1.2))


def tyres(s=5.0):
    """Wheels on asphalt: rumble and the knock of joints and patches."""
    a = noise(s, (1.0, band(45, 210, 12, 9)), (0.20, band(500, 1800, 9, 9)))
    knock = noise(0.09, (1.0, band(60, 420, 12, 12))) * decay(0.09, 0.013)
    joints = np.zeros(int(s * RATE))
    for at in np.arange(0, s, s / 29):
        put(joints, knock, at + rng.uniform(0, 0.02), rng.uniform(0.4, 1.3), wrap=True)
    return a + 0.9 * joints


def cabin(s=5.0):
    """Air conditioning, avionics fans and the 400 Hz supply."""
    a = noise(s, (1.0, band(280, 2400, 9, 9))) * (1 + 0.05 * sway(s, 1))
    return a + 0.10 * tone(s, 400) + 0.05 * tone(s, 800) + 0.06 * tone(s, 118, 0.2) + 0.03 * tone(s, 1200)


# --- One-shots ----------------------------------------------------------------------------------------------------------

def click():
    return np.sin(TAU * 1900 * time(0.05)) * decay(0.05, 0.004, 0.0006) + 0.4 * noise(0.05, (1.0, band(2500, 9000))) * decay(0.05, 0.0022, 0.0004) * 0.4


def clack(depth, seconds=0.16):
    a = noise(seconds, (1.0, band(700, 3600, 12, 9))) * decay(seconds, 0.006, 0.0005) * 0.5
    return a + np.sin(TAU * depth * time(seconds)) * decay(seconds, 0.016, 0.001) + 0.25 * np.sin(TAU * depth * 5.3 * time(seconds)) * decay(seconds, 0.008, 0.0005)


def throttle_gate():
    return clack(210)


def throttle_gate_through():
    a = np.zeros(int(0.34 * RATE))
    put(a, clack(170), 0)
    return put(a, clack(105, 0.26), 0.075, 1.3)


def gear_moving(s=2.6):
    """Uplock lets go, then the pump works."""
    t = time(s)
    swell = np.minimum(1, t / 0.35) * np.clip((s - t) / 0.7, 0, 1)
    pump = sum(g * np.sin(TAU * np.cumsum(f * (1 + 0.05 * np.minimum(t, 1))) / RATE) for f, g in [(172, .5), (344, .32), (516, .2), (1032, .09), (1376, .06)])
    a = (pump * 0.42 + 0.22 * noise(s, (1.0, band(300, 1900, 9, 9)))) * swell
    put(a, clack(82, 0.3), 0.0, 1.5)
    return a


def gear_locked():
    a = np.zeros(int(0.7 * RATE))
    put(a, clack(74, 0.3), 0, 1.5)
    put(a, clack(92, 0.3), 0.12, 1.1)
    return outdoors(a, 0.4, 0.12)


def gear_blocked():
    a = np.zeros(int(0.36 * RATE))
    t = time(0.11)
    beep = np.tanh(3 * np.sin(TAU * 233 * t)) * np.minimum(1, np.minimum(t, 0.11 - t) / 0.006)
    put(a, beep, 0)
    return filtered(put(a, beep, 0.17), band(120, 1500))


def liftoff(s=0.9):
    """Struts reach their stops and the rumble is gone."""
    a = np.sin(TAU * 52 * time(s)) * decay(s, 0.07, 0.01) + 0.5 * noise(s, (1.0, band(90, 500))) * decay(s, 0.05, 0.004) * 0.5
    put(a, clack(96, 0.3), 0.06, 0.4)
    return a


def touchdown(s=1.1):
    """Tyres spin up with a chirp while the struts take the weight."""
    t = time(s)
    squeal = np.sin(TAU * np.cumsum(1180 - 420 * np.minimum(1, t / 0.22)) / RATE + 1.6 * noise(s, (1.0, band(20, 240))))
    chirp = (squeal * 0.55 + noise(s, (1.0, band(700, 3200, 12, 9))) * 0.32) * decay(s, 0.075, 0.012)
    thump = np.sin(TAU * (46 + 26 * np.exp(-t * 18)) * t) * decay(s, 0.085, 0.004) * 1.25
    return chirp + thump + 0.35 * noise(s, (1.0, band(60, 300))) * decay(s, 0.12, 0.01)


def scrape(s=1.3):
    """Metal on concrete."""
    t = time(s)
    rings = sum(g * np.sin(TAU * f * t + 2.2 * noise(s, (1.0, band(30, 500)))) for f, g in [(640, .5), (1130, .4), (1790, .34), (2670, .25)])
    grit = noise(s, (1.0, band(500, 6000, 6, 6))) * (1 + 0.6 * np.abs(noise(s, (1.0, band(6, 45)))))
    return (rings * 0.5 + grit * 0.6) * np.minimum(1, t / 0.02) * np.clip((s - t) / 0.9, 0, 1) ** 1.6


def overstress(s=1.0):
    """The airframe groans."""
    t = time(s)
    f = 96 + 26 * np.sin(TAU * 1.7 * t) + 5 * noise(s, (1.0, band(2, 14)))
    creak = np.maximum(np.sin(TAU * np.cumsum(f) / RATE), 0) ** 9
    a = filtered(creak - creak.mean(), lambda q: sum(np.exp(-((q - c) / w) ** 2) for c, w in [(310, 60), (720, 110), (1450, 220)]) + 0.05)
    return a / np.abs(a).max() * np.sin(np.pi * np.minimum(1, t / s)) ** 0.7


def crash(s=3.2):
    boom = np.sin(TAU * np.cumsum(38 + 62 * np.exp(-time(s) * 7)) / RATE) * decay(s, 0.24, 0.003) * 1.4
    blast = noise(s, (1.0, band(45, 700, 12, 6))) * decay(s, 0.20, 0.002)
    debris = noise(s, (1.0, band(900, 6500, 9, 6))) * decay(s, 0.16, 0.01) * (0.35 + 0.65 * np.maximum(noise(s, (1.0, band(8, 60))), 0))
    return outdoors(np.tanh(1.5 * (boom + blast + 0.45 * debris)), 2.4, 0.55)


def tear(s=1.5):
    """A wing or a fin comes off: a crack, sheet metal shrieking, rivets letting go one after another."""
    t = time(s)
    crack = noise(s, (1.0, band(70, 2600, 12, 6))) * decay(s, 0.035, 0.0008) * 1.7
    thud = np.sin(TAU * np.cumsum(44 + 52 * np.exp(-t * 14)) / RATE) * decay(s, 0.10, 0.003) * 1.1
    bend = 1 - 0.34 * np.minimum(1, t / 0.5) + 0.03 * noise(s, (1.0, band(4, 60)))
    shriek = sum(g * np.sin(TAU * np.cumsum(f * bend) / RATE + 1.4 * noise(s, (1.0, band(40, 700)))) for f, g in [(460, .5), (1010, .42), (1730, .34), (2890, .2)])
    shriek *= np.minimum(1, t / 0.03) * 0.5 ** (t / 0.17) * (0.55 + 0.45 * np.abs(noise(s, (1.0, band(9, 70)))))
    a = crack + thud + 0.55 * shriek
    for at in np.sort(rng.uniform(0.03, 0.75, 14)):
        put(a, clack(rng.uniform(190, 520), 0.12), at, rng.uniform(0.25, 0.75) * (1 - at))
    return outdoors(np.tanh(1.3 * a), 1.0, 0.22)


def debris(s=0.7):
    """A torn-off piece hits the ground."""
    ring = sum(g * np.sin(TAU * f * time(s)) * decay(s, h, 0.001) for f, g, h in [(143, .9, .05), (388, .5, .06), (871, .32, .045), (1490, .2, .03)])
    a = ring + noise(s, (1.0, band(110, 2400, 12, 6))) * decay(s, 0.03, 0.001) * 0.9
    for at, gain in [(0.11, .35), (0.19, .22), (0.24, .14)]:
        put(a, clack(240, 0.14), at, gain)
    return outdoors(a, 0.5, 0.15)


def repaired():
    """Two turns of a ratchet and a rising chord: the ground crew is done."""
    a = np.zeros(int(1.7 * RATE))
    for at in [0, .045, .09, .135, .26, .305, .35, .395]:
        put(a, clack(310, 0.09), at, 0.45)
    for f, at, g in [(440.0, .52, .7), (659.26, .62, .7), (880.0, .72, .55)]:
        put(a, bell(f, .95, .22), at, g)
    return a


def splash(s=3.0):
    t = time(s)
    slap = noise(s, (1.0, band(50, 620, 12, 6))) * decay(s, 0.09, 0.002) * 1.5
    rain = noise(s, (1.0, band(700, 6500, 9, 9))) * np.minimum(1, t / 0.25) * 0.5 ** (t / 0.55) * (0.8 + 0.25 * noise(s, (1.0, band(4, 40))))
    return outdoors(np.tanh(slap + 0.55 * rain), 1.5, 0.25)


def bell(frequency, s, half):
    t = time(s)
    return sum(g * np.sin(TAU * frequency * k * t) * 0.5 ** (t / (half / k ** 0.7)) for k, g in [(1, 1), (2, .28), (3, .10), (4.2, .05)]) * np.minimum(1, t / 0.006)


def landed():
    a = np.zeros(int(1.9 * RATE))
    for f, at, g in [(587.33, 0, .8), (880.0, .16, .8), (1174.66, .32, .6)]:
        put(a, bell(f, 1.5, .30), at, g)
    return a


def guide_step():
    a = np.zeros(int(0.9 * RATE))
    put(a, bell(880.0, .8, .14), 0, .7)
    return put(a, bell(1318.5, .75, .14), .09, .55)


def caution():
    a = np.zeros(int(0.62 * RATE))
    t = time(0.13)
    beep = (np.sin(TAU * 940 * t) + 0.3 * np.sin(TAU * 1880 * t)) * np.minimum(1, np.minimum(t, 0.13 - t) / 0.008)
    for at in (0, 0.2, 0.4):
        put(a, beep, at)
    return a


def pull_up():
    a = np.zeros(int(0.94 * RATE))
    whoop = glide(0.36, 520, 1500, 1.4)
    whoop = (whoop + 0.35 * np.tanh(3 * whoop)) * np.minimum(1, np.minimum(time(0.36), 0.36 - time(0.36)) / 0.012)
    put(a, whoop, 0)
    return put(a, whoop, 0.46)


# --- The fight: short and clear rather than true to life -------------------------------------------------------------------

def rush(s, start, end, curve=1.0):
    """Air whose brightness moves from one frequency to another."""
    steps = np.geomspace(min(start, end) / 1.5, max(start, end) * 1.5, 9)
    middle = np.log(start) + (np.log(end) - np.log(start)) * (time(s) / s) ** curve
    width = np.log(steps[1] / steps[0]) * 1.2
    return sum(noise(s, (1.0, band(f / 1.2, f * 1.2, 18, 18))) * np.exp(-((np.log(f) - middle) / width) ** 2) for f in steps)


def cannon(s=0.2):
    """One shot. The game plays twelve a second while the button is held."""
    t = time(s)
    thump = np.sin(TAU * np.cumsum(66 + 160 * np.exp(-t * 60)) / RATE) * decay(s, 0.022, 0.0008) * 1.2
    snap = noise(s, (1.0, band(600, 5200, 9, 9))) * decay(s, 0.010, 0.0004) * 0.5
    return np.tanh(1.4 * (thump + snap + 0.7 * noise(s, (1.0, band(120, 900, 9, 9))) * decay(s, 0.026, 0.0006)))


def missile_launch(s=1.7):
    """A thump, then a rush that goes away."""
    t = time(s)
    away = rush(s, 2300, 380, 0.6) * np.minimum(1, t / 0.05) * 0.5 ** (t / 0.36)
    rumble = noise(s, (1.0, band(60, 260, 12, 9))) * np.minimum(1, t / 0.03) * 0.5 ** (t / 0.28)
    return np.tanh(put((away + 0.7 * rumble) * np.clip((s - t) / 0.9, 0, 1), clack(88, 0.3), 0, 1.3))


def bomb_release(s=1.3):
    """The hook lets go, and the whistle everybody knows from cartoons."""
    t = time(s)
    whistle = glide(s, 1650, 720, 1.3) * np.minimum(1, t / 0.18) * np.clip((s - t) / 0.7, 0, 1) ** 1.5
    a = 0.30 * whistle + 0.05 * noise(s, (1.0, band(900, 2600, 12, 12))) * np.clip((s - t) / 0.7, 0, 1)
    put(a, clack(96, 0.26), 0, 1.2)
    return put(a, clack(150, 0.16), 0.07, 0.6)


def flares(s=1.0):
    """Six pops, one after another, and fizzing."""
    t = time(s)
    a = noise(s, (1.0, band(2600, 8000, 9, 9))) * np.minimum(1, t / 0.12) * 0.5 ** (t / 0.22) * np.clip((s - t) / 0.5, 0, 1) * 0.35
    for k in range(6):
        pop = np.sin(TAU * np.cumsum(180 + 260 * np.exp(-time(0.12) * 50)) / RATE) * decay(0.12, 0.018, 0.001)
        put(a, pop + 0.4 * noise(0.12, (1.0, band(900, 5000, 9, 9))) * decay(0.12, 0.008, 0.0005), 0.075 * k, 0.95 - 0.09 * k)
    return a


def beep(frequency, seconds, bite=1.0):
    t = time(seconds)
    a = np.sin(TAU * frequency * t) + 0.25 * np.sin(TAU * 2 * frequency * t)
    return np.tanh(bite * a) * np.minimum(1, np.minimum(t, seconds - t) / 0.006)


def lock_on():
    a = np.zeros(int(0.30 * RATE))
    put(a, beep(1396.9, 0.06), 0, 0.8)
    return put(a, beep(1864.7, 0.17), 0.08)


def targeted():
    """One slow beep: somebody takes aim."""
    return put(np.zeros(int(0.22 * RATE)), beep(622.3, 0.16, 1.6), 0)


def missile_coming():
    """One fast beep. The closer the missile, the faster the game repeats it."""
    return put(np.zeros(int(0.10 * RATE)), beep(1174.7, 0.075, 2.6), 0)


def explosion(s=1.9):
    t = time(s)
    boom = np.sin(TAU * np.cumsum(34 + 88 * np.exp(-t * 9)) / RATE) * decay(s, 0.20, 0.003) * 1.5
    blast = noise(s, (1.0, band(50, 900, 12, 6))) * decay(s, 0.15, 0.002) * 1.1
    crackle = np.maximum(noise(s, (1.0, band(700, 5200, 9, 6))) - 1.1, 0) * decay(s, 0.30, 0.05) * 0.9
    return outdoors(np.tanh(1.6 * (boom + blast + crackle)), 1.3, 0.4)


def target_destroyed():
    """Points."""
    a = np.zeros(int(1.3 * RATE))
    for f, at, g in [(659.26, 0, .7), (987.77, .09, .75), (1318.5, .18, .8), (1975.5, .27, .35)]:
        put(a, bell(f, 1.0, .20), at, g)
    return a


def dodged(s=1.1):
    """It goes past, and a small reward."""
    t = time(s)
    a = rush(s, 900, 2600, 1.0) * np.exp(-((t - 0.22) / 0.10) ** 2) + 0.7 * rush(s, 1500, 320, 0.7) * np.exp(-((t - 0.36) / 0.16) ** 2)
    a *= 0.7 / np.abs(a).max()
    put(a, bell(987.77, 0.6, .13), 0.38, 0.30)
    return put(a, bell(1480.0, 0.6, .13), 0.46, 0.30)


def aircraft_hit(s=0.9):
    """Something strikes the airframe."""
    ring = sum(g * np.sin(TAU * f * time(s)) * decay(s, h, 0.001) for f, g, h in [(97, 1.0, .07), (236, .55, .08), (571, .40, .06), (1210, .28, .05), (2330, .16, .03)])
    a = ring + noise(s, (1.0, band(160, 3800, 9, 6))) * decay(s, 0.030, 0.0006) * 1.2
    for at, gain in [(0.10, .40), (0.17, .30), (0.29, .18)]:
        put(a, clack(rng.uniform(260, 460), 0.12), at, gain)
    return np.tanh(1.3 * a)


def horn(frequency, seconds, half):
    """A dark brass note: harmonics that open and close with the loudness."""
    t = time(seconds)
    shape = np.minimum(1, t / 0.03) * 0.5 ** (np.maximum(0, t - 0.09) / half)
    return sum(np.sin(TAU * frequency * k * t + 0.3 * k) / k * shape ** (0.6 + 0.22 * k) for k in range(1, 9))


def fighters_coming(s=1.5):
    """Two low horn notes, the second one higher: somebody is coming."""
    a = np.zeros(int(s * RATE))
    for f, at, g in [(146.83, 0, .8), (220.0, 0, .35), (174.61, .24, 1.0), (261.63, .24, .45)]:
        put(a, horn(f, 1.2, .20), at, g)
    return outdoors(np.tanh(0.8 * a), 0.9, 0.22)


def fly_by(s=1.8):
    """A jet that passes: bright and high while it comes, dark and low once it has gone past."""
    t = time(s)
    past = 0.62
    swell = np.where(t < past, np.exp(-((t - past) / 0.20) ** 2), np.exp(-((t - past) / 0.42) ** 2))
    air = rush(s, 3300, 420, 0.7)
    body = noise(s, (1.0, band(70, 420, 12, 9)))
    bend = 300 + 260 / (1 + np.exp((t - past) / 0.05))
    howl = np.sin(TAU * np.cumsum(bend) / RATE) + 0.5 * np.sin(TAU * np.cumsum(1.5 * bend) / RATE)
    return np.tanh(1.3 * (0.8 * air + 0.9 * body + 0.18 * howl) * swell * np.clip((s - t) / 0.5, 0, 1))


def sky_clear():
    """All of them are gone: a chord that opens upwards and rests."""
    a = np.zeros(int(1.8 * RATE))
    for f, at, g in [(392.0, 0, .7), (587.33, .11, .7), (783.99, .22, .7), (1174.66, .33, .5)]:
        put(a, bell(f, 1.4, .34), at, g)
    return a


# --- Theme --------------------------------------------------------------------------------------------------------------

def theme():
    """Sketch of a menu theme: sixteen slow bars over a pulse, wrapped so that the end runs into the beginning."""
    beat = 60 / 72
    bar = 4 * beat
    length = 16 * bar
    n = int(round(length * RATE))
    dry, wet = np.zeros((2, n)), np.zeros((2, n))
    pitch = lambda m: 440 * 2 ** ((m - 69) / 12)

    def voice(m, seconds, partials, slope, attack, release, detune, vibrato=0.0):
        t = time(seconds)
        shape = np.minimum(1, t / attack) * np.clip((seconds - t) / release, 0, 1)
        shape = shape * shape * (3 - 2 * shape)
        bend = vibrato * np.sin(TAU * 4.7 * t) * np.minimum(1, t / 0.9)
        out = np.zeros((2, t.size))
        for side in range(2):
            f = pitch(m) * (1 + detune * (1 if side else -1))
            phase = TAU * f * t + bend + rng.uniform(0, TAU)
            for k in range(1, partials + 1):
                if f * k < 9000:
                    out[side] += np.sin(k * phase + rng.uniform(0, 0.4)) / k ** slope * np.minimum(1, t / (attack * (0.6 + 0.12 * k)))
        return out * shape

    chords = [(50, 57, 64, 65), (46, 58, 62, 65), (43, 58, 62, 69), (45, 57, 62, 64), (53, 57, 60, 62), (46, 57, 62, 65), (48, 55, 62, 64), (50, 57, 62, 64)]
    for i, chord in enumerate(chords):
        at = i * 2 * bar
        for j, m in enumerate(chord):
            for detune in (0.0011, 0.0029):
                put(wet, voice(m, 2 * bar + 1.6, 9, 1.75, 1.5, 2.0, detune), at, 0.050 if j else 0.075, wrap=True)
        root = chord[0] - 12
        for step in range(16):
            accent = 1.0 if step % 8 == 0 else 0.62 if step % 4 == 0 else 0.40
            t = time(0.6)
            note = (np.sin(TAU * pitch(root) * t) + 0.45 * np.sin(TAU * 2 * pitch(root) * t) + 0.18 * np.sin(TAU * 3 * pitch(root) * t)) * decay(0.6, 0.09, 0.008)
            put(dry, np.stack([note, note]), at + step * beat / 2, 0.16 * accent, wrap=True)
        if i % 2 == 0:
            t = time(1.4)
            drum = np.sin(TAU * np.cumsum(47 + 34 * np.exp(-t * 16)) / RATE) * decay(1.4, 0.16, 0.003) + 0.12 * noise(1.4, (1.0, band(120, 900))) * decay(1.4, 0.03)
            put(wet, np.stack([drum, drum]), at, 0.42, wrap=True)
            put(wet, np.stack([drum, drum]), at + 1.5 * bar, 0.20, wrap=True)

    # Horn line: (bar, beat, length in beats, note)
    for b, q, beats, m in [(4, 0, 3, 62), (4, 3, 1, 64), (5, 0, 4, 65), (6, 0, 2, 64), (6, 2, 2, 60), (7, 0, 4, 57),
                           (10, 0, 3, 65), (10, 3, 1, 67), (11, 0, 3, 69), (11, 3, 1, 67), (12, 0, 2, 64), (12, 2, 2, 67), (13, 0, 4, 64), (14, 0, 6, 62)]:
        put(wet, voice(m, beats * beat + 0.35, 7, 1.45, 0.16, 0.4, 0.0007, 0.35), b * bar + q * beat, 0.105, wrap=True)

    # A large hall; the tail wraps around as well.
    s = 3.4
    hall = np.stack([noise(s, (1.0, band(160, 3200, 6, 9))) * decay(s, 0.42, 0.02) for _ in range(2)])
    f = np.fft.rfft(np.pad(hall, ((0, 0), (0, n - hall.shape[1]))))
    echo = np.fft.irfft(np.fft.rfft(wet + 0.25 * dry) * f, n)
    return dry + wet * 0.75 + echo * (0.9 * np.abs(wet).max() / np.abs(echo).max())


# --- Files --------------------------------------------------------------------------------------------------------------

LOOPS = {"Roar": roar, "Whine": whine, "Burner": burner, "Wind": wind, "Tyres": tyres, "Cabin": cabin}
SHOTS = {
    "Click": (click, .45), "ThrottleGate": (throttle_gate, .5), "ThrottleGateThrough": (throttle_gate_through, .7), "GearMoving": (gear_moving, .55),
    "GearLocked": (gear_locked, .7), "GearBlocked": (gear_blocked, .4), "Liftoff": (liftoff, .55), "Touchdown": (touchdown, .9), "Scrape": (scrape, .8),
    "OverStress": (overstress, .6), "Crash": (crash, .97), "Splash": (splash, .9), "Landed": (landed, .42), "GuideStep": (guide_step, .36),
    "Caution": (caution, .42), "PullUp": (pull_up, .6), "Tear": (tear, .92), "Debris": (debris, .7), "Repaired": (repaired, .4),
    "Cannon": (cannon, .55), "MissileLaunch": (missile_launch, .75), "BombRelease": (bomb_release, .55), "Flares": (flares, .5), "LockOn": (lock_on, .34),
    "Targeted": (targeted, .34), "MissileComing": (missile_coming, .36), "Explosion": (explosion, .95), "TargetDestroyed": (target_destroyed, .42),
    "Dodged": (dodged, .5), "AircraftHit": (aircraft_hit, .85), "FightersComing": (fighters_coming, .5), "FlyBy": (fly_by, .8), "SkyClear": (sky_clear, .4),
}
LOOP_LOUDNESS = 0.16


def save(path, a):
    a = np.atleast_2d(a)
    data = (np.clip(a, -1, 1) * 32767).round().astype("<i2").T.tobytes()
    with wave.open(str(path), "wb") as w:
        w.setnchannels(a.shape[0])
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)


def main():
    global rng
    OUT.mkdir(parents=True, exist_ok=True)
    wanted = sys.argv[1:] or [*LOOPS, *SHOTS, "Theme"]
    for name in wanted:
        # Every file has its own random numbers, so changing one does not change the others.
        rng = np.random.default_rng([2034, *name.encode()])
        if name in LOOPS:
            a = LOOPS[name]()
            a = a * (LOOP_LOUDNESS / a.std())
            a = np.tanh(a / 0.9) * 0.9
            seam = abs(a[0] - a[-1]) / np.abs(np.diff(a)).max()
            save(OUT / f"{name}.wav", a)
            print(f"{name:20} loop {a.size / RATE:.1f} s, loudness {20 * np.log10(a.std()):.1f} dB, peak {np.abs(a).max():.2f}, step at the seam {seam:.2f} of the largest inside")
        elif name in SHOTS:
            make, peak = SHOTS[name]
            a = make()
            a = a / np.abs(a).max() * peak
            fade = min(a.size, int(0.01 * RATE))
            a[-fade:] *= np.linspace(1, 0, fade)
            save(OUT / f"{name}.wav", a)
            print(f"{name:20} shot {a.size / RATE:.2f} s, peak {peak:.2f}")
        elif name == "Theme":
            a = theme()
            a = np.tanh(a / np.abs(a).max() * 1.15) * 0.8
            raw = OUT / "Theme.wav"
            save(raw, a)
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(raw), "-c:a", "libvorbis", "-q:a", "4", "-map_metadata", "-1", str(OUT / "Theme.ogg")], check=True)
            raw.unlink()
            print(f"Theme                loop {a.shape[1] / RATE:.2f} s, stereo")
        else:
            raise SystemExit(f"No sound is called {name}.")


if __name__ == "__main__":
    main()
