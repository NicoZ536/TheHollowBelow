namespace HollowBelow.Contracts.Puzzles
{
    /// <summary>
    /// Read access to puzzle state (owner: gameplay-ai PuzzleRegistry). Ids: category "puzzle", e.g. "puzzle.z4_vox_patchbay".
    /// Story terminals, world machinery and QA query it; puzzle logic itself stays in gameplay-ai (ADR-023).
    /// </summary>
    public interface IPuzzleQuery
    {
        bool IsKnown(string puzzleId);

        bool IsSolved(string puzzleId);
    }

    /// <summary>Published once when a puzzle becomes solved during play (not when a save restores a solved state).</summary>
    public readonly struct PuzzleSolved
    {
        public PuzzleSolved(string puzzleId)
        {
            PuzzleId = puzzleId ?? string.Empty;
        }

        public string PuzzleId { get; }
    }

    public enum AudioFilterBand
    {
        None = 0,
        LowPass = 1,
        BandPass = 2,
        HighPass = 3,
        Notch = 4
    }

    /// <summary>
    /// Published by gameplay-ai's audio-analysis puzzles (tape analysis station) whenever the player changes a parameter.
    /// story-audio renders it (crossfade hidden voice vs. noise, playback speed, filter) (#92, ADR-023).
    /// </summary>
    public readonly struct AudioAnalysisChanged
    {
        public AudioAnalysisChanged(string puzzleId, string recordingId, float playbackSpeed, AudioFilterBand band, bool reversed, float clarity01)
        {
            PuzzleId = puzzleId ?? string.Empty;
            RecordingId = recordingId ?? string.Empty;
            PlaybackSpeed = playbackSpeed;
            Band = band;
            Reversed = reversed;
            Clarity01 = clarity01 < 0f ? 0f : (clarity01 > 1f ? 1f : clarity01);
        }

        public string PuzzleId { get; }

        public string RecordingId { get; }

        /// <summary>1 = normal speed.</summary>
        public float PlaybackSpeed { get; }

        public AudioFilterBand Band { get; }

        public bool Reversed { get; }

        /// <summary>How close the settings are to the solution (0 noise only … 1 voice fully clear).</summary>
        public float Clarity01 { get; }
    }
}
