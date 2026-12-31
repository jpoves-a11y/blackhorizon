using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BlackHorizon.Audio;
using BlackHorizon.Game.Boot;
using BlackHorizon.Game.Data;
using BlackHorizon.Gameplay;
using BlackHorizon.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace BlackHorizon.Game.Editor
{
    /// <summary>
    /// Creates what only the Unity Editor can write: the content assets with their references to models, textures and sounds, the panel
    /// of the menus, and the scene. Runs by itself when the project is opened for the first time. Later runs only fill what is empty, so
    /// everything that was exchanged by hand in the Inspector stays. Only the lists of the story are written anew each time: they hold whatever
    /// lies in their folders.
    /// </summary>
    internal static class ProjectSetup
    {
        public const string Root = "Assets/BlackHorizon/";
        public const string ScenePath = Root + "Scenes/Game.unity";
        public const string ContentPath = Root + "Content/GameContent.asset";
        public const string KestrelPath = Root + "Content/Kestrel.asset";
        private const string PanelPath = Root + "Content/Panel.asset";
        private const string KestrelArt = "Art/Aircraft/Kestrel/";
        private const string Surroundings = "Art/Environment/";
        private const string StoryArt = "Art/Story/";
        private const string Voices = "Audio/Voices/";

        [InitializeOnLoadMethod]
        private static void OnEditorLoaded()
        {
            if (!Application.isBatchMode)
            {
                EditorApplication.delayCall += RunFirstTime;
            }
        }

        private static void RunFirstTime()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunFirstTime;
            }
            else if (!EditorApplication.isPlayingOrWillChangePlaymode && !(File.Exists(ScenePath) && File.Exists(ContentPath)))
            {
                Run();
            }
        }

        [MenuItem("Black Horizon/Set Up Project", priority = 1)]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Directory.CreateDirectory(Root + "Content");
            Directory.CreateDirectory(Root + "Scenes");
            AssetDatabase.Refresh();

            var kestrel = LoadOrCreate<AircraftDefinition>(KestrelPath);
            Fill(kestrel);
            var content = LoadOrCreate<GameContent>(ContentPath);
            Fill(content, kestrel);
            var panel = LoadOrCreate<PanelSettings>(PanelPath);
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.themeStyleSheet = Load<ThemeStyleSheet>("Game/UI/Theme.tss");
            foreach (Object asset in new Object[] { kestrel, content, panel })
            {
                EditorUtility.SetDirty(asset);
            }

            if (PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any).All(icon => icon == null))
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { Load<Texture2D>("Art/Interface/AppIcon.png") }, IconKind.Any);
            }

            AssetDatabase.SaveAssets();

            if (!File.Exists(ScenePath))
            {
                CreateScene(content, panel);
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            ProjectChecks.Report();
        }

        /// <summary>A model by the name it has in Blender, or null.</summary>
        public static Mesh FindMesh(string file, string name)
        {
            GameObject holder = FindObject(file, name);
            return holder == null ? null : holder.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh
                : holder.TryGetComponent(out SkinnedMeshRenderer skin) ? skin.sharedMesh : null;
        }

        // --- Content -------------------------------------------------------------------------------------------------------------

        private static void Fill(AircraftDefinition kestrel)
        {
            const string model = KestrelArt + "Kestrel.fbx";
            Fill(ref kestrel.flightModel, "Data/Aircraft/kestrel.json");
            Fill(ref kestrel.rig, "Data/Aircraft/kestrel_rig.json");
            FillParts(ref kestrel.airframe, model, "Kestrel");
            FillParts(ref kestrel.burner, model, "KestrelBurner");
            FillMeshes(ref kestrel.canopy, model, "Canopy_LOD0", "Canopy_LOD1");
            FillMeshes(ref kestrel.cockpit, model, "Cockpit", "Cockpit_LOD1");
            FillMeshes(ref kestrel.parked, KestrelArt + "KestrelParked.fbx", "KestrelParked_LOD0", "KestrelParked_LOD1");
            FillMesh(ref kestrel.pilot, model, "Pilot");
            FillMesh(ref kestrel.combiner, model, "Combiner");
            FillSurface(ref kestrel.outside, "Kestrel");
            FillSurface(ref kestrel.inside, "KestrelCockpit");
        }

        private static void Fill(GameContent content, AircraftDefinition kestrel)
        {
            const string buildings = Surroundings + "Buildings/AirbaseKit.fbx", trees = Surroundings + "Vegetation/Trees.fbx";
            Fill(ref content.texts, "Data/Text/texts.json");
            Fill(ref content.weapons, "Data/Combat/weapons.json");
            content.fighter = content.fighter == null ? kestrel : content.fighter;
            content.shaders ??= new ShaderSet();
            FillByName<Shader>(content.shaders, "Shaders/{0}.shader");

            Fill(ref content.regionShape, Surroundings + "Region/CalderCoast_Shape.png");
            Fill(ref content.regionCover, Surroundings + "Region/CalderCoast_Cover.png");
            Fill(ref content.airfieldMap, Surroundings + "Region/CalderPoint_Surface.png");
            Fill(ref content.groundColor, Surroundings + "Ground/Ground_Color.jpg");
            Fill(ref content.groundDetail, Surroundings + "Ground/Ground_Detail.jpg");
            Fill(ref content.noise, Surroundings + "Sky/Noise.png");
            Fill(ref content.cloudNoise, Surroundings + "Sky/CloudNoise.png");
            Fill(ref content.waterNormal, Surroundings + "Sky/WaterNormal.png");
            Fill(ref content.runwayNumbers, Surroundings + "Sky/RunwayNumbers.png");

            // The models are named like the kinds. Parked aircraft are none of them and stay empty.
            FillMeshes(ref content.props, buildings, Enum.GetNames(typeof(PropKind)));
            FillMesh(ref content.windsockCloth, buildings, "WindsockCloth");
            Fill(ref content.wallColor, Surroundings + "Buildings/Buildings_Color.png");
            Fill(ref content.wallDetail, Surroundings + "Buildings/Buildings_Detail.png");
            FillMeshes(ref content.conifers, trees, "Conifer_LOD0", "Conifer_LOD1");
            FillMeshes(ref content.broadleaves, trees, "Broadleaf_LOD0", "Broadleaf_LOD1");
            FillMeshes(ref content.combat, "Art/Combat/CombatKit.fbx", Enum.GetNames(typeof(CombatModel)));

            content.sounds ??= new SoundSet();
            string[] layers = Enum.GetNames(typeof(SoundLayer));
            Array.Resize(ref content.sounds.loops, layers.Length);
            for (int i = 0; i < layers.Length; i++)
            {
                Fill(ref content.sounds.loops[i], $"Audio/{layers[i]}.wav");
            }

            Fill(ref content.sounds.theme, "Audio/Theme.ogg");
            FillByName<AudioClip>(content.sounds, "Audio/{0}.wav");

            content.story ??= new StorySet();
            Fill(content.story);
        }

        private static void Fill(StorySet story)
        {
            story.screenplay = LoadAll<TextAsset>("Data/Story", ".txt");
            Fill(ref story.map, StoryArt + "Map.jpg");
            Fill(ref story.faces, StoryArt + "Faces/Faces.json");
            Fill(ref story.smallPortraits, StoryArt + "Faces/Small.png");
            story.portraits = LoadAll<Texture2D>(StoryArt + "Faces", ".png").Where(p => p != story.smallPortraits).ToArray();
            Fill(ref story.films, StoryArt + "Films/Films.json");
            story.clips = LoadAll<VideoClip>(StoryArt + "Films", ".mp4");
            story.sounds = LoadAll<AudioClip>("Audio/Story", ".wav").Concat(LoadAll<AudioClip>("Audio/Story", ".ogg")).ToArray();
            // One folder for each language, with its name.
            story.voices = Directory.GetDirectories(Root + Voices).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).Select(language => new VoiceSet
            {
                language = language,
                index = Load<TextAsset>($"{Voices}{language}/Voices.json"),
                chapters = LoadAll<AudioClip>(Voices + language, ".mp3"),
            }).ToArray();
        }

        private static void Fill<T>(ref T field, string path) where T : Object
        {
            if (field == null)
            {
                field = Load<T>(path);
            }
        }

        // For classes whose fields are named like the files.
        private static void FillByName<T>(object holder, string path) where T : Object
        {
            foreach (FieldInfo field in holder.GetType().GetFields().Where(f => f.FieldType == typeof(T)))
            {
                var value = (T)field.GetValue(holder);
                Fill(ref value, string.Format(path, char.ToUpperInvariant(field.Name[0]) + field.Name.Substring(1)));
                field.SetValue(holder, value);
            }
        }

        private static void FillMesh(ref Mesh field, string file, string name)
        {
            if (field == null)
            {
                field = FindMesh(file, name);
            }
        }

        private static void FillMeshes(ref Mesh[] list, string file, params string[] names)
        {
            Array.Resize(ref list, names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                FillMesh(ref list[i], file, names[i]);
            }
        }

        // Airframe and engine glow are one model with two materials, at three levels of detail.
        private static void FillParts(ref AircraftDefinition.Part[] list, string file, string material)
        {
            Array.Resize(ref list, 3);
            for (int i = 0; i < list.Length; i++)
            {
                GameObject holder = list[i].mesh == null ? FindObject(file, "Airframe_LOD" + i) : null;
                if (holder != null)
                {
                    var skin = holder.GetComponent<SkinnedMeshRenderer>();
                    list[i].mesh = skin.sharedMesh;
                    list[i].submesh = Array.FindIndex(skin.sharedMaterials, m => m != null && m.name == material);
                }
            }
        }

        private static void FillSurface(ref AircraftDefinition.Surface surface, string name)
        {
            Fill(ref surface.color, $"{KestrelArt}{name}_BaseColor.jpg");
            Fill(ref surface.normal, $"{KestrelArt}{name}_Normal.png");
            Fill(ref surface.mask, $"{KestrelArt}{name}_Mask.png");
            Fill(ref surface.emission, $"{KestrelArt}{name}_Emission.png");
        }

        private static GameObject FindObject(string file, string name)
        {
            var model = Load<GameObject>(file);
            Transform found = model == null ? null : model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            return found == null ? null : found.gameObject;
        }

        private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + path);

        // Every file of one kind in a folder, in the order of their names.
        private static T[] LoadAll<T>(string folder, string ending) where T : Object => !Directory.Exists(Root + folder) ? Array.Empty<T>()
            : Directory.GetFiles(Root + folder, "*" + ending).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).Select(name => Load<T>($"{folder}/{name}")).ToArray();

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        // --- Scene ---------------------------------------------------------------------------------------------------------------

        private static void CreateScene(GameContent content, PanelSettings panel)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;

            var eye = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = eye.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            // WorldRenderer draws the whole picture. Unity's own objects would need a light and a place in the frame first.
            camera.cullingMask = 0;
            camera.farClipPlane = 100000;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            UniversalAdditionalCameraData urp = camera.GetUniversalAdditionalCameraData();
            urp.renderShadows = false;
            urp.renderPostProcessing = false;
            urp.requiresColorOption = CameraOverrideOption.Off;
            urp.requiresDepthOption = CameraOverrideOption.Off;

            var game = new GameObject("Game", typeof(UIDocument), typeof(GameRoot));
            var document = game.GetComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = Load<VisualTreeAsset>("Game/UI/Interface.uxml");
            var root = new SerializedObject(game.GetComponent<GameRoot>());
            root.FindProperty("content").objectReferenceValue = content;
            root.FindProperty("view").objectReferenceValue = camera;
            root.FindProperty("interfaceDocument").objectReferenceValue = document;
            root.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
