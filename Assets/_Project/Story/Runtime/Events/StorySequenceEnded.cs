namespace HollowBelow.Story
{
    /// <summary>A requested sequence (including everything it jumped to) finished or was interrupted.</summary>
    public readonly struct StorySequenceEnded
    {
        public StorySequenceEnded(string sequenceId, bool interrupted)
        {
            SequenceId = sequenceId ?? string.Empty;
            Interrupted = interrupted;
        }

        /// <summary>Id of the sequence that was originally requested.</summary>
        public string SequenceId { get; }

        public bool Interrupted { get; }
    }
}
