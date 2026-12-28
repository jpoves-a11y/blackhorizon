// Inside of the nozzle, lit by the flame. On the model u runs from the flame holder (0) to the lip (1), and v round the pipe.
Shader "Hidden/BlackHorizon/Burner"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Burner"
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Include/View.hlsl"
            #include "Include/Placement.hlsl"
            #include "Library/Effects.hlsl"

            float4 _BH_Engine;      // afterburner, power

            struct Varyings
            {
                float4 positionCS : SV_Position;
                float3 fromEye : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vertex(float3 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float3 parts : TEXCOORD1)
            {
                Varyings o;
                BHPose(vertex, normal, parts, o.fromEye, o.normal);
                o.uv = uv;
                o.positionCS = BHSeenToClip(o.fromEye);
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                float3 position = i.fromEye + _BH_Eye.xyz;
                BHCutAtMirror(position.y);
                float flicker = 0.9 + 0.1 * sin(_BH_Origin.w * 90.0 + i.uv.x * 20.0);
                float3 color = float3(0.045, 0.040, 0.038) * (BHAmbient(normalize(i.normal)) * 0.5)
                    + BHBurnerGlow(saturate(1.0 - i.uv.x), _BH_Engine.x * flicker, _BH_Engine.y);
                return float4(BHApplyHaze(color, position), 1.0);
            }
            ENDHLSL
        }
    }
}
