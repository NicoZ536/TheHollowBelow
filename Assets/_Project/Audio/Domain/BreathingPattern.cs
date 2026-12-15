using System;

namespace HollowBelow.Audio.Domain
{
    public enum BreathPhase
    {
        Inhale,
        Exhale,
        Pause,
        Hold
    }

    public enum BreathEventType
    {
        None,
        Inhale,
        Exhale,
        HoldStart,
        /// <summary>Released after a hold: sharp, audible. The most important Listener cue.</summary>
        HoldRelease,
        /// <summary>Irregular catch / stutter in the rhythm.</summary>
        Catch
    }

    /// <summary>
    /// Irregular creature breathing. Human-like but wrong: varying lengths, catches, and holds.
    /// The Listener holds its breath while listening – the sudden absence of breathing is the warning.
    /// </summary>
    public sealed class BreathingPattern
    {
        private readonly IRandomSource _random;
        private float _phaseTime;
        private float _phaseDuration;

        /// <summary>0 = calm, 1 = maximum exertion (chase).</summary>
        public float Exertion;
        /// <summary>0 = metronomic, 1 = very irregular.</summary>
        public float Irregularity = 0.5f;
        /// <summary>Probability per breath cycle of a catch.</summary>
        public float CatchChance = 0.12f;
        /// <summary>Last computed inhale/exhale duration (for the runtime to pick clip length).</summary>
        public float LastDuration => _phaseDuration;

        public BreathPhase Phase { get; private set; } = BreathPhase.Pause;
        public bool IsHolding => Phase == BreathPhase.Hold;

        public BreathingPattern(IRandomSource random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _phaseDuration = 0.5f;
        }

        /// <summary>Starts holding the breath (Listener hears something). Ignored if already holding.</summary>
        public BreathEventType BeginHold()
        {
            if (Phase == BreathPhase.Hold) return BreathEventType.None;
            Phase = BreathPhase.Hold;
            _phaseTime = 0f;
            return BreathEventType.HoldStart;
        }

        public BreathEventType ReleaseHold()
        {
            if (Phase != BreathPhase.Hold) return BreathEventType.None;
            Phase = BreathPhase.Exhale;
            _phaseTime = 0f;
            _phaseDuration = Duration(1.1f, 0.6f);
            return BreathEventType.HoldRelease;
        }

        public BreathEventType Update(float deltaTime)
        {
            if (Phase == BreathPhase.Hold) return BreathEventType.None;
            _phaseTime += deltaTime;
            if (_phaseTime < _phaseDuration) return BreathEventType.None;
            _phaseTime = 0f;

            switch (Phase)
            {
                case BreathPhase.Pause:
                    Phase = BreathPhase.Inhale;
                    _phaseDuration = Duration(1.6f, 0.45f);
                    if (_random.Chance(CatchChance * (0.5f + Irregularity)))
                    {
                        _phaseDuration *= 0.35f;
                        return BreathEventType.Catch;
                    }
                    return BreathEventType.Inhale;
                case BreathPhase.Inhale:
                    Phase = BreathPhase.Exhale;
                    _phaseDuration = Duration(2.0f, 0.55f);
                    return BreathEventType.Exhale;
                default:
                    Phase = BreathPhase.Pause;
                    _phaseDuration = Duration(1.4f, 0.1f);
                    return BreathEventType.None;
            }
        }

        /// <summary>Duration scaled from calm to exerted, with irregular jitter.</summary>
        private float Duration(float calm, float exerted)
        {
            float baseDuration = AudioMath.Lerp(calm, exerted, Exertion);
            float jitter = 1f + _random.Spread(0.6f * Irregularity);
            return Math.Max(0.08f, baseDuration * jitter);
        }
    }
}
