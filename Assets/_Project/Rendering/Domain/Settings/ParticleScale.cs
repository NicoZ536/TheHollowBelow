namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// Particle limit per quality level (PERFORMANCE_REQUIREMENTS §4: Low 50 %, Medium/High 100 %, Ultra 150 %).
    /// Applied to emission rate and maximum particle count of every registered particle system.
    /// </summary>
    public static class ParticleScale
    {
        public static float For(EffectQuality quality)
        {
            switch (quality)
            {
                case EffectQuality.High: return 1.5f;
                case EffectQuality.Medium: return 1f;
                case EffectQuality.Low: return 0.5f;
                default: return 0.25f;
            }
        }
    }
}
