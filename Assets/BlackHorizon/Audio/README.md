# Sounds

**Every file here is a placeholder.** They are original and were synthesised by `tools/audio/build_sounds.py`; nothing was recorded, sampled or
copied, so they carry no third-party licence. They have the right length, loudness and frequency content for the game logic, but they are not
recordings of an engine and must be replaced before release. `docs/ASSET_REQUIREMENTS.md` says what each replacement has to deliver.

| Files | Use |
|---|---|
| `Roar`, `Whine`, `Burner`, `Wind`, `Tyres`, `Cabin` | Seamless five-second loops. `FlightSoundscape` sets the gain, pitch and low-pass filter of each one every frame |
| `Click`, `ThrottleGate`, `ThrottleGateThrough`, `GearMoving`, `GearLocked`, `GearBlocked`, `Liftoff`, `Touchdown`, `Scrape`, `OverStress`, `Crash`, `Splash`, `Tear`, `Debris`, `Repaired`, `Landed`, `GuideStep`, `Caution`, `PullUp` | One-shots, one per `SessionCue` |
| `Cannon`, `MissileLaunch`, `BombRelease`, `Flares`, `LockOn`, `Targeted`, `MissileComing`, `Explosion`, `TargetDestroyed`, `Dodged`, `AircraftHit`, `FightersComing`, `FlyBy`, `SkyClear` | The fight: one-shots as well. The game repeats `Cannon` with every shot, and the two warning beeps faster or slower |
| `Theme` | Menu music, 53 seconds, loops |
| `Story/` | Music, places and sounds of the story, see its own README |
| `Voices/` | What is spoken in the story: synthetic voices, see its own README |

Rebuild with `python3 tools/audio/build_sounds.py` (needs numpy and ffmpeg), or name single files: `… build_sounds.py Roar Whine`.
