# Game design document

Operation Black Horizon is a single-player military flight game for iPhone. It has two connected halves: a fifteen
mission story and an open region that keeps changing between missions.

This document describes the finished game. What exists today is in [MILESTONE_1_REPORT.md](MILESTONE_1_REPORT.md);
the order of work is in [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md).

Related: [NARRATIVE_BIBLE.md](NARRATIVE_BIBLE.md) · [AIRCRAFT_SPECIFICATIONS.md](AIRCRAFT_SPECIFICATIONS.md) ·
[TECHNICAL_ARCHITECTURE.md](TECHNICAL_ARCHITECTURE.md) · [ASSET_REQUIREMENTS.md](ASSET_REQUIREMENTS.md)

## 1. Vision

You are a pilot, not a mission selector. You have a base, an aircraft with your marks on it, people who remember how you
flew yesterday, and a sea that both sides are about to fight over. You can walk to the jet and leave.

The game should be quick in the hand from the first second. The arcade scheme, which everyone starts with, flies where the
joystick points as long as the aircraft has speed, and a beginner takes off within a minute. One tap in the settings makes a
simulation of the same aircraft: there a stall is a stall, and a late flare is a hard landing.

### Pillars

1. **Easy to fly, real underneath.** One physical model for everything that flies. The arcade scheme adds help that no real
   aircraft has, openly and in one place. The simulation schemes get none of it.
2. **People before objectives.** Your squadron has names and memories. The hardest choices set them against the mission.
3. **The world does not wait.** Weather, patrols, supply and control of territory move while you do something else.
4. **Built for a phone.** Readable at arm's length, playable with two thumbs, useful in five minutes, fair to the battery.

### Position

| Reference | What we take | What we do differently |
| --- | --- | --- |
| Study simulators | A consistent flight model, real consequences | No procedures beyond what a touchscreen does well |
| Arcade air combat games | Handling, drama, readable goals, strong music | Limited weapons; whoever wants more switches the help off |
| Online vehicle combat games | Depth of aircraft handling | Single-player, no grind, nothing for sale |
| Independent flight dramas | Voices on the radio that you care about | A region you can leave the story to explore |

The identity that is ours: information is the enemy's weapon. Displays can lie, and looking out of the window is a skill.

## 2. The first hour

| Minute | Player does | Player learns |
| --- | --- | --- |
| 0 | Opens the game. The aircraft is on the runway in the evening sun, engine running. One prompt: push the throttle | There is no menu between them and flying |
| 1 | Pushes the throttle up; the aircraft takes off | Throttle, gear |
| 3 | Flies along the coast to a lighthouse, low | Roll, camera, speed |
| 4 | Tries the cannon and a missile on a fighter that does no harm, flares on a missile that never hits, a bomb on a depot | What is in the circle can be hit. One button at a time |
| 6 | Turns to the runway, taps the gear, lets go and is brought down | How a landing looks. Doing it by hand comes later |
| 9 | Chooses name, callsign, control scheme and helmet | Who they are |
| 12 | Walks through the squadron building | Where missions, people and aircraft are |
| 18 | Mission 1 | Formation, radio, the inciting event |
| 35 | Open world unlocks around the base | They may ignore the story |
| 45 | First optional job, first qualification | What the career is for |

### Session shapes

- **Five minutes:** resume in the air, or one landing challenge, or one patrol leg. Saves anywhere outside combat.
- **Fifteen to twenty-five minutes:** a campaign mission or a chain of open-world tasks.
- **An hour:** a mission, its consequences at the base, preparation, exploration.

## 3. Structure

```
                 ┌──────────── Calder Point (home base) ────────────┐
                 │  hangar · briefing · intel · squadron · training │
                 └───────┬───────────────────────────────┬──────────┘
                         │                               │
              CAMPAIGN (15 missions)            OPEN WORLD (Asteria)
              story, decisions, acts            patrols, rescue, transport,
                         │                      exploration, events, races
                         └───────► THEATRE STATE ◄───────┘
                             territory · supply · readiness
                             relationships · evidence · weather
```

The two halves share one save, one pilot, one aircraft inventory and one theatre state. A campaign mission is entered by
going to the briefing room, by accepting a radio call in flight or by flying to its starting point. Main missions wait for
the player; time-limited open-world events do not.

## 4. Flight

The aircraft is simulated 240 times per second with six degrees of freedom: lift, drag, thrust, gravity, mass and
centre of gravity that change with fuel, angle of attack, stall, inertia, ground effect, compressibility, wind and
turbulence. Handling comes from aerodynamic tables and a control system that behaves like the fly-by-wire of its class.
Details and sources are in the aircraft document. It is a game model based on published data and is not an
engineering or training tool.

### What the player should feel

In the arcade scheme:

- The aircraft answers at once. A quarter turn takes three and a half seconds and costs neither height nor speed.
- Where the joystick leaves it, there it goes. Pointed up to the right and let go, it flies on up to the right: the climb stays, the direction stays,
  and only the wings come level, in less than a second. The nose never comes back to the horizon by itself.
- Speed comes from the engine. A steep climb spends it, a dive gives some back, and the brake can take all of it. An aircraft that stands
  still in the air falls.
- Before the aircraft falls or meets the ground, a word and a sound say so. A dive that nobody pushes any more ends just above the ground,
  and the aircraft keeps clear of the next hills until there was time to take over.
- Damage is felt where it is. A burst is only a scratch; with a wing shot up the player holds against it all the way home.
- It still looks and sounds like a fighter: wings that lean over, vapour, burner, load.

In the simulation schemes:

- Speed is a resource. A hard turn spends it and only the engine or the ground gives it back.
- The aircraft speaks before it bites: buffet and sound arrive at two-thirds of the limit, the horn at the limit.
- Landing is a skill with a grade. Good ones are remembered in the debrief.
- Heavy, light, damaged and iced aircraft handle differently because the numbers are different, not because a script says so.

### Assistance

| Level | Pitch and roll | Speed | Limits |
| --- | --- | --- | --- |
| **Arcade** | The joystick says how tight to turn and how fast the nose goes up or down. Let go, the nose stays where it is and the wings come level. Where wings and engine cannot follow, a push beyond physics helps | The throttle sets a speed, and the engine decides how fast the aircraft gets there. A turn costs nothing, a steep climb costs speed unless the afterburner burns | Falls only without speed, after a long time on the brake or with the throttle closed, and catches itself as soon as it is fast enough. Can hit the ground. Is warned before both; the switch **Keep clear of the ground** makes it avoid both by itself. Lands and stops by itself if the player wants |
| **Simulation** | Direct stick, turn compensation, runway steering help | Manual; the landing speed is kept automatically if the player wants | Angle of attack and g limited by the flight control system |
| **Advanced** | Direct stick, manual rudder and trim behaviour | Manual | Same limits as the aircraft; damage can remove them |

Assistance never changes rewards. It is shown in the logbook as information, not as a penalty.

## 5. Controls

Four schemes. All share the throttle, buttons and camera gestures, and can be switched in flight from the pause screen.

| Scheme | Steering | For |
| --- | --- | --- |
| **A. Gyroscope** | Tilt the phone. The neutral position is captured when the scheme starts and can be recentred with one tap. Adjustable range, curve and dead zone | Playing on the move, immersion |
| **B. Simulation** | The joystick moves the aircraft's own stick, and only physics decides | Players who want to master an aircraft |
| **C. Arcade** | The joystick and nothing else, see below. The scheme every player starts with | Everyone who wants to fly at once; air combat, sightseeing, one hand |
| **D. Advanced** | Joystick, rudder slider, separate brakes, manual gear, flap and trim controls | Simulation players and game controllers |

In the arcade scheme the joystick is the only thing that steers:

| Joystick | Result |
| --- | --- |
| Sideways | A level turn, as tight as the thumb is far from the middle, up to 30° per second |
| Down or up | The nose goes up or down, up to 26° per second, as fast as the thumb is far from the middle. It ends at a climb of 60° or a dive of 45° |
| All the way down for three seconds | A loop |
| Nearly sideways, nearly straight down | Counts as exactly that. A thumb is never exact |
| Let go | The aircraft flies on the way it points, up, down or level. The wings come level, unless the player has switched on that a turn goes on as well. Nearly level counts as level |

- **What a careless thumb cannot do:** up and down has to be meant more clearly than sideways, because the nose stays where it is put. A climb that is
  left alone gets shallower before the speed is gone, and a dive that is left alone ends above the ground.
- **Speed:** the throttle stands for a speed, which is shown above it. The engine pushes as hard as it can to get there and keeps the speed in
  turns. A steep climb slows the aircraft down, unless the afterburner burns, and a dive makes it faster. With the throttle closed nothing keeps
  the speed up.
- **Brake:** in the air it slows down hard, from 400 knots to a standstill in about seven seconds. Then the aircraft falls nose first, and the
  joystick only turns it about. Without the brake and with some power it catches itself after about 400 metres. With the wheels out the brake is
  gentle and never stops the aircraft in the air.
- **Landing gear** at any speed: the aircraft slows down first and then lowers it.
- **Landing:** with the wheels called for on the way to the runway and the joystick let go, the aircraft lands and stops by itself. A touch
  of the joystick takes over, full throttle goes around, and a setting switches this help off.

The joystick is always visible, because a new player looks for it, and it comes to a thumb that lands beside it. Its size, sensitivity,
side and direction can be changed. During the first flight, the control that the current instruction talks about is framed.

Pointing at a place in the picture to fly there was tried and taken out after the first player's report: a joystick is quicker to
understand, and the picture is then free for looking around.

Shared controls:

- **Throttle:** vertical slider with a haptic detent at military power; pushing through it lights the afterburner.
- **Tap targets:** at least 44 points; the critical ones 56.
- **Buttons:** gear, brakes, camera, map, pause, cannon, missile, bomb, flares. Contextual: only what does something is there, and what
  should be pressed now turns green.
- **Camera:** drag anywhere beside the controls to look around, two-finger tap to look back, pinch to zoom.
- **Layout editor:** every control can be moved, resized and mirrored for left-handed use.
- **External controllers** work without setup.

### Accessibility

Text scaling, high-contrast flight display, three colour-vision palettes, subtitles with speaker names, one-handed layout,
reduced camera motion, no information carried by colour alone, adjustable game speed down to 50% in single-player.

## 6. Cameras and flight display

- **Chase:** spring-damped, leans into turns, widens with speed, holds the horizon steady enough to land from.
- **Cockpit:** head movement under g, look around, instruments that work, reflections in the canopy.
- **Bomb:** looks down at the ground where the bomb will fall, while its button is held. See [Combat](#the-view-of-the-bomb).
- **Fly-by, orbit and wing** cameras for replays and photographs.

The flight display is drawn as thin lines that let the picture through. How much, the player decides with a slider. It has two forms:

| Form | Shows |
| --- | --- |
| **Simple** (default) | Speed, direction and height above what lies below in a row at the top, in km/h and metres, with the way home. Beyond that one thing at a time, and only while it matters: the target, a warning, the word that says what to do now |
| **Full** | A pilot's display in knots and feet: pitch ladder, flight path marker, scales for speed and altitude, heading, load factor, angle of attack, Mach, radar altitude, gear and brakes, warnings. In the cockpit it lies on the glass, far away and cut off at its edge |

Rules for both: amber is a target, green says "now", red is danger. Readings and marks keep out from under the buttons, also where the player has
moved them. Warnings and what should be pressed now are never transparent.

## 7. Combat

This is an arcade game: weapons are simple game mechanics in an invented world, with numbers chosen for fun. They imitate no real equipment or
tactics.

**What can be played today**, against thirteen targets on two islands and at sea, and against enemy fighters in the air. A circle around the flight
path is all the aiming there is; the game picks the target.

| Button | What it does | What the player has to do |
| --- | --- | --- |
| **Cannon**, 240 shots | Hits whatever is in the circle and near enough | Hold it while it is green |
| **Missile**, 4 | A ring closes around the target. Once it is full, the missile flies there and arrives | Keep the target in the circle for a moment, then tap |
| **Bomb**, 4 | It falls inside a fence that goes along with the aircraft; a mark shows where, and near a target the mark jumps onto it | Fly there, hold it, move the mark, let go. Or tap when it turns green |
| **Flares**, 6 | Three times out of four, a missile goes for them | Tap when one comes |

Everything comes back by itself in flight, and at once at the base. Radars, launchers, gun turrets, depots and boats have health, burn and leave
wrecks. A launcher shows three seconds before that it aims, and a hard turn just before its missile arrives dodges it. Turrets hit someone who turns
far less often than someone who flies straight on. A radar that is gone makes the launcher of its island slower. The first hit never brings the
aircraft down.

### The fence and the view of the bomb

A bomb falls where the aircraft is, and not at the other end of the map. On the ground there is a fence, a circle of 350 metres whose middle lies 250
metres ahead of the aircraft, and it goes along with it. No bomb lands outside. So the player has to fly there, and what is left is the part that is
fun on a phone: looking down and putting the mark on it in the few seconds in which the target is inside.

| The player | What happens |
| --- | --- |
| Holds the button | After a fifth of a second the view glides up and shows the whole fence from above: posts and a rail on the ground, a little aircraft where the player is, and the mark, a circle as large as what the bomb hits. The fence stands still in the picture, and the ground slides by below |
| Moves the joystick, or tilts the phone | The mark goes that way, like a piece on a board, as far as the fence. Let go of the joystick, it stays there and goes along with the aircraft, which flies on level by itself and turns gently to the side to which the thumb pushes |
| Has a target close to the mark | The mark jumps onto it, fence and circle turn green, and "LET GO!" stands above it. It holds on until the target leaves the fence or the thumb pulls the mark away. The next target shows as an amber sign, at the edge of the picture where it will come in |
| Lets go | The bomb falls and draws a white line down to the ground. The view comes down with it, shows the hit, and is back 0.7 seconds later |
| Slides the finger over the ring around the button | The ring turns red on the way there, and there is no bomb. The camera button does the same |
| Only taps the button | The bomb falls at once on the target inside the fence that is nearest to its middle. "BOMB!" says that there is one |

The view stays with the bomb because from the flight view nobody would see it: it lands right below. It takes 1.2 seconds from low down and 3 at the
most, and nobody has to wait for it. Whoever steers, presses the button of the camera or is attacked is back at once, and holding the button of the bomb
again opens the fence anew.

While the player aims, turrets hit no better than somebody who swerves. A missile that comes has to be dodged all the same, and the display says "LET GO
AND TURN!". A call, a pause or another app never drops a bomb.

### Enemy fighters

They come in every flight, the first one alone, then two, and on Hard three, with a pause after each wave. During take-off and landing nobody comes.
They seek the fight, so that nobody has to search for them: they overtake the player, stay ahead where the circle can catch them, and leave a band of
smoke. The farther away they are, the more the picture enlarges them, up to 2.6 times, so that one sees on a phone what one shoots at. The four
buttons do to them what they do to everything else.

On Easy it is a game of turns. First a fighter is ahead for some seconds, and the player can aim at it. Then it may attack. Whoever always turns away
from them does not get out of it that way: after a while they attack from anywhere. On Normal and Hard they do not wait for their turn. They look for
the place behind the player, and help each other.

| What they do | What the player sees | What helps |
| --- | --- | --- |
| Turn away after a moment in the circle | They lean over and leave to one side | Turn after them; they come back ahead by themselves |
| Fire a burst from close by | Tracers | Turning. Whoever turns is hit half as often |
| Get behind the player and stay there, burst after burst, with a missile in the end. Normal and Hard only | "BEHIND YOU!", what helps, an arrow, and a bar that shows how much of it is done | A hard turn, or the brake for a second. Then the fighter shoots past and is right ahead for five seconds |
| Swing back when they are chased, or come from the other side while the player is busy. Normal and Hard only | The arrow | Leaving the first one alone |
| Aim with a missile for 2.5 seconds | A word, an arrow, a beep that gets faster | The same as against a launcher: a hard turn at the end, or flares |
| Turn away from the player's missile, sometimes with flares | A bang beside them instead of on them | The next missile, or the cannon |

One of them attacks at a time, on Hard two, but never two from behind and never while a missile is still on its way. They hold their fire while the
player falls out of the sky. After 100 seconds they fly home. They are actors and no simulated aircraft: each has a mood and a goal, and keeps to limits
that the player's aircraft beats.

### Later weapons

Variations made of the same few pieces, circle, ring, clock and chance, so that nobody has to learn anything new to use them:

| System | Design |
| --- | --- |
| **SR-9 Pike** | The quick missile: its ring closes fast, its reach is short |
| **MR-4 Lance** | The far missile: long reach, a slow ring, and the target has to stay in the circle until it arrives |
| **AG-2 Maul, AG-6 Quarrel** | The big bomb with a wide circle, and a small quick missile for targets on the ground |
| **What the display shows** | Can be wrong in the third act: some marks have nothing behind them. The player learns to look out of the window |
| **Damage** | By component: engine, hydraulics, fuel, surfaces, sensors, crew. Each changes the flight model. The airframe is built, see below |
| **Emergencies** | Fire, asymmetric thrust, jammed surface, fuel leak, gear failure, smoke in the cockpit. Each has a decision and a landing |

### Accidents

What breaks depends on what hits what, and how fast. Realistic, and sometimes possible to survive:

| What happens | Result |
| --- | --- |
| A wing tip touches ground, sea or a tree | The tip comes off. The aircraft flies crooked and can be brought home |
| A wing hits a building, a mast or a trunk near the body | The wing is gone and the aircraft falls, spinning |
| Fin or tailplane | Worse turns, a nose that swings |
| A landing that is too hard | A leg breaks. The aircraft drops onto that wing and slides on it with sparks |
| Nose or belly at speed | Explosion and pieces on land, a column of water at sea |
| Water, slowly and nearly level | Ditching: it slides, floats for a while and sinks |
| Pulling hard on a wing that is already damaged | It tears off in the air |

The player sees where the parts end up: the camera stays with the largest one until it lies still, and the card then says what was hit and what
broke. Whoever brings a damaged aircraft back and stops gets it repaired on the spot.

One sees the damage long before something breaks:

| How bad it is | What one sees |
| --- | --- |
| The first hit | Burnt skin with holes where it hit, scraps that fly off, a thin band of smoke from that part. In the small picture of the aircraft the part turns amber |
| A quarter of its strength gone | Thicker and darker smoke, and the first panel falls off: a flap, the rudder, a petal of the brake. A slat goes later. The aircraft flies on without them |
| Some 40% of its strength gone | Flames, larger with every blow. In the small picture the part turns red |
| Gone | The part breaks off, and the place where it was burns for some seconds and smokes on |

Smoke and flames are thinner where they would hide the way ahead from the camera.

And one feels it, in every scheme. It depends on the zone and on how much of its strength is gone. Up to a sixth, more than any single burst takes,
nobody notices anything. From there it grows, and with three quarters gone it is as bad as it gets:

| Damaged | What the player feels | With 30%, 45% and 60% gone |
| --- | --- | --- |
| **A wing** | The aircraft leans and turns to that side by itself, and is slower | Leans 7°, 20° and 30°. Still makes 94%, 81% and 68% of the speed |
| **The engine** | Much less power | 93%, 78% and 63% of the speed |
| **The tail** | The nose sinks little by little while nobody holds it | 230 metres lower after 40 seconds, 760 with 45% gone |
| **The rudder** | It sways from side to side | 6°, 15° and 25° to each side |
| **The nose** | The ring of the missile takes longer to close | |

The joystick is always stronger than all of that, and the landing help still brings the aircraft home. When a zone begins to be felt, the display says once
what is damaged and what that does. A hit finds the side it comes from: somebody on the left hits the left wing, somebody behind the engine and the tail.
What has been hit is likely to be hit again, so that one zone suffers and not a bit of everything.

Identification is part of combat. Rules of engagement are stated in the briefing and enforced by consequences.

### How hard it is

Three levels in the settings, for fighters and for what shoots from the ground. The level can be changed at any time, in flight as well.

| | Easy, the start | Normal | Hard |
| --- | --- | --- | --- |
| Fighters in the first wave, and at most | 1, 2 | 1, 2 | 2, 3 |
| So many of them attack at a time | 1 | 1 | 2 |
| They get behind the player | never | often | nearly always |
| A fighter falls after | 1 missile, or 1.2 s of cannon | 2 missiles, or 1.7 s | 3 missiles, or 2.6 s |
| Its flares catch a missile | 15% | 35% | 55% |
| Its turns, compared with Normal | 80% | 100% | 125% |
| A burst of a fighter hits somebody who flies straight on, and somebody who turns | 24%, 12% | 40%, 20% | 60%, 30% |
| A burst of a turret | 18%, 4% | 30%, 6% | 45%, 9% |
| A hit costs, compared with Normal | 60% | 100% | 150% |
| Pause after a wave | 38 s | 20 s | 13 s |
| Peace between two attacks | 14 s | 3 s | 2.5 s |
| Turn that dodges a missile | 18° | 30° | 45° |
| Turn that shakes off a fighter, or time on the brake | | 70°, 0.9 s | 105°, 1.4 s |

The warnings are the same on every level, and so is the way to dodge, a turn in the last three seconds: what one has learned stays true. The joystick
all the way to one side is enough on each of them, even for somebody who needs a moment to notice.

**Planned for the campaign:** pilots who differ by what they know and not by numbers.

| Tier | Behaviour |
| --- | --- |
| Recruit | Flies predictable turns, fires late, forgets the player's wingman |
| Regular | Manages energy, uses countermeasures, covers a partner |
| Veteran | Fights vertically, sets up a partner, disengages when losing |
| Ace | Named pilots with recognisable habits that can be learned and exploited |

### Squadron

Each wingman has a name, callsign, personality, skill, aircraft, statistics, a relationship with the player and a memory
of shared events. Orders are given with a four-way radial menu: cover me, engage my target, hold formation, go home.
They comply, comment or refuse depending on trust and situation. Injured pilots miss missions. Lost pilots stay lost.

## 8. The open world

Asteria is about 220 × 160 km, streamed without loading screens. Eight regions unlock through story, qualifications or
simply by flying to an airfield and landing there.

| Region | Unlock | Offers |
| --- | --- | --- |
| Calder Coast | Start | Home base, training, low-level routes |
| Lantern Isles | M01 | Short strips, lighthouse restoration, seaplane stories |
| Meridia Bay | M02 | City, international airport, civil traffic, carrier port |
| Eldwood | M05 or a landing at Lake Aune | Relief flights, forest strips, fire-fighting |
| Varr Massif | M06 or mountain qualification | Snow, wave, short fields |
| Sarrow Basin | M07 or long-range qualification | Abandoned airfields, canyon routes |
| Zhelan Peninsula | M09 | VARKOS bases; reception depends on `respect.sokolov` |
| Vesper Zone | M13 | Storm, platform |

### Home base: Calder Point

A place, not a menu. Runway 09/27, taxiways, shelters, tower, squadron building, briefing room, intelligence centre,
maintenance hangar, armament area, fuel depot, training range. It is explored on foot in first person with the same
two-thumb controls, and any room can be reached instantly from the map. It changes with the campaign: damage, repairs,
visitors, memorials, seasons. An empty chair stays empty.

### Living theatre

A simulation runs at low cost for the whole region and becomes detailed near the player.

- **Traffic:** airliners, freighters, ships, trains and road convoys with real origins and destinations.
- **Military activity:** patrols, exercises, tankers and other squadrons following daily orders.
- **Theatre state:** each region has control, supply and readiness values. They move through operations by both sides and by
  the player, and they change prices, patrols, available bases and mission starting conditions.
- **Events:** distress calls, interceptions, medical flights, wildfires, storms, defections, lost aircraft. An event
  director picks from what makes sense for the region, the weather and the last hour of play.
- **Radio:** real conversations between simulated aircraft, not a loop.

### Optional activity types

Patrol, interception, escort, search and rescue, medical flight, cargo, reconnaissance photography, air race, landing
challenge, aircraft ferry, test flight, fire-fighting, display flying, exploration of abandoned sites.

## 9. Campaign

Five acts, fifteen missions, four endings. The full specification of each mission is in the narrative bible.

| Act | Missions | Focus |
| --- | --- | --- |
| I. First contact | Checkride · Dead air · The median line | Learning to fly; two false recordings |
| II. Broken shield | Blackout · Drover · Highgate | Losing the network; civilians; the mountain |
| III. Ghost protocol | Ghost protocol · Datum · Both tapes | Finding SPECTRE; Kessler; Sokolov |
| IV. Black horizon | Rough water · The long night · Chain of custody | Carrier; city; betrayal |
| V. Final vector | Unlikely formation · Vesper · Final vector | Alliance or isolation; the last flight |

Every mission provides an opening scene, briefing, objectives, optional objectives, characters, environment, its own events,
success and failure conditions, a debriefing and lasting consequences. Failing is often a branch and not a restart.

## 10. Career

| Element | Design |
| --- | --- |
| **Experience** | Earned for flying well, not only for destruction. A clean landing in a crosswind is worth more than an easy kill |
| **Ranks** | Pilot Officer, Flying Officer, Flight Lieutenant, Squadron Leader, Wing Commander, Group Captain. Rank widens authority: more wingmen, choice of loadouts, own tasking |
| **Reputation** | Separate values for AERIS, VARKOS, CIVITAS and the squadron |
| **Qualifications** | Night, instrument, formation, carrier, mountain, transport, helicopter, test. Each is a short course with an examiner |
| **Logbook** | Flight hours, landings by type and grade, routes, incidents, photographs |
| **Awards** | Medals for specific deeds, read out at the base by someone who was there |
| **Supply points** | The only currency. Earned by flying. Spent on maintenance, equipment, liveries |

**Unlocks** come from campaign progress, qualifications, assignments, achievements and experimental programmes. **Customisation**
covers liveries, squadron insignia, helmets, flight suits, patches and nose art. **Upgrades** have trade-offs and never simple
increases. **Maintenance** is a light layer: condition affects reliability, and a good crew chief matters more than money.

## 11. Weather and time

Clear, cloud, fog, rain, thunderstorm, snow, wind, crosswind and turbulence, at any time of day. Weather is a moving
regional system: a front seen in the distance arrives.

| Condition | Effect on flight |
| --- | --- |
| Wind and shear | Drift, ground speed, crosswind landings, sudden loss of lift on approach |
| Turbulence | Load and attitude disturbance; stronger near terrain and storms |
| Rain | Longer braking, reduced visibility, noise |
| Snow and ice | Lift loss, weight, engine risk, poor braking |
| Fog and low cloud | Instrument approaches or a diversion |
| Heat and altitude | Longer take-off, weaker climb |
| Night | Runway and town lights, moon, limited depth perception |

## 12. Presentation

**Art direction.** Realistic light on clean shapes. The sea is the main character: it carries the sky's colour, and most
memorable images are of something small against something large. One accent colour per faction. Night is really dark.

**Graphics features.** Physically based materials, a single directional sun with shadows, instanced scenery, planar
reflections on water and wet runways, emissive bloom on engines and lights, volumetric light through cloud and haze, and
colour grading that follows time of day and story act. Which of these run on which device is defined in the technical
document.

**Interface.** Dark, quiet, precise. One typeface family, generous spacing, thin rules, colour only for state. No glowing
frames, no fake terminals. Every screen is reachable in two taps from the base map.

| Screen | Contents |
| --- | --- |
| Main menu | Campaign, Open world, Aircraft hangar, Squadron, Training, Statistics, Settings, over a live view of the base |
| Campaign | Map, act progress, current mission, squadron status, story record |
| Hangar | Aircraft in a real space, specifications, livery, maintenance, upgrades, loadout |
| In flight | Flight display, four to eight touch controls, subtitles |
| Debriefing | Flight path, grade, consequences, who said what |

**Cinematics** are rendered in the engine with the player's own aircraft and pilot, last under ninety seconds and can be
skipped. **Sound:** engines respond to load, speed, distance and position; the cockpit filters the outside; the radio is a
character. **Music** is original, sparse, led by strings, low brass and a detuned piano, and responds to tension.

**Language.** English and Spanish from the first milestone on, with the same care. The game follows the language of the phone, and the
player can switch at any time, also in flight. Every word comes from one table. Voices are recorded in both languages, with
subtitles in either.

## 13. Devices

| Tier | Example devices | Target |
| --- | --- | --- |
| Low | iPhone 11, iPhone SE (2nd and 3rd generation) | 30 fps |
| Medium | iPhone 12, 13 and 14 | 30 or 60 fps |
| High | iPhone 13 Pro, 14 Pro, 15 and 16 | 60 fps |
| Ultra | iPhone 15 Pro and later Pro models | 60 fps, option for 120 |

Minimum iOS 16. The first release is iPhone only; iPad follows because the layout system already supports it.

## 14. Business rules

- One purchase or a free first act with one unlock. No advertising, no energy timers, no random boxes.
- Nothing that affects flight or combat is ever sold.
- The campaign and open world work without a connection. Cloud save is optional.
- No multiplayer until the single-player game is stable and shipped.
- Expected age rating 12+: military action without gore.

## 15. How we know it is working

| Question | Measure | Target |
| --- | --- | --- |
| Can a beginner take off? | First-session take-off without help text | 90% within 2 minutes |
| Can a beginner land? | Successful landing in the first hour | 70% |
| Is flying pleasant without goals? | Time spent in free flight per week | Over 25% of play time |
| Do people care about the squadron? | Players who name a wingman unprompted in interviews | Over 60% |
| Is the phone happy? | Battery for one hour at Medium; thermal state after 30 minutes | Under 20%; never above "serious" |

These are goals for play tests. None of them has been measured yet.

## 16. Open questions

1. Walking around the base in first person is expensive. Test a fixed-camera version in Milestone 3 before committing.
2. Full voice acting or partial voice with text? Depends on budget; the script works for both.
3. Helicopter controls on touch need their own prototype before the Shepherd is promised in marketing.
4. Is 220 × 160 km right for a phone? Validate travel time and storage in Milestone 3.
