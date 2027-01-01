using System;
using UnityEngine;
using UnityEngine.Video;

namespace BlackHorizon.Game.Data
{
    /// <summary>
    /// What only the story needs. Whatever is in a list here is found by its name: the screenplay and the lists of films and faces say which
    /// name they want.
    /// </summary>
    [Serializable]
    public sealed class StorySet
    {
        [Tooltip("Data/Story, file after file, in the order of their names.")]
        public TextAsset[] screenplay = Array.Empty<TextAsset>();
        [Tooltip("The whole region from above, 65.536 km from edge to edge.")]
        public Texture2D map;

        [Header("Faces")]
        [Tooltip("Who there is, and where mouths and eyes are on their sheets.")]
        public TextAsset faces;
        public Texture2D[] portraits = Array.Empty<Texture2D>();
        [Tooltip("A small picture of everybody, for lists.")]
        public Texture2D smallPortraits;

        [Header("Films")]
        [Tooltip("How long each film is, where it goes round, and what is heard in it.")]
        public TextAsset films;
        public VideoClip[] clips = Array.Empty<VideoClip>();

        [Header("Sound")]
        [Tooltip("Music, places and single moments.")]
        public AudioClip[] sounds = Array.Empty<AudioClip>();
    }
}
