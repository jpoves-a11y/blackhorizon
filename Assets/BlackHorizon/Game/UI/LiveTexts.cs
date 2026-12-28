using System;
using System.Collections.Generic;
using BlackHorizon.Localisation;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.UI
{
    /// <summary>
    /// Every text of the menus, in the language of the moment. An element whose text in the UXML is "@some.key" shows the entry with
    /// that key and changes when the player picks another language.
    /// </summary>
    internal sealed class LiveTexts
    {
        private readonly List<(TextElement element, string key)> _bound = new List<(TextElement, string)>();

        public LiveTexts(VisualElement root)
        {
            root.Query<TextElement>().ForEach(e =>
            {
                if (e.text != null && e.text.StartsWith("@", StringComparison.Ordinal))
                {
                    _bound.Add((e, e.text.Substring(1)));
                }
            });
        }

        /// <summary>For parts that write their own texts.</summary>
        public event Action Changed;

        public TextTable Table { get; private set; } = TextTable.None;
        public string this[string key] => Table[key];

        public void Use(TextTable table)
        {
            Table = table;
            foreach ((TextElement element, string key) in _bound)
            {
                element.text = table[key];
            }

            Changed?.Invoke();
        }

        /// <summary>A whole number, or one with digits after the separator, written the way the language does.</summary>
        public string Number(double value, int digits = 0) => value.ToString("N" + digits, Table.Numbers);
    }
}
