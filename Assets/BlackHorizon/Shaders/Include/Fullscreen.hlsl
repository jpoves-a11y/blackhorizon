#ifndef BH_FULLSCREEN_INCLUDED
#define BH_FULLSCREEN_INCLUDED

#include "View.hlsl"

struct Screen
{
    float4 positionCS : SV_Position;
    float2 uv : TEXCOORD0;  // 0..1 from the lower left corner of the picture
};

// One triangle that covers the whole target. The first row of a target is the bottom of the picture.
Screen BHWholeScreen(uint id, float depth)
{
    Screen o;
    o.uv = float2((id << 1) & 2, id & 2);
    o.positionCS = float4(o.uv * 2.0 - 1.0, depth, 1.0);
#if UNITY_UV_STARTS_AT_TOP
    o.positionCS.y = -o.positionCS.y;
#endif
    return o;
}

// Direction through a pixel, one metre deep.
float3 BHPixelRay(float2 uv)
{
    float2 c = (uv * 2.0 - 1.0) * _BH_Lens.xy;
    return _BH_Forward.xyz + _BH_Right.xyz * c.x + _BH_Up.xyz * c.y;
}

#endif
