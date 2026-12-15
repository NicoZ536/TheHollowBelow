using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    public class RenderPathEvaluationTests
    {
        static FrameStatistics Stats(double p95, int frames = 600)
        {
            var times = new List<double>(frames);
            // 94 % of frames at 0.9 × p95, the rest at p95 → percentile 95 = p95.
            for (int i = 0; i < frames; i++) times.Add(i < frames * 0.94 ? p95 * 0.9 : p95);
            return FrameStatistics.Compute(times);
        }

        static EvaluationCaseResult Result(EvaluationCase c, double costMs, int passes = 3, double jitter = 0.01, bool gpu = true)
        {
            var r = new EvaluationCaseResult { evaluationCase = c };
            for (int i = 0; i < passes; i++)
            {
                double v = costMs * (1 + (i - 1) * jitter);
                r.frame.Add(Stats(v + 2));
                r.gpu.Add(gpu ? Stats(v) : FrameStatistics.Empty);
            }
            return r;
        }

        /// <summary>Synthetic device: cost per case from the given functions.</summary>
        static List<EvaluationCaseResult> Simulate(System.Func<EvaluationCase, double> cost, int passes = 3, double jitter = 0.01)
        {
            var list = new List<EvaluationCaseResult>();
            foreach (var c in RenderPathEvaluation.Plan()) list.Add(Result(c, cost(c), passes, jitter));
            return list;
        }

        [Test]
        public void Plan_CoversPathsLightCountsAndUpscalers()
        {
            var plan = RenderPathEvaluation.Plan();
            Assert.AreEqual(3 * 2 + 2 * 2, plan.Count);
            var ids = new HashSet<string>();
            foreach (var c in plan) Assert.IsTrue(ids.Add(c.Id), "duplicate " + c.Id);
            foreach (var c in plan)
            {
                if (c.group == "path")
                {
                    Assert.AreEqual(1f, c.renderScale, "path cases are not mixed with upscaling");
                    CollectionAssert.Contains(RenderPathEvaluation.LightCounts, c.lightCount);
                }
                else
                {
                    Assert.AreEqual(RenderPathVariant.ForwardPlus, c.path);
                    Assert.Less(c.renderScale, 1f);
                }
            }
        }

        [Test]
        public void UpscalerScales_MatchNeoProfile()
        {
            var neo = BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);
            CollectionAssert.Contains(RenderPathEvaluation.UpscalerScales, neo.renderScale);
            CollectionAssert.Contains(RenderPathEvaluation.UpscalerScales, neo.minRenderScale);
        }

        [Test]
        public void NoResults_IsInconclusive_AndAdrSaysNotMeasured()
        {
            var empty = new List<EvaluationCaseResult>();
            var d = RenderPathEvaluation.Decide(empty);
            Assert.AreEqual(EvaluationVerdict.Inconclusive, d.pathVerdict);
            Assert.IsNull(d.neoUpscaler);
            Assert.IsNotEmpty(d.missing);
            string adr = RenderPathEvaluation.FormatAdrDraft(empty, d, null);
            StringAssert.Contains("nicht gemessen", adr);
            StringAssert.Contains("bleibt vorläufig", adr);
            StringAssert.DoesNotContain("(GPU)", adr, "no invented values");
        }

        [Test]
        public void DeferredMuchCheaperWithManyLights_Switches()
        {
            var results = Simulate(c => c.group == "path"
                ? (c.path == RenderPathVariant.ForwardPlus ? 10 + 0.5 * c.lightCount : 11 + 0.2 * c.lightCount)
                : 20);
            var d = RenderPathEvaluation.Decide(results);
            // 8L: F 14 vs D 12.6 (gain) · 16L: 18 vs 14.2 · 32L: 26 vs 17.4
            Assert.AreEqual(EvaluationVerdict.SwitchToDeferredPlus, d.pathVerdict, string.Join("\n", d.reasons));
        }

        [Test]
        public void DeferredSlowerWithFewLights_KeepsForward()
        {
            var results = Simulate(c => c.group == "path"
                ? (c.path == RenderPathVariant.ForwardPlus ? 6 + 0.5 * c.lightCount : 12 + 0.1 * c.lightCount)
                : 20);
            // 8L: F 10 vs D 12.8 (−28 %) although 32L: 22 vs 15.2 (+31 %)
            var d = RenderPathEvaluation.Decide(results);
            Assert.AreEqual(EvaluationVerdict.KeepForwardPlus, d.pathVerdict);
        }

        [Test]
        public void SmallDeferredGain_KeepsForward()
        {
            var results = Simulate(c => c.group == "path" ? (c.path == RenderPathVariant.ForwardPlus ? 20 : 19) : 20);
            Assert.AreEqual(EvaluationVerdict.KeepForwardPlus, RenderPathEvaluation.Decide(results).pathVerdict);
        }

        [Test]
        public void NoisyMeasurements_AreInconclusive()
        {
            var results = Simulate(c => 20, passes: 3, jitter: 0.2);
            var d = RenderPathEvaluation.Decide(results);
            Assert.AreEqual(EvaluationVerdict.Inconclusive, d.pathVerdict);
            Assert.IsNull(d.neoUpscaler);
            StringAssert.Contains("variation", string.Join("\n", d.missing));
        }

        [Test]
        public void SinglePass_IsNotEnough()
        {
            var results = Simulate(c => 20, passes: 1);
            Assert.AreEqual(EvaluationVerdict.Inconclusive, RenderPathEvaluation.Decide(results).pathVerdict);
        }

        [TestCase(0.5, UpscalerMode.Stp)]
        [TestCase(1.5, UpscalerMode.Fsr1)]
        public void Upscaler_PicksStpOnlyWhenCheapEnough(double stpExtraMs, UpscalerMode expected)
        {
            var results = Simulate(c => c.group == "upscaler" ? (c.upscaler == UpscalerMode.Stp ? 20 + stpExtraMs : 20) : 20);
            Assert.AreEqual(expected, RenderPathEvaluation.Decide(results).neoUpscaler);
        }

        [Test]
        public void WithoutGpuTiming_FrameTimeIsUsed_AndLabelled()
        {
            var results = new List<EvaluationCaseResult>();
            foreach (var c in RenderPathEvaluation.Plan()) results.Add(Result(c, 20, gpu: false));
            Assert.IsFalse(results[0].HasGpu);
            Assert.AreEqual(22, results[0].CostMs, 0.5, "frame p95 (cost + 2) used");
            string adr = RenderPathEvaluation.FormatAdrDraft(results, RenderPathEvaluation.Decide(results), "Test device");
            StringAssert.Contains("(Frame)", adr);
            StringAssert.Contains("Test device", adr);
            StringAssert.Contains("UniversalGBuffer", adr, "migration cost of Deferred+ is stated");
        }
    }
}
