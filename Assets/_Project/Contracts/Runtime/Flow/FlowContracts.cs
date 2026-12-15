namespace HollowBelow.Contracts.Flow
{
    /// <summary>
    /// Save slot ids (ADR-022). Writing policy: only the gameplay-ai CheckpointService writes "autosave"/"checkpoint"
    /// (manual saves at Quiet-Room terminals included); the lead session flow only loads. Other sessions request saves via
    /// <c>Story.AutosaveRequested</c> or <see cref="CheckpointReached"/>.
    /// </summary>
    public static class SaveSlots
    {
        public const string Autosave = "autosave";
        public const string Checkpoint = "checkpoint";

        /// <summary>Manual slots "slot_1" … "slot_5".</summary>
        public const int ManualSlotCount = 5;

        public static string Manual(int index1Based)
        {
            if (index1Based < 1 || index1Based > ManualSlotCount)
            {
                throw new System.ArgumentOutOfRangeException(nameof(index1Based));
            }

            return "slot_" + index1Based.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Published by checkpoint trigger volumes (placed by world-environment) when the player passes them.
    /// Consumer: gameplay-ai CheckpointService (decides whether it is safe to save). Ids: "checkpoint.&lt;zone&gt;_&lt;name&gt;".
    /// </summary>
    public readonly struct CheckpointReached
    {
        public CheckpointReached(string checkpointId, bool forceSave)
        {
            CheckpointId = checkpointId ?? string.Empty;
            ForceSave = forceSave;
        }

        public string CheckpointId { get; }

        /// <summary>Ignore the minimum autosave interval (chapter starts, before chases).</summary>
        public bool ForceSave { get; }
    }
}
