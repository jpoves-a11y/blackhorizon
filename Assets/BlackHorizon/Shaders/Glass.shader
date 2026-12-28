// Canopy and the glass of the head-up display. Premultiplied. Pass 0 draws the far side of the canopy, pass 1 the near one.
Shader "Hidden/BlackHorizon/Glass"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Blend One OneMinusSrcAlpha

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/View.hlsl"
        #include "Include/Shadows.hlsl"
        #include "Include/Placement.hlsl"
        #include "Library/Surface.hlsl"

        float4 _BH_Glass;           // strength of the reflection, tint, 1 for the display glass

        struct Varyings
        {
            float4 positionCS : SV_Position;
            float3 position : TEXCOORD0;
            float3 normal : TEXCOORD1;
        };

        Varyings Vertex(float3 vertex : POSITION, float3 normal : NORMAL, float3 parts : TEXCOORD1)
        {
            Varyings o;
            BHPose(vertex, normal, parts, o.position, o.normal);
            o.positionCS = BHToClip(o.position);
            return o;
        }

        float4 Fragment(Varyings i) : SV_Target
        {
            BHHideBehindScene(i.positionCS);
            float3 view = normalize(_BH_Eye.xyz - i.position);
            float4 c = BHGlass(normalize(i.normal), view, BHSunlight(i.position, view));
            if (_BH_Glass.z > 0.5)
            {
                c = float4(_BH_AmbientSky.rgb * float3(0.03, 0.06, 0.045), 0.24);
            }

            return float4(c.rgb * _BH_Glass.x, c.a * _BH_Glass.y);
        }
        ENDHLSL

        Pass
        {
            Name "Far Side"
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            ENDHLSL
        }

        Pass
        {
            Name "Near Side"
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            ENDHLSL
        }
    }
}
