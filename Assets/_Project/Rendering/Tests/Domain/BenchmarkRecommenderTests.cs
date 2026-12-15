using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    public class BenchmarkRecommenderTests
    {
        /// <summary>Synthetic uncapped run with a given GPU p95 work time (ms).</summary>
        static BenchmarkRunResult Run(GraphicsProfileId profile, double gpuMs, int index = 1, bool cold = false, double spikeEvery = 0, double memoryMB = 2000)
        {
            var frames = new List<double>();
            var gpu = new List<double>();
            for (int i = 0; i < 1800; i++)
            {
                double g = gpuMs * (0.95 + 0.05 * ((i * 7919) % 100) / 100.0);
                gpu.Add(g);
                frames.Add(spikeEvery > 0 && i % (int)spikeEvery == 0 ? g * 4 : g + 0.3);
            }
            return new BenchmarkRunResult
            {
                profile = profile,
                runIndex = index,
                coldRun = cold,
                gpuTimingAvailable = true,
                cpuTimingAvailable = true,
                frame = FrameStatistics.Compute(frames),
                gpu = FrameStatistics.Compute(gpu),
                cpu = FrameStatistics.Compute(new List<double> { 6, 6, 6, 6 }),
                peakAllocatedMemoryMB = memoryMB,
            };
        }

        static ProfileSummary Summ(GraphicsProfileId id, double fps, params BenchmarkRunResult[] runs)
        {
            return BenchmarkRecommender.Summarize(id, fps, runs, new RecommendationCriteria { memoryBudgetMB = 3500 });
        }

        [Test]
        public void MacBookNeo_GetsTheDedicatedProfile()
        {
            Assert.AreEqual(GraphicsProfileId.MacBookNeoOptimized, BenchmarkRecommender.CandidateOrder(HardwareClass.MacBookNeo)[0]);
            var neo = Summ(GraphicsProfileId.MacBookNeoOptimized, 30, Run(GraphicsProfileId.MacBookNeoOptimized, 22, 1), Run(GraphicsProfileId.MacBookNeoOptimized, 22.5, 2));
            Assert.IsTrue(neo.passed, string.Join("; ", neo.reasons));
            var rec = BenchmarkRecommender.Recommend(new[] { neo }, HardwareClass.MacBookNeo);
            Assert.AreEqual(GraphicsProfileId.MacBookNeoOptimized, rec.profile);
            Assert.IsTrue(rec.anyProfilePassed);
            StringAssert.Contains("thermal", string.Join(" ", rec.notes));
        }

        [Test]
        public void Pc_PicksBestPassingProfile_WithFallbacks()
        {
            var ultra = Summ(GraphicsProfileId.Ultra, 60, Run(GraphicsProfileId.Ultra, 19), Run(GraphicsProfileId.Ultra, 19.2, 2));
            var high = Summ(GraphicsProfileId.High, 60, Run(GraphicsProfileId.High, 12), Run(GraphicsProfileId.High, 12.1, 2));
            var medium = Summ(GraphicsProfileId.Medium, 60, Run(GraphicsProfileId.Medium, 9), Run(GraphicsProfileId.Medium, 9.1, 2));
            Assert.IsFalse(ultra.passed);
            Assert.IsTrue(high.passed);
            var rec = BenchmarkRecommender.Recommend(new[] { ultra, high, medium }, HardwareClass.PcMid);
            Assert.AreEqual(GraphicsProfileId.High, rec.profile);
            CollectionAssert.AreEqual(new[] { GraphicsProfileId.Medium, GraphicsProfileId.Low, GraphicsProfileId.MacBookNeoOptimized }, rec.fallbackOrder);
        }

        [Test]
        public void PassivelyCooledDevices_NeedMoreHeadroom()
        {
            // ~26.7 ms p95 of a 33.3 ms budget = 80 %: passes the 85 % active-cooling limit, fails the 75 % passive-cooling limit.
            var runs = new[] { Run(GraphicsProfileId.MacBookNeoOptimized, 26.8, 1), Run(GraphicsProfileId.MacBookNeoOptimized, 26.8, 2) };
            var active = BenchmarkRecommender.Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, runs, new RecommendationCriteria());
            var passive = BenchmarkRecommender.Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, runs, new RecommendationCriteria { passivelyCooled = true });
            Assert.IsTrue(active.passed, string.Join("; ", active.reasons));
            Assert.IsFalse(passive.passed);
        }

        [Test]
        public void UnstableRuns_TightenHeadroom()
        {
            var s = Summ(GraphicsProfileId.High, 60, Run(GraphicsProfileId.High, 10, 1), Run(GraphicsProfileId.High, 13.5, 2), Run(GraphicsProfileId.High, 13.6, 3));
            Assert.Greater(s.runVariation, 0.06);
            Assert.IsFalse(s.passed, string.Join("; ", s.reasons));
            StringAssert.Contains("variation", string.Join(" ", s.reasons));
        }

        [Test]
        public void ColdRunsAreExcluded_ButTheirHitchesReported()
        {
            var cold = Run(GraphicsProfileId.Medium, 30, 0, true);
            cold.suspectedShaderCompileHitches = 7;
            var s = Summ(GraphicsProfileId.Medium, 60, cold, Run(GraphicsProfileId.Medium, 9, 1), Run(GraphicsProfileId.Medium, 9, 2));
            Assert.AreEqual(2, s.runCount);
            Assert.IsTrue(s.passed, string.Join("; ", s.reasons));
            Assert.AreEqual(7, s.suspectedShaderCompileHitches);
        }

        [Test]
        public void Spikes_AndMemory_CanFailAProfile()
        {
            var spiky = Summ(GraphicsProfileId.Medium, 60, Run(GraphicsProfileId.Medium, 9, 1, false, 60));
            Assert.IsFalse(spiky.passed);
            StringAssert.Contains("spikes", string.Join(" ", spiky.reasons));

            var memory = Summ(GraphicsProfileId.Medium, 60, Run(GraphicsProfileId.Medium, 9, 1, false, 0, 5000));
            Assert.IsFalse(memory.passed);
            StringAssert.Contains("memory", string.Join(" ", memory.reasons));
        }

        [Test]
        public void NothingPasses_PicksClosestCandidate_WithLowConfidence()
        {
            var low = Summ(GraphicsProfileId.Low, 60, Run(GraphicsProfileId.Low, 20));
            var medium = Summ(GraphicsProfileId.Medium, 60, Run(GraphicsProfileId.Medium, 28));
            var rec = BenchmarkRecommender.Recommend(new[] { low, medium }, HardwareClass.PcLow);
            Assert.IsFalse(rec.anyProfilePassed);
            Assert.AreEqual(RecommendationConfidence.Low, rec.confidence);
            Assert.AreEqual(GraphicsProfileId.Low, rec.profile);
        }

        [Test]
        public void NoRuns_FailsGracefully()
        {
            var s = BenchmarkRecommender.Summarize(GraphicsProfileId.High, 60, new List<BenchmarkRunResult>(), new RecommendationCriteria());
            Assert.IsFalse(s.passed);
            string reason;
            Assert.IsFalse(BenchmarkRecommender.ValidationPassed(s, out reason));
            var rec = BenchmarkRecommender.Recommend(null, HardwareClass.Unknown);
            Assert.IsFalse(rec.anyProfilePassed);
        }

        [Test]
        public void MarkdownReport_ContainsTableAndRecommendation()
        {
            var high = Summ(GraphicsProfileId.High, 60, Run(GraphicsProfileId.High, 12));
            var rec = BenchmarkRecommender.Recommend(new[] { high }, HardwareClass.PcMid);
            var md = BenchmarkRecommender.FormatMarkdown(new HardwareInfo { deviceModel = "Test" }, new[] { high }, rec, "validation passed");
            StringAssert.Contains("| High | 60 |", md);
            StringAssert.Contains("Recommendation:** High", md);
        }

        [Test]
        public void Validation_WithoutGpuTiming_CountsMissedVBlanks()
        {
            const double slot = 1000.0 / 30.0;
            var good = new List<double>();
            var bad = new List<double>();
            for (int i = 0; i < 900; i++)
            {
                good.Add(i % 200 == 0 ? slot * 1.5 : slot);   // 0.5 % missed
                bad.Add(i % 20 == 0 ? slot * 1.5 : slot);     // 5 % missed
            }
            var criteria = new RecommendationCriteria { passivelyCooled = true };
            var goodRun = new BenchmarkRunResult { profile = GraphicsProfileId.MacBookNeoOptimized, frame = FrameStatistics.Compute(good, slot) };
            var badRun = new BenchmarkRunResult { profile = GraphicsProfileId.MacBookNeoOptimized, frame = FrameStatistics.Compute(bad, slot) };
            Assert.IsTrue(BenchmarkRecommender.SummarizeValidation(GraphicsProfileId.MacBookNeoOptimized, 30, goodRun, criteria).passed);
            var badSummary = BenchmarkRecommender.SummarizeValidation(GraphicsProfileId.MacBookNeoOptimized, 30, badRun, criteria);
            Assert.IsFalse(badSummary.passed);
            string reason;
            Assert.IsFalse(BenchmarkRecommender.ValidationPassed(badSummary, out reason));
            StringAssert.Contains("missed", reason);
        }

        [Test]
        public void Validation_WithGpuTiming_UsesRelaxedHeadroom()
        {
            // ≈81 % of budget: fails the 75 % measurement limit, passes the relaxed 82 % validation limit (passive cooling).
            var run = Run(GraphicsProfileId.MacBookNeoOptimized, 27.1);
            var criteria = new RecommendationCriteria { passivelyCooled = true };
            Assert.IsFalse(BenchmarkRecommender.Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, new[] { run }, criteria).passed);
            Assert.IsTrue(BenchmarkRecommender.SummarizeValidation(GraphicsProfileId.MacBookNeoOptimized, 30, run, criteria).passed);
        }

        [Test]
        public void ValidationPlan_OnMacBookNeo_ReducesFurtherAfterFailure()
        {
            var neo = Summ(GraphicsProfileId.MacBookNeoOptimized, 30, Run(GraphicsProfileId.MacBookNeoOptimized, 30));
            var rec = BenchmarkRecommender.Recommend(new[] { neo }, HardwareClass.MacBookNeo);
            var plan = BenchmarkRecommender.ValidationPlan(rec);
            Assert.GreaterOrEqual(plan.Count, 3, "baseline plus at least two further reduction steps");
            Assert.IsTrue(plan[0].IsBaseline);
            var ladder = new QualityLadder(BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized));
            int previous = -1;
            foreach (var c in plan)
            {
                Assert.AreEqual(GraphicsProfileId.MacBookNeoOptimized, c.profile);
                int level = c.IsBaseline ? ladder.BaselineLevel : c.ladderLevel;
                Assert.Greater(level, previous, "each candidate must be cheaper than the previous one");
                previous = level;
            }
            Assert.AreEqual(ladder.MaxLevel, plan[plan.Count - 1].ladderLevel, "ends at the lowest level");
            var cheapest = BenchmarkRecommender.SettingsFor(plan[1]);
            Assert.AreEqual(0.6f, cheapest.renderScale, 1e-4, "first reduction = minimum render scale");
            Assert.AreEqual(EffectQuality.Off, BenchmarkRecommender.SettingsFor(plan[plan.Count - 1]).ambientOcclusion);
        }

        [Test]
        public void ValidationPlan_OnPc_TriesFallbacksThenReducesCheapest()
        {
            var high = Summ(GraphicsProfileId.High, 60, Run(GraphicsProfileId.High, 12));
            var rec = BenchmarkRecommender.Recommend(new[] { high }, HardwareClass.PcMid);
            var plan = BenchmarkRecommender.ValidationPlan(rec);
            Assert.AreEqual(GraphicsProfileId.High, plan[0].profile);
            Assert.AreEqual(GraphicsProfileId.Medium, plan[1].profile);
            Assert.IsTrue(plan[plan.Count - 1].ladderLevel > 0, "plan ends with reduced levels of the last fallback");
        }

        // ------------------------------------------------------------- hardware

        [Test]
        public void Classifier_DetectsMacBookNeoByChipName()
        {
            var neo = new HardwareInfo { operatingSystem = "Mac OS X 26.1", processorType = "Apple A18 Pro", graphicsDeviceName = "Apple A18 Pro GPU", systemMemoryMB = 8192 };
            Assert.AreEqual(HardwareClass.MacBookNeo, HardwareClassifier.Classify(neo));
            Assert.IsTrue(HardwareClassifier.IsLikelyPassivelyCooled(neo));
            Assert.AreEqual(GraphicsProfileId.MacBookNeoOptimized, HardwareClassifier.DefaultProfile(HardwareClass.MacBookNeo));

            // An iPhone-class chip name on a non-Mac OS is not a MacBook Neo.
            var other = new HardwareInfo { operatingSystem = "iOS 26", processorType = "Apple A18 Pro", graphicsDeviceName = "Apple A18 Pro GPU" };
            Assert.AreNotEqual(HardwareClass.MacBookNeo, HardwareClassifier.Classify(other));
        }

        [TestCase("Apple M2", "MacBookAir10,1", HardwareClass.AppleSiliconBase)]
        [TestCase("Apple M3 Pro", "Mac15,6", HardwareClass.AppleSiliconHigh)]
        [TestCase("Apple M4 Max", "Mac16,5", HardwareClass.AppleSiliconHigh)]
        public void Classifier_AppleSilicon(string gpu, string model, HardwareClass expected)
        {
            var hw = new HardwareInfo { operatingSystem = "Mac OS X", graphicsDeviceName = gpu, processorType = gpu, deviceModel = model };
            Assert.AreEqual(expected, HardwareClassifier.Classify(hw));
        }

        [TestCase("Intel(R) UHD Graphics 770", 2048, HardwareClass.PcLow)]
        [TestCase("NVIDIA GeForce RTX 4060", 8188, HardwareClass.PcMid)]
        [TestCase("NVIDIA GeForce RTX 4080", 16376, HardwareClass.PcHigh)]
        [TestCase("AMD Radeon RX 6500 XT", 4080, HardwareClass.PcMid)]
        [TestCase("Unknown", 0, HardwareClass.Unknown)]
        public void Classifier_Pc(string gpu, int vram, HardwareClass expected)
        {
            var hw = new HardwareInfo { operatingSystem = "Windows 11", graphicsDeviceName = gpu, graphicsMemoryMB = vram };
            Assert.AreEqual(expected, HardwareClassifier.Classify(hw));
        }

        [Test]
        public void MemoryPlanner_ClampsTextureBudgetOnUnifiedMemory()
        {
            var neo = new HardwareInfo { operatingSystem = "Mac OS X", graphicsDeviceName = "Apple A18 Pro GPU", systemMemoryMB = 8192 };
            int max = MemoryBudgetPlanner.MaxTextureStreamingBudgetMB(neo);
            Assert.Less(max, 1200);
            Assert.Greater(max, 700);
            var ultra = MemoryBudgetPlanner.ClampToHardware(BuiltInProfiles.Create(GraphicsProfileId.Ultra), neo);
            Assert.AreEqual(max, ultra.textureStreamingBudgetMB);
            var neoProfile = MemoryBudgetPlanner.ClampToHardware(BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized), neo);
            Assert.AreEqual(768, neoProfile.textureStreamingBudgetMB, "Neo profile already fits the budget");
            Assert.AreEqual(3000, MemoryBudgetPlanner.GameMemoryBudgetMB(neo), "PERFORMANCE_REQUIREMENTS §5: 3.0 GB footprint on 8 GB");

            var pc = new HardwareInfo { operatingSystem = "Windows", graphicsDeviceName = "NVIDIA", graphicsMemoryMB = 8192, systemMemoryMB = 32768 };
            Assert.AreEqual(4096, MemoryBudgetPlanner.MaxTextureStreamingBudgetMB(pc));
        }
    }
}
