using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// What an aircraft consists of when something hits it. The order is used by the model data and by both front ends, so
    /// new parts go to the end.
    /// </summary>
    public enum AirframePart
    {
        Fuselage,
        Nose,
        LeftWing,
        RightWing,
        /// <summary>The outer panel of a wing with what it carries.</summary>
        LeftTip,
        RightTip,
        LeftTail,
        RightTail,
        Fin,
        Engine,
        NoseGear,
        LeftGear,
        RightGear,
        /// <summary>From here on panels: they fall off by themselves when what carries them is badly hurt, and one flies on without.</summary>
        LeftFlap,
        RightFlap,
        LeftSlat,
        RightSlat,
        Rudder,
        LeftBrake,
        RightBrake,
    }

    /// <summary>
    /// Which parts an aircraft still has, how strong they are and what flying without the others feels like. It only keeps the
    /// books: <see cref="AircraftSimulation"/> decides what a contact does, and weapons decide what a hit does.
    /// </summary>
    public sealed class AirframeDamage
    {
        public const int PartCount = (int)AirframePart.RightBrake + 1;
        /// <summary>The parts whose loss is an accident, from the fuselage to the last leg.</summary>
        public const int Structural = (int)AirframePart.RightGear + 1;
        /// <summary>One bit per panel, for whoever wants to leave them out.</summary>
        public const uint Panels = ((1u << PartCount) - 1) & ~((1u << Structural) - 1);

        /// <summary>A part that is still there but full of holes counts for this share of its loss.</summary>
        private const double Holes = 0.35;
        /// <summary>Roll damping of the whole aircraft, and what one wing and one tip contribute to it.</summary>
        private const double RollDamping = 0.38;
        private const double WingDamping = 0.24;
        private const double TipDamping = 0.18;
        /// <summary>Directional stability and yaw damping that go with the fin.</summary>
        private const double FinStability = 0.21;
        private const double FinDamping = 0.24;
        /// <summary>How far the aerodynamic centre moves forward without one half of the tail, share of the chord.</summary>
        private const double TailShift = 0.05;
        /// <summary>Metres from the middle to where one half of the tail lifts.</summary>
        private const double TailArm = 1.7;

        private readonly PartConfig[] _parts = new PartConfig[PartCount];
        private readonly int[] _on = new int[PartCount];
        private readonly double[] _health = new double[PartCount];
        private readonly GeometryConfig _geometry;

        private double _liftLost;
        private double _rollFromLift;
        private double _drag;
        private double _yawFromDrag;
        private double _rollDampingLost;
        private double _aileronLost;
        private double _tailLost;
        private double _tailSide;
        private double _finLost;

        /// <summary>One bit per <see cref="AirframePart"/> that has come off.</summary>
        public uint Missing { get; private set; }
        /// <summary>True as soon as anything is not as it left the factory.</summary>
        public bool Any { get; private set; }
        /// <summary>Whoever sits in it can still decide where it goes.</summary>
        public bool Controllable { get; private set; } = true;
        /// <summary>1 whole to 0 out of control: how much the arcade scheme can still help.</summary>
        public double Authority { get; private set; } = 1;
        /// <summary>-1..1: the way the aircraft wants to turn by itself, positive to the right.</summary>
        public double Pull { get; private set; }
        /// <summary>0..1: how much it wanders from side to side without the tail to keep it straight.</summary>
        public double Wander { get; private set; }
        /// <summary>Share of the thrust that the engine still gives.</summary>
        public double Thrust { get; private set; } = 1;
        /// <summary>Share of its strength that the weaker wing still has.</summary>
        public double WingStrength { get; private set; } = 1;
        public bool Destroyed => _health[0] <= 0;

        public AirframeDamage(AircraftConfig config)
        {
            _geometry = config.geometry;
            foreach (PartConfig part in config.parts)
            {
                int index = (int)Parse(part.part);
                _parts[index] = part;
                _on[index] = string.IsNullOrEmpty(part.on) ? 0 : (int)Parse(part.on);
            }

            Repair();
        }

        public static AirframePart Parse(string name) => (AirframePart)Enum.Parse(typeof(AirframePart), name);

        public static uint Bit(AirframePart part) => 1u << (int)part;

        /// <summary>One bit for the part and for everything that hangs on it, whether it is still there or not.</summary>
        public uint With(AirframePart part)
        {
            uint bits = 0;
            for (int i = 0; i < PartCount; i++)
            {
                bits |= _parts[i] != null && HangsOn(i, (int)part) ? 1u << i : 0;
            }

            return bits;
        }

        /// <summary>What a part hangs on: another part or the fuselage.</summary>
        public AirframePart Carrier(AirframePart part) => (AirframePart)_on[(int)part];

        /// <summary>The data of a part, or null when this type of aircraft has no such part.</summary>
        public PartConfig Config(AirframePart part) => _parts[(int)part];

        public bool Has(AirframePart part) => _parts[(int)part] != null && (Missing & Bit(part)) == 0;

        /// <summary>1 whole, 0 gone.</summary>
        public double Health(AirframePart part) => Has(part) ? _health[(int)part] : 0;

        public void Repair()
        {
            Missing = 0;
            for (int i = 0; i < PartCount; i++)
            {
                _health[i] = 1;
            }

            Refresh();
        }

        /// <summary>
        /// Takes a share of its strength from a part. Returns the parts that came off, one bit each: a part takes along
        /// whatever hangs on it.
        /// </summary>
        public uint Hurt(AirframePart part, double share)
        {
            if (!Has(part) || !(share > 0) || Destroyed)
            {
                return 0;
            }

            ref double health = ref _health[(int)part];
            health = Math.Max(0, health - share);
            uint lost = 0;
            // The fuselage and the engine stay where they are. Without strength the first is a wreck and the second dead weight.
            if (health <= 0 && part != AirframePart.Fuselage && part != AirframePart.Engine)
            {
                lost = With(part);
            }

            for (int i = Structural; i < PartCount; i++)
            {
                if (_parts[i] != null && _on[i] == (int)part && health < _parts[i].holdsTo)
                {
                    lost |= 1u << i;
                }
            }

            lost &= ~Missing;
            Missing |= lost;
            Refresh();
            return lost;
        }

        private bool HangsOn(int part, int on)
        {
            while (part != on && part != 0)
            {
                part = _on[part];
            }

            return part == on;
        }

        // 1 for a part that is gone, a little for one with holes.
        private double Gone(AirframePart part) => _parts[(int)part] == null ? 0 : !Has(part) ? 1 : Holes * (1 - _health[(int)part]);

        private double Lost(AirframePart part) => _parts[(int)part] != null && !Has(part) ? 1 : 0;

        private void Refresh()
        {
            _liftLost = _rollFromLift = _drag = _yawFromDrag = 0;
            Any = Missing != 0;
            for (int i = 0; i < PartCount; i++)
            {
                PartConfig part = _parts[i];
                if (part == null)
                {
                    continue;
                }

                Any |= _health[i] < 1;
                double gone = Gone((AirframePart)i), side = Math.Sign(part.to.y);
                _liftLost += gone * part.lift;
                _rollFromLift += gone * part.lift * part.arm * side;
                _drag += gone * part.tornDrag;
                _yawFromDrag += gone * part.tornDrag * part.arm * side;
            }

            double leftWing = Gone(AirframePart.LeftWing), rightWing = Gone(AirframePart.RightWing);
            double leftTip = Gone(AirframePart.LeftTip), rightTip = Gone(AirframePart.RightTip);
            double leftTail = Gone(AirframePart.LeftTail), rightTail = Gone(AirframePart.RightTail);
            _rollDampingLost = WingDamping * (leftWing + rightWing) + TipDamping * (leftTip + rightTip);
            _aileronLost = 0.45 * (leftWing + rightWing);
            _tailLost = 0.5 * (leftTail + rightTail);
            _tailSide = 0.5 * (rightTail - leftTail);
            _finLost = Gone(AirframePart.Fin);

            Controllable = !Destroyed && Lost(AirframePart.LeftWing) + Lost(AirframePart.RightWing) == 0
                && Lost(AirframePart.LeftTail) + Lost(AirframePart.RightTail) < 2;
            double hurt = 0.20 * (leftTip + rightTip) + 0.30 * (leftWing + rightWing) + 0.22 * (leftTail + rightTail) + 0.30 * _finLost
                + 0.10 * Gone(AirframePart.Nose);
            Authority = Controllable ? Math.Max(0.3, 1 - hurt) : 0;
            Pull = SimMath.Clamp(0.34 * (rightTip - leftTip) + 0.45 * (rightWing - leftWing) + 0.12 * (rightTail - leftTail), -0.6, 0.6);
            Wander = 0.5 * _finLost + 0.35 * _tailLost;
            double engine = _health[(int)AirframePart.Engine];
            Thrust = _parts[(int)AirframePart.Engine] == null ? 1 : engine <= 0 ? 0 : SimMath.Lerp(0.45, 1, SimMath.SmoothStep(0, 0.6, engine));
            WingStrength = Math.Min(_health[(int)AirframePart.LeftWing], _health[(int)AirframePart.RightWing]);
        }

        /// <summary>What the air does to an aircraft that is no longer whole: added to the coefficients of the whole one.</summary>
        public void Disturb(ref AeroCoefficients c, in AeroState flow, in SurfacePositions surfaces, IAeroModel aero)
        {
            double lift = c.cz, halfTime = 0.5 * _geometry.wingSpan / Math.Max(flow.airspeed, 1);
            c.cz -= lift * _liftLost;
            // The wing that is left lifts its side, so the aircraft rolls towards the damage.
            c.cl += -lift * _rollFromLift / _geometry.wingSpan + RollDamping * _rollDampingLost * flow.p * halfTime;
            c.cx -= _drag;
            c.cn += _yawFromDrag / _geometry.wingSpan;

            if (_finLost > 0)
            {
                c.cn += _finLost * (-FinStability * Math.Sin(flow.beta) + FinDamping * flow.r * halfTime);
                c.cy *= 1 - 0.4 * _finLost;
            }

            if (_aileronLost > 0 || _finLost > 0)
            {
                aero.EvaluateLateralControlPower(flow, out LateralControlPower power);
                double aileron = surfaces.aileron * _aileronLost, rudder = surfaces.rudder * _finLost;
                c.cl -= power.clAileron * aileron + power.clRudder * rudder;
                c.cn -= power.cnAileron * aileron + power.cnRudder * rudder;
            }

            if (_tailLost > 0)
            {
                SurfacePositions still = surfaces;
                still.elevator = 0;
                aero.Evaluate(flow, still, out AeroCoefficients neutral);
                aero.Evaluate(flow, surfaces, out AeroCoefficients whole);
                double tailLift = whole.cz - neutral.cz;
                c.cm -= (whole.cm - neutral.cm) * _tailLost + lift * TailShift * 2 * _tailLost;
                c.cz -= tailLift * _tailLost;
                c.cl -= tailLift * _tailSide * TailArm / _geometry.wingSpan;
            }
        }
    }
}
