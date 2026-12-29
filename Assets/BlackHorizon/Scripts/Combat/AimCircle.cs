using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The circle around the flight path marker. It picks the target ahead, on the ground or in the air, says whether that one is
    /// inside, and fills the ring that a missile needs. Below the aircraft it keeps the mark on which a bomb would land.
    /// </summary>
    public sealed class AimCircle
    {
        /// <summary>A target this many circles away from the middle is already marked, so that the player knows where to go.</summary>
        private const double Marked = 2.6;
        /// <summary>The picked one stays picked until another is closer to the middle by this share of the circle.</summary>
        private const double Loyalty = 0.35;
        /// <summary>A fighter counts as this much closer to the middle: it can shoot back, and it does not wait.</summary>
        private const double FighterFirst = 0.3;
        /// <summary>The ring empties this many times faster than it fills.</summary>
        private const double Emptying = 2;
        /// <summary>Metres. More than any distance.</summary>
        private const double Always = 1e6;
        /// <summary>No mark below this height, metres: a bomb needs a little room.</summary>
        private const double LowestDrop = 25;

        private readonly WeaponsConfig _config;
        private readonly FoeList _foes;
        private readonly IGroundModel _ground;

        /// <summary>The target that the game has picked, or -1. A place in <see cref="FoeList"/>, like all others here.</summary>
        public int Target { get; private set; } = -1;
        public double Distance { get; private set; }
        /// <summary>How far it is from the middle of the circle: 0 in the middle, 1 at the rim.</summary>
        public double Off { get; private set; }
        /// <summary>It is inside the circle and no hill is in the way.</summary>
        public bool Inside { get; private set; }
        public bool CannonReaches => Inside && Distance < _config.cannon.reach;
        /// <summary>0..1, how full the ring is.</summary>
        public double Ring { get; private set; }
        public bool Full => Ring >= 1;
        /// <summary>The nearest fighter that wants to fight, or else the nearest target that still stands, wherever it is, or -1.</summary>
        public int Nearest { get; private set; } = -1;

        /// <summary>Where a bomb would land, how long it would take, and the target it would land on, or -1.</summary>
        public bool HasMark { get; private set; }
        public Vec3d Mark { get; private set; }
        public double MarkSeconds { get; private set; }
        public int MarkOn { get; private set; } = -1;

        public AimCircle(WeaponsConfig config, FoeList foes, IGroundModel ground)
        {
            _config = config;
            _foes = foes;
            _ground = ground;
        }

        public void Reset()
        {
            Target = Nearest = MarkOn = -1;
            Inside = HasMark = false;
            Ring = 0;
        }

        /// <summary>A missile has used up the ring.</summary>
        public void EmptyRing() => Ring = 0;

        /// <param name="ahead">Where the aircraft is going, a direction of length 1.</param>
        /// <param name="expected">Damage that is already on its way to each target. One that will not survive it needs no more.</param>
        public void Update(in PlayerState player, in Vec3d ahead, double[] expected, bool missiles, bool bombs, double dt)
        {
            Pick(player, ahead, expected);
            bool fills = missiles && Inside && expected[Target] < _foes.Health(Target)
                && Distance < (_foes.InTheAir(Target) ? _config.fighters.ringReach : _config.missile.reach);
            Ring = SimMath.Clamp01(Ring + (fills ? dt : -Emptying * dt) / _config.missile.fillSeconds);
            PlaceMark(player, bombs);
        }

        private void Pick(in PlayerState player, in Vec3d ahead, double[] expected)
        {
            int before = Target, best = -1;
            double least = double.MaxValue, nearest = double.MaxValue;
            // With a fighter ahead, a target on the ground counts only inside the circle.
            double ground = FighterAhead(player, ahead) ? 1 : Marked;
            Nearest = -1;
            for (int i = 0; i < _foes.Count; i++)
            {
                if (!_foes.Stands(i))
                {
                    continue;
                }

                Vec3d to = _foes.Middle(i) - player.position;
                double distance = to.Magnitude;
                bool fighter = _foes.InTheAir(i), fights = fighter && _foes.Air[_foes.Fighter(i)].mood != FighterMood.Leaving;
                if (distance - (fights ? Always : 0) < nearest)
                {
                    nearest = distance - (fights ? Always : 0);
                    Nearest = i;
                }

                double off = FromMiddle(to, ahead);
                if (!player.flying || distance > _config.aim.reach || off > (fighter ? Marked : ground))
                {
                    continue;
                }

                // Of two that are equally far from the middle the closer one counts, and one that is as good as gone counts last.
                double cost = off + distance / _config.aim.reach - (i == before ? Loyalty : 0) - (fights ? FighterFirst : 0)
                    + (expected[i] >= _foes.Health(i) ? 2 : 0);
                if (cost < least && Visible(player.position, _foes.Top(i)))
                {
                    least = cost;
                    best = i;
                    Distance = distance;
                    Off = off;
                    Inside = off < 1;
                }
            }

            Target = best;
            Inside &= best >= 0;
            if (best != before)
            {
                Ring = 0;
            }
        }

        private bool FighterAhead(in PlayerState player, in Vec3d ahead)
        {
            for (int i = 0; i < _foes.Air.Count; i++)
            {
                Vec3d to = _foes.Air[i].position - player.position;
                if (_foes.Air[i].Flies && _foes.Air[i].mood != FighterMood.Leaving && to.Magnitude < _config.aim.reach && FromMiddle(to, ahead) < Marked)
                {
                    return true;
                }
            }

            return false;
        }

        // 0 in the middle of the circle, 1 at its rim.
        private double FromMiddle(in Vec3d to, in Vec3d ahead)
            => Math.Acos(SimMath.Clamp(Vec3d.Dot(to, ahead) / Math.Max(to.Magnitude, 1), -1, 1)) / (_config.aim.circleDeg * SimMath.Deg2Rad);

        /// <summary>Whether no hill hides a place.</summary>
        public bool Visible(in Vec3d eye, in Vec3d place)
        {
            const int Looks = 14;
            for (int i = 1; i < Looks; i++)
            {
                Vec3d p = Vec3d.Lerp(eye, place, (double)i / Looks);
                if (-p.z < _ground.Elevation(p.x, p.y))
                {
                    return false;
                }
            }

            return true;
        }

        // The mark runs ahead of the aircraft by as much as the drop takes. The ground is looked up where it lands.
        private void PlaceMark(in PlayerState player, bool bombs)
        {
            HasMark = bombs && player.flying && player.height > LowestDrop;
            MarkOn = -1;
            if (!HasMark)
            {
                return;
            }

            double down = 100 / (_config.bomb.fallSeconds * _config.bomb.fallSeconds), sinking = player.velocity.z;
            Vec3d mark = player.position, thrown = player.velocity + player.velocity.Normalized * _config.bomb.ahead;
            double seconds = 0, floor = _ground.Elevation(mark.x, mark.y);
            for (int i = 0; i < 4; i++)
            {
                double height = Math.Max(1, -player.position.z - floor);
                seconds = (Math.Sqrt(sinking * sinking + 4 * down * height) - sinking) / (2 * down);
                mark = player.position + thrown * seconds;
                floor = _ground.Elevation(mark.x, mark.y);
            }

            mark.z = -floor;
            double closest = _config.bomb.magnet;
            for (int i = 0; i < _foes.Ground.Count; i++)
            {
                double dn = _foes.Ground[i].position.x - mark.x, de = _foes.Ground[i].position.y - mark.y, away = Math.Sqrt(dn * dn + de * de);
                if (!_foes.Ground[i].destroyed && away < closest)
                {
                    closest = away;
                    MarkOn = i;
                }
            }

            Mark = MarkOn >= 0 ? _foes.Ground[MarkOn].position : mark;
            MarkSeconds = seconds;
        }
    }
}
