using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// A creature wants to vocalise a line from a bark pool (dialogue sequences with @pool). Published by the Audio
    /// CreatureAudioDirector (same session), played by StoryDirector.PlayFromPool with subtitles at the creature.
    /// </summary>
    public readonly struct CreatureBarkRequested
    {
        public CreatureBarkRequested(string pool, Transform follow)
        {
            Pool = pool ?? string.Empty;
            Follow = follow;
        }

        public string Pool { get; }

        public Transform Follow { get; }
    }
}
