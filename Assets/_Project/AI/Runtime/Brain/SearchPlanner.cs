using System.Collections.Generic;
using HollowBelow.AI.Perception;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Hiding;
using UnityEngine;

namespace HollowBelow.AI.Brain
{
    public enum SearchPointKind
    {
        LastKnownPosition = 0,
        Trail = 1,
        HidingSpot = 2,
        Area = 3,
        Doorway = 4
    }

    public readonly struct SearchPoint
    {
        public SearchPoint(Vector3 position, SearchPointKind kind, float dwellSeconds, HidingSpotModel spot = null)
        {
            Position = position;
            Kind = kind;
            DwellSeconds = dwellSeconds;
            Spot = spot;
        }

        public Vector3 Position { get; }

        public SearchPointKind Kind { get; }

        public float DwellSeconds { get; }

        public HidingSpotModel Spot { get; }
    }

    /// <summary>
    /// Builds a plausible search around the last known position: where the player was, their fresh trail, hiding spots
    /// (witnessed ones first, others by difficulty chance), doorways and random reachable points biased towards the
    /// direction the player was moving. Different every time, but always grounded in what the creature knows.
    /// </summary>
    public sealed class SearchPlanner
    {
        private readonly List<HidingSpotModel> _spots = new List<HidingSpotModel>();
        private readonly List<OpenableModel> _doors = new List<OpenableModel>();
        private readonly List<TrailPoint> _trail = new List<TrailPoint>();
        private readonly List<SearchPoint> _area = new List<SearchPoint>();

        public void Build(EnemyBrain brain, Vector3 center, Vector3 velocityHint, float radius, Queue<SearchPoint> output)
        {
            output.Clear();
            CreatureProfile profile = brain.Profile;
            EnemyEnvironment env = brain.Environment;
            IRandomSource random = brain.Random;

            // 1. A hiding spot the creature saw the player enter beats everything.
            HidingSpotModel witnessed = null;
            if (env.HidingSpots != null)
            {
                env.HidingSpots.FindNear(center, radius, _spots);
                foreach (HidingSpotModel s in _spots)
                {
                    if (s.EntryWitnessed)
                    {
                        witnessed = s;
                        output.Enqueue(new SearchPoint(s.SearchPosition, SearchPointKind.HidingSpot, 0.6f, s));
                        break;
                    }
                }
            }

            // 2. Where the player was last.
            if (witnessed == null)
            {
                output.Enqueue(new SearchPoint(center, SearchPointKind.LastKnownPosition, random.Range(1.2f, 2.5f)));
            }

            // 3. Fresh trail (tracking creatures).
            if (profile.TracksTrail && env.Trail != null && env.Trail.TryGetTrailFrom(center, 4f, profile.TrailMaxAgeSeconds, env.Time, _trail))
            {
                for (int i = 2; i < _trail.Count; i += 3)
                {
                    output.Enqueue(new SearchPoint(_trail[i].Position, SearchPointKind.Trail, 0f));
                }

                output.Enqueue(new SearchPoint(_trail[_trail.Count - 1].Position, SearchPointKind.Trail, random.Range(1f, 2f)));
            }

            // 4. Remaining area: hiding spots (chance), doorways and random points, ordered by walking distance.
            _area.Clear();
            if (profile.ChecksHidingSpots)
            {
                float chance = env.HidingSpotCheckChance;
                foreach (HidingSpotModel s in _spots)
                {
                    if (s == witnessed || env.Time - s.LastSearchedTime < 20f)
                    {
                        continue;
                    }

                    if (random.Chance(chance))
                    {
                        _area.Add(new SearchPoint(s.SearchPosition, SearchPointKind.HidingSpot, 0.6f, s));
                    }
                }
            }

            if (env.Openables != null)
            {
                env.Openables.FindDoorsNear(center, radius, _doors);
                foreach (OpenableModel door in _doors)
                {
                    if (door.IsOpen && random.Chance(0.6f))
                    {
                        _area.Add(new SearchPoint(door.Position, SearchPointKind.Doorway, random.Range(0.8f, 1.8f)));
                    }
                }
            }

            float baseAngle = velocityHint.sqrMagnitude > 0.04f ? Mathf.Atan2(velocityHint.x, velocityHint.z) : random.Range(0f, Mathf.PI * 2f);
            float spread = velocityHint.sqrMagnitude > 0.04f ? 1.3f : Mathf.PI;
            int attempts = profile.SearchPoints * 3;
            int added = 0;
            for (int i = 0; i < attempts && added < profile.SearchPoints; i++)
            {
                float angle = baseAngle + random.Range(-spread, spread);
                float r = random.Range(2f, radius);
                Vector3 candidate = center + new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
                if (!brain.Agent.TrySamplePosition(candidate, 2f, out Vector3 onNav) || !brain.Agent.IsReachable(onNav))
                {
                    continue;
                }

                _area.Add(new SearchPoint(onNav, SearchPointKind.Area, random.Range(1f, 3f)));
                added++;
            }

            // Nearest-neighbour order from the center: a natural sweep, not a zig-zag.
            Vector3 cursor = center;
            while (_area.Count > 0)
            {
                int best = 0;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < _area.Count; i++)
                {
                    float d = (_area[i].Position - cursor).sqrMagnitude;
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }

                SearchPoint next = _area[best];
                _area.RemoveAt(best);
                output.Enqueue(next);
                cursor = next.Position;
            }
        }
    }
}
