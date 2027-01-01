using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlackHorizon.Controls;
using BlackHorizon.Gameplay;
using BlackHorizon.Localisation;
using BlackHorizon.Story;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>How a page is written and turned, what a mouth does meanwhile, who stands in a scene, and that everybody has the face that they need.</summary>
    public sealed class NarrationTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();
        private const double Frame = 1 / 60.0;
        private const string Story = @"
person you
face you_white [you.helmet = 0]
face you_blue [you.helmet = 1]
name: You
==
end
person ada
face ada_dead [ada.gone]
name: Ada
==
says: Never sleeps.
= No duerme nunca.
end
person bo
name: Bo
==
end
person cy
name: Cy
==
end
person radio
face none
name: Radio
==
end
list you.call
- Two
= Dos
- Moth
= Polilla
end
shot far 1000,2000,300 0,0,30 40 2
shot near 1000,2000,200 0,0,30 40 2

chapter first 1 1
title: The Lamp
= El farol
when: Now
= Ahora
scene hall
look far 18
music slow
ada: Hello.
= Hola.
bo, hard: Go away.
= Vete.
_: Nobody moves.
= Nadie se mueve.
cy, wide: Who are you, {you.call}?
= ¿Quién eres, {you.call}?
you, warm: Me.
= Yo.
radio: Crackle.
= Crujido.
ada, sad: Stay.
= Quédate.
picture letter
_: A letter.
= Una carta.
scene later
_: Later.
= Más tarde.
watch film
meet ada
choice
ask: Well?
= ¿Y bien?
> Yes.
= Sí.
> No.
= No.
end
look near
_: The end.
= Fin.
";

        private FlightSession _session;
        private Campaign _campaign;

        private void Create(string language = "en", CampaignSave save = null, bool goesOn = false)
        {
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), Terrain,
                TestData.LoadWeapons()) { Texts = TestData.Texts(language) };
            _session.SetLayout(ScreenLayout.Phone);
            Screenplay play = ScreenplayReader.Read(new[] { "small" }, new[] { Story }, out string[] problems);
            Assert.That(problems, Is.Empty);
            _campaign = new Campaign(_session, play, save ?? new CampaignSave(), TestData.Texts(language));
            _campaign.Narration.GoesOn = goesOn;
        }

        // Runs until the page changes, as a front end does, and says after how many seconds that was.
        private double Wait(double longest = 30)
        {
            int before = _campaign.Revision;
            double t = 0;
            for (; t < longest && _campaign.Revision == before; t += Frame)
            {
                _campaign.Update(Frame);
            }

            _campaign.Show();
            return t;
        }

        private void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += Frame)
            {
                _campaign.Update(Frame);
            }
        }

        // ---- The words ------------------------------------------------------------------------------------------------------------------

        private void TurnTo(string text)
        {
            _campaign.Begin();
            for (int i = 0; i < 40 && _campaign.Show().text != text; i++)
            {
                _campaign.Next();
            }

            Assert.That(_campaign.Show().text, Is.EqualTo(text));
        }

        [Test]
        public void A_page_is_written_letter_by_letter_and_waits_for_the_player()
        {
            Create();
            TurnTo("Hello.");
            Narration n = _campaign.Narration;
            Assert.That(n.Letters, Is.Zero);
            Run(0.05);
            Assert.That(n.Letters, Is.InRange(1, 4));
            Run(0.2);
            Assert.That(n.Letters, Is.EqualTo("Hello.".Length));
            Assert.That(Wait(20), Is.GreaterThan(19), "one reads as fast as one likes");
        }

        [Test]
        public void A_page_can_go_on_by_itself_after_the_time_it_takes_to_read_it()
        {
            Create(goesOn: true);
            _campaign.Begin();
            _campaign.Show();
            Assert.That(Wait(), Is.InRange(2.5, 6), "the title");
            Assert.That(Wait(), Is.InRange(1.8, 3), "hello");
        }

        [Test]
        public void A_mouth_follows_the_letters_and_closes_with_the_line()
        {
            string Mouth(string text) => new string(Enumerable.Range(0, text.Length + 1).Select(i => Narration.LipsAt(text, i)).ToArray());
            Assert.That(Mouth("Papá?"), Is.EqualTo("mamaxx"));
            Assert.That(Mouth("No."), Is.EqualTo("eoxx"));
            Assert.That(Mouth("Five"), Is.EqualTo("fifex"));
            Assert.That(Mouth("strengths"), Is.EqualTo("eeeeeeeeex"));
            Assert.That(Mouth("a dog"), Is.EqualTo("aaaoox"), "it does not close between two words");
            Assert.That(Mouth(""), Is.EqualTo("x"));
        }

        [Test]
        public void Whoever_speaks_moves_the_mouth_until_the_line_is_over()
        {
            Create();
            TurnTo("Hello.");
            var seen = new HashSet<char>();
            for (int i = 0; i < 20; i++)
            {
                Run(Frame);
                seen.Add(_campaign.Narration.Lips);
            }

            Assert.That(seen, Has.Member('e').And.Member('o'));
            Run(1);
            Assert.That(_campaign.Narration.Lips, Is.EqualTo(Narration.Shut));
        }

        [Test]
        public void A_tap_writes_the_rest_and_the_next_one_goes_on()
        {
            Create();
            TurnTo("Hello.");
            Run(0.04);
            _campaign.Tap();
            Assert.That(_campaign.Show().text, Is.EqualTo("Hello."));
            Assert.That(_campaign.Narration.Letters, Is.EqualTo(6));
            _campaign.Tap();
            Assert.That(_campaign.Show().text, Is.EqualTo("Hello."), "that was a double tap");
            Run(0.4);
            _campaign.Tap();
            Assert.That(_campaign.Show().text, Is.EqualTo("Go away."));
        }

        [Test]
        public void A_picture_that_is_on_its_way_is_waited_for_but_not_for_ever()
        {
            Create();
            TurnTo("Hello.");
            _campaign.Narration.Waits = true;
            Run(1);
            Assert.That(_campaign.Narration.Letters, Is.Zero);
            Run(2.5);
            Assert.That(_campaign.Narration.Letters, Is.GreaterThan(0));
        }

        [Test]
        public void Nothing_that_has_to_be_decided_goes_on_by_itself()
        {
            Create(goesOn: true);
            _campaign.Begin();
            for (int i = 0; i < 40 && _campaign.Page != PageKind.Choice; i++)
            {
                _campaign.Show();
                if (_campaign.Page == PageKind.Watch)
                {
                    Assert.That(Wait(20), Is.GreaterThan(19), "a film says itself when it is over");
                    _campaign.Next();
                }
                else
                {
                    Wait();
                }
            }

            Assert.That(_campaign.Page, Is.EqualTo(PageKind.Choice));
            _campaign.Show();
            _campaign.Tap();
            Assert.That(Wait(20), Is.GreaterThan(19));
        }

        [Test]
        public void News_do_not_write_a_page_anew()
        {
            Create();
            TurnTo("Hello.");
            Run(1);
            _campaign.Texts = TestData.Texts("en");
            _campaign.Show();
            Assert.That(_campaign.Narration.Letters, Is.EqualTo(6));
        }

        // ---- The stage -----------------------------------------------------------------------------------------------------------------

        private string Stage() => string.Join(" ", _campaign.Show().stage.OrderBy(a => a.right).Select(a => (a.right ? "right:" : "left:") + a.portrait + "/" + (Face)a.face + (a.speaks ? "!" : "")));

        [Test]
        public void Two_people_have_room_in_a_scene_and_the_player_stands_on_the_left()
        {
            Create();
            _campaign.Begin();
            var seen = new List<string>();
            for (int i = 0; i < 9; i++)
            {
                _campaign.Next();
                seen.Add(Stage());
            }

            Assert.That(seen, Is.EqualTo(new[]
            {
                "right:ada/Calm!",
                "left:bo/Hard! right:ada/Calm",
                "left:bo/Hard right:ada/Calm",
                "left:bo/Hard right:cy/Wide!",
                "left:you_white/Warm! right:cy/Wide",
                "left:you_white/Warm right:cy/Wide",
                "left:you_white/Warm right:ada/Sad!",
                "left:you_white/Warm right:ada/Sad",
                "",
            }));
        }

        [Test]
        public void The_picture_of_somebody_depends_on_what_has_happened()
        {
            Create();
            var teller = new Storyteller(_campaign.Play, _campaign.Facts);
            Assert.That(teller.Portrait(_campaign.Play.Who("ada")), Is.EqualTo("ada"));
            Assert.That(teller.Portrait(_campaign.Play.Who("radio")), Is.Empty);
            _campaign.Facts["ada.gone"] = 1;
            _campaign.Facts["you.helmet"] = 1;
            Assert.That(teller.Portrait(_campaign.Play.Who("ada")), Is.EqualTo("ada_dead"));
            Assert.That(teller.Portrait(_campaign.Play.Who("you")), Is.EqualTo("you_blue"));
        }

        [Test]
        public void A_drawn_picture_stays_until_one_looks_elsewhere()
        {
            Create();
            _campaign.Begin();
            var seen = new List<string>();
            while (_campaign.Page != PageKind.Choice)
            {
                _campaign.Next();
                StoryPage page = _campaign.Show();
                seen.Add((PageKind)page.kind + ":" + page.picture);
            }

            Assert.That(seen.Skip(6), Is.EqualTo(new[] { "Talk:", "Talk:letter", "Talk:letter", "Watch:film", "Meet:film", "Choice:film" }));
            _campaign.Choose(0);
            Assert.That(_campaign.Show().picture, Is.Empty);
        }

        [Test]
        public void Whoever_comes_back_sees_what_was_to_be_seen()
        {
            Create();
            _campaign.Begin();
            while (_campaign.Show().text != "Later.")
            {
                _campaign.Next();
            }

            CampaignSave save = _campaign.Save;
            Create(save: save);
            _campaign.Continue();
            StoryPage page = _campaign.Show();
            Assert.That(page.text, Is.EqualTo("Later."));
            Assert.That(page.picture, Is.EqualTo("letter"));
            Assert.That(page.music, Is.EqualTo("slow"));
        }
    }
}
