// QA fault-case tests for enemy AI (Owner: qa-integration). Black-box against HollowBelow.AI.Brain using
// gameplay-ai's own test simulation (AISimulation.cs, included by path).
// Project brief: "Was passiert, wenn ein Gegner sein Ziel verliert?" gameplay-ai already tests losing sight;
// these add the target disappearing entirely (level change / despawn) and an unreachable last known position.
#if THB_HAS_AI_SIM
using System;
using HollowBelow.AI;
using HollowBelow.AI.Creatures;
using HollowBelow.AI.Tests;
using HollowBelow.Gameplay;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class EnemyAiFaultTests
    {
        private static AIScenario ChasingHunter(float searchSeconds = 10f)
        {
            CreatureProfile profile = CreatureProfile.DefaultHunter();
            profile.SearchDurationSeconds = searchSeconds;
            profile.TracksTrail = false;
            var s = new AIScenario(profile, Vec3.zero, Vec3.forward, new[] { Vec3.zero, new Vec3(-10, 0, 0) });
            s.Player.SetPosition(new Vec3(0, 0, 8));
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            Assert.That(s.RunUntil(() => s.Brain.Awareness.IsDetected, 3f), Is.GreaterThan(0f), "setup: hunter must detect the player");
            return s;
        }

        private static bool IsCalm(EnemyStateId st) =>
            st == EnemyStateId.Patrol || st == EnemyStateId.Idle || st == EnemyStateId.Retreat;

        private static void AssertSane(AIScenario s)
        {
            var p = s.Agent.Position;
            Assert.That(float.IsNaN(p.x) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.z), Is.False,
                "enemy position became NaN/Infinity");
        }

        [Test]
        public void TargetDisappears_LevelChangeOrDespawn_NoExceptionAndEnemyCalmsDown()
        {
            var s = ChasingHunter();
            s.Player.Exists = false; // player entity gone (zone unloaded, death screen, level change)
            float t = -1f;
            Assert.DoesNotThrow(() => t = s.RunUntil(() => IsCalm(s.Brain.State), 60f));
            Assert.That(t, Is.GreaterThan(0f), "enemy stuck in " + s.Brain.State + " without a target");
            Assert.That(s.Brain.HasPlayer, Is.False);
            AssertSane(s);
        }

        [Test]
        public void TargetReturnsAfterDisappearing_EnemyCanDetectAgain()
        {
            var s = ChasingHunter();
            s.Player.Exists = false;
            s.RunUntil(() => IsCalm(s.Brain.State), 60f);
            s.Player.Exists = true;
            s.Player.SetPosition(new Vec3(0, 0, 6));
            Assert.That(s.RunUntil(() => s.Brain.Awareness.IsDetected, 5f), Is.GreaterThan(0f),
                "after a level change back the enemy must still perceive the player");
        }

        [Test]
        public void UnreachableLastKnownPosition_DoesNotTrapTheEnemy()
        {
            var s = ChasingHunter(searchSeconds: 8f);
            var hidden = new Vec3(60, 0, 80);
            s.World.AddWall(-20, 12, 20, 12);
            s.Player.Signature.FlashlightOn = false;
            s.Player.SetPosition(hidden);
            // Make every point the brain might want to reach near the escape route unreachable.
            s.Agent.IsBlocked = p => p.z > 11.5f;
            float t = -1f;
            Assert.DoesNotThrow(() => t = s.RunUntil(() => IsCalm(s.Brain.State), 60f));
            Assert.That(t, Is.GreaterThan(0f), "enemy trapped in " + s.Brain.State + " with an unreachable target");
            AssertSane(s);
        }

        [Test]
        public void DisabledDuringChase_RecoversWithoutLosingConsistency()
        {
            var s = ChasingHunter();
            s.Brain.Disable(2f);
            Assert.DoesNotThrow(() => s.Run(3f));
            Assert.That(s.Brain.IsDisabled, Is.False);
            Assert.DoesNotThrow(() => s.Run(5f));
            AssertSane(s);
        }
    }
}
#endif
