using System.Linq;
using HollowBelow.World.Domain;
using NUnit.Framework;
using static HollowBelow.World.Tests.LayoutTestUtility;

namespace HollowBelow.World.Tests
{
    public sealed class ProgressionSolverTests
    {
        [Test]
        public void OneWayShortcut_OpensBackwardsOnlyAfterTraversal()
        {
            // a -> b (key in c), c reachable only via one-way door b -> c that becomes two-way after use.
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 0, 8, 4) + "," +
                Room("room.c", 8, 0, 12, 4, "\"grants\": { \"items\": [\"item.key\"] }") + "," + Room("room.d", 0, 4, 4, 8),
                Door("door.ab", "room.a", "room.b") + "," +
                Door("door.cb", "room.c", "room.b", "\"reverse\": \"after_traverse\"") + "," +
                Door("door.ad", "room.a", "room.d", "\"lock\": { \"items\": [\"item.key\"] }"),
                goal: "room.d");

            ProgressionResult result = ProgressionSolver.Solve(layout);
            Assert.That(result.ReachableRooms, Does.Not.Contain("room.c"), "c is barred from the b side");
            Assert.That(result.GoalReached, Is.False);
        }

        [Test]
        public void NeverReverse_IsAPointOfNoReturn()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4),
                Door("door.ab", "room.a", "room.b", "\"reverse\": \"never\"") + "," + Door("door.bc", "room.b", "room.c"));

            var connection = layout.Connections.First(c => c.Id == "door.ab");
            Assert.That(ProgressionSolver.CanTraverse(connection, "room.b", new EmptyState(), null), Is.False);
            Assert.That(ProgressionSolver.Solve(layout).GoalReached, Is.True);
        }

        [Test]
        public void PowerGrant_UnlocksPoweredDoors_AndRespectsGrantPrecondition()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4, "\"grants\": { \"power\": [\"grid.t\"], \"requires\": { \"flags\": [\"flag.manual\"] } }") + "," +
                Room("room.b", 4, 0, 8, 4, "\"grants\": { \"flags\": [\"flag.manual\"] }") + "," +
                Room("room.c", 0, 4, 4, 8),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.ac", "room.a", "room.c", "\"lock\": { \"power\": [\"grid.t\"] }"));

            ProgressionResult result = ProgressionSolver.Solve(layout);
            Assert.That(result.GoalReached, Is.True);
            Assert.That(result.PoweredGrids, Does.Contain("grid.t"));
            Assert.That(result.Steps.Select(s => s.RoomId).ToArray(), Is.EqualTo(new[] { "room.b", "room.a" }));
        }

        private sealed class EmptyState : IProgressState
        {
            public bool HasItem(string itemId) => false;

            public bool HasFlag(string flagId) => false;

            public bool IsPowered(string gridId) => false;
        }
    }

    public sealed class StreamingPlannerTests
    {
        [Test]
        public void ActiveZoneIsFirst_NeighboursSortedByDistanceToTheirDoor()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            var planner = new StreamingPlanner(new ZoneGraph(layout), new StreamingBudget(10, 100000));

            // Player on level -1 next to the stair shaft door (east end of corridor A).
            StreamingPlan plan = planner.Plan("zone.z2_level1", new WorldPoint(29f, -540f, 20f), new string[0]);

            Assert.That(plan.Desired[0], Is.EqualTo("zone.z2_level1"));
            Assert.That(plan.Desired[1], Is.EqualTo("zone.z3_clinical"));
            Assert.That(plan.Desired, Is.EquivalentTo(new[] { "zone.z2_level1", "zone.z3_clinical", "zone.z1_headframe" }));
        }

        [Test]
        public void ZoneCountLimit_KeepsClosestNeighbours()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            var planner = new StreamingPlanner(new ZoneGraph(layout), new StreamingBudget(2, 100000));

            // Player at the cage landing: the surface is closer than the clinic.
            StreamingPlan plan = planner.Plan("zone.z2_level1", new WorldPoint(0f, -540f, -8f), new string[0]);

            Assert.That(plan.Desired, Is.EqualTo(new[] { "zone.z2_level1", "zone.z1_headframe" }));
        }

        [Test]
        public void MemoryBudget_IsRespected()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            var planner = new StreamingPlanner(new ZoneGraph(layout), StreamingBudget.MacBookNeo);

            foreach (ZoneDefinition zone in layout.Zones)
            {
                RoomDefinition room = layout.GetRoomsInZone(zone.Id)[0];
                StreamingPlan plan = planner.Plan(zone.Id, new WorldPoint(room.Rect.CenterX, room.Floor, room.Rect.CenterZ), new string[0]);
                Assert.That(plan.EstimatedMemoryMb, Is.LessThanOrEqualTo(StreamingBudget.MacBookNeo.MemoryBudgetMb), zone.Id);
                Assert.That(plan.Desired.Count, Is.LessThanOrEqualTo(StreamingBudget.MacBookNeo.MaxLoadedZones), zone.Id);
                Assert.That(plan.ActiveZoneExceedsBudget, Is.False, zone.Id);
                if (zone.Id != "zone.z7_choir")
                {
                    Assert.That(plan.Desired.Count, Is.GreaterThan(1), zone.Id + " should preload at least one neighbour");
                }
            }
        }

        [Test]
        public void PointOfNoReturn_IsNotPreloadedBackwards()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            var planner = new StreamingPlanner(new ZoneGraph(layout), new StreamingBudget(10, 100000));

            StreamingPlan plan = planner.Plan("zone.z7_choir", new WorldPoint(270f, -620f, 10f), new string[0]);
            Assert.That(plan.Desired, Is.EqualTo(new[] { "zone.z7_choir" }));

            // The memory sequence is entered by a one-way transition and left by another one: both directions are usable.
            StreamingPlan memory = planner.Plan("zone.z5_memory", new WorldPoint(-1006f, 500f, 102f), new string[0]);
            Assert.That(memory.Desired, Is.EqualTo(new[] { "zone.z5_memory", "zone.z4_signal_lab" }));
        }

        [Test]
        public void Diff_UnloadsZonesThatAreNoLongerNeeded()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            var planner = new StreamingPlanner(new ZoneGraph(layout), StreamingBudget.MacBookNeo);

            StreamingPlan plan = planner.Plan("zone.z3_clinical", new WorldPoint(50f, -560f, 34f), new[] { "zone.z2_level1", "zone.z1_headframe", "zone.z0_studio" });

            Assert.That(plan.ToUnload, Does.Contain("zone.z1_headframe"));
            Assert.That(plan.ToUnload, Does.Contain("zone.z0_studio"));
            Assert.That(plan.ToUnload, Does.Not.Contain("zone.z2_level1"));
            Assert.That(plan.ToLoad, Does.Contain("zone.z3_clinical"));
        }
    }
}

namespace HollowBelow.World.Tests
{
    public sealed class StairwellPlannerTests
    {
        [Test]
        public void AllShippedStairwells_HaveWalkableSwitchbackStairs()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            int count = 0;
            foreach (RoomDefinition room in layout.Rooms.Where(r => r.Type == "stairwell"))
            {
                count++;
                Assert.That(StairwellPlanner.TryPlan(layout, room, out StairwellPlan plan, out string problem), Is.True, room.Id + ": " + problem);
                Assert.That(plan.LowerFlight.SlopeDegrees, Is.LessThanOrEqualTo(StairwellPlanner.MaxSlopeDegrees), room.Id);
                Assert.That(plan.UpperFlight.SlopeDegrees, Is.LessThanOrEqualTo(StairwellPlanner.MaxSlopeDegrees), room.Id);
                Assert.That(plan.LowerFlight.From.Y, Is.EqualTo(room.Floor).Within(0.01f));
                Assert.That(plan.UpperFlight.To.Y, Is.EqualTo(plan.TopLanding.Y).Within(0.01f));
                Assert.That(plan.MiddleLanding.Y, Is.EqualTo(plan.LowerFlight.To.Y).Within(0.01f));
            }

            Assert.That(count, Is.EqualTo(3));
        }

        [Test]
        public void ShortStairwell_IsRejectedWithRequiredLength()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," +
                LayoutTestUtility.Room("room.b", 4, 0, 10, 6, "\"type\": \"stairwell\"", floor: -8f, height: 11f) + "," +
                Room("room.c", 10, 0, 14, 4, floor: -8f),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(layout.TryGetRoom("room.b", out RoomDefinition stair), Is.True);
            Assert.That(StairwellPlanner.TryPlan(layout, stair, out _, out string problem), Is.False);
            Assert.That(problem, Does.Contain("at least"));
        }
    }
}

namespace HollowBelow.World.Tests
{
    public sealed class BlockoutGeometryTests
    {
        [Test]
        public void EveryDoorOpening_IsFreeOfWallGeometry_InBothRooms()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (ConnectionDefinition connection in layout.Connections.Where(c => c.IsWallOpening))
            {
                layout.TryGetRoom(connection.RoomA, out RoomDefinition a);
                layout.TryGetRoom(connection.RoomB, out RoomDefinition b);
                Assert.That(FacilityLayout.TryGetSharedEdge(a, b, out SharedEdge edge), Is.True, connection.Id);

                WorldPoint anchor = ZoneGraph.GetConnectionAnchor(a, b, connection);
                float half = ConnectionTypes.OpeningWidth(connection.Type) * 0.5f - 0.01f;
                float y0 = anchor.Y + 0.01f;
                float y1 = anchor.Y + ConnectionTypes.OpeningHeight(connection.Type) - 0.01f;
                const float Depth = BlockoutGeometry.WallThickness + 0.05f;
                float x0 = edge.AlongX ? anchor.X - half : anchor.X - Depth;
                float x1 = edge.AlongX ? anchor.X + half : anchor.X + Depth;
                float z0 = edge.AlongX ? anchor.Z - Depth : anchor.Z - half;
                float z1 = edge.AlongX ? anchor.Z + Depth : anchor.Z + half;

                foreach (RoomDefinition room in new[] { a, b })
                {
                    foreach (BlockoutBox box in BlockoutGeometry.BuildRoomShell(layout, room))
                    {
                        if (box.Part == BlockoutPart.Floor || box.Part == BlockoutPart.Ceiling || box.Part == BlockoutPart.Landing)
                        {
                            continue;
                        }

                        Assert.That(box.Intersects(x0, y0, z0, x1, y1, z1), Is.False,
                            connection.Id + ": " + box.Part + " of " + room.Id + " blocks the opening");
                    }
                }
            }
        }

        [Test]
        public void InteriorRoomsAreClosed_ExteriorRoomsHaveNoCeiling()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (RoomDefinition room in layout.Rooms)
            {
                var boxes = BlockoutGeometry.BuildRoomShell(layout, room);
                Assert.That(boxes.Count(b => b.Part == BlockoutPart.Floor), Is.EqualTo(1), room.Id);
                Assert.That(boxes.Count(b => b.Part == BlockoutPart.Ceiling), Is.EqualTo(room.Type == "exterior" ? 0 : 1), room.Id);

                // Wall length per side covers the side minus its openings (no gaps beyond the doors).
                float wallArea = boxes.Where(b => b.Part != BlockoutPart.Floor && b.Part != BlockoutPart.Ceiling && b.Part != BlockoutPart.Landing)
                    .Sum(b => (b.SizeX > b.SizeZ ? b.SizeX : b.SizeZ) * b.SizeY);
                Assert.That(wallArea, Is.GreaterThan(0f), room.Id);
            }
        }

        [Test]
        public void ExteriorNeighbours_AreNotSeparatedByFences()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            layout.TryGetRoom("room.z1_forest_road", out RoomDefinition road);
            var boxes = BlockoutGeometry.BuildRoomShell(layout, road);

            // The road's north edge (z = -100) borders the fence area along its full width: no wall there.
            Assert.That(boxes.Any(b => b.Part == BlockoutPart.Wall && b.Center.Z > -100.5f && b.SizeX > 1f), Is.False);
        }
    }
}
