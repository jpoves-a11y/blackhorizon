#ifndef BH_COMMON_INCLUDED
#define BH_COMMON_INCLUDED

// The files in this folder are compiled twice: as HLSL inside Unity and as GLSL ES 3.00 by the browser preview, which
// maps float3, lerp, SAMPLE_TEXTURE2D and so on to its own names. Keep to what both accept: no matrices, no implicit
// conversions, no vector constructors with a single argument, no static constants.
//
// Positions are "render space": east, up, north in metres from the render origin. "World" adds the origin back.

#define BH_PI 3.14159265

uniform float4 _BH_Origin;         // x east and z north of the render origin; w time in seconds
uniform float4 _BH_Eye;            // camera in render space
uniform float4 _BH_LightDir;       // towards the sun, or the moon at night
uniform float4 _BH_LightColor;
uniform float4 _BH_SunDir;         // always the sun; w stars 0..1
uniform float4 _BH_Zenith;
uniform float4 _BH_Horizon;
uniform float4 _BH_Glow;
uniform float4 _BH_AmbientSky;
uniform float4 _BH_AmbientGround;
uniform float4 _BH_Air;            // x haze per metre at sea level, y 1 while no light shaft pass runs, z lamps 0..1, w wet ground 0..1
uniform float4 _BH_Cloud;          // x cover 0..1, y base and z top in metres, w density
uniform float4 _BH_Drift;          // xy how far the clouds have moved (east, north), zw direction the wind blows to

TEXTURE2D(_BH_Noise);
SAMPLER(sampler_BH_Noise);

// Everything a lit surface needs. Normals are in render space.
struct BHSurface
{
    float3 albedo;
    float3 normal;
    float3 emission;
    float metal;
    float smoothness;
    float occlusion;
};

float BHSquare(float x) { return x * x; }
float3 BHPower(float3 v, float p) { return pow(max(v, float3(0.0, 0.0, 0.0)), float3(p, p, p)); }
float BHLuminance(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

// Colours as they are written down for a screen (sRGB), back to amounts of light.
float3 BHFromScreen(float3 c)
{
    float3 low = c / 12.92, high = BHPower((c + 0.055) / 1.055, 2.4);
    return float3(c.r <= 0.04045 ? low.r : high.r, c.g <= 0.04045 ? low.g : high.g, c.b <= 0.04045 ? low.b : high.b);
}

float4 BHNoise(float2 metres, float size) { return SAMPLE_TEXTURE2D(_BH_Noise, sampler_BH_Noise, metres / size); }

// Share of [lo, hi] covered by a window of width w around x: a stripe that never flickers, however far away.
float BHBox(float x, float lo, float hi, float w)
{
    return (clamp(x + 0.5 * w, lo, hi) - clamp(x - 0.5 * w, lo, hi)) / w;
}

// The same for stripes of the given width that repeat every period, starting at 0.
float BHStripes(float x, float period, float width, float w)
{
    float a = (x - 0.5 * w) / period, b = (x + 0.5 * w) / period;
    float upTo = floor(b) * width + min(frac(b) * period, width);
    float from = floor(a) * width + min(frac(a) * period, width);
    return (upTo - from) / w;
}

// Turns a normal by a tangent space normal map without needing tangents. Independent of handedness and of which way
// screen derivatives point on the platform.
float3 BHBumpedNormal(float3 normal, float3 position, float2 uv, float3 bump)
{
    float3 px = ddx(position), py = ddy(position);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 a = cross(py, normal), b = cross(normal, px);
    float3 tangent = a * ux.x + b * uy.x, bitangent = a * ux.y + b * uy.y;
    float side = dot(cross(px, py), normal) < 0.0 ? -1.0 : 1.0;
    float scale = side / sqrt(max(max(dot(tangent, tangent), dot(bitangent, bitangent)), 1e-20));
    return normalize(tangent * (bump.x * scale) + bitangent * (bump.y * scale) + normal * bump.z);
}

#endif
