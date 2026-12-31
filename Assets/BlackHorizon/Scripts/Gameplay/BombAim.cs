using System;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// The view of the bomb. Holding the button opens it, letting go drops the bomb on the mark, and a finger that slides away from the
    /// button closes it without one. A short tap drops at once and opens nothing. While the button is held the joystick pushes the mark
    /// about inside the fence, and the aircraft, with the fence around it, flies on level by itself and turns gently to the side to which
    /// the thumb pushes. The view stays to see the bomb land, unless the player has something better to do.
    /// </summary>
    public sealed class BombAim
    {
        /// <summary>
        /// Seconds until the thumb pushes with full strength. It was steering the aircraft a moment ago, and the mark should not run off
        /// with that.
        /// </summary>
        private const double IntoHand = 0.5;
        /// <summary>How hard the aircraft turns for a thumb that pushes all the way to one side.</summary>
        private const double MostTurn = 0.4;
        /// <summary>The view stays this many seconds after the bomb has landed, and shows so much around that place, metres.</summary>
        private const double Aftermath = 0.7;
        private const double CloseUp = 85;
        /// <summary>From high up the bomb takes longer. The view goes ahead by this share of the way, so that it never stands still.</summary>
        private const double Ahead = 0.35;
        /// <summary>A thumb that pushes at all, and this far from where it was when the bomb left, wants to steer again.</summary>
        private const double Pushes = 0.25;
        private const double WantsToSteer = 0.5;
        /// <summary>Whoever has pushed for so many seconds has seen how the mark moves.</summary>
        private const double Tried = 0.4;
        /// <summary>So many times the display says how it works. After that the player knows.</summary>
        private const int Lessons = 4;
        /// <summary>Stands for somebody who waits for a parcel, where otherwise the number of a target stands.</summary>
        private const int TheWish = 1000;

        private readonly FlightSession _session;
        private readonly Battle _battle;
        private readonly BombConfig _config;
        private double _held;
        private double _open;
        private double _pushed;
        private bool _key;
        private bool _spent;
        private int _on;
        private int _times;
        private int _drop;
        private double _falls;
        private double _high;
        private Vec3d _landing;
        private double _thumbAhead;
        private double _thumbRight;

        /// <summary>The view is down there, and the aircraft flies by itself.</summary>
        public bool Open { get; private set; }
        /// <summary>The bomb has left, and the view stays to see it land.</summary>
        public bool Watching { get; private set; }
        /// <summary>The button is held, and the thumb pushes the mark.</summary>
        public bool Marking => Open && !Watching;
        /// <summary>The player has not done it often yet.</summary>
        public bool New => _times <= Lessons;
        /// <summary>The mark has been moved this time. What comes next is to let go.</summary>
        public bool Moved => _pushed > Tried;
        /// <summary>-1..1, which way the aircraft turns meanwhile.</summary>
        public double Turn { get; private set; }
        /// <summary>0..1, how strongly the thumb pushes the mark.</summary>
        public double Hand => SimMath.SmoothStep(0, IntoHand, _open);
        /// <summary>
        /// What the view shows: the middle of the fence, or the place where the bomb lands, and how much around it, metres. It comes down
        /// together with the bomb, which stays in the picture that way.
        /// </summary>
        public Vec3d Place => Watching ? _landing : _battle.Mark.Centre;
        public double Around => Watching ? SimMath.Clamp(_high, CloseUp, _config.zone * (1 - Ahead * SimMath.Clamp01(_open / _falls))) : _config.zone;

        internal BombAim(FlightSession session, Battle battle)
        {
            _session = session;
            _battle = battle;
            _config = battle.Config.bomb;
        }

        internal void Reset()
        {
            Open = Watching = _key = _spent = false;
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
            if (Watching)
            {
                _open += dt;
                Open = Watching = may && !_battle.Danger.Any && !Steers && _open < _falls + Aftermath;
            }

            bool ready = may && _battle.Mark.Shown;
            if (Marking && !ready)
            {
                Cancel(said: false);
            }
            else if (!Marking && ready && _held > _config.holdSeconds)
            {
                Open = true;
                Watching = false;
                _times++;
                _open = _pushed = 0;
                _on = -1;
                _session.Raise(SessionCue.Click);
            }

            Turn = 0;
            if (Marking)
            {
                _open += dt;
                _pushed += Far(_session.Controls.PushAhead, _session.Controls.PushRight) > Pushes ? Hand * dt : 0;
                Turn = MostTurn * Hand * _session.Controls.PushRight;
            }
        }

        private bool Steers
        {
            get
            {
                double ahead = _session.Controls.PushAhead, right = _session.Controls.PushRight;
                return Far(ahead, right) > Pushes && Far(ahead - _thumbAhead, right - _thumbRight) > WantsToSteer;
            }
        }

        private static double Far(double x, double y) => Math.Sqrt(x * x + y * y);

        /// <summary>After the fight has answered: whoever has let go sees where the bomb lands.</summary>
        internal void Settle()
        {
            if (Watching)
            {
                _high = 0;
                if (_open < _falls && _battle.Drops[_drop].Live)
                {
                    // A boat has moved on in the meantime.
                    _landing = _battle.Drops[_drop].to;
                    _high = _landing.z - _battle.Drops[_drop].Position.z;
                }
            }

            if (!Marking)
            {
                return;
            }

            if (_held <= 0)
            {
                _drop = _battle.JustDropped;
                Open = Watching = _drop >= 0;
                if (Watching)
                {
                    _landing = _battle.Drops[_drop].to;
                    _high = _landing.z - _battle.Drops[_drop].from.z;
                    _falls = _battle.Drops[_drop].seconds;
                    _open = 0;
                    _thumbAhead = _session.Controls.PushAhead;
                    _thumbRight = _session.Controls.PushRight;
                }

                return;
            }

            // One hears the mark take hold of a target.
            int on = _battle.Mark.OnWish ? TheWish : _battle.Mark.On;
            if (on >= 0 && on != _on)
            {
                _session.Raise(SessionCue.LockedOn);
            }

            _on = on;
        }

        /// <summary>No bomb after all, or nobody wants to see it land. The button has to be pressed anew.</summary>
        /// <param name="said">The player wanted it that way and gets an answer.</param>
        internal void Cancel(bool said)
        {
            bool dropped = Watching;
            Open = Watching = false;
            _held = 0;
            _spent = _key;
            _session.Controls.Touch.ForgetBomb();
            if (said)
            {
                if (!dropped)
                {
                    _session.Combat.Notice(CombatNotice.Cancelled);
                }

                _session.Raise(SessionCue.Click);
            }
        }
    }
}
