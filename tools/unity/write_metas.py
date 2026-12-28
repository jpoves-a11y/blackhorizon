"""Gives every file and folder under Assets that has none a Unity meta file with a stable identity.

    python3 tools/unity/write_metas.py

Unity does this by itself for files that are added while the Editor is open. This tool is for files that were made without it, such as
everything in the first milestone: the identity comes from the path, so scenes and settings can refer to a file before Unity has seen it.
Existing meta files are never touched. Unity adds the import settings (see Game/Editor/ImportRules.cs) when it first opens the project.
"""

import hashlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets"
# Native code for one platform only. Unity guesses this from the folder name, but better safe than linked into the Mac player.
IOS_PLUGIN = """PluginImporter:
  externalObjects: {}
  serializedVersion: 2
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any:
    second:
      enabled: 0
      settings: {}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
  - first:
      iPhone: iOS
    second:
      enabled: 1
      settings: {}
"""


def identity(path):
    return hashlib.md5(f"BlackHorizon:{path.relative_to(ROOT).as_posix()}".encode()).hexdigest()


def main():
    written = 0
    for path in sorted(ASSETS.rglob("*")):
        meta = path.with_name(path.name + ".meta")
        # Unity ignores hidden files, and folders that end in ~.
        ignored = any(part.startswith(".") or part.endswith("~") for part in path.relative_to(ROOT).parts)
        if path.suffix == ".meta" or ignored or meta.exists():
            continue
        text = f"fileFormatVersion: 2\nguid: {identity(path)}\n"
        if path.is_dir():
            text += "folderAsset: yes\n"
        elif path.suffix in (".mm", ".m", ".swift"):
            text += IOS_PLUGIN
        elif path.suffix == ".asset":
            text += "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n"
        meta.write_text(text)
        written += 1
    print(f"{written} meta files written")


if __name__ == "__main__":
    main()
