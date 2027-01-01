using System;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Connects the arcade fight with the flight. Buttons and the pose of the aircraft go in; smoke, sounds, damage, messages and the
    /// shaking of the camera come out. The rules themselves are in <see cref="Combat.Battle"/>.
    /// </summary>
    public sealed class CombatDirector
    {
        private const double NoticeSeconds = 2.6;
        private const double NoticeFades = 0.5;
        /// <summary>A held button that has nothing left complains this often, not with every shot.</summary>
        private const double BetweenComplaints = 0.7;
        private const double BombSize = 1.7;
        private const double WreckSize = 1.5;
        private const double FighterSize = 1.25;
        private const double CrashSize = 1.8;
        private const double ShakeFades = 3.2;

        private readonly FlightSession _session;
        private readonly CombatEffects _effects;
        private double _time;
        private double _sinceShot;
        private double _sinceComplaint;
        private double _beep;
        private Vec3d _muzzle;
        private CombatNotice _notice;
        private double _noticeAge;
        private int _points;
        private ulong _flights;

        public Battle Battle { get; }
        public BombAim Bombing { get; }
        public CombatLights Lights { get; } = new CombatLights();
        public CombatModels Models { get; } = new CombatModels();
        /// <summary>0..1, how much what has just happened shakes the camera.</summary>
        public double Shake { get; private set; }

        /// <summary>What the display says at the moment about something that has just happened.</summary>
        public CombatNotice Says => _noticeAge < NoticeSeconds ? _notice : CombatNotice.None;

        internal CombatDirector(FlightSession session, WeaponsConfig weapons)
        {
            _session = session;
            Battle = new Battle(weapons, TargetSites.CalderCoast, session.Ground) { Difficulty = Difficulty.Easy };
            Bombing = new BombAim(session, Battle);
            _effects = session.Trails.Combat = new CombatEffects(session.Trails.Puffs, Battle);
            session.Controls.Touch.Armed = true;
            Begin();
        }

        /// <param name="story">Nobody comes unless the story sends them.</param>
        /// <param name="targets">There is something on the islands that shoots.</param>
        internal void Begin(bool story = false, bool targets = true)
        {
            Battle.Scripted = story;
            Battle.Targets.Wanted = targets;
            Battle.Locked = Battle.Parcels = false;
            Battle.Reset(20340611 + _flights++);
            Bombing.Reset();
            _sinceShot = _sinceComplaint = 1000;
            _beep = Shake = 0;
            _notice = CombatNotice.None;
            Show(0);
        }

        /// <summary>Whether the aircraft was missing something that it now has again.</summary>
        internal bool Rearm()
        {
            bool missing = !Battle.Loaded;
            Battle.FillUp();
            if (missing)
            {
                Notice(CombatNotice.Loaded);
            }

            return missing;
        }

        /// <param name="player">What the player is doing. Where the aircraft is comes from the session.</param>
        internal void Update(PlayerState player, double dt)
        {
            _time += dt;
            _sinceShot += dt;
            _sinceComplaint += dt;
            // "It flies past: shoot!" stays until it has flown past.
            _noticeAge += _notice == CombatNotice.ShakenOff && Battle.Fighters.OneRushesPast ? 0 : dt;
            Shake *= Math.Exp(-ShakeFades * dt);
            player.position = _session.Position;
            player.velocity = _session.Aircraft.State.velocity;
            player.attitude = _session.Attitude;
            player.height = -player.position.z - _session.Ground.Elevation(player.position.x, player.position.y);
            player.aiming = Bombing.Open;
            player.marking = Bombing.Marking;
            player.pushAhead = Bombing.Hand * _session.Controls.PushAhead;
            player.pushRight = Bombing.Hand * _session.Controls.PushRight;
            player.dazed = _session.Aircraft.Damage.Felt(AirframeZone.Nose);
            Battle.Update(player, dt);
            for (int i = 0; i < Battle.EventCount; i++)
            {
                React(Battle.Event(i));
            }

            Bombing.Settle();
            Beep(dt);
            Show(dt);
        }

        internal void Show(double dt)
        {
            Mission story = _session.Story;
            Vec3d eye = story == null || story.Sight == MissionSight.Flight ? _session.Position : _session.Camera.Pose.position;
            Lights.Update(Battle, _session.Trails.Wounds, _effects, _time, _sinceShot, _muzzle, _session.Position, _session.Attitude, eye, story?.Cast);
            Models.Update(Battle, eye, story?.Cast);
            TouchControls touch = _session.Controls.Touch;
            Stock(touch, WidgetId.Cannon, Battle.Cannon, Battle.Cannon.Share, Battle.Aim.CannonReaches);
            Stock(touch, WidgetId.Missile, Battle.Missiles, Battle.Missiles.Refill, Battle.Aim.Full);
            Stock(touch, WidgetId.Bomb, Battle.Bombs, Battle.Bombs.Refill, Battle.Mark.Ready);
            Stock(touch, WidgetId.Flares, Battle.Flares, Battle.Flares.Refill, Battle.Danger.incoming);
        }

        private static void Stock(TouchControls touch, WidgetId id, WeaponStock stock, double refill, bool ready)
            => touch.ShowStock(id, stock.Left, refill, ready && stock.Left > 0);

        private void React(in BattleEvent e)
        {
            switch (e.kind)
            {
                case BattleEventKind.CannonShot:
                    _sinceShot = 0;
                    _muzzle = e.position;
                    Shake = Math.Max(Shake, 0.10);
                    _session.Raise(SessionCue.CannonShot);
                    break;
                case BattleEventKind.MissileAway:
                    _effects.Leave(e.position, _session.Aircraft.State.velocity, fromGround: false);
                    Shake = Math.Max(Shake, 0.18);
                    _session.Raise(SessionCue.MissileAway);
                    break;
                case BattleEventKind.BombAway:
                    _session.Raise(SessionCue.BombAway);
                    break;
                case BattleEventKind.FlaresAway:
                    _session.Raise(SessionCue.FlaresAway);
                    break;
                case BattleEventKind.RingFull when !Bombing.Open:
                    // Down at the mark the same sound says that the bomb has a target.
                    _session.Raise(SessionCue.LockedOn);
                    break;
                case BattleEventKind.NotReady:
                    Complain(Battle.Aim.Target >= 0 ? CombatNotice.NotReady : CombatNotice.NoTarget);
                    break;
                case BattleEventKind.Empty:
                    Complain(CombatNotice.Empty);
                    break;
                case BattleEventKind.TooLow:
                    Complain(CombatNotice.TooLow);
                    break;
                case BattleEventKind.ShotLanded:
                    _effects.Land(e.position, e.target >= 0, OnWater(e.position));
                    break;
                case BattleEventKind.Boom when Battle.Parcels && e.weapon == Weapon.Bomb:
                    _effects.Unpack(e.position, OnWater(e.position));
                    _session.Raise(SessionCue.ParcelLanded, 1, e.position);
                    break;
                case BattleEventKind.Boom:
                    Explode(e.position, e.weapon == Weapon.Bomb ? BombSize : 1);
                    break;
                case BattleEventKind.Locked:
                    Complain(CombatNotice.Locked);
                    break;
                case BattleEventKind.GaveUp:
                    Notice(CombatNotice.GaveUp);
                    _session.Raise(SessionCue.Dodged);
                    break;
                case BattleEventKind.WardHit:
                    _effects.Land(e.position, true, false);
                    _session.Raise(SessionCue.Explosion, 0.4, e.position);
                    break;
                case BattleEventKind.TargetDestroyed:
                    Explode(e.position, WreckSize);
                    Notice(CombatNotice.Destroyed, e.score);
                    _session.Log.targetsDestroyed++;
                    _session.Raise(SessionCue.TargetDestroyed, e.score);
                    break;
                case BattleEventKind.AllDestroyed:
                    Notice(CombatNotice.AllDestroyed, Battle.Score);
                    break;
                case BattleEventKind.RocketAway:
                    bool fighter = e.target >= 0 && Battle.Foes.InTheAir(e.target);
                    Vec3d carried = fighter ? Battle.Fighters[Battle.Foes.Fighter(e.target)].Velocity : Vec3d.Zero;
                    _effects.Leave(e.position, carried, fromGround: e.target >= 0 && !fighter);
                    break;
                case BattleEventKind.Dodged:
                case BattleEventKind.Fooled:
                    Notice(e.kind == BattleEventKind.Dodged ? CombatNotice.Dodged : CombatNotice.Fooled);
                    _session.Log.missilesBeaten++;
                    _session.Raise(SessionCue.Dodged);
                    break;
                case BattleEventKind.ShakenOff:
                    Notice(CombatNotice.ShakenOff);
                    _session.Raise(SessionCue.Dodged);
                    break;
                case BattleEventKind.PlayerHit:
                    Suffer(e);
                    break;
                case BattleEventKind.FightersComing:
                    Notice(e.score > 1 ? CombatNotice.FightersComing : CombatNotice.FighterComing);
                    _session.Raise(SessionCue.FightersComing, e.score);
                    break;
                case BattleEventKind.FighterDestroyed:
                    Explode(e.position, FighterSize);
                    Notice(CombatNotice.FighterDown, e.score);
                    _session.Log.fightersDowned++;
                    _session.Raise(SessionCue.TargetDestroyed, e.score);
                    break;
                case BattleEventKind.FighterCrashed:
                    Explode(e.position, CrashSize);
                    break;
                case BattleEventKind.FighterFooled:
                    Notice(CombatNotice.TheirFlares);
                    break;
                case BattleEventKind.FlyBy:
                    _session.Raise(SessionCue.FlyBy, 1, e.position);
                    break;
                case BattleEventKind.SkyClear:
                    Notice(CombatNotice.SkyClear);
                    _session.Raise(SessionCue.SkyClear);
                    break;
            }
        }

        private void Suffer(in BattleEvent e)
        {
            // What has already come off cannot be hit again.
            AirframeDamage damage = _session.Aircraft.Damage;
            AirframePart part = damage.Config(e.part) != null && damage.Has(e.part) ? e.part : AirframePart.Fuselage;
            bool second = e.heavy && e.part == AirframePart.Fuselage;
            _session.Aircraft.Hit(part, e.share, Cause(e.by), _session.Position);
            if (second)
            {
                return;
            }

            Shake = Math.Max(Shake, e.heavy ? 1 : 0.45);
            Notice(CombatNotice.Hit);
            _session.Raise(SessionCue.AircraftHit, e.heavy ? 1 : 0.45, _session.Position);
        }

        private static CrashCause Cause(HitBy by)
        {
            switch (by)
            {
                case HitBy.Gun: return CrashCause.Gunfire;
                case HitBy.FighterGun: return CrashCause.Fighter;
                case HitBy.Fighter: return CrashCause.Aircraft;
                default: return CrashCause.Missile;
            }
        }

        internal void Explode(in Vec3d at, double size)
        {
            double above = -at.z - Math.Max(0, _session.Ground.Elevation(at.x, at.y));
            _effects.Boom(at, size, OnWater(at), above > 3 + 3 * size);
            double away = Vec3d.Distance(at, _session.Ear);
            Shake = Math.Max(Shake, SimMath.Clamp(size * 90 / Math.Max(60, away), 0, 0.8));
            _session.Raise(SessionCue.Explosion, size, at);
        }

        private bool OnWater(in Vec3d at)
        {
            _session.Ground.Sample(at.x, at.y, out GroundSample ground);
            return ground.surface == SurfaceKind.Water;
        }

        private void Complain(CombatNotice notice)
        {
            if (_sinceComplaint < BetweenComplaints)
            {
                return;
            }

            _sinceComplaint = 0;
            Notice(notice);
            _session.Raise(SessionCue.WeaponRefused);
        }

        internal void Notice(CombatNotice notice, int points = 0)
        {
            _notice = notice;
            _points = points;
            _noticeAge = 0;
        }

        // Slow beeps while somebody takes aim or is behind, faster and faster ones while a missile comes.
        private void Beep(double dt)
        {
            Danger danger = Battle.Danger;
            if (!danger.Any)
            {
                _beep = 0;
                return;
            }

            _beep -= dt;
            if (_beep <= 0)
            {
                _beep = danger.incoming ? SimMath.Lerp(0.17, 0.46, SimMath.Clamp01(danger.secondsLeft / 5)) : 0.72;
                _session.Raise(danger.incoming ? SessionCue.MissileComing : SessionCue.Targeted, danger.incoming ? danger.secondsLeft : danger.warning);
            }
        }

        internal CombatFrame Frame(bool flying, bool landing, bool teaching)
        {
            return new CombatFrame
            {
                battle = Battle,
                ground = _session.Ground,
                flying = flying,
                aiming = Bombing.Marking,
                watching = Bombing.Watching,
                // The lesson has words of its own.
                explain = !teaching && Bombing.New,
                moved = Bombing.Moved,
                tilt = _session.Controls.Settings.scheme == ControlScheme.Gyroscope,
                seek = !landing,
                notice = _notice,
                noticeStrength = SimMath.Clamp01((NoticeSeconds - _noticeAge) / NoticeFades),
                points = _points,
            };
        }
    }
}
