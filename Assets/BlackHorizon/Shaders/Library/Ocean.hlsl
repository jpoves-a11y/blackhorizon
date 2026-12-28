#ifndef BH_OCEAN_INCLUDED
#define BH_OCEAN_INCLUDED

#include "Clouds.hlsl"
#include "Surface.hlsl"

TEXTURE2D(_BH_WaterNormal);
SAMPLER(sampler_BH_WaterNormal);
TEXTURE2D(_BH_Reflection);
SAMPLER(sampler_BH_Reflection);

uniform float4 _BH_Sea;            // x steepness of the waves, y white caps 0..1, z share of the reflection image, 0 mirrors the plain sky

#define BH_SEA_EDGE 86000.0

// Four long waves for the mesh near the camera: height in y, sideways motion in xz.
float3 BHSwell(float2 world, float distance)
{
    float t = _BH_Origin.w, size = _BH_Sea.x * (1.0 - smoothstep(250.0, 1400.0, distance));
    float2 wind = _BH_Drift.zw, across = float2(-wind.y, wind.x);
    float a = dot(world, wind * 0.95 + across * 0.31) * 0.105 - t * 1.01;
    float b = dot(world, wind * 0.80 - across * 0.60) * 0.163 - t * 1.26;
    float c = dot(world, wind * 0.99 + across * 0.10) * 0.260 - t * 1.60;
    float d = dot(world, wind * 0.55 + across * 0.83) * 0.071 - t * 0.83;
    float height = 0.42 * sin(a) + 0.24 * sin(b) + 0.13 * sin(c) + 0.50 * sin(d);
    float push = 0.30 * cos(a) + 0.20 * cos(b) + 0.12 * cos(c);
    return float3(-wind.x * push, height, -wind.y * push) * size;
}

// Slope of the surface in the direction of the wind (x) and across it (y).
float3 BHRipples(float2 along, float t)
{
    float3 fine = SAMPLE_TEXTURE2D(_BH_WaterNormal, sampler_BH_WaterNormal, along / 21.0 - float2(t * 0.052, t * 0.006)).rgb;
    float3 middle = SAMPLE_TEXTURE2D(_BH_WaterNormal, sampler_BH_WaterNormal, along.yx / float2(-104.0, 104.0) - float2(t * 0.004, t * -0.021)).rgb;
    float3 swell = SAMPLE_TEXTURE2D(_BH_WaterNormal, sampler_BH_WaterNormal, along / 690.0 - float2(t * 0.0065, 0.0)).rgb;
    float2 a = fine.rg - 0.5, b = middle.gr - 0.5, c = swell.rg - 0.5;
    float2 slope = a * 0.85 + float2(b.x, -b.y) * 0.75 + c * 0.55;
    return float3(slope, middle.b * 0.55 + swell.b * 0.45);
}

// Colour and opacity of the sea. `depth` is metres of water, `screen` the place of this pixel in the reflection image.
float4 BHOcean(float3 position, float2 screen, float depth, float shadow)
{
    float3 ray = _BH_Eye.xyz - position;
    float distance = length(ray);
    float3 view = ray / max(distance, 1e-3);
    float2 world = position.xz + _BH_Origin.xz;
    float2 wind = _BH_Drift.zw, across = float2(-wind.y, wind.x);
    float2 along = float2(dot(world, wind), dot(world, across));
    float t = _BH_Origin.w;
    float3 ripples = BHRipples(along, t);
    float shallow = exp(-max(depth, 0.0) * 0.5);
    float gusts = BHNoise(world - wind * (t * 6.0), 1900.0).r;
    float2 slope = ripples.xy * (_BH_Sea.x * (0.75 + 0.6 * gusts) * (1.0 - 0.55 * shallow));
    float3 normal = normalize(float3(-(wind.x * slope.x + across.x * slope.y), 1.0, -(wind.y * slope.x + across.y * slope.y)));

    // Waves too small for a pixel still blur the mirror image.
    float lost = saturate(log2(1.0 + distance / 70.0) * 0.115);
    float roughness = lerp(0.055, 0.30, lost) * (0.72 + 0.5 * _BH_Sea.x);
    float facing = saturate(dot(normal, view));
    float fresnel = 0.02 + 0.98 * pow(max(1.0 - facing, 0.0), 5.0 * exp(-2.0 * roughness)) / (1.0 + 18.0 * roughness * sqrt(roughness));

    float3 mirrorDir = reflect(-view, normal);
    mirrorDir.y = abs(mirrorDir.y) + 0.02;
    float3 mirrored = BHSkyColor(normalize(mirrorDir));
    if (_BH_Sea.z > 0.0)
    {
        float2 shift = float2(normal.x, normal.z) * float2(0.22, 0.30);
        float2 at = clamp(screen + float2(shift.x, -abs(shift.y)) * (0.35 + 0.65 * saturate(60.0 / distance)), 0.002, 0.998);
        // The image has mipmaps: rough water sees a blurred copy.
        mirrored = lerp(mirrored, SAMPLE_TEXTURE2D_LOD(_BH_Reflection, sampler_BH_Reflection, at, 0.6 + 9.0 * roughness).rgb, _BH_Sea.z);
    }

    float3 light = _BH_LightColor.rgb * (saturate(_BH_LightDir.y) * shadow);
    float3 inside = lerp(float3(0.040, 0.165, 0.160), float3(0.0055, 0.0265, 0.0440), 1.0 - exp(-max(depth, 0.0) * 0.23));
    // Light shines through the crests when the sun is behind them.
    float crest = saturate(ripples.z * 2.2 - 1.0) * BHSquare(BHSquare(saturate(-dot(view.xz, _BH_LightDir.xz)))) * _BH_Sea.x;
    float3 color = inside * (_BH_AmbientSky.rgb * 1.1 + light * 0.75) + float3(0.012, 0.060, 0.052) * _BH_LightColor.rgb * (crest * shadow);
    color = lerp(color, mirrored, fresnel);
    float3 glint = BHSpecular(normal, view, _BH_LightDir.xyz, max(roughness, 0.09), float3(0.02, 0.02, 0.02));
    color += min(glint, float3(26.0, 26.0, 26.0)) * _BH_LightColor.rgb * (saturate(dot(normal, _BH_LightDir.xyz)) * shadow);

    // Surf runs up the beach; white caps ride on the crests.
    float cells = BHNoise(world - wind * (t * 0.7), 37.0).b;
    float veins = BHNoise(world + wind * (t * 0.5), 13.0).b;
    float near = smoothstep(3.6, 0.2, depth);
    float run = sin(depth * 2.6 + t * 0.75 + cells * 3.0) * 0.5 + 0.5;
    float foam = near * smoothstep(0.72, 1.05, run * 0.55 + veins * 0.75 + near * 0.18);
    float caps = _BH_Sea.y * smoothstep(0.80, 0.97, ripples.z * 0.70 + cells * 0.45 + gusts * 0.12);
    foam = saturate(foam + caps * smoothstep(0.25, 0.6, veins) * (1.0 - 0.6 * lost));
    color = lerp(color, (_BH_AmbientSky.rgb * 0.95 + light * 0.62) * 0.80, foam);

    float opacity = saturate(max(max(1.0 - exp(-max(depth, 0.0) * 1.15), fresnel), foam)) * smoothstep(-0.55, 0.05, depth);
    color = BHApplyHaze(color, position);
    // The disc of water ends far out; the last kilometres turn into horizon.
    float end = smoothstep(BH_SEA_EDGE * 0.55, BH_SEA_EDGE, distance);
    color = lerp(color, BHHazeColor(normalize(float3(-view.x, 0.0, -view.z))), end);
    return float4(color, opacity);
}

#endif
