# Development roadmap

Six milestones. Each one ends with something that can be installed, played and tested by itself, and nothing that worked
before may stop working. A milestone is finished when every exit criterion is met on a real iPhone, not when its code is
written.

Current position: **Milestone 1.** Its code and content are written and tested as far as that is possible without the Unity Editor
and without a phone. It is finished once the criteria that need both are met. The state of each one is in
[MILESTONE_1_REPORT.md](MILESTONE_1_REPORT.md).

Done next to it: the three steps of the third report from the log, which are accidents (step 1), weapons and targets on the ground (step 2)
and enemy fighters (step 3), the [five wishes of 30 December](#the-five-wishes-of-30-december), which are a brake and an engine that count, wiser
fighters, damage one sees, a view for the bomb, and sound from a phone on silent, and the [three wishes of 31 December](#the-three-wishes-of-31-december):
an aircraft that flies on the way it was pointed, damage one feels, and a fence for the bomb. What was built and what is still open stands under
[Milestone 2](#steps-2-and-3-of-the-third-report-weapons-and-opponents).

Done ahead of its turn, because the player asked for it: **the story**, from its first page to its four endings, told with faces, films and music. What it has and
what it does not have yet stands under [Milestone 4](#the-story).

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

First task: split `FlightSession` into a `Theatre` that owns all aircraft and a session that is one pilot's view of it. Wingmen need it. The
enemy fighters do without: they belong to the arcade fight and follow simple rules of their own.

| Part | Exit criterion |
| --- | --- |
| Aircraft systems | Component damage changes handling (airframe: done); five emergencies can be flown to a landing |
| Second and third aircraft | Levanter and Korshun pass their own test cards and feel different in a blind test. The Korshun exists as an opponent, not yet as an aircraft to fly |
| Cockpit | Gear, lights, autopilot, radio and display pages work by touching them |
| Combat | Cannon, missile, bomb and flares with the simple rules of an arcade game, against targets on the ground and fighters in the air: done |
| Opponents | Waves of fighters on three levels, Easy, Normal and Hard: done. Whoever dodges well survives on Easy: done |
| Wingman | Formation, four orders, survives without help |
| Interface | Combat display, damage display and a small map in the corner: done. Hangar with loadout |
| Training | Four lessons with grading |

**Main risk:** opponents that cheat or look foolish. Mitigation: they keep to limits of speed, turn and climb that the player's aircraft beats,
they show what they are about to do and what helps against it, and hundreds of whole fights run as a test before anyone sees them.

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
| **Bomb:** a mark on the ground shows where it will land. Close to a target the mark jumps onto it and the button turns green. Since 30 December it can also be [aimed by hand](#the-five-wishes-of-30-december) | `Combat/Battle.cs`, `Combat/BombMark.cs` |
| **Flares:** three times out of four a missile goes for them instead | `Combat/Battle.cs` |
| Everything comes back by itself in flight, and at once when the aircraft stands at the base | `Combat/WeaponStock.cs`, `FlightSession` |
| **Thirteen targets** on the two islands without a village and at sea: two radars, two launchers, three gun turrets, three depots and three boats that drive in circles. They have health, burn when they are destroyed and leave wrecks. One can fly into them | `Combat/Targets.cs`, `Combat/TargetSet.cs`, `Gameplay/FlightObstacles.cs`, `tools/art/combat_kit.py` |
| **They answer.** A launcher aims for three seconds, twice as long once the radar of its island is gone. Then one missile comes, never two at a time. A turn of 30 degrees within its last three seconds dodges it, 18 on Easy and 45 on Hard. Turrets fire in bursts and hit someone who turns five times less often. Nobody shoots during the guided flight | `Combat/Battle.cs` |
| Warnings of one or two words, an arrow towards what comes, beeps that get faster | `Hud/CombatDisplay.cs`, `Gameplay/CombatDirector.cs` |
| Points in flight; targets destroyed and missiles dodged in the record; a loss card that says what brought the aircraft down | `PilotLog`, `LossReport` |
| An easy flight display as the default: speed, height and direction in a row, in km/h and metres, then only what matters at the moment, and nothing under a thumb. The transparency can be set. The display of before is called "Full" in the settings | `Hud/EasyReadouts.cs`, `Hud/FreeSpace.cs`, `Hud/DisplaySettings.cs` |

All numbers are in `Data/Combat/weapons.json`; `WeaponsConfig.cs` says what each one means. The first plan had missiles that steer at a limited
rate and shells with a path of their own. What was built is simpler: circles, clocks and chances decide, and whatever flies is a picture on
a drawn curve. It is easier to play, easier to tune and the same at every frame rate.

Still open: nobody has played it on a phone, so every number is a first guess. The sounds are placeholders that were measured and never heard.

**Step 3: enemy fighters. Done.**

| What the player gets | Where it is |
| --- | --- |
| **The VK-27 Korshun:** two engines far apart, two tall square fins, dark blue-grey with orange marks, and a band of smoke that gives it away. Shot down, it loses a wing, burns, tumbles and hits the ground | `tools/art/korshun.py`, `Gameplay/CombatModels.cs`, `Gameplay/CombatLights.cs`, `Effects/CombatEffects.cs` |
| **Waves in every flight.** The first fighter comes alone, twelve seconds after the wheels are up. Then they come in pairs, on Hard also in threes, with a pause after each wave. None comes during take-off and landing or behind the menus | `Combat/WaveClock.cs`, `Combat/BattleFoes.cs` |
| **They are easy to find.** They overtake the player and then stay ahead, fast when they are behind and slow when they are in front. They lean into their turns, turn away when they have been in the circle for too long, fly over every hill, and go home after 100 seconds. Far away they are drawn up to 2.6 times as big as they are, because on a phone they would be dots | `Combat/FighterSet.cs`, `Combat/Fighter.cs`, `Gameplay/CombatModels.cs` |
| **Nothing new to learn.** Circle, ring, cannon and missile work as they do against targets on the ground. While fighters are about, the arrow shows the way to the nearest of them, and targets on the ground count only inside the circle | `Combat/AimCircle.cs`, `Combat/FoeList.cs` |
| **They take turns with the player**, since 30 December only on Easy, see [below](#the-five-wishes-of-30-december). Before each attack a fighter has been ahead for some seconds, where one can aim at it; only somebody who always turns away from them is attacked without that. One of them attacks at a time, with a burst from close by, or with a missile after a warning of 2.5 seconds. A turn dodges it and flares catch it, as with the missiles of the launchers. A fighter turns away from the player's missile, and sometimes its own flares catch it. One can fly into them | `Combat/BattleFoes.cs` |
| **Three levels** in the settings: Easy at the start, Normal, Hard. They change what a hit costs, how often a burst hits, how tough the fighters are, how tightly they turn, how often their flares help, how long they rest, how many come, and how far one has to turn to dodge a missile. The warnings are the same on all three | `Data/Combat/weapons.json`, `Gameplay/GameSettings.cs` |
| **The guided flight teaches every weapon** after the lighthouse. A fighter that does no harm leads towards a depot, for cannon and missile. Then comes a missile that never hits, for the flares, and the depot, for the bomb. The button of the lesson lights up, the message stands between the thumbs, and a step that nobody does ends by itself | `Gameplay/FlightGuide.cs`, `Hud/FreeSpace.cs` |
| Fighters shot down in the record and on the card of the loss | `PilotLog`, `LossReport` |
| Three sounds: fighters are coming, one flies past, the sky is clear again | `tools/audio/build_sounds.py` |

This is simpler than first planned, like step 2. The plan had opponents that fly the player's flight model with an autopilot, with a data file for the
aircraft and a `Theatre` above it all. What was built are actors: each has a mood, flies to a goal that fits it, and keeps to limits of speed, turn and
climb. They cannot lose control, and a few numbers tune them. With three of them the rules of the whole game take about a tenth of a millisecond per
picture in the preview, no more than without.

What was checked at the end of step 3:

| Check | Result |
| --- | --- |
| 360 simulated fights of two minutes with a player who flies straight on, one who flies wildly and one who fights: 270 over the islands on all three levels, 90 between the mountains on Normal | No fighter flew into the ground, and two of them were never closer to each other than 57 m |
| The player who fights | Shoots down 146 of 150 fighters on Easy, 150 of 166 on Normal, 170 of 219 on Hard. The first one of a wave falls after 9 to 11 seconds |
| A player who flies straight on and does nothing about full waves | Is attacked 4 times in 100 seconds on Easy, 5 times on Normal, 6 times on Hard, and the hits cost 0.5, 1.2 and 2.3 times the strength of a part. Nobody attacks before it has been ahead, in the picture |
| A player on Easy who only dodges | Is not hit once in three flights of four minutes |
| Letting go for a landing with the ground guard off: 1,500 approaches after random manoeuvres, half of them with fighters about | In 736 the game said that it would land by itself, and it landed in 735. In the last one a wing was about to touch a hill already |
| The whole guided flight from the menu to the card of the landing, a missile against a fighter of a wave, the place of every message in both languages, the choice of the level, all with real touches on the buttons and on three sizes of phone | `preview/check.js`, 33 checks |
| Garbage in flight | None |

Still open: the same as for step 2. Nobody has played against them on a phone or heard them, so the levels are a first guess.

### The five wishes of 30 December

The player asked for them in one message after step 3. All five are done, in Unity and in the preview.

| Wish | What the player gets | Where it is |
| --- | --- | --- |
| A brake that slows down much more. Without power, or with a lot of brake, the speed goes down to nothing and the aircraft falls. Realistic for the power of the engine | **Speed comes from the engine.** A steep climb costs speed unless the afterburner pays for it, and a dive gives some. A turn still costs nothing. **The brake stops the aircraft in the air**, and a closed throttle does the same in its own time. Then it falls nose first. Whoever lets go of the brake and gives it power pulls out by itself, some 400 metres lower; whoever goes on braking goes on falling. A word says what to do, and the card after a crash says what it was. With the wheels out everything is as gentle as before. With **Keep clear of the ground** switched on the aircraft never falls. The three other schemes keep their real physics, with a brake twice as strong | `Controls/CruiseControl.cs`, `Controls/ArcadePilot.cs`, `AircraftSystems/WarningSystem.cs` |
| On Normal and Hard, fighters that are smarter and attack | **They get behind the player** and stay there, burst after burst, and with a missile in the end. The display says so and what helps, "turn hard or brake", and a bar shows how much of it is done. Then the fighter shoots past and is right ahead for five seconds. One that is chased swings back and comes from behind. Two of a wave come from two sides, and while the player is busy with one, the other is quicker. On Hard two attack at a time, but never two from behind and never two missiles. They hold their fire while the player falls. Easy stays as it was | `Combat/FighterSet.cs`, `Combat/BattleFoes.cs`, `Data/Combat/weapons.json` |
| A wing or any other part that is hit smokes, burns when it is badly damaged, and loses a piece. One notices the damage | **Every blow leaves its mark:** burnt skin with holes, scraps that fly off, and smoke that gets thicker and darker with the next one. A part that has lost some 40% of its strength burns. Flaps, slats, the rudder and the petals of the brake fall off before the part they hang on gives up, and the aircraft flies on without them. Where a part was torn off, it burns for a while. The small picture of the aircraft in the display shows the part in amber and then in red. A repair wipes it all away | `Effects/AirframeWounds.cs`, `FlightPhysics/Structure/AirframeDamage.cs`, `Shaders/Library/Surface.hlsl` |
| For the bombs, a camera that looks at the ground while the button is held and lets one choose where the bomb falls. Sliding the finger aside cancels | **Hold the button and look down.** The joystick pushes the mark over the ground, the aircraft flies on by itself and turns towards it, and next to a target the mark sticks to it. Let go, and the bomb falls there. Slide the finger over the ring around the button, and there is no bomb. A short tap still drops at once. Turrets hit no better meanwhile, because whoever aims cannot swerve | `Combat/BombMark.cs`, `Gameplay/BombAim.cs`, `Cameras/CameraRigs.cs` |
| The preview is silent on the phone without headphones | **An iPhone that is switched to silent mutes the sound of a web page**, but not in headphones. The page now counts as music, which is never muted | `preview/web/sound.js` |

What was checked:

| Check | Result |
| --- | --- |
| Brake held at 400 knots | 24 km/h after 7.3 seconds. Level again 8.3 seconds after letting go, 418 m lower |
| Throttle closed at 300 knots | A warning after 9 seconds, a fall after 16 |
| Throttle at the gate, then with the afterburner | In level flight it gains 6.3 and 13.3 m/s², in a steep climb it loses 1.4 and gains 5.0 |
| 480 simulated fights of two minutes with four kinds of player, who fly straight on, fly wildly, are still learning or fight well: 360 over the islands on all three levels, 120 between the mountains on Normal | No fighter flew into the ground, and two of them were never closer to each other than 67 m |
| The player who fights well, in 30 of them on each level | Shoots down 143 of 150 on Easy, 133 of 160 on Normal, 150 of 178 on Hard, and is hit 0, 19 and 82 times. Before, 2 times on Hard |
| The one who is still learning | Shoots down 110 of 148, 142 of 152 and 133 of 177, and is hit 0, 35 and 194 times |
| The view of the bomb: opened, pushed onto targets, dropped, cancelled, with every scheme, with keys, with a finger that the system takes away, over hills, at 400 random places | The bomb falls on the mark. Meanwhile the aircraft flies on level and keeps at least 60 m above the hills. In one place of 400 a hill hid the mark |
| Letting go for a landing with the ground guard off, the same 1,500 approaches as before | In 737 the game said that it would land by itself, and it landed in 736. The last one was let go in a steep dive, 41 m above a hill |
| Real touches in a browser on three sizes of phone | `preview/check.js`, 42 checks. New among them: the bomb held, pushed, cancelled and dropped, and the sound on something that calls itself an iPhone |
| Garbage in flight | None |

Still open: nobody has played any of it on a phone. Whether the brake is strong enough, whether the levels are fun, whether the view of the bomb is quick
to understand, and whether the speaker of a real iPhone now plays, only the player can say.

### The three wishes of 31 December

Asked for in one message after playing with the last five. All three are done, in Unity and in the preview.

| Wish | What the player gets | Where it is |
| --- | --- | --- |
| The aircraft should not go back to the middle when the joystick is let go. Pointed up to the right, it goes on up to the right | **The joystick moves where the aircraft points, and there it stays.** Up and down used to be an angle, with level flight in the middle. Now the joystick raises and lowers the nose, as it turns it sideways, and let go the aircraft flies on that way. Only the wings come level. Whoever wants the turn itself to go on, too, switches on **Keep turning when the joystick is let go**. Nearly level counts as level, and a careless turn does not move the nose. Nobody has to watch it: a climb that is left alone gets shallower before the speed is gone, and a dive that nobody pushes ends just above the ground. After that the aircraft keeps clear of the next hills for twelve seconds by itself, so that there is time to take over | `Controls/ArcadePilot.cs`, `Controls/PathGuard.cs` |
| Damage should change how the aircraft flies, depending on the part. A damaged wing costs power and pulls to its side. Not after a single shot, but from moderate damage on | **Six zones, and each feels different.** A wing makes the aircraft lean and turn to its side and costs power, the engine costs much more of it, the tail lets the nose sink, the rudder makes it sway, and with a damaged nose the ring of the missile takes longer. One burst is never felt. The joystick is always stronger, and the landing help still brings the aircraft home. A hit finds the side it comes from, and what has been hit is likely to be hit again. The display says once per zone what is damaged and what that does. The same in all four schemes | `FlightPhysics/Structure/AirframeDamage.cs`, `Combat/BattleFoes.cs`, `Controls/PilotControls.cs`, `Hud/DamagePicture.cs` |
| No more bombs that fall as far away as one likes. They fall inside a fenced zone where the aircraft is, and it moves along with the aircraft | **A fence goes along with the aircraft:** a circle of 350 metres around a place 250 metres ahead of it. The mark cannot leave it, so the player flies to the target. The view shows the whole fence from above, with posts, a rail and a little aircraft. With a target inside and the mark on it, all of it turns green: let go. A tap drops at once on the target inside that is nearest to the middle. After letting go the view comes down with the bomb, which draws a white line, shows the hit and goes back by itself, at once when the player steers or is attacked. The guided flight teaches it in three steps: fly there, hold, aim | `Combat/BombMark.cs`, `Gameplay/BombAim.cs`, `Cameras/CameraRigs.cs`, `Gameplay/FlightGuide.cs` |

Found on the way and corrected: a damaged aircraft opened its speed brakes by itself, because it was faster than it now should be. They stay shut until
the player brakes. And a dive that the game had ended just above the ground often led into the next slope, because nobody was at the joystick: 122 times in
1,021 dives over the islands. With the twelve seconds of care it was once.

What was checked:

| Check | Result |
| --- | --- |
| The joystick let go in climbs, dives and level flight, with and without a turn | The aircraft keeps the angle and the direction it had, ten seconds later as well. The wings are level in less than a second |
| Damage in steps, at 350 knots and with nobody at the joystick | Below 16% lost: nothing. One wing with 30, 45 and 60% lost: it leans 7°, 20° and 30° and makes 94, 81 and 68% of the speed. The engine: 93, 78 and 63%. The joystick beats all of it |
| 944 flights with a careless thumb and the ground guard on, with 2,723 bombs, 1,844 views of the bomb and 483 waves of fighters | No aircraft lost |
| The ground guard off, nobody at the joystick: 1,021 dives of 4° to 45° at 230 to 650 knots over the islands and mountains, and ten seconds beyond | 1,017 flew on. Four hit a mountain: they began at 36° or steeper and at 530 knots or more, one to two and a half seconds away from it |
| Letting go for a landing with the ground guard off: the same 1,500 approaches as before, half of them with fighters about | In 728 the game said that it would land by itself, and it landed in 726, at most at 181 ft/min. The other two were let go in a dive, a second or less away from a hill. Of the 705 that were promised nothing, none was lost in the 15 seconds after that. With the guard on, 530 more: 359 promised, 359 landed |
| 480 simulated fights with four kinds of player on all three levels | As before: the levels did not have to be changed |
| The bomb in the picture after letting go | All of the 1.2 seconds that it falls from 150 m, the last 0.6 of 3 seconds from 900 m. The view is back 0.7 seconds after the hit |
| Real touches in a browser on three sizes of phone | `preview/check.js`, 51 checks. New among them: pointed up to the right and let go, the mark against the fence, the switch for the turn |

Still open: nobody has played it on a phone. Whether the aircraft now goes where the thumb wants it, whether damage is strong enough or too strong, and
whether the fence is wide enough, only the player can say. Each of them is one number in a file.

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
  with opponents. `preview/check.js` presses every new button on three sizes of phone.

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
| Mission tools | A designer can build a mission without writing code: done, as a [screenplay in plain text](STORY_LANGUAGE.md) |
| Act I | Three missions complete with everything that is said, branches and debriefings: done |
| Story state | Every branch of every shipped mission reachable in an automated run: done |
| Squadron | Relationships, memory and loss: done in the story. Injuries that last, and wingmen who fly the real model: open |
| Acts II to V | Each act is playable before the next begins: done |
| Cinematics | Nine sequences: done differently, as eighty short films |
| On a phone | Somebody has played it from the first page to the last: open |

**Main risk:** scope. Fifteen missions with branches are the largest part of the game. Mitigation: everything is written in one small language that tests
can read, walk through and fly, and the films come out of scripts. A changed line costs nothing, a changed film up to half an hour of a computer's time.

### The story

Asked for on 31 December in two messages: a story that goes deep and is still easy to follow, with dialogue in the manner of Tarantino and people who have depth; and
then, that it is narrated, with faces, characters, animations and films. On 1 January the player had read it: too tangled, and a good script should have a hook, be clear but
funny, with suspense and feeling. So it was written anew, after an example that the player had seen first. Wishes along the way: no voices, a picture of the radar
whenever somebody tells of the radar recording, and a small map in flight. All of it is done, in Unity and in the preview.

| What the player gets | Where it is |
| --- | --- |
| **A whole story in five acts:** a prologue, sixteen chapters, an epilogue and three flights in between that can be refused. On your first day a relief aircraft disappears with fourteen people, and a radar recording says that you shot it down. You have thirty-seven days to find them, or there is war. Each act asks one question and answers it. People talk about soup, a fish and a washing machine, and mean something else. It is easy to follow: one mystery at a time, one name for each person, a picture of whatever is talked about; every chapter begins with what has happened so far and ends with what came of it, and the book remembers all of it | `Data/Story`, [NARRATIVE_BIBLE.md](NARRATIVE_BIBLE.md) |
| **Decisions that come back.** Thirty-eight of them, fourteen against the clock, some in the middle of a flight. People remember them, trust or respect the player more or less, and only say some things to somebody they trust. Who is alive, who helps and which of the four endings comes depends on them, and on how one flew. An answer that is not open says why | `Scripts/Story`, `Gameplay/Campaign.cs` |
| **Twenty-one flights, no two alike:** count four lighthouses, find somebody by the beeping of a radio, keep your hands still at a border, escort ninety people and two goats, glide home without an engine, hide in a fjord, take pictures, race for a friend, look whether an aircraft is painted or real, say how high somebody is who cannot see it, bring everybody home from lighthouse to lighthouse. One goal at a time in plain words, a hint, an arrow and a bar. Whoever loses begins again at the last safe place, and after the second time may go on without that flight | `Data/Story`, `Gameplay/Mission.cs`, `MissionOrders.cs`, `MissionWatch.cs` |
| **Somebody beside you.** Mercer, Voss, Sokolov and the others fly in formation, lead the way, are chased and hit, take off and land. Ferries, rafts, drones, a platform and an airfield that is on no map are there as well, and nobody flies through what stands or swims there. In the air their names stand beside them, and the radio says who speaks | `Gameplay/MissionCast.cs`, `tools/art/story_kit.py` |
| **It is read at one's own pace.** About 1,140 lines in each language, two fifths fewer than in the first script. The words are written while the lips of whoever speaks follow them, and a page waits for a tap. **Auto** lets the pages turn by themselves. On the radio a line stays as long as it takes to read | `Gameplay/Narration.cs` |
| **Twenty people with a face,** drawn for this game in the manner of a graphic novel. They talk, blink, look at each other and change between five moods. The player chooses where they come from, a helmet and a callsign | `tools/art/story`, `Game/Telling/PortraitView.cs`, `preview/web/portrait.js` |
| **Eighty short films** in the same hand: the radar screen with a pencil ring round what matters, a thumb over a button, a plate drawn in the dust of a window, one last match. Some are places in which people talk, others tell something themselves. Between them one sees the real landscape of the game at that hour and in that weather | `tools/art/story`, `Game/Telling/FilmPlayer.cs`, `preview/web/films.js` |
| **Four pieces of music, sixteen places that sound like themselves,** and the small sounds: a match, a stamp, a spoon | `tools/audio/build_songs.py`, `build_scenes.py` |
| **A book** in the main menu: the story so far, who is who and what they think of you, what has been proved, the endings one has seen, and every chapter to be played again from its beginning | `Game/Telling/StoryBookPanel.cs`, `preview/web/story.js` |
| It is saved at every scene and after every flight, apart from the pilot's record | `Scripts/Story/CampaignSave.cs` |

What was checked:

| Check | Result |
| --- | --- |
| Sixty walks through the whole story with answers thrown by dice | All came to an end, all four endings were among them, and together they saw every line that is written for a page |
| Every order of every flight carried out, and each flight flown from its first line to its last by a simulated player | 21 of 21 |
| Every text in both languages | Fits into its place. Every chapter was read in Spanish from its first line to its last after it was written, and sentences that needed something nobody had told were changed |
| Faces | Whoever speaks or is introduced has one. All sheets were looked at in large, for seams around mouths and eyes as well |
| Films | Every scene was looked at in several moments before it was recorded, and the recordings were looked at afterwards |
| Real touches in a browser on three sizes of phone | `preview/check.js`, 78 checks. New among them: a scene with its people and their words, a menu in the middle of a word, room for every answer, nothing over a button in any of the twenty-one flights, a lost flight, going on another day |
| Unity | The code compiles for the Editor, Mac and iPhone, and the shaders for Metal. The pages were drawn outside of Unity by a small imitation of its interface, to see whether anything runs over an edge |

Different from the first plan: the story was to come act by act after wingmen, other aircraft and an airbase one can walk around. It does without them. It takes place in the one
region that exists, so there is no carrier and no city; rooms are seen in films. The people in the air are actors like the enemy fighters. The first plan had nine large
sequences played by the engine, and instead there are many small ones, drawn beforehand.

Still open:

- Nobody has played it on a phone, and nobody has heard the music and the sounds by ear. Whether it is moving, funny and easy to follow, only a player can say.
- It has not been opened in the Unity Editor, like everything else.
- The open world does not know about the story yet, nor the story about the open world (milestone 5).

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
| M4 | 8 | Writing, missions, characters, cinematics |
| M5 | 5 | Simulation, more art, more aircraft |
| M6 | 3 | Testing, audio, release |

The code can be built steadily by a very small team. The art and mission content at the quality described in the
design document cannot: that work is comparable to a commercial production and needs artists, writers and a
composer, or bought assets with suitable licences. Milestones 1 and 2 are designed to be worth showing without them. The story of milestone 4 can now be
played without them as well, with scenes drawn by scripts; the size above is that of the quality in the design document.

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
| 2026-12-29 | **Step 3 is done:** enemy fighters in waves, on three levels, in Unity and in the preview, and a guided flight that teaches the weapons. Simpler than first planned: the fighters are actors with moods and do not fly the player's flight model. Pictures of it showed two faults, both corrected: the first fighter attacked from behind before one had ever seen it, and at 500 metres it was a dot |
| 2026-12-30 | Report with five wishes, all done: a brake that stops the aircraft in the air, an engine that decides how fast, and a fall without speed; fighters that get behind the player on Normal and Hard; damage one sees, with smoke, fire and pieces that fall off; a view of the ground while the button of the bomb is held; sound from an iPhone that is switched to silent. In detail under [Milestone 2](#the-five-wishes-of-30-december) |
| 2026-12-31 | Report with three wishes, all done: the aircraft flies on the way it was pointed when the joystick is let go; damage changes how it flies, depending on the zone and from moderate damage on; bombs fall only inside a fence that goes along with the aircraft, and the view comes down with the bomb. In detail under [Milestone 2](#the-three-wishes-of-31-december) |
| 2026-12-31 | Wish: the story, deep, easy to follow, with good people in it. A small language for screenplays, a campaign that follows it, a director for its flights, and the whole story written in it in both languages: prologue, sixteen chapters, epilogue, three flights in between, four endings. In detail under [Milestone 4](#the-story) |
| 2026-12-31 | Wish: it should be narrated, with faces, people, animations and films. Every line is spoken in both languages with lips that move, twenty-one people have faces, and sixty-eight scenes became films. Before recording, the player asked to look whether all scenes are well made. That found a lot: people who stood in the furniture, straps that sank into the cloth, hard edges on necks and jackets, a letter signed upside down, pictures that showed something before it was told. All of it was corrected first |
| 2027-01-01 | The same look at the flights showed that much of what the radio says could not be seen from the cockpit. So the camera now leaves it for a few seconds where something else matters, and the hidden airfield at the end of the fjord stands there as buildings, with lamps and ground that one cannot fly through. Of what the narrator tells, thirteen moments had no picture of their own yet: the watch that stands at 6:19 and runs again, ninety people and two goats, the swept stand seven, the lights that come back. They have one now. Then every film was put beside the hour and the words of its scenes: five had the wrong sky or a wrong clock, Cross had no grey coat to leave behind, and Mercer came back after three days without a beard. All of it is corrected, and with the match in the hand of a bearded man there are eighty-seven films |
| 2027-01-01 | Report: the story is too tangled. It should be clearer, without repeating itself, with a hook, funny, tense and moving, and an example should come first. The player agreed to the example, so the whole script was written anew in both languages: one question for each act, one mystery at a time, one name for each person, a hook at the end of every chapter, jokes only once one knows what is going on, and two fifths fewer lines. A campaign begun with the old script starts anew |
| 2027-01-01 | Three wishes with it, all done. The voices are gone: a page waits for a tap, and *Auto* turns the pages for whoever wants it. A small map stands in the upper left corner of the flight, with the real coast, the next goal, friends and enemies. And whoever tells of the radar recording shows it: eight new films of the radar screen, in which a pencil ring says what to look at. With the other new ones, and without those that the new script does not need, there are eighty films. Found on the way: the preview could lose a picture when the memory of the core grew in the middle of a frame; it no longer does |
| 2027-01-01 | Report: progress in the preview gets lost with time. It was kept only in the storage of the browser, which a phone empties after some days. On claude.ai it is now kept in the account of the player as well, privately, and another device finds it there. When two devices differ, the story that has come further stays; an account that has not answered yet is never written to. The book says where the progress is kept. Three new checks with a simulated account. The game on an iPhone writes files of its own and was not affected |
