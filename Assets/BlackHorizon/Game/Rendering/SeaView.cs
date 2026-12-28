using System;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>Sky and water: both reach to the horizon and move along with the camera.</summary>
    internal sealed class SeaView : IDisposable
    {
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Material _sky;
        private readonly Material _ocean;
        private readonly Mesh _disc;

        public SeaView(Shader sky, Shader ocean)
        {
            _sky = new Material(sky) { hideFlags = HideFlags.HideAndDontSave };
            _ocean = new Material(ocean) { hideFlags = HideFlags.HideAndDontSave };
            OceanGrid.Build(out float[] positions, out int[] indices);
            var corners = new Vector3[positions.Length / 3];
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = new Vector3(positions[3 * i], positions[3 * i + 1], positions[3 * i + 2]);
            }

            _disc = new Mesh { name = "Sea", hideFlags = HideFlags.HideAndDontSave, vertices = corners, triangles = indices };
        }

        /// <param name="cloudSteps">0 leaves the clouds to a later pass.</param>
        public void DrawSky(RasterCommandBuffer cmd, FrameState f, int cloudSteps)
        {
            _properties.Clear();
            _properties.SetVector(ShaderIds.Steps, new Vector4(cloudSteps, 0, f.Number % 64, 0));
            cmd.DrawProcedural(Matrix4x4.identity, _sky, cloudSteps > 0 ? SkyPass.WithClouds : SkyPass.Plain, MeshTopology.Triangles, 3, 1, _properties);
        }

        public void DrawOcean(RasterCommandBuffer cmd) => cmd.DrawMesh(_disc, Matrix4x4.identity, _ocean, 0, 0);

        public void Dispose()
        {
            CoreUtils.Destroy(_sky);
            CoreUtils.Destroy(_ocean);
            CoreUtils.Destroy(_disc);
        }
    }
}
