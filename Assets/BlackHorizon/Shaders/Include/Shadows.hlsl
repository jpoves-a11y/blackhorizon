#ifndef BH_SHADOWS_INCLUDED
#define BH_SHADOWS_INCLUDED

#include "../Library/Clouds.hlsl"

// Two shadow maps of our own: a sharp one around the aircraft and a wide one for buildings and trees around the camera.
TEXTURE2D_SHADOW(_BH_ShadowNear);
TEXTURE2D_SHADOW(_BH_ShadowWide);
SAMPLER_CMP(sampler_LinearClampCompare);
float4x4 _BH_ShadowNearMatrix;
float4x4 _BH_ShadowWideMatrix;
float4 _BH_ShadowInfo;      // size of a texel (near, wide); metres off the surface at which the near map is read, 0 without one; 1 with a wide map

#define BH_SOFT_SHADOW(map, p, texel) \
    float sum = 0.0; \
    [unroll] for (int y = -1; y <= 1; y++) \
    [unroll] for (int x = -1; x <= 1; x++) \
        sum += SAMPLE_TEXTURE2D_SHADOW(map, sampler_LinearClampCompare, float3(p.xy + float2(float(x), float(y)) * (texel * 1.1), p.z)); \
    return sum / 9.0;

float BHSoftNear(float3 p) { BH_SOFT_SHADOW(_BH_ShadowNear, p, _BH_ShadowInfo.x) }
float BHSoftWide(float3 p) { BH_SOFT_SHADOW(_BH_ShadowWide, p, _BH_ShadowInfo.y) }

// Share of direct light that arrives, 0 behind an aircraft, a building or a tree.
float BHCastShadow(float3 position, float3 normal)
{
    float light = 1.0;
    float3 a = mul(_BH_ShadowNearMatrix, float4(position + normal * _BH_ShadowInfo.z, 1.0)).xyz;
    float3 b = mul(_BH_ShadowWideMatrix, float4(position + normal * 0.35, 1.0)).xyz;
    bool near = _BH_ShadowInfo.z > 0.0 && all(a > float3(0.01, 0.01, 0.0)) && all(a < float3(0.99, 0.99, 1.0));
    bool wide = _BH_ShadowInfo.w > 0.5 && all(b > float3(0.0, 0.0, 0.0)) && all(b < float3(1.0, 1.0, 1.0));
    UNITY_BRANCH
    if (near)
    {
        light = BHSoftNear(a);
    }
    else if (wide)
    {
        float edge = smoothstep(0.42, 0.5, max(abs(b.x - 0.5), abs(b.y - 0.5)));
        light = lerp(BHSoftWide(b), 1.0, edge);
    }

    return light;
}

float BHSunlight(float3 position, float3 normal) { return BHCastShadow(position, normal) * BHCloudShadow(position); }

#endif
