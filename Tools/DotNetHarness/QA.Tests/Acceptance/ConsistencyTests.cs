// QA consistency checks between shared contracts and QA tooling (Owner: qa-integration, Session 6).
using System.IO;
using System.Text.RegularExpressions;
using HollowBelow.Contracts.Performance;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class ConsistencyTests
    {
        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Tools", "qa"))) dir = dir.Parent;
            Assert.That(dir, Is.Not.Null, "repository root not found");
            return Path.Combine(dir.FullName, Path.Combine(parts));
        }

        private static double Threshold(string key)
        {
            string json = File.ReadAllText(RepoFile("Tools", "qa", "perf_thresholds.json"));
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*([0-9.]+)");
            Assert.That(m.Success, Is.True, key + " missing in perf_thresholds.json");
            return double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void AnalyzerFrameBudgetMatchesSharedContract()
        {
            Assert.That(Threshold("frame_budget_ms"), Is.EqualTo(FrameBudget.HardLimitMs).Within(0.05));
        }

        [TestCase("BM-01")]
        [TestCase("BM-02")]
        [TestCase("BM-03")]
        [TestCase("BM-04")]
        [TestCase("BM-05")]
        [TestCase("BM-06")]
        [TestCase("BM-07")]
        [TestCase("BM-08")]
        public void PythonAndCSharpBenchmarkCriteriaAgree(string id)
        {
            string json = File.ReadAllText(RepoFile("Tools", "qa", "perf_thresholds.json"));
            var block = Regex.Match(json, "\"" + id + "\"\\s*:\\s*\\{([^}]*)\\}");
            Assert.That(block.Success, Is.True, id + " missing in perf_thresholds.json");
            var c = HollowBelow.QA.Perf.BenchmarkCriteria.ForScenario(id);
            Assert.That(Value(block.Groups[1].Value, "min_avg_fps"), Is.EqualTo(c.MinAverageFps), "min_avg_fps");
            Assert.That(Value(block.Groups[1].Value, "warmup_s"), Is.EqualTo(c.WarmupSeconds), "warmup_s");
            double maxFrame = Regex.IsMatch(block.Groups[1].Value, "max_frame_ms") ? Value(block.Groups[1].Value, "max_frame_ms") : 0;
            Assert.That(maxFrame, Is.EqualTo(c.MaxFrameMs), "max_frame_ms");
            Assert.That(Threshold("max_p99_frame_ms"), Is.EqualTo(c.MaxP99Ms), "max_p99_frame_ms");
            Assert.That(Threshold("max_peak_reserved_mb"), Is.EqualTo(c.MaxPeakMemoryMb), "max_peak_reserved_mb");
            Assert.That(Threshold("max_avg_gc_alloc_bytes"), Is.EqualTo(c.MaxAvgGcAllocBytes), "max_avg_gc_alloc_bytes");
        }

        private static double Value(string block, string key)
        {
            var m = Regex.Match(block, "\"" + key + "\"\\s*:\\s*([0-9.]+)");
            Assert.That(m.Success, Is.True, key);
            return double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void SharedFrameStatisticsUsesTheContractBudgetByDefault()
        {
            Assert.That(HollowBelow.Core.Diagnostics.FrameTimeStatistics.DefaultBudgetMs, Is.EqualTo(FrameBudget.HardLimitMs).Within(0.05));
        }
    }
}
