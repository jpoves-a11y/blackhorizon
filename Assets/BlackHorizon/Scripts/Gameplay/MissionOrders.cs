using System;
using System.Collections.Generic;
using System.Globalization;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Story;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    /// <summary>What the buttons for the weapons do in a flight of the story.</summary>
    public enum WeaponMode
    {
        Free,
        /// <summary>There are no buttons.</summary>
        Off,
        /// <summary>There are buttons, and somebody has forbidden to use them.</summary>
        Locked,
        /// <summary>Under the wings hang parcels instead of bombs.</summary>
        Parcels,
    }

    // The orders that a screenplay gives, word by word.
    public sealed partial class Mission
    {
        /// <summary>What has been switched on and off. It stays like that until somebody changes it.</summary>
        private struct Stage
        {
            public WeaponMode weapons;
            /// <summary>One bit for every <see cref="LampGroup"/> that is dark.</summary>
            public uint dark;
            /// <summary>There is nothing on the glass.</summary>
            public bool blind;
            /// <summary>The engine is silent.</summary>
            public bool glide;
            /// <summary>Whoever flies higher than this above the ground is seen, metres. 0: nobody looks.</summary>
            public double hide;

            public static Stage Usual => new Stage { dark = LampGroups.Usual };
        }

        private static readonly Dictionary<string, CombatModel> Models = new Dictionary<string, CombatModel>(StringComparer.Ordinal)
        {
            { "kestrel", CombatModel.Kestrel }, { "korshun", CombatModel.Fighter }, { "wraith", CombatModel.Wraith }, { "drover", CombatModel.Drover },
            { "drone", CombatModel.Drone }, { "raft", CombatModel.Raft }, { "ferry", CombatModel.Ferry }, { "vesper", CombatModel.Vesper },
            { "strip", CombatModel.Strip }, { "twins", CombatModel.Twins },
            { "boat", CombatModel.Boat }, { "radar", CombatModel.Radar }, { "launcher", CombatModel.Launcher }, { "depot", CombatModel.Depot },
        };

        private Stage _stage = Stage.Usual;
        private FlightPlan _plan;
        private double _darkGoal;
        private double _darkSpeed = 1;
        private double _seen;
        private bool _seenOnce;
        private double _clock = -1;
        /// <summary>What the arrow points at besides the task: somebody of the cast, or a place.</summary>
        private string _marked;

        /// <summary>The control that the hint is about.</summary>
        public WidgetId Pointed { get; private set; }
        /// <summary>There is nothing on the glass: no symbols and no numbers.</summary>
        public bool Blind => _stage.blind;
        public bool Gliding => _stage.glide;
        public WeaponMode Weapons => _stage.weapons;

        private static bool IsPlan(string[] words) => words[0] == "sky" || words[0] == "start" || words[0] == "targets";

        // What has to be known before the flight can be laid out.
        private void Plan(string[] words)
        {
            switch (words[0])
            {
                case "sky":
                    _plan.hour = Number(words, 1, 10);
                    _plan.weather = words.Length > 2 && Enum.TryParse(words[2], true, out WeatherKind weather) ? weather : WeatherKind.Clear;
                    break;
                case "targets":
                    _plan.targets = true;
                    break;
                case "start" when words.Length > 1 && words[1] == "runway":
                    _plan.start = StartPoint.Runway;
                    break;
                case "start" when words.Length > 1 && words[1] == "approach":
                    _plan.start = StartPoint.Approach;
                    break;
                default:
                    // start PLACE heading km/h
                    _plan.placed = true;
                    _plan.position = At(words[1]);
                    _plan.heading = Number(words, 2, 270) * SimMath.Deg2Rad;
                    _plan.speed = Number(words, 3, 700) / 3.6;
                    _plan.fuel = 0.7;
                    break;
            }
        }

        private void Order(Course course, string[] words, string at)
        {
            string who = words.Length > 1 ? words[1] : "";
            int member = Cast.Find(who);
            switch (words[0])
            {
                case "wait":
                    course.waits = Watches(words, 1);
                    break;
                case "task":
                    _task = Watches(words, 1);
                    _taskDone = false;
                    _marked = null;
                    break;
                case "mark":
                    _marked = who == "none" ? "" : who;
                    break;
                case "map":
                    // For the page before the flight, see Campaign.Chart.
                    for (int i = who == "by" ? 2 : 1; i < words.Length; i++)
                    {
                        if (_teller.Play.Where(words[i]) == null)
                        {
                            throw new FormatException($"there is no place \"{words[i]}\"");
                        }
                    }

                    break;
                case "point":
                    Pointed = Enum.TryParse(who, true, out WidgetId control) ? control : WidgetId.None;
                    break;
                case "checkpoint":
                    if (!_session.Lost && !_session.Aircraft.Telemetry.weightOnWheels)
                    {
                        Remember(inFlight: true);
                    }

                    break;
                case "fade":
                    _darkGoal = who == "out" ? 1 : 0;
                    _darkSpeed = 1 / Math.Max(0.05, Number(words, 2, 1));
                    break;
                case "cut":
                    Dark = _darkGoal = 1;
                    Storyteller.Go(_main.strand, _flight.To);
                    _main.waits = null;
                    _main.says = _main.choice = _main.meets = null;
                    course.over = true;
                    _main.over = true;
                    _courses.RemoveAll(c => c != course);
                    break;
                case "clock":
                    _clock = who == "off" ? -1 : Number(words, 1, 60);
                    break;
                case "hide":
                    _stage.hide = who == "off" ? 0 : Number(words, 1, 300);
                    _seen = 0;
                    _seenOnce = false;
                    break;
                case "alarm":
                    if (Battle != null)
                    {
                        Battle.FalseAlarm = Number(words, 1, 6);
                    }

                    break;
                case "forget":
                    _events.Clear();
                    break;
                case "flash":
                    _session.Raise(SessionCue.Photo);
                    break;
                case "boom":
                    _session.Combat?.Explode(member >= 0 ? Cast[member].Deck : At(who), Number(words, 2, 1.6));
                    break;
                case "burn":
                {
                    int fire = _session.Trails.Combat?.Kindle(member >= 0 ? Cast[member].Deck : At(who), Number(words, 2, 1), Number(words, 3, 60)) ?? 0;
                    if (member >= 0)
                    {
                        Cast.Member(member).fire = fire;
                    }

                    break;
                }
                case "wreck":
                    if (Battle != null && Battle.Targets.Nearest(At(who)) is int target && target >= 0)
                    {
                        Battle.Targets.Hit(target, double.MaxValue);
                        _session.Combat.Explode(Battle.Targets[target].Middle, Number(words, 2, 2.6));
                    }

                    break;
                case "mend":
                    _session.Mend();
                    break;
                case "home":
                    Battle?.Fighters.SendHome();
                    break;
                case "weapons":
                    _stage.weapons = who == "off" ? WeaponMode.Off : who == "locked" ? WeaponMode.Locked : who == "parcels" ? WeaponMode.Parcels : WeaponMode.Free;
                    Apply();
                    break;
                case "engine":
                    _stage.glide = who == "off";
                    Apply();
                    break;
                case "display":
                    _stage.blind = who == "off";
                    break;
                case "lamps":
                    Switch(words);
                    Apply();
                    break;
                case "lights":
                    Lights(words, at);
                    break;
                case "add":
                    Add(words, at);
                    break;
                case "enemies":
                case "ace":
                    Send(words);
                    break;
                case "calm":
                    Calm(who, at);
                    break;
                case "drones":
                    // drones 4 from PLACE to PLACE|somebody km/h
                    Errand(words);
                    break;
                case "ghosts":
                    Ghosts(words);
                    break;
                default:
                    if (member < 0)
                    {
                        throw new FormatException($"{at}: nobody knows what \"{string.Join(" ", words)}\" means in a flight, or nobody is there with that name");
                    }

                    Order(member, words);
                    break;
            }
        }

        // For one of the cast: the verb, the name, and the rest.
        private void Order(int index, string[] words)
        {
            ref CastMember m = ref Cast.Member(index);
            switch (words[0])
            {
                case "route":
                    // route somebody km/h PLACE PLACE
                    Cast.Send(index, Places(words, 3), Number(words, 2, 600) / 3.6, 0);
                    break;
                case "lead":
                    // lead somebody metres PLACE PLACE
                    Cast.Send(index, Places(words, 3), 170, Number(words, 2, 260));
                    break;
                case "beside":
                    Cast.Order(index, CastOrder.Beside);
                    m.mate = words[2] == "you" ? -1 : Cast.Find(words[2]);
                    m.beside = Offset(words, 3);
                    break;
                case "circle":
                    Cast.Order(index, CastOrder.Circle);
                    m.middle = At(words[2]);
                    m.radius = Number(words, 3, 1000);
                    m.pace = Number(words, 4, 430) / 3.6;
                    break;
                case "fight":
                    Cast.Order(index, CastOrder.Fight);
                    m.mate = -1;
                    m.beside = words.Length > 2 ? Offset(words, 2) : new Vec3d(-160, m.beside.y < 0 ? -190 : 190, 40);
                    break;
                case "land": Cast.Order(index, CastOrder.Land); break;
                case "leave": Cast.Order(index, CastOrder.Leave); break;
                case "still": Cast.Order(index, CastOrder.Still); break;
                case "down":
                    m.health = 0;
                    Cast.Order(index, CastOrder.Fall);
                    break;
                case "gone": m.there = false; break;
                case "smoke": m.smoke = Number(words, 2, 0.6); break;
                case "hurt": Cast.Hurt(index, Number(words, 2, 0.3)); break;
                case "heal":
                    m.health = 1;
                    m.smoke = 0;
                    break;
                case "guard":
                    m.guarded = true;
                    m.ward = FreeWard();
                    if (m.ward > 0)
                    {
                        // Opponents may be sent after it at once.
                        Battle.Wards[m.ward - 1] = new Ward { there = m.there && m.health > 0, position = m.position, velocity = m.velocity };
                    }

                    break;
                case "unguard":
                    m.guarded = false;
                    Release(m.ward);
                    m.ward = 0;
                    break;
                case "named": m.named = words.Length < 3 || words[2] != "off"; break;
                case "hostile":
                    // Somebody who flew beside the player a moment ago is one of the opponents now.
                    Battle?.SendAt(m.position, m.heading, m.speed, Look(m.model), Value(words, "tough", 1), Value(words, "gives", 0), m.id);
                    m.there = false;
                    break;
                default:
                    throw new FormatException($"nobody can do \"{words[0]}\"");
            }
        }

        // add somebody MODEL at PLACE [heading degrees] [km/h] | add somebody MODEL on PLACE [heading] (as high as the place says: a deck)
        // add somebody MODEL beside you|other a,r,u
        private void Add(string[] words, string where)
        {
            string id = words[1];
            if (!Models.TryGetValue(words[2], out CombatModel model))
            {
                throw new FormatException($"{where}: there is no model \"{words[2]}\"");
            }

            Company you = Company();
            bool beside = words[3] == "beside";
            Vec3d place = beside ? you.position : At(words[4]);
            double heading = beside ? you.heading : Number(words, 5, 0) * SimMath.Deg2Rad, speed = beside ? you.velocity.Magnitude : Number(words, 6, 0) / 3.6;
            int index = Cast.Add(id, _teller.Play.Who(id), model, place, heading, speed);
            if (index < 0)
            {
                throw new FormatException($"{where}: the stage is full");
            }

            ref CastMember m = ref Cast.Member(index);
            if (beside)
            {
                m.order = CastOrder.Beside;
                m.mate = words[4] == "you" ? -1 : Cast.Find(words[4]);
                m.beside = Offset(words, 5);
                Vec3d at = m.mate < 0 ? you.position : Cast[m.mate].position, going = m.mate < 0 ? you.velocity : Cast[m.mate].velocity;
                m.heading = m.mate < 0 ? you.heading : Cast[m.mate].heading;
                double c = Math.Cos(m.heading), s = Math.Sin(m.heading);
                m.position = at + new Vec3d(c * m.beside.x - s * m.beside.y, s * m.beside.x + c * m.beside.y, -m.beside.z);
                m.velocity = going;
                m.speed = going.Magnitude;
                return;
            }

            if (speed > 0)
            {
                m.pace = speed;
                m.order = CastOrder.Circle;
                m.middle = place;
                m.radius = m.Heavy ? 1600 : 1100;
            }
            else if (words[3] != "on")
            {
                m.position.z = m.Swims || CombatModels.InTheSea(model) ? 0 : -Math.Max(0, _session.Ground.Elevation(place.x, place.y));
            }
        }

        // calm somebody: an opponent with a name stops fighting. From now on it is one of the cast, and nobody has seen it change.
        private void Calm(string name, string where)
        {
            int foe = Named(name);
            if (foe < 0)
            {
                // It has flown off in the meantime: it comes back.
                Add(new[] { "add", name, "wraith", "beside", "you", "240,170,30" }, where);
                return;
            }

            Fighter f = Battle.Fighters[foe];
            CombatModel model = f.look == FighterLook.Wraith ? CombatModel.Wraith : f.look == FighterLook.Kestrel ? CombatModel.Kestrel : CombatModel.Fighter;
            Battle.Fighters.Turn(foe, FighterMood.Gone);
            int index = Cast.Add(name, _teller.Play.Who(name), model, f.position, f.heading, f.speed);
            if (index < 0)
            {
                throw new FormatException($"{where}: the stage is full");
            }

            ref CastMember m = ref Cast.Member(index);
            m.bank = f.bank;
            m.climb = f.climb;
            m.pace = f.speed;
            m.order = CastOrder.Circle;
            m.middle = f.position;
            m.radius = 1100;
        }

        // enemies 2 [korshun|wraith|kestrel] [tough 1.5] [ahead|behind] [at somebody] [gives 0.3] [harmless], and "ace name ..." for one with a name
        private void Send(string[] words)
        {
            if (Battle == null)
            {
                return;
            }

            bool ace = words[0] == "ace";
            FighterLook look = Has(words, "wraith") ? FighterLook.Wraith : Has(words, "kestrel") ? FighterLook.Kestrel : FighterLook.Korshun;
            string prey = After(words, "at");
            int ward = prey == null ? 0 : Cast[Cast.Find(prey)].ward;
            Battle.Send(ace ? 1 : (int)Number(words, 1, 1), look, Value(words, "tough", 1), !Has(words, "behind"), ward, Value(words, "gives", 0),
                Has(words, "harmless"), ace ? words[1] : null);
        }

        private void Errand(string[] words)
        {
            string to = After(words, "to") ?? "";
            int whom = Cast.Find(to);
            double speed = words.Length > 6 ? Number(words, 6, 320) / 3.6 : 90;
            Battle?.SendOnErrand((int)Number(words, 1, 2), FighterLook.Drone, 0.32, At(After(words, "from")), whom >= 0 ? Cast[whom].position : At(to), speed,
                whom >= 0 ? to : null);
        }

        // ghosts 6 around PLACE metres | ghosts off
        private void Ghosts(string[] words)
        {
            if (words[1] == "off")
            {
                for (int i = 0; i < MissionCast.Most; i++)
                {
                    Cast.Member(i).there &= !Cast[i].ghost;
                }

                return;
            }

            int count = (int)Number(words, 1, 4);
            Vec3d middle = At(words[3]);
            double radius = Number(words, 4, 5000);
            for (int i = 0; i < count; i++)
            {
                double a = (i + 0.35) * 2 * Math.PI / count, r = radius * (0.55 + 0.45 * ((i * 7 + 3) % 5) / 4.0);
                int index = Cast.Add("ghost" + (i + 1), null, CombatModel.Fighter, middle + new Vec3d(Math.Cos(a) * r, Math.Sin(a) * r, -40 * (i % 3)), a + 0.5 * Math.PI, 160);
                if (index < 0)
                {
                    return;
                }

                ref CastMember m = ref Cast.Member(index);
                m.ghost = true;
                m.order = CastOrder.Circle;
                m.middle = middle;
                m.radius = r;
                m.pace = 150 + 12 * (i % 4);
            }
        }

        private void Switch(string[] words)
        {
            bool off = words[1] == "off";
            for (int i = 2; i < words.Length; i++)
            {
                uint bits = 0;
                if (words[i] == "all")
                {
                    bits = LampGroups.All & ~LampGroups.Usual;
                }
                else if (Enum.TryParse(words[i], true, out LampGroup group))
                {
                    bits = 1u << (int)group;
                }
                else
                {
                    throw new FormatException($"there are no lamps called \"{words[i]}\"");
                }

                _stage.dark = off ? _stage.dark | bits : _stage.dark & ~bits;
            }
        }

        // lights off|on|bright all|somebody…: what they carry on their wings and tails, and a searchlight besides.
        private void Lights(string[] words, string at)
        {
            for (int i = 2; i < words.Length; i++)
            {
                int index = Cast.Find(words[i]);
                if (index < 0 && words[i] != "all")
                {
                    throw new FormatException($"{at}: there is nobody called \"{words[i]}\" who could have lights");
                }

                for (int k = index < 0 ? 0 : index; k < (index < 0 ? MissionCast.Most : index + 1); k++)
                {
                    ref CastMember m = ref Cast.Member(k);
                    m.bright = words[1] == "bright";
                    m.dark = words[1] == "off" || m.bright && m.dark;
                }
            }
        }

        // Tells everybody else what this flight has switched on and off.
        private void Apply()
        {
            bool story = State != MissionState.None;
            Battle battle = Battle;
            if (battle != null)
            {
                // Without buttons there are still a keyboard and a controller.
                battle.Locked = story && (_stage.weapons == WeaponMode.Locked || _stage.weapons == WeaponMode.Off);
                battle.Parcels = story && _stage.weapons == WeaponMode.Parcels;
                _session.Controls.Touch.Armed = !story || _stage.weapons != WeaponMode.Off;
            }

            _session.Controls.Gliding = story && _stage.glide;
            _session.LampGroups.Dark = story ? _stage.dark : Stage.Usual.dark;
        }

        private int FreeWard()
        {
            for (int i = 0; Battle != null && i < Battle.MostWards; i++)
            {
                bool taken = false;
                for (int k = 0; k < MissionCast.Most; k++)
                {
                    taken |= Cast[k].there && Cast[k].ward == i + 1;
                }

                if (!taken)
                {
                    Battle.Wards[i] = default;
                    return i + 1;
                }
            }

            return 0;
        }

        private void Release(int ward)
        {
            if (Battle != null && ward > 0)
            {
                Battle.Wards[ward - 1] = default;
            }
        }

        private static FighterLook Look(CombatModel model)
            => model == CombatModel.Wraith ? FighterLook.Wraith : model == CombatModel.Kestrel ? FighterLook.Kestrel
                : model == CombatModel.Drone ? FighterLook.Drone : FighterLook.Korshun;

        // ---- Words -------------------------------------------------------------------------------------------------------------------

        private Vec3d[] Places(string[] words, int from)
        {
            var places = new Vec3d[Math.Max(1, words.Length - from)];
            for (int i = 0; i < places.Length; i++)
            {
                places[i] = At(words[from + i]);
            }

            return places;
        }

        /// <summary>
        /// A place of the screenplay, somebody of the cast, "you", or numbers: east, north and height. "tom+300,-500,200" is 300 m east, 500 m
        /// south and 200 m above that place. "voss^3000,500,200" is 3000 m ahead of her, 500 m to her right and 200 m higher.
        /// </summary>
        private Vec3d At(string word)
        {
            if (Beside(word, out string near, out Vec3d off))
            {
                Vec3d from = At(near);
                if (word[near.Length] == '+')
                {
                    return from + new Vec3d(off.y, off.x, -off.z);
                }

                double course = near == "you" ? Company().heading : Cast.Find(near) >= 0 ? Cast[Cast.Find(near)].heading : 0;
                double c = Math.Cos(course), s = Math.Sin(course);
                return from + new Vec3d(c * off.x - s * off.y, s * off.x + c * off.y, -off.z);
            }

            if (word == "you")
            {
                return _session.Position;
            }

            Place place = _teller.Play.Where(word);
            if (place != null)
            {
                return new Vec3d(place.North, place.East, -place.Height);
            }

            int member = Cast.Find(word);
            if (member >= 0)
            {
                return Cast[member].position;
            }

            Vec3d at = Three(word);
            return new Vec3d(at.y, at.x, -at.z);
        }

        /// <summary>What stands on either side of a "+" or a "^". A flight may look at such a place in every frame, so it is only taken apart once.</summary>
        private bool Beside(string word, out string near, out Vec3d off)
        {
            if (!_beside.TryGetValue(word, out KeyValuePair<string, Vec3d> parts))
            {
                int plus = word.IndexOfAny(Counts);
                parts = plus > 0 ? new KeyValuePair<string, Vec3d>(word.Substring(0, plus), Three(word.Substring(plus + 1))) : default;
                _beside[word] = parts;
            }

            near = parts.Key;
            off = parts.Value;
            return near != null;
        }

        private static readonly char[] Counts = { '+', '^' };
        private readonly Dictionary<string, KeyValuePair<string, Vec3d>> _beside = new Dictionary<string, KeyValuePair<string, Vec3d>>(StringComparer.Ordinal);

        private static Vec3d Offset(string[] words, int index) => words.Length > index ? Three(words[index]) : new Vec3d(-25, 45, 0);

        private static Vec3d Three(string word)
        {
            if (!ScreenplayReader.Numbers(word, out double[] n) || n.Length < 2)
            {
                throw new FormatException($"there is no place called \"{word}\"");
            }

            return new Vec3d(n[0], n[1], n.Length > 2 ? n[2] : 0);
        }

        private static double Number(string[] words, int index, double otherwise)
            => words.Length > index && double.TryParse(words[index], NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : otherwise;

        private static bool Has(string[] words, string word) => Array.IndexOf(words, word) >= 0;

        private static string After(string[] words, string word)
        {
            int i = Array.IndexOf(words, word);
            return i >= 0 && i + 1 < words.Length ? words[i + 1] : null;
        }

        private static double Value(string[] words, string word, double otherwise)
        {
            int i = Array.IndexOf(words, word);
            return i >= 0 ? Number(words, i + 1, otherwise) : otherwise;
        }
    }
}
