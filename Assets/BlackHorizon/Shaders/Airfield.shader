// The levelled plate of the air base: grass, pavement, paint, and a mirror image in the wet runway.
Shader "Hidden/BlackHorizon/Airfield"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Airfield"
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Include/View.hlsl"
            #include "Include/Shadows.hlsl"
            #include "Include/Placement.hlsl"
            #include "Library/Airfield.hlsl"

            TEXTURE2D(_BH_Reflection);
            SAMPLER(sampler_BH_Reflection);
            float4 _BH_Beam;        // landing light: position, strength
            float4 _BH_BeamDir;     // where it points; w: 1 when the mirror image belongs to the runway

            struct Varyings
            {
                float4 positionCS : SV_Position;
                float3 position : TEXCOORD0;
            };

            Varyings Vertex(float3 vertex : POSITION)
            {
                Varyings o;
                o.position = vertex + _BH_At.xyz;
                o.positionCS = BHToClip(o.position);
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                BHCutAtMirror(i.position.y);
                float3 world = i.position + float3(_BH_Origin.x, 0.0, _BH_Origin.z), ray = _BH_Eye.xyz - i.position;
                float3 view = ray / length(ray);
                BHSurface s = BHAirfield(world, 1.0);
                float3 mirrored = BHSurroundings(reflect(-view, s.normal), 1.0 - s.smoothness);
                if (_BH_BeamDir.w > 0.5)
                {
                    float2 at = i.positionCS.xy * _BH_Target.zw + s.normal.xz * float2(0.10, 0.16);
                    float3 image = SAMPLE_TEXTURE2D_LOD(_BH_Reflection, sampler_BH_Reflection, clamp(at, 0.002, 0.998), 8.0 * (1.0 - s.smoothness)).rgb;
                    mirrored = lerp(mirrored, image, smoothstep(0.55, 0.85, s.smoothness));
                }

                float3 color = BHLit(s, view, BHSunlight(i.position, float3(0.0, 1.0, 0.0)), mirrored);
                float3 toLamp = _BH_Beam.xyz - i.position;
                float reach = length(toLamp);
                float cone = smoothstep(0.955, 0.992, dot(-toLamp / reach, _BH_BeamDir.xyz));
                color += s.albedo * (_BH_Beam.w * cone * saturate(dot(s.normal, toLamp / reach)) * 900.0 / (reach * reach + 40.0));
                return float4(BHApplyHaze(color, i.position), 1.0);
            }
            ENDHLSL
        }
    }
}
