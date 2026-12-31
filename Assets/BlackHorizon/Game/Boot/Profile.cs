using System;
using System.IO;
using BlackHorizon.Gameplay;
using BlackHorizon.Saving;
using BlackHorizon.Story;
using UnityEngine;

namespace BlackHorizon.Game.Boot
{
    /// <summary>The player's settings and record and how far the story has been told, kept in the storage of the device.</summary>
    internal sealed class Profile
    {
        private const string SettingsFile = "settings";
        private const string LogFile = "log";
        private const string StoryFile = "story";

        private readonly SaveStore _store;

        public GameSettings Settings { get; }
        public PilotLog Log { get; }
        public CampaignSave Story { get; }
        /// <summary>True when something was stored but could not be read any more, not even its backup.</summary>
        public bool Lost { get; private set; }

        public Profile(string folder)
        {
            _store = new SaveStore(folder);
            Settings = Read<GameSettings>(SettingsFile);
            Settings.Sanitise();
            Log = Read<PilotLog>(LogFile);
            Log.Sanitise();
            Story = Read<CampaignSave>(StoryFile);
            Story.Sanitise();
        }

        /// <summary>Returns false when the storage refuses, usually because it is full. The old files stay intact.</summary>
        public bool Save()
        {
            try
            {
                _store.Save(SettingsFile, JsonUtility.ToJson(Settings));
                _store.Save(LogFile, JsonUtility.ToJson(Log));
                _store.Save(StoryFile, JsonUtility.ToJson(Story));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not save: " + e.Message);
                return false;
            }
        }

        private T Read<T>(string name) where T : class, new()
        {
            var value = new T();
            LoadResult result = _store.Load(name, out string text);
            Lost |= result == LoadResult.Damaged;
            if (result == LoadResult.Loaded || result == LoadResult.Recovered)
            {
                try
                {
                    // Values missing in the file of an older version keep their defaults.
                    JsonUtility.FromJsonOverwrite(text, value);
                }
                catch (ArgumentException)
                {
                    Lost = true;
                    return new T();
                }
            }

            return value;
        }
    }
}
