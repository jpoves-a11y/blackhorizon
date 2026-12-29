using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>The runway in use, as far as steering is concerned. Filled in by whoever knows the airfield.</summary>
    public struct RunwayAhead
    {
        public bool valid;
        /// <summary>Where to touch down, at ground level.</summary>
        public Vec3d aim;
        /// <summary>Unit vector along the landing direction, horizontal.</summary>
        public Vec3d direction;
        /// <summary>Angle of the normal approach, radians.</summary>
        public double slope;
        /// <summary>Metres of runway before the aiming point, and behind it as far as a touchdown still makes sense.</summary>
        public double before;
        public double behind;

        /// <summary>Metres to go to the aiming point, and how far it lies to the right of the way there.</summary>
        public void Locate(in Vec3d position, out double along, out double aside)
        {
            Vec3d to = aim - position;
            along = Vec3d.Dot(to, direction);
            aside = to.y * direction.x - to.x * direction.y;
        }

        /// <summary>
        /// Heading that leads along the runway from here, or nothing away from the runway or across it. The joystick picks the
        /// place between the edges, and the centreline when it is let go.
        /// </summary>
        public double? Along(in Vec3d position, double heading, double turn)
        {
            const double Edge = 40, Across = 0.6, Lane = 13;
            Locate(position, out double along, out double aside);
            double course = Math.Atan2(direction.y, direction.x);
            bool there = valid && Math.Abs(aside) < Edge && along < before + 100 && along > -behind - 1500
                && Math.Abs(SimMath.WrapPi(course - heading)) < Across;
            return there ? course + SimMath.Clamp((aside + turn * Lane) / 100, -0.12, 0.12) : (double?)null;
        }

        /// <summary>
        /// Share of the usual height above the ground to keep here on the way in to land: nothing at the runway, and more with
        /// every metre away from it or from the way there.
        /// </summary>
        public double Clearance(double north, double east)
        {
            Locate(new Vec3d(north, east, 0), out double along, out double aside);
            double before = Math.Max(0, along - this.before - 100);
            double beside = Math.Max(0, Math.Abs(aside) - 90 - 0.08 * before);
            return valid ? Math.Min(1, before / 1700 + beside / 250) : 1;
        }

        /// <summary>1 on the way to the runway and over it, 0 where there is nothing to land on.</summary>
        public double Around(in Vec3d position)
        {
            if (!valid)
            {
                return 0;
            }

            Locate(position, out double along, out double aside);
            double width = 120 + 0.35 * Math.Max(0, along);
            return SimMath.SmoothStep(-behind, -behind + 250, along) * (1 - SimMath.SmoothStep(14000, 16000, along))
                * (1 - SimMath.SmoothStep(width, 1.3 * width, Math.Abs(aside)));
        }
    }

    /// <summary>
    /// Lines the aircraft up with the runway and brings it down the glide path while the player leaves the joystick alone.
    /// A touch of the joystick takes over: it then works around the glide path. Letting go gives the approach back.
    /// </summary>
    public sealed class LandingHelp
    {
        /// <summary>Seconds after letting go before it takes the aircraft back.</summary>
        private const double Patience = 0.35;
        private const double Intercept = 32 * SimMath.Deg2Rad;
        private const double SteepestDescent = 12 * SimMath.Deg2Rad;
        private const double Hurry = 7 * SimMath.Deg2Rad;
        /// <summary>Metres before the touchdown point where the aircraft has to be lined up.</summary>
        private const double LinedUp = 700;

        private double _untouched;
        private double _course;

        /// <summary>From 0 in flight to 1 when set up to land: wheels down, slow, and on the way to the runway or over it.</summary>
        public double Share { get; private set; }
        /// <summary>Metres to the touchdown point while a landing is what comes next, or nothing.</summary>
        public double? ToGo { get; private set; }
        /// <summary>The middle of the joystick means "down the glide path" and not "level".</summary>
        public bool Descending { get; private set; }
        /// <summary>It is flying the aircraft.</summary>
        public bool Active { get; private set; }
        /// <summary>Path angle that leads down to the runway, radians.</summary>
        public double Slope { get; private set; }

        public void Reset()
        {
            Active = Descending = false;
            ToGo = null;
            Share = 0;
            _untouched = Patience;
        }

        /// <param name="wheels">The wheels are out, or waiting for the aircraft to slow down.</param>
        /// <param name="wanted">The player has this help switched on and is not climbing away.</param>
        /// <param name="touched">The player is steering.</param>
        public void Update(in RigidState state, in FlightTelemetry t, in RunwayAhead runway, bool wheels, bool wanted, bool touched,
            double dt)
        {
            _untouched = touched ? 0 : _untouched + dt;
            double around = wheels ? runway.Around(state.position) : 0;
            Share = around * PathGuard.Landing(t, wheels);
            double heading = Math.Atan2(runway.direction.y, runway.direction.x);
            double off = SimMath.WrapPi(t.track - heading);
            runway.Locate(state.position, out double along, out double aside);
            double speed = Math.Max(50, state.velocity.Magnitude), above = runway.aim.z - state.position.z;
            // A climb goes on for a moment.
            double top = above + 1.3 * Math.Max(0, -state.velocity.z);
            // Facing away it would be a detour nobody asked for. Once begun, it may swing out as far as it can still come back.
            bool begun = ToGo.HasValue;
            bool there = begun ? wheels && runway.valid && along < 16000 : around >= 0.5;
            double effort = Active ? 1 : begun ? 0.86 : 0.8;
            if (!there || Math.Abs(off) > (begun ? 1.85 : 1.55) || !Possible(runway, along, aside, top, off, speed, effort))
            {
                ToGo = null;
                Active = Descending = false;
                return;
            }

            double high = above - along * Math.Tan(runway.slope);
            ToGo = along;
            Descending = wanted;
            Active = wanted && !touched && (Active || _untouched >= Patience);
            _course = heading + Towards(aside, speed);
            Slope = -SimMath.Clamp(runway.slope + high / (5 * speed), 0, SteepestDescent);
        }

        // Angle at which to close in on the centreline.
        private static double Towards(double aside, double speed)
            => SimMath.Clamp(Math.Atan(aside / (5 * speed)), -Intercept, Intercept);

        // Whether a landing can still be made of this: low enough, and lined up in time. It flies the turn onto the centreline in
        // its head, a second at a time, because everything counts in it: the speed, the angle, the way out and the way back.
        // Less than full effort leaves room for whatever goes wrong.
        private static bool Possible(in RunwayAhead runway, double along, double aside, double above, double off, double speed,
            double effort)
        {
            if (along - PathGuard.WayDown(above, SteepestDescent) < (1.5 - 2.5 * effort) * runway.behind)
            {
                return false;
            }

            double needed = LinedUp * (2 - effort);
            while (Math.Abs(aside) > 30 || Math.Abs(off) > 0.1)
            {
                if (along < needed && (Math.Abs(aside) > 45 + 0.06 * Math.Max(0, along) || Math.Abs(off) > 0.35))
                {
                    return false;
                }

                if (along < -runway.behind)
                {
                    break;
                }

                off += SimMath.Clamp(0.9 * SimMath.WrapPi(Towards(aside, speed) - off), -effort * Hurry, effort * Hurry);
                along -= speed * Math.Cos(off);
                aside -= speed * Math.Sin(off);
                speed = Math.Max(SimMath.Lerp(75, 98, SimMath.SmoothStep(1800, 3600, along)), speed - 8);
            }

            return true;
        }

        /// <summary>Rate of turn that leads onto the centreline, radians per second.</summary>
        public double Turn(double track, double most)
        {
            double gentle = Math.Min(most, Hurry);
            return SimMath.Clamp(0.9 * SimMath.WrapPi(_course - track), -gentle, gentle);
        }
    }
}
