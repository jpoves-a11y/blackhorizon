#ifndef BH_LINES_INCLUDED
#define BH_LINES_INCLUDED

// Symbols of Hud/VectorCanvas.cs. `edge` is the distance from the middle of the line and half its width, in points;
// `halo` the strength of the dark rim that keeps thin symbols readable. Returns premultiplied colour.
float4 BHLine(float2 edge, float4 color, float halo)
{
    float pixel = max(fwidth(edge.x), 1e-4);
    float inside = edge.y - abs(edge.x);
    float cover = saturate(inside / pixel + 0.5) * color.a;
    // Darkest right beside the line, so that light symbols keep an edge against a bright sky.
    float near = saturate(1.0 + inside / 2.2);
    float rim = edge.y < 4.0 ? halo * color.a * near * (0.45 + 0.55 * near) : 0.0;
    return float4(color.rgb * cover, cover + (1.0 - cover) * rim);
}

#endif
