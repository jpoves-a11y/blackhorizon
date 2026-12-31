# Aircraft specifications

All aircraft here are fictional. Each has the general proportions and role of a real class of aircraft so that it feels
plausible, with its own shape, name and markings. No manufacturer's name, logo or designation is used in the game.

Three kinds of numbers appear below, and they are labelled:

- **Data**: values in the running simulation.
- **Measured**: results of flying that simulation with the test programme (`tools/dotnet/FlightTest`).
- **Target**: design goals for aircraft that do not exist yet.

These are game models. None of them is a certified or engineering-grade simulation.

## 1. How the flight model works

Six degrees of freedom, 240 steps per second, double precision, deterministic.

| Effect | Implementation |
| --- | --- |
| Lift, drag, moments | Coefficient tables by angle of attack (−10° to 45°), sideslip and control deflection, plus rate damping |
| Stall and post-stall | Contained in the same tables; lift falls, controls weaken and damping changes past the limit |
| Compressibility | Drag rise, change of lift slope, rearward shift of the aerodynamic centre, weaker controls |
| Thrust | Table by altitude and Mach number for idle, military and maximum power, with engine spool-up lag |
| Mass | Falls as fuel burns; inertia and centre of gravity follow |
| Atmosphere | International Standard Atmosphere to 32 km |
| Wind | Mean wind with height, plus continuous random gusts scaled to height and speed |
| Ground effect | Reduced induced drag and increased lift within one wingspan of the ground |
| Landing gear | Sprung and damped struts, tyre friction, brakes, steering, collapse |
| Flight controls | Computer translates stick into load factor, roll rate and sideslip within limits; actuators have rate limits |

Every aircraft supplies its own data file. Handling differences come from the data and not from code branches, except
where the aircraft is physically different: rotors, propeller wash, thrust vectoring, two or four engines.

## 2. Status

| Aircraft | Class | Side | Milestone | Status |
| --- | --- | --- | --- | --- |
| **AF-7 Kestrel** | Light single-engine fighter | AERIS | M1 | Flying |
| AF-9 Levanter | Twin-engine delta-canard fighter | AERIS | M2 | Target |
| AN-11 Stormpetrel | Twin-engine carrier fighter | AERIS | M2 | Target |
| VK-27 Korshun | Twin-engine light fighter | VARKOS | M2 | An opponent to fight against, with a model and the simple rules of the [arcade fight](GAME_DESIGN_DOCUMENT.md#enemy-fighters). As an aircraft to fly: target |
| ATL-4 Drover | Four-propeller tactical transport | AERIS, CIVITAS | M3 | Target |
| AUH-6 Shepherd | Utility helicopter | AERIS, CIVITAS | M3 | Target |
| AE-3 Lantern | Early-warning aircraft | AERIS | M3, AI only at first | Target |
| ATH-17 Caravan | Heavy transport | AERIS | M5 | Target |
| VK-35 Zimorodok | Heavy fighter with thrust vectoring | VARKOS | M4 | Target |
| VK-33 Baklan | Heavy carrier fighter | VARKOS | M4, AI only | Target |
| AF-21 Merrow | Low-observable strike fighter | AERIS | M5 | Target |
| AFX-1 Halcyon | Experimental demonstrator | Kessler | M4 | Target |
| SX-0 Wraith | Tailless fighter | SPECTRE | M4, AI only | Target |

## 3. AF-7 Kestrel

The first aircraft of the Lamplighters and the reference for all others. Broad class: light, single-engine, fly-by-wire
multirole fighter with a cropped wing and a chin intake.

### Data

| | |
| --- | --- |
| Length, nose probe to nozzle | 14.6 m |
| Wing span | 9.14 m; 9.5 m over wingtip rails |
| Wing area | 27.87 m² |
| Empty mass, with pilot and fixed equipment | 8,500 kg |
| Internal fuel | 3,100 kg |
| Static thrust at sea level | 56.4 kN military, 89.0 kN maximum |
| Load factor limits | +9 g / −3 g; +1.9 g with gear down |
| Angle of attack limit | 25°; 18° with gear down |
| Control surfaces | Stabilators ±25°, flaperons ±21.5°, rudder ±30°, leading-edge flaps 0–25° (automatic) |
| Gear | Extends in 5 s, limit 300 kt, collapse above 5.5 m/s sink |

### Measured

Half fuel unless noted, no wind, standard day.

| Test | Result |
| --- | --- |
| Take-off, maximum power, 60% fuel | 482 m, lift-off at 176 kt, 9.6 s |
| Take-off, military power, 60% fuel | 836 m |
| Brake release to 30,000 ft | 84 s |
| Top speed at 30,000 ft / 40,000 ft | Mach 1.96 / 2.02 |
| Top speed at 500 ft | Mach 1.17 |
| Top speed at 30,000 ft without afterburner | Mach 0.99 |
| Best sustained turn at 1,000 ft | 9.0 g and 18.5°/s at Mach 0.8 |
| Sustained turn at 15,000 ft, Mach 0.8 | 5.9 g, 12.6°/s |
| Full aft stick at 450 kt | 8.75 g reached, limiter holds |
| Full aft stick at 250 kt | Angle of attack limiter holds at 25° |
| Full roll at 400 kt | 90° in 0.6 s, 280°/s |
| Slowest level flight | 96 kt clean, 107 kt with gear and flaps |
| Approach speed at 13° angle of attack | 134 kt |
| Landing roll, brakes from touchdown / nose held high first | 620 m / 1,091 m |

### Structure

How fast a part can be driven sideways into hard ground before it comes off, as game values (`EST`). Buildings and rock count fully, trees and
water less, and a blow that is shared by several parts counts less for each.

| Part | Breaks from | Carries | Weight |
| --- | --- | --- | --- |
| Fuselage | 26 m/s | everything else | 4,470 kg |
| Wing, each, with its tip | 14 m/s | 30% of the lift | 670 kg |
| Wing tip, each | 6 m/s | 6.5% of the lift, on the longest lever | 150 kg |
| Tailplane, each | 6 m/s | half of the pitch control | 110 kg |
| Fin | 8 m/s | most of the steadiness in yaw | 190 kg |
| Nose | 8 m/s | | 350 kg |
| Nose leg / main leg | 5 / 6 m/s, or 5.5 m/s of sink on landing | | 90 / 170 kg |

Seven panels fall off by themselves when the part that carries them has worn down so far. They make the damage visible and hardly change the handling.
Their weight is counted in the table above.

| Panel | On | Falls off when so much of its strength is gone | Weight |
| --- | --- | --- | --- |
| Flap, each | Wing | 28% | 40 kg |
| Slat, each | Wing | 55% | 20 kg |
| Rudder | Fin | 28% | 35 kg |
| Petals of the speed brake, right / left | Engine | 28% / 50% | 15 kg |

What damage feels like before something breaks. The share is what is gone of the strength of a part; a hit on the tip counts for its wing by 70%.
Numbers for fun (`EST`), in `AirframeDamage`:

| Zone | Felt from | At its worst, with 72% gone |
| --- | --- | --- |
| Wing, each | 16% | Pulls to its side with a third of what the joystick can do; 64% of the speed |
| Engine | 16% | 58% of the speed. It stops only when all is gone |
| Tail | 16% | The nose sinks by 1.5° per second, down to 12° below level |
| Rudder | 16% | Sways from side to side |
| Nose | 16% | The ring of the missile takes longer to close |

### Data sources and accuracy

- Below Mach 0.6 the aerodynamic tables come from NASA Technical Paper 1538 (1979), a public-domain wind tunnel data set, in
  the reduced form used in aircraft control textbooks. The simulation reproduces the published check case for that data
  set: translational accelerations to within rounding, roll acceleration to within 0.2%. The small roll residual is unexplained.
- Three entries in commonly circulated copies of those tables disagree with other copies. They are marked `XCHK` in
  `tools/data/build_kestrel_config.py` with the value used.
- Everything else is estimated to give results typical of the class: compressibility corrections, gear, flap and
  speed-brake effects, thrust above Mach 1, landing gear stiffness. These are marked `EST` in the same file.
- Known weak points: no spin or deep-stall validation, no store drag beyond a constant, no icing yet.

### Systems

| System | Milestone 1 | Later |
| --- | --- | --- |
| Engine | Spool, afterburner, fuel flow, flame-out without fuel, smoke, fire and loss of power when it is hit | Start sequence |
| Fuel | One quantity, affects mass and balance | Tanks, transfer, leaks, refuelling |
| Structure | Thirteen parts that wear, smoke, burn, break off and change the handling long before, each zone in its own way, and seven panels | Fire that spreads, leaks |
| Gear | Extension, brakes, steering, breaks leg by leg, warnings | Emergency extension, tyre failure |
| Flaps | Automatic with gear | Damage, asymmetric failure |
| Speed brake | Open in 0.9 seconds, drag coefficient 0.15, twice that of a real one (`EST`). In the arcade scheme it can stop the aircraft in the air | |
| Flight display | An easy form in km/h and metres, a full one with all instruments, marks for the fight | |
| Weapons | Cannon with 240 shots, four missiles, four bombs, six flares. All of them come back in flight. Rules of an arcade game, see the [design document](GAME_DESIGN_DOCUMENT.md#7-combat) | More kinds of missile and bomb, chosen in the hangar |
| Cockpit | Working displays, animated stick and throttle | Touchable switches, damage |

### Cockpit

Side-stick on the right, throttle on the left and a wide flight display ahead. Three displays work: **left** the compass rose with
the home runway, its distance and the wind, **right** engine, fuel, gear, flaps and speed brake, and a **standby** attitude
instrument in the middle. The panel lighting comes on at night.

Milestone 2 makes the cockpit respond to touch, in two depths. *Simplified:* gear, speed brake, lights, autopilot, radio channel and
display pages. *Advanced* adds the master, fuel, electrical and engine-start panels.

## 4. Design targets for the other aircraft

Masses and dimensions are starting points for data files. Each will be tuned until its flight test results fall inside the
handling column.

| Aircraft | Length × span | Empty mass | Thrust or power | Top speed | Handling it must deliver |
| --- | --- | --- | --- | --- | --- |
| **AF-9 Levanter** | 15.9 × 10.9 m | 11,000 kg | 2 × 60/90 kN | Mach 2.0 | Best climb in the game, very high turn rate, bleeds speed quickly if forced |
| **AN-11 Stormpetrel** | 17.1 × 12.0 m | 11,500 kg | 2 × 49/79 kN | Mach 1.7 | Controllable at 35° angle of attack, precise at 130 kt, weak above Mach 1.2 |
| **VK-27 Korshun** | 17.5 × 11.4 m | 11,000 kg | 2 × 50/81 kN | Mach 2.2 | Strong first turn, short range, smoky engines that give it away |
| **VK-35 Zimorodok** | 21.9 × 15.3 m | 18,400 kg | 2 × 86/142 kN | Mach 2.2 | Heavy but able to point its nose at zero speed; loses energy when it does |
| **VK-33 Baklan** | 21.2 × 14.7 m | 19,600 kg | 2 × 75/125 kN | Mach 1.9 | Long range, slow roll |
| **AF-21 Merrow** | 15.7 × 10.7 m | 13,300 kg | 1 × 125/190 kN | Mach 1.6 | Average agility, excellent sensors, fights best unseen |
| **AFX-1 Halcyon** | 16.4 × 11.2 m | 9,800 kg | 1 × 110/160 kN | Mach 2.4 | Extraordinary acceleration, incomplete control laws, no margin for error |
| **SX-0 Wraith** | 14.2 × 12.6 m | 8,200 kg | 1 × 95 kN, no afterburner | Mach 1.3 | Turns without warning, poor after a missed attack, loses control authority in rain |
| **ATL-4 Drover** | 29.8 × 40.4 m | 34,500 kg | 4 × 3,400 kW | 320 kt | Slow, forgiving, lands in 600 m on gravel; propeller wash over the wing |
| **ATH-17 Caravan** | 53 × 52 m | 128,000 kg | 4 × 180 kN | Mach 0.8 | Momentum first, very stable, demands planning |
| **AE-3 Lantern** | 46.6 × 44.4 m | 80,000 kg | 4 × 93 kN | Mach 0.75 | Smooth and slow to respond |
| **AUH-6 Shepherd** | 19.8 m, rotor 16.4 m | 5,300 kg | 2 × 1,400 kW | 155 kt | Hover, ground effect, vortex ring, heavy when hot and high |

Engine figures are dry/maximum thrust per engine. "Mach 0.75" and similar are operating limits.

### Notes on shapes

| Aircraft | What distinguishes the silhouette |
| --- | --- |
| Kestrel | Chin intake with a splitter, cropped wing blended into the body, single fin, two small ventral fins |
| Levanter | Foreplanes level with the canopy, curved twin belly intake, leading edge with a single notch |
| Stormpetrel | Long leading-edge extensions, twin fins canted 20° and placed forward of the tailplanes, folding wings |
| Korshun | Two widely separated engine nacelles, intakes under the wing root, tall square fins, orange marks |
| Zimorodok | Drooped nose, very large wing, long tail boom between the engines |
| Merrow | Faceted chines, trapezoidal wing, no straight right angles |
| Halcyon | Forward-swept outer wing, single dorsal intake, bare composite panels and orange test markings |
| Wraith | No tail, no canopy frame, one continuous curved edge, thin slot exhaust |
| Drover | High wing, broad flat ramp, blunt nose with chin windows |
| Shepherd | Low cabin, tail wheel, inclined tail rotor |

## 5. Adding an aircraft

1. Write its data builder next to `tools/data/build_kestrel_config.py`, with a source or an `EST` note on each value.
2. Run the flight test programme and adjust until the handling column is satisfied.
3. Add tests with the accepted ranges, as in `FlightModelTests.cs`.
4. Build the model to the bone names in the asset document.
5. Create an `AircraftDefinition` asset that joins flight data, rig, meshes and textures. The steps in Unity are in
   [ASSET_REQUIREMENTS.md](ASSET_REQUIREMENTS.md#a-second-aircraft).

If licensed aircraft become available they enter through the same path; only the last two steps change.
