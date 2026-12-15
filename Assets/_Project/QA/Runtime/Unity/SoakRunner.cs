// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
// Long-run test runner for player builds (development build or THB_QA define).
//
// Start the player with:
//   -thb-soak <minutes>            10, 20 or 30 for official tiers (other values = smoke run)
//   -thb-scenarios A,B,C,D,E       scenario ids, mapped to scenes via -thb-scene-map or the defaults below
//   -thb-scene-map A=Scene1;B=...  optional explicit mapping (scene names as in Build Settings)
//   -thb-segment <seconds>         time per scenario before the next level change (default 120)
//   -thb-out <directory>           where the CSV is written (default: Application.persistentDataPath/QA)
//   -thb-profile <name>            graphics profile label written into the log metadata
// The player quits when the run is finished; analyse the CSV with Tools/qa/perf_analyze.py --tier <minutes>.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HollowBelow.QA.Perf;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowBelow.QA.UnityIntegration
{
    public sealed class SoakRunner : MonoBehaviour, ISoakDriver
    {
        /// <summary>
        /// Default scenario -> scene mapping. Placeholder names until the world/level session publishes the
        /// benchmark scenes; a missing scene makes the run fail loudly (error marker + abort), never silently pass.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> DefaultSceneMap = new Dictionary<string, string>
        {
            ["A"] = "QA_Bench_A_DarkCorridor",
            ["B"] = "QA_Bench_B_Laboratory",
            ["C"] = "QA_Bench_C_Chase",
            ["D"] = "QA_Bench_D_LargeHall",
            ["E"] = "QA_Bench_E_StorySequence",
        };

        private SoakSession _session;
        private PerfRecorder _recorder;
        private Dictionary<string, string> _sceneMap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string minutes = Arg(args, "-thb-soak");
            if (minutes == null) return;
            try
            {
                var go = new GameObject("[QA] SoakRunner");
                DontDestroyOnLoad(go);
                go.AddComponent<SoakRunner>().Begin(args);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[QA] Soak run could not start: {ex}");
                Application.Quit(3);
            }
        }

        public void Begin(string[] args)
        {
            double minutes = double.Parse(Arg(args, "-thb-soak"), System.Globalization.CultureInfo.InvariantCulture);
            var scenarios = (Arg(args, "-thb-scenarios") ?? "A,B,C,D,E").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            double segment = double.Parse(Arg(args, "-thb-segment") ?? "120", System.Globalization.CultureInfo.InvariantCulture);
            _sceneMap = new Dictionary<string, string>(DefaultSceneMap);
            string map = Arg(args, "-thb-scene-map");
            if (!string.IsNullOrEmpty(map))
            {
                foreach (var pair in map.Split(';'))
                {
                    var kv = pair.Split('=');
                    if (kv.Length == 2 && kv[0].Trim().Length > 0) _sceneMap[kv[0].Trim()] = kv[1].Trim();
                }
            }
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
            _session = new SoakSession(plan, this, _recorder.Mark);
            Debug.Log($"[QA] Soak run started: {minutes} min, scenarios {string.Join(",", scenarios)}, log {file}");
            _session.Start(Time.realtimeSinceStartupAsDouble);
        }

        public void RequestLoad(string scenarioId)
        {
            if (!_sceneMap.TryGetValue(scenarioId, out var sceneName))
                throw new InvalidOperationException($"no scene mapped for scenario '{scenarioId}'");
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
                throw new InvalidOperationException($"scene '{sceneName}' is not in Build Settings");
            StartCoroutine(LoadRoutine(scenarioId, sceneName));
        }

        private IEnumerator LoadRoutine(string scenarioId, string sceneName)
        {
            AsyncOperation op;
            try
            {
                op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            }
            catch (Exception ex)
            {
                _session.NotifyLoadCompleted(Time.realtimeSinceStartupAsDouble, scenarioId, false, ex.Message);
                yield break;
            }
            if (op == null)
            {
                _session.NotifyLoadCompleted(Time.realtimeSinceStartupAsDouble, scenarioId, false, "LoadSceneAsync returned null");
                yield break;
            }
            while (!op.isDone) yield return null;
            yield return Resources.UnloadUnusedAssets();
            _session.NotifyLoadCompleted(Time.realtimeSinceStartupAsDouble, scenarioId, true);
        }

        private void Update()
        {
            if (_session == null) return;
            _session.Tick(Time.realtimeSinceStartupAsDouble);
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
