// THE HOLLOW BELOW - benchmark scenario definition (Owner: qa-integration, Session 6).
// PERFORMANCE_REQUIREMENTS §10.1. Assets: Assets/_Project/QA/Runtime/Resources/Benchmarks/*.asset (optional);
// without an asset the built-in defaults below are used.
using System.Collections.Generic;
using HollowBelow.Contracts.Ids;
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

        [Tooltip("Prefix of the camera path spawn points (ISpawnPointRegistry); points are <prefix>00, <prefix>01 … e.g. spawn.bench_bm01_p00")]
        public string pathPrefix = "";

        [Tooltip("Power grids switched off before measuring (IPowerGridService), e.g. for the flashlight-only run BM-08.")]
        public string[] powerGridsOff = new string[0];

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
            s.pathPrefix = "spawn.bench_" + id.Replace("-", string.Empty).ToLowerInvariant() + "_p"; // PERFORMANCE_REQUIREMENTS §10.1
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

        // PERFORMANCE_REQUIREMENTS §10.1 (Contracts.Ids.ZoneIds, ADR-020). Camera paths: world-environment W-10 (#73).
        // BM-07 (story sequence) and BM-08 (power grid off) need data that is not in the contracts yet: they are
        // only runnable with a BenchmarkScenario asset that names the zone / grids; the defaults fail loudly.
        private static readonly Dictionary<string, DefaultScenario> Defaults = new Dictionary<string, DefaultScenario>
        {
            ["BM-01"] = new DefaultScenario("Level 1 corridors and canteen, many lights", ZoneIds.Level1),
            ["BM-02"] = new DefaultScenario("Clinical patient rooms, dense props", ZoneIds.Clinical),
            ["BM-03"] = new DefaultScenario("Galleries power supply / salt caverns, dust, particles", ZoneIds.Galleries),
            ["BM-04"] = new DefaultScenario("Galleries chase: Hunter + Listener + Watcher", ZoneIds.Galleries),
            ["BM-05"] = new DefaultScenario("Headframe forest at night, sleet", ZoneIds.Headframe),
            ["BM-06"] = new DefaultScenario("Streaming run Level 1 -> Signal Lab", ZoneIds.Level1, ZoneIds.SignalLab),
            ["BM-07"] = new DefaultScenario("Story sequence CH03 Watcher introduction (needs scenario asset)"),
            ["BM-08"] = new DefaultScenario("Level 1 corridor, flashlight only (needs scenario asset with powerGridsOff)", ZoneIds.Level1),
        };
    }
}
