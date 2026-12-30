using System;
using System.Collections.Generic;
using BlackHorizon.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>The solid things of the fight: targets, fighters, the wrecks of both, missiles and bombs. One draw call per model.</summary>
    internal sealed class CombatView : IDisposable
    {
        private readonly IReadOnlyList<Mesh> _models;
        private readonly Material _walls;
        private readonly Material _depth;
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly SceneryView.Place[] _list = new SceneryView.Place[CombatModels.Most];
        private readonly GraphicsBuffer _places = new GraphicsBuffer(GraphicsBuffer.Target.Structured, CombatModels.Most, SceneryView.Place.Size);
        private CombatModels _shown;

        /// <param name="models">By <see cref="CombatModel"/>.</param>
        /// <param name="walls">Material of the buildings; its owner releases it.</param>
        public CombatView(IReadOnlyList<Mesh> models, Material walls, Material depth)
        {
            _models = models;
            _walls = walls;
            _depth = depth;
        }

        /// <summary>Changes whenever a shadow does.</summary>
        public int Revision { get; private set; }

        public void Update(FrameState f)
        {
            CombatDirector fight = f.Session.Combat;
            _shown = fight?.Models;
            if (_shown == null)
            {
                return;
            }

            Revision = fight.Battle.Targets.Revision;
            for (int i = 0; i < _shown.Count; i++)
            {
                ref readonly ModelPlace p = ref _shown.Places[i];
                Vector4 at = Axes.ToUnity(p.position);
                at.w = (float)p.size;
                _list[i] = new SceneryView.Place
                {
                    Position = at,
                    Turn = new Vector4((float)Math.Sin(p.heading), (float)Math.Cos(p.heading), (float)-p.pitch, (float)p.roll),
                };
            }

            _places.SetData(_list, 0, 0, _shown.Count);
        }

        public void Draw(RasterCommandBuffer cmd, FrameState f) => Draw(cmd, f, _walls, WallsPass.Props, false);

        /// <summary>For the wide shadow map: only what stays where it is.</summary>
        public void DrawDepth(RasterCommandBuffer cmd, FrameState f) => Draw(cmd, f, _depth, DepthPass.Placed, true);

        public void Dispose() => _places.Dispose();

        private void Draw(RasterCommandBuffer cmd, FrameState f, Material material, int pass, bool standing)
        {
            if (_shown == null)
            {
                return;
            }

            _properties.SetBuffer(ShaderIds.Places, _places);
            Vector4 at = f.FromField;
            for (int i = 0, first = 0; i < CombatModels.Kinds; i++)
            {
                var model = (CombatModel)i;
                int count = _shown.CountOf(model);
                if (count > 0 && (!standing || CombatModels.Stands(model)))
                {
                    at.w = first;
                    _properties.SetVector(ShaderIds.At, at);
                    cmd.DrawMeshInstancedProcedural(_models[i], 0, material, pass, count, _properties);
                }

                first += count;
            }
        }
    }
}
