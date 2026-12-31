using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>All targets of a flight: where they are, how much health they have left, and the boats on their circles.</summary>
    public sealed class TargetSet
    {
        /// <summary>A destroyed target is a heap this much lower, and a destroyed boat drifts to a stop in this time.</summary>
        private const double WreckHeight = 0.45;
        private const double Drifting = 6;
        /// <summary>Whatever stands on the ground also reaches into it, so that a slope leaves no gap.</summary>
        private const double Footing = 4;

        private readonly TargetConfig[] _configs;
        private readonly TargetSite[] _sites;
        private readonly GroundTarget[] _targets;
        private readonly double[] _round;

        /// <summary>A story may do without them. Takes effect with the next <see cref="Reset"/>.</summary>
        public bool Wanted { get; set; } = true;
        public int Count { get; private set; }
        public int Standing { get; private set; }
        public ref readonly GroundTarget this[int index] => ref _targets[index];

        public TargetConfig Config(int index) => _configs[index];

        /// <summary>Whether one that still stands is this close to a place, metres.</summary>
        public bool AnyWithin(in Vec3d place, double metres)
        {
            for (int i = 0; i < Count; i++)
            {
                if (!_targets[i].destroyed && Vec3d.Distance(_targets[i].position, place) < metres)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The one that is closest to a place, whether it still stands or not, or -1.</summary>
        public int Nearest(in Vec3d place)
        {
            int nearest = -1;
            double least = double.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                double away = Vec3d.Distance(_targets[i].position, place);
                if (away < least)
                {
                    least = away;
                    nearest = i;
                }
            }

            return nearest;
        }

        /// <summary>Goes up whenever one of them changes its shape.</summary>
        public int Revision { get; private set; }

        public TargetSet(WeaponsConfig config, TargetSite[] sites)
        {
            _sites = sites;
            _configs = Array.ConvertAll(sites, s => config.Target(s.kind));
            _targets = new GroundTarget[sites.Length];
            _round = new double[sites.Length];
            Count = sites.Length;
        }

        /// <summary>Everything stands again.</summary>
        public void Reset(IGroundModel ground)
        {
            Standing = Count = Wanted ? _targets.Length : 0;
            Revision++;
            for (int i = 0; i < Count; i++)
            {
                TargetSite site = _sites[i];
                TargetConfig config = _configs[i];
                _round[i] = site.headingDeg * SimMath.Deg2Rad;
                _targets[i] = new GroundTarget
                {
                    kind = site.kind,
                    position = new Vec3d(site.north, site.east, -ground.Elevation(site.north, site.east)),
                    heading = site.headingDeg * SimMath.Deg2Rad,
                    height = config.height,
                    health = config.health,
                    whole = config.health,
                };
                Drive(i, 0);
            }
        }

        public void Update(double dt)
        {
            for (int i = 0; i < Count; i++)
            {
                ref GroundTarget t = ref _targets[i];
                t.since += t.destroyed ? dt : 0;
                Drive(i, dt);
            }
        }

        private void Drive(int index, double dt)
        {
            TargetSite site = _sites[index];
            if (site.circle <= 0)
            {
                return;
            }

            ref GroundTarget t = ref _targets[index];
            double speed = _configs[index].speed * (t.destroyed ? Math.Max(0, 1 - t.since / Drifting) : 1);
            _round[index] += speed / site.circle * dt;
            double angle = _round[index];
            t.position.x = site.north + site.circle * Math.Cos(angle);
            t.position.y = site.east + site.circle * Math.Sin(angle);
            t.heading = angle + 0.5 * Math.PI;
        }

        /// <summary>Takes health from one of them. True when that was the end of it.</summary>
        public bool Hit(int index, double damage)
        {
            ref GroundTarget t = ref _targets[index];
            if (t.destroyed)
            {
                return false;
            }

            t.health -= damage;
            if (t.health > 0)
            {
                return false;
            }

            t.health = 0;
            t.destroyed = true;
            t.since = 0;
            Standing--;
            Revision++;
            return true;
        }

        /// <summary>Whether a radar still stands within this distance of a target.</summary>
        public bool RadarStands(int near, double within)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_targets[i].kind == TargetKind.Radar && !_targets[i].destroyed
                    && Vec3d.Distance(_targets[i].position, _targets[near].position) < within)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Adds what an aircraft could fly into around a place.</summary>
        public void Gather(double north, double east, double reach, ObstacleList into)
        {
            for (int i = 0; i < Count; i++)
            {
                ref readonly GroundTarget t = ref _targets[i];
                TargetConfig config = _configs[i];
                double dn = t.position.x - north, de = t.position.y - east, near = reach + 0.5 * (config.length + config.width);
                if (dn * dn + de * de > near * near)
                {
                    continue;
                }

                into.Add(new Obstacle
                {
                    kind = t.kind == TargetKind.Boat ? ObstacleKind.Ship : t.kind == TargetKind.Launcher ? ObstacleKind.Vehicle : ObstacleKind.Building,
                    north = t.position.x,
                    east = t.position.y,
                    bottom = -t.position.z - Footing,
                    top = -t.position.z + t.height * (t.destroyed ? WreckHeight : 1),
                    halfLength = 0.5 * config.length,
                    halfWidth = 0.5 * config.width,
                    cos = Math.Cos(t.heading),
                    sin = Math.Sin(t.heading),
                });
            }
        }
    }
}
