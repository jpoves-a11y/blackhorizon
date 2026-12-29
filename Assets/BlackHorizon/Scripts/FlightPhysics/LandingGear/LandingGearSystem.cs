using System;

namespace BlackHorizon.FlightPhysics
{
    public struct StrutState
    {
        /// <summary>Metres of oleo travel used.</summary>
        public double compression;
        /// <summary>Vertical load, newtons.</summary>
        public double load;
        public bool onGround;
        /// <summary>Steering angle in degrees, positive right.</summary>
        public double steerDeg;
        /// <summary>Wheel rotation for the renderer, radians and rad/s.</summary>
        public double wheelAngle;
        public double wheelSpeed;
        /// <summary>0 rolling freely, 1 sliding: drives tyre smoke and squeal.</summary>
        public double skid;
        public SurfaceKind surface;
        /// <summary>Torn off or folded.</summary>
        public bool broken;
        /// <summary>The wheel ploughs through water, which does not carry it.</summary>
        public bool wet;
        /// <summary>Closing speed when it touched in this step, 0 while it stays on the ground, m/s.</summary>
        public double touchdownSpeed;

        internal bool anchored;
        internal Vec3d anchor;
    }

    public struct GearForces
    {
        /// <summary>Body axes about the centre of gravity.</summary>
        public Vec3d force;
        public Vec3d moment;
        public bool anyOnGround;
        public bool mainOnGround;
        /// <summary>Largest closing speed among struts touching for the first time this step, m/s.</summary>
        public double touchdownSpeed;
        public bool bottomedOut;
    }

    /// <summary>Oleo struts, tyres, brakes, steering and gear extension.</summary>
    public sealed class LandingGearSystem
    {
        private const double CreepSpeed = 0.08;
        /// <summary>Below this ground speed a braked tyre sticks to the spot where it stopped.</summary>
        private const double AnchorSpeed = 0.12;
        private const double AnchorStiffness = 25.0;
        private const double AnchorDamping = 1.6;
        /// <summary>Drag of a wheel in water, newtons at 1 m/s.</summary>
        private const double WaterDrag = 8;

        private readonly GearConfig _c;
        private readonly StrutState[] _struts;

        public StrutState[] Struts => _struts;
        /// <summary>0 up and locked, 1 down and locked.</summary>
        public double Position { get; private set; } = 1;
        public bool DownAndLocked => Position >= 1;
        /// <summary>At least one leg is broken.</summary>
        public bool Collapsed { get; private set; }

        public LandingGearSystem(GearConfig config)
        {
            _c = config;
            _struts = new StrutState[config.struts.Length];
        }

        public void Reset(bool down)
        {
            Position = down ? 1 : 0;
            Collapsed = false;
            Array.Clear(_struts, 0, _struts.Length);
        }

        /// <summary>One leg no longer carries anything.</summary>
        public void Break(int strut)
        {
            _struts[strut] = new StrutState { broken = true };
            Collapsed = true;
        }

        public void Repair()
        {
            Collapsed = false;
            for (int i = 0; i < _struts.Length; i++)
            {
                _struts[i].broken = false;
            }
        }

        public void StepExtension(bool commandedDown, bool weightOnWheels, double dt)
        {
            // The handle is locked while the struts are compressed.
            double target = commandedDown || weightOnWheels ? 1 : 0;
            Position = SimMath.MoveTowards(Position, target, dt / _c.extendSeconds);
        }

        /// <summary>Forces of all wheels. A null ground means there is none within reach.</summary>
        public GearForces Step(in RigidState body, IGroundModel ground, double steering, double brakeLeft,
            double brakeRight, double dt)
        {
            GearForces total = default;
            bool usable = ground != null && Position > 0.98;
            double groundSpeed = Math.Sqrt(body.velocity.x * body.velocity.x + body.velocity.y * body.velocity.y);
            double steerLimit = SimMath.Lerp(_c.steeringMaxDeg, _c.steeringHighSpeedDeg, SimMath.SmoothStep(4, 40, groundSpeed));

            for (int i = 0; i < _struts.Length; i++)
            {
                StrutConfig strut = _c.struts[i];
                ref StrutState state = ref _struts[i];
                bool wasOnGround = state.onGround;
                state.onGround = false;
                state.load = 0;
                state.skid = 0;
                state.touchdownSpeed = 0;
                state.wet = false;
                double steerTarget = strut.steerable ? steering * steerLimit : 0;
                state.steerDeg = SimMath.MoveTowards(state.steerDeg, steerTarget, 60 * dt);

                if (usable && !state.broken)
                {
                    double brake = strut.side < 0 ? brakeLeft : strut.side > 0 ? brakeRight : 0.5 * (brakeLeft + brakeRight);
                    Contact(body, ground, strut, ref state, brake * strut.brakeFactor, wasOnGround, dt, ref total);
                }
                else
                {
                    state.compression = 0;
                }

                if (!state.onGround)
                {
                    state.anchored = false;
                    state.compression = SimMath.MoveTowards(state.compression, 0, 1.5 * dt);
                    state.wheelSpeed = SimMath.Damp(state.wheelSpeed, 0, 0.35, dt);
                }

                state.wheelAngle = SimMath.WrapPi(state.wheelAngle + state.wheelSpeed * dt);
            }

            return total;
        }

        private static void Contact(in RigidState body, IGroundModel ground, StrutConfig strut, ref StrutState state,
            double brake, bool wasOnGround, double dt, ref GearForces total)
        {
            Vec3d tyre = body.position + body.attitude.Rotate(strut.contact);
            ground.Sample(tyre.x, tyre.y, out GroundSample surface);
            double depth = (surface.elevation + tyre.z) * -surface.normal.z;
            if (depth <= 0)
            {
                return;
            }

            Vec3d down = -surface.normal;
            double alignment = Vec3d.Dot(body.attitude.Rotate(new Vec3d(0, 0, 1)), down);
            if (alignment < 0.35)
            {
                return;
            }

            double compression = depth / alignment;
            Vec3d arm = strut.contact - new Vec3d(0, 0, Math.Min(compression, strut.stroke));
            Vec3d velocity = body.velocity + body.attitude.Rotate(Vec3d.Cross(body.angularVelocity, arm));
            if (surface.surface == SurfaceKind.Water)
            {
                state.wet = true;
                Vec3d drag = body.attitude.InverseRotate(velocity * (-WaterDrag * velocity.Magnitude));
                total.force += drag;
                total.moment += Vec3d.Cross(arm, drag);
                return;
            }

            double closing = Vec3d.Dot(velocity, down);
            double rate = closing / alignment;

            double damping = rate > 0 ? strut.damperCompression : strut.damperRebound;
            // Ease the damper in over the first centimetres; a real oleo has an orifice, not a step.
            double load = strut.spring * compression + damping * rate * SimMath.Clamp01(compression / 0.03);
            if (compression > strut.stroke)
            {
                load += strut.spring * 9 * (compression - strut.stroke);
                total.bottomedOut = true;
            }

            load = Math.Max(0, load);
            if (!wasOnGround)
            {
                state.touchdownSpeed = closing;
                total.touchdownSpeed = Math.Max(total.touchdownSpeed, closing);
            }

            state.onGround = true;
            state.compression = compression;
            state.load = load;
            state.surface = surface.surface;

            // Tyre axes in the ground plane.
            double steer = state.steerDeg * SimMath.Deg2Rad;
            Vec3d heading = body.attitude.Rotate(new Vec3d(Math.Cos(steer), Math.Sin(steer), 0));
            Vec3d forward = (heading - down * Vec3d.Dot(heading, down)).Normalized;
            Vec3d right = Vec3d.Cross(down, forward);
            double along = Vec3d.Dot(velocity, forward);
            double across = Vec3d.Dot(velocity, right);

            double peak = SurfaceFriction.Peak(surface.surface, surface.wetness);
            double slip = Math.Atan2(across, Math.Max(Math.Abs(along), 2.0));
            double lateral = -peak * Saturate(slip / 0.14);
            double rolling = SurfaceFriction.RollingResistance(surface.surface) * Saturate(along / 0.3);
            double braking = brake * peak * Saturate(along / CreepSpeed);
            double longitudinal = -(rolling + braking);

            HoldStill(tyre, forward, right, along, across, brake, peak, ref state, ref longitudinal, ref lateral);

            double demand = Math.Sqrt(lateral * lateral + longitudinal * longitudinal);
            if (demand > peak)
            {
                lateral *= peak / demand;
                longitudinal *= peak / demand;
            }

            // Spin-up: the tyre slides until it matches ground speed, which is where touchdown smoke comes from.
            double freeSpeed = along / Math.Max(strut.tyreRadius, 0.05);
            double mismatch = Math.Abs(freeSpeed - state.wheelSpeed) * strut.tyreRadius;
            state.wheelSpeed = SimMath.Damp(state.wheelSpeed, freeSpeed, 9, dt);
            double speed = Math.Abs(along) + Math.Abs(across);
            state.skid = speed < 3 ? 0 : Math.Max(SimMath.Clamp01(mismatch / 40), SimMath.Clamp01((Math.Abs(slip) - 0.1) / 0.15));

            Vec3d force = surface.normal * load + forward * (longitudinal * load) + right * (lateral * load);
            Vec3d bodyForce = body.attitude.InverseRotate(force);
            total.force += bodyForce;
            total.moment += Vec3d.Cross(arm, bodyForce);
            total.anyOnGround = true;
            total.mainOnGround |= strut.side != 0;
        }

        // Velocity-based friction can only resist motion, so on its own a parked aircraft drifts
        // under idle thrust. A spring to the stopping point gives true static friction.
        private static void HoldStill(in Vec3d tyre, in Vec3d forward, in Vec3d right, double along, double across,
            double brake, double peak, ref StrutState state, ref double longitudinal, ref double lateral)
        {
            bool still = brake > 0.1 && Math.Abs(along) < AnchorSpeed && Math.Abs(across) < AnchorSpeed;
            if (!still)
            {
                state.anchored = false;
                return;
            }

            if (!state.anchored)
            {
                state.anchored = true;
                state.anchor = tyre;
            }

            Vec3d offset = tyre - state.anchor;
            double limit = Math.Min(peak, brake * peak + 0.05);
            longitudinal = SimMath.Clamp(-AnchorStiffness * Vec3d.Dot(offset, forward) - AnchorDamping * along, -limit, limit);
            lateral = SimMath.Clamp(-AnchorStiffness * Vec3d.Dot(offset, right) - AnchorDamping * across, -peak, peak);
        }

        private static double Saturate(double v) => v >= 1 ? 1 : v <= -1 ? -1 : v * (1.5 - 0.5 * v * v);
    }
}
