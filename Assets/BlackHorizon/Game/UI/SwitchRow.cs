using System;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.UI
{
    /// <summary>A text with an on-off switch behind it. The whole row reacts to a finger.</summary>
    internal sealed class SwitchRow
    {
        public SwitchRow(VisualElement holder, LiveTexts texts, string key, Func<bool> get, Action<bool> set)
        {
            var row = new Button { name = key };
            row.AddToClassList("switch");
            var text = new Label { pickingMode = PickingMode.Ignore };
            texts.Changed += () => text.text = texts[key];
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("switch-track");
            var knob = new VisualElement { pickingMode = PickingMode.Ignore };
            knob.AddToClassList("switch-knob");
            track.Add(knob);
            row.Add(text);
            row.Add(track);
            row.EnableInClassList("on", get());
            row.clicked += () =>
            {
                set(!get());
                row.EnableInClassList("on", get());
            };
            holder.Add(row);
        }
    }
}
