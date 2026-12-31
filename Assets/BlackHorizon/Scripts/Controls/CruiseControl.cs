using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// In the arcade scheme the throttle sets a speed, and this class says how hard to change the speed to get there. With the
    /// wheels up that is up to the engine: it pushes as hard as it can at this height, a climb slows the aircraft down and a dive
    /// makes it faster. Only a turn costs nothing. Without power, or with the brake held, the speed goes down as far as nothing.
    /// With the wheels out, and for whoever wants to be kept clear of the ground, <see cref="PathHelp"/> covers what the engine
    /// lacks. On the way in to land it can look after the speed by itself.
    /// </summary>
    public sealed class CruiseControl
    {
        private const double G = SimMath.StandardGravity;
        /// <summary>Calibrated knots with the throttle nearly closed, at the gate, just beyond it and all the way up.</summary>
        public const double Slowest = 190;
        private const double AtGate = 460;
        private const double BeyondGate = 500;
        private const double Fastest = 700;
        /// <summary>A lever below this position is closed: the engine idles, and nothing keeps the speed up.</summary>
        private const double Closed = 0.03;
        /// <summary>The engine pushes this much harder than its data say, and takes a moment to do it, 1/s. A game needs some of that.</summary>
        private const double Eager = 1.5;
        private const double Answer = 3;
        /// <summary>What the air takes from a clean aircraft, m/s^2: at the speed of the gate, at the slowest it can fly, and beyond the speed of sound.</summary>
        private const double FastDrag = 1.95;
        private const double SlowDrag = 2.6;
        private const double SlowKnots = 105;
        private const double SoundDrag = 4;
        /// <summary>What it slows down by beyond that, m/s^2: with less power than it needs, and with the brake, slow and fast.</summary>
        private const double Coasting = 7;
        private const double BrakeSlow = 24;
        private const double BrakeFast = 36;
        /// <summary>The brake holds a falling aircraft back until it falls this fast, m/s, and no faster.</summary>
        private const double BrakedFall = 95;
        /// <summary>The brake with somebody looking after the aircraft: with the wheels up it goes no slower than this, and with the wheels out it is gentle.</summary>
        private const double Braked = 165;
        private const double GentleBrake = 18;
        /// <summary>With the wheels out there is no hurry.</summary>
        private const double WheelsOut = 240;
        /// <summary>Approach speed at a landing weight, a little faster than the book for margin in gusts.</summary>
        private const double ApproachKnots = 140;
        private const double ApproachMass = 9585;
        /// <summary>Faster than that while the runway is still far away, and slower for the touchdown.</summary>
        private const double Hurry = 45;
        private const double Settle = 7;
        private const double FlareFeet = 30;
        /// <summary>
        /// Without an engine the air takes this much, m/s^2, at that speed, knots: with the wheels up and with the wheels out. It is kinder than
        /// the usual drag, so that a gentle slope is enough to stay in the air.
        /// </summary>
        private const double GlideDrag = 0.72;
        private const double GlideKnots = 225;
        private const double WheelsDrag = 1.15;
        private const double WheelsKnots = 150;
        /// <summary>Above this lever position the player wants to climb away.</summary>
        private const double MostLeverToLand = 0.62;

        private readonly double _emptyMass;
        private readonly TurbofanEngine _engine;
        private double _push;
        private double _power;
        private bool _slowing;

        /// <summary>The speed being flown, in calibrated knots. Less than nothing while the throttle stands for power, on the ground.</summary>
        public double Wanted { get; private set; } = -1;
        /// <summary>It flies the approach speed by itself, until the player pushes the throttle up.</summary>
        public bool Landing { get; private set; }
        /// <summary>
        /// The aircraft has just taken off, or the player has pushed the throttle up on the way in to land. Raising the wheels
        /// or pulling the throttle back ends it.
        /// </summary>
        public bool ClimbingAway { get; private set; }
        public double SpeedBrake => _slowing ? 1 : 0;
        /// <summary>The engine is silent. The aircraft glides, and only height gives it speed.</summary>
        public bool Gliding { get; set; }

        public CruiseControl(AircraftConfig aircraft)
        {
            _emptyMass = aircraft.mass.emptyKg;
            _engine = new TurbofanEngine(aircraft.engine);
        }

        public void Reset(double power)
        {
            _power = power;
            _push = -1;
            _slowing = ClimbingAway = Landing = false;
            Wanted = -1;
        }

        /// <param name="stopping">After a landing. Coming off the ground is then a bounce and not a take-off.</param>
        public void OnGround(double power, bool stopping)
        {
            Reset(power);
            ClimbingAway = !stopping;
        }

        /// <summary>The speed a throttle position stands for with the wheels up. Closed, it is nothing.</summary>
        public static double Knots(double lever, double gate) => lever < Closed ? 0
            : lever <= gate ? SimMath.Lerp(Slowest, AtGate, (lever - Closed) / (gate - Closed))
            : SimMath.Lerp(BeyondGate, Fastest, (lever - gate) / (1 - gate));

        /// <summary>The throttle position for a speed. The gate stands for everything between its two sides.</summary>
        public static double Lever(double knots, double gate) => knots < Slowest ? Closed * SimMath.Clamp01(knots / Slowest)
            : knots <= BeyondGate ? Closed + (gate - Closed) * SimMath.Clamp01((knots - Slowest) / (AtGate - Slowest))
            : gate + (1 - gate) * SimMath.Clamp01((knots - BeyondGate) / (Fastest - BeyondGate));

        /// <summary>Returns the change of speed to fly, m/s^2, and sets the power that goes with it.</summary>
        /// <param name="wheels">The wheels are out, or waiting for the aircraft to slow down.</param>
        /// <param name="toGo">Metres to the runway when it may look after the landing speed by itself, or nothing.</param>
        /// <param name="kept">Somebody looks after the aircraft: it always keeps enough speed to fly.</param>
        /// <param name="falling">Weight does the rest, so this is only what the engine and the air do, along the nose.</param>
        /// <param name="engine">0..1, the thrust that a damaged aircraft still has.</param>
        /// <param name="pace">0..1, how much of the speed a damaged aircraft still makes with the same throttle. It is always enough to fly.</param>
        public double Update(in FlightTelemetry t, ThrottleLever lever, bool leverHeld, bool wheels, double? toGo, bool brake,
            bool kept, bool falling, double engine, double pace, double dt, out double power)
        {
            if (Gliding)
            {
                return Glide(t, wheels, brake, out power);
            }

            double knots = Math.Max(80, t.calibratedKnots), gate = lever.Gate;
            double approach = ApproachKnots * Math.Sqrt((_emptyMass + t.fuelKg) / ApproachMass), whole = Knots(lever.Value, gate);
            ClimbingAway = wheels && (leverHeld ? lever.Value > MostLeverToLand : ClimbingAway);
            Landing = toGo.HasValue && wheels && !leverHeld && !ClimbingAway;
            if (Landing)
            {
                lever.Set(Math.Max(0, lever.Value - 0.5 * dt));
                Wanted = approach + Hurry * SimMath.SmoothStep(1800, 3600, toGo.Value)
                    - Settle * (1 - SimMath.SmoothStep(0, FlareFeet, t.radarAltitudeFt));
            }
            else
            {
                Wanted = wheels ? SimMath.Lerp(approach, WheelsOut, Math.Min(1, lever.Value / gate))
                    : whole > Slowest ? Math.Max(Slowest, pace * whole) : whole;
            }

            bool burning = lever.Value > gate, helped = wheels || kept;
            Wanted = helped ? Math.Max(Wanted, wheels ? 0 : Slowest) : Wanted;
            Wanted = brake ? Math.Min(Wanted, wheels ? approach : kept ? Braked : 0) : Wanted;
            // High up the same knots mean a much higher Mach number than the engine has to offer.
            Wanted = Math.Min(Wanted, knots * (burning ? 1.35 : 0.9) / Math.Max(0.15, t.mach));

            // A climb may cost a little and a dive may give a little: it would feel dead otherwise.
            double wanted = Wanted * (1 - (wheels ? 0 : 0.08 * Math.Sin(t.gamma)));
            double error = (wanted - knots) * SimMath.KnotsToMs * Math.Max(1, t.trueKnots / knots);
            double climbing = G * Math.Sin(t.gamma), change;
            double drag = Drag(t.calibratedKnots, t.mach, falling), braking = SimMath.Lerp(BrakeSlow, BrakeFast, SimMath.SmoothStep(100, 350, knots));
            double push = brake || lever.Value < Closed ? 0 : MostPush(t, lever.Value, gate) * engine;
            _push = _push < 0 ? push : SimMath.Damp(_push, push, Answer, dt);
            // A damaged aircraft gets slower without being asked to. Then the speed brakes stay shut.
            bool asked = brake || wheels || knots > whole;
            if (falling)
            {
                double speed = t.trueKnots * SimMath.KnotsToMs / BrakedFall;
                change = _push - drag - (brake ? G * speed * speed : 0);
                _slowing = brake;
            }
            else if (helped)
            {
                change = SimMath.Clamp(0.4 * error, !brake ? wheels ? -12 : -9 : wheels ? -GentleBrake : -braking, burning ? 13 : 9);
                _slowing = asked && change < (_slowing ? -2 : -4);
            }
            else
            {
                // The brake holds on until the aircraft all but stands still.
                double firm = brake ? 4 : 0.4, along = brake ? -Moving(t) : error;
                change = SimMath.Clamp(firm * along + climbing, -(drag + (brake ? braking : Coasting)), _push - drag);
                _slowing = asked && change + drag < (_slowing ? -1 : -3);
                change -= climbing;
            }

            double given = G * (t.axialG * Math.Cos(t.alpha) - t.loadFactor * Math.Sin(t.alpha)) - (falling ? 0 : climbing);
            double lacking = change - given;
            _power = SimMath.Clamp(_power + SimMath.Clamp(0.04 * lacking, -0.4, 0.4) * dt, 0, gate);
            power = burning ? lever.Value : SimMath.Clamp(_power + 0.05 * lacking, 0, gate);
            if (!helped && (brake || lever.Value < Closed))
            {
                power = _power = 0;
            }

            return change;
        }

        // Height for speed, and nothing else.
        private double Glide(in FlightTelemetry t, bool wheels, bool brake, out double power)
        {
            power = _power = _push = 0;
            Landing = ClimbingAway = false;
            _slowing = brake;
            Wanted = GlideKnots;
            double fast = t.calibratedKnots / (wheels ? WheelsKnots : GlideKnots);
            return -G * Math.Sin(t.gamma) - (wheels ? WheelsDrag : GlideDrag) * fast * fast - (brake ? GentleBrake : 0);
        }

        // Up to the gate it uses as much of the engine as it needs, and beyond it as much of the afterburner as the player asks for.
        private double MostPush(in FlightTelemetry t, double lever, double gate)
            => Eager * _engine.ThrustAt(_engine.CommandedPower(Math.Max(lever, gate)), t.altitudeFt * SimMath.FeetToMetres, t.mach)
                / (_emptyMass + t.fuelKg);

        // Fast it is the air itself, and slow the high angle at which the wings have to work. In a fall they do not work.
        private static double Drag(double knots, double mach, bool falling)
        {
            double fast = knots / AtGate, slow = falling ? 0 : SlowKnots / Math.Max(knots, SlowKnots);
            return FastDrag * fast * fast + SlowDrag * slow * slow + SoundDrag * SimMath.SmoothStep(0.85, 1.1, mach);
        }

        // Over the ground, because the wind alone keeps the instruments from showing nothing.
        private static double Moving(in FlightTelemetry t)
        {
            double up = t.verticalSpeedFpm / 60 * SimMath.FeetToMetres, along = t.groundSpeedKnots * SimMath.KnotsToMs;
            return Math.Sqrt(up * up + along * along);
        }
    }
}
