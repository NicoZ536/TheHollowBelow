using HollowBelow.Core.Diagnostics;
using NUnit.Framework;

namespace HollowBelow.Core.Tests
{
    public class FrameTimeStatisticsTests
    {
        [Test]
        public void Empty_ReturnsEmptySummary()
        {
            Assert.That(new FrameTimeStatistics(10).Summarize().IsEmpty, Is.True);
        }

        [Test]
        public void Statistics_MatchDefinitions()
        {
            var stats = new FrameTimeStatistics(200);
            for (int i = 1; i <= 100; i++)
            {
                stats.Add(i); // 1..100 ms
            }

            FrameTimeSummary s = stats.Summarize();

            Assert.That(s.FrameCount, Is.EqualTo(100));
            Assert.That(s.AverageMs, Is.EqualTo(50.5).Within(1e-9));
            Assert.That(s.AverageFps, Is.EqualTo(1000.0 / 50.5).Within(1e-9));
            Assert.That(s.P50Ms, Is.EqualTo(50.5).Within(1e-9));           // k = 49.5
            Assert.That(s.P95Ms, Is.EqualTo(95.05).Within(1e-9));          // k = 94.05
            Assert.That(s.P99Ms, Is.EqualTo(99.01).Within(1e-9));          // k = 98.01
            Assert.That(s.MaxMs, Is.EqualTo(100));
            Assert.That(s.OnePercentLowFps, Is.EqualTo(10.0).Within(1e-9)); // slowest 1 frame = 100 ms
            Assert.That(s.PercentOverBudget, Is.EqualTo(67.0).Within(1e-9)); // 34..100 ms > 33.33 ms
        }

        [Test]
        public void RingBuffer_DropsOldest_AndRejectsInvalid()
        {
            var stats = new FrameTimeStatistics(3);
            stats.Add(100);
            stats.Add(10);
            stats.Add(10);
            stats.Add(10);
            Assert.That(stats.Add(double.NaN), Is.False);
            Assert.That(stats.Add(0), Is.False);
            Assert.That(stats.Add(-5), Is.False);

            FrameTimeSummary s = stats.Summarize();

            Assert.That(s.FrameCount, Is.EqualTo(3));
            Assert.That(s.MaxMs, Is.EqualTo(10));
            Assert.That(stats.RejectedSamples, Is.EqualTo(3));
        }

        [Test]
        public void Percentile_EdgeCases()
        {
            Assert.That(double.IsNaN(FrameTimeStatistics.Percentile(new double[0], 0, 50)), Is.True);
            Assert.That(FrameTimeStatistics.Percentile(new[] { 7.0 }, 1, 99), Is.EqualTo(7.0));
            Assert.That(FrameTimeStatistics.Percentile(new[] { 1.0, 3.0 }, 2, 150), Is.EqualTo(3.0));
        }

        [Test]
        public void InvalidConstruction_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new FrameTimeStatistics(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new FrameTimeStatistics(10, 0));
        }
    }
}
