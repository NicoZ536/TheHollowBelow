using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Logging;
using HollowBelow.Rendering.Domain;
using UnityEngine;

namespace HollowBelow.Rendering.Calibration
{
    /// <summary>
    /// R-02 measurement (ADR-003): runs <see cref="RenderPathEvaluation.Plan"/> in <see cref="CorridorTestScene"/> and writes
    /// an ADR draft (markdown) plus raw per-pass values to <c>persistentDataPath/calibration/r02_&lt;time&gt;/</c>.
    /// Every case: MacBook-Neo profile as base, uncapped (no VSync/cap), fixed render scale, no dynamic resolution, no
    /// adaptive quality, light budget opened to 48 lights; renderer forced to the Forward+ or Deferred+ evaluation renderer.
    /// One cold pass (shader/PSO warm-up, reported separately) plus <see cref="passes"/> warm passes per case.
    /// Meaningful only in a release build on the target device (docs/perf-reports/rendering-r02-plan.md).
    /// </summary>
    public sealed class RenderPathEvaluationRunner : MonoBehaviour
    {
        const string Channel = "Rendering.R02";

        public int passes = 3;
        public float passSeconds = 20f;
        public float warmupSeconds = 3f;

        public static RenderPathEvaluationRunner Current { get; private set; }
        public bool IsRunning { get; private set; }
        public string Stage { get; private set; } = "";
        public string OutputDirectory { get; private set; }

        QualityService m_Quality;
        CorridorTestScene m_Scene;
        bool m_Abort;
        GUIStyle m_Style;

        public static RenderPathEvaluationRunner Run(int passes = 3, float passSeconds = 20f)
        {
            if (Current != null && Current.IsRunning) return Current;
            if (!Game.IsReady || !Game.Services.TryResolve(out QualityService quality))
            {
                Log.Error(Channel, "QualityService is not available – the evaluation needs the game bootstrap.");
                return null;
            }
            var go = new GameObject("[HollowBelow] R-02 Evaluation");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<RenderPathEvaluationRunner>();
            runner.passes = Mathf.Max(2, passes);
            runner.passSeconds = Mathf.Max(5f, passSeconds);
            runner.m_Quality = quality;
            Current = runner;
            runner.StartCoroutine(runner.Execute());
            return runner;
        }

        public void Abort() => m_Abort = true;

        /// <summary>Command line switch that starts the evaluation in a player build (e.g. <c>open Game.app --args -hb-r02 -hb-quit</c>).</summary>
        public const string CommandLineSwitch = "-hb-r02";
        /// <summary>Quit the player after the report is written.</summary>
        public const string QuitSwitch = "-hb-quit";

        bool m_QuitWhenDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStartFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, CommandLineSwitch) < 0) return;
            var go = new GameObject("[HollowBelow] R-02 Auto Start");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoStarter>().quit = Array.IndexOf(args, QuitSwitch) >= 0;
        }

        sealed class AutoStarter : MonoBehaviour
        {
            public bool quit;

            IEnumerator Start()
            {
                // Wait for the bootstrap and give the first scene a few seconds to settle.
                float deadline = Time.realtimeSinceStartup + 60f;
                while (!Game.IsReady && Time.realtimeSinceStartup < deadline) yield return null;
                yield return new WaitForSecondsRealtime(3f);
                var runner = Run();
                if (runner != null) runner.m_QuitWhenDone = quit;
                else if (quit) Application.Quit(2);
                Destroy(gameObject);
            }
        }

        IEnumerator Execute()
        {
            IsRunning = true;
            var config = m_Quality.Config;
            var results = new List<EvaluationCaseResult>();
            var raw = new List<string> { "case,pass,cold,frames,frame_mean_ms,frame_p95_ms,gpu_mean_ms,gpu_p95_ms,one_percent_low_fps,spikes" };
            var plan = RenderPathEvaluation.Plan();
            bool rendererMissing = false;
            try
            {
                for (int i = 0; i < plan.Count && !m_Abort; i++)
                {
                    var c = plan[i];
                    if (m_Scene == null || m_Scene.LightCount != c.lightCount)
                    {
                        m_Scene?.Dispose();
                        yield return null;
                        m_Scene = CorridorTestScene.Build(c.lightCount);
                    }

                    m_Quality.BeginOverride(GraphicsProfileId.MacBookNeoOptimized, SettingsFor(c));
                    int renderer = c.path == RenderPathVariant.DeferredPlus ? config.evaluationRendererDeferredPlus : config.evaluationRendererForwardPlus;
                    if (!m_Quality.SetRendererOverride(renderer))
                    {
                        rendererMissing = true;
                        Log.Error(Channel, "Evaluation renderer " + renderer + " missing – run Hollow Below > Rendering > Generate Pipeline Assets.");
                        break;
                    }

                    var result = new EvaluationCaseResult { evaluationCase = c };
                    for (int pass = 0; pass <= passes && !m_Abort; pass++)
                    {
                        bool cold = pass == 0;
                        Stage = (i + 1) + "/" + plan.Count + " " + c.Id + (cold ? " (cold)" : " pass " + pass);
                        var frames = new List<double>(2048);
                        var gpu = new List<double>(2048);
                        yield return Measure(frames, gpu, cold ? 0f : warmupSeconds);
                        var f = FrameStatistics.Compute(frames);
                        var g = gpu.Count > frames.Count / 2 ? FrameStatistics.Compute(gpu) : FrameStatistics.Empty;
                        raw.Add(string.Join(",", c.Id, pass.ToString(CultureInfo.InvariantCulture), cold ? "1" : "0", f.FrameCount.ToString(CultureInfo.InvariantCulture),
                            N(f.MeanMs), N(f.P95Ms), g.FrameCount > 0 ? N(g.MeanMs) : "", g.FrameCount > 0 ? N(g.P95Ms) : "", N(f.OnePercentLowFps),
                            f.SpikeCount.ToString(CultureInfo.InvariantCulture)));
                        if (cold)
                        {
                            result.suspectedShaderHitches = f.SpikeCount;
                            continue;
                        }
                        result.frame.Add(f);
                        result.gpu.Add(g);
                    }
                    // Hitches of the cold pass beyond the warm passes' typical spike count.
                    int typical = 0;
                    for (int p = 0; p < result.frame.Count; p++) typical = Math.Max(typical, result.frame[p].SpikeCount);
                    result.suspectedShaderHitches = Math.Max(0, result.suspectedShaderHitches - typical);
                    results.Add(result);
                }
            }
            finally
            {
                m_Quality.SetRendererOverride(-1);
                if (m_Quality.HasOverride) m_Quality.EndOverride();
                m_Scene?.Dispose();
                m_Scene = null;
            }

            var decision = RenderPathEvaluation.Decide(results);
            if (rendererMissing) decision.missing.Add("Evaluation renderers missing in the pipeline templates.");
            if (m_Abort) decision.missing.Add("Run aborted.");
            Write(results, decision, raw);
            Stage = "Done";
            IsRunning = false;
            if (m_QuitWhenDone && !Application.isEditor) Application.Quit(0);
            Destroy(gameObject, 0.1f);
        }

        IEnumerator Measure(List<double> frames, List<double> gpu, float warmup)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < warmup)
            {
                m_Scene.Evaluate(0f);
                yield return null;
            }
            m_Scene.Evaluate(0f);
            yield return null;
            yield return null; // FrameTimingManager latency

            start = Time.realtimeSinceStartup;
            float t = 0f;
            while (t < passSeconds && !m_Abort)
            {
                t = Time.realtimeSinceStartup - start;
                m_Scene.Evaluate(t / passSeconds);
                yield return null;
                var sample = m_Quality.LastSample;
                frames.Add(sample.FrameMs);
                if (sample.HasGpu) gpu.Add(sample.GpuMs);
            }
        }

        static GraphicsSettingsData SettingsFor(EvaluationCase c)
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);
            s.vSyncCount = 0;
            s.targetFrameRate = 0;
            s.dynamicResolution = false;
            s.renderScale = c.renderScale;
            s.minRenderScale = Mathf.Min(s.minRenderScale, c.renderScale);
            s.maxRenderScale = Mathf.Max(s.maxRenderScale, c.renderScale);
            s.upscaler = c.upscaler;
            s.maxDynamicLights = 48;
            s.dynamicLightCullDistance = 200f;
            return SettingsValidator.Sanitize(s);
        }

        void Write(List<EvaluationCaseResult> results, EvaluationDecision decision, List<string> raw)
        {
            try
            {
                string device = SystemInfo.deviceModel + ", " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + "), " +
                                SystemInfo.operatingSystem + ", " + Screen.width + "×" + Screen.height +
                                (Application.isEditor ? ", EDITOR (not representative)" : Debug.isDebugBuild ? ", development build" : ", release build");
                string dir = Path.Combine(Application.persistentDataPath, "calibration",
                    "r02_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "adr_draft.md"), RenderPathEvaluation.FormatAdrDraft(results, decision, device));
                File.WriteAllLines(Path.Combine(dir, "passes.csv"), raw);
                OutputDirectory = dir;
                Log.Info(Channel, "Finished: " + decision.pathVerdict + ", Neo upscaler " +
                                  (decision.neoUpscaler.HasValue ? decision.neoUpscaler.Value.ToString() : "open") + ". Report: " + dir);
            }
            catch (Exception e)
            {
                Log.Error(Channel, "Could not write the R-02 report: " + e.Message);
            }
        }

        static string N(double v) => double.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);

        void OnGUI()
        {
            if (!IsRunning) return;
            if (m_Style == null) m_Style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
            GUI.Box(new Rect(20, 20, 640, 40), "R-02 render path evaluation – " + Stage + "   (Esc aborts)", m_Style);
            var e = Event.current;
            if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) Abort();
        }
    }
}
