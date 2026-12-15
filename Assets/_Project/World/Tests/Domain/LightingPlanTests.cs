using System.Linq;
using HollowBelow.World.Domain;
using NUnit.Framework;

namespace HollowBelow.World.Tests
{
    /// <summary>W-13 (#130): light placement follows rendering's guidelines (#123).</summary>
    public sealed class LightingPlanTests
    {
        [Test]
        public void EveryRoom_RespectsTheShadowLimit_AndUsesKnownFixtures()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (RoomDefinition room in layout.Rooms)
            {
                var plan = RoomLightingPlanner.Plan(layout, room);
                Assert.That(plan.Count(l => l.ShadowAllowed), Is.LessThanOrEqualTo(WorldLightingRules.MaxShadowedLightsPerRoom), room.Id);
                Assert.That(plan.All(l => WorldLightingRules.KnownFixtures.Contains(l.Fixture)), Is.True, room.Id);
                Assert.That(plan.Count(l => !l.IsSecondary), Is.LessThanOrEqualTo(RoomLightingPlanner.MaxMainLightsPerRoom), room.Id);
            }
        }

        [Test]
        public void AmbientOnlyProfiles_PlaceNoLights()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (RoomDefinition room in layout.Rooms)
            {
                layout.TryGetLightingProfile(room.LightingId, out LightingProfileDefinition profile);
                if (profile.IsAmbientOnly && profile.FixtureSecondary.Length == 0)
                {
                    Assert.That(RoomLightingPlanner.Plan(layout, room), Is.Empty, room.Id);
                }
            }
        }

        [Test]
        public void Intensities_AreRelativeFactorsFromTheProfile()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            layout.TryGetRoom("room.z6_conveyor_hall", out RoomDefinition hall);
            layout.TryGetLightingProfile(hall.LightingId, out LightingProfileDefinition profile);
            var plan = RoomLightingPlanner.Plan(layout, hall);

            Assert.That(plan.Where(l => !l.IsSecondary).All(l => l.Fixture == "HighBay" && l.Spec.Intensity == profile.Powered.Intensity), Is.True);
            Assert.That(plan.Where(l => l.IsSecondary).All(l => l.Fixture == "EmergencyLight" && l.Spec.Intensity == profile.Unpowered.Intensity), Is.True);
        }

        [Test]
        public void QuietRooms_HaveNoFog()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (RoomDefinition room in layout.Rooms.Where(r => r.IsQuietRoom))
            {
                layout.TryGetLightingProfile(room.LightingId, out LightingProfileDefinition profile);
                Assert.That(profile.FogDensity, Is.EqualTo(0f), room.Id);
            }
        }

        [Test]
        public void UnknownFixture_IsReported()
        {
            string json = System.IO.File.ReadAllText(LayoutTestUtility.FindLayoutFile())
                .Replace("\"fixture\": \"HighBay\"", "\"fixture\": \"Chandelier\"");
            FacilityLayout layout = FacilityLayoutReader.Parse(json);
            Assert.That(LayoutValidator.Validate(layout).Any(i => i.Code == "lighting.fixture"), Is.True);
        }
    }
}
