using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// A camera as the shaders see it (Include/View.hlsl): the player's, or its mirror image. Coordinates are in render space,
    /// Unity's axes around <see cref="RenderOrigin"/>.
    /// </summary>
    internal sealed class View
    {
        /// <summary>The nearest two percent of the depth range belong to the cockpit, which needs detail from five centimetres on.</summary>
        public const float CockpitShare = 0.02f;
        public const float Far = 130000;
        private const float CockpitNear = 0.05f;
        private const float CockpitFar = 40;

        private readonly ViewFrustum _frustum = new ViewFrustum();
        private Vec3d _place;
        // The camera this one mirrors, or null.
        private View _original;
        private float _mirrorHeight;

        public Vector3 Eye { get; private set; }
        public Vector3 Right { get; private set; }
        public Vector3 Up { get; private set; }
        public Vector3 Forward { get; private set; }
        public float TanX { get; private set; }
        public float TanY { get; private set; }
        public float Near { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }

        /// <param name="aspect">Of the screen. The picture's own differs a little, because its size is rounded.</param>
        public void Set(in CameraPose pose, in Vec3d origin, float near, int width, int height, float aspect)
        {
            _original = null;
            _place = pose.position;
            Eye = Axes.ToUnity(pose.position - origin);
            Right = Axes.Right(pose.attitude);
            Up = Axes.Up(pose.attitude);
            Forward = Axes.Forward(pose.attitude);
            Near = near;
            Width = width;
            Height = height;
            TanY = Mathf.Tan((float)(pose.fovDeg * SimMath.Deg2Rad) / 2);
            TanX = TanY * aspect;
            _frustum.Set(pose.position, pose.attitude, TanX, TanY, Far);
        }

        /// <summary>The same camera below a level mirror. A point at p shows up where its mirror image is in the original.</summary>
        public void SetMirrored(View original, float mirrorHeight, int width, int height)
        {
            _original = original;
            _mirrorHeight = mirrorHeight;
            _place = new Vec3d(original._place.x, original._place.y, -2.0 * mirrorHeight - original._place.z);
            Eye = new Vector3(original.Eye.x, 2 * mirrorHeight - original.Eye.y, original.Eye.z);
            Right = Flip(original.Right);
            Up = Flip(original.Up);
            Forward = Flip(original.Forward);
            Near = original.Near;
            Width = width;
            Height = height;
            TanX = original.TanX;
            TanY = original.TanY;
        }

        /// <summary>False when nothing in the box can be in the picture. World coordinates in metres.</summary>
        public bool Sees(double west, double south, double east, double north, double low, double high) => _original == null
            ? _frustum.Sees(west, south, east, north, low, high)
            : _original._frustum.Sees(west, south, east, north, 2 * _mirrorHeight - high, 2 * _mirrorHeight - low);

        /// <summary>
        /// From the eye to a place in the world. Exact even 15 km up, where a position in render space is off by up to a millimetre.
        /// </summary>
        public Vector3 FromEye(in Vec3d place) => Axes.ToUnity(place - _place);

        public void Bind(RasterCommandBuffer cmd)
        {
            cmd.SetGlobalMatrix(ShaderIds.ViewProjection, Projection(Near, Far, 1 - CockpitShare, 0));
            cmd.SetGlobalVector(ShaderIds.Eye, Eye);
            cmd.SetGlobalVector(ShaderIds.Right, Right);
            cmd.SetGlobalVector(ShaderIds.Up, Up);
            cmd.SetGlobalVector(ShaderIds.Forward, Forward);
            cmd.SetGlobalVector(ShaderIds.Lens, new Vector4(TanX, TanY, Near, Far));
            cmd.SetGlobalVector(ShaderIds.Target, new Vector4(Width, Height, 1f / Width, 1f / Height));
            // Slightly above the mirror, so that shore and runway do not show their own edge in it.
            cmd.SetGlobalVector(ShaderIds.Clip, new Vector4(_original == null ? -10000 : _mirrorHeight + 0.02f, 0, 0, 0));
        }

        /// <summary>Switches to the slice of the depth range in front of everything else.</summary>
        public void BindCockpit(RasterCommandBuffer cmd) => cmd.SetGlobalMatrix(ShaderIds.ViewProjection, CockpitProjection);

        public Matrix4x4 CockpitProjection => Projection(CockpitNear, CockpitFar, CockpitShare, 1 - CockpitShare);

        /// <summary>Where a point ends up in the picture: 0..1 from the lower left, and metres ahead.</summary>
        public Vector3 Project(Vector3 point)
        {
            Vector3 v = point - Eye;
            float ahead = Vector3.Dot(Forward, v);
            return new Vector3(0.5f + 0.5f * Vector3.Dot(Right, v) / (ahead * TanX), 0.5f + 0.5f * Vector3.Dot(Up, v) / (ahead * TanY), ahead);
        }

        // For places relative to the eye. Depth runs from 1 at the near plane to 0 far away and is then squeezed into `share`,
        // starting at `offset`. Pictures are stored bottom row first, as Unity does, hence the turned second row.
        private Matrix4x4 Projection(float near, float far, float share, float offset)
        {
            float slope = near / (far - near) * share;
            var m = new Matrix4x4();
            m.SetRow(0, Row(Right, 1 / TanX, 0));
            m.SetRow(1, Row(Up, -1 / TanY, 0));
            m.SetRow(2, Row(Forward, offset - slope, slope * far));
            m.SetRow(3, Row(Forward, 1, 0));
            return m;
        }

        private static Vector4 Row(Vector3 axis, float scale, float offset) => new Vector4(axis.x * scale, axis.y * scale, axis.z * scale, offset);

        private static Vector3 Flip(Vector3 v) => new Vector3(v.x, -v.y, v.z);
    }

    /// <summary>From the simulation's axes (north, east, down) to Unity's (east, up, north).</summary>
    internal static class Axes
    {
        public static Vector3 ToUnity(in Vec3d v)
        {
            FrameConversion.ToUnity(v, out float x, out float y, out float z);
            return new Vector3(x, y, z);
        }

        public static Vector3 Right(in Quatd attitude) => ToUnity(attitude.Rotate(new Vec3d(0, 1, 0)));

        public static Vector3 Up(in Quatd attitude) => ToUnity(attitude.Rotate(new Vec3d(0, 0, -1)));

        public static Vector3 Forward(in Quatd attitude) => ToUnity(attitude.Rotate(new Vec3d(1, 0, 0)));

        /// <summary>A place on the aircraft, given as forward, right and down, as right, up and forward.</summary>
        public static Vector3 Body(in Vec3d v) => new Vector3((float)v.y, (float)-v.z, (float)v.x);

        public static Vector4 Color(in Tint c, double w = 0) => new Vector4((float)c.r, (float)c.g, (float)c.b, (float)w);

        public static Vector4 Direction(in Vec3d v, double w = 0)
        {
            Vector4 d = ToUnity(v);
            d.w = (float)w;
            return d;
        }
    }
}
