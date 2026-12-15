using System;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Contracts.Testing;
using HollowBelow.Core.Events;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    public class PerceptionTests
    {
        const float Dt = 1f / 60f;

        static PerceptionOutput Run(PerceptionEffectMixer m, float seconds)
        {
            var o = default(PerceptionOutput);
            int frames = (int)Math.Round(seconds / Dt);
            for (int i = 0; i < frames; i++) o = m.Tick(Dt);
            return o;
        }

        static PerceptionEffectMixer Mixer(PerceptionAccessibility? access = null)
        {
            var m = new PerceptionEffectMixer(seed: 1234u);
            m.SetAccessibility(access ?? PerceptionAccessibility.Default);
            return m;
        }

        // ------------------------------------------------------------ contract mirror

        [Test]
        public void Channels_MirrorDistortionKind()
        {
            var kinds = (DistortionKind[])Enum.GetValues(typeof(DistortionKind));
            var channels = (PerceptionChannel[])Enum.GetValues(typeof(PerceptionChannel));
            Assert.AreEqual(kinds.Length, channels.Length);
            Assert.AreEqual(PerceptionEffectMixer.ChannelCount, channels.Length);
            foreach (var k in kinds)
            {
                Assert.IsTrue(Enum.IsDefined(typeof(PerceptionChannel), (int)k), k.ToString());
                Assert.AreEqual(k.ToString(), ((PerceptionChannel)(int)k).ToString());
            }
        }

        [Test]
        public void Thresholds_MirrorCouplingThresholds()
        {
            var c = new PerceptionConfig();
            Assert.AreEqual(CouplingThresholds.LabelsUnreliable, c.couplingStart);
            Assert.AreEqual(CouplingThresholds.ChoirPerceivesPlayer, c.couplingChoir);
        }

        // ------------------------------------------------------------ every kind is implemented

        [TestCase(DistortionKind.TunnelVision)]
        [TestCase(DistortionKind.ResonanceShift)]
        [TestCase(DistortionKind.Concussion)]
        [TestCase(DistortionKind.Flashback)]
        [TestCase(DistortionKind.RealityGlitch)]
        public void EveryKind_ProducesVisibleOutput_AndFadesAfterDuration(DistortionKind kind)
        {
            var m = Mixer();
            var request = new PerceptionDistortionRequested(kind, 1f, 2f);
            m.Request((PerceptionChannel)(int)request.Kind, request.Intensity01, request.DurationSeconds);
            var o = Run(m, 1.5f);
            Assert.IsTrue(o.AnyActive, kind + " active");
            switch (kind)
            {
                case DistortionKind.TunnelVision: Assert.Greater(o.tunnelWeight, 0.5f); break;
                case DistortionKind.ResonanceShift:
                    Assert.Greater(o.resonanceWeight, 0.9f);
                    Assert.Less(o.lensDistortion, 0f);
                    break;
                case DistortionKind.Concussion:
                    Assert.Greater(o.blur, 0.9f);
                    Assert.Greater(o.doubleVision, 0.5f);
                    Assert.IsTrue(o.NeedsFullscreenPass);
                    break;
                case DistortionKind.Flashback: Assert.Greater(o.flashbackWeight, 0.9f); break;
                case DistortionKind.RealityGlitch:
                    Assert.Greater(o.glitch, 0.9f);
                    Assert.IsTrue(o.NeedsFullscreenPass);
                    break;
            }
            o = Run(m, 0.5f + 2f); // duration over + longest release
            Assert.IsFalse(o.AnyActive, kind + " released");
        }

        [Test]
        public void SustainedRequest_LastsUntilIntensityZero()
        {
            var m = Mixer();
            m.Request(PerceptionChannel.Flashback, 0.7f, 0f);
            var o = Run(m, 30f);
            Assert.AreEqual(0.7f, o.flashbackWeight, 1e-4f);
            m.Request(PerceptionChannel.Flashback, 0f, 0f);
            o = Run(m, 2f);
            Assert.AreEqual(0f, o.flashbackWeight);
        }

        [Test]
        public void NewRequest_ReplacesSameKind()
        {
            var m = Mixer();
            m.Request(PerceptionChannel.TunnelVision, 1f, 0f);
            Run(m, 1f);
            m.Request(PerceptionChannel.TunnelVision, 0.3f, 0f);
            Run(m, 2f);
            Assert.AreEqual(0.3f, m.Envelope(PerceptionChannel.TunnelVision), 1e-4f);
        }

        [Test]
        public void Envelope_RampsInsteadOfJumping()
        {
            var m = Mixer();
            m.Request(PerceptionChannel.Flashback, 1f, 0f);
            var first = m.Tick(Dt);
            Assert.Less(first.flashbackWeight, 0.1f);
        }

        [Test]
        public void Pause_FreezesTimers()
        {
            var m = Mixer();
            m.Request(PerceptionChannel.Concussion, 1f, 1f);
            Run(m, 0.5f);
            for (int i = 0; i < 600; i++) m.Tick(0f); // 10 s paused
            Assert.Greater(m.Output.blur, 0.9f);
        }

        [Test]
        public void Reset_ClearsRequests()
        {
            var m = Mixer();
            m.Request(PerceptionChannel.Flashback, 1f, 0f);
            Run(m, 2f);
            m.Reset();
            Assert.IsFalse(m.Tick(Dt).AnyActive);
        }

        [Test]
        public void InvalidInput_IsSanitized()
        {
            var m = Mixer();
            m.Request((PerceptionChannel)99, 1f, 1f);
            m.Request(PerceptionChannel.Flashback, float.NaN, 1f);
            m.SetCoupling(float.NaN);
            var o = m.Tick(float.NaN);
            Assert.IsFalse(o.AnyActive);
            o = m.Tick(-1f);
            Assert.IsFalse(o.AnyActive);
        }

        // ------------------------------------------------------------ coupling (FakeCouplingState + EventBus)

        sealed class CouplingRig : IDisposable
        {
            public readonly EventBus Bus = new EventBus();
            public readonly FakeCouplingState Coupling;
            public readonly PerceptionEffectMixer Mixer = new PerceptionEffectMixer(seed: 99u);
            readonly IDisposable m_Sub;

            public CouplingRig(PerceptionAccessibility? access = null)
            {
                Coupling = new FakeCouplingState(Bus);
                Mixer.SetAccessibility(access ?? PerceptionAccessibility.Default);
                // Same wiring as PerceptionEffectsController: initial value + CouplingChanged events.
                Mixer.SetCoupling(Coupling.Coupling01);
                m_Sub = Bus.Subscribe<CouplingChanged>(OnCoupling);
            }

            void OnCoupling(CouplingChanged e) => Mixer.SetCoupling(e.Coupling01);

            public void Dispose() => m_Sub.Dispose();
        }

        [Test]
        public void Coupling_BelowLabelsUnreliable_HasNoVisualEffect()
        {
            using var rig = new CouplingRig();
            rig.Coupling.Set(CouplingThresholds.PhantomsBegin);
            Assert.IsFalse(Run(rig.Mixer, 2f).AnyActive);
            rig.Coupling.Set(CouplingThresholds.LabelsUnreliable);
            Assert.IsFalse(Run(rig.Mixer, 2f).AnyActive);
        }

        [Test]
        public void Coupling_AboveLabelsUnreliable_RampsResonance()
        {
            using var rig = new CouplingRig();
            rig.Coupling.Set(0.6f);
            float low = Run(rig.Mixer, 1f).resonanceWeight;
            rig.Coupling.Set(0.7f);
            float high = Run(rig.Mixer, 1f).resonanceWeight;
            Assert.Greater(low, 0f);
            Assert.Greater(high, low);
            Assert.AreEqual(0f, rig.Mixer.Output.tunnelWeight, "tunnel vision only from ChoirPerceivesPlayer");
        }

        [Test]
        public void Coupling_StoryFloor_IsRespected()
        {
            using var rig = new CouplingRig();
            rig.Coupling.SetStoryFloor(0.8f);
            rig.Coupling.Set(0f); // floor wins, published value is 0.8
            var o = Run(rig.Mixer, 1f);
            Assert.AreEqual(0.8f, rig.Mixer.Coupling, 1e-5f);
            Assert.Greater(o.resonanceWeight, 0.45f);
            Assert.Greater(o.tunnelWeight, 0f);
        }

        [Test]
        public void Coupling_AtChoir_EmitsShortGlitchPulses()
        {
            using var rig = new CouplingRig();
            rig.Coupling.Set(0.95f);
            int pulses = 0;
            bool inPulse = false;
            for (int i = 0; i < 60 * 60; i++) // one minute
            {
                bool on = rig.Mixer.Tick(Dt).glitch > 0.05f;
                if (on && !inPulse) pulses++;
                inPulse = on;
            }
            var c = rig.Mixer.Config;
            Assert.GreaterOrEqual(pulses, (int)(60f / c.pulseIntervalMax) - 1);
            Assert.LessOrEqual(pulses, (int)(60f / c.pulseIntervalMin) + 1);
        }

        [Test]
        public void Coupling_AndRequest_TakeMaximum()
        {
            using var rig = new CouplingRig();
            rig.Coupling.Set(0.75f);
            rig.Mixer.Request(PerceptionChannel.ResonanceShift, 0.2f, 0f);
            float withLowRequest = Run(rig.Mixer, 2f).resonanceWeight;
            Assert.AreEqual(rig.Mixer.Config.resonanceAtChoir, withLowRequest, 1e-3f);
            rig.Mixer.Request(PerceptionChannel.ResonanceShift, 1f, 0f);
            Assert.AreEqual(1f, Run(rig.Mixer, 2f).resonanceWeight, 1e-3f);
        }

        [Test]
        public void Coupling_Dropping_RemovesEffects()
        {
            using var rig = new CouplingRig();
            rig.Coupling.Set(1f);
            Run(rig.Mixer, 2f);
            rig.Coupling.Set(0.2f); // Quiet Room
            Assert.IsFalse(Run(rig.Mixer, 3f).AnyActive);
        }

        // ------------------------------------------------------------ vitals (PlayerVitalsChanged)

        [Test]
        public void Vitals_CalmAndHealthy_NoTunnel()
        {
            var m = Mixer();
            m.SetVitals(1f, 0.3f);
            Assert.IsFalse(Run(m, 2f).AnyActive);
        }

        [Test]
        public void Vitals_HighStressOrLowHealth_AddTunnelVision()
        {
            var m = Mixer(new PerceptionAccessibility { intensity = 1f, reduceMotion = true }); // no pulse: exact values
            m.SetVitals(1f, 1f);
            Assert.AreEqual(m.Config.tunnelAtFullStress, Run(m, 3f).tunnelWeight, 1e-3f);
            m.SetVitals(0.05f, 0f);
            Assert.AreEqual(m.Config.tunnelAtLowHealth, Run(m, 3f).tunnelWeight, 1e-3f);
            m.SetVitals(0.2f, 0f);
            float mid = Run(m, 3f).tunnelWeight;
            Assert.That(mid, Is.GreaterThan(0f).And.LessThan(m.Config.tunnelAtLowHealth));
            m.SetVitals(1f, 0f);
            Assert.IsFalse(Run(m, 3f).AnyActive, "recovers");
        }

        [Test]
        public void Vitals_RespectDistortionIntensity_AndIgnoreNaN()
        {
            var m = Mixer(new PerceptionAccessibility { intensity = 0f });
            m.SetVitals(0f, 1f);
            Assert.IsFalse(Run(m, 2f).AnyActive);
            m.SetVitals(float.NaN, float.NaN);
            Assert.Greater(m.VitalsTunnel, 0f, "NaN keeps the last values");
        }

        // ------------------------------------------------------------ accessibility

        [Test]
        public void DistortionIntensityZero_DisablesEverything()
        {
            var m = Mixer(new PerceptionAccessibility { intensity = 0f });
            m.SetCoupling(1f);
            for (int k = 0; k < PerceptionEffectMixer.ChannelCount; k++) m.Request((PerceptionChannel)k, 1f, 0f);
            for (int i = 0; i < 600; i++) Assert.IsFalse(m.Tick(Dt).AnyActive);
        }

        [Test]
        public void DistortionIntensity_ScalesLinearly()
        {
            var full = Mixer();
            var half = Mixer(new PerceptionAccessibility { intensity = 0.5f });
            full.Request(PerceptionChannel.Flashback, 0.8f, 0f);
            half.Request(PerceptionChannel.Flashback, 0.8f, 0f);
            Assert.AreEqual(Run(full, 2f).flashbackWeight * 0.5f, Run(half, 2f).flashbackWeight, 1e-4f);
        }

        [Test]
        public void ReduceMotion_RemovesWarpingAndSway()
        {
            var m = Mixer(new PerceptionAccessibility { intensity = 1f, reduceMotion = true });
            m.Request(PerceptionChannel.ResonanceShift, 1f, 0f);
            m.Request(PerceptionChannel.Concussion, 1f, 0f);
            m.Request(PerceptionChannel.RealityGlitch, 1f, 0f);
            m.Request(PerceptionChannel.TunnelVision, 1f, 0f);
            var first = Run(m, 2f);
            float minX = float.MaxValue, maxX = float.MinValue, minT = float.MaxValue, maxT = float.MinValue;
            for (int i = 0; i < 300; i++)
            {
                var o = m.Tick(Dt);
                Assert.AreEqual(0f, o.lensDistortion, "no lens warping");
                Assert.AreEqual(0f, o.glitchDisplacement, "no block displacement");
                Assert.AreEqual(0f, o.doubleVisionOffsetY);
                minX = Math.Min(minX, o.doubleVisionOffsetX); maxX = Math.Max(maxX, o.doubleVisionOffsetX);
                minT = Math.Min(minT, o.tunnelWeight); maxT = Math.Max(maxT, o.tunnelWeight);
            }
            Assert.AreEqual(minX, maxX, 1e-6f, "ghost image does not sway");
            Assert.AreEqual(minT, maxT, 1e-6f, "vignette does not pulse");
            Assert.Greater(first.resonanceWeight, 0.9f, "colour split stays (not motion)");
            Assert.Greater(first.blur, 0.9f, "blur stays (not motion)");
        }

        [Test]
        public void ReduceFlashing_NoFlicker_NoCouplingPulses()
        {
            var m = Mixer(new PerceptionAccessibility { intensity = 1f, reduceFlashing = true });
            m.SetCoupling(1f);
            for (int i = 0; i < 60 * 60; i++)
            {
                var o = m.Tick(Dt);
                Assert.AreEqual(0f, o.glitchFlicker);
                Assert.AreEqual(0f, o.glitch, "no coupling glitch pulses");
            }
        }

        [Test]
        public void ReduceFlashing_GlitchChangesAtMostSafeRate()
        {
            var m = Mixer(new PerceptionAccessibility { intensity = 1f, reduceFlashing = true });
            m.Request(PerceptionChannel.RealityGlitch, 1f, 0f);
            Run(m, 1f);
            int changes = 0;
            float last = m.Output.glitchSeed;
            const int seconds = 10;
            for (int i = 0; i < 60 * seconds; i++)
            {
                var o = m.Tick(Dt);
                Assert.AreEqual(0f, o.glitchFlicker);
                if (o.glitchSeed != last) changes++;
                last = o.glitchSeed;
            }
            Assert.LessOrEqual(changes, (int)(PerceptionConfig.SafeChangeHz * seconds) + 1);
            Assert.Less(PerceptionConfig.SafeChangeHz, 3f, "WCAG 2.3.1 three-flash threshold");
        }

        [Test]
        public void TunnelPulse_StaysBelowThreeHertz_EvenWhenMisconfigured()
        {
            var config = new PerceptionConfig { tunnelPulseHz = 10f };
            var m = new PerceptionEffectMixer(config, 7u);
            m.Request(PerceptionChannel.TunnelVision, 1f, 0f);
            Run(m, 1f);
            int peaks = 0;
            float prev = m.Tick(Dt).tunnelWeight, prevDelta = 0f;
            for (int i = 0; i < 600; i++)
            {
                float v = m.Tick(Dt).tunnelWeight;
                float d = v - prev;
                if (prevDelta > 0f && d <= 0f) peaks++;
                prevDelta = d;
                prev = v;
            }
            Assert.LessOrEqual(peaks, 3 * 10, "≤ 3 Hz over 10 s");
        }

        [Test]
        public void Tick_DoesNotAllocate()
        {
            var m = Mixer();
            m.SetCoupling(0.9f);
            for (int k = 0; k < PerceptionEffectMixer.ChannelCount; k++) m.Request((PerceptionChannel)k, 0.8f, 0f);
            Run(m, 1f);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) m.Tick(Dt);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before; // measured before Assert boxes its arguments
            Assert.AreEqual(0L, allocated);
        }
    }
}
