#ifndef BH_GRADE_INCLUDED
#define BH_GRADE_INCLUDED

#include "Common.hlsl"

uniform float4 _BH_GradeShadows;    // rgb tint of dark tones, w exposure
uniform float4 _BH_GradeHighlights; // rgb tint of bright tones, w saturation
uniform float4 _BH_GradeShape;      // x contrast, y strength of the bloom, z vignette, w share of the picture lost to a blackout

// Keeps what is brighter than the threshold, with a soft knee, and tames single bright pixels.
float3 BHBloomSource(float3 color, float exposure)
{
    float3 c = min(max(color, float3(0.0, 0.0, 0.0)) * exposure, float3(64.0, 64.0, 64.0));
    float peak = max(c.r, max(c.g, c.b));
    float soft = clamp(peak - 0.75, 0.0, 1.0);
    float keep = max(soft * soft * 0.5, peak - 1.25) / max(peak, 1e-4);
    return c * keep / (1.0 + peak * 0.035);
}

// Film-like tone curve: steep in the middle, gentle shoulder. Bright colours lose saturation instead of clipping.
float3 BHToneCurve(float3 x)
{
    float peak = max(x.r, max(x.g, x.b));
    x = lerp(x, float3(peak, peak, peak), 0.42 * smoothstep(1.2, 14.0, peak));
    x *= 0.62;
    return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
}

float3 BHToScreen(float3 c)
{
    float3 low = c * 12.92, high = 1.055 * BHPower(c, 1.0 / 2.4) - 0.055;
    return float3(c.r <= 0.0031308 ? low.r : high.r, c.g <= 0.0031308 ? low.g : high.g, c.b <= 0.0031308 ? low.b : high.b);
}

// Scene light in, linear display colour out. `uv` 0..1 over the picture.
float3 BHGrade(float3 color, float3 bloom, float2 uv)
{
    float2 out2 = (uv - 0.5) * 2.0;
    float corner = dot(out2, out2);
    float3 c = max(color, float3(0.0, 0.0, 0.0)) * _BH_GradeShadows.w + bloom * _BH_GradeShape.y;
    c *= 1.0 - _BH_GradeShape.z * smoothstep(0.35, 2.1, corner);
    // Contrast around middle grey, in stops.
    c = 0.18 * BHPower(c / 0.18, _BH_GradeShape.x);
    c = BHToneCurve(c);
    float grey = BHLuminance(c);
    c *= lerp(_BH_GradeShadows.rgb, _BH_GradeHighlights.rgb, smoothstep(0.02, 0.62, grey));
    c = lerp(float3(grey, grey, grey), c, _BH_GradeHighlights.w);
    float tunnel = smoothstep(1.0, 0.0, _BH_GradeShape.w * (0.9 + corner));
    return saturate(c) * tunnel;
}

#endif
