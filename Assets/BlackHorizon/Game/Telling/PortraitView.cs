using BlackHorizon.Gameplay;
using BlackHorizon.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>
    /// Somebody who can be seen. One picture holds everything a face does: its moods side by side, and for each of them seven mouths and three
    /// looks, which are laid over it. What is said, and which shape the mouth has meanwhile, comes from <see cref="Narration"/>. Here faces
    /// breathe, blink and look around.
    /// </summary>
    internal sealed class PortraitView : VisualElement
    {
        /// <summary>In the order in which they lie on the sheet. An x is a closed mouth: the big picture has that already.</summary>
        private const string Mouths = "maeiouf";
        private const int Looks = 3;
        private const int Shut = 0;
        private const int Half = 1;
        private const int Away = 2;
        /// <summary>Seconds from one mood to the next, and into the picture or out of it.</summary>
        private const float BlendSeconds = 0.16f;
        private const float MoveSeconds = 0.25f;
        /// <summary>How bright somebody is who only listens.</summary>
        private const float Quiet = 0.46f;
        /// <summary>Share of the width on which each side fades away: that is where the shoulders are cut.</summary>
        private const float SoftSide = 0.07f;

        private static readonly Vector2[] Corners = new Vector2[8];
        private static readonly Vector2[] Rest = new Vector2[8];

        private readonly PortraitLibrary _library;
        private readonly FaceSheet _shape;
        private readonly Texture2D _sheet;
        private int _mood;
        private int _before;
        private int _mouth = -1;
        private int _eyes = -1;
        private float _blend;
        private float _light = 1;
        private float _here;
        private float _talk;
        private float _size = 1;
        private float _age = Random.Range(0f, 9f);
        private float _blink = Random.Range(0.8f, 3f);
        private float _look = Random.Range(1.5f, 5f);
        private float _turn;
        private float _aside;
        private Vector2 _stretch = Vector2.one;

        public PortraitView(PortraitLibrary library, FaceSheet shape, Texture2D sheet, int mood, bool right)
        {
            _library = library;
            _shape = shape;
            _sheet = sheet;
            _mood = _before = Known(mood);
            Right = right;
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            AddToClassList("portrait");
            EnableInClassList("right", right);
            style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            style.opacity = 0;
            generateVisualContent += Draw;
        }

        public string Name => _shape.id;
        public bool Right { get; }
        /// <summary>On the way out of the picture, and gone.</summary>
        public bool Leaving { get; set; }
        public bool Gone => Leaving && _here <= 0;

        /// <summary>
        /// The slanted edge at which the picture ends on its right, from above to below, in the units of whatever it stands in. Without one
        /// both sides fade away.
        /// </summary>
        public (Vector2 above, Vector2 below)? Edge { get; set; }

        public int Mood
        {
            set
            {
                int mood = Known(value);
                if (mood != _mood)
                {
                    _before = _mood;
                    _mood = mood;
                    _blend = 1;
                }
            }
        }

        /// <summary>Call once per frame.</summary>
        /// <param name="letter">What the mouth does, as in <see cref="Narration.Lips"/>.</param>
        /// <param name="speaks">They are the one who speaks.</param>
        /// <param name="listens">Somebody else is.</param>
        public void Update(float dt, char letter, bool speaks, bool listens)
        {
            _age += dt;
            _talk += ((speaks ? letter != Narration.Shut ? 1 : 0.35f : 0) - _talk) * Mathf.Min(1, 6 * dt);
            _size += ((listens ? 0.955f : 1) - _size) * Mathf.Min(1, 9 * dt);
            _here = Mathf.MoveTowards(_here, Leaving ? 0 : 1, dt / MoveSeconds);
            float blend = Mathf.Max(0, _blend - dt / BlendSeconds), light = Mathf.MoveTowards(_light, listens ? Quiet : 1, dt / MoveSeconds);
            int mouth = speaks ? Mouths.IndexOf(letter) : -1, eyes = Eyes(dt, speaks);
            bool changed = blend != _blend || light != _light || mouth != _mouth || eyes != _eyes;
            (_blend, _light, _mouth, _eyes) = (blend, light, mouth, eyes);
            Move();
            // The edge stands still while they breathe.
            if (changed || Edge != null)
            {
                MarkDirtyRepaint();
            }
        }

        private int Known(int mood) => mood < _shape.moods ? mood : 0;

        // They breathe, and whoever speaks moves the head with it. A helmet hides the rest, so it has to nod more.
        private void Move()
        {
            float t = _age, talk = _talk * (_shape.moods > 1 ? 1 : 2.4f), near = 1 - (1 - _here) * (1 - _here);
            float turn = Mathf.Sin(0.7f * t) * 0.22f + (Mathf.Sin(5.3f * t) * 0.32f + Mathf.Sin(8.9f * t) * 0.2f) * talk;
            float up = Mathf.Sin(1.7f * t) * 0.0035f + Mathf.Max(0, Mathf.Sin(6.7f * t)) * 0.004f * talk;
            _turn = turn;
            _stretch = new Vector2((Right ? -1 : 1) * _size, _size * (1 + up));
            _aside = (Right ? 0.09f : -0.09f) * (1 - near);
            style.rotate = new Rotate(_turn);
            style.scale = new Scale(_stretch);
            style.translate = new Translate(Length.Percent(100 * _aside), 0);
            style.opacity = near;
            // As wide as its height makes it.
            float width = resolvedStyle.height * _library.Ratio;
            if (!float.IsNaN(width) && Mathf.Abs(width - resolvedStyle.width) > 0.5f)
            {
                style.width = width;
            }
        }

        private int Eyes(float dt, bool speaks)
        {
            if (_shape.moods < 2)
            {
                return -1;
            }

            _blink -= dt;
            _look -= dt;
            if (_blink < -0.17f)
            {
                _blink = Random.value < 0.16f ? 0.12f : Random.Range(1.8f, 5.5f);
            }

            if (_blink < 0)
            {
                return _blink < -0.05f && _blink > -0.12f ? Shut : Half;
            }

            // One looks away now and then, for a moment, and less while one speaks.
            if (_look < 0)
            {
                if (_look > -1.1f && _blend <= 0)
                {
                    return Away;
                }

                _look = Random.Range(3f, speaks ? 11f : 7f);
            }

            return -1;
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_blend > 0)
            {
                Draw(context, _before, 1);
            }

            Draw(context, _mood, 1 - _blend);
        }

        private void Draw(MeshGenerationContext context, int mood, float share)
        {
            int wide = _library.Index.wide, high = _library.Index.high, side = Edge == null ? Mathf.RoundToInt(SoftSide * wide) : 0, from = mood * wide;
            Lay(context, from + side, 0, side, 0, wide - 2 * side, high, share, share);
            if (side > 0)
            {
                Lay(context, from, 0, 0, 0, side, high, 0, share);
                Lay(context, from + wide - side, 0, wide - side, 0, side, high, share, 0);
            }

            if (_shape.moods < 2)
            {
                return;
            }

            if (_mouth >= 0)
            {
                Lay(context, _shape.mouth, _shape.mouths, mood * Mouths.Length + _mouth, share);
            }

            if (_eyes >= 0)
            {
                Lay(context, _shape.eyes, _shape.looks, mood * Looks + _eyes, share);
            }
        }

        private void Lay(MeshGenerationContext context, int[] place, int[] pictures, int picture, float share)
            => Lay(context, pictures[2 * picture], pictures[2 * picture + 1], place[0], place[1], place[2], place[3], share, share);

        // One rectangle of the sheet, both corners in its points from the upper left. How much of it is seen may change from left to right.
        private void Lay(MeshGenerationContext context, int fromX, int fromY, int x, int y, int width, int height, float left, float right)
        {
            Rect r = contentRect;
            float point = r.height / _library.Index.high;
            // Clockwise from the upper left corner, as shares of the rectangle.
            (Corners[0], Corners[1], Corners[2], Corners[3]) = (Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            int count = 4;
            if (Edge is (Vector2 above, Vector2 below))
            {
                var size = new Vector2(width * point, height * point);
                Vector2 corner = r.min + new Vector2(x, y) * point;
                count = Cut(count, (Inside(above) - corner) / size, (Inside(below) - corner) / size);
            }

            if (count < 3)
            {
                return;
            }

            MeshWriteData mesh = context.Allocate(count, 3 * (count - 2), _sheet);
            for (int i = 0; i < count; i++)
            {
                Vector2 c = Corners[i];
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(r.x + (x + c.x * width) * point, r.y + (y + c.y * height) * point, Vertex.nearZ),
                    tint = new Color(_light, _light, _light, Mathf.Lerp(left, right, c.x)),
                    uv = new Vector2((fromX + c.x * width) / _sheet.width, 1 - (fromY + c.y * height) / _sheet.height),
                });
            }

            for (int i = 2; i < count; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i - 1));
                mesh.SetNextIndex((ushort)i);
            }
        }

        // Takes away what lies to the right of an edge that goes down from one point to another.
        private static int Cut(int count, Vector2 above, Vector2 below)
        {
            float Beyond(Vector2 p) => (p.x - above.x) * (below.y - above.y) - (p.y - above.y) * (below.x - above.x);
            int left = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 here = Corners[i], next = Corners[(i + 1) % count];
                float a = Beyond(here), b = Beyond(next);
                if (a <= 0)
                {
                    Rest[left++] = here;
                }

                if ((a < 0 && b > 0) || (a > 0 && b < 0))
                {
                    Rest[left++] = here + (next - here) * (a / (a - b));
                }
            }

            System.Array.Copy(Rest, Corners, left);
            return left;
        }

        // Where a point of whatever this stands in lies in here, although this breathes and turns.
        private Vector2 Inside(Vector2 point)
        {
            Rect r = layout;
            float back = -_turn * Mathf.PI / 180, cos = Mathf.Cos(back), sin = Mathf.Sin(back);
            float x = point.x - r.x - (0.5f + _aside) * r.width, y = point.y - r.yMax;
            return new Vector2((cos * x - sin * y) / _stretch.x + 0.5f * r.width, (sin * x + cos * y) / _stretch.y + r.height);
        }
    }
}
