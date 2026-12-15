namespace HollowBelow.Contracts.Story
{
    /// <summary>
    /// Persistent narrative state (flags and counters). Ids use category "flag"/"counter", e.g. "flag.power_restored_z4".
    /// Implemented by story-audio, saved through ISaveService.
    /// </summary>
    public interface IStoryState
    {
        bool GetFlag(string flagId);

        void SetFlag(string flagId, bool value);

        int GetCounter(string counterId);

        void SetCounter(string counterId, int value);
    }

    public readonly struct StoryFlagChanged
    {
        public StoryFlagChanged(string flagId, bool value)
        {
            FlagId = flagId ?? string.Empty;
            Value = value;
        }

        public string FlagId { get; }

        public bool Value { get; }
    }

    /// <summary>
    /// Published by world trigger volumes and scripted world objects (world-environment) when the player enters/activates them.
    /// Story-audio maps trigger ids (category "trigger", e.g. "trigger.z2_morgue_entry") to story events.
    /// </summary>
    public readonly struct StoryTriggerActivated
    {
        public StoryTriggerActivated(string triggerId)
        {
            TriggerId = triggerId ?? string.Empty;
        }

        public string TriggerId { get; }
    }

    /// <summary>Major narrative milestone reached (chapter/beat), e.g. "beat.act1_distress_call". Used for autosave, music, analytics-free stats.</summary>
    public readonly struct StoryBeatReached
    {
        public StoryBeatReached(string beatId)
        {
            BeatId = beatId ?? string.Empty;
        }

        public string BeatId { get; }
    }

    /// <summary>Asks the session flow to create an autosave at the next safe moment (no threat, not in cutscene).</summary>
    public readonly struct AutosaveRequested
    {
        public AutosaveRequested(string reasonId)
        {
            ReasonId = reasonId ?? string.Empty;
        }

        public string ReasonId { get; }
    }

    /// <summary>Published by story-audio when a chapter starts (ids: <c>Contracts.Ids.ChapterIds</c>). Drives autosave, music, coupling floor.</summary>
    public readonly struct ChapterChanged
    {
        public ChapterChanged(string previousChapterId, string chapterId)
        {
            PreviousChapterId = previousChapterId ?? string.Empty;
            ChapterId = chapterId ?? string.Empty;
        }

        public string PreviousChapterId { get; }

        public string ChapterId { get; }
    }

    public enum ContentKind
    {
        Document = 0,
        Recording = 1
    }

    /// <summary>
    /// Published by gameplay-ai when the player opens a document/recording (journal, world pickup, item "read/play").
    /// story-audio shows the reader view or plays the recording (#92). Content ids: "doc.*" / "vo.*".
    /// </summary>
    public readonly struct ContentViewRequested
    {
        public ContentViewRequested(string contentId, ContentKind kind, string sourceItemId)
        {
            ContentId = contentId ?? string.Empty;
            Kind = kind;
            SourceItemId = sourceItemId ?? string.Empty;
        }

        public string ContentId { get; }

        public ContentKind Kind { get; }

        /// <summary>Inventory item that triggered the view; empty when opened from the world.</summary>
        public string SourceItemId { get; }
    }
}
