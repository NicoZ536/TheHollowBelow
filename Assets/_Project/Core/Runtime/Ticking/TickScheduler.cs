using System;
using System.Collections.Generic;
using HollowBelow.Core.Logging;

namespace HollowBelow.Core.Ticking
{
    /// <summary>Update phases driven by the single Unity-side loop driver.</summary>
    public enum TickPhase
    {
        EarlyUpdate = 0,
        Update = 1,
        LateUpdate = 2,
        FixedUpdate = 3
    }

    /// <summary>Per-frame callback for plain C# systems (no MonoBehaviour.Update per object).</summary>
    public interface ITickable
    {
        /// <param name="deltaTime">Scaled seconds since this tickable last ran (accumulated for interval ticks).</param>
        void Tick(float deltaTime);
    }

    public interface ITickScheduler
    {
        /// <summary>
        /// Registers a tickable. <paramref name="order"/> sorts within a phase (lower first).
        /// <paramref name="intervalSeconds"/> &gt; 0 enables time-slicing (e.g. AI perception at 0.1 s);
        /// the accumulated delta is passed. Dispose the token to unregister.
        /// </summary>
        IDisposable Register(ITickable tickable, TickPhase phase, int order = 0, float intervalSeconds = 0f);

        int GetCount(TickPhase phase);
    }

    /// <summary>
    /// Deterministic tick scheduler. Tickables added during a tick run from the next tick on;
    /// tickables removed during a tick are skipped immediately.
    /// A throwing tickable is logged and does not stop the others.
    /// </summary>
    public sealed class TickScheduler : ITickScheduler
    {
        private static readonly int PhaseCount = Enum.GetValues(typeof(TickPhase)).Length;

        private readonly Entry[][] _phases;
        private long _sequence;

        public TickScheduler()
        {
            _phases = new Entry[PhaseCount][];
            for (int i = 0; i < PhaseCount; i++)
            {
                _phases[i] = Array.Empty<Entry>();
            }
        }

        public IDisposable Register(ITickable tickable, TickPhase phase, int order = 0, float intervalSeconds = 0f)
        {
            if (tickable == null)
            {
                throw new ArgumentNullException(nameof(tickable));
            }

            if (intervalSeconds < 0f || float.IsNaN(intervalSeconds) || float.IsInfinity(intervalSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(intervalSeconds));
            }

            var entry = new Entry(tickable, order, intervalSeconds, _sequence++);
            Entry[] current = _phases[(int)phase];
            var next = new Entry[current.Length + 1];
            Array.Copy(current, next, current.Length);
            next[current.Length] = entry;
            Array.Sort(next, EntryComparer.Instance);
            _phases[(int)phase] = next;
            return new Registration(this, phase, entry);
        }

        public int GetCount(TickPhase phase) => _phases[(int)phase].Length;

        /// <summary>Runs all tickables of a phase. Called by the Unity loop driver (or tests).</summary>
        public void Run(TickPhase phase, float deltaTime)
        {
            Entry[] entries = _phases[(int)phase];
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (entry.Removed)
                {
                    continue;
                }

                float dt = deltaTime;
                if (entry.Interval > 0f)
                {
                    entry.Accumulated += deltaTime;
                    if (entry.Accumulated < entry.Interval)
                    {
                        continue;
                    }

                    dt = entry.Accumulated;
                    entry.Accumulated = 0f;
                }

                try
                {
                    entry.Tickable.Tick(dt);
                }
                catch (Exception exception)
                {
                    Log.Exception(LogChannels.Tick, exception, "Tick failed for " + entry.Tickable.GetType().FullName);
                }
            }
        }

        private void Remove(TickPhase phase, Entry entry)
        {
            entry.Removed = true;
            Entry[] current = _phases[(int)phase];
            int index = Array.IndexOf(current, entry);
            if (index < 0)
            {
                return;
            }

            var next = new Entry[current.Length - 1];
            Array.Copy(current, 0, next, 0, index);
            Array.Copy(current, index + 1, next, index, current.Length - index - 1);
            _phases[(int)phase] = next;
        }

        private sealed class Entry
        {
            public Entry(ITickable tickable, int order, float interval, long sequence)
            {
                Tickable = tickable;
                Order = order;
                Interval = interval;
                Sequence = sequence;
            }

            public ITickable Tickable { get; }

            public int Order { get; }

            public float Interval { get; }

            public long Sequence { get; }

            public float Accumulated { get; set; }

            public bool Removed { get; set; }
        }

        private sealed class EntryComparer : IComparer<Entry>
        {
            public static readonly EntryComparer Instance = new EntryComparer();

            public int Compare(Entry x, Entry y)
            {
                int byOrder = x.Order.CompareTo(y.Order);
                return byOrder != 0 ? byOrder : x.Sequence.CompareTo(y.Sequence);
            }
        }

        private sealed class Registration : IDisposable
        {
            private TickScheduler _owner;
            private readonly TickPhase _phase;
            private readonly Entry _entry;

            public Registration(TickScheduler owner, TickPhase phase, Entry entry)
            {
                _owner = owner;
                _phase = phase;
                _entry = entry;
            }

            public void Dispose()
            {
                if (_owner == null)
                {
                    return;
                }

                _owner.Remove(_phase, _entry);
                _owner = null;
            }
        }
    }
}
