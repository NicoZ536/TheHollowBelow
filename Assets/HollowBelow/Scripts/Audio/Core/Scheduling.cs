using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Core
{
    /// <summary>
    /// Poisson-process scheduler for incidental details (drips, creaks, salt settling). Exponentially
    /// distributed gaps sound natural; fixed intervals are recognised by the ear within a minute.
    /// </summary>
    public sealed class PoissonScheduler
    {
        private readonly IRandomSource _random;
        private float _timer;

        public float MeanInterval;
        public float MinInterval;
        public float MaxInterval;

        public PoissonScheduler(IRandomSource random, float meanInterval, float minInterval, float maxInterval)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            MeanInterval = meanInterval;
            MinInterval = minInterval;
            MaxInterval = Math.Max(minInterval, maxInterval);
            _timer = NextInterval(1f);
        }

        public float NextInterval(float rateMultiplier)
        {
            float mean = MeanInterval / Math.Max(0.05f, rateMultiplier);
            float u = Math.Max(1e-6f, 1f - _random.NextFloat());
            float sample = -mean * (float)Math.Log(u);
            return AudioMath.Clamp(sample, MinInterval, MaxInterval);
        }

        /// <summary>Returns true when an event should fire this frame.</summary>
        public bool Tick(float deltaTime, float rateMultiplier)
        {
            if (rateMultiplier <= 0f) return false;
            _timer -= deltaTime;
            if (_timer > 0f) return false;
            _timer = NextInterval(rateMultiplier);
            return true;
        }
    }

    /// <summary>Snapshot of a playing voice for limiting decisions.</summary>
    public struct VoiceInfo
    {
        public int Handle;
        public AudioCategory Category;
        public string EventId;
        public int Priority;
        public float StartTime;
        public float AudibleVolume;
    }

    public enum VoiceRequestResult
    {
        Accept,
        AcceptBySteal,
        Reject
    }

    /// <summary>Per-event and per-category voice limits with stealing (AUDIO_ARCHITECTURE.md 11).</summary>
    public sealed class VoiceLimiter
    {
        private readonly Dictionary<AudioCategory, int> _categoryLimits;

        public VoiceLimiter(Dictionary<AudioCategory, int> categoryLimits = null)
        {
            _categoryLimits = categoryLimits ?? DefaultLimits();
        }

        public static Dictionary<AudioCategory, int> DefaultLimits()
        {
            return new Dictionary<AudioCategory, int>
            {
                { AudioCategory.Footsteps, 6 },
                { AudioCategory.PlayerFoley, 6 },
                { AudioCategory.Creature, 12 },
                { AudioCategory.HorrorEvent, 4 },
                { AudioCategory.Environment, 12 },
                { AudioCategory.Mechanical, 8 },
                { AudioCategory.Ambience, 10 },
                { AudioCategory.RoomTone, 4 },
                { AudioCategory.Dialogue, 3 },
                { AudioCategory.Music, 8 },
                { AudioCategory.UI, 4 },
            };
        }

        public int LimitFor(AudioCategory category) => _categoryLimits.TryGetValue(category, out var limit) ? limit : 8;

        /// <summary>Decides whether a new voice may start; when stealing, <paramref name="victimHandle"/> names the voice to stop.</summary>
        public VoiceRequestResult Request(AudioEventDefinition definition, IReadOnlyList<VoiceInfo> active, out int victimHandle)
        {
            victimHandle = -1;
            int sameEvent = 0, sameCategory = 0;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].EventId == definition.Id) sameEvent++;
                if (active[i].Category == definition.Category) sameCategory++;
            }

            bool eventFull = sameEvent >= definition.MaxInstances;
            bool categoryFull = sameCategory >= LimitFor(definition.Category);
            if (!eventFull && !categoryFull) return VoiceRequestResult.Accept;
            if (definition.Steal == StealPolicy.Reject) return VoiceRequestResult.Reject;

            int best = -1;
            for (int i = 0; i < active.Count; i++)
            {
                var v = active[i];
                bool candidate = eventFull ? v.EventId == definition.Id : v.Category == definition.Category;
                // Never steal a more important voice (lower number = more important).
                if (!candidate || v.Priority < definition.Priority) continue;
                if (best < 0) { best = i; continue; }
                var b = active[best];
                bool better = definition.Steal == StealPolicy.StealQuietest
                    ? v.AudibleVolume < b.AudibleVolume
                    : v.StartTime < b.StartTime;
                if (v.Priority > b.Priority || (v.Priority == b.Priority && better)) best = i;
            }
            if (best < 0) return VoiceRequestResult.Reject;
            victimHandle = active[best].Handle;
            return VoiceRequestResult.AcceptBySteal;
        }
    }
}
