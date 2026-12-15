using System;
using System.Collections;
using System.Collections.Generic;
using HollowBelow.Rendering.Core;
using Unity.Profiling;
using UnityEngine;

namespace HollowBelow.Rendering.Benchmark
{
    /// <summary>
    /// Benchmark and auto-optimisation (Docs/Rendering/BENCHMARK.md).
    ///
    /// Flow: build the reproducible scene → for each candidate profile record one cold and N warm
    /// uncapped passes (vSync off, no frame cap, adaptive off) → summarise → recommend →
    /// validate the recommendation with the profile's real frame cap → fall back if validation
    /// fails → optional soak → write reports → apply the result.
    ///
    /// The benchmark is short. It reports this limitation and never claims to measure long-term
    /// thermal behaviour; passively cooled machines get extra headroom instead.
    /// </summary>
    public sealed class BenchmarkRunner : MonoBehaviour
    {
        public static BenchmarkRunner Current { get; private set; }

        public string Stage { get; private set; } = "";
        public float Progress { get; private set; }
        public bool IsRunning { get; private set; }
        public BenchmarkReport Report { get; private set; }

        BenchmarkOptions m_Options;
        Action<BenchmarkReport> m_OnComplete;
        BenchmarkScene m_Scene;
        GraphicsSettingsService m_Service;
        readonly List<FrameRecord> m_Frames = new List<FrameRecord>();
        bool m_AbortRequested;
        GUIStyle m_Style;

        ProfilerRecorder m_SystemMemory, m_GfxMemory, m_TotalMemory;

        /// <summary>Starts the benchmark. Only one benchmark can run at a time.</summary>
        public static BenchmarkRunner Run(BenchmarkOptions options = null, Action<BenchmarkReport> onComplete = null)
        {
            if (Current != null && Current.IsRunning)
            {
                Debug.LogWarning("[HollowBelow.Benchmark] A benchmark is already running.");
                return Current;
            }
            var go = new GameObject("[HollowBelow] Benchmark Runner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<BenchmarkRunner>();
            runner.m_Options = options ?? BenchmarkOptions.Quick();
            runner.m_OnComplete = onComplete;
            Current = runner;
            runner.StartCoroutine(runner.Execute());
            return runner;
        }

        /// <summary>Stops after the current pass, restores the previous settings and reports what was measured.</summary>
        public void Abort() => m_AbortRequested = true;

        IEnumerator Execute()
        {
            IsRunning = true;
            m_Service = GraphicsSettingsService.Instance;
            var previousProfile = m_Service.ActiveProfile;
            var hw = m_Service.Hardware;
            var hwClass = m_Service.HardwareClass;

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
            report.notes.Add("Short benchmark: long-term thermal throttling is not measured. Passively cooled devices use a stricter headroom of " +
                             criteria.headroomPassiveCooling.ToString("P0") + ".");

            StartMemoryRecorders();
            Stage = "Building test scene";
            yield return null;
            m_Scene = BenchmarkScene.Build();
            report.weatheredLitAvailable = Shader.Find(WeatheredLitMaterial.ShaderName) != null;
            m_Service.RegisterCamera(m_Scene.Camera);
            yield return null;

            var candidates = m_Options.profiles != null && m_Options.profiles.Count > 0
                ? new List<GraphicsProfileId>(m_Options.profiles)
                : m_Options.mode == BenchmarkMode.Full ? new List<GraphicsProfileId>(BuiltInProfiles.All) : BenchmarkRecommender.CandidateOrder(hwClass);
            if (m_Options.mode == BenchmarkMode.Full)
                candidates.Sort((a, b) => BuiltInProfiles.QualityRank(b).CompareTo(BuiltInProfiles.QualityRank(a)));

            int totalPasses = candidates.Count * (m_Options.warmRuns + 1) + 1;
            int donePasses = 0;

            // ------------------------------------------------------------ measurement
            foreach (var profile in candidates)
            {
                if (m_AbortRequested) break;
                var settings = Uncapped(MemoryBudgetPlanner.ClampToHardware(BuiltInProfiles.Create(profile), hw));
                double targetFps = BuiltInProfiles.Create(profile).targetFrameRate;
                m_Service.BeginOverride(settings);
                var runs = new List<BenchmarkRunResult>();

                for (int run = 0; run <= m_Options.warmRuns; run++)
                {
                    if (m_AbortRequested) break;
                    bool cold = run == 0;
                    Stage = BuiltInProfiles.DisplayName(profile) + (cold ? " – cold pass (shader warm-up)" : " – pass " + run + "/" + m_Options.warmRuns);
                    var result = new BenchmarkRunResult { profile = profile, runIndex = run, coldRun = cold };
                    yield return Measure(result, profile, run, m_Options.runSeconds, cold ? 0f : m_Options.warmupSeconds, 0, false);
                    runs.Add(result);
                    report.runs.Add(result);
                    donePasses++;
                    Progress = donePasses / (float)totalPasses;

                    // Clearly too slow: skip the remaining passes of this profile.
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
                Debug.Log("[HollowBelow.Benchmark] " + BuiltInProfiles.DisplayName(profile) + ": " + string.Join("; ", summary.reasons));
                if (summary.passed && m_Options.mode == BenchmarkMode.Quick && (m_Options.profiles == null || m_Options.profiles.Count == 0))
                    break; // candidates are ordered best-first
            }

            report.gpuTimingAvailable = m_Service.GpuTimingAvailable;
            report.recommendation = BenchmarkRecommender.Recommend(report.summaries, hwClass);
            report.finalProfile = report.recommendation.profile;

            // ------------------------------------------------------------ validation
            var queue = new List<GraphicsProfileId> { report.recommendation.profile };
            queue.AddRange(report.recommendation.fallbackOrder);
            for (int attempt = 0; attempt < Mathf.Min(3, queue.Count) && !m_AbortRequested; attempt++)
            {
                var profile = queue[attempt];
                var real = MemoryBudgetPlanner.ClampToHardware(BuiltInProfiles.Create(profile), hw);
                Stage = "Validating " + BuiltInProfiles.DisplayName(profile) + " at " + real.targetFrameRate + " FPS";
                m_Service.BeginOverride(real);
                var result = new BenchmarkRunResult { profile = profile, runIndex = 100 + attempt };
                yield return Measure(result, profile, 100 + attempt, m_Options.validationSeconds, m_Options.warmupSeconds, real.FrameBudgetMs, true);
                var validation = BenchmarkRecommender.SummarizeValidation(profile, real.targetFrameRate, result, criteria);
                report.validations.Add(validation);
                string reason;
                bool ok = BenchmarkRecommender.ValidationPassed(validation, out reason);
                report.validationOutcome = BuiltInProfiles.DisplayName(profile) + ": " + reason;
                report.finalProfile = profile;
                report.finalProfileValidated = ok;
                if (ok) break;
            }
            if (!report.finalProfileValidated)
            {
                // Keep the safest measured choice; the adaptive controller handles the rest at runtime.
                report.finalProfile = queue[Mathf.Min(queue.Count - 1, 2)];
                report.notes.Add("Validation did not pass; " + BuiltInProfiles.DisplayName(report.finalProfile) + " selected with adaptive performance enabled.");
            }
            Progress = 1f;

            // ------------------------------------------------------------ optional soak
            m_Service.EndOverride();
            if (m_Options.soakMinutes > 0f && !m_AbortRequested)
                yield return Soak(report);

            // ------------------------------------------------------------ finish
            report.aborted = m_AbortRequested;
            StopMemoryRecorders();
            m_Service.UnregisterCamera(m_Scene.Camera);
            m_Scene.Dispose();
            m_Scene = null;

            if (m_Options.applyRecommendation && !report.aborted)
            {
                m_Service.SetProfile(report.finalProfile);
                if (!report.finalProfileValidated) m_Service.AdaptiveEnabled = true;
                SettingsPersistence.MarkBenchmarkDone(hw);
            }
            else
            {
                m_Service.SetProfile(previousProfile);
            }

            if (m_Options.writeFiles)
                BenchmarkReportWriter.Write(report, m_Frames, m_Options.recordFrameCsv);
            Debug.Log("[HollowBelow.Benchmark] Finished. Recommendation: " + BuiltInProfiles.DisplayName(report.recommendation.profile) +
                      ", final: " + BuiltInProfiles.DisplayName(report.finalProfile) + (report.reportDirectory != null ? ", report: " + report.reportDirectory : ""));

            IsRunning = false;
            Stage = "Done";
            m_OnComplete?.Invoke(report);
            Destroy(gameObject, 0.1f);
        }

        /// <summary>Uncapped copy for throughput measurement: no vSync, no frame cap, no dynamic resolution.</summary>
        static GraphicsSettingsData Uncapped(GraphicsSettingsData s)
        {
            var u = s.Clone();
            u.vSyncCount = 0;
            u.targetFrameRate = 0;
            return u;
        }

        IEnumerator Measure(BenchmarkRunResult result, GraphicsProfileId profile, int runIndex, float seconds, float warmup, double budgetMs, bool validation)
        {
            var anim = m_Scene.Animator;
            anim.ResetRun();

            // Warm-up: let settings, history buffers and streaming settle (not recorded).
            float warmStart = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - warmStart < warmup)
            {
                anim.Evaluate(0f, seconds);
                yield return null;
            }
            // Skip two frames so the timing latency of FrameTimingManager does not leak the warm-up.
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

                var sample = m_Service.LastSample;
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

        /// <summary>Spikes present in the cold pass but not in warm passes are attributed to shader/PSO compilation.</summary>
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

        IEnumerator Soak(BenchmarkReport report)
        {
            Stage = "Soak test (" + m_Options.soakMinutes.ToString("F0") + " min, adaptive on)";
            m_Service.SetProfile(report.finalProfile);
            bool adaptiveBefore = m_Service.AdaptiveEnabled;
            m_Service.AdaptiveEnabled = true;
            var controller = m_Service.Adaptive;
            int changesBefore = controller.ChangeCount;
            var first = new List<double>();
            var last = new List<double>();
            float seconds = m_Options.soakMinutes * 60f;
            float start = Time.realtimeSinceStartup;
            float loop = m_Options.runSeconds;
            m_Scene.Animator.ResetRun();
            while (Time.realtimeSinceStartup - start < seconds && !m_AbortRequested)
            {
                float t = Time.realtimeSinceStartup - start;
                m_Scene.Animator.Evaluate(t % loop, loop);
                yield return null;
                var s = m_Service.LastSample;
                double work = s.HasGpu ? Math.Max(s.GpuMs, s.HasCpu ? s.CpuMs : 0) : s.FrameMs;
                if (t < 60f) first.Add(work);
                else if (t > seconds - 60f) last.Add(work);
            }
            var a = FrameStatistics.Compute(first);
            var b = FrameStatistics.Compute(last);
            report.soak = new SoakResult
            {
                minutes = m_Options.soakMinutes,
                firstMinuteWorkP95Ms = a.P95Ms,
                lastMinuteWorkP95Ms = b.P95Ms,
                driftRatio = a.P95Ms > 0 ? b.P95Ms / a.P95Ms - 1.0 : 0,
                adaptiveLevelChanges = controller.ChangeCount - changesBefore,
                finalAdaptiveLevel = controller.Level,
            };
            m_Service.AdaptiveEnabled = adaptiveBefore;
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
            if (m_Service != null && m_Service.HasOverride) m_Service.EndOverride();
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
            float w = Mathf.Min(720f, Screen.width - 40f);
            var rect = new Rect((Screen.width - w) / 2f, Screen.height - 120f, w, 90f);
            GUI.Box(rect, "Graphics benchmark – " + Stage + "\n" + Mathf.RoundToInt(Progress * 100f) + " %\n" +
                          "Short test: long-term thermal behaviour is not measured.", m_Style);
        }
    }
}
