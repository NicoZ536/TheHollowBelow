using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using HollowBelow.Rendering.Domain;
using NUnit.Framework;

namespace HollowBelow.Rendering.Tests
{
    public class LightingTests
    {
        // ------------------------------------------------------------ catalogue

        [Test]
        public void Catalog_HasOneValidSpecPerKind()
        {
            var seen = new HashSet<LightFixtureKind>();
            var names = new HashSet<string>();
            foreach (var spec in LightFixtureCatalog.All)
            {
                Assert.IsTrue(seen.Add(spec.kind), "duplicate " + spec.kind);
                Assert.IsTrue(names.Add(spec.PrefabName), "duplicate prefab " + spec.PrefabName);
                StringAssert.StartsWith("LP_", spec.PrefabName);
                Assert.Greater(spec.range, 0f, spec.kind + " range");
                Assert.Greater(spec.intensity, 0f, spec.kind + " intensity");
                Assert.That(spec.colorTemperature, Is.InRange(1000f, 20000f), spec.kind + " temperature");
                Assert.That(spec.priority, Is.InRange(0f, 5f), spec.kind + " priority");
                Assert.That(spec.innerFraction, Is.InRange(0f, 1f), spec.kind + " inner");
                Assert.Greater(spec.shadowNearPlane, 0f);
                Assert.IsFalse(string.IsNullOrEmpty(spec.usage), spec.kind + " usage");
                if (spec.shape == FixtureShape.Spot) Assert.That(spec.outerAngle, Is.InRange(1f, 179f), spec.kind + " angle");
                if (spec.beam) Assert.AreEqual(FixtureShape.Spot, spec.shape, "beams are cones");
            }
            foreach (LightFixtureKind kind in Enum.GetValues(typeof(LightFixtureKind)))
                Assert.IsTrue(seen.Contains(kind), "missing spec " + kind);
        }

        [Test]
        public void OnlyTheFlashlight_IsHeroAndUnculled()
        {
            foreach (var spec in LightFixtureCatalog.All)
            {
                bool hero = spec.kind == LightFixtureKind.Flashlight;
                Assert.AreEqual(hero, spec.shadows == ShadowPolicy.Always, spec.kind.ToString());
                Assert.AreEqual(hero, !spec.allowCulling, spec.kind.ToString());
            }
            Assert.AreEqual(5f, FlashlightSpec.Light.priority);
            Assert.Less(FlashlightSpec.MaxToggleRateHz, 3.0001f);
        }

        [Test]
        public void PlacedPointLights_AreNeverShadowed()
        {
            // Point shadows cost 3 slots and never fit next to the flashlight below Ultra: authoring them would only
            // produce shadows that appear on Ultra and vanish elsewhere.
            foreach (var spec in LightFixtureCatalog.All)
                if (spec.shape == FixtureShape.Point) Assert.AreEqual(ShadowPolicy.Never, spec.shadows, spec.kind.ToString());
        }

        // ------------------------------------------------------------ shadow slot rules per tier

        [TestCase(GraphicsProfileId.Low, 0)]
        [TestCase(GraphicsProfileId.MacBookNeoOptimized, 1)]
        [TestCase(GraphicsProfileId.Medium, 1)]
        [TestCase(GraphicsProfileId.High, 2)]
        [TestCase(GraphicsProfileId.Ultra, 4)]
        public void ShadowedSpots_BesidesHero_PerTier(GraphicsProfileId id, int expected)
        {
            var s = BuiltInProfiles.Create(id);
            Assert.AreEqual(expected, LightingRules.ShadowedSpotsBesidesHero(s));
            // Simulate the budget: hero first, then as many spots as fit.
            int used = 0;
            Assert.IsTrue(LightingRules.CanCastShadow(FixtureShape.Spot, ShadowPolicy.Always, true, used, s.maxShadowedAdditionalLights));
            used += 1;
            int spots = 0;
            while (LightingRules.CanCastShadow(FixtureShape.Spot, ShadowPolicy.WhenBudgetAllows, false, used, s.maxShadowedAdditionalLights))
            {
                used++;
                spots++;
            }
            Assert.AreEqual(expected, spots);
        }

        [Test]
        public void PointShadows_OnlyPossibleOnUltra()
        {
            foreach (var id in BuiltInProfiles.All)
            {
                if (id == GraphicsProfileId.Custom) continue;
                var s = BuiltInProfiles.Create(id);
                bool possible = LightingRules.PointShadowsPossible(s);
                Assert.AreEqual(id == GraphicsProfileId.Ultra, possible, id.ToString());
                bool fitsAfterHero = LightingRules.CanCastShadow(FixtureShape.Point, ShadowPolicy.WhenBudgetAllows, false, 1, s.maxShadowedAdditionalLights);
                Assert.AreEqual(possible, fitsAfterHero, id.ToString());
            }
        }

        [Test]
        public void NeverPolicy_NeverCasts_HeroAlwaysCasts()
        {
            Assert.IsFalse(LightingRules.CanCastShadow(FixtureShape.Spot, ShadowPolicy.Never, false, 0, 16));
            Assert.IsTrue(LightingRules.CanCastShadow(FixtureShape.Point, ShadowPolicy.WhenBudgetAllows, true, 99, 0));
        }

        [Test]
        public void ShadowResolution_UsesHeroTileForHero()
        {
            var s = BuiltInProfiles.Create(GraphicsProfileId.MacBookNeoOptimized);
            Assert.AreEqual(s.heroShadowResolution, LightingRules.ShadowResolution(true, s));
            Assert.AreEqual(s.additionalLightShadowResolution, LightingRules.ShadowResolution(false, s));
            Assert.GreaterOrEqual(s.heroShadowResolution, s.additionalLightShadowResolution);
        }

        // ------------------------------------------------------------ room validation

        [Test]
        public void ValidateRoom_AcceptsTypicalRooms()
        {
            CollectionAssert.IsEmpty(LightingRules.ValidateRoom(new[]
            {
                LightFixtureKind.CeilingFluorescent, LightFixtureKind.DeskLamp, LightFixtureKind.CeilingPanel,
                LightFixtureKind.Practical, LightFixtureKind.EmergencyLight, LightFixtureKind.ScreenGlow
            }));
        }

        [Test]
        public void ValidateRoom_RejectsTooManyShadowFixtures_AndPlacedFlashlight()
        {
            var problems = LightingRules.ValidateRoom(new[]
            {
                LightFixtureKind.CeilingFluorescent, LightFixtureKind.DeskLamp, LightFixtureKind.ExamLamp, LightFixtureKind.Flashlight
            });
            Assert.AreEqual(2, problems.Count, string.Join("\n", problems));
        }

        [Test]
        public void ValidateRoom_RejectsMoreThanSixteenRealtimeLights()
        {
            var many = new LightFixtureKind[LightingRules.MaxRealtimeLightsVisible + 1];
            for (int i = 0; i < many.Length; i++) many[i] = LightFixtureKind.Practical;
            Assert.AreEqual(1, LightingRules.ValidateRoom(many).Count);
        }

        // ------------------------------------------------------------ world lighting profiles

        static string FindRepoFile(string relative)
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, relative);
                    if (File.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        static List<string> WorldProfileIds()
        {
            string path = FindRepoFile(Path.Combine("Assets", "_Project", "World", "Resources", "World", "FacilityLayout.json"));
            Assert.IsNotNull(path, "FacilityLayout.json (world-environment) not found");
            string json = File.ReadAllText(path);
            int start = json.IndexOf("\"lightingProfiles\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "lightingProfiles missing");
            var ids = new List<string>();
            foreach (Match m in Regex.Matches(json.Substring(start), "\"id\"\\s*:\\s*\"(lighting\\.[a-z0-9_]+)\""))
                if (!ids.Contains(m.Groups[1].Value)) ids.Add(m.Groups[1].Value);
            Assert.IsNotEmpty(ids);
            return ids;
        }

        [Test]
        public void EveryWorldLightingProfile_IsMapped()
        {
            var unmapped = new List<string>();
            foreach (var id in WorldProfileIds())
                if (!LightingProfileMap.TryGet(id, out _)) unmapped.Add(id);
            CollectionAssert.IsEmpty(unmapped, "world lighting profiles without LightProfile mapping");
        }

        /// <summary>world's lightingProfiles[].fixture / fixtureSecondary must name the same LP_ prefabs as the map (#123).</summary>
        [Test]
        public void WorldFixtureFields_MatchMapping()
        {
            string path = FindRepoFile(Path.Combine("Assets", "_Project", "World", "Resources", "World", "FacilityLayout.json"));
            Assert.IsNotNull(path);
            string json = File.ReadAllText(path);
            string section = json.Substring(json.IndexOf("\"lightingProfiles\"", StringComparison.Ordinal));
            var ids = Regex.Matches(section, "\"id\"\\s*:\\s*\"(lighting\\.[a-z0-9_]+)\"");
            Assert.IsNotEmpty(ids);
            var mismatches = new List<string>();
            for (int i = 0; i < ids.Count; i++)
            {
                // Profile objects only nest powered/unpowered (no "id"), so a profile spans until the next id.
                int start = ids[i].Index, end = i + 1 < ids.Count ? ids[i + 1].Index : section.Length;
                string profile = section.Substring(start, end - start);
                string id = ids[i].Groups[1].Value;
                string fixture = Field(profile, "fixture");
                string secondary = Field(profile, "fixtureSecondary");
                Assert.IsTrue(LightingProfileMap.TryGet(id, out var map), id);
                string expected = map.AmbientOnly ? "" : map.Fixture.ToString();
                string expectedSecondary = map.Secondary.HasValue ? map.Secondary.Value.ToString() : "";
                if (fixture != expected) mismatches.Add(id + ": fixture '" + fixture + "' vs map '" + expected + "'");
                if (secondary != expectedSecondary) mismatches.Add(id + ": fixtureSecondary '" + secondary + "' vs map '" + expectedSecondary + "'");
            }
            CollectionAssert.IsEmpty(mismatches);
        }

        static string Field(string profile, string name)
        {
            var m = Regex.Match(profile, "\"" + name + "\"\\s*:\\s*(?:\"([A-Za-z]*)\"|null)");
            return m.Success ? m.Groups[1].Value : "";
        }

        [Test]
        public void Mappings_AreUnique_AndNotStale()
        {
            var world = WorldProfileIds();
            var seen = new HashSet<string>();
            foreach (var m in LightingProfileMap.All)
            {
                Assert.IsTrue(seen.Add(m.ProfileId), "duplicate " + m.ProfileId);
                Assert.Contains(m.ProfileId, world, "mapping for a profile world no longer has");
                if (!m.AmbientOnly) Assert.AreNotEqual(LightFixtureKind.Flashlight, m.Fixture, m.ProfileId);
                if (m.Secondary.HasValue) Assert.AreNotEqual(LightFixtureKind.Flashlight, m.Secondary.Value, m.ProfileId);
            }
        }
    }
}
