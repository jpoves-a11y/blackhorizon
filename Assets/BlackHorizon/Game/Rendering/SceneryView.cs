using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// The airfield and everything built: the plate with runway and apron, buildings, vehicles, parked aircraft, windsocks and the
    /// villages. One draw call per model.
    /// </summary>
    internal sealed class SceneryView : IDisposable
    {
        /// <summary>Layout of BHPlace in Shaders/Include/Placement.hlsl.</summary>
        internal struct Place
        {
            public const int Size = 32;

            public Vector4 Position;
            public Vector4 Turn;
        }

        private struct Group
        {
            public PropKind Kind;
            public Mesh Mesh;
            public int First;
            public int Count;
        }

        private const float ParkedDetailRange = 420;
        // Height of a windsock's pole; the cloth is a model of its own, so that it can move.
        private const float PoleHeight = 7.6f;
        private static readonly Vector3 Apron = new Vector3(0, (float)AirfieldLayout.Elevation, 392);

        private readonly List<Group> _groups = new List<Group>();
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly GraphicsBuffer _places;
        private readonly GraphicsBuffer _cloths;
        private readonly Place[] _clothPlaces;
        private readonly Mesh _cloth;
        private readonly Mesh _plate;
        private readonly Mesh _parkedNear;
        private readonly Mesh _parkedFar;
        private readonly Material _walls;
        private readonly Material _airfield;
        private readonly Material _parked;
        private readonly Material _depth;
        private Group _parkedGroup;

        /// <param name="models">By <see cref="PropKind"/>. The entry for parked aircraft is not used.</param>
        /// <param name="parked">Material of the aircraft's outside; its owner releases it.</param>
        public SceneryView(CalderCoast terrain, IReadOnlyList<Mesh> models, Mesh cloth, Mesh parkedNear, Mesh parkedFar,
            Shader walls, Shader airfield, Material parked, Material depth)
        {
            _cloth = cloth;
            _parkedNear = parkedNear;
            _parkedFar = parkedFar;
            _walls = new Material(walls) { hideFlags = HideFlags.HideAndDontSave };
            _airfield = new Material(airfield) { hideFlags = HideFlags.HideAndDontSave };
            _parked = parked;
            _depth = depth;
            _plate = BuildPlate();

            var places = new List<Place>();
            var windsocks = new List<Place>();
            IEnumerable<(PropPlacement prop, double height)> all = AirfieldLayout.Props.Select(p => (p, AirfieldLayout.Elevation))
                .Concat(new SceneryScatter(terrain).BuildSettlements().Select(p => (p, terrain.Height(p.North, p.East))));
            foreach (IGrouping<PropKind, (PropPlacement prop, double height)> kind in all.GroupBy(p => p.prop.Kind))
            {
                var group = new Group { Kind = kind.Key, Mesh = models[(int)kind.Key], First = places.Count, Count = kind.Count() };
                places.AddRange(kind.Select(p => Describe(p.prop, p.height)));
                if (kind.Key == PropKind.ParkedAircraft)
                {
                    _parkedGroup = group;
                    continue;
                }

                _groups.Add(group);
                if (kind.Key == PropKind.Windsock)
                {
                    windsocks.AddRange(kind.Select(p => Describe(p.prop, p.height + PoleHeight)));
                }
            }

            _places = new GraphicsBuffer(GraphicsBuffer.Target.Structured, places.Count, Place.Size);
            _places.SetData(places);
            _clothPlaces = windsocks.ToArray();
            _cloths = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _clothPlaces.Length, Place.Size);
        }

        /// <summary>The material of everything built.</summary>
        public Material Walls => _walls;

        /// <summary>Turns the windsocks. The cloth hangs down in still air and stands out from about 15 knots.</summary>
        public void Update(FrameState f)
        {
            float heading = Mathf.Atan2(f.WindToward.x, f.WindToward.y);
            float droop = 1.35f * Mathf.Exp(-f.WindSpeed / 3.2f) + 0.05f * Mathf.Sin(f.Time * 1.7f);
            for (int i = 0; i < _clothPlaces.Length; i++)
            {
                float turn = heading + 0.12f * Mathf.Sin(f.Time * 0.9f + i * 8);
                _clothPlaces[i].Turn = new Vector4(Mathf.Sin(turn), Mathf.Cos(turn), droop, 0);
            }

            _cloths.SetData(_clothPlaces);
        }

        public void DrawBuildings(RasterCommandBuffer cmd, FrameState f, View view)
        {
            _properties.Clear();
            _properties.SetBuffer(ShaderIds.Places, _places);
            foreach (Group g in _groups)
            {
                Draw(cmd, f, g, g.Mesh, _walls, WallsPass.Props);
            }

            bool near = view == f.View && Vector3.Distance(view.Eye - f.FromField, Apron) < ParkedDetailRange;
            _properties.SetVector(ShaderIds.Finish, Vector4.zero);
            Draw(cmd, f, _parkedGroup, near ? _parkedNear : _parkedFar, _parked, AircraftPass.Parked);

            // Too thin to be missed in the mirror.
            if (view == f.View)
            {
                _properties.SetBuffer(ShaderIds.Places, _cloths);
                _properties.SetVector(ShaderIds.At, f.FromField);
                cmd.DrawMeshInstancedProcedural(_cloth, 0, _walls, WallsPass.Cloth, _clothPlaces.Length, _properties);
            }
        }

        /// <param name="beam">Landing light: position, strength.</param>
        /// <param name="beamDirection">Where it points; w is 1 when the mirror image belongs to the runway.</param>
        public void DrawAirfield(RasterCommandBuffer cmd, FrameState f, View view, Vector4 beam, Vector4 beamDirection)
        {
            if (view.Sees(-AirfieldLayout.PlateEast, AirfieldLayout.PlateSouth, AirfieldLayout.PlateEast, AirfieldLayout.PlateNorth,
                AirfieldLayout.Elevation - 1, AirfieldLayout.Elevation + 1))
            {
                _properties.Clear();
                _properties.SetVector(ShaderIds.At, f.FromField);
                _properties.SetVector(ShaderIds.Beam, beam);
                _properties.SetVector(ShaderIds.BeamDir, beamDirection);
                cmd.DrawMesh(_plate, Matrix4x4.identity, _airfield, 0, 0, _properties);
            }
        }

        public void DrawDepth(RasterCommandBuffer cmd, FrameState f)
        {
            _properties.Clear();
            _properties.SetBuffer(ShaderIds.Places, _places);
            foreach (Group g in _groups)
            {
                Draw(cmd, f, g, g.Mesh, _depth, DepthPass.Placed);
            }

            Draw(cmd, f, _parkedGroup, _parkedFar, _depth, DepthPass.Placed);
        }

        public void Dispose()
        {
            _places.Dispose();
            _cloths.Dispose();
            CoreUtils.Destroy(_plate);
            CoreUtils.Destroy(_walls);
            CoreUtils.Destroy(_airfield);
        }

        private void Draw(RasterCommandBuffer cmd, FrameState f, in Group g, Mesh mesh, Material material, int pass)
        {
            Vector4 at = f.FromField;
            at.w = g.First;
            _properties.SetVector(ShaderIds.At, at);
            cmd.DrawMeshInstancedProcedural(mesh, 0, material, pass, g.Count, _properties);
        }

        private static Place Describe(in PropPlacement p, double height)
        {
            double heading = p.HeadingDeg * SimMath.Deg2Rad;
            return new Place
            {
                Position = new Vector4((float)p.East, (float)height, (float)p.North, (float)p.Scale),
                Turn = new Vector4((float)Math.Sin(heading), (float)Math.Cos(heading), 0, 0),
            };
        }

        // Grass, runway and apron lie on one flat rectangle; Shaders/Library/Airfield.hlsl paints it.
        private static Mesh BuildPlate()
        {
            const int Cell = 256;
            int across = (int)(2 * AirfieldLayout.PlateEast) / Cell, along = (int)(AirfieldLayout.PlateNorth - AirfieldLayout.PlateSouth) / Cell;
            var corners = new Vector3[(across + 1) * (along + 1)];
            var indices = new int[across * along * 6];
            for (int z = 0, i = 0; z <= along; z++)
            {
                for (int x = 0; x <= across; x++)
                {
                    corners[i++] = new Vector3((float)-AirfieldLayout.PlateEast + x * Cell, (float)AirfieldLayout.Elevation, (float)AirfieldLayout.PlateSouth + z * Cell);
                }
            }

            for (int z = 0, i = 0; z < along; z++)
            {
                for (int x = 0; x < across; x++)
                {
                    int a = z * (across + 1) + x, b = a + 1, c = a + across + 1, d = c + 1;
                    foreach (int corner in new[] { a, c, d, a, d, b })
                    {
                        indices[i++] = corner;
                    }
                }
            }

            return new Mesh { name = "Airfield", hideFlags = HideFlags.HideAndDontSave, vertices = corners, triangles = indices };
        }
    }
}
