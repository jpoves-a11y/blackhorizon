#ifndef BH_CORNERS_INCLUDED
#define BH_CORNERS_INCLUDED

// Corners -1..1 of a square made of two triangles, for six vertices without a mesh.
float2 BHCorner(uint id)
{
    uint corner = id < 3 ? id : id == 3 ? 0 : id - 2;     // 0 1 2, 0 2 3
    return float2(corner == 1 || corner == 2 ? 1.0 : -1.0, corner >= 2 ? 1.0 : -1.0);
}

#endif
