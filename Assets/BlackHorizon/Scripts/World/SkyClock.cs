using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>Linear RGB colour, unclamped.</summary>
    public struct Tint
    {
        public double r;
        public double g;
        public double b;

        public Tint(double r, double g, double b)
        {
            this.r = r;
            this.g = g;
            this.b = b;
        }

        public static Tint Lerp(in Tint a, in Tint b, double t) => new Tint(
            a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t);
    }

    /// <summary>Light and colour for one moment of the day. Both renderers read the same values.</summary>
    public struct SkyState
    {
        /// <summary>Unit vector towards the sun, north-east-down.</summary>
        public Vec3d sunDirection;
        public double sunElevationDeg;
        /// <summary>Direction the shadow-casting light comes from: the sun, or the moon at night.</summary>
        public Vec3d lightDirection;
        public Tint lightColor;
        public Tint zenith;
        public Tint horizon;
        /// <summary>Colour of the haze when looking towards the sun.</summary>
        public Tint glow;
        public Tint ambientSky;
        public Tint ambientGround;
        /// <summary>Extinction per metre at sea level.</summary>
        public double haze;
        public double stars;
        /// <summary>0..1, how strongly lamps and windows stand out.</summary>
        public double lamps;
        public double exposure;
        /// <summary>Colour grading: multipliers for dark and bright tones, then saturation and contrast.</summary>
        public Tint gradeShadows;
        public Tint gradeHighlights;
        public double saturation;
        public double contrast;
    }

    /// <summary>Moves the sun and interpolates the palette of the sky. Latitude and date are those of the story.</summary>
    public sealed class SkyClock
    {
        private const double LatitudeDeg = 47;
        private const double DeclinationDeg = -7;

        private struct Key
        {
            public double elevation;
            public Tint light, zenith, horizon, glow, ambientSky, ambientGround, shadows, highlights;
            public double stars, lamps, exposure, saturation, contrast;
        }

        // Radiances relative to a white surface in full sunlight being about 1.
        private static readonly Key[] Keys =
        {
            new Key { elevation = -14, light = new Tint(.030, .042, .070), zenith = new Tint(.0035, .0060, .0150), horizon = new Tint(.010, .015, .030), glow = new Tint(.012, .016, .030), ambientSky = new Tint(.012, .017, .032), ambientGround = new Tint(.004, .005, .008), stars = 1, lamps = 1, exposure = 2.6, shadows = new Tint(.94, .98, 1.12), highlights = new Tint(.98, 1.00, 1.04), saturation = .82, contrast = 1.06 },
            new Key { elevation = -7, light = new Tint(.030, .040, .066), zenith = new Tint(.012, .022, .058), horizon = new Tint(.080, .070, .100), glow = new Tint(.300, .130, .070), ambientSky = new Tint(.030, .040, .075), ambientGround = new Tint(.010, .011, .015), stars = .55, lamps = 1, exposure = 2.2, shadows = new Tint(.93, .97, 1.14), highlights = new Tint(1.06, .98, .95), saturation = .95, contrast = 1.08 },
            new Key { elevation = -2, light = new Tint(.160, .070, .035), zenith = new Tint(.040, .075, .180), horizon = new Tint(.360, .230, .200), glow = new Tint(1.20, .420, .130), ambientSky = new Tint(.090, .110, .180), ambientGround = new Tint(.035, .032, .034), stars = .05, lamps = .9, exposure = 1.65, shadows = new Tint(.93, .98, 1.12), highlights = new Tint(1.10, .98, .88), saturation = 1.08, contrast = 1.08 },
            new Key { elevation = 1.5, light = new Tint(1.20, .480, .170), zenith = new Tint(.070, .140, .310), horizon = new Tint(.560, .400, .320), glow = new Tint(1.90, .800, .280), ambientSky = new Tint(.160, .200, .300), ambientGround = new Tint(.070, .060, .056), stars = 0, lamps = .65, exposure = 1.35, shadows = new Tint(.92, .99, 1.12), highlights = new Tint(1.12, 1.00, .86), saturation = 1.10, contrast = 1.09 },
            new Key { elevation = 7, light = new Tint(2.30, 1.40, .720), zenith = new Tint(.085, .190, .430), horizon = new Tint(.560, .540, .520), glow = new Tint(1.60, 1.00, .550), ambientSky = new Tint(.250, .310, .405), ambientGround = new Tint(.150, .138, .122), stars = 0, lamps = .22, exposure = 1.12, shadows = new Tint(.95, 1.00, 1.08), highlights = new Tint(1.07, 1.00, .92), saturation = 1.08, contrast = 1.07 },
            new Key { elevation = 20, light = new Tint(2.90, 2.35, 1.70), zenith = new Tint(.085, .210, .500), horizon = new Tint(.480, .600, .720), glow = new Tint(1.10, .980, .820), ambientSky = new Tint(.290, .380, .510), ambientGround = new Tint(.225, .215, .185), stars = 0, lamps = 0, exposure = 1.0, shadows = new Tint(.97, 1.00, 1.05), highlights = new Tint(1.02, 1.00, .97), saturation = 1.04, contrast = 1.05 },
            new Key { elevation = 60, light = new Tint(3.10, 2.80, 2.35), zenith = new Tint(.070, .190, .480), horizon = new Tint(.430, .600, .780), glow = new Tint(.900, .920, .920), ambientSky = new Tint(.300, .400, .540), ambientGround = new Tint(.265, .260, .225), stars = 0, lamps = 0, exposure = .96, shadows = new Tint(.98, 1.00, 1.04), highlights = new Tint(1.01, 1.00, .98), saturation = 1.02, contrast = 1.04 },
        };

        /// <summary>Local solar time in hours, 0..24.</summary>
        public double Hour { get; set; } = 7.4;
        /// <summary>Game seconds per real second. 0 stops the clock.</summary>
        public double Speed { get; set; } = 0;
        /// <summary>Visibility in kilometres.</summary>
        public double VisibilityKm { get; set; } = 42;

        public SkyState State { get; private set; }

        private double _brightness = 1;

        /// <summary>
        /// How much brighter the picture is than the eye sees it: whoever photographs something in the shade opens the lens. 1 in flight.
        /// </summary>
        public double Brightness
        {
            get => _brightness;
            set
            {
                _brightness = value;
                Update(0);
            }
        }

        public SkyClock()
        {
            Update(0);
        }

        public void Update(double dt)
        {
            Hour = (Hour + dt * Speed / 3600.0) % 24;
            if (Hour < 0)
            {
                Hour += 24;
            }

            Vec3d sun = SunDirection(Hour);
            double elevation = Math.Asin(SimMath.Clamp(-sun.z, -1, 1)) * SimMath.Rad2Deg;
            SkyState s = Evaluate(elevation);
            s.sunDirection = sun;
            s.sunElevationDeg = elevation;
            // The moon stands high in the south while the sun is well below the horizon.
            Vec3d moon = new Vec3d(-0.52, 0.34, -0.78).Normalized;
            s.lightDirection = elevation > -4 ? new Vec3d(sun.x, sun.y, Math.Min(sun.z, -0.035)).Normalized : moon;
            s.haze = 3.0 / (Math.Max(1, VisibilityKm) * 1000);
            s.exposure *= _brightness;
            State = s;
        }

        /// <summary>Unit vector towards the sun in north-east-down axes.</summary>
        public static Vec3d SunDirection(double hour)
        {
            double angle = (hour - 12) * 15 * SimMath.Deg2Rad;
            double lat = LatitudeDeg * SimMath.Deg2Rad, dec = DeclinationDeg * SimMath.Deg2Rad;
            double up = Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(angle);
            double east = -Math.Cos(dec) * Math.Sin(angle);
            double north = Math.Cos(lat) * Math.Sin(dec) - Math.Sin(lat) * Math.Cos(dec) * Math.Cos(angle);
            return new Vec3d(north, east, -up);
        }

        private static SkyState Evaluate(double elevation)
        {
            int last = Keys.Length - 1;
            int i = 0;
            while (i < last - 1 && elevation > Keys[i + 1].elevation)
            {
                i++;
            }

            Key a = Keys[i], b = Keys[i + 1];
            double t = SimMath.Clamp01((elevation - a.elevation) / (b.elevation - a.elevation));
            return new SkyState
            {
                lightColor = Tint.Lerp(a.light, b.light, t),
                zenith = Tint.Lerp(a.zenith, b.zenith, t),
                horizon = Tint.Lerp(a.horizon, b.horizon, t),
                glow = Tint.Lerp(a.glow, b.glow, t),
                ambientSky = Tint.Lerp(a.ambientSky, b.ambientSky, t),
                ambientGround = Tint.Lerp(a.ambientGround, b.ambientGround, t),
                stars = SimMath.Lerp(a.stars, b.stars, t),
                lamps = SimMath.Lerp(a.lamps, b.lamps, t),
                exposure = SimMath.Lerp(a.exposure, b.exposure, t),
                gradeShadows = Tint.Lerp(a.shadows, b.shadows, t),
                gradeHighlights = Tint.Lerp(a.highlights, b.highlights, t),
                saturation = SimMath.Lerp(a.saturation, b.saturation, t),
                contrast = SimMath.Lerp(a.contrast, b.contrast, t),
            };
        }
    }
}
