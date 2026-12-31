using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlackHorizon.Story;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>Everybody in the story has a face, and every mouth and every pair of eyes is where the list of portraits says.</summary>
    public sealed class PortraitTests
    {
        private const string Folder = "Assets/BlackHorizon/Art/Story/Faces";
        /// <summary>As in PortraitView and portrait.js: a, e, i, o, u, f and pressed together; shut, half open and looking away.</summary>
        private const int Mouths = 7;
        private const int Looks = 3;

        private static readonly FaceIndex Faces = TestData.Read<FaceIndex>(File.ReadAllText(Path.Combine(TestData.Root, Folder, "Faces.json")));

        // A PNG file says its size in its first bytes.
        private static (int wide, int high) Size(string name)
        {
            byte[] head = new byte[24];
            using (FileStream file = File.OpenRead(Path.Combine(TestData.Root, Folder, name + ".png")))
            {
                Assert.That(file.Read(head, 0, head.Length), Is.EqualTo(head.Length));
            }

            return (Number(head, 16), Number(head, 20));
        }

        private static int Number(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];

        [Test]
        public void Whoever_speaks_or_is_introduced_has_a_face()
        {
            Screenplay play = ScreenplayTests.Load();
            var seen = new HashSet<string>(play.Steps.Where(s => s.Kind == StepKind.Say || s.Kind == StepKind.Brief || s.Kind == StepKind.Meet || s.Kind == StepKind.Fate)
                .Select(s => s.Who).Where(who => who != null));
            // Somebody without a picture for the moment is seen under their own name, as in Storyteller.Portrait.
            string[] wanted = play.People.Where(p => seen.Contains(p.Id))
                .SelectMany(p => p.Portraits.Select(f => f.Name).Concat(p.Portraits.All(f => f.When != null) ? new[] { p.Id } : Array.Empty<string>()))
                .Where(name => name != "none").Distinct().ToArray();
            string[] there = Faces.faces.Select(f => f.id).ToArray();
            Assert.That(wanted.Length, Is.GreaterThan(20));
            Assert.That(wanted.Except(there), Is.Empty, "no face");
            Assert.That(there.Except(wanted), Is.Empty, "nobody has this face");
        }

        [Test]
        public void Every_part_of_a_face_is_on_its_sheet()
        {
            foreach (FaceSheet face in Faces.faces)
            {
                (int wide, int high) = Size(face.id);
                // Whoever wears a helmet has one picture, and nothing in it moves.
                Assert.That(face.moods, Is.EqualTo(1).Or.EqualTo(Enum.GetNames(typeof(Face)).Length), face.id);
                Assert.That(wide, Is.EqualTo(face.moods * Faces.wide), face.id);
                Assert.That(high, Is.GreaterThanOrEqualTo(Faces.high), face.id);
                int moving = face.moods > 1 ? face.moods : 0;
                Assert.That((face.mouths.Length, face.looks.Length), Is.EqualTo((2 * Mouths * moving, 2 * Looks * moving)), face.id);
                foreach ((int[] place, int[] pictures) in moving > 0 ? new[] { (face.mouth, face.mouths), (face.eyes, face.looks) } : Array.Empty<(int[], int[])>())
                {
                    Assert.That(place[0] >= 0 && place[1] >= 0 && place[0] + place[2] <= Faces.wide && place[1] + place[3] <= Faces.high, $"{face.id} reaches over the edge of the picture");
                    for (int i = 0; i < pictures.Length; i += 2)
                    {
                        Assert.That(pictures[i] >= 0 && pictures[i] + place[2] <= wide && pictures[i + 1] >= Faces.high && pictures[i + 1] + place[3] <= high, $"{face.id}: picture {i / 2}");
                    }
                }
            }
        }

        [Test]
        public void The_book_has_a_small_picture_of_everybody()
        {
            (int wide, int high) = Size("Small");
            int[] small = Faces.small;
            Assert.That(wide, Is.EqualTo(small[0] * small[2]));
            Assert.That(high, Is.GreaterThanOrEqualTo(small[1] * ((Faces.faces.Length + small[2] - 1) / small[2])));
        }
    }
}
