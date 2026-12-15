using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    public class StatisticsTests
    {
        [Test]
        public void ConstantFrameTimes_GiveExactFps()
        {
            var frames = new List<double>();
            for (int i = 0; i < 600; i++) frames.Add(1000.0 / 60.0);
            var s = FrameStatistics.Compute(frames, 1000.0 / 60.0);
            Assert.AreEqual(60.0, s.AverageFps, 1e-6);
            Assert.AreEqual(60.0, s.OnePercentLowFps, 1e-6);
            Assert.AreEqual(0, s.SpikeCount);
            Assert.AreEqual(0, s.OverBudgetCount);
            Assert.AreEqual(0.0, s.StdDevMs, 1e-9);
        }

        [Test]
        public void OnePercentLow_IsMeanOfSlowestOnePercent()
        {
            var frames = new List<double>();
            for (int i = 0; i < 990; i++) frames.Add(10.0);
            for (int i = 0; i < 10; i++) frames.Add(50.0);
            var s = FrameStatistics.Compute(frames);
            Assert.AreEqual(20.0, s.OnePercentLowFps, 1e-9);           // 1000/50
            Assert.AreEqual(1000.0 * 1000 / (990 * 10 + 10 * 50), s.AverageFps, 1e-9);
            Assert.AreEqual(10, s.SpikeCount);                          // > 2 × median (10 ms)
            Assert.AreEqual(50.0, s.MaxMs);
        }

        [Test]
        public void AverageFps_IsTimeWeighted()
        {
            // One 100 ms frame and one 10 ms frame: 2 frames in 110 ms = 18.18 FPS (not mean of 10 and 100 FPS).
            var s = FrameStatistics.Compute(new List<double> { 100, 10 });
            Assert.AreEqual(2000.0 / 110.0, s.AverageFps, 1e-9);
        }

        [Test]
        public void Percentile_Interpolates()
        {
            var sorted = new List<double> { 1, 2, 3, 4, 5 };
            Assert.AreEqual(3, FrameStatistics.Percentile(sorted, 0.5));
            Assert.AreEqual(4.6, FrameStatistics.Percentile(sorted, 0.9), 1e-9);
            Assert.AreEqual(1, FrameStatistics.Percentile(sorted, 0));
            Assert.AreEqual(5, FrameStatistics.Percentile(sorted, 1));
        }

        [Test]
        public void InvalidSamplesAreIgnored()
        {
            var s = FrameStatistics.Compute(new List<double> { double.NaN, -1, 0, double.PositiveInfinity, 20 });
            Assert.AreEqual(1, s.FrameCount);
            Assert.AreEqual(50, s.AverageFps, 1e-9);
            Assert.AreEqual(0, FrameStatistics.Compute(null).FrameCount);
        }

        [Test]
        public void BudgetSpikeThreshold_UsesLargerOfMedianAndBudget()
        {
            var frames = new List<double>();
            for (int i = 0; i < 100; i++) frames.Add(5);
            frames.Add(20); // > 2 × median (10) but < 1.5 × budget (25)
            var s = FrameStatistics.Compute(frames, 1000.0 / 60.0);
            Assert.AreEqual(25.0, s.SpikeThresholdMs, 1e-9);
            Assert.AreEqual(0, s.SpikeCount);
            Assert.AreEqual(1, s.OverBudgetCount);
        }

        [Test]
        public void RollingWindow_WrapsAndTrims()
        {
            var w = new RollingWindow(4);
            for (int i = 0; i < 6; i++) w.Add(i, i * 10);
            Assert.AreEqual(4, w.Count);
            Assert.AreEqual((20 + 30 + 40 + 50) / 4.0, w.Mean(), 1e-9);
            Assert.AreEqual(3.0, w.SpanSeconds, 1e-9);
            w.Trim(5, 1.5); // keep t >= 3.5
            Assert.AreEqual(2, w.Count);
            Assert.AreEqual(45, w.Mean(), 1e-9);
            Assert.AreEqual(50, w.Percentile(1), 1e-9);
            w.Clear();
            Assert.AreEqual(0, w.Count);
            Assert.AreEqual(0, w.Percentile(0.5));
        }
    }
}
