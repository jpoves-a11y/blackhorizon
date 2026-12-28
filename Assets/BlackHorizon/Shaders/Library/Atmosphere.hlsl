#ifndef BH_ATMOSPHERE_INCLUDED
#define BH_ATMOSPHERE_INCLUDED

#include "Common.hlsl"

#define BH_HAZE_HEIGHT 1900.0

float BHPhase(float cosine, float g)
{
    return (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * cosine, 1e-3), 1.5);
}

// Sunlight scattered towards the viewer by haze. The light shaft pass adds it with shadows; without that pass it is
// part of the haze itself.
float3 BHSunHaze(float3 dir)
{
    float c = dot(dir, _BH_SunDir.xyz);
    float wide = BHSquare(BHSquare(saturate(c * 0.5 + 0.5)));
    return _BH_Glow.rgb * (0.42 * wide + 0.055 * min(BHPhase(c, 0.78), 9.0));
}

float3 BHHazeColor(float3 dir)
{
    float away = saturate(dot(dir, _BH_SunDir.xyz) * 0.5 + 0.5);
    return _BH_Horizon.rgb * (1.0 - 0.35 * away * away) + BHSunHaze(dir) * _BH_Air.y;
}

// Optical depth between two heights. Haze thins out exponentially, so this has a closed form.
float BHHazeDepth(float fromHeight, float toHeight, float distance)
{
    float a = exp(-max(fromHeight, 0.0) / BH_HAZE_HEIGHT), b = exp(-max(toHeight, 0.0) / BH_HAZE_HEIGHT);
    float climb = (max(toHeight, 0.0) - max(fromHeight, 0.0)) / BH_HAZE_HEIGHT;
    float mean = abs(climb) < 0.02 ? 0.5 * (a + b) : (a - b) / climb;
    return _BH_Air.x * distance * mean;
}

// Blue light is scattered out more, which turns distant hills blue.
float3 BHHazeTransmission(float depth) { return exp(-depth * float3(0.80, 0.98, 1.24)); }

float3 BHApplyHaze(float3 color, float3 position)
{
    float3 ray = position - _BH_Eye.xyz;
    float distance = length(ray);
    float3 dir = ray / max(distance, 1e-3);
    float3 through = BHHazeTransmission(BHHazeDepth(_BH_Eye.y, position.y, distance));
    return color * through + BHHazeColor(dir) * (1.0 - through);
}

// The clear sky without sun disc, stars or clouds. Also what smooth surfaces mirror.
float3 BHSkyColor(float3 dir)
{
    float up = max(dir.y, 0.0);
    float haze = exp(-up * 4.4);
    float3 color = lerp(_BH_Zenith.rgb, BHHazeColor(dir), haze);
    float c = dot(dir, _BH_SunDir.xyz);
    return color + _BH_Glow.rgb * (0.020 * min(BHPhase(c, 0.72), 14.0)) * (1.0 - 0.6 * haze);
}

float BHHash(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float3 BHStars(float3 dir)
{
    // One cell of a cube face holds at most one star.
    float3 a = abs(dir);
    float2 face = a.y >= a.x && a.y >= a.z ? dir.xz / a.y : a.x >= a.z ? dir.zy / a.x + 7.0 : dir.xy / a.z + 17.0;
    float2 grid = face * 90.0, cell = floor(grid);
    float seed = BHHash(cell);
    float2 at = float2(BHHash(cell + 3.7), BHHash(cell + 9.1)) * 0.7 + 0.15;
    float2 d = frac(grid) - at;
    // Few bright ones, many faint ones.
    float bright = pow(BHHash(cell + 5.3), 9.0);
    float size = 0.0030 + 0.0075 * bright;
    float star = saturate(1.0 - dot(d, d) / size) * (seed > 0.80 ? 1.0 : 0.0);
    float twinkle = 0.8 + 0.2 * sin(_BH_Origin.w * (2.0 + 5.0 * seed) + seed * 60.0);
    float3 tint = lerp(float3(1.0, 0.82, 0.66), float3(0.72, 0.84, 1.0), BHHash(cell + 1.9));
    float3 color = tint * (star * twinkle * (0.055 + 1.5 * bright));
    // The band of the galaxy, broken up by dust.
    float band = dot(dir, float3(0.46, 0.38, -0.80));
    float dust = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, float2(dir.x * 0.40 + dir.y * 0.13, dir.z * 0.36 - dir.y * 0.21), 0.0).r;
    color += float3(0.0125, 0.0120, 0.0150) * (exp(-band * band * 26.0) * smoothstep(0.18, 0.95, dust));
    return color * saturate(dir.y * 6.0);
}

// High ice clouds, painted on the sky dome.
float3 BHCirrus(float3 color, float3 dir)
{
    float above = saturate((dir.y - 0.02) * 5.0);
    if (above <= 0.0)
    {
        return color;
    }

    float2 at = dir.xz / (dir.y + 0.06) * 8500.0 + (_BH_Origin.xz + _BH_Eye.xz - _BH_Drift.xy * 1.6);
    float2 along = float2(at.x * 0.80 + at.y * 0.60, (at.y * 0.80 - at.x * 0.60) * 2.6);
    float veil = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, along / 52000.0, 0.0).r;
    float fibre = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, along / 9000.0 + veil * 0.12, 0.0).r;
    float amount = saturate(veil * 0.75 + fibre * 0.45 - 0.62) * above * (0.35 + 0.8 * _BH_Cloud.x);
    float forward = BHSquare(BHSquare(saturate(dot(dir, _BH_LightDir.xyz) * 0.5 + 0.5)));
    float3 lit = _BH_LightColor.rgb * (0.16 + 0.55 * forward) + _BH_AmbientSky.rgb * 0.9;
    return lerp(color, lit, saturate(amount));
}

// What the camera sees where nothing else is.
float3 BHSkyDome(float3 dir)
{
    float3 color = BHSkyColor(dir);
    color += BHStars(dir) * (_BH_SunDir.w * 0.55);
    color = BHCirrus(color, dir);
    // The disc is half a degree wide; the bloom pass turns it into a glare.
    float c = dot(dir, _BH_SunDir.xyz);
    float disc = smoothstep(0.999962, 0.999982, c) * saturate(_BH_SunDir.y * 30.0 + 1.0);
    float low = exp(-max(dir.y, 0.0) * 9.0);
    color += _BH_LightColor.rgb * (disc * lerp(34.0, 14.0, low)) * (1.0 - _BH_SunDir.w);
    // A moon stands where the night light comes from.
    float3 across = dir - _BH_LightDir.xyz;
    float moon = smoothstep(0.0000300, 0.0000240, dot(across, across)) * _BH_SunDir.w;
    return color + moon * float3(1.1, 1.05, 0.95) * (0.55 + 0.45 * BHNoise(across.xz * 90000.0, 900.0).r);
}

#endif
