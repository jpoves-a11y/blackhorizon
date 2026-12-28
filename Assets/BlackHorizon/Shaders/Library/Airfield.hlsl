#ifndef BH_AIRFIELD_INCLUDED
#define BH_AIRFIELD_INCLUDED

#include "Ground.hlsl"
#include "FieldLight.hlsl"

// Calder Point: grass, pavement and paint of the levelled plate. Measures match World/AirfieldLayout.cs.
TEXTURE2D(_BH_AirfieldMap);
SAMPLER(sampler_BH_AirfieldMap);
TEXTURE2D(_BH_RunwayNumbers);
SAMPLER(sampler_BH_RunwayNumbers);

#define BH_RUNWAY_HALF 1500.0

// White paint of the runway: x along (east), y across (north), w widths of one pixel in metres.
float BHRunwayPaint(float2 p, float2 w)
{
    float inside = BH_RUNWAY_HALF - abs(p.x);      // metres from the nearer threshold
    float side = abs(p.y);
    float paint = BHBox(side, 21.4, 22.4, w.y) * BHBox(p.x, -BH_RUNWAY_HALF, BH_RUNWAY_HALF, w.x);
    // Centre line: 30 m bars, 20 m gaps, clear of the numbers.
    paint += BHStripes(p.x + 15.0, 50.0, 30.0, w.x) * BHBox(p.y, -0.45, 0.45, w.y) * BHBox(inside, 85.0, 2000.0, w.x);
    // Threshold: a line and the piano keys.
    paint += BHBox(inside, 0.0, 1.8, w.x) * BHBox(side, 0.0, 21.4, w.y);
    paint += BHBox(inside, 6.0, 36.0, w.x) * BHStripes(side - 1.8, 3.6, 1.8, w.y) * BHBox(side, 1.8, 21.0, w.y);
    // Aiming point, 300 m in, where the path indicator and the flight display point too.
    paint += BHBox(inside, 280.0, 335.0, w.x) * BHBox(side, 9.0, 17.0, w.y);
    // Touchdown zone: fewer bars the further in.
    float bars = BHStripes(side - 9.0, 4.5, 3.0, w.y);
    paint += bars * BHBox(inside, 150.0, 172.5, w.x) * BHBox(side, 9.0, 21.0, w.y);
    paint += bars * BHBox(inside, 450.0, 472.5, w.x) * BHBox(side, 9.0, 16.5, w.y);
    paint += bars * (BHBox(inside, 600.0, 622.5, w.x) + BHBox(inside, 750.0, 772.5, w.x)) * BHBox(side, 9.0, 12.0, w.y);
    // Numbers, 14 m tall, upright for the pilot who lands there.
    if (inside > 44.0 && inside < 66.0 && side < 9.0)
    {
        float2 uv = float2((p.x < 0.0 ? -p.y : p.y) / 14.0 + 0.5, (inside - 48.0) / 14.0);
        if (uv.x > 0.0 && uv.x < 1.0 && uv.y > 0.0 && uv.y < 1.0)
        {
            float d = SAMPLE_TEXTURE2D_LOD(_BH_RunwayNumbers, sampler_BH_RunwayNumbers,
                float2(uv.x * 0.5 + (p.x < 0.0 ? 0.0 : 0.5), uv.y), 0.0).r - 0.5;
            paint += saturate(d * 16.0 * (14.0 / 128.0) / max(max(w.x, w.y), 0.02) + 0.5);
        }
    }

    return saturate(paint);
}

// Yellow lines that lead from the runway to the stands.
float BHTaxiPaint(float2 p, float2 w)
{
    float h = 0.17;
    float paint = BHBox(p.y, 190.0 - h, 190.0 + h, w.y) * BHBox(p.x, -1500.0, 1500.0, w.x);
    float connector = abs(frac((p.x + 375.0) / 750.0) * 750.0 - 375.0);
    paint += BHBox(connector, -h, h, w.x) * BHBox(p.y, 34.0, 190.0, w.y) * step(abs(p.x), 1520.0);
    paint += (BHBox(p.x, -200.0 - h, -200.0 + h, w.x) + BHBox(p.x, 300.0 - h, 300.0 + h, w.x)) * BHBox(p.y, 190.0, 300.0, w.y);
    paint += BHBox(p.x, 900.0 - h, 900.0 + h, w.x) * BHBox(p.y, 190.0, 340.0, w.y);
    paint += BHBox(p.y, 300.0 - h, 300.0 + h, w.y) * BHBox(p.x, -400.0, 600.0, w.x);
    paint += BHBox(p.y, 340.0 - h, 340.0 + h, w.y) * BHBox(p.x, 770.0, 1290.0, w.x);
    // Stands on the apron, one every 28 m, and in front of the shelters, one every 140 m.
    float stand = frac((p.x + (p.x < 0.0 ? 304.0 : 306.0)) / 28.0) * 28.0 - 14.0;
    float used = BHBox(p.x, -304.0, -220.0, w.x) + BHBox(p.x, 366.0, 450.0, w.x);
    paint += BHBox(stand, -h, h, w.x) * used * BHBox(p.y, 300.0, 392.0, w.y);
    paint += BHBox(stand, -1.5, 1.5, w.x) * used * BHBox(p.y, 396.0 - h, 396.0 + h, w.y);
    float shelter = frac((p.x - 740.0) / 140.0) * 140.0 - 70.0;
    paint += BHBox(shelter, -h, h, w.x) * BHBox(p.y, 340.0, 384.0, w.y) * BHBox(p.x, 760.0, 1300.0, w.x);
    // Holding positions before the runway: two solid and two broken lines.
    float hold = BHStripes(p.y - 78.0, 0.9, 0.3, w.y) * BHBox(p.y, 78.0, 81.6, w.y);
    float broken = lerp(1.0, BHStripes(p.x, 1.8, 0.9, w.x), step(p.y, 79.7));
    paint += hold * broken * BHBox(connector, -11.0, 11.0, w.x) * step(abs(p.x), 1520.0);
    return saturate(paint);
}

BHSurface BHAirfield(float3 world, float far)
{
    BHSurface s = BHGround(world, far);
    float2 p = world.xz;
    float2 w = max(fwidth(p), float2(0.02, 0.02));
    float3 map = SAMPLE_TEXTURE2D(_BH_AirfieldMap, sampler_BH_AirfieldMap, (p + float2(2048.0, 512.0)) / float2(4096.0, 1280.0)).rgb;
    float4 grime = BHNoise(p, 95.0), fine = BHNoise(p, 11.0);
    float edge = (map.r - 0.5) * 24.0, slabs = (map.g - 0.5) * 24.0;
    float blur = max(max(w.x, w.y), 0.12);
    float paved = saturate((edge + (fine.r - 0.55) * 0.5) / blur + 0.5);
    // Mown strips and trodden earth along the pavement.
    float mown = 0.93 + 0.14 * smoothstep(-0.2, 0.2, sin(p.y * 0.35) + (fine.r - 0.5));
    s.albedo *= mown;
    s.albedo = lerp(s.albedo, float3(0.16, 0.135, 0.085), saturate(1.0 + edge / 2.2) * 0.65 * fine.r);
    s.occlusion *= map.b;
    // Everything that needs screen derivatives comes before the branch.
    float3 dx = ddx(world), dy = ddy(world);
    float streak = SAMPLE_TEXTURE2D(_BH_Noise, sampler_BH_Noise, float2(p.x / 420.0, p.y / 9.0)).r;
    float3 lamps = BHFieldLight(world, float3(0.0, 1.0, 0.0));
    if (paved <= 0.0)
    {
        s.emission = s.albedo * lamps;
        return s;
    }

    float concrete = saturate(slabs / blur + 0.5);
    float3 color, relief;
    BHSampleLayer(concrete > 0.5 ? BH_CONCRETE : BH_ASPHALT, world, dx, dy, s.normal, color, relief);
    float inside = BH_RUNWAY_HALF - abs(p.x);
    float runway = step(abs(p.y), 30.0) * step(0.0, inside);
    color *= concrete > 0.5 ? 0.80 + 0.32 * grime.r : (0.95 + 0.5 * grime.r) * lerp(1.0, 1.22, runway);

    // Slab joints; tar seams between the lanes of the runway.
    float joint = max(BHStripes(p.x, 7.5, 0.05, w.x), BHStripes(p.y, 7.5, 0.05, w.y)) * concrete;
    float seam = BHStripes(p.y + 0.05, 5.62, 0.10, w.y) * runway * (0.4 + 0.6 * step(0.5, grime.g));
    color *= 1.0 - 0.6 * max(joint, seam);
    // Oil where engines stood.
    color *= 1.0 - 0.30 * smoothstep(0.86, 1.0, fine.g) * smoothstep(0.35, 0.9, grime.b) * concrete;

    // Rubber of a thousand landings, in streaks along the runway.
    float zone = exp(-BHSquare((inside - 430.0) / 260.0)) * exp(-BHSquare(p.y / 6.5));
    float rubber = saturate(zone * (0.35 + 1.0 * streak)) * runway;
    color = lerp(color, float3(0.022, 0.022, 0.024), rubber * 0.80);

    float white = BHRunwayPaint(p, w) * runway;
    float yellow = BHTaxiPaint(p, w) * (1.0 - runway);
    // Chevrons on the overrun: do not land here.
    float beyond = -inside;
    yellow = max(yellow, BHStripes(beyond + abs(p.y), 30.0, 1.3, max(w.x, w.y) * 1.4) * step(0.5, beyond) * step(beyond, 118.0) * BHBox(p.y, -26.0, 26.0, w.y));
    float worn = 0.62 + 0.34 * fine.r - 0.45 * rubber;
    color = lerp(color, float3(0.66, 0.66, 0.64), white * worn);
    color = lerp(color, float3(0.62, 0.40, 0.045), yellow * worn);

    float puddle = smoothstep(0.42, 0.72, grime.r) * _BH_Air.w;
    float wet = saturate(_BH_Air.w * 0.65 + puddle);
    color *= 1.0 - 0.45 * wet;
    s.albedo = lerp(s.albedo, color, paved);
    float3 level = normalize(float3(0.0, 1.0, 0.0) + relief * (0.40 * (1.0 - 0.92 * wet)));
    s.normal = normalize(lerp(s.normal, level, paved));
    float polish = concrete > 0.5 ? 0.30 : 0.24 + 0.14 * rubber;
    s.smoothness = lerp(s.smoothness, lerp(polish, 0.93, wet), paved);
    s.emission = s.albedo * lamps;
    return s;
}

#endif
