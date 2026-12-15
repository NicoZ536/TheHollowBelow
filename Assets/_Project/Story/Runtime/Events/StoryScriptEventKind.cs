namespace HollowBelow.Story
{
    /// <summary>Kind of a script command forwarded as <see cref="StoryScriptEventRaised"/>.</summary>
    public enum StoryScriptEventKind
    {
        /// <summary>MUSIC &lt;state&gt;: silence, exploration, unease, suspense, investigation, threat, chase, climax, aftermath, release.</summary>
        Music = 0,

        /// <summary>EVENT &lt;stable_id&gt;: area-internal script event (Story/Audio), e.g. "event.ui_open_archive".</summary>
        Event = 1
    }
}
