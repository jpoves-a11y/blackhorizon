#ifndef BH_VIEW_INCLUDED
#define BH_VIEW_INCLUDED

// The camera a pass draws for. Game/Rendering/ViewConstants.cs sets these before each pass; they are not the ones URP
// uses, because the mirror, the shadow maps and the cockpit all need their own.
//
// Pictures are drawn bottom up: SV_Position.y and v are 0 at the lower edge of what the camera sees.

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

float4x4 _BH_ViewProjection;
float4 _BH_Right;
float4 _BH_Up;
float4 _BH_Forward;
float4 _BH_Lens;            // tangents of half the field of view (across, up), near and far plane in metres
float4 _BH_Target;          // size of the picture in pixels, and its inverse
float4 _BH_Clip;            // x: nothing below this height is drawn (for the mirror image)

float4 BHToClip(float3 position) { return mul(_BH_ViewProjection, float4(position, 1.0)); }

// A vertex nothing is drawn for.
float4 BHNowhere() { return float4(0.0, 0.0, -9.0, 1.0); }

void BHCutAtMirror(float height) { clip(height - _BH_Clip.x); }

// --- Depth of what is already drawn ------------------------------------------------------------------------------

TEXTURE2D_FLOAT(_BH_Depth);
SAMPLER(sampler_PointClamp);
SAMPLER(sampler_LinearClamp);

// The cockpit has the nearest two percent of the depth range to itself; see ViewConstants.CockpitShare.
#define BH_COCKPIT_SHARE 0.02

// Metres in front of the camera for a value of the depth buffer, which runs from 1 (near) to 0 (far).
float BHMetresAhead(float depth)
{
    float d = depth / (1.0 - BH_COCKPIT_SHARE);
    return depth <= 0.0 ? 1e6 : d > 1.0 ? 0.0 : _BH_Lens.z * _BH_Lens.w / (_BH_Lens.z + d * (_BH_Lens.w - _BH_Lens.z));
}

float BHSceneDepth(float2 pixel) { return LOAD_TEXTURE2D(_BH_Depth, int2(pixel)).r; }

// See-through things come after the clouds and compare with the finished depth themselves.
void BHHideBehindScene(float4 positionCS) { clip(positionCS.z - BHSceneDepth(positionCS.xy)); }

#endif
