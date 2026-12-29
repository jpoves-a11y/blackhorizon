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
    }
}
