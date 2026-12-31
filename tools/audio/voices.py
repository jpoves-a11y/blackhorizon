"""Speaks the whole story: the narrator and everybody else, each with a voice of their own, in English and in Spanish.

    python3 tools/audio/voices.py list                        # how much there is to say, and by whom
    python3 tools/audio/voices.py speak es [chapter ...]      # synthesises what is missing or has changed
    python3 tools/audio/voices.py pack  es [chapter ...]      # one MP3 for each chapter, and the index with the lips

The voices are synthetic: Supertonic 3 (OpenRAIL-M licence, runs offline on the processor), mixed and sized for each
person in cast.json. A line is found again by a number made of who says it and its English text, so a line that is
rewritten falls silent until this tool has spoken it again; `Tests/EditMode/VoiceTests.cs` tells which ones.

Needs numpy, scipy, soundfile, supertonic, and ffmpeg. `speak` listens to every line with faster-whisper and says it again
when a word is missing. The finished lines wait in a cache outside the project (VOICE_CACHE), so nothing is spoken twice.
"""

import difflib
import json
import os
import re
import subprocess
import sys
import time
import unicodedata
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
STORY = ROOT / "Assets/BlackHorizon/Data/Story"
OUT = ROOT / "Assets/BlackHorizon/Audio/Voices"
CAST = json.loads((Path(__file__).parent / "cast.json").read_text(encoding="utf-8"))
CACHE = Path(os.environ.get("VOICE_CACHE", Path.home() / ".cache/blackhorizon-voices"))
RATE = 24000
FRAME = 576             # samples in one frame of an MP3 at this rate: 24 milliseconds
KILOBITS = 32           # so one frame is exactly 96 bytes, and a line can be cut out of the file by its number
LIPS = 15               # shapes of the mouth in a second
NARRATOR = "_"


# --- What there is to say ----------------------------------------------------------------------------------------------

LINE = re.compile(r"^(after )?([a-z_]+)(?:, (\w+))?(?: \((.*?)\))?(?: \[(.*?)\])?: (.*)$")
SILENT = {"goal", "hint", "extra", "fail", "name", "call", "role", "about", "missing", "locked", "changed", "when", "where"}
BY_NARRATOR = {"title", "card", "ask", "report", "brief", "sofar", "text", "says"}


def number(who, english, call=-1):
    """The same sum as Voices.Id in Voices.cs: FNV-1a over UTF-8."""
    h = 2166136261
    for b in (who + "|" + english + (f"|{call}" if call >= 0 else "")).encode("utf-8"):
        h = (h ^ b) * 16777619 & 0xFFFFFFFF
    return f"{h:08x}"


def callsigns():
    text = (STORY / "00_people.txt").read_text(encoding="utf-8")
    block = re.search(r"^list you\.call\n(.*?)^end", text, re.M | re.S)[1].strip().split("\n")
    return [(a[2:], b[2:] if b.startswith("= ") else a[2:]) for a, b in zip(block[::2], block[1::2])]


def screenplay():
    """Every line that is heard: chapter, number, who, how, with which face, where, and the text in both languages."""
    calls, found, lines = callsigns(), set(), []
    for file in sorted(STORY.glob("*.txt")):
        chapter, air = "people", False
        rows = file.read_text(encoding="utf-8").split("\n")
        for i, row in enumerate(rows):
            word = row.split(" ")
            if word[0] in ("chapter", "side") and len(word) > 2:
                chapter = word[1]
            elif word[0] == "scene" or word[0] == "flight":
                air = False
            elif row == "fly":
                air = True
            m = LINE.match(row)
            if not m or m[2] in SILENT or i + 1 >= len(rows):
                continue
            who, face = m[2], m[3] or "calm"
            if m[1] or who in BY_NARRATOR:
                who = NARRATOR
            mood = (m[4] or "").split(" | ")[0]
            english = m[6]
            spanish = rows[i + 1][2:] if rows[i + 1].startswith("= ") else english
            place = "close" if who == NARRATOR else "radio" if air else "room"
            for call in range(len(calls)) if "{you.call}" in english else (-1,):
                key = number(who, english, call)
                if key in found:
                    continue
                found.add(key)
                en, es = english, spanish
                if call >= 0:
                    en, es = en.replace("{you.call}", calls[call][0]), es.replace("{you.call}", calls[call][1])
                lines.append({"chapter": chapter, "id": key, "who": who, "mood": mood, "face": face, "place": place, "en": en, "es": es})
    return [l for l in lines if "{" not in l["en"]]


# --- From writing to speech --------------------------------------------------------------------------------------------

ES = ("cero uno dos tres cuatro cinco seis siete ocho nueve diez once doce trece catorce quince dieciséis diecisiete dieciocho "
      "diecinueve veinte veintiuno veintidós veintitrés veinticuatro veinticinco veintiséis veintisiete veintiocho veintinueve").split()
ES_TENS = "- - - treinta cuarenta cincuenta sesenta setenta ochenta noventa".split()
ES_HUNDREDS = "- ciento doscientos trescientos cuatrocientos quinientos seiscientos setecientos ochocientos novecientos".split()
EN = ("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen "
      "nineteen").split()
EN_TENS = "- - twenty thirty forty fifty sixty seventy eighty ninety".split()
EN_DAYS = {1: "first", 2: "second", 3: "third", 4: "fourth", 5: "fifth", 7: "seventh", 8: "eighth", 9: "ninth", 10: "tenth",
           12: "twelfth", 14: "fourteenth", 17: "seventeenth", 19: "nineteenth", 20: "twentieth", 23: "twenty-third",
           25: "twenty-fifth", 28: "twenty-eighth", 31: "thirty-first"}


def words(n, lang):
    if lang == "es":
        if n < 30:
            return ES[n]
        if n < 100:
            return ES_TENS[n // 10] + (f" y {ES[n % 10]}" if n % 10 else "")
        if n == 100:
            return "cien"
        if n < 1000:
            return ES_HUNDREDS[n // 100] + (" " + words(n % 100, lang) if n % 100 else "")
        head = "mil" if n < 2000 else words(n // 1000, lang) + " mil"
        return head + (" " + words(n % 1000, lang) if n % 1000 else "")
    if n < 20:
        return EN[n]
    if n < 100:
        return EN_TENS[n // 10] + (f"-{EN[n % 10]}" if n % 10 else "")
    if n < 1000:
        return EN[n // 100] + " hundred" + (" and " + words(n % 100, lang) if n % 100 else "")
    return words(n // 1000, lang) + " thousand" + ((" " if n % 1000 > 99 else " and ") + words(n % 1000, lang) if n % 1000 else "")


def spoken(text, lang):
    """Numbers, times and names in capitals as they are said."""
    def clock(m):
        h, s = int(m[1]), int(m[2])
        if lang == "es":
            return words(h, lang).replace("uno", "una") + (" cero " if s < 10 else " ") + words(s, lang)
        return words(h, lang) + (" oh " if s < 10 else " ") + words(s, lang)

    text = re.sub(r"\b(\d\d?):(\d\d)\b", clock, text)
    if lang == "en":
        text = re.sub(r"\b(\d\d?) (January|February|March|April|November|December)\b",
                      lambda m: f"the {EN_DAYS[int(m[1])]} of {m[2]}", text)
        text = re.sub(r"\b(19|20)(\d\d)\b", lambda m: words(int(m[1]), lang) + " " + words(int(m[2]), lang), text)
        text = re.sub(r"\b117\b", "one seventeen", text)
    text = re.sub(r"\b\d{1,3}[.,]\d{3}\b", lambda m: words(int(re.sub(r"\D", "", m[0])), lang), text)
    text = re.sub(r"\d+", lambda m: words(int(m[0]), lang), text)
    # Whole words in capitals are shouted or are names; the synthesiser would spell some of them out.
    text = re.sub(r"\b[A-ZÁÉÍÓÚÑ]{4,}\b", lambda m: m[0].capitalize(), text)
    text = re.sub(r"\b(YA|SÉ|KNOW|NOW|WHEN|MUM)\b", lambda m: m[0].lower(), text)
    text = text.replace("«", "").replace("»", "").replace('"', "").replace("—", "...")
    return re.sub(r"\s+", " ", text).strip()


# --- The voices --------------------------------------------------------------------------------------------------------

class Voices:
    def __init__(self, threads=2):
        from supertonic import TTS
        from supertonic.core import Style
        self.tts, self.Style, self.styles = TTS(auto_download=True, intra_op_num_threads=threads), Style, {}

    def style(self, mix):
        """A voice between the ten that come with the model."""
        key = json.dumps(mix, sort_keys=True)
        if key not in self.styles:
            total = sum(mix.values())
            parts = [(w / total, self.tts.get_voice_style(voice_name=v)) for v, w in mix.items()]
            self.styles[key] = self.Style(sum(w * s.ttl for w, s in parts).astype(np.float32),
                                          sum(w * s.dp for w, s in parts).astype(np.float32))
        return self.styles[key]

    def say(self, line, lang, take):
        from scipy.signal import resample_poly
        part = CAST[line["who"]] if line["who"] in CAST else CAST["*"]
        size, speed = part.get("size", 1.0), part.get("speed", 1.0) * (1.06 if line["place"] == "radio" else 1.0)
        if "quiet" in line["mood"] or "whisper" in line["mood"]:
            speed *= 0.9
        np.random.seed((int(line["id"], 16) + 7919 * take) % 2**32)
        sound, _ = self.tts.synthesize(spoken(line[lang], lang), voice_style=self.style(part["mix"]), lang=lang, total_steps=10,
                                       speed=float(np.clip(speed * size, 0.7, 1.6)))
        # A bigger body is a slower record: deeper, and with a longer throat.
        up, down = round(RATE / 100 * size), 441
        return resample_poly(np.asarray(sound).squeeze(), up, down).astype(np.float32)


def plain(text):
    text = unicodedata.normalize("NFD", text.lower())
    return re.sub(r"[^a-z0-9 ]", "", "".join(c for c in text if unicodedata.category(c) != "Mn")).split()


class Listener:
    """Writes down what it hears, so that a line with a missing word is noticed."""
    def __init__(self, threads=2):
        from faster_whisper import WhisperModel
        self.quick = WhisperModel("base", device="cpu", compute_type="int8", cpu_threads=threads)
        self.careful, self.threads = None, threads

    def hears(self, sound, text, lang):
        from scipy.signal import resample_poly
        heard = resample_poly(sound, 2, 3).astype(np.float32)
        want = "".join(plain(spoken(text, lang)))

        def share(model):
            parts, _ = model.transcribe(heard, language=lang, beam_size=1, without_timestamps=True, condition_on_previous_text=False)
            got = "".join(plain(spoken(" ".join(p.text for p in parts), lang)))
            return difflib.SequenceMatcher(None, want, got, autojunk=False).ratio()

        best = share(self.quick)
        if best < 0.93:
            if self.careful is None:
                from faster_whisper import WhisperModel
                self.careful = WhisperModel("small", device="cpu", compute_type="int8", cpu_threads=self.threads)
            best = max(best, share(self.careful))
        return best


def cached(line, lang):
    part = CAST.get(line["who"], CAST["*"])
    key = number(line["who"], line[lang] + line["mood"] + line["place"][:1] + json.dumps(part, sort_keys=True))
    return CACHE / lang / f"{line['id']}-{key}.npz"


def speak(lang, chapters, threads=2):
    todo = [l for l in screenplay() if (not chapters or l["chapter"] in chapters) and not cached(l, lang).exists()]
    print(f"{lang}: {len(todo)} lines to say", flush=True)
    if not todo:
        return
    (CACHE / lang).mkdir(parents=True, exist_ok=True)
    voices, listener, start, seconds = Voices(threads), Listener(threads), time.time(), 0.0
    for i, line in enumerate(todo):
        best, heard = None, -1.0
        letters = max(4, len(spoken(line[lang], lang)))
        for take in range(4):
            sound = voices.say(line, lang, take)
            share = listener.hears(sound, line[lang], lang)
            # Far too long or short for its letters: something was said twice, or left out.
            pace = letters / (len(sound) / RATE)
            if letters > 24 and not 7 < pace < 26:
                share -= 0.2
            if share > heard:
                best, heard = sound, share
            if share > 0.93 or letters < 12 and share > 0.6:
                break
        np.savez_compressed(cached(line, lang), sound=np.int16(np.clip(best, -1, 1) * 32000), heard=heard)
        seconds += len(best) / RATE
        if heard < 0.85:
            print(f"  ? {heard:.2f} {line['who']}: {line[lang][:110]}", flush=True)
        if i % 50 == 49:
            print(f"{i + 1}/{len(todo)}, {seconds / 60:.1f} min of speech in {(time.time() - start) / 60:.1f} min", flush=True)
    print(f"done: {seconds / 60:.1f} min of speech in {(time.time() - start) / 60:.1f} min", flush=True)


if __name__ == "__main__":
    what, rest = sys.argv[1], sys.argv[2:]
    if what == "list":
        per = {}
        for l in screenplay():
            n, c = per.get(l["who"], (0, 0))
            per[l["who"]] = (n + 1, c + len(l["es"]))
        for who, (n, c) in sorted(per.items(), key=lambda x: -x[1][1]):
            print(f"{who:10} {n:5} lines {c:7} letters")
        print(sum(n for n, c in per.values()), "lines,", sum(c for n, c in per.values()), "letters")
    elif what == "speak":
        speak(rest[0], rest[1:], int(os.environ.get("THREADS", 2)))
    elif what == "pack":
        from voice_pack import pack
        pack(rest[0], rest[1:])
