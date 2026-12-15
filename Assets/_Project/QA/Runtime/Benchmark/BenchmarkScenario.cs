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

        [Tooltip("Power grids switched on before measuring (IPowerGridService). grid.lab_main starts OFF (docs/systems/world.md §5).")]
        public string[] powerGridsOn = new string[0];

        [Tooltip("Power grids switched off before measuring (IPowerGridService), e.g. for the flashlight-only run BM-08.")]
        public string[] powerGridsOff = new string[0];

        [Min(0.1f)] public float pathSpeedMetersPerSecond = 1.4f;

        [Tooltip("Story trigger published (StoryTriggerActivated) at the start of every run, e.g. BM-07.")]
        public string storyTriggerId = "";

        [Tooltip("Story flags cleared before every run so a play-once sequence starts again (IStoryState.SetFlag false).")]
        public string[] storyFlagsToClear = new string[0];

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
            s.powerGridsOn = d.GridsOn;
            s.powerGridsOff = d.GridsOff;
            if (id == "BM-07")
            {
                // Story content: Story/Content/Dialogue/ch03_quiet_rooms.hollow, seq.ch03_watcher_intro.
                s.storyTriggerId = "trigger.l2_observation_watcher";
                s.storyFlagsToClear = new[] { "flag.played.ch03_watcher_intro" }; // StoryStateService.PlayedFlagPrefix + name
            }
            s.pathPrefix = "spawn.bench_" + id.Replace("-", string.Empty).ToLowerInvariant() + "_p"; // PERFORMANCE_REQUIREMENTS §10.1
            return s;
        }

        private readonly struct DefaultScenario
        {
            public DefaultScenario(string description, string[] gridsOn, string[] gridsOff, params string[] zones)
            {
                Description = description;
                GridsOn = gridsOn;
                GridsOff = gridsOff;
                Zones = zones;
            }

            public string Description { get; }
            public string[] GridsOn { get; }
            public string[] GridsOff { get; }
            public string[] Zones { get; }
        }

        private const string LabGrid = "grid.lab_main"; // levels -1 … -3, starts OFF (world.md §5)
        private static readonly string[] None = new string[0];
        private static readonly string[] Lab = { LabGrid };

        // PERFORMANCE_REQUIREMENTS §10.1 (Contracts.Ids.ZoneIds, ADR-020); room/path mapping: docs/systems/world.md §5b
        // (camera paths spawn.bench_bm<NN>_p<MM>, world-environment W-10). BM-07 starts the CH03 Watcher introduction
        // through the contract event StoryTriggerActivated in every run (issue #84).
        private static readonly Dictionary<string, DefaultScenario> Defaults = new Dictionary<string, DefaultScenario>
        {
            ["BM-01"] = new DefaultScenario("Level 1 reception/corridor/canteen, many lights", Lab, None, ZoneIds.Level1),
            ["BM-02"] = new DefaultScenario("Clinical subject wing, dense props", Lab, None, ZoneIds.Clinical),
            ["BM-03"] = new DefaultScenario("Galleries power supply / salt caverns, dust, particles", None, None, ZoneIds.Galleries),
            ["BM-04"] = new DefaultScenario("Galleries conveyor hall chase: Hunter + Listener + Watcher", None, None, ZoneIds.Galleries),
            ["BM-05"] = new DefaultScenario("Headframe forest / pit yard at night, sleet", None, None, ZoneIds.Headframe),
            ["BM-06"] = new DefaultScenario("Streaming run Level 1 -> Signal Lab", Lab, None, ZoneIds.Level1, ZoneIds.SignalLab),
            ["BM-07"] = new DefaultScenario("Story sequence CH03 Watcher introduction, observation room", Lab, None, ZoneIds.Clinical),
            ["BM-08"] = new DefaultScenario("Level 1 corridor A, flashlight only", None, Lab, ZoneIds.Level1),
        };
    }
}
