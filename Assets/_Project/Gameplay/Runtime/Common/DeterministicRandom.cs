using System;
using UnityEngine;

namespace HollowBelow.Gameplay
{
    /// <summary>
    /// Random source abstraction. Gameplay and AI never use UnityEngine.Random directly so behaviour is
    /// reproducible in tests (seeded) while still varying between play sessions (time-seeded in the engine layer).
    /// </summary>
    public interface IRandomSource
    {
        /// <summary>Uniform value in [0, 1).</summary>
        float Value();

        /// <summary>Uniform value in [min, max).</summary>
        float Range(float min, float max);

        /// <summary>Uniform integer in [minInclusive, maxExclusive).</summary>
        int Range(int minInclusive, int maxExclusive);

        /// <summary>True with the given probability (0..1).</summary>
        bool Chance(float probability01);
    }

    /// <summary>xorshift128+ generator: fast, allocation-free, good enough statistical quality for gameplay variety.</summary>
    public sealed class DeterministicRandom : IRandomSource
    {
        private ulong _s0;
        private ulong _s1;

        public DeterministicRandom(int seed)
        {
            // SplitMix64 to expand the seed into two non-zero state words.
            ulong z = unchecked((ulong)seed + 0x9E3779B97F4A7C15UL);
            _s0 = SplitMix(ref z);
            _s1 = SplitMix(ref z);
            if (_s0 == 0 && _s1 == 0)
            {
                _s1 = 1;
            }
        }

        public float Value()
        {
            // 24 random bits -> [0,1)
            return (NextULong() >> 40) * (1f / 16777216f);
        }

        public float Range(float min, float max) => min + (max - min) * Value();

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                return minInclusive;
            }

            ulong span = (ulong)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextULong() % span);
        }

        public bool Chance(float probability01) => probability01 > 0f && Value() < probability01;

        /// <summary>Random point on the XZ plane inside a ring around <paramref name="center"/>.</summary>
        public Vector3 InsideRing(Vector3 center, float minRadius, float maxRadius)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            // sqrt for uniform area distribution
            float r = Mathf.Sqrt(Range(minRadius * minRadius, maxRadius * maxRadius));
            return center + new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
        }

        private ulong NextULong()
        {
            unchecked
            {
                ulong s1 = _s0;
                ulong s0 = _s1;
                _s0 = s0;
                s1 ^= s1 << 23;
                _s1 = s1 ^ s0 ^ (s1 >> 17) ^ (s0 >> 26);
                return _s1 + s0;
            }
        }

        private static ulong SplitMix(ref ulong state)
        {
            unchecked
            {
                ulong z = state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }

    public static class RandomSourceExtensions
    {
        /// <summary>Picks an index with probability proportional to its weight; -1 if all weights are zero.</summary>
        public static int WeightedIndex(this IRandomSource random, float[] weights, int count)
        {
            if (weights == null)
            {
                throw new ArgumentNullException(nameof(weights));
            }

            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                if (weights[i] > 0f)
                {
                    total += weights[i];
                }
            }

            if (total <= 0f)
            {
                return -1;
            }

            float roll = random.Value() * total;
            for (int i = 0; i < count; i++)
            {
                if (weights[i] <= 0f)
                {
                    continue;
                }

                roll -= weights[i];
                if (roll < 0f)
                {
                    return i;
                }
            }

            // Floating point remainder: return the last positive weight.
            for (int i = count - 1; i >= 0; i--)
            {
                if (weights[i] > 0f)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
