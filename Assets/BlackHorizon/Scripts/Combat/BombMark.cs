using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The mark on the ground where the next bomb lands, and the fence that it cannot leave. The fence is a circle on the ground that goes
    /// along with the aircraft. Left to itself the mark rests in the middle of it, or on the target nearest to the middle. While the button
    /// of the bomb is held the player pushes it about inside like a piece on a board: where it is left, there it stays, and goes along
    /// with the aircraft. A target inside the fence that comes close to it takes hold of it.
    /// </summary>
    public sealed class BombMark
    {
        /// <summary>No mark below this height, metres: a bomb needs a little room.</summary>
        private const double Lowest = 25;
        /// <summary>How quickly the mark goes back to where the player has left it, once a target has let go of it.</summary>
        private const double Back = 9;

        private readonly BombConfig _config;
        private readonly TargetSet _targets;
        private readonly IGroundModel _ground;
        // Where the player has left it, and where it is: so many metres onward from the middle of the fence (x), and so many to the right (y).
        private Vec3d _left;
        private Vec3d _now;
        private double _pulled;

        /// <summary>There is one: the aircraft has a bomb and flies high enough.</summary>
        public bool Shown { get; private set; }
        /// <summary>The middle of the fence.</summary>
        public Vec3d Centre { get; private set; }
        public Vec3d Place { get; private set; }
        /// <summary>How long the bomb would take.</summary>
        public double Seconds { get; private set; }
        /// <summary>The target on the ground that it sticks to, or -1.</summary>
        public int On { get; private set; } = -1;
        /// <summary>Somebody down there is waiting for a parcel. The mark sticks to that place as it does to a target.</summary>
        public Vec3d? Wish { get; set; }
        public bool OnWish { get; private set; }
        /// <summary>What falls now will do some good.</summary>
        public bool Ready => On >= 0 || OnWish;
        /// <summary>The player has it in hand.</summary>
        public bool Held { get; private set; }
        /// <summary>Where the player has pushed it, even while it sticks to a target beside that place.</summary>
        public Vec3d Chosen { get; private set; }

        public BombMark(BombConfig config, TargetSet targets, IGroundModel ground)
        {
            _config = config;
            _targets = targets;
            _ground = ground;
        }

        public void Reset()
        {
            Shown = Held = OnWish = false;
            On = -1;
            Wish = null;
        }

        /// <param name="along">The way the aircraft goes, seen from above, a direction of length 1.</param>
        /// <param name="expected">Damage that is already on its way to each target. One that will not survive it needs no bomb.</param>
        /// <param name="bombs">There is one left.</param>
        public void Update(in PlayerState player, in Vec3d along, double[] expected, bool bombs, double dt)
        {
            int before = On;
            On = -1;
            OnWish = false;
            Shown = bombs && player.flying && player.height > Lowest;
            if (!Shown)
            {
                Held = false;
                return;
            }

            var aside = new Vec3d(-along.y, along.x, 0);
            Centre = Ground(player.position + along * _config.ahead);
            Vec3d push = default;
            if (!player.marking)
            {
                _left = _now = default;
            }
            else if (Held)
            {
                push = new Vec3d(player.pushAhead, player.pushRight, 0) * (_config.pushPace * dt);
                _left = Fenced(_left + push);
            }

            Held = player.marking;
            Chosen = Ground(Centre + along * _left.x + aside * _left.y);

            // Whoever only taps the button gets whatever is inside. Whoever holds it says where.
            On = Nearest(Chosen, player.marking ? _config.magnet : _config.zone, expected);
            _pulled = On >= 0 ? 0 : _pulled + push.Magnitude;
            if (On < 0 && player.marking && before >= 0 && _pulled < _config.magnet && Counts(before, expected))
            {
                // It has slid by, but it is still inside. Only the thumb pulls the mark off it.
                On = before;
            }

            OnWish = On < 0 && Wish.HasValue && Along(Wish.Value - Centre) <= _config.zone
                && Along(Wish.Value - Chosen) < (player.marking ? _config.magnet : _config.zone);
            if (OnWish)
            {
                Place = Ground(Wish.Value);
                Vec3d to = Place - Centre;
                _now = new Vec3d(Vec3d.Dot(to, along), Vec3d.Dot(to, aside), 0);
            }
            else if (On >= 0)
            {
                Place = _targets[On].position;
                Vec3d to = Place - Centre;
                _now = new Vec3d(Vec3d.Dot(to, along), Vec3d.Dot(to, aside), 0);
            }
            else
            {
                _now = Vec3d.Lerp(Fenced(_now + push), _left, 1 - Math.Exp(-Back * dt));
                Place = Ground(Centre + along * _now.x + aside * _now.y);
            }

            // A drop takes its time by a clock of the game.
            Seconds = SimMath.Clamp(_config.fallSeconds * Math.Sqrt(Math.Max(0, Place.z - player.position.z) / 100), _config.shortest, _config.longest);
        }

        // What the bomb hits stays inside the fence as well.
        private Vec3d Fenced(in Vec3d place)
        {
            double most = _config.zone - _config.circle, far = place.Magnitude;
            return far > most ? place * (most / far) : place;
        }

        private Vec3d Ground(Vec3d place)
        {
            place.z = -_ground.Elevation(place.x, place.y);
            return place;
        }

        private int Nearest(in Vec3d place, double within, double[] expected)
        {
            int best = -1;
            for (int i = 0; i < _targets.Count; i++)
            {
                double away = Along(_targets[i].position - place);
                if (away < within && Counts(i, expected))
                {
                    within = away;
                    best = i;
                }
            }

            return best;
        }

        private bool Counts(int target, double[] expected)
            => !_targets[target].destroyed && expected[target] < _targets[target].health && Along(_targets[target].position - Centre) <= _config.zone;

        private static double Along(in Vec3d v) => Math.Sqrt(v.x * v.x + v.y * v.y);
    }
}
