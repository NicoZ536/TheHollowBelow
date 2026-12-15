using HollowBelow.AI.Brain;
using HollowBelow.AI.Creatures;
using NUnit.Framework;

using HollowBelow.Gameplay;

namespace HollowBelow.AI.Tests
{
    public sealed class CreatureTests
    {
        [Test]
        public void ListenerIsBlindToASilentLitPlayer()
        {
            var s = new AIScenario(CreatureProfile.DefaultListener(), Vec3.zero, Vec3.forward);
            s.Player.SetPosition(new Vec3(0, 0, 4));
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            s.Run(5f);
            Assert.That(s.Brain.Awareness.Suspicion01, Is.Zero);
        }

        [Test]
        public void ListenerFreezesToListenBeforeMovingToASound()
        {
            var s = new AIScenario(CreatureProfile.DefaultListener(), Vec3.zero, Vec3.forward);
            s.Player.SetPosition(new Vec3(40, 0, 40));
            s.Noise(new Vec3(0, 0, 9), 7f);
            s.Run(0.9f);
            Assert.That(((ListenerBehaviour)s.Brain.Behaviour).IsListening, Is.True);
            Assert.That(s.Agent.Position, Is.EqualTo(Vec3.zero), "frozen while listening");
            s.Run(6f);
            Assert.That(s.Agent.Position.z, Is.GreaterThan(2f), "then creeps towards the sound");
        }

        [Test]
        public void ListenerDoesNotAttackAFrozenPlayerButLungesAtNoiseNearby()
        {
            var s = new AIScenario(CreatureProfile.DefaultListener(), Vec3.zero, Vec3.forward);
            s.Player.SetPosition(new Vec3(0, 0, 2.2f));
            s.Brain.Awareness.ForceDetect(s.Player.Signature.Position, 0f);
            s.Run(4f);
            Assert.That(s.Player.Vitals.Health, Is.EqualTo(100f), "silent player is not attacked");

            s.Player.SetPosition(new Vec3(0, 0, 2.5f));
            float hit = s.RunUntil(() => s.Player.Vitals.Health < 100f, 4f, () => s.Noise(s.Player.Signature.Position, 7f));
            Assert.That(hit, Is.GreaterThan(0f), "noisy player gets grabbed");
        }

        [Test]
        public void ListenerChaseCollapsesWhenSoundsStop()
        {
            var s = new AIScenario(CreatureProfile.DefaultListener(), Vec3.zero, Vec3.forward);
            s.Player.SetPosition(new Vec3(0, 0, 3.5f));
            s.Noise(new Vec3(0, 0, 3.5f), 16f, NoiseKind.Sprint);
            s.Run(0.2f);
            Assert.That(s.Brain.State, Is.EqualTo(EnemyStateId.Chase).Or.EqualTo(EnemyStateId.Attack));
            s.Player.SetPosition(new Vec3(30, 0, 30));
            Assert.That(s.RunUntil(() => s.Brain.State == EnemyStateId.Search, 8f), Is.GreaterThan(0f));
        }

        [Test]
        public void WatcherFreezesWhileObservedAndMovesWhenUnobserved()
        {
            var s = new AIScenario(CreatureProfile.DefaultWatcher(), new Vec3(0, 0, 12), Vec3.back);
            s.World.Ambient = 0.6f; // lit corridor: the player can see it
            s.Player.SetPosition(Vec3.zero);
            s.Player.Look(Vec3.forward);
            s.Brain.Awareness.ForceDetect(Vec3.zero, 0f);
            s.Run(0.3f);
            Vec3 start = s.Agent.Position;
            s.Run(4f);
            Assert.That(((WatcherBehaviour)s.Brain.Behaviour).IsFrozen, Is.True);
            Assert.That(Vec3.Distance(start, s.Agent.Position), Is.LessThan(0.01f), "statue while watched");
            Assert.That(s.StressReceived, Is.GreaterThan(0f), "being watched is stressful");

            s.Player.Look(Vec3.back);
            s.Run(3f);
            Assert.That(Vec3.Distance(start, s.Agent.Position), Is.GreaterThan(1f), "moves when unobserved");
        }

        [Test]
        public void WatcherAttacksOnlyFromBehindThenRetreats()
        {
            var s = new AIScenario(CreatureProfile.DefaultWatcher(), new Vec3(0, 0, -10), Vec3.forward, new[] { new Vec3(0, 0, -30) });
            s.World.Ambient = 0.6f;
            s.Player.SetPosition(Vec3.zero);
            s.Player.Look(Vec3.forward); // back turned to the watcher
            s.Brain.Awareness.ForceDetect(Vec3.zero, 0f);
            float hit = s.RunUntil(() => s.Player.Vitals.Health < 100f, 20f);
            Assert.That(hit, Is.GreaterThan(0f), "attacked from behind");
            Assert.That(s.RunUntil(() => s.Brain.State == EnemyStateId.Retreat, 3f), Is.GreaterThan(0f));
        }

        [Test]
        public void WatcherNeverAttacksWhileLookedAt()
        {
            var s = new AIScenario(CreatureProfile.DefaultWatcher(), new Vec3(0, 0, 1.2f), Vec3.back);
            s.World.Ambient = 0.6f;
            s.Player.SetPosition(Vec3.zero);
            s.Player.Look(Vec3.forward);
            s.Brain.Awareness.ForceDetect(Vec3.zero, 0f);
            s.Run(6f);
            Assert.That(s.Player.Vitals.Health, Is.EqualTo(100f));
        }

        [Test]
        public void WatcherRetreatsFromSustainedFlashlight()
        {
            var s = new AIScenario(CreatureProfile.DefaultWatcher(), new Vec3(0, 0, 8), Vec3.back, new[] { new Vec3(0, 0, 40) });
            s.Player.SetPosition(Vec3.zero);
            s.Player.Look(Vec3.forward);
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            s.Brain.Awareness.ForceDetect(Vec3.zero, 0f);
            s.Run(6f);
            Assert.That(s.Brain.RetreatRequested || s.Brain.State == EnemyStateId.Retreat, Is.True);
            s.Player.Look(Vec3.back);
            s.Run(3f);
            Assert.That(s.Agent.Position.z, Is.GreaterThan(9f), "withdraws once the player looks away");
        }

        [Test]
        public void WatcherKnowsThePlayerAtHighCoupling()
        {
            var s = new AIScenario(CreatureProfile.DefaultWatcher(), new Vec3(0, 0, -40), Vec3.back);
            s.World.AddWall(-50, -20, 50, -20);
            s.Player.SetPosition(Vec3.zero);
            s.Run(1f);
            Assert.That(s.Brain.Awareness.IsDetected, Is.False);
            s.Environment.Coupling = () => 0.8f;
            s.Run(0.3f);
            Assert.That(s.Brain.Awareness.IsDetected, Is.True);
        }

        [Test]
        public void HunterSometimesStalksBeforeChasing()
        {
            int stalked = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var s = new AIScenario(CreatureProfile.DefaultHunter(), Vec3.zero, Vec3.forward, null, seed);
                s.World.Ambient = 1f;
                s.Player.SetPosition(new Vec3(0, 0, 20));
                s.Player.Look(Vec3.forward);
                if (s.RunUntil(() => s.Brain.State == EnemyStateId.Stalk, 8f) > 0f)
                {
                    stalked++;
                }
            }

            Assert.That(stalked, Is.GreaterThan(0).And.LessThan(12), "unpredictable: some encounters start with stalking");
        }

        [Test]
        public void CreaturesDifferInBehaviourNotJustTuning()
        {
            Assert.That(CreatureBehaviour.Create(CreatureKind.Listener), Is.TypeOf<ListenerBehaviour>());
            Assert.That(CreatureBehaviour.Create(CreatureKind.Watcher), Is.TypeOf<WatcherBehaviour>());
            Assert.That(CreatureBehaviour.Create(CreatureKind.Hunter), Is.TypeOf<HunterBehaviour>());
            Assert.That(CreatureProfile.DefaultListener().Senses.SightEnabled, Is.False);
            Assert.That(CreatureProfile.DefaultWatcher().Attack.RequiresUnobserved, Is.True);
            Assert.That(CreatureProfile.DefaultHunter().TracksTrail, Is.True);
        }
    }
}
