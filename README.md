# Black Horizon

[Español](README.es.md)

A military flight game for iPhone, made with Unity 6.3: a story campaign and an open world around the fictional Asteria Sea in
the year 2034. The whole game is designed in [`docs`](docs). Two things can be played today, in English or Spanish:

- **The story**, from the first page to one of four endings: a prologue, sixteen chapters and an epilogue with twenty-one flights, told with voices, faces,
  short films and decisions that people remember.
- **Free flight** with one fighter over 65 by 65 kilometres of coast and islands, from take-off to a graded landing, with targets and enemy fighters on
  the way.

![Take-off with afterburner towards the setting sun](docs/pictures/takeoff.jpg)

| ![Cannon fire at an enemy fighter, seen from the cockpit above the coast](docs/pictures/cockpit.jpg) | ![Two enemy fighters over the sea in the evening, the ring full and the buttons green](docs/pictures/fight.jpg) |
| --- | --- |

*Pictures from the [browser preview](preview/README.md), which runs the game's own flight code, models and shading.*

## State of the project

| | |
| --- | --- |
| **Works** | Flight model, four ways to steer, take-off, landing, accidents in which the aircraft breaks where it is hit, cannon, missiles, bombs and flares against targets on the ground and at sea and against enemy fighters that come in waves, on three levels, damage one sees and feels, a simple flight display with a small map, and a full one, cockpit displays, three cameras and a view of the ground for the bomb, day and night, wind, wet runway, a guided first flight that teaches all of it, two languages |
| | The whole story: its screenplay, twenty-one flights with people beside you to follow, escort and protect, decisions with consequences, four endings, every line spoken in both languages, twenty-one people with faces that talk, blink and change, eighty-nine short films, music, and a book that remembers it all |
| **Checked by** | 1,530 automated tests, and in the browser preview |
| **Written, not yet run** | The Unity project itself. Its code compiles against Unity 6.3 and its shaders compile for Metal, but it has not been opened in the Unity Editor or on an iPhone, because neither was available. The first opening may bring up something to fix |
| **Placeholders** | All sounds and the music; the voices, which a computer speaks; the pilot, the trees, the app icon |
| **Later milestones** | Other aircraft to fly, wingmen outside the story, the walkable base, the living open world |

Details are in the [roadmap](docs/DEVELOPMENT_ROADMAP.md) and in the [milestone report](docs/MILESTONE_1_REPORT.md).

## What you need

- **Unity Hub** and **Unity 6000.3.31f1** (Unity 6.3 LTS) with the module **iOS Build Support**. The free Personal licence is enough.
- **For the iPhone:** a Mac with Xcode, an iPhone 11 or newer with iOS 16 or newer, and an Apple ID. A free Apple ID can run the
  game on your own phone for seven days at a time. TestFlight and the App Store need the paid Apple Developer Program.
- **To play in the Editor only,** a Windows PC should do as well.

## Open the project

1. Clone the repository.
2. In Unity Hub choose **Add > Add project from disk** and pick the folder. If the Unity version is missing, Hub offers to install it. Tick
   **iOS Build Support** there.
3. Open the project. The first time takes several minutes: Unity downloads its packages, imports the art, and the project then sets itself
   up. The Console ends with *"Black Horizon: the project is complete."* If it lists errors instead, see
   [Troubleshooting](#troubleshooting).
4. Open the **Game** view, choose an iPhone in landscape as its size, and press **Play**. The Scene view stays empty, because the game
   draws its world itself.
5. Commit what Unity added: `Packages/packages-lock.json`, new files in `ProjectSettings`, changed `.meta` files, and
   `Assets/BlackHorizon/Content` and `Scenes`.

## Put it on an iPhone

1. In Unity open **Edit > Project Settings > Player**, the tab for iOS, **Other Settings**. Under **Identification** enter your own
   **Bundle Identifier** (for example `com.yourname.blackhorizon`) and, if you know it, your **Signing Team ID**.
2. Choose **Black Horizon > Build for iPhone**. The first click converts the project to iOS, the second one builds.
3. Open `Builds/iOS/Unity-iPhone.xcodeproj` in Xcode. If the team is still empty, choose it under **Signing & Capabilities**.
4. Connect the phone and switch on **Settings > Privacy & Security > Developer Mode**. Xcode has to have seen the phone once for this
   entry to appear.
5. Choose the phone at the top of Xcode and press **Run**. With a free Apple ID, trust your certificate on the phone under
   **Settings > General > VPN & Device Management**.

On a build server: `Unity -batchmode -quit -projectPath . -buildTarget iOS -executeMethod BlackHorizon.Game.Editor.PhoneBuild.Run`

## How to play

**Story** begins with the prologue and later goes on where you left off. **First flight** explains flying step by step, the weapons as well. **Free flight**
lets you choose the start, the time of day and the weather. Switch the language at the top of the main menu or in **Settings**.

**The story** asks for nothing but taps and, now and then, an answer. Tap once to have the rest of a line, and once more to turn the page. **Auto** lets
the pages turn by themselves, and under **Menu** one can skip a scene that one knows. In flight one goal at a time stands at the top, and an arrow shows
the way. Whoever fails begins again at the last safe place, and after the second time may go on without that flight. People remember what you decide and
how you fly: some things are only said to somebody they trust. **Story** in the main menu opens a book with what has happened, who is who, what has been
proved and the endings you have seen. Every chapter in it can be played again from its beginning.

| Steering | How |
| --- | --- |
| **Arcade** (default) | Only the joystick at the bottom left. Sideways turns, quickly and without losing height or speed; down raises the nose, up lowers it; all the way down for three seconds makes a loop. Let go and it flies on the way it points, up, down or level; only the wings come level |
| **Simulation** | The joystick moves the aircraft's own stick and only physics decides: you bank and pull yourself |
| **Advanced** | The same with a rudder and separate brakes, and without any help |
| **Tilt** | Simulation, with the phone held like a control stick. The button at the top left makes the current position the neutral one |

The joystick comes to where your thumb lands. A finger in the rest of the picture only looks around.

Whoever would like a turn to go on as well when the joystick is let go switches **Keep turning when the joystick is let go** on.

The throttle is at the right edge; push through the notch for the afterburner. In Arcade it sets the speed, and the engine gets the aircraft there: a
steep climb costs speed unless the afterburner burns. **BRAKE** slows down hard. Hold it long enough, or close the throttle, and the speed goes down to
nothing: the aircraft falls nose first. Let go of the brake, push the throttle up, and it catches itself some 400 metres lower.

**To land**, bring the runway in front of you, tap **GEAR** and let go of the joystick: the aircraft slows down, lands and stops by itself. Whoever
wants to land by hand switches **Landing help** off.

**Weapons.** In the air, four buttons appear by the right thumb. Fly so that a target is inside the circle; the game does the aiming, and a button
turns green when now is the moment:

| Button | How |
| --- | --- |
| **CANNON** | Hold it. It hits whatever is in the circle and near enough |
| **MISSILE** | Tap it once the ring around the target is full |
| **BOMB** | Fly to the target: a bomb only falls close to the aircraft. Hold the button to look down at the ground, where a fence goes along with you. The joystick moves the mark inside, and once the fence is green, there is a target in the mark. Let go, and you see the bomb land; slide your finger aside, and there is no bomb. Or tap the button when it is green: that drops at once |
| **FLARES** | Tap it when a missile comes. A hard turn just before it arrives works, too |

Thirteen targets wait on two islands and at sea, and an arrow shows the way to the nearest. What you use comes back by itself, and at once when you
stand at the base.

**Enemy fighters** come in every flight, first one, then two, with pauses between them, and never while you take off or land. You do not have to search:
they overtake you and stay ahead, and the arrow points to them. The weapons work on them in the same way. Turn when one shoots at you. On **Normal** and
**Hard** they also get behind you and stay there: turn hard or brake, and the one behind shoots past, right into your circle. **Settings > Enemy
fighters** chooses between **Easy**, **Normal** and **Hard**, where up to three come at once and two attack at a time.

**Everything solid can be hit.** Touch the ground, the sea, a tree or a building, and what breaks depends on what touched it: without a wing tip or a
part of the tail the aircraft flies crooked and can be brought home, without a wing it falls. One sees it coming: a part that was hit smokes, loses
flaps and other panels, and burns when it is about to give up. Land it, stop, and it is repaired. Whoever would rather not crash switches **Keep clear of
the ground** on; then the aircraft does not run out of speed either.

**Damage is felt,** and it depends on where you are hit. A single burst does nothing. After that a wing pulls the aircraft to its side and costs power, the
engine costs much more of it, the tail lets the nose sink little by little, the rudder makes it sway from side to side, and with a damaged nose the ring of
the missile takes longer. The display says what is damaged and what that does. The joystick is always stronger, so you can fly on and go home.

**Settings** also has the **Flight display**, simple with km/h and metres or full with every instrument, and its **Transparency**, the size,
the sensitivity and the direction of the joystick, and a left-handed layout; **Arrange the controls** moves each of them to where your thumbs want
it. The steering can be changed in flight from the pause screen.

| | Keyboard | Controller |
| --- | --- | --- |
| Steer | Arrows or W A S D | Left stick |
| Rudder | Q, E | Shoulder buttons |
| Throttle up, down | Shift, Z | Right, left trigger |
| Brakes | Space | B |
| Landing gear | G | A |
| Cannon | F | X |
| Missile | V | Press the right stick |
| Bomb: tap to drop, hold to aim, View cancels | X | D-pad down |
| Flares | T | Press the left stick |
| View | C | Y |
| Pause | Esc or P | Menu |

## Tests and tools

| | Command |
| --- | --- |
| Tests without Unity ([.NET 10 SDK](https://dotnet.microsoft.com/download)) | `dotnet test -c Release tools/dotnet/Tests` |
| The same tests and six more in Unity | **Window > General > Test Runner > EditMode** |
| Performance of the aircraft as numbers | `dotnet run -c Release --project tools/dotnet/FlightTest` |
| Look for missing or misplaced assets | **Black Horizon > Check Project** |
| Browser preview, and a script that plays it with touches | [`preview/README.md`](preview/README.md) |
| Rebuild models and textures, the faces and the films of the story | [`tools/art/README.md`](tools/art/README.md) |
| Have a changed line of the story spoken again | The head of [`tools/audio/voices.py`](tools/audio/voices.py) |

## Where things are

| Folder | Content |
| --- | --- |
| `Assets/BlackHorizon/Scripts` | The game without Unity: flight, controls, displays, fight, story, world, session, saves |
| `Assets/BlackHorizon/Game` | The Unity side: rendering, input, sound, menus, pages of the story, set-up and build |
| `Assets/BlackHorizon/Shaders` | Shaders. `Library` is shared with the preview |
| `Assets/BlackHorizon/Data` | Flight data, rig, numbers of the fight, texts in both languages; `Story` is the screenplay |
| `Assets/BlackHorizon/Art`, `Audio` | Models, textures, fonts, faces, films, sounds and voices, with their licences |
| `Assets/BlackHorizon/Tests` | Tests |
| `preview` | The browser preview |
| `tools` | Generators for data, art, sounds and voices; test programmes |

## Documents

- [Game design](docs/GAME_DESIGN_DOCUMENT.md)
- [Narrative bible](docs/NARRATIVE_BIBLE.md): who is who and what happens, with all endings
- [Language of the screenplay](docs/STORY_LANGUAGE.md): how to write scenes, decisions and flights
- [Aircraft specifications](docs/AIRCRAFT_SPECIFICATIONS.md)
- [Technical architecture](docs/TECHNICAL_ARCHITECTURE.md)
- [Development roadmap](docs/DEVELOPMENT_ROADMAP.md)
- [Asset requirements](docs/ASSET_REQUIREMENTS.md): how to replace a model, texture or sound
- [Milestone 1 report](docs/MILESTONE_1_REPORT.md)

## Troubleshooting

| What you see | What to do |
| --- | --- |
| Errors after the first opening | Choose **Black Horizon > Set Up Project**. It fills only what is empty and then lists what is still wrong |
| Packages cannot be resolved | Unity needs an internet connection the first time |
| "This Unity has no iOS Build Support" | Unity Hub > Installs > the gear next to 6000.3.31f1 > Add modules |
| Xcode: "Failed to register bundle identifier" or no profiles | Use an identifier of your own, see [above](#put-it-on-an-iphone) |
| Tilt does nothing | It needs a motion sensor, so it works on the phone and not in the Editor |
| The picture stutters or the phone gets warm | Settings > Picture: Low or Medium. Settings > Frames per second: 30 |

## Licences

- **Third-party files** are listed in [`Art/LICENSES.md`](Assets/BlackHorizon/Art/LICENSES.md): fonts under the SIL Open Font License, ground textures from Poly
  Haven scans under CC0. The voices and what the people of the story were modelled from are described there, too.
- **The code and all other assets** were made for this project. No licence has been chosen for them yet, so others may look at them here but
  not use them.
- The flight data starts from a public-domain NASA report. The aircraft is fictional, and this is a game, not an engineering or
  training tool.
