using System;
using System.Collections.Generic;

namespace BlackHorizon.Story
{
    /// <summary>One text of the story in both languages.</summary>
    public sealed class Phrase
    {
        public static readonly Phrase Empty = new Phrase("", "");

        public readonly string En;
        public readonly string Es;

        public Phrase(string en, string es)
        {
            En = en;
            Es = es;
        }

        /// <param name="language">Two letters, as in <see cref="Localisation.TextTable.Language"/>.</param>
        public string In(string language) => language == Localisation.TextTable.Spanish ? Es : En;
    }

    /// <summary>A text that only counts under a condition, or always.</summary>
    public sealed class Remark
    {
        public Condition When;
        public Phrase Text;
    }

    /// <summary>Which pictures show somebody, under a condition or always.</summary>
    public sealed class Portrait
    {
        public Condition When;
        public string Name;
    }

    /// <summary>Somebody who speaks.</summary>
    public sealed class Person
    {
        public string Id;
        public Phrase Name = Phrase.Empty;
        /// <summary>The name on the radio, or nothing for people who do not fly.</summary>
        public Phrase Call;
        public Phrase Role = Phrase.Empty;
        /// <summary>The one sentence on the picture with which they are introduced.</summary>
        public Phrase Says = Phrase.Empty;
        /// <summary>Their colour: aeris, varkos, spectre, civitas.</summary>
        public string Side = "aeris";
        /// <summary>The fact that says how they feel about the player, or nothing.</summary>
        public string Trust;
        /// <summary>Their pictures. The first that holds counts; without any it is the one with their own name.</summary>
        public readonly List<Portrait> Portraits = new List<Portrait>();
        /// <summary>What the page about them says. All that hold are shown, one below the other.</summary>
        public readonly List<Remark> About = new List<Remark>();
    }

    /// <summary>One of the things that show what really happened.</summary>
    public sealed class Proof
    {
        public string Id;
        public Phrase Name = Phrase.Empty;
        public Phrase Text = Phrase.Empty;
        /// <summary>What the page says as long as the player does not have it.</summary>
        public Phrase Missing = Phrase.Empty;

        /// <summary>The fact that is set when the player has it.</summary>
        public string Fact => "proof." + Id;
    }

    /// <summary>One of the ways in which the story can end.</summary>
    public sealed class Ending
    {
        public string Id;
        public Phrase Name = Phrase.Empty;
        /// <summary>What it came to, in a sentence.</summary>
        public Phrase Text = Phrase.Empty;
        /// <summary>For whoever has seen another one: what it hangs on.</summary>
        public Phrase Hint = Phrase.Empty;
    }

    /// <summary>A place on the map with a name: metres east and north of the base, and above the sea.</summary>
    public sealed class Place
    {
        public string Id;
        public double East;
        public double North;
        public double Height;
        public Phrase Name = Phrase.Empty;
    }

    /// <summary>A view for a scene: where the camera stands, where it looks, and how it moves.</summary>
    public sealed class Shot
    {
        public string Id;
        /// <summary>East, north and above the sea, metres.</summary>
        public double[] From;
        public double[] At;
        /// <summary>From top to bottom, degrees.</summary>
        public double Fov = 40;
        /// <summary>How far the camera travels to the right while one looks, metres per second.</summary>
        public double Drift;
        /// <summary>How much brighter the picture is than the eye would see it, for something that lies in the shade.</summary>
        public double Light = 1;
    }

    public sealed class Chapter
    {
        public string Id;
        /// <summary>0 for the prologue, and -1 for a flight between two chapters.</summary>
        public int Number;
        public int Act;
        public Phrase Title = Phrase.Empty;
        /// <summary>Day and place.</summary>
        public Phrase When = Phrase.Empty;
        /// <summary>What has happened so far, in a sentence or two. Those that hold are shown one after the other.</summary>
        public readonly List<Remark> SoFar = new List<Remark>();
        /// <summary>Its first and its last step, the last one not included.</summary>
        public int Start;
        public int End;

        public bool Side => Number < 0;
    }

    public enum StepKind
    {
        // Handled by the storyteller itself.
        Jump,
        Unless,
        Set,
        // Shown by whoever plays the story.
        /// <summary>The title of the chapter, for chapters that begin before it. Without this step it comes first.</summary>
        Title,
        /// <summary>Somebody says something. <see cref="Step.Who"/> is nothing for the narrator.</summary>
        Say,
        /// <summary>Large letters on black.</summary>
        Card,
        Choice,
        /// <summary>A place where a saved story can go on, and what it is called.</summary>
        Scene,
        Flight,
        FlightEnd,
        Report,
        /// <summary>What is behind the words: a view, an hour, the weather.</summary>
        Look,
        /// <summary>A drawn picture or a film in place of the view, until the next look.</summary>
        Picture,
        /// <summary>Nothing but the film, until it is over.</summary>
        Watch,
        Where,
        Meet,
        Learn,
        /// <summary>Something that people will remember. It is said at once and stands in the report.</summary>
        Changed,
        Music,
        Sound,
        /// <summary>Another chapter in between, and where it goes on afterwards.</summary>
        Visit,
        /// <summary>What became of somebody, with their picture.</summary>
        Fate,
        Finish,
        // Only in flight.
        /// <summary>What the player hears before it.</summary>
        Brief,
        /// <summary>A block that begins when something happens, whatever else is going on.</summary>
        On,
        /// <summary>What to do now, and in smaller letters how.</summary>
        Goal,
        Hint,
        /// <summary>Something that one may do as well.</summary>
        Extra,
        Fail,
        /// <summary>Everything else that happens in a flight. The first word says what.</summary>
        Do,
    }

    public sealed class Answer
    {
        public Phrase Text = Phrase.Empty;
        /// <summary>What hangs on it, or nothing.</summary>
        public Phrase Stakes;
        public Condition When;
        /// <summary>Says why it cannot be chosen when the condition does not hold. Without it the answer is not shown at all.</summary>
        public Phrase Locked;
        /// <summary>Where the story goes on.</summary>
        public int Start;
    }

    /// <summary>What somebody looks like while they speak. The portraits have one picture for each, in this order.</summary>
    public enum Face
    {
        Calm,
        Warm,
        Hard,
        Sad,
        Wide,
    }

    /// <summary>One step of the story.</summary>
    public sealed class Step
    {
        public StepKind Kind;
        /// <summary>File and line, for messages.</summary>
        public string At;
        public string Who;
        /// <summary>How it is said, as a screenplay has it in brackets, or nothing.</summary>
        public Phrase Mood;
        public Face Face;
        public Phrase Text;
        /// <summary>Everything after the first word, or for <see cref="StepKind.Do"/> all of it.</summary>
        public string[] Words = Array.Empty<string>();
        /// <summary>The step only counts when this holds.</summary>
        public Condition When;
        /// <summary>Where a jump goes, or the end of the block of an event.</summary>
        public int To;
        public Answer[] Answers;
        /// <summary>Seconds to choose in, or 0.</summary>
        public double Seconds;
        /// <summary>The name of a scene, a flight or something that is remembered, within the whole story: "lamplighters/hangar".</summary>
        public string Label;
    }

    /// <summary>The whole story: people, places, proofs and all chapters as one list of steps. Read by <see cref="ScreenplayReader"/>.</summary>
    public sealed class Screenplay
    {
        public readonly List<Person> People = new List<Person>();
        public readonly List<Place> Places = new List<Place>();
        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<Proof> Proofs = new List<Proof>();
        public readonly List<Ending> Endings = new List<Ending>();
        public readonly List<Chapter> Chapters = new List<Chapter>();
        /// <summary>Words that stand for the value of a fact, such as the callsign: 0 is the first of them.</summary>
        public readonly Dictionary<string, List<Phrase>> Lists = new Dictionary<string, List<Phrase>>(StringComparer.Ordinal);
        public readonly List<Step> Steps = new List<Step>();
        public readonly Dictionary<string, int> Labels = new Dictionary<string, int>(StringComparer.Ordinal);

        public Person Who(string id) => People.Find(p => p.Id == id);

        public Place Where(string id) => Places.Find(p => p.Id == id);

        public Shot View(string id) => Shots.Find(s => s.Id == id);

        public Proof Proof(string id) => Proofs.Find(p => p.Id == id);

        public Ending Ending(string id) => Endings.Find(e => e.Id == id);

        public Chapter Chapter(string id) => Chapters.Find(c => c.Id == id);

        public Chapter ChapterOf(int step) => Chapters.Find(c => step >= c.Start && step < c.End);

        /// <summary>The chapter that follows, leaving out the flights in between. Nothing after the last one.</summary>
        public Chapter After(Chapter chapter)
        {
            for (int i = Chapters.IndexOf(chapter) + 1; i < Chapters.Count; i++)
            {
                if (!Chapters[i].Side)
                {
                    return Chapters[i];
                }
            }

            return null;
        }
    }
}
