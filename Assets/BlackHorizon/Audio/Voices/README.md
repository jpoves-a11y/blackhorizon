# What is spoken in the story

**Every voice here is synthetic. Nobody has lent theirs, and no real person is imitated.** `tools/audio/voices.py` spoke all of it with
Supertonic 3, a speech model that runs offline (OpenRAIL-M licence). Each person has a mixture of its ready-made voices, a size and a
speed of their own in `tools/audio/cast.json`. The licence asks that listeners are told: the credits of the game must say that the voices
are machine generated for as long as these files are used. Actors who read the same lines would take their place file by file.

| File | What it is |
|---|---|
| `en/`, `es/` | One folder for each language |
| `<chapter>.mp3` | All lines of one chapter one after the other: 24 kHz, mono, 32 kbit/s. Every frame has 576 samples and 96 bytes, so a line can be cut out by counting |
| `people.mp3` | One sentence about everybody who is introduced |
| `Voices.json` | For every line its number, its file, its first frame, how many frames it has, and one letter for the mouth fifteen times a second |

The number of a line is a sum of who says it and its English text (`Voices.Id` in `Scripts/Story/Voices.cs`). A line that is rewritten
falls silent until `python3 tools/audio/voices.py speak <language>` and `… pack <language>` have run again.
