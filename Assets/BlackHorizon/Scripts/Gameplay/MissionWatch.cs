using System;
using System.Collections.Generic;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using BlackHorizon.Story;

namespace BlackHorizon.Gameplay
{
    // What a flight of the story waits for. "task", "wait" and "on" are all followed by the same words, and "or" between them.
    public sealed partial class Mission
    {
        /// <summary>One thing that may happen.</summary>
        private sealed class Watch
        {
            public string word;
            /// <summary>Somebody of the cast, a place, a fact or an opponent with a name.</summary>
            public string what;
            /// <summary>Metres, seconds, a share or a number of times.</summary>
            public double amount;
            public double radius;
            // How far it has got.
            public double clock;
            public int from;
            public bool begun;
        }

        private const double BrakeCounts = 0.45;
        private const double SignalFrom = 16000;

        private double _braked;
        private double _signal;
        private double _beep;
        private int _downs;
        private int _leaks;
        private int _quits;
        private int _lockedShots;
        private bool _shot;
        private readonly List<Vec3d> _landed = new List<Vec3d>();

        /// <summary>Every word that a flight can wait for, for the test that reads all screenplays.</summary>
        public static readonly string[] Conditions =
        {
            "done", "airborne", "landed", "stopped", "reach", "near", "far", "stay", "arrived", "clear", "down", "leaks", "quits", "lost", "hurt", "behind",
            "brake", "gear", "fact", "shot", "locked", "drop", "photo", "search", "seen", "worn", "time", "destroyed", "low", "high", "vanished", "gone",
            "wrecked",
        };

        private Watch[] Watches(string[] words, int from = 0)
        {
            var list = new List<Watch>();
            for (int i = from; i < words.Length; i++)
            {
                int end = Array.IndexOf(words, "or", i);
                end = end < 0 ? words.Length : end;
                list.Add(One(words, i, end));
                i = end;
            }

            return list.ToArray();
        }

        private static Watch One(string[] words, int from, int end)
        {
            var part = new string[end - from];
            Array.Copy(words, from, part, 0, part.Length);
            if (part.Length == 1 && Number(part, 0, -1) >= 0)
            {
                return new Watch { word = "seconds", amount = Number(part, 0, 0) };
            }

            var w = new Watch { word = part[0], what = part.Length > 1 ? part[1] : null };
            switch (w.word)
            {
                case "reach": w.radius = Number(part, 2, 700); break;
                case "near": w.radius = Number(part, 2, 600); break;
                case "far": w.radius = Number(part, 2, 4000); break;
                case "search": w.radius = Number(part, 2, 500); break;
                case "photo": w.radius = Number(part, 2, 500); break;
                case "drop":
                    w.radius = Number(part, 2, 160);
                    w.amount = Number(part, 3, 1);
                    break;
                case "stay":
                    w.amount = Number(part, 2, 20);
                    w.radius = Number(part, 3, 700);
                    break;
                case "behind":
                    w.amount = Number(part, 2, 1.5);
                    w.radius = Number(part, 3, 1000);
                    break;
                case "hurt":
                case "worn": w.amount = Number(part, 2, 0.5); break;
                case "low":
                case "high":
                case "down":
                case "leaks":
                case "quits":
                case "destroyed": w.amount = Number(part, 1, 1); break;
                default:
                    if (Array.IndexOf(Conditions, w.word) < 0)
                    {
                        throw new FormatException($"a flight cannot wait for \"{string.Join(" ", part)}\"");
                    }

                    break;
            }

            return w;
        }

        private bool Fulfilled(Watch[] watches, double dt)
        {
            bool any = false;
            foreach (Watch w in watches)
            {
                any |= Fulfilled(w, dt);
            }

            return any;
        }

        private bool Fulfilled(Watch w, double dt)
        {
            FlightTelemetry t = _session.Aircraft.Telemetry;
            if (!w.begun)
            {
                w.begun = true;
                w.from = w.word == "down" ? _downs : w.word == "leaks" ? _leaks : w.word == "quits" ? _quits : w.word == "destroyed" ? Destroyed
                    : w.word == "locked" ? _lockedShots : 0;
            }

            switch (w.word)
            {
                case "seconds":
                    w.clock += dt;
                    return w.clock >= w.amount;
                case "done": return _task == null || _taskDone;
                case "airborne": return !t.weightOnWheels && t.radarAltitudeFt > 130;
                case "landed": return t.weightOnWheels && t.groundSpeedKnots < 70 && t.groundSpeedKnots < 0.7 * Math.Max(1, _fastest);
                case "stopped": return t.weightOnWheels && t.groundSpeedKnots < 3 && _fastest > 60;
                case "reach":
                case "near": return Away(w) < w.radius;
                case "photo":
                    if (Away(w) < w.radius)
                    {
                        _session.Raise(SessionCue.Photo);
                        return true;
                    }

                    return false;
                case "search": return Away(w) < w.radius;
                case "far": return Away(w) > w.radius;
                case "stay":
                    w.clock += Away(w) < w.radius ? dt : 0;
                    return w.clock >= w.amount;
                case "arrived": return Is(w.what, out CastMember comes) && comes.arrived;
                case "gone": return !Is(w.what, out CastMember goes) || !goes.there;
                case "lost": return Is(w.what, out CastMember lost) && lost.health <= 0;
                case "hurt": return Is(w.what, out CastMember hurt) && hurt.health <= w.amount;
                case "behind":
                    w.clock = Behind(w) ? w.clock + dt : 0;
                    return w.clock >= w.amount;
                case "clear": return Battle == null || Battle.Fighters.Flying == 0;
                case "down": return _downs - w.from >= w.amount;
                case "leaks": return _leaks - w.from >= w.amount;
                case "quits": return _quits - w.from >= w.amount;
                case "destroyed": return Destroyed - w.from >= w.amount;
                case "wrecked": return Battle != null && Battle.Targets.Nearest(At(w.what)) is int target && target >= 0 && Battle.Targets[target].destroyed;
                case "worn": return Worn(w.what) <= w.amount;
                case "brake": return _braked > BrakeCounts;
                case "gear": return _session.Controls.GearDown == (w.what != "up");
                case "fact": return _teller.Facts.Is(w.what);
                case "shot": return _shot;
                case "locked": return _lockedShots > w.from;
                case "drop":
                    foreach (Vec3d at in _landed)
                    {
                        Vec3d off = at - Target(w.what);
                        w.clock += off.x * off.x + off.y * off.y < w.radius * w.radius ? 1 : 0;
                    }

                    return w.clock >= w.amount;
                case "seen": return _seenOnce;
                case "time": return _clock == 0;
                case "low": return t.radarAltitudeFt * SimMath.FeetToMetres < w.amount;
                case "high": return t.radarAltitudeFt * SimMath.FeetToMetres > w.amount;
                case "vanished": return Cast.Vanished >= 0;
                default: return false;
            }
        }

        private double _fastest;

        private int Destroyed => Battle == null ? 0 : Battle.Targets.Count - Battle.Targets.Standing;

        private bool Is(string id, out CastMember member)
        {
            int i = Cast.Find(id);
            member = i >= 0 ? Cast[i] : default;
            return i >= 0;
        }

        /// <summary>
        /// Where somebody or something is, whether it belongs to the cast, is a place or fights with a name. Somebody who has flown off counts as
        /// if they were here, so that no flight waits for them for ever.
        /// </summary>
        private Vec3d Target(string what)
        {
            int foe = Named(what);
            return foe >= 0 ? Battle.Fighters[foe].position
                : Cast.Find(what) < 0 && _teller.Play.Where(what) == null && _teller.Play.Who(what) != null ? _session.Position : At(what);
        }

        private int Named(string name)
        {
            for (int i = 0; Battle != null && i < FighterSet.Most; i++)
            {
                if (Battle.Fighters[i].There && Battle.Fighters[i].name == name)
                {
                    return i;
                }
            }

            return -1;
        }

        // Metres to a place on the ground, or to somebody in the air. Height does not count for a place.
        private double Away(Watch w)
        {
            Vec3d off = Target(w.what) - _session.Position;
            return _teller.Play.Where(w.what) != null ? Math.Sqrt(off.x * off.x + off.y * off.y) : off.Magnitude;
        }

        // Behind somebody's tail, and with the nose at them.
        private bool Behind(Watch w)
        {
            if (!Is(w.what, out CastMember m) || !m.there)
            {
                return false;
            }

            Vec3d to = m.position - _session.Position;
            double far = to.Magnitude;
            return far < w.radius && Vec3d.Dot(to, m.Forward) > 0.85 * far && Vec3d.Dot(to, _session.Attitude.Rotate(new Vec3d(1, 0, 0))) > 0.9 * far;
        }

        /// <summary>0..1, what is left of an opponent with a name. 0 for one that has gone.</summary>
        private double Worn(string name)
        {
            int foe = Named(name);
            return foe < 0 || !Battle.Fighters[foe].Flies || Battle.Fighters[foe].mood == FighterMood.Leaving ? 0 : Battle.Fighters[foe].Share;
        }

        // Clocks, bars and everything that has happened in the fight since the last frame.
        private void Measure(double dt)
        {
            FlightTelemetry t = _session.Aircraft.Telemetry;
            _fastest = Math.Max(_fastest, t.groundSpeedKnots);
            _braked = _session.Controls.Braking ? _braked + dt : 0;
            _clock = _clock > 0 ? Math.Max(0, _clock - dt) : _clock;
            if (_stage.hide > 0)
            {
                bool high = t.radarAltitudeFt * SimMath.FeetToMetres > _stage.hide && !t.weightOnWheels;
                _seen = SimMath.Clamp01(_seen + (high ? dt / NoticedAfter : -dt / ForgottenAfter));
                _seenOnce |= _seen >= 1;
            }

            _landed.Clear();
            Battle battle = Battle;
            if (battle != null)
            {
                battle.Mark.Wish = Wanted("drop") is Watch drop ? Target(drop.what) : (Vec3d?)null;
            }

            for (int i = 0; battle != null && i < battle.EventCount; i++)
            {
                Notice(battle.Event(i));
            }

            Seek(dt);
        }

        /// <summary>What the task asks for with this word, as long as it is not done, or nothing.</summary>
        private Watch Wanted(string word)
        {
            for (int i = 0; _task != null && !_taskDone && i < _task.Length; i++)
            {
                if (_task[i].word == word)
                {
                    return _task[i];
                }
            }

            return null;
        }

        private void Notice(in BattleEvent e)
        {
            Facts facts = _teller.Facts;
            switch (e.kind)
            {
                case BattleEventKind.CannonShot:
                case BattleEventKind.MissileAway:
                    _shot = true;
                    break;
                case BattleEventKind.Locked:
                    _lockedShots++;
                    break;
                case BattleEventKind.FighterDestroyed:
                    _downs++;
                    facts["flight.down"]++;
                    break;
                case BattleEventKind.GaveUp:
                    _quits++;
                    facts["flight.quits"]++;
                    break;
                case BattleEventKind.PlayerHit:
                    facts["flight.hits"]++;
                    break;
                case BattleEventKind.Arrived:
                    _leaks++;
                    facts["flight.leaks"]++;
                    _session.Combat.Explode(e.position, 1.6);
                    int whom = e.name == null ? -1 : Cast.Find(e.name);
                    if (whom >= 0)
                    {
                        Injure(whom, 0.3);
                    }

                    break;
                case BattleEventKind.WardHit:
                    for (int i = 0; i < MissionCast.Most; i++)
                    {
                        if (Cast[i].there && Cast[i].ward == e.score)
                        {
                            Injure(i, 0.085);
                        }
                    }

                    break;
                case BattleEventKind.Boom when e.weapon == Weapon.Bomb:
                    _landed.Add(e.position);
                    break;
            }
        }

        private void Injure(int index, double share)
        {
            if (Cast.Hurt(index, share) && !Cast[index].Swims && Cast[index].order != CastOrder.Still)
            {
                Cast.Order(index, CastOrder.Fall);
            }
        }

        // A signal that is looked for beeps faster and louder the closer one comes, and a little louder ahead than behind.
        private void Seek(double dt)
        {
            Watch search = Wanted("search");
            if (search == null)
            {
                _signal = 0;
                return;
            }

            Vec3d to = Target(search.what) - _session.Position;
            double far = Math.Max(1, to.Magnitude), ahead = Vec3d.Dot(to, _session.Attitude.Rotate(new Vec3d(1, 0, 0))) / far;
            _signal = SimMath.Clamp01((1 - far / SignalFrom) * (0.72 + 0.28 * ahead) + 0.06);
            _beep -= dt;
            if (_beep <= 0)
            {
                _beep = SimMath.Lerp(1.7, 0.16, _signal);
                _session.Raise(SessionCue.Signal, _signal);
            }
        }

        // ---- For the display -----------------------------------------------------------------------------------------------------------

        /// <summary>Filled by <see cref="LookAround"/>.</summary>
        internal CastSign[] Signs { get; } = new CastSign[MissionCast.Most + FighterSet.Most];

        /// <summary>Looks who is there, and returns how many signs that makes.</summary>
        internal int LookAround()
        {
            int n = 0;
            string marked = Goes();
            for (int i = 0; i < MissionCast.Most; i++)
            {
                ref readonly CastMember m = ref Cast[i];
                bool named = m.named && m.who != null;
                if (m.there && (m.ghost || (named || m.guarded) && m.health > 0))
                {
                    Signs[n++] = new CastSign
                    {
                        position = m.position + new Vec3d(0, 0, m.Heavy ? -6 : -2), name = named ? Text(m.who.Call ?? m.who.Name) : null, foe = m.ghost,
                        health = m.guarded ? m.health : -1, matters = m.guarded, marked = marked == m.id, heading = m.heading, ship = m.Swims,
                    };
                }
            }

            for (int i = 0; Battle != null && i < FighterSet.Most; i++)
            {
                ref readonly Fighter f = ref Battle.Fighters[i];
                Person who = f.Flies && f.name != null ? _teller.Play.Who(f.name) : null;
                if (who != null)
                {
                    Signs[n++] = new CastSign
                    {
                        position = f.position, name = Text(who.Call ?? who.Name), foe = true, health = -1, marked = marked == f.name, heading = f.heading,
                    };
                }
            }

            return n;
        }

        public GaugeKind Gauge => State != MissionState.Flying ? GaugeKind.None : _clock >= 0 ? GaugeKind.Clock : _seen > 0.02 ? GaugeKind.Seen
            : _signal > 0 ? GaugeKind.Signal : TaskShare(out _) ? GaugeKind.Task : GaugeKind.None;

        /// <summary>0..1, or the seconds that are left for <see cref="GaugeKind.Clock"/>.</summary>
        public double GaugeValue
        {
            get
            {
                switch (Gauge)
                {
                    case GaugeKind.Clock: return _clock;
                    case GaugeKind.Seen: return _seen;
                    case GaugeKind.Signal: return _signal;
                    case GaugeKind.Task: TaskShare(out double share); return share;
                    default: return 0;
                }
            }
        }

        public bool TaskDone => _taskDone;

        /// <summary>Whether the task asks for this, and where that is. For whatever has no place it is where the player is.</summary>
        public bool Asks(string word, out Vec3d at)
        {
            Watch w = State == MissionState.Flying ? Wanted(word) : null;
            at = w?.what != null && w.word != "fact" ? Target(w.what) : _session.Position;
            return w != null;
        }

        /// <summary>Metres above the ground below which nobody sees the player, or 0 where nobody looks.</summary>
        public double Hides => _stage.hide;

        private bool TaskShare(out double share)
        {
            share = 0;
            for (int i = 0; _task != null && !_taskDone && i < _task.Length; i++)
            {
                Watch w = _task[i];
                switch (w.word)
                {
                    case "stay":
                    case "drop" when w.amount > 1: share = SimMath.Clamp01(w.clock / w.amount); return true;
                    case "down" when w.amount > 1: share = SimMath.Clamp01((_downs - w.from) / w.amount); return true;
                    case "destroyed" when w.amount > 1: share = SimMath.Clamp01((Destroyed - w.from) / w.amount); return true;
                    case "worn": share = SimMath.Clamp01((1 - Worn(w.what)) / Math.Max(0.01, 1 - w.amount)); return true;
                }
            }

            return false;
        }

        /// <summary>Where the task is, or whoever the flight points at. False when there is nothing to fly to.</summary>
        public bool Marker(out Vec3d at, out string name)
        {
            at = default;
            name = "";
            string what = State == MissionState.Flying ? Goes() : null;
            if (what == Home)
            {
                at = _session.Runway.threshold - _session.Runway.direction * 60;
                return true;
            }

            if (string.IsNullOrEmpty(what))
            {
                return false;
            }

            Place place = _teller.Play.Where(what);
            Person person = _teller.Play.Who(what);
            at = Target(what);
            if (place != null)
            {
                // A little above the ground, so that the sign does not stick in it.
                at.z = Math.Min(at.z, -_session.Ground.Elevation(at.x, at.y) - 25);
            }

            name = place != null ? Text(place.Name) : person != null ? Text(person.Call ?? person.Name) : "";
            return true;
        }

        private const string Home = "home";

        // What the flight points at, what the task is about, or nothing.
        private string Goes()
        {
            string what = _marked;
            for (int i = 0; what == null && _task != null && !_taskDone && i < _task.Length; i++)
            {
                switch (_task[i].word)
                {
                    case "reach":
                    case "near":
                    case "stay":
                    case "drop":
                    case "photo":
                    case "wrecked":
                    case "behind": what = _task[i].what; break;
                    case "landed":
                    case "stopped": what = Home; break;
                }
            }

            return what;
        }
    }
}
