using BlackHorizon.AircraftSystems;
using BlackHorizon.FlightPhysics;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>An aircraft, or a piece that came off one: where it is, how its parts lie and what fire has done to it.</summary>
    internal sealed class AirframeBody
    {
        /// <summary>Nothing of an aircraft is farther away from its centre, metres.</summary>
        public const float Reach = 11;
        private const uint Hull = 1u << (int)AirframePart.Fuselage;

        private readonly Vector4[] _bones;
        private uint _parts;

        public AirframeBody(int bones)
        {
            _bones = new Vector4[3 * bones];
        }

        /// <summary>Zero while there is nothing here.</summary>
        public int Id { get; set; }
        public Vec3d Position { get; private set; }
        /// <summary>The same place in render space.</summary>
        public Vector3 At { get; private set; }
        public Vector3 Right { get; private set; }
        public Vector3 Up { get; private set; }
        public Vector3 Forward { get; private set; }
        /// <summary>0 as painted to 1 black.</summary>
        public float Soot { get; set; }
        /// <summary>The cockpit is part of it.</summary>
        public bool HasCabin => (_parts & Hull) != 0;

        public void Place(in Vec3d position, in Quatd attitude, in Vec3d origin)
        {
            Position = position;
            At = Axes.ToUnity(position - origin);
            Right = Axes.Right(attitude);
            Up = Axes.Up(attitude);
            Forward = Axes.Forward(attitude);
        }

        /// <param name="parts">One bit per <see cref="AirframePart"/> that belongs to it.</param>
        public void Bend(AirframeRig rig, in AirframePose pose, uint parts)
        {
            _parts = parts;
            rig.Evaluate(pose, parts);
            for (int i = 0; i < rig.Bones.Length; i++)
            {
                // Three rows that take a point of the model at rest to the axes of the body: right, up, forward.
                RigTransform bone = rig.Bones[i];
                Vector3 right = Axes.Body(bone.rotation.Rotate(new Vec3d(0, bone.scale, 0))), up = Axes.Body(bone.rotation.Rotate(new Vec3d(0, 0, -bone.scale)));
                Vector3 forward = Axes.Body(bone.rotation.Rotate(new Vec3d(bone.scale, 0, 0))), offset = Axes.Body(bone.offset);
                _bones[3 * i] = new Vector4(right.x, up.x, forward.x, offset.x);
                _bones[3 * i + 1] = new Vector4(right.y, up.y, forward.y, offset.y);
                _bones[3 * i + 2] = new Vector4(right.z, up.z, forward.z, offset.z);
            }
        }

        /// <summary>Makes the following draw calls show this body.</summary>
        /// <param name="fromEye">Where it is, counted from whoever looks.</param>
        public void Bind(RasterCommandBuffer cmd, Vector3 fromEye)
        {
            cmd.SetGlobalVector(ShaderIds.BodyAt, fromEye);
            cmd.SetGlobalVector(ShaderIds.BodyRight, Right);
            cmd.SetGlobalVector(ShaderIds.BodyUp, Up);
            cmd.SetGlobalVector(ShaderIds.BodyForward, Forward);
            cmd.SetGlobalVectorArray(ShaderIds.Bones, _bones);
        }

        public Vector3 Direction(Vector3 v) => Right * v.x + Up * v.y + Forward * v.z;

        /// <summary>A place on the body (right, up, forward) in render space.</summary>
        public Vector3 Point(Vector3 place) => At + Direction(place);

        public bool IsSeenBy(View view) => view.Sees(Position.y - Reach, Position.x - Reach, Position.y + Reach, Position.x + Reach, -Position.z - Reach, -Position.z + Reach);
    }
}
