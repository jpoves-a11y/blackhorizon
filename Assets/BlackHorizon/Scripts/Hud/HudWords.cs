using BlackHorizon.Combat;
using BlackHorizon.Localisation;

namespace BlackHorizon.Hud
{
    /// <summary>The words of the flight display in the player's language, looked up once so that drawing creates no strings.</summary>
    public sealed class HudWords
    {
        public static readonly HudWords None = new HudWords(TextTable.None);

        public readonly string Fuel, Gear, Brakes, SpeedBrake, AutoPower;
        public readonly string PullUp, Stall, EngineOut, GearUp, SinkRate, Overspeed, GearSpeed, OverG, FuelLow, Bingo;
        public readonly string Damaged, Repaired;
        public readonly string GearButton, BrakeButton, WheelButton, SpeedBrakeButton;
        public readonly string CannonButton, MissileButton, BombButton, FlaresButton;
        public readonly string RadarTarget, LauncherTarget, GunTarget, DepotTarget, BoatTarget;
        public readonly string Targets, Points, Locked, Drop, Warned, Incoming, Turn;
        public readonly string Destroyed, AllDestroyed, Dodged, Fooled, NotReady, NoTarget, Empty, Hit, Loaded;
        public readonly string Flow, Nozzle, Temperature, Flaps, SpeedBrakeShort, Home, North, East, South, West;

        public HudWords(TextTable texts)
        {
            Fuel = texts["hud.fuel"];
            Gear = texts["hud.gear"];
            Brakes = texts["hud.brakes"];
            SpeedBrake = texts["hud.speedBrake"];
            AutoPower = texts["hud.autoPower"];
            PullUp = texts["hud.pullUp"];
            Stall = texts["hud.stall"];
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
            Targets = texts["hud.targets"];
            Points = texts["hud.points"];
            Locked = texts["hud.locked"];
            Drop = texts["hud.drop"];
            Warned = texts["hud.warned"];
            Incoming = texts["hud.incoming"];
            Turn = texts["hud.turn"];
            Destroyed = texts["hud.destroyed"];
            AllDestroyed = texts["hud.allDestroyed"];
            Dodged = texts["hud.dodged"];
            Fooled = texts["hud.fooled"];
            NotReady = texts["hud.notReady"];
            NoTarget = texts["hud.noTarget"];
            Empty = texts["hud.empty"];
            Hit = texts["hud.hit"];
            Loaded = texts["hud.loaded"];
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
