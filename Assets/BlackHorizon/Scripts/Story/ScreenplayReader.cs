using System;
using System.Collections.Generic;
using System.Globalization;

namespace BlackHorizon.Story
{
    /// <summary>
    /// Reads the files in Data/Story: plain text that looks like a screenplay, with the Spanish line right below the English one.
    /// docs/STORY_LANGUAGE.md explains every word of it. Mistakes do not stop the reader; it notes them with file and line and goes on, so
    /// that all of them can be seen at once.
    /// </summary>
    public sealed class ScreenplayReader
    {
        private struct Line
        {
            public string file;
            public int number;
            public string text;

            public string At => file + ":" + number;
        }

        /// <summary>The parts of a line with a text: "voss, sad (quietly | en voz baja) [trust.voss > 0]: Text".</summary>
        private struct Spoken
        {
            public string word;
            /// <summary>The line says what became of somebody.</summary>
            public bool fate;
            public Face face;
            public Phrase mood;
            public Condition when;
            public string text;
        }

        private readonly List<Line> _lines = new List<Line>();
        private readonly HashSet<string> _people = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<KeyValuePair<Step, Line>> _jumps = new List<KeyValuePair<Step, Line>>();
        private readonly Screenplay _play = new Screenplay();
        private readonly List<string> _problems = new List<string>();
        private int _next;
        private Chapter _chapter;
        /// <summary>How many things of this chapter have a number instead of a name.</summary>
        private int _numbered;

        private ScreenplayReader()
        {
        }

        /// <param name="names">Of the files, for messages.</param>
        /// <param name="problems">Everything that is wrong with them. Empty when the story can be told.</param>
        public static Screenplay Read(string[] names, string[] texts, out string[] problems)
        {
            var reader = new ScreenplayReader();
            for (int i = 0; i < texts.Length; i++)
            {
                reader.Add(names[i], texts[i]);
            }

            reader.ReadAll();
            problems = reader._problems.ToArray();
            return reader._play;
        }

        private void Add(string name, string text)
        {
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                _lines.Add(new Line { file = name, number = i + 1, text = line });
                if (line.StartsWith("person ", StringComparison.Ordinal))
                {
                    _people.Add(line.Substring(7).Trim());
                }
            }
        }

        private bool More => _next < _lines.Count;
        private string Now => _lines[_next].text;

        private void Wrong(in Line line, string what) => _problems.Add(line.At + ": " + what);

        private void ReadAll()
        {
            while (More)
            {
                Line line = _lines[_next];
                string[] words = Words(line.text);
                switch (words[0])
                {
                    case "person": ReadPerson(words); break;
                    case "proof": ReadProof(words); break;
                    case "place": ReadPlace(words); break;
                    case "shot": ReadShot(words); break;
                    case "ending": ReadEnding(words); break;
                    case "list": ReadList(words); break;
                    case "chapter":
                    case "side": ReadChapter(words); break;
                    default:
                        Wrong(line, $"\"{words[0]}\" stands outside of every chapter");
                        _next++;
                        break;
                }
            }

            foreach (KeyValuePair<Step, Line> jump in _jumps)
            {
                string label = jump.Key.Label;
                if (_play.Labels.TryGetValue(label, out int to))
                {
                    jump.Key.To = to;
                }
                else
                {
                    Wrong(jump.Value, $"there is no \"{label}\"");
                    jump.Key.To = _play.Steps.Count;
                }
            }
        }

        // ---- People, places, proofs, lists -------------------------------------------------------------------------------------------

        private void ReadPerson(string[] words)
        {
            var person = new Person { Id = words.Length > 1 ? words[1] : "" };
            _play.People.Add(person);
            Fields((line, plain) =>
            {
                switch (plain[0])
                {
                    case "side" when plain.Length == 2: person.Side = plain[1]; return true;
                    case "trust" when plain.Length == 2: person.Trust = plain[1]; return true;
                    case "face" when plain.Length > 1:
                        // "face jonah_mask [not jonah.back]"
                        int open = line.text.IndexOf('[');
                        person.Portraits.Add(new Portrait
                        {
                            Name = plain[1], When = open < 0 ? null : Ask(line, line.text.Substring(open + 1).TrimEnd(']')),
                        });
                        return true;
                    default: return false;
                }
            }, (spoken, phrase) =>
            {
                switch (spoken.word)
                {
                    case "name": person.Name = phrase; return true;
                    case "call": person.Call = phrase; return true;
                    case "role": person.Role = phrase; return true;
                    case "says": person.Says = phrase; return true;
                    case "about": person.About.Add(new Remark { When = spoken.when, Text = phrase }); return true;
                    default: return false;
                }
            });
        }

        private void ReadProof(string[] words)
        {
            var proof = new Proof { Id = words.Length > 1 ? words[1] : "" };
            _play.Proofs.Add(proof);
            Fields((line, plain) => false, (spoken, phrase) =>
            {
                switch (spoken.word)
                {
                    case "name": proof.Name = phrase; return true;
                    case "text": proof.Text = phrase; return true;
                    case "missing": proof.Missing = phrase; return true;
                    default: return false;
                }
            });
        }

        private void ReadEnding(string[] words)
        {
            var ending = new Ending { Id = words.Length > 1 ? words[1] : "" };
            _play.Endings.Add(ending);
            Fields((line, plain) => false, (spoken, phrase) =>
            {
                switch (spoken.word)
                {
                    case "name": ending.Name = phrase; return true;
                    case "text": ending.Text = phrase; return true;
                    case "hint": ending.Hint = phrase; return true;
                    default: return false;
                }
            });
        }

        // The lines of a block without any steps in it, up to its "end".
        private void Fields(Func<Line, string[], bool> plain, Func<Spoken, Phrase, bool> text)
        {
            for (_next++; More; )
            {
                Line line = _lines[_next];
                if (line.text == "end")
                {
                    _next++;
                    return;
                }

                bool known = Speaks(line, out Spoken spoken) ? text(spoken, ReadPhrase(spoken.text)) : plain(line, Words(_lines[_next++].text));
                if (!known)
                {
                    Wrong(line, $"nobody knows what \"{line.text}\" means here");
                }
            }

            _problems.Add("a block has no end");
        }

        private void ReadPlace(string[] words)
        {
            Line line = _lines[_next++];
            var place = new Place { Id = words.Length > 1 ? words[1] : "" };
            if (words.Length != 3 || !Numbers(words[2], out double[] at) || at.Length < 2 || at.Length > 3)
            {
                Wrong(line, "a place is written as: place name east,north,height");
                return;
            }

            place.East = at[0];
            place.North = at[1];
            place.Height = at.Length > 2 ? at[2] : 0;
            if (More && Now.StartsWith("name:", StringComparison.Ordinal))
            {
                place.Name = ReadPhrase(Now.Substring(5).Trim());
            }

            _play.Places.Add(place);
        }

        private void ReadShot(string[] words)
        {
            Line line = _lines[_next++];
            var shot = new Shot { Id = words.Length > 1 ? words[1] : "" };
            bool fits = words.Length >= 4 && Numbers(words[2], out shot.From) && shot.From.Length == 3 && Numbers(words[3], out shot.At) && shot.At.Length == 3;
            fits = fits && (words.Length < 5 || Number(words[4], out shot.Fov)) && (words.Length < 6 || Number(words[5], out shot.Drift))
                && (words.Length < 7 || Number(words[6], out shot.Light));
            if (!fits)
            {
                Wrong(line, "a view is written as: shot name east,north,height east,north,height degrees drift light");
                return;
            }

            _play.Shots.Add(shot);
        }

        private void ReadList(string[] words)
        {
            var list = new List<Phrase>();
            _play.Lists[words.Length > 1 ? words[1] : ""] = list;
            for (_next++; More; )
            {
                Line line = _lines[_next];
                if (line.text == "end")
                {
                    _next++;
                    return;
                }

                if (line.text.StartsWith("- ", StringComparison.Ordinal))
                {
                    list.Add(ReadPhrase(line.text.Substring(2).Trim()));
                    continue;
                }

                Wrong(line, "a list has lines that begin with \"- \"");
                _next++;
            }
        }

        // ---- Chapters ----------------------------------------------------------------------------------------------------------------

        private void ReadChapter(string[] words)
        {
            Line line = _lines[_next++];
            bool side = words[0] == "side";
            _chapter = new Chapter { Id = words.Length > 1 ? words[1] : "", Number = -1, Start = _play.Steps.Count };
            if (!side && (words.Length != 4 || !int.TryParse(words[2], out _chapter.Act) || !int.TryParse(words[3], out _chapter.Number)))
            {
                Wrong(line, "a chapter is written as: chapter name act number");
            }
            else if (side && (words.Length != 3 || !int.TryParse(words[2], out _chapter.Act)))
            {
                Wrong(line, "a chapter in between is written as: side name act");
            }

            _numbered = 0;
            _play.Chapters.Add(_chapter);
            while (More && Speaks(_lines[_next], out Spoken s) && (s.word == "title" || s.word == "when" || s.word == "sofar"))
            {
                Phrase phrase = ReadPhrase(s.text);
                switch (s.word)
                {
                    case "title": _chapter.Title = phrase; break;
                    case "when": _chapter.When = phrase; break;
                    default: _chapter.SoFar.Add(new Remark { When = s.when, Text = phrase }); break;
                }
            }

            string stopped = Block(flight: false);
            if (stopped != null)
            {
                Wrong(_lines[_next], $"\"{stopped}\" closes nothing");
                _next++;
                Block(flight: false);
            }

            _chapter.End = _play.Steps.Count;
        }

        /// <summary>Reads steps up to a line that closes a block and returns that line without reading it, or nothing at the end of the chapter.</summary>
        private string Block(bool flight)
        {
            while (More)
            {
                Line line = _lines[_next];
                if (line.text == "end" || line.text == "else" || line.text[0] == '>')
                {
                    return line.text;
                }

                string[] words = Words(line.text);
                if (words[0] == "chapter" || words[0] == "side" || words[0] == "person" || words[0] == "proof" || words[0] == "place" || words[0] == "shot"
                    || words[0] == "list" || words[0] == "ending")
                {
                    return null;
                }

                if (Speaks(line, out Spoken spoken))
                {
                    ReadText(line, spoken, flight);
                }
                else
                {
                    _next++;
                    ReadStep(line, words, flight);
                }
            }

            return null;
        }

        private Step Add(StepKind kind, in Line line, params string[] words)
        {
            var step = new Step { Kind = kind, At = line.At, Words = words };
            _play.Steps.Add(step);
            return step;
        }

        private void ReadText(in Line line, in Spoken spoken, bool flight)
        {
            Phrase phrase = ReadPhrase(spoken.text);
            StepKind kind;
            string who = null;
            switch (spoken.word)
            {
                case "_": kind = StepKind.Say; break;
                case "card": kind = StepKind.Card; break;
                case "where": kind = StepKind.Where; break;
                case "report": kind = StepKind.Report; break;
                case "changed": kind = StepKind.Changed; break;
                case "brief" when flight: kind = StepKind.Brief; break;
                case "goal" when flight: kind = StepKind.Goal; break;
                case "hint" when flight: kind = StepKind.Hint; break;
                case "extra" when flight: kind = StepKind.Extra; break;
                case "fail" when flight: kind = StepKind.Fail; break;
                default:
                    kind = StepKind.Say;
                    who = spoken.word;
                    if (!_people.Contains(who))
                    {
                        Wrong(line, $"nobody is called \"{who}\"");
                    }

                    break;
            }

            Step step = Add(spoken.fate ? StepKind.Fate : kind, line);
            step.Who = who;
            step.Mood = spoken.mood;
            step.Face = spoken.face;
            step.When = spoken.when;
            step.Text = phrase;
            if (kind == StepKind.Report || kind == StepKind.Changed)
            {
                Label(step, line, spoken.word + ++_numbered);
            }
        }

        private void ReadStep(in Line line, string[] words, bool flight)
        {
            string[] rest = new string[words.Length - 1];
            Array.Copy(words, 1, rest, 0, rest.Length);
            string all = line.text.Substring(words[0].Length).Trim();
            switch (words[0])
            {
                case "if": ReadIf(line, all, flight); break;
                case "choice": ReadChoice(line, rest, flight); break;
                case "set": ReadSet(line, rest); break;
                case "goto" when rest.Length == 1: Jump(line, rest[0]); break;
                case "scene" when rest.Length == 1 && !flight: Label(Add(StepKind.Scene, line, rest), line, rest[0]); break;
                case "flight" when rest.Length == 1 && !flight: ReadFlight(line, rest); break;
                case "title" when rest.Length == 0: Add(StepKind.Title, line); break;
                case "look": Add(StepKind.Look, line, rest); break;
                case "picture" when rest.Length == 1 && !flight: Add(StepKind.Picture, line, rest); break;
                case "watch" when rest.Length == 1 && !flight: Add(StepKind.Watch, line, rest); break;
                case "music": Add(StepKind.Music, line, rest); break;
                case "sound" when rest.Length == 1: Add(StepKind.Sound, line, rest); break;
                case "meet" when rest.Length == 1:
                    Add(StepKind.Meet, line, rest).Who = rest[0];
                    if (!_people.Contains(rest[0]))
                    {
                        Wrong(line, $"nobody is called \"{rest[0]}\"");
                    }

                    break;
                case "learn" when rest.Length == 1: Add(StepKind.Learn, line, rest); break;
                case "visit" when rest.Length == 3 && rest[1] == "then":
                    _jumps.Add(new KeyValuePair<Step, Line>(Add(StepKind.Visit, line, rest), line));
                    _play.Steps[_play.Steps.Count - 1].Label = Full(rest[2]);
                    break;
                case "finish" when rest.Length == 1: Add(StepKind.Finish, line, rest); break;
                case "on" when flight && rest.Length > 0:
                    Step on = Add(StepKind.On, line, rest);
                    Close(line, Block(flight: true));
                    on.To = _play.Steps.Count;
                    break;
                default:
                    if (flight)
                    {
                        Add(StepKind.Do, line, words);
                    }
                    else
                    {
                        Wrong(line, $"nobody knows what \"{line.text}\" means");
                    }

                    break;
            }
        }

        private void Close(in Line opened, string stopped)
        {
            if (stopped == "end")
            {
                _next++;
                return;
            }

            Wrong(opened, "this has no end");
        }

        private void ReadFlight(in Line line, string[] rest)
        {
            Step flight = Add(StepKind.Flight, line, rest);
            Label(flight, line, rest[0]);
            Close(line, Block(flight: true));
            flight.To = _play.Steps.Count;
            Add(StepKind.FlightEnd, line);
        }

        private void ReadIf(in Line line, string condition, bool flight)
        {
            Step unless = Add(StepKind.Unless, line);
            unless.When = Ask(line, condition);
            string stopped = Block(flight);
            if (stopped == "else")
            {
                _next++;
                Step over = Add(StepKind.Jump, line);
                unless.To = _play.Steps.Count;
                stopped = Block(flight);
                over.To = _play.Steps.Count;
            }
            else
            {
                unless.To = _play.Steps.Count;
            }

            Close(line, stopped);
        }

        private void ReadChoice(in Line line, string[] rest, bool flight)
        {
            Step choice = Add(StepKind.Choice, line);
            if (rest.Length > 0 && !Number(rest[0], out choice.Seconds))
            {
                Wrong(line, "a choice is followed by nothing or by the seconds there are for it");
            }

            if (More && Now.StartsWith("ask:", StringComparison.Ordinal))
            {
                choice.Text = ReadPhrase(Now.Substring(4).Trim());
            }

            var answers = new List<Answer>();
            var ends = new List<Step>();
            string stopped = More ? Now : null;
            while (stopped != null && stopped[0] == '>')
            {
                Line said = _lines[_next];
                var answer = new Answer();
                string text = stopped.Substring(1).Trim();
                if (text.StartsWith("[", StringComparison.Ordinal))
                {
                    int close = text.IndexOf(']');
                    answer.When = Ask(said, close < 0 ? "" : text.Substring(1, close - 1));
                    text = text.Substring(close + 1).Trim();
                }

                answer.Text = ReadPhrase(text);
                if (More && Now[0] == '~')
                {
                    answer.Stakes = ReadPhrase(Now.Substring(1).Trim());
                }

                if (More && Now.StartsWith("locked:", StringComparison.Ordinal))
                {
                    answer.Locked = ReadPhrase(Now.Substring(7).Trim());
                }

                answer.Start = _play.Steps.Count;
                answers.Add(answer);
                stopped = Block(flight);
                ends.Add(Add(StepKind.Jump, said));
            }

            foreach (Step end in ends)
            {
                end.To = _play.Steps.Count;
            }

            choice.Answers = answers.ToArray();
            if (answers.Count < 2)
            {
                Wrong(line, "a choice needs at least two answers");
            }
            else if (answers[answers.Count - 1].When != null)
            {
                Wrong(line, "the last answer has to be open to everybody: it is also the one for those who say nothing");
            }

            Close(line, stopped);
        }

        private void ReadSet(in Line line, string[] rest)
        {
            bool fits = rest.Length == 3 && Condition.IsName(rest[0]) && (rest[1] == "=" || rest[1] == "+=" || rest[1] == "-=")
                && (int.TryParse(rest[2], out _) || Condition.IsName(rest[2]));
            if (!fits)
            {
                Wrong(line, "a fact is written down as: set name = 1, set name += 5 or set name -= 5");
                return;
            }

            Add(StepKind.Set, line, rest);
        }

        private void Jump(in Line line, string to)
        {
            Step jump = Add(StepKind.Jump, line);
            jump.Label = Full(to);
            _jumps.Add(new KeyValuePair<Step, Line>(jump, line));
        }

        private string Full(string label) => label.IndexOf('/') >= 0 ? label : _chapter.Id + "/" + label;

        private void Label(Step step, in Line line, string label)
        {
            step.Label = Full(label);
            if (_play.Labels.ContainsKey(step.Label))
            {
                Wrong(line, $"there are two places called \"{step.Label}\"");
            }

            _play.Labels[step.Label] = _play.Steps.Count - 1;
        }

        // ---- Lines -------------------------------------------------------------------------------------------------------------------

        private Condition Ask(in Line line, string condition)
        {
            try
            {
                return Condition.Parse(condition);
            }
            catch (FormatException e)
            {
                Wrong(line, e.Message);
                return null;
            }
        }

        // Reads the line it stands on, whose English text is already known, and the Spanish one below it.
        private Phrase ReadPhrase(string english)
        {
            Line line = _lines[_next++];
            if (english.Length == 0)
            {
                Wrong(line, "there is no text");
            }

            if (More && Now == "==")
            {
                _next++;
                return new Phrase(english, english);
            }

            if (More && Now[0] == '=')
            {
                string spanish = Now.Substring(1).Trim();
                _next++;
                return new Phrase(english, spanish);
            }

            Wrong(line, "the Spanish line is missing");
            return new Phrase(english, english);
        }

        // "word, face (mood | the same in Spanish) [condition]: text", and "after word, face [condition]: text" for what became of somebody
        private bool Speaks(in Line line, out Spoken spoken)
        {
            spoken = default;
            string text = line.text;
            if (text.StartsWith("after ", StringComparison.Ordinal))
            {
                spoken.fate = true;
                text = text.Substring(6).TrimStart();
            }

            int i = 0;
            while (i < text.Length && (text[i] >= 'a' && text[i] <= 'z' || text[i] == '_'))
            {
                i++;
            }

            if (i == 0)
            {
                return false;
            }

            spoken.word = text.Substring(0, i);
            if (i < text.Length && text[i] == ',')
            {
                int from = ++i + 1;
                for (i = from; i < text.Length && text[i] >= 'a' && text[i] <= 'z'; i++)
                {
                }

                string face = i > from ? text.Substring(from, i - from) : "";
                spoken.face = (Face)Array.IndexOf(Faces, face);
                if (spoken.face < 0)
                {
                    Wrong(line, $"there is no face \"{face}\"");
                    spoken.face = Face.Calm;
                }
            }

            while (i < text.Length && text[i] == ' ')
            {
                i++;
            }

            if (i < text.Length && text[i] == '(')
            {
                int close = text.IndexOf(')', i);
                if (close < 0)
                {
                    return false;
                }

                string[] both = text.Substring(i + 1, close - i - 1).Split('|');
                spoken.mood = new Phrase(both[0].Trim(), both[both.Length - 1].Trim());
                if (both.Length != 2)
                {
                    Wrong(line, "how something is said has two languages: (quietly | en voz baja)");
                }

                for (i = close + 1; i < text.Length && text[i] == ' '; i++)
                {
                }
            }

            string condition = null;
            if (i < text.Length && text[i] == '[')
            {
                int close = text.IndexOf(']', i);
                if (close < 0)
                {
                    return false;
                }

                condition = text.Substring(i + 1, close - i - 1);
                for (i = close + 1; i < text.Length && text[i] == ' '; i++)
                {
                }
            }

            if (i >= text.Length || text[i] != ':')
            {
                return false;
            }

            spoken.text = text.Substring(i + 1).Trim();
            spoken.when = condition == null ? null : Ask(line, condition);
            return true;
        }

        /// <summary>The words for <see cref="Face"/>. Whoever is calm needs none.</summary>
        private static readonly string[] Faces = { "calm", "warm", "hard", "sad", "wide" };

        private static string[] Words(string line) => line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

        private static bool Number(string text, out double number) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

        /// <summary>Several numbers with commas between them and no spaces: "1200,-300,50".</summary>
        public static bool Numbers(string text, out double[] numbers)
        {
            string[] parts = text.Split(',');
            numbers = new double[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!Number(parts[i], out numbers[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
