using System;
using UnityEngine;

namespace BlackHorizon.Game.Data
{
    /// <summary>The shaders behind the picture, one per kind of thing drawn. See Shaders/ and Rendering/.</summary>
    [Serializable]
    public sealed class ShaderSet
    {
        public Shader sky;
        public Shader terrain;
        public Shader airfield;
        public Shader ocean;
        public Shader props;
        public Shader trees;
        public Shader aircraft;
        public Shader burner;
        public Shader glass;
        public Shader volumes;
        public Shader trails;
        public Shader lamps;
        public Shader depth;
        public Shader lines;
        public Shader frame;
    }

    /// <summary>
    /// Every asset the game uses, in one place. The scene refers to this and to nothing else, so everything listed here ends up in the
    /// build. "Black Horizon/Set Up Project" creates and fills it.
    /// </summary>
    [CreateAssetMenu(menuName = "Black Horizon/Game Content", fileName = "GameContent")]
    public sealed class GameContent : ScriptableObject
    {
        [Tooltip("Every text of the game in English and Spanish.")]
        public TextAsset texts;
        public AircraftDefinition fighter;
        [Tooltip("Every number of the fight. Scripts/Combat/WeaponsConfig.cs says what each one means.")]
        public TextAsset weapons;
        public ShaderSet shaders;

        [Header("Region: Calder Coast")]
        public Texture2D regionShape;
        public Texture2D regionCover;
        public Texture2D airfieldMap;

        [Header("Ground, sky and water")]
        public Texture2DArray groundColor;
        public Texture2DArray groundDetail;
        public Texture2D noise;
        public Texture3D cloudNoise;
        public Texture2D waterNormal;
        public Texture2D runwayNumbers;

        [Header("Buildings and trees")]
        [Tooltip("In the order of World/PropKind. Parked aircraft come from the aircraft itself and stay empty here.")]
        public Mesh[] props;
        public Mesh windsockCloth;
        public Texture2DArray wallColor;
        public Texture2DArray wallDetail;
        [Tooltip("Near and far.")]
        public Mesh[] conifers;
        [Tooltip("Near and far.")]
        public Mesh[] broadleaves;
        [Tooltip("Targets, fighters, their wrecks, missiles and bombs, in the order of Gameplay/CombatModel. They wear the same walls as the buildings.")]
        public Mesh[] combat;

        [Header("Sound")]
        public SoundSet sounds;

        [Header("Story")]
        public StorySet story;
    }
}
