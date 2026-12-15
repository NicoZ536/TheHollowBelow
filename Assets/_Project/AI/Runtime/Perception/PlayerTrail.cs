using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.AI.Perception
{
    public readonly struct TrailPoint
    {
        public TrailPoint(Vector3 position, float time, bool blood)
        {
            Position = position;
            Time = time;
            Blood = blood;
        }

        public Vector3 Position { get; }

        public float Time { get; }

        /// <summary>The player was bleeding: the trail stays fresh twice as long.</summary>
        public bool Blood { get; }
    }

    /// <summary>
    /// Breadcrumbs of the player's path (one point per meter). Tracking creatures follow it during searches,
    /// which makes them pursue the real route instead of guessing.
    /// </summary>
    public sealed class PlayerTrail
    {
        private readonly TrailPoint[] _points;
        private int _head;
        private int _count;

        public PlayerTrail(int capacity = 96)
        {
            _points = new TrailPoint[Mathf.Max(8, capacity)];
        }

        public float Spacing { get; set; } = 1f;

        public int Count => _count;

        /// <summary>Records the player position if it moved at least <see cref="Spacing"/> since the last point.</summary>
        public void Record(Vector3 position, float time, bool bleeding)
        {
            if (_count > 0)
            {
                TrailPoint last = _points[(_head - 1 + _points.Length) % _points.Length];
                if ((last.Position - position).sqrMagnitude < Spacing * Spacing)
                {
                    return;
                }
            }

            _points[_head] = new TrailPoint(position, time, bleeding);
            _head = (_head + 1) % _points.Length;
            _count = Mathf.Min(_count + 1, _points.Length);
        }

        public void Clear()
        {
            _head = 0;
            _count = 0;
        }

        /// <summary>
        /// Finds the trail point closest to <paramref name="near"/> (within <paramref name="pickupRadius"/>) that is still
        /// fresh, and returns it plus all newer fresh points in walking order.
        /// </summary>
        public bool TryGetTrailFrom(Vector3 near, float pickupRadius, float maxAge, float now, List<TrailPoint> result)
        {
            result.Clear();
            int startIndex = -1;
            float best = pickupRadius * pickupRadius;
            for (int i = 0; i < _count; i++)
            {
                TrailPoint p = Get(i);
                if (!IsFresh(p, maxAge, now))
                {
                    continue;
                }

                float d = (p.Position - near).sqrMagnitude;
                if (d <= best)
                {
                    best = d;
                    startIndex = i;
                }
            }

            if (startIndex < 0)
            {
                return false;
            }

            for (int i = startIndex; i < _count; i++)
            {
                TrailPoint p = Get(i);
                if (IsFresh(p, maxAge, now))
                {
                    result.Add(p);
                }
            }

            return result.Count > 0;
        }

        /// <summary>i = 0 is the oldest stored point.</summary>
        private TrailPoint Get(int i)
        {
            int oldest = _count < _points.Length ? 0 : _head;
            return _points[(oldest + i) % _points.Length];
        }

        private static bool IsFresh(in TrailPoint p, float maxAge, float now) => now - p.Time <= (p.Blood ? maxAge * 2f : maxAge);
    }
}
