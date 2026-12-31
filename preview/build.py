"""Builds the browser preview into preview/dist.

    python3 preview/build.py            everything
    python3 preview/build.py web        only the page, scripts and shaders
    python3 preview/build.py art        only textures, models and sounds
    python3 preview/build.py voices     only what is spoken in the story
    python3 preview/build.py films      only the films of the story
    python3 preview/build.py runtime    only the C# core, compiled to WebAssembly

Needs Python 3.10+ with numpy and pillow, ffmpeg, and for the runtime the .NET 10 SDK with the wasm-tools workload.
"""

import base64
import json
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
ART = ROOT / "Assets/BlackHorizon/Art"
DATA = ROOT / "Assets/BlackHorizon/Data"
SHADERS = ROOT / "Assets/BlackHorizon/Shaders/Library"
DIST = HERE / "dist"
LEAD = 0.25                  # Seconds of a loop that are there twice. As in web/sound.js.


def fresh(name):
    folder = DIST / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    return folder


def web():
    DIST.mkdir(exist_ok=True)
    for f in (HERE / "web").iterdir():
        shutil.copy(f, DIST / f.name)
    folder = fresh("shaders")
    for f in SHADERS.glob("*.hlsl"):
        # Served as plain text everywhere.
        shutil.copy(f, folder / f"{f.stem}.txt")
    folder = fresh("data")
    for f in ["Aircraft/kestrel.json", "Aircraft/kestrel_rig.json", "Combat/weapons.json", "Text/texts.json"]:
        shutil.copy(DATA / f, folder / Path(f).name)
    story = sorted((DATA / "Story").glob("*.txt"))
    (folder / "story.json").write_text(json.dumps({"names": [f.name for f in story], "texts": [f.read_text("utf-8") for f in story]}, ensure_ascii=False), "utf-8")
    shutil.copy(ART / "Story/Faces/Faces.json", folder / "Faces.json")
    shutil.copy(ART / "Story/Films/Films.json", folder / "Films.json")
    check_texts()
    folder = fresh("fonts")
    for f in ["Barlow-Regular.ttf", "Barlow-Medium.ttf", "BarlowCondensed-SemiBold.ttf", "Barlow-OFL.txt"]:
        shutil.copy(ART / "Fonts" / f, folder / f)


def check_texts():
    """Every key the page asks for must be in the text table."""
    known = {e["key"] for e in json.loads((DATA / "Text/texts.json").read_text("utf-8"))["entries"]}
    asked = set(re.findall(r'data-t="([^"]+)"', (HERE / "web/index.html").read_text("utf-8")))
    script = "".join((HERE / "web" / f).read_text("utf-8") for f in ["main.js", "story.js"])
    asked |= set(re.findall(r"""['"`]((?:menu|free|settings|arrange|record|pause|landing|lost|loading|hint|about|story)\.[A-Za-z.]+)['"`]""", script))
    if missing := asked - known:
        sys.exit(f"Missing in texts.json: {sorted(missing)}")


def runtime():
    with tempfile.TemporaryDirectory() as t:
        subprocess.run(["dotnet", "publish", "-c", "Release", "-v", "quiet", str(HERE / "host"), "-o", t], check=True)
        folder = fresh("runtime")
        for f in (Path(t) / "wwwroot/_framework").iterdir():
            if f.suffix in (".wasm", ".js"):
                shutil.copy(f, folder / f.name)
        # The runtime's own licence travels with it.
        sdk = Path(shutil.which("dotnet")).resolve().parent
        for f in ["LICENSE.txt", "ThirdPartyNotices.txt"]:
            shutil.copy(sdk / f, folder / f)


def art():
    import numpy as np
    from PIL import Image

    Image.MAX_IMAGE_PIXELS = None
    folder = fresh("art")

    def load(path, size=None):
        image = Image.open(ART / path)
        return image.resize(size, Image.LANCZOS if image.width <= 4096 else Image.BOX) if size and image.size != size else image

    def store(image, name, kind, quality=88):
        """Rows are written bottom-up, so that the first row a texture receives lies at v = 0, as in Unity."""
        image = image.convert("L" if image.mode == "L" else "RGB").transpose(Image.FLIP_TOP_BOTTOM)
        if kind == "photo":
            image.save(folder / f"{name}.webp", quality=quality, method=6)
        elif kind == "data":
            image.save(folder / f"{name}.jpg", quality=quality, subsampling=0, optimize=True)
        else:
            image.save(folder / f"{name}.webp", lossless=True, method=6)

    def raw(name, data):
        """As text: hosts that check file types refuse unknown binary files."""
        (folder / f"{name}.txt").write_bytes(base64.b64encode(data))

    kestrel = "Aircraft/Kestrel"
    for name, base, detail in [("Kestrel", 2048, 2048), ("KestrelCockpit", 2048, 1024)]:
        key = name.lower()
        store(load(f"{kestrel}/{name}_BaseColor.jpg", (base, base)), f"{key}_base", "photo", 90)
        store(load(f"{kestrel}/{name}_Normal.png", (detail, detail)), f"{key}_bump", "data", 90)
        r, g, _, a = load(f"{kestrel}/{name}_Mask.png", (1024, 1024)).split()
        store(Image.merge("RGB", (r, g, a)), f"{key}_mask", "data", 88)
        store(load(f"{kestrel}/{name}_Emission.png", (512, 512)), f"{key}_glow", "photo", 85)

    def tiles(image, size):
        """Shrinks a strip of repeating tiles, each with its own surroundings, so that no seams appear."""
        side, count = image.height, image.width // image.height
        strip, pad = Image.new(image.mode, (size * count, size)), side // 8
        for i in range(count):
            tile, wide = image.crop((i * side, 0, (i + 1) * side, side)), Image.new(image.mode, (side + 2 * pad, side + 2 * pad))
            for x in (pad - side, pad, pad + side):
                for y in (pad - side, pad, pad + side):
                    wide.paste(tile, (x, y))
            strip.paste(wide.resize((size + size // 4,) * 2, Image.LANCZOS).crop((size // 8, size // 8, size // 8 + size, size // 8 + size)), (i * size, 0))
        return strip

    # Alpha travels as an image of its own: browsers would multiply it into the colour.
    walls = "Environment/Buildings/Buildings"
    color, detail = load(f"{walls}_Color.png"), load(f"{walls}_Detail.png")
    store(tiles(color.convert("RGB"), 256), "walls_base", "photo", 86)
    store(tiles(color.getchannel("A"), 256), "walls_glow", "photo", 80)
    store(tiles(detail.convert("RGB"), 256), "walls_bump", "data", 88)
    store(tiles(detail.getchannel("A"), 256), "walls_gloss", "photo", 80)
    ground = "Environment/Ground/Ground"
    store(tiles(load(f"{ground}_Color.jpg").convert("RGB"), 512), "ground_base", "photo", 86)
    store(tiles(load(f"{ground}_Detail.jpg").convert("RGB"), 512), "ground_bump", "data", 82)

    region = "Environment/Region"
    store(load(f"{region}/CalderCoast_Shape.png", (2048, 2048)), "region_shape", "data", 92)
    cover = load(f"{region}/CalderCoast_Cover.png", (2048, 2048))
    store(cover, "region_cover", "exact")
    store(cover.getchannel("A"), "region_roads", "photo", 88)
    store(load(f"{region}/CalderPoint_Surface.png"), "airfield", "exact")

    sky = "Environment/Sky"
    store(load(f"{sky}/WaterNormal.png"), "water", "exact")
    store(load(f"{sky}/RunwayNumbers.png"), "numbers", "exact")
    noise = np.asarray(load(f"{sky}/Noise.png"))[::-1]
    raw("noise", noise.tobytes())
    slices = np.asarray(load(f"{sky}/CloudNoise.png"))[..., :2]
    volume = slices.reshape(64, 64, 64, 2).transpose(1, 0, 2, 3)[:, ::-1]
    raw("clouds", volume.tobytes())

    shutil.copy(ART / "Story/Map.jpg", folder / "map.jpg")
    (folder / "faces").mkdir()
    for f in sorted((ART / "Story/Faces").glob("*.png")):
        Image.open(f).convert("RGBA").save(folder / "faces" / f"{f.stem}.webp", quality=80, alpha_quality=80, method=6)
    raw("models", (HERE / "assets/models.bin").read_bytes())
    shutil.copy(HERE / "assets/models.json", folder / "models.json")
    folder = fresh("sound")
    for f in (ART.parent / "Audio").glob("*.wav"):
        shutil.copy(f, folder / f.name)
    # Safari does not play Ogg Vorbis.
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(ART.parent / "Audio/Theme.ogg"), "-c:a", "libmp3lame", "-b:a", "128k", str(folder / "Theme.mp3")], check=True)
    story_sounds(folder / "story")


def story_sounds(folder):
    """
    Music, places and single sounds of the story. An encoder adds a little silence at both ends, and a loop would stumble over it: so a loop begins
    and ends with a piece of itself, and the page is told how long one round really is.
    """
    import numpy as np
    folder.mkdir()
    rounds = {}
    for f in sorted((ART.parent / "Audio/Story").iterdir()):
        if f.suffix not in (".wav", ".ogg"):
            continue
        rate, channels = map(int, subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=sample_rate,channels", "-of", "csv=p=0", str(f)],
                                                 check=True, capture_output=True, text=True).stdout.strip().split(","))
        raw = ["-f", "f32le", "-ar", str(rate), "-ac", str(channels)]
        a = np.frombuffer(subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(f), *raw, "-"], check=True, capture_output=True).stdout, np.float32).reshape(-1, channels)
        if f.suffix == ".ogg":
            rounds[f.stem] = len(a) / rate
            lead = int(LEAD * rate)
            a = np.concatenate((a[-lead:], a, a[:lead]))
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", *raw, "-i", "-", "-c:a", "libmp3lame", "-b:a", "128k" if channels == 2 else "64k", "-map_metadata", "-1",
                        str(folder / f"{f.stem}.mp3")], check=True, input=a.tobytes())
    (folder / "rounds.json").write_text(json.dumps(rounds))


def voices():
    """What has been spoken for the story: one file for each chapter and language, and where every line is in it."""
    folder = fresh("voices")
    for language in sorted(f for f in (ART.parent / "Audio/Voices").iterdir() if f.is_dir()):
        (folder / language.name).mkdir()
        for f in sorted(language.iterdir()):
            if f.suffix in (".mp3", ".json"):
                shutil.copy(f, folder / language.name / f.name)


def films():
    folder = fresh("films")
    for f in sorted((ART / "Story/Films").glob("*.mp4")):
        shutil.copy(f, folder / f.name)


def manifest():
    """Sizes let the page show how much is left to load."""
    files = {str(f.relative_to(DIST)): f.stat().st_size for f in sorted(DIST.rglob("*")) if f.is_file() and f.name != "manifest.json"}
    (DIST / "manifest.json").write_text(json.dumps(files, indent=0))
    print(f"{len(files)} files, {sum(files.values()) / 1e6:.1f} MB")


if __name__ == "__main__":
    wanted = sys.argv[1:] or ["web", "art", "voices", "films", "runtime"]
    for step in wanted:
        {"web": web, "art": art, "voices": voices, "films": films, "runtime": runtime}[step]()
    manifest()
