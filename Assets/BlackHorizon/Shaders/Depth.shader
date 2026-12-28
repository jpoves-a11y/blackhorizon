// Depth only, for the shadow maps: the rigged aircraft, everything that stands around, and trees.
Shader "Hidden/BlackHorizon/Depth"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ColorMask 0

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/View.hlsl"
        #include "Include/Placement.hlsl"
        #include "Include/Trees.hlsl"

        void Fragment() { }
        ENDHLSL

        Pass
        {
            Name "Rigged"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Vertex(float3 vertex : POSITION, float3 parts : TEXCOORD1) : SV_Position
            {
                float3 fromEye, normal;
                BHPose(vertex, float3(0.0, 1.0, 0.0), parts, fromEye, normal);
                return BHSeenToClip(fromEye);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Placed"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Vertex(float3 vertex : POSITION, uint instance : SV_InstanceID) : SV_Position
            {
                BHPlace place = _BH_Places[BHInstance(instance)];
                return BHToClip(BHTurn(vertex * place.position.w, place.turn.xy) + place.position.xyz + _BH_At.xyz);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Trees"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Vertex(float3 vertex : POSITION, uint instance : SV_InstanceID) : SV_Position
            {
                BHTree tree = BHReadTree(instance);
                return BHToClip(BHTurn(vertex * tree.size, tree.turn) + tree.root);
            }
            ENDHLSL
        }
    }
}
