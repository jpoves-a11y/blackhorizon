using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Audio
{
    /// <summary>Continuous sounds. Each one is a seamless loop whose volume and pitch follow the flight.</summary>
    public enum SoundLayer
    {
        Roar,
        Whine,
        Burner,
        Wind,
        Tyres,
        Cabin,
    }

    public struct LayerState
    {
        public double gain;
        public double pitch;
        /// <summary>Low-pass corner in Hz.</summary>
        public double cutoff;
    }

    /// <summary>What the ear needs to know about the scene.</summary>
    public struct ListenerFrame
    {
        public Vec3d position;
        public Vec3d velocity;
        public Vec3d sourcePosition;
        public Vec3d sourceVelocity;
        /// <summary>Unit vector out of the nose of the aircraft.</summary>
        public Vec3d sourceForward;
        public bool cockpit;
        public double speedOfSound;
    }

    /// <summary>
    /// Mixes the continuous sounds of one aircraft: engine load and speed, distance, direction, Doppler
    /// shift and the muffling of the canopy. The audio system of each platform only applies the result.
    /// </summary>
    public sealed class FlightSoundscape
    {
        public const int LayerCount = 6;
        private const double OpenCutoff = 18000;

        private readonly LayerState[] _layers = new LayerState[LayerCount];
        private double _shift = 1;

        public LayerState[] Layers => _layers;

        public FlightSoundscape()
        {
            Silence();
        }

        public void Silence()
        {
            for (int i = 0; i < LayerCount; i++)
            {
                _layers[i] = new LayerState { gain = 0, pitch = 1, cutoff = OpenCutoff };
            }
        }

        public void Update(in FlightTelemetry t, in ListenerFrame f, double dt)
        {
            Vec3d toListener = f.position - f.sourcePosition;
            double distance = Math.Max(1, toListener.Magnitude);
            Vec3d direction = toListener / distance;
            double c = Math.Max(250, f.speedOfSound);

            // Speeds along the line between them. A supersonic aircraft that is still approaching is silent.
            double closing = Vec3d.Dot(f.sourceVelocity, direction);
            double receding = Vec3d.Dot(f.velocity, direction);
            bool outran = !f.cockpit && closing - receding > c;
            double shift = SimMath.Clamp((c - receding) / Math.Max(40, c - closing), 0.45, 2.2);
            _shift = f.cockpit ? 1 : SimMath.Damp(_shift, shift, 12, dt);

            double near = f.cockpit ? 1 : 26 / (26 + distance);
            double air = SimMath.Lerp(OpenCutoff, 700, SimMath.SmoothStep(60, 3500, distance));
            // Jet noise beams backwards at an angle, fan noise forwards.
            double behind = -Vec3d.Dot(direction, f.sourceForward);
            double rear = f.cockpit ? 1 : 0.55 + 0.45 * SimMath.SmoothStep(-0.4, 0.8, behind);
            double front = f.cockpit ? 1 : 0.35 + 0.65 * SimMath.SmoothStep(-0.5, 0.9, -behind);
            double heard = outran ? 0 : near;

            double dry = SimMath.Clamp01(t.enginePower / 50);
            double turning = SimMath.Clamp01(t.rpm / 70);
            double q = SimMath.Clamp01(t.dynamicPressure / 40000);

            double inside = f.cockpit ? 1 : 0;
            Set(SoundLayer.Roar, heard * rear * turning * (0.16 + 0.84 * Math.Pow(dry, 1.35)) * SimMath.Lerp(1, 0.55, inside),
                (0.72 + 0.34 * dry) * _shift, SimMath.Lerp(Math.Min(air, 1800 + 14000 * dry), 520 + 500 * dry, inside));
            Set(SoundLayer.Whine, heard * front * turning * (0.42 - 0.24 * dry) * SimMath.Lerp(1, 0.42, inside),
                SimMath.Clamp(t.rpm / 100, 0.15, 1.05) * _shift, SimMath.Lerp(air, 4200, inside));
            Set(SoundLayer.Burner, heard * rear * t.afterburner * SimMath.Lerp(1, 0.60, inside),
                (0.94 + 0.10 * t.afterburner) * _shift, SimMath.Lerp(air, 900, inside));
            double wind = Math.Sqrt(q) * (0.75 + 0.5 * SimMath.Clamp01(t.buffet) + 0.35 * t.gear + 0.4 * t.surfaces.speedBrake);
            Set(SoundLayer.Wind, SimMath.Clamp01(wind) * SimMath.Lerp(0.55 * near * (outran ? 0 : 1), 0.95, inside),
                0.7 + 0.7 * Math.Sqrt(q), SimMath.Lerp(air, 1200 + 5200 * q, inside));
            double rolling = t.weightOnWheels ? SimMath.SmoothStep(2, 130, t.groundSpeedKnots) : 0;
            Set(SoundLayer.Tyres, rolling * SimMath.Lerp(near, 0.8, inside), 0.5 + 0.7 * rolling, SimMath.Lerp(air, 900, inside));
            Set(SoundLayer.Cabin, inside * 0.5, 1, 6000);
        }

        private void Set(SoundLayer layer, double gain, double pitch, double cutoff)
        {
            ref LayerState s = ref _layers[(int)layer];
            s.gain = SimMath.Clamp01(gain);
            s.pitch = SimMath.Clamp(pitch, 0.1, 3);
            s.cutoff = SimMath.Clamp(cutoff, 200, OpenCutoff);
        }
    }
}
