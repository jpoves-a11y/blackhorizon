using System;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// The view of the bomb. Holding the button opens it, letting go drops the bomb on the mark, and a finger that slides away from the
    /// button closes it without one. A short tap drops at once and opens nothing. While it is open the joystick pushes the mark over the
    /// ground, and the aircraft flies on level by itself and turns gently towards it.
    /// </summary>
    public sealed class BombAim
    {
        /// <summary>
        /// Seconds until the thumb pushes with full strength. It was steering the aircraft a moment ago, and the mark should not run off
        /// with that.
        /// </summary>
        private const double IntoHand = 0.5;
        /// <summary>How the aircraft turns towards the mark: so much per radian that it is off to one side, and never harder than this.</summary>
        private const double TurnPerRadian = 1.3;
        private const double MostTurn = 0.4;
        /// <summary>So many times the display says how it works. After that the player knows.</summary>
        private const int Lessons = 4;

        private readonly FlightSession _session;
        private readonly Battle _battle;
        private readonly double _holdSeconds;
        private double _held;
        private double _open;
        private bool _key;
        private bool _spent;
        private int _on;
        private int _times;

        /// <summary>The player aims, and sees the mark from close by.</summary>
        public bool Open { get; private set; }
        /// <summary>The player has not done it often yet.</summary>
        public bool New => _times <= Lessons;
        /// <summary>-1..1, which way the aircraft turns meanwhile.</summary>
        public double Turn { get; private set; }
        /// <summary>0..1, how strongly the thumb pushes the mark.</summary>
        public double Hand => SimMath.SmoothStep(0, IntoHand, _open);

        internal BombAim(FlightSession session, Battle battle)
        {
            _session = session;
            _battle = battle;
            _holdSeconds = battle.Config.bomb.holdSeconds;
        }

        internal void Reset()
        {
            Open = _key = _spent = false;
            _held = _open = 0;
            _on = -1;
        }

        /// <summary>At the beginning of a frame: what the button says, on the glass or under a key.</summary>
        /// <param name="may">The aircraft is in a state in which nobody has to look after it.</param>
        internal void Read(bool key, bool may, double dt)
        {
            if (_key && !key)
            {
                if (!_spent)
                {
                    _session.Use(ControlCommand.DropBomb);
                }

                _spent = false;
            }

            _key = key;
            bool held = _session.Controls.Touch.BombHeld || key && !_spent;
            _held = held ? _held + dt : 0;
            may &= _battle.Mark.Shown;
            if (Open && !may)
            {
                Cancel(said: false);
            }
            else if (!Open && may && _held > _holdSeconds)
            {
                Open = true;
                _times++;
                _open = 0;
                _on = -1;
                _session.Raise(SessionCue.Click);
            }

            if (!Open)
            {
                Turn = 0;
                return;
            }

            _open += dt;
            Vec3d to = (_battle.Mark.Held ? _battle.Mark.Chosen : _battle.Mark.Place) - _session.Position;
            Turn = SimMath.Clamp(TurnPerRadian * SimMath.WrapPi(Math.Atan2(to.y, to.x) - _session.Aircraft.Telemetry.track), -MostTurn, MostTurn);
        }

        /// <summary>After the fight has answered: whoever has let go looks ahead again.</summary>
        internal void Settle()
        {
            Open &= _held > 0;
            if (!Open)
            {
                return;
            }

            // One hears the mark take hold of a target.
            int on = _battle.Mark.On;
            if (on >= 0 && on != _on)
            {
                _session.Raise(SessionCue.LockedOn);
            }

            _on = on;
        }

        /// <summary>No bomb after all. The button has to be pressed anew.</summary>
        /// <param name="said">The player wanted it that way and gets an answer.</param>
        internal void Cancel(bool said)
        {
            Open = false;
            _held = 0;
            _spent = _key;
            _session.Controls.Touch.ForgetBomb();
            if (said)
            {
                _session.Combat.Notice(CombatNotice.Cancelled);
                _session.Raise(SessionCue.Click);
            }
        }
    }
}
