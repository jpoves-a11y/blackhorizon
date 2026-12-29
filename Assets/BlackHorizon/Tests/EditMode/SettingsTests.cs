using BlackHorizon.Combat;
using BlackHorizon.Gameplay;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>What is kept between two visits: old documents still work, and nonsense in them does no harm.</summary>
    public sealed class SettingsTests
    {
        [Test]
        public void What_an_older_save_does_not_know_has_a_default()
        {
            GameSettings settings = TestData.Read<GameSettings>("{\"version\":2,\"guidance\":false,\"masterVolume\":0.4}");
            settings.Sanitise();
            Assert.That(settings.difficulty, Is.EqualTo(Difficulty.Easy));
            Assert.That(settings.guidance, Is.False);
            Assert.That(settings.masterVolume, Is.EqualTo(0.4));
            PilotLog log = TestData.Read<PilotLog>("{\"version\":1,\"takeoffs\":7,\"targetsDestroyed\":3}");
            log.Sanitise();
            Assert.That((log.takeoffs, log.targetsDestroyed, log.missilesBeaten, log.fightersDowned), Is.EqualTo((7, 3, 0, 0)));
        }

        [Test]
        public void Nonsense_in_a_save_is_put_right()
        {
            var settings = new GameSettings { difficulty = (Difficulty)7 };
            settings.Sanitise();
            Assert.That(settings.difficulty, Is.EqualTo(Difficulty.Easy));
            settings.difficulty = Difficulty.Hard;
            settings.Sanitise();
            Assert.That(settings.difficulty, Is.EqualTo(Difficulty.Hard));
            var log = new PilotLog { fightersDowned = -4, targetsDestroyed = 12 };
            log.Sanitise();
            Assert.That((log.fightersDowned, log.targetsDestroyed), Is.EqualTo((0, 12)));
        }
    }
}
