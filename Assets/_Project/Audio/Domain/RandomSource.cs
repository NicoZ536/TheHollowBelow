using System;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Random abstraction so audio decisions are deterministic in tests and replays.</summary>
    public interface IRandomSource
    {
        /// <summary>Uniform value in [0, 1).</summary>
        float NextFloat();

        /// <summary>Uniform integer in [minInclusive, maxExclusive).</summary>
        int NextInt(int minInclusive, int maxExclusive);
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;

        public SystemRandomSource() : this(Environment.TickCount) { }

        public SystemRandomSource(int seed) { _random = new Random(seed); }

        public float NextFloat() => (float)_random.NextDouble();

        public int NextInt(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
    }

    public static class RandomSourceExtensions
    {
        public static float Range(this IRandomSource random, float min, float max) => min + (max - min) * random.NextFloat();

        /// <summary>Symmetric random offset in [-amount, +amount].</summary>
        public static float Spread(this IRandomSource random, float amount) => amount <= 0f ? 0f : random.Range(-amount, amount);

        public static bool Chance(this IRandomSource random, float probability) => random.NextFloat() < probability;
    }
}
