using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Creatures;
using HollowBelow.AI.Director;
using HollowBelow.AI.Horror;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay;
using NUnit.Framework;

namespace HollowBelow.AI.Tests
{
    public sealed class DirectorAndHorrorTests
    {
        private sealed class RecordingExecutor : IHorrorExecutor
        {
            public RecordingExecutor(HorrorEventKind kind) { Kind = kind; }
            public HorrorEventKind Kind { get; }
            public bool Possible = true;
            public readonly List<string> Fired = new List<string>();
            public bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation) => Possible;
            public bool Execute(HorrorEventDefinition definition, in HorrorSituation situation)
            {
                Fired.Add(definition.Id);
                return true;
            }
        }

        private sealed class Flags : IFlagPort
        {
            public readonly HashSet<string> Set = new HashSet<string>();
            public bool GetFlag(string flagId) => Set.Contains(flagId);
            public void SetFlag(string flagId, bool value) { if (value) { Set.Add(flagId); } else { Set.Remove(flagId); } }
        }

        private static (AIDirector director, AIScenario scenario, EnemyBrain extra) DirectorWithTwoEnemies()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), new Vec3(0, 0, 0), Vec3.forward, new[] { Vec3.zero, new Vec3(5, 0, 0) });
            var agent2 = new SimNavAgent(new Vec3(40, 0, 0), Vec3.forward);
            var extra = new EnemyBrain("enemy.listener", CreatureProfile.DefaultListener(), new ListenerBehaviour(), agent2, s.Environment, null, new DeterministicRandom(3), null, new Vec3(40, 0, 0));
            var director = new AIDirector(new AIClock(), s.Bus, new DeterministicRandom(2));
            director.Register(s.Brain);
            director.Register(extra);
            return (director, s, extra);
        }

        [Test]
        public void DirectorTimeSlicesPerception()
        {
            var (director, s, extra) = DirectorWithTwoEnemies();
            director.PerceptionUpdatesPerFrame = 1;
            director.Tick(0.033f); // first frame: both start fresh
            for (int frame = 0; frame < 6; frame++)
            {
                director.Tick(0.033f);
                Assert.That(s.Brain.PerceptionAge, Is.Not.EqualTo(extra.PerceptionAge).Within(1e-4f), "one enemy per frame");
                Assert.That(System.Math.Max(s.Brain.PerceptionAge, extra.PerceptionAge), Is.LessThan(0.07f), "each refreshed every 2 frames");
            }
        }

        [Test]
        public void DirectorLimitsActiveEnemies()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vec3.zero, Vec3.forward);
            var director = new AIDirector(new AIClock(), null, null);
            for (int i = 0; i < AIDirector.MaxActiveEnemies; i++)
            {
                var brain = new EnemyBrain("enemy.e" + i, CreatureProfile.DefaultHunter(), new HunterBehaviour(), new SimNavAgent(Vec3.zero, Vec3.forward), s.Environment, null, new DeterministicRandom(i), null, Vec3.zero);
                Assert.That(director.Register(brain), Is.True);
            }

            Assert.That(director.Register(s.Brain), Is.False);
        }

        [Test]
        public void ThreatRisesImmediatelyAndFallsWithDelay()
        {
            var (director, s, _) = DirectorWithTwoEnemies();
            using var threat = new Gameplay.Tests.EventRecorder<ThreatTierChanged>(s.Bus);
            s.Brain.StartChaseSequence();
            s.Player.SetPosition(new Vec3(0, 0, 30));
            for (int i = 0; i < 10; i++)
            {
                director.Tick(0.033f);
                s.Agent.Step(0.033f);
            }

            Assert.That(director.CurrentThreat, Is.EqualTo(ThreatTier.Hunting));
            s.Brain.Disable(0f);
            director.Tick(0.1f);
            Assert.That(director.CurrentThreat, Is.EqualTo(ThreatTier.Hunting), "no instant drop");
            for (int i = 0; i < 30; i++)
            {
                director.Tick(0.1f);
            }

            Assert.That(director.CurrentThreat, Is.EqualTo(ThreatTier.None));
            Assert.That(threat.Events.Count, Is.EqualTo(2));
        }

        [Test]
        public void DirectorHintsIdleDistantCreatureDuringBuildUpButNotExactly()
        {
            var (director, s, _) = DirectorWithTwoEnemies();
            director.Pacing = () => PacingPhase.BuildUp;
            director.MenaceHintAfterSecondsBuildUp = 5f;
            s.Player.SetPosition(new Vec3(100, 0, 100));
            for (int i = 0; i < 200 && !s.Brain.Awareness.HasPendingStimulus; i++)
            {
                director.Tick(0.05f);
                s.Agent.Step(0.05f);
            }

            Assert.That(s.Brain.Awareness.HasPendingStimulus || s.Brain.State == EnemyStateId.Investigate, Is.True);
            float error = GameplayMath.FlatDistance(s.Brain.Awareness.LastKnownPosition, s.Player.Signature.Position);
            Assert.That(error, Is.InRange(7.9f, 18.1f), "only a vague area");
        }

        [Test]
        public void RecoveryPullsLingeringCreaturesAway()
        {
            var (director, s, _) = DirectorWithTwoEnemies();
            director.Pacing = () => PacingPhase.Recovery;
            s.Player.SetPosition(new Vec3(0, 0, -8));
            s.Player.Look(Vec3.back);
            director.Tick(0.05f);
            director.Tick(0.05f);
            Assert.That(s.Brain.RetreatRequested, Is.True);
        }

        [Test]
        public void StoryBinderAppliesCommandsToTargetedEnemies()
        {
            var (director, s, extra) = DirectorWithTwoEnemies();
            var binder = new EnemyStoryBinder(director);
            binder.Add(new EnemyReaction { StoryId = "trigger.z3_lights_out", EnemyId = "enemy.test", Command = EnemyCommand.StartChase });
            binder.Add(new EnemyReaction { StoryId = "beat.act2_trap", EnemyId = "", Command = EnemyCommand.Disable, Duration = 0f });
            Assert.That(binder.Handle("trigger.z3_lights_out"), Is.EqualTo(1));
            Assert.That(s.Brain.IsChaseSequence, Is.True);
            Assert.That(extra.IsChaseSequence, Is.False);
            Assert.That(binder.Handle("beat.act2_trap"), Is.EqualTo(2));
            Assert.That(s.Brain.IsDisabled && extra.IsDisabled, Is.True);
            Assert.That(binder.Handle("unknown"), Is.Zero);
        }

        [Test]
        public void PacingCyclesThroughPhasesAndEncountersForcePeak()
        {
            var config = new PacingConfig { CalmMinSeconds = 10, CalmMaxSeconds = 10, BuildUpMinSeconds = 10, BuildUpMaxSeconds = 10, RecoveryMinSeconds = 10, RecoveryMaxSeconds = 10, PeakMinSeconds = 3 };
            var pacing = new PacingModel(config, new DeterministicRandom(1), null);
            Assert.That(pacing.Phase, Is.EqualTo(PacingPhase.Calm));
            pacing.Tick(11f, ThreatTier.None);
            Assert.That(pacing.Phase, Is.EqualTo(PacingPhase.BuildUp));
            pacing.Tick(11f, ThreatTier.None);
            Assert.That(pacing.PeakDue, Is.True);
            pacing.NotifyScare(true);
            Assert.That(pacing.Phase, Is.EqualTo(PacingPhase.Peak));
            pacing.Tick(4f, ThreatTier.None);
            pacing.Tick(4f, ThreatTier.None);
            Assert.That(pacing.Phase, Is.EqualTo(PacingPhase.Recovery));
            pacing.Tick(1f, ThreatTier.Hunting);
            Assert.That(pacing.Phase, Is.EqualTo(PacingPhase.Peak), "a real encounter is always a peak");
        }

        private static HorrorEventDirector NewHorror(out RecordingExecutor figure, out RecordingExecutor flicker, out EventBus bus, Flags flags = null)
        {
            bus = new EventBus();
            var pacing = new PacingModel(new PacingConfig { CalmMinSeconds = 20, CalmMaxSeconds = 20, BuildUpMinSeconds = 120, BuildUpMaxSeconds = 120, RecoveryMinSeconds = 60, RecoveryMaxSeconds = 60 }, new DeterministicRandom(4), bus);
            var horror = new HorrorEventDirector(pacing, new DeterministicRandom(9), bus, flags);
            figure = new RecordingExecutor(HorrorEventKind.CorridorFigure);
            flicker = new RecordingExecutor(HorrorEventKind.LightFlicker);
            horror.RegisterExecutor(figure);
            horror.RegisterExecutor(flicker);
            horror.AddDefinition(new HorrorEventDefinition { Id = "horror.flicker", Kind = HorrorEventKind.LightFlicker, CooldownSeconds = 20f });
            horror.AddDefinition(new HorrorEventDefinition { Id = "horror.figure_minor", Kind = HorrorEventKind.CorridorFigure, CooldownSeconds = 20f });
            horror.AddDefinition(new HorrorEventDefinition { Id = "horror.figure_major", Kind = HorrorEventKind.CorridorFigure, Major = true, OneShot = true, StressAmount = 0.3f });
            return horror;
        }

        private static void Run(HorrorEventDirector horror, float seconds, ThreatTier threat = ThreatTier.None)
        {
            var situation = new HorrorSituation { Threat = threat, ZoneId = "zone.z1" };
            for (float t = 0; t < seconds; t += 0.5f)
            {
                horror.Tick(0.5f, situation);
            }
        }

        [Test]
        public void NoRandomEventsDuringCalmOrRecovery()
        {
            HorrorEventDirector horror = NewHorror(out RecordingExecutor figure, out RecordingExecutor flicker, out _);
            Run(horror, 19f);
            Assert.That(figure.Fired.Count + flicker.Fired.Count, Is.Zero, "calm stays calm");
        }

        [Test]
        public void BuildUpHasSpacedMinorEventsThenOneMajorPeak()
        {
            HorrorEventDirector horror = NewHorror(out RecordingExecutor figure, out RecordingExecutor flicker, out EventBus bus);
            var times = new List<float>();
            float now = 0f;
            bus.Subscribe<HorrorEventFired>(e => times.Add(now));
            var situation = new HorrorSituation { ZoneId = "zone.z1" };
            for (; now < 200f; now += 0.5f)
            {
                horror.Tick(0.5f, situation);
            }

            int minor = flicker.Fired.Count + figure.Fired.FindAll(id => id == "horror.figure_minor").Count;
            Assert.That(minor, Is.InRange(1, 5), "a few minor events during a 2-minute build-up");
            for (int i = 1; i < times.Count; i++)
            {
                Assert.That(times[i] - times[i - 1], Is.GreaterThanOrEqualTo(19.9f), "events are spaced out");
            }

            Assert.That(figure.Fired, Does.Contain("horror.figure_major"));
            Assert.That(horror.Pacing.Phase, Is.EqualTo(PacingPhase.Peak).Or.EqualTo(PacingPhase.Recovery));
        }

        [Test]
        public void NoRandomEventsDuringEncounters()
        {
            HorrorEventDirector horror = NewHorror(out RecordingExecutor figure, out RecordingExecutor flicker, out _);
            Run(horror, 150f, ThreatTier.Searching);
            Assert.That(figure.Fired.Count + flicker.Fired.Count, Is.Zero);
        }

        [Test]
        public void ScriptedEventsFireOnTheirTriggerAndWaitUntilStageable()
        {
            var flags = new Flags();
            HorrorEventDirector horror = NewHorror(out RecordingExecutor figure, out _, out _, flags);
            var outage = new RecordingExecutor(HorrorEventKind.PowerOutage) { Possible = false };
            horror.RegisterExecutor(outage);
            horror.AddDefinition(new HorrorEventDefinition { Id = "horror.z2_blackout", Kind = HorrorEventKind.PowerOutage, Scripted = true, OneShot = true, TriggerIds = { "trigger.z2_morgue_entry" }, RequiredFlags = { "flag.never_checked_for_scripted" } });
            Assert.That(horror.OnStoryTrigger("trigger.z2_morgue_entry"), Is.EqualTo(1));
            Run(horror, 2f);
            Assert.That(outage.Fired, Is.Empty, "not stageable yet");
            outage.Possible = true;
            Run(horror, 1f);
            Assert.That(outage.Fired, Is.EqualTo(new[] { "horror.z2_blackout" }));
            Assert.That(horror.OnStoryTrigger("trigger.z2_morgue_entry"), Is.Zero, "one-shot");
        }

        [Test]
        public void FlagsAndZonesGateRandomEvents()
        {
            var flags = new Flags();
            var bus = new EventBus();
            var pacing = new PacingModel(new PacingConfig { CalmMinSeconds = 1, CalmMaxSeconds = 1, BuildUpMinSeconds = 300, BuildUpMaxSeconds = 300 }, new DeterministicRandom(1), bus);
            var horror = new HorrorEventDirector(pacing, new DeterministicRandom(2), bus, flags);
            var glimpse = new RecordingExecutor(HorrorEventKind.CreatureGlimpse);
            horror.RegisterExecutor(glimpse);
            horror.AddDefinition(new HorrorEventDefinition { Id = "horror.glimpse", Kind = HorrorEventKind.CreatureGlimpse, RequiredFlags = { "flag.met_listener" }, ZoneIds = { "zone.z2" }, CooldownSeconds = 1f });
            var situation = new HorrorSituation { ZoneId = "zone.z2" };
            for (int i = 0; i < 200; i++) { horror.Tick(0.5f, situation); }
            Assert.That(glimpse.Fired, Is.Empty);
            flags.SetFlag("flag.met_listener", true);
            situation.ZoneId = "zone.z1";
            for (int i = 0; i < 200; i++) { horror.Tick(0.5f, situation); }
            Assert.That(glimpse.Fired, Is.Empty);
            situation.ZoneId = "zone.z2";
            for (int i = 0; i < 200; i++) { horror.Tick(0.5f, situation); }
            Assert.That(glimpse.Fired, Is.Not.Empty);
        }

        [Test]
        public void OneShotsPersistAcrossSaves()
        {
            HorrorEventDirector horror = NewHorror(out RecordingExecutor figure, out _, out _);
            var situation = new HorrorSituation { ZoneId = "zone.z1" };
            for (int i = 0; i < 400; i++) { horror.Tick(0.5f, situation); }
            Assert.That(figure.Fired, Does.Contain("horror.figure_major"));

            HorrorEventDirector restored = NewHorror(out RecordingExecutor figure2, out _, out _);
            var section = new Core.Save.SaveSection(1);
            horror.Capture(section);
            restored.Restore(section);
            for (int i = 0; i < 1600; i++) { restored.Tick(0.5f, situation); }
            Assert.That(figure2.Fired, Does.Not.Contain("horror.figure_major"));
        }
    }
}
