// THE HOLLOW BELOW - benchmark runner (Owner: qa-integration, Session 6). Task Q-03.
//
//   <player> -benchmark BM-01 … BM-08 [-tier Medium] [-quit] [-benchmark-out <dir>] [-benchmark-smoke]
//
// Flow per PERFORMANCE_REQUIREMENTS §10.1: set quality tier, activate the scenario zone(s), lock player input,
// then 3 runs of (10 s warm-up + 60 s measurement) along the camera path. Metrics come from IPerformanceMonitor
// (rendering-performance, R-04). Results: <out>/<id>_<utc>.json (THB-BENCH v1, verdict per §10.2) and one
// THB-PERF v1 CSV per run (Tools/qa/perf_analyze.py can re-evaluate it).
// Measurement is allocation-free: samples go into a preallocated buffer and are written after each run.
// -benchmark-smoke shortens the timing (2 s / 10 s / 1 run); such results are always "Incomplete".
// Not yet executed in the Unity editor (no editor in the authoring environment).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HollowBelow.Contracts.Performance;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using HollowBelow.QA.Perf;
using UnityEngine;

namespace HollowBelow.QA.Benchmarking
{
    public sealed class BenchmarkRunner : MonoBehaviour
    {
        private const int MaxFramesPerRun = 60 * 300; // 60 s at up to 300 FPS (uncapped runs)
        private const int MaxPathPoints = 64;
        private const double ZoneTimeoutSeconds = 90.0;

        private readonly PerfSample[] _samples = new PerfSample[MaxFramesPerRun];
        private readonly List<Vector3> _pathPositions = new List<Vector3>(MaxPathPoints);
        private readonly List<Quaternion> _pathRotations = new List<Quaternion>(MaxPathPoints);
        private BenchmarkRunAccumulator _accumulator;
        private string _outDir;
        private bool _quitWhenDone;

        public BenchmarkResult LastResult { get; private set; }
        public string LastReportPath { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            string id = Arg(args, "-benchmark");
            if (id == null) return;
            var go = new GameObject("[QA] BenchmarkRunner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<BenchmarkRunner>();
            runner._quitWhenDone = HasFlag(args, "-quit");
            runner._outDir = Arg(args, "-benchmark-out") ?? Path.Combine(Application.persistentDataPath, "Benchmarks");
            var criteria = BenchmarkCriteria.ForScenario(id);
            if (HasFlag(args, "-benchmark-smoke")) criteria = criteria.WithTiming(2, 10, 1);
            runner.StartCoroutine(runner.Run(id, Arg(args, "-tier"), criteria));
        }

        public IEnumerator Run(string scenarioId, string tierName, BenchmarkCriteria criteria)
        {
            _accumulator = _accumulator ?? new BenchmarkRunAccumulator(MaxFramesPerRun);
            var errors = new List<string>();
            var meta = BuildMetadata(scenarioId, criteria);
            BenchmarkScenario scenario = Resolve(scenarioId);
            if (scenario == null) errors.Add($"unknown benchmark scenario '{scenarioId}'");

            // Wait for the composition root (GameBootstrap) to finish.
            double waitStart = Time.realtimeSinceStartupAsDouble;
            while (!Game.IsReady && Time.realtimeSinceStartupAsDouble - waitStart < 30) yield return null;
            if (!Game.IsReady) errors.Add("Game services not ready after 30 s");

            IPerformanceMonitor monitor = null;
            if (errors.Count == 0 && !Game.Services.TryResolve(out monitor))
                errors.Add("IPerformanceMonitor is not registered (rendering-performance R-04)");

            IDisposable inputLock = null;
            if (errors.Count == 0)
            {
                ApplyTier(tierName, meta, errors);
                if (Game.Services.TryResolve(out IPlayerInputLock locker)) inputLock = locker.Acquire("benchmark");
                else meta["input_lock"] = "unavailable";
            }

            var runs = new List<BenchmarkRunMetrics>();
            try
            {
                if (errors.Count == 0)
                {
                    yield return ActivateZone(scenario.zoneIds.Length > 0 ? scenario.zoneIds[0] : null, errors);
                    LoadPath(scenario, meta);
                    SwitchPower(scenario, meta, errors);
                }
                for (int run = 0; errors.Count == 0 && run < criteria.RequiredRuns; run++)
                {
                    monitor.ResetWindow();
                    yield return Measure(scenario, criteria, monitor, run, errors, meta);
                    runs.Add(_accumulator.Complete());
                    WriteRunCsv(scenarioId, run, meta);
                }
            }
            finally
            {
                inputLock?.Dispose();
            }

            var result = BenchmarkEvaluator.Evaluate(criteria, runs);
            if (errors.Count > 0)
            {
                meta["errors"] = string.Join(" | ", errors);
                Debug.LogError("[QA] Benchmark " + scenarioId + " failed to run: " + meta["errors"]);
            }
            LastResult = result;
            LastReportPath = WriteReport(scenarioId, result, meta);
            Debug.Log($"[QA] Benchmark {scenarioId}: {result.Verdict} ({string.Join("; ", result.Reasons)}) -> {LastReportPath}");
            if (_quitWhenDone)
                Application.Quit(errors.Count > 0 ? 2 : result.Verdict == BenchmarkVerdict.Pass ? 0 : 1);
        }

        private IEnumerator Measure(BenchmarkScenario scenario, BenchmarkCriteria criteria, IPerformanceMonitor monitor,
            int run, List<string> errors, Dictionary<string, string> meta)
        {
            _accumulator.Reset();
            StartStorySequence(scenario, run, errors, meta);
            if (errors.Count > 0) yield break;
            double start = Time.realtimeSinceStartupAsDouble;
            double warmupEnd = start + criteria.WarmupSeconds;
            double end = warmupEnd + criteria.MeasureSeconds;
            int count = 0;
            int zoneIndex = 0;
            double nextZoneSwitch = warmupEnd + scenario.zoneSwitchIntervalSeconds;
            while (true)
            {
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                FollowPath(scenario, (float)(now - start));
                if (now < warmupEnd) continue;

                PerformanceSnapshot snap = monitor.GetSnapshot();
                double memMb = snap.TotalUsedMemoryBytes >= 0 ? snap.TotalUsedMemoryBytes / (1024.0 * 1024.0) : -1;
                _accumulator.Add(snap.FrameTimeMs, snap.CpuMainThreadMs, snap.GpuFrameMs, memMb, snap.GcAllocatedInFrameBytes);
                if (count < _samples.Length)
                {
                    PerfSample s = default;
                    s.TimeSeconds = now - start;
                    s.FrameMs = snap.FrameTimeMs;
                    s.CpuMs = snap.CpuMainThreadMs > 0 ? snap.CpuMainThreadMs : double.NaN;
                    s.GpuMs = snap.GpuFrameMs > 0 ? snap.GpuFrameMs : double.NaN;
                    s.AllocatedMb = double.NaN;
                    s.ReservedMb = memMb >= 0 ? memMb : double.NaN;
                    s.GcMb = double.NaN;
                    s.GcAllocBytes = snap.GcAllocatedInFrameBytes >= 0 ? snap.GcAllocatedInFrameBytes : double.NaN;
                    _samples[count++] = s;
                }
                // Streaming run (BM-06): activate the next zone while measuring; spikes are part of the result.
                if (scenario.zoneIds.Length > 1 && now >= nextZoneSwitch && zoneIndex + 1 < scenario.zoneIds.Length)
                {
                    zoneIndex++;
                    nextZoneSwitch = now + scenario.zoneSwitchIntervalSeconds;
                    if (Game.Services.TryResolve(out ILevelStreamingService streaming))
                        streaming.RequestActivateZone(scenario.zoneIds[zoneIndex]);
                }
                if (now >= end) break;
            }
            _sampleCount = count;
            meta["run" + run + "_frames"] = count.ToString(CultureInfo.InvariantCulture);
            if (_accumulator.Overflowed) errors.Add($"run {run + 1}: more than {MaxFramesPerRun} frames, oldest dropped");
        }

        private int _sampleCount;
        private IPlayerSpawner _player;
        private Camera _camera;

        private IEnumerator ActivateZone(string zoneId, List<string> errors)
        {
            if (string.IsNullOrEmpty(zoneId))
            {
                errors.Add("scenario has no zone");
                yield break;
            }
            if (!Game.Services.TryResolve(out ILevelStreamingService streaming))
            {
                errors.Add("ILevelStreamingService is not registered (world-environment)");
                yield break;
            }
            streaming.RequestActivateZone(zoneId);
            double start = Time.realtimeSinceStartupAsDouble;
            while (streaming.GetZoneState(zoneId) != ZoneState.Active)
            {
                if (Time.realtimeSinceStartupAsDouble - start > ZoneTimeoutSeconds)
                {
                    errors.Add($"zone '{zoneId}' not active after {ZoneTimeoutSeconds:0} s");
                    yield break;
                }
                yield return null;
            }
            // Let the zone settle (async integration of loaded objects, PERFORMANCE_REQUIREMENTS §8).
            for (int i = 0; i < 30; i++) yield return null;
        }

        private void LoadPath(BenchmarkScenario scenario, Dictionary<string, string> meta)
        {
            _pathPositions.Clear();
            _pathRotations.Clear();
            if (Game.Services.TryResolve(out ISpawnPointRegistry spawns))
            {
                for (int i = 0; i < MaxPathPoints; i++)
                {
                    string id = scenario.pathPrefix + i.ToString("00", CultureInfo.InvariantCulture);
                    if (!spawns.TryGetSpawnPoint(id, out var pos, out var rot)) break;
                    _pathPositions.Add(pos);
                    _pathRotations.Add(rot);
                }
            }
            if (!Game.Services.TryResolve(out _player)) _camera = Camera.main; // cached once, not per frame
            meta["camera_driver"] = _player != null ? "IPlayerSpawner.Teleport" : _camera != null ? "Camera.main" : "none";
            meta["camera_path_points"] = _pathPositions.Count.ToString(CultureInfo.InvariantCulture);
            if (_pathPositions.Count < 2)
                meta["camera_path"] = "missing: static view, result not representative of §10.1";
        }

        /// <summary>Moves the player (or the main camera without a player) along the path at constant speed, ping-pong.</summary>
        private void FollowPath(BenchmarkScenario scenario, float elapsed)
        {
            int n = _pathPositions.Count;
            if (n < 2) return;
            float distance = elapsed * scenario.pathSpeedMetersPerSecond;
            float total = 0;
            for (int i = 1; i < n; i++) total += Vector3.Distance(_pathPositions[i - 1], _pathPositions[i]);
            if (total <= 0.001f) return;
            float d = Mathf.PingPong(distance, total);
            int seg = 1;
            float segLen = Vector3.Distance(_pathPositions[0], _pathPositions[1]);
            while (seg < n - 1 && d > segLen)
            {
                d -= segLen;
                seg++;
                segLen = Vector3.Distance(_pathPositions[seg - 1], _pathPositions[seg]);
            }
            float t = segLen > 0 ? Mathf.Clamp01(d / segLen) : 1f;
            Vector3 pos = Vector3.Lerp(_pathPositions[seg - 1], _pathPositions[seg], t);
            Quaternion rot = Quaternion.Slerp(_pathRotations[seg - 1], _pathRotations[seg], t);
            if (_player != null) _player.Teleport(pos, rot);
            else if (_camera != null) _camera.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>BM-07: re-arms a play-once story sequence and starts it via the contract event (no Story assembly reference).</summary>
        private static void StartStorySequence(BenchmarkScenario scenario, int run, List<string> errors, Dictionary<string, string> meta)
        {
            if (string.IsNullOrEmpty(scenario.storyTriggerId)) return;
            if (!Game.Services.TryResolve(out IStoryState story))
            {
                errors.Add("IStoryState is not registered (story-audio)");
                return;
            }
            foreach (var flag in scenario.storyFlagsToClear) story.SetFlag(flag, false);
            Game.Events.Publish(new StoryTriggerActivated(scenario.storyTriggerId));
            meta["story_trigger"] = scenario.storyTriggerId;
            meta["run" + run + "_story_trigger_published"] = "true";
        }

        private static void SwitchPower(BenchmarkScenario scenario, Dictionary<string, string> meta, List<string> errors)
        {
            if (scenario.id == "BM-08" && scenario.powerGridsOff.Length == 0)
                errors.Add("BM-08 needs powerGridsOff (flashlight-only run)");
            if (scenario.powerGridsOn.Length == 0 && scenario.powerGridsOff.Length == 0) return;
            if (!Game.Services.TryResolve(out IPowerGridService grids))
            {
                errors.Add("IPowerGridService is not registered (world-environment)");
                return;
            }
            foreach (var grid in scenario.powerGridsOn) grids.SetPowered(grid, true);
            foreach (var grid in scenario.powerGridsOff) grids.SetPowered(grid, false);
            meta["power_grids_on"] = string.Join(",", scenario.powerGridsOn);
            meta["power_grids_off"] = string.Join(",", scenario.powerGridsOff);
        }

        private static void ApplyTier(string tierName, Dictionary<string, string> meta, List<string> errors)
        {
            if (!Game.Services.TryResolve(out IQualityService quality))
            {
                meta["tier"] = "unknown (IQualityService not registered)";
                return;
            }
            if (!string.IsNullOrEmpty(tierName))
            {
                if (Enum.TryParse(tierName, true, out QualityTier tier)) quality.SetTier(tier);
                else errors.Add($"unknown tier '{tierName}'");
            }
            if (quality.AutoQualityEnabled) quality.SetAutoQuality(false); // fixed tier while measuring
            meta["tier"] = quality.CurrentTier.ToString();
        }

        private void WriteRunCsv(string scenarioId, int run, Dictionary<string, string> meta)
        {
            Directory.CreateDirectory(_outDir);
            string path = Path.Combine(_outDir, $"{scenarioId}_{meta["started_utc_compact"]}_run{run + 1}.csv");
            var csvMeta = new Dictionary<string, string>(meta) { ["scenario"] = scenarioId, ["run"] = (run + 1).ToString() };
            using (var writer = new PerfLogWriter(new StreamWriter(path, false, new System.Text.UTF8Encoding(false))))
            {
                writer.WriteHeader(csvMeta);
                for (int i = 0; i < _sampleCount; i++) writer.Write(in _samples[i]);
            }
        }

        private string WriteReport(string scenarioId, BenchmarkResult result, Dictionary<string, string> meta)
        {
            Directory.CreateDirectory(_outDir);
            string path = Path.Combine(_outDir, $"{scenarioId}_{meta["started_utc_compact"]}.json");
            File.WriteAllText(path, BenchmarkEvaluator.ToJson(result, meta));
            return path;
        }

        private static BenchmarkScenario Resolve(string id)
        {
            foreach (var s in Resources.LoadAll<BenchmarkScenario>("Benchmarks"))
                if (s != null && s.id == id) return s;
            return BenchmarkScenario.CreateDefault(id);
        }

        private static Dictionary<string, string> BuildMetadata(string id, BenchmarkCriteria c)
        {
            var now = DateTime.UtcNow;
            return new Dictionary<string, string>
            {
                ["scenario_id"] = id,
                ["started_utc"] = now.ToString("o"),
                ["started_utc_compact"] = now.ToString("yyyyMMdd_HHmmss"),
                ["timing"] = $"{c.WarmupSeconds:0}s warm-up, {c.MeasureSeconds:0}s x {c.RequiredRuns}",
                ["acceptance_timing"] = c.IsAcceptanceTiming.ToString(),
                ["build"] = Debug.isDebugBuild ? "development" : "release",
                ["unity_version"] = Application.unityVersion,
                ["app_version"] = Application.version,
                ["device_model"] = SystemInfo.deviceModel,
                ["cpu"] = SystemInfo.processorType,
                ["gpu"] = SystemInfo.graphicsDeviceName,
                ["system_memory_mb"] = SystemInfo.systemMemorySize.ToString(CultureInfo.InvariantCulture),
                ["os"] = SystemInfo.operatingSystem,
                ["screen"] = $"{Screen.width}x{Screen.height}",
                ["vsync"] = QualitySettings.vSyncCount.ToString(CultureInfo.InvariantCulture),
                ["target_frame_rate"] = Application.targetFrameRate.ToString(CultureInfo.InvariantCulture),
            };
        }

        private static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        private static bool HasFlag(string[] args, string name)
        {
            foreach (var a in args)
                if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
