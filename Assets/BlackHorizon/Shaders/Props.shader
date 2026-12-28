// Buildings and vehicles, all copies of a model in one draw call. Pass 1 is the cloth of the windsocks.
Shader "Hidden/BlackHorizon/Props"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/View.hlsl"
        #include "Include/Shadows.hlsl"
        #include "Include/Placement.hlsl"
        #include "Library/Surface.hlsl"
        #include "Library/FieldLight.hlsl"

        TEXTURE2D_ARRAY(_BH_WallColor);     // paint; alpha glows at night
        SAMPLER(sampler_BH_WallColor);
        TEXTURE2D_ARRAY(_BH_WallDetail);    // slope, occlusion, smoothness
        SAMPLER(sampler_BH_WallDetail);

        struct Attributes
        {
            float3 vertex : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            float4 color : COLOR;           // rgb tint, a which tile
        };

        struct Varyings
        {
            float4 positionCS : SV_Position;
            float3 position : TEXCOORD0;
            float3 normal : TEXCOORD1;
            float2 uv : TEXCOORD2;
            float4 color : TEXCOORD3;
        };

        Varyings Place(Attributes v, uint instance, bool cloth)
        {
            BHPlace place = _BH_Places[BHInstance(instance)];
            float3 q = v.vertex * place.position.w;
            if (cloth)
            {
                float droop = place.turn.z;
                q.x += sin(_BH_Origin.w * 7.0 + v.vertex.z * 2.2) * 0.05 * v.vertex.z;
                q = float3(q.x, q.y * cos(droop) - q.z * sin(droop), q.z * cos(droop) + q.y * sin(droop));
            }

            Varyings o;
            o.position = BHTurn(q, place.turn.xy) + place.position.xyz + _BH_At.xyz;
            o.normal = BHTurn(v.normal, place.turn.xy);
            o.uv = v.uv;
            o.color = v.color;
            o.positionCS = BHToClip(o.position);
            return o;
        }

        float4 Fragment(Varyings i) : SV_Target
        {
            BHCutAtMirror(i.position.y);
            float tile = floor(i.color.a * 15.0 + 0.5);
            float4 paint = SAMPLE_TEXTURE2D_ARRAY(_BH_WallColor, sampler_BH_WallColor, i.uv, tile);
            float4 detail = SAMPLE_TEXTURE2D_ARRAY(_BH_WallDetail, sampler_BH_WallDetail, i.uv, tile);
            float3 ray = _BH_Eye.xyz - i.position, normal = normalize(i.normal);
            float away = length(ray);
            BHSurface s;
            s.albedo = paint.rgb * i.color.rgb;
            float2 slope = (detail.rg * 2.0 - 1.0) * saturate(1.6 - away / 900.0);
            s.normal = BHBumpedNormal(normal, i.position, i.uv, float3(slope, 1.0));
            s.occlusion = detail.b * (0.55 + 0.45 * max(i.color.r, max(i.color.g, i.color.b)));
            s.metal = 0.0;
            s.smoothness = detail.a * 0.92;
            s.emission = paint.rgb * (paint.a * _BH_Air.z * 5.0) + s.albedo * BHFieldLight(i.position + float3(_BH_Origin.x, 0.0, _BH_Origin.z), normal);
            float3 color = BHLitBySky(s, ray / away, BHSunlight(i.position, normal));
            return float4(BHApplyHaze(color, i.position), 1.0);
        }
        ENDHLSL

        Pass
        {
            Name "Props"
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            Varyings Vertex(Attributes v, uint instance : SV_InstanceID) { return Place(v, instance, false); }
            ENDHLSL
        }

        Pass
        {
            Name "Cloth"
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            Varyings Vertex(Attributes v, uint instance : SV_InstanceID) { return Place(v, instance, true); }
            ENDHLSL
        }
    }
}
