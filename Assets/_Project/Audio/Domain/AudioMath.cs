using System;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Decibel and interpolation helpers shared by all audio models.</summary>
    public static class AudioMath
    {
        /// <summary>Level treated as silence. Mixer faders bottom out at -80 dB.</summary>
        public const float SilenceDb = -80f;

        public static float DbToLinear(float db)
        {
            if (db <= SilenceDb) return 0f;
            return (float)Math.Pow(10.0, db / 20.0);
        }

        public static float LinearToDb(float linear)
        {
            if (linear <= 0.0001f) return SilenceDb;
            return Math.Max(SilenceDb, (float)(20.0 * Math.Log10(linear)));
        }

        public static float Clamp01(float value) => value < 0f ? 0f : (value > 1f ? 1f : value);

        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static float InverseLerp(float a, float b, float value)
        {
            if (Math.Abs(b - a) < 1e-6f) return value >= b ? 1f : 0f;
            return Clamp01((value - a) / (b - a));
        }

        /// <summary>Moves <paramref name="current"/> towards <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        /// <summary>Frame-rate independent exponential smoothing with time constant <paramref name="tau"/> (seconds).</summary>
        public static float ExpSmooth(float current, float target, float tau, float deltaTime)
        {
            if (tau <= 0f || deltaTime <= 0f) return deltaTime > 0f ? target : current;
            float k = 1f - (float)Math.Exp(-deltaTime / tau);
            return current + (target - current) * k;
        }

        /// <summary>Converts semitones to a pitch ratio.</summary>
        public static float SemitonesToRatio(float semitones) => (float)Math.Pow(2.0, semitones / 12.0);
    }
}
