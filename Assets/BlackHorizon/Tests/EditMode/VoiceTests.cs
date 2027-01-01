using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlackHorizon.Story;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The story is spoken from its first line to its last, in every language, and the sound files hold what their lists say.</summary>
    public sealed class VoiceTests
    {
        private const string Folder = "Assets/BlackHorizon/Audio/Voices";
        private const string Shapes = "xmaeiouf";

        private static string Place(string language, string file) => Path.Combine(TestData.Root, Folder, language, file);

        internal static VoiceIndex Index(string language) => TestData.Read<VoiceIndex>(File.ReadAllText(Place(language, "Voices.json")));

        // What Campaign and Mission want to be heard, and who says it. Nobody stands for the narrator.
        private static IEnumerable<(string who, Phrase text)> Said(Screenplay play)
        {
            IEnumerable<Phrase> told = play.People.Select(p => p.Says).Concat(play.Proofs.Select(p => p.Text)).Concat(play.Endings.Select(e => e.Text))
                .Concat(play.Chapters.Select(c => c.Title)).Concat(play.Chapters.SelectMany(c => c.SoFar).Select(r => r.Text))
                .Concat(play.Steps.Where(s => s.Kind == StepKind.Card || s.Kind == StepKind.Choice || s.Kind == StepKind.Report || s.Kind == StepKind.Fate).Select(s => s.Text));
            return told.Select(text => ((string)null, text)).Concat(play.Steps.Where(s => s.Kind == StepKind.Say || s.Kind == StepKind.Brief).Select(s => (s.Who, s.Text)));
        }

        [TestCase("en")]
        [TestCase("es")]
        public void Every_line_of_the_story_is_spoken_and_no_other(string language)
        {
            Screenplay play = ScreenplayTests.Load();
            var teller = new Storyteller(play, new Facts());
            var wanted = new Dictionary<string, string>();
            foreach ((string who, Phrase text) in Said(play).Where(s => !string.IsNullOrEmpty(s.text?.En)))
            {
                // A line with a callsign in it is spoken once for each of them. One with another number in it can only be read.
                for (int call = 0; call < play.Lists["you.call"].Count; call++)
                {
                    teller.Facts["you.call"] = call;
                    string id = teller.Voice(who, text);
                    if (id.Length > 0)
                    {
                        wanted[id] = $"{who}: {text.En}";
                    }
                }
            }

            string[] spoken = Index(language).lines.Select(l => l.id).ToArray();
            Assert.That(wanted.Count, Is.GreaterThan(1500));
            Assert.That(wanted.Keys.Except(spoken).Select(id => wanted[id]), Is.Empty, "run tools/audio/voices.py speak and pack");
            Assert.That(spoken.Except(wanted.Keys), Is.Empty, "nobody says these any more");
            Assert.That(spoken, Is.Unique);
        }

        [TestCase("en")]
        [TestCase("es")]
        public void Every_line_can_be_cut_out_of_its_sound(string language)
        {
            VoiceIndex index = Index(language);
            foreach (IGrouping<string, VoiceLine> pack in index.lines.GroupBy(l => l.pack))
            {
                byte[] sound = File.ReadAllBytes(Place(language, pack.Key + ".mp3"));
                Assert.That(sound.Length % index.bytes, Is.Zero, $"{pack.Key} consists of whole frames");
                int end = 0;
                foreach (VoiceLine line in pack.OrderBy(l => l.at))
                {
                    Assert.That(line.at, Is.GreaterThanOrEqualTo(end), $"{pack.Key}: {line.id} begins in the line before it");
                    end = line.at + line.count;
                    int first = line.at * index.bytes;
                    Assert.That(line.count, Is.GreaterThan(0), line.id);
                    Assert.That(end * index.bytes, Is.LessThanOrEqualTo(sound.Length), $"{pack.Key}: {line.id} ends after the sound");
                    Assert.That(sound[first] == 0xff && (sound[first + 1] & 0xe0) == 0xe0, $"{pack.Key}: {line.id} does not begin with a frame");
                }
            }
        }

        [TestCase("en")]
        [TestCase("es")]
        public void A_mouth_moves_for_as_long_as_its_voice(string language)
        {
            VoiceIndex index = Index(language);
            foreach (VoiceLine line in index.lines)
            {
                // After the last word there is a little silence.
                double seconds = (double)line.count * index.frame / index.rate, silent = seconds - (double)line.lips.Length / index.beats;
                Assert.That(silent, Is.InRange(-0.1, 0.35), line.id);
                Assert.That(line.lips.All(c => Shapes.IndexOf(c) >= 0), line.id);
                Assert.That(line.lips.Any(c => "aeiou".IndexOf(c) >= 0), $"{line.id} is said with the mouth closed");
            }
        }
    }
}
