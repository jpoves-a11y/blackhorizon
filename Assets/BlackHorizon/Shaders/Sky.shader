// The sky dome behind everything. Pass 1 adds the clouds for the mirror image, which has no cloud pass of its own.
Shader "Hidden/BlackHorizon/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest LEqual

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/Fullscreen.hlsl"
        #include "Library/Clouds.hlsl"

        float4 _BH_Steps;       // x cloud steps, z frame number

        Screen Vertex(uint id : SV_VertexID) { return BHWholeScreen(id, UNITY_RAW_FAR_CLIP_VALUE); }
        ENDHLSL

        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Fragment(Screen i) : SV_Target { return float4(BHSkyDome(normalize(BHPixelRay(i.uv))), 1.0); }
            ENDHLSL
        }

        Pass
        {
            Name "Sky With Clouds"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Fragment(Screen i) : SV_Target
            {
                float3 dir = normalize(BHPixelRay(i.uv)), color = BHSkyDome(dir);
                float jitter = frac(SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, i.positionCS.xy / 512.0, 0.0).a + _BH_Steps.z * 0.618034);
                float4 cloud = BHMarchClouds(dir, 1e6, jitter, int(_BH_Steps.x));
                return float4(color * cloud.a + cloud.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
