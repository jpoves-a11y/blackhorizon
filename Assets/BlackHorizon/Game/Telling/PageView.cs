using System;
using BlackHorizon.Controls;
using BlackHorizon.Game.Boot;
using BlackHorizon.Gameplay;
using BlackHorizon.Localisation;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>
    /// One page of the story over the picture: a title, somebody who speaks, a question, a map. What is on it and what comes next is decided by
    /// <see cref="Campaign"/>; this only puts it in its place and says when the player wants to go on. The look is in Interface.uss.
    /// </summary>
    internal sealed class PageView
    {
        /// <summary>Nobody has read a page before that: it was a tap for the one before.</summary>
        private const float AtLeast = 0.35f;
        /// <summary>More answers than this stand in two columns.</summary>
        private const int OneColumn = 3;

        private readonly GameFlow _flow;
        private readonly PortraitLibrary _faces;
        private readonly Texture2D _map;
        private readonly VisualElement _page;
        /// <summary>What reaches the edge of the screen: shades, colours and people.</summary>
        private readonly VisualElement _ground = Make.Box("cover");
        /// <summary>Whatever has to be read keeps clear of everything.</summary>
        private readonly VisualElement _room = Make.Box("cover");
        private VisualElement _words;
        private Label _line;
        private string _text = "";
        private int _letters;
        private VisualElement _arrow;
        private VisualElement _hurry;
        private Facet _colour;
        private MapView _chart;
        private PortraitView _face;
        private bool _speaks;
        private string _key = "";
        private float _age;
        private Vector2 _size;
        private float _left;

        public PageView(VisualElement page, GameFlow flow, PortraitLibrary faces, Texture2D map)
        {
            _page = page;
            _flow = flow;
            _faces = faces;
            _map = map;
            page.Add(_ground);
            page.Add(_room);
            page.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target is VisualElement hit && !(hit is Button) && hit.GetFirstAncestorOfType<Button>() == null)
                {
                    Tap();
                }
            });
            // Enter, space, or the button of a game controller that says yes.
            page.RegisterCallback<NavigationSubmitEvent>(e =>
            {
                if (e.target == _page)
                {
                    Tap();
                }
            });
        }

        /// <summary>What it looks like now.</summary>
        public PageKind Look { get; private set; }

        private TextTable Texts => _flow.Texts;

        /// <summary>Taken by a tap anywhere: it finishes the line that is being written, and the next one turns the page.</summary>
        public void Tap()
        {
            if (!_flow.Reading)
            {
                return;
            }

            if (Look != PageKind.Watch)
            {
                _flow.Story.Tap();
            }
            else if (_age > AtLeast)
            {
                _flow.Story.Next();
            }
        }

        /// <param name="size">Of the whole layer, in its own units.</param>
        public void Place(Vector2 size, in ScreenLayout insets, float scale)
        {
            _size = size;
            _left = (float)insets.insetLeft / scale;
            float right = (float)insets.insetRight / scale;
            _room.style.left = _left;
            _room.style.right = right;
            _room.style.top = (float)insets.insetTop / scale;
            _room.style.bottom = (float)insets.insetBottom / scale;
            Arrange();
        }

        /// <summary>Shows a page, in the manner of <paramref name="look"/>. In flight that is nothing, or the introduction of somebody.</summary>
        public void Show(StoryPage p, PageKind look)
        {
            string key = look == PageKind.None ? "" : string.Join("|", look, p.title, p.who, p.name, p.text, p.where, p.lines.Length, p.last);
            if (key == _key)
            {
                return;             // Only the news has changed.
            }

            _key = key;
            _page.RemoveFromClassList(Name(Look));
            _page.AddToClassList(Name(look));
            Look = look;
            _age = 0;
            _line = null;
            _arrow = _hurry = _words = null;
            _colour = null;
            _chart = null;
            _ground.Clear();
            _room.Clear();
            Make.Show(_page, look != PageKind.None);
            Side(_page, p.side);
            switch (look)
            {
                case PageKind.Title: Title(p); break;
                case PageKind.Card: Fill("middle", Heading(p.text)); More(); break;
                case PageKind.Talk: Talk(p); break;
                case PageKind.Choice: Choice(p); break;
                case PageKind.Meet: Meet(p); break;
                case PageKind.Learn: Learn(p); break;
                case PageKind.Brief: Brief(p); break;
                case PageKind.Failed: Failed(p); break;
                case PageKind.Report: Report(p); break;
                case PageKind.Fate: Face(p, false); Fill("words", Speaker(p), Line(p.text)); break;
                case PageKind.End: End(p); break;
                case PageKind.Watch: _ground.Add(new Shade(true, (0, 0.5f), (0.13f, 0), (1, 0))); break;
            }

            if (_face != null && _face.parent != _ground)
            {
                _face = null;
            }

            Arrange();
            if (look != PageKind.None)
            {
                // Where a keyboard or a game controller goes on. Nobody should decide something by going on.
                ((VisualElement)_page.Q<Button>(className: "lead") ?? _page).Focus();
            }
        }

        /// <summary>Call once per frame.</summary>
        /// <param name="letters">How many letters of the text are written.</param>
        /// <param name="share">0..1 of the time to answer that is left.</param>
        /// <param name="lips">What the mouth of whoever speaks does.</param>
        public void Update(float dt, int letters, float share, char lips)
        {
            _age += dt;
            bool written = letters >= _text.Length;
            if (_line != null && letters != _letters)
            {
                _letters = letters;
                // All of the text is there from the beginning, only unseen, so that no word jumps to the next line.
                _line.text = written ? _text : _text.Substring(0, letters) + "<alpha=#00>" + _text.Substring(letters);
            }

            if (_arrow != null)
            {
                _arrow.style.opacity = _line == null || written ? 0.62f + 0.38f * Mathf.Cos(4.8f * _age) : 0;
            }

            if (_hurry != null)
            {
                _hurry.style.scale = new Scale(new Vector2(share, 1));
            }

            _face?.Update(dt, lips, _speaks, false);
        }

        /// <summary>The colour of whoever speaks or is shown.</summary>
        public static void Side(VisualElement element, string side)
        {
            foreach (string s in new[] { "aeris", "varkos", "spectre", "civitas" })
            {
                element.EnableInClassList(s, s == side);
            }
        }

        /// <summary>One button for each answer. One that is not open says why.</summary>
        /// <param name="hurry">The bar that shows how much time is left, or null when there is no hurry.</param>
        public static VisualElement Answers(StoryPage p, Action<int> choose, out VisualElement hurry)
        {
            VisualElement answers = Make.Box(p.answers.Length > OneColumn ? "answers many" : "answers");
            foreach (StoryPage.Answer answer in p.answers)
            {
                int index = answer.index;
                Button button = Make.Button(answer.open ? "answer" : "answer locked", "", () => choose(index));
                Make.Fill(button, "", Make.Text("answer-text", answer.text), Make.Text("answer-note", answer.open ? answer.stakes : answer.locked));
                button.SetEnabled(answer.open);
                answers.Add(button);
            }

            hurry = p.hurry ? Make.Box("hurry") : null;
            return Make.Box("asked", hurry, answers);
        }

        private static string Name(PageKind look) => "page-" + look.ToString().ToLowerInvariant();

        // --- Pages -----------------------------------------------------------------------------------------------------------------

        private void Title(StoryPage p)
        {
            VisualElement words = Fill("middle", Make.Text("number", p.chapter), Heading(p.title.ToUpperInvariant()), Make.Text("when", p.when));
            VisualElement before = Make.Box("so-far");
            foreach (string line in p.lines)
            {
                before.Add(Make.Text("so-far-line", line));
            }

            if (p.lines.Length > 0)
            {
                words.Add(before);
            }

            More();
        }

        private void Talk(StoryPage p)
        {
            Cinema(p.where);
            // A film that is alone gets the words under it, as in a cinema, and less night around them.
            _ground.Add(Make.Fill(new Shade(true, (0, 0.66f), (0.14f, 0), (0.63f, 0), (0.83f, 0.62f), (1, 0.9f)), "only-alone"));
            Fill("words", Speaker(p), Line(p.text));
        }

        private void Choice(StoryPage p)
        {
            _ground.Add(new Shade(true, (0, 0.66f), (0.14f, 0.3f), (0.4f, 0.6f), (1, 0.9f)));
            Make.Fill(_room, "", Make.Text("where", p.where));
            VisualElement answers = Answers(p, Choose, out _hurry);
            Fill("question", Make.Text("question-text", p.text), answers);
        }

        private void Choose(int answer)
        {
            if (_age > AtLeast && _flow.Reading)
            {
                _flow.Story.Choose(answer);
            }
        }

        private void Meet(StoryPage p)
        {
            _ground.Add(new Shade(false, (0, 0.2f), (0.3f, 0.2f), (0.52f, 0.86f), (1, 0.86f)));
            _colour = new Facet("cover colour");
            _ground.Add(_colour);
            Face(p, false);
            Fill("words", Heading(p.name.ToUpperInvariant()), Make.Text("call", p.call.Length > 0 ? "“" + p.call + "”" : ""), Make.Text("role", p.role), Make.Text("says", p.text));
            More();
        }

        private void Learn(StoryPage p)
        {
            _room.Add(Make.Box("cover centred", Make.Box("paper", Make.Text("stamp", Texts["story.evidence"]), Heading(p.name), Make.Text("paper-text", p.text), Make.Text("paper-count", p.role))));
            More();
        }

        private void Brief(StoryPage p)
        {
            Cinema(p.title);
            _chart = new MapView(_map, p.start, p.marks, p.route);
            _room.Add(_chart);
            Face(p, true);
            Fill("words", Speaker(p), Line(p.text));
            if (p.last)
            {
                Make.Show(_arrow, false);
                _room.Add(Make.Button("lead corner-button", Texts["story.fly"], _flow.Story.Next));
            }
        }

        private void Failed(StoryPage p)
        {
            Fill("middle", Heading(p.name), Make.Text("failed-text", p.text), Make.Box("buttons",
                Make.Button("lead", Texts["story.retry"], _flow.Story.Retry),
                p.skip ? Make.Button("", Texts["story.without"], _flow.Story.Skip) : null,
                Make.Button("", Texts["story.leave"], _flow.LeaveStory)));
        }

        private void Report(StoryPage p)
        {
            Fill("middle", Make.Text("number", p.chapter), Heading(p.title),
                p.lines.Length > 0 ? Make.Text("report-head", Texts["story.came"]) : null, Make.List("", p.lines),
                p.changed.Length > 0 ? Make.Text("report-head", Texts["story.remember"]) : null, Make.List("diamond", p.changed));
            _room.Add(Make.Button("lead corner-button", Texts["story.next"], _flow.Story.Next));
        }

        private void End(StoryPage p)
        {
            Fill("middle", Make.Text("count", p.role), Heading(p.name), Make.Text("end-text", p.text),
                Make.Box("buttons", Make.Button("lead", Texts["story.closeBook"], _flow.Story.Next)));
        }

        // --- Parts -----------------------------------------------------------------------------------------------------------------

        // A dark bar above, with the place in it, and night from below, where the words are.
        private void Cinema(string where)
        {
            VisualElement bar = Make.Box("scene-band not-alone");
            bar.style.height = Bar;
            _ground.Add(bar);
            _ground.Add(Make.Fill(new Shade(true, (0, 0), (0.53f, 0), (0.76f, 0.72f), (1, 0.92f)), "not-alone"));
            Make.Fill(_room, "", Make.Text("where", where));
        }

        private float Bar => (float)(_room.style.top.value.value + 36);

        private VisualElement Fill(string look, params VisualElement[] inside)
        {
            _words = Make.Box(look, inside);
            _room.Add(_words);
            return _words;
        }

        private static Label Heading(string text) => Make.Text("big", text);

        private static VisualElement Speaker(StoryPage p) => p.name.Length == 0 ? null : Make.Box("speaker", Make.Text("speaker-name", p.name), Make.Text("speaker-mood", p.mood));

        private VisualElement Line(string text)
        {
            _text = text;
            _letters = -1;
            _line = Make.Fill(new Label { pickingMode = PickingMode.Ignore, enableRichText = true }, "line");
            _arrow = Facet.Arrow("line-more");
            return Make.Box("line-place", _line, _arrow);
        }

        private void More()
        {
            _arrow = Facet.Arrow("more");
            _room.Add(_arrow);
        }

        // Somebody who is alone on a page. The picture goes on moving from one page to the next.
        private void Face(StoryPage p, bool speaks)
        {
            if (!_faces.Has(p.portrait))
            {
                _face = null;
                return;
            }

            if (_face?.Name != p.portrait || _face.Edge != null)
            {
                _face = _faces.Create(p.portrait, p.face, false);
            }

            _face.Mood = p.face;
            _speaks = speaks;
            _ground.Add(_face);
        }

        // Pictures of people reach the edge of the screen, under the notch as well: their shoulders end there. How wide they are depends on how
        // high they are, so what stands beside them depends on the shape of the screen.
        private void Arrange()
        {
            float part = 0.01f * _size.y;
            if (_chart != null)
            {
                _chart.style.width = 72 * part;
                _chart.style.height = 48 * part;
            }

            if (Look == PageKind.Meet)
            {
                // On a screen that is not wide they are smaller, so that there is room for the name.
                part = Mathf.Min(part, 0.0047f * _size.x);
                var above = new Vector2(70 * part + 0.12f * _size.x, 0);
                var below = new Vector2(70 * part, _size.y);
                _colour.Reshape(Vector2.zero, above / _size, below / _size, Vector2.up);
                _words.style.left = 0.47f * _size.x - _left;
                PlaceFace(-2 * part, 98 * part);
                if (_face != null)
                {
                    _face.Edge = (above, below);
                }
            }
            else if (_face != null && (Look == PageKind.Brief || Look == PageKind.Fate))
            {
                PlaceFace(-4 * part, 86 * part);
                _words.style.left = 69 * part + 0.035f * _size.x - _left;
            }
        }

        private void PlaceFace(float left, float height)
        {
            if (_face != null)
            {
                _face.style.left = left;
                _face.style.height = height;
            }
        }
    }
}
