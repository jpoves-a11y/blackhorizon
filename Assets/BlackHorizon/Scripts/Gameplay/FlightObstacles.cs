using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    /// <summary>Everything one can fly into: what stands in the region for good, the targets of this flight, and what the story has built.</summary>
    internal sealed class FlightObstacles : IObstacles
    {
        private readonly WorldObstacles _region;

        /// <summary>Set once there are any.</summary>
        public TargetSet Targets { get; set; }
        public MissionCast Cast { get; set; }

        public double Tallest => Cast != null && Cast.Tallest > _region.Tallest ? Cast.Tallest : _region.Tallest;

        public FlightObstacles(WorldObstacles region)
        {
            _region = region;
        }

        public void Gather(double north, double east, double reach, ObstacleList into)
        {
            _region.Gather(north, east, reach, into);
            Targets?.Gather(north, east, reach, into);
            Cast?.Gather(north, east, reach, into);
        }
    }
}
