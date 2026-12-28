#ifndef BH_FIELD_LIGHT_INCLUDED
#define BH_FIELD_LIGHT_INCLUDED

#include "Common.hlsl"

// What the flood lights of the apron and the edge lamps of the runway add at night. `world` as in Ground.hlsl.
// Places match World/AirfieldLayout.cs.
float3 BHFieldLight(float3 world, float3 normal)
{
    float on = smoothstep(0.10, 0.60, _BH_Air.z);
    float3 sum = float3(0.0, 0.0, 0.0);
    if (on <= 0.0 || abs(world.x) > 1560.0 || abs(world.z - 200.0) > 420.0 || world.y > 90.0)
    {
        return sum;
    }

    for (int i = 0; i < 4; i++)
    {
        float east = i == 0 ? -380.0 : i == 1 ? -100.0 : i == 2 ? 180.0 : 400.0;
        float3 toLamp = float3(east, 46.6, 445.0) - world;
        float square = dot(toLamp, toLamp);
        float3 dir = toLamp / sqrt(square);
        // The heads look south and down.
        float beam = smoothstep(0.05, 0.80, dir.y * 0.62 + dir.z * 0.78);
        sum += float3(1.0, 0.84, 0.58) * (beam * saturate(dot(normal, dir)) * 420.0 / (square + 120.0));
    }

    float along = frac((world.x + 30.0) / 60.0) * 60.0 - 30.0, across = abs(world.z) - 24.5, up = world.y - 28.3;
    float reach = along * along + across * across + up * up * 4.0;
    sum += float3(1.0, 0.86, 0.62) * (0.55 * exp(-reach / 5.0) + 0.045 * exp(-reach / 90.0));
    return sum * on;
}

#endif
