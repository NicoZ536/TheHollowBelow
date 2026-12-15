using System.Collections.Generic;
using HollowBelow.Audio.Domain;

namespace HollowBelow.Audio.Tests
{
    /// <summary>Deterministic random source returning a scripted sequence (cycled).</summary>
    public sealed class ScriptedRandom : IRandomSource
    {
        private readonly List<float> _values;
        private int _index;

        public ScriptedRandom(params float[] values) { _values = new List<float>(values); }

        public float NextFloat()
        {
            float v = _values[_index % _values.Count];
            _index++;
            return v;
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            int span = maxExclusive - minInclusive;
            int v = minInclusive + (int)(NextFloat() * span);
            return v >= maxExclusive ? maxExclusive - 1 : v;
        }
    }
}
