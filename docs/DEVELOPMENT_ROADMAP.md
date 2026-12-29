# Development roadmap

Six milestones. Each one ends with something that can be installed, played and tested by itself, and nothing that worked
before may stop working. A milestone is finished when every exit criterion is met on a real iPhone, not when its code is
written.

Current position: **Milestone 1.** Its code and content are written and tested as far as that is possible without the Unity Editor
and without a phone. It is finished once the criteria that need both are met. The state of each one is in
[MILESTONE_1_REPORT.md](MILESTONE_1_REPORT.md).

In progress next to it: the three steps of the third report from the log. Step 1 (accidents) and step 2 (weapons and targets on the
ground) are done; step 3, opponents in the air, is planned under [Milestone 2](#steps-2-and-3-of-the-third-report-weapons-and-opponents).

## Rules for every milestone

1. Automated tests pass (`dotnet test tools/dotnet/Tests`, then the same tests in Unity).
2. The flight test cards stay inside the ranges written in the tests.
3. Tested on the oldest supported iPhone before new content is added.
4. The milestone report lists completed features, files, tests, known bugs, missing assets, performance and next tasks.
5. Placeholders are listed in [ASSET_REQUIREMENTS.md](ASSET_REQUIREMENTS.md) and never described as final.

## Milestone 1: playable flight prototype

One aircraft, one airfield, one stretch of coast. Take off, fly, land.

| Part | Exit criterion |
| --- | --- |
| Project and iOS configuration | Clean clone opens in Unity 6.3 LTS without errors and builds an Xcode project from the menu |
| Flight model | Test cards inside range; published check case reproduced |
| Aircraft | One rigged, textured fighter with moving surfaces, gear, nozzle and wheels |
| Controls | Four schemes selectable in flight; throttle; gear; brakes; speed brake |
| Take-off and landing | Possible with every scheme; crash and restart work |
| Cameras | Chase and cockpit |
| Flight display | All navigation and landing symbols; respects safe areas |
| Environment | Airfield, coast, sea, sky, day cycle, wind |
| Languages | English and Spanish, switchable at any time |
| Performance | 30 fps minimum on iPhone 11, 60 fps on iPhone 13 Pro or later, no memory growth in 20 minutes |

## Milestone 2: aircraft and combat

First task: split `FlightSession` into a `Theatre` that owns all aircraft and a session that is one pilot's view of it.

| Part | Exit criterion |
| --- | --- |
| Aircraft systems | Component damage changes handling (airframe: done); five emergencies can be flown to a landing |
| Second and third aircraft | Levanter and Korshun pass their own test cards and feel different in a blind test |
| Cockpit | Gear, lights, autopilot, radio and display pages work by touching them |
| Combat | Cannon, missile, bomb and flares with the simple rules of an arcade game. Against targets on the ground: done. Against opponents in the air |
| Opponents | Recruit and Regular tiers; a player who manages energy beats one who does not |
| Wingman | Formation, four orders, survives without help |
| Interface | Combat display and damage display: done. Hangar with loadout |
| Training | Four lessons with grading |

**Main risk:** opponents that cheat or look foolish. Mitigation: opponents fly the same flight model through the same control
inputs as the player, and are tested in headless tournaments before anyone sees them.

### Steps 2 and 3 of the third report: weapons and opponents

Agreed with the player on 2026-12-29, after step 1. The handling stays as it is: joystick only, easy, quick turns.

**The player's choices**

- This is an arcade game in an invented world. Its weapons are simple game mechanics with numbers chosen for fun. They imitate no real ones.
- Opponents come in every flight, also in the guided first flight. No separate mode and no switch to turn them off.
- Four buttons: cannon (fires while held), missile, bomb and flares. A mark on the ground shows where a bomb will fall.
- Damage is realistic and sometimes survivable.
- The flight display is easy to read, sparse and a little transparent.
- The opponent is a new fighter with a shape of its own, recognisable from afar, with less detail up close.

**Step 2: weapons and targets on the ground. Done.**

| What the player gets | Where it is |
| --- | --- |
| Four buttons by the right thumb, left of brake and gear, the cannon's the largest. Each shows how many are left and a ring while more come back, and turns green when now is the moment. They can be moved in *Arrange controls*, and each has a key (F, V, X, T) and a gamepad button | `TouchControls`, `TouchControlsView`, `Game/Controls/DeviceInput.cs`, `preview/web/input.js` |
| **Aiming by itself.** A circle lies around the flight path. The game picks the target nearest to its middle; what is inside can be hit. An arrow at the edge shows the way to the nearest one when none is ahead | `Combat/AimCircle.cs`, `Hud/PlaceMark.cs` |
| **Cannon:** hits whatever is in the circle and near enough, with tracers | `Combat/Battle.cs` |
| **Missile:** a ring around the target fills up in 0.9 seconds. Then the button is green, and the missile flies to the target on a curve and arrives | `Combat/Battle.cs`, `Combat/Pictures.cs` |
| **Bomb:** a mark on the ground shows where it will land. Close to a target the mark jumps onto it and the button turns green | `Combat/Battle.cs` |
| **Flares:** three times out of four a missile goes for them instead | `Combat/Battle.cs` |
| Everything comes back by itself in flight, and at once when the aircraft stands at the base | `Combat/WeaponStock.cs`, `FlightSession` |
| **Thirteen targets** on the two islands without a village and at sea: two radars, two launchers, three gun turrets, three depots and three boats that drive in circles. They have health, burn when they are destroyed and leave wrecks. One can fly into them | `Combat/Targets.cs`, `Combat/TargetSet.cs`, `Gameplay/FlightObstacles.cs`, `tools/art/combat_kit.py` |
| **They answer.** A launcher aims for three seconds, twice as long once the radar of its island is gone. Then one missile comes, never two at a time. A turn of 30 degrees within its last three seconds dodges it. Turrets fire in bursts and hit someone who turns five times less often. Nobody shoots during the guided flight | `Combat/Battle.cs` |
| Warnings of one or two words, an arrow towards what comes, beeps that get faster | `Hud/CombatDisplay.cs`, `Gameplay/CombatDirector.cs` |
| Points in flight; targets destroyed and missiles dodged in the record; a loss card that says what brought the aircraft down | `PilotLog`, `LossReport` |
| An easy flight display as the default: speed, height and direction in a row, in km/h and metres, then only what matters at the moment, and nothing under a thumb. The transparency can be set. The display of before is called "Full" in the settings | `Hud/EasyReadouts.cs`, `Hud/FreeSpace.cs`, `Hud/DisplaySettings.cs` |

All numbers are in `Data/Combat/weapons.json`; `WeaponsConfig.cs` says what each one means. The first plan had missiles that steer at a limited
rate and shells with a path of their own. What was built is simpler: circles, clocks and chances decide, and whatever flies is a picture on
a drawn curve. It is easier to play, easier to tune and the same at every frame rate.

Still open: nobody has played it on a phone, so every number is a first guess. The sounds are placeholders that were measured and never heard.
The guided flight does not teach the weapons yet; that is part of step 3.

**Step 3: opponent fighters**

| What the player gets | How |
| --- | --- |
| The VK-27 Korshun: two engines far apart, two tall square fins, colours of its own, smoke that gives it away. It breaks by parts like the Kestrel | `tools/art/build_korshun.py`, reusing `meshkit.py` and `kestrel_airframe.Foil`; `tools/data/build_korshun_config.py` with every estimate marked as one, breakable parts included |
| Waves in every flight: the first one alone once the player is in the air, then pairs, with pauses, never more than three at once. None during take-off and landing, none behind the menus | `Gameplay/WaveDirector.cs` |
| They patrol, chase, fire cannon and missiles with the rules of step 2, drop flares, and can be collided with | New assembly `Scripts/Pilots`: they fly the same `AircraftSimulation` with the same `ArcadePilot` as the player, ground guard on |
| Guided first flight: after the lighthouse, cannon, missile, flares and bomb against real opponents, then back to base | New steps in `FlightGuide.cs` between `Lighthouse` and `ReturnToBase`; adjust `GUIDE_DONE` in `preview/web/main.js` and every comparison with `GuideStep` |
| Difficulty in the settings: Easy (the default), Normal, Hard. On Easy the first hit does not bring the player down | A settings field with a default |
| The loss card and the record also count the opponents downed | A `PilotLog` field with a default |

Code: `Gameplay/Theatre.cs` owns all aircraft, weapons, targets and pieces, and `FlightSession` stays the player's view of it, the first
task of this milestone. `renderer.js` and `AirframeView.cs` learn to draw several skinned aircraft, and `DebrisField` to tell which model
a piece belongs to.

**For every step**

- Both front ends at the same time: Unity (`Assets/BlackHorizon/Game`) and the preview (`preview/host/Bridge.cs`, `preview/web`). Rules
  live only in `Scripts`.
- Every new text in English and Spanish.
- New save fields have defaults; no save version changes.
- Placeholder sounds from `tools/audio/build_sounds.py`, listed as placeholders in [ASSET_REQUIREMENTS.md](ASSET_REQUIREMENTS.md).
- Code that runs every frame allocates nothing.
- Checks: tests for every weapon and target; hundreds of simulated fights in which no opponent crashes by itself; a player who dodges
  well survives on Easy; the letting-go check of the milestone 1 report again with the ground guard off; frame time with three
  opponents; touches on the joystick and a weapon at the same time; buttons that do not overlap on small screens; the whole first flight
  with opponents. After step 2, `preview/check.js` presses every new button on three sizes of phone.

## Milestone 3: world and airbase

| Part | Exit criterion |
| --- | --- |
| Streaming | 60 × 60 km flown at Mach 1.2 at 200 ft without visible gaps or frame drops over 50 ms |
| Regions | Calder Coast and Lantern Isles at final art quality |
| Calder Point | Briefing room, hangar, tower, maintenance and training areas can be visited |
| Weather | Moving fronts; six conditions; all affect flight |
| Traffic | Twenty simulated aircraft with radio and navigation |
| Aircraft | Drover flying; Shepherd control prototype decided |

**Main risk:** memory. Mitigation: a fixed budget per streaming cell enforced by an automated check.

## Milestone 4: campaign

| Part | Exit criterion |
| --- | --- |
| Mission tools | A designer can build a mission from assets without writing code |
| Act I | Three missions complete with voice or subtitles, branches and debriefings |
| Story state | Every branch of every shipped mission reachable in an automated run |
| Squadron | Relationships, memory, injuries, permanent loss |
| Acts II to V | Delivered act by act; each act is playable before the next begins |
| Cinematics | Nine sequences |

**Main risk:** scope. Fifteen missions with branches are the largest part of the game. Mitigation: Act I ships internally as
a complete small game; later acts reuse its tools and may lose optional objectives but not consequences.

## Milestone 5: open world

| Part | Exit criterion |
| --- | --- |
| Theatre simulation | Runs thirty simulated days unattended without a side collapsing or freezing |
| Event director | Twelve event types; no repeated event within an hour |
| Remaining regions | Six more, unlocked by story or qualification |
| Career | Ranks, qualifications, logbook, awards, supply points, liveries |
| Remaining aircraft | As listed in the aircraft document |
| Story link | Campaign and open world change each other in both directions |

## Milestone 6: polish and release

Final audio and score, review of both languages by native speakers, accessibility review, device matrix, thermal and battery targets, App Store materials,
privacy manifest, age rating, closed beta through TestFlight, fixes, release.

## Dependencies between milestones

```
M1 flight ──► M2 combat ──► M4 campaign ──► M6 release
      └─────► M3 world  ──┬► M4 campaign
                          └► M5 open world ─► M6
```

## Relative size

| Milestone | Size | Where the effort goes |
| --- | --- | --- |
| M1 | 1 | Code, one aircraft |
| M2 | 2 | Artificial intelligence, two aircraft, effects |
| M3 | 4 | Environment art |
| M4 | 8 | Writing, missions, characters, voice, cinematics |
| M5 | 5 | Simulation, more art, more aircraft |
| M6 | 3 | Testing, audio, release |

The code can be built steadily by a very small team. The art, voice and mission content at the quality described in the
design document cannot: that work is comparable to a commercial production and needs artists, writers, actors and a
composer, or bought assets with suitable licences. Milestones 1 and 2 are designed to be worth showing without them.

## Risks across the project

| Risk | Signal | Response |
| --- | --- | --- |
| Heat on older phones | Thermal state "serious" within 15 minutes | Governor lowers resolution first, then effects, then frame rate |
| Touch controls tire the player | Sessions under four minutes in tests | Arcade scheme as default, bigger targets, gyroscope option |
| Storage | Install over 2 GB | On-demand download of regions, always playable offline once installed |
| Art inconsistency | Assets from different sources look different | One material standard, one lighting set-up, review scene |
| Flight model too demanding | Beginners crash on every landing | Arcade scheme with landing help as default; the simulation stays one tap away |
| Licences | Asset without a clear licence | Not merged. Each asset has a row in the asset document |

## Log

| Date | Entry |
| --- | --- |
| 2026-12-28 | Flight core, regression tests, design documents. Milestone 1 started |
| 2026-12-28 | Aircraft, airbase, region, controls, displays, effects and placeholder sounds. Browser preview with the same core and shading |
| 2026-12-28 | Spanish added next to English, switchable. From now on every text is written in both languages |
| 2026-12-28 | Unity project: rendering, input, menus, sound, saves, quality control, first-open set-up, iPhone build. Compiled against Unity 6.3; not opened in the Editor yet |
| 2026-12-28 | Milestone 1 report written. Open: first run in the Editor and on phones, measurements, corrections from both |
| 2026-12-29 | First report from a phone: steering by touch did nothing, because the iPhone's browsers number fingers differently. Corrected. The default scheme now has a joystick beside pointing; terrain protection also covers a forgotten gear |
| 2026-12-29 | Second report: handling should be more like an arcade game, steered with the joystick only, easier to turn and to fly. New default scheme "Arcade": quick, level turns, a throttle that sets the speed, terrain protection everywhere, landing help. Pointing is gone. The three other schemes stay pure simulation. Found on the way and corrected in Arcade, Simulation and Tilt: hard steering on the runway tipped the aircraft over. In Advanced it still can |
| 2026-12-29 | Third report: the handling is right. Wanted: real accidents, weapons, opponents that attack, targets on the ground. Taken out of milestone 2 and built in three steps. **Step 1, accidents, is done:** the aircraft breaks where it is hit, pieces fly off, damage changes the handling and can be brought home. Protection from the ground is now a switch and off at the start |
| 2026-12-29 | Steps 2 and 3 written down in detail under milestone 2, with the player's choices. Of step 2 only the first data classes exist; nothing uses them yet |
| 2026-12-29 | The two tests left open from step 1 are written. They found one fault, now corrected: a wreck that still slides leaves its smoke behind it, just where the view stood |
| 2026-12-29 | The four buttons of step 2 are laid out, drawn and tested, and stay hidden until the aircraft carries weapons |
| 2026-12-29 | Step 2: the numbers of the weapons, the ammunition that comes back and the places of the targets, with ten tests. Nothing uses them yet, so the buttons stay hidden. The pause button of the preview works on touch |
| 2026-12-29 | Report: the pause button of the preview did nothing in flight. It never had: at the start of a frame the page emptied the list of events, and with it everything that touches had raised since the last frame. Corrected, and `preview/check.js` now presses the buttons in a browser on three sizes of phone |
| 2026-12-29 | **Step 2 is done:** weapons and targets on the ground, in Unity and in the preview. The rules are those of an arcade game, circles, clocks and chances, and simpler than first planned |
| 2026-12-29 | Report: the display should be easier, simpler, intuitive and a little more transparent. A new easy display is the default, in km/h and metres, one thing at a time and nothing under a thumb. The one of before is "Full" in the settings, next to a slider for the transparency |
