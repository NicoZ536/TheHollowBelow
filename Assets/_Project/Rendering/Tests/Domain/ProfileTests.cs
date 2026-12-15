using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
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

            // VSync + 30-FPS lock on the 60 Hz panel (PERFORMANCE_REQUIREMENTS §2).
            Assert.AreEqual(30, neo.targetFrameRate);
            Assert.AreEqual(2, neo.vSyncCount);
            Assert.AreEqual(1000.0 / 30.0, neo.FrameBudgetMs, 1e-9);

            // Reduced, dynamic internal resolution inside the Medium-tier range 0.6–0.8.
            Assert.IsTrue(neo.dynamicResolution);
            Assert.AreEqual(0.6f, neo.minRenderScale);
            Assert.AreEqual(0.8f, neo.maxRenderScale);

            // Keeps the effects that define the look, which Low drops.
            Assert.Greater(neo.ambientOcclusion, low.ambientOcclusion);
            Assert.Greater(neo.volumetrics, low.volumetrics);
            Assert.IsTrue(neo.softShadows && !low.softShadows);
            Assert.IsTrue(neo.contactShadows && !low.contactShadows);

            // Respects the 3.0 GB process footprint (768 MB streaming budget).
            Assert.AreEqual(768, neo.textureStreamingBudgetMB);
        }

        [Test]
        public void MacBookNeo_DiffersFromPcMedium_InPacingAndContactShadows()
        {
            var neo = BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);
            var medium = BuiltInProfiles.Create(GraphicsProfileId.Medium);
            Assert.AreEqual(60, medium.targetFrameRate);
            Assert.IsFalse(medium.contactShadows);
            Assert.IsTrue(neo.contactShadows);
            CollectionAssert.IsSubsetOf(new[] { "targetFrameRate", "vSyncCount", "contactShadows" }, GraphicsSettingsData.Diff(neo, medium));
        }

        /// <summary>R-01 acceptance: tier values follow docs/PERFORMANCE_REQUIREMENTS.md §4.</summary>
        [TestCase(GraphicsProfileId.Low, 0.5f, 0.65f, UpscalerMode.Fsr1, AntiAliasingMode.Fxaa, false, 512, 1, false, EffectQuality.Off, 512, 0.7f, 8)]
        [TestCase(GraphicsProfileId.MacBookNeoOptimized, 0.6f, 0.8f, UpscalerMode.Fsr1, AntiAliasingMode.Smaa, false, 1024, 2, true, EffectQuality.Low, 768, 1f, 16)]
        [TestCase(GraphicsProfileId.Medium, 0.6f, 0.8f, UpscalerMode.Fsr1, AntiAliasingMode.Smaa, false, 1024, 2, true, EffectQuality.Low, 768, 1f, 16)]
        [TestCase(GraphicsProfileId.High, 0.8f, 1f, UpscalerMode.Stp, AntiAliasingMode.Smaa, false, 2048, 3, true, EffectQuality.Medium, 1228, 1.5f, 32)]
        [TestCase(GraphicsProfileId.Ultra, 1f, 1f, UpscalerMode.Stp, AntiAliasingMode.Smaa, true, 2048, 5, true, EffectQuality.High, 2048, 2f, 48)]
        public void TierValuesMatchPerformanceRequirements(GraphicsProfileId id, float minScale, float maxScale, UpscalerMode upscaler,
            AntiAliasingMode aa, bool hdr64, int heroShadow, int shadowedLights, bool soft, EffectQuality ssao, int streamingMB, float lodBias, int maxLights)
        {
            var s = BuiltInProfiles.Create(id);
            Assert.AreEqual(minScale, s.minRenderScale, "min render scale");
            Assert.AreEqual(maxScale, s.maxRenderScale, "max render scale");
            Assert.AreEqual(upscaler, s.upscaler, "upscaler");
            Assert.AreEqual(aa, s.antiAliasing, "anti-aliasing");
            Assert.AreEqual(hdr64, s.hdr64Bit, "HDR format");
            Assert.AreEqual(heroShadow, s.heroShadowResolution, "flashlight shadow");
            Assert.AreEqual(shadowedLights, s.maxShadowedAdditionalLights, "flashlight + further shadow lights");
            Assert.AreEqual(soft, s.softShadows, "soft shadows");
            Assert.AreEqual(ssao, s.ambientOcclusion, "SSAO");
            Assert.AreEqual(streamingMB, s.textureStreamingBudgetMB, "texture streaming");
            Assert.AreEqual(lodBias, s.lodBias, 1e-6, "LOD bias");
            Assert.AreEqual(maxLights, s.maxDynamicLights, "max realtime lights");
        }

        [Test]
        public void TierSmaaAndGrainFollowSpec()
        {
            Assert.AreEqual(EffectQuality.Low, BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized).smaaQuality);
            Assert.AreEqual(EffectQuality.High, BuiltInProfiles.Create(GraphicsProfileId.High).smaaQuality);
            Assert.IsFalse(BuiltInProfiles.Create(GraphicsProfileId.Low).filmGrain);
            Assert.IsTrue(BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized).filmGrain);
            Assert.AreEqual(0.5f, ParticleScale.For(BuiltInProfiles.Create(GraphicsProfileId.Low).particles));
            Assert.AreEqual(1f, ParticleScale.For(BuiltInProfiles.Create(GraphicsProfileId.Medium).particles));
            Assert.AreEqual(1.5f, ParticleScale.For(BuiltInProfiles.Create(GraphicsProfileId.Ultra).particles));
        }

        [Test]
        public void ProfileResolver_MapsTiersAndNeoHardware()
        {
            Assert.AreEqual(GraphicsProfileId.MacBookNeoOptimized, ProfileResolver.ForTier(ProfileResolver.TierMedium, HardwareClass.MacBookNeo));
            Assert.AreEqual(GraphicsProfileId.Medium, ProfileResolver.ForTier(ProfileResolver.TierMedium, HardwareClass.PcMid));
            Assert.AreEqual(GraphicsProfileId.Low, ProfileResolver.ForTier(ProfileResolver.TierLow, HardwareClass.MacBookNeo));
            Assert.AreEqual(GraphicsProfileId.Ultra, ProfileResolver.ForTier(ProfileResolver.TierUltra, HardwareClass.Unknown));
            Assert.AreEqual(GraphicsProfileId.Medium, ProfileResolver.ForTier(99, HardwareClass.Unknown));
            foreach (var id in BuiltInProfiles.All)
                Assert.AreEqual(id == GraphicsProfileId.MacBookNeoOptimized ? GraphicsProfileId.Medium : id,
                    ProfileResolver.ForTier(ProfileResolver.TierOf(id), HardwareClass.PcMid));
            Assert.AreEqual(ProfileResolver.TierMedium, ProfileResolver.DefaultTier(HardwareClass.MacBookNeo));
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
        public void Validator_AllowsSmaaWithStp_ButDropsMsaaWhenStpMayUpscale()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.High);
            s.antiAliasing = AntiAliasingMode.Smaa;
            s.msaaSamples = 4;
            var warnings = new List<string>();
            var fixedS = SettingsValidator.Sanitize(s, warnings);
            Assert.AreEqual(AntiAliasingMode.Smaa, fixedS.antiAliasing, "URP uses SMAA at native scale and forces TAA only while STP upscales");
            Assert.AreEqual(1, fixedS.msaaSamples);
            Assert.AreEqual(1, warnings.Count);

            var ultra = BuiltInProfiles.Create(GraphicsProfileId.Ultra);
            ultra.msaaSamples = 4; // native resolution, no dynamic scaling: STP never upscales -> MSAA allowed
            Assert.AreEqual(4, SettingsValidator.Sanitize(ultra).msaaSamples);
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
