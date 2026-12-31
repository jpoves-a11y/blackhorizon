using System;
using System.Collections.Generic;

namespace BlackHorizon.Story
{
    /// <summary>
    /// A question about the facts, as it stands in the screenplay: "trust.mercer >= 10 and not slate.gone or lives > 100".
    /// "and" binds more tightly than "or". A name alone asks whether it is anything but 0.
    /// </summary>
    public sealed class Condition
    {
        private struct Test
        {
            public string name;
            public string sign;
            public string other;
            public int number;
            public bool negated;
        }

        /// <summary>It holds when all tests of any one of the groups hold.</summary>
        private readonly List<List<Test>> _groups = new List<List<Test>>();

        /// <summary>As it was written.</summary>
        public string Source { get; }

        private Condition(string source)
        {
            Source = source;
        }

        /// <summary>Every fact that it asks about.</summary>
        public IEnumerable<string> Names
        {
            get
            {
                foreach (List<Test> group in _groups)
                {
                    foreach (Test test in group)
                    {
                        yield return test.name;
                        if (test.other != null)
                        {
                            yield return test.other;
                        }
                    }
                }
            }
        }

        /// <exception cref="FormatException">It cannot be understood. The message says why.</exception>
        public static Condition Parse(string source)
        {
            var condition = new Condition(source.Trim());
            string[] words = source.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var group = new List<Test>();
            int i = 0;
            while (true)
            {
                var test = new Test();
                if (i < words.Length && words[i] == "not")
                {
                    test.negated = true;
                    i++;
                }

                if (i >= words.Length || !IsName(words[i]))
                {
                    throw new FormatException($"expected the name of a fact in \"{source}\"");
                }

                test.name = words[i++];
                if (i < words.Length && IsSign(words[i]))
                {
                    test.sign = words[i++];
                    if (i >= words.Length)
                    {
                        throw new FormatException($"nothing to compare with in \"{source}\"");
                    }

                    if (!int.TryParse(words[i], out test.number))
                    {
                        test.other = IsName(words[i]) ? words[i] : throw new FormatException($"neither a number nor a name: \"{words[i]}\"");
                    }

                    i++;
                }

                group.Add(test);
                if (i >= words.Length)
                {
                    condition._groups.Add(group);
                    return condition;
                }

                switch (words[i++])
                {
                    case "and": break;
                    case "or":
                        condition._groups.Add(group);
                        group = new List<Test>();
                        break;
                    default: throw new FormatException($"expected \"and\" or \"or\" before \"{words[i - 1]}\"");
                }
            }
        }

        public bool Holds(Facts facts)
        {
            foreach (List<Test> group in _groups)
            {
                bool all = true;
                foreach (Test test in group)
                {
                    all &= Holds(test, facts);
                }

                if (all)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Holds(in Test test, Facts facts)
        {
            int value = facts[test.name], other = test.other != null ? facts[test.other] : test.number;
            bool holds;
            switch (test.sign)
            {
                case "=": holds = value == other; break;
                case "!=": holds = value != other; break;
                case ">=": holds = value >= other; break;
                case "<=": holds = value <= other; break;
                case ">": holds = value > other; break;
                case "<": holds = value < other; break;
                default: holds = value != 0; break;
            }

            return holds != test.negated;
        }

        private static bool IsSign(string word) => word == "=" || word == "!=" || word == ">=" || word == "<=" || word == ">" || word == "<";

        internal static bool IsName(string word)
        {
            if (string.IsNullOrEmpty(word) || !(word[0] >= 'a' && word[0] <= 'z') || word == "and" || word == "or" || word == "not")
            {
                return false;
            }

            foreach (char c in word)
            {
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '.' || c == '_'))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
