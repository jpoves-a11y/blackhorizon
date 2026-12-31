using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>Somebody whom the opponents may be after instead of the player, such as a transport.</summary>
    public struct Ward
    {
        public bool there;
        public Vec3d position;
        public Vec3d velocity;
        /// <summary>Hits since whoever looks after it has asked last.</summary>
        public int hits;
    }

    /// <summary>
    /// What a story asks of the fight: nobody comes unless it sends them, and it says how many, how tough and after whom. An opponent that is
    /// after a transport circles around it, and every few seconds that the player leaves it alone there count as a hit.
    /// </summary>
    public sealed partial class Battle
    {
        public const int MostWards = 4;
        /// <summary>So close to the one it is after it does harm, metres, and it takes so many seconds for every hit.</summary>
        private const double RaidNear = 1500;
        private const double RaidSeconds = 5;
        /// <summary>Two on the same errand fly this far apart, metres, and arrive this close to their place.</summary>
        private const double ErrandApart = 85;
        private const double ErrandDone = 90;
        private const double ErrandHigh = 60;

        /// <summary>No waves by themselves.</summary>
        public bool Scripted { get; set; }
        public Ward[] Wards { get; } = new Ward[MostWards];
        /// <summary>Seconds until a missile arrives that only exists on the displays, or 0.</summary>
        public double FalseAlarm { get; set; }
        /// <summary>Somebody has forbidden to shoot. Flares are allowed.</summary>
        public bool Locked { get; set; }
        /// <summary>Parcels instead of bombs. They hurt nobody.</summary>
        public bool Parcels { get; set; }

        /// <summary>Sends some of them at once.</summary>
        /// <param name="tough">Times the health that the level of difficulty gives them.</param>
        /// <param name="ahead">They come from ahead and not from behind.</param>
        /// <param name="chases">0 for the player, or one of <see cref="Wards"/>, counted from 1.</param>
        /// <param name="givesUp">The share of its health with which each flies home, or 0.</param>
        /// <param name="harmless">They only want to stay behind the player.</param>
        /// <returns>How many there was room for.</returns>
        public int Send(int count, FighterLook look, double tough, bool ahead, int chases = 0, double givesUp = 0, bool harmless = false, string name = null)
        {
            Vec3d at = _player.position, way = _along;
            double pace = Math.Max(140, _player.velocity.Magnitude);
            if (chases > 0)
            {
                at = Wards[chases - 1].position;
                way = Flat(Wards[chases - 1].velocity);
                pace = Math.Max(140, Wards[chases - 1].velocity.Magnitude);
            }

            WaveConfig rules = Config.waves;
            double course = Math.Atan2(way.y, way.x) + (ahead ? Math.PI : 0);
            int side = _dice.NextDouble() < 0.5 ? -1 : 1, came = 0;
            Vec3d from = at + way * (ahead ? rules.far : -rules.near);
            for (int i = 0; i < count; i++)
            {
                int place = Fighters.Free();
                Vec3d start = from + new Vec3d(-way.y, way.x, 0) * ((i - 0.5 * (count - 1)) * Apart);
                start.z = Math.Max(at.z, -Config.fighters.highest) + _dice.Range(-110, 50) - 45 * i;
                if (place < 0 || !Fighters.Add(start, course, ahead ? pace : 1.8 * pace, i % 2 == 0 ? side : -side, tough * _level.tough, tame: false,
                    Config.fighters.ahead + 110 * i, eager: !ahead && _level.wits > 0 && _dice.NextDouble() < _level.wits))
                {
                    break;
                }

                ref Fighter f = ref Fighters.Special(place);
                f.look = look;
                f.chases = chases;
                f.givesUp = givesUp;
                f.harmless = harmless;
                f.name = name;
                came++;
            }

            Announce(from, came);
            return came;
        }

        /// <summary>One of them begins where somebody else has just been.</summary>
        public void SendAt(in Vec3d position, double heading, double speed, FighterLook look, double tough, double givesUp, string name)
        {
            int place = Fighters.Free();
            if (place >= 0 && Fighters.Add(position, heading, speed, 1, tough * _level.tough, tame: false, Config.fighters.ahead))
            {
                ref Fighter f = ref Fighters.Special(place);
                f.look = look;
                f.givesUp = givesUp;
                f.name = name;
                Announce(position, 1);
            }
        }

        /// <summary>Sends some that only want to get to a place. They are slow, and one short burst is enough for each.</summary>
        /// <param name="speed">Metres per second.</param>
        /// <param name="whom">Goes along with the news when one of them has arrived.</param>
        public int SendOnErrand(int count, FighterLook look, double tough, in Vec3d from, in Vec3d to, double speed, string whom = null)
        {
            Vec3d way = Flat(to - from), right = new Vec3d(-way.y, way.x, 0);
            int came = 0;
            for (int i = 0; i < count; i++)
            {
                int place = Fighters.Free();
                Vec3d aside = right * ((i - 0.5 * (count - 1)) * ErrandApart) + way * (-0.6 * ErrandApart * (i % 2));
                if (place < 0 || !Fighters.Add(from + aside, Math.Atan2(way.y, way.x), speed, 1, tough, tame: true, speed))
                {
                    break;
                }

                ref Fighter f = ref Fighters.Special(place);
                f.look = look;
                f.name = whom;
                f.place = to + aside * 0.4 + new Vec3d(0, 0, -ErrandHigh);
                Fighters.Turn(place, FighterMood.Errand);
                came++;
            }

            Announce(from, came);
            return came;
        }

        /// <summary>Whomever they are on their way to has moved.</summary>
        public void Guide(string whom, in Vec3d to)
        {
            for (int i = 0; i < FighterSet.Most; i++)
            {
                if (Fighters[i].mood == FighterMood.Errand && Fighters[i].name == whom)
                {
                    Fighters.Special(i).place = to + new Vec3d(0, 0, -ErrandHigh);
                }
            }
        }

        private void Announce(in Vec3d from, int came)
        {
            if (came > 0)
            {
                _shotDown = Fighters.Flying == came ? 0 : _shotDown;
                _waveAge = 1e-3;
                _news = 0;
                _quiet = LookAround * _level.rest;
                Raise(BattleEventKind.FightersComing, from, Weapon.Cannon, -1, came);
            }
        }

        /// <summary>Somebody helps the player: a burst from there at one of the fighters.</summary>
        public void Assist(int index, in Vec3d from, double damage)
        {
            if (!Fighters[index].Flies)
            {
                return;
            }

            int foe = Foes.OfFighter(index);
            for (int i = 0; i < 5; i++)
            {
                var beside = new Vec3d(_dice.Range(-3, 3), _dice.Range(-3, 3), _dice.Range(-3, 3));
                Vec3d to = Foes.Middle(foe) + beside, start = Vec3d.Lerp(from, to, 0.02 * i);
                Show(new Streak { from = start, to = to, seconds = Math.Max(0.05, Vec3d.Distance(start, to) / Config.cannon.pace), target = -1, beside = beside });
            }

            if (Fighters.Hit(index, damage))
            {
                Raise(BattleEventKind.FighterDestroyed, Foes.Middle(foe), Weapon.Cannon, foe);
                _shotDown++;
            }
            else
            {
                HadEnough(index);
            }
        }

        // In a story only the end of a wave has to be noticed.
        private void AskNobody(in PlayerState player, double dt)
        {
            FalseAlarm = Math.Max(0, FalseAlarm - dt);
            if (!player.flying)
            {
                Fighters.SendHome();
            }

            if (_waveAge > 0 && Fighters.Flying == 0)
            {
                _news = _shotDown > 0 && player.flying ? NewsAfter : 0;
                _waveAge = _shotDown = 0;
            }
        }

        private void HadEnough(int index)
        {
            Fighter f = Fighters[index];
            if (f.Flies && f.givesUp > 0 && f.health <= f.givesUp * f.whole && f.mood != FighterMood.Leaving)
            {
                ref Fighter one = ref Fighters.Special(index);
                one.chases = 0;
                Fighters.Turn(index, FighterMood.Leaving);
                Raise(BattleEventKind.GaveUp, f.position, Weapon.Cannon, Foes.OfFighter(index));
            }
        }

        // One frame of a fighter that is after the player, after somebody else, or on its way to a place.
        private bool FlyAfter(int index, in PlayerState player, bool watched, double dt)
        {
            ref Fighter f = ref Fighters.Special(index);
            Vec3d left = f.place - f.position;
            if (f.mood == FighterMood.Errand && left.x * left.x + left.y * left.y < ErrandDone * ErrandDone && Math.Abs(left.z) < 2 * ErrandDone)
            {
                Raise(BattleEventKind.Arrived, f.position, Weapon.Bomb, Foes.OfFighter(index));
                _events[Math.Max(0, EventCount - 1)].name = f.name;
                f.mood = FighterMood.Gone;
                return false;
            }

            if (f.chases == 0 || !Wards[f.chases - 1].there)
            {
                f.chases = 0;
                return Fighters.Fly(index, player, _ahead, _along, watched, _level, dt);
            }

            int ward = f.chases;
            ref readonly Ward w = ref Wards[ward - 1];
            var prey = new PlayerState { position = w.position, velocity = w.velocity, flying = true };
            Vec3d ahead = w.velocity.Magnitude > 1 ? w.velocity.Normalized : new Vec3d(1, 0, 0);
            bool stays = Fighters.Fly(index, prey, ahead, Flat(ahead), watched, _level, dt);
            f.raids += stays && !watched && f.mood == FighterMood.Roaming && Vec3d.Distance(f.position, w.position) < RaidNear ? dt : 0;
            if (f.raids > RaidSeconds * _level.rest)
            {
                f.raids = 0;
                Raid(index, ward);
            }

            return stays;
        }

        private void Raid(int index, int ward)
        {
            Vec3d from = Fighters[index].At(8, 0, 0.6);
            for (int i = 0; i < 8; i++)
            {
                var beside = new Vec3d(_dice.NextGaussian(), _dice.NextGaussian(), _dice.NextGaussian()) * 5;
                Vec3d to = Wards[ward - 1].position + beside, start = Vec3d.Lerp(from, to, 0.02 * i);
                Show(new Streak { from = start, to = to, seconds = Math.Max(0.1, Vec3d.Distance(start, to) / Config.cannon.pace), target = -1 });
            }

            Wards[ward - 1].hits++;
            Raise(BattleEventKind.WardHit, Wards[ward - 1].position, Weapon.Cannon, Foes.OfFighter(index), ward);
        }
    }
}
