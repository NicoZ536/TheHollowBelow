namespace HollowBelow.Story
{
    /// <summary>
    /// Asks the story overlay to show one subtitle page (max. 2 rows à 42 characters, already wrapped with '\n').
    /// Published by <see cref="SequencePlayer"/> once per page. A new request replaces the visible page;
    /// <see cref="SubtitleCleared"/> hides it. The view hides the page itself after <see cref="DurationSeconds"/>.
    /// </summary>
    public readonly struct SubtitleRequested
    {
        public SubtitleRequested(string lineId, string speakerName, string speakerColor, string text, string channel, float durationSeconds)
        {
            LineId = lineId ?? string.Empty;
            SpeakerName = speakerName ?? string.Empty;
            SpeakerColor = speakerColor ?? string.Empty;
            Text = text ?? string.Empty;
            Channel = channel ?? string.Empty;
            DurationSeconds = durationSeconds < 0f ? 0f : durationSeconds;
        }

        /// <summary>Stable id of the script line ("sub.*").</summary>
        public string LineId { get; }

        /// <summary>Localized display name (honours reveal flags). Empty when unknown.</summary>
        public string SpeakerName { get; }

        /// <summary>HTML colour of the speaker ("#RRGGBB"), empty for the default colour.</summary>
        public string SpeakerColor { get; }

        /// <summary>Localized page text; rows separated by '\n'.</summary>
        public string Text { get; }

        /// <summary>Channel of the sequence (world, inner, radio, pa, log, memory, creature, echo).</summary>
        public string Channel { get; }

        /// <summary>How long the page stays visible if no other request arrives; 0 = until replaced or <see cref="SubtitleCleared"/> (VO still playing).</summary>
        public float DurationSeconds { get; }
    }
}
