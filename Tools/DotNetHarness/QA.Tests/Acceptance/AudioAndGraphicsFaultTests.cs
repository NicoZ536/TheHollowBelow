// QA fault-case tests for audio cues and graphics options (Owner: qa-integration).
// Black-box against HollowBelow.Audio.Domain and HollowBelow.Rendering.Domain.
#if THB_HAS_RENDERING_CORE
using System.Collections.Generic;
using System.Linq;
using HollowBelow.Audio.Domain;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class AudioCueFaultTests
    {
        private static string Header => string.Join("\t", CueManifest.Header);

        private static string Row(string id, string variants = "1", string min = "1", string max = "20", string vol = "-6") =>
            string.Join("\t", id, "SFX/World", "3D", "no", variants, min, max, vol, "128", "qa", "qa", "missing");

        [Test]
        public void CueWithoutAnyClip_SelectorReturnsNoVariantInsteadOfThrowing()
        {
            var selector = new VariationSelector(0, default, 2, new SystemRandomSource(1));
            for (int i = 0; i < 5; i++) Assert.That(selector.Next(), Is.EqualTo(-1), "missing clip must be skippable");
        }

        [Test]
        public void SingleClip_IsAlwaysPlayableDespiteNoRepeatRule()
        {
            var selector = new VariationSelector(1, default, 3, new SystemRandomSource(1));
            for (int i = 0; i < 5; i++) Assert.That(selector.Next(), Is.EqualTo(0));
        }

        [Test]
        public void MalformedManifestRows_AreReportedAndSkipped_ValidRowsSurvive()
        {
            var errors = new List<string>();
            string text = string.Join("\n",
                Header,
                Row("sfx.qa_ok"),
                Row("sfx.qa_no_variants", variants: "0"),
                Row("sfx.qa_loud", vol: "6"),
                "sfx.qa_short\tsfx",
                Row("sfx.qa_ok"));
            Dictionary<string, CueManifestEntry> cues = null;
            Assert.DoesNotThrow(() => cues = CueManifest.Parse(text, errors));
            Assert.That(cues.Keys, Is.EquivalentTo(new[] { "sfx.qa_ok" }));
            Assert.That(errors.Count, Is.EqualTo(4), string.Join("\n", errors));
        }

        [TestCase("NaN", "20", "-6")]
        [TestCase("1", "Infinity", "-6")]
        [TestCase("1", "20", "NaN")]
        public void NonFiniteNumbersInManifest_AreRejected(string min, string max, string vol)
        {
            var errors = new List<string>();
            var cues = CueManifest.Parse(Header + "\n" + Row("sfx.qa_nan", min: min, max: max, vol: vol), errors);
            Assert.That(cues, Is.Empty, "a cue with non-finite distance/volume must not reach the mixer");
            Assert.That(errors, Is.Not.Empty);
        }

        [Test]
        public void NullManifest_IsEmptyNotAnException()
        {
            Assert.That(CueManifest.Parse(null, new List<string>()), Is.Empty);
        }
    }

    public class GraphicsOptionsFaultTests
    {
        [Test]
        public void OutOfRangeOptions_AreClampedAndReported()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);
            s.renderScale = 7f;
            s.brightness = 9f;
            s.vSyncCount = 12;
            var warnings = new List<string>();
            var clean = SettingsValidator.Sanitize(s, warnings);
            Assert.That(clean.renderScale, Is.InRange(SettingsValidator.MinRenderScale, SettingsValidator.MaxRenderScale));
            Assert.That(clean.brightness, Is.InRange(0.5f, 1.5f));
            Assert.That(clean.vSyncCount, Is.InRange(0, 4));
            Assert.That(warnings, Is.Not.Empty, "every correction must be reported");
            Assert.That(s.renderScale, Is.EqualTo(7f), "Sanitize returns a copy and leaves the input untouched");
        }

        [Test]
        public void NonFiniteOptions_AreReplacedByFiniteValues()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.Medium);
            s.renderScale = float.NaN;
            s.brightness = float.PositiveInfinity;
            var clean = SettingsValidator.Sanitize(s, new List<string>());
            Assert.That(float.IsNaN(clean.renderScale) || float.IsInfinity(clean.renderScale), Is.False, "NaN render scale reaches the GPU");
            Assert.That(float.IsNaN(clean.brightness) || float.IsInfinity(clean.brightness), Is.False);
        }

        [Test]
        public void SanitizeIsIdempotent()
        {
            foreach (var id in BuiltInProfiles.All)
            {
                var once = SettingsValidator.Sanitize(BuiltInProfiles.Create(id));
                var warnings = new List<string>();
                SettingsValidator.Sanitize(once, warnings);
                Assert.That(warnings, Is.Empty, id + ": a sanitized profile must not need further corrections");
            }
        }

        [Test]
        public void ComposedUserOptionsAreAlwaysValid()
        {
            var o = UserGraphicsOptions.Defaults;
            o.hasManualRenderScale = true;
            o.manualRenderScale = 0.01f;
            o.hasFrameRateCap = true;
            o.frameRateCap = 999;
            o.brightness = 5f;
            foreach (var id in BuiltInProfiles.All)
            {
                var composed = GraphicsSettingsComposer.Compose(BuiltInProfiles.Create(id), o);
                var warnings = new List<string>();
                SettingsValidator.Sanitize(composed, warnings);
                Assert.That(warnings, Is.Empty, id + ": composing user options produced invalid settings: " + string.Join("; ", warnings));
            }
        }
    }
}
#endif
