using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>One light the greybox generator places (LightProfile prefab + world profile values).</summary>
    public readonly struct PlannedLight
    {
        public PlannedLight(string fixture, WorldPoint position, LightSpec spec, bool isSecondary, bool shadowAllowed)
        {
            Fixture = fixture;
            Position = position;
            Spec = spec;
            IsSecondary = isSecondary;
            ShadowAllowed = shadowAllowed;
        }

        /// <summary>LightProfile prefab kind ("CeilingFluorescent" → LP_CeilingFluorescent).</summary>
        public string Fixture { get; }

        public WorldPoint Position { get; }

        /// <summary>Colour and relative intensity factor (Light.intensity = prefab intensity × Spec.Intensity).</summary>
        public LightSpec Spec { get; }

        /// <summary>Emergency light (zone grid down) or accent light (zones without grid).</summary>
        public bool IsSecondary { get; }

        /// <summary>False forces "no shadows" on the instance (room shadow limit reached or fixture never shadows).</summary>
        public bool ShadowAllowed { get; }
    }

    /// <summary>
    /// Plans the placed lights of a room from its lighting profile, following rendering-performance's light guidelines
    /// (#123): only LightProfile prefabs, relative intensities, at most <see cref="WorldLightingRules.MaxShadowedLightsPerRoom"/>
    /// shadow-capable instances per room, ambient-only profiles place nothing. Engine-free; used by the generator and tests.
    /// </summary>
    public static class RoomLightingPlanner
    {
        public const int MaxMainLightsPerRoom = 4;

        /// <summary>Distance between fixtures of one room (m): wide-beam fixtures cover more floor than bulbs and lamps.</summary>
        public static float SpacingFor(string fixture)
        {
            switch (fixture)
            {
                case "CeilingFluorescent": return 12f;
                case "CeilingPanel":
                case "HighBay": return 14f;
                case "Floodlight": return 20f;
                default: return 10f;
            }
        }

        public static List<PlannedLight> Plan(FacilityLayout layout, RoomDefinition room)
        {
            var result = new List<PlannedLight>(MaxMainLightsPerRoom + 1);
            if (layout == null || room == null || !layout.TryGetLightingProfile(room.LightingId, out LightingProfileDefinition profile))
            {
                return result;
            }

            bool hasGrid = layout.TryGetZone(room.ZoneId, out ZoneDefinition zone) && zone.GridId.Length > 0;
            float y = room.Type == "exterior" ? room.Floor + 6f : room.Ceiling - 0.3f;
            int shadowed = 0;

            if (!profile.IsAmbientOnly && profile.Powered.IsLit)
            {
                float spacing = SpacingFor(profile.Fixture);
                int nx = Math.Max(1, Math.Min(MaxMainLightsPerRoom, (int)Math.Ceiling(room.Rect.Width / spacing)));
                int nz = Math.Max(1, Math.Min(MaxMainLightsPerRoom / nx, (int)Math.Ceiling(room.Rect.Depth / spacing)));
                for (int ix = 0; ix < nx; ix++)
                {
                    for (int iz = 0; iz < nz; iz++)
                    {
                        float x = room.Rect.X0 + room.Rect.Width * (ix + 0.5f) / nx;
                        float z = room.Rect.Z0 + room.Rect.Depth * (iz + 0.5f) / nz;
                        bool shadow = WorldLightingRules.IsShadowCapable(profile.Fixture) && shadowed < WorldLightingRules.MaxShadowedLightsPerRoom;
                        shadowed += shadow ? 1 : 0;
                        result.Add(new PlannedLight(profile.Fixture, new WorldPoint(x, y, z), profile.Powered, false, shadow));
                    }
                }
            }

            string secondary = profile.FixtureSecondary.Length > 0 ? profile.FixtureSecondary : profile.Fixture;
            if (secondary.Length > 0)
            {
                // Zones with a grid: emergency light for the unpowered state. Zones without: accent fixture, if the profile has one.
                LightSpec spec = hasGrid ? profile.Unpowered : profile.Powered;
                bool place = hasGrid ? profile.Unpowered.IsLit : profile.FixtureSecondary.Length > 0 && profile.Powered.IsLit;
                if (place)
                {
                    var position = new WorldPoint(room.Rect.X0 + 0.4f, room.Floor + Math.Min(2.4f, room.Height - 0.3f), room.Rect.CenterZ);
                    bool shadow = WorldLightingRules.IsShadowCapable(secondary) && shadowed < WorldLightingRules.MaxShadowedLightsPerRoom;
                    result.Add(new PlannedLight(secondary, position, spec, true, shadow));
                }
            }

            return result;
        }
    }

    /// <summary>
    /// World-side check of rendering's lighting rules (Rendering.Domain.LightingRules; mirrored here because World may not
    /// reference Rendering assemblies – rendering's own test keeps both in sync with FacilityLayout.json).
    /// </summary>
    public static class WorldLightingRules
    {
        public const int MaxShadowedLightsPerRoom = 2;
        public const int MaxRealtimeLightsVisible = 16;

        /// <summary>LightProfile prefab kinds of rendering (LightFixtureCatalog), minus the player's flashlight.</summary>
        public static readonly string[] KnownFixtures =
        {
            "CeilingFluorescent", "CeilingPanel", "HighBay", "Practical", "DeskLamp", "EmergencyLight", "ScreenGlow",
            "Floodlight", "WindowLight", "ExamLamp", "FireGlow", "ElectricArc", "Strobe"
        };

        /// <summary>Fixtures whose prefab may take a realtime shadow slot (ShadowPolicy.WhenBudgetAllows).</summary>
        public static readonly string[] ShadowCapableFixtures = { "CeilingFluorescent", "HighBay", "DeskLamp", "Floodlight", "WindowLight", "ExamLamp" };

        public static bool IsShadowCapable(string fixture) => Array.IndexOf(ShadowCapableFixtures, fixture) >= 0;

        /// <summary>Checks fixtures, shadow limits per room and the visible-light budget (room + rooms seen through its openings).</summary>
        public static void Validate(FacilityLayout layout, List<LayoutIssue> issues)
        {
            foreach (LightingProfileDefinition profile in layout.LightingProfiles)
            {
                foreach (string fixture in new[] { profile.Fixture, profile.FixtureSecondary })
                {
                    if (fixture.Length > 0 && Array.IndexOf(KnownFixtures, fixture) < 0)
                    {
                        issues.Add(new LayoutIssue(LayoutIssueSeverity.Error, "lighting.fixture", profile.Id, "unknown LightProfile fixture '" + fixture + "'"));
                    }
                }

                if (profile.IsAmbientOnly && profile.Powered.IsLit)
                {
                    issues.Add(new LayoutIssue(LayoutIssueSeverity.Error, "lighting.ambient", profile.Id, "ambient-only profile must not define a lit key light"));
                }
            }

            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (RoomDefinition room in layout.Rooms)
            {
                List<PlannedLight> plan = RoomLightingPlanner.Plan(layout, room);
                int shadowed = 0;
                int main = 0;
                int secondary = 0;
                foreach (PlannedLight light in plan)
                {
                    shadowed += light.ShadowAllowed ? 1 : 0;
                    main += light.IsSecondary ? 0 : 1;
                    secondary += light.IsSecondary ? 1 : 0;
                }

                // With a grid, main and emergency lights are never on together (PoweredLightGroup); otherwise both are.
                bool hasGrid = layout.TryGetZone(room.ZoneId, out ZoneDefinition zone) && zone.GridId.Length > 0;
                int active = hasGrid ? Math.Max(main, secondary) : main + secondary;

                if (shadowed > MaxShadowedLightsPerRoom)
                {
                    issues.Add(new LayoutIssue(LayoutIssueSeverity.Error, "lighting.shadows", room.Id, shadowed + " shadow-capable lights (max " + MaxShadowedLightsPerRoom + ")"));
                }

                counts[room.Id] = active;
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                int visible = counts[room.Id];
                foreach (ConnectionDefinition connection in layout.GetConnections(room.Id))
                {
                    if (connection.IsWallOpening && counts.TryGetValue(connection.Other(room.Id), out int neighbour))
                    {
                        visible += neighbour;
                    }
                }

                if (visible > MaxRealtimeLightsVisible)
                {
                    issues.Add(new LayoutIssue(LayoutIssueSeverity.Error, "lighting.visible_budget", room.Id,
                        visible + " realtime lights in the room and the rooms seen through its openings (max " + MaxRealtimeLightsVisible + ")"));
                }
            }
        }
    }
}
