using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// The passes of one frame as a render graph: shadow maps, mirror image, scene, clouds and light shafts, composition with everything
    /// see-through, glare, and finally tone, colour and instruments on the screen.
    /// </summary>
    internal sealed class FramePasses : IDisposable
    {
        private sealed class PassData
        {
            public FramePasses Passes;
            public TextureHandle Near;
            public TextureHandle Wide;
            public TextureHandle Reflection;
            public TextureHandle Depth;
            public TextureHandle Source;
            public TextureHandle Other;
            public TextureHandle Target;
            public Vector4 Values;
            public Rect Pixels;
            public bool Srgb;
        }

        private const int MostGlareSteps = 6;
        private const GraphicsFormat Light = GraphicsFormat.B10G11R11_UFloatPack32;
        private const GraphicsFormat LightAndCover = GraphicsFormat.R16G16B16A16_SFloat;
        private const GraphicsFormat Depth = GraphicsFormat.D32_SFloat;

        private readonly WorldRenderer _world;
        private readonly Material _material;
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly List<(TextureHandle handle, int width, int height)> _glare = new List<(TextureHandle, int, int)>();
        private readonly bool _chipResolvesDepth;

        public FramePasses(WorldRenderer world, Shader shader)
        {
            _world = world;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            // URP leaves this out on Macs as well, because some of their drivers do it wrong.
            _chipResolvesDepth = SystemInfo.supportsMultisampleResolveDepth && SystemInfo.supportsMultisampleResolveStencil
                && Application.platform != RuntimePlatform.OSXEditor && Application.platform != RuntimePlatform.OSXPlayer;
        }

        /// <param name="target">Where the finished picture goes, normally the screen itself.</param>
        /// <param name="srgb">The target converts linear light to sRGB when it is written.</param>
        public void Record(RenderGraph graph, TextureHandle target, Rect pixels, bool srgb)
        {
            FrameState f = _world.Frame;
            View view = f.View;
            RenderLevel q = f.Level;

            TextureHandle near = graph.CreateTexture(new TextureDesc(q.ShadowSize, q.ShadowSize)
            {
                name = "Aircraft Shadow", format = Depth, isShadowMap = true, filterMode = FilterMode.Bilinear, clearBuffer = true,
            });
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Aircraft Shadow", out PassData data))
            {
                data.Passes = this;
                builder.SetRenderAttachmentDepth(near);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext c) => d.Passes._world.DrawAircraftShadow(c.cmd));
            }

            ShadowMaps shadows = _world.Shadows;
            TextureHandle wide = graph.ImportTexture(shadows.Wide, new ImportResourceParams { clearOnFirstUse = shadows.WideStale });
            if (shadows.WideStale)
            {
                using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Wide Shadow", out PassData data);
                data.Passes = this;
                builder.SetRenderAttachmentDepth(wide);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext c) => d.Passes._world.DrawWideShadow(c.cmd));
            }

            TextureHandle reflection = RecordMirror(graph, near, wide);

            var samples = (MSAASamples)q.Samples;
            bool readSamples = q.Samples > 1 && !_chipResolvesDepth;
            TextureHandle scene = graph.CreateTexture(new TextureDesc(view.Width, view.Height) { name = "Scene", format = Light, msaaSamples = samples });
            TextureHandle depth = graph.CreateTexture(new TextureDesc(view.Width, view.Height)
            {
                name = "Scene Depth", format = Depth, msaaSamples = samples, bindTextureMS = readSamples, clearBuffer = true,
            });
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Scene", out PassData data))
            {
                data.Passes = this;
                Use(builder, data, near, wide, reflection);
                builder.SetRenderAttachment(scene, 0);
                builder.SetRenderAttachmentDepth(depth);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext c) =>
                {
                    d.Passes.BindMaps(c.cmd, d);
                    d.Passes._world.DrawScene(c.cmd);
                });
            }

            if (readSamples)
            {
                depth = RecordDepthResolve(graph, depth, view);
            }

            TextureHandle lit = RecordComposition(graph, scene, depth, near, wide, view, q);
            RecordGlare(graph, lit, view);
            RecordPicture(graph, lit, target, pixels, srgb);
        }

        public void Dispose() => CoreUtils.Destroy(_material);

        private TextureHandle RecordMirror(RenderGraph graph, TextureHandle near, TextureHandle wide)
        {
            View mirror = _world.Mirror;
            if (mirror == null)
            {
                return graph.defaultResources.blackTexture;
            }

            TextureHandle image = graph.CreateTexture(new TextureDesc(mirror.Width, mirror.Height)
            {
                name = "Mirror Image", format = Light, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            });
            TextureHandle depth = graph.CreateTexture(new TextureDesc(mirror.Width, mirror.Height) { name = "Mirror Depth", format = Depth, clearBuffer = true });
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Mirror Image", out PassData data))
            {
                data.Passes = this;
                Use(builder, data, near, wide, graph.defaultResources.blackTexture);
                builder.SetRenderAttachment(image, 0);
                builder.SetRenderAttachmentDepth(depth);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext c) =>
                {
                    d.Passes.BindMaps(c.cmd, d);
                    d.Passes._world.DrawMirror(c.cmd);
                });
            }

            // Rough water and wet concrete reflect a blurred image: smaller copies of it.
            using (IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Mirror Blur", out PassData data))
            {
                data.Target = image;
                builder.UseTexture(image, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (PassData d, UnsafeGraphContext c) => c.cmd.GenerateMips(d.Target));
            }

            return image;
        }

        private TextureHandle RecordDepthResolve(RenderGraph graph, TextureHandle samples, View view)
        {
            TextureHandle depth = graph.CreateTexture(new TextureDesc(view.Width, view.Height) { name = "Resolved Depth", format = GraphicsFormat.R32_SFloat });
            using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Depth Resolve", out PassData data);
            data.Passes = this;
            data.Source = samples;
            builder.UseTexture(samples);
            builder.SetRenderAttachment(depth, 0, AccessFlags.WriteAll);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext c) =>
            {
                MaterialPropertyBlock p = d.Passes.Properties();
                p.SetTexture(ShaderIds.DepthSamples, d.Source);
                d.Passes.CoverScreen(c.cmd, PicturePass.ResolveDepth);
            });
            return depth;
        }

        private TextureHandle RecordComposition(RenderGraph graph, TextureHandle scene, TextureHandle depth, TextureHandle near, TextureHandle wide, View view, RenderLevel q)
        {
            int width = Mathf.CeilToInt(view.Width * q.Volume), height = Mathf.CeilToInt(view.Height * q.Volume);
            TextureHandle volume = graph.CreateTexture(new TextureDesc(width, height) { name = "Clouds And Light Shafts", format = LightAndCover });
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Clouds And Light Shafts", out PassData data))
            {
                data.Passes = this;
                data.Depth = depth;
                data.Values = new Vector4(q.CloudSteps, q.ShaftSteps, _world.Frame.Number % 64, 0);
                builder.UseTexture(depth);
                builder.SetRenderAttachment(volume, 0, AccessFlags.WriteAll);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext c) =>
                {
                    d.Passes._world.Bind(c.cmd, d.Passes._world.Frame.View);
                    MaterialPropertyBlock p = d.Passes.Properties();
                    p.SetTexture(ShaderIds.Depth, d.Depth);
                    p.SetVector(ShaderIds.Steps, d.Values);
                    d.Passes.CoverScreen(c.cmd, PicturePass.CloudsAndShafts);
                });
            }

            TextureHandle lit = graph.CreateTexture(new TextureDesc(view.Width, view.Height) { name = "Composition", format = Light });
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Composition", out PassData data))
            {
                data.Passes = this;
                data.Source = scene;
                data.Other = volume;
                data.Depth = depth;
                data.Values = new Vector4(width, height, 1f / width, 1f / height);
                Use(builder, data, near, wide, graph.defaultResources.blackTexture);
                builder.UseTexture(scene);
                builder.UseTexture(volume);
                builder.UseTexture(depth);
                builder.SetRenderAttachment(lit, 0, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext c) =>
                {
                    WorldRenderer world = d.Passes._world;
                    d.Passes.BindMaps(c.cmd, d);
                    c.cmd.SetGlobalTexture(ShaderIds.Depth, d.Depth);
                    world.Bind(c.cmd, world.Frame.View);
                    world.DescribeHeat(out Vector4 axis, out Vector4 shape);
                    MaterialPropertyBlock p = d.Passes.Properties();
                    p.SetTexture(ShaderIds.Scene, d.Source);
                    p.SetTexture(ShaderIds.Volume, d.Other);
                    p.SetVector(ShaderIds.VolumeSize, d.Values);
                    p.SetVector(ShaderIds.Heat, axis);
                    p.SetVector(ShaderIds.HeatShape, shape);
                    d.Passes.CoverScreen(c.cmd, PicturePass.Composition);
                    world.DrawSeeThrough(c.cmd);
                });
            }

            return lit;
        }

        // The picture is halved again and again, then added up from the smallest copy: a wide soft glow around bright things.
        private void RecordGlare(RenderGraph graph, TextureHandle lit, View view)
        {
            _glare.Clear();
            float exposure = (float)_world.Frame.Session.Sky.State.exposure;
            (TextureHandle handle, int width, int height) from = (lit, view.Width, view.Height);
            for (int i = 0, w = view.Width / 2, h = view.Height / 2; i < MostGlareSteps && h > 4; i++, w /= 2, h /= 2)
            {
                (TextureHandle handle, int width, int height) to = (graph.CreateTexture(new TextureDesc(w, h) { name = "Glare", format = Light }), w, h);
                RecordGlareStep(graph, from.handle, to.handle, PicturePass.GlareDown, new Vector4(1f / from.width, 1f / from.height, i == 0 ? 1 : 0, exposure));
                _glare.Add(to);
                from = to;
            }

            for (int i = _glare.Count - 2; i >= 0; i--)
            {
                (TextureHandle handle, int width, int height) smaller = _glare[i + 1];
                RecordGlareStep(graph, smaller.handle, _glare[i].handle, PicturePass.GlareUp, new Vector4(1f / smaller.width, 1f / smaller.height, 0.82f, 0));
            }
        }

        private void RecordGlareStep(RenderGraph graph, TextureHandle from, TextureHandle to, int pass, Vector4 step)
        {
            using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass(pass == PicturePass.GlareDown ? "Glare Down" : "Glare Up", out PassData data);
            data.Passes = this;
            data.Source = from;
            data.Values = step;
            builder.UseTexture(from);
            // Going up, the light is added to what is there.
            builder.SetRenderAttachment(to, 0, pass == PicturePass.GlareDown ? AccessFlags.WriteAll : AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext c) =>
            {
                MaterialPropertyBlock p = d.Passes.Properties();
                p.SetTexture(ShaderIds.Source, d.Source);
                p.SetVector(ShaderIds.Step, d.Values);
                d.Passes.CoverScreen(c.cmd, d.Values.w > 0 ? PicturePass.GlareDown : PicturePass.GlareUp);
            });
        }

        private void RecordPicture(RenderGraph graph, TextureHandle lit, TextureHandle target, Rect pixels, bool srgb)
        {
            using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Picture", out PassData data);
            data.Passes = this;
            data.Source = lit;
            data.Other = _glare[0].handle;
            data.Target = target;
            data.Pixels = pixels;
            data.Srgb = srgb;
            builder.UseTexture(lit);
            builder.UseTexture(data.Other);
            builder.SetRenderAttachment(target, 0, AccessFlags.WriteAll);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext c) =>
            {
                // The screen stores its top row first, textures their bottom row.
                bool turned = c.GetTextureUVOrigin(d.Target) == c.GetTextureUVOrigin(d.Source);
                View view = d.Passes._world.Frame.View;
                MaterialPropertyBlock p = d.Passes.Properties();
                p.SetTexture(ShaderIds.Scene, d.Source);
                p.SetTexture(ShaderIds.Bloom, d.Other);
                p.SetVector(ShaderIds.Target, new Vector4(view.Width, view.Height, 1f / view.Width, 1f / view.Height));
                p.SetVector(ShaderIds.Out, turned ? new Vector4(1, 0, d.Srgb ? 1 : 0, 0) : new Vector4(-1, 1, d.Srgb ? 1 : 0, 0));
                c.cmd.SetViewport(d.Pixels);
                d.Passes.CoverScreen(c.cmd, PicturePass.ToneAndColour);
                d.Passes._world.DrawOverlay(c.cmd, turned, d.Srgb);
            });
        }

        private static void Use(IRasterRenderGraphBuilder builder, PassData data, TextureHandle near, TextureHandle wide, TextureHandle reflection)
        {
            data.Near = near;
            data.Wide = wide;
            data.Reflection = reflection;
            builder.UseTexture(near);
            builder.UseTexture(wide);
            builder.UseTexture(reflection);
            builder.AllowGlobalStateModification(true);
        }

        private void BindMaps(RasterCommandBuffer cmd, PassData d)
        {
            cmd.SetGlobalTexture(ShaderIds.ShadowNear, d.Near);
            cmd.SetGlobalTexture(ShaderIds.ShadowWide, d.Wide);
            cmd.SetGlobalTexture(ShaderIds.Reflection, d.Reflection);
        }

        private MaterialPropertyBlock Properties()
        {
            _properties.Clear();
            return _properties;
        }

        private void CoverScreen(RasterCommandBuffer cmd, int pass) => cmd.DrawProcedural(Matrix4x4.identity, _material, pass, MeshTopology.Triangles, 3, 1, _properties);
    }
}
