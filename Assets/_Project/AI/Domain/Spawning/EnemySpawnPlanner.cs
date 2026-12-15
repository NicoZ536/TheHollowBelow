using System;
using System.Collections.Generic;
using HollowBelow.Gameplay;

namespace HollowBelow.AI.Spawning
{
    /// <summary>Engine-free view of Contracts.World.EnemySpawnMarker (converted in the Runtime).</summary>
    public readonly struct SpawnMarker
    {
        public SpawnMarker(string markerId, string archetypeId, string zoneId, Vec3 position, float yawDegrees, string patrolRouteId)
        {
            MarkerId = markerId ?? string.Empty;
            ArchetypeId = archetypeId ?? string.Empty;
            ZoneId = zoneId ?? string.Empty;
            Position = position;
            YawDegrees = yawDegrees;
            PatrolRouteId = patrolRouteId ?? string.Empty;
        }

        public string MarkerId { get; }

        public string ArchetypeId { get; }

        public string ZoneId { get; }

        public Vec3 Position { get; }

        public float YawDegrees { get; }

        public string PatrolRouteId { get; }
    }

    /// <summary>
    /// Decides which world spawn markers become active enemies (ADR-025: at most 4 active). Called when a zone becomes
    /// active and when it unloads. Rules: each marker spawns at most once while its zone is loaded; markers too close to the
    /// player or currently visible are skipped (no enemy pops into existence in front of the player); known archetypes only;
    /// remaining capacity is filled by distance (closest relevant first) with one of each archetype before duplicates.
    /// </summary>
    public sealed class EnemySpawnPlanner
    {
        private readonly Dictionary<string, string> _active = new Dictionary<string, string>(StringComparer.Ordinal); // marker -> zone
        private readonly List<SpawnMarker> _candidates = new List<SpawnMarker>();
        private readonly HashSet<string> _archetypesTaken = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _activeArchetypes = new Dictionary<string, string>(StringComparer.Ordinal); // marker -> archetype

        public EnemySpawnPlanner(int maxActive, IEnumerable<string> knownArchetypes)
        {
            MaxActive = Math.Max(0, maxActive);
            KnownArchetypes = new HashSet<string>(knownArchetypes ?? Array.Empty<string>(), StringComparer.Ordinal);
        }

        public int MaxActive { get; }

        public HashSet<string> KnownArchetypes { get; }

        /// <summary>Markers closer than this to the player are skipped (meters).</summary>
        public float MinDistanceToPlayer { get; set; } = 12f;

        /// <summary>Enemies placed directly in scenes (not from markers) count against the budget.</summary>
        public int ExternallyActive { get; set; }

        public int ActiveCount => _active.Count + ExternallyActive;

        public bool IsActive(string markerId) => markerId != null && _active.ContainsKey(markerId);

        /// <param name="isVisibleToPlayer">Optional visibility test; visible markers are skipped.</param>
        public int PlanZoneActivated(string zoneId, IReadOnlyList<SpawnMarker> markers, Vec3 playerPosition, Func<Vec3, bool> isVisibleToPlayer, List<SpawnMarker> toSpawn)
        {
            toSpawn.Clear();
            _candidates.Clear();
            int capacity = MaxActive - ActiveCount;
            if (capacity <= 0 || markers == null)
            {
                return 0;
            }

            for (int i = 0; i < markers.Count; i++)
            {
                SpawnMarker m = markers[i];
                if (m.ZoneId != zoneId || _active.ContainsKey(m.MarkerId) || !KnownArchetypes.Contains(m.ArchetypeId))
                {
                    continue;
                }

                if (Vec3.Distance(m.Position, playerPosition) < MinDistanceToPlayer)
                {
                    continue;
                }

                if (isVisibleToPlayer != null && isVisibleToPlayer(m.Position))
                {
                    continue;
                }

                _candidates.Add(m);
            }

            _candidates.Sort((a, b) => Vec3.Distance(a.Position, playerPosition).CompareTo(Vec3.Distance(b.Position, playerPosition)));
            _archetypesTaken.Clear();
            foreach (string archetype in ActiveArchetypes())
            {
                _archetypesTaken.Add(archetype);
            }

            // Pass 1: one of each archetype not yet present. Pass 2: fill with the rest.
            for (int pass = 0; pass < 2 && toSpawn.Count < capacity; pass++)
            {
                for (int i = 0; i < _candidates.Count && toSpawn.Count < capacity; i++)
                {
                    SpawnMarker m = _candidates[i];
                    if (toSpawn.Contains(m) || (pass == 0 && _archetypesTaken.Contains(m.ArchetypeId)))
                    {
                        continue;
                    }

                    toSpawn.Add(m);
                    _archetypesTaken.Add(m.ArchetypeId);
                }
            }

            foreach (SpawnMarker m in toSpawn)
            {
                _active[m.MarkerId] = m.ZoneId;
                _activeArchetypes[m.MarkerId] = m.ArchetypeId;
            }

            return toSpawn.Count;
        }

        /// <summary>Returns the markers of the zone whose enemies must be removed (zone unloading).</summary>
        public int PlanZoneDeactivated(string zoneId, List<string> toDespawn)
        {
            toDespawn.Clear();
            foreach (KeyValuePair<string, string> pair in _active)
            {
                if (pair.Value == zoneId)
                {
                    toDespawn.Add(pair.Key);
                }
            }

            foreach (string marker in toDespawn)
            {
                _active.Remove(marker);
                _activeArchetypes.Remove(marker);
            }

            return toDespawn.Count;
        }

        public void Clear()
        {
            _active.Clear();
            _activeArchetypes.Clear();
        }

        private IEnumerable<string> ActiveArchetypes() => _activeArchetypes.Values;
    }
}
