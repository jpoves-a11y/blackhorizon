using System;
using BlackHorizon.Story;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Tells a page to the player: how much of the text is written, what the mouth of whoever says it does meanwhile, and when it is time for the
    /// next page. Nobody is heard, one reads. A front end only shows what is said here, so that a story takes its time everywhere in the same way.
    /// </summary>
    public sealed class Narration
    {
        /// <summary>Letters written in a second. That is faster than anybody reads, so the eye never has to wait.</summary>
        private const double Pace = 58;
        /// <summary>Letters said in a second. Nobody hears it, but the mouth moves as if.</summary>
        private const double Speech = 17;
        /// <summary>The mouth holds the last vowel over so many letters. In a longer knot of consonants it only opens a little.</summary>
        private const int Held = 3;
        /// <summary>What it takes to read a page, for whoever lets the story go on by itself.</summary>
        private const double LeastToRead = 1.5;
        private const double ToReadALetter = 0.058;
        /// <summary>Nobody has read a page before that: it was a tap for the one before.</summary>
        private const double TooEarly = 0.35;
        /// <summary>A picture that has not arrived by then has to catch up.</summary>
        private const double LongestWait = 2.5;
        public const char Shut = 'x';

        private string _text = "";
        private double _age;
        private double _waited;
        private double _clock;
        private double _rest;
        private bool _written;

        /// <summary>The story goes on by itself once there was time to read a page. Otherwise every page waits for the player.</summary>
        public bool GoesOn { get; set; }
        /// <summary>The front end is still fetching the picture of this page. Nothing is told about it before it can be seen.</summary>
        public bool Waits { get; set; }

        /// <summary>How many letters of the text are written.</summary>
        public int Letters => _written ? _text.Length : Math.Min(_text.Length, (int)(_clock * Pace));

        /// <summary>The letter for the mouth of whoever speaks: x closed, m pressed together, and a, e, i, o, u and f as one says them.</summary>
        public char Lips => LipsAt(_text, (int)(_clock * Speech));

        /// <summary>The mouth while this letter of a text is said.</summary>
        public static char LipsAt(string text, int at)
        {
            for (int i = at; i >= 0 && at < text.Length && i > at - Held; i--)
            {
                switch (char.ToLowerInvariant(text[i]))
                {
                    case 'a': case 'á': return 'a';
                    case 'e': case 'é': return 'e';
                    case 'i': case 'í': case 'y': return 'i';
                    case 'o': case 'ó': return 'o';
                    case 'u': case 'ú': case 'ü': case 'w': return 'u';
                    case 'm': case 'b': case 'p': return 'm';
                    case 'f': case 'v': return 'f';
                    case '.': case ',': case ':': case ';': case '!': case '?': case '…': case '—': return Shut;
                }
            }

            return at >= 0 && at < text.Length ? 'e' : Shut;
        }

        /// <param name="rest">The pause after which the next page comes, or less than 0 for a page that waits for the player.</param>
        internal void Begin(StoryPage page, double rest)
        {
            _text = page.text;
            _age = _waited = _clock = 0;
            _rest = rest;
            _written = false;
            Waits = false;
            if (rest >= 0)
            {
                int letters = _text.Length;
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
            return GoesOn && _rest >= 0 && _clock > _rest;
        }

        /// <summary>The player taps. Returns whether that means that they have read the page: otherwise it only writes the rest of it.</summary>
        internal bool Tap()
        {
            if (Letters < _text.Length)
            {
                _written = true;
                return false;
            }

            return _age > TooEarly;
        }
    }
}
