using System;

namespace BlackHorizon.Story
{
    /// <summary>
    /// How far the player has come in the story, in fields that every reader of JSON understands. A place is the label of a scene or a flight,
    /// and what has happened are the facts at that moment.
    /// </summary>
    [Serializable]
    public sealed class CampaignSave
    {
        /// <summary>How it stood when a chapter began, so that one can go back there.</summary>
        [Serializable]
        public sealed class Beginning
        {
            public string chapter = "";
            public string[] names = Array.Empty<string>();
            public int[] values = Array.Empty<int>();
        }

        /// <summary>Goes up when the story is told anew, and what somebody has decided in the old one no longer means anything.</summary>
        public const int Current = 2;

        public int version = Current;
        /// <summary>There is a story to go on with.</summary>
        public bool begun;
        /// <summary>It has been told to the end at least once.</summary>
        public bool finished;
        public string chapter = "";
        /// <summary>The scene or flight in which it goes on, or nothing for the beginning of the chapter.</summary>
        public string label = "";
        /// <summary>Where a chapter in between leads back to.</summary>
        public string back = "";
        public string[] names = Array.Empty<string>();
        public int[] values = Array.Empty<int>();
        public Beginning[] beginnings = Array.Empty<Beginning>();
        /// <summary>The endings that the player has seen, in any story.</summary>
        public string[] endings = Array.Empty<string>();

        /// <summary>Repairs what an edited or half-written file may contain.</summary>
        public void Sanitise()
        {
            if (version != Current)
            {
                version = Current;
                begun = finished = false;
                chapter = label = back = "";
                names = endings = Array.Empty<string>();
                values = Array.Empty<int>();
                beginnings = Array.Empty<Beginning>();
            }

            chapter ??= "";
            label ??= "";
            back ??= "";
            Pair(ref names, ref values);
            beginnings = Array.FindAll(beginnings ?? Array.Empty<Beginning>(), b => b != null && !string.IsNullOrEmpty(b.chapter));
            foreach (Beginning b in beginnings)
            {
                Pair(ref b.names, ref b.values);
            }

            endings = Array.FindAll(endings ?? Array.Empty<string>(), e => !string.IsNullOrEmpty(e));
            begun &= chapter.Length > 0;
        }

        private static void Pair(ref string[] names, ref int[] values)
        {
            names ??= Array.Empty<string>();
            values ??= Array.Empty<int>();
            int n = Math.Min(names.Length, values.Length);
            Array.Resize(ref names, n);
            Array.Resize(ref values, n);
        }

        /// <summary>How it stood when this chapter began, or nothing when the player has not been there.</summary>
        public Beginning Of(string id) => Array.Find(beginnings, b => b.chapter == id);

        /// <summary>Writes down how it stands at the beginning of a chapter.</summary>
        public void Begin(string id, Facts facts)
        {
            Beginning b = Of(id);
            if (b == null)
            {
                b = new Beginning { chapter = id };
                Array.Resize(ref beginnings, beginnings.Length + 1);
                beginnings[beginnings.Length - 1] = b;
            }

            facts.Write(out b.names, out b.values);
        }

        public void See(string ending)
        {
            finished = true;
            if (Array.IndexOf(endings, ending) < 0)
            {
                Array.Resize(ref endings, endings.Length + 1);
                endings[endings.Length - 1] = ending;
            }
        }
    }
}
