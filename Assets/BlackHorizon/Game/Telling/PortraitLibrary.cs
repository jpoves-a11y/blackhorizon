using System;
using System.Collections.Generic;
using BlackHorizon.Game.Data;
using BlackHorizon.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>Everybody who has a face, by name.</summary>
    internal sealed class PortraitLibrary
    {
        private readonly Dictionary<string, (FaceSheet shape, Texture2D sheet, int place)> _faces = new Dictionary<string, (FaceSheet, Texture2D, int)>(StringComparer.Ordinal);
        private readonly Texture2D _small;

        public FaceIndex Index { get; }
        /// <summary>Width of a picture by its height.</summary>
        public float Ratio => (float)Index.wide / Index.high;

        public PortraitLibrary(StorySet content)
        {
            Index = JsonUtility.FromJson<FaceIndex>(content.faces.text);
            _small = content.smallPortraits;
            for (int i = 0; i < Index.faces.Length; i++)
            {
                FaceSheet shape = Index.faces[i];
                Texture2D sheet = Array.Find(content.portraits, p => p != null && p.name == shape.id);
                if (sheet != null)
                {
                    _faces[shape.id] = (shape, sheet, i);
                }
            }
        }

        public bool Has(string name) => _faces.ContainsKey(name);

        /// <param name="right">They stand on the right side and look to the left.</param>
        public PortraitView Create(string name, int mood, bool right) => new PortraitView(this, _faces[name].shape, _faces[name].sheet, mood, right);

        /// <summary>A small picture that stands still, or null.</summary>
        public VisualElement Still(string name)
        {
            if (!_faces.TryGetValue(name, out var face))
            {
                return null;
            }

            int row = Index.small[2], rows = Mathf.CeilToInt((float)Index.faces.Length / row);
            var still = new VisualElement { pickingMode = PickingMode.Ignore };
            still.AddToClassList("still");
            still.style.backgroundImage = new StyleBackground(_small);
            still.style.backgroundSize = new BackgroundSize(Length.Percent(100 * row), Length.Percent(100 * rows));
            still.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, Share(face.place % row, row));
            still.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, Share(face.place / row, rows));
            return still;
        }

        // A percentage counts the room that the picture leaves, as in CSS: 0 is one edge, 100 the other.
        private static Length Share(int place, int count) => Length.Percent(100f * place / Mathf.Max(1, count - 1));
    }
}
