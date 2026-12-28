// Every lamp of World/LampTable.cs and those of the aircraft: light that only adds. Pass 1 is for the mirror image.
Shader "Hidden/BlackHorizon/Lamps"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend One One

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/View.hlsl"
        #include "Include/Corners.hlsl"
        #include "Library/Effects.hlsl"

        struct Lamp
        {
            float4 place;           // metres from the airfield, radius of the glow
            float4 light;           // colour, heading or below -1
            float4 how;             // mode, phase, 1 when it burns by day
        };

        StructuredBuffer<Lamp> _BH_Lamps;
        float4 _BH_At;

        struct Varyings
        {
            float4 positionCS : SV_Position;
            float2 corner : TEXCOORD0;
            nointerpolation float3 light : TEXCOORD1;
        };

        Varyings Vertex(uint id : SV_VertexID, uint instance : SV_InstanceID)
        {
            Lamp lamp = _BH_Lamps[instance];
            float3 at = lamp.place.xyz + _BH_At.xyz, toEye = _BH_Eye.xyz - at;
            float away = length(toEye);
            float2 size = BHLampSize(lamp.place.w, away, 2.0 * _BH_Lens.y * _BH_Target.w);
            Varyings o;
            o.light = BHLampLight(toEye, lamp.light.rgb, lamp.light.a, lamp.how.xyz) * size.y;
            o.corner = BHCorner(id);
            // A little towards the eye, so that the lamp's own housing does not cut the glow in half.
            float3 p = at + toEye * (min(lamp.place.w * 1.5, away * 0.3) / away)
                + (_BH_Right.xyz * o.corner.x + _BH_Up.xyz * o.corner.y) * (size.x * 2.4);
            o.positionCS = max(o.light.r, max(o.light.g, o.light.b)) < 0.002 ? BHNowhere() : BHToClip(p);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Lamps"
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target
            {
                BHHideBehindScene(i.positionCS);
                return float4(i.light * BHLampGlow(i.corner), 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lamps In The Mirror"
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target { return float4(i.light * BHLampGlow(i.corner), 0.0); }
            ENDHLSL
        }
    }
}
