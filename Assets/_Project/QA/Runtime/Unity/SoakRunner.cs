// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
// Long-run test runner for player builds (development build or THB_QA define).
//
// Start the player with:
//   -thb-soak <minutes>            10, 20 or 30 for official tiers (other values = smoke run)
//   -thb-scenarios <zone ids>      comma separated zone Stable IDs (default: the BM-01..05 zones)
// Zones are activated through ILevelStreamingService (world-environment); QA does not load scenes itself.
//   -thb-segment <seconds>         time per scenario before the next level change (default 120)
//   -thb-out <directory>           where the CSV is written (default: Application.persistentDataPath/QA)
//   -thb-profile <name>            graphics profile label written into the log metadata
// The player quits when the run is finished; analyse the CSV with Tools/qa/perf_analyze.py --tier <minutes>.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using HollowBelow.QA.Perf;
using UnityEngine;

namespace HollowBelow.QA.UnityIntegration
{
    public sealed class SoakRunner : MonoBehaviour, ISoakDriver
    {
        /// <summary>Zones of the benchmark scenarios BM-01 … BM-06 (PERFORMANCE_REQUIREMENTS §10.1), rotated during the run.</summary>
        public static readonly string DefaultZones = string.Join(",", ZoneIds.Level1, ZoneIds.Clinical, ZoneIds.Galleries, ZoneIds.Headframe, ZoneIds.SignalLab);

        private SoakSession _session;
        private PerfRecorder _recorder;
        private ILevelStreamingService _streaming;
        private string _pendingZone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            if (Arg(args, "-thb-soak") == null) return;
            var go = new GameObject("[QA] SoakRunner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<SoakRunner>();
            runner.StartCoroutine(runner.BeginWhenReady(args));
        }

        private IEnumerator BeginWhenReady(string[] args)
        {
            double waitStart = Time.realtimeSinceStartupAsDouble;
            while (!Game.IsReady && Time.realtimeSinceStartupAsDouble - waitStart < 30) yield return null;
            try
            {
                Begin(args);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[QA] Soak run could not start: {ex}");
                Application.Quit(3);
            }
        }

        public void Begin(string[] args)
        {
            if (!Game.IsReady) throw new InvalidOperationException("Game services not ready after 30 s");
            if (!Game.Services.TryResolve(out _streaming))
                throw new InvalidOperationException("ILevelStreamingService is not registered (world-environment)");
            double minutes = double.Parse(Arg(args, "-thb-soak"), System.Globalization.CultureInfo.InvariantCulture);
            var scenarios = (Arg(args, "-thb-scenarios") ?? DefaultZones).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            double segment = double.Parse(Arg(args, "-thb-segment") ?? "120", System.Globalization.CultureInfo.InvariantCulture);
            var plan = new SoakPlan(minutes, scenarios, segment);
            string outDir = Arg(args, "-thb-out") ?? Path.Combine(Application.persistentDataPath, "QA");
            string tier = plan.OfficialTier.HasValue ? plan.OfficialTier + "min" : "custom";
            string file = Path.Combine(outDir, $"soak_{tier}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
            _recorder = PerfRecorder.StartRecording(file, new Dictionary<string, string>
            {
                ["scenario"] = "soak:" + string.Join("+", scenarios),
                ["tier_minutes"] = plan.OfficialTier?.ToString() ?? "custom",
                ["segment_s"] = segment.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["graphics_profile"] = Arg(args, "-thb-profile") ?? "unspecified",
            });
            // Lab levels (-1 … -3) start without power (docs/systems/world.md §5); a soak run in the dark would not be representative.
            if (Game.Services.TryResolve(out IPowerGridService grids)) grids.SetPowered("grid.lab_main", true);
            else _recorder.Mark("event:power_grid_service_missing");
            _session = new SoakSession(plan, this, _recorder.Mark);
            Debug.Log($"[QA] Soak run started: {minutes} min, zones {string.Join(",", scenarios)}, log {file}");
            _session.Start(Time.realtimeSinceStartupAsDouble);
        }

        public void RequestLoad(string zoneId)
        {
            _pendingZone = zoneId;
            _streaming.RequestActivateZone(zoneId);
        }

        private void Update()
        {
            if (_session == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (_pendingZone != null && _streaming.GetZoneState(_pendingZone) == ZoneState.Active)
            {
                string zone = _pendingZone;
                _pendingZone = null;
                _session.NotifyLoadCompleted(now, zone, true);
            }
            _session.Tick(now);
            if (_session.IsFinished)
            {
                var state = _session.State;
                Debug.Log($"[QA] Soak run finished: {state} {_session.AbortReason} -> {_recorder.OutputPath}");
                _recorder.StopRecording();
                _session = null;
                Application.Quit(state == SoakState.Completed ? 0 : 1);
            }
        }

        private void OnApplicationQuit()
        {
            if (_session != null && !_session.IsFinished)
                _session.Abort(Time.realtimeSinceStartupAsDouble, "application quit before the planned duration");
        }

        private static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
