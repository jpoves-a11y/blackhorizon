using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The mark on the ground where the next bomb lands. Left to itself it runs ahead of the aircraft. While the view of the bomb is
    /// open, the player pushes it about like a piece on a board: it stays where it is left, and only the edge of the field ahead of the
    /// aircraft takes it along. Next to a target it sticks to it.
    /// </summary>
    public sealed class BombMark
    {
        /// <summary>No mark below this height, metres: a bomb needs a little room.</summary>
        private const double Lowest = 25;
        /// <summary>The field ahead is never shorter than this, metres.</summary>
        private const double ShortestField = 300;
        /// <summary>One that sticks to a target moves only so much of its speed, and left alone it settles in the middle of it.</summary>
        private const double Sticky = 0.45;
        private const double Settling = 3;

        private readonly BombConfig _config;
        private readonly TargetSet _targets;
        private readonly IGroundModel _ground;

        /// <summary>There is one: the aircraft has a bomb and flies high enough.</summary>
        public bool Shown { get; private set; }
        public Vec3d Place { get; private set; }
        /// <summary>How long the bomb would take.</summary>
        public double Seconds { get; private set; }
        /// <summary>The target on the ground that it sticks to, or -1.</summary>
        public int On { get; private set; } = -1;
        /// <summary>The player has it in hand.</summary>
        public bool Held { get; private set; }
        /// <summary>Where the player has pushed it, even while it sticks to a target beside that place. The view follows this one.</summary>
        public Vec3d Chosen { get; private set; }

        public BombMark(BombConfig config, TargetSet targets, IGroundModel ground)
        {
            _config = config;
            _targets = targets;
            _ground = ground;
        }

        public void Reset()
        {
            Shown = Held = false;
            On = -1;
        }

        /// <param name="along">The way the aircraft goes, seen from above, a direction of length 1.</param>
        /// <param name="bombs">There is one left.</param>
        public void Update(in PlayerState player, in Vec3d along, bool bombs, double dt)
        {
            int before = On;
            On = -1;
            Shown = bombs && player.flying && player.height > Lowest;
            if (!Shown)
            {
                Held = false;
                return;
            }

            Vec3d mark = ByItself(player);
            if (player.aiming)
            {
                // It begins where it was.
                mark = Chosen = Held ? Push(player, along, mark, before, dt) : mark;
                Seconds = Fall(player, -mark.z);
            }

            Held = player.aiming;
            Place = mark;
            double closest = _config.magnet;
            for (int i = 0; i < _targets.Count; i++)
            {
                double away = Along(_targets[i].position - mark);
                if (!_targets[i].destroyed && away < closest)
                {
                    closest = away;
                    On = i;
                    Place = _targets[i].position;
                }
            }
        }

        // It runs ahead by as much as the drop takes. The ground is looked up where it lands.
        private Vec3d ByItself(in PlayerState player)
        {
            Vec3d mark = player.position, thrown = player.velocity + player.velocity.Normalized * _config.ahead;
            double floor = _ground.Elevation(mark.x, mark.y);
            for (int i = 0; i < 4; i++)
            {
                Seconds = Fall(player, floor);
                mark = player.position + thrown * Seconds;
                floor = _ground.Elevation(mark.x, mark.y);
            }

            mark.z = -floor;
            return mark;
        }

        // A drop takes its time by a clock of the game. One that already goes down is quicker.
        private double Fall(in PlayerState player, double floor)
        {
            double down = 100 / (_config.fallSeconds * _config.fallSeconds), sinking = player.velocity.z, height = Math.Max(1, -player.position.z - floor);
            return (Math.Sqrt(sinking * sinking + 4 * down * height) - sinking) / (2 * down);
        }

        // The thumb moves it over the ground, but not out of the field: nothing flies backwards or for ever.
        private Vec3d Push(in PlayerState player, in Vec3d along, in Vec3d byItself, int on, double dt)
        {
            var aside = new Vec3d(-along.y, along.x, 0);
            double field = Math.Max(ShortestField, Vec3d.Dot(byItself - player.position, along));
            Vec3d place = Chosen;
            if (player.pushAhead != 0 || player.pushRight != 0)
            {
                place += (along * player.pushAhead + aside * player.pushRight) * (_config.pushPace * field * (on >= 0 ? Sticky : 1) * dt);
            }
            else if (on >= 0)
            {
                place = Vec3d.Lerp(place, _targets[on].position, 1 - Math.Exp(-Settling * dt));
            }

            Vec3d to = place - player.position;
            place = player.position + along * SimMath.Clamp(Vec3d.Dot(to, along), _config.near * field, _config.far * field)
                + aside * SimMath.Clamp(Vec3d.Dot(to, aside), -_config.wide * field, _config.wide * field);
            place.z = -_ground.Elevation(place.x, place.y);
            return place;
        }

        private static double Along(in Vec3d v) => Math.Sqrt(v.x * v.x + v.y * v.y);
    }
}
