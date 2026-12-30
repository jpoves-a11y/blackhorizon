using UnityEngine;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>Names shared with the shaders in Shaders/Library and Shaders/Include. What each one holds is explained there.</summary>
    internal static class ShaderIds
    {
        // Same for everything drawn in a frame (Library).
        public static readonly int Origin = Id("_BH_Origin"), LightDir = Id("_BH_LightDir"), LightColor = Id("_BH_LightColor"), SunDir = Id("_BH_SunDir");
        public static readonly int Zenith = Id("_BH_Zenith"), Horizon = Id("_BH_Horizon"), Glow = Id("_BH_Glow");
        public static readonly int AmbientSky = Id("_BH_AmbientSky"), AmbientGround = Id("_BH_AmbientGround");
        public static readonly int Cloud = Id("_BH_Cloud"), Drift = Id("_BH_Drift");
        public static readonly int GradeShadows = Id("_BH_GradeShadows"), GradeHighlights = Id("_BH_GradeHighlights"), GradeShape = Id("_BH_GradeShape");

        // Textures of the world.
        public static readonly int Noise = Id("_BH_Noise"), CloudNoise = Id("_BH_CloudNoise"), RegionShape = Id("_BH_RegionShape"), RegionCover = Id("_BH_RegionCover");
        public static readonly int GroundColor = Id("_BH_GroundColor"), GroundDetail = Id("_BH_GroundDetail"), AirfieldMap = Id("_BH_AirfieldMap");
        public static readonly int RunwayNumbers = Id("_BH_RunwayNumbers"), WaterNormal = Id("_BH_WaterNormal");
        public static readonly int WallColor = Id("_BH_WallColor"), WallDetail = Id("_BH_WallDetail");

        // One camera (Include/View.hlsl).
        public static readonly int Eye = Id("_BH_Eye"), ViewProjection = Id("_BH_ViewProjection"), Right = Id("_BH_Right"), Up = Id("_BH_Up"), Forward = Id("_BH_Forward");
        public static readonly int Lens = Id("_BH_Lens"), Target = Id("_BH_Target"), Clip = Id("_BH_Clip"), Air = Id("_BH_Air"), Sea = Id("_BH_Sea");
        public static readonly int Depth = Id("_BH_Depth"), Reflection = Id("_BH_Reflection");

        // Shadows (Include/Shadows.hlsl).
        public static readonly int ShadowNear = Id("_BH_ShadowNear"), ShadowWide = Id("_BH_ShadowWide"), ShadowInfo = Id("_BH_ShadowInfo");
        public static readonly int ShadowNearMatrix = Id("_BH_ShadowNearMatrix"), ShadowWideMatrix = Id("_BH_ShadowWideMatrix");

        // One draw call (Include/Placement.hlsl, Include/Trees.hlsl and the shaders themselves).
        public static readonly int At = Id("_BH_At"), Places = Id("_BH_Places"), Trees = Id("_BH_Trees"), Tree = Id("_BH_Tree"), TreeFade = Id("_BH_TreeFade");
        public static readonly int Bones = Id("_BH_Bones"), BodyAt = Id("_BH_BodyAt"), BodyRight = Id("_BH_BodyRight"), BodyUp = Id("_BH_BodyUp"), BodyForward = Id("_BH_BodyForward");
        public static readonly int Base = Id("_BH_Base"), Bump = Id("_BH_Bump"), Mask = Id("_BH_Mask"), Lit = Id("_BH_Lit"), Finish = Id("_BH_Finish"), Wounds = Id("_BH_Wounds");
        public static readonly int Engine = Id("_BH_Engine"), Glass = Id("_BH_Glass"), Low = Id("_BH_Low"), High = Id("_BH_High");
        public static readonly int Beam = Id("_BH_Beam"), BeamDir = Id("_BH_BeamDir"), Lamps = Id("_BH_Lamps"), Puffs = Id("_BH_Puffs"), Knots = Id("_BH_Knots");
        public static readonly int Corners = Id("_BH_Corners"), Place = Id("_BH_Place"), Style = Id("_BH_Style");

        // From light to picture (Frame.shader, Sky.shader).
        public static readonly int Steps = Id("_BH_Steps"), DepthSamples = Id("_BH_DepthSamples"), Scene = Id("_BH_Scene"), Volume = Id("_BH_Volume"), VolumeSize = Id("_BH_VolumeSize");
        public static readonly int Heat = Id("_BH_Heat"), HeatShape = Id("_BH_HeatShape"), Source = Id("_BH_Source"), Step = Id("_BH_Step"), Bloom = Id("_BH_Bloom"), Out = Id("_BH_Out");

        private static int Id(string name) => Shader.PropertyToID(name);
    }
}
