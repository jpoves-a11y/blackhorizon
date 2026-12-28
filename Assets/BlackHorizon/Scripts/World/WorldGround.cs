using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>The ground as the physics sees it: the airfield plate, the terrain and the sea.</summary>
    public sealed class WorldGround : IGroundModel
    {
        private const double NormalSpan = 6;

        private readonly CalderCoast _terrain;

        /// <summary>0 dry to 1 soaked. Set by the weather.</summary>
        public double Wetness { get; set; }

        public WorldGround(CalderCoast terrain)
        {
            _terrain = terrain;
        }

        public double Elevation(double north, double east) => AirfieldLayout.OnPlate(north, east)
            ? AirfieldLayout.Elevation
            : Math.Max(CalderCoast.SeaLevel, _terrain.Height(north, east));

        public void Sample(double north, double east, out GroundSample sample)
        {
            sample.wetness = Wetness;
            if (AirfieldLayout.OnPlate(north, east))
            {
                sample.elevation = AirfieldLayout.Elevation;
                sample.normal = new Vec3d(0, 0, -1);
                sample.surface = AirfieldLayout.SurfaceAt(north, east);
                return;
            }

            double height = _terrain.Height(north, east);
            if (height <= CalderCoast.SeaLevel)
            {
                sample.elevation = CalderCoast.SeaLevel;
                sample.normal = new Vec3d(0, 0, -1);
                sample.surface = SurfaceKind.Water;
                return;
            }

            sample.elevation = height;
            sample.normal = _terrain.Normal(north, east, NormalSpan);
            double slope = Math.Sqrt(sample.normal.x * sample.normal.x + sample.normal.y * sample.normal.y)
                / Math.Max(1e-6, -sample.normal.z);
            sample.surface = _terrain.Surface(height, slope);
        }
    }
}
