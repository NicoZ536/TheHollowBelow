using System;
using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    /// <summary>
    /// Closed-loop tests: a synthetic GPU cost model reacts to the settings the controller
    /// chooses, so convergence, hysteresis and anti-oscillation are tested end to end.
    /// </summary>
    public class AdaptiveControllerTests
    {
        /// <summary>Very rough GPU cost model (ms) – only relative behaviour matters.</summary>
        static double GpuCost(GraphicsSettingsData s, double sceneLoad)
        {
            double pixels = 18.0 * s.renderScale * s.renderScale;
            double vol = 1.2 * (int)s.volumetrics;
            double shadows = 1.5 * (s.mainLightShadowResolution / 2048.0) + 2.0 * (s.additionalShadowAtlasResolution / 4096.0)
                             + 0.04 * s.shadowDistance;
            double particles = 0.6 * (int)s.particles + (s.softParticles ? 0.3 : 0);
            double effects = 0.9 * (int)s.ambientOcclusion + (s.contactShadows ? 0.08 * s.contactShadowSteps : 0)
                             + (s.bloomHighQuality ? 0.4 : 0) + 0.5 * (int)s.softShadowQuality + 0.3 * s.maxShadowedAdditionalLights;
            // Factor 2 approximates a weak GPU: the tuned Neo profile lands near (not over) its budget at load 1.
            return 2.0 * (pixels + vol + shadows + particles + effects) * sceneLoad;
        }

        sealed class Sim
        {
            public readonly AdaptiveQualityController Controller;
            public double Time;
            public double Load = 1.0;
            public double CpuMs = 8.0;
            public bool ProvideGpu = true;
            public double Refresh = 1000.0 / 60.0;
            public bool VSync;
            readonly Random m_Random = new Random(1234);
            readonly double m_Budget;

            public Sim(GraphicsSettingsData profile, AdaptiveConfig config = null)
            {
                m_Budget = profile.FrameBudgetMs;
                Controller = new AdaptiveQualityController(new QualityLadder(profile), m_Budget, config);
            }

            public double LastGpu;

            public void Run(double seconds)
            {
                double end = Time + seconds;
                while (Time < end)
                {
                    double noise = 1.0 + (m_Random.NextDouble() - 0.5) * 0.06; // ±3 %
                    double gpu = GpuCost(Controller.CurrentSettings, Load) * noise;
                    LastGpu = gpu;
                    double frame = Math.Max(gpu, CpuMs);
                    if (VSync)
                        frame = Math.Ceiling(Math.Max(frame, m_Budget) / Refresh - 1e-6) * Refresh;
                    else
                        frame = Math.Max(frame, m_Budget); // frame cap
                    Time += frame / 1000.0;
                    Controller.AddSample(new FrameSample(Time, frame, CpuMs, ProvideGpu ? gpu : double.NaN));
                }
            }
        }

        static GraphicsSettingsData Neo() => BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);

        [Test]
        public void Ladder_StartsAtBaseline_AndDegradesInRequiredOrder()
        {
            var profile = Neo();
            var ladder = new QualityLadder(profile);
            Assert.AreEqual(profile, ladder.SettingsAt(ladder.BaselineLevel));
            Assert.AreEqual(profile.maxRenderScale, ladder.SettingsAt(0).renderScale, 1e-4);
            Assert.AreEqual(profile.minRenderScale, ladder.SettingsAt(ladder.MaxLevel).renderScale, 1e-4);

            var lastCategory = LadderCategory.Resolution;
            for (int i = ladder.BaselineLevel; i < ladder.Steps.Count; i++)
            {
                var c = ladder.Steps[i].Category;
                Assert.GreaterOrEqual((int)c, (int)lastCategory, "step " + i + " " + ladder.Steps[i]);
                lastCategory = c;
            }
            Assert.AreEqual(LadderCategory.Resolution, ladder.Steps[ladder.BaselineLevel].Category, "resolution must be reduced first");

            var bottom = ladder.SettingsAt(ladder.MaxLevel);
            Assert.AreEqual(EffectQuality.Off, bottom.volumetrics);
            Assert.AreEqual(EffectQuality.Off, bottom.ambientOcclusion);
            Assert.AreEqual(512, bottom.mainLightShadowResolution);
            Assert.AreEqual(1024, bottom.additionalShadowAtlasResolution);
            Assert.AreEqual(EffectQuality.Low, bottom.particles);
        }

        [Test]
        public void Ladder_EveryLevelIsValid_ForAllProfiles()
        {
            foreach (var pair in BuiltInProfiles.Enumerate())
            {
                var ladder = new QualityLadder(pair.Value);
                for (int i = 0; i <= ladder.MaxLevel; i++)
                {
                    var warnings = new List<string>();
                    SettingsValidator.Sanitize(ladder.SettingsAt(i), warnings);
                    Assert.IsEmpty(warnings, pair.Key + " level " + i + ": " + string.Join(", ", warnings));
                }
                Assert.Greater(ladder.MaxLevel, 3, pair.Key.ToString());
            }
        }

        [Test]
        public void Ladder_WithoutDynamicResolution_HasNoResolutionSteps()
        {
            var p = Neo();
            p.dynamicResolution = false;
            var ladder = new QualityLadder(p);
            Assert.AreEqual(0, ladder.BaselineLevel);
            foreach (var step in ladder.Steps)
                Assert.AreNotEqual(LadderCategory.Resolution, step.Category);
        }

        [Test]
        public void Overload_ConvergesBelowBudget_ResolutionFirst()
        {
            var sim = new Sim(Neo());
            sim.Load = 1.45;
            int baseline = sim.Controller.Level;
            var firstStepCategories = new List<LadderCategory>();
            sim.Controller.LevelChanged += (lvl, reason) =>
            {
                if (lvl > 0 && firstStepCategories.Count < 2) firstStepCategories.Add(sim.Controller.Ladder.Steps[lvl - 1].Category);
            };
            sim.Run(90);
            double budget = sim.Controller.BudgetMs;
            Assert.Greater(sim.Controller.Level, baseline);
            Assert.Less(sim.LastGpu, budget, "GPU time must end under budget: " + sim.Controller.LastDecision);
            Assert.AreEqual(LadderCategory.Resolution, firstStepCategories[0]);
        }

        [Test]
        public void SteadyLoad_DoesNotOscillate()
        {
            var sim = new Sim(Neo());
            sim.Load = 1.3;
            sim.Run(60);                     // converge
            int changesAfterConvergence = sim.Controller.ChangeCount;
            sim.Run(600);                    // ten minutes steady
            int extra = sim.Controller.ChangeCount - changesAfterConvergence;
            Assert.LessOrEqual(extra, 4, "too many level changes under steady load: " + extra);
        }

        [Test]
        public void Headroom_UpgradesBackTowardsBestLevel()
        {
            var sim = new Sim(Neo());
            sim.Load = 1.5;
            sim.Run(60);
            int degraded = sim.Controller.Level;
            Assert.Greater(degraded, sim.Controller.Ladder.BaselineLevel);
            sim.Load = 0.6;                  // e.g. player left a heavy area
            sim.Run(240);
            Assert.Less(sim.Controller.Level, degraded);
            Assert.Less(sim.LastGpu, sim.Controller.BudgetMs);
        }

        [Test]
        public void CpuBound_DoesNotSacrificeGpuQuality()
        {
            var sim = new Sim(Neo());
            sim.Load = 0.5;                  // GPU is idle
            sim.CpuMs = 45;                  // CPU far over the 33 ms budget
            int start = sim.Controller.Level;
            sim.Run(60);
            Assert.LessOrEqual(sim.Controller.Level, start);
            Assert.AreEqual(PerformanceBound.Cpu, sim.Controller.Bound);
        }

        [Test]
        public void Hitches_AreIgnored()
        {
            var profile = Neo();
            var c = new AdaptiveQualityController(new QualityLadder(profile), profile.FrameBudgetMs);
            int start = c.Level;
            double t = 0;
            for (int i = 0; i < 3000; i++)
            {
                bool hitch = i % 50 == 0;
                double frame = hitch ? 400 : 33.3;
                t += frame / 1000;
                c.AddSample(new FrameSample(t, frame, 10, hitch ? 390 : 20));
            }
            Assert.LessOrEqual(c.Level, start, c.LastDecision);
        }

        [Test]
        public void Disabled_ReturnsToBaselineAndIgnoresSamples()
        {
            var sim = new Sim(Neo());
            sim.Load = 1.6;
            sim.Run(30);
            Assert.AreNotEqual(sim.Controller.Ladder.BaselineLevel, sim.Controller.Level);
            sim.Controller.Enabled = false;
            Assert.AreEqual(sim.Controller.Ladder.BaselineLevel, sim.Controller.Level);
            int changes = sim.Controller.ChangeCount;
            sim.Run(30);
            Assert.AreEqual(changes, sim.Controller.ChangeCount);
            Assert.AreEqual(Neo(), sim.Controller.CurrentSettings);
        }

        [Test]
        public void LearnsStepSavings()
        {
            var sim = new Sim(Neo());
            sim.Load = 1.4;
            sim.Run(60);
            int learned = 0;
            for (int i = 0; i < sim.Controller.Ladder.Steps.Count; i++)
                if (!double.IsNaN(sim.Controller.LearnedSavingMs(i))) learned++;
            Assert.Greater(learned, 0);
        }

        [Test]
        public void WithoutGpuTiming_DegradesOnMissedVBlanks_AndProbesSlowly()
        {
            var sim = new Sim(Neo()) { ProvideGpu = false, VSync = true };
            sim.Load = 1.35;                     // misses the 33.3 ms vblank pair -> 50 ms frames
            sim.Run(90);
            Assert.IsFalse(sim.Controller.HasGpuTiming);
            Assert.Greater(sim.Controller.Level, sim.Controller.Ladder.BaselineLevel);
            Assert.Less(sim.LastGpu, sim.Controller.BudgetMs);
            int changes = sim.Controller.ChangeCount;
            sim.Run(300);
            // Probing is rate-limited (>= 20 s between attempts, with back-off).
            Assert.LessOrEqual(sim.Controller.ChangeCount - changes, 300 / 20 * 2);
        }

        [Test]
        public void TargetUnreachable_IsSignalled_AtLowestLevel_AndCleared()
        {
            var sim = new Sim(Neo());
            sim.Load = 4.0;                       // even the lowest level cannot hold 30 FPS
            bool? lastSignal = null;
            sim.Controller.TargetUnreachableChanged += (v, reason) => lastSignal = v;
            sim.Run(90);
            Assert.AreEqual(sim.Controller.Ladder.MaxLevel, sim.Controller.Level);
            Assert.IsTrue(sim.Controller.TargetUnreachable);
            StringAssert.Contains("lowest quality level", sim.Controller.TargetUnreachableReason);
            Assert.AreEqual(true, lastSignal);

            sim.Load = 0.5;
            sim.Run(5);
            Assert.IsFalse(sim.Controller.TargetUnreachable);
            Assert.AreEqual(string.Empty, sim.Controller.TargetUnreachableReason);
            Assert.AreEqual(false, lastSignal);
        }

        [Test]
        public void TargetUnreachable_IsSignalled_WhenCpuBound()
        {
            var sim = new Sim(Neo());
            sim.Load = 0.5;
            sim.CpuMs = 45;
            sim.Run(30);
            Assert.IsTrue(sim.Controller.TargetUnreachable);
            StringAssert.Contains("CPU-bound", sim.Controller.TargetUnreachableReason);
        }

        [Test]
        public void TargetReachable_NoSignal()
        {
            var sim = new Sim(Neo());
            sim.Load = 1.3;
            sim.Run(120);
            Assert.IsFalse(sim.Controller.TargetUnreachable);
        }

        [Test]
        public void BudgetFromProfile_IsUsed()
        {
            var high = BuiltInProfiles.Create(GraphicsProfileId.High);
            var c = new AdaptiveQualityController(new QualityLadder(high), high.FrameBudgetMs);
            Assert.AreEqual(1000.0 / 60.0, c.BudgetMs, 1e-9);
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Reset(new QualityLadder(high), 0));
        }
    }
}
