using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Effects
{
    /// <summary>One corner of a ribbon as the GPU reads it: 24 bytes, position east-up-north from the render origin.</summary>
    public struct RibbonVertex
    {
        public float x;
        public float y;
        public float z;
        /// <summary>-1 or 1.</summary>
        public float side;
        public float alpha;
        /// <summary>0 black smoke, 1 white vapour. 2 yellow light, 3 red light.</summary>
        public float shade;
    }

    /// <summary>
    /// A band of vapour or smoke left behind in the air, for example by a wingtip. Points stay where they were made and
    /// drift with the wind while they spread and fade. Drawn as one triangle strip that faces the camera.
    /// </summary>
    public sealed class RibbonTrail
    {
        private struct Point
        {
            public Vec3d position;
            public double strength;
            public double age;
            public float shade;
        }

        private readonly Point[] _points;
        private readonly double _spacing;
        private readonly double _life;
        private readonly double _startWidth;
        private readonly double _endWidth;
        private int _head;
        private int _count;
        private bool _live;

        public int MaxVertices => _points.Length * 2;
        /// <summary>Metres from the camera at which it cannot be seen any more. It is all there at twice as many.</summary>
        public double GoneAt { get; set; }
        /// <summary>Of what is added from now on; see <see cref="RibbonVertex.shade"/>.</summary>
        public float Shade { get; set; }

        public RibbonTrail(int points, double spacing, double life, double startWidth, double endWidth, double shade = 1)
        {
            _points = new Point[points];
            _spacing = spacing;
            _life = life;
            _startWidth = startWidth;
            _endWidth = endWidth;
            Shade = (float)shade;
        }

        public void Clear()
        {
            _count = 0;
            _live = false;
        }

        private ref Point At(int back) => ref _points[(_head - back + _points.Length) % _points.Length];

        /// <summary>Moves the newest point to the source and leaves one behind every few metres.</summary>
        public void Update(in Vec3d source, double strength, in Vec3d wind, double dt)
        {
            for (int i = 0; i < _count; i++)
            {
                ref Point p = ref At(i);
                p.age += dt;
                p.position += wind * dt;
            }

            while (_count > 0 && At(_count - 1).age > _life)
            {
                _count--;
            }

            bool visible = strength > 0.01;
            if (!visible)
            {
                if (_live && _count > 0)
                {
                    Lead(source, 0);
                }

                _live = false;
                return;
            }

            if (!_live || _count < 2)
            {
                // Starting from nothing keeps the gap to an older trail empty.
                Push(source, 0);
                Push(source, strength);
                _live = true;
                return;
            }

            Lead(source, strength);
            if (Vec3d.Distance(At(1).position, source) >= _spacing)
            {
                Push(source, strength);
            }
        }

        private void Lead(in Vec3d source, double strength) => At(0) = new Point { position = source, strength = strength, shade = Shade };

        private void Push(in Vec3d position, double strength)
        {
            _head = (_head + 1) % _points.Length;
            _count = Math.Min(_count + 1, _points.Length);
            At(0) = new Point { position = position, strength = strength, shade = Shade };
        }

        /// <summary>Writes the strip and returns the number of vertices, 0 when there is nothing to see.</summary>
        public int Write(RibbonVertex[] target, int start, in Vec3d origin, in Vec3d camera)
        {
            if (_count < 2)
            {
                return 0;
            }

            int v = start;
            for (int i = 0; i < _count; i++)
            {
                Point p = At(i);
                Vec3d along = At(Math.Max(0, i - 1)).position - At(Math.Min(_count - 1, i + 1)).position;
                Vec3d view = p.position - camera;
                Vec3d across = Vec3d.Cross(along, view);
                double length = across.Magnitude;
                double t = SimMath.Clamp01(p.age / _life);
                double half = 0.5 * SimMath.Lerp(_startWidth, _endWidth, Math.Sqrt(t));
                across = length > 1e-6 ? across * (half / length) : new Vec3d(0, half, 0);
                double near = GoneAt > 0 ? SimMath.SmoothStep(GoneAt, 2 * GoneAt, view.Magnitude) : 1;
                float alpha = (float)(p.strength * (1 - t) * (1 - t) * near);
                Put(ref target[v++], p.position - across - origin, -1, alpha, p.shade);
                Put(ref target[v++], p.position + across - origin, 1, alpha, p.shade);
            }

            return v - start;
        }

        internal static void Put(ref RibbonVertex v, in Vec3d p, float side, float alpha, float shade)
        {
            v.x = (float)p.y;
            v.y = (float)-p.z;
            v.z = (float)p.x;
            v.side = side;
            v.alpha = alpha;
            v.shade = shade;
        }
    }
}
