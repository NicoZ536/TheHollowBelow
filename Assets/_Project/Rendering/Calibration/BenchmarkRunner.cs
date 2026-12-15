using System;
using System.Collections;
using System.Collections.Generic;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Logging;
using HollowBelow.Rendering.Domain;
using Unity.Profiling;
using UnityEngine;

namespace HollowBelow.Rendering.Calibration
{
    /// <summary>
    /// Player-side calibration benchmark for automatic graphics optimisation (R-03, ADR-028).
    ///
    /// Flow: build the reproducible scene → per candidate profile one cold + N warm uncapped passes (VSync off, no
    /// frame cap, adaptive off) → summarise → recommend → validate with the real frame cap along a validation plan
    /// (recommendation, fallback profiles, then further reductions of the cheapest profile – on the MacBook Neo the
    /// Neo profile is reduced step by step) → report honestly (incl. "target unreachable") → store the tier via
    /// <see cref="IQualityService"/>.
    ///
    /// Short by design: it does not claim to measure long-term thermal behaviour (soak/thermal tests are QA's, ADR-028).
    /// Passively cooled machines get a stricter headroom instead.
    /// </summary>
    public sealed class BenchmarkRunner : MonoBehaviour
    {
        const string Channel = "Calibration";

        public static BenchmarkRunner Current { get; private set; }

        public string Stage { get; private set; } = "";
        public float Progress { get; private set; }
        public bool IsRunning { get; private set; }
        public BenchmarkReport Report { get; private set; }

        BenchmarkOptions m_Options;
        Action<BenchmarkReport> m_OnComplete;
        BenchmarkScene m_Scene;
        QualityService m_Quality;
        readonly List<FrameRecord> m_Frames = new List<FrameRecord>();
        bool m_AbortRequested;
        GUIStyle m_Style;
        ProfilerRecorder m_SystemMemory, m_GfxMemory, m_TotalMemory;

        /// <summary>
        /// Starts the calibration (main menu or first launch – not during gameplay). Requires the bootstrapped
        /// <see cref="QualityService"/>. Only one run at a time.
        /// </summary>
        public static BenchmarkRunner Run(BenchmarkOptions options = null, Action<BenchmarkReport> onComplete = null)
        {
            if (Current != null && Current.IsRunning)
            {
                Log.Warning(Channel, "A calibration run is already in progress.");
                return Current;
            }
            if (!Game.IsReady || !Game.Services.TryResolve(out QualityService quality))
            {
                Log.Error(Channel, "QualityService is not available – calibration needs the game bootstrap.");
                return null;
            }
            var go = new GameObject("[HollowBelow] Calibration Runner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<BenchmarkRunner>();
            runner.m_Options = options ?? BenchmarkOptions.Quick();
            runner.m_OnComplete = onComplete;
            runner.m_Quality = quality;
            Current = runner;
            runner.StartCoroutine(runner.Execute());
            return runner;
        }

        /// <summary>Stops after the current pass, restores the previous settings and reports what was measured.</summary>
        public void Abort() => m_AbortRequested = true;

        IEnumerator Execute()
        {
            IsRunning = true;
            var hw = m_Quality.Hardware;
            var hwClass = m_Quality.HardwareClass;
            var report = new BenchmarkReport
            {
                timestampUtc = DateTime.UtcNow.ToString("o"),
                unityVersion = Application.unityVersion,
                mode = m_Options.mode.ToString(),
                hardware = hw,
                hardwareClass = hwClass,
                passivelyCooled = HardwareClassifier.IsLikelyPassivelyCooled(hw),
            };
            Report = report;
            var criteria = new RecommendationCriteria
            {
                passivelyCooled = report.passivelyCooled,
                memoryBudgetMB = MemoryBudgetPlanner.GameMemoryBudgetMB(hw),
            };
            report.notes.Add("Measured on " + hw.graphicsDeviceName + "; results apply to this machine only.");
            if (hwClass != HardwareClass.MacBookNeo)
                report.notes.Add("Not MacBook Neo hardware: this report does not validate the MacBook Neo Optimized profile on its target device.");
            report.notes.Add("Short calibration: long-term thermal throttling is not measured. Passively cooled devices use a stricter headroom of " +
                             criteria.headroomPassiveCooling.ToString("P0") + ".");

            StartMemoryRecorders();
            Stage = "Building test scene";
            yield return null;
            m_Scene = BenchmarkScene.Build();
            report.weatheredLitAvailable = Shader.Find(WeatheredLitMaterial.ShaderName) != null;
            yield return null;

            var candidates = m_Options.profiles != null && m_Options.profiles.Count > 0
                ? new List<GraphicsProfileId>(m_Options.profiles)
                : m_Options.mode == BenchmarkMode.Full ? new List<GraphicsProfileId>(BuiltInProfiles.All) : BenchmarkRecommender.CandidateOrder(hwClass);
            if (m_Options.mode == BenchmarkMode.Full)
                candidates.Sort((a, b) => BuiltInProfiles.QualityRank(b).CompareTo(BuiltInProfiles.QualityRank(a)));
            int totalPasses = candidates.Count * (m_Options.warmRuns + 1) + 2;
            int donePasses = 0;

            // ------------------------------------------------------------ measurement (uncapped)
            foreach (var profile in candidates)
            {
                if (m_AbortRequested) break;
                var defined = MemoryBudgetPlanner.ClampToHardware(BuiltInProfiles.Create(profile), hw);
                double targetFps = defined.targetFrameRate;
                m_Quality.BeginOverride(profile, Uncapped(defined));
                var runs = new List<BenchmarkRunResult>();

                for (int run = 0; run <= m_Options.warmRuns && !m_AbortRequested; run++)
                {
                    bool cold = run == 0;
                    Stage = BuiltInProfiles.DisplayName(profile) + (cold ? " – cold pass (shader warm-up)" : " – pass " + run + "/" + m_Options.warmRuns);
                    var result = new BenchmarkRunResult { profile = profile, runIndex = run, coldRun = cold };
                    yield return Measure(result, profile, run, m_Options.runSeconds, cold ? 0f : m_Options.warmupSeconds, 0, false);
                    runs.Add(result);
                    report.runs.Add(result);
                    Progress = ++donePasses / (float)totalPasses;

                    if (!cold && BenchmarkRecommender.LimitingWorkP95(result) / (1000.0 / targetFps) > 1.35)
                    {
                        report.notes.Add(BuiltInProfiles.DisplayName(profile) + ": remaining passes skipped (p95 work > 135 % of budget).");
                        donePasses += m_Options.warmRuns - run;
                        break;
                    }
                }

                EstimateShaderHitches(runs);
                var summary = BenchmarkRecommender.Summarize(profile, targetFps, runs, criteria);
                report.summaries.Add(summary);
                Log.Info(Channel, BuiltInProfiles.DisplayName(profile) + ": " + string.Join("; ", summary.reasons));
                if (summary.passed && m_Options.mode == BenchmarkMode.Quick && (m_Options.profiles == null || m_Options.profiles.Count == 0))
                    break; // candidates are ordered best-first
            }

            report.gpuTimingAvailable = m_Quality.LastSample.HasGpu;
            report.recommendation = BenchmarkRecommender.Recommend(report.summaries, hwClass);
            report.finalProfile = report.recommendation.profile;

            // ------------------------------------------------------------ validation (real frame cap) with reduction plan
            var plan = BenchmarkRecommender.ValidationPlan(report.recommendation);
            int attempts = Mathf.Min(plan.Count, Mathf.Max(1, m_Options.maxValidationAttempts));
            for (int attempt = 0; attempt < attempts && !m_AbortRequested; attempt++)
            {
                var candidate = plan[attempt];
                var settings = MemoryBudgetPlanner.ClampToHardware(BenchmarkRecommender.SettingsFor(candidate), hw);
                Stage = "Validating " + BuiltInProfiles.DisplayName(candidate.profile) + " (" + candidate.description + ") at " + settings.targetFrameRate + " FPS";
                m_Quality.BeginOverride(candidate.profile, settings);
                var result = new BenchmarkRunResult { profile = candidate.profile, runIndex = 100 + attempt };
                yield return Measure(result, candidate.profile, 100 + attempt, m_Options.validationSeconds, m_Options.warmupSeconds, settings.FrameBudgetMs, true);
                var validation = BenchmarkRecommender.SummarizeValidation(candidate.profile, settings.targetFrameRate, result, criteria);
                report.validations.Add(validation);
                bool ok = BenchmarkRecommender.ValidationPassed(validation, out string reason);
                report.validationOutcome = BuiltInProfiles.DisplayName(candidate.profile) + " (" + candidate.description + "): " + reason;
                report.finalProfile = candidate.profile;
                report.finalLadderLevel = candidate.ladderLevel;
                report.finalDescription = candidate.description;
                report.finalProfileValidated = ok;
                if (ok) break;
            }
            report.targetUnreachable = !report.finalProfileValidated && !m_AbortRequested;
            if (report.targetUnreachable)
                report.notes.Add("No configuration held the target in validation – frame-rate target unreachable on this machine. " +
                                 BuiltInProfiles.DisplayName(report.finalProfile) + " is used with adaptive quality on.");
            if (report.finalLadderLevel >= 0)
                report.notes.Add("The chosen profile needed reduced settings during validation; adaptive quality will hold the reduction at runtime.");
            Progress = 1f;

            // ------------------------------------------------------------ finish
            report.aborted = m_AbortRequested;
            StopMemoryRecorders();
            m_Scene.Dispose();
            m_Scene = null;
            m_Quality.EndOverride();

            if (m_Options.applyRecommendation && !report.aborted)
            {
                // The tier is the persisted result (ISettingsService). A pre-reduced ladder level is not persisted:
                // adaptive quality reaches it within seconds, which is why it is switched on here.
                m_Quality.SetTier((QualityTier)ProfileResolver.TierOf(report.finalProfile));
                if (report.finalLadderLevel >= 0 || !report.finalProfileValidated) m_Quality.SetAutoQuality(true);
                m_Quality.MarkCalibrated();
            }

            if (m_Options.writeFiles)
                BenchmarkReportWriter.Write(report, m_Frames, m_Options.recordFrameCsv);
            Log.Info(Channel, "Finished. Recommendation " + BuiltInProfiles.DisplayName(report.recommendation.profile) +
                              ", final " + BuiltInProfiles.DisplayName(report.finalProfile) + " (" + report.finalDescription + ")" +
                              (report.targetUnreachable ? ", TARGET UNREACHABLE" : "") +
                              (report.reportDirectory != null ? ", report " + report.reportDirectory : ""));

            IsRunning = false;
            Stage = "Done";
            m_OnComplete?.Invoke(report);
            Destroy(gameObject, 0.1f);
        }

        /// <summary>Uncapped copy for throughput measurement: no VSync, no frame cap.</summary>
        static GraphicsSettingsData Uncapped(GraphicsSettingsData s)
        {
            var u = s.Clone();
            u.vSyncCount = 0;
            u.targetFrameRate = 0;
            u.budgetFrameRate = s.targetFrameRate;
            return u;
        }

        IEnumerator Measure(BenchmarkRunResult result, GraphicsProfileId profile, int runIndex, float seconds, float warmup, double budgetMs, bool validation)
        {
            var anim = m_Scene.Animator;
            anim.ResetRun();

            // Warm-up: settings, temporal histories and streaming settle (not recorded).
            float warmStart = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - warmStart < warmup)
            {
                anim.Evaluate(0f, seconds);
                yield return null;
            }
            // Two frames so FrameTimingManager latency does not leak the warm-up.
            anim.Evaluate(0f, seconds);
            yield return null;
            yield return null;

            var frames = new List<double>(4096);
            var cpu = new List<double>(4096);
            var gpu = new List<double>(4096);
            var perSegment = new[] { new List<double>(), new List<double>(), new List<double>() };
            var perSegmentGpu = new[] { new List<double>(), new List<double>(), new List<double>() };
            double peakAllocated = 0, peakGfx = double.NaN, peakSystem = double.NaN;

            float start = Time.realtimeSinceStartup;
            float t = 0f;
            while (t < seconds && !m_AbortRequested)
            {
                t = Time.realtimeSinceStartup - start;
                anim.Evaluate(t, seconds);
                yield return null;

                var sample = m_Quality.LastSample;
                int segment = anim.SegmentAt();
                frames.Add(sample.FrameMs);
                perSegment[segment].Add(sample.FrameMs);
                if (sample.HasCpu) cpu.Add(sample.CpuMs);
                if (sample.HasGpu) { gpu.Add(sample.GpuMs); perSegmentGpu[segment].Add(sample.GpuMs); }
                if (m_Options.recordFrameCsv)
                    m_Frames.Add(new FrameRecord { profile = profile, run = runIndex, validation = validation, segment = segment, time = t, frameMs = sample.FrameMs, cpuMs = sample.CpuMs, gpuMs = sample.GpuMs });

                peakAllocated = Math.Max(peakAllocated, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024.0 * 1024.0));
                if (m_GfxMemory.Valid) peakGfx = Max(peakGfx, m_GfxMemory.LastValue / (1024.0 * 1024.0));
                if (m_SystemMemory.Valid) peakSystem = Max(peakSystem, m_SystemMemory.LastValue / (1024.0 * 1024.0));
                else if (m_TotalMemory.Valid) peakSystem = Max(peakSystem, m_TotalMemory.LastValue / (1024.0 * 1024.0));
            }

            result.durationSeconds = t;
            result.frame = FrameStatistics.Compute(frames, budgetMs);
            result.cpu = FrameStatistics.Compute(cpu);
            result.gpu = FrameStatistics.Compute(gpu);
            result.cpuTimingAvailable = cpu.Count > frames.Count / 2;
            result.gpuTimingAvailable = gpu.Count > frames.Count / 2;
            result.estimatedGpuBusyRatio = result.gpuTimingAvailable && result.frame.MeanMs > 0 ? result.gpu.MeanMs / result.frame.MeanMs : double.NaN;
            result.peakAllocatedMemoryMB = peakAllocated;
            result.peakGraphicsMemoryMB = peakGfx;
            result.peakSystemUsedMemoryMB = peakSystem;
            string[] names = { "Maintenance hall (complex lighting)", "Dark storage (flashlight only)", "Flooded atrium (particles, glass, creatures)" };
            for (int i = 0; i < 3; i++)
                result.segments.Add(new SegmentResult { name = names[i], frame = FrameStatistics.Compute(perSegment[i], budgetMs), gpu = FrameStatistics.Compute(perSegmentGpu[i]) });
        }

        static double Max(double a, double b) => double.IsNaN(a) ? b : Math.Max(a, b);

        /// <summary>Spikes present in the cold pass but not in warm passes are attributed to shader/PSO compilation (heuristic).</summary>
        static void EstimateShaderHitches(List<BenchmarkRunResult> runs)
        {
            BenchmarkRunResult cold = null;
            var warmSpikes = new List<double>();
            foreach (var r in runs)
            {
                if (r.coldRun) cold = r;
                else warmSpikes.Add(r.frame.SpikeCount);
            }
            if (cold == null) return;
            warmSpikes.Sort();
            double typical = warmSpikes.Count > 0 ? FrameStatistics.Percentile(warmSpikes, 0.5) : 0;
            cold.suspectedShaderCompileHitches = Math.Max(0, cold.frame.SpikeCount - (int)Math.Round(typical));
        }

        void StartMemoryRecorders()
        {
            m_SystemMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            m_GfxMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            m_TotalMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        }

        void StopMemoryRecorders()
        {
            if (m_SystemMemory.Valid) m_SystemMemory.Dispose();
            if (m_GfxMemory.Valid) m_GfxMemory.Dispose();
            if (m_TotalMemory.Valid) m_TotalMemory.Dispose();
        }

        void OnDestroy()
        {
            StopMemoryRecorders();
            if (m_Scene != null)
            {
                m_Scene.Dispose();
                m_Scene = null;
            }
            if (m_Quality != null && m_Quality.HasOverride) m_Quality.EndOverride();
            if (Current == this) Current = null;
        }

        void OnGUI()
        {
            if (!IsRunning || m_Options == null || !m_Options.showProgress) return;
            if (m_Style == null)
            {
                m_Style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                m_Style.normal.textColor = Color.white;
            }
            float w = Mathf.Min(760f, Screen.width - 40f);
            var rect = new Rect((Screen.width - w) / 2f, Screen.height - 120f, w, 90f);
            GUI.Box(rect, "Graphics calibration – " + Stage + "\n" + Mathf.RoundToInt(Progress * 100f) + " %\n" +
                          "Short test: long-term thermal behaviour is not measured.", m_Style);
        }
    }
}
