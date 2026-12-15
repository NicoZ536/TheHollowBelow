namespace HollowBelow.Audio.Domain
{
    /// <summary>Engine-free mirror of Contracts.Perception.ThreatLevel.</summary>
    public enum ThreatTier
    {
        None = 0,
        Suspicious = 1,
        Searching = 2,
        Hunting = 3
    }

    /// <summary>Engine-free mirror of Contracts.Perception.TensionPhase (gameplay-ai is the only pacing authority, ADR-029).</summary>
    public enum PacingPhase
    {
        Calm = 0,
        BuildUp = 1,
        Peak = 2,
        Relief = 3
    }

    /// <summary>
    /// Translates the authoritative pacing state (TensionPhaseChanged) and the AI threat level into a smoothed 0..1 tension
    /// value for music and ambience layers. This is NOT a pacing model (ADR-029): it only maps and smooths, it never decides
    /// when tension rises.
    /// </summary>
    public sealed class PacingTension
    {
        public float RiseTau = 0.4f;
        public float FallTau = 4f;

        public float Value { get; private set; }
        public float Target { get; private set; }

        /// <summary>Target tension for a phase/intensity/threat combination.</summary>
        public static float TargetFor(PacingPhase phase, float intensity01, ThreatTier threat)
        {
            float i = AudioMath.Clamp01(intensity01);
            float fromPhase;
            switch (phase)
            {
                case PacingPhase.BuildUp: fromPhase = 0.3f + 0.35f * i; break;
                case PacingPhase.Peak: fromPhase = 0.75f + 0.25f * i; break;
                case PacingPhase.Relief: fromPhase = 0.2f * i; break;
                default: fromPhase = 0.1f * i; break;
            }
            float fromThreat;
            switch (threat)
            {
                case ThreatTier.Suspicious: fromThreat = 0.45f; break;
                case ThreatTier.Searching: fromThreat = 0.7f; break;
                case ThreatTier.Hunting: fromThreat = 1f; break;
                default: fromThreat = 0f; break;
            }
            return fromPhase > fromThreat ? fromPhase : fromThreat;
        }

        public float Update(PacingPhase phase, float intensity01, ThreatTier threat, float deltaTime)
        {
            Target = TargetFor(phase, intensity01, threat);
            Value = AudioMath.Clamp01(AudioMath.ExpSmooth(Value, Target, Target > Value ? RiseTau : FallTau, deltaTime));
            return Value;
        }
    }
}
