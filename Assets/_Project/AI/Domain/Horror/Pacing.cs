using System;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay;

namespace HollowBelow.AI.Horror
{
    /// <summary>Dramaturgic phases (GDD §2.2): arrive in calm, unease builds, a peak, then real relief.</summary>
    public enum PacingPhase
    {
        Calm = 0,
        BuildUp = 1,
        Peak = 2,

        /// <summary>Relief/recovery (contract name TensionPhase.Relief).</summary>
        Relief = 3
    }

    public readonly struct PacingPhaseChanged
    {
        public PacingPhaseChanged(PacingPhase previous, PacingPhase current)
        {
            Previous = previous;
            Current = current;
        }

        public PacingPhase Previous { get; }

        public PacingPhase Current { get; }
    }

    [Serializable]
    public sealed class PacingConfig
    {
        public float CalmMinSeconds = 60f;
        public float CalmMaxSeconds = 150f;
        public float BuildUpMinSeconds = 45f;
        public float BuildUpMaxSeconds = 120f;

        /// <summary>A peak lasts at least this long, even if the scare was short.</summary>
        public float PeakMinSeconds = 8f;

        /// <summary>Peak ends this long after the threat has dropped below Searching.</summary>
        public float PeakAfterThreatSeconds = 6f;
        public float PeakMaxSeconds = 45f;
        public float RecoveryMinSeconds = 40f;
        public float RecoveryMaxSeconds = 90f;
    }

    /// <summary>
    /// The tension curve that decides WHEN horror events may happen. Calm → BuildUp → Peak → Relief → Calm.
    /// Real encounters (threat ≥ Hunting) always force a peak; recovery is protected (no scares, enemies back off).
    /// If a build-up ends without anything happening, <see cref="PeakDue"/> asks the event director for a major event.
    /// </summary>
    public sealed class PacingModel
    {
        private readonly PacingConfig _config;
        private readonly IRandomSource _random;
        private readonly IEventBus _eventBus;
        private float _phaseDuration;
        private float _sinceThreat;

        public PacingModel(PacingConfig config, IRandomSource random, IEventBus eventBus)
        {
            _config = config ?? new PacingConfig();
            _random = random ?? new DeterministicRandom(11);
            _eventBus = eventBus;
            Enter(PacingPhase.Calm);
        }

        public PacingPhase Phase { get; private set; }

        public float PhaseTime { get; private set; }

        /// <summary>0..1 progress through the current phase (build-up intensity for minor events).</summary>
        public float PhaseProgress01 => _phaseDuration > 0f ? Math.Min(1f, PhaseTime / _phaseDuration) : 1f;

        /// <summary>The build-up is over and the director should deliver a peak event.</summary>
        public bool PeakDue => Phase == PacingPhase.BuildUp && PhaseTime >= _phaseDuration;

        /// <summary>Scripted sequences (cutscenes, dialogue) freeze the curve.</summary>
        public bool Suspended { get; set; }

        public void Tick(float deltaTime, ThreatTier threat)
        {
            if (deltaTime <= 0f || Suspended)
            {
                return;
            }

            PhaseTime += deltaTime;
            bool engaged = threat >= ThreatTier.Searching;
            _sinceThreat = engaged ? 0f : _sinceThreat + deltaTime;

            if (threat >= ThreatTier.Hunting && Phase != PacingPhase.Peak)
            {
                Enter(PacingPhase.Peak);
                return;
            }

            switch (Phase)
            {
                case PacingPhase.Calm:
                    if (PhaseTime >= _phaseDuration || engaged)
                    {
                        Enter(PacingPhase.BuildUp);
                    }

                    break;
                case PacingPhase.BuildUp:
                    // Waits for a peak event (NotifyScare) or an encounter; PeakDue signals the director.
                    if (PhaseTime >= _phaseDuration + 60f)
                    {
                        // Nothing could be staged: do not stay tense forever.
                        Enter(PacingPhase.Relief);
                    }

                    break;
                case PacingPhase.Peak:
                    bool minDone = PhaseTime >= _config.PeakMinSeconds;
                    bool threatGone = _sinceThreat >= _config.PeakAfterThreatSeconds;
                    if ((minDone && threatGone) || (PhaseTime >= _config.PeakMaxSeconds && !engaged))
                    {
                        Enter(PacingPhase.Relief);
                    }

                    break;
                case PacingPhase.Relief:
                    if (engaged)
                    {
                        Enter(PacingPhase.Peak);
                    }
                    else if (PhaseTime >= _phaseDuration)
                    {
                        Enter(PacingPhase.Calm);
                    }

                    break;
            }
        }

        /// <summary>A horror event fired. Major events start the peak.</summary>
        public void NotifyScare(bool major)
        {
            if (major && Phase != PacingPhase.Peak)
            {
                Enter(PacingPhase.Peak);
            }
        }

        /// <summary>Restores a phase (load) without notifying listeners as a change.</summary>
        public void Restore(PacingPhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
            _phaseDuration = DurationFor(phase);
        }

        private void Enter(PacingPhase phase)
        {
            PacingPhase previous = Phase;
            Phase = phase;
            PhaseTime = 0f;
            _phaseDuration = DurationFor(phase);
            if (previous != phase)
            {
                _eventBus?.Publish(new PacingPhaseChanged(previous, phase));
            }
        }

        private float DurationFor(PacingPhase phase)
        {
            switch (phase)
            {
                case PacingPhase.Calm:
                    return _random.Range(_config.CalmMinSeconds, _config.CalmMaxSeconds);
                case PacingPhase.BuildUp:
                    return _random.Range(_config.BuildUpMinSeconds, _config.BuildUpMaxSeconds);
                case PacingPhase.Relief:
                    return _random.Range(_config.RecoveryMinSeconds, _config.RecoveryMaxSeconds);
                default:
                    return _config.PeakMaxSeconds;
            }
        }
    }
}
