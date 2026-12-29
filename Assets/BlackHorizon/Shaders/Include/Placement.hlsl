#ifndef BH_PLACEMENT_INCLUDED
#define BH_PLACEMENT_INCLUDED

// Where models stand: scenery in render space (see Library/Common.hlsl), aircraft and their pieces relative to the eye.

float4 _BH_At;              // xyz added to every position, for example the corner of a tile; w first instance in its buffer

uint BHInstance(uint instance) { return instance + uint(_BH_At.w + 0.5); }

// --- Buildings, vehicles and parked aircraft: one buffer, one draw call per model ----------------------------------

struct BHPlace
{
    float4 position;        // xyz metres from the airfield, w scale
    float4 turn;            // sine and cosine of the heading, how far the front and the right side hang down: cloth in still air, a fighter in a turn
};

StructuredBuffer<BHPlace> _BH_Places;

float3 BHTurn(float3 v, float2 turn) { return float3(v.x * turn.y + v.z * turn.x, v.y, v.z * turn.y - v.x * turn.x); }
float3 BHHang(float3 v, float2 hang)
{
    float r = sin(hang.y), k = cos(hang.y), s = sin(hang.x), c = cos(hang.x);
    v = float3(v.x * k + v.y * r, v.y * k - v.x * r, v.z);
    return float3(v.x, v.y * c - v.z * s, v.z * c + v.y * s);
}

// --- An aircraft, or a piece of one: a rig of at most 40 bones ---------------------------------------------------------

float4 _BH_Bones[120];      // three rows per bone, relative to its place at rest; all zero for what is missing
float4 _BH_BodyAt;          // from the eye to the aircraft
float4 _BH_BodyRight;
float4 _BH_BodyUp;
float4 _BH_BodyForward;

float3 BHFromBody(float3 v) { return _BH_BodyRight.xyz * v.x + _BH_BodyUp.xyz * v.y + _BH_BodyForward.xyz * v.z; }
float3 BHToBody(float3 v) { return float3(dot(_BH_BodyRight.xyz, v), dot(_BH_BodyUp.xyz, v), dot(_BH_BodyForward.xyz, v)); }

// `parts` holds the two bones a vertex follows and the share of the first; Editor/ImportRules.cs writes it.
void BHPose(float3 vertex, float3 direction, float3 parts, out float3 fromEye, out float3 normal)
{
    int a = int(parts.x + 0.5) * 3, b = int(parts.y + 0.5) * 3;
    float4 x = lerp(_BH_Bones[b], _BH_Bones[a], parts.z);
    float4 y = lerp(_BH_Bones[b + 1], _BH_Bones[a + 1], parts.z);
    float4 z = lerp(_BH_Bones[b + 2], _BH_Bones[a + 2], parts.z);
    float4 p = float4(vertex, 1.0);
    fromEye = BHFromBody(float3(dot(x, p), dot(y, p), dot(z, p))) + _BH_BodyAt.xyz;
    normal = BHFromBody(float3(dot(x.xyz, direction), dot(y.xyz, direction), dot(z.xyz, direction)));
}

#endif
