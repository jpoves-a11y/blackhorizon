// Glowing exhaust and vapour, marched through a box fixed to the aircraft. Only the far faces of the box are drawn: one ray
// per pixel, also when the camera is inside.
Shader "Hidden/BlackHorizon/Volumes"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Front
        ZWrite Off
        Blend One OneMinusSrcAlpha

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/View.hlsl"
        #include "Include/Placement.hlsl"
        #include "Library/Effects.hlsl"

        float4 _BH_Low;             // corners of the box: right, up, forward; w of the first is the strength
        float4 _BH_High;

        struct Varyings
        {
            float4 positionCS : SV_Position;
            float3 position : TEXCOORD0;
        };

        Varyings Vertex(float3 vertex : POSITION)
        {
            Varyings o;
            o.position = BHFromBody(lerp(_BH_Low.xyz, _BH_High.xyz, vertex)) + _BH_At.xyz;
            o.positionCS = BHToClip(o.position);
            // The box may reach through the near plane.
            o.positionCS.z = min(o.positionCS.z, 0.9999 * o.positionCS.w);
            return o;
        }

        float Jitter(float4 positionCS) { return SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, positionCS.xy / 512.0, 0.0).a; }

        // Distance along a ray to the next solid surface.
        float Limit(float4 positionCS, float3 ray)
        {
            return BHMetresAhead(BHSceneDepth(positionCS.xy)) / max(dot(ray, _BH_Forward.xyz), 0.05);
        }
        ENDHLSL

        Pass
        {
            Name "Exhaust"
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.position - _BH_Eye.xyz);
                float3 from = BHToBody(_BH_Eye.xyz - _BH_At.xyz), dir = BHToBody(ray);
                return float4(BHPlume(from, dir, Limit(i.positionCS, ray), _BH_Low.w, Jitter(i.positionCS)), 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Wing Vapour"
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.position - _BH_Eye.xyz);
                float3 from = BHToBody(_BH_Eye.xyz - _BH_At.xyz), dir = BHToBody(ray);
                float4 c = BHWingVapour(from, dir, Limit(i.positionCS, ray), _BH_Low.w, Jitter(i.positionCS), BHCloudShadow(i.position));
                return float4(c.rgb * c.a, c.a);
            }
            ENDHLSL
        }

        Pass
        {
            // The mirror image is still being drawn, so its depth can only be tested, not read.
            Name "Exhaust In The Mirror"
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Fragment(Varyings i) : SV_Target
            {
                BHCutAtMirror(i.position.y);
                float3 ray = normalize(i.position - _BH_Eye.xyz);
                return float4(BHPlume(BHToBody(_BH_Eye.xyz - _BH_At.xyz), BHToBody(ray), 1e6, _BH_Low.w, Jitter(i.positionCS)), 0.0);
            }
            ENDHLSL
        }
    }
}
