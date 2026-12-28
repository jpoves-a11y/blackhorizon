using System;
using UnityEngine;

namespace BlackHorizon.Game.Data
{
    /// <summary>
    /// Everything that makes one flyable aircraft: flight model, rig, models and textures. A new aircraft is a new asset of this
    /// kind, no new code. "Black Horizon/Set Up Project" fills the asset of the Kestrel.
    /// </summary>
    [CreateAssetMenu(menuName = "Black Horizon/Aircraft", fileName = "Aircraft")]
    public sealed class AircraftDefinition : ScriptableObject
    {
        /// <summary>One material's share of a model.</summary>
        [Serializable]
        public struct Part
        {
            public Mesh mesh;
            public int submesh;
        }

        [Serializable]
        public struct Surface
        {
            public Texture2D color;
            public Texture2D normal;
            [Tooltip("Red: metal, green: occlusion, alpha: smoothness.")]
            public Texture2D mask;
            public Texture2D emission;
        }

        [Header("Behaviour")]
        [Tooltip("Mass, aerodynamics, engine and gear. Made by tools/data/build_kestrel_config.py.")]
        public TextAsset flightModel;
        [Tooltip("Moving parts, screens and lamps. Exported together with the model by tools/art.")]
        public TextAsset rig;

        [Header("Models, finest first")]
        public Part[] airframe;
        public Part[] burner;
        public Mesh[] canopy;
        public Mesh[] cockpit;
        public Mesh pilot;
        [Tooltip("Glass plate of the head-up display.")]
        public Mesh combiner;
        [Tooltip("Same aircraft without moving parts, for the apron.")]
        public Mesh[] parked;

        [Header("Textures")]
        public Surface outside;
        public Surface inside;
    }
}
