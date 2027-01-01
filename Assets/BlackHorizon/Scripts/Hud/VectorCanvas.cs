using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>
    /// One corner of a line quad or fill triangle. The layout is shared with the GPU: 20 bytes,
    /// position, distance from the line's centre, half width, RGBA8 colour.
    /// </summary>
    public struct CanvasVertex
    {
        public float x;
        public float y;
        public float edge;
        public float half;
        public uint color;
    }

    /// <summary>
    /// Collects thin lines and simple fills into one vertex and one index array, drawn with a single call.
    /// The shader anti-aliases using the distance to the line's centre, so symbols stay sharp at any
    /// resolution without textures. Coordinates are points, origin bottom-left, y up.
    /// </summary>
    public sealed class VectorCanvas
    {
        /// <summary>
        /// Extra points around every line. The shader uses them for anti-aliasing and for a faint dark
        /// halo that keeps white symbols readable against bright cloud.
        /// </summary>
        public const float Feather = 2.2f;
        private const float SolidFill = 1000f;
        /// <summary>Cosine of the sharpest turn at which the parts of a path still share a corner.</summary>
        private const double Sharpest = -0.5;

        private CanvasVertex[] _vertices;
        private int[] _indices;
        private double[] _clipX;
        private double[] _clipY;
        private int _clipCount;

        public CanvasVertex[] Vertices => _vertices;
        public int[] Indices => _indices;
        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }

        public uint Color { get; set; } = 0xFFFFFFFF;
        public double Width { get; set; } = 1.4;

        public VectorCanvas(int vertexCapacity = 4096)
        {
            _vertices = new CanvasVertex[vertexCapacity];
            _indices = new int[vertexCapacity * 3 / 2];
        }

        public void Clear()
        {
            VertexCount = IndexCount = 0;
            _clipCount = 0;
        }

        /// <summary>Packs a colour. Components 0..1.</summary>
        public static uint Rgba(double r, double g, double b, double a = 1)
        {
            uint B(double v) => (uint)(SimMath.Clamp01(v) * 255 + 0.5);
            return B(r) | B(g) << 8 | B(b) << 16 | B(a) << 24;
        }

        public static uint WithAlpha(uint color, double alpha)
        {
            double a = (color >> 24) * SimMath.Clamp01(alpha);
            return color & 0x00FFFFFF | (uint)(a + 0.5) << 24;
        }

        /// <summary>Limits lines to a convex polygon given in counter-clockwise order.</summary>
        public void SetClip(double[] x, double[] y, int count)
        {
            _clipX = x;
            _clipY = y;
            _clipCount = count;
        }

        public void ClearClip() => _clipCount = 0;

        public void Line(double x0, double y0, double x1, double y1)
        {
            if (_clipCount > 0 && !Clip(ref x0, ref y0, ref x1, ref y1))
            {
                return;
            }

            double dx = x1 - x0, dy = y1 - y0;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1e-6)
            {
                dx = 1;
                length = 1e-6;
            }
            else
            {
                dx /= length;
                dy /= length;
            }

            float half = (float)(0.5 * Width);
            float reach = half + Feather;
            // Extending the ends by the half width closes the corners of polylines.
            double ex = dx * half * 0.9, ey = dy * half * 0.9;
            double nx = -dy * reach, ny = dx * reach;
            int start = Reserve(4, 6);
            Put(start, x0 - ex + nx, y0 - ey + ny, reach, half);
            Put(start + 1, x0 - ex - nx, y0 - ey - ny, -reach, half);
            Put(start + 2, x1 + ex - nx, y1 + ey - ny, -reach, half);
            Put(start + 3, x1 + ex + nx, y1 + ey + ny, reach, half);
            Quad(start);
        }

        /// <summary>
        /// A line through several points, pairs of x and y. Its parts share their corners instead of lying on top of each other, so
        /// that it keeps one even tone while it is half transparent.
        /// </summary>
        public void Path(ReadOnlySpan<double> points, bool closed = false)
        {
            int count = points.Length / 2, parts = closed ? count : count - 1;
            if (_clipCount > 0 || parts < 2)
            {
                for (int i = 0; i < parts; i++)
                {
                    int next = 2 * ((i + 1) % count);
                    Line(points[2 * i], points[2 * i + 1], points[next], points[next + 1]);
                }

                return;
            }

            float half = (float)(0.5 * Width), reach = half + Feather;
            int before = -1, first = -1;
            if (closed && Joint(points, count, 0, reach, out double cx, out double cy))
            {
                before = first = Pair(points[0], points[1], cx, cy, reach, half);
            }

            for (int i = 0; i < parts; i++)
            {
                int to = (i + 1) % count;
                Direction(points, i, to, out double dx, out double dy);
                int from = before >= 0 ? before
                    : Pair(points[2 * i] - dx * half * 0.9, points[2 * i + 1] - dy * half * 0.9, -dy * reach, dx * reach, reach, half);
                int end;
                if (to == 0 && first >= 0)
                {
                    end = first;
                }
                else if ((closed || to < count - 1) && Joint(points, count, to, reach, out cx, out cy))
                {
                    before = end = Pair(points[2 * to], points[2 * to + 1], cx, cy, reach, half);
                }
                else
                {
                    before = -1;
                    end = Pair(points[2 * to] + dx * half * 0.9, points[2 * to + 1] + dy * half * 0.9, -dy * reach, dx * reach, reach, half);
                }

                Between(from, end);
            }
        }

        private static void Direction(ReadOnlySpan<double> points, int from, int to, out double dx, out double dy)
        {
            dx = points[2 * to] - points[2 * from];
            dy = points[2 * to + 1] - points[2 * from + 1];
            double length = Math.Max(1e-9, Math.Sqrt(dx * dx + dy * dy));
            dx /= length;
            dy /= length;
        }

        // From a point of the path to the corner that the parts before and after it share. None where the path turns back sharply:
        // it would stick out like a thorn.
        private static bool Joint(ReadOnlySpan<double> points, int count, int at, double reach, out double cx, out double cy)
        {
            Direction(points, (at + count - 1) % count, at, out double ax, out double ay);
            Direction(points, at, (at + 1) % count, out double bx, out double by);
            double turn = ax * bx + ay * by, scale = reach / Math.Max(0.1, 1 + turn);
            cx = -(ay + by) * scale;
            cy = (ax + bx) * scale;
            return turn > Sharpest;
        }

        // Both edges of a line at one place.
        private int Pair(double x, double y, double nx, double ny, float reach, float half)
        {
            int start = Reserve(2, 6);
            Put(start, x + nx, y + ny, reach, half);
            Put(start + 1, x - nx, y - ny, -reach, half);
            return start;
        }

        private void Between(int from, int to)
        {
            _indices[IndexCount++] = from;
            _indices[IndexCount++] = from + 1;
            _indices[IndexCount++] = to + 1;
            _indices[IndexCount++] = from;
            _indices[IndexCount++] = to + 1;
            _indices[IndexCount++] = to;
        }

        public void Dashed(double x0, double y0, double x1, double y1, double dash, double gap)
        {
            double dx = x1 - x0, dy = y1 - y0;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1e-6)
            {
                return;
            }

            dx /= length;
            dy /= length;
            for (double s = 0; s < length; s += dash + gap)
            {
                double e = Math.Min(length, s + dash);
                Line(x0 + dx * s, y0 + dy * s, x0 + dx * e, y0 + dy * e);
            }
        }

        /// <summary>Angles in radians, counter-clockwise from the positive x axis.</summary>
        public void Arc(double cx, double cy, double radius, double from, double to)
        {
            double sweep = to - from;
            int segments = Math.Max(3, (int)Math.Ceiling(Math.Abs(sweep) * Math.Sqrt(Math.Max(radius, 1)) * 1.1));
            if (_clipCount == 0)
            {
                // One strip without joints: its edges are circles as well.
                float half = (float)(0.5 * Width), outside = half + Feather, inside = -(float)Math.Min(outside, radius);
                int before = 0;
                for (int i = 0; i <= segments; i++)
                {
                    double a = from + sweep * i / segments, cos = Math.Cos(a), sin = Math.Sin(a);
                    int start = Reserve(2, 6);
                    Put(start, cx + (radius + outside) * cos, cy + (radius + outside) * sin, outside, half);
                    Put(start + 1, cx + (radius + inside) * cos, cy + (radius + inside) * sin, inside, half);
                    if (i > 0)
                    {
                        Between(before, start);
                    }

                    before = start;
                }

                return;
            }

            double px = cx + radius * Math.Cos(from), py = cy + radius * Math.Sin(from);
            for (int i = 1; i <= segments; i++)
            {
                double a = from + sweep * i / segments;
                double x = cx + radius * Math.Cos(a), y = cy + radius * Math.Sin(a);
                Line(px, py, x, y);
                px = x;
                py = y;
            }
        }

        public void Circle(double cx, double cy, double radius) => Arc(cx, cy, radius, 0, 2 * Math.PI);

        public void Rect(double x, double y, double width, double height)
        {
            ReadOnlySpan<double> corners = stackalloc[] { x, y, x + width, y, x + width, y + height, x, y + height };
            Path(corners, true);
        }

        public void FillRect(double x, double y, double width, double height)
        {
            int start = Reserve(4, 6);
            Put(start, x, y, 0, SolidFill);
            Put(start + 1, x + width, y, 0, SolidFill);
            Put(start + 2, x + width, y + height, 0, SolidFill);
            Put(start + 3, x, y + height, 0, SolidFill);
            Quad(start);
        }

        public void FillTriangle(double x0, double y0, double x1, double y1, double x2, double y2)
        {
            int start = Reserve(3, 3);
            Put(start, x0, y0, 0, SolidFill);
            Put(start + 1, x1, y1, 0, SolidFill);
            Put(start + 2, x2, y2, 0, SolidFill);
            _indices[IndexCount++] = start;
            _indices[IndexCount++] = start + 1;
            _indices[IndexCount++] = start + 2;
        }

        /// <summary>A convex shape, pairs of x and y.</summary>
        public void Fill(ReadOnlySpan<double> corners)
        {
            int count = corners.Length / 2, start = Reserve(count, 3 * (count - 2));
            for (int i = 0; i < count; i++)
            {
                Put(start + i, corners[2 * i], corners[2 * i + 1], 0, SolidFill);
            }

            for (int i = 2; i < count; i++)
            {
                _indices[IndexCount++] = start;
                _indices[IndexCount++] = start + i - 1;
                _indices[IndexCount++] = start + i;
            }
        }

        public void FillCircle(double cx, double cy, double radius)
        {
            const int Segments = 28;
            int start = Reserve(Segments + 1, Segments * 3);
            // The rim carries the anti-aliasing distance, so discs get a clean edge too.
            float half = (float)radius, reach = half + Feather;
            Put(start, cx, cy, 0, half);
            for (int i = 0; i < Segments; i++)
            {
                double a = 2 * Math.PI * i / Segments;
                Put(start + 1 + i, cx + reach * Math.Cos(a), cy + reach * Math.Sin(a), reach, half);
                _indices[IndexCount++] = start;
                _indices[IndexCount++] = start + 1 + i;
                _indices[IndexCount++] = start + 1 + (i + 1) % Segments;
            }
        }

        private int Reserve(int vertices, int indices)
        {
            int start = VertexCount;
            if (start + vertices > _vertices.Length)
            {
                Array.Resize(ref _vertices, Math.Max(_vertices.Length * 2, start + vertices));
            }

            if (IndexCount + indices > _indices.Length)
            {
                Array.Resize(ref _indices, Math.Max(_indices.Length * 2, IndexCount + indices));
            }

            VertexCount += vertices;
            return start;
        }

        private void Put(int index, double x, double y, float edge, float half)
        {
            ref CanvasVertex v = ref _vertices[index];
            v.x = (float)x;
            v.y = (float)y;
            v.edge = edge;
            v.half = half;
            v.color = Color;
        }

        private void Quad(int start)
        {
            _indices[IndexCount++] = start;
            _indices[IndexCount++] = start + 1;
            _indices[IndexCount++] = start + 2;
            _indices[IndexCount++] = start;
            _indices[IndexCount++] = start + 2;
            _indices[IndexCount++] = start + 3;
        }

        // Cyrus-Beck clipping of a segment against the convex clip polygon.
        private bool Clip(ref double x0, ref double y0, ref double x1, ref double y1)
        {
            double dx = x1 - x0, dy = y1 - y0;
            double enter = 0, leave = 1;
            for (int i = 0; i < _clipCount; i++)
            {
                int j = (i + 1) % _clipCount;
                double ex = _clipX[j] - _clipX[i], ey = _clipY[j] - _clipY[i];
                // Inside is to the left of each counter-clockwise edge.
                double distance = ex * (y0 - _clipY[i]) - ey * (x0 - _clipX[i]);
                double change = ex * dy - ey * dx;
                if (Math.Abs(change) < 1e-12)
                {
                    if (distance < 0)
                    {
                        return false;
                    }

                    continue;
                }

                double t = -distance / change;
                if (change > 0)
                {
                    enter = Math.Max(enter, t);
                }
                else
                {
                    leave = Math.Min(leave, t);
                }

                if (enter > leave)
                {
                    return false;
                }
            }

            double sx = x0, sy = y0;
            x0 = sx + dx * enter;
            y0 = sy + dy * enter;
            x1 = sx + dx * leave;
            y1 = sy + dy * leave;
            return true;
        }
    }
}
