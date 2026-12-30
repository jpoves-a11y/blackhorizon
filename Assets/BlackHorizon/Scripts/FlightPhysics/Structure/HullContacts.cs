using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Where the airframe meets the ground, the sea, trees and buildings. A brush scratches, a blow breaks the part that was
    /// hit, and whatever breaks throws the aircraft off its path.
    /// </summary>
    internal sealed class HullContacts
    {
        /// <summary>Seconds between reports of one continuous scrape.</summary>
        private const double ScrapeInterval = 0.4;
        /// <summary>Points of one part that strike within this time, seconds, share one blow.</summary>
        private const double OneBlow = 0.5;
        /// <summary>Nothing wears away below this sliding speed, m/s, and at so much more it wears as <see cref="PartConfig.wear"/> says.</summary>
        private const double WearsFrom = 40;
        private const double WearSpeed = 70;
        /// <summary>Pushed deeper into the ground than this, metres, nothing holds.</summary>
        private const double DeepestHull = 2.2;
        private const double DeepestPart = 0.9;
        /// <summary>What a wing or the tail can lean on, newtons.</summary>
        private const double MostLean = 140000;
        /// <summary>Water carries, and holds back with the square of the speed.</summary>
        private const double WaterSpring = 120000;
        private const double WaterDamping = 26000;
        private const double WaterDrag = 20;
        /// <summary>
        /// What a part does to the rest while it is torn off, as a multiple of its own momentum: held fast by something solid,
        /// by branches, or by the ground it is dragged over.
        /// </summary>
        private const double HeldFast = 1.3;
        private const double HeldByLeaves = 0.6;
        private const double Dragged = 0.25;
        /// <summary>A wing springs back before it breaks: what the ground gives back, as a share of the way down it stopped.</summary>
        private const double SpringsBack = 0.5;
        /// <summary>What came off no longer holds the rest: its touch counts as this long ago, seconds.</summary>
        private const double LetGo = 0.25;
        /// <summary>Obstacles are looked up again after this many metres.</summary>
        private const double GatherEvery = 8;
        /// <summary>No point of the aircraft is further from its centre of gravity than this, metres.</summary>
        private const double HullReach = 9.5;
        /// <summary>Strength that a second among leaves takes from a wing at 100 m/s, and how hard they hold it back.</summary>
        private const double LeafWear = 3;
        private const double LeafDrag = 5;

        private readonly AircraftConfig _config;
        private readonly AirframeDamage _damage;
        private readonly Action<FlightEvent> _raise;
        private readonly AirframePart[] _owner;
        private readonly bool[] _touching;
        /// <summary>The hardest blow each part has taken from the ground since it was last clear of it, as a share of its strength.</summary>
        private readonly double[] _blow = new double[AirframeDamage.PartCount];
        private readonly ObstacleList _near = new ObstacleList();
        private Vec3d _gatheredAt;
        private bool _gathered;
        private uint _against;
        private double _sinceScrape;

        /// <summary>What a torn part did to the rest in this step: world axes, N s, and body axes about the centre of gravity, N m s.</summary>
        public Vec3d Impulse { get; private set; }
        public Vec3d AngularImpulse { get; private set; }
        /// <summary>Seconds since anything but a wheel touched something.</summary>
        public double SinceTouch { get; private set; }
        /// <summary>The airframe itself lies on something in this step.</summary>
        public bool Resting { get; private set; }
        public bool InWater { get; private set; }

        /// <summary>The blow that did the most recent damage.</summary>
        public CrashCause Cause { get; private set; }
        public double Severity { get; private set; }
        public string Point { get; private set; }

        public HullContacts(AircraftConfig config, AirframeDamage damage, Action<FlightEvent> raise)
        {
            _config = config;
            _damage = damage;
            _raise = raise;
            _touching = new bool[config.hullPoints.Length];
            _owner = new AirframePart[config.hullPoints.Length];
            for (int i = 0; i < _owner.Length; i++)
            {
                _owner[i] = AirframeDamage.Parse(config.hullPoints[i].part);
            }
        }

        public void Reset()
        {
            Array.Clear(_touching, 0, _touching.Length);
            Array.Clear(_blow, 0, _blow.Length);
            _gathered = false;
            _against = 0;
            _sinceScrape = ScrapeInterval;
            SinceTouch = 1000;
            Resting = InWater = false;
            Cause = CrashCause.None;
            Severity = 0;
            Point = null;
            Impulse = AngularImpulse = Vec3d.Zero;
        }

        public void Begin()
        {
            _sinceScrape += AircraftSimulation.StepSize;
            SinceTouch += AircraftSimulation.StepSize;
            if (SinceTouch > OneBlow)
            {
                Array.Clear(_blow, 0, _blow.Length);
            }

            Impulse = AngularImpulse = Vec3d.Zero;
            Resting = InWater = false;
        }

        /// <summary>The ground or the sea against every point of the hull that is still there.</summary>
        public void Ground(in RigidState body, in MassProperties mass, IGroundModel ground, bool gearCollapsed, ref Vec3d force, ref Vec3d moment)
        {
            for (int i = 0; i < _touching.Length && !_damage.Destroyed; i++)
            {
                ContactPointConfig point = _config.hullPoints[i];
                AirframePart part = _owner[i];
                Vec3d at = body.position + body.attitude.Rotate(point.position);
                if (!_damage.Has(part) || ground.Elevation(at.x, at.y) + at.z <= 0)
                {
                    _touching[i] = false;
                    continue;
                }

                ground.Sample(at.x, at.y, out GroundSample g);
                double depth = g.elevation + at.z;
                Vec3d velocity = body.velocity + body.attitude.Rotate(Vec3d.Cross(body.angularVelocity, point.position));
                double closing = -Vec3d.Dot(velocity, g.normal);
                Vec3d slide = velocity + g.normal * closing;
                double sliding = slide.Magnitude;
                bool water = g.surface == SurfaceKind.Water, hull = part == AirframePart.Fuselage;
                bool first = !_touching[i];
                _touching[i] = true;
                SinceTouch = 0;
                Resting = true;
                InWater |= water;

                PartConfig strength = _damage.Config(part);
                double loss = 0;
                if (first && closing > point.toleranceSpeed)
                {
                    double blow = (closing - point.toleranceSpeed) / Math.Max(0.5, strength.breakSpeed - point.toleranceSpeed);
                    ref double before = ref _blow[(int)part];
                    loss = Math.Max(0, blow - before);
                    before = Math.Max(before, blow);
                }

                if (!water && depth > (hull ? DeepestHull : DeepestPart))
                {
                    loss = 1;
                }

                double pace = Math.Max(0, sliding - WearsFrom) / WearSpeed;
                loss += strength.wear * Roughness(g.surface) * pace * pace * pace * AircraftSimulation.StepSize;
                if (hull)
                {
                    // The intake swallows what the belly digs up.
                    _damage.Hurt(AirframePart.Engine, (water ? 1.2 : 0.2) * AircraftSimulation.StepSize);
                }

                CrashCause cause = water ? CrashCause.Water : gearCollapsed ? CrashCause.GearCollapse : CrashCause.Terrain;
                Scrape(cause, Math.Max(closing, 0), point.name, at);

                Vec3d push;
                if (water)
                {
                    double load = Math.Max(0, WaterSpring * depth + WaterDamping * closing);
                    push = g.normal * load - slide * (WaterDrag * sliding * SimMath.Clamp01(depth / 0.5));
                }
                else
                {
                    double load = Math.Max(0, 900000 * depth + 60000 * closing);
                    load = hull ? load : Math.Min(load, MostLean);
                    push = g.normal * load - slide * (Scrub(g.surface) * load / Math.Max(sliding, 0.5));
                }

                Push(body, point.position, push, ref force, ref moment);
                if (Strike(body, part, loss, cause, Math.Max(closing, 0), point.name, at, slide * -Dragged))
                {
                    // It broke, but not before it had stopped its own way down. That is what lifts a low wing.
                    Vec3d up = body.attitude.InverseRotate(g.normal), lever = Vec3d.Cross(point.position, up);
                    double gives = 1 / mass.mass + Vec3d.Dot(lever, mass.AngularAcceleration(Vec3d.Zero, lever, 0));
                    double impulse = (1 + SpringsBack) * Math.Max(closing, 0) / gives;
                    Impulse += g.normal * impulse;
                    AngularImpulse += lever * impulse;
                }
            }
        }

        /// <summary>Everything that stands around against every part that is still there.</summary>
        public void Obstacles(in RigidState body, IObstacles obstacles, double gear, ref Vec3d force, ref Vec3d moment)
        {
            double dx = body.position.x - _gatheredAt.x, dy = body.position.y - _gatheredAt.y;
            if (!_gathered || dx * dx + dy * dy > GatherEvery * GatherEvery)
            {
                _gathered = true;
                _gatheredAt = body.position;
                _near.Clear();
                obstacles.Gather(body.position.x, body.position.y, GatherEvery + HullReach, _near);
            }

            uint against = 0;
            for (int k = 0; k < _near.Count && !_damage.Destroyed; k++)
            {
                ref readonly Obstacle o = ref _near[k];
                double dn = body.position.x - o.north, de = body.position.y - o.east, reach = o.Reach + HullReach;
                if (dn * dn + de * de > reach * reach || -body.position.z > o.top + HullReach || -body.position.z < o.bottom - HullReach)
                {
                    continue;
                }

                for (int i = 0; i < AirframeDamage.Structural; i++)
                {
                    var part = (AirframePart)i;
                    if (part != AirframePart.Engine && _damage.Has(part) && !_damage.Destroyed && (part < AirframePart.NoseGear || gear > 0.6))
                    {
                        Meet(body, o, part, ref against, ref force, ref moment);
                    }
                }
            }

            _against = against;
        }

        private void Meet(in RigidState body, in Obstacle o, AirframePart part, ref uint against, ref Vec3d force, ref Vec3d moment)
        {
            PartConfig strength = _damage.Config(part);
            Vec3d a = body.position + body.attitude.Rotate(strength.from), b = body.position + body.attitude.Rotate(strength.to);
            ObstacleTouch touch = o.Meets(a, b, strength.halfWidth, strength.halfHeight, out Vec3d at, out Vec3d outwards);
            if (touch == ObstacleTouch.None)
            {
                return;
            }

            Vec3d arm = body.attitude.InverseRotate(at - body.position);
            Vec3d velocity = body.velocity + body.attitude.Rotate(Vec3d.Cross(body.angularVelocity, arm));
            double speed = velocity.Magnitude;
            CrashCause cause = CauseOf(o.kind);
            SinceTouch = 0;
            if (touch == ObstacleTouch.Leaves)
            {
                double pace = speed / 100;
                Push(body, arm, velocity * (-LeafDrag * speed), ref force, ref moment);
                Scrape(cause, speed, null, at);
                Strike(body, part, LeafWear * strength.wear * pace * pace * AircraftSimulation.StepSize, cause, speed, null, at,
                    velocity * -HeldByLeaves);
                return;
            }

            uint bit = AirframeDamage.Bit(part);
            against |= bit;
            double closing = -Vec3d.Dot(velocity, outwards), holds = strength.breakSpeed * Give(o.kind);
            double loss = closing >= holds ? 1 : (_against & bit) == 0 && closing > 1.5 ? (closing - 1.5) / (holds - 1.5) : 0;
            Scrape(cause, Math.Max(closing, 0), null, at);
            Push(body, arm, outwards * (25000 + 60000 * Math.Max(0, closing)), ref force, ref moment);
            Strike(body, part, loss, cause, Math.Max(closing, 0), null, at, velocity * -HeldFast);
        }

        private static void Push(in RigidState body, in Vec3d arm, in Vec3d world, ref Vec3d force, ref Vec3d moment)
        {
            Vec3d push = body.attitude.InverseRotate(world);
            force += push;
            moment += Vec3d.Cross(arm, push);
        }

        private void Scrape(CrashCause cause, double severity, string point, in Vec3d at)
        {
            if (_sinceScrape < ScrapeInterval)
            {
                return;
            }

            _sinceScrape = 0;
            _raise(new FlightEvent { kind = FlightEventKind.HullScrape, cause = cause, severity = severity, part = point, position = at });
        }

        /// <summary>Hurts a part. Whatever comes off is reported and pulls at the rest. True when the part itself did.</summary>
        /// <param name="kick">What the rest feels when it comes off, per kilogram of what was lost, m/s in world axes.</param>
        public bool Strike(in RigidState body, AirframePart part, double loss, CrashCause cause, double severity, string point,
            in Vec3d at, in Vec3d kick)
        {
            if (!(loss > 0))
            {
                return false;
            }

            uint lost = _damage.Hurt(part, loss);
            if (lost == 0 && !_damage.Destroyed)
            {
                return false;
            }

            Cause = cause;
            Severity = severity;
            Point = point;
            if (lost == 0)
            {
                return false;
            }

            SinceTouch = Math.Max(SinceTouch, LetGo);
            double mass = 0;
            for (int i = 0; i < AirframeDamage.PartCount; i++)
            {
                mass += (lost & 1u << i) != 0 ? _damage.Config((AirframePart)i).massKg : 0;
            }

            Vec3d impulse = kick * mass;
            Impulse += impulse;
            AngularImpulse += Vec3d.Cross(body.attitude.InverseRotate(at - body.position), body.attitude.InverseRotate(impulse));
            _raise(new FlightEvent
            {
                kind = FlightEventKind.PartLost, cause = cause, severity = severity, part = point, parts = lost, position = at,
            });
            return (lost & AirframeDamage.Bit(part)) != 0;
        }

        private static CrashCause CauseOf(ObstacleKind kind)
        {
            switch (kind)
            {
                case ObstacleKind.Tree: return CrashCause.Tree;
                case ObstacleKind.Mast: return CrashCause.Mast;
                case ObstacleKind.Vehicle: return CrashCause.Vehicle;
                case ObstacleKind.Aircraft: return CrashCause.Aircraft;
                case ObstacleKind.Ship: return CrashCause.Ship;
                default: return CrashCause.Building;
            }
        }

        // How much harder than against firm ground a part has to hit this before it breaks.
        private static double Give(ObstacleKind kind)
        {
            switch (kind)
            {
                case ObstacleKind.Tree: return 1.9;
                case ObstacleKind.Mast: return 1.7;
                case ObstacleKind.Vehicle: return 1.4;
                default: return 1.2;
            }
        }

        private static double Roughness(SurfaceKind surface)
        {
            switch (surface)
            {
                case SurfaceKind.Runway:
                case SurfaceKind.Taxiway: return 0.6;
                case SurfaceKind.Grass: return 1.0;
                case SurfaceKind.Sand: return 1.2;
                case SurfaceKind.Rock: return 6.0;
                default: return 2.4;
            }
        }

        private static double Scrub(SurfaceKind surface)
        {
            switch (surface)
            {
                case SurfaceKind.Runway:
                case SurfaceKind.Taxiway: return 0.50;
                case SurfaceKind.Sand: return 0.75;
                default: return 0.68;
            }
        }
    }
}
