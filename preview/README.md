# Browser preview

A page that runs the game without Unity, the story and free flight, on a phone or a computer. It exists so the game can be flown and judged before (and beside) the iPhone build.

It is not the Unity build. What the two share, and what they don't:

| Part | Source | Shared with the iPhone game |
|---|---|---|
| Flight model, controls, cameras, flight display, weapons, targets and enemy fighters, world, effects, session, saves; the campaign, its flights, and the clock of every page | `Assets/BlackHorizon/Scripts/` compiled to WebAssembly | yes, the same C# files |
| The screenplay | `Assets/BlackHorizon/Data/Story/*.txt` | yes |
| Shading: light, sky, clouds, terrain, sea, aircraft, colour grading | `Assets/BlackHorizon/Shaders/Library/*.hlsl` | yes, the same files |
| Words in English and Spanish | `Assets/BlackHorizon/Data/Text/texts.json` | yes |
| Models, textures, sounds, faces, films | `Assets/BlackHorizon/Art/`, `Assets/BlackHorizon/Audio/`, repacked by `pack_models.py` and `build.py` | yes, some of them in other file formats |
| Drawing order, buffers, reflections, shadows, bloom | `web/renderer.js` (WebGL2) | no, the iPhone game uses Unity's URP |
| Menus and the pages of the story | `web/index.html`, `web/main.js`, `web/story.js`, `web/style.css` | no, the iPhone game uses UI Toolkit |

## Build and run

Needs Python 3.10+ with `numpy` and `pillow`, `ffmpeg`, and the .NET 10 SDK with the WebAssembly tools (`dotnet workload install wasm-tools`).

```
python3 preview/build.py                       # everything, into preview/dist
python3 -m http.server 8000 -d preview/dist    # then open http://localhost:8000
```

`build.py web`, `art`, `films` and `runtime` rebuild one part each. The page part takes no time; the runtime compiles C# ahead of time and takes a minute or more. A web server is needed because browsers do not load WebAssembly from a file path.

`node preview/check.js` then plays it on three sizes of phone in a browser without a window, with real touches on the buttons the game draws: pause,
the joystick pointed up to the right and let go, cannon with one thumb while the other steers, a bomb by a tap, one aimed through the view of the ground
and one cancelled, its mark pushed against the fence, flares, a missile when its button turns green, a fighter, the whole guided flight from the menu to
the card of the landing, the settings of steering, display and level, the sound on something that calls itself an iPhone, and the story: its
book, its first flight, faces and films, room for every answer and for everything that is said in flight, a flight that is lost and begins again,
and going on another day. It takes about a minute and needs Playwright with its Chromium.

## Files

- `host/Bridge.cs`: the only C# made for the page. Passes numbers in and out of `FlightSession`; holds no rules of the game.
- `web/story.js`: the pages of the story and its book. `web/portrait.js`: a face that speaks and blinks. `web/films.js`: the films behind the words.
- `web/keeper.js`: keeps progress in the browser and, on claude.ai, in the account of whoever plays (the page declares `db` and `user` for that).
- `web/main.js`: screens, saving, frame loop. `web/game.js`: calls into the core. `web/fingers.js`: fingers and mouse. `web/input.js`: keyboard, gamepad, tilt. `web/sound.js`: sound. `web/texts.js`: the words.
- `web/shaders.js`: a short prelude of macros that lets GLSL ES 3.00 compile the shared HLSL library, and one entry point per material.
- `web/renderer.js`, `web/gl.js`, `web/assets.js`: the renderer and its loaders.

## Controls

Touch: joystick on the left, throttle, weapons, brake and gear on the right; a finger in the rest of the view looks around. The rest depends on the steering chosen in Settings. The mouse works like one finger. Keyboard: arrows or WASD steer, Q and E rudder, Shift and Z throttle, Space brakes, G landing gear, C view, R recentre the tilt, Esc pause, F cannon, V missile, X bomb (hold it to aim, C cancels), T flares. Any standard gamepad also works.

Tilt needs a motion sensor and, on iPhone, a page the browser trusts (https) and the permission it asks for.

## Limits

- Opened anywhere but on claude.ai, or without signing in, progress is kept only in the browser, which may delete it after some days.
- Measured only with software rendering in Chromium. Speed on real phones and graphics cards is not measured yet; the picture quality adapts itself to the frame rate.
- The sounds and the music are synthesised placeholders. They were checked by their spectra, not by ear.
- Everything together is about 85 MB. Faces, films and the music of the story are fetched one by one when it needs them, so the game begins long before.
- An iPhone that is switched to silent mutes the sound of web pages, except in headphones. `web/sound.js` asks to be treated like music, which is not muted. That has not been heard on a real iPhone yet.
