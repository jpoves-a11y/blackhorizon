using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// Hands the frame of <see cref="WorldRenderer"/> to the Universal Render Pipeline. URP owns the screen, the order of cameras and
    /// the menus drawn on top; the picture in between is ours.
    /// </summary>
    public sealed class WorldRendererFeature : ScriptableRendererFeature
    {
        private sealed class Pass : ScriptableRenderPass
        {
            public Pass()
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                var camera = frameData.Get<UniversalCameraData>();
                bool srgb = QualitySettings.activeColorSpace == ColorSpace.Linear && (camera.targetTexture != null || !Display.main.requiresSrgbBlitToBackbuffer);
                WorldRenderer.Active.Record(graph, resources.activeColorTexture, camera.camera.pixelRect, srgb);
            }
        }

        private Pass _pass;

        public override void Create() => _pass = new Pass();

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (WorldRenderer.Active is { Covered: false } && renderingData.cameraData.cameraType == CameraType.Game)
            {
                renderer.EnqueuePass(_pass);
            }
        }
    }
}
