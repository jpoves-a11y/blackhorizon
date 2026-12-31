using System;
using System.Collections.Generic;

namespace BlackHorizon.Story
{
    /// <summary>
    /// What the story remembers: named whole numbers. A name that was never set counts as 0, so "slate.gone" is simply false until somebody
    /// writes it down. Trust runs from -100 to 100, a plain fact is 0 or 1, and "lives" counts people.
    /// </summary>
    public sealed class Facts
    {
        private readonly SortedDictionary<string, int> _values = new SortedDictionary<string, int>(StringComparer.Ordinal);

        public int this[string name]
        {
            get => _values.TryGetValue(name, out int value) ? value : 0;
            set
            {
                if (value == 0)
                {
                    _values.Remove(name);
                }
                else
                {
                    _values[name] = value;
                }
            }
        }

        public bool Is(string name) => this[name] != 0;

        /// <summary>How many facts begin with this and hold, for example all proofs.</summary>
        public int CountOf(string beginning)
        {
            int n = 0;
            foreach (KeyValuePair<string, int> pair in _values)
            {
                n += pair.Key.StartsWith(beginning, StringComparison.Ordinal) ? 1 : 0;
            }

            return n;
        }

        public void Clear() => _values.Clear();

        /// <summary>Forgets all that begin with this.</summary>
        public void Clear(string beginning)
        {
            var names = new List<string>(_values.Keys);
            foreach (string name in names)
            {
                if (name.StartsWith(beginning, StringComparison.Ordinal))
                {
                    _values.Remove(name);
                }
            }
        }

        /// <summary>For the save, which knows no dictionaries.</summary>
        public void Write(out string[] names, out int[] values)
        {
            names = new string[_values.Count];
            values = new int[_values.Count];
            _values.Keys.CopyTo(names, 0);
            _values.Values.CopyTo(values, 0);
        }

        public void Read(string[] names, int[] values)
        {
            _values.Clear();
            for (int i = 0; names != null && values != null && i < Math.Min(names.Length, values.Length); i++)
            {
                if (!string.IsNullOrEmpty(names[i]))
                {
                    this[names[i]] = values[i];
                }
            }
        }
    }
}
