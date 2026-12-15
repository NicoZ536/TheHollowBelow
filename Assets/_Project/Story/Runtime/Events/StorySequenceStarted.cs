namespace HollowBelow.Story
{
    /// <summary>A sequence started playing (root sequence of a request, not GOTO targets).</summary>
    public readonly struct StorySequenceStarted
    {
        public StorySequenceStarted(string sequenceId, string channel, StoryPriority priority)
        {
            SequenceId = sequenceId ?? string.Empty;
            Channel = channel ?? string.Empty;
            Priority = priority;
        }

        public string SequenceId { get; }

        public string Channel { get; }

        public StoryPriority Priority { get; }
    }
}
