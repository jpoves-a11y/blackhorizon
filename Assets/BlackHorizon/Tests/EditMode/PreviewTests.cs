using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>
    /// The page of the preview gets plain numbers from the rules and has a list of its own for what they mean. The two must say the same, in
    /// the same order.
    /// </summary>
    public sealed class PreviewTests
    {
        private static string Page(string file) => File.ReadAllText(Path.Combine(TestData.Root, "preview/web", file));

        /// <summary>The first letter small, as names are written in JavaScript.</summary>
        private static string[] Names(Type list) => Enum.GetNames(list).Select(n => char.ToLowerInvariant(n[0]) + n.Substring(1)).ToArray();

        /// <summary>What stands between the brackets of a list in JavaScript.</summary>
        private static string[] Listed(string file, string name)
        {
            Match list = Regex.Match(Page(file), $@"const {name} = \[(.*?)\]", RegexOptions.Singleline);
            Assert.That(list.Success, Is.True, $"no list {name} in {file}");
            return Regex.Matches(list.Groups[1].Value, "'([^']*)'").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
        }

        private static int Number(string file, string pattern)
        {
            Match number = Regex.Match(Page(file), pattern);
            Assert.That(number.Success, Is.True, $"no {pattern} in {file}");
            return int.Parse(number.Groups[1].Value);
        }

        [Test]
        public void Its_lists_have_the_same_names_in_the_same_order()
        {
            Assert.That(Listed("game.js", "CUES"), Is.EqualTo(Names(typeof(SessionCue))));
            Assert.That(Listed("renderer.js", "FIGHT"), Is.EqualTo(Enum.GetNames(typeof(CombatModel))));
            Assert.That(Listed("main.js", "LEVELS"), Is.EqualTo(Names(typeof(Difficulty))));
            Assert.That(Listed("main.js", "DETAILS"), Is.EqualTo(Names(typeof(HudDetail))));
            Assert.That(Listed("main.js", "QUALITIES"), Is.EqualTo(Names(typeof(QualityTier))));
            Assert.That(Listed("main.js", "WEATHERS"), Is.EqualTo(Names(typeof(WeatherKind))));
            Assert.That(Listed("main.js", "STARTS").Length, Is.EqualTo(Enum.GetNames(typeof(StartPoint)).Length));
            Assert.That(Listed("main.js", "SCHEMES").Length, Is.EqualTo(Enum.GetNames(typeof(ControlScheme)).Length));
        }

        [Test]
        public void Its_numbers_stand_for_the_same_things()
        {
            Assert.That(Number("main.js", @"GUIDE_DONE = (\d+)"), Is.EqualTo((int)GuideStep.Finished));
            Assert.That(Number("main.js", @"TILT = (\d+)"), Is.EqualTo((int)ControlScheme.Gyroscope));
            Assert.That(Number("main.js", @"ARCADE = (\d+)"), Is.EqualTo((int)ControlScheme.Arcade));
            Assert.That(Number("main.js", @"JOYSTICK = (\d+)"), Is.EqualTo((int)ControlSettings.StandardStickRadius));
            Assert.That(Number("game.js", @"FIGHT_KINDS = (\d+)"), Is.EqualTo(Enum.GetNames(typeof(CombatModel)).Length));
            Assert.That(Number("game.js", @"TRAILS = (\d+)"), Is.EqualTo(EffectsDirector.TrailCount));
            Assert.That(Number("game.js", @"TRAIL_VERTICES = (\d+)"), Is.EqualTo(EffectsDirector.MaxTrailVertices));
            Assert.That(Number("game.js", @"FIGHT_MODELS = (\d+)"), Is.EqualTo(CombatModels.Most));
            foreach (CameraMode mode in Enum.GetValues(typeof(CameraMode)))
            {
                Assert.That(Number("game.js", $@"{Names(typeof(CameraMode))[(int)mode]}: (\d+)"), Is.EqualTo((int)mode), $"{mode}");
            }
        }
    }
}
