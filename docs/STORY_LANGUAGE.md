# How the story is written

The whole story mode is in `Assets/BlackHorizon/Data/Story`: text files that look like a screenplay. Who is who, every line that is said, every
decision, every flight and every ending stands there, and nowhere in the code. What the people know and why a scene is there is in
[NARRATIVE_BIBLE.md](NARRATIVE_BIBLE.md); this document explains the words.

The files are read by `ScreenplayReader`, told by `Storyteller`, turned into pages by `Campaign` and flown by `Mission`. The same classes run in
Unity, in the browser preview and in the tests. Mistakes do not stop the reader: it notes each of them with file and line.

```text
chapter nobody 1 2                      a chapter: its name, its act, its number
title: Not One Suitcase                 a line of text, and below it the same in Spanish
= Ni una maleta
when: 4 March 2034. 36 days left.
= 4 de marzo de 2034. Quedan 36 días.
sofar: The 117 has disappeared.         one sentence for whoever has been away for a week
= El 117 ha desaparecido.

scene laundry                           a place to come back to: the game saves here
look laundry 8.1 afterRain              the view, the hour and the weather behind everything
music calm
where: The laundry of the base
= El lavadero de la base
picture laundry                         a film, if there is one for this moment
_: Ruth switches on the washing machine. There is nothing in it.
= Ruth pone la lavadora. Dentro no hay nada.
ruth, hard: With this noise nobody can hear us.
= Con este ruido no nos oye nadie.
```

## 1. The rules for every line

- One line is one step. Empty lines and lines that begin with `//` are for whoever writes.
- **Every text has its Spanish line right below it**, beginning with `=`. A single `==` means: the same in both languages.
- `word: text` shows a text. `word and more words` does something.
- Between the word and the colon there may be a face, how it is said, and a condition, in this order:
  `voss, sad (very quietly | en voz muy baja) [trust.voss > 20]: I know.`
  - **Faces** are `calm` (whoever is calm needs none), `warm`, `hard`, `sad` and `wide`, which is surprise, fright or delight. The portrait has one for
    each.
  - **How it is said** is shown in small letters, for what cannot be seen on a face. It needs both languages, with `|` between them.
  - **A condition** in square brackets: without it the line is left out.
- A name in braces is filled in: `{you.call}` is the word that the list `you.call` has for the value of this fact, `{lives}` is the number itself.

## 2. What the story remembers

A fact is a name with a whole number: `iris.gone`, `trust.mercer`, `lives`. What nobody has written down is 0. Facts are never declared.

| | |
| --- | --- |
| `set iris.gone = 1` | Writes it down. Also `+=` and `-=`, and the name of another fact instead of a number |
| `trust.*`, `respect.*` | Stay between -100 and 100. The player reads them in words, never as a number |
| `proof.NAME` | Is set by `learn NAME` |
| `know.*` | What the player has heard in passing, for a line much later |
| `told.*`, `met.*`, `was.*` | The game itself writes down here which reports, people and consequences have been shown, for the book |

**Conditions** ask about facts: `if trust.mercer >= 10 and not iris.gone or lives > 100`. A name alone asks whether it is anything but 0. `not` stands
before one name, `and` binds more tightly than `or`. The signs are `=`, `!=`, `<`, `<=`, `>` and `>=`.

## 3. Blocks that stand for themselves

They are in `00_people.txt` and `01_places.txt`, and every one but the last two closes with `end`.

| Block | What is in it |
| --- | --- |
| `person NAME` | `side` aeris, varkos, spectre or civitas. `trust` and the fact that says how much. `face` and the name of a picture, several with conditions, or `none`; without this line the picture has the name of the person. `name:` (the whole name, for the picture that stands still and for the book), `call:` (the short name that stands over everything this person says, on the page and on the display; at most twelve letters), `role:`, `says:` (the sentence under the picture that stands still) and any number of `about:` lines, which fill the page in the book as the story goes on |
| `proof NAME` | `name:`, `text:` and, for as long as the player does not have it, `missing:` |
| `ending NAME` | `name:`, `text:` and, until it has been seen, `hint:` |
| `list FACT` | Words for the values of a fact, from 0 on, each in a line that begins with `- ` |
| `place NAME east,north,height` | In metres from the middle of the runway, and above the sea, not above the ground. A line `name:` below it is shown when the arrow points there |
| `shot NAME east,north,height east,north,height degrees drift` | A view: from where, to where, how wide, and how fast it wanders. One more number makes it lighter than the eye would see it, for pictures of the night |

## 4. Chapters and scenes

`chapter NAME act number` begins a chapter, `side NAME act` one that can be refused. Then follow `title:`, `when:` and one `sofar:` line or several with
conditions. Everything up to the next chapter belongs to it.

| Word | What happens |
| --- | --- |
| `scene NAME` | A place to come back to, and to jump to. The stage is empty. The campaign is saved here |
| `where: …` | The line in the corner that says where we are |
| `look VIEW hour weather` | The landscape behind the page, drawn by the game itself. Clears the film. Weather is `clear`, `breezy`, `afterrain` or `storm`. `dark` behind it is a place without power: no lamp burns, no window is lit |
| `picture FILM` | A film behind the people who talk, or without them, see below. `picture off` goes back to the landscape |
| `watch FILM` | A film that fills a page of its own, without any words |
| `music calm`, `dark`, `sad`, `hope` or `off` | Goes on until it is changed |
| `sound NAME` | Once |
| `_: …` | The narrator |
| `NAME: …` | Somebody speaks. Whoever speaks for the first time comes in; there is room for two |
| `card: …` | Big letters on black |
| `title` | The title of the chapter, at the moment where it belongs |
| `meet NAME` | The picture stands still: the whole name, what this person does, one sentence. Once for everybody who matters |
| `learn PROOF` | A proof, on a page of its own |
| `choice` | A decision, see below |
| `if CONDITION` … `else` … `end` | `else` may be left out |
| `goto NAME` | To a scene of this chapter, or to `chapter/scene` |
| `visit CHAPTER then SCENE` | Opens a chapter in between and comes back to this scene afterwards |
| `flight NAME` … `end` | A flight, see section 6 |
| `changed: …` | What the decision has changed. Small, for a moment, and for good in the book |
| `report: …` | What the player knows at the end of a chapter. All of them together are the last page of it |
| `after NAME, face [condition]: …` | What became of somebody. A page with one picture and one sentence |
| `finish ENDING` | The end of the story |

**Films** are drawn by `tools/art/story/films.py`. A film with `stage` in `Films.json` is a place, and the people who talk stand in front of it; every other
one is shown alone, with the words below. It stays until the next `look`, `picture` or `watch`.

### Decisions

```text
choice 20                                            the seconds there are for it; without a number there is no hurry
ask: One contact. It does not answer.
= Un contacto. No contesta.
> Go and look.                                       an answer
= Ve a mirar.
~ If it is a bomber, it will be over the town in two minutes.    what hangs on it, shown before one decides
= Si es un bombardero, estará sobre el pueblo en dos minutos.
set silent.saved = 1                                 whatever follows from it, as many lines as it takes
> [trust.iris >= 10] "Iris, you go."                 an answer that not everybody has
= «Iris, ve tú.»
locked: She has never flown alone in the dark.       why it cannot be taken. Without this line nobody sees that it exists
= Nunca ha volado sola a oscuras.
> Fire.                                              the last answer is open to everybody: it is also the one for those who say nothing
= Dispara.
end
```

## 5. Limits

`ScreenplayTests` measures every text in both languages. A goal has at most 46 letters, a hint 96, a line on the radio 125, a line in a scene 260,
an answer 100 (in flight 60), a report 190, a short name 12. Every name that can appear on the display has to be made of letters that its font has.

## 6. Flights

Between `flight NAME` and `end` the same words work, except `scene`, `picture`, `watch` and `flight`. Whoever speaks is on the radio, and `_:` is a thought.
A flight goes down its lines, and stops only where it waits.

**Before `fly`** stands what has to be known beforehand:

| Word | What it means |
| --- | --- |
| `sky hour weather` | |
| `start runway`, `start approach`, `start PLACE heading km/h` | On the ground, before landing, or in the air |
| `targets` | The targets of the free flight are there |
| `map PLACE PLACE …` | Beside the briefing a map shows the way: from the base to these places. `map by PLACE …` if the flight begins elsewhere |
| `brief: …` | What the player is told. Lines that somebody says before `fly` are on this page, too |
| `fly` | From here on it is flown |

**What there is to do**

| Word | What it means |
| --- | --- |
| `goal: …`, `hint: …`, `extra: …` | What the player reads at the top, how it is done, and what else would be nice. A new goal clears the hint |
| `task CONDITION` | What the goal asks for. The arrow points there, and the bar shows how much of it is done |
| `wait CONDITION` | The flight goes on below this line as soon as it holds. `wait 5` is five seconds, `wait done` until the task is done |
| `on CONDITION` … `end` | A block that runs beside the flight, once, as soon as it holds. `forget` takes back all that have not begun |
| `mark NAME` | The arrow also points at somebody or at a place. `mark none` |
| `point CONTROL` | Draws the eye to a button: `throttle`, `brake`, `gear`, `cannon`, `missile`, `bomb`, `flares`, `none` |
| `clock SECONDS` | Counts down. `clock off` |
| `checkpoint` | Whoever fails begins again here |
| `fail: …` | It is over, and this is why |
| `cut` | It ends at once, in black |
| `fade out SECONDS`, `fade in SECONDS` | |
| `look …`, `look back` | The camera leaves the aircraft for a few lines, see below |

**Conditions of a flight.** `task`, `wait` and `on` are followed by one of these, or by several with `or` between them. Distances are in metres.

| | |
| --- | --- |
| `reach PLACE 700`, `near SOMEBODY 600`, `far SOMEBODY 4000` | Closer or further away than this |
| `stay SOMEBODY 20 700` | For twenty seconds altogether within 700 m |
| `behind SOMEBODY 1.5 1000` | For so long behind them, and so close |
| `search SOMEBODY 500` | Like `near`, without an arrow: one hears a signal that beeps faster the closer one is |
| `photo PLACE 500` | Close enough for a picture, which is taken by itself |
| `drop PLACE 160 1` | So many parcels have landed so close to it |
| `airborne`, `landed`, `stopped`, `gear up`, `gear down`, `brake`, `low METRES`, `high METRES` | The player's own aircraft |
| `clear` | No opponent is left |
| `down 2`, `quits 2`, `leaks 1` | So many opponents have been shot down, have given up, or have got through to what they were sent for |
| `destroyed 3`, `wrecked PLACE` | So many targets, or the one at this place |
| `worn NAME 0.5` | An opponent with a name has only this share of its strength left |
| `arrived SOMEBODY`, `gone SOMEBODY`, `lost SOMEBODY`, `hurt SOMEBODY 0.5` | One of the cast has got to the end of its way, has left, is down, or is damaged to this share |
| `vanished` | The player has looked at a ghost from close by, and it is not there any more |
| `shot`, `locked` | The player has fired; the player has tried to fire although it was forbidden |
| `seen` | The player has been noticed, see `hide` |
| `time` | The clock has run out |
| `fact NAME` | A fact holds |
| `done` | The task is done |

**What the camera shows.** From the cockpit one does not see everything that matters. So the camera may leave the aircraft for a few lines, and `look back`
brings it home. The aircraft flies on by itself meanwhile, nobody harms it, clocks stand still, and the glass is empty. Three to twelve seconds are enough.

| Word | What is to be seen |
| --- | --- |
| `look VIEW` | One of the views from `01_places.txt`, between black bars like in the cinema |
| `look photo VIEW` | The same as a photograph with a white edge. Nothing moves in it |
| `look along SOMEBODY ahead,right,up` | The camera flies beside one of the cast, or `you`, and looks at them. The width of the view in degrees and the light may follow |
| `look past SOMEBODY at SOMEBODY` | The camera looks over the shoulder of the first one at the second, however far away that is. Degrees and light may follow |

Between `look` and `look back` there are only lines, `music`, `sound`, `set`, `wait` with a number of seconds, and what one is supposed to see: `boom`, `burn`,
`smoke`, `lights`, `lamps`, `gone` and the like. Nobody is told to do anything there. A test measures how long each of them takes in both languages, and another
one looks for earth and trees in front of every view.

**The stage**

| Word | What it means |
| --- | --- |
| `weapons free`, `weapons locked`, `weapons off`, `weapons parcels` | The buttons work; they are there and somebody has forbidden them; there are none; parcels instead of bombs |
| `engine off`, `engine on` | It is silent, and one glides |
| `display off`, `display on` | Nothing on the glass |
| `lamps off GROUP …`, `lamps on GROUP …` | `field`, `houses`, `tom`, `widow`, `drunk`, `mercy`, `cars`, `vesper`, or `all` |
| `hide METRES` | Whoever flies higher than this above the ground for a few seconds is seen. `hide off` |
| `alarm SECONDS` | The display shows a missile that is not there. `alarm 0` |
| `flash`, `boom PLACE size`, `wreck PLACE` | A photograph; an explosion, at a place or at somebody; the target at this place is destroyed |
| `burn PLACE size seconds` | A fire. On somebody who moves it goes along, and on a ship it burns on the deck |
| `mend` | The player's aircraft is whole again |
| `home` | All opponents turn round |

**The cast.** Everybody who takes part without being an opponent. There is room for fourteen, and a way has at most eight stops.

| Word | What it means |
| --- | --- |
| `add NAME MODEL at PLACE heading km/h` | Comes in, and flies in circles until told otherwise. Without a speed it stands, drives or swims |
| `add NAME MODEL on PLACE heading` | Stands as high as the place says, on a deck for example |
| `add NAME MODEL beside SOMEBODY ahead,right,up` | In formation with `you` or somebody else |
| `route NAME km/h PLACE PLACE …` | Flies, drives or swims this way |
| `lead NAME METRES PLACE PLACE …` | The same, but stays so far ahead of the player |
| `beside NAME SOMEBODY ahead,right,up` | |
| `circle NAME PLACE radius km/h` | |
| `fight NAME ahead,right,up` | Helps against the opponents and comes back to the player's side |
| `land NAME`, `leave NAME`, `still NAME`, `down NAME`, `gone NAME` | Lands at Calder, flies away, stops, goes down, is not there any more |
| `smoke NAME 0.6`, `hurt NAME 0.3`, `heal NAME` | |
| `lights off NAME …`, `lights on NAME …`, `lights bright NAME …` | The lights of their aircraft, or of `all`. `bright` is a searchlight, which is seen from very far away; after `lights off` it is the only one |
| `guard NAME`, `unguard NAME` | Opponents may go for it, and a bar shows how it is |
| `named NAME`, `named NAME off` | Whether its name is shown |
| `hostile NAME tough 1 gives 0` | Becomes an opponent, with its name |

The models are `kestrel`, `korshun`, `wraith`, `drover`, `drone`, `raft`, `ferry`, `boat`, `vesper`, `strip`, `twins`, `radar`, `launcher` and `depot`.
`strip` is the airfield on piles at the end of the fjord, with its doors shut, and `twins` is what stands on it in the morning: the doors open, and the
same aircraft twice. Nobody flies through a ferry, a platform or an airfield: what the big models are made of is listed in `Gameplay/CastWalls.cs`.

**Opponents**

| Word | What it means |
| --- | --- |
| `enemies 2 MODEL` | Followed by any of `tough 1.5` (so much harder to bring down), `ahead` or `behind`, `at SOMEBODY` (goes for one of the cast that is guarded), `gives 0.3` (gives up at this share of its strength) and `harmless` |
| `ace NAME MODEL …` | One with a name. The same words |
| `calm NAME` | Stops fighting, and belongs to the cast from now on |
| `drones 4 from PLACE to PLACE km/h` | Fly past the player and dive at something, or at somebody |
| `ghosts 8 around PLACE radius` | Aircraft that are only on the screen. They vanish when somebody looks. `ghosts off` |

**Places** are names of places, names of the cast, `you`, or numbers: `east,north,height`. `tom+300,-500,200` is 300 m east, 500 m south and 200 m above
Old Tom. `voss^3000,500,200` is 3,000 m ahead of her, 500 m to her right and 200 m higher.

## 7. After a change

1. `dotnet test tools/dotnet/Tests` reads everything, walks through the story with random answers in both languages, carries out every order of every
   flight and flies all of them from the first line to the last. Whatever does not fit is reported with file and line.
2. A new `picture` or `watch` needs a film: `tools/art/story/films.py`. Until there is one the page shows the landscape. `FilmTests` names it.
3. `preview/build.py web films` brings all of it into the browser preview.

The campaign is saved at every `scene` and after every flight. What has been decided since the last of them is asked again.
