namespace HollowBelow.Audio.Domain
{
    /// <summary>
    /// Voicing of the 40 Hz entrainment hum (STORY_BIBLE §3.3, Leitmotiv). The global array intensity (HumIntensityChanged,
    /// world-environment) and the player's coupling shift its pitch slightly upwards and widen the beating against the canteen
    /// piano's low E (doc.ch02_teo_piano_note: "faster beating means the hum changed").
    /// </summary>
    public static class HumVoicing
    {
        public const float BaseHz = 40f;
        /// <summary>Teo left the piano's lowest E slightly above the hum (E1 ≈ 41.2 Hz).</summary>
        public const float PianoLowEHz = 41.2f;

        /// <summary>Pitch ratio for the hum loop (1 = 40 Hz).</summary>
        public static float PitchRatio(float intensity01, float coupling01)
        {
            float i = AudioMath.Clamp01(intensity01);
            float c = AudioMath.Clamp01(coupling01);
            return 1f + 0.03f * i + 0.015f * c;
        }

        /// <summary>Hum frequency in Hz.</summary>
        public static float Frequency(float intensity01, float coupling01) => BaseHz * PitchRatio(intensity01, coupling01);

        /// <summary>Beats per second between the hum and the piano's low E.</summary>
        public static float BeatHz(float intensity01, float coupling01)
        {
            float diff = PianoLowEHz - Frequency(intensity01, coupling01);
            return diff < 0f ? -diff : diff;
        }

        /// <summary>Loudness factor of the hum layer.</summary>
        public static float Level(float intensity01) => AudioMath.Lerp(0.6f, 1f, intensity01);
    }
}
