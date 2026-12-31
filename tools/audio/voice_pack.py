"""Makes the sound files of the story out of what voices.py has spoken: rooms and radios around the voices, lips for the faces.

    python3 tools/audio/voices.py pack es [chapter ...]      (this file is only its workshop)

For each language there is a folder with one MP3 for each chapter and Voices.json, which says where each line is. All frames of these
files have the same length (24 milliseconds) and the same size (96 bytes), and none of them borrows from its neighbour. So a page that
wants one line fetches the file once, cuts the frames out of it by their number, and only decodes those.
"""

import json
import os
import subprocess
import tempfile
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from scipy.ndimage import maximum_filter1d, uniform_filter1d
from scipy.signal import butter, fftconvolve, sosfilt, sosfiltfilt

from voices import FRAME, KILOBITS, LIPS, OUT, RATE, cached, screenplay, spoken

GAP = 6                 # silent frames between two lines
LEAD = 2                # frames that are given along before a line, because a decoder needs a run-up
DELAY = 1105            # samples by which an MP3 by LAME comes out later than it went in
LOUD = 0.105            # root mean square of what is spoken, everywhere the same
# Who is always heard through something, wherever they are.
THROUGH = {"reave": "phone", "voice": "radio", "polite": "tape", "news": "set", "command": "radio"}
# How much louder or softer something is said, decibels.
FORCE = {"wide": 1.5, "hard": 0.4, "sad": -1.6}


# --- Rooms and radios --------------------------------------------------------------------------------------------------

def band(x, low, high, order=2):
    return sosfilt(butter(order, (low, min(high, RATE * .49)), "band", fs=RATE, output="sos"), x)


def speech(x):
    """Where somebody speaks: the loudness in steps of ten milliseconds, and what is louder than a breath."""
    n = RATE // 100
    y = sosfilt(butter(2, 150, "high", fs=RATE, output="sos"), x)
    e = np.sqrt(np.add.reduceat(y ** 2, np.arange(0, len(y), n)) / n + 1e-12)
    return e, e > max(e.max() * 0.06, 1e-3)


def trim(x):
    e, there = speech(x)
    i = np.flatnonzero(there)
    if not len(i):
        return x
    n = RATE // 100
    x = x[max(0, (i[0] - 4) * n):(i[-1] + 9) * n].copy()
    ramp = np.linspace(0, 1, 5 * n // 2)
    x[:len(ramp)] *= ramp
    x[-4 * n:] *= np.linspace(1, 0, min(len(x), 4 * n)) ** 1.5
    return x


def level(x, db=0.0):
    """The same loudness for everybody, and no peak above the edge."""
    e, there = speech(x)
    x = x * LOUD * 10 ** (db / 20) / max(np.sqrt((e[there] ** 2).mean()) if there.any() else 1, 1e-4)
    # What is loud within a sentence comes down a little, what is soft comes up.
    env = uniform_filter1d(maximum_filter1d(np.abs(x), RATE // 50), RATE // 25) + 1e-4
    x = x * np.clip((env / (LOUD * 2.2)) ** -0.28, 0.55, 1.5)
    peak = 0.88
    over = np.abs(x) > peak * .7
    return np.where(over, np.sign(x) * peak * (.7 + .3 * np.tanh((np.abs(x) / peak - .7) / .3)), x)


def room(x, wet, size=0.012, tail=0.16, seed=3, dark=4200):
    """A few walls close by."""
    r = np.random.default_rng(seed)
    n = int(tail * 3 * RATE)
    h = r.normal(size=n) * np.exp(-np.arange(n) / RATE / tail * 3.0) * 0.05
    h[:int(size * RATE)] = 0
    for k in range(7):
        h[int(size * RATE * (1 + k * r.uniform(.5, .9)))] += r.choice((-1, 1)) * .5 * .72 ** k
    h = sosfilt(butter(1, dark, fs=RATE, output="sos"), h)
    x = np.concatenate((x, np.zeros(int(tail * RATE))))
    y = fftconvolve(x, h)[:len(x)]
    return x + y * wet


def through(x, place, rng):
    """What is between the mouth and the ear."""
    n = len(x)
    if place == "close":            # the narrator, a hand's breadth away
        low = sosfilt(butter(1, 170, fs=RATE, output="sos"), x)
        return room(x + low * .35, .05, .006, .08)
    if place == "room":
        return room(x, .26)
    if place == "phone":            # the loudspeaker of an old telephone on the wall of a kitchen
        y = band(x, 330, 3300)
        return room(np.tanh(y * 5) / 5 + band(y, 1200, 2300, 1) * .6, .34, .010, .14)
    if place == "tape":
        t = np.arange(n) / RATE
        y = np.interp(t + .0011 * np.sin(t * 5.1) + .0004 * np.sin(t * 37), t, x)
        y = band(y, 220, 4200)
        return np.tanh(y * 4) / 4 + band(rng.normal(size=n), 900, 6000, 1) * .010
    if place == "set":              # a television on top of a fridge
        return room(band(x, 230, 5200), .22, .008, .10)
    # The radio: narrow, a little too loud for its loudspeaker, a click before and after it, and a hiss that is only there with the voice.
    y = band(x, 330, 3300)
    y = np.tanh(y * 6.5) / 6.5 + band(y, 1500, 2700, 1) * .55
    hiss = band(rng.normal(size=n), 700, 5200, 1)
    y = y + hiss * .012
    k = int(.045 * RATE)
    click = band(rng.normal(size=k), 500, 4500, 1) * np.exp(-np.arange(k) / RATE * 95) * .30
    end = band(rng.normal(size=2 * k), 600, 4800, 1) * np.exp(-np.arange(2 * k) / RATE * 38) * .22
    y = np.concatenate((np.zeros(k), y, np.zeros(2 * k)))
    y[:k] += click
    y[-2 * k:] += end
    return y


# --- Lips --------------------------------------------------------------------------------------------------------------

SPANISH = [("ch", "ie"), ("ll", "i"), ("rr", "e"), ("qu", "u"), ("gu(?=[eiéí])", "e"), ("h", ""), ("[bvmp]", "m"), ("f", "f"), ("[aá]", "A"), ("[eé]", "E"), ("[ií]", "I"),
           ("[oó]", "O"), ("[uúüw]", "U"), ("y(?![aeiouáéíóú])", "I"), ("[szc](?=[eiéí])", "i"), ("[sz]", "i"), ("[dtnlrñjgkcxy]", "e")]
ENGLISH = [("tion", "iUe"), ("igh", "AI"), ("eigh", "EI"), ("ough", "O"), ("augh", "O"), ("ee|ea|ie(?=\\w)", "I"), ("oo", "U"), ("ou|ow(?=\\w)", "AU"), ("ow", "O"), ("oa", "O"),
           ("oi|oy", "OI"), ("ai|ay|ei|ey", "EI"), ("au|aw", "O"), ("ew|ue", "U"), ("[aio](?=[^aeiou\\W]e\\b)", "Q"), ("e\\b", ""), ("ph|gh", "f"), ("th", "e"), ("sh|ch", "u"),
           ("ck|ng|nk", "e"), ("wh|w", "u"), ("qu", "eu"), ("[bmp]", "m"), ("[fv]", "f"), ("ar", "A"), ("or", "O"), ("er|ir|ur", "E"), ("a", "A"), ("e", "E"), ("i", "I"), ("y\\b", "I"),
           ("y", "i"), ("o", "O"), ("u", "A"), ("[szxj]", "i"), ("[cdtnlrgkhq]", "e")]
LONG = {"A": 1.25, "E": 1.0, "I": 0.95, "O": 1.15, "U": 0.95, "Q": 1.4, "m": 0.75, "f": 0.85, "e": 0.50, "i": 0.75, "u": 0.75}


def mouth(text, lang):
    """The shapes that a text makes, as (letter, usual length, what it sounds like) for each phrase between two pauses."""
    import re
    phrases = []
    for phrase in re.split(r"[.,;:!?¡¿…()]+\s*", spoken(text, lang).lower()):
        shapes = []
        for word in re.findall(r"[\w']+", phrase):
            word = word.replace("'", "")
            i = 0
            while i < len(word):
                for pattern, out in SPANISH if lang == "es" else ENGLISH:
                    m = re.compile(pattern).match(word, i)
                    if m:
                        shapes += [(c.lower() if c != "Q" else "a", LONG[c], "V" if c.isupper() else "m" if c in "m" else "s" if c in "if" else "c") for c in out]
                        i = m.end()
                        break
                else:
                    i += 1
            if shapes:
                shapes[-1] = (shapes[-1][0], shapes[-1][1] * 1.15, shapes[-1][2])
        if shapes:
            phrases.append(shapes)
    return phrases


def lips(x, text, lang):
    """One letter for each fifteenth of a second. The text says which shapes follow each other, the sound says when."""
    rate = 60
    n = RATE // rate
    count = -(-len(x) // n)
    y = np.pad(x, (0, count * n - len(x)))
    loud = np.sqrt((sosfilt(butter(2, (150, 3500), "band", fs=RATE, output="sos"), y).reshape(count, n) ** 2).mean(1) + 1e-12)
    hiss = np.sqrt((sosfilt(butter(2, 4500, "high", fs=RATE, output="sos"), y).reshape(count, n) ** 2).mean(1) + 1e-12)
    top = np.percentile(loud, 95) + 1e-6
    l = np.clip(20 * np.log10(loud / top + 1e-6) / 30 + 1, 0, 1)                    # 1 as loud as a vowel, 0 silence
    h = np.clip(hiss / (loud + hiss + 1e-6) * 2, 0, 1)
    phrases = mouth(text, lang)
    if not phrases or count < 6:
        return "x" * max(1, count * LIPS // rate)
    # Before, between and after the phrases there may be silence, or not.
    states = [("x", 0.0, "x")]
    for p in phrases:
        states += p + [("x", 0.0, "x")]
    kind = np.array([s[2] for s in states])
    size = np.array([s[1] for s in states])
    speaks = l > .32
    tempo = max(speaks.sum(), 1) / size.sum()                                      # frames for a shape of length 1
    cost = np.stack([np.where(kind == "V", (1 - l[t]) * 1.5 + h[t] * .5, np.where(kind == "m", l[t] * .9 + h[t] * .5, np.where(
        kind == "s", (1 - h[t]) * .8 + .1, np.where(kind == "x", l[t] * 3.2, .45 + l[t] * .1)))) for t in range(count)])
    due = size * tempo
    # When each shape would come if everybody spoke evenly: it holds the way together where the sound says little.
    said = np.cumsum(speaks) / max(speaks.sum(), 1)
    want = (np.cumsum(size) - size / 2) / size.sum()
    m = len(states)
    best = np.full((count, m), np.inf)
    back = np.zeros((count, m), np.int8)
    best[0, 0], best[0, 1] = cost[0, 0], cost[0, 1]
    leave = np.where(kind == "x", 0.0, 1.1 / np.maximum(due, .6))                   # going on costs less the shorter a shape is
    stay = np.where(kind == "x", 0.0, .5 / np.maximum(due, .6))
    for t in range(1, count):
        far = ((said[t] - want) * size.sum() / 9) ** 2 * np.where(kind == "x", 0, .10)
        a = best[t - 1] + stay
        b = np.r_[np.inf, best[t - 1][:-1]]
        # A pause that is not there is stepped over, and so is a short consonant.
        skip = np.r_[np.inf, np.inf, np.where((kind[1:-1] == "x") | (kind[1:-1] == "c"), best[t - 1][:-2] + np.where(kind[1:-1] == "x", .0, .5), np.inf)]
        s = np.stack((a, b, skip))
        k = s.argmin(0)
        back[t], best[t] = k, s[k, np.arange(m)] + cost[t] + far
    way = np.empty(count, int)
    way[-1] = m - 1 if best[-1, m - 1] <= best[-1, m - 2] + 6 else m - 2
    for t in range(count - 1, 0, -1):
        way[t - 1] = way[t] - back[t, way[t]]
    out = []
    step = rate // LIPS
    for i in range(0, count, step):
        seen = [states[s] for s in way[i:i + step]]
        letters = [s[0] for s in seen]
        # Lips that meet are what one notices, so one moment of it is enough.
        shut = [c for c in letters if c in "mf"]
        c = shut[0] if shut and out[-1:] != ["m"] else max(set(letters), key=letters.count)
        if l[i:i + step].max() < .22:
            c = "x"
        out.append(c)
    return "".join(out)


# --- Files -------------------------------------------------------------------------------------------------------------

def finish(job):
    line, lang = job
    x = np.load(cached(line, lang))["sound"].astype(np.float32) / 32000
    x = trim(x)
    place = THROUGH.get(line["who"], line["place"])
    before = int(.045 * RATE) if place == "radio" else 0
    shapes = lips(x, line[lang], lang)
    if before:
        shapes = "x" + shapes
    rng = np.random.default_rng(int(line["id"], 16))
    y = level(through(level(x), place, rng), FORCE.get(line["face"], 0) - (3 if "quiet" in line["mood"] or "whisper" in line["mood"] else 0))
    return line["id"], np.int16(np.clip(y, -1, 1) * 32700), shapes


def pack(lang, chapters=(), out=None):
    folder = (out or OUT) / lang
    folder.mkdir(parents=True, exist_ok=True)
    index = folder / "Voices.json"
    old = {l["id"]: l for l in json.loads(index.read_text())["lines"]} if index.exists() else {}
    lines = [l for l in screenplay() if cached(l, lang).exists()]
    missing = len(screenplay()) - len(lines)
    todo = {}
    for l in lines:
        if not chapters or l["chapter"] in chapters:
            todo.setdefault(l["chapter"], []).append(l)
    new = {}
    with ProcessPoolExecutor(int(os.environ.get("THREADS", 3))) as pool:
        done = pool.map(finish, [(l, lang) for ls in todo.values() for l in ls], chunksize=8)
        for chapter, ls in todo.items():
            sound, at, entries = [np.zeros(GAP * FRAME, np.int16)], GAP, []
            for _ in ls:
                key, y, shapes = next(done)
                frames = -(-(len(y) + DELAY) // FRAME)
                entries.append(dict(id=key, pack=chapter, at=at, count=frames, lips=shapes))
                sound.append(np.pad(y, (0, (frames + GAP) * FRAME - len(y))))
                at += frames + GAP
            sound = np.concatenate(sound)
            with tempfile.TemporaryDirectory() as t:
                raw = f"{t}/a.raw"
                sound.tofile(raw)
                subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(RATE), "-ac", "1", "-i", raw, "-c:a", "libmp3lame", "-b:a", f"{KILOBITS}k", "-reservoir", "0",
                                "-compression_level", "0", "-write_xing", "0", "-id3v2_version", "0", "-map_metadata", "-1", str(folder / f"{chapter}.mp3")], check=True)
            size = (folder / f"{chapter}.mp3").stat().st_size
            if size % 96:
                raise SystemExit(f"{chapter}: the frames are not all of the same size")
            new.update({e["id"]: e for e in entries})
            print(f"{lang}/{chapter}: {len(ls)} lines, {len(sound) / RATE / 60:.1f} min, {size / 1e6:.2f} MB", flush=True)
    keep = {i: l for i, l in old.items() if l["pack"] not in todo} | new
    rows = ",\n".join(json.dumps(l, separators=(",", ":")) for l in keep.values())
    index.write_text(f'{{"rate":{RATE},"frame":{FRAME},"bytes":{KILOBITS * 3},"beats":{LIPS},"lines":[\n{rows}\n]}}\n')
    print(f"{lang}: {len(keep)} lines in the index, {missing} not spoken yet")
