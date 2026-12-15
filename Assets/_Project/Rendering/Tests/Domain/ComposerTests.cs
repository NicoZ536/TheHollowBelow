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
    }
}
