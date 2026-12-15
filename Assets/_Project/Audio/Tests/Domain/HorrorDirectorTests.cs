using System.Collections.Generic;
using System.Linq;
using HollowBelow.Audio.Domain;
using NUnit.Framework;

namespace HollowBelow.Audio.Tests
{
    public class HorrorDirectorTests
    {
        private static HorrorContext Quiet(float coupling = 0.5f) => new HorrorContext
        {
            Phase = PacingPhase.BuildUp,
            PhaseIntensity = 1f,
            Tension = 0.2f,
            Susceptibility = coupling,
            PlayerMoving = false,
            HasFlag = _ => true
        };

        private static List<HorrorDecision> Simulate(HorrorDirector director, HorrorContext context, float seconds, float step = 0.1f)
        {
            var decisions = new List<HorrorDecision>();
            for (float t = 0f; t < seconds; t += step)
            {
                var d = director.Update(context, step);
                if (d.HasValue) decisions.Add(d.Value);
            }
            return decisions;
        }

        [Test]
        public void ProducesEventsButRespectsMinimumGap()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(1));
            var times = new List<float>();
            float time = 0f;
            for (int i = 0; i < 36000; i++) // one hour at 0.1 s
            {
                time += 0.1f;
                if (director.Update(Quiet(0.8f), 0.1f).HasValue) times.Add(time);
            }
            Assert.That(times.Count, Is.GreaterThan(10), "director is not silent");
            for (int i = 1; i < times.Count; i++) Assert.That(times[i] - times[i - 1], Is.GreaterThanOrEqualTo(director.MinGapSeconds - 0.11f));
        }

        [Test]
        public void NothingDuringChaseSafeRoomDialogueOrSuppression()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(2));
            foreach (var mutate in new System.Func<HorrorContext, HorrorContext>[]
            {
                c => { c.ChaseActive = true; return c; },
                c => { c.InSafeRoom = true; return c; },
                c => { c.CriticalDialogueActive = true; return c; },
                c => { c.Suppressed = true; return c; },
            })
            {
                Assert.That(Simulate(director, mutate(Quiet(1f)), 600f), Is.Empty);
            }
        }

        [Test]
        public void NeverMasksAnAudibleCreature()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(3));
            var context = Quiet(1f);
            context.CreatureAudible = true;
            var decisions = Simulate(director, context, 3600f);
            Assert.That(decisions.All(d => d.Spec.Placement == HorrorPlacement.AmbientDropout), Is.True);
        }

        [Test]
        public void TrustBudgetLimitsPhantomShare()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(4)) { MinGapSeconds = 0f, BudgetRefillPerMinute = 1000f };
            var decisions = Simulate(director, Quiet(1f), 3600f, 0.5f);
            Assert.That(decisions.Count, Is.GreaterThan(20));
            // With no real cues reported, phantoms can never exceed the configured share for long:
            // ambiguous (real-source) events must fill the gaps.
            Assert.That(decisions.Count(d => d.Spec.Kind == HorrorEventKind.Ambiguous), Is.GreaterThan(decisions.Count / 4));
        }

        [Test]
        public void RealCuesRestoreTrust()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(5));
            for (int i = 0; i < 10; i++) director.RegisterRealCue();
            Assert.That(director.PhantomShare, Is.EqualTo(0f));
        }

        [Test]
        public void ShockEventsEnforceALull()
        {
            var shock = new HorrorEventSpec { Id = "shock", AudioEventId = "sfx.hor.x", Escalation = 3, CooldownSeconds = 0f, MaxTension = 1f };
            var director = new HorrorDirector(new[] { shock }, new ScriptedRandom(0f)) { MinGapSeconds = 0f, BudgetMax = 100f, BudgetRefillPerMinute = 6000f };
            var first = director.Update(Quiet(), 0.1f);
            Assert.That(first.HasValue, Is.True);
            Assert.That(director.LullRemaining, Is.EqualTo(director.LullAfterShockSeconds).Within(0.01f));
            Assert.That(Simulate(director, Quiet(), director.LullAfterShockSeconds - 1f), Is.Empty);
        }

        [Test]
        public void FlagsCouplingAndMovementGateEvents()
        {
            var catalog = HorrorCatalog.CreateDefault();
            var director = new HorrorDirector(catalog, new SystemRandomSource(6));
            var echo = catalog.First(s => s.Id == "player_echo_steps");
            var listenerPhantom = catalog.First(s => s.Id == "listener_click_phantom");
            var context = Quiet(0.9f);
            context.PlayerMoving = false;
            Assert.That(director.IsEligible(echo, context), Is.False, "echo steps need movement");
            context.PlayerMoving = true;
            Assert.That(director.IsEligible(echo, context), Is.True);
            context.HasFlag = _ => false;
            Assert.That(director.IsEligible(listenerPhantom, context), Is.False, "creature phantoms only after meeting it");
            context.HasFlag = _ => true;
            context.Susceptibility = 0.1f;
            Assert.That(director.IsEligible(listenerPhantom, context), Is.False, "needs susceptibility");
        }

        [Test]
        public void HighTensionSuppressesPhantoms()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(8));
            var context = Quiet(1f);
            context.Tension = 0.85f;
            Assert.That(Simulate(director, context, 1800f), Is.Empty);
        }

        [Test]
        public void PacingPhaseControlsBudget()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(9));
            foreach (var phase in new[] { PacingPhase.Peak, PacingPhase.Relief })
            {
                var context = Quiet(1f);
                context.Phase = phase;
                Assert.That(Simulate(director, context, 1800f), Is.Empty, phase.ToString());
            }
            var calm = Quiet(1f);
            calm.Phase = PacingPhase.Calm;
            var decisions = Simulate(director, calm, 3600f);
            Assert.That(decisions, Is.Not.Empty);
            Assert.That(decisions.All(d => d.Spec.Escalation == 1), Is.True, "calm allows only subtle events");
            Assert.That(HorrorDirector.MaxEscalation(new HorrorContext { Phase = PacingPhase.BuildUp, PhaseIntensity = 0.3f }), Is.EqualTo(2));
        }

        [Test]
        public void CatalogIdsAreUnique()
        {
            var ids = HorrorCatalog.CreateDefault().Select(s => s.Id).ToList();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
            foreach (var spec in HorrorCatalog.CreateDefault())
            {
                if (spec.Placement == HorrorPlacement.AmbientDropout) continue;
                Assert.That(new AudioCueSpec { Id = spec.AudioEventId }.Validate(), Is.Null, spec.Id);
            }
        }
    }
}
