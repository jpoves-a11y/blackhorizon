#ifndef BH_SURFACE_INCLUDED
#define BH_SURFACE_INCLUDED

#include "Atmosphere.hlsl"

// Light from above, from the sides and reflected by the ground.
float3 BHAmbient(float3 normal)
{
    float up = normal.y * 0.5 + 0.5;
    float3 side = _BH_Horizon.rgb * 0.36 + _BH_AmbientSky.rgb * 0.36 + _BH_AmbientGround.rgb * 0.36;
    return lerp(lerp(_BH_AmbientGround.rgb, side, saturate(up * 2.0)), _BH_AmbientSky.rgb, saturate(up * 2.0 - 1.0));
}

// The surroundings as a mirror sees them, blurred by roughness.
float3 BHSurroundings(float3 dir, float roughness)
{
    float soft = 0.04 + 0.55 * roughness;
    float3 above = BHSkyColor(normalize(float3(dir.x, max(dir.y, 0.0) + 0.12 * roughness, dir.z)));
    above = lerp(above, BHAmbient(float3(0.0, 1.0, 0.0)), roughness * roughness * 0.8);
    float3 below = lerp(_BH_AmbientGround.rgb * 1.1, _BH_Horizon.rgb * 0.5, exp(dir.y * 7.0) * step(dir.y, 0.0));
    return lerp(below, above, smoothstep(-soft, soft, dir.y));
}

// Fit of the split-sum environment term for GGX.
float2 BHEnvironmentTerm(float roughness, float cosine)
{
    float4 r = roughness * float4(-1.0, -0.0275, -0.572, 0.022) + float4(1.0, 0.0425, 1.04, -0.04);
    float a = min(r.x * r.x, exp2(-9.28 * cosine)) * r.x + r.y;
    return float2(-1.04, 1.04) * a + r.zw;
}

float3 BHSpecular(float3 normal, float3 view, float3 toLight, float roughness, float3 mirror)
{
    float3 h = normalize(toLight + view);
    float nh = saturate(dot(normal, h)), nl = saturate(dot(normal, toLight));
    float nv = max(dot(normal, view), 0.02), vh = saturate(dot(view, h));
    float a = max(roughness * roughness, 0.0025), a2 = a * a;
    float d = a2 / max(BHSquare(nh * nh * (a2 - 1.0) + 1.0), 1e-7);
    float visibility = 0.25 / max(lerp(2.0 * nl * nv, nl + nv, a), 1e-3) * 2.0;
    float f = BHSquare(BHSquare(1.0 - vh)) * (1.0 - vh);
    return (mirror + (1.0 - mirror) * f) * min(d * visibility, 400.0);
}

// Soot and burnt paint, from 0 as painted to 1 black. `on` is any place that stays the same on the surface.
BHSurface BHScorched(BHSurface s, float burnt, float2 on)
{
    if (burnt > 0.0)
    {
        float patches = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, on * 4.0, 1.0).b;
        float black = smoothstep(0.0, 0.7, burnt * 1.7 - patches);
        s.albedo = lerp(s.albedo, float3(0.017, 0.016, 0.015), black * 0.96);
        s.metal *= 1.0 - black;
        s.smoothness = lerp(s.smoothness, 0.10, black);
        s.emission *= 1.0 - black;
    }

    return s;
}

// Where the aircraft has been hit: right, up and forward of its centre and how far the burnt skin reaches, metres. See Effects/AirframeWounds.cs.
uniform float4 _BH_Wounds[8];

// Burnt skin with soot that the wind has drawn backwards, bare metal around it and holes in the middle. `on` is the place on the aircraft
// as it was built.
BHSurface BHWounded(BHSurface s, float3 on)
{
    float soot = 0.0, deep = 0.0;
    for (int i = 0; i < 8; i++)
    {
        float4 wound = _BH_Wounds[i];
        float reach = max(wound.w, 0.001);
        float3 away = (on - wound.xyz) / reach;
        soot = max(soot, 1.0 - length(float3(away.x, away.y, away.z * (away.z < 0.0 ? 0.38 : 1.2))));
        deep = max(deep, 1.0 - 1.5 * length(away));
    }

    if (soot > 0.0)
    {
        float2 spread = float2(on.x + 0.6 * on.y, on.z);
        float blots = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, spread * 0.21, 0.0).r;
        float cells = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, spread * 0.17, 0.0).b;
        float brown = smoothstep(0.0, 0.40, soot * 1.7 - 0.55 * blots), black = smoothstep(0.12, 0.62, soot * 1.7 - 0.60 * blots - 0.15 * cells);
        float torn = deep * 0.42 + 0.80 * (1.0 - cells), hole = smoothstep(0.86, 0.89, torn);
        float bare = smoothstep(0.80, 0.86, torn) * (1.0 - hole) * step(0.05, deep);
        s.albedo = lerp(lerp(s.albedo, s.albedo * float3(0.42, 0.34, 0.28), brown), float3(0.020, 0.018, 0.017), black * 0.95);
        s.albedo = lerp(lerp(s.albedo, float3(0.26, 0.24, 0.23), bare), float3(0.003, 0.003, 0.003), hole);
        s.metal = lerp(s.metal * (1.0 - black), 0.9, bare) * (1.0 - hole);
        s.smoothness = lerp(lerp(s.smoothness, 0.10, max(black, 0.6 * brown)), 0.40, bare) * (1.0 - 0.9 * hole);
        s.occlusion *= 1.0 - 0.9 * hole;
        s.emission *= 1.0 - max(black, hole);
    }

    return s;
}

// Physically based shading. `shadow` is the share of direct light that arrives; `mirrored` what the surface reflects.
float3 BHLit(BHSurface s, float3 view, float shadow, float3 mirrored)
{
    float roughness = clamp(1.0 - s.smoothness, 0.04, 1.0);
    float3 mirror = lerp(float3(0.04, 0.04, 0.04), s.albedo, s.metal);
    float3 matte = s.albedo * (1.0 - s.metal);
    float nl = saturate(dot(s.normal, _BH_LightDir.xyz));
    float nv = saturate(dot(s.normal, view));
    float3 color = matte * BHAmbient(s.normal) * s.occlusion;
    color += (matte + BHSpecular(s.normal, view, _BH_LightDir.xyz, roughness, mirror)) * _BH_LightColor.rgb * (nl * shadow);
    float2 split = BHEnvironmentTerm(roughness, nv);
    // Creases do not mirror the open sky.
    float open = saturate(BHSquare(nv + s.occlusion) - 1.0 + s.occlusion);
    color += mirrored * (mirror * split.x + split.y) * open;
    return color + s.emission;
}

float3 BHLitBySky(BHSurface s, float3 view, float shadow)
{
    return BHLit(s, view, shadow, BHSurroundings(reflect(-view, s.normal), 1.0 - s.smoothness));
}

// Thin transparent leaves: light passes through and wraps around.
float3 BHFoliage(float3 albedo, float3 normal, float3 view, float occlusion, float shadow)
{
    float wrap = saturate((dot(normal, _BH_LightDir.xyz) + 0.45) / 1.45);
    float behind = BHSquare(saturate(-dot(view, _BH_LightDir.xyz))) * 0.55;
    float3 direct = _BH_LightColor.rgb * shadow * (wrap + behind * float3(0.9, 1.0, 0.35));
    return albedo * (direct * (0.35 + 0.65 * occlusion) + BHAmbient(normal) * occlusion);
}

// Breaks a smooth crown up into clusters of leaves. `on` is the place on the tree in metres. xyz nudges the normal, w is
// 1 on a cluster and 0 in the gaps between them.
float4 BHLeaves(float3 on, float3 normal)
{
    float3 share = abs(normal);
    share = share / (share.x + share.y + share.z);
    float4 n = BHNoise(on.zy, 11.0) * share.x + BHNoise(on.xz, 11.0) * share.y + BHNoise(on.xy, 11.0) * share.z;
    return float4((n.r - 0.5) * 1.1, (0.5 - n.b) * 0.9, (n.g - 0.5) * 1.1, 1.0 - smoothstep(0.30, 0.95, n.b));
}

// Curved acrylic: hardly visible except where it mirrors the sky or the sun. Alpha is what it hides.
float4 BHGlass(float3 normal, float3 view, float shadow)
{
    float3 n = dot(normal, view) < 0.0 ? -normal : normal;
    float grazing = 1.0 - saturate(dot(n, view));
    float f = 0.045 + 0.955 * BHSquare(BHSquare(grazing)) * grazing;
    float3 color = BHSurroundings(reflect(-view, n), 0.03) * f;
    float3 mirror = float3(0.05, 0.05, 0.05);
    color += BHSpecular(n, view, _BH_LightDir.xyz, 0.07, mirror) * _BH_LightColor.rgb * (saturate(dot(n, _BH_LightDir.xyz)) * shadow);
    float tint = 0.10 + 0.25 * grazing * grazing;
    return float4(color, saturate(tint + f));
}

#endif
