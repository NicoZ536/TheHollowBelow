using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Core
{
    /// <summary>Awareness states published by creature AI (Session 3). See AUDIO_NARRATIVE_INTERFACES.md.</summary>
    public enum CreatureAwareness
    {
        Dormant,
        Idle,
        Suspicious,
        Alert,
        Hunting,
        Lost
    }

    public enum CreatureKind
    {
        Listener,
        Watcher,
        Hunter
    }

    /// <summary>One creature as seen by the audio system.</summary>
    public struct ThreatSignal
    {
        public CreatureKind Kind;
        public CreatureAwareness Awareness;
        public float Distance;
        public bool HasLineOfSight;
        public bool IsChasingPlayer;
    }

    /// <summary>
    /// Aggregates gameplay threat into a smoothed 0..1 tension value. Rises fast, falls slowly:
    /// the body stays tense after a threat has passed.
    /// </summary>
    public sealed class TensionModel
    {
        public float RiseTau = 0.4f;
        public float FallTau = 6f;
        public float AudibleRange = 30f;

        public float Value { get; private set; }
        public float Raw { get; private set; }

        public static float AwarenessWeight(CreatureAwareness awareness)
        {
            switch (awareness)
            {
                case CreatureAwareness.Idle: return 0.25f;
                case CreatureAwareness.Suspicious: return 0.5f;
                case CreatureAwareness.Alert: return 0.75f;
                case CreatureAwareness.Hunting: return 1f;
                case CreatureAwareness.Lost: return 0.45f;
                default: return 0f;
            }
        }

        /// <param name="threats">Creatures currently known to the audio system.</param>
        /// <param name="scriptedTension">0..1 from scripts / set-pieces (max-combined).</param>
        public float Update(IReadOnlyList<ThreatSignal> threats, float scriptedTension, float deltaTime)
        {
            float raw = AudioMath.Clamp01(scriptedTension);
            if (threats != null)
            {
                for (int i = 0; i < threats.Count; i++)
                {
                    raw = Math.Max(raw, Evaluate(threats[i]));
                }
            }
            Raw = raw;
            float tau = raw > Value ? RiseTau : FallTau;
            Value = AudioMath.Clamp01(AudioMath.ExpSmooth(Value, raw, tau, deltaTime));
            return Value;
        }

        public float Evaluate(ThreatSignal threat)
        {
            if (threat.IsChasingPlayer) return 1f;
            float awareness = AwarenessWeight(threat.Awareness);
            if (awareness <= 0f) return 0f;
            float proximity = 1f - AudioMath.InverseLerp(2f, AudibleRange, threat.Distance);
            float value = awareness * (0.35f + 0.65f * proximity);
            if (threat.HasLineOfSight) value += 0.15f;
            return AudioMath.Clamp01(value);
        }

        public void Reset() { Value = 0f; Raw = 0f; }
    }
}
