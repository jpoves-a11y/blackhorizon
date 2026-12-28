using System;
using System.IO;
using BlackHorizon.AircraftSystems;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Tests
{
    internal static class TestData
    {
        private static string _root;

        /// <summary>Repository root, found by walking up from wherever the runner started.</summary>
        public static string Root
        {
            get
            {
                if (_root != null)
                {
                    return _root;
                }

                foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
                {
                    for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                    {
                        if (Directory.Exists(Path.Combine(dir.FullName, "Assets", "BlackHorizon")))
                        {
                            return _root = dir.FullName;
                        }
                    }
                }

                throw new DirectoryNotFoundException("Could not find the project root above " + AppContext.BaseDirectory);
            }
        }

        public static AircraftConfig LoadAircraft(string id) => Load<AircraftConfig>(id + ".json");

        public static RigDefinition LoadRig(string id) => Load<RigDefinition>(id + "_rig.json");

        private static T Load<T>(string file)
        {
            string json = File.ReadAllText(Path.Combine(Root, "Assets/BlackHorizon/Data/Aircraft", file));
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<T>(json);
#else
            return System.Text.Json.JsonSerializer.Deserialize<T>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }
    }
}
