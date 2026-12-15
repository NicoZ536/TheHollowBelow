using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// Summary statistics of a series of frame times (milliseconds).
    ///
    /// Definitions (docs/systems/performance.md; identical to Core FrameTimeStatistics of ADR-028):
    /// <list type="bullet">
    /// <item>AverageFps = frameCount / total time (time-weighted, not mean of per-frame FPS).</item>
    /// <item>OnePercentLowFps = 1000 / mean of the slowest 1 % frame times (at least one frame).</item>
    /// <item>P99Fps = 1000 / 99th-percentile frame time.</item>
    /// <item>Spikes = frames slower than max(2 × median, budget × 1.5).</item>
    /// </list>
    /// </summary>
    [Serializable]
    public sealed class FrameStatistics
    {
        public int FrameCount;
        public double TotalTimeMs;
        public double MeanMs;
        public double MedianMs;
        public double StdDevMs;
        public double MinMs;
        public double MaxMs;
        public double P90Ms;
        public double P95Ms;
        public double P99Ms;
        public double AverageFps;
        public double OnePercentLowFps;
        public double PointOnePercentLowFps;
        public double P99Fps;
        public int SpikeCount;
        public double SpikeThresholdMs;
        /// <summary>Frames exceeding the frame budget (0 if no budget was given).</summary>
        public int OverBudgetCount;

        public double SpikesPerMinute => TotalTimeMs > 0 ? SpikeCount / (TotalTimeMs / 60000.0) : 0;
        public double OverBudgetRatio => FrameCount > 0 ? (double)OverBudgetCount / FrameCount : 0;

        public static FrameStatistics Empty => new FrameStatistics();

        /// <param name="frameTimesMs">Frame times in milliseconds. Non-finite or non-positive values are ignored.</param>
        /// <param name="budgetMs">Frame budget in ms (0 = unknown).</param>
        public static FrameStatistics Compute(IReadOnlyList<double> frameTimesMs, double budgetMs = 0)
        {
            var stats = new FrameStatistics();
            if (frameTimesMs == null || frameTimesMs.Count == 0) return stats;

            var sorted = new List<double>(frameTimesMs.Count);
            foreach (var t in frameTimesMs)
            {
                if (t > 0 && !double.IsNaN(t) && !double.IsInfinity(t))
                    sorted.Add(t);
            }
            if (sorted.Count == 0) return stats;
            sorted.Sort();

            int n = sorted.Count;
            double sum = 0;
            foreach (var t in sorted) sum += t;
            double mean = sum / n;
            double variance = 0;
            foreach (var t in sorted) variance += (t - mean) * (t - mean);
            variance /= n;

            stats.FrameCount = n;
            stats.TotalTimeMs = sum;
            stats.MeanMs = mean;
            stats.StdDevMs = Math.Sqrt(variance);
            stats.MinMs = sorted[0];
            stats.MaxMs = sorted[n - 1];
            stats.MedianMs = Percentile(sorted, 0.5);
            stats.P90Ms = Percentile(sorted, 0.90);
            stats.P95Ms = Percentile(sorted, 0.95);
            stats.P99Ms = Percentile(sorted, 0.99);
            stats.AverageFps = 1000.0 * n / sum;
            stats.P99Fps = 1000.0 / stats.P99Ms;
            stats.OnePercentLowFps = 1000.0 / MeanOfSlowest(sorted, 0.01);
            stats.PointOnePercentLowFps = 1000.0 / MeanOfSlowest(sorted, 0.001);

            stats.SpikeThresholdMs = Math.Max(stats.MedianMs * 2.0, budgetMs > 0 ? budgetMs * 1.5 : 0);
            int spikes = 0, over = 0;
            foreach (var t in sorted)
            {
                if (t > stats.SpikeThresholdMs) spikes++;
                if (budgetMs > 0 && t > budgetMs * 1.02) over++; // 2 % tolerance for timer jitter
            }
            stats.SpikeCount = spikes;
            stats.OverBudgetCount = over;
            return stats;
        }

        /// <summary>Linear-interpolated percentile of an ascending-sorted list (q in 0..1).</summary>
        public static double Percentile(List<double> sortedAscending, double q)
        {
            if (sortedAscending == null || sortedAscending.Count == 0) return 0;
            if (q <= 0) return sortedAscending[0];
            if (q >= 1) return sortedAscending[sortedAscending.Count - 1];
            double pos = (sortedAscending.Count - 1) * q;
            int lo = (int)Math.Floor(pos);
            int hi = Math.Min(lo + 1, sortedAscending.Count - 1);
            double frac = pos - lo;
            return sortedAscending[lo] + (sortedAscending[hi] - sortedAscending[lo]) * frac;
        }

        static double MeanOfSlowest(List<double> sortedAscending, double fraction)
        {
            int n = sortedAscending.Count;
            int count = Math.Max(1, (int)Math.Floor(n * fraction));
            double s = 0;
            for (int i = n - count; i < n; i++) s += sortedAscending[i];
            return s / count;
        }

        public override string ToString()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "frames={0} avg={1:F1}fps 1%low={2:F1}fps p99={3:F2}ms median={4:F2}ms max={5:F2}ms spikes={6}",
                FrameCount, AverageFps, OnePercentLowFps, P99Ms, MedianMs, MaxMs, SpikeCount);
        }
    }

    /// <summary>
    /// Fixed-capacity ring buffer of samples with cheap percentile queries.
    /// Allocation-free after construction (the scratch list is reused).
    /// </summary>
    public sealed class RollingWindow
    {
        readonly double[] m_Values;
        readonly double[] m_Timestamps;
        readonly List<double> m_Scratch;
        int m_Start;
        int m_Count;

        public RollingWindow(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            m_Values = new double[capacity];
            m_Timestamps = new double[capacity];
            m_Scratch = new List<double>(capacity);
        }

        public int Count => m_Count;
        public int Capacity => m_Values.Length;

        public void Clear()
        {
            m_Start = 0;
            m_Count = 0;
        }

        public void Add(double timeSeconds, double value)
        {
            int index = (m_Start + m_Count) % m_Values.Length;
            if (m_Count == m_Values.Length)
            {
                m_Start = (m_Start + 1) % m_Values.Length;
                index = (m_Start + m_Count - 1) % m_Values.Length;
            }
            else
            {
                m_Count++;
            }
            m_Values[index] = value;
            m_Timestamps[index] = timeSeconds;
        }

        /// <summary>Drops samples older than <paramref name="now"/> − <paramref name="windowSeconds"/>.</summary>
        public void Trim(double now, double windowSeconds)
        {
            while (m_Count > 0 && m_Timestamps[m_Start] < now - windowSeconds)
            {
                m_Start = (m_Start + 1) % m_Values.Length;
                m_Count--;
            }
        }

        /// <summary>Time span covered by the samples currently in the window.</summary>
        public double SpanSeconds
        {
            get
            {
                if (m_Count < 2) return 0;
                int last = (m_Start + m_Count - 1) % m_Values.Length;
                return m_Timestamps[last] - m_Timestamps[m_Start];
            }
        }

        public double Percentile(double q)
        {
            if (m_Count == 0) return 0;
            m_Scratch.Clear();
            for (int i = 0; i < m_Count; i++)
                m_Scratch.Add(m_Values[(m_Start + i) % m_Values.Length]);
            m_Scratch.Sort();
            return FrameStatistics.Percentile(m_Scratch, q);
        }

        public double Mean()
        {
            if (m_Count == 0) return 0;
            double s = 0;
            for (int i = 0; i < m_Count; i++) s += m_Values[(m_Start + i) % m_Values.Length];
            return s / m_Count;
        }
    }
}
