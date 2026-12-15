namespace HollowBelow.Audio.Domain
{
    /// <summary>Engine-free mirror of Contracts.Perception.ThreatLevel (the Runtime layer maps the contract enum).</summary>
    public enum ThreatTier
    {
        None = 0,
        Suspicious = 1,
        Searching = 2,
        Hunting = 3
    }

    /// <summary>
    /// Aggregates gameplay threat into a smoothed 0..1 tension value. Rises fast, falls slowly:
    /// the body stays tense after a threat has passed.
    /// Inputs come from ThreatLevelChanged (AI director), player stress (PlayerVitalsChanged) and scripts.
    /// </summary>
    public sealed class TensionModel
    {
        public float RiseTau = 0.4f;
        public float FallTau = 6f;
        /// <summary>Share of player stress that feeds tension (stress alone never reaches threat music).</summary>
        public float StressWeight = 0.6f;

        public float Value { get; private set; }
        public float Raw { get; private set; }

        public static float ThreatWeight(ThreatTier tier)
        {
            switch (tier)
            {
                case ThreatTier.Suspicious: return 0.45f;
                case ThreatTier.Searching: return 0.7f;
                case ThreatTier.Hunting: return 1f;
                default: return 0f;
            }
        }

        /// <param name="threat">Highest AI alert state toward the player.</param>
        /// <param name="stress01">Player stress 0..1.</param>
        /// <param name="scriptedTension01">0..1 from story sequences / set-pieces.</param>
        public float Update(ThreatTier threat, float stress01, float scriptedTension01, float deltaTime)
        {
            float raw = ThreatWeight(threat);
            float stress = AudioMath.Clamp01(stress01) * StressWeight;
            if (stress > raw) raw = stress;
            float scripted = AudioMath.Clamp01(scriptedTension01);
            if (scripted > raw) raw = scripted;
            Raw = raw;
            float tau = raw > Value ? RiseTau : FallTau;
            Value = AudioMath.Clamp01(AudioMath.ExpSmooth(Value, raw, tau, deltaTime));
            return Value;
        }

        public void Reset()
        {
            Value = 0f;
            Raw = 0f;
        }
    }
}
