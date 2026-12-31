using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlackHorizon.Game.Data;
using BlackHorizon.Game.Rendering;
using BlackHorizon.Story;
using BlackHorizon.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BlackHorizon.Game.Editor
{
    /// <summary>Looks for mistakes in the project that would otherwise show up as a strange picture or an error in the game.</summary>
    internal static class ProjectChecks
    {
        [Serializable]
        private sealed class ModelList
        {
            public Model[] models;
        }

        [Serializable]
        private struct Model
        {
            public string file;
            public string name;
            public Vector3 low;
            public Vector3 high;
        }

        // Metres. Enough for models that got new details, too little for a wrong axis or unit.
        private const float Tolerance = 0.4f;

        [MenuItem("Black Horizon/Check Project", priority = 2)]
        public static void Report()
        {
            List<string> problems = Find();
            foreach (string problem in problems)
            {
                Debug.LogError("Black Horizon: " + problem);
            }

            if (problems.Count == 0)
            {
                Debug.Log("Black Horizon: the project is complete. Press Play, or choose Black Horizon > Build for iPhone.");
            }
        }

        public static List<string> Find()
        {
            var problems = new List<string>();
            var content = AssetDatabase.LoadAssetAtPath<GameContent>(ProjectSetup.ContentPath);
            if (content == null || !File.Exists(ProjectSetup.ScenePath))
            {
                problems.Add("The content or the scene is missing. Choose Black Horizon > Set Up Project.");
                return problems;
            }

            FindEmptyFields(content, problems);
            if (content.fighter != null)
            {
                FindEmptyFields(content.fighter, problems);
                if (content.fighter.airframe.Concat(content.fighter.burner).Any(p => p.submesh < 0))
                {
                    problems.Add("The materials of the fighter's model must be called Kestrel and KestrelBurner.");
                }
            }

            FindMisplacedModels(problems);
            FindBrokenShaders(content.shaders, problems);
            FindGapsInStory(content.story, problems);
            CheckPipeline(problems);
            return problems;
        }

        private static void FindEmptyFields(Object asset, List<string> problems)
        {
            string parked = $"props.Array.data[{(int)PropKind.ParkedAircraft}]";
            SerializedProperty field = new SerializedObject(asset).GetIterator();
            while (field.NextVisible(true))
            {
                if (field.propertyType == SerializedPropertyType.ObjectReference && field.objectReferenceValue == null && field.propertyPath != parked)
                {
                    problems.Add($"{asset.name}: {field.propertyPath} is empty.");
                }
            }
        }

        // Compares the size and place of every model with the ones that tools/art made. See ImportRules for how they are imported.
        private static void FindMisplacedModels(List<string> problems)
        {
            var list = AssetDatabase.LoadAssetAtPath<TextAsset>(ProjectSetup.Root + "Game/Editor/ModelBounds.json");
            foreach (Model model in JsonUtility.FromJson<ModelList>(list.text).models)
            {
                Mesh mesh = ProjectSetup.FindMesh(model.file, model.name);
                if (mesh == null)
                {
                    problems.Add($"{model.file} has no model called {model.name}.");
                }
                else if (Vector3.Distance(mesh.bounds.min, model.low) > Tolerance || Vector3.Distance(mesh.bounds.max, model.high) > Tolerance)
                {
                    problems.Add($"{model.name} in {model.file} reaches from {mesh.bounds.min} to {mesh.bounds.max}, "
                        + $"but should reach from {model.low} to {model.high}. If the new shape is right, update ModelBounds.json.");
                }
            }
        }

        private static void FindBrokenShaders(ShaderSet shaders, List<string> problems)
        {
            foreach (Shader shader in typeof(ShaderSet).GetFields().Select(f => (Shader)f.GetValue(shaders)).Where(s => s != null))
            {
                if (ShaderUtil.ShaderHasError(shader))
                {
                    problems.Add($"{shader.name} does not compile. Select it to see why.");
                }
            }
        }

        // The screenplay finds films, faces and voices by their names.
        private static void FindGapsInStory(StorySet story, List<string> problems)
        {
            if (story.films == null || story.faces == null || story.screenplay.Contains(null))
            {
                return;             // That has been said already.
            }

            ScreenplayReader.Read(story.screenplay.Select(f => f.name).ToArray(), story.screenplay.Select(f => f.text).ToArray(), out string[] mistakes);
            problems.AddRange(mistakes);
            Compare("film", JsonUtility.FromJson<FilmIndex>(story.films.text).films.Select(f => f.name), story.clips);
            Compare("portrait", JsonUtility.FromJson<FaceIndex>(story.faces.text).faces.Select(f => f.id), story.portraits);
            foreach (VoiceSet voices in story.voices.Where(v => v.index != null))
            {
                Compare($"sound of voices in {voices.language}", JsonUtility.FromJson<VoiceIndex>(voices.index.text).lines.Select(l => l.pack).Distinct(), voices.chapters);
            }

            void Compare(string kind, IEnumerable<string> wanted, IEnumerable<Object> there)
                => problems.AddRange(wanted.Except(there.Where(o => o != null).Select(o => o.name)).Select(name => $"There is no {kind} called {name}."));
        }

        private static void CheckPipeline(List<string> problems)
        {
            var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null || !pipeline.rendererDataList[0].rendererFeatures.Any(f => f is WorldRendererFeature && f.isActive))
            {
                problems.Add("The graphics settings must use Assets/BlackHorizon/Settings/Pipeline.asset, and its renderer needs the World Renderer Feature.");
            }

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                problems.Add("The colour space in the player settings must be Linear.");
            }
        }
    }
}
