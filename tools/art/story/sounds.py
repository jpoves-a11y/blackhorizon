"""
What is to be heard in the films. The sounds themselves are made by tools/audio/build_scenes.py and lie in
Assets/BlackHorizon/Audio/Story; `films.py pack` writes this table into Films.json, and both front ends play it.

AIR     the place: a loop for as long as the film is to be seen. Where it has no name, whatever was to be heard before goes on
SOUNDS  (second, name) or (second, name, loudness). A moment that lies in the part that goes round is heard in every round
"""

AIR = {
    "AirKitchen": "kitchen kitchenday kitchendawn corner cornerday cornerdawn matchbox plate jam mercer cake thermos flask salting kessler glasses black fighters doorway "
                  "letter oneplate twoplates saltbread forks asleep stew ladle eleven sock darned nails halves chair freezer",
    "AirCellar": "laundry laundrydawn laundrysock candle photos standing lock",
    "AirWasher": "washing drum blankets",
    "AirHut": "hut",
    "AirStove": "hutnight",
    "AirTower": "tower towerday radar radarours lightsback sign",
    "AirRain": "towerstorm broom",
    "AirCabin": "thumb hands twenty",
    "AirWind": "empty brush scarecrow crow tin key mercy meadow meadownight meadowdark meadowlit arrival arrived car bag note aside seventh",
    "AirMotor": "midnight",
    "AirProjector": "footage",
    "AirSea": "left crumbs four match matchbeard quay",
    "AirConcert": "radio",
    "AirChatter": "phone",
    "AirFire": "burning",
    "": "watch printer towercandle",                     # a tower in which nothing hums
}

SOUNDS = {
    "matchbox": [(.7, "BoxOpen"), (4.4, "BoxClose")],
    "radar": [(.6, "Signal", .5), (4.1, "Signal", .5), (5.0, "Vanished")],
    "radarours": [(.6, "Signal", .5), (4.1, "Signal", .5), (5.0, "Vanished")],
    "plate": [(1.9, "PlateDown")],
    "cake": [(.5, "Switch")],
    "empty": [(.1, "Unscrew")],
    "broom": [(.5, "Sweep"), (2.5, "Sweep")],
    "salting": [(0, "Salting")],
    "sign": [(2.55, "Pen"), (5.2, "Paper", .6)],
    "brush": [(0, "Brush")],
    "kessler": [(2.1, "Fork", .4)],
    "letter": [(.5, "Paper", .5), (1.5, "Paper")],
    "oneplate": [(.85, "PlateDown")],
    "twoplates": [(3.55, "PlateOnPlate")],
    "scarecrow": [(3.9, "Wings", .8), (8.4, "Caw", .6), (8.9, "Caw", .5)],
    "crow": [(1.7, "Wings", .8), (4.55, "Frightened"), (4.95, "Wings")],
    "forks": [(1.0, "Fork"), (1.55, "Fork", .85), (2.1, "Fork", .95), (2.75, "Fork", .8)],
    "asleep": [(0, "Snore", .8)],
    "stew": [(1.12, "Drop"), (3.12, "Drop"), (5.12, "Drop")],
    "ladle": [(.3, "LadleFlies"), (1.7, "Splat", .7), (2.35, "Splat", .6), (4.25, "LadleLands")],
    "eleven": [(.55, "Paper"), (2.75, "Knock"), (4.25, "Knock")],
    "nails": [(1.0, "NailOut"), (1.55, "Paper")],
    "key": [(3.36, "KeyDrop")],
    "halves": [(1.35, "KeyClick")],
    "crumbs": [(1.3, "Wipe"), (3.5, "Wipe", .8)],
    "match": [(.9, "Strike"), (2.28, "MatchLit")],
    "matchbeard": [(.9, "Strike"), (2.28, "MatchLit")],
    "mercy": [(.7, "Awake")],
    "lock": [(1.1, "KeyClick"), (2.04, "LockTurn")],
    "chair": [(1.0, "ChairOut")],
    "arrival": [(3.75, "Goats", .8)],
    "car": [(1.85, "CarStops")],
    "bag": [(1.02, "BagDown")],
    "note": [(6.45, "Paper")],
    "freezer": [(1.1, "FishMoves")],
    "watch": [(0, "Tries")],
    "twenty": [(0, "Tries"), (2.95, "Ticks")],
    "printer": [(0, "Prints"), (2.75, "Switch"), (3.2, "MatchLit", .6)],
    "lightsback": [(.25, "Switch", .8), (1.6, "Switch", .4), (2.95, "Switch", .25)],
    "seventh": [(1.2, "RollsIn"), (8.3, "Drop", .5), (10.3, "Drop", .5)],
    "aside": [(.5, "Sweep"), (2.5, "Sweep"), (4.0, "RollsIn"), (11.1, "Drop", .5), (13.1, "Drop", .5)],
}


def heard(name, seconds):
    """What Films.json says about one film."""
    air = [a for a, films in AIR.items() if name in films.split()]
    if len(air) != 1:
        raise SystemExit(f"{name} is in {len(air)} places at once: {air}")
    sounds = [dict(at=at, name=sound, loud=(*loud, 1.0)[0]) for at, sound, *loud in SOUNDS.get(name, [])]
    if any(not 0 <= s["at"] < seconds for s in sounds):
        raise SystemExit(f"{name}: a sound lies outside the film")
    return dict(air=air[0], sounds=sounds)
