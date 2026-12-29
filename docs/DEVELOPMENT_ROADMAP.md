# Development roadmap

Six milestones. Each one ends with something that can be installed, played and tested by itself, and nothing that worked
before may stop working. A milestone is finished when every exit criterion is met on a real iPhone, not when its code is
written.

Current position: **Milestone 1.** Its code and content are written and tested as far as that is possible without the Unity Editor
and without a phone. It is finished once the criteria that need both are met. The state of each one is in
[MILESTONE_1_REPORT.md](MILESTONE_1_REPORT.md).

In progress next to it: the three steps of the third report from the log. Step 1 is done; steps 2 and 3 are planned under
[Milestone 2](#steps-2-and-3-of-the-third-report-weapons-and-opponents).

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
| Combat | Radar, infrared tracker, Pike, Lance, cannon, countermeasures |
| Opponents | Recruit and Regular tiers; a player who manages energy beats one who does not |
| Wingman | Formation, four orders, survives without help |
| Interface | Combat display, damage display, hangar with loadout |
| Training | Four lessons with grading |

**Main risk:** opponents that cheat or look foolish. Mitigation: opponents fly the same flight model through the same control
inputs as the player, and are tested in headless tournaments before anyone sees them.

### Steps 2 and 3 of the third report: weapons and opponents

Agreed with the player on 2026-12-29, after step 1. The handling stays as it is: joystick only, easy, quick turns.

**Where step 2 stands.** The game does not use any of it yet, so the player sees nothing new:

| Piece | State |
| --- | --- |
| The four buttons on the glass: places on every screen, drawing, words, tests | Done. They appear once `TouchControls.Armed` is set. `CannonHeld` and three new commands say what the player wants, `ShowStock` fills in the number and the ring |
| Data classes in `Scripts/Combat` (`WeaponsConfig.cs`, `Targets.cs`) and their numbers in `Data/Combat/weapons.json` | Written and checked by tests, not used. The numbers are a first guess: nobody has played with them |
| Ammunition that comes back piece by piece, and all at once when asked to (`WeaponStock.cs`) | Written and tested, not used |
| Places of the thirteen targets (`TargetSites` in `Targets.cs`): ten on level ground on the two islands, three circles for boats | Chosen and tested. Trees still grow there |
| The weapons themselves, what targets do, how they are hit and how they shoot back | Not begun |
| Keys and gamepad, combat display, models, effects, sounds, both front ends | Not begun. They need the row above |

**The player's choices**

- Opponents come in every flight, also in the guided first flight. No separate mode and no switch to turn them off.
- Four buttons: cannon (fires while held), missile, bomb and flares. A mark on the ground shows where a bomb will fall.
- Damage is realistic and sometimes survivable.
- The opponent is a new fighter with a shape of its own, recognisable from afar, with less detail up close.

**Step 2: weapons and targets on the ground**

| What the player gets | How |
| --- | --- |
| Four buttons by the right thumb, left of brake and gear; the cannon's is the largest. Each shows what is left and the reload, can be moved in *Arrange controls*, and has a key and a gamepad button | `WidgetId` and `ControlCommand` extended at their ends; `TouchControls`, `TouchControlsView`, `Game/Controls/DeviceInput.cs`, `preview/web/input.js` |
| Aiming is automatic: the game picks the aircraft or ground target ahead. A ring closes when a missile is locked, a mark shows where to fire the cannon, another one on the ground where the bomb falls | New `Hud/CombatDisplay.cs`, reusing the place mark and edge arrow of `FlightDisplay.DrawWaypoint` |
| Ammunition comes back slowly in flight, and at once when standing at the base, as repairs do | Next to `FlightSession.Repair` |
| Targets: radar, missile launcher, anti-aircraft gun, depot and patrol boat, on the two islands without a village (east, north: −11.2, −4.8 km and −6.4, −9.6 km) and on the water. Launcher and gun fire back, so flares matter already | Targets are obstacles too, so that one can fly into them |
| A warning with a sound and an arrow towards where a missile comes from. Flares, a hard turn or both beat it | Missiles turn at a limited rate, so a late hard turn makes them overshoot |

Code: a new engine-free assembly `Scripts/Combat` with cannon, missile, bomb, flares, target choice and hits per part through
`AircraftSimulation.Hit`; its numbers in `Data/Combat/weapons.json`. The weapons are the invented ones of the design document (Pike,
Maul) with game values only. `PuffField`, `RibbonTrail` and `EffectsDirector` grow trails, explosions, flares and tracers. Models with
the system of `tools/art/airbase_kit.py`: missile, bomb, the five targets and their destroyed versions. New causes, cues and notices go
to the ends of their enums.

**Step 3: opponent fighters**

| What the player gets | How |
| --- | --- |
| The VK-27 Korshun: two engines far apart, two tall square fins, colours of its own, smoke that gives it away. It breaks by parts like the Kestrel | `tools/art/build_korshun.py`, reusing `meshkit.py` and `kestrel_airframe.Foil`; `tools/data/build_korshun_config.py` with every estimate marked as one, breakable parts included |
| Waves in every flight: the first one alone once the player is in the air, then pairs, with pauses, never more than three at once. None during take-off and landing, none behind the menus | `Gameplay/WaveDirector.cs` |
| They patrol, chase, fire cannon and missiles, drop flares, and can be collided with | New assembly `Scripts/Pilots`: they fly the same `AircraftSimulation` with the same `ArcadePilot` as the player, ground guard on |
| Guided first flight: after the lighthouse, cannon, missile, flares and bomb against real opponents, then back to base | New steps in `FlightGuide.cs` between `Lighthouse` and `ReturnToBase`; adjust `GUIDE_DONE` in `preview/web/main.js` and every comparison with `GuideStep` |
| Difficulty in the settings: Easy (the default), Normal, Hard. On Easy the first hit does not bring the player down | A settings field with a default |
| The loss card and the record count opponents downed, targets destroyed and missiles beaten | `PilotLog` fields with defaults |

Code: `Gameplay/Theatre.cs` owns all aircraft, weapons, targets and pieces, and `FlightSession` stays the player's view of it, the first
task of this milestone. `renderer.js` and `AirframeView.cs` learn to draw several skinned aircraft, and `DebrisField` to tell which model
a piece belongs to.

**For both steps**

- Both front ends at the same time: Unity (`Assets/BlackHorizon/Game`) and the preview (`preview/host/Bridge.cs`, `preview/web`). Rules
  live only in `Scripts`.
- Every new text in English and Spanish.
- New save fields have defaults; no save version changes.
- Placeholder sounds from `tools/audio/build_sounds.py`, listed as placeholders in [ASSET_REQUIREMENTS.md](ASSET_REQUIREMENTS.md).
- Code that runs every frame allocates nothing.
- Checks: tests for every weapon and target; hundreds of simulated fights in which no opponent crashes by itself; a player who dodges
  well survives on Easy; the letting-go check of the milestone 1 report again with the ground guard off; frame time with three
  opponents; touches on the joystick and a weapon at the same time; buttons that do not overlap on small screens; the whole first flight
  with opponents.

**Left open from step 1:** nothing any more. The last two tests are written: a lamp goes out with the part it sits on, and the view of a
wreck stays out of its smoke.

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
