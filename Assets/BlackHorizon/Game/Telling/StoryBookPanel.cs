using System;
using System.Collections.Generic;
using BlackHorizon.Game.Boot;
using BlackHorizon.Gameplay;
using BlackHorizon.Localisation;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>
    /// The book of the story, over the aircraft of the main menu: where one is, every chapter one can go back to, who is who, what is known, and the
    /// endings one has seen.
    /// </summary>
    internal sealed class StoryBookPanel
    {
        private const string Unknown = "· · ·";

        private enum Tab
        {
            Story,
            Chapters,
            People,
            Proofs,
            Endings,
        }

        private readonly GameFlow _flow;
        private readonly PortraitLibrary _faces;
        private readonly Texture2D _map;
        private readonly VisualElement _tabs;
        private readonly VisualElement _body;
        private readonly Dictionary<Tab, Button> _marks = new Dictionary<Tab, Button>();
        private Tab _tab;
        private string _chosen = "";
        /// <summary>The player wants to begin anew, and is asked once more.</summary>
        private bool _again;

        public StoryBookPanel(VisualElement book, GameFlow flow, PortraitLibrary faces, Texture2D map)
        {
            _flow = flow;
            _faces = faces;
            _map = map;
            _tabs = book.Q("book-tabs");
            _body = book.Q("book-body");
            foreach (Tab tab in Enum.GetValues(typeof(Tab)))
            {
                Button mark = Make.Button("tab", "", () => Turn(tab));
                _marks.Add(tab, mark);
                _tabs.Add(mark);
            }
        }

        private TextTable Texts => _flow.Texts;

        /// <summary>Where the story stands, for the main menu: "Chapter 3. The birthday", or nothing.</summary>
        public string Standing
        {
            get
            {
                StoryBook b = _flow.Story.Look();
                return b.begun ? $"{b.chapter}. {b.title}" : "";
            }
        }

        /// <summary>Opens it at the first page.</summary>
        public void Open() => Turn(Tab.Story);

        /// <summary>Writes everything anew, for example in another language.</summary>
        public void Refresh()
        {
            StoryBook b = _flow.Story.Look();
            foreach (KeyValuePair<Tab, Button> mark in _marks)
            {
                mark.Value.text = Texts["story.tab" + mark.Key];
                mark.Value.EnableInClassList("chosen", mark.Key == _tab);
            }

            _body.Clear();
            switch (_tab)
            {
                case Tab.Story: Front(b); break;
                case Tab.Chapters: Chapters(b); break;
                case Tab.People: People(b); break;
                case Tab.Proofs: Known(Array.ConvertAll(b.proofs, p => (p.have, p.name, p.text))); break;
                case Tab.Endings: Known(Array.ConvertAll(b.endings, e => (e.seen, e.name, e.text))); break;
            }
        }

        private void Turn(Tab tab)
        {
            _tab = tab;
            _chosen = "";
            _again = false;
            Refresh();
        }

        private void Front(StoryBook b)
        {
            Campaign story = _flow.Story;
            ScrollView page = Page("book-page");
            if (_again)
            {
                Make.Fill(page, "", Make.Text("prose", Texts["story.againSure"]), Make.Box("buttons",
                    Make.Button("lead gold", Texts["story.again"], story.Begin), Make.Button("", Texts["menu.back"], Open)));
            }
            else if (!b.begun)
            {
                Make.Fill(page, "", Make.Text("heading", Texts["story.name"]), Make.Text("prose", Texts["story.pitch"]), Make.Box("buttons",
                    Make.Button("lead gold", Texts[b.finished ? "story.again" : "story.begin"], story.Begin)));
            }
            else
            {
                Make.Fill(page, "", Make.Text("legend", b.chapter), Make.Text("book-title", b.title), b.soFar.Length > 0 ? Make.Text("legend", Texts["story.soFar"]) : null);
                foreach (string line in b.soFar)
                {
                    page.Add(Make.Text("prose", line));
                }

                page.Add(Make.Box("buttons", Make.Button("lead gold", Texts["story.goOn"], story.Continue), Make.Button("", Texts["story.again"], () =>
                {
                    _again = true;
                    Refresh();
                })));
            }
        }

        private void Chapters(StoryBook b)
        {
            StoryBook.Chapter chosen = Array.Find(b.chapters, c => c.id == _chosen && c.seen) ?? Array.Find(b.chapters, c => c.now) ?? Array.FindLast(b.chapters, c => c.seen);
            ScrollView list = Page("book-list"), page = Page("book-page");
            int act = 0;
            foreach (StoryBook.Chapter c in b.chapters)
            {
                if (c.act != act)
                {
                    act = c.act;
                    list.Add(Make.Text("legend", Texts["story.act" + act]));
                    // What an act asks is only said once one is there: the last question gives away too much.
                    if (Array.Exists(b.chapters, other => other.act == act && other.seen))
                    {
                        list.Add(Make.Text("act-asks", Texts["story.ask" + act]));
                    }
                }

                // Nobody has to know what they have not found.
                if (c.side && !c.seen)
                {
                    continue;
                }

                string id = c.id;
                Button row = Make.Button(c == chosen ? "chapter chosen" : "chapter", "", () =>
                {
                    _chosen = id;
                    Refresh();
                });
                Make.Fill(row, "", Make.Text("choice-note", c.number), Make.Text("choice-name", c.seen ? c.title : Unknown));
                row.SetEnabled(c.seen);
                list.Add(row);
            }

            if (chosen == null)
            {
                page.Add(Make.Text("prose", Texts["story.later"]));
                return;
            }

            Make.Fill(page, "", new MapView(_map, null, chosen.marks, false), Make.Text("heading", chosen.title), Make.Text("legend", chosen.when), Make.List("diamond", chosen.changed),
                Make.Box("buttons", Make.Button("lead gold", Texts["story.goBack"], () => _flow.Story.GoBack(chosen.id))), Make.Text("legend", Texts["story.goBackNote"]));
        }

        private void People(StoryBook b)
        {
            ScrollView page = Page("book-page pairs");
            if (b.people.Length == 0)
            {
                page.Add(Make.Text("prose", Texts["story.nobodyYet"]));
            }

            foreach (StoryBook.Person p in b.people)
            {
                VisualElement face = _faces.Still(p.portrait) ?? Make.Box("still no-face", Make.Text("no-face-letter", p.name.Substring(0, 1)));
                VisualElement about = Make.Box("person-words", Make.Box("person-names", Make.Text("person-name", p.name), p.call != p.name ? Make.Text("person-call", p.call) : null),
                    Make.Text("person-role", p.role), Make.Text("feeling feeling" + (p.warmth + 2), p.feeling));
                foreach (string line in p.about)
                {
                    about.Add(Make.Text("person-line", line));
                }

                page.Add(Make.Box("person " + p.side, face, about));
            }
        }

        // What one has found is written out. The rest only says where it could be.
        private void Known((bool have, string name, string text)[] things)
        {
            ScrollView page = Page("book-page pairs");
            foreach ((bool have, string name, string text) in things)
            {
                page.Add(Make.Box(have ? "thing" : "thing missing", Make.Text("person-name", have ? name : Unknown), Make.Text("person-line", text)));
            }
        }

        private ScrollView Page(string look)
        {
            var page = new ScrollView(ScrollViewMode.Vertical) { verticalScrollerVisibility = ScrollerVisibility.Hidden, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            _body.Add(Make.Fill(page, look));
            return page;
        }
    }
}
