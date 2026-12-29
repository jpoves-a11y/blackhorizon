// Smoke, spray, dust and fire (pass 0) and ribbons of vapour or smoke (pass 1) of Effects/EffectsDirector.cs.
Shader "Hidden/BlackHorizon/Trails"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZTest Always
        ZWrite Off
        Blend One OneMinusSrcAlpha

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/View.hlsl"
        #include "Include/Corners.hlsl"
        #include "Library/Effects.hlsl"
        ENDHLSL

        Pass
        {
            Name "Puffs"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            struct Puff
            {
                float4 place;       // render space, radius
                float4 look;        // turn, heat, opacity, shade
            };

            StructuredBuffer<Puff> _BH_Puffs;

            struct Varyings
            {
                float4 positionCS : SV_Position;
                float2 corner : TEXCOORD0;
                nointerpolation float4 look : TEXCOORD1;
                float3 position : TEXCOORD2;
            };

            Varyings Vertex(uint id : SV_VertexID, uint instance : SV_InstanceID)
            {
                Puff puff = _BH_Puffs[instance];
                Varyings o;
                o.corner = BHCorner(id);
                o.look = puff.look;
                o.position = puff.place.xyz + (_BH_Right.xyz * o.corner.x + _BH_Up.xyz * o.corner.y) * puff.place.w;
                o.positionCS = BHToClip(o.position);
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                // Ends softly at a surface instead of being cut by it.
                float gap = BHMetresAhead(BHSceneDepth(i.positionCS.xy)) - dot(i.position - _BH_Eye.xyz, _BH_Forward.xyz);
                clip(gap);
                float4 c = BHPuff(i.corner, i.look.x, i.look.y, i.look.z, i.look.w, i.position, _BH_Right.xyz, _BH_Up.xyz, BHCloudShadow(i.position));
                c.a *= saturate(gap / 1.6);
                return float4(c.rgb * c.a, c.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Ribbons"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            struct Knot
            {
                float3 position;
                float3 look;        // -1..1 across, opacity, 0 black smoke to 1 vapour
            };

            StructuredBuffer<Knot> _BH_Knots;
            float4 _BH_At;          // w: first knot of the ribbon

            struct Varyings
            {
                float4 positionCS : SV_Position;
                float3 look : TEXCOORD0;
                float3 position : TEXCOORD1;
            };

            // A strip taken apart into triangles: each vertex starts one that uses the next two as well.
            Varyings Vertex(uint id : SV_VertexID)
            {
                Knot knot = _BH_Knots[uint(_BH_At.w + 0.5) + id / 3 + id % 3];
                Varyings o;
                o.position = knot.position;
                o.look = knot.look;
                o.positionCS = BHToClip(o.position);
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                BHHideBehindScene(i.positionCS);
                float4 c = BHRibbon(i.look.x, i.look.y, i.look.z, i.position, BHCloudShadow(i.position));
                return float4(c.rgb * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
