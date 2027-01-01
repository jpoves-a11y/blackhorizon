using BlackHorizon.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>
    /// The frame around what the story shows in the middle of a flight: the black bars of a cinema, or the paper edge of a photograph. Both are
    /// there at once. The bars slide away again, and a photograph begins with a flash.
    /// </summary>
    internal sealed class SightFrame : VisualElement
    {
        private const float BarShare = 0.09f;
        private const float LeastBar = 34;
        private const float OpeningSeconds = 0.3f;
        private const float FlashSeconds = 0.45f;
        /// <summary>The paper edge and the radius of its corners. It begins outside of the screen, so that nothing shines through at the corners.</summary>
        private const float EdgeShare = 0.017f;
        private const float CornerShare = 0.012f;
        private const float Beyond = 12;

        private readonly VisualElement _upper = Make.Box("sight-bar");
        private readonly VisualElement _lower = Make.Box("sight-bar");
        private readonly VisualElement _paper = Make.Box("sight-paper");
        private readonly VisualElement _flash = Make.Box("sight-flash");
        private MissionSight _sight;
        private float _bars;
        private float _light;
        private float _height = 400;

        public SightFrame()
        {
            pickingMode = PickingMode.Ignore;
            Make.Fill(this, "cover", _paper, _flash, _upper, _lower);
            _lower.style.bottom = 0;
            Draw();
        }

        /// <summary>How far the words have to stay away from the lower edge.</summary>
        public static float Bottom(MissionSight sight, float height)
            => sight == MissionSight.Film ? Bar(height) + 0.022f * height : 0.044f * height;

        public void Place(float height)
        {
            _height = height;
            float edge = Beyond + EdgeShare * height, corner = edge + CornerShare * height;
            IStyle s = _paper.style;
            s.left = s.right = s.top = s.bottom = -Beyond;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = edge;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = corner;
            Draw();
        }

        public void Show(MissionSight sight)
        {
            if (sight == _sight)
            {
                return;
            }

            _light = sight == MissionSight.Photo ? 1 : 0;
            _bars = sight == MissionSight.Film ? 1 : sight == MissionSight.Photo ? 0 : _bars;
            _sight = sight;
            Draw();
        }

        /// <summary>Nothing of it is left at once: the flight is over.</summary>
        public void PutAway()
        {
            _sight = MissionSight.Flight;
            _bars = _light = 0;
            Draw();
        }

        public void Update(float dt)
        {
            bool closes = _sight != MissionSight.Film && _bars > 0;
            if (closes || _light > 0)
            {
                _bars = closes ? Mathf.Max(0, _bars - dt / OpeningSeconds) : _bars;
                _light = Mathf.Max(0, _light - dt / FlashSeconds);
                Draw();
            }
        }

        private static float Bar(float height) => Mathf.Max(LeastBar, BarShare * height);

        private void Draw()
        {
            Make.Show(_paper, _sight == MissionSight.Photo);
            Make.Show(_flash, _light > 0);
            _flash.style.opacity = _light;
            _upper.style.height = _lower.style.height = _bars * Bar(_height);
        }
    }
}
