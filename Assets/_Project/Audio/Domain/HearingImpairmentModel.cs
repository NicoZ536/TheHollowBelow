using System;

namespace HollowBelow.Audio.Domain
{
    /// <summary>
    /// Temporary hearing impairment (HearingImpairmentRequested: explosions, concussion, psychological episodes).
    /// Produces a muffle low-pass cutoff for the world mix and a tinnitus-tone gain. Several requests overlap by maximum;
    /// each fades out over its last 40 %.
    /// </summary>
    public sealed class HearingImpairmentModel
    {
        public const float OpenCutoffHz = 22000f;
        public const float FullyMuffledCutoffHz = 600f;
        public const float TinnitusMaxDb = -14f;
        public const int MaxConcurrent = 4;

        private readonly float[] _intensity = new float[MaxConcurrent];
        private readonly float[] _duration = new float[MaxConcurrent];
        private readonly float[] _elapsed = new float[MaxConcurrent];

        /// <summary>Current combined intensity 0..1.</summary>
        public float Intensity { get; private set; }

        /// <summary>Registers a request. When all slots are busy, the weakest remaining one is replaced.</summary>
        public void Request(float intensity01, float durationSeconds)
        {
            intensity01 = AudioMath.Clamp01(intensity01);
            if (intensity01 <= 0f || durationSeconds <= 0f) return;
            int slot = -1;
            float weakest = float.MaxValue;
            for (int i = 0; i < MaxConcurrent; i++)
            {
                float remaining = Remaining(i);
                if (remaining <= 0f) { slot = i; break; }
                if (remaining < weakest) { weakest = remaining; slot = i; }
            }
            _intensity[slot] = intensity01;
            _duration[slot] = durationSeconds;
            _elapsed[slot] = 0f;
            Intensity = Math.Max(Intensity, intensity01);
        }

        public float Update(float deltaTime)
        {
            float max = 0f;
            for (int i = 0; i < MaxConcurrent; i++)
            {
                if (_duration[i] <= 0f) continue;
                _elapsed[i] += deltaTime;
                float value = Remaining(i);
                if (value <= 0f) { _duration[i] = 0f; continue; }
                if (value > max) max = value;
            }
            Intensity = max;
            return max;
        }

        /// <summary>World mix low-pass while impaired (log-interpolated).</summary>
        public float MuffleCutoffHz
        {
            get
            {
                if (Intensity <= 0f) return OpenCutoffHz;
                double logOpen = Math.Log(OpenCutoffHz), logMuffled = Math.Log(FullyMuffledCutoffHz);
                return (float)Math.Exp(logOpen + (logMuffled - logOpen) * Intensity);
            }
        }

        /// <summary>World mix attenuation while impaired.</summary>
        public float WorldAttenuationDb => -12f * Intensity;

        /// <summary>Gain of the tinnitus tone loop (silence when not impaired).</summary>
        public float TinnitusDb => Intensity <= 0.01f ? AudioMath.SilenceDb : TinnitusMaxDb + AudioMath.LinearToDb(Intensity);

        public void Clear()
        {
            Array.Clear(_duration, 0, MaxConcurrent);
            Intensity = 0f;
        }

        private float Remaining(int i)
        {
            if (_duration[i] <= 0f) return 0f;
            float t = _elapsed[i] / _duration[i];
            if (t >= 1f) return 0f;
            // Hold for 60 %, fade over the last 40 %.
            float envelope = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            return _intensity[i] * envelope;
        }
    }
}
