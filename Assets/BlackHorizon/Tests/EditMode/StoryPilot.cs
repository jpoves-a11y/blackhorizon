using System;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;

namespace BlackHorizon.Tests
{
    /// <summary>
    /// Flies any flight of the story: it does what the task asks for, with the thumbs of the <see cref="SyntheticPilot"/>. It is a patient
    /// player of modest talent. What it can finish, somebody who has read the goal can finish too.
    /// </summary>
    internal sealed class StoryPilot
    {
        private const double Low = 95;
        private const double Usual = 420;
        private readonly FlightSession _session;
        private double _shotAt = -9;
        private double _tapped;
        private bool _shooting;
        private bool _landing;
        private bool _rolling;

        public SyntheticPilot Hands { get; }
        private Mission Mission => _session.Story;
        private Battle Battle => _session.Combat.Battle;
        private TouchControls Glass => _session.Controls.Touch;
        private const int TriggerThumb = 9;

        public StoryPilot(FlightSession session)
        {
            _session = session;
            Hands = new SyntheticPilot(session);
        }

        /// <summary>Everything for the next frame. Call it before each one.</summary>
        public void Think()
        {
            FlightTelemetry t = Hands.See;
            Mission m = Mission;
            if (m.Frozen || m.Choice != null)
            {
                // Both take the thumbs off the glass.
                Shoot(false);
                Hands.LetGo();
                Hands.ReleaseBrake();
                m.NextLine();
                return;
            }

            bool down = m.Asks("landed", out _) || m.Asks("stopped", out _);
            if (t.weightOnWheels)
            {
                Shoot(false);
                OnTheRunway(t, down);
                return;
            }

            _rolling = false;
            if (m.Asks("brake", out _))
            {
                Level(t);
                Hands.HoldBrake();
                return;
            }

            Hands.ReleaseBrake();
            if (down)
            {
                Shoot(false);
                Land(t);
                return;
            }

            _landing = false;
            if (_session.Controls.GearDown && t.radarAltitudeFt > 250 && Hands.Seconds > _tapped + 2)
            {
                _tapped = Hands.Seconds;
                Hands.Tap(WidgetId.Gear);
            }

            if (m.Asks("airborne", out _))
            {
                Hands.Throttle(1);
                Hands.HoldPath(0.13, 0);
                return;
            }

            if (Foe(out int foe) && (!m.Asks("reach", out _) && !m.Asks("wrecked", out _) || Vec3d.Distance(Battle.Foes.Middle(foe), _session.Position) < 2500))
            {
                Hunt(foe);
                return;
            }

            Shoot(false);
            if (m.Asks("stay", out Vec3d at) || m.Asks("behind", out at))
            {
                Follow(at, m.Asks("behind", out _));
            }
            else if (m.Asks("drop", out at) || m.Asks("wrecked", out at))
            {
                Deliver(at);
            }
            else if (m.Asks("reach", out at) || m.Asks("photo", out at) || m.Asks("near", out at) || m.Asks("search", out at))
            {
                GoTo(at);
            }
            else if (m.Asks("low", out _))
            {
                GoTo(_session.Position + Flat(_session.Aircraft.State.velocity) * 20 + new Vec3d(0, 0, 900));
            }
            else if (m.Marker(out at, out _))
            {
                Follow(at, false);
            }
            else
            {
                // Nobody wants anything: around in a wide circle.
                Hands.Throttle(0.5);
                Hands.HoldPath(Clear(0), 0.22);
            }
        }

        private void OnTheRunway(in FlightTelemetry t, bool down)
        {
            if (down && t.groundSpeedKnots > 1)
            {
                if (!_rolling)
                {
                    _rolling = true;
                    Hands.LetGo();
                }

                Hands.Throttle(0);
                Hands.HoldBrake();
                return;
            }

            Vec3d way = _session.Runway.direction;
            double course = Math.Atan2(way.y, way.x);
            Hands.Throttle(1);
            Hands.Stick(t.calibratedKnots > 145 ? (10 * SimMath.Deg2Rad - t.pitch) * 5 : 0, SimMath.WrapPi(course - t.heading) * 2);
        }

        private void Level(in FlightTelemetry t)
        {
            Hands.Throttle(0.55);
            Hands.HoldPath(Clear(0), 0);
        }

        // Up over whatever stands in the way, however low the goal is.
        private double Clear(double gamma)
        {
            Vec3d at = _session.Position, v = _session.Aircraft.State.velocity;
            double fast = Math.Max(60, Math.Sqrt(v.x * v.x + v.y * v.y)), keep = Mission.Hides > 0 ? Low : 170;
            for (double s = 1; s <= 13; s += 1.5)
            {
                double ground = _session.Ground.Elevation(at.x + v.x * s, at.y + v.y * s);
                gamma = Math.Max(gamma, Math.Atan2(ground + keep + at.z, fast * s));
            }

            return Math.Min(gamma, 0.6);
        }

        private static Vec3d Flat(in Vec3d v) => new Vec3d(v.x, v.y, 0);

        private double Bearing(in Vec3d to) => SimMath.WrapPi(Math.Atan2(to.y, to.x) - Hands.See.track);

        private void GoTo(Vec3d at)
        {
            double hides = Mission.Hides;
            if (hides > 0)
            {
                at.z = -(_session.Ground.Elevation(_session.Position.x, _session.Position.y) + Low);
            }

            Vec3d to = at - _session.Position;
            double far = Math.Sqrt(to.x * to.x + to.y * to.y), off = Bearing(to);
            // Too close to turn into it: fly on for a while.
            if (far < 1500 && Math.Abs(off) > 0.9 && Math.Abs(off) < 2.6)
            {
                off = 0;
            }

            Hands.Throttle(Math.Abs(off) > 0.5 ? 0.45 : 0.62);
            Hands.HoldPath(Clear(SimMath.Clamp(Math.Atan2(-to.z, Math.Max(far, 600)), -0.22, 0.22)), off);
        }

        // A little behind and below somebody, at their speed.
        private void Follow(in Vec3d at, bool behind)
        {
            Vec3d speed = SpeedOf(at), ahead = speed.Magnitude > 30 ? Flat(speed) * (1 / Math.Max(1, Flat(speed).Magnitude)) : new Vec3d();
            Vec3d goal = at - ahead * (behind ? 330 : 190) + (behind ? new Vec3d() : new Vec3d(-ahead.y, ahead.x, 0) * 60);
            Vec3d to = goal - _session.Position;
            double gap = Vec3d.Dot(to, ahead), going = _session.Aircraft.State.velocity.Magnitude;
            double wish = speed.Magnitude + SimMath.Clamp(gap * 0.09, -45, 90);
            double lever = SimMath.Clamp(0.5 + (wish - going) * 0.02, 0.05, 1);
            Vec3d aim = goal + ahead * Math.Max(400, 3 * going) - _session.Position;
            if (speed.Magnitude < 40)
            {
                GoTo(at);
                return;
            }

            Hands.Throttle(lever);
            if (gap < -500 && going > speed.Magnitude + 10)
            {
                Hands.HoldBrake();
            }

            Hands.HoldPath(Clear(SimMath.Clamp(Math.Atan2(-to.z, Math.Max(500, Flat(aim).Magnitude)), -0.25, 0.25)), Bearing(aim));
        }

        private Vec3d SpeedOf(in Vec3d at)
        {
            for (int i = 0; i < MissionCast.Most; i++)
            {
                if (Mission.Cast[i].there && Vec3d.Distance(Mission.Cast[i].position, at) < 30)
                {
                    return Mission.Cast[i].velocity;
                }
            }

            for (int i = 0; i < FighterSet.Most; i++)
            {
                if (Battle.Fighters[i].Flies && Vec3d.Distance(Battle.Fighters[i].position, at) < 30)
                {
                    return Battle.Fighters[i].Velocity;
                }
            }

            return default;
        }

        private bool Foe(out int foe)
        {
            foe = -1;
            double best = double.MaxValue;
            for (int i = 0; i < FighterSet.Most && !Battle.Locked && !Battle.Parcels && Mission.Weapons == WeaponMode.Free; i++)
            {
                Fighter f = Battle.Fighters[i];
                double far = Vec3d.Distance(f.position, _session.Position);
                if (f.Flies && !f.harmless && f.mood != FighterMood.Leaving && far < best && far < 14000)
                {
                    best = far;
                    foe = Battle.Foes.OfFighter(i);
                }
            }

            if (foe < 0 && Battle.Targets.Count > 0 && Mission.Asks("destroyed", out _) && Mission.Weapons == WeaponMode.Free)
            {
                for (int i = 0; i < Battle.Targets.Count; i++)
                {
                    double far = Vec3d.Distance(Battle.Targets[i].position, _session.Position);
                    if (Battle.Targets[i].health > 0 && far < best)
                    {
                        best = far;
                        foe = i;
                    }
                }
            }

            return foe >= 0;
        }

        private void Hunt(int foe)
        {
            Vec3d at = Battle.Foes.Middle(foe), to = at - _session.Position;
            bool ground = foe < Battle.Targets.Count;
            double far = to.Magnitude, off = Bearing(to);
            if (ground && far < 900 && Math.Abs(off) > 0.6 || ground && far < 500)
            {
                Hands.Throttle(0.7);
                Hands.HoldPath(Clear(0.1), 0);
                Shoot(false);
                return;
            }

            // Side by side with somebody one turns in a wide circle: slower turns tighter.
            Hands.Throttle(ground ? 0.55 : Math.Abs(off) > 0.8 && far < 2500 ? 0.25 : far > 2500 ? 1 : 0.6);
            Hands.HoldPath(Clear(SimMath.Clamp(Math.Atan2(-to.z, Math.Sqrt(to.x * to.x + to.y * to.y)), -0.5, 0.5)), off);
            AimCircle aim = Battle.Aim;
            Shoot(aim.Target >= 0 && far < Battle.Config.cannon.reach);
            if (aim.Full && Hands.Seconds > _shotAt + 1.2)
            {
                _shotAt = Hands.Seconds;
                Hands.Tap(WidgetId.Missile);
            }

            if (Battle.Danger.incoming && Hands.Seconds > _tapped + 1.5)
            {
                _tapped = Hands.Seconds;
                Hands.Tap(WidgetId.Flares);
            }
        }

        private void Shoot(bool now)
        {
            if (now == _shooting)
            {
                return;
            }

            _shooting = now;
            ControlWidget w = Glass.Find(WidgetId.Cannon);
            if (now)
            {
                Glass.TouchDown(TriggerThumb, w.X, w.Y);
            }
            else
            {
                Glass.TouchUp(TriggerThumb);
            }
        }

        // Straight over the place at a moderate height, and the button as soon as the fence lies on it.
        private void Deliver(in Vec3d at)
        {
            Vec3d to = at - _session.Position;
            double far = Math.Sqrt(to.x * to.x + to.y * to.y), off = Bearing(to);
            double high = _session.Ground.Elevation(at.x, at.y) + 380;
            off = far < 2200 && Math.Abs(off) > 0.8 && Math.Abs(off) < 2.7 ? 0 : off;
            Hands.Throttle(0.4);
            Hands.HoldPath(Clear(SimMath.Clamp((high + _session.Position.z) * 0.0012, -0.2, 0.2)), off);
            Vec3d mark = Battle.Mark.Place - at;
            if (Battle.Mark.Shown && mark.x * mark.x + mark.y * mark.y < 90 * 90 && Hands.Seconds > _shotAt + 3)
            {
                _shotAt = Hands.Seconds;
                Hands.Tap(WidgetId.Bomb);
            }
        }

        private void Land(in FlightTelemetry t)
        {
            RunwayGuide runway = _session.Runway;
            Vec3d way = runway.direction, right = new Vec3d(-way.y, way.x, 0), from = runway.threshold;
            Vec3d to = _session.Position - from;
            double before = -Vec3d.Dot(to, way), aside = Vec3d.Dot(to, right), course = Math.Atan2(way.y, way.x);
            bool lined = before > 700 && Math.Abs(aside) < 0.22 * before + 60 && Math.Abs(SimMath.WrapPi(t.track - course)) < 0.7;
            _landing |= lined && before < 9500;
            if (_landing)
            {
                if (!_session.Controls.GearDown && !_session.Controls.GearWaiting && Hands.Seconds > _tapped + 2)
                {
                    _tapped = Hands.Seconds;
                    Hands.Tap(WidgetId.Gear);
                }

                Hands.Throttle(t.radarAltitudeFt < 25 ? 0 : 0.35);
                Hands.FlyApproach(runway);
                _landing = before > -1800 && Math.Abs(aside) < 700;
                return;
            }

            // Around to the beginning of the way down. From the far side first past it, a good way to one side.
            double side = aside >= 0 ? 1 : -1;
            Vec3d goal = before > 5500 ? from - way * 5200 + new Vec3d(0, 0, -300)
                : from - way * 8200 + right * (side * (before < 2500 ? 3200 : 1500)) + new Vec3d(0, 0, -Usual);
            GoTo(goal);
        }
    }
}
