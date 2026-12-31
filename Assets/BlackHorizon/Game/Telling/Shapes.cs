using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>Corners of rectangles for the elements that draw themselves.</summary>
    internal static class Quads
    {
        /// <summary>Two triangles for every four corners, which go round clockwise.</summary>
        public static void Index(MeshWriteData mesh, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int first = 4 * i;
                mesh.SetNextIndex((ushort)first);
                mesh.SetNextIndex((ushort)(first + 1));
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex((ushort)(first + 3));
                mesh.SetNextIndex((ushort)first);
            }
        }
    }

    /// <summary>Night that comes and goes across the picture, from top to bottom or from left to right, so that words can be read on it.</summary>
    internal sealed class Shade : VisualElement
    {
        /// <summary>The darkest colour of the story.</summary>
        public static readonly Color Night = new Color32(7, 10, 13, 255);

        private readonly bool _down;
        private readonly (float at, float dark)[] _stops;

        /// <param name="stops">Where, as a share of the way, and how dark it is there.</param>
        public Shade(bool down, params (float at, float dark)[] stops)
        {
            _down = down;
            _stops = stops;
            pickingMode = PickingMode.Ignore;
            AddToClassList("cover");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            int parts = _stops.Length - 1;
            MeshWriteData mesh = context.Allocate(4 * parts, 6 * parts);
            for (int i = 0; i < parts; i++)
            {
                (float at, float dark) a = _stops[i], b = _stops[i + 1];
                float from = a.at * (_down ? r.height : r.width), to = b.at * (_down ? r.height : r.width);
                Color32 near = Tint(a.dark), far = Tint(b.dark);
                Rect part = _down ? new Rect(0, from, r.width, to - from) : new Rect(from, 0, to - from, r.height);
                mesh.SetNextVertex(new Vertex { position = new Vector3(part.xMin, part.yMin, Vertex.nearZ), tint = near });
                mesh.SetNextVertex(new Vertex { position = new Vector3(part.xMax, part.yMin, Vertex.nearZ), tint = _down ? near : far });
                mesh.SetNextVertex(new Vertex { position = new Vector3(part.xMax, part.yMax, Vertex.nearZ), tint = far });
                mesh.SetNextVertex(new Vertex { position = new Vector3(part.xMin, part.yMax, Vertex.nearZ), tint = _down ? far : near });
            }

            Quads.Index(mesh, parts);
        }

        private static Color32 Tint(float dark) => new Color(Night.r, Night.g, Night.b, dark);
    }

    /// <summary>A soft dark spot behind a few words: there are white clouds, and there is snow.</summary>
    internal sealed class SoftSpot : VisualElement
    {
        private const int Corners = 28;
        private static readonly (float at, float dark)[] Rings = { (0.3f, 0.42f), (0.55f, 0.24f), (0.78f, 0.09f), (1, 0) };

        public SoftSpot()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("soft-spot");
            generateVisualContent += Draw;
        }

        private static void Draw(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            MeshWriteData mesh = context.Allocate(1 + Rings.Length * Corners, 3 * Corners + 6 * Corners * (Rings.Length - 1));
            mesh.SetNextVertex(At(r, Vector2.zero, 0.5f));
            foreach ((float at, float dark) in Rings)
            {
                for (int i = 0; i < Corners; i++)
                {
                    float angle = 2 * Mathf.PI * i / Corners;
                    mesh.SetNextVertex(At(r, at * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), dark));
                }
            }

            for (int i = 0; i < Corners; i++)
            {
                int next = (i + 1) % Corners;
                Triangle(mesh, 0, 1 + i, 1 + next);
                for (int ring = 1; ring < Rings.Length; ring++)
                {
                    int inner = 1 + (ring - 1) * Corners, outer = inner + Corners;
                    Triangle(mesh, inner + i, outer + i, outer + next);
                    Triangle(mesh, inner + i, outer + next, inner + next);
                }
            }
        }

        private static Vertex At(Rect r, Vector2 place, float dark) => new Vertex
        {
            position = new Vector3(r.center.x + 0.5f * r.width * place.x, r.center.y + 0.5f * r.height * place.y, Vertex.nearZ),
            tint = new Color(Shade.Night.r, Shade.Night.g, Shade.Night.b, dark),
        };

        private static void Triangle(MeshWriteData mesh, int a, int b, int c)
        {
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)b);
            mesh.SetNextIndex((ushort)c);
        }
    }

    /// <summary>A surface with straight edges in the colour of its text. Corners are shares of its width and height, clockwise.</summary>
    internal sealed class Facet : VisualElement
    {
        private Vector2[] _corners;

        public Facet(string look, params Vector2[] corners)
        {
            _corners = corners;
            pickingMode = PickingMode.Ignore;
            Make.Fill(this, look);
            generateVisualContent += Draw;
        }

        public void Reshape(params Vector2[] corners)
        {
            _corners = corners;
            MarkDirtyRepaint();
        }

        /// <summary>Points to the right: it goes on.</summary>
        public static Facet Arrow(string look) => new Facet(look, Vector2.zero, new Vector2(1, 0.5f), new Vector2(0, 1));

        private void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            MeshWriteData mesh = context.Allocate(_corners.Length, 3 * (_corners.Length - 2));
            foreach (Vector2 c in _corners)
            {
                mesh.SetNextVertex(new Vertex { position = new Vector3(r.x + c.x * r.width, r.y + c.y * r.height, Vertex.nearZ), tint = resolvedStyle.color });
            }

            for (int i = 2; i < _corners.Length; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i - 1));
                mesh.SetNextIndex((ushort)i);
            }
        }
    }
}
