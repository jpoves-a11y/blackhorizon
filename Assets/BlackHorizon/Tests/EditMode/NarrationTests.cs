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
    /// <summary>How a page is spoken, written and turned, who stands in a scene, and that everybody has the face and the voice that they need.</summary>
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

        private void Create(Voices voices = null, string language = "en", CampaignSave save = null)
        {
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), Terrain,
                TestData.LoadWeapons()) { Texts = TestData.Texts(language) };
            _session.SetLayout(ScreenLayout.Phone);
            Screenplay play = ScreenplayReader.Read(new[] { "small" }, new[] { Story }, out string[] problems);
            Assert.That(problems, Is.Empty);
            _campaign = new Campaign(_session, play, save ?? new CampaignSave(), TestData.Texts(language)) { Voices = voices };
        }

        private static Voices Spoken(params (string who, string text, int frames, string lips)[] lines) => new Voices(new VoiceIndex
        {
            lines = lines.Select(l => new VoiceLine { id = Voices.Id(l.who, l.text), pack = "first", count = l.frames, lips = l.lips }).ToArray(),
        });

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

        // ---- Voices --------------------------------------------------------------------------------------------------------------------

        [Test]
        public void A_line_has_the_same_name_as_in_the_tool_that_speaks_it()
        {
            Assert.That(Voices.Id("voss", "No. And yours?"), Is.EqualTo("2db52f2f"));
            Assert.That(Voices.Id("_", "Zwölf Lampen"), Is.EqualTo("36533457"));
            Assert.That(Voices.Id("voss", "No. And yours?", 0), Is.Not.EqualTo(Voices.Id("voss", "No. And yours?")));
        }

        [Test]
        public void Only_a_callsign_may_be_filled_in_for_a_voice()
        {
            Create();
            var teller = new Storyteller(_campaign.Play, _campaign.Facts);
            _campaign.Facts["you.call"] = 1;
            Assert.That(teller.Voice("cy", new Phrase("Hello.", "Hola.")), Is.EqualTo(Voices.Id("cy", "Hello.")));
            Assert.That(teller.Voice(null, new Phrase("Hello.", "Hola.")), Is.EqualTo(Voices.Id(Voices.Narrator, "Hello.")));
            Assert.That(teller.Voice("cy", new Phrase("Hello, {you.call}.", "Hola, {you.call}.")), Is.EqualTo(Voices.Id("cy", "Hello, {you.call}.", 1)));
            Assert.That(teller.Voice("cy", new Phrase("{lamps} lamps.", "{lamps} faros.")), Is.Empty, "nobody has spoken every number");
        }

        [Test]
        public void A_page_is_written_while_it_is_spoken_and_then_goes_on()
        {
            // Two seconds of 24 milliseconds each frame.
            Create(Spoken(("ada", "Hello.", 84, "xxaaaaxxoooooooooooooooooooooo")));
            _campaign.Begin();
            _campaign.Show();
            _campaign.Next();
            StoryPage page = _campaign.Show();
            Narration n = _campaign.Narration;
            Assert.That(page.voices, Is.EqualTo(new[] { Voices.Id("ada", "Hello.") }));
            Run(0.1);
            Assert.That(n.Says, Is.EqualTo(page.voices[0]));
            Assert.That(n.Number, Is.GreaterThan(0));
            Assert.That(n.Letters, Is.LessThan(2), "the text comes along with the voice");
            Assert.That(n.Lips, Is.EqualTo('x'));
            Run(0.2);
            Assert.That(n.Lips, Is.EqualTo('a'));
            Assert.That(n.Heard, Is.EqualTo(0.3).Within(0.05));
            Run(1);
            Assert.That(n.Lips, Is.EqualTo('o'));
            Run(0.55);
            Assert.That(n.Letters, Is.EqualTo("Hello.".Length), "whoever reads is a little ahead");
            Assert.That(Wait(), Is.EqualTo(0.67).Within(0.1), "a breath after the last word");
            Assert.That(_campaign.Show().text, Is.EqualTo("Go away."));
        }

        [Test]
        public void Without_a_voice_it_stays_for_as_long_as_it_takes_to_read()
        {
            Create();
            _campaign.Begin();
            _campaign.Show();
            double title = Wait();
            Assert.That(title, Is.InRange(2.5, 6));
            double hello = Wait();
            Assert.That(hello, Is.InRange(1.8, 3));
            Assert.That(_campaign.Narration.Says, Is.Empty);
        }

        [Test]
        public void A_page_can_wait_for_the_player()
        {
            Create();
            _campaign.Narration.GoesOn = false;
            _campaign.Begin();
            _campaign.Show();
            Assert.That(Wait(20), Is.GreaterThan(19));
        }

        [Test]
        public void A_tap_writes_the_rest_and_the_next_one_goes_on()
        {
            Create(Spoken(("ada", "Hello.", 84, "")));
            _campaign.Begin();
            _campaign.Show();
            _campaign.Next();
            _campaign.Show();
            Run(0.1);
            _campaign.Tap();
            Assert.That(_campaign.Show().text, Is.EqualTo("Hello."));
            Assert.That(_campaign.Narration.Letters, Is.EqualTo(6));
            _campaign.Tap();
            Assert.That(_campaign.Show().text, Is.EqualTo("Hello."), "that was a double tap");
            Run(0.3);
            _campaign.Tap();
            Assert.That(_campaign.Show().text, Is.EqualTo("Go away."));
        }

        [Test]
        public void A_voice_that_is_on_its_way_is_waited_for_but_not_for_ever()
        {
            Create(Spoken(("ada", "Hello.", 84, "")));
            _campaign.Begin();
            _campaign.Show();
            _campaign.Next();
            _campaign.Show();
            _campaign.Narration.Waits = true;
            Run(1);
            Assert.That(_campaign.Narration.Letters, Is.Zero);
            Assert.That(_campaign.Narration.Number, Is.EqualTo(1), "it begins as soon as it is there");
            Assert.That(_campaign.Narration.Heard, Is.Zero);
            Run(2.5);
            Assert.That(_campaign.Narration.Letters, Is.GreaterThan(0));
        }

        [Test]
        public void Nothing_that_has_to_be_decided_goes_on_by_itself()
        {
            Create();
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
        public void News_do_not_make_anybody_begin_again()
        {
            Create(Spoken(("ada", "Hello.", 84, "")));
            _campaign.Begin();
            _campaign.Show();
            _campaign.Next();
            _campaign.Show();
            Run(1);
            _campaign.Texts = TestData.Texts("en");
            _campaign.Show();
            Assert.That(_campaign.Narration.Heard, Is.EqualTo(1).Within(0.05));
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
