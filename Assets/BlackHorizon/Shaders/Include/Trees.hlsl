#ifndef BH_TREES_INCLUDED
#define BH_TREES_INCLUDED

#include "Placement.hlsl"

StructuredBuffer<float4> _BH_Trees;     // place within the tile, seed
float4 _BH_Tree;                        // height and spread in metres, first and last distance of the fade

struct BHTree
{
    float3 root;
    float3 size;
    float2 turn;
    float seed;
};

BHTree BHReadTree(uint instance)
{
    float4 place = _BH_Trees[BHInstance(instance)];
    BHTree tree;
    tree.seed = place.w;
    tree.root = place.xyz + _BH_At.xyz;
    float tall = _BH_Tree.x * (0.65 + 0.7 * frac(place.w * 7.13));
    tree.size = float3(_BH_Tree.y, 1.0, _BH_Tree.y) * tall;
    tree.turn = float2(sin(place.w * 43.0), cos(place.w * 43.0));
    return tree;
}

#endif
