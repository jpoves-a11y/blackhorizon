// Trees of World/Scenery.cs. A tree is four numbers, place and seed; size, turn and tint follow from the seed.
Shader "Hidden/BlackHorizon/Trees"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Trees"
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Include/View.hlsl"
            #include "Include/Shadows.hlsl"
            #include "Include/Placement.hlsl"
            #include "Include/Trees.hlsl"
            #include "Library/Surface.hlsl"

            struct Attributes
            {
                float3 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;       // a: 0 at the trunk, more towards the tips
            };

            struct Varyings
            {
                float4 positionCS : SV_Position;
                float3 position : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 color : TEXCOORD2;
                float3 on : TEXCOORD3;
            };

            Varyings Vertex(Attributes v, uint instance : SV_InstanceID)
            {
                BHTree tree = BHReadTree(instance);
                float seed = tree.seed;
                float grow = 1.0 - smoothstep(_BH_Tree.z, _BH_Tree.w, distance(tree.root, _BH_Eye.xyz));
                float3 q = v.vertex * tree.size * float3(1.0, grow, 1.0);
                float sway = v.color.a * sin(_BH_Origin.w * (1.3 + seed) + tree.root.x * 0.13 + tree.root.z * 0.11) * 0.012 * tree.size.y;
                Varyings o;
                float3 at = BHTurn(q, tree.turn) + float3(sway * _BH_Drift.z, 0.0, sway * _BH_Drift.w);
                o.position = at + tree.root;
                o.normal = BHTurn(v.normal, tree.turn);
                o.on = at + seed * 90.0;
                float3 tint = lerp(float3(1.12, 1.0, 0.72), float3(0.78, 0.94, 0.96), frac(seed * 3.7)) * (0.62 + 0.38 * frac(seed * 11.9));
                o.color = float4(v.color.rgb * tint, v.color.a);
                o.positionCS = grow <= 0.0 ? BHNowhere() : BHToClip(o.position);
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                BHCutAtMirror(i.position.y);
                float3 normal = normalize(i.normal), view = normalize(_BH_Eye.xyz - i.position);
                float4 leaves = BHLeaves(i.on, normal);
                float leaf = step(0.15, i.color.a);
                // Ragged rim, dark gaps, clusters that catch the light differently.
                clip(leaf > 0.5 ? leaves.w - 0.62 + 1.5 * abs(dot(normal, view)) : 1.0);
                normal = normalize(normal + leaves.xyz * leaf);
                float3 color = BHFoliage(i.color.rgb * lerp(1.0, 0.42 + 0.86 * leaves.w, leaf), normal, view,
                    0.55 + 0.45 * saturate(normal.y * 0.5 + 0.5), BHSunlight(i.position, normal));
                return float4(BHApplyHaze(color, i.position), 1.0);
            }
            ENDHLSL
        }
    }
}
