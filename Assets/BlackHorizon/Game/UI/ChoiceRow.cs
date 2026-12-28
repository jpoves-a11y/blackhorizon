using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.UI
{
    /// <summary>A row of buttons of which one is chosen.</summary>
    internal sealed class ChoiceRow<T>
    {
        private readonly List<(T value, Button button)> _options = new List<(T, Button)>();
        private readonly Func<T> _get;

        /// <param name="options">Texts come from <paramref name="texts"/> when they start with "@", and are shown as they are otherwise.</param>
        /// <param name="notes">Adds a second line to each button, from the key of the option with ".note" behind it.</param>
        public ChoiceRow(VisualElement holder, LiveTexts texts, Func<T> get, Action<T> set, bool notes, params (T value, string text)[] options)
        {
            _get = get;
            foreach ((T value, string text) in options)
            {
                var button = new Button { name = text.TrimStart('@') };
                button.AddToClassList("choice");
                button.clicked += () =>
                {
                    set(value);
                    Refresh();
                };
                AddLine(button, texts, text, "choice-name");
                if (notes)
                {
                    AddLine(button, texts, text + ".note", "choice-note");
                }

                holder.Add(button);
                _options.Add((value, button));
            }

            Refresh();
        }

        /// <summary>Marks the button that is chosen now. Needed when something else changed the value.</summary>
        public void Refresh()
        {
            T current = _get();
            foreach ((T value, Button button) in _options)
            {
                button.EnableInClassList("chosen", EqualityComparer<T>.Default.Equals(value, current));
            }
        }

        private static void AddLine(VisualElement button, LiveTexts texts, string text, string style)
        {
            var line = new Label { pickingMode = PickingMode.Ignore };
            line.AddToClassList(style);
            button.Add(line);
            if (text[0] != '@')
            {
                line.text = text;
                return;
            }

            string key = text.Substring(1);
            line.text = texts[key];
            texts.Changed += () => line.text = texts[key];
        }
    }
}
