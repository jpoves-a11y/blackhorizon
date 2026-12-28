using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    public enum PropKind
    {
        ControlTower,
        Hangar,
        MaintenanceHangar,
        SquadronBuilding,
        Shelter,
        FuelTank,
        FireStation,
        RadarDome,
        Windsock,
        Lighthouse,
        House,
        Barn,
        ParkedAircraft,
        FuelTruck,
        FloodLight,
    }

    /// <summary>One object placed by hand. Heading in degrees, clockwise from north.</summary>
    public readonly struct PropPlacement
    {
        public readonly PropKind Kind;
        public readonly double North;
        public readonly double East;
        public readonly double HeadingDeg;
        public readonly double Scale;

        public PropPlacement(PropKind kind, double north, double east, double headingDeg, double scale = 1)
        {
            Kind = kind;
            North = north;
            East = east;
            HeadingDeg = headingDeg;
            Scale = scale;
        }
    }

    public enum LightKind
    {
        RunwayEdge,
        RunwayCentre,
        RunwayThreshold,
        RunwayEnd,
        Approach,
        ApproachStrobe,
        Taxiway,
        Papi,
        Obstacle,
        Beacon,
    }

    /// <summary>A lamp on the airfield, in metres north, east and up from the plate.</summary>
    public readonly struct LampPlacement
    {
        public readonly LightKind Kind;
        public readonly double North;
        public readonly double East;
        public readonly double Up;
        /// <summary>Direction the lamp shines towards, degrees. Negative: all around.</summary>
        public readonly double HeadingDeg;
        /// <summary>Order in a flashing sequence, or the switching angle of a PAPI unit in degrees.</summary>
        public readonly double Parameter;

        public LampPlacement(LightKind kind, double north, double east, double up, double headingDeg, double parameter = 0)
        {
            Kind = kind;
            North = north;
            East = east;
            Up = up;
            HeadingDeg = headingDeg;
            Parameter = parameter;
        }
    }

    /// <summary>An axis-aligned paved area on the plate, metres.</summary>
    public readonly struct PavedArea
    {
        public readonly double South;
        public readonly double North;
        public readonly double West;
        public readonly double East;
        public readonly SurfaceKind Surface;
        /// <summary>Paved with concrete slabs instead of asphalt.</summary>
        public readonly bool Concrete;

        public PavedArea(double south, double north, double west, double east, SurfaceKind surface, bool concrete = false)
        {
            South = south;
            North = north;
            West = west;
            East = east;
            Surface = surface;
            Concrete = concrete;
        }

        public bool Contains(double north, double east) => north >= South && north <= North && east >= West && east <= East;
    }

    /// <summary>
    /// Calder Point Air Station. The origin of the world is the centre of runway 09/27.
    /// Everything about the base that both gameplay and rendering need is defined here once.
    /// </summary>
    public static class AirfieldLayout
    {
        public const double Elevation = 28;
        public const double RunwayLength = 3000;
        public const double RunwayWidth = 45;
        public const double RunwayShoulder = 7.5;
        public const double RunwayHalf = RunwayLength / 2;
        public const double TaxiwayNorth = 190;
        public const double TaxiwayWidth = 23;

        // The levelled plate. Its edges lie on the terrain grid, so meshes meet exactly.
        public const double PlateEast = 2048;
        public const double PlateNorth = 768;
        public const double PlateSouth = -512;

        public static readonly PavedArea[] Paved =
        {
            new PavedArea(-30, 30, -RunwayHalf, RunwayHalf, SurfaceKind.Runway),
            new PavedArea(-30, 30, -RunwayHalf - 120, -RunwayHalf, SurfaceKind.Taxiway),
            new PavedArea(-30, 30, RunwayHalf, RunwayHalf + 120, SurfaceKind.Taxiway),
            new PavedArea(178.5, 201.5, -1512, 1512, SurfaceKind.Taxiway),
            new PavedArea(30, 178.5, -1512, -1487, SurfaceKind.Taxiway),
            new PavedArea(30, 178.5, -762, -738, SurfaceKind.Taxiway),
            new PavedArea(30, 178.5, -12, 12, SurfaceKind.Taxiway),
            new PavedArea(30, 178.5, 738, 762, SurfaceKind.Taxiway),
            new PavedArea(30, 178.5, 1487, 1512, SurfaceKind.Taxiway),
            new PavedArea(201.5, 250, -212, -188, SurfaceKind.Taxiway),
            new PavedArea(201.5, 250, 288, 312, SurfaceKind.Taxiway),
            new PavedArea(250, 440, -420, 620, SurfaceKind.Taxiway, concrete: true),
            // Dispersal with hardened shelters.
            new PavedArea(201.5, 330, 890, 910, SurfaceKind.Taxiway),
            new PavedArea(330, 350, 760, 1300, SurfaceKind.Taxiway),
            new PavedArea(350, 385, 790, 830, SurfaceKind.Taxiway, concrete: true),
            new PavedArea(350, 385, 930, 970, SurfaceKind.Taxiway, concrete: true),
            new PavedArea(350, 385, 1070, 1110, SurfaceKind.Taxiway, concrete: true),
            new PavedArea(350, 385, 1210, 1250, SurfaceKind.Taxiway, concrete: true),
            // Roads to the fuel depot and the radar.
            new PavedArea(330, 338, -760, -420, SurfaceKind.Taxiway),
            new PavedArea(338, 480, -764, -756, SurfaceKind.Taxiway),
        };

        public static readonly PropPlacement[] Props =
        {
            new PropPlacement(PropKind.Hangar, 474, -330, 180),
            new PropPlacement(PropKind.Hangar, 474, -240, 180),
            new PropPlacement(PropKind.Hangar, 474, -150, 180),
            new PropPlacement(PropKind.MaintenanceHangar, 486, 520, 180),
            new PropPlacement(PropKind.ControlTower, 476, 110, 180),
            new PropPlacement(PropKind.SquadronBuilding, 478, 250, 180),
            new PropPlacement(PropKind.FireStation, 468, -30, 180),
            new PropPlacement(PropKind.Shelter, 408, 810, 180),
            new PropPlacement(PropKind.Shelter, 408, 950, 180),
            new PropPlacement(PropKind.Shelter, 408, 1090, 180),
            new PropPlacement(PropKind.Shelter, 408, 1230, 180),
            new PropPlacement(PropKind.FuelTank, 480, -800, 0),
            new PropPlacement(PropKind.FuelTank, 480, -830, 0),
            new PropPlacement(PropKind.FuelTank, 510, -800, 0),
            new PropPlacement(PropKind.FuelTank, 510, -830, 0),
            new PropPlacement(PropKind.RadarDome, 600, -1050, 0),
            new PropPlacement(PropKind.Windsock, 95, -1180, 0),
            new PropPlacement(PropKind.Windsock, 95, 1180, 0),
            new PropPlacement(PropKind.ParkedAircraft, 392, -290, 180),
            new PropPlacement(PropKind.ParkedAircraft, 392, -262, 180),
            new PropPlacement(PropKind.ParkedAircraft, 392, -234, 180),
            new PropPlacement(PropKind.ParkedAircraft, 392, 380, 180),
            new PropPlacement(PropKind.FuelTruck, 366, -208, 95),
            new PropPlacement(PropKind.FuelTruck, 398, 430, 200),
            new PropPlacement(PropKind.FloodLight, 446, -380, 180),
            new PropPlacement(PropKind.FloodLight, 446, -100, 180),
            new PropPlacement(PropKind.FloodLight, 446, 180, 180),
            new PropPlacement(PropKind.FloodLight, 446, 400, 180),
        };

        /// <summary>Lighthouses of the first flight, in order: east, north in metres.</summary>
        public static readonly double[,] Lighthouses =
        {
            { -2650, 700 },
            { -8250, 2900 },
            { -12600, 5500 },
            { -11000, -4700 },
        };

        /// <summary>Surface on the plate, or grass where nothing is paved.</summary>
        public static SurfaceKind SurfaceAt(double north, double east)
        {
            foreach (PavedArea area in Paved)
            {
                if (area.Contains(north, east))
                {
                    return area.Surface;
                }
            }

            return SurfaceKind.Grass;
        }

        public static bool OnPlate(double north, double east)
            => Math.Abs(east) <= PlateEast && north <= PlateNorth && north >= PlateSouth;

        /// <summary>Every lamp on the field. Built once at load time.</summary>
        public static List<LampPlacement> BuildLamps()
        {
            var lamps = new List<LampPlacement>(900);
            for (double e = -RunwayHalf; e <= RunwayHalf; e += 60)
            {
                lamps.Add(new LampPlacement(LightKind.RunwayEdge, 24.5, e, 0.35, -1));
                lamps.Add(new LampPlacement(LightKind.RunwayEdge, -24.5, e, 0.35, -1));
            }

            for (double e = -RunwayHalf + 30; e < RunwayHalf; e += 30)
            {
                lamps.Add(new LampPlacement(LightKind.RunwayCentre, 0, e, 0.05, -1));
            }

            for (int i = -8; i <= 8; i++)
            {
                double n = i * 2.8;
                lamps.Add(new LampPlacement(LightKind.RunwayThreshold, n, -RunwayHalf, 0.25, 270));
                lamps.Add(new LampPlacement(LightKind.RunwayEnd, n, -RunwayHalf - 1, 0.25, 90));
                lamps.Add(new LampPlacement(LightKind.RunwayThreshold, n, RunwayHalf, 0.25, 90));
                lamps.Add(new LampPlacement(LightKind.RunwayEnd, n, RunwayHalf + 1, 0.25, 270));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                double facing = side < 0 ? 270 : 90;
                for (int i = 1; i <= 15; i++)
                {
                    double e = side * (RunwayHalf + i * 36);
                    if (Math.Abs(e) > PlateEast - 4)
                    {
                        break;
                    }

                    for (int k = -2; k <= 2; k++)
                    {
                        lamps.Add(new LampPlacement(LightKind.Approach, k * 1.4, e, 0.6, facing));
                    }

                    lamps.Add(new LampPlacement(LightKind.ApproachStrobe, 0, e + side * 8, 0.7, facing, 15 - i));
                    if (i == 9)
                    {
                        for (int k = 3; k <= 11; k++)
                        {
                            lamps.Add(new LampPlacement(LightKind.Approach, k * 1.9, e, 0.6, facing));
                            lamps.Add(new LampPlacement(LightKind.Approach, -k * 1.9, e, 0.6, facing));
                        }
                    }
                }

                // Precision path indicator, left of the runway as seen on approach.
                for (int i = 0; i < 4; i++)
                {
                    double north = -side * -(RunwayWidth / 2 + 15 + (3 - i) * 9);
                    lamps.Add(new LampPlacement(LightKind.Papi, north, side * (RunwayHalf - 300), 0.6, facing, 2.5 + 0.33 * i));
                }
            }

            for (double e = -1500; e <= 1500; e += 50)
            {
                if (Math.Abs(e % 750) < 20)
                {
                    continue;
                }

                lamps.Add(new LampPlacement(LightKind.Taxiway, TaxiwayNorth + 12.5, e, 0.3, -1));
                lamps.Add(new LampPlacement(LightKind.Taxiway, TaxiwayNorth - 12.5, e, 0.3, -1));
            }

            for (double e = -420; e <= 620; e += 40)
            {
                lamps.Add(new LampPlacement(LightKind.Taxiway, 441, e, 0.3, -1));
            }

            lamps.Add(new LampPlacement(LightKind.Beacon, 476, 110, 39, -1));
            lamps.Add(new LampPlacement(LightKind.Obstacle, 600, -1050, 21, -1));
            lamps.Add(new LampPlacement(LightKind.Obstacle, 486, 520, 19, -1));
            return lamps;
        }
    }
}
