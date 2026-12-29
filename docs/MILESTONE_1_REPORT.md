# Milestone 1 report: playable flight prototype

28 December 2026, updated 29 December

## Summary

The flight prototype is written: one fighter, one airbase, a region of 65 × 65 km, four ways to steer, take-off, flight and a graded
landing, in English and Spanish. It can be flown today in the browser preview.

**The iPhone version has not been run.** The Unity project compiles, but it was written on a computer without a Unity licence and without a
phone. Nobody has opened it in the Unity Editor or installed it on an iPhone yet. Until that has happened, milestone 1 is not finished.

**The first player on a phone reported that steering by touch did nothing** in the preview. The iPhone's browsers number fingers with huge
and often negative numbers, and the game took a negative number for "no finger"; with such numbers the fault appears here as well. It is
corrected, and the default scheme now also has the joystick the player asked for. Both still have to be confirmed on that phone.

## 1. Completed features

| Area | What works |
| --- | --- |
| **Flight** | Six degrees of freedom at 240 steps per second: lift, drag, thrust, mass and balance that follow the fuel, stall, high-speed effects, ground effect, wind, gusts. Fly-by-wire control system with limits |
| **Aircraft** | AF-7 Kestrel with moving control surfaces, gear, wheels, speed brake, nozzle, canopy, stick and throttle; engine with afterburner; fuel |
| **Ground** | Sprung gear, tyres, brakes, steering, wet runway, collapse and crash, restart |
| **Steering** | Assisted with joystick and finger together, tilt, direct joystick, advanced; keyboard and game controller. Can be changed in flight. Every control can be moved, the joystick also resized |
| **Assistance** | Assisted steering levels the wings, keeps clear of terrain, ends dives in time and flares by itself; automatic approach speed |
| **Views** | Chase, cockpit, fly-by; looking around |
| **Displays** | Flight display with navigation and landing symbols and warnings; three working cockpit displays |
| **World** | Calder Point with runway lights and approach lights, coast, islands, fjord, sea, forests, fields, villages, lighthouse; free choice of the time of day; three kinds of weather |
| **Picture** | Instancing, sun with shadows, rigged model, PBR materials, planar reflections on water and wet runway, bloom, light shafts, colour grading, clouds with shadows, burner, smoke, spray, wingtip vapour |
| **Game** | Guided first flight, free flight, landing grade with advice, pilot record, settings, saves with backup |
| **Sound** | Engine that follows power, speed and position; wind, tyres, cabin, warnings, menu theme. All placeholders |
| **Languages** | English and Spanish everywhere, following the phone or chosen by the player at any time |
| **iPhone** | Quality levels by model, automatic resolution, reaction to heat and Low Power Mode, safe areas, vibration, Xcode project from the menu |

Not part of this milestone: weapons, damage by components, other aircraft, other pilots, campaign, walkable base, touchable cockpit switches.

## 2. Exit criteria

| Criterion | State | Missing |
| --- | --- | --- |
| Project opens and builds from the menu | **Open** | First run in Unity 6000.3.31f1 and Xcode |
| Flight model inside its ranges, check case reproduced | **Met** | |
| Rigged, textured fighter with moving parts | Met in the preview | Look at it in Unity |
| Four steering schemes, throttle, gear, brakes | Met in tests and preview, with touches numbered like an iPhone's | Real thumbs, real tilt sensor |
| Take-off and landing with every scheme, crash, restart | Met in tests and preview | Try on a phone |
| Chase and cockpit views | Met in the preview | Look at them in Unity |
| Flight display respects safe areas | Met in tests and preview | Look at it on phones with and without a notch |
| Airfield, coast, sea, sky, day cycle, wind | Met in the preview | Look at them in Unity |
| Two languages, switchable | Met in tests and preview | Check by a second native speaker |
| 30 fps on iPhone 11, 60 fps on iPhone 13 Pro, 20 minutes without growing memory | **Open** | Measure on both phones |

## 3. Tests performed

All on Linux, 28 and 29 December 2026.

| Test | Result |
| --- | --- |
| Automated tests without Unity | **316 of 316 pass** |
| Careless play in the assisted scheme: 2,000 flights of two minutes with random joystick, pointing, taps, gear, throttle and views | No aircraft lost, lowest pass 64 ft above the ground |
| Preview with touches numbered like an iPhone's, on three screen sizes, upright and sideways: joystick, pointing, tap, two fingers, forgotten and cancelled fingers; also with the browser's own touches and with a mouse | Every one steers as intended |
| Compiling all C# against the assemblies of Unity 6000.3.31f1 and its packages, for the Editor on two systems and for the iPhone | No errors |
| Compiling all 62 shader stages with Microsoft's HLSL compiler for Metal, Direct3D 11 and Vulkan | No errors. This is the first step of Unity's own path to Metal; the second one runs only inside Unity |
| Drawing with a stand-in for Unity's graphics interface: the game's real renderer and shaders on a software graphics driver, over 30 situations, four quality levels | Correct pictures, no errors. Not a test of Unity itself |
| Reading the FBX files back and comparing them with the preview's models | 33 of 33 identical |
| Every asset identity used in settings and assembly files | Exists |
| Menus: every style property against Unity's own validator; layout drawn in a browser in both languages | No errors |
| Preview in Chromium with software rendering: first flight, free flight, all menus, both languages | Works |

The stand-in found one real mistake: away from the airfield, surfaces in the cockpit showed through each other because single-precision
numbers were too coarse. It is corrected in both versions and covered by a test.

### Flown by the test pilots

The tests operate the game through simulated fingers and tilt, not through shortcuts in the flight model.

| Steering | Touchdown | Grade |
| --- | --- | --- |
| Tilt | 453 ft/min at 138 kt | Good, 88 |
| Joystick, direct | 539 ft/min | Good, 80 |
| Assisted, with the finger | 210 ft/min | Good, 81 |
| Assisted, with the joystick | 224 ft/min | Superb, 100 |
| Advanced | 488 ft/min | Good, 85 |
| Guided first flight with the finger, all 11 steps in 183 s | 140 ft/min | Good, 80 |
| Guided first flight with the joystick, all 11 steps in 166 s | 268 ft/min | Good, 77 |

Flown at a mountain with the finger on the rock, assisted steering cleared it by 181 ft.

### Aircraft performance

| Test card | Result |
| --- | --- |
| Take-off run, afterburner, 60% fuel | 482 m, lift-off at 176 kt |
| Initial climb | 49,410 ft/min |
| Top speed at 500 ft / 40,000 ft | Mach 1.17 / 2.02 |
| Sustained turn at 1,000 ft | 9.0 g, 18.5°/s |
| Approach | 134 kt |
| Landing roll with brakes | 620 m |

The published check case for the NASA data is reproduced to rounding, except roll acceleration, which differs by 0.2%.

### Not tested

- Anything inside the Unity Editor, in Xcode or on an iPhone
- Frame rate, memory, heat and battery on any real phone or graphics chip
- A real tilt sensor, a real game controller, vibration
- Sounds by ear. They were checked by their spectrum and loudness only
- Play by people who did not make the game

## 4. Files

| Folder | Files | Content |
| --- | --- | --- |
| `Assets/BlackHorizon/Scripts` | 85 | The game without Unity: 74 C# files, 12,000 lines, in 11 assemblies |
| `Assets/BlackHorizon/Game` | 49 | Unity side: 41 C# files, 4,900 lines; menus in UXML and USS |
| `Assets/BlackHorizon/Shaders` | 32 | 15 shaders of the renderer and the library shared with the preview, 2,600 lines |
| `Assets/BlackHorizon/Tests` | 19 | 3,200 lines |
| `Assets/BlackHorizon/Data` | 3 | Flight model, rig, texts |
| `Assets/BlackHorizon/Art`, `Audio` | 56 | Models, textures, fonts, 23 sounds |
| `Assets/BlackHorizon/Settings`, `ProjectSettings`, `Packages` | 15 | Pipeline, input, player and quality settings |
| `preview` | 20 | Browser preview |
| `tools` | 31 | Generators and test programmes: 5,200 lines of Python, 800 of C# |
| `docs` | 7 and 3 pictures | This report and the six project documents |

## 5. Known bugs and limits

| | Effect |
| --- | --- |
| The Unity project has never been opened | Expect corrections on the first day: import settings, a field that stays empty, a shader variant |
| Small gaps in the aircraft model: at the hinges of the tail, along the canopy sill, at the nose gear door | Visible only from very near |
| The first use of a shader may cause a short pause on a phone | Possible stutter in the first seconds of the first flight |
| The mirror image costs almost as much geometry as the picture itself | Wasted time near water on slower phones |
| Tyre smoke at touchdown and the cockpit above 31,000 ft were not looked at in Unity's renderer | Unknown |
| Roll acceleration differs by 0.2% from the published case | Not noticeable; cause unknown |
| No spin recovery behaviour has been validated | The control system prevents spins in normal play |
| The preview cannot read tilt inside the Claude app | Works in Safari and Chrome on a phone, where it is permitted |

## 6. Missing assets

Everything that exists was generated for this prototype or is free to use. The following are placeholders and must be replaced before
anything is sold: **all sounds and the music, the pilot, the trees, the app icon.** The aircraft, cockpit and buildings are complete
prototypes, but not at the quality planned for the finished game. The full list, with exact specifications and the steps to replace each one, is
in [ASSET_REQUIREMENTS.md](ASSET_REQUIREMENTS.md).

## 7. Performance considerations

| | Value | How it is known |
| --- | --- | --- |
| Simulation | 1.8 µs per step, 240 steps per second, no memory allocated | Measured here, not on a phone |
| Draw calls per frame at High / Low | 150 to 200 / 70 | Counted with the stand-in |
| Triangles per frame at High / Low | 380,000 to 580,000 / 200,000 | Counted with the stand-in |
| Textures | 87 MB | Calculated from the import rules |
| Picture buffers on an iPhone 13 Pro at High | 47 MB, plus 42 MB if the chip has to store the samples of edge smoothing | Calculated |
| Sounds | 3.3 MB | Calculated |

What to look at first on a device: the Scene and Mirror Image passes, the time of the first use of each shader, and how often the automatic
resolution leaves its highest step. The profiler shows every pass under its own name.

## 8. Next development tasks

1. Open the project in Unity 6000.3.31f1, correct what appears, run the 322 tests there, commit the files Unity creates.
2. Install it on an iPhone 11 and an iPhone 13 Pro or newer. Measure frame rate, memory over 20 minutes and heat; correct the table of devices.
3. Check tilt, thumb reach, legibility and vibration with real hands, first with people who have never flown a simulator.
4. Record on a device which shaders a flight uses and prepare them while loading.
5. Draw coarser ground in the mirror image.
6. Replace the engine and wind loops.
7. Begin milestone 2: split the session so that several aircraft share one world, then the second aircraft.
