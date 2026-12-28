// Ground tiles of World/TerrainMesher.cs. All detail is in the pixels; the mesh only has positions.
Shader "Hidden/BlackHorizon/Terrain"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Terrain"
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Include/View.hlsl"
            #include "Include/Shadows.hlsl"
            #include "Include/Placement.hlsl"
            #include "Library/Ground.hlsl"

            float4 _BH_TreeFade;    // xy: distances over which painted forest replaces trees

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
                float away = length(ray);
                BHSurface s = BHGround(world, smoothstep(_BH_TreeFade.x, _BH_TreeFade.y, away));
                float3 color = BHLit(s, ray / away, BHSunlight(i.position, float3(0.0, 1.0, 0.0)), BHAmbient(s.normal));
                return float4(BHApplyHaze(color, i.position), 1.0);
            }
            ENDHLSL
        }
    }
}
