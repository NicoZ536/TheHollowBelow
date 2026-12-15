using System;

namespace HollowBelow.Core.Diagnostics
{
    /// <summary>Summary of a window of frame times. Definitions are shared by the runtime monitor (rendering-performance),
    /// the graphics calibration benchmark and the QA acceptance benchmarks (ADR-028).</summary>
    public readonly struct FrameTimeSummary
    {
        public FrameTimeSummary(int frameCount, double averageMs, double averageFps, double onePercentLowFps,
            double p50Ms, double p95Ms, double p99Ms, double maxMs, double percentOverBudget)
        {
            FrameCount = frameCount;
            AverageMs = averageMs;
            AverageFps = averageFps;
            OnePercentLowFps = onePercentLowFps;
            P50Ms = p50Ms;
            P95Ms = p95Ms;
            P99Ms = p99Ms;
            MaxMs = maxMs;
            PercentOverBudget = percentOverBudget;
        }

        public int FrameCount { get; }

        public double AverageMs { get; }

        /// <summary>Frames per second over the window (frame count / total time), not the mean of per-frame FPS.</summary>
        public double AverageFps { get; }

        /// <summary>1 % low: FPS of the mean frame time of the slowest ⌊1 %⌋ frames (at least one frame).</summary>
        public double OnePercentLowFps { get; }

        /// <summary>Percentiles use linear interpolation between closest ranks: k = (n − 1) · p / 100.</summary>
        public double P50Ms { get; }

        public double P95Ms { get; }

        public double P99Ms { get; }

        public double MaxMs { get; }

        /// <summary>Share of frames strictly above the budget, 0..100.</summary>
        public double PercentOverBudget { get; }

        public bool IsEmpty => FrameCount == 0;
    }

    /// <summary>
    /// Fixed-capacity ring buffer of frame times in milliseconds. Allocation-free after construction:
    /// <see cref="Summarize"/> sorts into a pre-allocated scratch array (O(n log n), call it at most a few times per second).
    /// Adopted from qa-integration's FrameStatistics (issue #57) as the single implementation for all sessions.
    /// </summary>
    public sealed class FrameTimeStatistics
    {
        /// <summary>33.3 ms – the binding 30 FPS budget on the MacBook Neo.</summary>
        public const double DefaultBudgetMs = 1000.0 / 30.0;

        private readonly double[] _ring;
        private readonly double[] _scratch;
        private int _next;
        private int _count;

        public FrameTimeStatistics(int capacity, double budgetMs = DefaultBudgetMs)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "capacity must be >= 1");
            }

            if (!(budgetMs > 0) || double.IsInfinity(budgetMs))
            {
                throw new ArgumentOutOfRangeException(nameof(budgetMs), "budget must be a positive finite value");
            }

            _ring = new double[capacity];
            _scratch = new double[capacity];
            BudgetMs = budgetMs;
        }

        public double BudgetMs { get; }

        public int Capacity => _ring.Length;

        public int Count => _count;

        /// <summary>Number of rejected samples (non-finite or ≤ 0) since the last <see cref="Clear"/>.</summary>
        public int RejectedSamples { get; private set; }

        /// <summary>Adds a frame time; the oldest sample is dropped when full. Returns false for invalid samples.</summary>
        public bool Add(double frameMs)
        {
            if (double.IsNaN(frameMs) || double.IsInfinity(frameMs) || frameMs <= 0)
            {
                RejectedSamples++;
                return false;
            }

            _ring[_next] = frameMs;
            _next = (_next + 1) % _ring.Length;
            if (_count < _ring.Length)
            {
                _count++;
            }

            return true;
        }

        public void Clear()
        {
            _next = 0;
            _count = 0;
            RejectedSamples = 0;
        }

        public FrameTimeSummary Summarize()
        {
            if (_count == 0)
            {
                return default;
            }

            Array.Copy(_ring, _scratch, _count); // order is irrelevant for the statistics
            Array.Sort(_scratch, 0, _count);
            int over = 0;
            double sum = 0;
            for (int i = 0; i < _count; i++)
            {
                sum += _scratch[i];
                if (_scratch[i] > BudgetMs)
                {
                    over++;
                }
            }

            int worst = Math.Max(1, (int)Math.Floor(_count * 0.01));
            double worstSum = 0;
            for (int i = _count - worst; i < _count; i++)
            {
                worstSum += _scratch[i];
            }

            return new FrameTimeSummary(
                _count,
                sum / _count,
                1000.0 * _count / sum,
                1000.0 / (worstSum / worst),
                Percentile(_scratch, _count, 50),
                Percentile(_scratch, _count, 95),
                Percentile(_scratch, _count, 99),
                _scratch[_count - 1],
                100.0 * over / _count);
        }

        /// <summary>Linear-interpolated percentile (0..100) of the first <paramref name="count"/> ascending values.</summary>
        public static double Percentile(double[] sorted, int count, double p)
        {
            if (sorted == null)
            {
                throw new ArgumentNullException(nameof(sorted));
            }

            if (count <= 0)
            {
                return double.NaN;
            }

            if (count == 1)
            {
                return sorted[0];
            }

            double clamped = p < 0 ? 0 : (p > 100 ? 100 : p);
            double k = (count - 1) * clamped / 100.0;
            int lo = (int)Math.Floor(k);
            int hi = (int)Math.Ceiling(k);
            return lo == hi ? sorted[lo] : sorted[lo] + (sorted[hi] - sorted[lo]) * (k - lo);
        }
    }
}
