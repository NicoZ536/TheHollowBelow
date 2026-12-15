using System.Collections.Generic;
using HollowBelow.Rendering.Core;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    public class ProfileTests
    {
        [Test]
        public void EveryBuiltInProfile_IsAlreadyValid()
        {
            foreach (var pair in BuiltInProfiles.Enumerate())
            {
                var warnings = new List<string>();
                var sanitized = SettingsValidator.Sanitize(pair.Value, warnings);
                Assert.IsEmpty(warnings, pair.Key + " needed corrections: " + string.Join(", ", warnings));
                Assert.AreEqual(pair.Value, sanitized, pair.Key.ToString());
            }
        }

        [Test]
        public void CreateReturnsIndependentCopies()
        {
            var a = BuiltInProfiles.Create(GraphicsProfileId.High);
            var b = BuiltInProfiles.Create(GraphicsProfileId.High);
            a.shadowDistance = 1f;
            Assert.AreNotEqual(a.shadowDistance, b.shadowDistance);
        }

        [Test]
        public void CustomHasNoBuiltInDefinition()
        {
            Assert.Throws<System.ArgumentException>(() => BuiltInProfiles.Create(GraphicsProfileId.Custom));
        }

        [Test]
        public void MacBookNeo_IsAnIndependentProfile_NotACopyOfLow()
        {
            var neo = BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);
            var low = BuiltInProfiles.Create(GraphicsProfileId.Low);
            var diff = GraphicsSettingsData.Diff(neo, low);
            Assert.GreaterOrEqual(diff.Count, 15, "Neo differs from Low in: " + string.Join(", ", diff));

            // Locked 30 FPS on the 60 Hz panel.
            Assert.AreEqual(30, neo.targetFrameRate);
            Assert.AreEqual(2, neo.vSyncCount);
            Assert.AreEqual(1000.0 / 30.0, neo.FrameBudgetMs, 1e-9);

            // Temporal reconstruction from a reduced, dynamic internal resolution.
            Assert.AreEqual(UpscalerMode.Stp, neo.upscaler);
            Assert.IsTrue(neo.dynamicResolution);
            Assert.Less(neo.renderScale, 0.8f);
            Assert.GreaterOrEqual(neo.minRenderScale, 0.5f);

            // Keeps the effects that define the look, which Low drops.
            Assert.Greater(neo.ambientOcclusion, low.ambientOcclusion);
            Assert.Greater(neo.volumetrics, low.volumetrics);
            Assert.IsTrue(neo.softShadows && !low.softShadows);
            Assert.IsTrue(neo.contactShadows && !low.contactShadows);

            // Respects 8 GB unified memory.
            Assert.LessOrEqual(neo.textureStreamingBudgetMB, 1024);
        }

        [Test]
        public void QualityIncreasesMonotonicallyFromLowToUltra()
        {
            var order = new[] { GraphicsProfileId.Low, GraphicsProfileId.Medium, GraphicsProfileId.High, GraphicsProfileId.Ultra };
            for (int i = 1; i < order.Length; i++)
            {
                var lo = BuiltInProfiles.Create(order[i - 1]);
                var hi = BuiltInProfiles.Create(order[i]);
                string ctx = order[i - 1] + " -> " + order[i];
                Assert.GreaterOrEqual(hi.renderScale, lo.renderScale, ctx);
                Assert.GreaterOrEqual(hi.mainLightShadowResolution, lo.mainLightShadowResolution, ctx);
                Assert.GreaterOrEqual(hi.additionalShadowAtlasResolution, lo.additionalShadowAtlasResolution, ctx);
                Assert.Greater(hi.shadowDistance, lo.shadowDistance, ctx);
                Assert.GreaterOrEqual(hi.ambientOcclusion, lo.ambientOcclusion, ctx);
                Assert.GreaterOrEqual(hi.volumetrics, lo.volumetrics, ctx);
                Assert.GreaterOrEqual(hi.textureStreamingBudgetMB, lo.textureStreamingBudgetMB, ctx);
                Assert.GreaterOrEqual(hi.maxDynamicLights, lo.maxDynamicLights, ctx);
                Assert.Greater(BuiltInProfiles.QualityRank(order[i]), BuiltInProfiles.QualityRank(order[i - 1]));
            }
        }

        [Test]
        public void MotionBlurIsOptionalAndOffByDefault()
        {
            foreach (var pair in BuiltInProfiles.Enumerate())
                Assert.IsFalse(pair.Value.motionBlur, pair.Key.ToString());
        }

        [Test]
        public void Validator_ForcesTaaForStp_AndDropsMsaaWithTemporalAA()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.High);
            s.antiAliasing = AntiAliasingMode.Fxaa;
            s.msaaSamples = 4;
            var warnings = new List<string>();
            var fixedS = SettingsValidator.Sanitize(s, warnings);
            Assert.AreEqual(AntiAliasingMode.Taa, fixedS.antiAliasing);
            Assert.AreEqual(1, fixedS.msaaSamples);
            Assert.GreaterOrEqual(warnings.Count, 2);
        }

        [Test]
        public void Validator_AllowsMsaaWithoutTemporal()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.Medium);
            s.msaaSamples = 3;
            var fixedS = SettingsValidator.Sanitize(s);
            Assert.AreEqual(4, fixedS.msaaSamples);
        }

        [Test]
        public void Validator_SwapsInvertedRenderScaleRange_AndClampsScale()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.Medium);
            s.minRenderScale = 0.95f;
            s.maxRenderScale = 0.6f;
            s.renderScale = 1.5f;
            var fixedS = SettingsValidator.Sanitize(s);
            Assert.AreEqual(0.6f, fixedS.minRenderScale);
            Assert.AreEqual(0.95f, fixedS.maxRenderScale);
            Assert.AreEqual(0.95f, fixedS.renderScale);
        }

        [TestCase(100, 256)]
        [TestCase(700, 512)]
        [TestCase(800, 1024)]
        [TestCase(2048, 2048)]
        [TestCase(3000, 2048)]
        [TestCase(3100, 4096)]
        [TestCase(99999, 8192)]
        public void Validator_RoundsShadowResolutionToPowerOfTwo(int input, int expected)
        {
            Assert.AreEqual(expected, SettingsValidator.PowerOfTwo(input));
        }

        [Test]
        public void Validator_FixesNaNAndDependentFlags()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.Low);
            s.shadowDistance = float.NaN;
            s.hdr = false;
            s.hdr64Bit = true;
            s.gpuResidentDrawer = false;
            s.gpuOcclusionCulling = true;
            s.motionBlurQuality = EffectQuality.Off;
            var fixedS = SettingsValidator.Sanitize(s);
            Assert.AreEqual(5f, fixedS.shadowDistance);
            Assert.IsFalse(fixedS.hdr64Bit);
            Assert.IsFalse(fixedS.gpuOcclusionCulling);
            Assert.AreEqual(EffectQuality.Low, fixedS.motionBlurQuality);
        }

        [Test]
        public void EqualityAndDiffAreFieldBased()
        {
            var a = BuiltInProfiles.Create(GraphicsProfileId.Medium);
            var b = a.Clone();
            Assert.AreEqual(a, b);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            b.bloom = !b.bloom;
            Assert.AreNotEqual(a, b);
            CollectionAssert.AreEqual(new[] { "bloom" }, GraphicsSettingsData.Diff(a, b));
        }
    }
}
