using UnityEngine;

namespace HollowBelow.AI.Perception
{
    /// <summary>
    /// Suspicion meter 0..1 plus memory of where the player probably is. Sight accumulates over time (a glimpse at the
    /// edge of vision only raises suspicion), sounds add impulses, everything decays after a while without new stimuli.
    /// </summary>
    public sealed class AwarenessModel
    {
        private readonly AwarenessConfig _config;
        private float _sinceStimulus = 999f;

        public AwarenessModel(AwarenessConfig config)
        {
            _config = config ?? new AwarenessConfig();
        }

        public float Suspicion01 { get; private set; }

        public bool IsSuspicious => Suspicion01 >= _config.SuspiciousThreshold;

        public bool IsAlarmed => Suspicion01 >= _config.AlarmedThreshold;

        public bool IsDetected => Suspicion01 >= 1f;

        /// <summary>True while the player is currently visible.</summary>
        public bool HasVisual { get; private set; }

        public float LastVisualTime { get; private set; } = -1000f;

        public Vector3 LastKnownPosition { get; private set; }

        public Vector3 LastKnownVelocity { get; private set; }

        public bool HasLastKnownPosition { get; private set; }

        public float LastStimulusTime { get; private set; } = -1000f;

        public StimulusKind LastStimulusKind { get; private set; }

        /// <summary>Strongest stimulus position since the last time the brain consumed it (investigation target).</summary>
        public bool HasPendingStimulus { get; private set; }

        public Stimulus PendingStimulus { get; private set; }

        public void ReportSight(float visibility01, Vector3 position, Vector3 velocity, float time, float deltaTime)
        {
            HasVisual = visibility01 > 0f;
            if (!HasVisual)
            {
                return;
            }

            Suspicion01 = Mathf.Min(1f, Suspicion01 + visibility01 * _config.SightGainPerSecond * deltaTime);
            LastKnownPosition = position;
            LastKnownVelocity = velocity;
            HasLastKnownPosition = true;
            LastVisualTime = time;
            MarkStimulus(new Stimulus(StimulusKind.Sight, position, visibility01, time, true));
        }

        public void ReportStimulus(in Stimulus stimulus)
        {
            float gain;
            float cap = 1f;
            switch (stimulus.Kind)
            {
                case StimulusKind.Sound:
                    gain = stimulus.Strength01 * _config.SoundGainFactor;
                    cap = _config.SoundCanConfirm ? 1f : _config.SoundCap;
                    break;
                case StimulusKind.Light:
                    gain = stimulus.Strength01 * _config.LightGain;
                    cap = 0.9f;
                    break;
                case StimulusKind.Door:
                    gain = stimulus.Strength01 * _config.DoorGain;
                    cap = _config.AlarmedThreshold + 0.05f;
                    break;
                case StimulusKind.Trail:
                    gain = stimulus.Strength01 * 0.3f;
                    cap = _config.AlarmedThreshold + 0.1f;
                    break;
                case StimulusKind.Touch:
                    gain = _config.TouchGain;
                    break;
                default:
                    gain = stimulus.Strength01 * 0.35f;
                    cap = _config.AlarmedThreshold;
                    break;
            }

            if (Suspicion01 < cap)
            {
                Suspicion01 = Mathf.Min(cap, Suspicion01 + gain);
            }

            if (stimulus.FromPlayer || stimulus.Kind == StimulusKind.Hint)
            {
                LastKnownPosition = stimulus.Position;
                LastKnownVelocity = Vector3.zero;
                HasLastKnownPosition = true;
            }

            MarkStimulus(stimulus);
        }

        /// <summary>Sets full alert towards a known position (story chase, attack received).</summary>
        public void ForceDetect(Vector3 position, float time)
        {
            Suspicion01 = 1f;
            LastKnownPosition = position;
            HasLastKnownPosition = true;
            LastVisualTime = time;
            MarkStimulus(new Stimulus(StimulusKind.Hint, position, 1f, time, true));
        }

        /// <summary>Clears the investigation target after the brain has used it.</summary>
        public void ConsumePendingStimulus() => HasPendingStimulus = false;

        public void Tick(float deltaTime)
        {
            _sinceStimulus += deltaTime;
            if (_sinceStimulus >= _config.DecayDelaySeconds && !HasVisual)
            {
                Suspicion01 = Mathf.Max(0f, Suspicion01 - _config.DecayPerSecond * deltaTime);
            }
        }

        /// <summary>Drops suspicion to a level (giving up a search keeps a little unease).</summary>
        public void CalmDown(float toLevel)
        {
            Suspicion01 = Mathf.Min(Suspicion01, Mathf.Clamp01(toLevel));
            HasPendingStimulus = false;
            if (Suspicion01 < _config.SuspiciousThreshold)
            {
                HasLastKnownPosition = false;
            }
        }

        public void Reset()
        {
            Suspicion01 = 0f;
            HasVisual = false;
            HasPendingStimulus = false;
            HasLastKnownPosition = false;
            _sinceStimulus = 999f;
        }

        private void MarkStimulus(in Stimulus stimulus)
        {
            _sinceStimulus = 0f;
            LastStimulusTime = stimulus.Time;
            LastStimulusKind = stimulus.Kind;
            if (!HasPendingStimulus || stimulus.Strength01 >= PendingStimulus.Strength01 * 0.8f || stimulus.Time - PendingStimulus.Time > 2f)
            {
                PendingStimulus = stimulus;
                HasPendingStimulus = true;
            }
        }
    }
}
