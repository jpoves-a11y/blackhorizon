using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>
    /// The part of the world a camera sees. The renderer uses it to skip ground, trees and buildings that are out of the picture.
    /// Works in world coordinates, so it does not care where the render origin is.
    /// </summary>
    public sealed class ViewFrustum
    {
        private const int Sides = 5;

        // Planes with their normals pointing inwards: n · p >= d.
        private readonly Vec3d[] _normals = new Vec3d[Sides];
        private readonly double[] _offsets = new double[Sides];

        /// <param name="tanX">Tangent of half the horizontal field of view.</param>
        /// <param name="tanY">Tangent of half the vertical field of view.</param>
        /// <param name="reach">Nothing farther away than this is drawn, metres.</param>
        public void Set(in Vec3d eye, in Quatd attitude, double tanX, double tanY, double reach)
        {
            Vec3d forward = attitude.Rotate(new Vec3d(1, 0, 0)), right = attitude.Rotate(new Vec3d(0, 1, 0)), down = attitude.Rotate(new Vec3d(0, 0, 1));
            Put(0, forward * tanX + right, eye);
            Put(1, forward * tanX - right, eye);
            Put(2, forward * tanY + down, eye);
            Put(3, forward * tanY - down, eye);
            Put(4, forward * -1, eye + forward * reach);
        }

        /// <summary>
        /// False when nothing inside the box can be visible. Boxes near a corner of the picture may be reported visible
        /// although they are not; that only costs time.
        /// </summary>
        public bool Sees(double west, double south, double east, double north, double low, double high)
        {
            for (int i = 0; i < Sides; i++)
            {
                Vec3d n = _normals[i];
                double farthest = n.x * (n.x > 0 ? north : south) + n.y * (n.y > 0 ? east : west) - n.z * (n.z > 0 ? low : high);
                if (farthest < _offsets[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void Put(int side, in Vec3d normal, in Vec3d point)
        {
            _normals[side] = normal;
            _offsets[side] = Vec3d.Dot(normal, point);
        }
    }
}
