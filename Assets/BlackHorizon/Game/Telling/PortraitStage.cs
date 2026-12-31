using System;
using System.Collections.Generic;
using BlackHorizon.Gameplay;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>The people of a scene, two at most, who stay where they are from page to page.</summary>
    internal sealed class PortraitStage
    {
        private readonly VisualElement _box;
        private readonly PortraitLibrary _library;
        private readonly List<PortraitView> _here = new List<PortraitView>();
        private readonly List<PortraitView> _going = new List<PortraitView>();
        private PortraitView _speaker;

        public PortraitStage(VisualElement box, PortraitLibrary library)
        {
            _box = box;
            _library = library;
        }

        public bool Empty => _here.Count == 0;

        /// <summary>Everybody as the core places them. Whoever is not among them goes.</summary>
        public void Show(StoryActor[] actors)
        {
            for (int i = _here.Count - 1; i >= 0; i--)
            {
                PortraitView p = _here[i];
                if (!Array.Exists(actors, a => Is(p, a)))
                {
                    p.Leaving = true;
                    _going.Add(p);
                    _here.RemoveAt(i);
                }
            }

            _speaker = null;
            foreach (StoryActor actor in actors)
            {
                if (!_library.Has(actor.portrait))
                {
                    continue;
                }

                PortraitView p = _here.Find(there => Is(there, actor));
                if (p == null)
                {
                    p = _library.Create(actor.portrait, actor.face, actor.right);
                    _here.Add(p);
                    _box.Add(p);
                }

                p.Mood = actor.face;
                _speaker = actor.speaks ? p : _speaker;
            }
        }

        /// <summary>Call once per frame.</summary>
        public void Update(float dt, char letter)
        {
            foreach (PortraitView p in _here)
            {
                p.Update(dt, letter, p == _speaker, p != _speaker);
            }

            for (int i = _going.Count - 1; i >= 0; i--)
            {
                _going[i].Update(dt, Narration.Shut, false, true);
                if (_going[i].Gone)
                {
                    _going[i].RemoveFromHierarchy();
                    _going.RemoveAt(i);
                }
            }
        }

        private static bool Is(PortraitView p, StoryActor actor) => p.Name == actor.portrait && p.Right == actor.right;
    }
}
