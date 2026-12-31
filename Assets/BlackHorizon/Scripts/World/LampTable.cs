using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>How a lamp behaves over time and with the angle it is seen from. The lamp shader switches on this number.</summary>
    public enum LampMode
    {
        Steady = 0,
        /// <summary>Runs towards the runway, twice a second. Phase: place in the sequence.</summary>
        Strobe = 1,
        /// <summary>Rotating beam. Phase: seconds per turn.</summary>
        Rotating = 2,
        /// <summary>Slow pulse.</summary>
        Pulse = 3,
        /// <summary>White above, red below a switching angle. Phase: that angle in degrees.</summary>
        PathIndicator = 4,
    }

    /// <summary>One lamp as the GPU reads it: 48 bytes.</summary>
    [Serializable]
    public struct LampInstance
    {
        /// <summary>East, up and north in metres from the centre of the runway at sea level.</summary>
        public float x;
        public float y;
        public float z;
        /// <summary>Radius of the glow in metres.</summary>
        public float radius;
        public float r;
        public float g;
        public float b;
        /// <summary>Clockwise from north in radians, or below -1 when it shines all around.</summary>
        public float heading;
        public float mode;
        public float phase;
        /// <summary>1: burns by day as well.</summary>
        public float always;
        public float spare;
    }

    /// <summary>Lamps that somebody can switch off together, and in a story somebody does.</summary>
    public enum LampGroup
    {
        /// <summary>Everything on the airfield.</summary>
        Field,
        /// <summary>Windows and street lamps of towns, and the floodlights of the base.</summary>
        Houses,
        // The lighthouses, in the order of the first flight.
        Tom,
        Widow,
        Drunk,
        Mercy,
        /// <summary>Two rows of cars beside the runway. Usually nobody has parked there.</summary>
        Cars,
        /// <summary>The old platform on the line.</summary>
        Vesper,
    }

    /// <summary>Which lamps burn. Whoever draws them builds the table anew when <see cref="Revision"/> has changed.</summary>
    public sealed class LampGroups
    {
        public const uint All = 0xff;
        /// <summary>Nobody has parked beside the runway, and the platform lies in the dark.</summary>
        public const uint Usual = 1u << (int)LampGroup.Cars | 1u << (int)LampGroup.Vesper;

        private uint _dark = Usual;

        /// <summary>One bit for every group that is dark.</summary>
        public uint Dark
        {
            get => _dark;
            set
            {
                if (_dark != value)
                {
                    _dark = value;
                    Revision++;
                }
            }
        }

        public int Revision { get; private set; }

        public bool Burns(LampGroup group) => (_dark & 1u << (int)group) == 0;
    }

    /// <summary>Colours and behaviour of every fixed lamp in the region, ready for one instanced draw call.</summary>
    public static class LampTable
    {
        public const double LighthouseLampHeight = 25.2;
        /// <summary>
        /// The lamp shader dims what burns by day to this share once the houses are dark, because it takes that for daylight. On a night without
        /// power whatever still burns has to be that much stronger.
        /// </summary>
        private const double DimmedTo = 0.45;
        /// <summary>The cars: where the first pair stands, metres east of the middle of the runway, how many pairs and how far apart.</summary>
        private const double FirstCar = -1440;
        private const int CarPairs = 12;
        private const double CarsApart = 95;
        /// <summary>The platform: east, north, and the height of its lamps, metres.</summary>
        public const double VesperEast = -29000;
        public const double VesperNorth = -6000;
        private static readonly double[,] VesperLamps = { { -26, -20, 34 }, { 26, -20, 34 }, { 26, 20, 34 }, { -26, 20, 34 }, { 0, 0, 96 }, { 14, 0, 58 }, { -14, 8, 46 }, { 0, -22, 22 } };

        /// <summary>Always as many lamps, whether they burn or not, so that the buffer for them does not have to grow.</summary>
        /// <param name="groups">Which of them burn, or nothing for all that usually do.</param>
        public static LampInstance[] Build(CalderCoast terrain, LampGroups groups = null)
        {
            groups ??= new LampGroups();
            var lamps = new List<LampInstance>(1000);
            bool power = groups.Burns(LampGroup.Houses);
            void Add(LampInstance lamp, LampGroup group)
            {
                if (!groups.Burns(group))
                {
                    lamp.radius = lamp.r = lamp.g = lamp.b = 0;
                }
                else if (!power)
                {
                    lamp.always = 1;
                    lamp.r *= (float)(1 / DimmedTo);
                    lamp.g *= (float)(1 / DimmedTo);
                    lamp.b *= (float)(1 / DimmedTo);
                }

                lamps.Add(lamp);
            }

            foreach (LampPlacement p in AirfieldLayout.BuildLamps())
            {
                Add(Describe(p), LampGroup.Field);
            }

            for (int i = 0; i < AirfieldLayout.Lighthouses.GetLength(0); i++)
            {
                double east = AirfieldLayout.Lighthouses[i, 0], north = AirfieldLayout.Lighthouses[i, 1];
                double up = terrain.Height(north, east) + LighthouseLampHeight;
                Add(Lamp(east, up, north, 5, 1.0, 0.86, 0.62, 28, -10, LampMode.Rotating, 9 + 1.5 * i, true), LampGroup.Tom + i);
            }

            for (int i = 0; i < 2 * CarPairs; i++)
            {
                double east = FirstCar + CarsApart * (i / 2), side = i % 2 == 0 ? -1 : 1;
                Add(Lamp(east, AirfieldLayout.Elevation + 0.8, side * 29, 0.75, 1.0, 0.88, 0.62, 17, -10, LampMode.Steady, 0, true), LampGroup.Cars);
            }

            for (int i = 0; i < VesperLamps.GetLength(0); i++)
            {
                bool top = i == 4;
                Add(Lamp(VesperEast + VesperLamps[i, 0], VesperLamps[i, 2], VesperNorth + VesperLamps[i, 1], top ? 2.4 : 1.5, 1.0, top ? 0.12 : 0.84, top ? 0.06 : 0.58,
                    22, -10, top ? LampMode.Pulse : LampMode.Steady, top ? 2.2 : 0, true), LampGroup.Vesper);
            }

            return lamps.ToArray();
        }

        private static LampInstance Describe(in LampPlacement p)
        {
            double heading = p.HeadingDeg < 0 ? -10 : p.HeadingDeg * SimMath.Deg2Rad;
            double up = AirfieldLayout.Elevation + p.Up;
            switch (p.Kind)
            {
                case LightKind.RunwayEdge: return Lamp(p.East, up, p.North, 0.32, 1.0, 0.90, 0.72, 9, heading, LampMode.Steady, 0, false);
                case LightKind.RunwayCentre: return Lamp(p.East, up, p.North, 0.18, 1.0, 0.95, 0.85, 6, heading, LampMode.Steady, 0, false);
                case LightKind.RunwayThreshold: return Lamp(p.East, up, p.North, 0.34, 0.10, 1.0, 0.42, 9, heading, LampMode.Steady, 0, true);
                case LightKind.RunwayEnd: return Lamp(p.East, up, p.North, 0.32, 1.0, 0.07, 0.04, 8, heading, LampMode.Steady, 0, false);
                case LightKind.Approach: return Lamp(p.East, up, p.North, 0.38, 1.0, 0.92, 0.78, 11, heading, LampMode.Steady, 0, true);
                case LightKind.ApproachStrobe: return Lamp(p.East, up, p.North, 0.9, 0.92, 0.96, 1.0, 34, heading, LampMode.Strobe, p.Parameter / 30, true);
                case LightKind.Taxiway: return Lamp(p.East, up, p.North, 0.20, 0.07, 0.22, 1.0, 6, heading, LampMode.Steady, 0, false);
                case LightKind.Papi: return Lamp(p.East, up, p.North, 0.7, 1.0, 0.97, 0.90, 20, heading, LampMode.PathIndicator, p.Parameter, true);
                case LightKind.Obstacle: return Lamp(p.East, up, p.North, 0.45, 1.0, 0.07, 0.04, 11, heading, LampMode.Pulse, 1.6, false);
                default: return Lamp(p.East, up, p.North, 2.2, 0.75, 1.0, 0.82, 16, heading, LampMode.Rotating, 6, false);
            }
        }

        private static LampInstance Lamp(double east, double up, double north, double radius, double r, double g, double b, double strength,
            double heading, LampMode mode, double phase, bool always) => new LampInstance
        {
            x = (float)east,
            y = (float)up,
            z = (float)north,
            radius = (float)radius,
            r = (float)(r * strength),
            g = (float)(g * strength),
            b = (float)(b * strength),
            heading = (float)heading,
            mode = (float)mode,
            phase = (float)phase,
            always = always ? 1 : 0,
        };
    }
}
