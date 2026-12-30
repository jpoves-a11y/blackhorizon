// Metal, paint and cockpit of an aircraft. Pass 0 poses the bones of the rig, pass 1 draws parked aircraft by the dozen.
Shader "Hidden/BlackHorizon/Aircraft"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Back

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/View.hlsl"
        #include "Include/Shadows.hlsl"
        #include "Include/Placement.hlsl"
        #include "Library/Surface.hlsl"
        #include "Library/FieldLight.hlsl"

        TEXTURE2D(_BH_Base);
        SAMPLER(sampler_BH_Base);
        TEXTURE2D(_BH_Bump);
        SAMPLER(sampler_BH_Bump);
        TEXTURE2D(_BH_Mask);        // metal, occlusion, unused, smoothness
        SAMPLER(sampler_BH_Mask);
        TEXTURE2D(_BH_Lit);         // lamps, screens and edge light
        SAMPLER(sampler_BH_Lit);
        float4 _BH_Finish;          // x strength of the lit parts, y 1 inside the cockpit, z soot 0..1

        struct Varyings
        {
            float4 positionCS : SV_Position;
            float3 fromEye : TEXCOORD0;
            float3 normal : TEXCOORD1;
            float2 uv : TEXCOORD2;
            float3 built : TEXCOORD3;       // the same place on the aircraft as it was built: right, up, forward
        };

        float4 Fragment(Varyings i) : SV_Target
        {
            float3 position = i.fromEye + _BH_Eye.xyz;
            BHCutAtMirror(position.y);
            float4 mask = SAMPLE_TEXTURE2D(_BH_Mask, sampler_BH_Mask, i.uv);
            float3 bump = SAMPLE_TEXTURE2D(_BH_Bump, sampler_BH_Bump, i.uv).rgb * 2.0 - 1.0;
            float3 view = -normalize(i.fromEye), normal = normalize(i.normal);
            BHSurface s;
            s.albedo = SAMPLE_TEXTURE2D(_BH_Base, sampler_BH_Base, i.uv).rgb;
            s.metal = mask.r;
            s.occlusion = mask.g;
            s.smoothness = mask.a;
            s.normal = BHBumpedNormal(normal, i.fromEye, i.uv, bump);
            s.emission = SAMPLE_TEXTURE2D(_BH_Lit, sampler_BH_Lit, i.uv).rgb * _BH_Finish.x
                + s.albedo * BHFieldLight(position + float3(_BH_Origin.x, 0.0, _BH_Origin.z), normal);
            s = BHScorched(s, _BH_Finish.z, i.uv);
            if (_BH_Finish.y < 0.5)
            {
                s = BHWounded(s, i.built);
            }

            float3 mirrored = BHSurroundings(reflect(-view, s.normal), 1.0 - s.smoothness) * lerp(1.0, 0.25, _BH_Finish.y);
            float3 color = BHLit(s, view, BHSunlight(position, normal), mirrored);
            return float4(BHApplyHaze(color, position), 1.0);
        }
        ENDHLSL

        Pass
        {
            Name "Rigged"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            Varyings Vertex(float3 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float3 parts : TEXCOORD1)
            {
                Varyings o;
                BHPose(vertex, normal, parts, o.fromEye, o.normal);
                o.uv = uv;
                o.built = vertex;
                o.positionCS = BHSeenToClip(o.fromEye);
                return o;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Parked"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            Varyings Vertex(float3 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, uint instance : SV_InstanceID)
            {
                BHPlace place = _BH_Places[BHInstance(instance)];
                Varyings o;
                o.fromEye = BHTurn(vertex * place.position.w, place.turn.xy) + place.position.xyz + _BH_At.xyz - _BH_Eye.xyz;
                o.normal = BHTurn(normal, place.turn.xy);
                o.uv = uv;
                o.built = float3(1000.0, 0.0, 0.0);     // nobody has ever hit these
                o.positionCS = BHSeenToClip(o.fromEye);
                return o;
            }
            ENDHLSL
        }
    }
}
