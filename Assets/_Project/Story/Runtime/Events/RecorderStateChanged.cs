namespace HollowBelow.Story
{
    public enum RecorderMode
    {
        Idle = 0,
        Recording = 1,
        Playing = 2
    }

    /// <summary>
    /// Field recorder state for the HUD view (published by the Audio FieldRecorderController, same session, S-10).
    /// Levels are the recorded sounds' levels in order (for the waveform strip); the array is reused – copy if kept.
    /// </summary>
    public readonly struct RecorderStateChanged
    {
        public RecorderStateChanged(RecorderMode mode, float seconds, float maxSeconds, float[] levels, int levelCount, bool analysisVisible)
        {
            Mode = mode;
            Seconds = seconds;
            MaxSeconds = maxSeconds;
            Levels = levels;
            LevelCount = levelCount;
            AnalysisVisible = analysisVisible;
        }

        public RecorderMode Mode { get; }
        public float Seconds { get; }
        public float MaxSeconds { get; }
        public float[] Levels { get; }
        public int LevelCount { get; }
        public bool AnalysisVisible { get; }
    }

    /// <summary>Radio state for the HUD view (published by the Audio RadioController).</summary>
    public readonly struct RadioStateChanged
    {
        public RadioStateChanged(bool on, int channel, float interference01)
        {
            On = on;
            Channel = channel;
            Interference01 = interference01;
        }

        public bool On { get; }
        public int Channel { get; }
        public float Interference01 { get; }
    }
}
