// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
// Pure C# (no UnityEngine) so it runs in the .NET harness and in the player.
// Definitions are identical to Tools/qa/perf_analyze.py:
//   avg FPS        = frames / sum(frame time)
//   1 % low FPS    = 1000 / mean(slowest floor(1 %) frame times, at least one) - same as Rendering.Core
//   percentiles    = linear interpolation between closest ranks
using System;
using System.Collections.Generic;

namespace HollowBelow.QA.Perf
{
    /// <summary>Summary of a set of frame times.</summary>
    public readonly struct FrameStatsSnapshot
    {
        public readonly int FrameCount;
        public readonly double AverageFps;
        public readonly double OnePercentLowFps;
        public readonly double P50Ms;
        public readonly double P95Ms;
        public readonly double P99Ms;
        public readonly double MaxMs;
        public readonly double PercentOverBudget;

        public FrameStatsSnapshot(int frameCount, double averageFps, double onePercentLowFps, double p50Ms,
            double p95Ms, double p99Ms, double maxMs, double percentOverBudget)
        {
            FrameCount = frameCount;
            AverageFps = averageFps;
            OnePercentLowFps = onePercentLowFps;
            P50Ms = p50Ms;
            P95Ms = p95Ms;
            P99Ms = p99Ms;
            MaxMs = maxMs;
            PercentOverBudget = percentOverBudget;
        }

        public bool IsEmpty => FrameCount == 0;

        public override string ToString() =>
            IsEmpty ? "no frames" : $"{AverageFps:F1} fps avg, {OnePercentLowFps:F1} fps 1% low, p95 {P95Ms:F1} ms, max {MaxMs:F1} ms";
    }

    /// <summary>
    /// Fixed-capacity ring buffer of frame times. Allocation-free after construction except
    /// for <see cref="Snapshot"/>, which sorts into a reusable scratch array.
    /// </summary>
    public sealed class FrameStatistics
    {
        public const double DefaultBudgetMs = 1000.0 / 30.0;

        private readonly double[] _ring;
        private readonly double[] _scratch;
        private int _next;
        private int _count;
        private double _sum;

        public FrameStatistics(int capacity, double budgetMs = DefaultBudgetMs)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity), "capacity must be >= 1");
            if (!(budgetMs > 0)) throw new ArgumentOutOfRangeException(nameof(budgetMs), "budget must be > 0");
            _ring = new double[capacity];
            _scratch = new double[capacity];
            BudgetMs = budgetMs;
        }

        public double BudgetMs { get; }
        public int Capacity => _ring.Length;
        public int Count => _count;
        public int RejectedSamples { get; private set; }

        /// <summary>Adds a frame time in milliseconds. Non-finite or non-positive values are rejected and counted.</summary>
        public bool Add(double frameMs)
        {
            if (double.IsNaN(frameMs) || double.IsInfinity(frameMs) || frameMs <= 0)
            {
                RejectedSamples++;
                return false;
            }
            if (_count == _ring.Length) _sum -= _ring[_next];
            else _count++;
            _ring[_next] = frameMs;
            _sum += frameMs;
            _next = (_next + 1) % _ring.Length;
            return true;
        }

        public void Clear()
        {
            _next = 0;
            _count = 0;
            _sum = 0;
            RejectedSamples = 0;
        }

        public FrameStatsSnapshot Snapshot()
        {
            if (_count == 0) return default;
            Array.Copy(_ring, _scratch, _count); // order is irrelevant for the statistics
            Array.Sort(_scratch, 0, _count);
            int over = 0;
            double sum = 0;
            for (int i = 0; i < _count; i++)
            {
                sum += _scratch[i];
                if (_scratch[i] > BudgetMs) over++;
            }
            _sum = sum; // re-sync to avoid floating point drift of the running sum
            int worst = Math.Max(1, (int)Math.Floor(_count * 0.01));
            double worstSum = 0;
            for (int i = _count - worst; i < _count; i++) worstSum += _scratch[i];
            return new FrameStatsSnapshot(
                _count,
                1000.0 * _count / sum,
                1000.0 / (worstSum / worst),
                Percentile(_scratch, _count, 50),
                Percentile(_scratch, _count, 95),
                Percentile(_scratch, _count, 99),
                _scratch[_count - 1],
                100.0 * over / _count);
        }

        /// <summary>Linear-interpolated percentile of the first <paramref name="count"/> sorted values.</summary>
        public static double Percentile(IReadOnlyList<double> sorted, int count, double p)
        {
            if (count <= 0) return double.NaN;
            if (count == 1) return sorted[0];
            double k = (count - 1) * p / 100.0;
            int lo = (int)Math.Floor(k);
            int hi = (int)Math.Ceiling(k);
            if (lo == hi) return sorted[lo];
            return sorted[lo] + (sorted[hi] - sorted[lo]) * (k - lo);
        }
    }
}
