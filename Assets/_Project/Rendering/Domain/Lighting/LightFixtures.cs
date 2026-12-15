using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>Light shapes allowed for placed lights. Directional lights are scene-level (one per scene, owned by rendering).</summary>
    public enum FixtureShape
    {
        Spot = 0,
        Point = 1
    }

    /// <summary>Realtime shadow policy of a fixture; the light budget decides per frame within the tier's limits.</summary>
    public enum ShadowPolicy
    {
        /// <summary>Never casts realtime shadows (baked/probe lighting carries its occlusion).</summary>
        Never = 0,

        /// <summary>Casts shadows while a shadow slot of the tier is free (spot: 1 slot, point: <see cref="LightingRules.PointShadowSlotCost"/>).</summary>
        WhenBudgetAllows = 1,

        /// <summary>Always shadowed (only the hero light / flashlight).</summary>
        Always = 2
    }

    /// <summary>
    /// The LightProfile prefabs (<c>Rendering/Prefabs/LightProfiles/LP_&lt;Kind&gt;.prefab</c>). world-environment places only
    /// these; colour and intensity come from the world lighting profile (powered/unpowered), flicker from world's FaultyLight.
    /// </summary>
    public enum LightFixtureKind
    {
        CeilingFluorescent = 0,
        CeilingPanel = 1,
        HighBay = 2,
        Practical = 3,
        DeskLamp = 4,
        EmergencyLight = 5,
        ScreenGlow = 6,
        Floodlight = 7,
        WindowLight = 8,
        ExamLamp = 9,
        FireGlow = 10,
        ElectricArc = 11,
        Strobe = 12,
        Flashlight = 13
    }

    /// <summary>Technical specification of one LightProfile prefab.</summary>
    public sealed class LightFixtureSpec
    {
        public LightFixtureKind kind;
        public FixtureShape shape;
        /// <summary>Range in metres.</summary>
        public float range;
        /// <summary>Spot outer angle in degrees (ignored for point lights).</summary>
        public float outerAngle;
        /// <summary>Spot inner angle as a fraction of the outer angle (soft falloff).</summary>
        public float innerFraction = 0.45f;
        /// <summary>Default colour temperature (K) when the world profile gives no colour.</summary>
        public float colorTemperature;
        /// <summary>
        /// Authored intensity (URP units, inverse-square falloff). World profile intensities are relative factors on top
        /// (1 = this value), so profiles stay comparable across fixtures.
        /// </summary>
        public float intensity;
        public ShadowPolicy shadows;
        /// <summary>ManagedLight priority 0–5 (shadow slots and budget order).</summary>
        public float priority;
        /// <summary>Whether the budget may switch it off when far/over budget.</summary>
        public bool allowCulling = true;
        /// <summary>Scattering in the volumetric fog (0 = no VolumetricLight component).</summary>
        public float volumetric;
        /// <summary>Adds a VolumetricBeam cone mesh (visible shaft on every tier).</summary>
        public bool beam;
        /// <summary>The prefab's light child points straight down (ceiling/desk fixtures); otherwise it points along +Z of the root.</summary>
        public bool pointsDown;
        /// <summary>Shadow near plane (m); larger values reduce acne on fixtures mounted close to walls.</summary>
        public float shadowNearPlane = 0.1f;
        /// <summary>Usage note for tooling (the German placement guide is docs/systems/rendering.md).</summary>
        public string usage;

        public string PrefabName => "LP_" + kind;
    }

    /// <summary>The fixture catalogue (single source for the prefab generator, the docs table and the tests).</summary>
    public static class LightFixtureCatalog
    {
        static readonly LightFixtureSpec[] s_All =
        {
            new LightFixtureSpec { kind = LightFixtureKind.CeilingFluorescent, pointsDown = true, shape = FixtureShape.Spot, range = 6f, outerAngle = 130f, innerFraction = 0.35f,
                colorTemperature = 4500f, intensity = 6f, shadows = ShadowPolicy.WhenBudgetAllows, priority = 1f, volumetric = 0.4f,
                usage = "Fluorescent tubes (corridors, labs, clinic, UV). Ceiling mounted, pointing down." },
            new LightFixtureSpec { kind = LightFixtureKind.CeilingPanel, pointsDown = true, shape = FixtureShape.Spot, range = 7f, outerAngle = 150f, innerFraction = 0.3f,
                colorTemperature = 5500f, intensity = 5f, shadows = ShadowPolicy.Never, priority = 0.8f, volumetric = 0.3f,
                usage = "Large ceiling panels (daylight ceiling, observation cells). Soft, no realtime shadows." },
            new LightFixtureSpec { kind = LightFixtureKind.HighBay, pointsDown = true, shape = FixtureShape.Spot, range = 14f, outerAngle = 100f,
                colorTemperature = 2000f, intensity = 18f, shadows = ShadowPolicy.WhenBudgetAllows, priority = 1.5f, volumetric = 1f, beam = true,
                shadowNearPlane = 0.3f, usage = "High-bay lamps (sodium/industrial) in tall halls." },
            new LightFixtureSpec { kind = LightFixtureKind.Practical, shape = FixtureShape.Point, range = 4f,
                colorTemperature = 2700f, intensity = 3f, shadows = ShadowPolicy.Never, priority = 0.7f, volumetric = 0.5f,
                usage = "Bulbs, candles, battery lanterns, string-light bulbs, night lights." },
            new LightFixtureSpec { kind = LightFixtureKind.DeskLamp, pointsDown = true, shape = FixtureShape.Spot, range = 3f, outerAngle = 85f,
                colorTemperature = 3000f, intensity = 3f, shadows = ShadowPolicy.WhenBudgetAllows, priority = 1.2f, volumetric = 0.2f,
                usage = "Desk/banker lamps: small pools of light with shadows of desk objects." },
            new LightFixtureSpec { kind = LightFixtureKind.EmergencyLight, shape = FixtureShape.Point, range = 3.5f,
                colorTemperature = 1800f, intensity = 1.5f, shadows = ShadowPolicy.Never, priority = 0.6f, volumetric = 0.4f,
                usage = "Emergency lights, exit signs, status LEDs (colour from the world profile, e.g. red/green)." },
            new LightFixtureSpec { kind = LightFixtureKind.ScreenGlow, shape = FixtureShape.Spot, range = 3f, outerAngle = 120f, innerFraction = 0.2f,
                colorTemperature = 7500f, intensity = 1.5f, shadows = ShadowPolicy.Never, priority = 0.5f, volumetric = 0.2f,
                usage = "Monitors, TVs, large screens - in front of the screen, pointing outwards." },
            new LightFixtureSpec { kind = LightFixtureKind.Floodlight, shape = FixtureShape.Spot, range = 25f, outerAngle = 50f,
                colorTemperature = 5000f, intensity = 40f, shadows = ShadowPolicy.WhenBudgetAllows, priority = 3f, volumetric = 1.2f, beam = true,
                shadowNearPlane = 0.5f, usage = "Security/flood lights (exterior, airlocks). Hard, long shadows." },
            new LightFixtureSpec { kind = LightFixtureKind.WindowLight, shape = FixtureShape.Spot, range = 10f, outerAngle = 60f,
                colorTemperature = 9000f, intensity = 4f, shadows = ShadowPolicy.WhenBudgetAllows, priority = 2f, volumetric = 1f, beam = true,
                shadowNearPlane = 0.3f, usage = "Moon/street light through windows and skylights; place outside the opening (window-frame shadows)." },
            new LightFixtureSpec { kind = LightFixtureKind.ExamLamp, pointsDown = true, shape = FixtureShape.Spot, range = 4f, outerAngle = 40f, innerFraction = 0.6f,
                colorTemperature = 4800f, intensity = 12f, shadows = ShadowPolicy.WhenBudgetAllows, priority = 2.5f, volumetric = 0.6f, beam = true,
                usage = "Directed examination/work lamps as a room's only light source." },
            new LightFixtureSpec { kind = LightFixtureKind.FireGlow, shape = FixtureShape.Point, range = 8f,
                colorTemperature = 1900f, intensity = 8f, shadows = ShadowPolicy.Never, priority = 1.5f, volumetric = 1f,
                usage = "Fire glow (memory sequences). Flicker via world (FaultyLight)." },
            new LightFixtureSpec { kind = LightFixtureKind.ElectricArc, shape = FixtureShape.Point, range = 9f,
                colorTemperature = 8000f, intensity = 10f, shadows = ShadowPolicy.Never, priority = 2f, volumetric = 0.8f,
                usage = "Arcs of broken switchgear. Bursts via world (FaultyLight, honours reduce_flashing)." },
            new LightFixtureSpec { kind = LightFixtureKind.Strobe, shape = FixtureShape.Spot, range = 8f, outerAngle = 120f,
                colorTemperature = 1800f, intensity = 8f, shadows = ShadowPolicy.Never, priority = 1.5f, volumetric = 0.8f,
                usage = "Beacon/strobe at airlocks. Timing via world; slow pulsing with reduce_flashing." },
            new LightFixtureSpec { kind = LightFixtureKind.Flashlight, shape = FixtureShape.Spot, range = 18f, outerAngle = 55f, innerFraction = 0.45f,
                colorTemperature = 5600f, intensity = 30f, shadows = ShadowPolicy.Always, priority = 5f, allowCulling = false, volumetric = 1f,
                shadowNearPlane = 0.08f, usage = "The player's flashlight (gameplay-ai) - the only hero light, see FlashlightSpec." },
        };

        public static IReadOnlyList<LightFixtureSpec> All => s_All;

        public static LightFixtureSpec Get(LightFixtureKind kind)
        {
            for (int i = 0; i < s_All.Length; i++)
                if (s_All[i].kind == kind) return s_All[i];
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "No spec for fixture kind");
        }
    }

    /// <summary>Lighting rules shared by the light budget, the prefab generator and the docs.</summary>
    public static class LightingRules
    {
        /// <summary>A point light shadow renders six cube faces; it uses this many of the tier's shadow slots.</summary>
        public const int PointShadowSlotCost = 3;

        /// <summary>Realtime shadowed lights per room besides the flashlight (ARCHITECTURE §10.8, world.md §7.2).</summary>
        public const int MaxShadowedLightsPerRoom = 2;

        /// <summary>Realtime lights visible at once (PERFORMANCE_REQUIREMENTS §6).</summary>
        public const int MaxRealtimeLightsVisible = 16;

        public static int ShadowSlotCost(FixtureShape shape) => shape == FixtureShape.Point ? PointShadowSlotCost : 1;

        /// <summary>
        /// Whether a light may take a shadow slot. The hero light is always admitted (it is evaluated first and counts against
        /// the slots); other lights need a policy that allows shadows and enough free slots for their shape.
        /// </summary>
        public static bool CanCastShadow(FixtureShape shape, ShadowPolicy policy, bool isHero, int usedSlots, int maxSlots)
        {
            if (isHero || policy == ShadowPolicy.Always) return true;
            if (policy == ShadowPolicy.Never) return false;
            return usedSlots + ShadowSlotCost(shape) <= maxSlots;
        }

        /// <summary>Effective shadow tile size (px) of a light for a profile: hero → hero tile, others → additional tile.</summary>
        public static int ShadowResolution(bool isHero, GraphicsSettingsData s) =>
            isHero ? s.heroShadowResolution : s.additionalLightShadowResolution;

        /// <summary>Most shadowed non-hero spot lights a profile can show at once.</summary>
        public static int ShadowedSpotsBesidesHero(GraphicsSettingsData s) => Math.Max(0, s.maxShadowedAdditionalLights - 1);

        /// <summary>Whether any point light shadow fits next to the flashlight in this profile.</summary>
        public static bool PointShadowsPossible(GraphicsSettingsData s) => s.maxShadowedAdditionalLights - 1 >= PointShadowSlotCost;

        /// <summary>
        /// Checks a room's planned fixtures against the placement rules. Returns human-readable problems (empty = valid).
        /// </summary>
        public static List<string> ValidateRoom(IReadOnlyList<LightFixtureKind> fixtures)
        {
            var problems = new List<string>();
            if (fixtures == null) return problems;
            int shadowed = 0, realtime = 0, hero = 0;
            for (int i = 0; i < fixtures.Count; i++)
            {
                var spec = LightFixtureCatalog.Get(fixtures[i]);
                if (spec.kind == LightFixtureKind.Flashlight) { hero++; continue; }
                realtime++;
                if (spec.shadows == ShadowPolicy.WhenBudgetAllows) shadowed++;
            }
            if (hero > 0) problems.Add("Flashlight is the player's hero light and must not be placed in rooms.");
            if (shadowed > MaxShadowedLightsPerRoom)
                problems.Add("Room has " + shadowed + " shadow-capable fixtures; at most " + MaxShadowedLightsPerRoom +
                             " (use CeilingPanel/Practical for the rest or bake them).");
            if (realtime > MaxRealtimeLightsVisible)
                problems.Add("Room has " + realtime + " realtime fixtures; at most " + MaxRealtimeLightsVisible + " may be visible at once.");
            return problems;
        }
    }

    /// <summary>
    /// Flashlight specification for gameplay-ai (prefab <c>LP_Flashlight</c>). Values per tier come from the active profile;
    /// the constants here are the authored light. Battery dimming, toggling and aiming are gameplay's.
    /// </summary>
    public static class FlashlightSpec
    {
        public static LightFixtureSpec Light => LightFixtureCatalog.Get(LightFixtureKind.Flashlight);

        /// <summary>Recommended mount offset from the camera (m): right, down, forward – avoids flat frontal lighting.</summary>
        public const float OffsetRight = 0.18f, OffsetDown = 0.12f, OffsetForward = 0.25f;

        /// <summary>Lowest intensity fraction gameplay should use for an "empty" battery before switching off (readability).</summary>
        public const float MinBatteryIntensityFraction = 0.15f;

        /// <summary>Maximum on/off toggles per second gameplay may produce (photosensitivity; WCAG 2.3.1).</summary>
        public const float MaxToggleRateHz = 3f;
    }
}
