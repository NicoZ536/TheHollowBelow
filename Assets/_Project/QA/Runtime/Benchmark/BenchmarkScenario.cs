// THE HOLLOW BELOW - benchmark scenario definition (Owner: qa-integration, Session 6).
// PERFORMANCE_REQUIREMENTS §10.1. Assets: Assets/_Project/QA/Runtime/Resources/Benchmarks/*.asset (optional);
// without an asset the built-in defaults below are used.
using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.QA.Benchmarking
{
    [CreateAssetMenu(menuName = "The Hollow Below/QA/Benchmark Scenario", fileName = "BM-00")]
    public sealed class BenchmarkScenario : ScriptableObject
    {
        [Tooltip("BM-01 … BM-06 (PERFORMANCE_REQUIREMENTS §10.1)")]
        public string id = "BM-00";

        public string description = "";

        [Tooltip("Zones activated in order through ILevelStreamingService. More than one = streaming run (BM-06).")]
        public string[] zoneIds = new string[0];

        [Tooltip("Spawn point ids (ISpawnPointRegistry) forming the camera path, e.g. bench.bm01.p00, bench.bm01.p01 …")]
        public string pathPrefix = "";

        [Min(0.1f)] public float pathSpeedMetersPerSecond = 1.4f;

        [Tooltip("Seconds between zone switches in streaming runs (BM-06).")]
        [Min(1f)] public float zoneSwitchIntervalSeconds = 20f;

        public static BenchmarkScenario CreateDefault(string id)
        {
            if (!Defaults.TryGetValue(id ?? string.Empty, out var d)) return null;
            var s = CreateInstance<BenchmarkScenario>();
            s.name = id;
            s.id = id;
            s.description = d.Description;
            s.zoneIds = d.Zones;
            s.pathPrefix = "bench." + id.Replace("-", string.Empty).ToLowerInvariant() + ".p";
            return s;
        }

        private readonly struct DefaultScenario
        {
            public DefaultScenario(string description, params string[] zones)
            {
                Description = description;
                Zones = zones;
            }

            public string Description { get; }
            public string[] Zones { get; }
        }

        // Zone ids from docs/ARCHITECTURE.md / GAME_DESIGN_DOCUMENT; path points must be placed by world-environment.
        private static readonly Dictionary<string, DefaultScenario> Defaults = new Dictionary<string, DefaultScenario>
        {
            ["BM-01"] = new DefaultScenario("Zone 1 corridors, many lights", "zone.z1_entrance"),
            ["BM-02"] = new DefaultScenario("Zone 2 medical ward, dense props", "zone.z2_medical"),
            ["BM-03"] = new DefaultScenario("Zone 4 power plant, steam/particles", "zone.z4_power"),
            ["BM-04"] = new DefaultScenario("Zone 6 chase, 4 enemies", "zone.z6_restricted"),
            ["BM-05"] = new DefaultScenario("Prologue forest surface, night", "zone.z0_surface"),
            ["BM-06"] = new DefaultScenario("Streaming run zone 1 -> 3", "zone.z1_entrance", "zone.z2_medical", "zone.z3_residential"),
        };
    }
}
