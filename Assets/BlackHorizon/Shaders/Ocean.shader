// The sea: a disc of World/OceanGrid.cs that follows the camera.
Shader "Hidden/BlackHorizon/Ocean"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Ocean"
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Include/View.hlsl"
            #include "Include/Shadows.hlsl"
            #include "Library/Ocean.hlsl"

            TEXTURE2D(_BH_RegionCover);
            SAMPLER(sampler_BH_RegionCover);

            struct Varyings
            {
                float4 positionCS : SV_Position;
                float3 position : TEXCOORD0;
            };

            Varyings Vertex(float3 vertex : POSITION)
            {
                Varyings o;
                float3 p = float3(vertex.x + _BH_Eye.x, 0.0, vertex.z + _BH_Eye.z);
                o.position = p + BHSwell(p.xz + _BH_Origin.xz, length(float3(vertex.x, _BH_Eye.y, vertex.z)));
                o.positionCS = BHToClip(o.position);
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                // The map of the region also holds the height of the ground, from which the depth of the water follows.
                float2 at = (i.position.xz + _BH_Origin.xz + 32768.0) / 65536.0;
                float ground = SAMPLE_TEXTURE2D(_BH_RegionCover, sampler_BH_RegionCover, at).b * 32.0 - 24.0;
                float2 outside = max(abs(at - 0.5) - 0.49, 0.0) * 100.0;
                float depth = lerp(-ground, 24.0, saturate(max(outside.x, outside.y)));
                float shadow = BHSunlight(i.position, float3(0.0, 1.0, 0.0));
                return BHOcean(i.position, i.positionCS.xy * _BH_Target.zw, depth, shadow);
            }
            ENDHLSL
        }
    }
}
