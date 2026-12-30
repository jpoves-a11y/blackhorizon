using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BlackHorizon.Controls;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class LocalisationTests
    {
        private static IEnumerable<string> Placeholders(string text) => Regex.Matches(text, @"\{\d[^}]*\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v);

        [Test]
        public void Every_text_exists_in_every_language()
        {
            TextFile file = TestData.LoadTexts();
            Assert.That(file.entries.Length, Is.GreaterThan(100));
            Assert.That(file.entries.Select(e => e.key), Is.Unique);
            foreach (TextEntry e in file.entries)
            {
                foreach (string text in new[] { e.en, e.es })
                {
                    Assert.That(text, Is.Not.Null.And.Not.Empty, e.key);
                    Assert.That(text, Is.EqualTo(text.Trim()), e.key);
                }

                Assert.That(Placeholders(e.es), Is.EqualTo(Placeholders(e.en)), e.key);
            }
        }

        [Test]
        public void The_display_font_can_draw_every_word_of_the_display()
        {
            foreach (TextEntry e in TestData.LoadTexts().entries.Where(e => Regex.IsMatch(e.key, "^(hud|button|mfd)\\.")))
            {
                foreach (string text in new[] { e.en, e.es })
                {
                    string plain = Regex.Replace(text, @"\{\d\}", "27");
                    Assert.That(plain.Where(c => !StrokeFont.Draws(c)), Is.Empty, $"{e.key}: {text}");
                }
            }
        }

        [Test]
        public void Words_fit_where_they_are_drawn([Values("en", "es")] string language)
        {
            var words = new HudWords(TestData.Texts(language));
            foreach (FieldInfo field in typeof(HudWords).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object value = field.GetValue(words);
                foreach (string word in value as string[] ?? new[] { (string)value })
                {
                    Assert.That(word, Does.Not.Contain("."), "missing in the table: " + field.Name);
                }
            }

            // Inside a button of 27 points radius, beside a number in the status line, on a cockpit page of 100 units.
            foreach (string word in new[] { words.GearButton, words.BrakeButton, words.WheelButton, words.SpeedBrakeButton })
            {
                Assert.That(StrokeFont.Measure(word, 7.4), Is.LessThan(43), word);
            }

            // Those of the weapons get smaller to fit, but not too small to read.
            var touch = new TouchControls(new ControlSettings(), 0.77);
            foreach ((WidgetId id, string word) in new[]
            {
                (WidgetId.Cannon, words.CannonButton), (WidgetId.Missile, words.MissileButton), (WidgetId.Bomb, words.BombButton),
                (WidgetId.Flares, words.FlaresButton),
            })
            {
                double radius = touch.Find(id).Width / 2, size = TouchControlsView.FitCaption(word, radius);
                Assert.That(size, Is.GreaterThan(6), word);
                Assert.That(StrokeFont.Measure(word, size), Is.LessThan(1.55 * radius), word);
            }

            Assert.That(StrokeFont.Measure(words.Fuel, 9), Is.LessThan(36));
            Assert.That(StrokeFont.Measure(words.SpeedBrakeShort, 4.2), Is.LessThan(28));
            foreach (string word in new[] { words.Fuel, words.Flow, words.Nozzle })
            {
                Assert.That(StrokeFont.Measure(word, 4.4), Is.LessThan(27), word);
            }

            foreach (string word in new[] { words.Stall, words.EngineOut, words.GearUp, words.SinkRate, words.Overspeed, words.GearSpeed, words.OverG, words.FuelLow, words.Bingo })
            {
                Assert.That(StrokeFont.Measure(word, 15), Is.LessThan(250), word);
            }
        }

        [TestCase(LanguageChoice.Automatic, "es-MX", "es")]
        [TestCase(LanguageChoice.Automatic, "Spanish", "es")]
        [TestCase(LanguageChoice.Automatic, "ca", "es")]
        [TestCase(LanguageChoice.Automatic, "en-GB", "en")]
        [TestCase(LanguageChoice.Automatic, "German", "en")]
        [TestCase(LanguageChoice.Automatic, "et", "en")]
        [TestCase(LanguageChoice.Automatic, null, "en")]
        [TestCase(LanguageChoice.English, "es", "en")]
        [TestCase(LanguageChoice.Spanish, "en-US", "es")]
        public void Language_follows_the_choice_and_then_the_device(LanguageChoice choice, string device, string expected)
        {
            Assert.That(TextTable.Choose(choice, device), Is.EqualTo(expected));
        }

        [Test]
        public void Numbers_and_missing_texts()
        {
            var file = new TextFile { entries = new[] { new TextEntry { key = "a", en = "{0:0.0} g", es = "{0:0.0} g" }, new TextEntry { key = "b", en = "only English" } } };
            Assert.That(new TextTable(file, "en").Format("a", 7.25), Is.EqualTo("7.3 g"));
            Assert.That(new TextTable(file, "es").Format("a", 7.25), Is.EqualTo("7,3 g"));
            Assert.That(new TextTable(file, "es")["b"], Is.EqualTo("only English"));
            Assert.That(new TextTable(file, "es")["c"], Is.EqualTo("c"));
        }

        [Test]
        public void The_lesson_changes_language_in_flight([Values] ControlScheme scheme)
        {
            var guide = new FlightGuide { Texts = TestData.Texts("en") };
            var controls = new PilotControls(new ControlSettings { scheme = scheme }, TestData.LoadAircraft("kestrel"));
            guide.Start(StartPoint.Runway, controls);
            Assert.That(guide.Message, Is.EqualTo("Slide the throttle up"));
            guide.Texts = TestData.Texts("es");
            Assert.That(guide.Message, Is.EqualTo("Sube la palanca de potencia"));
            guide.Start(StartPoint.OverTheIslands, controls);
            Assert.That(guide.WaypointName, Is.EqualTo("FARO"));
            guide.Texts = TestData.Texts("en");
            Assert.That(guide.WaypointName, Is.EqualTo("LIGHTHOUSE"));
            guide.Stop();
            guide.Texts = TestData.Texts("es");
            Assert.That(guide.Message, Is.Empty);
        }
    }
}
