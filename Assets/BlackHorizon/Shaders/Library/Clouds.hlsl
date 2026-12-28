#ifndef BH_CLOUDS_INCLUDED
#define BH_CLOUDS_INCLUDED

#include "Atmosphere.hlsl"

TEXTURE3D(_BH_CloudNoise);
SAMPLER(sampler_BH_CloudNoise);

// 0 in clear air, 1 in the middle of a cumulus. The map drifts with the wind; world position east, north.
float BHCloudMap(float2 world)
{
    float2 p = world - _BH_Drift.xy;
    float groups = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, p / 29000.0, 0.0).g;
    float single = SAMPLE_TEXTURE2D_LOD(_BH_Noise, sampler_BH_Noise, p / 8300.0 + 0.37, 0.0).g;
    return saturate((groups * 0.52 + single * 0.48 - 1.0 + _BH_Cloud.x) * 3.0);
}

// Light that gets through the clouds to a place below them.
float BHCloudShadow(float3 position)
{
    float rise = max(lerp(_BH_Cloud.y, _BH_Cloud.z, 0.25) - position.y, 0.0) / max(_BH_LightDir.y, 0.07);
    float2 at = _BH_Origin.xz + position.xz + _BH_LightDir.xz * rise;
    return 1.0 - 0.80 * smoothstep(0.02, 0.55, BHCloudMap(at)) * saturate(rise * 0.01);
}

// Density without fine detail, enough for light inside the cloud. Height runs from 0 at the base to 1 at the top.
float BHCloudBody(float2 world, float height)
{
    float map = BHCloudMap(world);
    return (map - BHSquare(height) * 1.05) * smoothstep(0.0, 0.10, height);
}

float BHCloudDensity(float3 world, float height, float body)
{
    float3 p = float3(world.x - _BH_Drift.x, world.y * 1.25 - _BH_Origin.w * 2.0, world.z - _BH_Drift.y);
    float2 large = SAMPLE_TEXTURE3D_LOD(_BH_CloudNoise, sampler_BH_CloudNoise, p / 1450.0, 0.0).rg;
    float fine = SAMPLE_TEXTURE3D_LOD(_BH_CloudNoise, sampler_BH_CloudNoise, p / 420.0, 0.0).g;
    float erosion = (1.0 - large.r) * 0.62 + (1.0 - fine) * 0.26;
    return saturate((body - erosion * (1.0 - 0.45 * body)) * 2.6) * _BH_Cloud.w;
}

// Marches through the cumulus layer. Returns light in rgb and in a what still shines through from behind.
float4 BHMarchClouds(float3 dir, float limit, float jitter, int steps)
{
    float base = _BH_Cloud.y, top = _BH_Cloud.z, eye = _BH_Eye.y;
    float slope = abs(dir.y) < 1e-4 ? 1e-4 : dir.y;
    float a = (base - eye) / slope, b = (top - eye) / slope;
    float near = max(min(a, b), 0.0), far = min(min(max(a, b), limit), near + 15000.0);
    if (_BH_Cloud.x <= 0.01 || far <= near || near > 48000.0)
    {
        return float4(0.0, 0.0, 0.0, 1.0);
    }

    float c = dot(dir, _BH_LightDir.xyz);
    float phase = 0.75 * min(BHPhase(c, 0.62), 5.0) + 0.45 * BHPhase(c, -0.25);
    float3 start = float3(_BH_Origin.x, 0.0, _BH_Origin.z) + _BH_Eye.xyz;
    float3 light = float3(0.0, 0.0, 0.0);
    float through = 1.0, depth = 0.0, weight = 0.0;
    float last = near;
    float count = float(steps);
    for (int i = 0; i < steps; i++)
    {
        // Steps grow with distance, where the eye resolves less.
        float s = (float(i) + jitter) / count;
        float t = near + (far - near) * lerp(s, s * s, 0.55);
        float next = (float(i) + 1.0) / count;
        float end = near + (far - near) * lerp(next, next * next, 0.55);
        float width = end - last;
        last = end;
        float3 p = start + dir * t;
        float height = saturate((p.y - base) / (top - base));
        float body = BHCloudBody(p.xz, height);
        if (body <= 0.01)
        {
            continue;
        }

        float density = BHCloudDensity(p, height, body);
        if (density <= 0.002)
        {
            continue;
        }

        // Three samples towards the light decide how deep inside the cloud this point lies.
        float3 q1 = p + _BH_LightDir.xyz * 110.0, q2 = p + _BH_LightDir.xyz * 330.0, q3 = p + _BH_LightDir.xyz * 800.0;
        float inside = max(BHCloudBody(q1.xz, (q1.y - base) / (top - base)), 0.0) * 160.0
            + max(BHCloudBody(q2.xz, (q2.y - base) / (top - base)), 0.0) * 300.0
            + max(BHCloudBody(q3.xz, (q3.y - base) / (top - base)), 0.0) * 480.0;
        float optical = inside * 0.0085 * _BH_Cloud.w;
        float direct = max(exp(-optical), 0.38 * exp(-optical * 0.22)) * (1.0 - 0.55 * exp(-density * 9.0 - optical * 2.0));
        float3 color = _BH_LightColor.rgb * (direct * phase * 0.40)
            + lerp(_BH_AmbientGround.rgb * 1.5 + _BH_AmbientSky.rgb * 0.45, _BH_AmbientSky.rgb * 1.5, height);
        float kept = exp(-density * width * 0.030);
        float seen = through * (1.0 - kept);
        light += color * seen;
        depth += t * seen;
        weight += seen;
        through *= kept;
        if (through < 0.02)
        {
            through = 0.0;
            break;
        }
    }

    if (weight <= 0.001)
    {
        return float4(0.0, 0.0, 0.0, 1.0);
    }

    // The haze in front of the cloud, at its average distance.
    float mean = depth / weight;
    float3 air = BHHazeTransmission(BHHazeDepth(eye, eye + dir.y * mean, mean));
    light = light * air + (BHHazeColor(dir) * (1.0 - air)) * (1.0 - through);
    float fade = smoothstep(48000.0, 26000.0, near);
    return float4(light * fade, lerp(1.0, through, fade));
}

// Sunlight in the haze with the shadows of the clouds in it: beams below broken cloud.
float3 BHSunShafts(float3 dir, float limit, float jitter, int steps)
{
    float3 color = BHSunHaze(dir) * (1.0 - _BH_Air.y);
    float reach = min(limit, 26000.0), before = 1.0, lit = 0.0;
    float count = float(steps);
    for (int i = 0; i < steps; i++)
    {
        float s = (float(i) + jitter) / count, next = (float(i) + 1.0) / count;
        float t = reach * s * s, end = reach * next * next;
        float after = exp(-BHHazeDepth(_BH_Eye.y, _BH_Eye.y + dir.y * end, end));
        lit += (before - after) * BHCloudShadow(_BH_Eye.xyz + dir * t);
        before = after;
    }

    float rest = exp(-BHHazeDepth(_BH_Eye.y, _BH_Eye.y + dir.y * limit, limit));
    lit += max(before - rest, 0.0) * (1.0 - 0.55 * _BH_Cloud.x);
    return color * lit;
}

#endif
