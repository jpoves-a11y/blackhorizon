# Milestone 1 report: playable flight prototype

28 December 2026, updated 31 December

## Summary

The flight prototype is written: one fighter, one airbase, a region of 65 × 65 km, four ways to steer, take-off, flight and a graded
landing, in English and Spanish. It can be flown today in the browser preview.

**The iPhone version has not been run.** The Unity project compiles, but it was written on a computer without a Unity licence and without a
phone. Nobody has opened it in the Unity Editor or installed it on an iPhone yet. Until that has happened, milestone 1 is not finished.

**What the first player on a phone reported, and what was done:**

| Report | Answer |
| --- | --- |
| Steering by touch does nothing | Corrected. The iPhone's browsers number fingers with huge and often negative numbers, and the game took a negative number for "no finger" |
| A joystick would be welcome | Added |
| Handling should be more like an arcade game, steered with the joystick only, easier to turn and to fly | New default scheme, **Arcade**: quick, level turns, a throttle that sets the speed, protection from the ground everywhere, and landings by itself. Pointing at the picture is gone. The old handling is still there as Simulation |
| The handling is right. Now real accidents, with wings and parts that break off depending on what is hit; weapons, opponents and targets | All done: accidents, four weapons, targets on the ground, and enemy fighters that come in waves on three levels |
| The pause button of the preview does nothing in flight | Corrected. It never had worked: the page threw away what a touch had raised between two frames. A script now presses the buttons in a real browser after every change |
| The display should be easier, simpler, intuitive and a little more transparent | New default display with speed, height and direction in km/h and metres, and one thing at a time. The old one is a choice in the settings, next to a slider for the transparency |
| A much stronger brake. Without power the speed goes down to nothing and the aircraft falls, as the power of the engine would have it | Done. The brake stops the aircraft in the air, a closed throttle does the same in its own time, and a steep climb costs speed. Then it falls nose first, until there is power again |
| Fighters on Normal and Hard should be smarter and attack | Done. They get behind the player and stay there until a hard turn or the brake shakes them off; on Hard two attack at a time |
| A part that is hit should smoke, burn and lose pieces | Done. Burnt skin with holes, smoke, fire, and panels that fall off before the big part does |
| For the bombs, a view of the ground to aim with while the button is held, and a way to cancel | Done. The joystick moves the mark, letting go drops the bomb, sliding the finger aside cancels |
| The preview is silent on the phone without headphones | Corrected as far as it can be without that phone: an iPhone that is switched to silent mutes a page unless the page counts as music, and now it does |
| Let go of the joystick, the aircraft should not go back to the middle but fly on the way it was pointed | Done. It keeps climbing, diving or flying level and keeps its direction; only the wings come level. A setting makes the turn go on as well |
| Damage should change how it flies, depending on the part, from moderate damage on | Done. A wing pulls to its side and costs power, the engine costs more of it, tail, rudder and nose each feel different, and the display says what it is |
| No bombs as far away as one likes. Only inside a zone around the aircraft that moves along with it | Done. A fence on the ground goes along with the aircraft, and the view comes down with the bomb |

The arcade scheme helps the aircraft beyond what a real one can do. The three other schemes get no such help. All of this still has to be
confirmed on that phone.

## 1. Completed features

| Area | What works |
| --- | --- |
| **Flight** | Six degrees of freedom at 240 steps per second: lift, drag, thrust, mass and balance that follow the fuel, stall, high-speed effects, ground effect, wind, gusts. Fly-by-wire control system with limits |
| **Aircraft** | AF-7 Kestrel with moving control surfaces, gear, wheels, speed brake, nozzle, canopy, stick and throttle; engine with afterburner; fuel |
| **Ground** | Sprung gear, tyres, brakes, steering, wet runway |
| **Accidents** | Ground, sea, trees, buildings, masts, vehicles and parked aircraft are solid. Wings, tips, tail, nose, engine and legs break one by one, fly off and change the handling; belly landings and ditchings; repair after landing |
| **Damage** | Burnt skin with holes wherever something hit, scraps, smoke that gets thicker and darker, fire, and seven panels that fall off before the part that carries them does. Both wings, engine, tail, rudder and nose each change the handling in their own way once they are damaged badly enough |
| **Steering** | Arcade with the joystick alone, simulation with joystick, advanced, tilt; keyboard and game controller. Can be changed in flight. Every control can be moved, the joystick also resized |
| **Assistance** | Arcade: turns of 30° per second up to 430 knots, without losing speed; flies on the way it was pointed, brings its wings level, ends a dive that nobody pushes; takes off, slows down for the gear, lines up, lands and brakes by itself; catches itself after a fall as soon as it has speed again. In Simulation and Tilt: runway steering and automatic approach speed |
| **Views** | Chase, cockpit, fly-by; looking around; down at the ground while a bomb is aimed and until it has landed |
| **Displays** | A simple flight display and a full one with navigation and landing symbols, transparency as the player likes, warnings; three working cockpit displays |
| **Fight** | Cannon, missile, bomb and flares with the rules of an arcade game; thirteen targets on two islands and at sea that shoot back, burn and leave wrecks; enemy fighters in waves, on three levels. This belongs to milestone 2 and is described in the [roadmap](DEVELOPMENT_ROADMAP.md) |
| **World** | Calder Point with runway lights and approach lights, coast, islands, fjord, sea, forests, fields, villages, lighthouse; free choice of the time of day; three kinds of weather |
| **Picture** | Instancing, sun with shadows, rigged model, PBR materials, planar reflections on water and wet runway, bloom, light shafts, colour grading, clouds with shadows, burner, smoke, spray, wingtip vapour |
| **Game** | Guided first flight that teaches flying, every weapon and the landing; free flight, landing grade with advice, pilot record, settings, saves with backup |
| **Sound** | Engine that follows power, speed and position; wind, tyres, cabin, warnings, weapons, explosions, menu theme. All placeholders |
| **Languages** | English and Spanish everywhere, following the phone or chosen by the player at any time |
| **iPhone** | Quality levels by model, automatic resolution, reaction to heat and Low Power Mode, safe areas, vibration, Xcode project from the menu |

Not part of this milestone: failures of systems, other aircraft to fly, wingmen, campaign, walkable base, touchable cockpit switches.

## 2. Exit criteria

| Criterion | State | Missing |
| --- | --- | --- |
| Project opens and builds from the menu | **Open** | First run in Unity 6000.3.31f1 and Xcode |
| Flight model inside its ranges, check case reproduced | **Met** | |
| Rigged, textured fighter with moving parts | Met in the preview | Look at it in Unity |
| Four steering schemes, throttle, gear, brakes | Met in tests and preview, with touches numbered like an iPhone's | Real thumbs, real tilt sensor, and whether the arcade scheme feels right |
| Take-off and landing with every scheme, crash, restart | Met in tests and preview | Try on a phone |
| Chase and cockpit views | Met in the preview | Look at them in Unity |
| Flight display respects safe areas | Met in tests and preview | Look at it on phones with and without a notch |
| Airfield, coast, sea, sky, day cycle, wind | Met in the preview | Look at them in Unity |
| Two languages, switchable | Met in tests and preview | Check by a second native speaker |
| 30 fps on iPhone 11, 60 fps on iPhone 13 Pro, 20 minutes without growing memory | **Open** | Measure on both phones |

## 3. Tests performed

All on Linux, 28 to 31 December 2026.

| Test | Result |
| --- | --- |
| Automated tests without Unity | **1,343 of 1,343 pass** |
| Careless flying in the arcade scheme with **Keep clear of the ground** switched on: 3,300 flights of 100 seconds with random joystick, throttle, gear, brake and views, from every starting point. With the stronger brake 609 more, half of them with weapons, the view of the bomb and fighters whose hits do no harm | No aircraft lost. With the switch on it never falls either, and never came lower than 105 ft in the last ones. With the new steering, damage and bombs 944 more: none lost |
| The joystick let go in 1,021 dives over the islands, protection from the ground off, and ten seconds beyond | 1,017 flew on. Four hit a mountain that was one to two and a half seconds away at the start |
| A wing tip torn off in flight, 16 different cases | With the right reaction all 16 can be flown on; without any, none |
| Letting go in the arcade scheme: 892 approaches from random places after random manoeuvres, with protection from the ground | In 608 the game said that it would land by itself, and it landed in all of them, at most 181 ft/min and 0.9 m from the centreline. The others flew on, because the runway was out of reach |
| 1,500 more without protection from the ground and with weapons in the game, half of them after up to 30 seconds more in which fighters may come | In 728 the game said that it would land by itself, and it landed in 726, at most 181 ft/min and 1.4 m from the centreline. The other two were let go in a dive, a second or less away from a hill, and touched it. 67 had flown into something before, the others flew on |
| 480 whole fights of two minutes against fighters: players who fly straight on, fly wildly, are still learning or fight well; three levels over the islands, the middle one between the mountains | No fighter hit the ground or another one. Whoever fights well shoots down 95 of 100 on Easy, 83 on Normal and 84 on Hard; whoever is still learning 74, 93 and 75 |
| The brake held at 400 kt | 24 km/h after 7.3 s, then a fall. Level again 8.3 s after letting go, 418 m lower |
| 400 views of the bomb at random places | The mark was hidden behind a hill in one |
| Careless steering on the ground: 3,762 take-off runs and landing rolls in the arcade scheme | Steering never tipped the aircraft over. 96 had left the runway with the throttle open and rolled into a building, a mast or a tree |
| The same in the others, 300 each | Simulation and Tilt lost 120 aircraft, Advanced 157 |
| Preview with touches numbered like an iPhone's, upright and sideways: joystick in every direction, thumb beside it, both thumbs, a finger that rests, taps or slides elsewhere, forgotten and cancelled fingers; also with the browser's own touches and with a mouse | The joystick steers, everything else only looks around |
| Guided first flight in the preview from the menu to standstill, with touches only. Before the lessons about weapons were added | Every step appears; landing with 100 points |
| `preview/check.js`: a browser with touches on three sizes of phone presses pause, fires the cannon with one thumb while the other steers, points it up to the right and lets go, taps for a bomb, holds the button and aims one, pushes its mark against the fence, cancels one, lights flares, launches a missile when its button is green, waits for a fighter and shoots it down, flies the whole guided flight with all its lessons (there the axes of a gamepad steer), looks for buttons under its messages in both languages, changes steering, display and level in the settings, and looks whether the sound runs on something that calls itself an iPhone | All 51 checks pass. The guided flight ends with 100 points |
| Compiling all C# against the assemblies of Unity 6000.3.31f1 and its packages, for the Editor on two systems and for the iPhone, every assembly with only the references its definition names | No errors |
| Compiling all 62 shader stages with Microsoft's HLSL compiler: for Metal after every change, for Direct3D 11 and Vulkan before the fight was added | No errors. This is the first step of Unity's own path to Metal; the second one runs only inside Unity |
| Drawing with a stand-in for Unity's graphics interface: the game's real renderer and shaders on a software graphics driver, over 30 situations, four quality levels. Before the fight was added | Correct pictures, no errors. Not a test of Unity itself |
| Reading the FBX files back and comparing all 48 meshes with the preview's: places, normals, texture and colour of every corner | Identical, except the normals of four triangles in the Kestrel that have no area |
| Every asset identity used in settings and assembly files | Exists |
| Menus: every style property against Unity's own validator; layout drawn in a browser in both languages | No errors |
| Preview in Chromium with software rendering: first flight, free flight, all menus, both languages | Works |

The stand-in found one real mistake: away from the airfield, surfaces in the cockpit showed through each other because single-precision
numbers were too coarse. It is corrected in both versions and covered by a test. The random flights found several more, among them that
steering hard on the runway tipped the aircraft over, and that a hill beside the approach counted as runway. All are corrected and
covered by tests.

### Handling of the arcade scheme

| | 220 to 400 kt | 550 kt |
| --- | --- | --- |
| Turn by 90° / 180° with the joystick all the way to the side | 3.5 / 6.5 s | 4.4 / 8.3 s |
| Height and speed afterwards | as before | as before |

The first version of the default scheme needed 7 to 15 seconds for 90° and lost speed. With protection from the ground and the joystick in the
steepest descent for a minute over the islands and in the fjord, the aircraft never came lower than 72 ft; steered at a mountain, it cleared it by 110 ft.

Speed follows the engine since 30 December:

| | Throttle at the gate | Afterburner |
| --- | --- | --- |
| Speeds up in level flight by | 6.3 m/s² | 13.3 m/s² |
| In a steep climb | loses 1.4 m/s² | gains 5.0 m/s² |

With the throttle closed at 300 kt a warning comes after 9 seconds and a fall after 16.

### Flown by the test pilots

The tests operate the game through simulated fingers and tilt, not through shortcuts in the flight model.

| Steering | Touchdown | Grade |
| --- | --- | --- |
| Arcade, joystick let go | 179 ft/min at 135 kt | Superb, 100 |
| Simulation | 539 ft/min at 139 kt | Good, 80 |
| Advanced | 488 ft/min at 140 kt | Good, 85 |
| Tilt | 453 ft/min at 138 kt | Good, 88 |
| Guided first flight, arcade, 10 steps without weapons in 176 s | 186 ft/min | Superb, 100 |
| The same without landing help, steered down by the joystick | 191 ft/min | Superb, 100 |

### Aircraft performance

These figures belong to the simulation, without any help.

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
- How the arcade handling feels in the hand. Only its numbers are measured. That goes for the stronger brake and for the fall as well
- Sounds by ear. They were checked by their spectrum and loudness only
- Whether the speaker of a real iPhone that is switched to silent now plays the preview. The browser of the check only calls itself an iPhone
- The numbers of the fight and the three levels: whether they are easy, hard or fun. Simulated thumbs win, dodge and lose
- Play by people who did not make the game

## 4. Files

| Folder | Files | Content |
| --- | --- | --- |
| `Assets/BlackHorizon/Scripts` | 124 | The game without Unity: 112 C# files, 21,800 lines, in 12 assemblies |
| `Assets/BlackHorizon/Game` | 51 | Unity side: 43 C# files, 5,300 lines; menus in UXML and USS |
| `Assets/BlackHorizon/Shaders` | 32 | 15 shaders of the renderer and the library shared with the preview, 2,700 lines |
| `Assets/BlackHorizon/Tests` | 33 | 9,000 lines |
| `Assets/BlackHorizon/Data` | 4 | Flight model, rig, numbers of the fight, texts |
| `Assets/BlackHorizon/Art`, `Audio` | 74 | Models, textures, fonts, 40 sounds |
| `Assets/BlackHorizon/Settings`, `ProjectSettings`, `Packages` | 15 | Pipeline, input, player and quality settings |
| `preview` | 21 | Browser preview |
| `tools` | 33 | Generators and test programmes: 6,100 lines of Python, 800 of C# |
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
| In Advanced, steering hard at speed on the ground tips the aircraft over | Intended: there the pedals turn the nosewheel directly. The three other schemes limit it |
| With a leg of the gear broken off, the flight display still shows the gear in green, as down and locked | Misleading after a hard landing |
| The fire of a wreck that slides fast looks like separate balls | Seen only for a moment |
| The arcade scheme lands by itself only from places where it can still reach the runway | It flies on, and the lesson then says "steer for the ring" and not "let go" |
| The preview cannot read tilt inside the Claude app | Works in Safari and Chrome on a phone, where it is permitted |
| In the cockpit view a burning nose is hardly visible | The display of the damage shows it |
| Whoever closes the throttle and does nothing falls, unless **Keep clear of the ground** is switched on | Intended since 30 December. Two words and a sound warn some seconds before |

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
| Sounds | 5 MB | Calculated |

What to look at first on a device: the Scene and Mirror Image passes, the time of the first use of each shader, and how often the automatic
resolution leaves its highest step. The profiler shows every pass under its own name.

## 8. Next development tasks

1. Open the project in Unity 6000.3.31f1, correct what appears, run the 1,349 tests there, commit the files Unity creates.
2. Install it on an iPhone 11 and an iPhone 13 Pro or newer. Measure frame rate, memory over 20 minutes and heat; correct the table of devices.
3. Check tilt, thumb reach, legibility and vibration with real hands, first with people who have never flown a simulator.
4. Record on a device which shaders a flight uses and prepare them while loading.
5. Draw coarser ground in the mirror image.
6. Replace the engine and wind loops.
7. Let people play against the fighters and set the three levels by what they say.
8. Go on with milestone 2: split the session so that several simulated aircraft share one world, then a wingman or the second aircraft.
