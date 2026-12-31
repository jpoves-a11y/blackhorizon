using BlackHorizon.Combat;
using BlackHorizon.Localisation;

namespace BlackHorizon.Hud
{
    /// <summary>The words of the flight display in the player's language, looked up once so that drawing creates no strings.</summary>
    public sealed class HudWords
    {
        public static readonly HudWords None = new HudWords(TextTable.None);

        public readonly string Speed, SpeedUnit, Height, Metres, Kilometres, FuelLeft, Turbo;
        public readonly string Fuel, Gear, Brakes, SpeedBrake, AutoPower;
        public readonly string PullUp, Stall, BrakeOff, EngineOut, GearUp, SinkRate, Overspeed, GearSpeed, OverG, FuelLow, Bingo;
        public readonly string Damaged, Repaired;
        /// <summary>For every <see cref="FlightPhysics.AirframeZone"/>: that it is damaged, and what that does.</summary>
        public readonly string[] Zones, ZoneNotes;
        public readonly string GearButton, BrakeButton, WheelButton, SpeedBrakeButton;
        public readonly string CannonButton, MissileButton, BombButton, FlaresButton;
        public readonly string RadarTarget, LauncherTarget, GunTarget, DepotTarget, BoatTarget, FighterTarget;
        public readonly string Targets, LastTarget, Fighters, Points, Fire, Drop, LetGo, LetGoTurn, MoveMark, TiltMark, ToDrop, Cancel, Warned, Incoming, Turn, Behind, ShakeOff;
        public readonly string Destroyed, AllDestroyed, ShakenOff, Dodged, Fooled, NotReady, NoTarget, Empty, TooLow, Cancelled, Hit, Loaded;
        public readonly string FighterComing, FightersComing, FighterDown, TheirFlares, SkyClear, Locked, GaveUp;
        public readonly string Flow, Nozzle, Temperature, Flaps, SpeedBrakeShort, Home, North, East, South, West;

        /// <summary>What stands before the decimal places.</summary>
        public char Point { get; }

        public HudWords(TextTable texts)
        {
            Point = texts.Numbers.NumberDecimalSeparator[0];
            Speed = texts["hud.speed"];
            SpeedUnit = texts["hud.kmh"];
            Height = texts["hud.height"];
            Metres = texts["hud.metres"];
            Kilometres = texts["hud.kilometres"];
            FuelLeft = texts["hud.fuelLeft"];
            Turbo = texts["hud.turbo"];
            Fuel = texts["hud.fuel"];
            Gear = texts["hud.gear"];
            Brakes = texts["hud.brakes"];
            SpeedBrake = texts["hud.speedBrake"];
            AutoPower = texts["hud.autoPower"];
            PullUp = texts["hud.pullUp"];
            Stall = texts["hud.stall"];
            BrakeOff = texts["hud.brakeOff"];
            EngineOut = texts["hud.engineOut"];
            GearUp = texts["hud.gearUp"];
            SinkRate = texts["hud.sinkRate"];
            Overspeed = texts["hud.overspeed"];
            GearSpeed = texts["hud.gearSpeed"];
            OverG = texts["hud.overG"];
            FuelLow = texts["hud.fuelLow"];
            Bingo = texts["hud.bingo"];
            Damaged = texts["hud.damaged"];
            Repaired = texts["hud.repaired"];
            Zones = new string[FlightPhysics.AirframeDamage.ZoneCount];
            ZoneNotes = new string[Zones.Length];
            for (int i = 0; i < Zones.Length; i++)
            {
                string key = $"hud.zone.{(FlightPhysics.AirframeZone)i}";
                Zones[i] = texts[key];
                ZoneNotes[i] = texts[key + ".note"];
            }

            GearButton = texts["button.gear"];
            BrakeButton = texts["button.brake"];
            WheelButton = texts["button.wheelBrake"];
            SpeedBrakeButton = texts["button.speedBrake"];
            CannonButton = texts["button.cannon"];
            MissileButton = texts["button.missile"];
            BombButton = texts["button.bomb"];
            FlaresButton = texts["button.flares"];
            RadarTarget = texts["hud.target.Radar"];
            LauncherTarget = texts["hud.target.Launcher"];
            GunTarget = texts["hud.target.Gun"];
            DepotTarget = texts["hud.target.Depot"];
            BoatTarget = texts["hud.target.Boat"];
            FighterTarget = texts["hud.target.Fighter"];
            Targets = texts["hud.targets"];
            LastTarget = texts["hud.targets.one"];
            Fighters = texts["hud.fighters"];
            Points = texts["hud.points"];
            Fire = texts["hud.fire"];
            Drop = texts["hud.drop"];
            LetGo = texts["hud.letGo"];
            LetGoTurn = texts["hud.letGoTurn"];
            MoveMark = texts["hud.moveMark"];
            TiltMark = texts["hud.tiltMark"];
            ToDrop = texts["hud.toDrop"];
            Cancel = texts["hud.cancel"];
            Warned = texts["hud.warned"];
            Incoming = texts["hud.incoming"];
            Turn = texts["hud.turn"];
            Behind = texts["hud.behind"];
            ShakeOff = texts["hud.shakeOff"];
            ShakenOff = texts["hud.shakenOff"];
            Destroyed = texts["hud.destroyed"];
            AllDestroyed = texts["hud.allDestroyed"];
            Dodged = texts["hud.dodged"];
            Fooled = texts["hud.fooled"];
            NotReady = texts["hud.notReady"];
            NoTarget = texts["hud.noTarget"];
            Empty = texts["hud.empty"];
            TooLow = texts["hud.tooLow"];
            Cancelled = texts["hud.cancelled"];
            Hit = texts["hud.hit"];
            Loaded = texts["hud.loaded"];
            FighterComing = texts["hud.fighterComing"];
            FightersComing = texts["hud.fightersComing"];
            FighterDown = texts["hud.fighterDown"];
            TheirFlares = texts["hud.theirFlares"];
            SkyClear = texts["hud.skyClear"];
            Locked = texts["hud.locked"];
            GaveUp = texts["hud.gaveUp"];
            Flow = texts["mfd.flow"];
            Nozzle = texts["mfd.nozzle"];
            Temperature = texts["mfd.temperature"];
            Flaps = texts["mfd.flaps"];
            SpeedBrakeShort = texts["mfd.speedBrake"];
            Home = texts["mfd.home"];
            North = texts["mfd.north"];
            East = texts["mfd.east"];
            South = texts["mfd.south"];
            West = texts["mfd.west"];
        }

        public string Target(TargetKind kind)
        {
            switch (kind)
            {
                case TargetKind.Radar: return RadarTarget;
                case TargetKind.Launcher: return LauncherTarget;
                case TargetKind.Gun: return GunTarget;
                case TargetKind.Depot: return DepotTarget;
                default: return BoatTarget;
            }
        }
    }
}
