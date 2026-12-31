using System;
using BlackHorizon.Gameplay;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>All lamps: runway, taxiways, beacons, villages, the aircraft's own, and whatever shines in the fight.</summary>
    internal sealed class LampView : IDisposable
    {
        private const int LampSize = 48;
        private const int Corners = 6;

        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Material _material;
        private readonly GraphicsBuffer _fixed;
        private readonly GraphicsBuffer _own;
        private readonly GraphicsBuffer _fight;
        private readonly CalderCoast _terrain;
        private int _fightCount;
        private int _built;

        public LampView(CalderCoast terrain, Shader shader)
        {
            _terrain = terrain;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            LampInstance[] lamps = LampTable.Build(terrain);
            _fixed = new GraphicsBuffer(GraphicsBuffer.Target.Structured, lamps.Length, LampSize);
            _fixed.SetData(lamps);
            _own = new GraphicsBuffer(GraphicsBuffer.Target.Structured, AircraftLamps.Count, LampSize);
            _fight = new GraphicsBuffer(GraphicsBuffer.Target.Structured, CombatLights.Most, LampSize);
        }

        public void Update(FrameState f)
        {
            // In the story somebody switches lamps off, and on again.
            LampGroups groups = f.Session.LampGroups;
            if (groups.Revision != _built)
            {
                _built = groups.Revision;
                _fixed.SetData(LampTable.Build(_terrain, groups));
            }

            _own.SetData(f.Session.Lamps.Lamps);
            CombatLights fight = f.Session.Combat?.Lights;
            _fightCount = fight?.Count ?? 0;
            if (_fightCount > 0)
            {
                _fight.SetData(fight.Lamps, 0, 0, _fightCount);
            }
        }

        /// <summary>Position and strength of the landing light's beam.</summary>
        public Vector4 Beam(FrameState f)
        {
            Vector4 beam = Axes.ToUnity(f.Session.Lamps.BeamFrom - f.Origin);
            beam.w = (float)f.Session.Lamps.Beam;
            return beam;
        }

        public Vector3 BeamDirection(FrameState f) => Axes.ToUnity(f.Session.Lamps.BeamDirection);

        public void Draw(RasterCommandBuffer cmd, FrameState f, bool inMirror)
        {
            _properties.SetVector(ShaderIds.At, f.FromField);
            Add(_fixed, _fixed.count);
            Add(_own, _own.count);
            if (_fightCount > 0)
            {
                Add(_fight, _fightCount);
            }

            void Add(GraphicsBuffer lamps, int count)
            {
                _properties.SetBuffer(ShaderIds.Lamps, lamps);
                cmd.DrawProcedural(Matrix4x4.identity, _material, inMirror ? LampPass.InMirror : LampPass.Lamps, MeshTopology.Triangles, Corners, count, _properties);
            }
        }

        public void Dispose()
        {
            _fixed.Dispose();
            _own.Dispose();
            _fight.Dispose();
            CoreUtils.Destroy(_material);
        }
    }
}
