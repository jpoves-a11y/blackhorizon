using System;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;

namespace BlackHorizon.Gameplay
{
    public enum QualityTier
    {
        /// <summary>Chosen from the device.</summary>
        Automatic,
        Low,
        Medium,
        High,
        Ultra,
    }

    /// <summary>Everything on the settings screen. Stored as one document.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        /// <summary>2: the arcade scheme took the place of the assisted one.</summary>
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public LanguageChoice language = LanguageChoice.Automatic;
        public ControlSettings controls = new ControlSettings();
        public DisplaySettings display = new DisplaySettings();
        public QualityTier quality = QualityTier.Automatic;
        /// <summary>0 lets the device decide between 30 and 60.</summary>
        public int frameRate;
        public double masterVolume = 0.8;
        public double engineVolume = 1.0;
        public double effectsVolume = 1.0;
        public double musicVolume = 1.0;
        /// <summary>The pages of the story turn by themselves, each after the time it takes to read it. Otherwise one taps.</summary>
        public bool autoPages;
        public bool guidance = true;
        public bool firstFlightDone;
        /// <summary>How hard the opponents make it.</summary>
        public Difficulty difficulty = Difficulty.Easy;

        public void Sanitise()
        {
            controls ??= new ControlSettings();
            if (version < 2)
            {
                // Whatever was chosen among the old schemes, the new one deserves to be tried first.
                var fresh = new ControlSettings();
                controls.scheme = fresh.scheme;
                controls.stickSensitivity = fresh.stickSensitivity;
            }

            version = CurrentVersion;
            controls.Sanitise();
            display ??= new DisplaySettings();
            display.Sanitise();
            if (!Enum.IsDefined(typeof(LanguageChoice), language))
            {
                language = LanguageChoice.Automatic;
            }

            if (!Enum.IsDefined(typeof(QualityTier), quality))
            {
                quality = QualityTier.Automatic;
            }

            if (!Enum.IsDefined(typeof(Difficulty), difficulty))
            {
                difficulty = Difficulty.Easy;
            }

            frameRate = frameRate == 30 || frameRate == 60 || frameRate == 120 ? frameRate : 0;
            masterVolume = Volume(masterVolume, 0.8);
            engineVolume = Volume(engineVolume, 1);
            effectsVolume = Volume(effectsVolume, 1);
            musicVolume = Volume(musicVolume, 1);
        }

        private static double Volume(double v, double fallback) => double.IsNaN(v) ? fallback : SimMath.Clamp01(v);
    }

    /// <summary>What the pilot has done so far. The statistics screen shows it.</summary>
    [Serializable]
    public sealed class PilotLog
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public double flightSeconds;
        public int takeoffs;
        public int landings;
        public int superbLandings;
        public int bestScore;
        public double softestSinkFpm;
        public int aircraftLost;
        public double topMach;
        public double topAltitudeFt;
        public double topLoadFactor;
        public int targetsDestroyed;
        /// <summary>Missiles that were dodged or went for the flares.</summary>
        public int missilesBeaten;
        public int fightersDowned;

        public void Record(in LandingReport r)
        {
            landings++;
            superbLandings += r.grade == LandingGrade.Superb ? 1 : 0;
            bestScore = Math.Max(bestScore, r.score);
            softestSinkFpm = softestSinkFpm <= 0 ? r.sinkFpm : Math.Min(softestSinkFpm, r.sinkFpm);
        }

        public void Record(in FlightTelemetry t, double dt)
        {
            if (t.weightOnWheels)
            {
                return;
            }

            flightSeconds += dt;
            topMach = Math.Max(topMach, t.mach);
            topAltitudeFt = Math.Max(topAltitudeFt, t.altitudeFt);
            topLoadFactor = Math.Max(topLoadFactor, t.loadFactor);
        }

        public void Sanitise()
        {
            version = CurrentVersion;
            flightSeconds = double.IsNaN(flightSeconds) ? 0 : Math.Max(0, flightSeconds);
            takeoffs = Math.Max(0, takeoffs);
            landings = Math.Max(0, landings);
            bestScore = Math.Max(0, Math.Min(100, bestScore));
            targetsDestroyed = Math.Max(0, targetsDestroyed);
            missilesBeaten = Math.Max(0, missilesBeaten);
            fightersDowned = Math.Max(0, fightersDowned);
        }
    }
}
