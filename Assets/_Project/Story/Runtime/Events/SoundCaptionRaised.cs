namespace HollowBelow.Story
{
    /// <summary>
    /// Closed caption for an important sound (accessibility, docs/systems/audio.md §10). Published by the Audio runtime
    /// for cues with a caption key; shown by the story overlay above the subtitles when <c>a11y.sound_captions</c> is on.
    /// </summary>
    public readonly struct SoundCaptionRaised
    {
        public SoundCaptionRaised(string captionKey, string directionKey, bool uncertain)
        {
            CaptionKey = captionKey ?? string.Empty;
            DirectionKey = directionKey ?? string.Empty;
            Uncertain = uncertain;
        }

        /// <summary>Localization key of the description, e.g. "cap.footsteps_metal".</summary>
        public string CaptionKey { get; }

        /// <summary>Localization key of the direction relative to the listener (e.g. "cap.dir.behind"), empty if undirected.</summary>
        public string DirectionKey { get; }

        /// <summary>True when the player cannot be sure what they heard; rendered as "[Footsteps?]".</summary>
        public bool Uncertain { get; }
    }
}
