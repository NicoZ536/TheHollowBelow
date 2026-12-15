using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    /// <summary>
    /// Picks clip variations. Avoids audible repetition, which instantly breaks immersion in a quiet game.
    /// </summary>
    public sealed class VariationSelector
    {
        private readonly int _count;
        private readonly SelectionMode _mode;
        private readonly int _noRepeatDepth;
        private readonly IRandomSource _random;
        private readonly Queue<int> _history = new Queue<int>();
        private readonly List<int> _bag = new List<int>();
        private readonly List<int> _candidates = new List<int>();
        private int _sequentialIndex = -1;
        private int _lastPick = -1;

        public VariationSelector(int count, SelectionMode mode, int noRepeatDepth, IRandomSource random)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            _count = count;
            _mode = mode;
            // Never block more than count-1 variations, otherwise no candidate would remain.
            _noRepeatDepth = Math.Max(0, Math.Min(noRepeatDepth, count - 1));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public int Count => _count;

        /// <summary>Returns the next variation index, or -1 when there are no variations.</summary>
        public int Next()
        {
            if (_count == 0) return -1;
            if (_count == 1) return Remember(0);

            switch (_mode)
            {
                case SelectionMode.Random:
                    return Remember(_random.NextInt(0, _count));
                case SelectionMode.Sequential:
                    _sequentialIndex = (_sequentialIndex + 1) % _count;
                    return Remember(_sequentialIndex);
                case SelectionMode.ShuffleBag:
                    return Remember(NextFromBag());
                default:
                    return Remember(NextNoRepeat());
            }
        }

        private int NextNoRepeat()
        {
            int depth = Math.Max(1, _noRepeatDepth);
            var candidates = _candidates;
            candidates.Clear();
            for (int i = 0; i < _count; i++)
            {
                if (!_history.Contains(i)) candidates.Add(i);
            }
            if (candidates.Count == 0)
            {
                for (int i = 0; i < _count; i++) if (i != _lastPick) candidates.Add(i);
            }
            int pick = candidates[_random.NextInt(0, candidates.Count)];
            _history.Enqueue(pick);
            while (_history.Count > depth) _history.Dequeue();
            return pick;
        }

        private int NextFromBag()
        {
            if (_bag.Count == 0)
            {
                for (int i = 0; i < _count; i++) _bag.Add(i);
                // Fisher-Yates shuffle.
                for (int i = _bag.Count - 1; i > 0; i--)
                {
                    int j = _random.NextInt(0, i + 1);
                    int tmp = _bag[i]; _bag[i] = _bag[j]; _bag[j] = tmp;
                }
                // Prevent the first item of the new cycle from repeating the last item of the previous cycle.
                if (_bag[_bag.Count - 1] == _lastPick)
                {
                    int swap = _random.NextInt(0, _bag.Count - 1);
                    int tmp = _bag[_bag.Count - 1]; _bag[_bag.Count - 1] = _bag[swap]; _bag[swap] = tmp;
                }
            }
            int pick = _bag[_bag.Count - 1];
            _bag.RemoveAt(_bag.Count - 1);
            return pick;
        }

        private int Remember(int pick)
        {
            _lastPick = pick;
            return pick;
        }
    }
}
