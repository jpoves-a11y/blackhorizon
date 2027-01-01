using System;
using System.Linq;
using BlackHorizon.Story;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The language of the screenplays: what it understands, and that it says where something is wrong.</summary>
    public sealed class StoryLanguageTests
    {
        private const string People = @"
person ada
side varkos
trust trust.ada
name: Ada
= Ada
says: Counts.
= Cuenta.
about: She counts.
= Ella cuenta.
about [trust.ada > 5]: She counts on you.
= Cuenta contigo.
end
person bo
name: Bo
==
end
";

        internal static Screenplay Play(string text)
        {
            Screenplay play = ScreenplayReader.Read(new[] { "people", "test" }, new[] { People, text }, out string[] problems);
            Assert.That(problems, Is.Empty);
            return play;
        }

        private static string[] Problems(string text)
        {
            ScreenplayReader.Read(new[] { "people", "test" }, new[] { People, text }, out string[] problems);
            return problems;
        }

        private static string Told(Screenplay play, Facts facts, params int[] answers)
        {
            var teller = new Storyteller(play, facts);
            var strand = new Strand(0, play.Steps.Count);
            string told = "";
            int next = 0;
            for (Step step = teller.Next(strand); step != null; step = teller.Next(strand))
            {
                told += step.Text == null ? "" : teller.Fill(step.Text, "es") + " ";
                if (step.Kind == StepKind.Choice)
                {
                    teller.Choose(strand, step, answers[next++]);
                }
            }

            return told.Trim();
        }

        [TestCase("a", 1, ExpectedResult = true)]
        [TestCase("a", 0, ExpectedResult = false)]
        [TestCase("not a", 0, ExpectedResult = true)]
        [TestCase("a >= 3", 3, ExpectedResult = true)]
        [TestCase("a > 3", 3, ExpectedResult = false)]
        [TestCase("a = 2 or a = 4", 4, ExpectedResult = true)]
        [TestCase("a != 2 and a < 5", 4, ExpectedResult = true)]
        [TestCase("a != 2 and a < 5 or b", 7, ExpectedResult = false)]
        [TestCase("a > b", 1, ExpectedResult = true)]
        [TestCase("a < -5", -6, ExpectedResult = true)]
        public bool A_condition_asks_about_facts(string condition, int a)
        {
            var facts = new Facts { ["a"] = a };
            return Condition.Parse(condition).Holds(facts);
        }

        [TestCase("")]
        [TestCase("a >")]
        [TestCase("a b")]
        [TestCase("a and")]
        [TestCase("Ada")]
        [TestCase("a > >")]
        public void A_condition_that_makes_no_sense_is_refused(string condition) => Assert.Throws<FormatException>(() => Condition.Parse(condition));

        [Test]
        public void Facts_come_back_from_a_save_as_they_were()
        {
            var facts = new Facts { ["a"] = 3, ["b.c"] = -4, ["gone"] = 1 };
            facts["gone"] = 0;
            facts.Write(out string[] names, out int[] values);
            var read = new Facts();
            read.Read(names, values);
            Assert.That(names, Is.EqualTo(new[] { "a", "b.c" }));
            Assert.That(read["a"], Is.EqualTo(3));
            Assert.That(read["b.c"], Is.EqualTo(-4));
            Assert.That(read.Is("gone"), Is.False);
            read["b.d"] = 1;
            Assert.That(read.CountOf("b."), Is.EqualTo(2));
            read.Clear("b.");
            Assert.That(read.CountOf(""), Is.EqualTo(1));
        }

        [Test]
        public void A_person_has_a_side_a_name_and_a_page()
        {
            Person ada = Play("").Who("ada");
            Assert.That(ada.Side, Is.EqualTo("varkos"));
            Assert.That(ada.Trust, Is.EqualTo("trust.ada"));
            Assert.That(ada.Says.In("es"), Is.EqualTo("Cuenta."));
            Assert.That(ada.About.Count, Is.EqualTo(2));
            Assert.That(ada.About[1].When.Source, Is.EqualTo("trust.ada > 5"));
        }

        [Test]
        public void A_chapter_is_told_line_by_line()
        {
            Screenplay play = Play(@"
place hill 100,-200,50
name: The Hill
= La Colina
shot far 1,2,3 4,5,6 35 0.5
ending good
name: Good
= Bueno
text: It ended well.
= Acabó bien.
hint: Be kind.
= Sé amable.
end
chapter first 1 1
title: The First
= El primero
when: Today
= Hoy
sofar: Nothing yet.
= Nada aún.
sofar [late]: It is late.
= Es tarde.
scene hall
look far 17.5 rain
_: Rain.
= Lluvia.
ada (quietly | en voz baja): One.
= Uno.
bo [trust.ada > 0]: Never.
= Nunca.
set trust.ada += 4
bo [trust.ada = 4]: Two.
= Dos.
after ada [not gone]: She went home.
= Se fue a casa.
finish good
");
            Chapter first = play.Chapter("first");
            Assert.That((first.Number, first.Act, first.Side, first.SoFar.Count), Is.EqualTo((1, 1, false, 2)));
            Assert.That(play.Labels.Keys, Is.EquivalentTo(new[] { "first/hall" }));
            Assert.That((play.Where("hill").East, play.Where("hill").North, play.Where("hill").Height), Is.EqualTo((100, -200, 50)));
            Assert.That((play.View("far").Fov, play.View("far").Drift), Is.EqualTo((35, 0.5)));
            Assert.That(play.Ending("good").Hint.En, Is.EqualTo("Be kind."));
            Step one = play.Steps.First(s => s.Who == "ada");
            Assert.That((one.Mood.En, one.Mood.Es), Is.EqualTo(("quietly", "en voz baja")));
            Assert.That(play.Steps.First(s => s.Kind == StepKind.Fate).Who, Is.EqualTo("ada"));
            Assert.That(Told(play, new Facts()), Is.EqualTo("Lluvia. Uno. Dos. Se fue a casa."));
        }

        private const string Fork = @"
chapter fork 1 1
title: Fork
= Horca
choice
ask: Which way?
= ¿Por dónde?
> [brave] Up.
= Arriba.
~ The rope may break.
= La cuerda puede romperse.
locked: You are afraid.
= Tienes miedo.
_: Up.
= Arriba.
set high = 1
> Down.
= Abajo.
_: Down.
= Abajo.
goto out
end
if high
_: High.
= Alto.
else
_: Never.
= Nunca.
end
scene out
_: Out.
= Fuera.
";

        [Test]
        public void An_answer_decides_how_it_goes_on()
        {
            Screenplay play = Play(Fork);
            Assert.That(Told(play, new Facts(), 0), Is.EqualTo("¿Por dónde? Arriba. Alto. Fuera."));
            Assert.That(Told(play, new Facts(), 1), Is.EqualTo("¿Por dónde? Abajo. Fuera."));
            Step choice = play.Steps.First(s => s.Kind == StepKind.Choice);
            Assert.That(choice.Answers.Select(a => a.Stakes?.En), Is.EqualTo(new[] { "The rope may break.", null }));
            Assert.That(choice.Answers[0].Locked.Es, Is.EqualTo("Tienes miedo."));
            Assert.That(new Storyteller(play, new Facts()).Open(choice.Answers[0]), Is.False);
            Assert.That(new Storyteller(play, new Facts { ["brave"] = 1 }).Open(choice.Answers[0]), Is.True);
        }

        [Test]
        public void Names_in_braces_are_filled_in()
        {
            Screenplay play = Play(@"
list you.call
- Two
= Dos
- Moth
= Polilla
end
");
            var teller = new Storyteller(play, new Facts { ["you.call"] = 1, ["lives"] = 112 });
            var phrase = new Phrase("{you.call}, {lives} people, {nobody}.", "{lives}, {you.call}.");
            Assert.That(teller.Fill(phrase, "en"), Is.EqualTo("Moth, 112 people, 0."));
            Assert.That(teller.Fill(phrase, "es"), Is.EqualTo("112, Polilla."));
            teller.Facts["you.call"] = 9;
            Assert.That(teller.Fill(phrase, "es"), Is.EqualTo("112, Polilla."), "the last one, rather than an error");
        }

        [Test]
        public void Trust_has_its_limits_and_numbers_have_none()
        {
            var teller = new Storyteller(Play(""), new Facts());
            teller.Set("trust.ada", 5000);
            teller.Set("respect.bo", -5000);
            teller.Set("lives", 5000);
            Assert.That((teller.Facts["trust.ada"], teller.Facts["respect.bo"], teller.Facts["lives"]), Is.EqualTo((100, -100, 5000)));
        }

        [Test]
        public void A_view_drifts_and_may_be_lighter()
        {
            Screenplay play = Play("shot a 1,2,3 4,5,6 40 0.5\nshot b 1,2,3 4,5,6 40 0.5 1.8\n");
            Assert.That(play.View("a").From, Is.EqualTo(new[] { 1.0, 2, 3 }));
            Assert.That((play.View("a").Fov, play.View("a").Drift, play.View("a").Light), Is.EqualTo((40.0, 0.5, 1.0)));
            Assert.That(play.View("b").Light, Is.EqualTo(1.8));
        }

        /// <summary>Whoever plays the story can see what is coming and get it ready, without going on.</summary>
        [TestCase(0, "near")]
        [TestCase(1, "far")]
        public void One_can_look_ahead(int brave, string next)
        {
            Screenplay play = Play(@"
shot near 1,2,3 4,5,6 40 0
shot far 1,2,3 4,5,6 40 0
chapter a 1 1
title: A
= A
_: One.
= Uno.
if brave
look far
else
look near
end
_: Two.
= Dos.
look far
");
            var teller = new Storyteller(play, new Facts { ["brave"] = brave });
            var strand = new Strand(play.Chapters[0].Start, play.Chapters[0].End);
            int at = strand.At;
            Assert.That(teller.Ahead(strand, StepKind.Look, s => false).Words, Is.EqualTo(new[] { next }));
            Assert.That(teller.Ahead(strand, StepKind.Look, s => s.Kind == StepKind.Say), Is.Null, "somebody speaks before it");
            Assert.That(teller.Ahead(strand, StepKind.Flight, s => false), Is.Null);
            Assert.That(strand.At, Is.EqualTo(at));
        }

        [TestCase("_: Hello.", "outside of every chapter")]
        [TestCase("chapter a 1 1\n_: Hello.", "Spanish")]
        [TestCase("chapter a 1\n", "chapter name act number")]
        [TestCase("chapter a 1 1\ncarl: Hello.\n= Hola.", "carl")]
        [TestCase("chapter a 1 1\nmeet carl", "carl")]
        [TestCase("chapter a 1 1\ngoto nowhere", "nowhere")]
        [TestCase("chapter a 1 1\nif x\n_: A.\n= A.", "no end")]
        [TestCase("chapter a 1 1\nend", "closes nothing")]
        [TestCase("chapter a 1 1\ndance", "dance")]
        [TestCase("chapter a 1 1\nset x 5", "written down")]
        [TestCase("chapter a 1 1\nscene b\nscene b", "two places")]
        [TestCase("chapter a 1 1\nada (loudly): Hello.\n= Hola.", "two languages")]
        [TestCase("chapter a 1 1\nchoice\n> A.\n= A.\nend", "two answers")]
        [TestCase("chapter a 1 1\nchoice\n> A.\n= A.\n> [b] B.\n= B.\nend", "open to everybody")]
        [TestCase("chapter a 1 1\nif 5 > x\n_: A.\n= A.\nend", "name of a fact")]
        [TestCase("place a here", "east,north,height")]
        [TestCase("shot a 1,2,3", "degrees drift")]
        public void A_mistake_is_reported_with_its_place(string text, string about)
        {
            string[] problems = Problems(text);
            Assert.That(problems, Is.Not.Empty);
            Assert.That(problems, Has.Some.Contains(about));
            Assert.That(problems, Has.Some.StartsWith("test:").Or.Some.Contains("no end"));
        }
    }
}
