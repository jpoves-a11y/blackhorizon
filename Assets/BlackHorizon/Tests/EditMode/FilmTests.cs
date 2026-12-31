using System;
using System.IO;
using System.Linq;
using BlackHorizon.Controls;
using BlackHorizon.Gameplay;
using BlackHorizon.Story;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>When a drawn film is shown instead of the place, how it ends, and that every film of the story is there.</summary>
    public sealed class FilmTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();
        private const string Story = @"
person ada
name: Ada
==
says: Never sleeps.
= No duerme nunca.
end
shot far 1000,2000,300 0,0,30 40 2

chapter first 1 1
title: The Lamp
= El farol
when: Now
= Ahora
scene hall
look far
_: It is dark.
= Está oscuro.
picture lamp
ada: A lamp.
= Un farol.
picture off
ada: No lamp.
= No hay farol.
watch match
_: It burns.
= Arde.
watch lamp
look far
_: It is dark again.
= Otra vez a oscuras.
scene yard
picture plate
_: A plate.
= Un plato.
flight hop
start 0,-9000,900 90 700
brief: Fly.
= Vuela.
fly
wait 2
end
scene end
look far
_: Home.
= En casa.
";

        private FlightSession _session;
        private Campaign _campaign;

        private void Create(CampaignSave save = null)
        {
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), Terrain,
                TestData.LoadWeapons()) { Texts = TestData.Texts("en") };
            _session.SetLayout(ScreenLayout.Phone);
            Screenplay play = ScreenplayReader.Read(new[] { "small" }, new[] { Story }, out string[] problems);
            Assert.That(problems, Is.Empty);
            _campaign = new Campaign(_session, play, save ?? new CampaignSave(), TestData.Texts("en"));
        }

        private StoryPage Next()
        {
            _campaign.Next();
            return _campaign.Show();
        }

        private StoryPage To(string text)
        {
            for (int i = 0; i < 40; i++)
            {
                StoryPage page = _campaign.Show();
                if (page.text == text)
                {
                    return page;
                }

                _campaign.Next();
            }

            throw new InvalidOperationException($"nobody says \"{text}\"");
        }

        [Test]
        public void A_film_stays_until_it_is_ended_or_another_place_is_shown()
        {
            Create();
            _campaign.Begin();
            Assert.That(To("It is dark.").picture, Is.Empty);
            StoryPage page = Next();
            Assert.That((page.text, page.picture), Is.EqualTo(("A lamp.", "lamp")));
            Assert.That(page.stage.Select(a => a.who), Is.EqualTo(new[] { "ada" }), "whoever speaks is there, whether the film shows them or not");
            page = Next();
            Assert.That((page.text, page.picture), Is.EqualTo(("No lamp.", "")), "\"picture off\" shows the place again");
        }

        [Test]
        public void A_film_to_be_watched_is_a_page_of_its_own()
        {
            Create();
            _campaign.Begin();
            To("No lamp.");
            StoryPage page = Next();
            Assert.That((page.kind, page.picture, page.text), Is.EqualTo(((int)PageKind.Watch, "match", "")));
            Assert.That(page.stage, Is.Empty, "nobody stands in front of it");
            page = Next();
            Assert.That((page.text, page.picture), Is.EqualTo(("It burns.", "match")), "and what is told next is told over it");
            Assert.That((Next().kind, _campaign.Show().picture), Is.EqualTo(((int)PageKind.Watch, "lamp")));
            Assert.That((Next().text, _campaign.Show().picture), Is.EqualTo(("It is dark again.", "")), "a look at a place ends it");
        }

        [Test]
        public void No_film_is_left_over_in_a_flight()
        {
            Create();
            _campaign.Begin();
            Assert.That(To("A plate.").picture, Is.EqualTo("plate"));
            Assert.That((Next().kind, _campaign.Show().picture), Is.EqualTo(((int)PageKind.Brief, "")));
        }

        [Test]
        public void The_next_films_are_known_before_they_are_needed()
        {
            Create();
            _campaign.Begin();
            Assert.That(_campaign.Show().ahead, Is.EqualTo(new[] { "lamp", "match" }), "two of them, each once");
            Assert.That(To("No lamp.").ahead, Is.EqualTo(new[] { "match", "lamp" }), "to end a film is none");
            Assert.That(To("It is dark again.").ahead, Is.EqualTo(new[] { "plate" }));
            To("Fly.");
            Assert.That(_campaign.Show().ahead, Is.Empty);
        }

        [Test]
        public void Whoever_comes_back_finds_the_film_that_was_running()
        {
            Create();
            _campaign.Begin();
            To("A plate.");
            Create(_campaign.Save);
            _campaign.Continue();
            Assert.That((_campaign.Show().text, _campaign.Show().picture), Is.EqualTo(("A plate.", "plate")));
        }

        [Test]
        public void Every_film_of_the_story_is_there_and_every_one_that_is_there_is_shown()
        {
            string folder = Path.Combine(TestData.Root, "Assets/BlackHorizon/Art/Story/Films");
            FilmIndex films = TestData.Read<FilmIndex>(File.ReadAllText(Path.Combine(folder, "Films.json")));
            string[] there = films.films.Select(f => f.name).ToArray();
            string[] shown = ScreenplayTests.Load().Steps.Where(s => (s.Kind == StepKind.Picture || s.Kind == StepKind.Watch) && s.Words[0] != "off").Select(s => s.Words[0]).Distinct().ToArray();
            Assert.That(shown.Except(there), Is.Empty, "shown, but not drawn");
            Assert.That(there.Except(shown), Is.Empty, "drawn, but not shown");
            foreach (Film film in films.films)
            {
                Assert.That(File.Exists(Path.Combine(folder, film.name + ".mp4")), film.name);
                Assert.That(film.loop, Is.InRange(0, film.seconds - 1), film.name);
                Assert.That(film.loop * films.rate, Is.EqualTo(Math.Round(film.loop * films.rate)).Within(1e-6), $"{film.name} goes back between two pictures");
            }
        }
    }
}
