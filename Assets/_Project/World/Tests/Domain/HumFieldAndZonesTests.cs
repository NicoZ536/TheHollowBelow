using System.Linq;
using HollowBelow.World.Domain;
using NUnit.Framework;

namespace HollowBelow.World.Tests
{
    public sealed class HumFieldTests
    {
        private static float PresenceAtRoom(HumField field, FacilityLayout layout, string roomId)
        {
            Assert.That(layout.TryGetRoom(roomId, out RoomDefinition room), Is.True, roomId);
            return field.GetPresence(room.Rect.CenterX, room.Floor + 1.65f, room.Rect.CenterZ);
        }

        [Test]
        public void QuietRooms_AreShielded()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            HumField field = HumField.FromLayout(layout);
            foreach (RoomDefinition room in layout.Rooms.Where(r => r.IsQuietRoom))
            {
                float x = room.Rect.CenterX;
                float y = room.Floor + 1.65f;
                float z = room.Rect.CenterZ;
                Assert.That(field.IsQuietRoom(x, y, z), Is.True, room.Id);
                Assert.That(field.GetPresence(x, y, z), Is.EqualTo(0f), room.Id);
            }

            Assert.That(layout.Rooms.Count(r => r.IsQuietRoom), Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void Presence_RisesWithDepth()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            HumField field = HumField.FromLayout(layout);
            float[] presence =
            {
                PresenceAtRoom(field, layout, "room.z1_yard"),
                PresenceAtRoom(field, layout, "room.z2_reception"),
                PresenceAtRoom(field, layout, "room.z3_nurse_station"),
                PresenceAtRoom(field, layout, "room.z4_vox_lab"),
                PresenceAtRoom(field, layout, "room.z6_gallery_north"),
                PresenceAtRoom(field, layout, "room.z7_center")
            };

            Assert.That(presence[0], Is.EqualTo(0f), "no Hum on the surface");
            for (int i = 1; i < presence.Length; i++)
            {
                Assert.That(presence[i], Is.GreaterThan(presence[i - 1]), "level " + i);
            }

            Assert.That(presence[presence.Length - 1], Is.EqualTo(1f));
        }

        [Test]
        public void StudioAndMemory_HaveNoHum()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            HumField field = HumField.FromLayout(layout);
            Assert.That(PresenceAtRoom(field, layout, "room.z0_studio_main"), Is.EqualTo(0f));
            Assert.That(PresenceAtRoom(field, layout, "room.z5_fire_living"), Is.EqualTo(0f));
        }

        [Test]
        public void Presence_DecaysLinearlyOutsideTheVolume()
        {
            var field = new HumField();
            field.Add(new HumVolume("v", 0f, 0f, 0f, 10f, 3f, 10f, 0.8f, 2f, false));

            Assert.That(field.GetPresence(5f, 1f, 5f), Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(field.GetPresence(11f, 1f, 5f), Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(field.GetPresence(12.5f, 1f, 5f), Is.EqualTo(0f));
        }

        [Test]
        public void QuietVolume_OverridesNeighbouringPresence()
        {
            var field = new HumField();
            field.Add(new HumVolume("loud", 0f, 0f, 0f, 10f, 3f, 10f, 1f, 3f, false));
            field.Add(new HumVolume("quiet", 10f, 0f, 0f, 14f, 3f, 4f, 0f, 0f, true));

            Assert.That(field.GetPresence(10.5f, 1f, 2f), Is.EqualTo(0f), "inside the shielded room");
            Assert.That(field.GetPresence(10.5f, 1f, 6f), Is.GreaterThan(0f), "outside, next to the loud room");
        }

        [Test]
        public void GlobalIntensity_ScalesAndClamps()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            HumField field = HumField.FromLayout(layout);
            float full = PresenceAtRoom(field, layout, "room.z6_gallery_north");

            Assert.That(field.SetGlobalIntensity(0.5f), Is.True);
            Assert.That(PresenceAtRoom(field, layout, "room.z6_gallery_north"), Is.EqualTo(full * 0.5f).Within(1e-5f));
            Assert.That(field.SetGlobalIntensity(0.5f), Is.False, "no change");
            field.SetGlobalIntensity(7f);
            Assert.That(field.GlobalIntensity01, Is.EqualTo(1f));
            field.SetGlobalIntensity(float.NaN);
            Assert.That(field.GlobalIntensity01, Is.EqualTo(0f));
        }
    }

    public sealed class AcousticsAndCheckpointTests
    {
        private static readonly string[] KnownSurfaces =
        {
            "surface.concrete", "surface.tile", "surface.metal_solid", "surface.metal_grate", "surface.wood", "surface.carpet",
            "surface.gravel", "surface.dirt", "surface.water_shallow", "surface.glass_debris", "surface.snow", "surface.salt",
            "surface.drywall", "surface.glass", "surface.shielded_wall", "surface.door"
        };

        [Test]
        public void EveryRoom_HasKnownSurfaces_AndQuietRoomsAreShielded()
        {
            foreach (RoomDefinition room in LayoutTestUtility.LoadShippedLayout().Rooms)
            {
                Assert.That(KnownSurfaces, Does.Contain(room.FloorSurface), room.Id);
                Assert.That(KnownSurfaces, Does.Contain(room.WallSurface), room.Id);
                if (room.IsQuietRoom)
                {
                    Assert.That(room.WallSurface, Is.EqualTo("surface.shielded_wall"), room.Id);
                }
            }
        }

        [Test]
        public void AudioZones_DefaultToTheRoomId_AndGroupRepeatedRooms()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            layout.TryGetRoom("room.z2_canteen", out RoomDefinition canteen);
            Assert.That(canteen.AudioZoneId, Is.EqualTo("audiozone.z2_canteen"), "example id from the AudioZoneChanged contract");

            string[] subjectZones = layout.Rooms.Where(r => r.Id.StartsWith("room.z3_subject_") && r.Id != "room.z3_subject_corridor")
                .Select(r => r.AudioZoneId).Distinct().ToArray();
            Assert.That(subjectZones, Is.EqualTo(new[] { "audiozone.z3_subject_room" }));
        }

        [Test]
        public void EveryChapterZone_StartsWithAForcedCheckpoint()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (ZoneDefinition zone in layout.Zones.Where(z => z.Id != "zone.z5_memory"))
            {
                bool forced = layout.Checkpoints.Any(c => c.ForceSave && layout.TryGetRoom(c.RoomId, out RoomDefinition room) && room.ZoneId == zone.Id);
                Assert.That(forced, Is.True, zone.Id);
            }

            foreach (CheckpointDefinition checkpoint in layout.Checkpoints)
            {
                layout.TryGetRoom(checkpoint.RoomId, out RoomDefinition room);
                string zoneKey = room.ZoneId.Substring("zone.".Length).Split('_')[0];
                Assert.That(checkpoint.Id, Does.StartWith("checkpoint." + zoneKey + "_"), checkpoint.Id);
            }
        }
    }
}

namespace HollowBelow.World.Tests
{
    public sealed class BenchmarkPathTests
    {
        [TestCase(1, "zone.z2_level1")]
        [TestCase(2, "zone.z3_clinical")]
        [TestCase(5, "zone.z1_headframe")]
        [TestCase(8, "zone.z2_level1")]
        public void BenchmarkPaths_ExistWithPositionsInTheirZone(int benchmark, string zoneId)
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            string prefix = "spawn.bench_bm" + benchmark.ToString("00") + "_p";
            SpawnDefinition[] points = layout.Spawns.Where(s => s.Id.StartsWith(prefix)).OrderBy(s => s.Id).ToArray();

            Assert.That(points.Length, Is.GreaterThanOrEqualTo(3), prefix);
            for (int i = 0; i < points.Length; i++)
            {
                Assert.That(points[i].Kind, Is.EqualTo(SpawnKind.Benchmark));
                Assert.That(points[i].HasPosition, Is.True, points[i].Id);
                Assert.That(points[i].Id, Is.EqualTo(prefix + (i + 1).ToString("00")), "points are numbered without gaps");
                Assert.That(layout.TryFindRoomAt(points[i].X, points[i].Y + 1.6f, points[i].Z, out RoomDefinition room), Is.True, points[i].Id);
                Assert.That(room.ZoneId, Is.EqualTo(zoneId), points[i].Id);
            }
        }
    }
}
