using System;
using System.Collections.Generic;
using System.Text;

namespace BlackHorizon.Story
{
    /// <summary>A place in the story that moves on step by step. A flight has one for its course and one more for everything that happens on the way.</summary>
    public sealed class Strand
    {
        internal int at;
        internal int end;

        public Strand(int start, int end)
        {
            at = start;
            this.end = end;
        }

        public int At => at;
        public bool Over => at >= end;
    }

    /// <summary>
    /// Follows the screenplay. Conditions, jumps and facts are its own business; every other step is handed to whoever shows it, and it waits
    /// until it is asked for the next one.
    /// </summary>
    public sealed class Storyteller
    {
        public const int MostTrust = 100;
        private const string NoFace = "none";
        private const string Call = "you.call";
        private const string CallMark = "{" + Call + "}";

        private readonly StringBuilder _text = new StringBuilder();

        public Screenplay Play { get; }
        public Facts Facts { get; }

        public Storyteller(Screenplay play, Facts facts)
        {
            Play = play;
            Facts = facts;
        }

        /// <summary>The next step that has to be shown or done, or nothing when the strand has come to its end.</summary>
        public Step Next(Strand strand)
        {
            // A story that goes in circles without showing anything has a mistake; this keeps it from hanging the game.
            for (int i = 0; i < 10000 && strand.at < strand.end; i++)
            {
                Step step = Play.Steps[strand.at++];
                switch (step.Kind)
                {
                    case StepKind.Jump:
                        strand.at = step.To;
                        break;
                    case StepKind.Unless:
                        strand.at = step.When != null && step.When.Holds(Facts) ? strand.at : step.To;
                        break;
                    case StepKind.Set:
                        Set(step.Words);
                        break;
                    default:
                        if (step.When == null || step.When.Holds(Facts))
                        {
                            return step;
                        }

                        break;
                }
            }

            return null;
        }

        /// <summary>
        /// The next step of this kind, as things are now, unless something comes before it that ends the search. The strand stays where it is, and
        /// nothing is changed by looking.
        /// </summary>
        public Step Ahead(Strand strand, StepKind kind, Predicate<Step> ends)
        {
            int at = strand.at;
            for (int i = 0; i < 1000 && at < strand.end; i++)
            {
                Step step = Play.Steps[at++];
                bool holds = step.When == null || step.When.Holds(Facts);
                switch (step.Kind)
                {
                    case StepKind.Jump:
                        at = step.To;
                        break;
                    case StepKind.Unless:
                        at = step.When != null && holds ? at : step.To;
                        break;
                    case StepKind.On:
                        at = step.To;
                        break;
                    default:
                        if (holds && step.Kind == kind)
                        {
                            return step;
                        }

                        if (holds && ends(step))
                        {
                            return null;
                        }

                        break;
                }
            }

            return null;
        }

        /// <summary>Goes on with an answer to a choice.</summary>
        public void Choose(Strand strand, Step choice, int answer) => strand.at = choice.Answers[answer].Start;

        /// <summary>Goes on somewhere else, for example behind the block of an event.</summary>
        public static void Go(Strand strand, int to) => strand.at = to;

        /// <summary>Whether an answer can be taken, whether or not it is shown.</summary>
        public bool Open(Answer answer) => answer.When == null || answer.When.Holds(Facts);

        /// <summary>A sum of trust stays between its limits; everything else counts as far as it likes.</summary>
        public void Set(string name, int value)
        {
            bool feeling = name.StartsWith("trust.", StringComparison.Ordinal) || name.StartsWith("respect.", StringComparison.Ordinal);
            Facts[name] = feeling ? Math.Max(-MostTrust, Math.Min(MostTrust, value)) : value;
        }

        private void Set(string[] words)
        {
            int value = int.TryParse(words[2], out int number) ? number : Facts[words[2]];
            Set(words[0], words[1] == "=" ? value : words[1] == "+=" ? Facts[words[0]] + value : Facts[words[0]] - value);
        }

        /// <summary>
        /// A text in one language, with names in braces filled in: "{you.call}" becomes the word that the list of this name has for the value
        /// of the fact, and "{lives}" the number itself.
        /// </summary>
        public string Fill(Phrase phrase, string language)
        {
            if (phrase == null)
            {
                return "";
            }

            string text = phrase.In(language);
            int open = text.IndexOf('{');
            if (open < 0)
            {
                return text;
            }

            _text.Clear();
            int from = 0;
            while (open >= 0)
            {
                int close = text.IndexOf('}', open);
                if (close < 0)
                {
                    break;
                }

                _text.Append(text, from, open - from).Append(Word(text.Substring(open + 1, close - open - 1), language));
                from = close + 1;
                open = text.IndexOf('{', from);
            }

            return _text.Append(text, from, text.Length - from).ToString();
        }

        /// <summary>The name of the picture of somebody as things are now, or nothing for a voice without a face.</summary>
        public string Portrait(Person person)
        {
            if (person == null)
            {
                return "";
            }

            Portrait shown = person.Portraits.Find(p => p.When == null || p.When.Holds(Facts));
            return shown == null ? person.Id : shown.Name == NoFace ? "" : shown.Name;
        }

        /// <summary>
        /// The name of the voice of a line, or nothing for a line that cannot have been spoken beforehand because something is filled in.
        /// The callsign is the exception: such a line was spoken once for each of them.
        /// </summary>
        public string Voice(string who, Phrase phrase)
        {
            string text = phrase?.En ?? "";
            string rest = text.Replace(CallMark, "");
            return text.Length == 0 || rest.IndexOf('{') >= 0 ? "" : Voices.Id(who ?? Voices.Narrator, text, rest.Length < text.Length ? Facts[Call] : -1);
        }

        private string Word(string name, string language)
        {
            int value = Facts[name];
            return Play.Lists.TryGetValue(name, out List<Phrase> list) && list.Count > 0
                ? list[Math.Max(0, Math.Min(list.Count - 1, value))].In(language)
                : value.ToString();
        }
    }
}
