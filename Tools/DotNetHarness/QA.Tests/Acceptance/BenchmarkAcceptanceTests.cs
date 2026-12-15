// QA acceptance tests for the automatic graphics optimisation (Owner: qa-integration, Session 6).
// Black-box requirements from the project brief, tested against HollowBelow.Rendering.Core:
//   - detect the device where reliably possible, analyse hardware, benchmark, recommend, validate
//   - never claim that 30 FPS is guaranteed; say honestly when no profile meets the target
//   - keep headroom on passively cooled devices (MacBook Neo) because a short run cannot see throttling
// Compiled only when the rendering core is present (THB_HAS_RENDERING_CORE, see QA.Tests.csproj).
#if THB_HAS_RENDERING_CORE
using System.Collections.Generic;
using System.Linq;
using HollowBelow.Rendering.Core;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class BenchmarkAcceptanceTests
    {
        private static HardwareInfo Neo() => new HardwareInfo
        {
            deviceModel = "MacBook Neo",
            processorType = "Apple A18 Pro",
            graphicsDeviceName = "Apple A18 Pro GPU",
            operatingSystem = "Mac OS X 26.1",
            systemMemoryMB = 8192,
            screenWidth = 2408,
            screenHeight = 1506,
            refreshRateHz = 60,
        };

        private static BenchmarkRunResult Run(GraphicsProfileId profile, double frameMs, int index = 1, bool cold = false,
            double jitter = 0.02, int frames = 1800)
        {
            var times = new List<double>(frames);
            for (int i = 0; i < frames; i++) times.Add(frameMs * (1 + jitter * ((i % 7) - 3) / 3.0));
            return new BenchmarkRunResult
            {
                profile = profile,
                runIndex = index,
                coldRun = cold,
                durationSeconds = times.Sum() / 1000.0,
                frame = FrameStatistics.Compute(times, 1000.0 / 30.0),
            };
        }

        private static ProfileSummary Summarize(GraphicsProfileId p, double targetFps, double frameMs, bool passive) =>
            BenchmarkRecommender.Summarize(p, targetFps, new[] { Run(p, frameMs, 1), Run(p, frameMs, 2), Run(p, frameMs, 3) },
                new RecommendationCriteria { passivelyCooled = passive });

        [Test]
        public void MacBookNeoIsDetectedAndTreatedAsPassivelyCooled()
        {
            Assert.That(HardwareClassifier.IsMacBookNeo(Neo()), Is.True);
            Assert.That(HardwareClassifier.IsLikelyPassivelyCooled(Neo()), Is.True);
        }

        [Test]
        public void UnknownHardwareIsNotMisdetectedAsMacBookNeo()
        {
            var pc = new HardwareInfo { processorType = "AMD Ryzen 5", graphicsDeviceName = "GeForce RTX 3060", operatingSystem = "Windows 11" };
            Assert.That(HardwareClassifier.IsMacBookNeo(pc), Is.False);
            var iphone = Neo();
            iphone.operatingSystem = "iOS 26";
            Assert.That(HardwareClassifier.IsMacBookNeo(iphone), Is.False, "same chip in a phone is not the reference laptop");
        }

        [Test]
        public void ExactlyThirtyFpsWithoutHeadroomIsNotAcceptedAsPassing()
        {
            // 33.3 ms per frame = exactly 30 FPS on average: no reserve for throttling or heavy scenes.
            var s = Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, 33.3, passive: true);
            Assert.That(s.passed, Is.False, string.Join("; ", s.reasons));
        }

        [Test]
        public void FortyFpsOnNeoPassesWithReserve()
        {
            var s = Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, 25.0, passive: true);
            Assert.That(s.passed, Is.True, string.Join("; ", s.reasons));
        }

        [Test]
        public void WhenNothingPassesTheRecommendationSaysSoHonestly()
        {
            var failing = Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, 45.0, passive: true);
            var rec = BenchmarkRecommender.Recommend(new[] { failing }, HardwareClassifier.Classify(Neo()));
            Assert.That(rec.anyProfilePassed, Is.False);
            Assert.That(rec.confidence, Is.EqualTo(RecommendationConfidence.Low));
            Assert.That(string.Join(" ", rec.notes), Does.Contain("No profile met"));
        }

        [Test]
        public void RecommendationTextNeverPromisesGuaranteedFrameRate()
        {
            var cases = new[]
            {
                Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, 20.0, passive: true),
                Summarize(GraphicsProfileId.MacBookNeoOptimized, 30, 45.0, passive: true),
            };
            foreach (var s in cases)
            {
                var rec = BenchmarkRecommender.Recommend(new[] { s }, HardwareClass.MacBookNeo);
                string text = string.Join(" ", rec.notes) + BenchmarkRecommender.FormatMarkdown(Neo(), new[] { s }, rec, null);
                Assert.That(text.ToLowerInvariant(), Does.Not.Contain("guarantee").And.Not.Contain("garantiert"));
                Assert.That(text, Does.Contain("thermal"), "short benchmark must state that thermal behaviour is not measured");
            }
        }

        [Test]
        public void EmptyOrMissingValidationNeverPasses()
        {
            Assert.That(BenchmarkRecommender.ValidationPassed(null, out _), Is.False);
            Assert.That(BenchmarkRecommender.ValidationPassed(new ProfileSummary(), out var reason), Is.False);
            Assert.That(reason, Does.Contain("no data"));
        }

        [Test]
        public void NoRunsMeansNoPass()
        {
            var s = BenchmarkRecommender.Summarize(GraphicsProfileId.Low, 60, new List<BenchmarkRunResult>(), new RecommendationCriteria());
            Assert.That(s.passed, Is.False);
            var rec = BenchmarkRecommender.Recommend(new[] { s }, HardwareClass.Unknown);
            Assert.That(rec.anyProfilePassed, Is.False);
        }

        [Test]
        public void ColdOnlyRunsAreFlagged()
        {
            var s = BenchmarkRecommender.Summarize(GraphicsProfileId.MacBookNeoOptimized, 30,
                new[] { Run(GraphicsProfileId.MacBookNeoOptimized, 20, cold: true) }, new RecommendationCriteria { passivelyCooled = true });
            Assert.That(string.Join(" ", s.reasons), Does.Contain("cold"));
        }

        [Test]
        public void PcFallsBackToCheaperProfilesInOrder()
        {
            var summaries = new[]
            {
                Summarize(GraphicsProfileId.Ultra, 60, 25.0, false),
                Summarize(GraphicsProfileId.High, 60, 19.0, false),
                Summarize(GraphicsProfileId.Medium, 60, 12.0, false),
            };
            var rec = BenchmarkRecommender.Recommend(summaries, HardwareClass.PcMid);
            Assert.That(rec.profile, Is.EqualTo(GraphicsProfileId.Medium));
            Assert.That(rec.anyProfilePassed, Is.True);
            Assert.That(rec.fallbackOrder, Does.Contain(GraphicsProfileId.Low));
        }

        [Test]
        public void SharedCoreStatisticsAndRenderingAgreeOnOnePercentLow()
        {
            var times = new List<double>();
            for (int i = 0; i < 250; i++) times.Add(i % 50 == 0 ? 80 : 20);
            var rendering = FrameStatistics.Compute(times, 1000.0 / 30.0);
            var shared = new HollowBelow.Core.Diagnostics.FrameTimeStatistics(times.Count);
            foreach (var t in times) shared.Add(t);
            var snap = shared.Summarize();
            Assert.That(snap.OnePercentLowFps, Is.EqualTo(rendering.OnePercentLowFps).Within(1e-9));
            Assert.That(snap.AverageFps, Is.EqualTo(rendering.AverageFps).Within(1e-9));
            Assert.That(snap.P95Ms, Is.EqualTo(rendering.P95Ms).Within(1e-9));
        }
    }
}
#endif
