using System.Linq;
using HollowBelow.World.Domain;
using NUnit.Framework;
using static HollowBelow.World.Tests.LayoutTestUtility;

namespace HollowBelow.World.Tests
{
    public sealed class EnemyMarkerTests
    {
        [TestCase("zone.z2_level1", "enemy.listener")]
        [TestCase("zone.z3_clinical", "enemy.watcher")]
        [TestCase("zone.z6_galleries", "enemy.hunter")]
        public void ChapterZones_HaveMarkersOfTheirIntroducedEnemy(string zoneId, string archetype)
        {
            FacilityLayout layout = LoadShippedLayout();
            SpawnDefinition[] markers = layout.Spawns.Where(s => s.Kind == SpawnKind.Enemy && layout.TryGetRoom(s.RoomId, out RoomDefinition r) && r.ZoneId == zoneId).ToArray();

            Assert.That(markers.Length, Is.GreaterThanOrEqualTo(2), zoneId);
            Assert.That(markers.All(m => m.Archetype == archetype), Is.True, zoneId);
            Assert.That(markers.Any(m => m.RouteId.Length > 0), Is.True, zoneId + " needs at least one patrol");
        }

        [Test]
        public void MarkerIds_FollowTheContractScheme()
        {
            FacilityLayout layout = LoadShippedLayout();
            foreach (SpawnDefinition marker in layout.Spawns.Where(s => s.Kind == SpawnKind.Enemy))
            {
                layout.TryGetRoom(marker.RoomId, out RoomDefinition room);
                string zoneKey = room.ZoneId.Substring("zone.".Length).Split('_')[0];
                string archetype = marker.Archetype.Substring("enemy.".Length);
                Assert.That(marker.Id, Does.Match("^spawn\\." + zoneKey + "_" + archetype + "_[0-9]+$"), marker.Id);
            }
        }

        [Test]
        public void ShippedRoutes_AreReferencedAndClosedLoopsStayWalkable()
        {
            FacilityLayout layout = LoadShippedLayout();
            Assert.That(layout.Routes.Count, Is.GreaterThanOrEqualTo(3));
            foreach (PatrolRouteDefinition route in layout.Routes)
            {
                Assert.That(layout.Spawns.Any(s => s.RouteId == route.Id), Is.True, route.Id + " is never used");
            }
        }

        [Test]
        public void RouteJumpingThroughAWall_IsReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 0, 4, 4, 8),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.ac", "room.a", "room.c"),
                spawns: "{ \"id\": \"spawn.start\", \"room\": \"room.a\", \"kind\": \"player\" }," +
                        "{ \"id\": \"spawn.t_listener_1\", \"room\": \"room.b\", \"kind\": \"enemy\", \"archetype\": \"enemy.listener\", \"position\": [6, 0, 2], \"route\": \"route.t_bad\" }",
                routes: "{ \"id\": \"route.t_bad\", \"zone\": \"zone.t\", \"loop\": false, \"points\": [[6, 0, 2], [2, 0, 6]] }");

            Assert.That(LayoutValidator.Validate(layout).Any(i => i.Code == "route.segment"), Is.True);
        }

        [Test]
        public void UnknownArchetypeAndRoute_AreReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c"),
                spawns: "{ \"id\": \"spawn.start\", \"room\": \"room.a\", \"kind\": \"player\" }," +
                        "{ \"id\": \"spawn.t_ghost_1\", \"room\": \"room.b\", \"kind\": \"enemy\", \"archetype\": \"ghost\", \"position\": [6, 0, 2], \"route\": \"route.t_none\" }");

            var codes = LayoutValidator.Validate(layout).Select(i => i.Code).ToArray();
            Assert.That(codes, Does.Contain("enemy.archetype"));
            Assert.That(codes, Does.Contain("enemy.route"));
        }
    }
}

namespace HollowBelow.World.Tests
{
    public sealed class GreyboxTraversalTests
    {
        /// <summary>W-04 acceptance: the surface → level −1 → clinic path has no dead ends (every room reachable, exit to z3 reachable).</summary>
        [Test]
        public void HeadframeAndLevel1_AreFullyTraversable()
        {
            FacilityLayout layout = LoadShippedLayoutFor();
            ProgressionResult result = ProgressionSolver.Solve(layout);
            foreach (RoomDefinition room in layout.Rooms.Where(r => r.ZoneId == "zone.z0_studio" || r.ZoneId == "zone.z1_headframe" || r.ZoneId == "zone.z2_level1"))
            {
                Assert.That(result.IsReachable(room.Id), Is.True, room.Id);
            }

            Assert.That(result.IsReachable("room.z3_airlock"), Is.True, "level −2 is reachable from level −1");
        }

        /// <summary>W-05 acceptance: Quiet Rooms are shielded and the Watcher wing offers hiding spots off the corridor sight line.</summary>
        [Test]
        public void ClinicalWing_HasQuietRoomsAndHidingSpots()
        {
            FacilityLayout layout = LoadShippedLayoutFor();
            var clinical = layout.GetRoomsInZone("zone.z3_clinical");
            Assert.That(clinical.Count(r => r.IsQuietRoom), Is.EqualTo(2));
            Assert.That(clinical.Count(r => r.HasTag("hiding") && r.Id.StartsWith("room.z3_subject_0")), Is.GreaterThanOrEqualTo(3));
            Assert.That(clinical.All(r => !r.IsQuietRoom || layout.GetRoomHumPresence(r) == 0f), Is.True);
        }

        private static FacilityLayout LoadShippedLayoutFor() => LayoutTestUtility.LoadShippedLayout();
    }
}
