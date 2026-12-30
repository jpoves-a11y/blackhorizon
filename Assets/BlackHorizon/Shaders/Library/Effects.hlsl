#ifndef BH_EFFECTS_INCLUDED
#define BH_EFFECTS_INCLUDED

#include "Clouds.hlsl"
#include "Surface.hlsl"

// --- Lamps -------------------------------------------------------------------------------------------------------

// Light a lamp sends towards the camera now. See World/LampTable.cs for the meaning of `how`: mode, phase, burns by day.
float3 BHLampLight(float3 toEye, float3 color, float heading, float3 how)
{
    float t = _BH_Origin.w;
    float away = length(toEye.xz);
    float bearing = atan2(toEye.x, toEye.z);
    float power = max(smoothstep(0.10, 0.60, _BH_Air.z), how.z * 0.45);
    float3 light = color;
    if (heading > -1.0)
    {
        power *= smoothstep(-0.05, 0.40, cos(bearing - heading));
    }

    if (how.x > 0.5 && how.x < 1.5)
    {
        float since = frac(t * 2.0) - how.y;
        power *= since >= 0.0 ? exp(-since * 26.0) : 0.0;
    }
    else if (how.x > 1.5 && how.x < 2.5)
    {
        float beam = cos(bearing - t * 6.2831853 / how.y);
        power *= 0.025 + pow(max(beam, 0.0), 90.0);
    }
    else if (how.x > 2.5 && how.x < 3.5)
    {
        power *= smoothstep(-0.2, 0.7, sin(t * 6.2831853 / how.y));
    }
    else if (how.x > 3.5)
    {
        float angle = atan2(toEye.y, max(away, 1.0)) * 57.29578;
        light = lerp(float3(1.0, 0.045, 0.025), float3(1.0, 0.95, 0.86), smoothstep(how.y - 0.03, how.y + 0.03, angle)) * BHLuminance(color);
    }

    float distance = length(toEye);
    float3 through = BHHazeTransmission(BHHazeDepth(_BH_Eye.y, _BH_Eye.y - toEye.y, distance));
    return light * through * power;
}

// Half width of the sprite. Far lamps never get smaller than a little more than a pixel; `pixel` is its size at one metre.
float2 BHLampSize(float radius, float distance, float pixel)
{
    float least = distance * pixel * 1.7;
    float size = max(radius, least);
    // What the sprite gains in area it loses in brightness, but only partly: glare keeps far lamps visible.
    return float2(size, pow(saturate(radius / size), 0.75));
}

float BHLampGlow(float2 corner)
{
    float r2 = dot(corner, corner);
    return exp(-r2 * 22.0) + 0.10 * exp(-r2 * 4.0) * saturate(1.0 - r2);
}

// --- Smoke, spray, dust and fire ---------------------------------------------------------------------------------

float4 BHPuff(float2 corner, float spin, float heat, float alpha, float shade, float3 position, float3 right, float3 up, float shadow)
{
    float s = sin(spin), c = cos(spin);
    float2 turned = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);
    float r2 = dot(corner, corner);
    float4 lumps = SAMPLE_TEXTURE2D(_BH_Noise, sampler_BH_Noise, turned * 0.16 + spin * 0.37);
    float body = saturate(1.08 - r2 - (1.0 - lumps.b) * 0.90 * smoothstep(0.05, 0.9, r2) - (1.0 - lumps.r) * 0.35);
    float density = body * body * (3.0 - 2.0 * body) * alpha;
    float3 toEye = normalize(_BH_Eye.xyz - position);
    float3 normal = normalize(right * (corner.x + lumps.r - 0.5) + up * (corner.y + lumps.b - 0.4) + toEye * sqrt(max(1.0 - r2, 0.05)));
    float wrap = saturate(dot(normal, _BH_LightDir.xyz) * 0.5 + 0.5);
    float forward = BHSquare(saturate(-dot(toEye, _BH_LightDir.xyz))) * 0.6;
    // Hollows between the billows are darker; without them a dense cloud turns into a flat disc.
    float3 color = (shade * lerp(0.50, 1.0, saturate(lumps.r * 0.7 + lumps.b * 0.6)))
        * (_BH_LightColor.rgb * (shadow * (0.50 * wrap + forward)) + BHAmbient(normal));
    float core = saturate(body * 1.6 - 0.45 + lumps.r * 0.4);
    // Fire that cools down turns red.
    color += lerp(float3(2.6, 0.50, 0.06), float3(13.0, 6.6, 2.1), core * saturate(heat * 1.4)) * (heat * heat * (0.35 + core));
    return float4(BHApplyHaze(color, position), saturate(density));
}

// Ribbons behind wingtips and engines: vapour where `shade` is 1, black smoke where it is 0. From 2 on it is a streak of light
// that shows a shot: 2 yellow, 3 red. A ribbon that passes the camera fades before it gets there, where the near plane would cut it.
float4 BHRibbon(float side, float alpha, float shade, float3 position, float shadow)
{
    float3 toEye = _BH_Eye.xyz - position;
    float distance = length(toEye);
    alpha *= smoothstep(8.0, 16.0, distance);
    if (shade > 1.5)
    {
        float core = BHSquare(1.0 - side * side);
        float3 glow = lerp(lerp(float3(7.0, 3.4, 0.7), float3(9.0, 1.1, 0.35), shade - 2.0), float3(11.0, 9.5, 6.5), core * core);
        return float4(BHApplyHaze(glow, position), saturate(alpha * core * 1.8));
    }

    float forward = BHPhase(-dot(toEye / distance, _BH_LightDir.xyz), 0.55);
    float3 color = _BH_LightColor.rgb * (shadow * (0.34 + 0.13 * min(forward, 6.0))) + _BH_AmbientSky.rgb * 1.1;
    float soft = BHSquare(1.0 - side * side);
    return float4(BHApplyHaze(color * shade, position), saturate(alpha * soft * 0.75));
}

// --- Afterburner --------------------------------------------------------------------------------------------------

#define BH_PLUME_LENGTH 9.5
#define BH_PLUME_HALF 0.85

// Entry and exit of a ray through a box around the origin; empty when x > y.
float2 BHCrossBox(float3 from, float3 dir, float3 low, float3 high)
{
    float3 d = float3(abs(dir.x) < 1e-5 ? 1e-5 : dir.x, abs(dir.y) < 1e-5 ? 1e-5 : dir.y, abs(dir.z) < 1e-5 ? 1e-5 : dir.z);
    float3 a = (low - from) / d, b = (high - from) / d;
    float3 near = min(a, b), far = max(a, b);
    return float2(max(max(near.x, near.y), max(near.z, 0.0)), min(min(far.x, far.y), far.z));
}

// Glowing exhaust. `from` and `dir` relative to the nozzle: right, up, forward; the plume runs towards -z. `limit` is
// the distance of the next solid surface.
float3 BHPlume(float3 from, float3 dir, float limit, float burner, float jitter)
{
    float2 span = BHCrossBox(from, dir, float3(-BH_PLUME_HALF, -BH_PLUME_HALF, -BH_PLUME_LENGTH), float3(BH_PLUME_HALF, BH_PLUME_HALF, 0.05));
    span.y = min(span.y, limit);
    if (span.x >= span.y || burner <= 0.01)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float t = _BH_Origin.w;
    float reach = lerp(2.4, 6.2, burner);
    float width = (span.y - span.x) / 16.0;
    float3 sum = float3(0.0, 0.0, 0.0);
    for (int i = 0; i < 16; i++)
    {
        float3 p = from + dir * (span.x + (float(i) + jitter) * width);
        float s = -p.z;
        float shake = 0.018 * s * sin(s * 5.0 - t * 95.0) + 0.012 * s * sin(s * 11.0 - t * 141.0);
        float r2 = BHSquare(p.x + shake) + BHSquare(p.y + shake * 0.6);
        float radius = 0.47 - 0.055 * s * (1.0 - 0.055 * s) + 0.02 * s;
        float body = exp(-r2 / max(radius * radius * 0.42, 0.004)) * exp(-s / (reach * 0.42)) * smoothstep(reach * 1.5, reach * 0.5, s);
        // Shock diamonds: the jet leaves with more pressure than the air around it and rings.
        float beat = 0.5 + 0.5 * cos(s * 5.1 - 0.9);
        float diamond = BHSquare(beat) * beat * exp(-r2 / 0.030) * exp(-s / (reach * 0.55)) * smoothstep(0.15, 0.6, s);
        sum += lerp(float3(1.00, 0.36, 0.09), float3(0.55, 0.36, 0.62), exp(-s * 0.55)) * body
            + float3(1.45, 1.15, 0.95) * (diamond * 2.1);
    }

    // Looking along the jet adds up a lot of flame. The brightness levels off before it turns white.
    float3 light = sum * (width * burner * 7.0);
    return light / (1.0 + max(light.r, max(light.g, light.b)) / 4.2);
}

// Light of the flame inside the nozzle. deep: from the lip (0) to the flame holder (1).
float3 BHBurnerGlow(float deep, float burner, float power)
{
    float3 idle = float3(0.60, 0.10, 0.02) * (power * power * 0.55 * deep);
    return idle + lerp(float3(2.2, 0.55, 0.10), float3(11.0, 6.2, 3.4), deep * deep) * burner * (0.25 + deep);
}

// --- Vapour over the wing -----------------------------------------------------------------------------------------

// Cloud torn out of humid air by a hard turn. Coordinates are those of the aircraft: right, up, forward.
float4 BHWingVapour(float3 from, float3 dir, float limit, float strength, float jitter, float shadow)
{
    float2 span = BHCrossBox(from, dir, float3(-4.4, 0.05, -4.2), float3(4.4, 1.5, 1.7));
    span.y = min(span.y, limit);
    if (span.x >= span.y || strength <= 0.01)
    {
        return float4(0.0, 0.0, 0.0, 0.0);
    }

    float t = _BH_Origin.w;
    float width = (span.y - span.x) / 12.0, through = 1.0;
    for (int i = 0; i < 12; i++)
    {
        float3 p = from + dir * (span.x + (float(i) + jitter) * width);
        float side = abs(p.x);
        // The leading edge sweeps back; the cloud starts behind it and thins out behind the wing.
        float behind = 1.55 - side * 0.62 - p.z;
        float along = smoothstep(0.0, 0.7, behind) * smoothstep(4.6, 1.2, behind);
        float over = exp(-max(p.y - 0.12, 0.0) * (3.4 - 1.6 * strength)) * smoothstep(4.4, 3.4, side);
        float root = 0.45 + 0.55 * exp(-BHSquare((side - 1.35) * 1.5));
        float puffs = SAMPLE_TEXTURE3D_LOD(_BH_CloudNoise, sampler_BH_CloudNoise, float3(p.x, p.y, p.z * 0.45 + t * 34.0) / 5.2, 0.0).r;
        float density = saturate(along * over * root * 1.7 * (0.4 + 0.6 * strength) - (1.0 - puffs) * 0.62) * strength;
        through *= exp(-density * width * 3.6);
    }

    float3 color = _BH_LightColor.rgb * (0.42 * shadow) + _BH_AmbientSky.rgb * 1.15;
    return float4(color, 1.0 - through);
}

#endif
