using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using BlackHorizon.FlightPhysics;

internal static class Program
{
    private const double Dt = AircraftSimulation.StepSize;
    private static AircraftConfig _config;

    private static int Main(string[] args)
    {
        string root = Directory.GetCurrentDirectory();
        while (root != null && !Directory.Exists(Path.Combine(root, "Assets", "BlackHorizon")))
        {
            root = Path.GetDirectoryName(root);
        }

        string id = args.Length > 0 ? args[0] : "kestrel";
        string path = Path.Combine(root ?? ".", "Assets/BlackHorizon/Data/Aircraft", id + ".json");
        _config = JsonSerializer.Deserialize<AircraftConfig>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true });
        Console.WriteLine($"Flight test cards: {_config.displayName}\n");

        GroundHold();
        Takeoff("Takeoff, max AB, 60% fuel", 1.0, 0.6);
        Takeoff("Takeoff, max AB, full fuel", 1.0, 1.0);
        Takeoff("Takeoff, military, 60% fuel", 0.77, 0.6);
        Climb();
        LevelSpeed(500, 1.0);
        LevelSpeed(10000, 1.0);
        LevelSpeed(30000, 1.0);
        LevelSpeed(40000, 1.0);
        LevelSpeed(30000, 0.77);
        SustainedTurn(1000, 0.6);
        SustainedTurn(1000, 0.8);
        SustainedTurn(15000, 0.8);
        SustainedTurn(30000, 0.9);
        PullUp(5000, 250);
        PullUp(5000, 350);
        PullUp(5000, 450);
        PullUp(20000, 400);
        RollStep(10000, 250);
        RollStep(10000, 400);
        RollStep(10000, 550);
        SlowFlight(clean: true);
        SlowFlight(clean: false);
        ZoomClimb();
        Landing(0);
        Landing(15);
        Landing(0, shortField: true);
        Turbulence();
        Speed();
        return 0;
    }

    private static AircraftSimulation Create(WindSettings wind = null, ulong seed = 7)
        => new AircraftSimulation(_config, new FlatGround(), new WindField(wind, seed));

    private static AircraftSimulation Airborne(double altitudeFt, double knots, double fuel = 0.5, bool gear = false, WindSettings wind = null)
    {
        AircraftSimulation sim = Create(wind);
        double h = altitudeFt * SimMath.FeetToMetres;
        new StandardAtmosphere().Sample(h, out AtmosphereSample air);
        double tas = StandardAtmosphere.TrueFromCalibrated(knots * SimMath.KnotsToMs, air);
        sim.ResetInFlight(new Vec3d(0, 0, -h), 0, tas, 0, fuel, gear);
        return sim;
    }

    private static void Row(string name, string result) => Console.WriteLine($"{name,-38}{result}");

    private static void GroundHold()
    {
        AircraftSimulation sim = Create();
        sim.ResetOnGround(0, 0, 0, 0.6);
        double startHeight = sim.State.Altitude;
        var input = new PilotInput { gearDown = true, brakeLeft = 1, brakeRight = 1 };
        double settle = 0;
        for (double t = 0; t < 10; t += Dt)
        {
            sim.Step(input);
            settle = Math.Max(settle, Math.Abs(sim.State.Altitude - startHeight));
        }

        Vec3d p = sim.State.position;
        Row("Parked 10 s, brakes on, idle", $"crept {Math.Sqrt(p.x * p.x + p.y * p.y) * 100:F1} cm, strut movement {settle * 100:F2} cm, pitch {sim.Telemetry.pitch * SimMath.Rad2Deg:F2} deg");
    }

    private static void Takeoff(string name, double throttle, double fuel)
    {
        AircraftSimulation sim = Create();
        sim.ResetOnGround(0, 0, 0, fuel);
        var input = new PilotInput { gearDown = true, throttle = throttle, brakeLeft = 1, brakeRight = 1, turnCompensation = 1 };
        for (double t = 0; t < 6; t += Dt) sim.Step(input);
        double start = sim.State.position.x;
        input.brakeLeft = input.brakeRight = 0;
        double time = 0, rotate = 0;
        bool off = false;
        sim.EventRaised += e => off |= e.kind == FlightEventKind.Liftoff;
        double pitchMax = 0;
        while (!off && time < 60)
        {
            double rotationSpeed = 125 + 25 * fuel;
            input.pitch = sim.Telemetry.calibratedKnots > rotationSpeed ? 0.55 : 0;
            if (input.pitch > 0 && rotate == 0) rotate = sim.Telemetry.calibratedKnots;
            sim.Step(input);
            pitchMax = Math.Max(pitchMax, sim.Telemetry.pitch);
            time += Dt;
        }

        FlightTelemetry off1 = sim.Telemetry;
        double roll = sim.State.position.x - start;
        // Keep a little back-stick, then gear up, and check that it climbs away cleanly.
        double drift = 0;
        for (double t = 0; t < 12; t += Dt)
        {
            input.pitch = SimMath.Clamp((12 * SimMath.Deg2Rad - sim.Telemetry.pitch) * 4, -0.5, 0.5);
            if (t > 2) input.gearDown = false;
            sim.Step(input);
            drift = Math.Max(drift, Math.Abs(sim.State.position.y));
        }

        Row(name, $"rotate {rotate:F0} kt, lift-off {off1.calibratedKnots:F0} kt at {roll:F0} m / {time:F1} s, " +
            $"peak pitch {pitchMax * SimMath.Rad2Deg:F1} deg; +12 s: {sim.Telemetry.altitudeFt:F0} ft {sim.Telemetry.calibratedKnots:F0} kt, crashed={sim.Crashed}");
    }

    private static void Climb()
    {
        AircraftSimulation sim = Create();
        sim.ResetOnGround(0, 0, 0, 0.7);
        var input = new PilotInput { gearDown = true, throttle = 1, turnCompensation = 1 };
        double time = 0, best = 0, mark10 = 0;
        bool climbing = false;
        while (sim.Telemetry.altitudeFt < 30000 && time < 400)
        {
            FlightTelemetry t = sim.Telemetry;
            if (t.weightOnWheels) input.pitch = t.calibratedKnots > 140 ? 0.5 : 0;
            else
            {
                input.gearDown = false;
                // Accelerate to Mach 0.85 in a shallow climb, then pitch up and hold about Mach 0.9.
                climbing |= t.mach > 0.85;
                double targetPitch = climbing ? SimMath.Clamp(58 + (t.mach - 0.9) * 180, 15, 80) : 6;
                input.pitch = SimMath.Clamp((targetPitch * SimMath.Deg2Rad - t.pitch) * 1.2, -0.3, 0.45);
            }

            sim.Step(input);
            time += Dt;
            best = Math.Max(best, sim.Telemetry.verticalSpeedFpm);
            if (mark10 == 0 && sim.Telemetry.altitudeFt > 10000) mark10 = time;
        }

        Row("Brake release to 30,000 ft, max AB", $"{time:F0} s (10,000 ft at {mark10:F0} s), best climb {best:F0} ft/min, fuel left {sim.Telemetry.fuelFraction * 100:F0}%");
    }

    private static void LevelSpeed(double altitudeFt, double throttle)
    {
        AircraftSimulation sim = Airborne(altitudeFt, altitudeFt > 25000 ? 300 : 400);
        sim.InfiniteFuel = true;
        var input = new PilotInput { throttle = throttle, turnCompensation = 1 };
        double previous = 0;
        double elapsed = 0;
        for (int minute = 0; minute < 14; minute++)
        {
            for (double t = 0; t < 30; t += Dt)
            {
                double error = altitudeFt - sim.Telemetry.altitudeFt;
                double wantedGamma = SimMath.Clamp(error * 0.0004, -0.1, 0.1);
                input.pitch = SimMath.Clamp((wantedGamma - sim.Telemetry.gamma) * 2, -0.25, 0.25);
                sim.Step(input);
                elapsed += Dt;
            }

            if (Math.Abs(sim.Telemetry.mach - previous) < 0.001) break;
            previous = sim.Telemetry.mach;
        }

        Row($"Max level speed, {altitudeFt:F0} ft, {(throttle > 0.8 ? "AB" : "mil")}",
            $"Mach {sim.Telemetry.mach:F2}, {sim.Telemetry.calibratedKnots:F0} KCAS, alt error {sim.Telemetry.altitudeFt - altitudeFt:F0} ft, alpha {sim.Telemetry.alpha * SimMath.Rad2Deg:F1}, elevator {sim.Telemetry.surfaces.elevator:F1}");
    }

    private static void SustainedTurn(double altitudeFt, double mach)
    {
        // Search for the bank angle at which full afterburner just holds the speed.
        double lo = 1.2, hi = 9;
        for (int i = 0; i < 9; i++)
        {
            double n = 0.5 * (lo + hi);
            double rate = SpecificExcess(altitudeFt, mach, n);
            if (rate > 0) lo = n; else hi = n;
        }

        double load = 0.5 * (lo + hi);
        new StandardAtmosphere().Sample(altitudeFt * SimMath.FeetToMetres, out AtmosphereSample air);
        double v = mach * air.speedOfSound;
        double turn = SimMath.StandardGravity * Math.Sqrt(load * load - 1) / v * SimMath.Rad2Deg;
        Row($"Sustained turn, {altitudeFt:F0} ft, Mach {mach:F1}", $"{load:F1} g, {turn:F1} deg/s, radius {v / (turn * SimMath.Deg2Rad):F0} m");
    }

    private static double SpecificExcess(double altitudeFt, double mach, double load)
    {
        new StandardAtmosphere().Sample(altitudeFt * SimMath.FeetToMetres, out AtmosphereSample air);
        double knots = StandardAtmosphere.CalibratedAirspeed(StandardAtmosphere.ImpactPressure(air.pressure, mach)) * SimMath.MsToKnots;
        AircraftSimulation sim = Airborne(altitudeFt, knots);
        sim.InfiniteFuel = true;
        var input = new PilotInput { throttle = 1, turnCompensation = 0 };
        double bank = Math.Acos(1 / load);
        double startSpeed = 0;
        for (double t = 0; t < 12; t += Dt)
        {
            FlightTelemetry s = sim.Telemetry;
            input.roll = SimMath.Clamp((bank - s.roll) * 1.2, -0.6, 0.6);
            double level = (altitudeFt - s.altitudeFt) * 0.0003 - s.gamma;
            double wanted = (1 + level * 3) / Math.Max(Math.Cos(s.roll), 0.1);
            input.pitch = SimMath.Clamp((wanted - 1) / 8, -0.2, 1);
            if (Math.Abs(t - 8) < Dt) startSpeed = s.trueKnots;
            sim.Step(input);
        }

        return sim.Telemetry.trueKnots - startSpeed;
    }

    private static void PullUp(double altitudeFt, double knots)
    {
        AircraftSimulation sim = Airborne(altitudeFt, knots);
        var input = new PilotInput { throttle = 1, pitch = 1 };
        double maxG = 0, maxAlpha = 0, maxRate = 0, rise = 0, overshoot = 0;
        for (double t = 0; t < 3; t += Dt)
        {
            sim.Step(input);
            FlightTelemetry s = sim.Telemetry;
            maxG = Math.Max(maxG, s.loadFactor);
            maxAlpha = Math.Max(maxAlpha, s.alpha * SimMath.Rad2Deg);
            maxRate = Math.Max(maxRate, sim.State.angularVelocity.y * SimMath.Rad2Deg);
            double wanted = Math.Min(sim.Computer.LoadFactorCommand, 9);
            if (rise == 0 && s.loadFactor > 0.9 * Math.Min(9, wanted)) rise = t;
            overshoot = Math.Max(overshoot, s.loadFactor - 9);
        }

        Row($"Full aft stick, {altitudeFt:F0} ft, {knots:F0} kt", $"peak {maxG:F2} g, alpha {maxAlpha:F1} deg, pitch rate {maxRate:F0} deg/s, 90% g in {rise:F2} s, g overshoot {overshoot:F2}");
    }

    private static void RollStep(double altitudeFt, double knots)
    {
        AircraftSimulation sim = Airborne(altitudeFt, knots);
        var input = new PilotInput { throttle = sim.Telemetry.throttle, roll = 1 };
        double to90 = 0, peak = 0, beta = 0, turned = 0;
        for (double t = 0; t < 1.5; t += Dt)
        {
            sim.Step(input);
            double p = sim.State.angularVelocity.x;
            turned += p * Dt;
            peak = Math.Max(peak, p * SimMath.Rad2Deg);
            beta = Math.Max(beta, Math.Abs(sim.Telemetry.beta) * SimMath.Rad2Deg);
            if (to90 == 0 && turned > Math.PI / 2) to90 = t;
        }

        input.roll = 0;
        double bankAtRelease = 0, coast = 0;
        for (double t = 0; t < 1.5; t += Dt)
        {
            sim.Step(input);
            coast += sim.State.angularVelocity.x * Dt * SimMath.Rad2Deg;
        }

        bankAtRelease = sim.State.angularVelocity.x * SimMath.Rad2Deg;
        Row($"Full roll, {altitudeFt:F0} ft, {knots:F0} kt", $"90 deg in {to90:F2} s, peak {peak:F0} deg/s, max sideslip {beta:F1} deg, coast {coast:F0} deg, residual {bankAtRelease:F2} deg/s");
    }

    private static void SlowFlight(bool clean)
    {
        AircraftSimulation sim = Airborne(10000, clean ? 200 : 170, 0.3, !clean);
        var input = new PilotInput { throttle = 0, turnCompensation = 1, gearDown = !clean };
        double minSpeed = 999, alphaAtMin = 0, bankMax = 0;
        double approach = 0;
        for (double t = 0; t < 60; t += Dt)
        {
            FlightTelemetry s = sim.Telemetry;
            double error = 10000 - s.altitudeFt;
            input.pitch = SimMath.Clamp((SimMath.Clamp(error * 0.0006, -0.1, 0.15) - s.gamma) * 4, -1, 1);
            sim.Step(input);
            if (s.calibratedKnots < minSpeed && Math.Abs(error) < 60)
            {
                minSpeed = s.calibratedKnots;
                alphaAtMin = s.alpha * SimMath.Rad2Deg;
            }

            if (approach == 0 && s.alpha * SimMath.Rad2Deg >= 13) approach = s.calibratedKnots;
            bankMax = Math.Max(bankMax, Math.Abs(s.roll) * SimMath.Rad2Deg);
            if (error > 300) break;
        }

        Row(clean ? "Deceleration, clean" : "Deceleration, gear and flaps", $"level flight to {minSpeed:F0} kt at alpha {alphaAtMin:F1}; {approach:F0} kt at 13 deg alpha; wing drop {bankMax:F1} deg");
    }

    private static void ZoomClimb()
    {
        AircraftSimulation sim = Airborne(20000, 250);
        var input = new PilotInput { throttle = 0 };
        double minSpeed = 999, maxAlpha = 0, recovery = 0, maxRate = 0;
        double time = 0;
        for (; time < 60; time += Dt)
        {
            FlightTelemetry s = sim.Telemetry;
            input.pitch = time < 14 ? SimMath.Clamp((80 * SimMath.Deg2Rad - s.pitch) * 2, -1, 1) : 0;
            input.throttle = time < 14 ? 0 : 0.77;
            sim.Step(input);
            minSpeed = Math.Min(minSpeed, s.trueKnots);
            maxAlpha = Math.Max(maxAlpha, Math.Abs(s.alpha) * SimMath.Rad2Deg);
            maxRate = Math.Max(maxRate, sim.State.angularVelocity.Magnitude * SimMath.Rad2Deg);
            if (time > 14 && recovery == 0 && s.calibratedKnots > 180 && Math.Abs(s.alpha) * SimMath.Rad2Deg < 15) recovery = time - 14;
        }

        Row("Vertical zoom to zero speed, hands off", $"min speed {minSpeed:F0} kt, max alpha {maxAlpha:F0} deg, peak rate {maxRate:F0} deg/s, flying again after {recovery:F1} s, finite={sim.State.position.IsFinite}");
    }

    private static void Landing(double crosswindKnots, bool shortField = false)
    {
        var wind = new WindSettings { directionFromDeg = 90, surfaceSpeedKnots = crosswindKnots, aloftSpeedKnots = crosswindKnots };
        AircraftSimulation sim = Create(wind);
        const double Distance = 7000;
        double height = Distance * Math.Tan(3 * SimMath.Deg2Rad) + 1.7;
        sim.ResetInFlight(new Vec3d(-Distance, 0, -height), 0, 78, -3 * SimMath.Deg2Rad, 0.3, true);
        var input = new PilotInput { gearDown = true, turnCompensation = 1, throttle = sim.Telemetry.throttle };
        double sink = -1, touchX = 0, touchY = 0, touchSpeed = 0;
        string outcome = "no touchdown";
        sim.EventRaised += e =>
        {
            if (e.kind == FlightEventKind.Touchdown && sink < 0)
            {
                sink = e.severity;
                touchX = e.position.x;
                touchY = e.position.y;
                touchSpeed = sim.Telemetry.calibratedKnots;
                outcome = "landed";
            }
            else if (e.kind == FlightEventKind.Crash) outcome = "crashed: " + e.cause + " " + e.part;
        };

        double stopped = 0, time = 0, maxTouchBank = 0;
        while (time < 160 && !sim.Crashed && stopped == 0)
        {
            FlightTelemetry s = sim.Telemetry;
            Vec3d p = sim.State.position;
            if (sink < 0)
            {
                double agl = s.radarAltitudeFt * SimMath.FeetToMetres;
                double wantedGamma;
                if (agl > 9)
                {
                    double path = (-p.x) * Math.Tan(3 * SimMath.Deg2Rad);
                    wantedGamma = -3 * SimMath.Deg2Rad + SimMath.Clamp((path - agl) * 0.004, -0.04, 0.04);
                    double speedError = 13 - s.alpha * SimMath.Rad2Deg;
                    input.throttle = SimMath.Clamp(input.throttle + (-speedError * 0.02 - (s.axialG - Math.Sin(s.pitch)) * 0.2) * Dt * 3, 0, 0.77);
                }
                else
                {
                    wantedGamma = SimMath.Lerp(-0.5, -2.6, SimMath.Clamp01(agl / 9)) * SimMath.Deg2Rad;
                    input.throttle = Math.Max(0, input.throttle - 0.25 * Dt);
                }

                input.pitch = SimMath.Clamp((wantedGamma - s.gamma) * (agl > 9 ? 6 : 9), -0.8, 0.8);
                double wantedTrack = SimMath.Clamp(-p.y * 0.004 , -0.15, 0.15);
                double wantedBank = SimMath.Clamp((wantedTrack - s.track) * 2.5, -0.35, 0.35);
                input.roll = SimMath.Clamp((wantedBank - s.roll) * 1.6, -0.5, 0.5);
                input.yaw = 0;
            }
            else
            {
                maxTouchBank = Math.Max(maxTouchBank, Math.Abs(s.roll) * SimMath.Rad2Deg);
                input.throttle = 0;
                input.roll = SimMath.Clamp(-s.roll * 3, -1, 1);
                // Hold the nose up for aerodynamic braking, then lower it and use the wheel brakes.
                bool aero = !shortField && s.calibratedKnots > 100;
                input.pitch = aero ? SimMath.Clamp((14 * SimMath.Deg2Rad - s.pitch) * 14, 0, 1) : -0.1;
                input.speedBrake = 1;
                input.brakeLeft = input.brakeRight = aero ? 0 : 1;
                input.yaw = SimMath.Clamp(-(p.y * 0.01 + s.heading) * 4 - sim.State.angularVelocity.z * 1.5, -1, 1);
                if (s.groundSpeedKnots < 2) stopped = time;
            }

            if (Environment.GetEnvironmentVariable("TRACE") != null && ((int)(time * 240)) % 240 == 0)
            {
                Console.WriteLine($"   t={time:F1} x={p.x:F0} agl={s.radarAltitudeFt * 0.3048:F1} kt={s.calibratedKnots:F0} a={s.alpha * 57.3:F1} g={s.loadFactor:F2} gam={s.gamma * 57.3:F2} pitch={s.pitch * 57.3:F1} thr={input.throttle:F2} pow={s.enginePower:F0} stick={input.pitch:F2} cmdA={sim.Computer.AlphaCommand * 57.3:F1} el={s.surfaces.elevator:F1} gear={s.gear:F2}");
            }

            sim.Step(input);
            time += Dt;
        }

        double rollout = sim.State.position.x - touchX;
        Row(shortField ? "Landing, brakes from touchdown" : $"Landing, {crosswindKnots:F0} kt crosswind", $"{outcome}, {touchSpeed:F0} kt, sink {sink:F2} m/s, {touchY:F1} m off centre, roll-out {rollout:F0} m, end {sim.State.position.y:F1} m off centre");
    }

    private static void Turbulence()
    {
        foreach (double rms in new[] { 1.0, 3.0, 5.0 })
        {
            AircraftSimulation sim = Airborne(3000, 350, wind: new WindSettings { turbulenceRms = rms });
            var input = new PilotInput { turnCompensation = 1, throttle = sim.Telemetry.throttle };
            double sum = 0, peak = 0, bank = 0;
            int n = 0;
            for (double t = 0; t < 60; t += Dt)
            {
                sim.Step(input);
                double g = sim.Telemetry.loadFactor - 1;
                sum += g * g;
                n++;
                peak = Math.Max(peak, Math.Abs(g));
                bank = Math.Max(bank, Math.Abs(sim.Telemetry.roll) * SimMath.Rad2Deg);
            }

            Row($"Turbulence {rms:F0} m/s RMS, 350 kt", $"load factor RMS {Math.Sqrt(sum / n):F2} g, peak {peak:F2} g, bank wander {bank:F1} deg, altitude change {sim.Telemetry.altitudeFt - 3000:F0} ft");
        }
    }

    private static void Speed()
    {
        AircraftSimulation sim = Airborne(15000, 350, wind: new WindSettings { turbulenceRms = 1 });
        sim.InfiniteFuel = true;
        var input = new PilotInput { turnCompensation = 1, throttle = sim.Telemetry.throttle };
        for (int i = 0; i < 20000; i++) sim.Step(input);
        var watch = Stopwatch.StartNew();
        const int Steps = 200000;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Steps; i++) sim.Step(input);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Row("Cost", $"{watch.Elapsed.TotalMilliseconds * 1000 / Steps:F2} us per step on this machine, {bytes} bytes allocated in {Steps} steps, still flying={!sim.Crashed}");
    }
}
