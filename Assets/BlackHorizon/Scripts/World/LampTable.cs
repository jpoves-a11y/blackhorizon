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

    /// <summary>Colours and behaviour of every fixed lamp in the region, ready for one instanced draw call.</summary>
    public static class LampTable
    {
        public const double LighthouseLampHeight = 25.2;

        public static LampInstance[] Build(CalderCoast terrain)
        {
            var lamps = new List<LampInstance>(1000);
            foreach (LampPlacement p in AirfieldLayout.BuildLamps())
            {
                lamps.Add(Describe(p));
            }

            for (int i = 0; i < AirfieldLayout.Lighthouses.GetLength(0); i++)
            {
                double east = AirfieldLayout.Lighthouses[i, 0], north = AirfieldLayout.Lighthouses[i, 1];
                double up = terrain.Height(north, east) + LighthouseLampHeight;
                lamps.Add(Lamp(east, up, north, 5, 1.0, 0.86, 0.62, 28, -10, LampMode.Rotating, 9 + 1.5 * i, true));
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
