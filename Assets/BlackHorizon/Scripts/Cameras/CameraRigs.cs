using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Cameras
{
    /// <summary>What a camera rig follows this frame.</summary>
    public struct CameraSubject
    {
        public Vec3d position;
        public Quatd attitude;
        public Vec3d velocity;
        public double loadFactor;
        public double lateralG;
        public double axialG;
        /// <summary>0..1 vibration of the airframe.</summary>
        public double shake;
        public Vec3d pilotEye;
        /// <summary>The view leans only a little in turns, so that quick ones stay easy to follow.</summary>
        public bool calm;
        /// <summary>-1..1, how tight the aircraft turns. The view looks ahead round the corner.</summary>
        public double turning;
        /// <summary>Out of control but still in the air: whoever watches comes closer than to a wreck on the ground.</summary>
        public bool falling;
        /// <summary>Metres per second, as it blows near the ground.</summary>
        public Vec3d wind;
        /// <summary>The place on the ground that the view of the bomb shows, and how much around it, metres.</summary>
        public Vec3d mark;
        public double markRadius;
        /// <summary>That place goes along with the aircraft, as the fence for the bombs does.</summary>
        public bool markGoesAlong;
        /// <summary>How far to the right of the middle it shall appear, in halves of the height of the picture: where no thumb is in the way.</summary>
        public double markRight;
        public IGroundModel ground;
    }

    public interface ICameraRig
    {
        void Reset(in CameraSubject s);
        CameraPose Update(in CameraSubject s, in LookOffset look, double dt);
    }

    /// <summary>Player look-around angles, radians.</summary>
    public struct LookOffset
    {
        public double yaw;
        public double pitch;

        public bool Active => Math.Abs(yaw) > 1e-3 || Math.Abs(pitch) > 1e-3;
    }

    /// <summary>
    /// Follows from behind. The aim point is between the nose and the flight path, and only part of the bank is
    /// followed, so the horizon stays readable in a turn and the runway stays in view with the nose up.
    /// </summary>
    public sealed class ChaseCamera : ICameraRig
    {
        /// <summary>Share of the bank the view follows in the arcade scheme.</summary>
        private const double CalmLean = 0.28;
        /// <summary>How far the view looks into the tightest turn, radians.</summary>
        private const double RoundTheCorner = 0.17;

        private Quatd _attitude;
        private double _distance;
        private double _fov;
        private double _time;
        private double _calm;
        private double _turning;

        public double Distance { get; set; } = 15.5;
        public double Height { get; set; } = 3.1;

        public void Reset(in CameraSubject s)
        {
            _calm = s.calm ? 1 : 0;
            _turning = 0;
            _attitude = TargetAttitude(s);
            _distance = Distance;
            _fov = 50;
        }

        public CameraPose Update(in CameraSubject s, in LookOffset look, double dt)
        {
            _time += dt;
            double speed = s.velocity.Magnitude;
            _calm = SimMath.Damp(_calm, s.calm ? 1 : 0, 4, dt);
            _turning = SimMath.Damp(_turning, s.turning, 5, dt);
            _attitude = Quatd.Slerp(_attitude, TargetAttitude(s), 1 - Math.Exp(-7.5 * dt));
            _distance = SimMath.Damp(_distance, Distance + 2.2 * SimMath.Clamp(s.axialG, -1, 1.2), 2.2, dt);
            _fov = SimMath.Damp(_fov, 49 + 9 * SimMath.SmoothStep(120, 420, speed), 1.5, dt);

            Quatd view = _attitude;
            double aside = look.yaw + RoundTheCorner * _turning;
            if (look.Active || aside != 0)
            {
                view = (_attitude * Quatd.FromAxisAngle(new Vec3d(0, 0, 1), aside)
                    * Quatd.FromAxisAngle(new Vec3d(0, 1, 0), look.pitch)).Normalized;
            }

            Vec3d offset = view.Rotate(new Vec3d(-_distance, 0, -Height));
            Vec3d position = s.position + offset;
            position = Shake.Apply(position, view, s.shake * 0.05, _time);
            return new CameraPose { position = AboveGround(position, s.ground, 1.0), attitude = view, fovDeg = _fov };
        }

        private Quatd TargetAttitude(in CameraSubject s)
        {
            s.attitude.ToEuler(out double roll, out double pitch, out _);
            Vec3d nose = s.attitude.Rotate(new Vec3d(1, 0, 0));
            double speed = s.velocity.Magnitude;
            Quatd toPath = Quatd.Identity;
            if (speed > 20)
            {
                double share = 0.6 * SimMath.SmoothStep(35, 80, speed);
                Vec3d aim = Vec3d.Lerp(nose, s.velocity / speed, share).Normalized;
                toPath = Rotation(nose, aim);
            }

            // Follow half of a shallow bank and all of a steep one. Near the vertical, bank has no meaning,
            // so the correction fades out instead of spinning the view.
            double magnitude = Math.Abs(roll);
            double follow = SimMath.Lerp(
                SimMath.Lerp(0.5, 1.0, SimMath.SmoothStep(60 * SimMath.Deg2Rad, 150 * SimMath.Deg2Rad, magnitude)),
                SimMath.Lerp(CalmLean, 1.0, SimMath.SmoothStep(95 * SimMath.Deg2Rad, 160 * SimMath.Deg2Rad, magnitude)), _calm);
            double vertical = SimMath.SmoothStep(55 * SimMath.Deg2Rad, 80 * SimMath.Deg2Rad, Math.Abs(pitch));
            double correction = roll * (follow - 1) * (1 - vertical);
            return (toPath * s.attitude * Quatd.FromAxisAngle(new Vec3d(1, 0, 0), correction)).Normalized;
        }

        private static Quatd Rotation(in Vec3d from, in Vec3d to)
        {
            Vec3d axis = Vec3d.Cross(from, to);
            double sin = axis.Magnitude;
            return sin < 1e-9 ? Quatd.Identity : Quatd.FromAxisAngle(axis, Math.Atan2(sin, Vec3d.Dot(from, to)));
        }

        internal static Vec3d AboveGround(in Vec3d p, IGroundModel ground, double clearance)
        {
            if (ground == null)
            {
                return p;
            }

            return new Vec3d(p.x, p.y, Math.Min(p.z, -(Math.Max(ground.Elevation(p.x, p.y), 0) + clearance)));
        }
    }

    /// <summary>The pilot's head: pressed down by g, thrown by braking, shaken by buffet.</summary>
    public sealed class CockpitCamera : ICameraRig
    {
        private Vec3d _offset;
        private Vec3d _speed;
        private double _time;

        public double FovDeg { get; set; } = 57;
        /// <summary>The seat view looks slightly down, so that both displays are in the picture.</summary>
        public double TiltDeg { get; set; } = 5.5;

        public void Reset(in CameraSubject s)
        {
            _offset = _speed = Vec3d.Zero;
        }

        public CameraPose Update(in CameraSubject s, in LookOffset look, double dt)
        {
            _time += dt;
            var target = new Vec3d(
                SimMath.Clamp(-0.020 * s.axialG, -0.05, 0.05),
                SimMath.Clamp(-0.030 * s.lateralG, -0.03, 0.03),
                SimMath.Clamp(0.0045 * (s.loadFactor - 1), -0.02, 0.035));
            // Critically damped spring, stepped finely enough to stay stable at 20 fps.
            const double Stiffness = 90;
            double damping = 2 * Math.Sqrt(Stiffness);
            int steps = Math.Max(1, (int)Math.Ceiling(dt / 0.01));
            double h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _speed += (Stiffness * (target - _offset) - damping * _speed) * h;
                _offset += _speed * h;
            }

            Vec3d eye = s.position + s.attitude.Rotate(s.pilotEye + _offset);
            Quatd view = s.attitude;
            double pitch = -TiltDeg * SimMath.Deg2Rad;
            if (look.Active)
            {
                view *= Quatd.FromAxisAngle(new Vec3d(0, 0, 1), look.yaw);
                // Looking around levels the view: the tilt only serves the displays ahead.
                pitch = pitch * Math.Max(0, Math.Cos(look.yaw)) + look.pitch;
            }

            view = (view * Quatd.FromAxisAngle(new Vec3d(0, 1, 0), pitch)).Normalized;

            eye = Shake.Apply(eye, view, s.shake * 0.010, _time);
            return new CameraPose { position = eye, attitude = view, fovDeg = FovDeg };
        }
    }

    /// <summary>Stands beside the flight path, watches the aircraft go past, then moves ahead again.</summary>
    public sealed class FlybyCamera : ICameraRig
    {
        private Vec3d _stand;
        private Quatd _attitude;
        private double _age;
        private int _side = 1;
        private bool _placed;

        public void Reset(in CameraSubject s)
        {
            _placed = false;
        }

        public CameraPose Update(in CameraSubject s, in LookOffset look, double dt)
        {
            Vec3d away = s.position - _stand;
            _age += dt;
            bool gone = Vec3d.Dot(away, s.velocity) > 0 && away.Magnitude > 420;
            if (!_placed || gone || _age > 14)
            {
                Place(s);
            }

            Vec3d line = s.position - _stand;
            Quatd wanted = LookAlong(line);
            _attitude = _age <= dt ? wanted : Quatd.Slerp(_attitude, wanted, 1 - Math.Exp(-14 * dt));
            double fov = SimMath.Clamp(2 * Math.Atan(13 / Math.Max(20, line.Magnitude)) * SimMath.Rad2Deg * 1.6, 5, 52);
            return new CameraPose { position = _stand, attitude = _attitude, fovDeg = fov };
        }

        private void Place(in CameraSubject s)
        {
            double speed = Math.Max(s.velocity.Magnitude, 12);
            Vec3d along = s.velocity.Magnitude > 3 ? s.velocity / s.velocity.Magnitude : s.attitude.Rotate(new Vec3d(1, 0, 0));
            Vec3d side = new Vec3d(-along.y, along.x, 0).Normalized;
            _side = -_side;
            _stand = s.position + along * Math.Min(speed * 2.6, 520) + side * (_side * 26) + new Vec3d(0, 0, 5);
            _stand = ChaseCamera.AboveGround(_stand, s.ground, 1.8);
            _age = 0;
            _placed = true;
        }

        internal static Quatd LookAlong(in Vec3d line)
        {
            double horizontal = Math.Sqrt(line.x * line.x + line.y * line.y);
            return Quatd.FromEuler(0, Math.Atan2(-line.z, Math.Max(horizontal, 1e-6)), Math.Atan2(line.y, line.x));
        }
    }

    /// <summary>Lets go of an aircraft that is lost, stays with what is left of it and circles it slowly.</summary>
    public sealed class WreckCamera : ICameraRig
    {
        private const double Distance = 62;
        private const double Height = 19;
        private const double FallingDistance = 38;
        private const double FallingHeight = 9;
        /// <summary>Radians per second around the wreck.</summary>
        private const double Drift = 0.045;
        /// <summary>
        /// The view stays within this angle, in radians, of the side from which the smoke comes, or it would hide what there is to see.
        /// </summary>
        private const double ClearOfSmoke = 1.05;

        private double _yaw;
        private double _time;
        private double _ground;
        private Vec3d _followed;

        /// <summary>Where the view was at the moment of the crash.</summary>
        public CameraPose From { get; set; }

        public void Reset(in CameraSubject s)
        {
            if (From.fovDeg < 1)
            {
                // Nothing was shown before: start on the circle.
                var offset = new Vec3d(-Distance, 0, -Height);
                From = new CameraPose { position = s.position + offset, attitude = FlybyCamera.LookAlong(offset * -1), fovDeg = 46 };
            }

            Vec3d back = From.position - s.position;
            _yaw = Math.Atan2(back.y, back.x);
            _time = 0;
            _ground = s.falling ? 0 : 1;
            _followed = s.position;
        }

        public CameraPose Update(in CameraSubject s, in LookOffset look, double dt)
        {
            _time += dt;
            _ground = SimMath.Damp(_ground, s.falling ? 0 : 1, 1.2, dt);
            // What tumbles and bounces is followed smoothly, and never lost.
            Vec3d expected = _followed + s.velocity * dt;
            _followed = Vec3d.Lerp(expected, s.position, 1 - Math.Exp(-6 * dt));
            _yaw += Drift * dt;
            // Smoke goes with the wind. What still slides also leaves it behind.
            Vec3d drift = s.wind - s.velocity;
            if (drift.x * drift.x + drift.y * drift.y > 0.25)
            {
                double downwind = SimMath.WrapPi(_yaw - Math.Atan2(-drift.y, -drift.x));
                double excess = downwind - SimMath.Clamp(downwind, -ClearOfSmoke, ClearOfSmoke);
                _yaw -= excess * (1 - Math.Exp(-0.9 * _ground * dt));
            }

            double distance = SimMath.Lerp(FallingDistance, Distance, _ground), yaw = _yaw + look.yaw;
            double up = SimMath.Clamp(SimMath.Lerp(FallingHeight, Height, _ground) - look.pitch * 60, 4, 85);
            Vec3d goal = _followed + new Vec3d(Math.Cos(yaw) * distance, Math.Sin(yaw) * distance, -up);
            Vec3d position = Vec3d.Lerp(From.position, goal, 1 - Math.Exp(-1.5 * _time));
            position = ChaseCamera.AboveGround(position, s.ground, 2.5);
            Quatd wanted = FlybyCamera.LookAlong(_followed + new Vec3d(0, 0, -5 * _ground) - position);
            return new CameraPose
            {
                position = position,
                attitude = Quatd.Slerp(From.attitude, wanted, SimMath.SmoothStep(0, 0.9, _time)),
                fovDeg = SimMath.Lerp(From.fovDeg, 46, SimMath.SmoothStep(0, 1.5, _time)),
            };
        }
    }

    /// <summary>Turns around the aircraft. Used in menus.</summary>
    public sealed class OrbitCamera : ICameraRig
    {
        private double _yaw;
        private double _time;

        public double Distance { get; set; } = 19;
        public double Elevation { get; set; } = 0.16;
        /// <summary>Radians per second of slow drift.</summary>
        public double Drift { get; set; } = 0.06;
        /// <summary>Radians by which the view looks past the aircraft, so that it stands beside a menu. Positive: aircraft on the right.</summary>
        public double Aside { get; set; }

        public void Reset(in CameraSubject s)
        {
            s.attitude.ToEuler(out _, out _, out double heading);
            _yaw = heading + 0.75 * Math.PI;
            _time = 0;
        }

        public CameraPose Update(in CameraSubject s, in LookOffset look, double dt)
        {
            _time += dt;
            double yaw = _yaw + Drift * _time + look.yaw;
            double up = SimMath.Clamp(Elevation - look.pitch, -0.35, 1.3);
            var from = new Vec3d(Math.Cos(yaw) * Math.Cos(up), Math.Sin(yaw) * Math.Cos(up), -Math.Sin(up));
            Vec3d position = ChaseCamera.AboveGround(s.position + from * Distance, s.ground, 0.7);
            Quatd attitude = Quatd.FromAxisAngle(new Vec3d(0, 0, 1), -Aside) * FlybyCamera.LookAlong(s.position - position);
            return new CameraPose { position = position, attitude = attitude, fovDeg = 40 };
        }
    }

    /// <summary>Stands where a scene wants it, looks at what the scene is about, and travels a little while people talk.</summary>
    public sealed class SceneCamera : ICameraRig
    {
        /// <summary>Lower than this above the ground no scene looks good, metres.</summary>
        private const double Lowest = 0.6;

        private double _time;

        public Vec3d From { get; set; }
        public Vec3d At { get; set; }
        public double Fov { get; set; } = 40;
        /// <summary>Metres per second to the right. It gets slower and slower, so that a long talk does not end somewhere else.</summary>
        public double Drift { get; set; }

        public void Reset(in CameraSubject s) => _time = 0;

        public CameraPose Update(in CameraSubject s, in LookOffset look, double dt)
        {
            _time += dt;
            const double Settles = 20;
            double gone = Drift * Settles * (1 - Math.Exp(-_time / Settles));
            Vec3d to = At - From, right = Vec3d.Cross(new Vec3d(0, 0, 1), to).Normalized;
            Vec3d position = ChaseCamera.AboveGround(From + right * gone, s.ground, Lowest);
            return new CameraPose { position = position, attitude = FlybyCamera.LookAlong(At - position), fovDeg = Fov };
        }
    }

    /// <summary>
    /// Hangs in the air behind the fence for the bombs and looks down on all of it, with the way the aircraft flies up the screen. It goes
    /// along with the fence, so the ground slides by below. Once a bomb is on its way it goes down to where that bomb lands.
    /// </summary>
    public sealed class BombCamera : ICameraRig
    {
        /// <summary>How steeply it looks down, radians. Where a hill is in the way it goes higher.</summary>
        private const double Down = 0.82;
        private const double Steepest = 1.35;
        private const double OverHills = 0.12;
        /// <summary>It hangs so many times as far away as the circle that it shows is wide to one side.</summary>
        private const double Share = 2.65;
        /// <summary>It looks this far past the middle, as a share of its distance: what comes is worth more room than what has gone by.</summary>
        private const double Beyond = 0.02;
        private const double View = 48;
        private const double Follow = 6;
        /// <summary>The ground below goes up and down faster than anybody wants to be carried.</summary>
        private const double Rise = 1.6;
        /// <summary>How fast it comes nearer or goes farther away, over the fence and down with a bomb.</summary>
        private const double Zoom = 2;
        private const double Dive = 5;

        private Vec3d _mark;
        private double _heading;
        private double _distance;
        private double _down;

        public void Reset(in CameraSubject s)
        {
            _mark = s.mark;
            _heading = Heading(s, 0);
            _distance = Share * s.markRadius;
            _down = Clear(s, _mark);
        }

        public CameraPose Update(in CameraSubject s, in LookOffset look, double dt)
        {
            // Without the way it makes in a frame it would always lag behind by a good deal of the picture.
            Vec3d along = s.markGoesAlong ? new Vec3d(s.velocity.x, s.velocity.y, 0) : Vec3d.Zero;
            double high = SimMath.Damp(_mark.z, s.mark.z, Rise, dt);
            _mark = Vec3d.Lerp(_mark + along * dt, s.mark, 1 - Math.Exp(-Follow * dt));
            _mark.z = high;
            _heading += SimMath.WrapPi(Heading(s, _heading) - _heading) * (1 - Math.Exp(-3 * dt));
            _distance = SimMath.Damp(_distance, Share * s.markRadius, s.markGoesAlong ? Zoom : Dive, dt);
            _down = SimMath.Damp(_down, Clear(s, _mark), 5, dt);
            var ahead = new Vec3d(Math.Cos(_heading), Math.Sin(_heading), 0);
            Vec3d position = _mark - ahead * (_distance * Math.Cos(_down)) + new Vec3d(0, 0, -_distance * Math.Sin(_down));
            position = ChaseCamera.AboveGround(position, s.ground, 15);
            Quatd aside = Quatd.FromAxisAngle(new Vec3d(0, 0, 1), -Math.Atan(s.markRight * Math.Tan(0.5 * View * SimMath.Deg2Rad)));
            return new CameraPose { position = position, attitude = FlybyCamera.LookAlong(_mark + ahead * (Beyond * _distance) - position) * aside, fovDeg = View };
        }

        private static double Heading(in CameraSubject s, double before)
            => s.velocity.x * s.velocity.x + s.velocity.y * s.velocity.y > 1 ? Math.Atan2(s.velocity.y, s.velocity.x) : before;

        // As steep as it takes to look over the hills behind the mark.
        private double Clear(in CameraSubject s, in Vec3d mark)
        {
            double down = Down;
            const int Looks = 8;
            for (int i = 1; i <= Looks && s.ground != null; i++)
            {
                double back = _distance * i / Looks;
                double rise = s.ground.Elevation(mark.x - back * Math.Cos(_heading), mark.y - back * Math.Sin(_heading)) + mark.z;
                down = Math.Max(down, Math.Atan2(rise, back) + OverHills);
            }

            return Math.Min(down, Steepest);
        }
    }

    internal static class Shake
    {
        // A few incommensurate sines: cheap, smooth and without a visible period.
        public static Vec3d Apply(in Vec3d position, in Quatd view, double amplitude, double time)
        {
            if (amplitude < 1e-5)
            {
                return position;
            }

            double a = Math.Sin(time * 71.3) + 0.6 * Math.Sin(time * 113.7 + 1.3);
            double b = Math.Sin(time * 83.9 + 0.7) + 0.6 * Math.Sin(time * 127.1 + 2.1);
            return position + view.Rotate(new Vec3d(0, amplitude * 0.5 * a, amplitude * 0.6 * b));
        }
    }
}
