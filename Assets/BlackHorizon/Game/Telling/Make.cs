using System;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>Short ways to put elements together. A look is a class of Interface.uss, or several with spaces between them.</summary>
    internal static class Make
    {
        /// <summary>Whatever is null is left out.</summary>
        public static VisualElement Box(string look, params VisualElement[] inside) => Fill(new VisualElement { pickingMode = PickingMode.Ignore }, look, inside);

        /// <summary>A text, or null when there is nothing to write.</summary>
        public static Label Text(string look, string text)
            => string.IsNullOrEmpty(text) ? null : Fill(new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false }, look);

        public static Button Button(string look, string text, Action action) => Fill(new Button(action) { text = text, enableRichText = false }, look);

        /// <summary>One line for each text, or null when there are none.</summary>
        public static VisualElement List(string look, string[] lines)
        {
            if (lines.Length == 0)
            {
                return null;
            }

            VisualElement list = Box("list");
            foreach (string line in lines)
            {
                list.Add(Box("list-line", look.Length > 0 ? Box(look) : null, Text("list-text", line)));
            }

            return list;
        }

        public static T Fill<T>(T element, string look, params VisualElement[] inside) where T : VisualElement
        {
            foreach (string name in look.Split(' '))
            {
                if (name.Length > 0)
                {
                    element.AddToClassList(name);
                }
            }

            foreach (VisualElement part in inside)
            {
                if (part != null)
                {
                    element.Add(part);
                }
            }

            return element;
        }

        public static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
