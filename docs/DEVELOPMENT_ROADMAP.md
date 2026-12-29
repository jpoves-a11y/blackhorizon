# Development roadmap

Six milestones. Each one ends with something that can be installed, played and tested by itself, and nothing that worked
before may stop working. A milestone is finished when every exit criterion is met on a real iPhone, not when its code is
written.

Current position: **Milestone 1.** Its code and content are written and tested as far as that is possible without the Unity Editor
and without a phone. It is finished once the criteria that need both are met. The state of each one is in
[MILESTONE_1_REPORT.md](MILESTONE_1_REPORT.md).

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
