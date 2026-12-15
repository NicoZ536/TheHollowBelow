// Tests for HollowBelow.QA.Perf benchmark statistics and §10.2 evaluation (Owner: qa-integration).
using System;
using System.Collections.Generic;
using HollowBelow.QA.Perf;
using NUnit.Framework;

namespace HollowBelow.QA.Tests
{
    public class BenchmarkDomainTests
    {
        private static BenchmarkRunMetrics Measure(double frameMs, double seconds = 60, double spikeMs = 0, int spikes = 0,
            double memoryMb = 1800, double gcBytes = 0)
        {
            int frames = (int)(seconds * 1000 / frameMs);
            var acc = new BenchmarkRunAccumulator(frames + spikes + 10);
            for (int i = 0; i < frames; i++) acc.Add(frameMs, frameMs * 0.6, frameMs * 0.8, memoryMb, gcBytes);
            for (int i = 0; i < spikes; i++) acc.Add(spikeMs, spikeMs, spikeMs, memoryMb, gcBytes);
            return acc.Complete();
        }

        private static BenchmarkResult Evaluate(string id, params BenchmarkRunMetrics[] runs) =>
            BenchmarkEvaluator.Evaluate(BenchmarkCriteria.ForScenario(id), runs);

        [TestCase("BM-01", 40.0)]
        [TestCase("BM-02", 40.0)]
        [TestCase("BM-05", 40.0)]
        [TestCase("BM-03", 33.0)]
        [TestCase("BM-04", 33.0)]
        [TestCase("BM-06", 30.0)]
        [TestCase("BM-07", 33.0)]
        [TestCase("BM-08", 40.0)]
        [TestCase("custom", 30.0)]
        public void CriteriaFollowPerformanceRequirements(string id, double minFps)
        {
            var c = BenchmarkCriteria.ForScenario(id);
            Assert.That(c.MinAverageFps, Is.EqualTo(minFps));
            Assert.That(c.MaxP99Ms, Is.EqualTo(33.3));
            Assert.That(c.MaxPeakMemoryMb, Is.EqualTo(3000));
            Assert.That(c.MaxFrameMs, Is.EqualTo(id == "BM-06" ? 50.0 : 0.0));
            Assert.That(c.IsAcceptanceTiming, Is.True);
        }

        [Test]
        public void ThreeGoodRunsPass()
        {
            var r = Evaluate("BM-01", Measure(22), Measure(23), Measure(24));
            Assert.That(r.Verdict, Is.EqualTo(BenchmarkVerdict.Pass), string.Join("; ", r.Reasons));
            Assert.That(r.Median.AverageFps, Is.EqualTo(1000.0 / 23).Within(0.01));
        }

        [Test]
        public void ThirtyFiveFpsFailsInBm01ButPassesInBm04()
        {
            Assert.That(Evaluate("BM-01", Measure(28.5), Measure(28.5), Measure(28.5)).Verdict, Is.EqualTo(BenchmarkVerdict.Fail));
            Assert.That(Evaluate("BM-04", Measure(28.5), Measure(28.5), Measure(28.5)).Verdict, Is.EqualTo(BenchmarkVerdict.Pass));
        }

        [Test]
        public void P99AboveBudgetFailsDespiteGoodAverage()
        {
            // 3 % of frames at 45 ms -> P99 = 45 ms
            var run = Measure(20, spikeMs: 45, spikes: 100);
            var r = Evaluate("BM-01", run, run, run);
            Assert.That(r.Verdict, Is.EqualTo(BenchmarkVerdict.Fail));
            Assert.That(string.Join(" ", r.Reasons), Does.Contain("p99_frame_ms"));
        }

        [Test]
        public void Bm06SingleFrameAbove50MsFails()
        {
            var run = Measure(20, spikeMs: 60, spikes: 1);
            var r = Evaluate("BM-06", run, run, run);
            Assert.That(r.Verdict, Is.EqualTo(BenchmarkVerdict.Fail));
            Assert.That(string.Join(" ", r.Reasons), Does.Contain("max_frame_ms"));
            Assert.That(Evaluate("BM-01", run, run, run).Verdict, Is.EqualTo(BenchmarkVerdict.Pass), "50 ms rule is BM-06 only");
        }

        [Test]
        public void MemoryPeakUsesWorstRun()
        {
            var r = Evaluate("BM-02", Measure(20, memoryMb: 2000), Measure(20, memoryMb: 3100), Measure(20, memoryMb: 2000));
            Assert.That(r.Median.PeakMemoryMb, Is.EqualTo(3100));
            Assert.That(r.Verdict, Is.EqualTo(BenchmarkVerdict.Fail));
        }

        [Test]
        public void GcAllocationAboveOneKilobytePerFrameFails()
        {
            var run = Measure(20, gcBytes: 2048);
            Assert.That(Evaluate("BM-01", run, run, run).Verdict, Is.EqualTo(BenchmarkVerdict.Fail));
        }

        [Test]
        public void FewerThanThreeRunsIsIncompleteNotPass()
        {
            var r = Evaluate("BM-01", Measure(20), Measure(20));
            Assert.That(r.Verdict, Is.EqualTo(BenchmarkVerdict.Incomplete));
        }

        [Test]
        public void ShortRunsDoNotCount()
        {
            var r = Evaluate("BM-01", Measure(20, seconds: 30), Measure(20, seconds: 30), Measure(20, seconds: 30));
            Assert.That(r.Verdict, Is.EqualTo(BenchmarkVerdict.Incomplete));
            Assert.That(string.Join(" ", r.Reasons), Does.Contain("measured 30"));
        }

        [Test]
        public void SmokeTimingIsNeverAcceptance()
        {
            var c = BenchmarkCriteria.ForScenario("BM-01").WithTiming(1, 5, 1);
            var r = BenchmarkEvaluator.Evaluate(c, new[] { Measure(20, seconds: 5) });
            Assert.That(r.Verdict, Is.EqualTo(BenchmarkVerdict.Incomplete));
        }

        [Test]
        public void FailureWinsOverIncomplete()
        {
            Assert.That(Evaluate("BM-01", Measure(40)).Verdict, Is.EqualTo(BenchmarkVerdict.Fail));
        }

        [Test]
        public void NoRunsIsIncomplete()
        {
            Assert.That(BenchmarkEvaluator.Evaluate(BenchmarkCriteria.ForScenario("BM-01"), null).Verdict, Is.EqualTo(BenchmarkVerdict.Incomplete));
            Assert.That(BenchmarkEvaluator.Evaluate(BenchmarkCriteria.ForScenario("BM-01"), new BenchmarkRunMetrics[0]).Verdict,
                Is.EqualTo(BenchmarkVerdict.Incomplete));
        }

        [Test]
        public void MissingOptionalChannelsAreReportedNotFaked()
        {
            var acc = new BenchmarkRunAccumulator(4000);
            for (int i = 0; i < 3000; i++) acc.Add(20, -1, -1, -1, -1);
            var run = acc.Complete();
            Assert.That(double.IsNaN(run.GpuP95Ms), Is.True);
            Assert.That(double.IsNaN(run.PeakMemoryMb), Is.True);
            var r = Evaluate("BM-01", run, run, run);
            Assert.That(r.Reasons, Has.Some.Contains("memory peak not measured"));
            Assert.That(r.Reasons, Has.Some.Contains("GC allocation per frame not measured"));
        }

        [Test]
        public void AccumulatorReportsOverflowAndResets()
        {
            var acc = new BenchmarkRunAccumulator(10);
            for (int i = 0; i < 12; i++) acc.Add(20, 10, 10, 100, 0);
            Assert.That(acc.Overflowed, Is.True);
            Assert.That(acc.FrameCount, Is.EqualTo(10));
            acc.Reset();
            Assert.That(acc.FrameCount, Is.EqualTo(0));
            Assert.That(acc.Overflowed, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => new BenchmarkRunAccumulator(0));
        }

        [Test]
        public void JsonReportIsWellFormedAndInvariant()
        {
            var r = Evaluate("BM-01", Measure(22), Measure(22), Measure(22));
            string json = BenchmarkEvaluator.ToJson(r, new Dictionary<string, string> { ["device"] = "Mac \"Neo\"" });
            StringAssert.StartsWith("{\"format\":\"THB-BENCH v1\",\"scenario\":\"BM-01\",\"verdict\":\"Pass\"", json);
            StringAssert.Contains("\"device\":\"Mac \\\"Neo\\\"\"", json);
            StringAssert.Contains("\"avg_fps\":45.455", json);
            Assert.That(json.Split('{').Length, Is.EqualTo(json.Split('}').Length));
        }
    }
}
