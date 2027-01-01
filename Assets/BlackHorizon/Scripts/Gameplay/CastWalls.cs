using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// What one can fly into of the big things that only the story puts into the world: a few boxes for each, in its own axes. Friends in the air
    /// are not among them: nobody is punished for flying close to a friend.
    /// </summary>
    internal static class CastWalls
    {
        // From and to: ahead, to the right, upwards. Metres from the origin of the model in tools/art/story_kit.py.
        private static readonly double[,] Ferry =
        {
            { -41, 38, -7.5, 7.5, -2, 8.8 }, { -34, 24, -7, 7, 8.8, 15.3 }, { -14, -7, -2.2, 2.2, 15.3, 18.5 },
        };

        private static readonly double[,] Vesper =
        {
            { -28, 28, -21.5, 21.5, 21.5, 32 }, { -26, -8, -18, -4, 32, 45 }, { 8, 25, -19, -7, 32, 38 }, { 10, 23, 8, 18, 32, 37 },
            { -23, -7, 10, 17, 32, 41.5 }, { -45, -28, -8, 8, 33.5, 34.3 },
            // The tower gets thinner towards the top, and the legs stand in the sea.
            { -5, 5, -5, 5, 32, 52 }, { -3.6, 3.6, -3.6, 3.6, 52, 74 }, { -2, 2, -2, 2, 74, 97 },
            { -25, -19, -19, -13, -8, 21.5 }, { 19, 25, -19, -13, -8, 21.5 }, { -25, -19, 13, 19, -8, 21.5 }, { 19, 25, 13, 19, -8, 21.5 },
        };

        private static readonly double[,] Strip =
        {
            { -330, 230, -62, -12, -10, 9 }, { -62, 62, -12, 14, -10, 9 }, { -34, 34, 12, 34, -6, 25 }, { -58, -32.4, 6.5, 9, 9, 14.3 },
            { 53.6, 54.4, 8.6, 9.4, 9, 41 },
        };

        private static readonly double[,] Twins = { { -13, 13, -10.3, 5.5, 9, 12.3 }, { 24, 28, -3.3, -0.9, 9, 11.5 } };

        /// <summary>The boxes of a model, one in each row, or nothing for what gives way.</summary>
        internal static double[,] Of(CombatModel model)
            => model == CombatModel.Ferry ? Ferry : model == CombatModel.Vesper ? Vesper : model == CombatModel.Strip ? Strip
                : model == CombatModel.Twins ? Twins : null;

        /// <summary>Metres from the sea to the top of the highest box.</summary>
        internal static double Height(CombatModel model)
            => model == CombatModel.Ferry ? 18.5 : model == CombatModel.Vesper ? 97 : model == CombatModel.Strip ? 41 : model == CombatModel.Twins ? 12.3 : 0;

        /// <summary>Adds the boxes that reach into a circle on the map.</summary>
        internal static void Gather(in CastMember m, double north, double east, double reach, ObstacleList into)
        {
            double[,] boxes = Of(m.model);
            if (boxes == null)
            {
                return;
            }

            double cos = Math.Cos(m.heading), sin = Math.Sin(m.heading), dn = north - m.position.x, de = east - m.position.y;
            double ahead = dn * cos + de * sin, right = -dn * sin + de * cos;
            for (int i = 0; i < boxes.GetLength(0); i++)
            {
                double x = 0.5 * (boxes[i, 0] + boxes[i, 1]), y = 0.5 * (boxes[i, 2] + boxes[i, 3]);
                double halfLength = 0.5 * (boxes[i, 1] - boxes[i, 0]), halfWidth = 0.5 * (boxes[i, 3] - boxes[i, 2]);
                if (Math.Abs(ahead - x) > halfLength + reach || Math.Abs(right - y) > halfWidth + reach)
                {
                    continue;
                }

                into.Add(new Obstacle
                {
                    kind = m.Swims ? ObstacleKind.Ship : ObstacleKind.Building,
                    north = m.position.x + cos * x - sin * y,
                    east = m.position.y + sin * x + cos * y,
                    bottom = -m.position.z + boxes[i, 4],
                    top = -m.position.z + boxes[i, 5],
                    halfLength = halfLength,
                    halfWidth = halfWidth,
                    cos = cos,
                    sin = sin,
                });
            }
        }
    }
}
