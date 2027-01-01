using System;

namespace BlackHorizon.Story
{
    /// <summary>One film: a scene that is drawn, not flown. At its end it goes back to where it can go round for as long as somebody talks.</summary>
    [Serializable]
    public sealed class Film
    {
        public string name = "";
        /// <summary>How long it is, and where it goes on when it is over, in seconds.</summary>
        public double seconds;
        public double loop;
        /// <summary>A place with nobody in it: whoever speaks stands in front of it. Without this it is shown alone.</summary>
        public bool stage;
        /// <summary>What the place sounds like: a loop for as long as the film is to be seen. Empty: whatever was to be heard before goes on.</summary>
        public string air = "";
        /// <summary>What is heard at one moment, in the order of the film. In the part that goes round it is heard in every round.</summary>
        public FilmSound[] sounds = Array.Empty<FilmSound>();
    }

    /// <summary>A match, a plate, a key.</summary>
    [Serializable]
    public sealed class FilmSound
    {
        /// <summary>Seconds from the beginning of the film.</summary>
        public double at;
        public string name = "";
        public double loud = 1;
    }

    /// <summary>All films of the story. tools/art/story/films.py draws them and writes this list; what they sound like stands in sounds.py there.</summary>
    [Serializable]
    public sealed class FilmIndex
    {
        public int wide = 1280;
        public int high = 576;
        /// <summary>Pictures in a second.</summary>
        public int rate = 12;
        public Film[] films = Array.Empty<Film>();
    }

    /// <summary>
    /// The sheet of one person: a row of moods, each of them a whole picture with the mouth closed; under it the mouths and the pairs of
    /// eyes that are laid over it. Every place is measured in points from the upper left corner of the sheet.
    /// </summary>
    [Serializable]
    public sealed class FaceSheet
    {
        public string id = "";
        public int moods;
        /// <summary>Where the mouth and the eyes are in the picture: left, top, width and height.</summary>
        public int[] mouth = Array.Empty<int>();
        public int[] eyes = Array.Empty<int>();
        /// <summary>Left and top of every other mouth, then of every other pair of eyes, mood by mood.</summary>
        public int[] mouths = Array.Empty<int>();
        public int[] looks = Array.Empty<int>();
    }

    /// <summary>Everybody who has a face. tools/art/story/portraits.py draws them and writes this list.</summary>
    [Serializable]
    public sealed class FaceIndex
    {
        public int wide = 576;
        public int high = 720;
        /// <summary>Width and height of a small picture in Small.png, and how many of them stand in a row there.</summary>
        public int[] small = Array.Empty<int>();
        public FaceSheet[] faces = Array.Empty<FaceSheet>();
    }
}
