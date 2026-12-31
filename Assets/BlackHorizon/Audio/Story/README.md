# Music, places and sounds of the story

**Every file here is a placeholder.** The music was composed for this game and everything is synthesised: nothing was recorded, sampled or
copied, so nothing carries a third-party licence. Whoever replaces a file keeps its name. Loops may be of any length.

| Files | Use | Made by |
|---|---|---|
| `SongCalm`, `SongDark`, `SongSad`, `SongHope` | The music of the story, `music …` in the screenplay. Loops of 44 to 52 seconds | `tools/audio/build_songs.py` |
| `Air…` | What a place sounds like while a film shows it: a kitchen at night, rain, a hut with a stove, a washing machine, a concert on an old set. `AirWind`, `AirField` and `AirRain` are also heard where the world itself can be seen. Loops | `tools/audio/build_scenes.py` |
| `PageTitle`, `PageCard`, `PageMeet`, `PageProof`, `PageRemember`, `PageDark` | A chapter begins, large letters, somebody is introduced, something is found out, somebody will remember it, `sound dark` | `tools/audio/build_scenes.py` |
| `Radio`, `Vanished`, `Photo`, `Signal` | In flight: somebody speaks, an echo is gone, a picture has been taken, a signal is received | `tools/audio/build_scenes.py` |
| everything else | Single sounds in the films. Which, and when, stands in `tools/art/story/sounds.py` | `tools/audio/build_scenes.py` |

Rebuild with `python3 tools/audio/build_songs.py` and `python3 tools/audio/build_scenes.py` (numpy and ffmpeg), or name single files.
