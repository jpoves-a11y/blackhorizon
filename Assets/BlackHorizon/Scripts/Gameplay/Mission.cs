using System;
using System.Collections.Generic;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using BlackHorizon.Story;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    public enum MissionState
    {
        None,
        /// <summary>Everything stands in its place, and the player hears what it is about.</summary>
        Ready,
        Flying,
        Done,
        Failed,
    }

    /// <summary>What the bar beside the goal shows.</summary>
    public enum GaugeKind
    {
        None,
        /// <summary>How much of the task is done.</summary>
        Task,
        /// <summary>How close somebody is to noticing the player.</summary>
        Seen,
        /// <summary>Seconds that are left.</summary>
        Clock,
        /// <summary>How strong a signal is that one is looking for.</summary>
        Signal,
    }

    /// <summary>
    /// Plays one flight of the screenplay: it goes down the lines between "flight" and "end", gives the cast and the opponents their orders,
    /// lets people talk on the radio, watches what the player achieves and waits where the screenplay waits. Blocks that begin with "on" run
    /// beside it. docs/STORY_LANGUAGE.md lists every word it knows.
    /// </summary>
    public sealed partial class Mission
    {
        /// <summary>A line stays for so long at least and at most, and for so many seconds for each letter.</summary>
        private const double ShortestLine = 2.2;
        private const double LongestLine = 7.5;
        private const double LineBase = 1.5;
        private const double PerLetter = 0.056;
        private const double BetweenLines = 0.35;
        /// <summary>Time runs this slowly while the player decides, and gets there and back this fast, 1/s.</summary>
        private const double SlowMotion = 0.14;
        private const double PaceChange = 7;
        private const double UsualSecondsToChoose = 15;
        /// <summary>Somebody new: the picture stands still for so long, and at least for so long that nobody taps it away by accident.</summary>
        private const double StandsStill = 7;
        private const double ShortestLook = 0.6;
        /// <summary>Seconds in which somebody notices a player who flies too high, and in which they lose interest again.</summary>
        private const double NoticedAfter = 5;
        private const double ForgottenAfter = 9;

        /// <summary>One way through the lines: the flight itself, or the block of an event.</summary>
        private sealed class Course
        {
            public Strand strand;
            public Watch[] waits;
            public Step says;
            public Step choice;
            public Step meets;
            public bool over;
        }

        /// <summary>A block that has not begun yet.</summary>
        private sealed class Event
        {
            public Step step;
            public int start;
            public Watch[] begins;
        }

        /// <summary>Everything that has to come back when the player tries again.</summary>
        private sealed class Memory
        {
            public bool inFlight;
            public int at;
            public Vec3d position;
            public double heading;
            public double speed;
            public double fuel;
            public Step goal;
            public Step hint;
            public Step extra;
            public Stage stage;
            public string[] names;
            public int[] values;
            public readonly List<Event> events = new List<Event>();
            public readonly MissionCast cast = new MissionCast();
        }

        private readonly FlightSession _session;
        private readonly List<Course> _courses = new List<Course>();
        private readonly List<Event> _events = new List<Event>();
        private readonly Memory _memory = new Memory();
        private Storyteller _teller;
        private Step _flight;
        private Course _main;
        private Watch[] _task;
        private bool _taskDone;
        private Course _speaking;
        private double _said;
        private double _lineSeconds;
        private double _silence;
        private Course _choosing;
        private double _chosenIn;
        private Course _meeting;
        private double _met;
        private Step _goal;
        private Step _hint;
        private Step _extra;
        private string _language = TextTable.English;
        /// <summary>What had happened before this flight.</summary>
        private string[] _names;
        private int[] _values;

        public MissionState State { get; private set; }
        /// <summary>Goes up whenever a text has changed, for screens that only want to hear about changes.</summary>
        public int Revision { get; private set; }
        public MissionCast Cast { get; } = new MissionCast();
        /// <summary>What the player hears before the flight, in the order of the screenplay.</summary>
        public List<Step> Briefing { get; } = new List<Step>();

        public string Goal => Text(_goal);
        public bool HasGoal => _goal != null;
        public string Hint => Text(_hint);
        public string Extra => Text(_extra);
        /// <summary>What is said at this moment, on the radio or by the narrator, or nothing.</summary>
        public Step Says => _speaking?.says;
        /// <summary>Who is on the radio, or nothing while nobody speaks or while only the narrator does.</summary>
        public Person Speaker => _speaking?.says.Who == null ? null : _teller.Play.Who(_speaking.says.Who);
        public string Line => Text(_speaking?.says);
        /// <summary>What has been spoken. Without it every line stays for as long as it takes to read.</summary>
        internal Voices Voices { get; set; }
        /// <summary>Somebody new is there. Everything stands still until the player has read who that is.</summary>
        public Person Introduced => _meeting == null ? null : _teller.Play.Who(_meeting.meets.Who);
        public bool Frozen => _meeting != null || Sight == MissionSight.Photo;
        /// <summary>What the player has to decide now, or nothing.</summary>
        public Step Choice => _choosing?.choice;
        public double SecondsToChoose => _choosing == null ? 0 : Math.Max(0, Limit(_choosing.choice) - _chosenIn);
        /// <summary>0..1 of the time to decide that is left.</summary>
        public double ShareToChoose => _choosing == null ? 0 : SecondsToChoose / Limit(_choosing.choice);
        /// <summary>Why it is over, in the words of the screenplay, or nothing when the aircraft was lost.</summary>
        public Step Failure { get; private set; }
        /// <summary>How fast time runs, 1 usually.</summary>
        public double Pace { get; private set; } = 1;
        /// <summary>0..1, how dark the screen is.</summary>
        public double Dark { get; private set; }
        /// <summary>How often this flight has been lost.</summary>
        public int Failures { get; private set; }

        /// <summary>Things that the campaign has to write down: a fact learnt, something that people will remember, somebody new.</summary>
        public event Action<Step> Noted;

        /// <summary>The language of the lines, two letters.</summary>
        public string Language
        {
            set
            {
                _language = value;
                Revision++;
            }
        }

        internal Mission(FlightSession session)
        {
            _session = session;
        }

        private static double Limit(Step choice) => choice.Seconds > 0 ? choice.Seconds : UsualSecondsToChoose;

        private string Text(Step step) => step == null ? "" : _teller.Fill(step.Text, _language);

        // ---- Begin and end -----------------------------------------------------------------------------------------------------------

        /// <summary>Puts everything in its place and collects what is said before the flight.</summary>
        public void Prepare(Storyteller teller, Step flight)
        {
            _teller = teller;
            _flight = flight;
            Failures = 0;
            _teller.Facts.Clear("flight.");
            _teller.Facts.Write(out _names, out _values);
            Set();
        }

        private void Set()
        {
            Forget();
            Briefing.Clear();
            Cast.Clear();
            _stage = Stage.Usual;
            _plan = new FlightPlan { start = StartPoint.Runway, hour = 10, weather = WeatherKind.Clear, story = true };
            _main = new Course { strand = new Strand(_teller.Play.Labels[_flight.Label] + 1, _flight.To) };
            State = MissionState.Ready;
            while (true)
            {
                Step step = _teller.Next(_main.strand);
                if (step == null || step.Kind == StepKind.Do && step.Words[0] == "fly")
                {
                    break;
                }

                switch (step.Kind)
                {
                    case StepKind.Brief:
                    case StepKind.Say: Briefing.Add(step); break;
                    case StepKind.Do when IsPlan(step.Words): Plan(step.Words); break;
                    default: _early.Add(step); break;
                }
            }

            _session.Begin(_plan);
            Apply();
            foreach (Step step in _early)
            {
                Do(_main, step);
            }

            _early.Clear();
            Cast.Update(Company(), _session.Ground, Battle, 0);
            _session.Combat?.Show(0);
            _session.Camera.SetMode(CameraMode.Orbit);
            Remember(inFlight: false);
            Revision++;
        }

        private readonly List<Step> _early = new List<Step>();

        /// <summary>The player has heard enough and flies.</summary>
        public void Start()
        {
            if (State == MissionState.Ready)
            {
                State = MissionState.Flying;
                _session.Camera.Restart();
                Revision++;
            }
        }

        /// <summary>Once more, from the last safe place.</summary>
        public void Retry()
        {
            Memory m = _memory;
            if (!m.inFlight)
            {
                _teller.Facts.Read(_names, _values);
                Set();
                Start();
                return;
            }

            Forget();
            _teller.Facts.Read(m.names, m.values);
            _stage = m.stage;
            Cast.CopyFrom(m.cast);
            _main = new Course { strand = new Strand(m.at, _flight.To) };
            foreach (Event e in m.events)
            {
                _events.Add(new Event { step = e.step, start = e.start, begins = Watches(e.step.Words) });
            }

            _goal = m.goal;
            _hint = m.hint;
            _extra = m.extra;
            FlightPlan plan = _plan;
            plan.placed = true;
            plan.position = m.position;
            plan.heading = m.heading;
            plan.speed = m.speed;
            plan.fuel = m.fuel;
            plan.hour = _session.Sky.Hour;
            _session.Begin(plan);
            Apply();
            State = MissionState.Flying;
            Revision++;
        }

        /// <summary>What a flight waits for that nobody wants to happen.</summary>
        private static readonly string[] Mishaps = { "lost", "hurt", "time", "leaks", "seen", "locked", "shot" };

        /// <summary>Whether the block of an event only runs when something goes wrong.</summary>
        internal static bool IsMishap(Step on) => Array.IndexOf(Mishaps, on.Words[0]) >= 0;

        /// <summary>
        /// The player does without the rest of this flight. Returns everything in it that has not happened yet, one part after the other, so that
        /// nothing that has to be decided or remembered is left out.
        /// </summary>
        public List<Strand> Leave()
        {
            var rest = new List<Strand>();
            foreach (Course c in _courses)
            {
                rest.Add(Rest(c));
            }

            foreach (Event e in _events)
            {
                if (!IsMishap(e.step))
                {
                    rest.Add(new Strand(e.start, e.step.To));
                }
            }

            if (_main != null)
            {
                rest.Add(Rest(_main));
            }

            Forget();
            Cast.Clear();
            State = MissionState.None;
            _stage = Stage.Usual;
            Apply();
            return rest;
        }

        private static Strand Rest(Course course)
        {
            if (course.choice != null)
            {
                // It has been asked, but not answered yet.
                Storyteller.Go(course.strand, course.strand.At - 1);
            }

            return course.strand;
        }

        /// <summary>The curtain falls, for example because the player goes back to the menu.</summary>
        public void Close()
        {
            Leave();
            _teller = null;
            _main = null;
        }

        private void Forget()
        {
            LookBack();
            _courses.Clear();
            _events.Clear();
            _task = null;
            _taskDone = false;
            _speaking = _choosing = _meeting = null;
            _said = _silence = 0;
            _goal = _hint = _extra = null;
            Failure = null;
            Pace = 1;
            Dark = 0;
            _darkGoal = 0;
            _darkSpeed = 1;
            _seen = 0;
            _seenOnce = false;
            _clock = -1;
            _braked = _fastest = 0;
            _downs = _leaks = _quits = _lockedShots = 0;
            Pointed = WidgetId.None;
            _shot = false;
            _signal = 0;
            _beep = 0;
            _marked = null;
        }

        private void Remember(bool inFlight)
        {
            Memory m = _memory;
            m.inFlight = inFlight;
            m.at = _main.strand.At;
            m.position = _session.Position;
            m.heading = Company().heading;
            m.speed = Math.Max(150, _session.Aircraft.State.velocity.Magnitude);
            m.fuel = _session.Aircraft.Telemetry.fuelFraction;
            m.goal = _goal;
            m.hint = _hint;
            m.extra = _extra;
            m.stage = _stage;
            _teller.Facts.Write(out m.names, out m.values);
            m.events.Clear();
            m.events.AddRange(_events);
            m.cast.CopyFrom(Cast);
        }

        private void Fail(Step why)
        {
            if (State == MissionState.Flying)
            {
                LookBack();
                State = MissionState.Failed;
                Failure = why;
                Failures++;
                _choosing = null;
                Pace = 1;
                Revision++;
            }
        }

        // ---- Every frame -------------------------------------------------------------------------------------------------------------

        private Battle Battle => _session.Combat?.Battle;

        private Company Company()
        {
            Vec3d v = _session.Aircraft.State.velocity;
            _session.Attitude.ToEuler(out double roll, out double pitch, out double yaw);
            double flat = v.x * v.x + v.y * v.y;
            return new Company
            {
                position = _session.Position,
                velocity = v,
                // Going straight up or down it keeps the course it had.
                heading = flat > 900 && Math.Abs(pitch) < 1.2 ? _course = Math.Atan2(v.y, v.x) : flat > 900 ? _course : yaw,
                bank = Math.Abs(pitch) < 1.2 ? roll : 0,
                flying = State == MissionState.Flying && !_session.Lost && !_session.Aircraft.Telemetry.weightOnWheels,
            };
        }

        private const double BetweenPuffs = 0.085;
        private double _course;
        private double _smoking;

        /// <summary>Everybody on the stage moves, right after the player has.</summary>
        internal void Move(double dt)
        {
            if (State != MissionState.Flying && State != MissionState.Failed && State != MissionState.Done || _teller == null)
            {
                return;
            }

            Cast.Update(Company(), _session.Ground, Battle, dt);
            if (Cast.Down >= 0)
            {
                _session.Combat?.Explode(Cast[Cast.Down].position, 1.8);
            }

            _smoking -= dt;
            if (_smoking <= 0 && dt > 0)
            {
                _smoking = BetweenPuffs;
                for (int i = 0; i < MissionCast.Most; i++)
                {
                    ref readonly CastMember m = ref Cast[i];
                    if (m.there && m.smoke > 0.05)
                    {
                        _session.Trails.Combat?.Trail(m.Deck, m.velocity, m.smoke);
                    }

                    if (m.there && m.fire > 0)
                    {
                        _session.Trails.Combat?.Carry(m.fire, m.Deck);
                    }
                }
            }

            if (Cast.Vanished >= 0)
            {
                _session.Raise(SessionCue.Vanished);
            }

            for (int i = 0; Battle != null && i < FighterSet.Most; i++)
            {
                int whom = Battle.Fighters[i].Flies && Battle.Fighters[i].mood == FighterMood.Errand ? Cast.Find(Battle.Fighters[i].name) : -1;
                if (whom >= 0)
                {
                    Battle.Guide(Cast[whom].id, Cast[whom].position);
                }
            }
        }

        /// <param name="real">Seconds on the clock of the player, who decides in slow motion.</param>
        internal void Direct(double real, double dt)
        {
            if (State != MissionState.Flying)
            {
                return;
            }

            if (_session.Lost)
            {
                LookBack();
                Pace = 1;
                if (_session.Over)
                {
                    Fail(null);
                }

                return;
            }

            if (_meeting != null)
            {
                _met += real;
                if (_met > StandsStill)
                {
                    GoOn();
                }

                return;
            }

            Pace = SimMath.Damp(Pace, _choosing != null ? SlowMotion : 1, PaceChange, real);
            Dark = SimMath.MoveTowards(Dark, _darkGoal, _darkSpeed * real);
            if (_looking != null)
            {
                GoOnLooking(real);
                End();
                return;
            }

            Measure(dt);
            if (_choosing != null)
            {
                _chosenIn += real;
                if (_chosenIn > Limit(_choosing.choice))
                {
                    // Whoever says nothing has chosen that. It is always the last answer.
                    Choose(_choosing.choice.Answers.Length - 1);
                }
            }

            Speak(real);
            Begin(dt);
            // The newest first: what has just happened matters more than what was being said.
            for (int i = _courses.Count - 1; i >= 0; i--)
            {
                Advance(_courses[i], dt);
                if (State != MissionState.Flying)
                {
                    return;
                }

                if (_courses[i].over)
                {
                    _courses.RemoveAt(i);
                }
            }

            if (_task != null && !_taskDone && Fulfilled(_task, dt))
            {
                _taskDone = true;
                _session.Raise(SessionCue.GuideStep);
                Revision++;
            }

            Advance(_main, dt);
            End();
        }

        private void End()
        {
            if (_main.over && State == MissionState.Flying)
            {
                State = MissionState.Done;
                Pace = 1;
                Revision++;
            }
        }

        // Blocks whose moment has come.
        private void Begin(double dt)
        {
            for (int i = 0; i < _events.Count; i++)
            {
                Event e = _events[i];
                if (Fulfilled(e.begins, dt))
                {
                    _events.RemoveAt(i--);
                    _courses.Add(new Course { strand = new Strand(e.start, e.step.To) });
                }
            }
        }

        private void Advance(Course course, double dt)
        {
            for (int i = 0; i < 200 && !course.over && State == MissionState.Flying; i++)
            {
                if (course.says != null || course.choice != null || course.meets != null)
                {
                    return;
                }

                if (course.waits != null)
                {
                    if (!Fulfilled(course.waits, i == 0 ? dt : 0))
                    {
                        return;
                    }

                    course.waits = null;
                }

                Step step = _teller.Next(course.strand);
                if (step == null)
                {
                    course.over = true;
                    return;
                }

                if (step.Kind == StepKind.Look && (_speaking != null || _choosing != null))
                {
                    // Whoever speaks finishes first, and so does whoever decides.
                    Storyteller.Go(course.strand, course.strand.At - 1);
                    return;
                }

                Do(course, step);
            }
        }

        private void Do(Course course, Step step)
        {
            switch (step.Kind)
            {
                case StepKind.Say:
                case StepKind.Where:
                    course.says = step;
                    break;
                case StepKind.Goal:
                    _goal = step;
                    _hint = null;
                    Revision++;
                    break;
                case StepKind.Hint:
                    _hint = step;
                    Revision++;
                    break;
                case StepKind.Extra:
                    _extra = step;
                    Revision++;
                    break;
                case StepKind.Fail:
                    Fail(step);
                    break;
                case StepKind.On:
                    _events.Add(new Event { step = step, start = course.strand.At, begins = Watches(step.Words) });
                    Storyteller.Go(course.strand, step.To);
                    break;
                case StepKind.Choice:
                    course.choice = step;
                    break;
                case StepKind.Do:
                    Order(course, step.Words, step.At);
                    break;
                case StepKind.Look:
                    Look(course, step.Words, step.At);
                    break;
                case StepKind.Meet:
                    Noted?.Invoke(step);
                    course.meets = step;
                    _meeting = course;
                    _met = 0;
                    _session.Controls.Touch.CancelAll();
                    Revision++;
                    break;
                case StepKind.Sound:
                case StepKind.Music:
                case StepKind.Learn:
                case StepKind.Changed:
                case StepKind.Report:
                    Noted?.Invoke(step);
                    break;
            }
        }

        /// <summary>
        /// Goes through a flight line by line without flying it, whatever a line hangs on, and says which of them nobody could carry out. For the
        /// test that reads the whole screenplay, and for whoever writes one.
        /// </summary>
        public List<string> Rehearse(Storyteller teller, Step flight)
        {
            var problems = new List<string>();
            try
            {
                Prepare(teller, flight);
            }
            catch (FormatException e)
            {
                problems.Add(flight.At + ": " + e.Message);
                return problems;
            }

            for (int i = _teller.Play.Labels[flight.Label] + 1; i < flight.To; i++)
            {
                Step step = _teller.Play.Steps[i];
                string word = step.Words.Length > 0 ? step.Words[0] : "";
                try
                {
                    if (step.Kind == StepKind.On)
                    {
                        Fulfilled(Watches(step.Words), 0);
                    }
                    else if (step.Kind == StepKind.Look)
                    {
                        Look(new Course(), step.Words, step.At);
                    }
                    else if (step.Kind == StepKind.Do && word != "fly" && word != "cut" && !IsPlan(step.Words))
                    {
                        if (word == "enemies" || word == "ace" || word == "drones")
                        {
                            Battle?.Fighters.Reset();
                        }

                        var course = new Course();
                        Order(course, step.Words, step.At);
                        Fulfilled(course.waits ?? (word == "task" ? _task : Array.Empty<Watch>()), 0);
                    }
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException)
                {
                    problems.Add(step.At + ": " + e.Message);
                }
            }

            Close();
            return problems;
        }

        // ---- Radio and decisions -----------------------------------------------------------------------------------------------------

        // One voice at a time. Whoever began last comes first, and the main thread of the flight last.
        private void Speak(double dt)
        {
            if (_speaking != null)
            {
                _said += dt;
                if (_said < _lineSeconds)
                {
                    return;
                }

                _speaking.says = null;
                _speaking = null;
                _silence = BetweenLines;
                Revision++;
            }

            _silence -= dt;
            if (_silence > 0 || _choosing != null)
            {
                return;
            }

            for (int i = _courses.Count; i >= 0; i--)
            {
                Course c = i > 0 ? _courses[i - 1] : _main;
                if (_looking != null && c != _looking)
                {
                    continue;
                }

                if (c.says != null)
                {
                    _speaking = c;
                    _said = 0;
                    double voice = Voices?.Seconds(_teller.Voice(c.says.Who, c.says.Text)) ?? 0;
                    _lineSeconds = voice > 0 ? voice : SimMath.Clamp(LineBase + PerLetter * Text(c.says).Length, ShortestLine, LongestLine);
                    _session.Raise(c.says.Who == null ? SessionCue.Click : SessionCue.Radio);
                    Revision++;
                    return;
                }

                if (c.choice != null)
                {
                    _choosing = c;
                    _chosenIn = 0;
                    _session.Controls.Touch.CancelAll();
                    Revision++;
                    return;
                }
            }
        }

        /// <summary>The player has read the line, or who somebody is, and wants to go on.</summary>
        public void NextLine()
        {
            if (_meeting != null)
            {
                if (_met > ShortestLook)
                {
                    GoOn();
                }

                return;
            }

            _said = _speaking != null ? _lineSeconds : _said;
        }

        private void GoOn()
        {
            _meeting.meets = null;
            _meeting = null;
            Revision++;
        }

        public bool Open(Answer answer) => _teller.Open(answer);

        public string Text(Phrase phrase) => _teller == null ? "" : _teller.Fill(phrase, _language);

        public void Choose(int answer)
        {
            Course c = _choosing;
            if (c == null || answer < 0 || answer >= c.choice.Answers.Length || !_teller.Open(c.choice.Answers[answer]))
            {
                return;
            }

            _teller.Choose(c.strand, c.choice, answer);
            c.choice = null;
            _choosing = null;
            _silence = BetweenLines;
            Revision++;
        }
    }
}
