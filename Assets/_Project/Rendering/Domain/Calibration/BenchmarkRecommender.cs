using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// Turns raw benchmark runs into a profile recommendation. Pure logic, unit-tested.
    ///
    /// Important limitation (also shown to the player): the benchmark lasts minutes, not
    /// hours. It cannot measure long-term thermal throttling. It compensates with extra
    /// headroom on passively cooled devices and relies on the adaptive controller at runtime.
    /// </summary>
    public static class BenchmarkRecommender
    {
        /// <summary>Order in which profiles are benchmarked / preferred for a hardware class.</summary>
        public static List<GraphicsProfileId> CandidateOrder(HardwareClass hardware)
        {
            if (hardware == HardwareClass.MacBookNeo)
            {
                // Dedicated hardware: only the tuned 30 FPS profile is benchmarked. Low targets 60 FPS and
                // would trade away far more image quality than the Neo profile's own adaptive ladder does.
                return new List<GraphicsProfileId> { GraphicsProfileId.MacBookNeoOptimized };
            }
            // 60 FPS profiles from best to cheapest; the 30 FPS Neo profile is the last resort
            // for hardware that cannot hold 60 FPS even on Low.
            return new List<GraphicsProfileId>
            {
                GraphicsProfileId.Ultra,
                GraphicsProfileId.High,
                GraphicsProfileId.Medium,
                GraphicsProfileId.Low,
                GraphicsProfileId.MacBookNeoOptimized,
            };
        }

        public static ProfileSummary Summarize(GraphicsProfileId profile, double targetFps, IList<BenchmarkRunResult> runs, RecommendationCriteria criteria)
        {
            if (criteria == null) throw new ArgumentNullException(nameof(criteria));
            if (targetFps <= 0) throw new ArgumentOutOfRangeException(nameof(targetFps));
            var summary = new ProfileSummary
            {
                profile = profile,
                targetFps = targetFps,
                budgetMs = 1000.0 / targetFps,
            };

            var warm = new List<BenchmarkRunResult>();
            int coldHitches = 0;
            if (runs != null)
            {
                foreach (var r in runs)
                {
                    if (r == null || r.profile != profile) continue;
                    coldHitches = Math.Max(coldHitches, r.suspectedShaderCompileHitches);
                    if (!r.coldRun && r.frame.FrameCount > 0) warm.Add(r);
                }
                // If only cold runs exist, use them rather than nothing (flagged in reasons).
                if (warm.Count == 0)
                {
                    foreach (var r in runs)
                        if (r != null && r.profile == profile && r.frame.FrameCount > 0) warm.Add(r);
                    if (warm.Count > 0) summary.reasons.Add("only cold runs available – shader compilation may distort results");
                }
            }
            summary.runCount = warm.Count;
            summary.suspectedShaderCompileHitches = coldHitches;
            if (warm.Count == 0)
            {
                summary.passed = false;
                summary.reasons.Add("no valid runs");
                return summary;
            }

            var avgFps = new List<double>();
            var work = new List<double>();
            double worstLow = double.MaxValue, maxSpikes = 0, peakMem = 0;
            foreach (var r in warm)
            {
                avgFps.Add(r.frame.AverageFps);
                work.Add(LimitingWorkP95(r));
                worstLow = Math.Min(worstLow, r.frame.OnePercentLowFps);
                maxSpikes = Math.Max(maxSpikes, r.frame.SpikesPerMinute);
                peakMem = Math.Max(peakMem, PeakMemory(r));
            }
            avgFps.Sort();
            work.Sort();
            summary.medianAverageFps = FrameStatistics.Percentile(avgFps, 0.5);
            summary.workP95Ms = FrameStatistics.Percentile(work, 0.5);
            summary.workP95Ratio = summary.workP95Ms / summary.budgetMs;
            summary.worstOnePercentLowFps = worstLow;
            summary.maxSpikesPerMinute = maxSpikes;
            summary.peakMemoryMB = peakMem;
            summary.runVariation = CoefficientOfVariation(avgFps);

            double headroom = criteria.Headroom;
            if (warm.Count > 1 && summary.runVariation > criteria.maxRunVariation)
            {
                headroom -= criteria.unstablePenalty;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture,
                    "run-to-run variation {0:P1} > {1:P1}: headroom tightened to {2:P0}", summary.runVariation, criteria.maxRunVariation, headroom));
            }
            if (warm.Count == 1)
                summary.reasons.Add("single run – variation unknown");

            bool pass = true;
            if (summary.workP95Ratio > headroom)
            {
                pass = false;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture,
                    "p95 work time {0:F2} ms = {1:P0} of {2:F2} ms budget (limit {3:P0})", summary.workP95Ms, summary.workP95Ratio, summary.budgetMs, headroom));
            }
            if (summary.worstOnePercentLowFps < targetFps * criteria.minOnePercentLowRatio)
            {
                pass = false;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture,
                    "1% low {0:F1} FPS < {1:F1} FPS", summary.worstOnePercentLowFps, targetFps * criteria.minOnePercentLowRatio));
            }
            if (summary.maxSpikesPerMinute > criteria.maxSpikesPerMinute)
            {
                pass = false;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0:F1} frame-time spikes/min > {1:F1}", summary.maxSpikesPerMinute, criteria.maxSpikesPerMinute));
            }
            if (criteria.memoryBudgetMB > 0 && summary.peakMemoryMB > criteria.memoryBudgetMB)
            {
                pass = false;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture,
                    "peak memory {0:F0} MB > budget {1:F0} MB", summary.peakMemoryMB, criteria.memoryBudgetMB));
            }
            summary.passed = pass;
            if (pass) summary.reasons.Add("passed");
            return summary;
        }

        /// <summary>Picks the best passing profile in <see cref="CandidateOrder"/>.</summary>
        public static Recommendation Recommend(IList<ProfileSummary> summaries, HardwareClass hardware)
        {
            var rec = new Recommendation();
            var order = CandidateOrder(hardware);
            var byProfile = new Dictionary<GraphicsProfileId, ProfileSummary>();
            if (summaries != null)
                foreach (var s in summaries)
                    if (s != null) byProfile[s.profile] = s;

            int chosenIndex = -1;
            for (int i = 0; i < order.Count; i++)
            {
                ProfileSummary s;
                if (byProfile.TryGetValue(order[i], out s) && s.passed)
                {
                    chosenIndex = i;
                    break;
                }
            }

            if (chosenIndex >= 0)
            {
                var s = byProfile[order[chosenIndex]];
                rec.profile = s.profile;
                rec.anyProfilePassed = true;
                bool comfortable = s.workP95Ratio <= 0.72 && (s.runCount < 2 || s.runVariation <= 0.04);
                rec.confidence = comfortable ? RecommendationConfidence.High : RecommendationConfidence.Medium;
                rec.notes.Add(BuiltInProfiles.DisplayName(s.profile) + " passed with p95 work time at " +
                              s.workP95Ratio.ToString("P0", CultureInfo.InvariantCulture) + " of budget");
                for (int i = chosenIndex + 1; i < order.Count; i++) rec.fallbackOrder.Add(order[i]);
            }
            else
            {
                // Nothing passed: choose the cheapest measured candidate for this hardware class,
                // keep dynamic resolution on and tell the player honestly.
                GraphicsProfileId fallback = hardware == HardwareClass.MacBookNeo
                    ? GraphicsProfileId.MacBookNeoOptimized
                    : BestFailing(order, byProfile);
                rec.profile = fallback;
                rec.anyProfilePassed = false;
                rec.confidence = RecommendationConfidence.Low;
                rec.notes.Add("No profile met all criteria. " + BuiltInProfiles.DisplayName(fallback) +
                              " selected; the adaptive controller will reduce quality further if needed.");
                int idx = order.IndexOf(fallback);
                if (idx >= 0)
                    for (int i = idx + 1; i < order.Count; i++) rec.fallbackOrder.Add(order[i]);
            }
            rec.notes.Add("Short benchmark: long-term thermal behaviour is not measured.");
            return rec;
        }

        /// <summary>
        /// Evaluates the short validation run, which – unlike the measurement runs – uses the
        /// profile's real frame cap / vSync. With GPU timings the work-time headroom is checked
        /// (slightly relaxed, the run is short and already warm); without them, missed vblanks are
        /// counted because the capped frame time itself carries no headroom information.
        /// </summary>
        public static ProfileSummary SummarizeValidation(GraphicsProfileId profile, double targetFps, BenchmarkRunResult run, RecommendationCriteria criteria)
        {
            if (criteria == null) throw new ArgumentNullException(nameof(criteria));
            var summary = new ProfileSummary { profile = profile, targetFps = targetFps, budgetMs = 1000.0 / targetFps };
            if (run == null || run.frame.FrameCount == 0)
            {
                summary.reasons.Add("validation produced no data");
                return summary;
            }
            summary.runCount = 1;
            summary.medianAverageFps = run.frame.AverageFps;
            summary.worstOnePercentLowFps = run.frame.OnePercentLowFps;
            summary.maxSpikesPerMinute = run.frame.SpikesPerMinute;
            summary.peakMemoryMB = PeakMemory(run);

            bool pass = true;
            bool hasWorkTiming = run.gpuTimingAvailable && run.gpu.FrameCount > 0;
            if (hasWorkTiming)
            {
                summary.workP95Ms = LimitingWorkP95(run);
                summary.workP95Ratio = summary.workP95Ms / summary.budgetMs;
                double limit = Math.Min(0.95, criteria.Headroom + 0.07);
                if (summary.workP95Ratio > limit)
                {
                    pass = false;
                    summary.reasons.Add(string.Format(CultureInfo.InvariantCulture, "validation p95 work {0:P0} of budget > {1:P0}", summary.workP95Ratio, limit));
                }
            }
            else
            {
                summary.workP95Ms = run.frame.P95Ms;
                summary.workP95Ratio = summary.workP95Ms / summary.budgetMs;
            }
            // Frame pacing: with a frame cap / vSync, frame times are quantised to presentation
            // slots, so a "1 % low" figure mostly counts single missed vblanks. The honest pacing
            // metric is the share of frames that missed their slot.
            double missed = run.frame.OverBudgetRatio;
            if (missed > 0.02)
            {
                pass = false;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture, "{0:P1} frames missed the {1:F1} ms slot (max 2 %)", missed, summary.budgetMs));
            }
            if (summary.maxSpikesPerMinute > criteria.maxSpikesPerMinute)
            {
                pass = false;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture, "validation {0:F1} spikes/min", summary.maxSpikesPerMinute));
            }
            if (criteria.memoryBudgetMB > 0 && summary.peakMemoryMB > criteria.memoryBudgetMB)
            {
                pass = false;
                summary.reasons.Add(string.Format(CultureInfo.InvariantCulture, "validation peak memory {0:F0} MB > {1:F0} MB", summary.peakMemoryMB, criteria.memoryBudgetMB));
            }
            summary.passed = pass;
            if (pass) summary.reasons.Add("validation passed");
            return summary;
        }

        /// <summary>
        /// Ordered configurations for the validation phase (issue #57): the recommendation, then the fallback
        /// profiles, then the cheapest profile pre-reduced further along its quality ladder (minimum render scale,
        /// then half of the remaining effect steps, then the lowest level). On a MacBook Neo – which has a single
        /// candidate profile – this guarantees further reduction steps after a failed validation instead of giving up.
        /// </summary>
        public static List<ValidationCandidate> ValidationPlan(Recommendation recommendation)
        {
            if (recommendation == null) throw new ArgumentNullException(nameof(recommendation));
            var plan = new List<ValidationCandidate> { new ValidationCandidate(recommendation.profile, -1, "profile as defined") };
            foreach (var f in recommendation.fallbackOrder)
                plan.Add(new ValidationCandidate(f, -1, "fallback profile"));

            var last = plan[plan.Count - 1].profile;
            var ladder = new QualityLadder(BuiltInProfiles.Create(last));
            int afterResolution = ladder.BaselineLevel;
            while (afterResolution < ladder.Steps.Count && ladder.Steps[afterResolution].Category == LadderCategory.Resolution)
                afterResolution++;
            int middle = afterResolution + (ladder.MaxLevel - afterResolution) / 2;

            int previous = ladder.BaselineLevel;
            AddReduced(plan, last, afterResolution, ref previous, "reduced: minimum render scale");
            AddReduced(plan, last, middle, ref previous, "reduced: minimum render scale, simpler shadows/volumetrics/particles");
            AddReduced(plan, last, ladder.MaxLevel, ref previous, "reduced: lowest quality level");
            return plan;
        }

        static void AddReduced(List<ValidationCandidate> plan, GraphicsProfileId profile, int level, ref int previous, string description)
        {
            if (level <= previous) return;
            plan.Add(new ValidationCandidate(profile, level, description));
            previous = level;
        }

        /// <summary>Settings for a validation candidate (baseline or a pre-reduced ladder level).</summary>
        public static GraphicsSettingsData SettingsFor(ValidationCandidate candidate)
        {
            var profile = BuiltInProfiles.Create(candidate.profile);
            if (candidate.IsBaseline) return profile;
            return new QualityLadder(profile).SettingsAt(candidate.ladderLevel);
        }

        /// <summary>Validation run decision: true when the recommended profile can be kept.</summary>
        public static bool ValidationPassed(ProfileSummary validation, out string reason)
        {
            if (validation == null || validation.runCount == 0)
            {
                reason = "validation produced no data";
                return false;
            }
            reason = validation.passed ? "validation passed" : "validation failed: " + string.Join("; ", validation.reasons);
            return validation.passed;
        }

        /// <summary>The work time that actually limits the frame rate (p95).</summary>
        public static double LimitingWorkP95(BenchmarkRunResult r)
        {
            double gpu = r.gpuTimingAvailable && r.gpu.FrameCount > 0 ? r.gpu.P95Ms : double.NaN;
            double cpu = r.cpuTimingAvailable && r.cpu.FrameCount > 0 ? r.cpu.P95Ms : double.NaN;
            double frame = r.frame.P95Ms;
            if (double.IsNaN(gpu) && double.IsNaN(cpu)) return frame;
            double work = Math.Max(double.IsNaN(gpu) ? 0 : gpu, double.IsNaN(cpu) ? 0 : cpu);
            // Uncapped runs: frame time is the honest upper bound if timings are partial.
            return double.IsNaN(gpu) || double.IsNaN(cpu) ? Math.Max(work, frame * 0.9) : work;
        }

        static double PeakMemory(BenchmarkRunResult r)
        {
            double m = r.peakAllocatedMemoryMB;
            if (!double.IsNaN(r.peakSystemUsedMemoryMB) && r.peakSystemUsedMemoryMB > m) m = r.peakSystemUsedMemoryMB;
            return m;
        }

        static GraphicsProfileId BestFailing(List<GraphicsProfileId> order, Dictionary<GraphicsProfileId, ProfileSummary> byProfile)
        {
            GraphicsProfileId best = order[order.Count - 1];
            double bestRatio = double.MaxValue;
            foreach (var id in order)
            {
                ProfileSummary s;
                if (!byProfile.TryGetValue(id, out s) || s.runCount == 0) continue;
                if (s.workP95Ratio < bestRatio)
                {
                    bestRatio = s.workP95Ratio;
                    best = id;
                }
            }
            return best;
        }

        static double CoefficientOfVariation(List<double> values)
        {
            if (values.Count < 2) return 0;
            double mean = 0;
            foreach (var v in values) mean += v;
            mean /= values.Count;
            if (mean <= 0) return 0;
            double var = 0;
            foreach (var v in values) var += (v - mean) * (v - mean);
            var /= values.Count - 1;
            return Math.Sqrt(var) / mean;
        }

        /// <summary>Markdown report (also written next to the JSON report by the runtime).</summary>
        public static string FormatMarkdown(HardwareInfo hw, IList<ProfileSummary> summaries, Recommendation rec, string validationOutcome)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# THE HOLLOW BELOW – Benchmark Report");
            sb.AppendLine();
            if (hw != null)
            {
                sb.AppendLine("| Hardware | |");
                sb.AppendLine("|---|---|");
                sb.AppendLine("| Device | " + hw.deviceModel + " |");
                sb.AppendLine("| CPU | " + hw.processorType + " (" + hw.processorCount + " threads) |");
                sb.AppendLine("| GPU | " + hw.graphicsDeviceName + " (" + hw.graphicsDeviceType + ") |");
                sb.AppendLine("| Memory | " + hw.systemMemoryMB + " MB system, " + hw.graphicsMemoryMB + " MB graphics |");
                sb.AppendLine("| Display | " + hw.screenWidth + "x" + hw.screenHeight + " @ " + hw.refreshRateHz.ToString("F0", CultureInfo.InvariantCulture) + " Hz |");
                sb.AppendLine("| OS | " + hw.operatingSystem + " |");
                sb.AppendLine();
            }
            sb.AppendLine("| Profile | Target | Runs | Avg FPS | 1% low | p95 work | of budget | Spikes/min | Peak mem | Result |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            if (summaries != null)
            {
                foreach (var s in summaries)
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "| {0} | {1:F0} | {2} | {3:F1} | {4:F1} | {5:F2} ms | {6:P0} | {7:F1} | {8:F0} MB | {9} |",
                        BuiltInProfiles.DisplayName(s.profile), s.targetFps, s.runCount, s.medianAverageFps, s.worstOnePercentLowFps,
                        s.workP95Ms, s.workP95Ratio, s.maxSpikesPerMinute, s.peakMemoryMB, s.passed ? "PASS" : "FAIL"));
                }
                sb.AppendLine();
                foreach (var s in summaries)
                    sb.AppendLine("- **" + BuiltInProfiles.DisplayName(s.profile) + "**: " + string.Join("; ", s.reasons));
            }
            sb.AppendLine();
            if (rec != null)
            {
                sb.AppendLine("**Recommendation:** " + BuiltInProfiles.DisplayName(rec.profile) + " (confidence: " + rec.confidence + ")");
                foreach (var n in rec.notes) sb.AppendLine("- " + n);
            }
            if (!string.IsNullOrEmpty(validationOutcome))
                sb.AppendLine("- Validation: " + validationOutcome);
            return sb.ToString();
        }
    }
}
