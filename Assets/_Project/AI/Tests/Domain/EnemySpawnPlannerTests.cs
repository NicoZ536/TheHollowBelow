using System.Collections.Generic;
using HollowBelow.AI.Spawning;
using HollowBelow.Gameplay;
using NUnit.Framework;

namespace HollowBelow.AI.Tests
{
    public sealed class EnemySpawnPlannerTests
    {
        private static readonly string[] Known = { "enemy.listener", "enemy.watcher", "enemy.hunter" };

        private static SpawnMarker M(string id, string archetype, float x, string zone = "zone.z2_level1") =>
            new SpawnMarker(id, archetype, zone, new Vec3(x, 0, 0), 0f, string.Empty);

        [Test]
        public void SpawnsMarkersOfTheZoneOncePreferringVarietyAndRespectingBudget()
        {
            var planner = new EnemySpawnPlanner(4, Known);
            var markers = new List<SpawnMarker>
            {
                M("spawn.z2_listener_1", "enemy.listener", 20), M("spawn.z2_listener_2", "enemy.listener", 15), M("spawn.z2_listener_3", "enemy.listener", 25),
                M("spawn.z2_hunter_1", "enemy.hunter", 40), M("spawn.z2_watcher_1", "enemy.watcher", 60), M("spawn.z3_hunter_1", "enemy.hunter", 30, "zone.z3_clinical")
            };
            var result = new List<SpawnMarker>();
            Assert.That(planner.PlanZoneActivated("zone.z2_level1", markers, Vec3.zero, null, result), Is.EqualTo(4));
            var ids = result.ConvertAll(m => m.MarkerId);
            Assert.That(ids, Does.Contain("spawn.z2_hunter_1").And.Contain("spawn.z2_watcher_1"), "one of each archetype first");
            Assert.That(ids, Does.Contain("spawn.z2_listener_2"), "closest listener");
            Assert.That(ids, Does.Not.Contain("spawn.z3_hunter_1"), "other zone");

            Assert.That(planner.PlanZoneActivated("zone.z2_level1", markers, Vec3.zero, null, result), Is.Zero, "budget full, no duplicates");
        }

        [Test]
        public void SkipsMarkersNearOrVisibleToThePlayerAndUnknownArchetypes()
        {
            var planner = new EnemySpawnPlanner(4, Known);
            var markers = new List<SpawnMarker> { M("spawn.a", "enemy.hunter", 5), M("spawn.b", "enemy.hunter", 30), M("spawn.c", "enemy.tuner", 40), M("spawn.d", "enemy.listener", 50) };
            var result = new List<SpawnMarker>();
            planner.PlanZoneActivated("zone.z2_level1", markers, Vec3.zero, p => p.x > 45f, result);
            Assert.That(result.ConvertAll(m => m.MarkerId), Is.EqualTo(new[] { "spawn.b" }));
        }

        [Test]
        public void ZoneUnloadReleasesItsEnemiesAndScenePlacedEnemiesCount()
        {
            var planner = new EnemySpawnPlanner(4, Known) { ExternallyActive = 3 };
            var markers = new List<SpawnMarker> { M("spawn.x", "enemy.hunter", 30), M("spawn.y", "enemy.listener", 35) };
            var result = new List<SpawnMarker>();
            Assert.That(planner.PlanZoneActivated("zone.z2_level1", markers, Vec3.zero, null, result), Is.EqualTo(1));
            var despawn = new List<string>();
            Assert.That(planner.PlanZoneDeactivated("zone.z2_level1", despawn), Is.EqualTo(1));
            Assert.That(planner.ActiveCount, Is.EqualTo(3));
            Assert.That(planner.IsActive(despawn[0]), Is.False);
        }
    }
}
