using System.Linq;
using HollowBelow.World.Domain;
using NUnit.Framework;
using static HollowBelow.World.Tests.LayoutTestUtility;

namespace HollowBelow.World.Tests
{
    public sealed class LayoutValidatorTests
    {
        private static bool HasError(FacilityLayout layout, string code) =>
            LayoutValidator.Validate(layout).Any(i => i.Severity == LayoutIssueSeverity.Error && i.Code == code);

        [Test]
        public void ValidLinearLayout_HasNoErrors()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4, "\"tags\": [\"safe_room\"]") + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(LayoutValidator.CountErrors(LayoutValidator.Validate(layout)), Is.Zero, string.Join("\n", LayoutValidator.Validate(layout)));
        }

        [Test]
        public void OverlappingRooms_AreReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 5, 4) + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4),
                Door("door.bc", "room.b", "room.c"));

            Assert.That(HasError(layout, "geometry.overlap"), Is.True);
        }

        [Test]
        public void StackedRoomsOnDifferentLevels_DoNotOverlap()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 0, 0, 4, 4, floor: -8f) + "," + Room("room.c", 4, 0, 8, 4, floor: -8f),
                Door("hatch.ab", "room.a", "room.b", type: "ladder") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(HasError(layout, "geometry.overlap"), Is.False);
            Assert.That(LayoutValidator.CountErrors(LayoutValidator.Validate(layout)), Is.Zero);
        }

        [Test]
        public void DoorBetweenNonTouchingRooms_IsReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 6, 0, 10, 4) + "," + Room("room.c", 10, 0, 14, 4),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(HasError(layout, "connection.not_adjacent"), Is.True);
        }

        [Test]
        public void SharedWallTooShortForOpening_IsReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 3.5f, 8, 8) + "," + Room("room.c", 8, 3.5f, 12, 8),
                Door("door.ab", "room.a", "room.b", type: "double_door") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(HasError(layout, "connection.edge_too_short"), Is.True);
        }

        [Test]
        public void DoorBetweenDifferentFloors_WithoutStairwell_IsReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 0, 8, 4, floor: -8f) + "," + Room("room.c", 8, 0, 12, 4, floor: -8f),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(HasError(layout, "connection.vertical_clearance"), Is.True);
        }

        [Test]
        public void KeyBehindItsOwnLock_IsASoftLock()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," +
                Room("room.b", 4, 0, 8, 4, "\"grants\": { \"items\": [\"item.key\"] }") + "," +
                Room("room.c", 8, 0, 12, 4),
                Door("door.ab", "room.a", "room.b", "\"lock\": { \"items\": [\"item.key\"] }") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(HasError(layout, "progression.goal"), Is.True);
            Assert.That(HasError(layout, "progression.unreachable"), Is.True);
        }

        [Test]
        public void LockWithoutAnyGrant_IsReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c", "\"lock\": { \"flags\": [\"flag.never\"] }"));

            Assert.That(HasError(layout, "lock.unobtainable"), Is.True);
        }

        [Test]
        public void IsolatedRoom_IsReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4) + "," + Room("room.d", 20, 0, 24, 4),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c"));

            Assert.That(HasError(layout, "graph.isolated"), Is.True);
        }

        [Test]
        public void InvalidIds_AreReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4) + "," + Room("Room.B", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4),
                Door("portal.ab", "room.a", "Room.B") + "," + Door("door.bc", "Room.B", "room.c"));

            Assert.That(HasError(layout, "id.format"), Is.True);
            Assert.That(HasError(layout, "id.category"), Is.True);
        }

        [Test]
        public void EnemySpawnInSafeRoom_IsReported()
        {
            FacilityLayout layout = Build(
                Room("room.a", 0, 0, 4, 4, "\"tags\": [\"safe_room\"]") + "," + Room("room.b", 4, 0, 8, 4) + "," + Room("room.c", 8, 0, 12, 4),
                Door("door.ab", "room.a", "room.b") + "," + Door("door.bc", "room.b", "room.c"),
                spawns: "{ \"id\": \"spawn.start\", \"room\": \"room.a\", \"kind\": \"player\" }, { \"id\": \"spawn.enemy\", \"room\": \"room.a\", \"kind\": \"enemy\" }");

            Assert.That(HasError(layout, "design.enemy_in_safe_room"), Is.True);
        }

        [Test]
        public void MalformedJson_ThrowsWithPath()
        {
            var exception = Assert.Throws<LayoutFormatException>(() => Build(Room("room.a", 0, 0, 4, 4).Replace("\"rect\": [0, 0, 4, 4]", "\"rect\": [0, 0]"), string.Empty));
            Assert.That(exception.Path, Is.EqualTo("rooms[0].rect"));
        }
    }
}
