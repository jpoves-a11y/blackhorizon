namespace BlackHorizon.FlightPhysics
{
    /// <summary>First-order servo with travel and rate limits, as documented for the reference airframe.</summary>
    public sealed class Actuator
    {
        private readonly double _limitLow;
        private readonly double _limitHigh;
        private readonly double _rate;
        private readonly double _bandwidth;

        public double Position { get; private set; }

        public Actuator(double limitLow, double limitHigh, double rate, double bandwidth)
        {
            _limitLow = limitLow;
            _limitHigh = limitHigh;
            _rate = rate;
            _bandwidth = bandwidth;
        }

        public void Reset(double position) => Position = SimMath.Clamp(position, _limitLow, _limitHigh);

        public double Step(double command, double dt)
        {
            double target = SimMath.Clamp(command, _limitLow, _limitHigh);
            double velocity = SimMath.Clamp((target - Position) * _bandwidth, -_rate, _rate);
            Position = SimMath.Clamp(Position + velocity * dt, _limitLow, _limitHigh);
            return Position;
        }
    }
}
