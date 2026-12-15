using System.Collections.Generic;
using HollowBelow.Core.Diagnostics;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    /// <summary>
    /// ADR-028: the calibration statistics (a superset: spikes, std-dev, per-segment) must use exactly the definitions of
    /// the shared <see cref="FrameTimeStatistics"/> for every metric both provide.
    /// </summary>
    public class SharedStatisticsTests
    {
        [Test]
        public void CalibrationStatistics_AgreeWithCoreFrameTimeStatistics()
        {
            var frames = new List<double>();
            var core = new FrameTimeStatistics(4096, 1000.0 / 30.0);
            var random = new System.Random(7);
            for (int i = 0; i < 1500; i++)
            {
                double ms = 25 + random.NextDouble() * 12 + (i % 97 == 0 ? 40 : 0);
                frames.Add(ms);
                core.Add(ms);
            }
            var mine = FrameStatistics.Compute(frames, 1000.0 / 30.0);
            var shared = core.Summarize();
            Assert.AreEqual(shared.AverageFps, mine.AverageFps, 1e-9);
            Assert.AreEqual(shared.OnePercentLowFps, mine.OnePercentLowFps, 1e-9);
            Assert.AreEqual(shared.AverageMs, mine.MeanMs, 1e-9);
            Assert.AreEqual(shared.P50Ms, mine.MedianMs, 1e-9);
            Assert.AreEqual(shared.P95Ms, mine.P95Ms, 1e-9);
            Assert.AreEqual(shared.P99Ms, mine.P99Ms, 1e-9);
            Assert.AreEqual(shared.MaxMs, mine.MaxMs, 1e-9);
        }
    }
}
