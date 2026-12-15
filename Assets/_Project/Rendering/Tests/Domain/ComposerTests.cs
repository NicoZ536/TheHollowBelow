using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    public class ComposerTests
    {
        static GraphicsSettingsData Neo() => BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);

        [Test]
        public void Defaults_KeepProfile_InclNeo30FpsLock()
        {
            var s = GraphicsSettingsComposer.Compose(Neo(), UserGraphicsOptions.Defaults);
            Assert.AreEqual(30, s.targetFrameRate);
            Assert.AreEqual(2, s.vSyncCount);
            Assert.AreEqual(1000.0 / 30.0, s.FrameBudgetMs, 1e-9);
            Assert.AreEqual(Neo(), s);
        }

        [Test]
        public void Neo30Fps_On120HzPanel_UsesFourRefreshes()
        {
            var o = UserGraphicsOptions.Defaults;
            o.refreshRateHz = 120;
            Assert.AreEqual(4, GraphicsSettingsComposer.Compose(Neo(), o).vSyncCount);
        }

        [Test]
        public void FortyFpsCap_On60Hz_UsesFrameLimiter()
        {
            var o = UserGraphicsOptions.Defaults;
            o.hasFrameRateCap = true;
            o.frameRateCap = 40;
            var s = GraphicsSettingsComposer.Compose(Neo(), o);
            Assert.AreEqual(0, s.vSyncCount);
            Assert.AreEqual(40, s.targetFrameRate);
            Assert.AreEqual(25.0, s.FrameBudgetMs, 1e-9);
        }

        [Test]
        public void Unlimited_KeepsProfileBudget()
        {
            var o = UserGraphicsOptions.Defaults;
            o.hasFrameRateCap = true;
            o.frameRateCap = 0;
            o.hasVSync = true;
            o.vSync = false;
            var s = GraphicsSettingsComposer.Compose(Neo(), o);
            Assert.AreEqual(0, s.targetFrameRate);
            Assert.AreEqual(0, s.vSyncCount);
            Assert.AreEqual(1000.0 / 30.0, s.FrameBudgetMs, 1e-9, "adaptive budget stays at the profile target");
        }

        [Test]
        public void ManualRenderScale_OnlyWithoutAutoQuality()
        {
            var o = UserGraphicsOptions.Defaults;
            o.hasManualRenderScale = true;
            o.manualRenderScale = 0.9f;
            Assert.AreEqual(Neo().renderScale, GraphicsSettingsComposer.Compose(Neo(), o).renderScale, "auto on: profile scale");
            o.autoQuality = false;
            var s = GraphicsSettingsComposer.Compose(Neo(), o);
            Assert.AreEqual(0.9f, s.renderScale);
            Assert.IsFalse(s.dynamicResolution);
            o.manualRenderScale = 0.2f;
            Assert.AreEqual(0.5f, GraphicsSettingsComposer.Compose(Neo(), o).renderScale);
        }

        [Test]
        public void Upscaler_FilmGrain_Brightness_ReduceMotion()
        {
            var o = UserGraphicsOptions.Defaults;
            o.hasUpscaler = true;
            o.upscaler = 2;
            o.filmGrain = false;
            o.brightness = 1.3f;
            o.reduceMotion = true;
            var p = Neo();
            p.motionBlur = true;
            var s = GraphicsSettingsComposer.Compose(p, o);
            Assert.AreEqual(UpscalerMode.Stp, s.upscaler);
            Assert.IsFalse(s.filmGrain);
            Assert.AreEqual(1.3f, s.brightness);
            Assert.IsFalse(s.motionBlur);
        }

        [Test]
        public void MotionBlur_IsOptIn_AndForcedOffByReduceMotion()
        {
            var o = UserGraphicsOptions.Defaults;
            Assert.IsFalse(GraphicsSettingsComposer.Compose(Neo(), o).motionBlur, "off by default");
            o.motionBlur = true;
            Assert.IsTrue(GraphicsSettingsComposer.Compose(Neo(), o).motionBlur);
            o.reduceMotion = true;
            Assert.IsFalse(GraphicsSettingsComposer.Compose(Neo(), o).motionBlur);
        }

        [Test]
        public void Custom_Disabled_IgnoresPerFeatureValues()
        {
            var o = UserGraphicsOptions.Defaults;
            o.ssao = 3;
            o.volumetrics = 0;
            Assert.AreEqual(Neo(), GraphicsSettingsComposer.Compose(Neo(), o));
        }

        [Test]
        public void Custom_OverridesFeatures_ShadowsAsTierBlock()
        {
            var o = UserGraphicsOptions.Defaults;
            o.customEnabled = true;
            o.shadowQuality = 3;
            o.ssao = 0;
            o.volumetrics = 3;
            o.contactShadows = false;
            o.textureQuality = 0;
            o.particles = 2;
            var s = GraphicsSettingsComposer.Compose(Neo(), o);
            var ultra = BuiltInProfiles.Create(GraphicsProfileId.Ultra);
            Assert.AreEqual(ultra.heroShadowResolution, s.heroShadowResolution);
            Assert.AreEqual(ultra.maxShadowedAdditionalLights, s.maxShadowedAdditionalLights);
            Assert.AreEqual(ultra.shadowDistance, s.shadowDistance);
            Assert.AreEqual(ultra.softShadowQuality, s.softShadowQuality);
            Assert.AreEqual(3, GraphicsSettingsComposer.CustomShadowTier(o));
            Assert.AreEqual(EffectQuality.Off, s.ambientOcclusion);
            Assert.AreEqual(EffectQuality.High, s.volumetrics);
            Assert.IsFalse(s.contactShadows);
            Assert.AreEqual(1, s.textureMipmapLimit);
            Assert.AreEqual(512, s.textureStreamingBudgetMB);
            Assert.AreEqual(1.5f, ParticleScale.For(s.particles));
            // Untouched by Custom: pacing and resolution come from the tier profile.
            Assert.AreEqual(30, s.targetFrameRate);
            Assert.AreEqual(Neo().renderScale, s.renderScale);
        }

        [Test]
        public void Custom_ClampsOutOfRangeValues_AndStaysValid()
        {
            var o = UserGraphicsOptions.Defaults;
            o.customEnabled = true;
            o.shadowQuality = 9;
            o.ssao = -4;
            o.volumetrics = 17;
            o.textureQuality = 5;
            o.particles = -1;
            var warnings = new System.Collections.Generic.List<string>();
            var s = GraphicsSettingsComposer.Compose(Neo(), o);
            SettingsValidator.Sanitize(s, warnings);
            Assert.IsEmpty(warnings, string.Join(", ", warnings));
            Assert.AreEqual(EffectQuality.Off, s.ambientOcclusion);
            Assert.AreEqual(EffectQuality.High, s.volumetrics);
            Assert.AreEqual(EffectQuality.Low, s.particles);
            Assert.AreEqual(3, GraphicsSettingsComposer.CustomShadowTier(o));
        }

        [Test]
        public void CustomSettings_BuildAValidLadder()
        {
            var o = UserGraphicsOptions.Defaults;
            o.customEnabled = true;
            o.shadowQuality = 0;
            o.ssao = 3;
            var ladder = new QualityLadder(GraphicsSettingsComposer.Compose(Neo(), o));
            for (int i = 0; i <= ladder.MaxLevel; i++)
            {
                var w = new System.Collections.Generic.List<string>();
                SettingsValidator.Sanitize(ladder.SettingsAt(i), w);
                Assert.IsEmpty(w, "level " + i + ": " + string.Join(", ", w));
            }
        }

        [Test]
        public void CalibrationFingerprint_ChangesWithGpuOrDisplay()
        {
            var hw = new HardwareInfo { graphicsDeviceName = "Apple A18 Pro GPU", graphicsDeviceType = "Metal", systemMemoryMB = 8192, screenWidth = 2408, screenHeight = 1506 };
            string fp = HardwareFingerprint.Of(hw);
            Assert.IsTrue(HardwareFingerprint.NeedsCalibration("", hw));
            Assert.IsFalse(HardwareFingerprint.NeedsCalibration(fp, hw));
            hw.screenWidth = 3024;
            Assert.IsTrue(HardwareFingerprint.NeedsCalibration(fp, hw));
        }
    }
}
