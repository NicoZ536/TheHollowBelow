using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>Limits for simultaneously loaded zones (docs/systems/world.md, PERFORMANCE_REQUIREMENTS.md §5).</summary>
    public readonly struct StreamingBudget
    {
        public StreamingBudget(int maxLoadedZones, int memoryBudgetMb)
        {
            MaxLoadedZones = maxLoadedZones < 1 ? 1 : maxLoadedZones;
            MemoryBudgetMb = memoryBudgetMb < 1 ? 1 : memoryBudgetMb;
        }

        /// <summary>
        /// Reference budget for the MacBook Neo (PERFORMANCE_REQUIREMENTS §5): at most 3 resident zones; 1100 MB of zone content
        /// (meshes + streamed texture mips + lightmaps/probes + audio banks) within the 3.0 GB process footprint.
        /// </summary>
        public static StreamingBudget MacBookNeo => new StreamingBudget(3, 1100);

        public int MaxLoadedZones { get; }

        public int MemoryBudgetMb { get; }
    }

    public sealed class StreamingPlan
    {
        internal StreamingPlan(string activeZoneId, List<string> desired, List<string> toLoad, List<string> toUnload, int memoryMb, bool overBudget)
        {
            ActiveZoneId = activeZoneId;
            Desired = desired;
            ToLoad = toLoad;
            ToUnload = toUnload;
            EstimatedMemoryMb = memoryMb;
            ActiveZoneExceedsBudget = overBudget;
        }

        public string ActiveZoneId { get; }

        /// <summary>Zones that should be resident, highest priority first (active zone always first).</summary>
        public IReadOnlyList<string> Desired { get; }

        /// <summary>Desired zones not loaded yet, in load order.</summary>
        public IReadOnlyList<string> ToLoad { get; }

        /// <summary>Loaded zones no longer desired. Unload before loading to keep the peak low.</summary>
        public IReadOnlyList<string> ToUnload { get; }

        public int EstimatedMemoryMb { get; }

        /// <summary>True if the active zone alone exceeds the memory budget (content problem: report to rendering-performance).</summary>
        public bool ActiveZoneExceedsBudget { get; }
    }

    /// <summary>
    /// Decides which zones must be resident: the active zone plus neighbours the player can walk into,
    /// prioritised by distance from the player to the connecting door, limited by zone count and memory.
    /// Pure logic; the Unity <c>LevelStreamingService</c> executes the plan with additive scene loads.
    /// </summary>
    public sealed class StreamingPlanner
    {
        private readonly ZoneGraph _graph;
        private readonly FacilityLayout _layout;

        public StreamingPlanner(ZoneGraph graph, StreamingBudget budget)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            _layout = graph.Layout;
            Budget = budget;
        }

        public StreamingBudget Budget { get; }

        /// <param name="activeZoneId">Zone the player is in.</param>
        /// <param name="player">Player position (used to rank neighbours by distance to their connection).</param>
        /// <param name="currentlyLoaded">Zones resident right now (loaded or loading).</param>
        public StreamingPlan Plan(string activeZoneId, WorldPoint player, IReadOnlyCollection<string> currentlyLoaded)
        {
            if (!_layout.TryGetZone(activeZoneId, out ZoneDefinition active))
            {
                throw new ArgumentException("Unknown zone '" + activeZoneId + "'", nameof(activeZoneId));
            }

            // Best (smallest) distance from the player to any usable link per neighbour zone.
            var candidates = new Dictionary<string, float>(StringComparer.Ordinal);
            IReadOnlyList<ZoneLink> links = _graph.GetLinks(activeZoneId);
            for (int i = 0; i < links.Count; i++)
            {
                ZoneLink link = links[i];
                if (!IsUsableFrom(link))
                {
                    continue;
                }

                float distance = player.DistanceSquared(link.Anchor);
                if (!candidates.TryGetValue(link.ToZone, out float best) || distance < best)
                {
                    candidates[link.ToZone] = distance;
                }
            }

            var ordered = new List<KeyValuePair<string, float>>(candidates);
            ordered.Sort((x, y) =>
            {
                int byDistance = x.Value.CompareTo(y.Value);
                return byDistance != 0 ? byDistance : string.CompareOrdinal(x.Key, y.Key);
            });

            var desired = new List<string> { activeZoneId };
            int memory = active.MemoryBudgetMb;
            bool overBudget = memory > Budget.MemoryBudgetMb;
            for (int i = 0; i < ordered.Count && desired.Count < Budget.MaxLoadedZones; i++)
            {
                if (!_layout.TryGetZone(ordered[i].Key, out ZoneDefinition zone))
                {
                    continue;
                }

                if (memory + zone.MemoryBudgetMb > Budget.MemoryBudgetMb)
                {
                    continue; // Skip large neighbours; a smaller, farther one may still fit.
                }

                desired.Add(zone.Id);
                memory += zone.MemoryBudgetMb;
            }

            var loaded = currentlyLoaded ?? Array.Empty<string>();
            var loadedSet = new HashSet<string>(loaded, StringComparer.Ordinal);
            var desiredSet = new HashSet<string>(desired, StringComparer.Ordinal);
            var toLoad = new List<string>();
            foreach (string zoneId in desired)
            {
                if (!loadedSet.Contains(zoneId))
                {
                    toLoad.Add(zoneId);
                }
            }

            var toUnload = new List<string>();
            foreach (string zoneId in loaded)
            {
                if (!desiredSet.Contains(zoneId))
                {
                    toUnload.Add(zoneId);
                }
            }

            toUnload.Sort(StringComparer.Ordinal);
            return new StreamingPlan(activeZoneId, desired, toLoad, toUnload, memory, overBudget);
        }

        /// <summary>A link is usable if the player can pass it from the active zone side (points of no return are skipped).</summary>
        private bool IsUsableFrom(in ZoneLink link)
        {
            ConnectionDefinition connection = link.Connection;
            if (!_layout.TryGetRoom(connection.RoomA, out RoomDefinition roomA))
            {
                return false;
            }

            bool fromSideA = string.Equals(roomA.ZoneId, link.FromZone, StringComparison.Ordinal);
            return fromSideA || connection.Reverse != ReverseRule.Never;
        }
    }
}
