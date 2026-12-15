namespace HollowBelow.Audio.Domain
{
    /// <summary>Engine-free mirror of Contracts.Puzzles.AudioFilterBand.</summary>
    public enum AnalysisFilterBand
    {
        None = 0,
        LowPass = 1,
        BandPass = 2,
        HighPass = 3,
        Notch = 4
    }

    /// <summary>Playback parameters for the three layers of the tape analysis station.</summary>
    public struct TapeAnalysisLayers
    {
        /// <summary>Hidden voice (the recording), 0..1.</summary>
        public float VoiceVolume;
        /// <summary>Tape hiss / room noise, 0..1.</summary>
        public float NoiseVolume;
        /// <summary>Mains hum (removed by the notch filter), 0..1.</summary>
        public float HumVolume;
        /// <summary>Signed pitch for all layers: negative = reversed (Unity plays decompressed clips backwards).</summary>
        public float Pitch;
        public float LowPassHz;
        public float HighPassHz;
    }

    /// <summary>
    /// How AudioAnalysisChanged (gameplay-ai owns the puzzle logic, ADR-023) sounds: clarity crossfades the hidden voice against
    /// noise, the filter band shapes the spectrum, the notch removes the mains hum, speed and direction change the pitch.
    /// </summary>
    public static class TapeAnalysisMix
    {
        public const float MinSpeed = 0.25f;
        public const float MaxSpeed = 2f;

        public static TapeAnalysisLayers Evaluate(float playbackSpeed, AnalysisFilterBand band, bool reversed, float clarity01)
        {
            float clarity = AudioMath.Clamp01(clarity01);
            float speed = AudioMath.Clamp(playbackSpeed <= 0f ? 1f : playbackSpeed, MinSpeed, MaxSpeed);
            var layers = new TapeAnalysisLayers
            {
                VoiceVolume = 0.1f + 0.9f * clarity,
                NoiseVolume = 1f - 0.85f * clarity,
                HumVolume = band == AnalysisFilterBand.Notch ? 0f : 0.55f * (1f - 0.5f * clarity),
                Pitch = reversed ? -speed : speed,
                LowPassHz = 22000f,
                HighPassHz = 10f
            };
            switch (band)
            {
                case AnalysisFilterBand.LowPass:
                    layers.LowPassHz = 1800f;
                    break;
                case AnalysisFilterBand.BandPass:
                    // Telephone band: the range a voice survives in.
                    layers.HighPassHz = 300f;
                    layers.LowPassHz = 3400f;
                    break;
                case AnalysisFilterBand.HighPass:
                    layers.HighPassHz = 1500f;
                    break;
            }
            return layers;
        }
    }
}
