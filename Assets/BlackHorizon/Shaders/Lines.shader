// Symbols of Hud/VectorCanvas.cs: flight display, touch controls and cockpit screens. Pass 0 draws over the finished
// picture, pass 1 on a screen in the cockpit.
Shader "Hidden/BlackHorizon/Lines"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        #include "Library/Common.hlsl"
        #include "Library/Lines.hlsl"

        struct Corner
        {
            float2 position;
            float2 edge;
            uint color;
        };

        StructuredBuffer<Corner> _BH_Corners;
        float4x4 _BH_Place;         // from the units of the canvas to clip space
        float4 _BH_Style;           // x halo, y brightness of a screen, z 1 when the target converts to sRGB by itself

        struct Varyings
        {
            float4 positionCS : SV_Position;
            float2 edge : TEXCOORD0;
            float4 color : TEXCOORD1;
        };

        Varyings Vertex(uint id : SV_VertexID)
        {
            Corner corner = _BH_Corners[id];
            uint c = corner.color;
            Varyings o;
            o.positionCS = mul(_BH_Place, float4(corner.position, 0.0, 1.0));
            o.edge = corner.edge;
            o.color = float4(float(c & 255), float((c >> 8) & 255), float((c >> 16) & 255), float(c >> 24)) / 255.0;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Overlay"
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target
            {
                float4 c = BHLine(i.edge, i.color, _BH_Style.x);
                // Colours and the strength of the halo were chosen for blending on the screen's own scale. This target
                // blends light instead, where the same halo takes a larger share.
                return _BH_Style.z > 0.5 ? float4(BHFromScreen(c.rgb), 1.0 - pow(max(1.0 - c.a, 0.0), 2.2)) : c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Cockpit Screen"
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target
            {
                return BHLine(i.edge, float4(BHFromScreen(i.color.rgb) * _BH_Style.y, i.color.a), _BH_Style.x);
            }
            ENDHLSL
        }
    }
}
