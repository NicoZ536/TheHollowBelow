namespace HollowBelow.Contracts.Rendering
{
    /// <summary>
    /// Graphics quality tiers. "Medium" is the reference tier for the MacBook Neo (A18 Pro, 5-core GPU, 8 GB).
    /// Exact tier contents: docs/PERFORMANCE_REQUIREMENTS.md §4.
    /// </summary>
    public enum QualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Ultra = 3
    }

    /// <summary>Implemented by rendering-performance.</summary>
    public interface IQualityService
    {
        QualityTier CurrentTier { get; }

        /// <summary>Dynamic adjustments (render scale, effects) to hold the frame budget.</summary>
        bool AutoQualityEnabled { get; }

        /// <summary>Current effective render scale (0.5..1).</summary>
        float CurrentRenderScale { get; }

        void SetTier(QualityTier tier);

        void SetAutoQuality(bool enabled);
    }

    /// <summary>Published when the tier changes. Other systems may scale their own costs (AI tick rates, audio voices, LOD bias).</summary>
    public readonly struct QualityTierChanged
    {
        public QualityTierChanged(QualityTier previous, QualityTier current)
        {
            Previous = previous;
            Current = current;
        }

        public QualityTier Previous { get; }

        public QualityTier Current { get; }
    }

    public enum DistortionKind
    {
        /// <summary>Pulsing vignette / tunnel vision (high stress, low health).</summary>
        TunnelVision = 0,

        /// <summary>Chromatic split + lens distortion (Choir influence).</summary>
        ResonanceShift = 1,

        /// <summary>Blur + double vision (concussion).</summary>
        Concussion = 2,

        /// <summary>Desaturation/colour bleed for memory flashbacks.</summary>
        Flashback = 3,

        /// <summary>Short full-screen perception glitch before reality shifts.</summary>
        RealityGlitch = 4
    }

    /// <summary>
    /// Requests a post-processing perception effect. Implemented by rendering-performance; must respect
    /// accessibility settings (reduce flashing / reduce motion) and the active quality tier.
    /// </summary>
    public readonly struct PerceptionDistortionRequested
    {
        public PerceptionDistortionRequested(DistortionKind kind, float intensity01, float durationSeconds)
        {
            Kind = kind;
            Intensity01 = intensity01 < 0f ? 0f : (intensity01 > 1f ? 1f : intensity01);
            DurationSeconds = durationSeconds < 0f ? 0f : durationSeconds;
        }

        public DistortionKind Kind { get; }

        public float Intensity01 { get; }

        /// <summary>0 = until replaced by a new request of the same kind with intensity 0.</summary>
        public float DurationSeconds { get; }
    }
}
