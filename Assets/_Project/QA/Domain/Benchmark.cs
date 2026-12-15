// THE HOLLOW BELOW - QA benchmark statistics and evaluation (Owner: qa-integration, Session 6).
// Engine-free (HollowBelow.QA.Domain). Implements docs/PERFORMANCE_REQUIREMENTS.md §10:
//   §10.1  10 s warm-up, 60 s measurement, 3 runs, median per metric
//   §10.2  avg >= 40 FPS (BM-01/02/05/08), >= 33 FPS (BM-03/04/07), P99 <= 33.3 ms everywhere,
//          memory peak <= 3.0 GB, no frame > 50 ms in BM-06
//   §7     average GC allocation <= 1 KB per frame
// Thresholds must stay identical to Tools/qa/perf_thresholds.json (checked by Tools/DotNetHarness/QA.Tests).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HollowBelow.Core.Diagnostics;

namespace HollowBelow.QA.Perf
{
    /// <summary>Acceptance thresholds for one benchmark scenario.</summary>
    public sealed class BenchmarkCriteria
    {
        public const double DefaultMaxP99Ms = 33.3;
        public const double DefaultMaxPeakMemoryMb = 3000.0;
        public const double DefaultMaxAvgGcAllocBytes = 1024.0;
        public const double DefaultWarmupSeconds = 10.0;
        public const double DefaultMeasureSeconds = 60.0;
        public const int DefaultRuns = 3;

        public string ScenarioId { get; private set; } = string.Empty;
        public double MinAverageFps { get; private set; } = 30.0;
        public double MaxP99Ms { get; private set; } = DefaultMaxP99Ms;
        /// <summary>0 = not checked. BM-06: 50 ms.</summary>
        public double MaxFrameMs { get; private set; }
        public double MaxPeakMemoryMb { get; private set; } = DefaultMaxPeakMemoryMb;
        public double MaxAvgGcAllocBytes { get; private set; } = DefaultMaxAvgGcAllocBytes;
        public double WarmupSeconds { get; private set; } = DefaultWarmupSeconds;
        public double MeasureSeconds { get; private set; } = DefaultMeasureSeconds;
        public int RequiredRuns { get; private set; } = DefaultRuns;

        /// <summary>Criteria for BM-01 … BM-08 (PERFORMANCE_REQUIREMENTS §10.2); unknown ids get the generic 30 FPS rule.</summary>
        public static BenchmarkCriteria ForScenario(string scenarioId)
        {
            var c = new BenchmarkCriteria { ScenarioId = scenarioId ?? string.Empty };
            switch (c.ScenarioId)
            {
                case "BM-01":
                case "BM-02":
                case "BM-05":
                case "BM-08":
                    c.MinAverageFps = 40.0;
                    break;
                case "BM-03":
                case "BM-04":
                case "BM-07":
                    c.MinAverageFps = 33.0;
                    break;
                case "BM-06":
                    c.MinAverageFps = 30.0;
                    c.MaxFrameMs = 50.0;
                    break;
            }
            return c;
        }

        /// <summary>Shortened runs for smoke tests; a result produced with these never counts as acceptance.</summary>
        public BenchmarkCriteria WithTiming(double warmupSeconds, double measureSeconds, int runs)
        {
            if (!(warmupSeconds >= 0)) throw new ArgumentOutOfRangeException(nameof(warmupSeconds));
            if (!(measureSeconds > 0)) throw new ArgumentOutOfRangeException(nameof(measureSeconds));
            if (runs < 1) throw new ArgumentOutOfRangeException(nameof(runs));
            var c = (BenchmarkCriteria)MemberwiseClone();
            c.WarmupSeconds = warmupSeconds;
            c.MeasureSeconds = measureSeconds;
            c.RequiredRuns = runs;
            return c;
        }

        public bool IsAcceptanceTiming =>
            WarmupSeconds >= DefaultWarmupSeconds && MeasureSeconds >= DefaultMeasureSeconds && RequiredRuns >= DefaultRuns;
    }

    /// <summary>Metrics of one measured run (warm-up excluded).</summary>
    public readonly struct BenchmarkRunMetrics
    {
        public BenchmarkRunMetrics(int frameCount, double durationSeconds, double averageFps, double onePercentLowFps,
            double p95Ms, double p99Ms, double maxFrameMs, double cpuMainP95Ms, double gpuP95Ms, double peakMemoryMb,
            double averageGcAllocBytes)
        {
            FrameCount = frameCount;
            DurationSeconds = durationSeconds;
            AverageFps = averageFps;
            OnePercentLowFps = onePercentLowFps;
            P95Ms = p95Ms;
            P99Ms = p99Ms;
            MaxFrameMs = maxFrameMs;
            CpuMainP95Ms = cpuMainP95Ms;
            GpuP95Ms = gpuP95Ms;
            PeakMemoryMb = peakMemoryMb;
            AverageGcAllocBytes = averageGcAllocBytes;
        }

        public int FrameCount { get; }
        public double DurationSeconds { get; }
        public double AverageFps { get; }
        public double OnePercentLowFps { get; }
        public double P95Ms { get; }
        public double P99Ms { get; }
        public double MaxFrameMs { get; }
        /// <summary>NaN when the platform reports no CPU timing.</summary>
        public double CpuMainP95Ms { get; }
        /// <summary>NaN when the platform reports no GPU timing.</summary>
        public double GpuP95Ms { get; }
        /// <summary>NaN when unknown.</summary>
        public double PeakMemoryMb { get; }
        /// <summary>NaN when unknown.</summary>
        public double AverageGcAllocBytes { get; }
    }

    /// <summary>
    /// Collects one run without allocating per frame: all buffers are created up front.
    /// Values &lt; 0 or NaN for optional channels mean "not available" (IPerformanceMonitor reports -1).
    /// </summary>
    public sealed class BenchmarkRunAccumulator
    {
        private readonly FrameTimeStatistics _frame;
        private readonly FrameTimeStatistics _cpu;
        private readonly FrameTimeStatistics _gpu;
        private double _duration;
        private double _peakMemoryMb = double.NaN;
        private double _gcSum;
        private int _gcCount;
        private bool _overflow;

        public BenchmarkRunAccumulator(int maxFrames)
        {
            if (maxFrames < 1) throw new ArgumentOutOfRangeException(nameof(maxFrames));
            _frame = new FrameTimeStatistics(maxFrames);
            _cpu = new FrameTimeStatistics(maxFrames);
            _gpu = new FrameTimeStatistics(maxFrames);
        }

        public int FrameCount => _frame.Count;
        public double DurationSeconds => _duration;

        /// <summary>True when more frames arrived than capacity; the oldest frames were dropped (result is still valid but partial).</summary>
        public bool Overflowed => _overflow;

        public void Add(double frameMs, double cpuMainMs, double gpuMs, double memoryMb, double gcAllocBytes)
        {
            if (_frame.Count == _frame.Capacity) _overflow = true;
            if (!_frame.Add(frameMs)) return;
            _duration += frameMs / 1000.0;
            if (cpuMainMs > 0) _cpu.Add(cpuMainMs);
            if (gpuMs > 0) _gpu.Add(gpuMs);
            if (memoryMb >= 0 && (double.IsNaN(_peakMemoryMb) || memoryMb > _peakMemoryMb)) _peakMemoryMb = memoryMb;
            if (gcAllocBytes >= 0)
            {
                _gcSum += gcAllocBytes;
                _gcCount++;
            }
        }

        public void Reset()
        {
            _frame.Clear();
            _cpu.Clear();
            _gpu.Clear();
            _duration = 0;
            _peakMemoryMb = double.NaN;
            _gcSum = 0;
            _gcCount = 0;
            _overflow = false;
        }

        public BenchmarkRunMetrics Complete()
        {
            var f = _frame.Summarize();
            var c = _cpu.Summarize();
            var g = _gpu.Summarize();
            return new BenchmarkRunMetrics(f.FrameCount, _duration, f.AverageFps, f.OnePercentLowFps, f.P95Ms, f.P99Ms,
                f.MaxMs, c.IsEmpty ? double.NaN : c.P95Ms, g.IsEmpty ? double.NaN : g.P95Ms, _peakMemoryMb,
                _gcCount > 0 ? _gcSum / _gcCount : double.NaN);
        }
    }

    public enum BenchmarkVerdict
    {
        /// <summary>All §10.2 criteria met with acceptance timing (3 × 60 s).</summary>
        Pass,
        /// <summary>At least one criterion missed.</summary>
        Fail,
        /// <summary>Not enough valid runs or shortened timing: no statement about acceptance possible.</summary>
        Incomplete,
    }

    public readonly struct BenchmarkCheck
    {
        public BenchmarkCheck(string name, bool passed, double value, string limit)
        {
            Name = name;
            Passed = passed;
            Value = value;
            Limit = limit;
        }

        public string Name { get; }
        public bool Passed { get; }
        public double Value { get; }
        public string Limit { get; }
    }

    public sealed class BenchmarkResult
    {
        internal BenchmarkResult(string scenarioId, BenchmarkVerdict verdict, BenchmarkRunMetrics median,
            IReadOnlyList<BenchmarkRunMetrics> runs, IReadOnlyList<BenchmarkCheck> checks, IReadOnlyList<string> reasons)
        {
            ScenarioId = scenarioId;
            Verdict = verdict;
            Median = median;
            Runs = runs;
            Checks = checks;
            Reasons = reasons;
        }

        public string ScenarioId { get; }
        public BenchmarkVerdict Verdict { get; }
        /// <summary>Median per metric across valid runs; memory peak and max frame are the maximum across runs.</summary>
        public BenchmarkRunMetrics Median { get; }
        public IReadOnlyList<BenchmarkRunMetrics> Runs { get; }
        public IReadOnlyList<BenchmarkCheck> Checks { get; }
        public IReadOnlyList<string> Reasons { get; }
    }

    public static class BenchmarkEvaluator
    {
        /// <summary>A run counts when it covers at least this share of the planned measurement time.</summary>
        public const double MinCoverage = 0.95;

        public static BenchmarkResult Evaluate(BenchmarkCriteria criteria, IReadOnlyList<BenchmarkRunMetrics> runs)
        {
            if (criteria == null) throw new ArgumentNullException(nameof(criteria));
            var reasons = new List<string>();
            var valid = new List<BenchmarkRunMetrics>();
            if (runs != null)
            {
                for (int i = 0; i < runs.Count; i++)
                {
                    var r = runs[i];
                    if (r.FrameCount < 30 || double.IsNaN(r.AverageFps))
                        reasons.Add(Fmt("run {0}: no usable frames", i + 1));
                    else if (r.DurationSeconds < criteria.MeasureSeconds * MinCoverage)
                        reasons.Add(Fmt("run {0}: measured {1:F1} s of {2:F0} s", i + 1, r.DurationSeconds, criteria.MeasureSeconds));
                    else
                        valid.Add(r);
                }
            }
            var checks = new List<BenchmarkCheck>();
            if (valid.Count == 0)
            {
                reasons.Add("no valid run");
                return new BenchmarkResult(criteria.ScenarioId, BenchmarkVerdict.Incomplete, default, Copy(runs), checks, reasons);
            }

            var median = new BenchmarkRunMetrics(
                (int)Median(valid, r => r.FrameCount),
                Median(valid, r => r.DurationSeconds),
                Median(valid, r => r.AverageFps),
                Median(valid, r => r.OnePercentLowFps),
                Median(valid, r => r.P95Ms),
                Median(valid, r => r.P99Ms),
                Max(valid, r => r.MaxFrameMs),
                Median(valid, r => r.CpuMainP95Ms),
                Median(valid, r => r.GpuP95Ms),
                Max(valid, r => r.PeakMemoryMb),
                Median(valid, r => r.AverageGcAllocBytes));

            checks.Add(new BenchmarkCheck("average_fps", median.AverageFps >= criteria.MinAverageFps, median.AverageFps,
                Fmt(">= {0:0.#} FPS", criteria.MinAverageFps)));
            checks.Add(new BenchmarkCheck("p99_frame_ms", median.P99Ms <= criteria.MaxP99Ms, median.P99Ms,
                Fmt("<= {0:0.#} ms", criteria.MaxP99Ms)));
            if (criteria.MaxFrameMs > 0)
                checks.Add(new BenchmarkCheck("max_frame_ms", median.MaxFrameMs <= criteria.MaxFrameMs, median.MaxFrameMs,
                    Fmt("<= {0:0.#} ms", criteria.MaxFrameMs)));
            if (double.IsNaN(median.PeakMemoryMb))
                reasons.Add("memory peak not measured");
            else
                checks.Add(new BenchmarkCheck("peak_memory_mb", median.PeakMemoryMb <= criteria.MaxPeakMemoryMb, median.PeakMemoryMb,
                    Fmt("<= {0:0} MB", criteria.MaxPeakMemoryMb)));
            if (double.IsNaN(median.AverageGcAllocBytes))
                reasons.Add("GC allocation per frame not measured");
            else
                checks.Add(new BenchmarkCheck("avg_gc_alloc_bytes", median.AverageGcAllocBytes <= criteria.MaxAvgGcAllocBytes,
                    median.AverageGcAllocBytes, Fmt("<= {0:0} B/frame", criteria.MaxAvgGcAllocBytes)));

            bool anyFailed = false;
            foreach (var c in checks)
            {
                if (c.Passed) continue;
                anyFailed = true;
                reasons.Add(Fmt("{0} = {1:0.##} (limit {2})", c.Name, c.Value, c.Limit));
            }

            BenchmarkVerdict verdict;
            if (anyFailed)
            {
                verdict = BenchmarkVerdict.Fail;
            }
            else if (valid.Count < criteria.RequiredRuns || !criteria.IsAcceptanceTiming)
            {
                verdict = BenchmarkVerdict.Incomplete;
                reasons.Add(Fmt("{0} valid run(s) of {1} required with {2:0} s warm-up / {3:0} s measurement; " +
                                "acceptance needs 3 x 60 s after 10 s warm-up", valid.Count, criteria.RequiredRuns,
                    criteria.WarmupSeconds, criteria.MeasureSeconds));
            }
            else
            {
                verdict = BenchmarkVerdict.Pass;
            }
            return new BenchmarkResult(criteria.ScenarioId, verdict, median, Copy(runs), checks, reasons);
        }

        /// <summary>Machine-readable report (no external JSON dependency; invariant culture).</summary>
        public static string ToJson(BenchmarkResult result, IReadOnlyDictionary<string, string> metadata)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var sb = new StringBuilder(2048);
            sb.Append("{\"format\":\"THB-BENCH v1\",\"scenario\":").Append(Str(result.ScenarioId))
              .Append(",\"verdict\":").Append(Str(result.Verdict.ToString()));
            sb.Append(",\"metadata\":{");
            if (metadata != null)
            {
                bool first = true;
                foreach (var kv in metadata)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(Str(kv.Key)).Append(':').Append(Str(kv.Value));
                }
            }
            sb.Append("},\"median\":");
            AppendRun(sb, result.Median);
            sb.Append(",\"runs\":[");
            for (int i = 0; i < result.Runs.Count; i++)
            {
                if (i > 0) sb.Append(',');
                AppendRun(sb, result.Runs[i]);
            }
            sb.Append("],\"checks\":[");
            for (int i = 0; i < result.Checks.Count; i++)
            {
                var c = result.Checks[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":").Append(Str(c.Name)).Append(",\"passed\":").Append(c.Passed ? "true" : "false")
                  .Append(",\"value\":").Append(Num(c.Value)).Append(",\"limit\":").Append(Str(c.Limit)).Append('}');
            }
            sb.Append("],\"reasons\":[");
            for (int i = 0; i < result.Reasons.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Str(result.Reasons[i]));
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static void AppendRun(StringBuilder sb, BenchmarkRunMetrics r)
        {
            sb.Append("{\"frames\":").Append(r.FrameCount.ToString(CultureInfo.InvariantCulture))
              .Append(",\"duration_s\":").Append(Num(r.DurationSeconds))
              .Append(",\"avg_fps\":").Append(Num(r.AverageFps))
              .Append(",\"one_percent_low_fps\":").Append(Num(r.OnePercentLowFps))
              .Append(",\"p95_ms\":").Append(Num(r.P95Ms))
              .Append(",\"p99_ms\":").Append(Num(r.P99Ms))
              .Append(",\"max_frame_ms\":").Append(Num(r.MaxFrameMs))
              .Append(",\"cpu_main_p95_ms\":").Append(Num(r.CpuMainP95Ms))
              .Append(",\"gpu_p95_ms\":").Append(Num(r.GpuP95Ms))
              .Append(",\"peak_memory_mb\":").Append(Num(r.PeakMemoryMb))
              .Append(",\"avg_gc_alloc_bytes\":").Append(Num(r.AverageGcAllocBytes)).Append('}');
        }

        private static string Num(double v) =>
            double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture);

        private static string Str(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(ch);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        private static double Median(List<BenchmarkRunMetrics> runs, Func<BenchmarkRunMetrics, double> pick)
        {
            var values = new List<double>(runs.Count);
            foreach (var r in runs)
            {
                double v = pick(r);
                if (!double.IsNaN(v)) values.Add(v);
            }
            if (values.Count == 0) return double.NaN;
            values.Sort();
            int mid = values.Count / 2;
            return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2.0;
        }

        private static double Max(List<BenchmarkRunMetrics> runs, Func<BenchmarkRunMetrics, double> pick)
        {
            double max = double.NaN;
            foreach (var r in runs)
            {
                double v = pick(r);
                if (!double.IsNaN(v) && (double.IsNaN(max) || v > max)) max = v;
            }
            return max;
        }

        private static IReadOnlyList<BenchmarkRunMetrics> Copy(IReadOnlyList<BenchmarkRunMetrics> runs) =>
            runs == null ? Array.Empty<BenchmarkRunMetrics>() : new List<BenchmarkRunMetrics>(runs).AsReadOnly();

        private static string Fmt(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);
    }
}
