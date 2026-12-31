using System.Collections.Generic;
using BlackHorizon.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>The part of the region in which something takes place, with a pin for every place, and with a line if a flight leads from one to the next.</summary>
    internal sealed class MapView : VisualElement
    {
        /// <summary>Metres from edge to edge of the picture.</summary>
        private const float Covers = 65536;
        /// <summary>A map never shows less than this, metres from left to right.</summary>
        private const float Least = 15000;
        /// <summary>Everything, when no place is known.</summary>
        private static readonly Rect Region = Rect.MinMaxRect(-30000, -24000, 26000, 26000);
        private static readonly Color Ground = new Color32(15, 27, 35, 255);
        private static readonly Color Gold = new Color32(243, 189, 18, 255);

        private readonly Texture2D _picture;
        private readonly List<StoryMark> _places = new List<StoryMark>();
        private readonly bool _begins;
        private readonly bool _route;
        private Vector2 _middle;
        private float _scale;
        /// <summary>A hundredth of the width, by which everything on it is measured.</summary>
        private float _unit;

        /// <param name="start">Where the player is, or null.</param>
        /// <param name="route">The flight leads from one place to the next. Otherwise they only show where one is.</param>
        public MapView(Texture2D picture, StoryMark start, StoryMark[] places, bool route)
        {
            _picture = picture;
            _route = route;
            _begins = start != null;
            if (_begins)
            {
                _places.Add(start);
            }

            _places.AddRange(places);
            pickingMode = PickingMode.Ignore;
            AddToClassList("chart");
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Lay());
        }

        // Metres become points: the middle of all places is the middle of the map.
        private Vector2 On(float east, float north) => new Vector2(0.5f * contentRect.width + (east - _middle.x) * _scale, 0.5f * contentRect.height - (north - _middle.y) * _scale);

        private Vector2 On(StoryMark place) => On((float)place.east, (float)place.north);

        private void Lay()
        {
            Rect r = contentRect, all = Region;
            if (_places.Count > 0)
            {
                all = new Rect((float)_places[0].east, (float)_places[0].north, 0, 0);
                foreach (StoryMark p in _places)
                {
                    all = Rect.MinMaxRect(Mathf.Min(all.xMin, (float)p.east), Mathf.Min(all.yMin, (float)p.north), Mathf.Max(all.xMax, (float)p.east), Mathf.Max(all.yMax, (float)p.north));
                }
            }

            _middle = all.center;
            _scale = r.width / Mathf.Max(Least, all.width * 1.5f, all.height * 1.6f * r.width / Mathf.Max(1, r.height));
            _unit = r.width / 100;
            Write();
            MarkDirtyRepaint();
        }

        // Names go where no other name is yet: to the right, to the left, below or above.
        private void Write()
        {
            Clear();
            Rect r = contentRect;
            float size = Mathf.Max(11.5f, 4.1f * _unit), gap = 2 * _unit;
            var taken = new List<Rect>();
            foreach (StoryMark place in _places)
            {
                if (string.IsNullOrEmpty(place.name))
                {
                    continue;
                }

                Vector2 at = On(place);
                float width = place.name.Length * size * 0.52f + 2, height = 1.25f * size;
                var spots = new[]
                {
                    new Rect(at.x + gap, at.y - 0.5f * height, width, height), new Rect(at.x - gap - width, at.y - 0.5f * height, width, height),
                    new Rect(at.x - 0.5f * width, at.y + gap, width, height), new Rect(at.x - 0.5f * width, at.y - gap - height, width, height),
                };
                taken.Add(new Rect(at.x - 1.4f * _unit, at.y - 1.4f * _unit, 2.8f * _unit, 2.8f * _unit));
                int found = System.Array.FindIndex(spots, s => s.xMin > _unit && s.xMax < r.width - _unit && s.yMin > 0 && s.yMax < r.height
                    && !taken.Exists(t => t.Overlaps(s)));
                if (found < 0)
                {
                    continue;
                }

                Rect spot = spots[found];
                taken.Add(spot);
                Label name = Make.Text(_begins && place == _places[0] ? "chart-name chart-here" : "chart-name", place.name);
                name.style.fontSize = size;
                // The width is a guess, so a name holds on to the side at which its place is.
                if (found == 1)
                {
                    name.style.right = r.width - spot.xMax;
                }
                else
                {
                    name.style.left = spot.xMin - (found > 1 ? 40 : 0);
                }

                if (found > 1)
                {
                    name.style.width = spot.width + 80;
                    name.style.unityTextAlign = TextAnchor.UpperCenter;
                }

                name.style.top = spot.yMin;
                Add(name);
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_scale <= 0)
            {
                return;
            }

            DrawPicture(context);
            Painter2D pen = context.painter2D;
            if (_route)
            {
                pen.strokeColor = Gold;
                pen.lineWidth = 0.5f * _unit;
                pen.SetDashPattern(1.6f * _unit, 1.2f * _unit);
                pen.BeginPath();
                pen.MoveTo(On(_places[0]));
                for (int i = 1; i < _places.Count; i++)
                {
                    pen.LineTo(On(_places[i]));
                }

                pen.Stroke();
                pen.SetDashPattern(default);
            }

            for (int i = 0; i < _places.Count; i++)
            {
                if (i == 0 && _begins)
                {
                    pen.fillColor = Ground;
                    pen.strokeColor = Gold;
                    pen.lineWidth = 0.55f * _unit;
                    Circle(pen, On(_places[i]), 1.3f * _unit);
                    pen.Fill();
                    pen.Stroke();
                }
                else if (!string.IsNullOrEmpty(_places[i].name))
                {
                    pen.fillColor = Gold;
                    Circle(pen, On(_places[i]), 1.1f * _unit);
                    pen.Fill();
                }
            }
        }

        // Only what lies inside the frame. Beyond the edge of the picture there is just the ground colour.
        private void DrawPicture(MeshGenerationContext context)
        {
            Vector2 first = On(-0.5f * Covers, 0.5f * Covers), last = On(0.5f * Covers, -0.5f * Covers);
            Rect r = contentRect, seen = Rect.MinMaxRect(Mathf.Max(0, first.x), Mathf.Max(0, first.y), Mathf.Min(r.width, last.x), Mathf.Min(r.height, last.y));
            if (seen.width <= 0 || seen.height <= 0)
            {
                return;
            }

            MeshWriteData mesh = context.Allocate(4, 6, _picture);
            foreach (Vector2 corner in new[] { seen.min, new Vector2(seen.xMax, seen.yMin), seen.max, new Vector2(seen.xMin, seen.yMax) })
            {
                Vector2 share = (corner - first) / (last - first);
                mesh.SetNextVertex(new Vertex { position = new Vector3(corner.x, corner.y, Vertex.nearZ), tint = Color.white, uv = new Vector2(share.x, 1 - share.y) });
            }

            Quads.Index(mesh, 1);
        }

        private static void Circle(Painter2D pen, Vector2 at, float radius)
        {
            pen.BeginPath();
            pen.Arc(at, radius, 0, 360);
            pen.ClosePath();
        }
    }
}
