using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Fighter aerodynamics from wind-tunnel tables.
    ///
    /// Below Mach 0.6 and inside -10..45 deg alpha, +/-30 deg beta this reproduces the
    /// Stevens and Lewis reduction of NASA TP-1538 exactly; a unit test checks it against the
    /// worked example in their book. Outside that envelope the tables are extended with Mach
    /// corrections and flat-plate behaviour so that high-speed flight and tumbling stay
    /// plausible, but those regions are estimates and not measured data.
    /// </summary>
    public sealed class TabulatedAeroModel : IAeroModel
    {
        private readonly AeroConfig _a;
        private readonly GeometryConfig _g;
        private readonly int _alphaCount;

        public TabulatedAeroModel(AeroConfig aero, GeometryConfig geometry)
        {
            _a = aero;
            _g = geometry;
            _alphaCount = aero.alpha.Length;
        }

        public void Evaluate(in AeroState s, in SurfacePositions d, out AeroCoefficients c)
        {
            double alphaDeg = s.alpha * SimMath.Rad2Deg;
            double betaDeg = s.beta * SimMath.Rad2Deg;
            double absBeta = Math.Abs(betaDeg);
            double betaSign = betaDeg < 0 ? -1 : 1;

            int ia = LookupTable.Locate(_a.alpha, alphaDeg, out double ta);
            int ie = LookupTable.Locate(_a.elevator, d.elevator, out double te);
            int ie0 = LookupTable.Locate(_a.elevator, 0, out double te0);
            int ib = LookupTable.Locate(_a.betaAbs, absBeta, out double tb);

            Compressibility(s.mach, out double waveDrag, out double liftFactor, out double acShift,
                out double controlFactor, out double dampingFactor);

            // Longitudinal, split into airframe and elevator parts so that only the elevator part
            // loses effectiveness at high Mach number.
            double cx0 = Alpha2D(_a.cx, ie0, te0, ia, ta);
            double cm0 = Alpha2D(_a.cm, ie0, te0, ia, ta);
            double cx = cx0 + (Alpha2D(_a.cx, ie, te, ia, ta) - cx0) * controlFactor;
            double cm = cm0 + (Alpha2D(_a.cm, ie, te, ia, ta) - cm0) * controlFactor;
            double cz = Alpha1D(_a.cz, ia, ta) * SideslipLiftFactor(betaDeg, absBeta) * liftFactor
                + _a.czElevatorFull * (d.elevator / _a.elevatorFullDeg) * controlFactor;

            // Lateral-directional.
            double sideslipGrowth = SideslipExtension(absBeta);
            double cl = betaSign * sideslipGrowth * LookupTable.Bilinear(_a.cl, _alphaCount, ib, tb, ia, ta);
            double cn = betaSign * sideslipGrowth * LookupTable.Bilinear(_a.cn, _alphaCount, ib, tb, ia, ta);
            double cy = _a.cyBetaPerDeg * (absBeta <= 30 ? betaDeg : betaSign * 30 * sideslipGrowth);

            EvaluateLateralControlPower(s, out LateralControlPower power);
            cl += power.clAileron * d.aileron + power.clRudder * d.rudder;
            cn += power.cnAileron * d.aileron + power.cnRudder * d.rudder;
            cy += (_a.cyAileronFull * (d.aileron / _a.aileronFullDeg)
                + _a.cyRudderFull * (d.rudder / _a.rudderFullDeg)) * controlFactor;

            // Beyond the tested range blend towards a flat plate that always weathervanes nose-first.
            double beyond = alphaDeg > 45 ? SimMath.SmoothStep(45, 65, alphaDeg)
                : alphaDeg < -10 ? SimMath.SmoothStep(10, 30, -alphaDeg) : 0;
            if (beyond > 0)
            {
                double sa = Math.Sin(s.alpha), ca = Math.Cos(s.alpha), cb = Math.Cos(s.beta);
                cx = SimMath.Lerp(cx, -0.06 * ca * cb, beyond);
                cz = SimMath.Lerp(cz, -2.0 * sa * cb * cb, beyond);
                cm = SimMath.Lerp(cm, -0.45 * sa * cb, beyond);
                cl = SimMath.Lerp(cl, -0.04 * Math.Sin(s.beta), beyond);
                cn = SimMath.Lerp(cn, 0.10 * Math.Sin(s.beta), beyond);
            }

            // Rate damping.
            double halfTime = 0.5 / Math.Max(s.airspeed, 1.0);
            double qHat = _g.meanChord * s.q * halfTime;
            double pHat = _g.wingSpan * s.p * halfTime;
            double rHat = _g.wingSpan * s.r * halfTime;
            cx += Alpha1D(_a.cxq, ia, ta) * qHat * dampingFactor;
            cz += Alpha1D(_a.czq, ia, ta) * qHat * dampingFactor;
            cy += (Alpha1D(_a.cyr, ia, ta) * rHat + Alpha1D(_a.cyp, ia, ta) * pHat) * dampingFactor;
            cl += (Alpha1D(_a.clr, ia, ta) * rHat + Alpha1D(_a.clp, ia, ta) * pHat) * dampingFactor;
            cm += Alpha1D(_a.cmq, ia, ta) * qHat * dampingFactor;
            cn += (Alpha1D(_a.cnr, ia, ta) * rHat + Alpha1D(_a.cnp, ia, ta) * pHat) * dampingFactor;

            AddConfigurationEffects(s, d, waveDrag, ref cx, ref cz, ref cm);

            // Transfer from the data's reference point to the actual centre of gravity.
            cm += cz * (_g.referenceCg - s.cg + acShift);
            cn -= cy * (_g.referenceCg - s.cg) * _g.meanChord / _g.wingSpan;

            c.cx = cx;
            c.cy = cy;
            c.cz = cz;
            c.cl = cl;
            c.cm = cm;
            c.cn = cn;
        }

        public void EvaluateLateralControlPower(in AeroState s, out LateralControlPower power)
        {
            int ia = LookupTable.Locate(_a.alpha, s.alpha * SimMath.Rad2Deg, out double ta);
            int ib = LookupTable.Locate(_a.beta, s.beta * SimMath.Rad2Deg, out double tb);
            Compressibility(s.mach, out _, out _, out _, out double controlFactor, out _);
            double perAileronDeg = controlFactor / _a.aileronFullDeg;
            double perRudderDeg = controlFactor / _a.rudderFullDeg;
            power.clAileron = LookupTable.Bilinear(_a.clAileron, _alphaCount, ib, tb, ia, ta) * perAileronDeg;
            power.cnAileron = LookupTable.Bilinear(_a.cnAileron, _alphaCount, ib, tb, ia, ta) * perAileronDeg;
            power.clRudder = LookupTable.Bilinear(_a.clRudder, _alphaCount, ib, tb, ia, ta) * perRudderDeg;
            power.cnRudder = LookupTable.Bilinear(_a.cnRudder, _alphaCount, ib, tb, ia, ta) * perRudderDeg;
        }

        public double SolveAlpha(double normalForceCoefficient, in AeroState s, in SurfacePositions d)
        {
            Evaluate(s, d, out AeroCoefficients now);
            Compressibility(s.mach, out _, out double liftFactor, out _, out _, out _);
            int ia = LookupTable.Locate(_a.alpha, s.alpha * SimMath.Rad2Deg, out double ta);
            double betaDeg = s.beta * SimMath.Rad2Deg;
            double scale = liftFactor * SideslipLiftFactor(betaDeg, Math.Abs(betaDeg));

            // Everything except the alpha-dependent table is assumed to stay as it is now.
            double remainder = now.cz - Alpha1D(_a.cz, ia, ta) * scale;
            double wanted = (-normalForceCoefficient - remainder) / scale;

            // cz falls monotonically with alpha up to the lift peak, so walk to the crossing.
            double[] cz = _a.cz;
            if (wanted >= cz[0])
            {
                return _a.alpha[0] * SimMath.Deg2Rad;
            }

            for (int i = 1; i < _alphaCount; i++)
            {
                if (cz[i] <= wanted)
                {
                    double t = (wanted - cz[i - 1]) / (cz[i] - cz[i - 1]);
                    return SimMath.Lerp(_a.alpha[i - 1], _a.alpha[i], t) * SimMath.Deg2Rad;
                }
            }

            return _a.alpha[_alphaCount - 1] * SimMath.Deg2Rad;
        }

        private void AddConfigurationEffects(in AeroState s, in SurfacePositions d, double waveDrag,
            ref double cx, ref double cz, ref double cm)
        {
            ConfigurationIncrements inc = _a.increments;
            double sa = Math.Sin(s.alpha), ca = Math.Cos(s.alpha);
            double drag = waveDrag + inc.storesDrag
                + inc.gearDrag * d.gear + inc.flapDrag * d.flap + inc.speedBrakeDrag * d.speedBrake;

            // Flaps only make lift while the flow is attached.
            double attached = 1 - SimMath.SmoothStep(20, 40, Math.Abs(s.alpha) * SimMath.Rad2Deg);
            double lift = inc.flapLift * d.flap * attached;
            cm += inc.gearPitch * d.gear + inc.flapPitch * d.flap * attached + inc.speedBrakePitch * d.speedBrake;

            if (s.wingHeight < _g.wingSpan * 1.5)
            {
                // Near the ground the trailing vortices cannot fully develop: induced drag drops
                // and the wing carries slightly more lift at the same angle of attack.
                double ratio = 16.0 * Math.Max(s.wingHeight, 0.1) / _g.wingSpan;
                double freeAir = ratio * ratio / (1 + ratio * ratio);
                double aspect = _g.wingSpan * _g.wingSpan / _g.wingArea;
                double clNow = cx * sa - cz * ca + lift;
                double induced = clNow * clNow / (Math.PI * aspect * _g.oswaldEfficiency);
                drag -= induced * (1 - freeAir);
                double extraLift = 0.35 * (1 - freeAir) * clNow * attached;
                lift += extraLift;
                cm -= 0.12 * extraLift;
            }

            cx += lift * sa - drag * ca;
            cz -= lift * ca + drag * sa;
        }

        private void Compressibility(double mach, out double waveDrag, out double liftFactor,
            out double acShift, out double controlFactor, out double dampingFactor)
        {
            CompressibilityConfig m = _a.compressibility;
            int i = LookupTable.Locate(m.mach, mach, out double t);
            int j = t > 0 ? i + 1 : i;
            waveDrag = SimMath.Lerp(m.waveDrag[i], m.waveDrag[j], t);
            liftFactor = SimMath.Lerp(m.liftFactor[i], m.liftFactor[j], t);
            acShift = SimMath.Lerp(m.acShift[i], m.acShift[j], t);
            controlFactor = SimMath.Lerp(m.controlFactor[i], m.controlFactor[j], t);
            dampingFactor = SimMath.Lerp(m.dampingFactor[i], m.dampingFactor[j], t);
        }

        private static double Alpha1D(double[] v, int i, double t) => t > 0 ? v[i] + (v[i + 1] - v[i]) * t : v[i];

        private double Alpha2D(double[] v, int row, double rowT, int col, double colT)
            => LookupTable.Bilinear(v, _alphaCount, row, rowT, col, colT);

        private static double SideslipLiftFactor(double betaDeg, double absBeta)
        {
            if (absBeta <= 30)
            {
                double b = betaDeg / 57.3;
                return 1 - b * b;
            }

            double cb = Math.Cos(betaDeg * SimMath.Deg2Rad);
            return 0.9679 * cb * cb;
        }

        // The tables stop at 30 deg of sideslip; side area keeps growing roughly with sin(beta).
        private static double SideslipExtension(double absBeta)
            => absBeta <= 30 ? 1 : Math.Sin(Math.Min(absBeta, 90) * SimMath.Deg2Rad) / 0.5;
    }
}
