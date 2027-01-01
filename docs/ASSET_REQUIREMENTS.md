# Asset requirements

Every model, texture, sound and font of the game: what exists, how good it is, what has to replace it, and how to bring a
replacement into the project.

## 1. Rules

1. **Nothing without a licence.** Every file from outside has a row in `Assets/BlackHorizon/Art/LICENSES.md` or
   `Assets/BlackHorizon/Audio/README.md` before it is merged.
2. **Placeholders are called placeholders**, here, in the reports and in the game's credits.
3. **No real manufacturers, squadrons, names or logos** without a written licence. Aircraft are fictional.
4. **This repository is public.** Assets bought from a store may be shipped inside the game but usually not redistributed as
   files. Before the first purchase, make the repository private or keep bought assets in a private one.

| Licence | Allowed | Note |
| --- | --- | --- |
| Made for this project, rights assigned in writing | Yes | Preferred for aircraft, characters, voices, music |
| CC0, public domain | Yes | Keep the source link |
| SIL Open Font License | Yes, for fonts | Ship the licence text |
| Asset store or library, royalty-free, commercial use in apps | Yes | See rule 4 |
| CC BY | Yes, with credit in the game | |
| CC BY-SA, GPL | No | Could extend to our own work |
| Non-commercial, no-derivatives, "editorial use only", unknown | No | |

## 2. What exists

Quality: **final** can ship if it also looks right on a phone, **prototype** is complete and correct but not at the quality of the design document,
**placeholder** only marks the place.

| Asset | Made by | Quality | What a final version needs |
| --- | --- | --- | --- |
| AF-7 Kestrel, exterior | `tools/art`, by script | Prototype | An artist's model: crisp panel gaps, intake and wheel well interiors, pylons, hand-made wear |
| Kestrel cockpit | `tools/art`, by script | Prototype | Modelled switches and harness, readable labels, seat materials |
| Pilot | `tools/art`, by script | Placeholder | A character with helmet, visor, suit and mask variants; idle and load animation |
| Airbase buildings and vehicles | `tools/art`, by script | Prototype | Modular kit with damage states, interiors for hangar, tower and briefing room |
| Targets, enemy fighter, their wrecks, missile, bomb | `tools/art/combat_kit.py`, `korshun.py`, by script | Prototype | An artist's models with the same names and sizes; for the fighter also a cockpit, moving surfaces and textures of its own |
| Trees | `tools/art`, by script | Placeholder | Five or six species, seasons, a painted stand-in for the distance |
| Ground surfaces | Poly Haven scans, CC0, recoloured | Final for this region | More layers for snow, desert and city regions |
| Region and airfield maps | `tools/dotnet/WorldBake`, from the game's own terrain function | Final by construction | Rebaked when the terrain changes |
| Clouds, sky, sea noise | `tools/art`, by script | Final | |
| Burner, smoke, spray, vapour, lamps; flares, tracers, explosions and fires of the fight; burnt skin, smoke and flames of a damaged aircraft | Shaders | Prototype | Tuning by an effects artist on a device |
| Engine, wind, tyre and cabin loops | `tools/audio`, synthesised | **Placeholder** | Recordings, see section 5 |
| Clicks, gear, touchdown, warnings, crash, weapons and explosions | `tools/audio`, synthesised | **Placeholder** | Recordings and designed sounds |
| Menu theme | `tools/audio`, synthesised sketch | **Placeholder** | A composed and recorded theme |
| Friends, drones, boats, the platform and the hidden airfield of the story | `tools/art/story_kit.py`, by script | Prototype | An artist's models with the same names and sizes |
| Faces of twenty-one people on twenty-nine sheets, some with other clothes, each with five moods, seven mouths and three pairs of eyes | `tools/art/story`, drawn by script from a body of our own; the basic mesh is MakeHuman's, CC0 | Prototype | An illustrator's hand in the same format, person by person |
| Eighty-seven short films | `tools/art/story`, by script | Prototype | The same scenes drawn by an animator; the list of what is heard in them stays |
| Voices of everybody, in English and Spanish: 1,914 lines each | `tools/audio/voices.py`, synthetic (Supertonic 3, OpenRAIL-M licence) | **Placeholder** | Actors. A line is found by its person and its words, so they can take over one by one |
| Four pieces of music, seventeen places, and the small sounds of the story | `tools/audio/build_songs.py`, `build_scenes.py`, synthesised | **Placeholder** | Composed and recorded music, recorded places |
| Map of the region | `tools/art/story_map.py`, from the region itself | Final by construction | |
| App icon | Rendered from the game's own model | Placeholder | A designed icon in light, dark and tinted versions |
| Typefaces Barlow, B612 Mono | SIL Open Font License | Final | |
| Flight display, cockpit displays, touch controls | Drawn by code | Final | |

### Missing altogether

| Asset | Needed in |
| --- | --- |
| An effect chain for the radio, so that voices need not be processed beforehand | M5 |
| AF-9 Levanter; the VK-27 Korshun as an aircraft to fly, which so far is only an opponent; pylons and what hangs under the wings | M2 |
| Airport and environment ambience, rain, thunder, snow, sea | M3 |
| Civil aircraft and ships; interiors of Calder Point; ground crew | M3 |
| The people of the story as figures who can walk about: their portraits exist | M3 |
| Remaining aircraft and regions | M4, M5 |
| A score that follows what happens; so far a scene or a flight chooses one of the four pieces | M4 |
| App Store screenshots and trailer | M6 |

## 3. Bringing a file into the project

The import settings are code (`Game/Editor/ImportRules.cs`), so there is nothing to set by hand. Replacing a file takes three steps:

1. Overwrite the file with the same name in the same folder. Leave its `.meta` file alone: it holds the identity that the game
   refers to.
2. Go back to Unity, which imports it again.
3. Choose **Black Horizon > Check Project**. It names anything that does not fit.

To use a file under another name, drag it into its field of `Content/GameContent` or `Content/Kestrel` in the Inspector. The
set-up command never overwrites a field that is filled.

### Textures

Rules follow the end of the name for aircraft, and the whole name for everything else.

| Name | Channels | Colour | Size now | On the phone |
| --- | --- | --- | --- | --- |
| `*_BaseColor` | RGB paint | sRGB | 4096² | ASTC 5×5 |
| `*_Normal` | RGB, OpenGL direction (green up) | data | 4096² | ASTC 5×5 |
| `*_Mask` | R metal, G occlusion, A smoothness | data | 2048² | ASTC 5×5 |
| `*_Emission` | RGB light at night | sRGB | 1024² | ASTC 6×6 |
| `Ground_Color`, `Ground_Detail` | 8 surfaces side by side: meadow, farmland, forest, rock, beach, upland, asphalt, concrete. Colour; RG slope, B roughness | sRGB; data | 8 × 1024² | ASTC 6×6 |
| `Buildings_Color`, `Buildings_Detail` | 16 surfaces side by side, order in `tools/art/surface_tiles.py`. Colour with A = glow at night; RG slope, B occlusion, A smoothness | sRGB; data | 16 × 512² | ASTC 5×5 |
| `CalderCoast_Shape`, `CalderCoast_Cover`, `CalderPoint_Surface` | Described in `tools/dotnet/WorldBake` | data | 4096², 2048 × 640 | ASTC 5×5, 4×4 |
| `Noise`, `WaterNormal`, `CloudNoise`, `RunwayNumbers` | Described in `tools/art/sky_maps.py` | data | up to 512² | mostly uncompressed |
| `AppIcon` | RGB without alpha | sRGB | 1024² | not in the game |

### Models

FBX, metres, one unit is one metre, y up, front towards +z in Unity. Normals are used as they are in the file. Materials do not
matter except for their names. Transforms of nodes are baked on import, so any hierarchy works.

**Aircraft** (`Art/Aircraft/<Name>/<Name>.fbx`), origin at the centre of gravity:

| Node | Content | Triangles now | Limit |
| --- | --- | --- | --- |
| `Airframe_LOD0`, `1`, `2` | Body, wings, gear, nozzle. Material `Kestrel`; the glowing inside of the nozzle `KestrelBurner` | 25,150 / 8,148 / 3,748 | 30,000 / 10,000 / 4,000 |
| `Canopy_LOD0`, `1` | Glass | 836 / 220 | 1,200 / 300 |
| `Cockpit`, `Cockpit_LOD1` | Tub, panels, seat, stick, throttle | 8,708 / 2,121 | 15,000 / 2,500 |
| `Pilot` | | 1,190 | 6,000 |
| `Combiner` | Glass plate of the flight display | 2 | 50 |

The first level is used up to 45 m, the second up to 130 m, the third beyond that and in reflections.

*Moving parts* follow at most two bones per vertex. The bones must carry these names:

> `Body` · `FlaperonL/R` · `SlatL/R` · `StabilatorL/R` · `Rudder` · `BrakeUpL/R` · `BrakeLowL/R` · `NozzleExit` · `Canopy` · `Stick` · `Throttle` ·
> `PedalL/R` · `PilotHead` · `NoseStrut` · `NoseOleo` · `NoseWheel` · `NoseDoorL/R` · `MainStrutL/R` · `MainOleoL/R` · `MainWheelL/R` · `MainDoorL/R` ·
> `WingL/R` · `WingTipL/R` · `SlatTipL/R` · `Fin` · `Nose`

*Parts that can break off* are the wings, the wing tips, the tailplanes, the fin, the nose and the three legs. A missing part is drawn by shrinking its
bones to nothing, and a flying piece by shrinking everything else, so there are no separate models. Every break therefore needs a dark closing
face on **both** sides of the cut, made of vertices that belong to one side only. `tools/art/kestrel_airframe.py` builds them and refuses to
export a mesh in which they poke through the skin.

*Panels* fall off in the same way, and earlier: the bones `Flaperon`, `Slat`, `Rudder`, `BrakeUp` and `BrakeLow`. They are bodies of their own with a
gap around them, so the only thing to watch is that one does not look into the aircraft where they were. Burnt skin and holes are painted by the shader
wherever something hit, so the model needs no second set of textures.

The rig file `Data/Aircraft/<name>_rig.json` gives each bone its parent, pivot and motions, the places of the cockpit displays and the
points where lamps, trails and vapour start. Its axes are those of the simulation: x forward, y right, z down. If a new model moves a
hinge or a wheel, change the numbers there; `RigTests` then checks that wheels, surfaces and displays agree with the flight model.

*Inside of the nozzle:* u runs from the flame holder (0) to the lip (1), v around the pipe.

**Buildings and props** (`Art/Environment/Buildings/AirbaseKit.fbx`), origin on the ground, front towards +z. One mesh per kind, named
like the entries of `PropKind`. They share one material: vertex colour RGB tints the surface, vertex colour A is the number of the surface
(0 to 15) divided by 15.

| Kind | Triangles | Kind | Triangles | Kind | Triangles |
| --- | --- | --- | --- | --- | --- |
| ControlTower | 730 | FuelTank | 474 | House | 108 |
| Hangar | 296 | FireStation | 114 | Barn | 106 |
| MaintenanceHangar | 326 | RadarDome | 606 | FuelTruck | 700 |
| SquadronBuilding | 234 | Windsock | 150 + 240 cloth | FloodLight | 148 |
| Shelter | 174 | Lighthouse | 1,208 | Parked Kestrel | 8,112 / 3,652 |

Limit for new ones: 1,500 per building, 3,000 for a landmark, 1,500 per vehicle.

**Targets, fighter, missile and bomb** (`Art/Combat/CombatKit.fbx`), front towards +z, in the material of the buildings and with the same meaning of the
vertex colours. Targets have their origin on the ground, everything that flies in its middle. One mesh per entry of `CombatModel`; a model `X` has a
wreck `XWreck`. The wreck of the fighter has no left wing, and `FighterWing` is that wing. Length, width and height of each target also stand in
`Data/Combat/weapons.json`, because one can fly into them, and so does the size of the fighter; tests compare them.

| Model | Triangles, whole / wreck | Model | Triangles, whole / wreck |
| --- | --- | --- | --- |
| Radar | 836 / 944 | Depot | 390 / 558 |
| Launcher | 1,332 / 1,440 | Boat | 740 / 740 |
| Gun | 402 / 510 | Missile, Bomb | 176, 232 |
| Fighter | 2,470 / 2,224 | FighterWing | 324 |

Limit for new ones: 1,500, 800 for a missile or a bomb, and for a fighter the row *Aircraft flown only by the computer* in section 4.

**Trees** (`Art/Environment/Vegetation/Trees.fbx`): one metre tall, `Conifer_LOD0/1` with 100 / 16 triangles, `Broadleaf_LOD0/1` with 150 / 26.
Solid shapes without cut-out textures, which are slow on phone chips. Vertex colour RGB is the leaf colour, A how far the wind moves the vertex.

When a new model has a different size on purpose, update `Game/Editor/ModelBounds.json`, or the project check will report it.
`preview/pack_models.py` writes that file for models made by `tools/art`.

### Faces and films of the story

| File | Content | On the phone |
| --- | --- | --- |
| `Art/Story/Faces/<who>.png` with alpha | Five moods, each a whole picture of 576 × 720 with the mouth closed; below them seven mouths and three pairs of eyes for each mood. `Faces.json` says where everything lies, and where on the face it belongs | ASTC 6×6, about 1.9 MB for each person |
| `Art/Story/Faces/Small.png` | Everybody once more, 160 × 200, for lists | ASTC 6×6 |
| `Art/Story/Films/<name>.mp4` without sound | 1280 × 576, twelve pictures a second, H.264. From `loop` on, a second that stands in `Films.json`, a film goes round and round, so its last picture has to lead to that one. Most are four to ten seconds long | Played by the phone's own decoder |

On a narrow phone the edges of a film are cut off on the left and right, on a tablet there are bars above and below. Whatever matters belongs into the middle. Where
people stand in front of a film (`stage`), nobody is in it, and the lower third stays dark enough for white letters.

### Sounds

WAV files in `Assets/BlackHorizon/Audio`, music as Ogg Vorbis. The rules load short sounds uncompressed, so loops close without a gap, and
stream the music.

Voices are one MP3 for each chapter and language with an index beside it; `Audio/Voices/README.md` describes both. Recordings of an actor go the same way: cut into
lines, each takes the place of the synthetic one in the cache of `tools/audio/voices.py` (an `.npz` for each line, 24 kHz, mono). `voices.py pack` packs them and works
out the lips.

### A second aircraft

1. Write its data builder next to `tools/data/build_kestrel_config.py` and add its test cards.
2. Put `<Name>.fbx` and its textures into `Art/Aircraft/<Name>`, and `<name>_rig.json` into `Data/Aircraft`.
3. Choose **Assets > Create > Black Horizon > Aircraft** and fill the fields. **Airframe** and **Burner** use the same meshes; `Submesh` is
   the place of their material in the model, counted from zero.
4. Drag the new asset into **Fighter** in `Content/GameContent`.

## 4. Budgets

| | Low | Medium | High | Ultra |
| --- | --- | --- | --- | --- |
| Triangles per frame, all passes | 300,000 | 500,000 | 700,000 | 900,000 |
| Draw calls per frame | 150 | 250 | 300 | 350 |
| Textures in memory | 150 MB | 200 MB | 250 MB | 300 MB |
| Sounds in memory | 20 MB | 30 MB | 30 MB | 30 MB |

Used by milestone 1 at High: 380,000 to 580,000 triangles, 150 to 200 draw calls, 87 MB of textures, 5 MB of sounds. The first two were
counted with the real renderer before the fight was added, the others calculated from the files. Three quarters of the texture memory belong to the Kestrel and the
maps of the region, so those are the first place to save if a phone needs it. The story adds 49 MB for the faces of everybody, which are calculated from the files as well; voices,
music and films are read from storage while they play.

| New asset | Triangles, nearest level | Textures |
| --- | --- | --- |
| Fighter | 30,000 and 15,000 cockpit | 2 × 4096², 2048², 1024² |
| Transport, airliner | 35,000 | 2 × 4096², 2048² |
| Helicopter | 25,000 | 2 × 2048², 1024² |
| Aircraft flown only by the computer | 12,000 | 2 × 2048², 1024² |
| Missile, tank, pod | 800 | Shared 1024² |
| Ship | 15,000 | 2 × 2048² |
| Character, near / in a crowd | 18,000 / 3,000 | 2 × 2048² / 512² |
| Interior of a base room | 40,000 | 4 × 2048², shared surfaces |

## 5. Sounds to record or commission

Deliver as 48 kHz, 24 bit, mono for everything that is placed in the world, without compression, reverb or Doppler shift. The game adds
distance, direction, Doppler shift, the muffling by the canopy and the final limiter.

### Loops

Seamless, 5 to 20 seconds, at one constant power. The game changes volume, pitch and brightness.

| File | Record | Pitch in the game |
| --- | --- | --- |
| `Roar` | Fighter engine at full power without afterburner, 30 to 50 m behind and to the side | 0.72 at idle to 1.06 |
| `Whine` | The same engine from ahead: compressor and fan | Follows engine speed, 0.15 to 1.05 |
| `Burner` | Afterburner only, same place as `Roar` | 0.94 to 1.04 |
| `Wind` | Air over a canopy at 400 kt or more, recorded inside | 0.7 to 1.4 |
| `Tyres` | Rolling on concrete at 100 kt, inside a wheel well or cockpit | 0.5 to 1.2 |
| `Cabin` | Air conditioning and avionics of a cockpit with the engine idling | 1 |

A later version should replace `Roar` by three layers (idle, middle, full), each recorded at its own power.

### Single sounds

`Click` · `ThrottleGate` and `ThrottleGateThrough` (metal detent) · `GearMoving` (2.6 s) · `GearLocked` · `GearBlocked` · `Liftoff` (struts extend) ·
`Touchdown` (tyre chirp and thump) · `Scrape` · `OverStress` (airframe groans) · `Tear` (a wing or a fin breaks off) · `Debris` (a piece of it
hits the ground) · `Crash` · `Splash` · `Repaired` (ground crew at work) · `Caution` · `PullUp` (repeats every 1.25 s) · `Landed` and `GuideStep`
(musical)

For the fight: `Cannon` (a single shot, played twelve times a second) · `MissileLaunch` · `BombRelease` · `Flares` · `LockOn` (the ring is full) ·
`Explosion` · `TargetDestroyed` (musical) · `Targeted` (a beep, repeats every 0.7 s) · `MissileComing` (a beep, repeats faster and faster, every 0.46 to
0.17 s) · `Dodged` (musical) · `AircraftHit` · `FightersComing` (two notes of a horn, 2.4 s) · `FlyBy` (a jet rushes past close by, 1.8 s) · `SkyClear`
(musical: the last fighter of a wave is down)

### Not in the game yet

| Group | Content |
| --- | --- |
| **Radio** | Static beds, key clicks, squelch tails; an effect chain for voices rather than processed recordings |
| **Actors** | For everybody who speaks: 1,914 lines in each language, 105 minutes in English and 111 in Spanish as they are spoken now. `tools/audio/cast.json` lists who there is, and the [narrative bible](NARRATIVE_BIBLE.md) what each of them is like. A voice that is imitated by a machine only with the written consent of the actor it is based on; the present ones imitate nobody |
| **Airport** | Ground power units, tugs, distant engines, announcements, rain on a hangar roof |
| **Weather** | Rain on canopy and concrete, thunder near and far, wind in cables, snow |
| **Coast** | Surf, gulls, buoys, a lighthouse horn |
| **Music** | More than the theme and the four sketches of the story: briefing, patrol, tension, combat, loss, four endings; in stems of strings, low brass, pulse and piano that can be mixed by the game |

## 6. What to replace first

In the order in which players would notice:

1. Engine and wind loops. Sound is half of the feeling of power, and these are clearly synthetic.
2. The voices of the narrator, Voss and Mercer, who say more than half of everything. Synthetic voices read well, but they do not act.
3. The cockpit, which fills the screen in one of the two main views.
4. The Kestrel's exterior textures, then its model.
5. Trees and buildings near the runway.
6. Theme music and app icon, before anything is shown in public.

## 7. Software the project depends on

| Software | Used for | Licence |
| --- | --- | --- |
| Unity 6.3 and its packages | The game | Unity terms of service; packages under the Unity Companion License |
| .NET 10 | Tests, tools, preview runtime | MIT |
| NUnit, Microsoft.NET.Test.Sdk, NUnit3TestAdapter | Headless tests, not shipped | MIT |
| Blender 5.2 as a Python module | Art scripts, not shipped | GPL; does not extend to the files it writes |
| NumPy, SciPy, Pillow, ffmpeg | Art and sound scripts, not shipped | BSD, BSD, MIT-CMU, LGPL or GPL |
| MPFB 2, only its data | Basic mesh and shapes for the people of the story, not shipped | The data CC0; its code, which is not used, GPL |
| Supertonic 3 | Speaks the lines of the story, not shipped; only what it said is | Model OpenRAIL-M, program MIT |
| faster-whisper | Listens whether every word can be understood, not shipped | MIT |
