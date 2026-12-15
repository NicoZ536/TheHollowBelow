namespace HollowBelow.Story
{
    /// <summary>
    /// MUSIC and EVENT commands of a running sequence. The Audio runtime subscribes for music states; other
    /// Story/Audio components react to their own event ids.
    /// </summary>
    public readonly struct StoryScriptEventRaised
    {
        public StoryScriptEventRaised(StoryScriptEventKind kind, string argument, string sequenceId)
        {
            Kind = kind;
            Argument = argument ?? string.Empty;
            SequenceId = sequenceId ?? string.Empty;
        }

        public StoryScriptEventKind Kind { get; }

        /// <summary>Music state name or event id.</summary>
        public string Argument { get; }

        /// <summary>Sequence that issued the command.</summary>
        public string SequenceId { get; }
    }
}
