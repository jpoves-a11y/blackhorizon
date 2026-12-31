using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlackHorizon.AircraftSystems;
using UnityEditor;
using UnityEngine;

namespace BlackHorizon.Game.Editor
{
    /// <summary>
    /// Import settings of the art and sound folders, written as code: a new or replaced file gets the right settings by itself. Aircraft
    /// textures are recognised by the end of their names, faces and voices by their folders, all others by their whole name. Files that match
    /// nothing keep Unity's settings.
    /// </summary>
    internal sealed class ImportRules : AssetPostprocessor
    {
        private const string Art = "Assets/BlackHorizon/Art/";
        private const string Faces = Art + "Story/Faces/";
        private const string Sounds = "Assets/BlackHorizon/Audio/";
        private const string Voices = Sounds + "Voices/";
        // The ground strips are this wide. Every iPhone that the game supports can load twice as much.
        private const int LargestTexture = 8192;

        /// <summary>Raise this when a rule changes, so that Unity imports everything again.</summary>
        public override uint GetVersion() => 2;

        // --- Textures ------------------------------------------------------------------------------------------------------------

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art))
            {
                return;
            }

            string name = Path.GetFileNameWithoutExtension(assetPath);
            switch (name)
            {
                case string _ when assetPath.StartsWith(Faces): SetCutOut(); break;
                case "Map": SetTexture(true, 0, TextureImporterFormat.ASTC_6x6, TextureWrapMode.Clamp); break;
                case "Ground_Color": SetTexture(true, 8, TextureImporterFormat.ASTC_6x6, TextureWrapMode.Repeat, TextureImporterShape.Texture2DArray, 8); break;
                case "Ground_Detail": SetTexture(false, 4, TextureImporterFormat.ASTC_6x6, TextureWrapMode.Repeat, TextureImporterShape.Texture2DArray, 8); break;
                case "Buildings_Color": SetTexture(true, 4, TextureImporterFormat.ASTC_5x5, TextureWrapMode.Repeat, TextureImporterShape.Texture2DArray, 16); break;
                case "Buildings_Detail": SetTexture(false, 4, TextureImporterFormat.ASTC_5x5, TextureWrapMode.Repeat, TextureImporterShape.Texture2DArray, 16); break;
                case "CloudNoise": SetTexture(false, 0, TextureImporterFormat.RG16, TextureWrapMode.Repeat, TextureImporterShape.Texture3D, 64); break;
                // Compression would show here: this noise hides banding, and the numbers are cut out of a distance field.
                case "Noise": SetTexture(false, 2, TextureImporterFormat.RGBA32, TextureWrapMode.Repeat); break;
                case "RunwayNumbers": SetTexture(false, 4, TextureImporterFormat.RGBA32, TextureWrapMode.Clamp); break;
                case "WaterNormal": SetTexture(false, 4, TextureImporterFormat.ASTC_4x4, TextureWrapMode.Repeat); break;
                case "CalderPoint_Surface": SetTexture(false, 4, TextureImporterFormat.ASTC_4x4, TextureWrapMode.Clamp); break;
                case "CalderCoast_Shape": SetTexture(false, 4, TextureImporterFormat.ASTC_5x5, TextureWrapMode.Clamp); break;
                case "CalderCoast_Cover": SetTexture(false, 4, TextureImporterFormat.ASTC_5x5, TextureWrapMode.Clamp); break;
                case "AppIcon": SetTexture(true, 0, TextureImporterFormat.RGB24, TextureWrapMode.Clamp); break;
                case string _ when name.EndsWith("_BaseColor"): SetTexture(true, 8, TextureImporterFormat.ASTC_5x5, TextureWrapMode.Repeat); break;
                // Normals are stored as plain colours and unpacked by our own shaders.
                case string _ when name.EndsWith("_Normal"): SetTexture(false, 4, TextureImporterFormat.ASTC_5x5, TextureWrapMode.Repeat); break;
                case string _ when name.EndsWith("_Mask"): SetTexture(false, 4, TextureImporterFormat.ASTC_5x5, TextureWrapMode.Repeat); break;
                case string _ when name.EndsWith("_Emission"): SetTexture(true, 4, TextureImporterFormat.ASTC_6x6, TextureWrapMode.Repeat); break;
            }
        }

        /// <param name="color">A picture in sRGB; otherwise the channels are numbers.</param>
        /// <param name="sharpness">Anisotropic filtering.</param>
        /// <param name="tiles">A strip of this many squares becomes a texture array or a volume.</param>
        private void SetTexture(bool color, int sharpness, TextureImporterFormat phoneFormat, TextureWrapMode wrap,
            TextureImporterShape shape = TextureImporterShape.Texture2D, int tiles = 1)
        {
            var importer = (TextureImporter)assetImporter;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Default;
            settings.textureShape = shape;
            settings.flipbookRows = 1;
            settings.flipbookColumns = tiles;
            settings.sRGBTexture = color;
            settings.alphaSource = TextureImporterAlphaSource.FromInput;
            // Alpha holds other data. With this on, Unity would change the colours where alpha is zero.
            settings.alphaIsTransparency = false;
            settings.npotScale = TextureImporterNPOTScale.None;
            settings.mipmapEnabled = shape != TextureImporterShape.Texture3D && !assetPath.EndsWith("AppIcon.png");
            settings.filterMode = settings.mipmapEnabled ? FilterMode.Trilinear : FilterMode.Bilinear;
            settings.wrapMode = wrap;
            settings.aniso = sharpness;
            settings.readable = false;
            importer.SetTextureSettings(settings);

            importer.maxTextureSize = LargestTexture;
            bool exact = phoneFormat == TextureImporterFormat.RGBA32 || phoneFormat == TextureImporterFormat.RGB24 || phoneFormat == TextureImporterFormat.RG16;
            importer.textureCompression = exact ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone",
                overridden = true,
                maxTextureSize = LargestTexture,
                format = phoneFormat,
                compressionQuality = 50,
            });
        }

        // A picture for the interface with a real alpha channel, always shown at about its own size.
        private void SetCutOut()
        {
            SetTexture(true, 0, TextureImporterFormat.ASTC_6x6, TextureWrapMode.Clamp);
            var importer = (TextureImporter)assetImporter;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
        }

        // --- Films ---------------------------------------------------------------------------------------------------------------

        // They are played as they are: H.264 is what every iPhone and every Mac or Windows computer plays by itself.
        private void OnPreprocessAsset()
        {
            if (assetPath.StartsWith(Art) && assetImporter is VideoClipImporter importer)
            {
                importer.importAudio = false;
                importer.sRGBClip = true;
            }
        }

        // --- Models --------------------------------------------------------------------------------------------------------------

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Art))
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.bakeAxisConversion = false;
            importer.preserveHierarchy = true;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importConstraints = false;
            importer.importAnimation = false;
            importer.addCollider = false;
            importer.generateSecondaryUV = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.indexFormat = ModelImporterIndexFormat.Auto;
            importer.weldVertices = true;
            importer.importNormals = ModelImporterNormals.Import;
            // The shaders work the direction of a surface's details out by themselves.
            importer.importTangents = ModelImporterTangents.None;
            // Keeps every channel exactly as it is here. Unity may drop or shorten channels of models that code cannot read.
            importer.isReadable = true;
            // Needed for the weights of the moving parts, which OnPostprocessModel turns into something simpler.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
            // Only their names matter: they tell the parts of a model apart.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        /// <summary>
        /// Moves every vertex to where it stands on the whole model, whatever the nodes of the file looked like, because the game draws
        /// meshes and not hierarchies. Vertices of moving parts also learn which bones of the rig file they follow: for Kestrel.fbx that
        /// is Data/Aircraft/kestrel_rig.json, and so on.
        /// </summary>
        private void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(Art))
            {
                return;
            }

            MeshFilter[] parts = model.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4[] places = Array.ConvertAll(parts, p => p.transform.localToWorldMatrix);
            for (int i = 0; i < parts.Length; i++)
            {
                Matrix4x4 toModel = places[i];
                Mesh mesh = parts[i].sharedMesh;
                mesh.vertices = Array.ConvertAll(mesh.vertices, toModel.MultiplyPoint3x4);
                mesh.normals = Array.ConvertAll(mesh.normals, n => toModel.MultiplyVector(n).normalized);
                mesh.RecalculateBounds();
                parts[i].transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                parts[i].transform.localScale = Vector3.one;
            }

            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skins.Length == 0)
            {
                return;
            }

            string rig = $"Assets/BlackHorizon/Data/Aircraft/{Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant()}_rig.json";
            context.DependsOnSourceAsset(rig);
            if (!File.Exists(rig))
            {
                context.LogImportError($"{assetPath} has moving parts, but there is no {rig} that says how they move.");
                return;
            }

            string[] names = JsonUtility.FromJson<RigDefinition>(File.ReadAllText(rig)).bones.Select(b => b.name).ToArray();
            foreach (SkinnedMeshRenderer skin in skins)
            {
                if (!Attach(skin, names))
                {
                    context.LogImportError($"{assetPath}: {skin.name} follows bones that {rig} does not know. Export both again.");
                }
            }
        }

        // Writes texture coordinate 1 as Shaders/Aircraft.shader reads it: number of the first bone, of the second, share of the first.
        // Returns false when the rig has no such bone.
        private static bool Attach(SkinnedMeshRenderer skin, string[] names)
        {
            Mesh mesh = skin.sharedMesh;
            Transform[] bones = skin.bones;
            float[] numbers = Array.ConvertAll(bones, b => (float)Array.IndexOf(names, b.name));
            if (numbers.Contains(-1))
            {
                return false;
            }

            Matrix4x4[] toModel = bones.Zip(mesh.bindposes, (bone, bind) => bone.localToWorldMatrix * bind).ToArray();
            BoneWeight[] weights = mesh.boneWeights;
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            var follows = new List<Vector3>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight w = weights[i];
                float share = w.weight0 / (w.weight0 + w.weight1);
                Matrix4x4 first = toModel[w.boneIndex0], second = toModel[w.boneIndex1];
                vertices[i] = Vector3.Lerp(second.MultiplyPoint3x4(vertices[i]), first.MultiplyPoint3x4(vertices[i]), share);
                normals[i] = Vector3.Lerp(second.MultiplyVector(normals[i]), first.MultiplyVector(normals[i]), share).normalized;
                follows.Add(new Vector3(numbers[w.boneIndex0], numbers[w.boneIndex1], share));
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.SetUVs(1, follows);
            // The model also stays a normal Unity model with bones, which is handy for looking at it.
            mesh.bindposes = Array.ConvertAll(bones, b => b.worldToLocalMatrix);
            mesh.RecalculateBounds();
            return true;
        }

        // --- Sounds --------------------------------------------------------------------------------------------------------------

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Sounds))
            {
                return;
            }

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;
            if (assetPath.StartsWith(Voices))
            {
                // Up to eleven minutes of speech for each chapter. They stay packed, are read when the chapter begins, and start at any second.
                importer.loadInBackground = true;
                importer.defaultSampleSettings = new AudioImporterSampleSettings
                {
                    loadType = AudioClipLoadType.CompressedInMemory,
                    compressionFormat = AudioCompressionFormat.Vorbis,
                    quality = 0.6f,
                    sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                    preloadAudioData = false,
                };
                return;
            }

            bool music = assetPath.EndsWith(".ogg");
            importer.loadInBackground = music;
            importer.defaultSampleSettings = new AudioImporterSampleSettings
            {
                // Everything but the music is short and has to start at once. Uncompressed loops also close without a gap.
                loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM,
                quality = 0.7f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                preloadAudioData = !music,
            };
        }
    }
}
