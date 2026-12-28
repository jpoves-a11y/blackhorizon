// From light to picture: clouds and light shafts at low resolution, their composition with the scene, glare, tone and
// colour. The order of the passes is that of PicturePass in Game/Rendering/ShaderPasses.cs.
Shader "Hidden/BlackHorizon/Frame"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZTest Always
        ZWrite Off

        HLSLINCLUDE
        #pragma target 4.5
        #pragma editor_sync_compilation
        #include "Include/Fullscreen.hlsl"
        #include "Library/Common.hlsl"

        Screen Vertex(uint id : SV_VertexID) { return BHWholeScreen(id, UNITY_NEAR_CLIP_VALUE); }
        ENDHLSL

        Pass
        {
            // For graphics chips that cannot resolve a multisampled depth buffer by themselves.
            Name "Resolve Depth"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            Texture2DMS<float> _BH_DepthSamples;
            float Fragment(Screen i) : SV_Target { return _BH_DepthSamples.Load(int2(i.positionCS.xy), 0); }
            ENDHLSL
        }

        Pass
        {
            Name "Clouds And Light Shafts"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Library/Clouds.hlsl"

            float4 _BH_Steps;       // cloud steps, shaft steps, frame number

            float4 Fragment(Screen i) : SV_Target
            {
                float3 ray = BHPixelRay(i.uv);
                float stretch = length(ray);
                float ahead = BHMetresAhead(SAMPLE_TEXTURE2D_LOD(_BH_Depth, sampler_PointClamp, i.uv, 0.0).r);
                float jitter = frac(SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, i.positionCS.xy / 512.0, 0.0).a + _BH_Steps.z * 0.618034);
                float3 dir = ray / stretch;
                float limit = ahead * stretch;
                float4 cloud = BHMarchClouds(dir, limit, jitter, int(_BH_Steps.x));
                float3 shafts = BHSunShafts(dir, min(limit, 90000.0), jitter, int(_BH_Steps.y));
                return float4(cloud.rgb + shafts * lerp(1.0, cloud.a, 0.6), cloud.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Composition"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            TEXTURE2D(_BH_Scene);
            TEXTURE2D(_BH_Volume);
            float4 _BH_VolumeSize;
            float4 _BH_Heat;        // axis of the hot jet on the screen
            float4 _BH_HeatShape;   // strength, half width at both ends, distance

            float Metres(float2 uv) { return BHMetresAhead(SAMPLE_TEXTURE2D_LOD(_BH_Depth, sampler_PointClamp, uv, 0.0).r) + 0.1; }

            // Hot exhaust bends the light of what lies behind it.
            float2 Shimmer(float2 uv)
            {
                if (_BH_HeatShape.x <= 0.0)
                {
                    return uv;
                }

                float wide = _BH_Target.x * _BH_Target.w;
                float2 axis = (_BH_Heat.zw - _BH_Heat.xy) * float2(wide, 1.0), p = (uv - _BH_Heat.xy) * float2(wide, 1.0);
                float along = saturate(dot(p, axis) / max(dot(axis, axis), 1e-6)), radius = lerp(_BH_HeatShape.y, _BH_HeatShape.z, along);
                float inside = smoothstep(radius, 0.0, length(p - axis * along)) * (1.0 - along) * smoothstep(0.0, 0.08, along);
                if (inside <= 0.0 || Metres(uv) < _BH_HeatShape.w)
                {
                    return uv;
                }

                float2 at = uv * float2(wide, 1.0) * 1.3 / max(_BH_HeatShape.z, 0.02) * 0.05 + float2(0.0, _BH_Origin.w * 0.9);
                float4 a = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, at, 0.0);
                return uv + (a.rb - 0.5) * (inside * radius * 0.22 * _BH_HeatShape.x);
            }

            float4 Fragment(Screen i) : SV_Target
            {
                // The volume is drawn at low resolution. Of the four nearest samples, those at a similar depth count most.
                float2 at = i.uv * _BH_VolumeSize.xy - 0.5, corner = floor(at), part = at - corner;
                float here = Metres(i.uv), total = 0.0;
                float4 sum = float4(0.0, 0.0, 0.0, 0.0);
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float2 o = float2(float(k & 1), float(k >> 1)), uv = (corner + o + 0.5) * _BH_VolumeSize.zw;
                    float apart = abs(log2(Metres(uv) / here));
                    float w = (lerp(1.0 - part.x, part.x, o.x) * lerp(1.0 - part.y, part.y, o.y) + 0.02) / (0.02 + apart);
                    sum += SAMPLE_TEXTURE2D_LOD(_BH_Volume, sampler_PointClamp, uv, 0.0) * w;
                    total += w;
                }

                float4 v = sum / total;
                return float4(SAMPLE_TEXTURE2D_LOD(_BH_Scene, sampler_LinearClamp, Shimmer(i.uv), 0.0).rgb * v.a + v.rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Glare Down"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Library/Grade.hlsl"

            TEXTURE2D(_BH_Source);
            float4 _BH_Step;        // size of a texel, 1 for the first pass, exposure

            float3 Pick(float2 uv, float2 o)
            {
                float3 c = SAMPLE_TEXTURE2D_LOD(_BH_Source, sampler_LinearClamp, uv + o * _BH_Step.xy, 0.0).rgb;
                return _BH_Step.z > 0.5 ? BHBloomSource(c, _BH_Step.w) : c;
            }

            float4 Fragment(Screen i) : SV_Target
            {
                float2 uv = i.uv;
                float3 c = Pick(uv, float2(0.0, 0.0)) * 0.125;
                c += (Pick(uv, float2(-1.0, -1.0)) + Pick(uv, float2(1.0, -1.0)) + Pick(uv, float2(-1.0, 1.0)) + Pick(uv, float2(1.0, 1.0))) * 0.125;
                c += (Pick(uv, float2(-2.0, 0.0)) + Pick(uv, float2(2.0, 0.0)) + Pick(uv, float2(0.0, -2.0)) + Pick(uv, float2(0.0, 2.0))) * 0.0625;
                c += (Pick(uv, float2(-2.0, -2.0)) + Pick(uv, float2(2.0, -2.0)) + Pick(uv, float2(-2.0, 2.0)) + Pick(uv, float2(2.0, 2.0))) * 0.03125;
                return float4(c, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Glare Up"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            TEXTURE2D(_BH_Source);
            float4 _BH_Step;        // size of a texel, share handed on

            float3 Pick(float2 uv, float x, float y) { return SAMPLE_TEXTURE2D_LOD(_BH_Source, sampler_LinearClamp, uv + float2(x, y) * _BH_Step.xy, 0.0).rgb; }

            float4 Fragment(Screen i) : SV_Target
            {
                float2 uv = i.uv;
                float3 c = Pick(uv, 0.0, 0.0) * 4.0;
                c += (Pick(uv, 1.0, 0.0) + Pick(uv, -1.0, 0.0) + Pick(uv, 0.0, 1.0) + Pick(uv, 0.0, -1.0)) * 2.0;
                c += Pick(uv, 1.0, 1.0) + Pick(uv, -1.0, 1.0) + Pick(uv, 1.0, -1.0) + Pick(uv, -1.0, -1.0);
                return float4(c * (_BH_Step.z / 16.0), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Tone And Colour"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Library/Grade.hlsl"

            TEXTURE2D(_BH_Scene);
            TEXTURE2D(_BH_Bloom);
            float4 _BH_Out;         // xy: scale and offset that turn the picture the way the target stores it, z 1 when it converts to sRGB by itself

            float3 Pick(float2 uv, float x, float y) { return SAMPLE_TEXTURE2D_LOD(_BH_Scene, sampler_LinearClamp, uv + float2(x, y) * _BH_Target.zw, 0.0).rgb; }

            float4 Fragment(Screen i) : SV_Target
            {
                float2 uv = float2(i.uv.x, i.uv.y * _BH_Out.x + _BH_Out.y);
                float3 c = Pick(uv, 0.0, 0.0);
                // A light sharpening, limited to the range of the neighbours, makes up for the lower resolution.
                float3 n = Pick(uv, 0.0, 1.0), s = Pick(uv, 0.0, -1.0), e = Pick(uv, 1.0, 0.0), w = Pick(uv, -1.0, 0.0);
                c = clamp(c * 1.6 - (n + s + e + w) * 0.15, min(c, min(min(n, s), min(e, w))), max(c, max(max(n, s), max(e, w))));
                float3 color = BHToScreen(BHGrade(c, SAMPLE_TEXTURE2D_LOD(_BH_Bloom, sampler_LinearClamp, uv, 0.0).rgb, uv));
                color += (SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, i.positionCS.xy / 512.0, 0.0).a - 0.5) / 255.0;
                return float4(_BH_Out.z > 0.5 ? BHFromScreen(color) : color, 1.0);
            }
            ENDHLSL
        }
    }
}
