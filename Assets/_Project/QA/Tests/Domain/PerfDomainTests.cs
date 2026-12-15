// Tests for HollowBelow.QA.Perf (PerfLogWriter, SoakPlan, SoakSession) and a QA guard on the shared
// HollowBelow.Core.Diagnostics.FrameTimeStatistics definitions (must match Tools/qa/perf_analyze.py, ADR-028).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowBelow.Core.Diagnostics;
using HollowBelow.QA.Perf;
using NUnit.Framework;

namespace HollowBelow.QA.Tests
{
    public class SharedFrameStatisticsGuardTests
    {
        [Test]
        public void EmptySnapshotIsEmpty()
        {
            Assert.That(new FrameTimeStatistics(10).Summarize().IsEmpty, Is.True);
        }

        [Test]
        public void AverageAndOnePercentLowMatchPythonDefinition()
        {
            var s = new FrameTimeStatistics(100);
            for (int i = 0; i < 99; i++) s.Add(10);
            s.Add(100);
            var snap = s.Summarize();
            Assert.That(snap.AverageFps, Is.EqualTo(1000.0 * 100 / 1090).Within(1e-9));
            Assert.That(snap.OnePercentLowFps, Is.EqualTo(10.0).Within(1e-9));
            Assert.That(snap.MaxMs, Is.EqualTo(100));
            Assert.That(snap.PercentOverBudget, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void RingBufferKeepsOnlyLatestFrames()
        {
            var s = new FrameTimeStatistics(3);
            s.Add(100); s.Add(10); s.Add(10); s.Add(10);
            Assert.That(s.Count, Is.EqualTo(3));
            Assert.That(s.Summarize().MaxMs, Is.EqualTo(10));
            Assert.That(s.Summarize().AverageFps, Is.EqualTo(100).Within(1e-9));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(0.0)]
        [TestCase(-5.0)]
        public void InvalidSamplesAreRejectedAndCounted(double value)
        {
            var s = new FrameTimeStatistics(4);
            Assert.That(s.Add(value), Is.False);
            Assert.That(s.RejectedSamples, Is.EqualTo(1));
            Assert.That(s.Count, Is.EqualTo(0));
        }

        [Test]
        public void PercentileInterpolates()
        {
            Assert.That(FrameTimeStatistics.Percentile(new double[] { 10, 20, 30, 40 }, 4, 50), Is.EqualTo(25));
            Assert.That(double.IsNaN(FrameTimeStatistics.Percentile(Array.Empty<double>(), 0, 50)), Is.True);
        }

        [Test]
        public void ConstructorValidatesArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameTimeStatistics(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameTimeStatistics(10, 0));
        }
    }

    public class PerfLogWriterTests
    {
        private static (PerfLogWriter writer, StringWriter text) Create()
        {
            var text = new StringWriter();
            return (new PerfLogWriter(text, ownsWriter: false), text);
        }

        [Test]
        public void WritesHeaderMetadataAndRowsInInvariantCulture()
        {
            var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            try
            {
                var (w, text) = Create();
                w.WriteHeader(new Dictionary<string, string> { ["device"] = "MacBook Neo, A18 Pro", ["scenario"] = "A" });
                var s = PerfSample.Create(1.5, 22.25);
                s.ReservedMb = 1234.5;
                s.Scene = "Corridor";
                w.Mark("load_end:Corridor");
                w.Write(s);
                var lines = text.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
                Assert.That(lines[0], Is.EqualTo("# THB-PERF v1"));
                Assert.That(lines[1], Is.EqualTo("# device=MacBook Neo  A18 Pro"));
                Assert.That(lines[3], Is.EqualTo(PerfLogWriter.Header));
                Assert.That(lines[4], Is.EqualTo("1.5000,22.250,,,,1234.50,,,Corridor,load_end:Corridor"));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Test]
        public void MultipleMarkersAreJoinedAndSanitized()
        {
            var (w, text) = Create();
            w.WriteHeader(null);
            w.Mark("error:Null, ref\nline");
            w.Mark("a|b");
            w.Write(PerfSample.Create(1, 16));
            StringAssert.EndsWith("error:Null  ref line|a/b" + Environment.NewLine, text.ToString());
            Assert.That(w.HasPendingMarkers, Is.False);
        }

        [Test]
        public void RejectsSamplesGoingBackInTimeOrInvalid()
        {
            var (w, _) = Create();
            w.WriteHeader(null);
            Assert.That(w.Write(PerfSample.Create(2, 16)), Is.True);
            Assert.That(w.Write(PerfSample.Create(1, 16)), Is.False);
            Assert.That(w.Write(PerfSample.Create(3, 0)), Is.False);
            Assert.That(w.Write(PerfSample.Create(double.NaN, 16)), Is.False);
            Assert.That(w.DroppedSamples, Is.EqualTo(3));
            Assert.That(w.RowsWritten, Is.EqualTo(1));
        }

        [Test]
        public void MisuseThrows()
        {
            var (w, _) = Create();
            Assert.Throws<InvalidOperationException>(() => w.Write(PerfSample.Create(1, 16)));
            w.WriteHeader(null);
            Assert.Throws<InvalidOperationException>(() => w.WriteHeader(null));
            w.Dispose();
            Assert.Throws<ObjectDisposedException>(() => w.Mark("x"));
        }
    }

    public class SoakPlanTests
    {
        [TestCase(10, 10)]
        [TestCase(20, 20)]
        [TestCase(30, 30)]
        public void OfficialTiersAreRecognised(double minutes, int tier)
        {
            Assert.That(new SoakPlan(minutes, new[] { "A" }).OfficialTier, Is.EqualTo(tier));
        }

        [TestCase(3)]
        [TestCase(9.5)]
        [TestCase(45)]
        public void OtherDurationsAreNeverATier(double minutes)
        {
            Assert.That(new SoakPlan(minutes, new[] { "A" }).OfficialTier, Is.Null);
        }

        [Test]
        public void InvalidPlansThrow()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SoakPlan(0, new[] { "A" }));
            Assert.Throws<ArgumentException>(() => new SoakPlan(10, Array.Empty<string>()));
            Assert.Throws<ArgumentException>(() => new SoakPlan(10, new[] { "A", " " }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SoakPlan(10, new[] { "A" }, segmentSeconds: 1));
        }

        [Test]
        public void ScenariosRotate()
        {
            var plan = new SoakPlan(10, new[] { "A", "B", "C" });
            Assert.That(Enumerable.Range(0, 5).Select(plan.ScenarioForSegment), Is.EqualTo(new[] { "A", "B", "C", "A", "B" }));
        }
    }

    public class SoakSessionTests
    {
        private sealed class FakeDriver : ISoakDriver
        {
            public readonly List<string> Requests = new List<string>();
            public Exception Throw;
            public void RequestLoad(string scenarioId)
            {
                if (Throw != null) throw Throw;
                Requests.Add(scenarioId);
            }
        }

        private readonly List<string> _marks = new List<string>();
        private FakeDriver _driver;

        private SoakSession Create(double minutes, double segment = 60, double timeout = 30, params string[] scenarios)
        {
            _driver = new FakeDriver();
            _marks.Clear();
            return new SoakSession(new SoakPlan(minutes, scenarios.Length == 0 ? new[] { "A", "B" } : scenarios, segment, timeout),
                _driver, _marks.Add);
        }

        [Test]
        public void FullRunRotatesScenariosAndCompletesAfterDuration()
        {
            var s = Create(10, segment: 120);
            s.Start(0);
            Assert.That(s.State, Is.EqualTo(SoakState.Loading));
            double t = 0;
            while (!s.IsFinished && t < 1000)
            {
                t += 0.5;
                s.Tick(t);
                if (s.State == SoakState.Loading && _driver.Requests.Count > s.CompletedLoads)
                    s.NotifyLoadCompleted(t, _driver.Requests[_driver.Requests.Count - 1], true);
            }
            Assert.That(s.State, Is.EqualTo(SoakState.Completed));
            Assert.That(t, Is.EqualTo(600).Within(1));
            Assert.That(_driver.Requests.Take(4), Is.EqualTo(new[] { "A", "B", "A", "B" }));
            Assert.That(_marks.First(), Is.EqualTo("soak_begin:tier=10:minutes=10"));
            Assert.That(_marks.Last(), Is.EqualTo("soak_end"));
            Assert.That(_marks.Count(m => m.StartsWith("load_begin")), Is.EqualTo(_marks.Count(m => m.StartsWith("load_end"))));
            Assert.That(_marks.Any(m => m.StartsWith("error")), Is.False);
        }

        [Test]
        public void CustomDurationIsMarkedAsCustom()
        {
            var s = Create(2);
            s.Start(0);
            Assert.That(_marks[0], Is.EqualTo("soak_begin:tier=custom:minutes=2"));
        }

        [Test]
        public void FailedLoadAbortsWithErrorMarker()
        {
            var s = Create(10);
            s.Start(0);
            s.NotifyLoadCompleted(1, "A", false, "scene not in build settings");
            Assert.That(s.State, Is.EqualTo(SoakState.Aborted));
            Assert.That(_marks, Has.Some.StartsWith("error:load_failed:A"));
            Assert.That(_marks, Has.Some.EqualTo("load_end:A"));
        }

        [Test]
        public void LoadTimeoutAbortsAndClosesLoadInterval()
        {
            var s = Create(10, timeout: 5);
            s.Start(0);
            s.Tick(6);
            Assert.That(s.State, Is.EqualTo(SoakState.Aborted));
            Assert.That(_marks, Has.Some.EqualTo("error:load_timeout:A"));
            Assert.That(_marks, Has.Some.EqualTo("load_end:A"));
        }

        [Test]
        public void DriverExceptionIsReportedAsFailedLoad()
        {
            _driver = null;
            var s = Create(10);
            _driver.Throw = new InvalidOperationException("boom");
            s.Start(0);
            Assert.That(s.State, Is.EqualTo(SoakState.Aborted));
            Assert.That(_marks, Has.Some.Contains("InvalidOperationException: boom"));
        }

        [Test]
        public void UnexpectedCompletionIsAnErrorButDoesNotChangeState()
        {
            var s = Create(10);
            s.Start(0);
            s.NotifyLoadCompleted(1, "B", true);
            Assert.That(s.State, Is.EqualTo(SoakState.Loading));
            Assert.That(_marks, Has.Some.EqualTo("error:unexpected_load_completion:B"));
        }

        [Test]
        public void EndingDuringLoadIsRecordedAsError()
        {
            var s = Create(1, segment: 30, timeout: 100);
            s.Start(0);
            s.NotifyLoadCompleted(1, "A", true);
            s.Tick(40); // starts loading B
            s.Tick(61);
            Assert.That(s.State, Is.EqualTo(SoakState.Completed));
            Assert.That(_marks, Has.Some.EqualTo("error:soak_ended_during_load:B"));
        }

        [Test]
        public void AbortAfterCompletionIsIgnoredAndStartTwiceThrows()
        {
            var s = Create(1);
            s.Start(0);
            Assert.Throws<InvalidOperationException>(() => s.Start(1));
            s.NotifyLoadCompleted(1, "A", true);
            s.Tick(100);
            s.Abort(101, "late");
            Assert.That(s.State, Is.EqualTo(SoakState.Completed));
        }
    }

    /// <summary>Cross-check: the C# writer output must be accepted by the Python analyzer (run in CI by qa-static).</summary>
    public class PerfLogRoundTripFixture
    {
        [Test]
        public void WritesSampleLogForPythonCrossCheck()
        {
            string dir = Environment.GetEnvironmentVariable("THB_QA_ARTIFACTS");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("THB_QA_ARTIFACTS not set; cross-check runs in CI");
            Directory.CreateDirectory(dir);
            using var w = new PerfLogWriter(new StreamWriter(Path.Combine(dir, "csharp_roundtrip.csv")));
            w.WriteHeader(new Dictionary<string, string> { ["scenario"] = "roundtrip", ["expected_avg_fps"] = "40" });
            double t = 0;
            for (int i = 0; i < 4000; i++)
            {
                if (i == 2000) w.Mark("load_begin:Lab");
                double ms = i == 2001 ? 3000 : 25;
                if (i == 2001) w.Mark("load_end:Lab");
                t += ms / 1000.0;
                var s = PerfSample.Create(t, ms);
                s.ReservedMb = 1500;
                s.Scene = "Bench";
                w.Write(s);
            }
        }
    }
}
