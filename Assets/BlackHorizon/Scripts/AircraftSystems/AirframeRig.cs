using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.AircraftSystems
{
    /// <summary>One way a pose channel moves a bone: offset + gain * channel.</summary>
    [Serializable]
    public sealed class RigMotion
    {
        /// <summary>"turn" in degrees about the axis, "move" in metres along it, "grow" as a share of the size.</summary>
        public string kind;
        /// <summary>Name of a field of <see cref="AirframePose"/>.</summary>
        public string channel;
        public Vec3d axis;
        public double gain;
        public double offset;
    }

    [Serializable]
    public sealed class RigBone
    {
        public string name;
        public string parent;
        /// <summary>The <see cref="AirframePart"/> it goes with when the aircraft breaks. Empty: the fuselage.</summary>
        public string part;
        public Vec3d pivot;
        public RigMotion[] motions;
    }

    /// <summary>A display in the cockpit: where its middle is and which way its picture points.</summary>
    [Serializable]
    public sealed class RigScreen
    {
        public string name;
        public Vec3d center;
        public Vec3d right;
        public Vec3d up;
        public double size;
    }

    [Serializable]
    public sealed class RigPoint
    {
        public string name;
        public Vec3d position;
    }

    /// <summary>
    /// The skeleton of an aircraft model as data, written by the art pipeline next to the model itself. Positions are in
    /// metres from the centre of gravity: x forward, y right, z down.
    /// </summary>
    [Serializable]
    public sealed class RigDefinition
    {
        public RigBone[] bones;
        public RigScreen[] screens;
        public RigPoint[] points;
        /// <summary>Corners of the head-up display glass, counter-clockwise from bottom left as the pilot sees them.</summary>
        public Vec3d[] glass;

        public Vec3d Point(string name)
        {
            foreach (RigPoint p in points)
            {
                if (p.name == name)
                {
                    return p.position;
                }
            }

            throw new ArgumentException($"The rig has no point '{name}'.");
        }

        public RigScreen Screen(string name)
        {
            foreach (RigScreen s in screens)
            {
                if (s.name == name)
                {
                    return s;
                }
            }

            throw new ArgumentException($"The rig has no screen '{name}'.");
        }
    }

    /// <summary>Carries a point of the model at rest to where the pose puts it.</summary>
    public struct RigTransform
    {
        public Quatd rotation;
        public Vec3d offset;
        public double scale;

        public Vec3d Apply(in Vec3d point) => rotation.Rotate(point * scale) + offset;

        public static RigTransform Identity => new RigTransform { rotation = Quatd.Identity, scale = 1 };
    }

    /// <summary>Turns an <see cref="AirframePose"/> into one transform per bone. Shared by every renderer.</summary>
    public sealed class AirframeRig
    {
        /// <summary>The shaders have room for this many; see Shaders/Include/Placement.hlsl.</summary>
        public const int MostBones = 40;

        private enum Kind
        {
            Turn,
            Move,
            Grow,
        }

        private struct Motion
        {
            public Kind kind;
            public int channel;
            public Vec3d axis;
            public double gain;
            public double offset;
        }

        private struct Joint
        {
            public int parent;
            public uint part;
            public Vec3d pivot;
            public Motion[] motions;
        }

        private static readonly string[] Channels =
        {
            nameof(AirframePose.flaperonLeft), nameof(AirframePose.flaperonRight), nameof(AirframePose.stabilatorLeft),
            nameof(AirframePose.stabilatorRight), nameof(AirframePose.leadingEdge), nameof(AirframePose.rudder),
            nameof(AirframePose.speedBrake), nameof(AirframePose.gearDoors), nameof(AirframePose.gearStruts),
            nameof(AirframePose.noseCompression), nameof(AirframePose.leftCompression), nameof(AirframePose.rightCompression),
            nameof(AirframePose.noseSteer), nameof(AirframePose.noseWheel), nameof(AirframePose.leftWheel), nameof(AirframePose.rightWheel),
            nameof(AirframePose.nozzle), nameof(AirframePose.stickPitch), nameof(AirframePose.stickRoll), nameof(AirframePose.pedals),
            nameof(AirframePose.throttle),
        };

        private readonly Joint[] _joints;
        private readonly RigTransform[] _posed;
        private readonly RigTransform[] _bones;

        public AirframeRig(RigDefinition definition)
        {
            if (definition.bones.Length > MostBones)
            {
                throw new ArgumentException($"The rig has {definition.bones.Length} bones, and the shaders have room for {MostBones}.");
            }

            Definition = definition;
            var index = new Dictionary<string, int>();
            _joints = new Joint[definition.bones.Length];
            _posed = new RigTransform[_joints.Length];
            _bones = new RigTransform[_joints.Length];
            for (int i = 0; i < _joints.Length; i++)
            {
                RigBone bone = definition.bones[i];
                var joint = new Joint
                {
                    parent = -1,
                    part = string.IsNullOrEmpty(bone.part) ? 1 : AirframeDamage.Bit(AirframeDamage.Parse(bone.part)),
                    pivot = bone.pivot,
                    motions = new Motion[bone.motions.Length],
                };
                if (!string.IsNullOrEmpty(bone.parent) && !index.TryGetValue(bone.parent, out joint.parent))
                {
                    throw new ArgumentException($"Bone '{bone.name}' comes before its parent '{bone.parent}'.");
                }

                for (int k = 0; k < bone.motions.Length; k++)
                {
                    RigMotion m = bone.motions[k];
                    int channel = Array.IndexOf(Channels, m.channel);
                    if (channel < 0)
                    {
                        throw new ArgumentException($"Bone '{bone.name}' uses the unknown channel '{m.channel}'.");
                    }

                    Kind kind = m.kind switch
                    {
                        "turn" => Kind.Turn,
                        "move" => Kind.Move,
                        "grow" => Kind.Grow,
                        _ => throw new ArgumentException($"Bone '{bone.name}' uses the unknown motion '{m.kind}'."),
                    };
                    joint.motions[k] = new Motion { kind = kind, channel = channel, axis = m.axis, gain = m.gain, offset = m.offset };
                }

                _joints[i] = joint;
                _posed[i] = _bones[i] = RigTransform.Identity;
                index.Add(bone.name, i);
            }
        }

        public RigDefinition Definition { get; }
        /// <summary>Same order as the bones of the definition; parents come before their children.</summary>
        public RigTransform[] Bones => _bones;

        public int IndexOf(string bone) => Array.FindIndex(Definition.bones, b => b.name == bone);

        /// <param name="parts">One bit per <see cref="AirframePart"/> that is there. The bones of the others shrink to nothing.</param>
        public void Evaluate(in AirframePose pose, uint parts = uint.MaxValue)
        {
            for (int i = 0; i < _joints.Length; i++)
            {
                ref Joint joint = ref _joints[i];
                Quatd rotation = Quatd.Identity;
                Vec3d shift = Vec3d.Zero;
                double scale = 1;
                foreach (Motion m in joint.motions)
                {
                    double value = m.offset + m.gain * Read(pose, m.channel);
                    switch (m.kind)
                    {
                        case Kind.Turn:
                            rotation = Quatd.FromAxisAngle(m.axis, value * SimMath.Deg2Rad) * rotation;
                            break;
                        case Kind.Move:
                            shift += m.axis * value;
                            break;
                        default:
                            scale *= 1 + value;
                            break;
                    }
                }

                Vec3d offset = joint.pivot + shift - rotation.Rotate(joint.pivot * scale);
                if (joint.parent >= 0)
                {
                    ref RigTransform parent = ref _posed[joint.parent];
                    offset = parent.Apply(offset);
                    rotation = parent.rotation * rotation;
                    scale *= parent.scale;
                }

                _posed[i] = new RigTransform { rotation = rotation, offset = offset, scale = scale };
                // One and the same place for all of them, so that nothing is left even of a face that hangs on several.
                _bones[i] = (parts & joint.part) != 0 ? _posed[i] : new RigTransform { rotation = Quatd.Identity };
            }
        }

        private static double Read(in AirframePose p, int channel) => channel switch
        {
            0 => p.flaperonLeft,
            1 => p.flaperonRight,
            2 => p.stabilatorLeft,
            3 => p.stabilatorRight,
            4 => p.leadingEdge,
            5 => p.rudder,
            6 => p.speedBrake,
            7 => p.gearDoors,
            8 => p.gearStruts,
            9 => p.noseCompression,
            10 => p.leftCompression,
            11 => p.rightCompression,
            12 => p.noseSteer,
            13 => p.noseWheel,
            14 => p.leftWheel,
            15 => p.rightWheel,
            16 => p.nozzle,
            17 => p.stickPitch,
            18 => p.stickRoll,
            19 => p.pedals,
            _ => p.throttle,
        };
    }
}
