using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    /// <summary>The lamps an aircraft carries, in the same form as the fixed ones of the region. A lamp is gone with the part it sits on.</summary>
    public sealed class AircraftLamps
    {
        public const int Count = 6;
        private const float AllAround = -10;
        /// <summary>The beam points slightly down, so that it meets the runway in the approach attitude.</summary>
        private const double BeamDrop = 0.1;

        private static readonly AirframePart[] Carriers =
        {
            AirframePart.LeftTip, AirframePart.RightTip, AirframePart.Fuselage, AirframePart.Fuselage, AirframePart.Fuselage, AirframePart.NoseGear,
        };

        private readonly Vec3d[] _places = new Vec3d[Count];

        public LampInstance[] Lamps { get; } = new LampInstance[Count];
        /// <summary>Strength of the landing light's beam, 0 to 1.</summary>
        public double Beam { get; private set; }
        public Vec3d BeamFrom { get; private set; }
        public Vec3d BeamDirection { get; private set; }

        public void Attach(RigDefinition rig)
        {
            string[] names = { "NavLeft", "NavRight", "NavTail", "StrobeTop", "StrobeBelly", "LandingLight" };
            for (int i = 0; i < Count; i++)
            {
                _places[i] = rig.Point(names[i]);
            }
        }

        /// <param name="gear">0 with the wheels up, 1 with the wheels down.</param>
        /// <param name="dusk">0 by day, 1 when lamps burn.</param>
        /// <param name="missing">One bit per <see cref="AirframePart"/> that has gone; everything for an aircraft that is no more.</param>
        public void Update(in Vec3d position, in Quatd attitude, double strobe, double gear, double dusk, uint missing)
        {
            float flash = (float)(26 * strobe), landing = (float)(20 * gear * Math.Max(dusk, 0.25));
            Vec3d ahead = attitude.Rotate(new Vec3d(1, 0, 0));
            Set(0, 0.16f, 3.2f, 0.12f, 0.07f, AllAround, position, attitude, missing);
            Set(1, 0.16f, 0.12f, 2.8f, 0.7f, AllAround, position, attitude, missing);
            Set(2, 0.12f, 1.5f, 1.4f, 1.25f, AllAround, position, attitude, missing);
            Set(3, 0.4f, flash, flash, flash, AllAround, position, attitude, missing);
            Set(4, 0.4f, flash, flash, flash, AllAround, position, attitude, missing);
            Set(5, 0.32f, landing, landing * 0.95f, landing * 0.85f, (float)Math.Atan2(ahead.y, ahead.x), position, attitude, missing);
            Beam = (missing & AirframeDamage.Bit(Carriers[Count - 1])) != 0 ? 0 : gear * dusk;
            BeamFrom = position + attitude.Rotate(_places[Count - 1]);
            BeamDirection = (ahead + attitude.Rotate(new Vec3d(0, 0, BeamDrop))).Normalized;
        }

        private void Set(int i, float radius, float r, float g, float b, float heading, in Vec3d position, in Quatd attitude, uint missing)
        {
            Vec3d at = position + attitude.Rotate(_places[i]);
            float on = (missing & AirframeDamage.Bit(Carriers[i])) != 0 ? 0 : 1;
            Lamps[i] = new LampInstance
            {
                x = (float)at.y, y = (float)-at.z, z = (float)at.x, radius = radius, r = r * on, g = g * on, b = b * on, heading = heading, always = 1,
            };
        }
    }
}
