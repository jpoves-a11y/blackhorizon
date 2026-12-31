using System;
using System.Collections.Generic;
using System.Text;

namespace BlackHorizon.Story
{
    /// <summary>A line as it was spoken: where it is in the sound of its chapter, and what the mouth does meanwhile.</summary>
    [Serializable]
    public sealed class VoiceLine
    {
        public string id = "";
        /// <summary>The file it is in: the name of a chapter.</summary>
        public string pack = "";
        /// <summary>The first frame of it, and how many.</summary>
        public int at;
        public int count;
        /// <summary>One letter for each moment: x closed, m pressed together, and a, e, i, o, u and f as one says them.</summary>
        public string lips = "";
    }

    /// <summary>
    /// Everything that is spoken in one language. tools/audio/voice_pack.py writes it. Each chapter is one sound file made of frames of the
    /// same length and size, so that a line can be cut out of it without reading the rest.
    /// </summary>
    [Serializable]
    public sealed class VoiceIndex
    {
        /// <summary>Samples in a second and in a frame, and bytes in a frame.</summary>
        public int rate = 24000;
        public int frame = 576;
        public int bytes = 96;
        /// <summary>Letters for the mouth in a second.</summary>
        public int beats = 15;
        public VoiceLine[] lines = Array.Empty<VoiceLine>();
    }

    /// <summary>Finds the voice of a line. A line that nobody has spoken is only read.</summary>
    public sealed class Voices
    {
        /// <summary>Whoever tells the story, where nobody else speaks.</summary>
        public const string Narrator = "_";

        private const uint Basis = 2166136261;
        private const uint Prime = 16777619;

        private readonly Dictionary<string, VoiceLine> _lines = new Dictionary<string, VoiceLine>(StringComparer.Ordinal);
        private readonly VoiceIndex _index;

        public Voices(VoiceIndex index)
        {
            _index = index;
            foreach (VoiceLine line in index.lines)
            {
                _lines[line.id] = line;
            }
        }

        /// <summary>Letters for the mouth in a second.</summary>
        public int Beats => _index.beats;

        public VoiceLine Find(string id) => _lines.TryGetValue(id, out VoiceLine line) ? line : null;

        /// <summary>How long it takes to say this, or 0.</summary>
        public double Seconds(string id)
        {
            VoiceLine line = Find(id);
            return line == null ? 0 : (double)line.count * _index.frame / _index.rate;
        }

        /// <summary>
        /// The name of the sound of a line: a sum over who says it and what it says in English, the same as in tools/audio/voices.py. So a line
        /// keeps its voice when the ones around it change, and has none any more once it is written differently.
        /// </summary>
        /// <param name="call">Which callsign is in it, or less than 0 for a line without one.</param>
        public static string Id(string who, string english, int call = -1)
        {
            uint sum = Basis;
            foreach (byte b in Encoding.UTF8.GetBytes(call < 0 ? who + "|" + english : who + "|" + english + "|" + call))
            {
                sum = unchecked((sum ^ b) * Prime);
            }

            return sum.ToString("x8");
        }
    }
}
