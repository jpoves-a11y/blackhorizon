using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Story;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>How a story is told page by page, saved, gone on with and gone back to, with a small one that has everything in it.</summary>
    public sealed class CampaignTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();
        private const string Story = @"
person you
name: {you.call}
= {you.call}
about: Flies.
= Vuela.
about [trust.ada > 5]: Kept a promise.
= Cumplió una promesa.
end
person ada
side varkos
trust trust.ada
name: Ada Lum
= Ada Lum
call: Lamp
= Farol
role: Keeper
= Farera
says: Never sleeps.
= No duerme nunca.
end
list you.call
- Two
= Dos
- Moth
= Polilla
end
proof tape
name: The tape
= La cinta
text: It is all on it.
= Está todo ahí.
missing: Something has been heard.
= Algo se oyó.
end
ending good
name: Morning
= Mañana
text: It got light.
= Se hizo de día.
hint: Stay up.
= No te duermas.
end
ending bad
name: Night
= Noche
text: It stayed dark.
= Siguió oscuro.
hint: Go to bed.
= Vete a dormir.
end
shot far 1000,2000,300 0,0,30 40 2
place tower 2000,-8000,60
name: The tower
= La torre
place bend 4000,-7000,60

chapter zero 0 0
title: Before
= Antes
_: A cold open.
= Un comienzo en frío.
title
_: After the title.
= Tras el título.

chapter first 1 1
title: The Lamp
= El farol
when: 3 March
= 3 de marzo
sofar: Nothing.
= Nada.
sofar [met.ada]: You know Ada.
= Conoces a Ada.
scene hall
look far 18 afterRain
music slow
where: The hall
= La sala
meet ada
ada (yawning | bostezando): Moth?
= ¿Polilla?
choice
ask: Your name?
= ¿Tu nombre?
> Two.
= Dos.
> Moth.
= Polilla.
set you.call = 1
set trust.ada += 30
changed: Ada likes your name.
= A Ada le gusta tu nombre.
end
sound click
learn tape
flight hop
sky 9 clear
start 0,-9000,900 90 700
map bend tower
brief: Fly.
= Vuela.
ada: Far.
= Lejos.
brief: Now.
= Ya.
fly
goal: Fly on.
= Sigue.
on lost ada
set mourned = 1
end
on done
set proud = 1
end
wait 2
choice 6
ask: Which way?
= ¿Por dónde?
> Left.
= Izquierda.
set left = 1
> Right.
= Derecha.
end
set flown = 1
report: You have flown.
= Has volado.
end
scene back
look far
_: Home.
= En casa.
choice
> [flown] Bed.
= Cama.
> A walk.
= Un paseo.
visit walk then out
end
scene out
look
_: Out.
= Fuera.

side walk 1
title: A Walk
= Un paseo
scene way
look far
_: Walking.
= Andando.
changed: Somebody saw you.
= Alguien te vio.

chapter second 1 2
title: The End
= El fin
scene end
look far
after ada: Sleeps.
= Duerme.
if left
finish good
else
finish bad
end
";

        private FlightSession _session;
        private Campaign _campaign;
        private int _saved;

        /// <param name="story">Another story than the usual one.</param>
        private void Create(CampaignSave save = null, string language = "en", string story = Story)
        {
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), Terrain,
                TestData.LoadWeapons()) { Texts = TestData.Texts(language) };
            _session.SetLayout(ScreenLayout.Phone);
            Screenplay play = ScreenplayReader.Read(new[] { "small" }, new[] { story }, out string[] problems);
            Assert.That(problems, Is.Empty);
            _campaign = new Campaign(_session, play, save ?? new CampaignSave(), TestData.Texts(language));
            _saved = 0;
            _campaign.Saved += () => _saved++;
        }

        private void Run(double seconds)
        {
            for (int i = 0; i < seconds * 60; i++)
            {
                _session.Update(new SessionInput(), 1 / 60.0);
                _campaign.Update(1 / 60.0);
            }
        }

        private StoryPage Next()
        {
            _campaign.Next();
            return _campaign.Show();
        }

        // Everything the player reads up to a page of this kind, one line for each page.
        private List<string> ReadUpTo(PageKind kind, params int[] answers)
        {
            var read = new List<string>();
            int next = 0;
            for (int i = 0; i < 100 && _campaign.Page != kind; i++)
            {
                StoryPage page = _campaign.Show();
                read.Add(page.kind == (int)PageKind.Title ? page.title : page.text);
                if (_campaign.Page == PageKind.Choice)
                {
                    _campaign.Choose(answers[next++]);
                }
                else
                {
                    _campaign.Next();
                }
            }

            return read;
        }

        [Test]
        public void The_story_goes_page_by_page()
        {
            Create();
            _campaign.Begin();
            Assert.That(ReadUpTo(PageKind.Meet), Is.EqualTo(new[] { "A cold open.", "Before", "After the title.", "The Lamp" }));
            StoryPage page = _campaign.Show();
            Assert.That((page.who, page.name, page.call, page.role, page.text, page.side), Is.EqualTo(("ada", "Ada Lum", "Lamp", "Keeper", "Never sleeps.", "varkos")));
            Assert.That((page.chapter, page.when, page.where, page.music), Is.EqualTo(("Chapter One", "3 March", "The hall", "slow")));
            Assert.That(page.sounds, Is.EqualTo(new[] { "meet" }));
            Assert.That(_campaign.Show().sounds, Is.Empty, "a sound is heard once");
            Assert.That(_session.Sky.Hour, Is.EqualTo(18).Within(0.01));
            Assert.That(_session.Weather.Wetness, Is.GreaterThan(0.5));

            page = Next();
            Assert.That((page.text, page.mood, page.name), Is.EqualTo(("Moth?", "yawning", "Lamp")), "whoever speaks goes by the short name");
            page = Next();
            Assert.That(page.kind, Is.EqualTo((int)PageKind.Choice));
            Assert.That(page.answers.Select(a => a.text), Is.EqualTo(new[] { "Two.", "Moth." }));
            _campaign.Choose(1);
            page = _campaign.Show();
            Assert.That((page.kind, page.name, page.role), Is.EqualTo(((int)PageKind.Learn, "The tape", "1 of 1 proofs")));
            Assert.That(page.news, Is.EqualTo("Ada likes your name."));
            Assert.That(page.sounds, Is.EqualTo(new[] { "remember", "click", "proof" }));
            page = Next();
            Assert.That((page.kind, page.text, page.last), Is.EqualTo(((int)PageKind.Brief, "Fly.", false)));
            Assert.That(_session.Story.State, Is.EqualTo(MissionState.Ready));
            Assert.That((page.start.name, page.start.east, page.start.north, page.route), Is.EqualTo(("You", 0.0, -9000.0, true)));
            Assert.That(page.marks.Select(m => (m.name, m.east, m.north)), Is.EqualTo(new[] { ("", 4000.0, -7000.0), ("The tower", 2000.0, -8000.0) }), "a place without a name is a bend on the way");
            page = Next();
            Assert.That((page.name, page.text, page.last), Is.EqualTo(("Lamp", "Far.", false)), "whatever is said before \"fly\" belongs to the briefing");
            page = Next();
            Assert.That((page.name, page.text, page.last), Is.EqualTo(("", "Now.", true)));
            Assert.That(Next().kind, Is.EqualTo((int)PageKind.Flight));
        }

        [Test]
        public void The_first_and_the_last_page_of_a_chapter_say_what_has_happened()
        {
            Create(language: "es");
            _campaign.Begin();
            ReadUpTo(PageKind.Title);
            Assert.That(_campaign.Show().chapter, Is.EqualTo("Prólogo"));
            _campaign.Next();
            ReadUpTo(PageKind.Title);
            StoryPage page = _campaign.Show();
            Assert.That((page.chapter, page.title, page.when), Is.EqualTo(("Capítulo uno", "El farol", "3 de marzo")));
            Assert.That(page.lines, Is.EqualTo(new[] { "Nada." }));
            _campaign.Next();
            ReadUpTo(PageKind.Brief, 1);
            _campaign.Skip();
            ReadUpTo(PageKind.Report, 0, 0);
            page = _campaign.Show();
            Assert.That(page.lines, Is.EqualTo(new[] { "Has volado." }));
            Assert.That(page.changed, Is.EqualTo(new[] { "A Ada le gusta tu nombre." }));
        }

        [Test]
        public void Whoever_knows_a_scene_can_hurry_to_whatever_has_to_be_decided_or_flown()
        {
            Create();
            _campaign.Begin();
            _campaign.Hurry();
            Assert.That((_campaign.Page, _campaign.Show().title), Is.EqualTo((PageKind.Title, "Before")), "a title is not left out");
            _campaign.Next();
            _campaign.Hurry();
            _campaign.Next();
            _campaign.Hurry();
            StoryPage page = _campaign.Show();
            Assert.That((page.kind, page.text), Is.EqualTo(((int)PageKind.Choice, "Your name?")));
            Assert.That(page.sounds, Is.Empty, "nothing is heard of what was left out");
            Assert.That(_campaign.Facts["met.ada"], Is.EqualTo(1), "but it has happened");
            _campaign.Hurry();
            Assert.That(_campaign.Page, Is.EqualTo(PageKind.Choice), "nobody else decides");
            _campaign.Choose(1);
            _campaign.Hurry();
            Assert.That((_campaign.Page, _campaign.Facts["proof.tape"]), Is.EqualTo((PageKind.Brief, 1)));
        }

        [Test]
        public void The_aircraft_waits_in_silence_until_the_briefing_is_over()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Brief, 1);
            Assert.That(_session.StandsStill);
            var before = _session.Position;
            Run(3);
            Assert.That(_session.Position, Is.EqualTo(before));
            ReadUpTo(PageKind.Flight);
            Assert.That(_session.StandsStill, Is.False);
            Run(1);
            Assert.That((_session.Position - before).Magnitude, Is.GreaterThan(100));
        }

        [Test]
        public void A_flight_is_flown_and_the_story_goes_on()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Flight, 0);
            Assert.That(_session.Position.y, Is.EqualTo(0).Within(1), "a place is east, north, height");
            Assert.That(_session.Position.x, Is.EqualTo(-9000).Within(1));
            Run(0.5);
            Assert.That(_campaign.Show().goal, Is.EqualTo("Fly on."));
            Run(2.5);
            StoryPage page = _campaign.Show();
            Assert.That(page.answers.Select(a => a.text), Is.EqualTo(new[] { "Left.", "Right." }));
            Assert.That(page.hurry, Is.True);
            Assert.That(_session.Story.Pace, Is.LessThan(0.3), "time waits for the player");
            _campaign.Choose(0);
            Run(1);
            Assert.That(_campaign.Page, Is.EqualTo(PageKind.Talk));
            Assert.That(_campaign.Show().text, Is.EqualTo("Home."));
            Assert.That(_campaign.Facts.Is("left") && _campaign.Facts.Is("flown"), Is.True);
            Assert.That(_session.Story.State, Is.EqualTo(MissionState.None));
        }

        [TestCase("look far", MissionSight.Film)]
        [TestCase("look photo far", MissionSight.Photo)]
        public void Nobody_is_told_to_do_anything_while_the_camera_is_elsewhere(string look, MissionSight sight)
        {
            const string Before = "set proud = 1\nend\n";
            Assert.That(Story, Does.Contain(Before));
            Create(story: Story.Replace(Before, Before + look + "\nada: There.\n= Ahí.\nlook back\n"));
            _campaign.Begin();
            ReadUpTo(PageKind.Flight, 0);
            Run(0.5);
            StoryPage page = _campaign.Show();
            Assert.That((page.sight, page.goal, page.text), Is.EqualTo(((int)sight, "", "There.")));
            Run(4);
            page = _campaign.Show();
            Assert.That((page.sight, page.goal), Is.EqualTo((0, "Fly on.")));
        }

        [Test]
        public void Whoever_says_nothing_takes_the_last_answer()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Flight, 0);
            Run(3);
            Assert.That(_campaign.ShareToChoose, Is.InRange(0.5, 0.99));
            Run(7);
            Assert.That(_campaign.Page, Is.EqualTo(PageKind.Talk));
            Assert.That(_campaign.Facts.Is("left"), Is.False);
        }

        [Test]
        public void A_lost_flight_is_flown_again_and_after_two_losses_one_may_do_without_it()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Flight, 0);
            for (int i = 1; i <= 2; i++)
            {
                _session.Aircraft.ResetInFlight(new Vec3d(-9000, 0, -30), 0, 200, -1.2, 0.5, gearDown: false);
                Run(12);
                Assert.That(_campaign.Page, Is.EqualTo(PageKind.Failed));
                StoryPage page = _campaign.Show();
                Assert.That(page.name + page.text, Is.Not.Empty);
                Assert.That(page.skip, Is.EqualTo(i == 2));
                if (i == 1)
                {
                    _campaign.Retry();
                    Assert.That(_campaign.Page, Is.EqualTo(PageKind.Flight));
                    Assert.That(-_session.Position.z, Is.EqualTo(900).Within(2));
                }
            }

            _campaign.Skip();
            Assert.That(_campaign.Page, Is.EqualTo(PageKind.Choice), "what has to be decided is still asked");
            Assert.That(_campaign.Facts.Is("mourned"), Is.False, "nothing has gone wrong in it");
            _campaign.Choose(0);
            Assert.That(_campaign.Show().text, Is.EqualTo("Home."));
            Assert.That(_campaign.Facts.Is("left") && _campaign.Facts.Is("flown"), Is.True);
        }

        [Test]
        public void The_story_goes_on_where_it_was_saved()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Brief, 1);
            Assert.That(_saved, Is.GreaterThanOrEqualTo(4), "at the beginning of each chapter, of each scene and of the flight");
            CampaignSave save = TestData.Read<CampaignSave>(Json(_campaign.Save));
            Create(save);
            _campaign.Continue();
            Assert.That((_campaign.Page, _campaign.Show().text), Is.EqualTo((PageKind.Brief, "Fly.")));
            Assert.That(_campaign.Facts["trust.ada"], Is.EqualTo(30));
            _campaign.Skip();
            _campaign.Choose(1);
            Assert.That(_campaign.Save.label, Is.EqualTo("first/back"));
            Assert.That(_campaign.Facts.Is("proud"), "what was still to come has happened");

            save.label = "first/something_else";
            Create(save);
            _campaign.Continue();
            Assert.That((_campaign.Page, _campaign.Show().title), Is.EqualTo((PageKind.Title, "The Lamp")), "a place that is gone leads to the beginning of the chapter");
            Assert.That(_campaign.Facts["trust.ada"], Is.Zero, "with everything as it was then");
        }

        [Test]
        public void A_chapter_in_between_leads_back()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Brief, 0);
            _campaign.Skip();
            List<string> read = ReadUpTo(PageKind.Report, 1, 1);
            Assert.That(read, Is.EqualTo(new[] { "Which way?", "Home.", "", "A Walk", "Walking." }));
            Assert.That(_campaign.Show().changed, Is.EqualTo(new[] { "Somebody saw you." }));
            Assert.That(_campaign.Save.back, Is.EqualTo("first/out"));
            _campaign.Next();
            Assert.That(_campaign.Show().text, Is.EqualTo("Out."));
            _campaign.Next();
            Assert.That(_campaign.Show().lines, Is.EqualTo(new[] { "You have flown." }), "what was flown before the detour is not forgotten");
        }

        [Test]
        public void It_ends_as_it_was_decided_and_one_can_go_back()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Brief, 1);
            _campaign.Skip();
            ReadUpTo(PageKind.End, 0, 0);
            StoryPage page = _campaign.Show();
            Assert.That((page.name, page.role), Is.EqualTo(("Morning", "1 of 2 endings seen")));
            _campaign.Next();
            Assert.That(_campaign.Page, Is.EqualTo(PageKind.None));
            StoryBook book = _campaign.Look();
            Assert.That((book.begun, book.finished), Is.EqualTo((false, true)));
            Assert.That(book.endings.Select(e => e.text), Is.EqualTo(new[] { "It got light.", "Go to bed." }), "a hint for the other one");
            Assert.That(book.chapters.Select(c => c.seen), Is.EqualTo(new[] { true, true, false, true }));
            Assert.That(book.chapters.Select(c => c.number), Is.EqualTo(new[] { "Prologue", "Chapter One", "In between", "Epilogue" }));

            _campaign.GoBack("first");
            Assert.That((_campaign.Page, _campaign.Show().title), Is.EqualTo((PageKind.Title, "The Lamp")));
            Assert.That(_campaign.Facts.Is("left"), Is.False);
            Assert.That(_campaign.Facts.CountOf("was."), Is.Zero);
            ReadUpTo(PageKind.Brief, 1);
            _campaign.Skip();
            ReadUpTo(PageKind.End, 1, 0);
            Assert.That(_campaign.Show().name, Is.EqualTo("Night"));
            Assert.That(_campaign.Save.endings, Is.EqualTo(new[] { "good", "bad" }));
        }

        [Test]
        public void The_book_knows_what_the_player_knows()
        {
            Create();
            Assert.That(_campaign.Look().begun, Is.False);
            _campaign.Begin();
            Assert.That(_campaign.Look().people.Select(p => p.id), Is.EqualTo(new[] { "you" }));
            Assert.That(_campaign.Look().proofs[0].text, Is.EqualTo("Something has been heard."));
            ReadUpTo(PageKind.Brief, 1);
            StoryBook book = _campaign.Look();
            Assert.That(book.people.Select(p => p.name), Is.EqualTo(new[] { "Moth", "Ada Lum" }));
            Assert.That((book.people[1].warmth, book.people[1].feeling), Is.EqualTo((2, "Would follow you anywhere")));
            Assert.That(book.people[0].about, Is.EqualTo(new[] { "Flies.", "Kept a promise." }));
            Assert.That((book.proofs[0].have, book.proofs[0].text), Is.EqualTo((true, "It is all on it.")));
            Assert.That((book.chapter, book.title), Is.EqualTo(("Chapter One", "The Lamp")));
            Assert.That(book.chapters.Single(c => c.now).changed, Is.EqualTo(new[] { "Ada likes your name." }));
        }

        [Test]
        public void Leaving_closes_the_book_and_a_free_flight_knows_nothing_of_it()
        {
            Create();
            _campaign.Begin();
            ReadUpTo(PageKind.Flight, 0);
            Run(1);
            _campaign.Leave();
            Assert.That(_campaign.Page, Is.EqualTo(PageKind.None));
            _session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 10 });
            Run(1);
            Assert.That(_session.Combat.Battle.Scripted, Is.False);
            Assert.That(_session.Story.Pace, Is.EqualTo(1));
            _campaign.Continue();
            Assert.That(_campaign.Page, Is.EqualTo(PageKind.Brief), "at the flight, before it begins");
        }

        [Test]
        public void A_damaged_save_does_no_harm()
        {
            var save = new CampaignSave { begun = true, chapter = "nowhere", label = "nowhere/at/all", names = new[] { "a", null, "b" }, values = new[] { 1 } };
            Create(save);
            _campaign.Continue();
            Assert.That(_campaign.Show().text, Is.EqualTo("A cold open."), "from the beginning");
            save = new CampaignSave { names = null, values = null, beginnings = new CampaignSave.Beginning[] { null }, endings = null };
            Create(save);
            Assert.That(_campaign.Look().begun, Is.False);
        }

        private static string Json(CampaignSave save)
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.ToJson(save);
#else
            return System.Text.Json.JsonSerializer.Serialize(save, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }
    }
}
