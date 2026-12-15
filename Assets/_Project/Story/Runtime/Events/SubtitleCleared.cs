namespace HollowBelow.Story
{
    /// <summary>Hides the current subtitle page (line finished, sequence interrupted or ended).</summary>
    public readonly struct SubtitleCleared
    {
        public SubtitleCleared(string lineId)
        {
            LineId = lineId ?? string.Empty;
        }

        /// <summary>Line whose subtitle ends; empty = clear whatever is visible.</summary>
        public string LineId { get; }
    }
}
