using System.Collections.Generic;
using HollowBelow.AI.Engine;
using HollowBelow.AI.Spawning;
using HollowBelow.Contracts.Testing;
using HollowBelow.Contracts.World;
using HollowBelow.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.Gameplay.ContractTests
{
    /// <summary>Spawn path from world markers (Contracts.World.IEnemySpawnMarkers via FakeEnemySpawnMarkers) to the planner (G-12).</summary>
    public sealed class EnemySpawnMarkerTests
    {
        private static FakeEnemySpawnMarkers World()
        {
            var fake = new FakeEnemySpawnMarkers();
            // 90° yaw about Y: (0, sin45°, 0, cos45°)
            fake.Add(new EnemySpawnMarker("spawn.z2_listener_1", "enemy.listener", "zone.z2_level1", new Vector3(20f, 0f, 0f), new Quaternion(0f, 0.70710677f, 0f, 0.70710677f), "route.z2_canteen"));
            fake.Add(new EnemySpawnMarker("spawn.z2_hunter_1", "enemy.hunter", "zone.z2_level1", new Vector3(0f, 0f, 30f), Quaternion.identity, string.Empty));
            fake.Add(new EnemySpawnMarker("spawn.z2_hunter_2", "enemy.hunter", "zone.z2_level1", new Vector3(3f, 0f, 3f), Quaternion.identity, string.Empty));
            fake.Add(new EnemySpawnMarker("spawn.z3_watcher_1", "enemy.watcher", "zone.z3_clinical", new Vector3(50f, 0f, 0f), Quaternion.identity, string.Empty));
            fake.AddRoute("route.z2_canteen", new Vector3(20f, 0f, 0f), new Vector3(20f, 0f, 10f), new Vector3(10f, 0f, 10f));
            return fake;
        }

        [Test]
        public void MarkersAreConvertedIncludingYawAndRoutes()
        {
            var markers = new List<SpawnMarker>();
            Assert.That(SpawnMarkerMapping.ReadZone(World(), "zone.z2_level1", new List<EnemySpawnMarker>(), markers), Is.EqualTo(3));
            SpawnMarker listener = markers.Find(m => m.MarkerId == "spawn.z2_listener_1");
            Assert.That(listener.ArchetypeId, Is.EqualTo("enemy.listener"));
            Assert.That(listener.YawDegrees, Is.EqualTo(90f).Within(0.01f));
            Assert.That(listener.Position.x, Is.EqualTo(20f));

            var route = new List<Vec3>();
            Assert.That(SpawnMarkerMapping.ReadRoute(World(), listener.PatrolRouteId, new List<Vector3>(), route), Is.EqualTo(3));
            Assert.That(route[2].x, Is.EqualTo(10f));
            Assert.That(SpawnMarkerMapping.ReadRoute(World(), "route.unknown", new List<Vector3>(), route), Is.Zero);
        }

        [Test]
        public void ZoneActivationSpawnsPlannedMarkersOnly()
        {
            var markers = new List<SpawnMarker>();
            SpawnMarkerMapping.ReadZone(World(), "zone.z2_level1", new List<EnemySpawnMarker>(), markers);
            var planner = new EnemySpawnPlanner(4, new[] { "enemy.listener", "enemy.watcher", "enemy.hunter" });
            var toSpawn = new List<SpawnMarker>();
            planner.PlanZoneActivated("zone.z2_level1", markers, Vec3.zero, null, toSpawn);
            Assert.That(toSpawn.ConvertAll(m => m.MarkerId), Is.EquivalentTo(new[] { "spawn.z2_listener_1", "spawn.z2_hunter_1" }),
                "hunter_2 is too close to the player, the watcher marker belongs to another zone");
        }
    }
}
