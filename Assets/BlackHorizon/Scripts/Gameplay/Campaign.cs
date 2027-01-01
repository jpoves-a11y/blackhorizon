using System;
using System.Collections.Generic;
using System.Globalization;
using BlackHorizon.Localisation;
using BlackHorizon.Story;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Tells the story: page after page, scene after scene, and hands the flights to <see cref="Mission"/>. It remembers how far the player
    /// has come and what has happened, and never waits for a front end: whoever shows it asks for the page whenever <see cref="Revision"/>
    /// has changed, and says when the player wants to go on.
    /// </summary>
    public sealed class Campaign
    {
        /// <summary>Something that people will remember is said for so long, seconds.</summary>
        private const double NewsSeconds = 5.5;
        /// <summary>Whoever has lost a flight so often may do without it.</summary>
        private const int SkipAfter = 2;
        /// <summary>Facts that begin like this say who has been met, what people remember and what stands in the report of a chapter.</summary>
        private const string Met = "met.";
        private const string Was = "was.";
        private const string Told = "told.";
        /// <summary>The person that stands for the player.</summary>
        public const string You = "you";
        /// <summary>So many portraits have room beside each other.</summary>
        private const int Places = 2;
        private const int Films = 2;

        private readonly FlightSession _session;
        private readonly Mission _mission;
        private readonly Storyteller _teller;
        private readonly List<string> _sounds = new List<string>();
        /// <summary>Whoever has spoken in this scene, the last one at the end.</summary>
        private readonly List<StoryActor> _stage = new List<StoryActor>(Places);
        private TextTable _texts;
        private Chapter _chapter;
        private Strand _strand;
        /// <summary>What is left of a flight that the player does without, part after part. Only what has to be known or decided is shown of it.</summary>
        private readonly Queue<Strand> _rest = new Queue<Strand>();
        private Strand _walk;
        private Step _step;
        private Step _flight;
        private Step _where;
        private int _line;
        private double _clock;
        private string _music = "";
        private string _picture = "";
        private string _air = "";
        private Voices _voices;
        private object _read;
        private Phrase _news;
        private double _newsAge;
        private int _revision;

        public CampaignSave Save { get; }
        public Screenplay Play => _teller.Play;
        public Facts Facts => _teller.Facts;
        public PageKind Page { get; private set; }
        public Chapter Chapter => _chapter;
        /// <summary>Goes up whenever the page looks different.</summary>
        public int Revision => _revision + (Page == PageKind.Flight ? _mission.Revision : 0);
        /// <summary>0..1 of the time to answer that is left, or 1 when there is no hurry.</summary>
        public double ShareToChoose => Page == PageKind.Flight ? _mission.ShareToChoose
            : Page == PageKind.Choice && _step.Seconds > 0 ? Math.Max(0, 1 - _clock / _step.Seconds) : 1;

        /// <summary>How the story stands has been written down. Whoever keeps it puts it into the storage of the device.</summary>
        public event Action Saved;

        public Campaign(FlightSession session, Screenplay play, CampaignSave save, TextTable texts)
        {
            _session = session;
            _mission = session.Story;
            _teller = new Storyteller(play, new Facts());
            _texts = texts;
            Save = save;
            Save.Sanitise();
            Facts.Read(Save.names, Save.values);
            _mission.Noted += Note;
        }

        public TextTable Texts
        {
            set
            {
                _texts = value;
                _revision++;
            }
        }

        /// <summary>What has been spoken in the language of the player, or nothing. On the radio a line then takes as long as its voice.</summary>
        public Voices Voices
        {
            set => _mission.Voices = _voices = value;
        }

        /// <summary>Whoever reads the page to the player.</summary>
        public Narration Narration { get; } = new Narration();

        private string Text(Phrase phrase) => phrase == null ? "" : _teller.Fill(phrase, _texts.Language);

        // ---- Where it begins and goes on -----------------------------------------------------------------------------------------------

        /// <summary>From the first page, with nobody knowing anybody.</summary>
        public void Begin()
        {
            Facts.Clear();
            Save.back = "";
            Save.beginnings = Array.Empty<CampaignSave.Beginning>();
            Open(Play.Chapters.Find(c => !c.Side));
        }

        /// <summary>Where the player left off.</summary>
        public void Continue()
        {
            Facts.Read(Save.names, Save.values);
            if (Save.label.Length > 0 && Play.Labels.TryGetValue(Save.label, out int at))
            {
                Enter(at);
                Restore(at);
                GoOn();
                return;
            }

            // The place does not exist any more, or it is the beginning of the chapter.
            GoBack(Save.chapter);
        }

        /// <summary>To the beginning of a chapter that the player knows, with everything as it was then. What came later will be decided anew.</summary>
        public void GoBack(string chapter)
        {
            Chapter known = Play.Chapter(chapter);
            CampaignSave.Beginning began = Save.Of(chapter);
            if (known == null || began == null)
            {
                Begin();
                return;
            }

            Facts.Read(began.names, began.values);
            Open(known);
        }

        /// <summary>The player closes the book. It stays open at the last scene or flight.</summary>
        public void Leave()
        {
            _mission.Close();
            _walk = null;
            _rest.Clear();
            _step = null;
            _music = "";
            _picture = "";
            _air = "";
            _stage.Clear();
            Turn(PageKind.None);
        }

        private void Open(Chapter chapter)
        {
            // What comes of it is written into its report once more.
            Facts.Clear(Told + chapter.Id + "/");
            Save.Begin(chapter.Id, Facts);
            Enter(chapter.Start);
            Write("");
            for (int i = chapter.Start; i < chapter.End; i++)
            {
                if (Play.Steps[i].Kind == StepKind.Title)
                {
                    // It has a beginning before its title.
                    GoOn();
                    return;
                }
            }

            _sounds.Add("title");
            Turn(PageKind.Title);
        }

        private void Enter(int step)
        {
            _chapter = Play.ChapterOf(step);
            _strand = new Strand(step, _chapter.End);
            _walk = null;
            _rest.Clear();
            _where = null;
            _news = null;
            _picture = "";
            _air = "";
            _stage.Clear();
        }

        // A scene may begin with what was to be seen, and heard, before it.
        private void Restore(int at)
        {
            Step look = null, picture = null, music = null;
            int flown = _chapter.Start;
            for (int i = _chapter.Start; i < at; i++)
            {
                Step step = Play.Steps[i];
                // What the camera has shown in the air is not where the next scene plays.
                flown = step.Kind == StepKind.Flight ? step.To : flown;
                picture = step.Kind == StepKind.Picture ? step : step.Kind == StepKind.Look || i < flown ? null : picture;
                look = step.Kind == StepKind.Look && i >= flown ? step : look;
                music = step.Kind == StepKind.Music ? step : music;
            }

            if (look != null)
            {
                Look(look.Words);
            }

            if (music != null)
            {
                Note(music);
            }

            _picture = picture == null ? "" : Film(picture);
        }

        // "picture off" ends a film, and the place where the scene is can be seen again.
        private static string Film(Step step)
        {
            return step.Words[0] == "off" ? "" : step.Words[0];
        }

        private void Write(string label)
        {
            Save.begun = true;
            Save.chapter = _chapter.Id;
            Save.label = label;
            Facts.Write(out Save.names, out Save.values);
            Saved?.Invoke();
        }

        private void Turn(PageKind page)
        {
            Page = page;
            _revision++;
        }

        // ---- Page after page -----------------------------------------------------------------------------------------------------------

        // Goes down the lines to the next one that the player has to see.
        private void GoOn()
        {
            while (true)
            {
                Step step = _teller.Next(_walk ?? _strand);
                if (step == null)
                {
                    if (_walk != null)
                    {
                        _walk = _rest.Count > 0 ? _rest.Dequeue() : null;
                        if (_walk == null)
                        {
                            Storyteller.Go(_strand, _flight.To);
                        }

                        continue;
                    }

                    Conclude();
                    return;
                }

                _step = step;
                switch (step.Kind)
                {
                    case StepKind.Scene:
                        _where = null;
                        _stage.Clear();
                        Write(step.Label);
                        break;
                    case StepKind.Look when _walk == null:
                        Look(step.Words);
                        break;
                    case StepKind.Picture:
                        _picture = Film(step);
                        break;
                    case StepKind.Watch:
                        _picture = Film(step);
                        _stage.Clear();
                        Turn(PageKind.Watch);
                        return;
                    case StepKind.Where when _walk == null:
                        _where = step;
                        break;
                    case StepKind.Music:
                    case StepKind.Sound:
                    case StepKind.Report:
                    case StepKind.Changed:
                        Note(step);
                        break;
                    case StepKind.Title:
                        _sounds.Add("title");
                        Turn(PageKind.Title);
                        return;
                    case StepKind.Card:
                        _sounds.Add("card");
                        Turn(PageKind.Card);
                        return;
                    case StepKind.Say when _walk == null:
                        Speak(step);
                        Turn(PageKind.Talk);
                        return;
                    case StepKind.Choice:
                        _clock = 0;
                        Turn(PageKind.Choice);
                        return;
                    case StepKind.Meet:
                        Note(step);
                        _sounds.Add("meet");
                        Turn(PageKind.Meet);
                        return;
                    case StepKind.Learn:
                        Facts[Play.Proof(step.Words[0]).Fact] = 1;
                        _sounds.Add("proof");
                        Turn(PageKind.Learn);
                        return;
                    case StepKind.Fate:
                        Turn(PageKind.Fate);
                        return;
                    case StepKind.Visit:
                        Save.back = step.Label;
                        Open(Play.Chapter(step.Words[0]));
                        return;
                    case StepKind.Finish:
                        Save.See(step.Words[0]);
                        Write(Save.label);
                        Turn(PageKind.End);
                        return;
                    case StepKind.Flight:
                        Fly(step);
                        return;
                    case StepKind.On when _walk != null && Mission.IsMishap(step):
                        // It has been flown well enough, so that did not happen.
                        Storyteller.Go(_walk, step.To);
                        break;
                }
            }
        }

        // Whoever speaks comes in, or turns round. When there is no room, the one who has been silent for longer leaves.
        private void Speak(Step step)
        {
            _stage.ForEach(a => a.speaks = false);
            string portrait = _teller.Portrait(step.Who == null ? null : Play.Who(step.Who));
            if (portrait.Length == 0)
            {
                return;
            }

            StoryActor actor = _stage.Find(a => a.who == step.Who);
            if (actor == null)
            {
                if (_stage.Count == Places)
                {
                    _stage.RemoveAt(0);
                }

                // The player is always on the left, everybody else where there is room.
                bool you = step.Who == You;
                _stage.ForEach(a => a.right |= you);
                actor = new StoryActor { who = step.Who, right = !you && (_stage.Count == 0 || !_stage[0].right) };
            }

            _stage.Remove(actor);
            _stage.Add(actor);
            actor.portrait = portrait;
            actor.face = (int)step.Face;
            actor.speaks = true;
        }

        private void Look(string[] words)
        {
            _picture = "";
            Shot shot = words.Length > 0 ? Play.View(words[0]) : null;
            double hour = words.Length > 1 && double.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double h) ? h : _session.Sky.Hour;
            WeatherKind weather = words.Length > 2 && Enum.TryParse(words[2], true, out WeatherKind w) ? w : WeatherKind.Clear;
            _session.ShowScene(shot, hour, weather, dark: words.Length > 3 && words[3] == "dark");
            _air = Air(hour, weather);
        }

        // Every scene is seen from outside: rain, crickets after dark, or nothing but the wind.
        private static string Air(double hour, WeatherKind weather)
        {
            return weather == WeatherKind.Storm ? "AirRain" : hour < 6 || hour >= 20 ? "AirField" : "AirWind";
        }

        // Something that has to be written down, on the ground or in the air.
        private void Note(Step step)
        {
            switch (step.Kind)
            {
                case StepKind.Music:
                    _music = step.Words.Length > 0 && step.Words[0] != "off" ? step.Words[0] : "";
                    break;
                case StepKind.Sound:
                    _sounds.Add(step.Words[0]);
                    break;
                case StepKind.Report:
                    Facts[Told + step.Label] = 1;
                    break;
                case StepKind.Meet:
                    Facts[Met + step.Who] = 1;
                    break;
                case StepKind.Changed:
                    Facts[Was + step.Label] = 1;
                    Tell(step.Text, "remember");
                    break;
                case StepKind.Learn:
                    Proof proof = Play.Proof(step.Words[0]);
                    Facts[proof.Fact] = 1;
                    Tell(proof.Name, "proof");
                    break;
            }

            _revision++;
        }

        private void Tell(Phrase news, string sound)
        {
            _news = news;
            _newsAge = 0;
            _sounds.Add(sound);
        }

        private void Fly(Step flight)
        {
            _flight = flight;
            _picture = "";
            _air = "";
            _stage.Clear();
            Write(flight.Label);
            _mission.Prepare(_teller, flight);
            _line = 0;
            if (_mission.Briefing.Count > 0)
            {
                Turn(PageKind.Brief);
            }
            else
            {
                TakeOff();
            }
        }

        private void TakeOff()
        {
            _mission.Start();
            Turn(PageKind.Flight);
        }

        // The end of a chapter: what came of it, and then the next one.
        private void Conclude()
        {
            if (Remembered(Told, _chapter).Length + Remembered(Was, _chapter).Length > 0)
            {
                _news = null;
                Turn(PageKind.Report);
            }
            else
            {
                Follow();
            }
        }

        private void Follow()
        {
            if (_chapter.Side && Play.Labels.TryGetValue(Save.back, out int back))
            {
                Save.back = "";
                Enter(back);
                GoOn();
                return;
            }

            Chapter next = Play.After(_chapter);
            if (next == null)
            {
                Leave();
                return;
            }

            Open(next);
        }

        /// <summary>
        /// Seconds on the clock of the player. Call it once a frame, after the session, except while the player has opened a menu. A page that
        /// covers the picture goes on while the session stands still behind it.
        /// </summary>
        public void Update(double real)
        {
            if (Narration.Update(real))
            {
                Next();
            }

            if (_news != null && (_newsAge += real) > NewsSeconds)
            {
                _news = null;
                _revision++;
            }

            switch (Page)
            {
                case PageKind.Choice when _step.Seconds > 0:
                    _clock += real;
                    if (_clock > _step.Seconds)
                    {
                        Choose(_step.Answers.Length - 1);
                    }

                    break;
                case PageKind.Flight when _mission.State == MissionState.Done:
                    Storyteller.Go(_strand, _flight.To);
                    _mission.Leave();
                    GoOn();
                    break;
                case PageKind.Flight when _mission.State == MissionState.Failed:
                    Turn(PageKind.Failed);
                    break;
            }
        }

        /// <summary>
        /// The player taps anywhere on the page. That writes the rest of what is being said, or it goes on. Where something has to be decided or
        /// begins, only a button does that.
        /// </summary>
        public void Tap()
        {
            if (Narration.Tap() && Rest() >= 0)
            {
                Next();
            }
        }

        // How long a page stays after its last word, or less than 0 if it waits for the player.
        private double Rest()
        {
            switch (Page)
            {
                case PageKind.Title: return 1.6;
                case PageKind.Card: return 1.5;
                case PageKind.Talk: return 0.5;
                case PageKind.Meet: return 1.1;
                case PageKind.Learn: return 1.6;
                case PageKind.Fate: return 1.0;
                case PageKind.Brief when _line < _mission.Briefing.Count - 1: return 0.6;
                case PageKind.Flight when _mission.Introduced != null: return 1.1;
                default: return -1;
            }
        }

        // What the page is about. As long as that stays the same, whoever reads it does not begin again.
        private object Subject()
        {
            switch (Page)
            {
                case PageKind.None: return null;
                case PageKind.Title:
                case PageKind.Report: return (Page, _chapter);
                case PageKind.Brief: return _mission.Briefing[_line];
                case PageKind.Flight: return (object)_mission.Introduced ?? (object)_mission.Choice ?? _mission.Says;
                default: return (Page, _step);
            }
        }

        /// <summary>The player has read the page.</summary>
        public void Next()
        {
            switch (Page)
            {
                case PageKind.Title:
                case PageKind.Card:
                case PageKind.Talk:
                case PageKind.Meet:
                case PageKind.Learn:
                case PageKind.Fate:
                case PageKind.Watch:
                    GoOn();
                    break;
                case PageKind.Brief when _line < _mission.Briefing.Count - 1:
                    _line++;
                    _revision++;
                    break;
                case PageKind.Brief:
                    TakeOff();
                    break;
                case PageKind.Flight:
                    _mission.NextLine();
                    break;
                case PageKind.Report:
                    Follow();
                    break;
                case PageKind.End:
                    Save.begun = false;
                    Saved?.Invoke();
                    Leave();
                    break;
            }
        }

        /// <summary>One of the answers, by its place among all of them, whether they are shown or not.</summary>
        public void Choose(int answer)
        {
            if (Page == PageKind.Flight)
            {
                _mission.Choose(answer);
                return;
            }

            if (Page == PageKind.Choice && answer >= 0 && answer < _step.Answers.Length && _teller.Open(_step.Answers[answer]))
            {
                _teller.Choose(_walk ?? _strand, _step, answer);
                GoOn();
            }
        }

        /// <summary>The flight once more, from the last safe place.</summary>
        public void Retry()
        {
            if (Page == PageKind.Failed)
            {
                _mission.Retry();
                Turn(PageKind.Flight);
            }
        }

        /// <summary>For whoever knows the scene already: straight to the next decision, flight or chapter.</summary>
        public void Hurry()
        {
            while (Page == PageKind.Talk || Page == PageKind.Card || Page == PageKind.Meet || Page == PageKind.Learn || Page == PageKind.Watch)
            {
                GoOn();
            }

            _sounds.Clear();
            _revision++;
        }

        public bool MaySkip => _mission.Failures >= SkipAfter;

        /// <summary>
        /// The story goes on as if the flight had been flown well enough. Whatever has to be decided in it is still asked.
        /// </summary>
        public void Skip()
        {
            if (Page == PageKind.Failed || Page == PageKind.Flight || Page == PageKind.Brief)
            {
                _rest.Clear();
                _mission.Leave().ForEach(_rest.Enqueue);
                _walk = _rest.Dequeue();
                GoOn();
            }
        }

        // ---- What the front ends show ---------------------------------------------------------------------------------------------------

        /// <summary>The page as it is now. The sounds on it are only told once.</summary>
        public StoryPage Show()
        {
            var page = new StoryPage
            {
                kind = (int)Page, music = _music, news = Text(_news), sounds = _sounds.ToArray(), where = Text(_where?.Text),
                chapter = _chapter == null ? "" : Number(_chapter), title = Text(_chapter?.Title), when = Text(_chapter?.When),
                picture = _picture, air = _air, ahead = Ahead(),
            };
            _sounds.Clear();
            switch (Page)
            {
                case PageKind.Title:
                    var heard = new List<string> { _teller.Voice(null, _chapter.Title) };
                    page.lines = Holding(_chapter.SoFar, heard);
                    page.voices = heard.ToArray();
                    break;
                case PageKind.Card:
                    Narrate(page, _step.Text);
                    break;
                case PageKind.Talk:
                    Say(page, _step);
                    page.stage = _stage.ToArray();
                    break;
                case PageKind.Fate:
                    // About somebody, but nobody says it themselves.
                    Say(page, _step);
                    page.voices = new[] { _teller.Voice(null, _step.Text) };
                    break;
                case PageKind.Choice:
                    Narrate(page, _step.Text);
                    page.stage = _stage.ToArray();
                    Offer(page, _step);
                    break;
                case PageKind.Meet:
                    Introduce(page, Play.Who(_step.Who));
                    break;
                case PageKind.Learn:
                    Proof proof = Play.Proof(_step.Words[0]);
                    page.name = Text(proof.Name);
                    Narrate(page, proof.Text);
                    page.role = string.Format(_texts["story.proofs"], Facts.CountOf("proof."), Play.Proofs.Count);
                    break;
                case PageKind.Brief:
                    Say(page, _mission.Briefing[_line]);
                    page.last = _line == _mission.Briefing.Count - 1;
                    page.start = new StoryMark { name = _texts["story.here"], east = Math.Round(_session.Position.y), north = Math.Round(_session.Position.x) };
                    page.marks = Chart(Play.Labels[_flight.Label], _flight.To, out page.route);
                    break;
                case PageKind.Flight:
                    ShowFlight(page);
                    break;
                case PageKind.Failed:
                    page.name = _mission.Failure != null ? _texts["story.failed"] : _session.Loss.Title(_texts);
                    page.text = _mission.Failure != null ? Text(_mission.Failure.Text) : _session.Loss.Text(_texts, _session.Display.Everyday);
                    page.skip = MaySkip;
                    break;
                case PageKind.Report:
                    var told = new List<string>();
                    page.lines = Remembered(Told, _chapter, told);
                    page.voices = told.ToArray();
                    page.changed = Remembered(Was, _chapter);
                    page.last = true;
                    break;
                case PageKind.End:
                    Ending ending = Play.Ending(_step.Words[0]);
                    page.name = Text(ending.Name);
                    Narrate(page, ending.Text);
                    page.role = string.Format(_texts["story.endings"], Save.endings.Length, Play.Endings.Count);
                    break;
            }

            object subject = Subject();
            if (!Equals(subject, _read))
            {
                _read = subject;
                Narration.Begin(page, _voices, Rest());
            }

            return page;
        }

        // Whatever is to be seen further down, whether the story goes there or not.
        private string[] Ahead()
        {
            var films = new List<string>();
            for (int i = _strand?.At ?? 0; _chapter != null && i < _chapter.End && films.Count < Films; i++)
            {
                Step step = Play.Steps[i];
                if ((step.Kind == StepKind.Picture || step.Kind == StepKind.Watch) && Film(step) != "" && !films.Contains(Film(step)))
                {
                    films.Add(Film(step));
                }
            }

            return films.ToArray();
        }

        private void ShowFlight(StoryPage page)
        {
            page.sight = (int)_mission.Sight;
            if (_mission.Sight == MissionSight.Flight)
            {
                page.goal = _mission.Goal;
                page.hint = _mission.Hint;
                page.extra = _mission.Extra;
                page.done = _mission.TaskDone;
            }

            if (_mission.Introduced != null)
            {
                Introduce(page, _mission.Introduced);
                page.last = true;
                return;
            }

            if (_mission.Choice != null)
            {
                Narrate(page, _mission.Choice.Text);
                Offer(page, _mission.Choice);
            }
            else if (_mission.Says != null)
            {
                Say(page, _mission.Says);
            }
        }

        // Every place with a name that somebody has to fly to, stand at or look for between two steps.
        // What the screenplay wants on the map: "map a b c" for the way that a flight takes, "map by a b c" only to know where one is.
        private StoryMark[] Chart(int from, int to, out bool route)
        {
            var marks = new List<StoryMark>();
            route = false;
            for (int i = from; i < to; i++)
            {
                Step step = Play.Steps[i];
                if (step.Kind != StepKind.Do || step.Words[0] != "map")
                {
                    continue;
                }

                route |= step.Words[1] != "by";
                foreach (string word in step.Words)
                {
                    Place place = Play.Where(word);
                    if (place != null && !marks.Exists(m => m.east == place.East && m.north == place.North))
                    {
                        marks.Add(new StoryMark { name = Text(place.Name), east = place.East, north = place.North });
                    }
                }
            }

            return marks.ToArray();
        }

        private void Say(StoryPage page, Step step)
        {
            page.text = Text(step.Text);
            page.voices = new[] { _teller.Voice(step.Who, step.Text) };
            page.mood = Text(step.Mood);
            page.face = (int)step.Face;
            Name(page, step.Who == null ? null : Play.Who(step.Who));
        }

        private void Narrate(StoryPage page, Phrase text)
        {
            page.text = Text(text);
            page.voices = new[] { _teller.Voice(null, text) };
        }

        private void Name(StoryPage page, Person who)
        {
            if (who == null)
            {
                return;
            }

            page.who = who.Id;
            page.portrait = _teller.Portrait(who);
            page.name = Text(who.Name);
            page.call = Text(who.Call);
            page.side = who.Side;
        }

        private void Introduce(StoryPage page, Person who)
        {
            Name(page, who);
            page.role = Text(who.Role);
            Narrate(page, who.Says);
        }

        private void Offer(StoryPage page, Step choice)
        {
            var answers = new List<StoryPage.Answer>();
            for (int i = 0; i < choice.Answers.Length; i++)
            {
                Answer a = choice.Answers[i];
                bool open = _teller.Open(a);
                if (open || a.Locked != null)
                {
                    answers.Add(new StoryPage.Answer { index = i, open = open, text = Text(a.Text), stakes = Text(a.Stakes), locked = open ? "" : Text(a.Locked) });
                }
            }

            page.answers = answers.ToArray();
            page.hurry = Page == PageKind.Flight || choice.Seconds > 0;
        }

        private string Number(Chapter chapter)
        {
            if (chapter.Side)
            {
                return _texts["story.between"];
            }

            if (chapter.Number == 0 || Play.After(chapter) == null)
            {
                return _texts[chapter.Number == 0 ? "story.prologue" : "story.epilogue"];
            }

            string[] numbers = _texts["story.numbers"].Split(' ');
            return string.Format(_texts["story.chapter"], chapter.Number <= numbers.Length ? numbers[chapter.Number - 1] : chapter.Number.ToString());
        }

        /// <param name="voices">Takes the name of the voice of each.</param>
        private string[] Holding(List<Remark> remarks, List<string> voices = null)
        {
            var texts = new List<string>();
            foreach (Remark r in remarks)
            {
                if (r.When == null || r.When.Holds(Facts))
                {
                    texts.Add(Text(r.Text));
                    voices?.Add(_teller.Voice(null, r.Text));
                }
            }

            return texts.ToArray();
        }

        // Everything of a chapter that has been written down under this name.
        private string[] Remembered(string what, Chapter chapter, List<string> voices = null)
        {
            var texts = new List<string>();
            for (int i = chapter.Start; i < chapter.End; i++)
            {
                Step step = Play.Steps[i];
                if ((step.Kind == StepKind.Report || step.Kind == StepKind.Changed) && Facts.Is(what + step.Label))
                {
                    texts.Add(Text(step.Text));
                    voices?.Add(_teller.Voice(null, step.Text));
                }
            }

            return texts.ToArray();
        }

        /// <summary>Everything that one can look up: chapters, people, proofs, endings.</summary>
        public StoryBook Look()
        {
            Chapter now = Play.Chapter(Save.chapter);
            var book = new StoryBook
            {
                begun = Save.begun, finished = Save.finished, chapter = now == null ? "" : Number(now), title = Text(now?.Title),
                soFar = now == null ? Array.Empty<string>() : Holding(now.SoFar), portrait = _teller.Portrait(Play.Who(You)),
                chapters = new StoryBook.Chapter[Play.Chapters.Count], proofs = new StoryBook.Proof[Play.Proofs.Count], endings = new StoryBook.Ending[Play.Endings.Count],
            };
            for (int i = 0; i < book.chapters.Length; i++)
            {
                Chapter c = Play.Chapters[i];
                bool seen = Save.Of(c.Id) != null;
                book.chapters[i] = new StoryBook.Chapter
                {
                    id = c.Id, number = Number(c), title = Text(c.Title), when = Text(c.When), act = c.Act, side = c.Side, seen = seen,
                    now = Save.begun && c == now, changed = Remembered(Was, c), marks = seen ? Chart(c.Start, c.End, out _) : Array.Empty<StoryMark>(),
                };
            }

            for (int i = 0; i < book.proofs.Length; i++)
            {
                Proof p = Play.Proofs[i];
                bool have = Facts.Is(p.Fact);
                book.proofs[i] = new StoryBook.Proof { name = Text(p.Name), text = Text(have ? p.Text : p.Missing), have = have };
            }

            for (int i = 0; i < book.endings.Length; i++)
            {
                Ending e = Play.Endings[i];
                bool seen = Array.IndexOf(Save.endings, e.Id) >= 0;
                book.endings[i] = new StoryBook.Ending { name = seen ? Text(e.Name) : "", text = Text(seen ? e.Text : e.Hint), seen = seen };
            }

            var people = new List<StoryBook.Person>();
            foreach (Person p in Play.People)
            {
                if (Facts.Is(Met + p.Id) || p.Id == You && Save.begun)
                {
                    int warmth = Warmth(p);
                    people.Add(new StoryBook.Person
                    {
                        id = p.Id, portrait = _teller.Portrait(p), name = Text(p.Name), call = Text(p.Call), role = Text(p.Role), side = p.Side, about = Holding(p.About), warmth = warmth,
                        feeling = p.Trust == null ? "" : _texts["story.feels" + (warmth + 2)],
                    });
                }
            }

            book.people = people.ToArray();
            return book;
        }

        private int Warmth(Person p)
        {
            int trust = p.Trust == null ? 0 : Facts[p.Trust];
            return trust >= 25 ? 2 : trust >= 6 ? 1 : trust <= -25 ? -2 : trust <= -6 ? -1 : 0;
        }
    }
}
