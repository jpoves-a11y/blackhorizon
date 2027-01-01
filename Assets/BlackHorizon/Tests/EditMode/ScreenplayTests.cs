using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using BlackHorizon.Story;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>
    /// The real story, from the files of the project: read, walked through from end to end by somebody who answers at random, and every one of
    /// its flights flown.
    /// </summary>
    public sealed class ScreenplayTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();
        private static readonly string[] Languages = { TextTable.English, TextTable.Spanish };
        private static string[] _problems;
        private static readonly Screenplay Play = Load();

        internal static Screenplay Load()
        {
            string[] files = Directory.GetFiles(Path.Combine(TestData.Root, "Assets/BlackHorizon/Data/Story"), "*.txt").OrderBy(f => f, StringComparer.Ordinal).ToArray();
            return ScreenplayReader.Read(files.Select(Path.GetFileName).ToArray(), files.Select(File.ReadAllText).ToArray(), out _problems);
        }

        private static FlightSession Session(string language = TextTable.English)
        {
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), Terrain, TestData.LoadWeapons())
            {
                Texts = TestData.Texts(language),
            };
            session.SetLayout(ScreenLayout.Phone);
            session.Story.Language = language;
            return session;
        }

        private static IEnumerable<string> Flights() => Play.Steps.Where(s => s.Kind == StepKind.Flight).Select(s => s.Label);

        // ---- What is written down ------------------------------------------------------------------------------------------------------

        [Test]
        public void Is_read_without_a_mistake()
        {
            Assert.That(_problems, Is.Empty);
            Assert.That(Play.Chapters.Where(c => !c.Side).Select(c => c.Number), Is.EqualTo(Enumerable.Range(0, 18)), "a prologue, sixteen chapters and an epilogue");
            Assert.That(Play.Chapters.Where(c => c.Side).Count(), Is.EqualTo(3));
            Assert.That(Play.Endings.Count, Is.EqualTo(4));
        }

        [Test]
        public void Every_chapter_says_what_has_happened_so_far()
        {
            foreach (Chapter c in Play.Chapters)
            {
                foreach (string language in Languages)
                {
                    Assert.That(c.Title.In(language), Is.Not.Empty, c.Id);
                    Assert.That(c.When.In(language), Is.Not.Empty, c.Id);
                }

                Assert.That(c.SoFar.Count, c.Number <= 0 && !c.Side || Play.After(c) == null ? Is.GreaterThanOrEqualTo(0) : Is.GreaterThan(0), c.Id);
            }
        }

        /// <summary>Nobody reads a wall of text on a telephone, and nobody can read much while flying.</summary>
        [Test]
        public void Every_text_is_short_enough_for_its_place()
        {
            var tooLong = new List<string>();
            void Look(string what, string at, Phrase text, int most)
            {
                foreach (string language in Languages.Where(l => text != null && text.In(l).Length > most))
                {
                    tooLong.Add($"{at}: {what} with {text.In(language).Length} letters instead of {most}: {text.In(language)}");
                }
            }

            bool flying = false;
            foreach (Step s in Play.Steps)
            {
                switch (s.Kind)
                {
                    case StepKind.Do when s.Words[0] == "fly": flying = true; break;
                    case StepKind.FlightEnd: flying = false; break;
                    case StepKind.Say: Look(flying ? "a line on the radio" : "a line", s.At, s.Text, flying ? 125 : 260); break;
                    case StepKind.Brief: Look("a briefing", s.At, s.Text, 230); break;
                    case StepKind.Goal: Look("a goal", s.At, s.Text, 46); break;
                    case StepKind.Hint: Look("a hint", s.At, s.Text, 96); break;
                    case StepKind.Extra: Look("an extra", s.At, s.Text, 70); break;
                    case StepKind.Fail: Look("a failure", s.At, s.Text, 150); break;
                    case StepKind.Card: Look("a card", s.At, s.Text, 60); break;
                    case StepKind.Where: Look("a place", s.At, s.Text, 60); break;
                    case StepKind.Report: Look("a report", s.At, s.Text, 190); break;
                    case StepKind.Changed: Look("what is remembered", s.At, s.Text, 150); break;
                    case StepKind.Fate: Look("a fate", s.At, s.Text, 190); break;
                    case StepKind.Choice:
                        Look("a question", s.At, s.Text, flying ? 110 : 170);
                        foreach (Answer a in s.Answers)
                        {
                            Look("an answer", s.At, a.Text, flying ? 60 : 100);
                            Look("what hangs on it", s.At, a.Stakes, flying ? 90 : 170);
                            Look("why it is locked", s.At, a.Locked, 130);
                        }

                        break;
                }
            }

            foreach (Person p in Play.People)
            {
                Look("a name", p.Id, p.Name, 34);
                Look("a callsign", p.Id, p.Call, 12);
                Look("a role", p.Id, p.Role, 60);
                Look("what somebody says", p.Id, p.Says, 90);
                p.About.ForEach(r => Look("something about somebody", p.Id, r.Text, 130));
            }

            Assert.That(tooLong, Is.Empty);
        }

        /// <summary>Whoever wants to write another chapter has nothing else to go by.</summary>
        [Test]
        public void The_guide_explains_every_word_that_the_story_uses()
        {
            string guide = File.ReadAllText(Path.Combine(TestData.Root, "docs/STORY_LANGUAGE.md"));
            IEnumerable<string> lines = Directory.GetFiles(Path.Combine(TestData.Root, "Assets/BlackHorizon/Data/Story"), "*.txt").SelectMany(File.ReadAllLines);
            IEnumerable<string> words = lines.Select(l => Regex.Match(l.Trim(), "^[a-z_]+").Value).Concat(Mission.Conditions)
                .Where(w => w.Length > 0 && Play.Who(w) == null).Distinct();
            Assert.That(words.Where(w => !Regex.IsMatch(guide, "(^|`)" + w + "(?![a-z])", RegexOptions.Multiline)), Is.Empty);
        }

        [Test]
        public void Every_name_on_the_display_can_be_drawn()
        {
            foreach (string language in Languages)
            {
                IEnumerable<Phrase> others = Play.People.Where(p => p.Id != Campaign.You).Select(p => p.Call ?? p.Name);
                foreach (Phrase name in others.Concat(Play.Places.Select(p => p.Name)).Concat(Play.Lists["you.call"]))
                {
                    foreach (char letter in name.In(language).ToUpperInvariant())
                    {
                        Assert.That(StrokeFont.Draws(letter), $"\"{letter}\" in \"{name.In(language)}\"");
                    }
                }
            }
        }

        // ---- Places and views ------------------------------------------------------------------------------------------------------------

        private static double Ground(double north, double east) => Math.Max(0, Terrain.Height(north, east));

        /// <summary>Under the grass nobody would see a fire, and the arrow would point into the earth.</summary>
        [Test]
        public void Every_place_lies_above_the_ground()
        {
            foreach (Place p in Play.Places)
            {
                Assert.That(p.Height - Ground(p.North, p.East), Is.GreaterThan(1.5), p.Id);
            }
        }

        [Test]
        public void Nothing_stands_in_front_of_a_view()
        {
            var scenery = new SceneryScatter(Terrain);
            string[] shown = Play.Steps.Where(s => s.Kind == StepKind.Look).SelectMany(s => s.Words).ToArray();
            foreach (Shot s in Play.Shots)
            {
                Assert.That(shown, Does.Contain(s.Id), "nobody ever sees it");
                double east = s.At[0] - s.From[0], north = s.At[1] - s.From[1], up = s.At[2] - s.From[2], far = Math.Sqrt(east * east + north * north);
                // What one looks at may stand in the grass, and a tree far away hides little.
                for (double way = 0; way < 0.92 * far; way += 6)
                {
                    double e = s.From[0] + east * way / far, n = s.From[1] + north * way / far, height = s.From[2] + up * way / far;
                    Assert.That(height - Ground(n, e), Is.GreaterThan(1.2), $"{s.Id}: the ground after {way:0} m");
                    int cx = (int)Math.Floor(e / SceneryScatter.CellSize), cz = (int)Math.Floor(n / SceneryScatter.CellSize);
                    for (int cell = 0; cell < 9 && way < Math.Min(400, 0.7 * far); cell++)
                    {
                        if (scenery.TryTree(cx + cell % 3 - 1, cz + cell / 3 - 1, out Tree tree))
                        {
                            double away = Math.Sqrt((tree.East - e) * (tree.East - e) + (tree.North - n) * (tree.North - n));
                            Assert.That(away > 0.4 * tree.Height || height > tree.Ground + tree.Height, $"{s.Id}: a tree after {way:0} m");
                        }
                    }
                }
            }
        }

        /// <summary>A word that nobody knows would show the wrong place, hour or weather without a complaint.</summary>
        [Test]
        public void Every_landscape_behind_a_scene_says_where_and_when_it_is()
        {
            bool flying = false;
            int dark = 0;
            foreach (Step s in Play.Steps)
            {
                flying = s.Kind == StepKind.Flight || flying && s.Kind != StepKind.FlightEnd;
                if (s.Kind != StepKind.Look || flying)
                {
                    continue;
                }

                Assert.That(s.Words, Has.Length.InRange(3, 4), s.At);
                Assert.That(Play.View(s.Words[0]), Is.Not.Null, s.At);
                Assert.That(double.Parse(s.Words[1], CultureInfo.InvariantCulture), Is.InRange(0, 24), s.At);
                Assert.That(Enum.TryParse(s.Words[2], true, out WeatherKind _), $"{s.At}: {s.Words[2]}");
                Assert.That(s.Words.Skip(3), Is.Empty.Or.EqualTo(new[] { "dark" }), s.At);
                dark += s.Words.Length - 3;
            }

            Assert.That(dark, Is.GreaterThanOrEqualTo(3), "the evening of the birthday and the morning of the lamps");
        }

        /// <summary>They go out on the first evening, and nobody has been up there since. So no flight may begin with one of them burning.</summary>
        [Test]
        public void The_lighthouses_stay_dark_until_somebody_brings_bulbs()
        {
            string[] before = { "lamps/round", "behind/zhelan" }, all = { "Tom", "Widow", "Drunk", "Mercy" };
            foreach (Step flight in Play.Steps.Where(s => s.Kind == StepKind.Flight))
            {
                IEnumerable<Step> first = Play.Steps.SkipWhile(s => s != flight).Skip(1).TakeWhile(s => s.Kind != StepKind.Do || s.Words[0] != "fly");
                bool dark = first.Any(s => s.Kind == StepKind.Do && s.Words[0] == "lamps" && s.Words[1] == "off" && (s.Words[2] == "all" || all.All(s.Words.Contains)));
                Assert.That(dark, Is.EqualTo(!before.Contains(flight.Label)), flight.Label);
            }
        }

        private static readonly string[] Meanwhile = { "wait", "boom", "burn", "smoke", "gone", "hurt", "lights", "lamps", "add", "route" };

        /// <summary>The camera may leave the cockpit for a moment. Nobody is told to do anything meanwhile, and it is back before they are missed.</summary>
        [TestCaseSource(nameof(Languages))]
        public void The_camera_soon_comes_back_to_the_aircraft(string language)
        {
            var voices = new Voices(VoiceTests.Index(language));
            int looks = 0;
            bool flying = false;
            double seconds = -1;
            string from = "";
            foreach (Step s in Play.Steps)
            {
                flying = s.Kind == StepKind.Flight || flying && s.Kind != StepKind.FlightEnd;
                bool back = s.Kind == StepKind.Look && s.Words[0] == "back";
                if (flying && s.Kind == StepKind.Look && !back)
                {
                    looks += seconds < 0 ? 1 : 0;
                    from = seconds < 0 ? s.At : from;
                    seconds = Math.Max(0, seconds);
                }
                else if (back)
                {
                    Assert.That(seconds, Is.InRange(2.5, 15), from);
                    seconds = -1;
                }
                else if (seconds >= 0 && s.Kind == StepKind.Say)
                {
                    seconds += voices.Seconds(Voices.Id(s.Who ?? Voices.Narrator, s.Text.In(TextTable.English)));
                }
                else if (seconds >= 0 && s.Kind == StepKind.Do)
                {
                    Assert.That(Meanwhile, Does.Contain(s.Words[0]), s.At);
                    Assert.That(s.Words[0] != "wait" || s.Words.Length == 2, s.At + ": for how long?");
                    seconds += s.Words[0] == "wait" ? double.Parse(s.Words[1], CultureInfo.InvariantCulture) : 0;
                }
                else if (seconds >= 0)
                {
                    Assert.That(s.Kind == StepKind.Music || s.Kind == StepKind.Sound || s.Kind == StepKind.Set, $"{s.At}: the player cannot see the cockpit since {from}");
                }
            }

            Assert.That(seconds, Is.Negative, from);
            Assert.That(looks, Is.GreaterThanOrEqualTo(5));
        }

        /// <summary>What blows up or burns on the land is neither under the grass nor somewhere in the sky.</summary>
        [Test]
        public void Whatever_burns_can_be_seen()
        {
            int fires = 0;
            foreach (Step s in Play.Steps.Where(s => s.Kind == StepKind.Do && (s.Words[0] == "boom" || s.Words[0] == "burn")))
            {
                Match m = Regex.Match(s.Words[1], @"^([a-z]\w*)?\+?(?:(-?[\d.]+),(-?[\d.]+),(-?[\d.]+))?$");
                Place near = Play.Where(m.Groups[1].Value);
                if (near == null && m.Groups[1].Length > 0)
                {
                    continue;
                }

                double At(int group) => m.Groups[group].Length > 0 ? double.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture) : 0;
                double east = (near?.East ?? 0) + At(2), north = (near?.North ?? 0) + At(3), height = (near?.Height ?? 0) + At(4);
                Assert.That(height - Ground(north, east), Is.InRange(0, 90), s.At);
                fires++;
            }

            Assert.That(fires, Is.GreaterThanOrEqualTo(8));
        }

        // ---- The flights ---------------------------------------------------------------------------------------------------------------

        [TestCaseSource(nameof(Flights))]
        public void Every_order_of_a_flight_can_be_carried_out(string flight)
        {
            FlightSession session = Session();
            Assert.That(session.Story.Rehearse(new Storyteller(Play, new Facts()), Play.Steps[Play.Labels[flight]]), Is.Empty);
        }

        /// <summary>The way that most players will see it: nobody has decided anything special before.</summary>
        [TestCaseSource(nameof(Flights))]
        public void Every_flight_can_be_flown_to_its_end(string flight)
        {
            FlightSession session = Session();
            var facts = new Facts { ["you.call"] = 1, ["trust.mercer"] = 10, ["trust.slate"] = 12, ["trust.voss"] = 12, ["slate.dark"] = 1, ["reed.knows"] = 1 };
            var bot = new StoryPilot(session);
            Mission mission = session.Story;
            mission.Prepare(new Storyteller(Play, facts), Play.Steps[Play.Labels[flight]]);
            mission.Start();
            bool toldWhatToDo = false;
            for (int seconds = 0; mission.State == MissionState.Flying && seconds < 480; seconds++)
            {
                bot.Hands.FlyUntil(() => mission.State != MissionState.Flying, 1, bot.Think);
                toldWhatToDo |= mission.Goal.Length > 0;
                if (mission.Choice != null)
                {
                    mission.Choose(Enumerable.Range(0, mission.Choice.Answers.Length).First(i => mission.Open(mission.Choice.Answers[i])));
                }
            }

            Assert.That(mission.State, Is.EqualTo(MissionState.Done), mission.Failure == null ? session.Lost ? "the aircraft was lost" : "" : mission.Text(mission.Failure.Text));
            Assert.That(toldWhatToDo, "the player has to know what to do");
        }

        // ---- From the first page to the last ----------------------------------------------------------------------------------------------

        /// <summary>What can go wrong in a flight so that people still talk about it afterwards.</summary>
        private static readonly Dictionary<string, string> Mishaps = new Dictionary<string, string>
        {
            { "nobody/beacon", "pike.lost" }, { "birthday/candles", "houses.hit" }, { "third/race", "race.lost" }, { "night/dark", "slate.gone" },
        };

        /// <summary>Goes through the whole story without flying, and looks at every page on the way.</summary>
        /// <param name="unlucky">A flight that is skipped has ended well. In this walk everything goes wrong that a flight can decide.</param>
        private static string Walk(Func<StoryPage, int> decide, bool unlucky = false, HashSet<string> shown = null, string language = TextTable.English)
        {
            var campaign = new Campaign(Session(language), Play, new CampaignSave(), TestData.Texts(language));
            campaign.Begin();
            for (int pages = 0; pages < 6000; pages++)
            {
                StoryPage page = campaign.Show();
                Check(page, campaign.Chapter.Id);
                shown?.Add(page.text);
                foreach (string line in page.lines.Concat(page.changed))
                {
                    shown?.Add(line);
                }

                switch (campaign.Page)
                {
                    case PageKind.Choice:
                        campaign.Choose(decide(page));
                        break;
                    case PageKind.Brief:
                    case PageKind.Flight:
                        if (unlucky && Mishaps.TryGetValue(campaign.Save.label, out string fact))
                        {
                            campaign.Facts[fact] = 1;
                        }

                        campaign.Skip();
                        break;
                    case PageKind.End:
                        string name = page.name;
                        campaign.Next();
                        Assert.That(campaign.Page, Is.EqualTo(PageKind.None), "the book closes after the last page");
                        return Play.Endings.First(e => e.Name.In(language) == name).Id;
                    default:
                        campaign.Next();
                        break;
                }
            }

            Assert.Fail("The story does not come to an end");
            return null;
        }

        private static void Check(StoryPage page, string where)
        {
            var kind = (PageKind)page.kind;
            string at = $"{where}, {kind}, \"{page.text}\"";
            foreach (string text in new[] { page.text, page.title, page.when, page.where, page.name, page.role, page.goal }.Concat(page.lines).Concat(page.changed))
            {
                Assert.That(text, Is.Not.Null.And.Not.Contain("{").And.Not.Contain("}"), at);
            }

            if (kind == PageKind.Talk || kind == PageKind.Card || kind == PageKind.Choice || kind == PageKind.Fate || kind == PageKind.End || kind == PageKind.Learn)
            {
                Assert.That(page.text, Is.Not.Empty, at);
            }

            if (kind == PageKind.Brief)
            {
                Assert.That(page.marks.Count(m => m.name.Length > 0), Is.InRange(1, 5), "whoever takes off knows where to: " + at);
            }

            if (kind == PageKind.Choice)
            {
                Assert.That(page.answers.Count(a => a.open), Is.GreaterThan(1), "a decision has at least two answers: " + at);
            }
        }

        /// <summary>Somebody who has no opinion at all, sixty times. Together they have to see every line that is written.</summary>
        [Test]
        public void Every_way_through_the_story_comes_to_an_end()
        {
            var endings = new Dictionary<string, int>();
            var shown = new HashSet<string>();
            for (int seed = 1; seed <= 60; seed++)
            {
                var dice = new Random(seed);
                string ending = Walk(page =>
                {
                    int[] open = page.answers.Where(a => a.open).Select(a => a.index).ToArray();
                    return open[dice.Next(open.Length)];
                }, seed % 2 == 0, shown);
                endings[ending] = endings.TryGetValue(ending, out int n) ? n + 1 : 1;
            }

            TestContext.Out.WriteLine(string.Join(", ", endings.OrderBy(e => e.Key).Select(e => $"{e.Key} {e.Value}")));
            Assert.That(endings.Count, Is.EqualTo(Play.Endings.Count), "every ending can be reached");

            var never = new List<string>();
            bool flying = false;
            foreach (Step s in Play.Steps)
            {
                flying = s.Kind == StepKind.Flight || flying && s.Kind != StepKind.FlightEnd;
                bool told = s.Kind == StepKind.Say || s.Kind == StepKind.Fate || s.Kind == StepKind.Choice || s.Kind == StepKind.Report || s.Kind == StepKind.Changed;
                if (told && !flying && !s.Text.En.Contains("{") && !shown.Contains(s.Text.En))
                {
                    never.Add(s.At + ": " + s.Text.En);
                }
            }

            Assert.That(never, Is.Empty, "nobody will ever read this");
        }

        [Test]
        public void The_story_comes_to_an_end_in_spanish_too()
        {
            Assert.That(Walk(page => page.answers.First(a => a.open).index, language: TextTable.Spanish), Is.Not.Null);
        }

        /// <summary>Answers like somebody with a mind of their own: whatever is on the list, and otherwise the first that is open.</summary>
        private static string Decide(params string[] answers)
            => Walk(page => (page.answers.FirstOrDefault(a => a.open && answers.Contains(a.text)) ?? page.answers.First(a => a.open)).index);

        [Test]
        public void Whoever_looks_and_asks_and_brings_everybody_home_can_share_the_key()
        {
            Assert.That(Decide("The enemy's boat, on the open channel.", "Fly in front of him.", "Give him the recipe of the cake.", "Stay with Brandt.",
                "Straight on. Through the power line.", "CIVITAS. The white transport.", "\"Is there a Brandt in your book?\"", "Send him our tape.", "Go and look.",
                "\"Take them. Through the front door.\"", "\"The General.\"", "Put it in Kessler's pocket.", "Take your thumb off the trigger.",
                "Unscrew the key."), Is.EqualTo("common"));
        }

        [Test]
        public void The_same_fire_is_another_ending_with_and_without_proof()
        {
            Assert.That(Decide("Give him the recipe of the cake.", "Straight on. Through the power line.", "CIVITAS. The white transport.", "Send him our tape.",
                "\"Take them. Through the front door.\"", "Burn the box."), Is.EqualTo("open"));
            Assert.That(Decide("Nobody. We wait for our own.", "Give him the page.", "Climb over it.", "Cross. The room without windows.", "Keep it.",
                "\"Enjoy your coffee.\"", "Burn the box."), Is.EqualTo("dark"));
            Assert.That(Decide("\"Take it, Mr Cross.\""), Is.EqualTo("somebody"));
        }
    }
}
