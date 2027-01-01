using System;

namespace BlackHorizon.Gameplay
{
    /// <summary>What the player has in front of them while the story is told.</summary>
    public enum PageKind
    {
        /// <summary>No story is being told.</summary>
        None,
        /// <summary>Number and title of a chapter, and what has happened so far.</summary>
        Title,
        /// <summary>Large letters.</summary>
        Card,
        Talk,
        Choice,
        /// <summary>Somebody new, in one sentence.</summary>
        Meet,
        /// <summary>Something that shows what really happened.</summary>
        Learn,
        /// <summary>What is said before a flight.</summary>
        Brief,
        Flight,
        Failed,
        /// <summary>What came of a chapter.</summary>
        Report,
        /// <summary>What became of somebody.</summary>
        Fate,
        End,
        /// <summary>A film without words. It goes on by itself when the film is over.</summary>
        Watch,
    }

    /// <summary>A place on the map: metres east and north of the base.</summary>
    [Serializable]
    public sealed class StoryMark
    {
        public string name = "";
        public double east;
        public double north;
    }

    /// <summary>Somebody who stands in the scene: the one who speaks, or the one who listens.</summary>
    [Serializable]
    public sealed class StoryActor
    {
        public string who = "";
        public string portrait = "";
        /// <summary>The place of the mood among the pictures of a portrait: calm, warm, hard, sad, wide.</summary>
        public int face;
        /// <summary>On which side. The player is always on the left.</summary>
        public bool right;
        public bool speaks;
    }

    /// <summary>
    /// One page of the story as a screen shows it, in the language of the player: plain texts that both front ends only have to put in their place.
    /// Whatever a page does not have is empty.
    /// </summary>
    [Serializable]
    public sealed class StoryPage
    {
        [Serializable]
        public sealed class Answer
        {
            public string text = "";
            /// <summary>What hangs on it.</summary>
            public string stakes = "";
            /// <summary>Not open: this is why. Then <see cref="text"/> is still shown, but it cannot be taken.</summary>
            public string locked = "";
            /// <summary>Its place among all answers of the choice.</summary>
            public int index;
            public bool open = true;
        }

        public int kind;
        /// <summary>"Chapter 3", and its title, day and place.</summary>
        public string chapter = "";
        public string title = "";
        public string when = "";
        /// <summary>Where the scene plays.</summary>
        public string where = "";
        public string text = "";
        /// <summary>Whoever speaks or is shown, or nothing for the narrator, and the name of their picture.</summary>
        public string who = "";
        public string portrait = "";
        public string name = "";
        public string call = "";
        public string role = "";
        /// <summary>aeris, varkos, spectre or civitas: whose colour it is.</summary>
        public string side = "";
        public string mood = "";
        /// <summary>What <see cref="who"/> looks like: calm, warm, hard, sad, wide.</summary>
        public int face;
        /// <summary>Everybody whose portrait is in the scene, two at most.</summary>
        public StoryActor[] stage = Array.Empty<StoryActor>();
        /// <summary>A drawn picture or a film behind the words, or nothing for the view of the world.</summary>
        public string picture = "";
        /// <summary>What is heard where the scene plays, while no film covers it: the name of a loop, or nothing.</summary>
        public string air = "";
        /// <summary>The next films that may come, so that nobody has to wait for them.</summary>
        public string[] ahead = Array.Empty<string>();
        /// <summary>The names of the voices that say what is written here, one after the other. Some may not have been spoken.</summary>
        public string[] voices = Array.Empty<string>();
        /// <summary>What has happened so far, or what came of the chapter.</summary>
        public string[] lines = Array.Empty<string>();
        /// <summary>What people will remember.</summary>
        public string[] changed = Array.Empty<string>();
        public Answer[] answers = Array.Empty<Answer>();
        /// <summary>There is not all the time in the world to answer.</summary>
        public bool hurry;
        /// <summary>The last page before something begins: a flight after the briefing, or the next chapter.</summary>
        public bool last;
        /// <summary>Before a flight: where it begins, and what else is on the map. A place without a name is only a bend on the way.</summary>
        public StoryMark start = new StoryMark();
        public StoryMark[] marks = Array.Empty<StoryMark>();
        /// <summary>The flight leads from one of these places to the next. Otherwise they only show where one is.</summary>
        public bool route;
        /// <summary>The player may do without this flight.</summary>
        public bool skip;
        /// <summary>In flight, the place of a <see cref="MissionSight"/>: 0 the flight itself, 1 a film between black bars, 2 a photograph.</summary>
        public int sight;
        /// <summary>In flight: what to do, how, and what one may do as well.</summary>
        public string goal = "";
        public string hint = "";
        public string extra = "";
        public bool done;
        /// <summary>Something that has just been learnt or will be remembered.</summary>
        public string news = "";
        public string music = "";
        /// <summary>Sounds since the last page.</summary>
        public string[] sounds = Array.Empty<string>();
    }

    /// <summary>What one can look up at any time: chapters, people, proofs and what has been decided.</summary>
    [Serializable]
    public sealed class StoryBook
    {
        [Serializable]
        public sealed class Chapter
        {
            public string id = "";
            public string number = "";
            public string title = "";
            public string when = "";
            public int act;
            public bool side;
            /// <summary>The player has been there, and can go back.</summary>
            public bool seen;
            public bool now;
            /// <summary>What people remember from it, and where it took place.</summary>
            public string[] changed = Array.Empty<string>();
            public StoryMark[] marks = Array.Empty<StoryMark>();
        }

        [Serializable]
        public sealed class Person
        {
            public string id = "";
            public string portrait = "";
            public string name = "";
            public string call = "";
            public string role = "";
            public string side = "";
            /// <summary>How they feel about the player, in words, or nothing.</summary>
            public string feeling = "";
            /// <summary>-2..2 for the same.</summary>
            public int warmth;
            public string[] about = Array.Empty<string>();
        }

        [Serializable]
        public sealed class Proof
        {
            public string name = "";
            public string text = "";
            public bool have;
        }

        [Serializable]
        public sealed class Ending
        {
            public string name = "";
            public string text = "";
            public bool seen;
        }

        /// <summary>There is a story to go on with, and this is where it stands.</summary>
        public bool begun;
        public bool finished;
        public string chapter = "";
        public string title = "";
        /// <summary>What has happened until then, in a few lines.</summary>
        public string[] soFar = Array.Empty<string>();
        /// <summary>The picture of the player.</summary>
        public string portrait = "";
        public Chapter[] chapters = Array.Empty<Chapter>();
        public Person[] people = Array.Empty<Person>();
        public Proof[] proofs = Array.Empty<Proof>();
        public Ending[] endings = Array.Empty<Ending>();
    }
}
