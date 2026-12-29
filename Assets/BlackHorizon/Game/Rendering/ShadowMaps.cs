using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// Two shadow maps: a sharp one around the aircraft or its wreck for every frame, and a wide one for buildings and trees that stays valid while
    /// the camera is near the place it was drawn for.
    /// </summary>
    internal sealed class ShadowMaps : IDisposable
    {
        /// <summary>Trees farther away than this from the centre of the wide map are left out, metres.</summary>
        public const float TreeReach = 800;
        // Half the side of the sharp map in metres, and how far off the surface it is read: coarser texels need more.
        private const float AircraftHalf = 9.6f;
        private const float AircraftLift = 0.02f;
        private const float WreckHalf = 36;
        private const float WreckLift = 0.075f;
        private const float WideHalf = 560;
        private const float GroundHeight = 28;

        private RTHandle _wide;
        private Vector3 _origin;
        private Vector3 _place;
        private Vector3 _light;
        private int _trees = -1;
        private int _targets = -1;

        /// <summary>From places relative to the middle of the map to clip space.</summary>
        public Matrix4x4 NearView { get; private set; }
        public Matrix4x4 WideView { get; private set; }
        public float NearHalf { get; private set; }
        /// <summary>Middle of the wide map, in world coordinates. That of the near one is the aircraft.</summary>
        public Vector3 WideCentre { get; private set; }
        /// <summary>True until the wide map has been drawn for the place it has to cover now.</summary>
        public bool WideStale { get; private set; }
        public RTHandle Wide => _wide;

        /// <param name="trees">Number of the trees, and a number that changes with the targets: both throw wide shadows.</param>
        public void Update(FrameState f, int trees, int targets)
        {
            int size = f.Level.ShadowSize;
            if (_wide == null || _wide.rt.width != size)
            {
                _wide?.Release();
                _wide = RTHandles.Alloc(size, size, new RTHandleAllocInfo("Wide Shadow Map")
                {
                    slices = 1, format = GraphicsFormat.D16_UNorm, dimension = TextureDimension.Tex2D, filterMode = FilterMode.Bilinear,
                    wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Clamp, wrapModeW = TextureWrapMode.Clamp,
                    isShadowMap = true, msaaSamples = MSAASamples.None,
                });
                WideStale = true;
            }

            // Deep enough to reach the ground from any height at which the shadow is still worth seeing.
            NearHalf = f.Flying ? AircraftHalf : WreckHalf;
            Look(f.LightDirection, f.BodyAt, NearHalf, 60, 5000, size, out Matrix4x4 near, out Matrix4x4 nearLookup);
            NearView = near;
            Shader.SetGlobalMatrix(ShaderIds.ShadowNearMatrix, nearLookup);
            Shader.SetGlobalVector(ShaderIds.ShadowInfo, new Vector4(1f / size, 1f / size, f.Flying ? AircraftLift : WreckLift, 1));

            Vector3 eye = f.View.Eye - f.FromField;
            eye.y = 0;
            WideStale |= _origin != f.FromField || _trees != trees || _targets != targets || (eye - _place).sqrMagnitude > 70 * 70 || Vector3.Dot(_light, f.LightDirection) < 0.99998f;
            if (WideStale)
            {
                _origin = f.FromField;
                _trees = trees;
                _targets = targets;
                _place = eye;
                _light = f.LightDirection;
                WideCentre = new Vector3(eye.x, GroundHeight, eye.z);
                Look(_light, WideCentre + f.FromField, WideHalf, 900, 900, size, out Matrix4x4 wide, out Matrix4x4 wideLookup);
                WideView = wide;
                Shader.SetGlobalMatrix(ShaderIds.ShadowWideMatrix, wideLookup);
            }
        }

        /// <summary>Call this from the pass that draws the wide map: a frame that is prepared may never be drawn.</summary>
        public void WideDrawn() => WideStale = false;

        public void Dispose() => _wide?.Release();

        /// <summary>
        /// A view along the light on a square of ground. <paramref name="draw"/> takes places relative to the centre;
        /// <paramref name="lookup"/> turns a place in render space into the coordinates of the finished map: 0..1 across, and depth
        /// from 1 near the light to 0.
        /// </summary>
        private static void Look(Vector3 light, Vector3 centre, float half, float back, float ahead, int texels, out Matrix4x4 draw, out Matrix4x4 lookup)
        {
            Vector3 forward = -light, right = Vector3.Cross(Vector3.up, forward).normalized, up = Vector3.Cross(forward, right);
            // Whole texels only: otherwise edges crawl while the camera moves.
            float step = 2 * half / texels;
            float cx = Vector3.Dot(centre, right), cy = Vector3.Dot(centre, up), cz = Vector3.Dot(centre, forward);
            float x = Mathf.Round(cx / step) * step, y = Mathf.Round(cy / step) * step, range = back + ahead;
            var last = new Vector4(0, 0, 0, 1);
            draw = Rows(Row(right, 1 / half, (cx - x) / half), Row(up, -1 / half, (y - cy) / half), Row(forward, -1 / range, ahead / range), last);
            lookup = Rows(Row(right, 0.5f / half, 0.5f - 0.5f * x / half), Row(up, 0.5f / half, 0.5f - 0.5f * y / half), Row(forward, -1 / range, (ahead + cz) / range), last);
        }

        private static Vector4 Row(Vector3 axis, float scale, float offset) => new Vector4(axis.x * scale, axis.y * scale, axis.z * scale, offset);

        private static Matrix4x4 Rows(Vector4 a, Vector4 b, Vector4 c, Vector4 d)
        {
            var m = new Matrix4x4();
            m.SetRow(0, a);
            m.SetRow(1, b);
            m.SetRow(2, c);
            m.SetRow(3, d);
            return m;
        }
    }
}
