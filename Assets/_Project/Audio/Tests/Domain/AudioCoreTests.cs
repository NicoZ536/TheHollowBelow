using System.Collections.Generic;
using System.Linq;
using HollowBelow.Audio.Domain;
using NUnit.Framework;

namespace HollowBelow.Audio.Tests
{
    public class AudioMathTests
    {
        [Test]
        public void DecibelConversionRoundTrips()
        {
            Assert.That(AudioMath.DbToLinear(0f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(AudioMath.DbToLinear(-6.0206f), Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(AudioMath.LinearToDb(AudioMath.DbToLinear(-17f)), Is.EqualTo(-17f).Within(1e-3f));
            Assert.That(AudioMath.DbToLinear(-80f), Is.EqualTo(0f));
            Assert.That(AudioMath.LinearToDb(0f), Is.EqualTo(AudioMath.SilenceDb));
        }

        [Test]
        public void ExpSmoothIsFrameRateIndependent()
        {
            float a = 0f, b = 0f;
            for (int i = 0; i < 60; i++) a = AudioMath.ExpSmooth(a, 1f, 0.5f, 1f / 60f);
            for (int i = 0; i < 30; i++) b = AudioMath.ExpSmooth(b, 1f, 0.5f, 1f / 30f);
            Assert.That(a, Is.EqualTo(b).Within(1e-4f));
        }
    }

    public class VariationSelectorTests
    {
        [Test]
        public void RandomNoRepeatNeverRepeatsWithinDepth()
        {
            var selector = new VariationSelector(5, SelectionMode.RandomNoRepeat, 2, new SystemRandomSource(42));
            var picks = Enumerable.Range(0, 500).Select(_ => selector.Next()).ToList();
            for (int i = 2; i < picks.Count; i++)
            {
                Assert.That(picks[i], Is.Not.EqualTo(picks[i - 1]));
                Assert.That(picks[i], Is.Not.EqualTo(picks[i - 2]));
            }
        }

        [Test]
        public void ShuffleBagPlaysEveryVariationOncePerCycleAndNeverRepeatsAcrossCycles()
        {
            var selector = new VariationSelector(4, SelectionMode.ShuffleBag, 0, new SystemRandomSource(7));
            var picks = Enumerable.Range(0, 40).Select(_ => selector.Next()).ToList();
            for (int cycle = 0; cycle < 10; cycle++)
            {
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, picks.Skip(cycle * 4).Take(4));
            }
            for (int i = 1; i < picks.Count; i++) Assert.That(picks[i], Is.Not.EqualTo(picks[i - 1]));
        }

        [Test]
        public void EdgeCases()
        {
            Assert.That(new VariationSelector(0, SelectionMode.Random, 1, new SystemRandomSource(1)).Next(), Is.EqualTo(-1));
            var single = new VariationSelector(1, SelectionMode.RandomNoRepeat, 3, new SystemRandomSource(1));
            Assert.That(single.Next(), Is.EqualTo(0));
            Assert.That(single.Next(), Is.EqualTo(0));
            var seq = new VariationSelector(3, SelectionMode.Sequential, 0, new SystemRandomSource(1));
            Assert.That(new[] { seq.Next(), seq.Next(), seq.Next(), seq.Next() }, Is.EqualTo(new[] { 0, 1, 2, 0 }));
        }
    }

    public class AttenuationTests
    {
        [TestCase(AttenuationCurve.InverseSquare)]
        [TestCase(AttenuationCurve.Linear)]
        [TestCase(AttenuationCurve.Logarithmic)]
        [TestCase(AttenuationCurve.SteepPhantom)]
        public void CurvesAreMonotonicAndBounded(AttenuationCurve curve)
        {
            float previous = 1f;
            for (float d = 0f; d <= 40f; d += 0.25f)
            {
                float g = AttenuationModel.Evaluate(curve, d, 1f, 35f);
                Assert.That(g, Is.InRange(0f, 1f));
                Assert.That(g, Is.LessThanOrEqualTo(previous + 1e-6f), $"curve {curve} rises at {d} m");
                previous = g;
            }
            Assert.That(AttenuationModel.Evaluate(curve, 0.5f, 1f, 35f), Is.EqualTo(1f));
            Assert.That(AttenuationModel.Evaluate(curve, 35f, 1f, 35f), Is.EqualTo(0f));
        }

        [Test]
        public void InverseSquareHalvesPressureWhenDistanceDoubles()
        {
            float g2 = AttenuationModel.Evaluate(AttenuationCurve.InverseSquare, 2f, 1f, 1000f);
            float g4 = AttenuationModel.Evaluate(AttenuationCurve.InverseSquare, 4f, 1f, 1000f);
            Assert.That(g4 / g2, Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void AirAbsorptionLowersCutoffWithDistance()
        {
            Assert.That(AttenuationModel.AirAbsorptionCutoffHz(0f), Is.EqualTo(22000f).Within(1f));
            Assert.That(AttenuationModel.AirAbsorptionCutoffHz(30f), Is.LessThan(AttenuationModel.AirAbsorptionCutoffHz(5f)));
            Assert.That(AttenuationModel.AirAbsorptionCutoffHz(10000f), Is.EqualTo(2000f));
        }

        [Test]
        public void SampledCurveHasExpectedShape()
        {
            var samples = AttenuationModel.SampleCurve(AttenuationCurve.Linear, 1f, 11f, 12);
            Assert.That(samples.Length, Is.EqualTo(24));
            Assert.That(samples[0], Is.EqualTo(0f));
            Assert.That(samples[22], Is.EqualTo(1f));
            Assert.That(samples[23], Is.EqualTo(0f));
        }
    }

    public class NearFieldTests
    {
        [Test]
        public void CloseSourcesGetNearFieldTreatment()
        {
            var far = NearFieldModel.Evaluate(3f, 1f, 30f);
            var near = NearFieldModel.Evaluate(0.15f, 1f, 30f);
            Assert.That(far.NearBlend, Is.EqualTo(0f));
            Assert.That(near.NearBlend, Is.EqualTo(1f));
            Assert.That(near.Pan, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(near.SpreadDegrees, Is.EqualTo(0f));
            Assert.That(near.ReverbSendDb, Is.EqualTo(-12f));
            Assert.That(near.IldDb, Is.EqualTo(NearFieldModel.MaxIldDb).Within(1e-4f));
        }
    }

    public class OcclusionTests
    {
        private static IReadOnlyList<IReadOnlyList<AcousticMaterialType>> Rays(params AcousticMaterialType[][] rays) => rays;

        [Test]
        public void ClearPathHasNoOcclusion()
        {
            var result = OcclusionModel.Evaluate(Rays(new AcousticMaterialType[0], new AcousticMaterialType[0], new AcousticMaterialType[0]), 1f);
            Assert.That(result.VolumeDb, Is.EqualTo(0f));
            Assert.That(result.LowPassHz, Is.EqualTo(OcclusionModel.OpenCutoffHz));
            Assert.That(result.BlockedFraction, Is.EqualTo(0f));
        }

        [Test]
        public void PartialObstructionIsWeakerThanFullOcclusion()
        {
            var wall = new[] { AcousticMaterialType.Concrete };
            var partial = OcclusionModel.Evaluate(Rays(wall, new AcousticMaterialType[0], new AcousticMaterialType[0]), 1f);
            var full = OcclusionModel.Evaluate(Rays(wall, wall, wall), 1f);
            Assert.That(partial.VolumeDb, Is.GreaterThan(full.VolumeDb));
            Assert.That(partial.LowPassHz, Is.GreaterThan(full.LowPassHz));
            Assert.That(full.BlockedFraction, Is.EqualTo(1f));
            Assert.That(full.ReverbSendDb, Is.GreaterThan(0f));
        }

        [Test]
        public void ShieldedWallsMakeQuietRoomsDeaf()
        {
            var shield = new[] { AcousticMaterialType.ShieldedWall };
            var result = OcclusionModel.Evaluate(Rays(shield, shield, shield), 1f);
            Assert.That(result.VolumeDb, Is.LessThanOrEqualTo(-60f));
            Assert.That(result.LowPassHz, Is.EqualTo(OcclusionModel.MinCutoffHz).Within(1f).Or.LessThan(1500f));
        }

        [Test]
        public void LossIsCappedAndStrengthScales()
        {
            var many = Enumerable.Repeat(AcousticMaterialType.Salt, 10).ToArray();
            var capped = OcclusionModel.Evaluate(Rays(many), 1f);
            Assert.That(capped.VolumeDb, Is.EqualTo(-OcclusionModel.MaxLossDb));
            var half = OcclusionModel.Evaluate(Rays(many), 0.5f);
            Assert.That(half.VolumeDb, Is.EqualTo(-OcclusionModel.MaxLossDb * 0.5f).Within(1e-4f));
            Assert.That(OcclusionModel.Evaluate(Rays(many), 0f).VolumeDb, Is.EqualTo(0f));
        }

        [Test]
        public void RayHistoryKeepsBudgetOfOneRayPerUpdateAndDetectsPartialObstruction()
        {
            var history = new OcclusionRayHistory();
            Assert.That(history.Evaluate(1f).VolumeDb, Is.EqualTo(0f));
            var wall = new List<AcousticMaterialType> { AcousticMaterialType.Concrete };
            var clear = new List<AcousticMaterialType>();
            Assert.That(history.NextLateralOffset, Is.EqualTo(0f));
            history.Record(wall, wall.Count);
            Assert.That(history.Evaluate(1f).BlockedFraction, Is.EqualTo(1f), "one ray recorded so far");
            Assert.That(history.NextLateralOffset, Is.EqualTo(-0.6f));
            history.Record(clear, 0);
            history.Record(clear, 0);
            var partial = history.Evaluate(1f);
            Assert.That(partial.BlockedFraction, Is.EqualTo(1f / 3f).Within(1e-4f));
            history.Record(clear, 0); // overwrites the oldest (wall) ray
            Assert.That(history.Evaluate(1f).BlockedFraction, Is.EqualTo(0f));
        }

        [Test]
        public void SmootherConvergesWithoutJumps()
        {
            var smoother = new OcclusionSmoother();
            smoother.Update(OcclusionResult.Clear, 0.016f);
            var target = new OcclusionResult { VolumeDb = -24f, LowPassHz = 800f, ReverbSendDb = 6f, BlockedFraction = 1f };
            var first = smoother.Update(target, 0.016f);
            Assert.That(first.VolumeDb, Is.GreaterThan(-5f), "no instantaneous jump");
            for (int i = 0; i < 200; i++) smoother.Update(target, 0.016f);
            Assert.That(smoother.Current.VolumeDb, Is.EqualTo(-24f).Within(0.05f));
            Assert.That(smoother.Current.LowPassHz, Is.EqualTo(800f).Within(5f));
        }
    }

    public class DuckingTests
    {
        private static void Run(DuckingModel model, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.01f) model.Update(0.01f);
        }

        [Test]
        public void DialogueDucksMusicButNeverCreatures()
        {
            var model = DuckingModel.CreateDefault();
            model.SetTrigger(DuckTriggers.Dialogue, true);
            Run(model, 0.5f);
            Assert.That(model.GetCurrentDb(DuckTargets.Music), Is.EqualTo(-9f).Within(0.01f));
            Assert.That(model.GetCurrentDb(DuckTargets.Ambience), Is.EqualTo(-4f).Within(0.01f));
            Assert.That(model.GetCurrentDb(DuckTargets.Creatures), Is.EqualTo(0f));
        }

        [Test]
        public void StackedRulesCombineByMaximumNotSum()
        {
            var model = DuckingModel.CreateDefault();
            model.SetTrigger(DuckTriggers.Dialogue, true);
            model.SetTrigger(DuckTriggers.CreatureNear, true);
            Run(model, 2f);
            Assert.That(model.GetCurrentDb(DuckTargets.Music), Is.EqualTo(-9f).Within(0.01f));
        }

        [Test]
        public void AttackAndReleaseTimesAreRespected()
        {
            var model = DuckingModel.CreateDefault();
            model.SetTrigger(DuckTriggers.Dialogue, true);
            Run(model, 0.075f); // half of the 0.15 s attack
            Assert.That(model.GetCurrentDb(DuckTargets.Music), Is.EqualTo(-4.5f).Within(0.3f));
            Run(model, 0.5f);
            model.SetTrigger(DuckTriggers.Dialogue, false);
            Run(model, 0.4f); // half of the 0.8 s release
            Assert.That(model.GetCurrentDb(DuckTargets.Music), Is.EqualTo(-4.5f).Within(0.3f));
            Run(model, 0.6f);
            Assert.That(model.GetCurrentDb(DuckTargets.Music), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void SafeRoomRecedesWorldWithItsOwnTiming()
        {
            var model = DuckingModel.CreateDefault();
            model.SetTrigger(DuckTriggers.SafeRoom, true);
            Run(model, 2.1f);
            Assert.That(model.GetCurrentDb(DuckTargets.Music), Is.EqualTo(-12f).Within(0.01f));
            Assert.That(model.GetCurrentDb(DuckTargets.Ambience), Is.EqualTo(-12f).Within(0.01f));
            Assert.That(model.GetCurrentDb(DuckTargets.Creatures), Is.EqualTo(0f), "enemies stay audible even from a safe room");
            model.SetTrigger(DuckTriggers.SafeRoom, false);
            Run(model, 1.5f);
            Assert.That(model.GetCurrentDb(DuckTargets.Ambience), Is.EqualTo(-6f).Within(0.3f), "release over 3 s");
        }

        [Test]
        public void HidingMuffesWorldButNotEnemies()
        {
            var model = DuckingModel.CreateDefault();
            model.SetTrigger(DuckTriggers.Hiding, true);
            Run(model, 1f);
            Assert.That(model.GetCurrentDb(DuckTargets.Ambience), Is.EqualTo(-6f).Within(0.01f));
            Assert.That(model.GetCurrentDb(DuckTargets.Creatures), Is.EqualTo(0f));
        }
    }

    public class MusicStateMachineTests
    {
        private static MusicInputs Calm => new MusicInputs { Tension = 0f };

        private static void Run(MusicStateMachine m, MusicInputs inputs, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.1f) m.Update(inputs, 0.1f);
        }

        [Test]
        public void ExplorationMusicDoesNotRunPermanently()
        {
            var m = new MusicStateMachine();
            m.Update(Calm, 0.1f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Exploration));
            Run(m, Calm, 95f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Silence), "exploration stretch is capped");
            Run(m, Calm, 60f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Silence), "rest period holds");
            Run(m, Calm, 70f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Exploration), "returns after rest");
        }

        [Test]
        public void EscalationIsImmediateDeEscalationWaitsForMinimumDuration()
        {
            var m = new MusicStateMachine();
            m.Update(new MusicInputs { Tension = 0.6f }, 0.1f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Suspense));
            m.Update(new MusicInputs { Tension = 0.9f }, 0.1f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Threat), "escalation ignores min duration");
            Run(m, new MusicInputs { Tension = 0.1f }, 3f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Threat), "threat holds for its minimum");
        }

        [Test]
        public void ThreatResolvesThroughAftermathIntoEnforcedSilence()
        {
            var m = new MusicStateMachine();
            var transitions = new List<MusicTransition>();
            m.StateChanged += t => transitions.Add(t);
            Run(m, new MusicInputs { ChaseActive = true, Tension = 1f }, 5f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Chase));
            Assert.That(transitions.Last().StingerEventId, Is.EqualTo("mus.stinger.chase_start"));
            Run(m, Calm, 3f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Chase), "chase release delay");
            Run(m, Calm, 10f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Aftermath));
            Run(m, Calm, 30f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Silence));
            Run(m, Calm, 30f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Silence), "silence after threat is enforced");
            Assert.That(transitions.Select(t => t.To), Does.Contain(MusicState.Aftermath));
        }

        [Test]
        public void HysteresisPreventsFlapping()
        {
            var m = new MusicStateMachine();
            Run(m, new MusicInputs { Tension = 0.56f }, 12f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Suspense));
            Run(m, new MusicInputs { Tension = 0.5f }, 5f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Suspense), "between exit and enter thresholds");
        }

        [Test]
        public void SafeRoomAndScriptOverride()
        {
            var m = new MusicStateMachine();
            Run(m, new MusicInputs { Tension = 0.6f }, 12f);
            m.Update(new MusicInputs { Tension = 0.6f, InSafeRoom = true }, 0.1f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Silence));
            m.Update(new MusicInputs { ScriptOverride = MusicState.Investigation }, 0.1f);
            Assert.That(m.Current, Is.EqualTo(MusicState.Investigation));
        }

        [Test]
        public void StateNamesParse()
        {
            Assert.That(MusicStateMachine.TryParse("chase", out var s) && s == MusicState.Chase);
            Assert.That(MusicStateMachine.TryParse("nonsense", out _), Is.False);
        }
    }

    public class TensionAndSoundscapeTests
    {
        [Test]
        public void PacingTensionFollowsPhaseAndThreatWithoutOwnPacing()
        {
            Assert.That(PacingTension.TargetFor(PacingPhase.Calm, 0f, ThreatTier.None), Is.EqualTo(0f));
            Assert.That(PacingTension.TargetFor(PacingPhase.BuildUp, 1f, ThreatTier.None), Is.EqualTo(0.65f).Within(1e-5f));
            Assert.That(PacingTension.TargetFor(PacingPhase.Peak, 1f, ThreatTier.None), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PacingTension.TargetFor(PacingPhase.Calm, 0f, ThreatTier.Hunting), Is.EqualTo(1f), "threat dominates");
            var model = new PacingTension();
            for (int i = 0; i < 30; i++) model.Update(PacingPhase.Peak, 1f, ThreatTier.None, 0.05f);
            Assert.That(model.Value, Is.GreaterThan(0.9f), "rises fast");
            for (int i = 0; i < 30; i++) model.Update(PacingPhase.Relief, 0f, ThreatTier.None, 0.05f);
            Assert.That(model.Value, Is.GreaterThan(0.6f), "falls slowly");
            Assert.That(model.Value, Is.LessThan(new MusicStateConfig().ThreatEnter + 0.2f));
        }

        [Test]
        public void SoundscapeHoldsItsBreathUnderTension()
        {
            var calm = AdaptiveSoundscapeModel.Target(new SoundscapeInputs { Tension = 0f, ZoneLiveliness = 1f, ZoneHumPresence = 1f });
            var tense = AdaptiveSoundscapeModel.Target(new SoundscapeInputs { Tension = 1f, ZoneLiveliness = 1f, ZoneHumPresence = 1f });
            Assert.That(tense.Detail, Is.LessThan(calm.Detail));
            Assert.That(tense.TensionLayer, Is.EqualTo(1f));
            Assert.That(calm.TensionLayer, Is.EqualTo(0f));
        }

        [Test]
        public void SafeRoomLeavesNoHumNoChoirNoDetails()
        {
            var w = AdaptiveSoundscapeModel.Target(new SoundscapeInputs { InSafeRoom = true, ZoneLiveliness = 1f, ZoneHumPresence = 1f, ChoirInfluence = 1f });
            Assert.That(w.Detail + w.Hum + w.Choir + w.TensionLayer, Is.EqualTo(0f));
            Assert.That(w.Body, Is.GreaterThan(0f));
        }

        [Test]
        public void HidingBringsTheBodyForward()
        {
            var open = AdaptiveSoundscapeModel.Target(new SoundscapeInputs { ZoneLiveliness = 1f, ZoneHumPresence = 1f });
            var hidden = AdaptiveSoundscapeModel.Target(new SoundscapeInputs { ZoneLiveliness = 1f, ZoneHumPresence = 1f, Hiding = true });
            Assert.That(hidden.Body, Is.GreaterThan(open.Body));
            Assert.That(hidden.Detail, Is.LessThan(open.Detail));
        }

        [Test]
        public void DropoutIsSuddenAndReturnIsSlow()
        {
            var model = new AdaptiveSoundscapeModel();
            var normal = new SoundscapeInputs { ZoneLiveliness = 1f };
            model.Update(normal, 0.016f);
            var dropout = normal;
            dropout.SilenceRequested = true;
            for (int i = 0; i < 15; i++) model.Update(dropout, 0.016f);
            Assert.That(model.Current.Base, Is.LessThan(0.1f), "drop-out within ~0.25 s");
            for (int i = 0; i < 60; i++) model.Update(normal, 0.016f);
            Assert.That(model.Current.Base, Is.LessThan(0.5f), "return takes seconds");
        }

        [Test]
        public void ChoirLayerAppearsOnlyWithHighInfluence()
        {
            Assert.That(AdaptiveSoundscapeModel.Target(new SoundscapeInputs { ChoirInfluence = 0.5f }).Choir, Is.EqualTo(0f));
            Assert.That(AdaptiveSoundscapeModel.Target(new SoundscapeInputs { ChoirInfluence = 1f }).Choir, Is.EqualTo(1f));
            Assert.That(AdaptiveSoundscapeModel.Target(new SoundscapeInputs { ChoirInfluence = 1f, Dampened = true }).Choir, Is.LessThan(0.3f));
        }
    }

    public class HearingImpairmentAndBreathingTests
    {
        [Test]
        public void ImpairmentHoldsThenFadesAndMuffles()
        {
            var model = new HearingImpairmentModel();
            Assert.That(model.MuffleCutoffHz, Is.EqualTo(HearingImpairmentModel.OpenCutoffHz));
            model.Request(1f, 10f);
            model.Update(1f);
            Assert.That(model.Intensity, Is.EqualTo(1f));
            Assert.That(model.MuffleCutoffHz, Is.EqualTo(HearingImpairmentModel.FullyMuffledCutoffHz).Within(1f));
            Assert.That(model.TinnitusDb, Is.EqualTo(HearingImpairmentModel.TinnitusMaxDb).Within(0.01f));
            model.Update(7f); // t = 0.8 → half of the fade
            Assert.That(model.Intensity, Is.EqualTo(0.5f).Within(0.01f));
            model.Update(3f);
            Assert.That(model.Intensity, Is.EqualTo(0f));
            Assert.That(model.TinnitusDb, Is.EqualTo(AudioMath.SilenceDb));
        }

        [Test]
        public void OverlappingRequestsCombineByMaximum()
        {
            var model = new HearingImpairmentModel();
            model.Request(0.3f, 20f);
            model.Request(0.8f, 2f);
            model.Update(0.5f);
            Assert.That(model.Intensity, Is.EqualTo(0.8f).Within(1e-4f));
            model.Update(3f);
            Assert.That(model.Intensity, Is.EqualTo(0.3f).Within(1e-4f));
            model.Request(0f, 5f);
            model.Request(0.5f, 0f);
            Assert.That(model.Intensity, Is.EqualTo(0.3f).Within(1e-4f), "invalid requests are ignored");
        }

        [Test]
        public void ListenerHoldsBreathAndReleasesAudibly()
        {
            var breathing = new BreathingPattern(new SystemRandomSource(3));
            var events = new List<BreathEventType>();
            for (int i = 0; i < 400; i++) events.Add(breathing.Update(0.05f));
            Assert.That(events, Does.Contain(BreathEventType.Inhale));
            Assert.That(events, Does.Contain(BreathEventType.Exhale));

            Assert.That(breathing.BeginHold(), Is.EqualTo(BreathEventType.HoldStart));
            for (int i = 0; i < 200; i++) Assert.That(breathing.Update(0.05f), Is.EqualTo(BreathEventType.None), "silence while holding");
            Assert.That(breathing.ReleaseHold(), Is.EqualTo(BreathEventType.HoldRelease));
            Assert.That(breathing.ReleaseHold(), Is.EqualTo(BreathEventType.None));
        }

        [Test]
        public void ExertionShortensBreaths()
        {
            float Count(float exertion)
            {
                var b = new BreathingPattern(new SystemRandomSource(11)) { Exertion = exertion, Irregularity = 0f, CatchChance = 0f };
                int count = 0;
                for (int i = 0; i < 2000; i++) if (b.Update(0.05f) != BreathEventType.None) count++;
                return count;
            }
            Assert.That(Count(1f), Is.GreaterThan(Count(0f) * 1.5f));
        }
    }

    public class SchedulingTests
    {
        [Test]
        public void PoissonIntervalsRespectBoundsAndMean()
        {
            var scheduler = new PoissonScheduler(new SystemRandomSource(5), 10f, 2f, 40f);
            var samples = Enumerable.Range(0, 5000).Select(_ => scheduler.NextInterval(1f)).ToList();
            Assert.That(samples.Min(), Is.GreaterThanOrEqualTo(2f));
            Assert.That(samples.Max(), Is.LessThanOrEqualTo(40f));
            Assert.That(samples.Average(), Is.InRange(8.5f, 12f));
            Assert.That(scheduler.Tick(1f, 0f), Is.False, "rate 0 never fires");
        }

        [Test]
        public void VoiceLimiterStealsLeastImportantOldest()
        {
            var limiter = new VoiceLimiter();
            var def = new AudioCueSpec { Id = "sfx.footstep.concrete", Category = AudioCategory.Footsteps, MaxInstances = 2, Priority = 100 };
            var active = new List<VoiceInfo>
            {
                new VoiceInfo { Handle = 1, EventId = "sfx.footstep.concrete", Category = AudioCategory.Footsteps, Priority = 100, StartTime = 1f },
                new VoiceInfo { Handle = 2, EventId = "sfx.footstep.concrete", Category = AudioCategory.Footsteps, Priority = 100, StartTime = 0.5f },
            };
            Assert.That(limiter.Request(def, active, out int victim), Is.EqualTo(VoiceRequestResult.AcceptBySteal));
            Assert.That(victim, Is.EqualTo(2));
            def.Steal = StealPolicy.Reject;
            Assert.That(limiter.Request(def, active, out _), Is.EqualTo(VoiceRequestResult.Reject));
        }

        [Test]
        public void VoiceLimiterNeverStealsMoreImportantVoices()
        {
            var limiter = new VoiceLimiter(new Dictionary<AudioCategory, int> { { AudioCategory.Creature, 1 } });
            var def = new AudioCueSpec { Id = "sfx.enemy.listener_click", Category = AudioCategory.Creature, Priority = 200 };
            var active = new List<VoiceInfo> { new VoiceInfo { Handle = 9, EventId = "sfx.enemy.hunter_breath", Category = AudioCategory.Creature, Priority = 10 } };
            Assert.That(limiter.Request(def, active, out _), Is.EqualTo(VoiceRequestResult.Reject));
        }

        [Test]
        public void EventDefinitionValidation()
        {
            Assert.That(new AudioCueSpec { Id = "sfx.door_metal_open" }.Validate(), Is.Null);
            Assert.That(new AudioCueSpec { Id = "" }.Validate(), Is.Not.Null);
            Assert.That(new AudioCueSpec { Id = "door_open" }.Validate(), Is.Not.Null, "category required");
            Assert.That(new AudioCueSpec { Id = "item.door" }.Validate(), Is.Not.Null, "only sfx/vo/amb/mus");
            Assert.That(new AudioCueSpec { Id = "sfx.x", MinDistance = 5f, MaxDistance = 2f }.Validate(), Is.Not.Null);
            Assert.That(new AudioCueSpec { Id = "sfx.x", MinDistance = 5f, MaxDistance = 2f, Spatial = SpatialMode.TwoD }.Validate(), Is.Null);
        }
    }

    public class ReverbBlendTests
    {
        [Test]
        public void InsideSingleZoneGivesFullWeight()
        {
            var weights = ReverbBlendModel.Compute(new[] { new ZoneProximity { PresetId = "corridor_concrete", Penetration = 5f, BlendWidth = 2f } });
            Assert.That(weights.Count, Is.EqualTo(1));
            Assert.That(weights[0].Weight, Is.EqualTo(1f));
        }

        [Test]
        public void BorderBlendsTwoZonesEvenly()
        {
            var weights = ReverbBlendModel.Compute(new[]
            {
                new ZoneProximity { PresetId = "corridor_concrete", Penetration = 0f, BlendWidth = 2f },
                new ZoneProximity { PresetId = "canteen_tiled", Penetration = 0f, BlendWidth = 2f },
            });
            Assert.That(weights.Count, Is.EqualTo(2));
            Assert.That(weights[0].Weight, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(weights.Sum(w => w.Weight), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void AtMostThreePresetsAndNestedPriorityWins()
        {
            var zones = new[]
            {
                new ZoneProximity { PresetId = "a", Penetration = 3f, BlendWidth = 2f, Priority = 0 },
                new ZoneProximity { PresetId = "b", Penetration = 3f, BlendWidth = 2f, Priority = 1 },
                new ZoneProximity { PresetId = "c", Penetration = 0.5f, BlendWidth = 2f },
                new ZoneProximity { PresetId = "d", Penetration = 0.2f, BlendWidth = 2f },
            };
            var weights = ReverbBlendModel.Compute(zones);
            Assert.That(weights.Count, Is.EqualTo(3));
            Assert.That(weights[0].PresetId, Is.EqualTo("b"));
        }

        [Test]
        public void PresetValidation()
        {
            Assert.That(new ReverbPreset { Id = "x" }.Validate(), Is.Null);
            Assert.That(new ReverbPreset { Id = "x", DecayTime = 50f }.Validate(), Is.Not.Null);
        }
    }

    public class HumVoicingTests
    {
        [Test]
        public void HumRisesWithIntensityAndCouplingAndTheBeatChanges()
        {
            Assert.That(HumVoicing.Frequency(0f, 0f), Is.EqualTo(40f).Within(1e-4f));
            Assert.That(HumVoicing.Frequency(1f, 1f), Is.GreaterThan(HumVoicing.Frequency(0.5f, 0.2f)));
            Assert.That(HumVoicing.BeatHz(0f, 0f), Is.EqualTo(1.2f).Within(1e-3f), "slow beating against the piano's low E");
            Assert.That(HumVoicing.BeatHz(0f, 0f), Is.Not.EqualTo(HumVoicing.BeatHz(1f, 0f)).Within(0.01f), "audible change of the beating");
            Assert.That(HumVoicing.Level(1f), Is.GreaterThan(HumVoicing.Level(0f)));
        }
    }
}
