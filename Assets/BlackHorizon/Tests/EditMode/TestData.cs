using System;
using System.IO;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Localisation;

namespace BlackHorizon.Tests
{
    /// <summary>The data files of the game, read straight from the project.</summary>
    public static class TestData
    {
        [Serializable]
        public sealed class Corner
        {
            public double x;
            public double y;
            public double z;
        }

        /// <summary>A box around a model: to the right, up and forward, metres.</summary>
        [Serializable]
        public sealed class Model
        {
            public string name;
            public Corner low;
            public Corner high;
        }

        [Serializable]
        public sealed class ModelList
        {
            public Model[] models;
        }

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

        public static AircraftConfig LoadAircraft(string id) => Load<AircraftConfig>("Data/Aircraft/" + id + ".json");

        public static RigDefinition LoadRig(string id) => Load<RigDefinition>("Data/Aircraft/" + id + "_rig.json");

        public static WeaponsConfig LoadWeapons() => Load<WeaponsConfig>("Data/Combat/weapons.json");

        public static TextFile LoadTexts() => Load<TextFile>("Data/Text/texts.json");

        public static TextTable Texts(string language) => new TextTable(LoadTexts(), language);

        /// <summary>How big a model is. The list comes from the scripts that build the models.</summary>
        public static Model Bounds(string name) => Load<ModelList>("Game/Editor/ModelBounds.json").models.First(m => m.name == name);

        private static T Load<T>(string file) => Read<T>(File.ReadAllText(Path.Combine(Root, "Assets/BlackHorizon", file)));

        /// <summary>Reads JSON the way both front ends do: a field that is not there keeps its default.</summary>
        public static T Read<T>(string json)
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<T>(json);
#else
            return System.Text.Json.JsonSerializer.Deserialize<T>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }
    }
}
