using BlackHorizon.Controls;
using BlackHorizon.Game.Boot;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>
    /// What is wanted and said in a flight of the story: the goal under the readings, and between the controls for the two thumbs somebody on
    /// the radio, or a question. Only a question reacts to fingers.
    /// </summary>
    internal sealed class FlightWords
    {
        /// <summary>A clock with less than this on it is shown in red, seconds.</summary>
        private const double Late = 10;
        /// <summary>A question may lie over the controls if there is less room than this between them.</summary>
        private const float LeastForQuestion = 330;
        private const float RadioShare = 0.58f;
        private const float QuestionShare = 0.62f;
        private const float FadeSeconds = 0.18f;
        private const float FreshSeconds = 0.5f;

        private readonly GameFlow _flow;
        private readonly PortraitLibrary _faces;
        private readonly VisualElement _wish;
        private readonly VisualElement _radio;
        private readonly VisualElement _asked;
        private readonly VisualElement _box = Make.Box("radio");
        private readonly Label _goal = Make.Fill(new Label { enableRichText = false }, "goal");
        private readonly Label _clock = Make.Fill(new Label { enableRichText = false }, "clock");
        private readonly VisualElement _fill = Make.Box("gauge-fill");
        private readonly VisualElement _gauge;
        private readonly VisualElement _more = Make.Box("wish-more");
        private VisualElement _hurry;
        private PortraitView _face;
        private string _said = "";
        private string _wanted = "";
        private string _question = "";
        private GaugeKind _kind;
        private int _seconds = -1;
        private float _there;
        private float _fresh;
        private bool _says;
        /// <summary>What was to be seen when the words on the radio began. They stay where that put them until they have faded.</summary>
        private MissionSight _sight;
        private Vector2 _size;
        private float _scale = 1;

        public FlightWords(VisualElement wish, VisualElement radio, VisualElement asked, GameFlow flow, PortraitLibrary faces)
        {
            _wish = wish;
            _radio = radio;
            _asked = asked;
            _flow = flow;
            _faces = faces;
            _gauge = Make.Box("gauge", _fill);
            Make.Fill(wish, "", Make.Box("wish", new SoftSpot(), Make.Box("goal-row", _goal, _clock), _gauge, _more));
            radio.Add(_box);
        }

        /// <param name="size">Of the whole layer, in its own units.</param>
        /// <param name="scale">Points in one of them.</param>
        public void Place(Vector2 size, float scale)
        {
            _size = size;
            _scale = scale;
        }

        /// <summary>Puts everything away.</summary>
        public void Clear()
        {
            Make.Show(_wish, false);
            _asked.Clear();
            _hurry = null;
            _said = _wanted = _question = "";
            _says = false;
            _there = 0;
            _radio.style.opacity = 0;
            _face = null;
            _box.Clear();
        }

        /// <summary>Shows what the page of a flight has to say. While somebody is introduced, everything else is silent.</summary>
        public void Show(StoryPage p)
        {
            bool speaks = !p.last, asks = speaks && p.answers.Length > 0;
            _says = speaks && !asks && p.text.Length > 0;
            string said = p.who + p.text;
            if (_says && said != _said)
            {
                _said = said;
                _sight = (MissionSight)p.sight;
                Say(p);
            }

            string question = asks ? p.text : "";
            if (question != _question)
            {
                _question = question;
                _asked.Clear();
                _hurry = null;
                if (asks)
                {
                    VisualElement answers = PageView.Answers(p, Choose, out _hurry);
                    Make.Fill(_asked, "", Make.Box("asked-text", new SoftSpot(), Make.Text("question-text", p.text)), answers);
                }
            }

            bool wants = speaks && p.goal.Length > 0;
            Make.Show(_wish, wants);
            string wanted = string.Join("|", p.goal, p.hint, p.extra);
            if (wants && wanted != _wanted)
            {
                _fresh = _goal.text == p.goal ? _fresh : FreshSeconds;
                _wanted = wanted;
                _goal.text = p.goal;
                _more.Clear();
                Make.Fill(_more, "", Make.Text("wish-hint", p.hint), p.extra.Length > 0 ? Make.Box("wish-extra", Make.Box("wish-mark"), Make.Text("wish-hint", p.extra)) : null);
            }
        }

        /// <summary>Call once per frame during a flight.</summary>
        public void Update(float dt, char lips)
        {
            Fit();
            _there = Mathf.MoveTowards(_there, _says ? 1 : 0, dt / FadeSeconds);
            _radio.style.opacity = _there;
            _face?.Update(dt, lips, _says, false);
            _fresh = Mathf.Max(0, _fresh - dt);
            _goal.style.opacity = 1 - _fresh / FreshSeconds;
            if (_hurry != null)
            {
                _hurry.style.scale = new Scale(new Vector2((float)_flow.Story.ShareToChoose, 1));
            }

            Measure(_flow.Session.Story.Gauge, _flow.Session.Story.GaugeValue);
        }

        private void Choose(int answer)
        {
            if (_flow.Reading)
            {
                _flow.Story.Choose(answer);
            }
        }

        private void Say(StoryPage p)
        {
            PageView.Side(_box, p.side);
            _box.Clear();
            if (!_faces.Has(p.portrait))
            {
                _face = null;
            }
            else
            {
                _face = _face?.Name == p.portrait ? _face : _faces.Create(p.portrait, p.face, false);
                _face.Mood = p.face;
            }

            Make.Fill(_box, "", _face, Make.Box("radio-words", Make.Text("radio-name", p.name), Make.Text("radio-text", p.text)));
        }

        // Between the controls for the two thumbs, and under the readings. The buttons for the weapons come and go. While the story shows something
        // else, nobody needs them, and the words go down to where they hide the least.
        private void Fit()
        {
            FreeSpace free = _flow.Session.Free;
            float left = (float)free.messageLeft / _scale, right = (float)free.messageRight / _scale, bottom = (float)free.messageBottom / _scale;
            float between = right - left - 12, middle = 0.5f * (left + right);
            if (_sight == MissionSight.Flight)
            {
                Put(_radio, middle, Mathf.Min(RadioShare * _size.x, between), bottom);
            }
            else
            {
                Put(_radio, 0.5f * _size.x, RadioShare * _size.x, SightFrame.Bottom(_sight, _size.y));
            }

            Put(_asked, middle, Mathf.Min(QuestionShare * _size.x, Mathf.Max(between, LeastForQuestion)), bottom);
            _wish.style.top = _size.y - (float)free.Wishes / _scale;
        }

        private static void Put(VisualElement place, float middle, float width, float bottom)
        {
            place.style.left = middle - 0.5f * width;
            place.style.width = width;
            place.style.bottom = bottom;
        }

        // The bar or the clock beside the goal.
        private void Measure(GaugeKind kind, double value)
        {
            bool clock = kind == GaugeKind.Clock;
            if (kind != _kind)
            {
                _kind = kind;
                _seconds = -1;
                Make.Show(_gauge, kind != GaugeKind.None && !clock);
                Make.Show(_clock, clock);
                _fill.EnableInClassList("gauge-seen", kind == GaugeKind.Seen);
                _fill.EnableInClassList("gauge-signal", kind == GaugeKind.Signal);
            }

            if (clock)
            {
                int seconds = Mathf.FloorToInt((float)value);
                if (seconds != _seconds)
                {
                    _seconds = seconds;
                    _clock.text = $"{seconds / 60}:{seconds % 60:00}";
                    _clock.EnableInClassList("late", value < Late);
                }
            }
            else if (kind != GaugeKind.None)
            {
                _fill.style.width = Length.Percent(100 * Mathf.Clamp01((float)value));
            }
        }
    }
}
