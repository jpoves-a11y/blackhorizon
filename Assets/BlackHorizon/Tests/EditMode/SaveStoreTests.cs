using System;
using System.IO;
using BlackHorizon.Saving;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class SaveStoreTests
    {
        private string _folder;
        private SaveStore _store;

        [SetUp]
        public void CreateFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "bh-save-" + Guid.NewGuid().ToString("N"));
            _store = new SaveStore(_folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [Test]
        public void Text_survives_a_round_trip()
        {
            Assert.That(_store.Load("pilot", out _), Is.EqualTo(LoadResult.Missing));
            _store.Save("pilot", "{\"callsign\":\"Müller \u2708\"}");
            Assert.That(_store.Load("pilot", out string text), Is.EqualTo(LoadResult.Loaded));
            Assert.That(text, Is.EqualTo("{\"callsign\":\"Müller \u2708\"}"));
        }

        [Test]
        public void A_damaged_file_falls_back_to_the_previous_version()
        {
            _store.Save("pilot", "first");
            _store.Save("pilot", "second");
            byte[] data = File.ReadAllBytes(_store.PathOf("pilot"));
            data[data.Length - 1] ^= 0x20;
            File.WriteAllBytes(_store.PathOf("pilot"), data);
            Assert.That(_store.Load("pilot", out string text), Is.EqualTo(LoadResult.Recovered));
            Assert.That(text, Is.EqualTo("first"));

            // Saving over a damaged file must not turn the damage into the backup.
            _store.Save("pilot", "third");
            Assert.That(_store.Load("pilot", out text), Is.EqualTo(LoadResult.Loaded));
            File.WriteAllText(_store.PathOf("pilot"), "");
            Assert.That(_store.Load("pilot", out text), Is.EqualTo(LoadResult.Recovered));
            Assert.That(text, Is.EqualTo("first"));
        }

        [Test]
        public void A_swap_interrupted_by_a_crash_is_completed_on_load()
        {
            _store.Save("pilot", "old");
            _store.Save("pilot", "new");
            File.Move(_store.PathOf("pilot"), _store.PathOf("pilot") + ".new");
            Assert.That(_store.Load("pilot", out string text), Is.EqualTo(LoadResult.Recovered));
            Assert.That(text, Is.EqualTo("new"));
        }

        [Test]
        public void Garbage_is_reported_as_damage()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(_store.PathOf("pilot"), "not a save file at all, but long enough to have a header");
            Assert.That(_store.Load("pilot", out string text), Is.EqualTo(LoadResult.Damaged));
            Assert.That(text, Is.Null);
        }
    }
}
