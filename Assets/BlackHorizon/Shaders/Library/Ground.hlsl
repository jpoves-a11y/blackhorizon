#ifndef BH_GROUND_INCLUDED
#define BH_GROUND_INCLUDED

#include "Surface.hlsl"

TEXTURE2D(_BH_RegionShape);
SAMPLER(sampler_BH_RegionShape);
TEXTURE2D(_BH_RegionCover);
SAMPLER(sampler_BH_RegionCover);
TEXTURE2D_ARRAY(_BH_GroundColor);
SAMPLER(sampler_BH_GroundColor);
TEXTURE2D_ARRAY(_BH_GroundDetail);
SAMPLER(sampler_BH_GroundDetail);

// Slices of the ground arrays, in the order tools/art/ground_layers.py writes them.
#define BH_MEADOW 0.0
#define BH_FARMLAND 1.0
#define BH_WOODLAND 2.0
#define BH_ROCK 3.0
#define BH_BEACH 4.0
#define BH_UPLAND 5.0
#define BH_ASPHALT 6.0
#define BH_CONCRETE 7.0

#define BH_REGION_HALF 32768.0

// Metres one repeat of a layer covers.
float BHLayerSize(float layer)
{
    return layer < 0.5 ? 15.0 : layer < 1.5 ? 25.0 : layer < 2.5 ? 3.0 : layer < 3.5 ? 26.0 : layer < 4.5 ? 15.0
        : layer < 5.5 ? 80.0 : layer < 6.5 ? 18.0 : 5.0;
}

// Colour and relief of one layer. Explicit derivatives keep the choice of layer from leaving seams.
void BHSampleLayer(float layer, float3 world, float3 dx, float3 dy, float3 normal, out float3 color, out float3 relief)
{
    float scale = 1.0 / BHLayerSize(layer);
    bool side = layer > 2.5 && layer < 3.5 && normal.y < 0.72;
    bool east = abs(normal.x) > abs(normal.z);
    float2 uv = side ? (east ? world.zy : world.xy) : world.xz;
    float2 ux = side ? (east ? dx.zy : dx.xy) : dx.xz;
    float2 uy = side ? (east ? dy.zy : dy.xy) : dy.xz;
    color = SAMPLE_TEXTURE2D_ARRAY_GRAD(_BH_GroundColor, sampler_BH_GroundColor, uv * scale, layer, ux * scale, uy * scale).rgb;
    float3 bump = SAMPLE_TEXTURE2D_ARRAY_GRAD(_BH_GroundDetail, sampler_BH_GroundDetail, uv * scale, layer, ux * scale, uy * scale).rgb;
    float2 slope = bump.rg * 2.0 - 1.0;
    relief = side ? (east ? float3(0.0, slope.y, slope.x) : float3(slope.x, slope.y, 0.0)) : float3(slope.x, 0.0, slope.y);
}

float BHLayerRoughness(float layer)
{
    return layer < 5.5 ? 0.92 : layer < 6.5 ? 0.78 : 0.70;
}

float3 BHCropColor(float value)
{
    // Ripe grain, young green, stubble, clover, ploughed earth.
    float k = saturate((value - 0.2) * 1.25) * 5.0;
    float3 c = float3(0.185, 0.172, 0.066);
    c = lerp(c, float3(0.110, 0.158, 0.042), step(1.0, k));
    c = lerp(c, float3(0.265, 0.214, 0.092), step(2.0, k));
    c = lerp(c, float3(0.094, 0.126, 0.036), step(3.0, k));
    return lerp(c, float3(0.190, 0.148, 0.074), step(4.0, k));
}

float3 BHRegionNormal(float2 shape)
{
    float2 tilt = shape * 2.0 - 1.0;
    return normalize(float3(tilt.x, sqrt(max(1.0 - dot(tilt, tilt), 0.03)), tilt.y));
}

// The natural ground. `world` is east, up, north from the airfield; `far` 0..1 replaces trees by their colour from afar.
BHSurface BHGround(float3 world, float far)
{
    float2 at = (world.xz + BH_REGION_HALF) / (2.0 * BH_REGION_HALF);
    float4 shape = SAMPLE_TEXTURE2D(_BH_RegionShape, sampler_BH_RegionShape, at);
    float4 cover = SAMPLE_TEXTURE2D(_BH_RegionCover, sampler_BH_RegionCover, at);
    float4 broad = BHNoise(world.xz, 2300.0);
    float4 patches = BHNoise(world.xz, 290.0);
    float3 normal = BHRegionNormal(shape.rg);
    float3 dx = ddx(world), dy = ddy(world);

    float steep = 1.0 - normal.y;
    float rock = smoothstep(0.13, 0.25, steep + (patches.r - 0.5) * 0.09 + smoothstep(600.0, 1300.0, world.y) * 0.07);
    float high = smoothstep(150.0, 430.0, world.y + (broad.r - 0.5) * 170.0);
    float beach = (1.0 - smoothstep(1.8, 5.2, world.y + (patches.r - 0.5) * 2.4)) * (1.0 - rock);
    float crop = smoothstep(0.08, 0.18, cover.g) * (1.0 - rock);
    float open = (1.0 - rock) * (1.0 - beach);

    float share[6];
    share[0] = open * (1.0 - high) * (1.0 - crop) * (1.0 - cover.r);
    share[1] = open * crop * (1.0 - cover.r);
    share[2] = open * cover.r;
    share[3] = rock;
    share[4] = beach;
    share[5] = open * high * (1.0 - crop) * (1.0 - cover.r);

    // Only the two strongest layers are sampled.
    float first = -1.0, second = -1.0, a = 0.0, b = 0.0;
    for (int i = 0; i < 6; i++)
    {
        if (share[i] > first)
        {
            second = first;
            b = a;
            first = share[i];
            a = float(i);
        }
        else if (share[i] > second)
        {
            second = share[i];
            b = float(i);
        }
    }

    // Bending the pattern hides that it repeats. A blurred noise keeps the bends wide, so nothing swirls.
    float2 bend = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, world.xz / 410.0, 4.5).rb - 0.5;
    float3 bent = world + float3(bend.x, 0.0, bend.y) * 34.0;
    float3 colorA, colorB, reliefA, reliefB;
    BHSampleLayer(a, bent, dx, dy, normal, colorA, reliefA);
    BHSampleLayer(b, bent, dx, dy, normal, colorB, reliefB);
    float3 tint = lerp(float3(1.16, 1.04, 0.80), float3(0.84, 0.98, 1.02), broad.r) * (0.82 + 0.36 * patches.r);
    float3 field = BHCropColor(cover.g) * float3(3.94, 4.67, 8.62) * (0.88 + 0.24 * patches.r);
    colorA *= a < 0.5 || a > 4.5 ? tint : a < 1.5 ? field : float3(1.0, 1.0, 1.0);
    colorB *= b < 0.5 || b > 4.5 ? tint : b < 1.5 ? field : float3(1.0, 1.0, 1.0);
    float mixed = second / max(first + second, 1e-3);
    // Brighter grains of one layer show through the other first.
    float t = saturate((mixed - 0.5) * 2.6 + 0.5 + (BHLuminance(colorB) - BHLuminance(colorA)) * 1.2 - 0.25 * (1.0 - 2.0 * mixed));

    BHSurface s;
    s.albedo = lerp(colorA, colorB, t);
    float3 relief = lerp(reliefA, reliefB, t);

    // Crags keep their structure when the fine texture has blurred with distance.
    float crag = a > 2.5 && a < 3.5 ? 1.0 - t : b > 2.5 && b < 3.5 ? t : 0.0;
    if (crag > 0.05)
    {
        float3 largeColor, largeRelief;
        BHSampleLayer(BH_ROCK, world / 7.0, dx / 7.0, dy / 7.0, normal, largeColor, largeRelief);
        s.albedo *= lerp(float3(1.0, 1.0, 1.0), largeColor / float3(0.205, 0.195, 0.174), 0.75 * crag);
        relief += largeRelief * (1.1 * crag);
    }

    // From afar a wood is a dark, rough canopy.
    float canopy = cover.r * far * (1.0 - rock);
    float4 crowns = BHNoise(world.xz, 170.0);
    float3 leaves = lerp(float3(0.024, 0.045, 0.014), float3(0.046, 0.066, 0.019), broad.g) * (0.45 + 1.15 * crowns.b);
    s.albedo = lerp(s.albedo, leaves, canopy);

    float road = saturate((1.0 - cover.a) * 1.5) * (1.0 - beach);
    s.albedo = lerp(s.albedo, float3(0.235, 0.218, 0.190), road * 0.85);

    s.normal = normalize(normal + relief * (0.55 * (1.0 - canopy)) + float3(crowns.b - 0.5, 0.0, crowns.r - 0.5) * (0.9 * canopy));
    s.occlusion = shape.b * lerp(1.0, 0.55 + 0.45 * crowns.b, canopy);
    s.metal = 0.0;
    float wet = _BH_Air.w * (1.0 - 0.6 * canopy);
    s.smoothness = lerp(1.0 - lerp(BHLayerRoughness(a), BHLayerRoughness(b), t), 0.52, wet * 0.6);
    s.albedo *= 1.0 - 0.38 * wet;
    s.emission = float3(0.0, 0.0, 0.0);
    return s;
}

#endif
