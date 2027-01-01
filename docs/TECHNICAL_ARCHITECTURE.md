# Technical architecture

How Operation Black Horizon is built, why it is built that way, and where the parts that do not exist yet will go.
What works today is in [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md); how to open and build the project is in the
[README](../README.md).

| | |
| --- | --- |
| Engine | Unity 6.3 LTS, `6000.3.31f1` |
| Rendering | Universal Render Pipeline 17.3, Metal |
| Platform | iPhone, iOS 16 or later, landscape. IL2CPP, 64 bit |
| Language | C# 9, .NET Standard 2.1 |
| Packages | URP, Input System 1.20.2, Test Framework 1.6. Nothing else, and nothing from the Asset Store |

## 1. Principles

1. **The game is plain C#.** Flight, controls, cameras, instruments, world, effects, sound mix, saves and rules live in
   assemblies that cannot see Unity. A compiler, a test runner or a web page can run them without the Editor.
2. **Unity is an adapter.** It reads fingers and sensors, draws, plays sounds and shows menus. It holds no rules.
3. **One source for every fact.** One flight model file, one text table, one shader library, one height function for ground,
   physics and scenery.
4. **Data decides, code executes.** A second fighter is a new data file and a new asset. It is not a new class.
5. **Calls go down, events go up.** A module knows the modules below it and nothing about those above. There is no global
   event bus and no service locator.
6. **No stubs.** Modules of later milestones are described here and do not exist as empty classes.

## 2. Layers

```
  iPhone / Editor                                       Browser preview
┌──────────────────────────────────────────┐   ┌───────────────────────────────┐
│ BlackHorizon.Game          (Unity, URP)  │   │ preview/web   (WebGL2, HTML)  │
│ Boot · Controls · Rendering · UI ·       │   │ preview/host  (WebAssembly)   │
│ Telling · Audio · Performance · Data     │   │                               │
└───────────────────┬──────────────────────┘   └───────────────┬───────────────┘
                    │                                          │
┌───────────────────┴──────────────────────────────────────────┴───────────────┐
│ Gameplay      FlightSession: one flight from start to landing or crash       │
│               Campaign: the story, page by page · Mission: a flight of it    │
├──────────────────────────────────────────────────────────────────────────────┤
│ Hud · Effects · Combat · Controls · Cameras · AircraftSystems · World · Audio│
├──────────────────────────────────────────────────────────────────────────────┤
│ Story                                                                        │
├──────────────────────────────────────────────────────────────────────────────┤
│ FlightPhysics                    Localisation                 Saving         │
└──────────────────────────────────────────────────────────────────────────────┘
                  engine-independent, 13 assemblies, tested headless
```

Everything below the two front ends is compiled with `noEngineReferences`, so a `using UnityEngine` there is a build error.
The same files are compiled three times: by Unity, by the .NET test project and by the WebAssembly build of the preview.

### Folders

| Folder | Content |
| --- | --- |
| `Assets/BlackHorizon/Scripts` | The engine-independent game |
| `Assets/BlackHorizon/Game` | The Unity side, and `Game/Editor` with set-up, import rules, checks and the iPhone build |
| `Assets/BlackHorizon/Shaders` | `Library` is shared with the preview; the rest is Unity only |
| `Assets/BlackHorizon/Data` | Flight model, rig, numbers of the fight and texts as JSON, and the screenplay of the story as plain text |
| `Assets/BlackHorizon/Art`, `Audio` | Models, textures, fonts, sounds, with their licences. `Art/Story` has the faces, the films and the map, `Audio/Voices` every spoken line |
| `Assets/BlackHorizon/Settings` | URP assets |
| `Assets/BlackHorizon/Tests` | `EditMode` runs with and without Unity; `Unity` needs the Editor |
| `Assets/BlackHorizon/Content`, `Scenes` | Written by the Editor when the project is first opened |
| `tools` | Scripts that produce art, sounds, data and region maps; the headless test and flight test programs |
| `preview` | The browser version |

## 3. Modules

The names in the first column are those of the project brief.

| Module | Where it lives | After milestone 1 |
| --- | --- | --- |
| **FlightPhysics** | `Scripts/FlightPhysics` | Complete for conventional aircraft |
| **AircraftController** | `Scripts/Controls`, `FlightPhysics/FlightControl` | Complete: four schemes, assistance, flight control computer |
| **AircraftSystems** | `Scripts/AircraftSystems`; engine, fuel, gear and structure in `FlightPhysics` | Rig, moving parts, warnings, engine, fuel, gear, brakes, flaps, an airframe that breaks part by part. Failures of systems: M2 |
| **CameraSystem** | `Scripts/Cameras` | Chase, cockpit, fly-by, orbit, wreck, and down on the mark of a bomb |
| **WeatherSystem** | `Gameplay/Weather.cs`, `FlightPhysics/Environment`, `World/SkyClock.cs` | Three conditions, wind, gusts, day cycle. Moving fronts: M3 |
| **WorldStreaming** | `Scripts/World`, `Game/Rendering/TerrainView`, `TreeView` | One region, streamed. More regions: M3, M5 |
| **InputSystem** | `Game/Controls`, `Scripts/Controls` | Touch, tilt, keyboard, game controller |
| **UIManager** | `Game/Boot/GameFlow`, `Game/UI`, `Scripts/Hud` | Menus, flight display in an easy and a full form, marks of the fight, cockpit displays |
| **AudioSystem** | `Scripts/Audio`, `Game/Audio` | Complete mix with placeholder sounds |
| **SaveSystem** | `Scripts/Saving`, `Game/Boot/Profile` | Settings, pilot's record and the campaign, which is saved at every scene and after every flight |
| **ProgressionSystem** | `PilotLog` in `Gameplay/GameSettings.cs` | A record of flights. Ranks and qualifications: M5 |
| **MissionSystem** | `Mission*.cs`, `FlightGuide` and `LandingJudge` in `Gameplay` | The twenty-one flights of the story, all of them data; one guided lesson and landing grades |
| **CombatSystem** | `Scripts/Combat`, `Gameplay/CombatDirector` | Cannon, missile, bomb and flares against thirteen targets and waves of fighters, all of which answer |
| **EnemyAI** | `Combat/FighterSet.cs`, `WaveClock.cs`, `BattleFoes.cs` | Enemy fighters on three levels, as actors with moods |
| **SquadronAI** | `Gameplay/MissionCast.cs`; planned for the open world: `Scripts/Pilots` | Everybody who flies, swims or drives beside the player in the story, as actors with orders. Pilots who fly the real model: later |
| **CampaignSystem** | `Gameplay/Campaign.cs`, `Scripts/Story/CampaignSave.cs` | The whole story from the prologue to four endings, with its book |
| **NarrativeSystem** | `Scripts/Story`, `Gameplay/Narration.cs`; `Game/Telling` | Screenplay, facts, conditions, decisions; voices, lips, portraits and films |
| **EconomySystem** | planned: `Scripts/Career` | M5 |

Section 13 says how the planned modules connect.

## 4. Simulation

`AircraftSimulation` advances one aircraft in steps of 1/240 second. It takes a `PilotInput` and returns state, telemetry and
events. It is deterministic: the same inputs give the same flight, bit for bit on one platform, which makes tests
repeatable and allows replays.

```
PilotInput ─► FlightControlComputer ─► Actuators ─► aerodynamics ┐
                       ▲                            engine       ├─► forces ─► RigidBody ─► state
                       │                            landing gear ┘                            │
                       └──────────────────────────── sensors ◄───────────────────────────────┘
```

- **Aerodynamics** are tables over angle of attack, sideslip and control deflection (`IAeroModel`), with corrections for Mach
  number, ground effect, gear and flaps. Stall is in the tables and is not a special case.
- **The flight control computer** turns the stick into a load factor and a roll rate, inverts the aerodynamic model to find the
  control deflections that produce them, and keeps the aircraft inside its limits. Without it, a relaxed-stability fighter
  could not be flown with a thumb.
- **Help beyond physics** is one field of `PilotInput`, `PathHelp`. It asks for a turn and an acceleration of the flight path. The
  simulation works out what the real forces give and adds what is missing, and the nose follows the path. Only the arcade
  scheme fills it in; in the other schemes nothing is added, and a test watches over that. Everything downstream still sees
  one consistent aircraft: load, angle of attack, engine, sound, vapour.
- **Structure.** `AirframeDamage` keeps the health of thirteen parts, described in the aircraft's data file: where a part is, how much it stands,
  what it weighs, which share of the lift it carries. A lost part takes its lift, control, mass and drag balance with it, so an aircraft without a
  wing tip flies crooked by itself, and one without a wing cannot be held. The help of the arcade scheme fades with the damage. Seven panels hang
  on them (flaps, slats, rudder, petals of the brake) and come off when the part that carries them has worn down so far. Losing one is no accident.
- **What damage feels like** long before that is a matter of six zones (`AirframeZone`): both wings, engine, tail, rudder, nose. `Felt` says from 0 to 1 how
  much of it one feels, and what follows are four plain numbers that every scheme uses: how hard the aircraft pulls to one side (`Pull`), how much
  it sways (`Wander`), how much the nose sinks (`Droop`) and what is left of thrust and speed (`Thrust`, `Pace`). In the arcade scheme `ArcadePilot` adds them
  to what the thumb asks for, in the others `PilotControls` moves the stick. They stay smaller than what the joystick can do, and a test holds against each.
- **What damage looks like.** `AirframeWounds` only watches those books. Every blow, whoever dealt it, leaves a burnt spot at its place and throws
  scraps; smoke and flames follow from how much of its strength a part has lost. The shader gets eight spots (`_BH_Wounds`) and paints soot, bare
  metal and holes there, so no second set of textures is needed. Smoke is a ribbon close by it and puffs further away, thinner where it would hide the way ahead.
- **Contact.** `HullContacts` tests the parts against the ground, the sea and whatever `IObstacles` knows near them. Blows are shared: a part
  takes what the speed across the surface and its own toughness say, and pushes the aircraft by the rest. Sliding wears parts down.
  `WorldObstacles` answers for buildings, masts, vehicles, parked aircraft and trees, from the same lists the picture is drawn from.
- **Pieces.** `DebrisField` follows up to 24 broken parts as simple bodies that tumble, bounce, slide, burn, float and sink. They have no
  influence on the flight.
- **The fight** runs once per frame beside the simulation, see below.
- **Rendering between steps:** the picture shows an interpolated pose, so 30, 60 and 120 frames per second look equally smooth
  and fly identically.
- **Cost:** about 1.8 µs per step on the development computer, without allocating memory. One aircraft needs less than half
  a millisecond per second of flight, so simulating a few dozen at once is realistic. Not yet measured on a phone.

### The fight

`Battle` holds all of the arcade fight. It takes the place, the attitude and the buttons of the player and returns events. It simulates
nothing: it is a game of circles, clocks and chances.

- **What counts** is decided by simple rules. `AimCircle` picks the target nearest to the middle of a circle around the flight path; a ring fills
  while it stays inside; a clock runs until something arrives; a stock says what is left; a chance is drawn from a seeded series, so that the
  same flight always goes the same way.
- **What is seen** is a picture of that. Missiles, bombs and tracers move along drawn curves (`Pictures.cs`) and end where and when the rules say.
  Fighters far away are drawn up to 2.6 times as big as they are (`CombatModels.Enlarged`), with their lights, and the rules do not know it.
- **Numbers** stand in `Data/Combat/weapons.json`. `WeaponsConfig` says what each one means and notices when one is missing.
- **`CombatDirector`** connects it with the flight. Buttons go in; smoke, sounds, damage through `AircraftSimulation.Hit`, words for the display
  and the shaking of the camera come out. `CombatModels` and `CombatLights` list what has to be drawn, for both front ends.
- **Targets** are obstacles as well (`FlightObstacles`), so one can fly into them. No tree grows where one stands. So is what the story builds into the
  sea: a platform, an airfield on piles, a ferry (`CastWalls`).
- **The bomb** has a mark on the ground, `BombMark`, and a fence that the mark cannot leave: a circle around a place a little ahead of the aircraft, which
  goes along with it. While the button is held, `BombAim` in `Gameplay` gives the joystick to the mark, lets the aircraft fly on level behind the ground
  guard, whatever the scheme, and sends the camera above the fence. The mark is pushed about like a piece on a board, keeps its place in the fence when
  nobody pushes, and takes hold of a target next to it. Nobody computes where a bomb would fall: it flies a drawn curve to the mark. Letting go of the
  button drops it. A finger that slid away, that the system took, a call or a pause do not. Afterwards `BombAim.Watching` keeps the camera there until
  the bomb has landed, unless the player steers or is attacked.
- **Fighters** (`FighterSet`) are actors and no simulated aircraft. Each has a mood, roaming, attacking, passing, breaking, hunting, overtaking, leaving
  or falling, and every mood is a goal to fly to and a clock. It turns towards the goal, no tighter than the data allows, and leans into the turn.
  Before it moves it looks at the ground up to nine seconds ahead and climbs in time. `WaveClock` says when the next ones come.
- **Who may attack** is decided in `BattleFoes.cs`: so many at a time as the level says, and never while a missile is on its way. On Easy only one that
  the player has seen ahead for a while (`Fighter.shown`); when none was for a long time, any of them may. With wits (`LevelConfig.wits`) a dice may
  send it behind the player instead, where it hunts: burst after burst and a missile in the end, until the player has turned or braked enough
  (`Fighter.shaken`). Then it overtakes and is an easy target for some seconds. Nobody shoots while the player falls.
- **One list of foes.** `FoeList` numbers targets and fighters together, so circle, ring, cannon and missile need no second rule. While fighters are
  about, targets on the ground count only inside the circle.
- **Levels.** `Battle.Difficulty` picks a row of factors from the data file. It can change in flight.
- **The lesson** uses the same fight: `SendTame` sends a fighter that leads the player to a place and does no harm, `SendGentle` a missile that never
  hits.

### The story

Everything that happens in the story is written in `Data/Story`, in a small language of its own that looks like a screenplay
([STORY_LANGUAGE.md](STORY_LANGUAGE.md)). No line, decision or flight of it is in the code.

```
Data/Story/*.txt ─► ScreenplayReader ─► Screenplay ─► Storyteller ─► Campaign ─► StoryPage ─► PageView (Unity) · story.js (preview)
                                         steps         facts,         │    ▲
                                                       conditions     ▼    │
                                                                    Mission ─► FlightSession, Battle, MissionCast
```

- **`Screenplay`** is a flat list of steps. `if`, `choice` and `goto` are jumps in it, so a place in the story is one number, and a save is the name of a
  scene and the facts.
- **`Storyteller`** follows the steps, decides conditions, writes facts down and hands over everything else. It knows nothing about pages or flights.
- **`Campaign`** turns steps into pages and remembers how far the player has come. It never waits for a front end: whoever shows it asks for the page
  (`StoryPage`, a plain object with finished texts in the language of the player) whenever its number has changed, and says when the player wants to go on.
- **`Mission`** flies one flight of it: several courses of steps side by side, the flight itself and every `on` block that has begun. `MissionOrders` carries
  out orders, `MissionWatch` knows what a flight can wait for. It starts from the middle when somebody fails, with the cast and the facts of the last checkpoint.
- **`MissionCast`** are actors like the enemy fighters: a place, an order and limits. They bank into their turns, keep a formation with the player, take off, land,
  fall and burn, and both front ends draw them from the same list as the things of the fight. Of an opponent that stops fighting nobody sees that it changes sides.
- **`MissionLook`** takes the camera away from the aircraft for a few lines: to a view that the screenplay names, along with somebody who flies, or as a photograph.
  The aircraft flies on by itself meanwhile, nobody harms it and clocks stand still. Ground and trees at the other place get ready before it is needed.
- **`Narration`** is the clock of a page: which voice is to be heard, how many letters are written, what the mouth does, and when it is time to go on. A front end
  only plays what is named there. With the sound off a page takes the time that one needs to read it.
- **Voices** are one MP3 for each chapter and language, with an index: which line lies where, and a letter for the mouth in every 50 ms. A line is found by a number
  that is made of who says it and what, so a line that is rewritten falls silent instead of saying the wrong thing, and a test names it.
- **Faces** are one sheet for each person: five moods, and for each of them the mouths and the eyes that are laid over it. Nothing is animated beforehand; who
  speaks, blinks or looks away is decided while it happens.
- **Films** are short, silent and drawn beforehand. They run to a point from which they go round for as long as somebody talks. What is heard in them stands in
  their index and is played by the game, so it can be turned down. A close look has no sound of a place of its own: what was to be heard before goes on. A film
  that is missing or cannot be played leaves the landscape behind the page.
- **What the landscape shows** is the real world at the hour and in the weather of the scene, seen by a camera that the screenplay places.

Reading the whole screenplay takes a few hundredths of a second. `ScreenplayTests` goes from the first page to the last with random answers, sees every line that is
written, and flies every flight.

### Axes and units

| Space | Axes | Used by |
| --- | --- | --- |
| World | x north, y east, z down; metres, double precision | Everything in `Scripts` |
| Body | x forward, y right, z down | Flight physics |
| Unity | x east, y up, z north; single precision | Rendering |
| Screen | points from the bottom left, y up | Controls, flight display, menus |

`FlightPhysics/Math/FrameConversion.cs` is the only place that converts between the first three. SI units inside; knots,
feet and degrees appear only in telemetry and names that say so.

## 5. One frame

The scene contains one script, `GameRoot`. It creates every part of the game in `Awake` and runs them in a fixed order, so
nothing depends on Unity's script execution order.

| Step | Work | Class |
| --- | --- | --- |
| 1 | Screen size, notch, points per pixel | `ScreenPoints` |
| 2 | Fingers, tilt, keys, controller | `DeviceInput` |
| 3 | Controls, simulation, fight, camera, effects, sound mix, sky | `FlightSession.Update` |
| 4 | Events: sound, vibration, screens | `GameFlow.React` |
| 5 | Quality and resolution | `PictureQuality` |
| 6 | What is in the picture; uploads of new ground and trees | `WorldRenderer.Prepare` |
| 7 | Volume, pitch and filters | `SoundscapePlayer` |
| 8 | Menus and the pages of the story | `GameMenus`, `StoryScreens` |
| 9 | Drawing, when URP renders the camera | `WorldRendererFeature` |

`FlightSession` is the seam. It owns the simulation and everything that reacts to it, and reports moments worth a sound or a
panel as `SessionEvent`s: throttle detent, touchdown with its sink rate, overstress, crash with its cause, and so on.

## 6. World

The first region is a square of about 65 km. Its shape is a **function** and not a stored height map: `CalderCoast.Height(north, east)`.
Wheels, terrain mesh, trees, buildings and the painted maps all call the same function, so a wheel can never sink into
ground that is drawn elsewhere, and the region costs no storage.

- **Terrain:** five levels of square chunks, 512 m to 8 km wide, 32 × 32 quads each. `TerrainStreamer` decides which are needed;
  up to three background threads build them; the main thread uploads at most three per frame. A chunk is replaced only when
  all four of its children are ready, so holes cannot appear. Skirts hide the seams between levels.
- **Trees:** 512 m tiles with up to 1,296 trees, placed by a seeded function in the background, drawn as instances from one buffer.
- **A second place:** both streamers take one more point (`Also`) and keep the ground and the trees around it ready as well. The view of the bomb needs
  that: it looks from close by at a place far ahead of the aircraft. It gets ready as soon as there is a mark, before anybody holds the button.
- **Airfield:** runway, taxiways, markings, buildings and lamps come from `AirfieldLayout`, which physics and rendering share.
- **Sea and sky:** functions of position, wind and time.

### Precision

Single precision is good to about a millimetre 15 km up, which is too coarse for a cockpit half a metre from the eye. Two
rules prevent trembling and misplaced surfaces:

- **Scenery** is placed relative to a *render origin* that jumps after the aircraft in steps of 512 m.
- **The aircraft itself** is placed relative to the *eye*. The difference is computed in double precision on the CPU, and no
  matrix that reaches the graphics chip contains the eye's position. `ViewTests` guards this rule.

## 7. Rendering

URP owns the screen, the camera and the menus on top. The picture in between is drawn by one renderer feature that records
the whole frame as render graph passes. The camera's culling mask is empty and there are no scene objects to cull.

**Why not URP's own lit shaders and passes?** The look depends on things that URP does not have on iPhone: a sky, haze and
clouds that light everything consistently, planar mirrors, light shafts and a cockpit next to a horizon 60 km away.
Drawing them on top of the standard path costs more than drawing them once. It also lets the browser preview use the same
shading code. The price is that standard URP materials do not appear by themselves; see "Adding ordinary Unity objects".

### Passes

| # | Pass | Target | Note |
| --- | --- | --- | --- |
| 1 | Aircraft Shadow | 1024² or 2048² depth | Every frame, 19 m wide, sharp; 72 m wide around a wreck, so that its pieces have one too |
| 2 | Wide Shadow | same size, 16 bit | Buildings, targets and trees, 1.1 km wide. Redrawn only when the viewer moved 70 m, new trees arrived, a target fell or the light turned |
| 3 | Mirror Image, Mirror Blur | 0.33–0.5 of the scene | Sea, or the wet runway when low above it. Off at Low |
| 4 | Scene | B10G11R11, 1–4 samples | Opaque: aircraft, buildings, the things of the fight, trees, ground, sky, sea, cockpit |
| 5 | Depth Resolve | R32F | Only on chips that cannot do it themselves. No supported iPhone needs it |
| 6 | Clouds And Light Shafts | 0.25–0.5 of the scene | Ray-marched |
| 7 | Composition | B10G11R11 | Joins 4 and 6, bends light behind the nozzle, then draws everything see-through |
| 8 | Glare | half size and smaller | Six steps down, five up |
| 9 | Picture | the screen | Tone, colour grading, then flight display and touch controls at full resolution |

Depth is reversed. The nearest 2% of its range is reserved for the cockpit, from 5 cm to 40 m, so the cockpit never cuts into
the world and both keep their precision.

### Requested graphics features

| Feature | Implementation |
| --- | --- |
| Procedural instancing | Trees, buildings, targets, missiles, lamps and smoke are drawn from structured buffers with instanced procedural draws |
| Directional light | One light, sun or moon, from `SkyClock`; two shadow maps plus the shadows of the clouds |
| Rigged 3D mesh | 40 bones, two per vertex: control surfaces, gear, doors, nozzle, canopy, stick, pedals, pilot's head, and every part that can break off |
| PBR textures | Base colour, normal, metal/occlusion/smoothness and emission maps; GGX reflection, sky light with occlusion |
| Planar reflections | A mirrored view of the scene for sea or wet runway, blurred by waves and roughness |
| Emissive bloom | Emission textures, burner, lamps and displays feed the glare pass |
| Volumetric light | Haze is lit step by step along each view ray and shadowed by the clouds, which gives beams under broken cloud |
| Colour grading | Shadow and highlight tint, saturation and contrast follow the height of the sun; tone curve; vignette; greying under high load |

### Shared shader library

`Shaders/Library/*.hlsl` holds the shading: atmosphere, clouds, ground, sea, surfaces, airfield, effects, grading. Unity compiles
it as HLSL and the preview as GLSL ES 3.00 through a prelude of macros in `preview/web/shaders.js`. To keep both working, the
library uses no matrices, no implicit conversions, no vector constructors with one argument and no static constants. All
functions start with `BH`.

### Quality levels

| | Low | Medium | High | Ultra |
| --- | --- | --- | --- | --- |
| Pixels per point | 1.5 | 1.8 | 2.0 | 2.4 |
| Samples | 1 | 2 | 4 | 4 |
| Mirror, share of the scene | off | 0.33 | 0.4 | 0.5 |
| Clouds and shafts, share of the scene | 0.25 | 0.33 | 0.4 | 0.5 |
| Cloud / shaft steps | 14 / 6 | 20 / 8 | 28 / 10 | 40 / 14 |
| Shadow map | 1024 | 1024 | 2048 | 2048 |
| Trees one by one, metres | 900 | 1,300 | 1,800 | 2,300 |
| Terrain detail factor | 1.1 | 1.3 | 1.5 | 1.7 |

The screens of iPhone 11 and SE have 2 pixels per point, all others 3. Instruments, controls and text are always drawn at that
full resolution. The values are in `Game/Rendering/RenderLevel.cs`.

### Adding ordinary Unity objects

Characters or props that should use the standard workflow (animator, prefab, URP material) need three things: a pass
between 4 and 6 that draws a `RendererList` into the Scene target, a shader pass tagged for it that includes `Shaders/Library`
for light and haze, and positions relative to the render origin. This is planned for the base interiors in milestone 3.

## 8. Controls

```
fingers ─► TouchControls ─┐
tilt ────► GyroSteering ──┼─► PilotControls ─► PilotInput ─► aircraft
keys, controller ─────────┘        ▲
        ArcadePilot, CruiseControl, LandingHelp, PathGuard
                      ApproachPower
```

- `TouchControls` lays out the widgets inside the safe area, follows every finger separately, and shows only what does something
  at the moment. Placement is saved as a fraction of the screen, so it survives a change of phone. The joystick comes to a thumb that
  lands on its side of the screen; every other finger looks around.
- The four weapon buttons stand beside brake and gear and are there in the air while `TouchControls.Armed` is set, which `CombatDirector` does.
  Each shows how many are left, a ring that closes while more come back, and turns green when now is the moment (`ShowStock`). The cannon
  works while held (`CannonHeld`), missile and flares raise one command per press. The bomb goes when its button is let go (`BombHeld`, `BombSlide`),
  so there is time to aim and to change one's mind. A key and a button of the controller count in the same way.
- A finger's number is a name and not an amount. Unity counts from zero; browsers on the iPhone use huge and negative numbers. The core
  accepts any of them, and the preview (`web/fingers.js`) also translates them and lets go of fingers the browser forgot.
- `GyroSteering` works with the direction of gravity in screen axes. The neutral position is wherever the phone is held when
  steering starts.
- `ArcadePilot` is the pilot behind the arcade scheme. `ArcadeDemand` reads the joystick as "how tight" and "how fast up or down" and ignores the
  lesser direction unless it is meant. The pilot turns that into a rate of turn and a path angle, flies them with the same stick a
  player has, and requests the rest as `PathHelp`. The path angle is kept (`_steep`): the joystick moves it, and let go it stays, with a catch at level.
  On request (`ControlSettings.keepTurning`) the turn is kept in the same way. On the wheels it keeps the aircraft between the edges of the runway.
- **A dive that nobody pushes** ends at the last moment, also without the guard: `PathGuard.LastMoment` asks whether pulling out now would still do.
  For twelve seconds after that the guard also looks after the hills ahead, unless the player moves the nose. Whoever pushes on is only warned.
- `CruiseControl` gives the throttle its meaning in the arcade scheme: a speed, and says how hard the aircraft may change its own to get there. With the
  wheels up that is what the engine gives at this height, half as much again, less what the air and the climb take; `PathHelp` only pays for turns.
  Closed throttle or brake take the speed down to nothing. A damaged aircraft makes less speed with the same throttle, and slows down to it with the speed
  brakes shut, because nobody asked for them. It also looks after the speed on the way in to land and slows down before the wheels come out. With the wheels out, or with **Keep clear of the ground** switched on, `PathHelp` covers whatever the engine lacks.
- **The fall.** An aircraft that is too slow to be carried is left to its weight: `ArcadePilot.Falling` points the nose at the ground, the joystick
  only turns it about, and the brake holds it back a little. Fast enough and off the brake, it flies again and pulls out by itself. `WarningSystem`
  says so seconds before, and nothing else at that moment.
- `PathGuard` works while the aircraft lands by itself, and all the time if the player switches **Keep clear of the ground** on. It tells the pilot
  the lowest and the highest path angle that are safe now: from the ground ahead, the speed, and the load the
  aircraft can still pull, which is little with the gear down. On the way to the runway (`RunwayAhead.Clearance`) it asks for less height
  the nearer the runway is; beside it, a hill is still a hill.
- `LandingHelp` lines the aircraft up and leads it down the glide path while the player leaves the joystick alone. Before it offers that,
  it flies the turn onto the centreline in its head. The lesson says "it lands by itself" only while the offer stands, and a test holds
  it to that from random places.
- **On the wheels** the pedals set a sideways acceleration and not an angle (`FlightControlComputer.SidewaysOnWheels`), because the
  aircraft stands on a narrow gear and falls over when steered hard at speed. In Advanced they turn the nosewheel directly, so there it
  can happen.
- `ApproachPower` holds the approach speed in the other schemes while the gear is down. Touching the throttle cancels it. It is off in
  Advanced.
- Any scheme can be chosen in flight from the pause screen. Keyboard and controller work at any time without a setting.

## 9. Interface

- **Flight display and touch controls** are line drawings. `FlightDisplay` and `TouchControlsView` write lines, arcs and strokes of
  letters into a `VectorCanvas`; each front end uploads one buffer and draws it in one call. No textures, sharp at any size.
- **The flight display has two forms.** The easy one is the default: speed, height and direction in a row, in km/h and metres, and beyond that
  only what matters at the moment. The full one shows every instrument in knots and feet. `Figures` writes speeds and heights in the menus and
  on the cards in the same units as the display.
- **The map draws the real coast.** `MiniMap` asks the terrain how far the shore is (`CalderCoast.Shore`, much cheaper than a height) at places 500 m
  apart and cuts the land along the line where that is zero. Every place keeps its seat in a table while the map moves over it, so that a frame looks
  up one row of new places at most.
- **Nothing lies under a thumb.** `FreeSpace` knows what the buttons leave free on this screen, wherever the player moved them, and every reading and
  every mark asks it for a place.
- **Transparency** is a setting. Warnings, what the player holds and what should be pressed now stay solid.
- **Cockpit displays** use the same canvas on the surfaces of the model.
- **Menus** use UI Toolkit: one UXML document, one style sheet, one class (`GameMenus`) that shows the current screen of `GameFlow`.
- **The story** lies over the same picture: `PageView` arranges a page, `PortraitView` a face, `FilmPlayer` a film, `FlightWords` the radio and the questions in
  flight, `StoryBookPanel` the book. Whatever has to be read keeps clear of the notch; shades, colours and people reach the edge of the screen. Nothing on a
  page moves by itself but a mouth, an eye and a film.
- **Units are points**, about 1/163 inch on every iPhone, which keeps thumb targets the same physical size on all of them.
  Safe-area insets come from the system and reach controls, display and menus through one `ScreenLayout`.

## 10. Language

`Data/Text/texts.json` holds every word in English and Spanish, one line per text. The flight display, the lessons, the menus,
the permission text of iOS and the preview read the same table. The language follows the device or the player's choice and
can change at any time, also in flight. `LocalisationTests` fail when a translation, a placeholder or a letter of the
instrument typeface is missing. A third language is one more field in `TextEntry` and one more column in the file.

The story has its own files. There the Spanish line stands right below the English one, so that nobody can change one and forget the other; the reader does not
accept a line without its translation. Voices exist in both languages, and switching the language switches the voice at the next page.

## 11. Data, content and saves

| Kind | Format | Reason |
| --- | --- | --- |
| Flight model, rig, numbers of the fight, texts | JSON, read through a `TextAsset` | Tests, tools and preview read the same file without Unity |
| The story | Plain text with a language of its own | It is written and read like a screenplay, and a change can be seen line by line in the history |
| Aircraft, game content | `ScriptableObject` | References to meshes, textures, sounds, shaders; editable in the Inspector |
| Settings, pilot's record, campaign | JSON in the app's storage | Readable, tolerant of new and missing fields |

- **`AircraftDefinition`** joins flight model, rig, meshes and textures of one aircraft. **`GameContent`** lists every asset the game
  uses; the scene refers to it and to nothing else.
- **First-open set-up:** `ProjectSetup` creates these assets and the scene the first time the project is opened, because only the
  Editor can write them. Later runs fill only empty fields and never overwrite a choice made in the Inspector.
- **Import rules are code** (`ImportRules`), so a replaced texture or model gets the right settings by itself.
- **`ProjectChecks`** looks for empty fields, misplaced models, broken shaders and wrong settings. The iPhone build refuses to start
  while it reports anything.
- **Saves:** `SaveStore` writes the new version next to the old one, flushes it to storage, then swaps them and keeps the old one as
  a backup. A checksum detects damage. If the file and its backup are both unreadable the player is told, and the game
  starts with fresh settings.

- **The campaign** is saved as the name of the scene, the facts, and what they were at the beginning of every chapter, so that each of them can be played again
  from there. Facts are only kept from the last scene on: whoever closes the game in the middle of a flight begins that flight again, undecided. Endings that
  have been seen stay, whatever is played again.

Nothing requires a connection. The game opens none, and Unity's own statistics are switched off.

## 12. Devices, speed and heat

1. **Starting point.** `DeviceTiers` picks a quality level and frame rate from the model name of the phone. The table is in the
   [design document](GAME_DESIGN_DOCUMENT.md#13-devices). Unknown newer phones get the highest level.
2. **While flying.** `QualityGovernor` averages frame times over 0.6 seconds. When they are too long it lowers the resolution
   first, then moves to the next lower quality level, up to three. It raises them again carefully and remembers what failed.
3. **Heat.** At the system's thermal state "serious" the resolution is limited to 80% per axis, at "critical" to its minimum.
4. **Battery.** Menus run at 30 fps. Low Power Mode selects 30 fps unless the player chose a rate. The screen stays awake only in flight.

**Rules for code that runs every frame:** no memory allocation in simulation, controls, display or effects; background threads
for ground and trees; meshes and buffers are reused; large uploads are spread over frames.

**Counted per frame** at High, with the real renderer and content (see the report for how): 150 to 200 draw calls and 380,000 to
580,000 triangles. At Low, 70 and 200,000. In frames that refresh the wide shadow map, 15 to 47 more draw calls. That was before the fight,
which adds up to 16 draw calls and 18,000 triangles to each view, the picture and the mirror image. **Calculated
memory** for textures on the phone: about 87 MB, and 55 MB more for the twenty-nine sheets of faces, which are all loaded at the start. Loading only those of the
next scene is the first thing to do if memory gets short. Voices and films are read from storage while they play. Speed on a phone has not been measured.

## 13. How the planned modules connect

Today `FlightSession` holds exactly one simulated aircraft; the enemy fighters are part of the fight. The first task of milestone 2 is to split it: a
`Theatre` that owns all aircraft, weapons and the clock, and the session as the view of one pilot on it. The parts below attach to the `Theatre`.

| Module | Data | Input | Output | Tested by |
| --- | --- | --- | --- | --- |
| **Pilots** (squadron, and named opponents of the campaign) | Skill, habits, personality per pilot | What sensors and eyes report, orders | `PilotInput`, the same structure a player produces | Tournaments between pilots, headless |
| **Combat** (against targets and waves of fighters: done, see section 4) | `weapons.json` | Buttons, places | Events, hits by component | Battles without a flight around them, and flights with simulated fingers |
| **Damage** (airframe: done, see section 4) | Component list per aircraft | Hits, overstress, fire | Changes to aerodynamics, engine, controls | Landing with each failure possible |
| **Missions**, **Narrative**, **Campaign** (done for the story, see section 4) | `Data/Story` | Decisions, what happens in a flight | Pages, goals, radio, facts such as `respect.sokolov` | A walk with random answers that has to see every line, and a synthetic pilot that flies every flight |
| **Career** | Ranks, prices, awards | Logbook, results | Unlocks, supply points | Simulated careers |
| **Theatre state** | Regions, forces | Operations, time | Patrols, traffic, prices | Thirty unattended days |

Rules they will follow: AI pilots get no powers a player does not have; data classes are plain C# inside `ScriptableObject`s, so
they can also be loaded from JSON in headless tests. What the open world has to know about the story it asks the facts of the campaign, by name.

## 14. Tests and tools

| What | Command | Needs |
| --- | --- | --- |
| 1,530 tests of everything below the Unity layer | `dotnet test -c Release tools/dotnet/Tests` | .NET 10 SDK |
| The same tests, plus 6 that need the Editor | Window > General > Test Runner > EditMode | Unity |
| Flight test cards: performance of an aircraft as numbers | `dotnet run -c Release --project tools/dotnet/FlightTest` | .NET 10 SDK |
| Project checks | Black Horizon > Check Project | Unity |
| Browser preview | `python3 preview/build.py` | See `preview/README.md` |
| Voices of the story | `python3 tools/audio/voices.py speak` and `pack` | See the head of the file |
| Faces, films and map of the story | `tools/art/story/portraits.py`, `films.py`, `tools/art/story_map.py` | See `tools/art/README.md` |
| The preview played with touches on three sizes of phone | `node preview/check.js` | Playwright with its Chromium |

The headless tests fly the aircraft from take-off to landing through simulated fingers and tilt in all four schemes, let careless thumbs
loose on the arcade one, hold its landing help to its promises, brake until the aircraft falls and catch it again, fly into every kind of thing
that can be hit, bring aircraft home without a wing tip or a tailplane, look for burnt skin where something hit, let go of the joystick at every
angle and look whether the aircraft stays there, damage every zone and hold against it, hit every kind of target with every weapon, push the mark of
a bomb onto targets and against the fence and change their mind, dodge what comes back and take what they do not dodge, let fighters and
four kinds of player meet in 480 whole fights, look for words, marks and messages under every button of six screens, compare the flight
model with a published check case, verify that the model's wheels, control surfaces and displays agree with the simulation, and interrupt a
save half-way. They read the whole screenplay in both languages, walk through it from the first page to all four endings, carry out every order of every flight,
fly each of the twenty-one from its first line to its last, and look whether every line has its voice, every speaker a face and every scene its film.

## 15. Decisions

| Decision | Alternative | Why |
| --- | --- | --- |
| Own rigid body | Unity physics (PhysX) | Double precision, fixed 240 Hz, deterministic, testable without Unity |
| Tables from wind tunnel data | Lift and drag formulas | Stall, adverse yaw and control weakness come for free and feel coherent |
| Arcade handling as an extra push on the flight path | A second, simpler flight model; or tuning the real one until it turns quickly | One aircraft for both. The simulation schemes keep the published data, and switching in flight has no seam |
| In the arcade scheme only turns are free: speed comes from the engine | A throttle that keeps its speed whatever happens; or real drag in turns as well | The first took the engine and the brake out of the game. The second makes quick turns, which are the fun of it, a punishment |
| The joystick is the only thing that steers in the arcade scheme | Pointing at the picture | Tried and taken out: players look for a joystick, and the picture is then free for looking around |
| Ground as a function | Height map tiles | No storage, no seams, physics and picture always agree. Regions with hand-made shapes will combine both |
| Own frame inside URP | Standard URP path with post-processing | One light model for everything, fewer passes, shared with the preview |
| A fight of circles, clocks and chances | Simulated shells and missiles that steer | Easy to play and to tune, the same at every frame rate, and nothing can miss at high speed by accident. What flies only has to look right |
| Enemy fighters are actors with a mood, a goal and limits | The player's flight model with an autopilot | They stay where the fight is fun, cannot lose control, cost next to nothing and are tuned with a few numbers. Wingmen, whom one watches from close by, will fly the real model |
| A bomb is aimed by pushing its mark over the ground | Flying over the target at the right moment | The moment is hard to hit on a phone, and one looks at the mark instead of the target. A short tap still does it the old way |
| Damage is painted by the shader and computed from the books of the airframe | Textures of a damaged aircraft; an effect for every kind of hit | It is where the hit was, for weapons and mountains alike, on any model, and a repair needs no work |
| An easy flight display, the full one as a choice | One display for everybody | A pilot's display takes practice. Speed, height, direction and one word at the right time do not |
| Vector display | Textures and UI images | Sharp on every screen, one draw call, same code in both front ends |
| A part is hidden by shrinking its bones | Separate models of broken aircraft | Every combination of missing parts works, pieces fit where they broke, and nothing more has to be drawn by an artist |
| The story as text in a small language of its own | Assets of an editor for dialogues; a general script language | It reads like what it is, both languages stand together, mistakes are found by a test with file and line, and it runs in Unity, in the preview and headless alike. A script language would allow more, and nobody could prove that every branch ends |
| People beside the player are actors | The player's flight model with an autopilot | The same reasons as for the enemy fighters: they have to be where the scene needs them, every time |
| Films that are drawn beforehand | Scenes played by the engine with animated bodies | Close views of faces, hands and small things in one drawn style, without a pass for characters and their animations. The price is storage, and a helmet in them does not know which colour the player chose |
| Synthetic voices | Only text; or actors from the start | Everything can be heard now and changed until the last day. They are found by person and line, so actors can take over one by one |
| JSON for flight data | Only `ScriptableObject`s | Can be tested and generated without the Editor |
| Set-up by code on first open | Scene and assets committed from the start | The first milestone was written without an Editor. From then on the generated files are normal, committed assets |
| 40 bones, two per vertex | Unity's skinning | Rigid parts need no more, and one draw call covers the whole aircraft |

## 16. Known limits

- One region and one aircraft to fly. Outside the story nobody is in the air besides the enemy fighters.
- The people of the story keep clear of the ground and go where they are sent, but they do not fly the player's flight model and do not notice each other.
- The story is told in the region that exists: there is no city, no carrier and no interior to walk through. Rooms are seen in films and pictures.
- Fighters keep clear of the ground, of each other and of the player, but not of masts and buildings. One that was shot down is gone where it hits the
  ground and leaves only smoke.
- Broken pieces do not touch each other or anything but ground and sea.
- Eight burnt spots at most. A ninth takes the place of the smallest one.
- Standard URP materials are not drawn until the pass described in section 7 exists.
- Requires reversed depth and structured buffers in vertex shaders: Metal, Direct3D 11/12 or Vulkan. OpenGL is not supported.
- The picture of the Scene view in the Editor is empty; the game is visible in the Game view while playing.
- The first use of a shader may cause a short pause on a phone. Recording which ones a flight needs, on a device, and preparing
  them while loading is one of the next tasks.
