using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Story;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Reads a page to the player: whose voice is to be heard, how much of the text is written, what the mouth does meanwhile, and when it is
    /// time for the next page. A front end only plays the voice that is named here and shows the rest, so that a story takes its time
    /// everywhere in the same way, with the sound on or off.
    /// </summary>
    public sealed class Narration
    {
        /// <summary>Letters written in a second while nobody speaks.</summary>
        private const double Pace = 64;
        /// <summary>All of the text is there after this share of the voice: whoever reads is a little ahead of whoever speaks.</summary>
        private const double WrittenBy = 0.86;
        private const double BetweenVoices = 0.35;
        /// <summary>So much later than its frames begin one hears a line, because of how sound is packed.</summary>
        private const double Late = 0.046;
        /// <summary>What it takes to read a page that nobody speaks.</summary>
        private const double LeastToRead = 1.4;
        private const double ToReadALetter = 0.05;
        /// <summary>Nobody has read a page before that: it was a tap for the one before.</summary>
        private const double TooEarly = 0.35;
        /// <summary>A voice that has not arrived by then has to catch up.</summary>
        private const double LongestWait = 2.5;
        public const char Shut = 'x';

        private readonly struct Voice
        {
            public readonly VoiceLine Line;
            public readonly double From, To;
            /// <summary>No two voices of a game have the same.</summary>
            public readonly int Number;

            public Voice(int number, VoiceLine line, double from, double seconds)
            {
                Number = number;
                Line = line;
                From = from;
                To = from + seconds;
            }
        }

        private readonly List<Voice> _voices = new List<Voice>();
        private int _count;
        private int _length;
        private double _age;
        private double _waited;
        private double _clock;
        private double _spoken;
        private double _rest;
        private bool _written;
        private int _beats = 1;

        /// <summary>The story goes on by itself after a page. Otherwise every page waits for the player.</summary>
        public bool GoesOn { get; set; } = true;
        /// <summary>The front end is still fetching the voices of this page.</summary>
        public bool Waits { get; set; }

        /// <summary>How many letters of the text are written.</summary>
        public int Letters => _written || _length == 0 ? _length
            : Math.Min(_length, (int)(_clock * (_spoken > 0 ? _length / (_spoken * WrittenBy) : Pace)));

        // The voice that is heard at this moment, by its place in the list, or -1.
        private int Now
        {
            get
            {
                for (int i = 0; i < _voices.Count; i++)
                {
                    if (_clock >= _voices[i].From && _clock < _voices[i].To)
                    {
                        return i;
                    }
                }

                return -1;
            }
        }

        /// <summary>The name of what is to be heard, or nothing.</summary>
        public string Says => Now < 0 ? "" : _voices[Now].Line.id;
        /// <summary>A number that changes with every voice that begins, or 0 while there is none.</summary>
        public int Number => Now < 0 ? 0 : _voices[Now].Number;
        /// <summary>How far into it one is, seconds.</summary>
        public double Heard => Now < 0 ? 0 : _clock - _voices[Now].From;

        /// <summary>The letter for the mouth of whoever speaks: x closed, m pressed together, and a, e, i, o, u and f as one says them.</summary>
        public char Lips
        {
            get
            {
                int now = Now;
                if (now >= 0)
                {
                    string lips = _voices[now].Line.lips;
                    int at = (int)((_clock - _voices[now].From - Late) * _beats);
                    return at >= 0 && at < lips.Length ? lips[at] : Shut;
                }

                // Nobody has spoken this line, so the mouth only follows the writing.
                return _spoken > 0 || Letters >= _length ? Shut : "aemoei"[(int)(_clock * 9) % 6];
            }
        }

        /// <param name="rest">The pause after which the next page comes, or less than 0 for a page that waits for the player.</param>
        internal void Begin(StoryPage page, Voices voices, double rest)
        {
            _voices.Clear();
            _length = page.text.Length;
            _age = _waited = _clock = _spoken = 0;
            _rest = rest;
            _written = false;
            Waits = false;
            _beats = voices?.Beats ?? 1;
            foreach (string id in page.voices)
            {
                VoiceLine line = voices?.Find(id);
                if (line != null)
                {
                    _voices.Add(new Voice(++_count, line, _spoken > 0 ? _spoken + BetweenVoices : 0, voices.Seconds(id)));
                    _spoken = _voices[_voices.Count - 1].To;
                }
            }

            if (_spoken <= 0 && rest >= 0)
            {
                int letters = _length;
                foreach (string line in page.lines)
                {
                    letters += line.Length;
                }

                _rest += LeastToRead + ToReadALetter * letters;
            }
        }

        /// <summary>Returns whether it is time for the next page.</summary>
        internal bool Update(double dt)
        {
            _age += dt;
            if (Waits && (_waited += dt) < LongestWait)
            {
                return false;
            }

            _clock += dt;
            return GoesOn && _rest >= 0 && _clock > _spoken + _rest;
        }

        /// <summary>The player taps. Returns whether that means that they have read the page: otherwise it only writes the rest of it.</summary>
        internal bool Tap()
        {
            if (Letters < _length)
            {
                _written = true;
                return false;
            }

            return _age > TooEarly;
        }
    }
}
