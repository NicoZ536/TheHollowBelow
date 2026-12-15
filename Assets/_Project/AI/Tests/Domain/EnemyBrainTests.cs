using HollowBelow.AI.Brain;
using HollowBelow.AI.Creatures;
using HollowBelow.Contracts.Perception;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Hiding;
using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.AI.Tests
{
    public sealed class EnemyBrainTests
    {
        private static void AssertNoTeleport(AIScenario s, float maxSpeed)
        {
            Assert.That(s.Agent.MaxStepObserved, Is.LessThanOrEqualTo(maxSpeed * AIScenario.Dt * 1.01f + 1e-4f), "enemy moved faster than its speed allows");
        }

        [Test]
        public void PatrolsRouteWithDwellAndWithoutTeleporting()
        {
            var route = new[] { new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(10, 0, 10) };
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward, route);
            s.Player.SetPosition(new Vector3(-80, 0, -80));
            s.Run(40f);
            Assert.That(s.Brain.State, Is.EqualTo(EnemyStateId.Patrol));
            Assert.That(s.Agent.Position, Is.Not.EqualTo(Vector3.zero));
            AssertNoTeleport(s, s.Brain.Profile.PatrolSpeed * 1.2f);
        }

        [Test]
        public void HunterSpotsLitPlayerChasesAndAttacks()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            s.Player.SetPosition(new Vector3(0, 0, 10));
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            s.Player.Look(Vector3.back);
            float detect = s.RunUntil(() => s.Brain.State == EnemyStateId.Chase || s.Brain.State == EnemyStateId.Stalk, 3f);
            Assert.That(detect, Is.GreaterThan(0f), "detected the lit player within 3 s");
            float hit = s.RunUntil(() => s.Player.Vitals.Health < 100f, 15f);
            Assert.That(hit, Is.GreaterThan(0f), "attacked the player");
            AssertNoTeleport(s, s.Brain.Profile.ChaseSpeed * 1.4f);
        }

        [Test]
        public void DarkCrouchedStillPlayerAtDistanceStaysUnseen()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            s.Player.SetPosition(new Vector3(0, 0, 12));
            s.Player.Signature.IsCrouching = true;
            s.Run(5f);
            Assert.That(s.Brain.Awareness.Suspicion01, Is.LessThan(0.2f));
            Assert.That(s.Brain.State, Is.Not.EqualTo(EnemyStateId.Chase));
        }

        [Test]
        public void PlayerOutsideViewConeIsNotSeen()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            s.Player.SetPosition(new Vector3(0, 0, -8));
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            s.Player.Look(Vector3.left);
            s.Run(3f);
            Assert.That(s.Brain.Awareness.IsDetected, Is.False);
        }

        [Test]
        public void HearingANoiseLeadsToInvestigationOfThatArea()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            s.Player.SetPosition(new Vector3(30, 0, 30));
            s.Noise(new Vector3(8, 0, 0), 14f, NoiseCategory.ObjectImpact);
            float t = s.RunUntil(() => s.Brain.State == EnemyStateId.Investigate || s.Brain.State == EnemyStateId.Search, 1f);
            Assert.That(t, Is.GreaterThan(0f));
            s.Run(6f);
            Assert.That(Vector3.Distance(s.Agent.Position, new Vector3(8, 0, 0)), Is.LessThan(4.5f), "went to the sound");
        }

        [Test]
        public void WallsMuffleSounds()
        {
            var open = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            var walled = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            walled.World.AddWall(-5, 4, 5, 4);
            walled.World.AddWall(-5, 5, 5, 5);
            foreach (AIScenario s in new[] { open, walled })
            {
                s.Player.SetPosition(new Vector3(40, 0, 40));
                s.Noise(new Vector3(0, 0, 8), 9f);
                s.Run(0.2f);
            }

            Assert.That(open.Brain.Awareness.Suspicion01, Is.GreaterThan(walled.Brain.Awareness.Suspicion01));
        }

        [Test]
        public void LosingSightLeadsToSearchThenGivingUp()
        {
            CreatureProfile profile = CreatureProfile.DefaultHunter();
            profile.SearchDurationSeconds = 12f;
            profile.TracksTrail = false;
            var s = new AIScenario(profile, Vector3.zero, Vector3.forward, new[] { Vector3.zero, new Vector3(-10, 0, 0) });
            s.Player.SetPosition(new Vector3(0, 0, 8));
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            Assert.That(s.RunUntil(() => s.Brain.Awareness.IsDetected, 3f), Is.GreaterThan(0f));

            // Player slips away behind a wall and goes dark.
            s.World.AddWall(-20, 12, 20, 12);
            s.Player.Signature.FlashlightOn = false;
            s.Player.SetPosition(new Vector3(60, 0, 80));
            Assert.That(s.RunUntil(() => s.Brain.State == EnemyStateId.Search, 15f), Is.GreaterThan(0f));
            float gaveUp = s.RunUntil(() => s.Brain.State == EnemyStateId.Patrol || s.Brain.State == EnemyStateId.Retreat || s.Brain.State == EnemyStateId.Idle, 40f);
            Assert.That(gaveUp, Is.GreaterThan(0f), "search ends");
        }

        [Test]
        public void HunterFollowsFreshTrailDuringSearch()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            for (int i = 0; i <= 20; i++)
            {
                s.Trail.Record(new Vector3(i, 0, 10), 0f, false);
            }

            s.Player.SetPosition(new Vector3(60, 0, 60));
            s.Brain.Awareness.ForceDetect(new Vector3(0, 0, 10), 0f);
            s.Brain.Awareness.CalmDown(0.65f);
            s.Run(0.5f);
            Assert.That(s.Brain.State, Is.EqualTo(EnemyStateId.Search));
            s.Run(14f);
            Assert.That(s.Agent.Position.x, Is.GreaterThan(10f), "moved along the trail");
        }

        [Test]
        public void WitnessedHidingSpotIsSearchedAndPlayerIsPulledOut()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            var locker = new HidingSpotModel("hide.locker", HidingSpotKind.Locker, new Vector3(0, 0, 9), new Vector3(0, 0, 8.2f), null);
            s.Hiding.Register(locker);
            s.Player.SetPosition(new Vector3(0, 0, 9));
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            s.Run(0.4f);
            Assert.That(s.Brain.Awareness.HasVisual, Is.True);

            locker.BeginEnter(false);
            s.Player.Signature.IsHidden = true;
            s.Player.Signature.FlashlightOn = false;
            s.Run(0.3f);
            Assert.That(locker.EntryWitnessed, Is.True);

            float found = s.RunUntil(() => s.Player.Vitals.Health < 100f, 25f);
            Assert.That(found, Is.GreaterThan(0f), "hunter found and attacked the hidden player");
            Assert.That(locker.IsOccupied, Is.False, "player was dragged out");
        }

        [Test]
        public void UnwitnessedHidingIsSafeFromCreaturesThatDoNotCheckSpots()
        {
            CreatureProfile profile = CreatureProfile.DefaultHunter();
            profile.ChecksHidingSpots = false;
            profile.SearchDurationSeconds = 10f;
            var s = new AIScenario(profile, new Vector3(0, 0, -15), Vector3.forward);
            var locker = new HidingSpotModel("hide.closet", HidingSpotKind.Closet, new Vector3(2, 0, 2), new Vector3(2, 0, 1), null);
            s.Hiding.Register(locker);
            locker.BeginEnter(true);
            s.Player.SetPosition(new Vector3(2, 0, 2));
            s.Player.Signature.IsHidden = true;
            s.Noise(Vector3.zero, 20f);
            s.Run(15f);
            Assert.That(s.Player.Vitals.Health, Is.EqualTo(100f));
            Assert.That(locker.IsOccupied, Is.True);
        }

        [Test]
        public void ChangedDoorMakesTheCreatureSuspicious()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            var door = new OpenableModel("door.ward", OpenableKind.Door, new Vector3(0, 0, 8), null);
            s.Doors.Register(door);
            s.Player.SetPosition(new Vector3(50, 0, 50));
            s.Run(0.5f);
            Assert.That(s.Brain.Awareness.Suspicion01, Is.Zero);
            door.PlayerInteract(null, true);
            s.Run(0.3f);
            Assert.That(s.Brain.Awareness.Suspicion01, Is.GreaterThan(0.2f));
            Assert.That(s.Brain.State, Is.EqualTo(EnemyStateId.Investigate));
        }

        [Test]
        public void HunterBreaksBarricadedDoorDuringChase()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            var door = new OpenableModel("door.barricade", OpenableKind.Door, new Vector3(0, 0, 4), new OpenableConfig { BreakHealth = 3f })
            {
                Lock = OpenableLock.Barricaded,
                Breakable = true
            };
            s.Doors.Register(door);
            s.Player.SetPosition(new Vector3(0, 0, 14));
            s.Brain.StartChaseSequence();
            float broken = s.RunUntil(() => door.IsBroken, 10f);
            Assert.That(broken, Is.GreaterThan(1.5f), "breaking takes several hits");
            Assert.That(door.LastActor, Is.EqualTo(OpenableActor.Enemy));
        }

        [Test]
        public void ChaseSequenceKeepsChasingWithoutSightAndCanEnd()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward, new[] { Vector3.zero });
            s.World.AddWall(-30, 5, 30, 5);
            s.Player.SetPosition(new Vector3(0, 0, 25));
            s.Brain.StartChaseSequence();
            s.Run(8f, () => s.Player.SetPosition(s.Player.Signature.Position + new Vector3(0, 0, 5.5f * AIScenario.Dt)));
            Assert.That(s.Brain.State, Is.EqualTo(EnemyStateId.Chase));
            Assert.That(s.Agent.Position.z, Is.GreaterThan(20f), "kept chasing without line of sight");
            Assert.That(ChaseState.RubberBand(20f), Is.GreaterThan(1f));
            Assert.That(ChaseState.RubberBand(2f), Is.LessThan(1f));
            s.Brain.EndChaseSequence(true);
            s.Run(0.5f);
            Assert.That(s.Brain.State, Is.EqualTo(EnemyStateId.Retreat));
        }

        [Test]
        public void DisabledEnemyDoesNotActUntilEnabled()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            s.Player.SetPosition(new Vector3(0, 0, 5));
            s.Player.Signature.FlashlightOn = true;
            s.Player.Signature.FlashlightIntensity01 = 1f;
            s.Brain.Disable(3f);
            Vector3 start = s.Agent.Position;
            s.Run(2.5f);
            Assert.That(s.Brain.State, Is.EqualTo(EnemyStateId.Disabled));
            Assert.That(s.Agent.Position, Is.EqualTo(start));
            Assert.That(s.RunUntil(() => s.Brain.State == EnemyStateId.Chase || s.Brain.State == EnemyStateId.Attack, 4f), Is.GreaterThan(0f));
        }

        [Test]
        public void EnemyIgnoresItsOwnNoises()
        {
            var s = new AIScenario(CreatureProfile.DefaultHunter(), Vector3.zero, Vector3.forward);
            s.Player.SetPosition(new Vector3(50, 0, 50));
            s.Bus.Publish(new NoiseEvent(new Vector3(1, 0, 1), 15f, NoiseCategory.Door, s.Brain.SourceId, false));
            s.Run(0.3f);
            Assert.That(s.Brain.Awareness.Suspicion01, Is.Zero);
        }
    }
}
