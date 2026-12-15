using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>How a world lighting profile is realised technically.</summary>
    public readonly struct LightingProfileMapping
    {
        public LightingProfileMapping(string profileId, LightFixtureKind fixture, LightFixtureKind? secondary = null, string note = null)
        {
            ProfileId = profileId;
            AmbientOnly = false;
            Fixture = fixture;
            Secondary = secondary;
            Note = note;
        }

        LightingProfileMapping(string profileId, string note)
        {
            ProfileId = profileId;
            AmbientOnly = true;
            Fixture = default;
            Secondary = null;
            Note = note;
        }

        /// <summary>World profile id from FacilityLayout.json (<c>lightingProfiles[].id</c>).</summary>
        public string ProfileId { get; }

        /// <summary>No placed light: ambient probes, local fog volume and the flashlight carry the room.</summary>
        public bool AmbientOnly { get; }

        /// <summary>Main LightProfile prefab (meaningless when <see cref="AmbientOnly"/>).</summary>
        public LightFixtureKind Fixture { get; }

        /// <summary>Optional second prefab for the unpowered/emergency state or an accent (e.g. desk lamp island).</summary>
        public LightFixtureKind? Secondary { get; }

        public string Note { get; }

        public static LightingProfileMapping Ambient(string profileId, string note) => new LightingProfileMapping(profileId, note);
    }

    /// <summary>
    /// Mapping of world-environment's lighting profiles (docs/systems/world.md §6.5) to LightProfile prefabs. Colour,
    /// intensity, flicker and powered/unpowered behaviour stay world data; this table only fixes the fixture technology.
    /// The fog value of a profile maps 1:1 to the density of a local <c>HollowBelowFog</c> volume (extinction 1/m).
    /// A test checks that every id in FacilityLayout.json is mapped.
    /// </summary>
    public static class LightingProfileMap
    {
        static readonly LightingProfileMapping[] s_All =
        {
            new LightingProfileMapping("lighting.array_waveform", LightFixtureKind.ScreenGlow, note: "large screens; slow beat via world flicker"),
            new LightingProfileMapping("lighting.candle_battery", LightFixtureKind.Practical),
            new LightingProfileMapping("lighting.cell_observation", LightFixtureKind.CeilingPanel),
            LightingProfileMapping.Ambient("lighting.dark", "flashlight only; keep silhouettes readable via probes"),
            new LightingProfileMapping("lighting.daylight_panel_dirty", LightFixtureKind.CeilingPanel, LightFixtureKind.EmergencyLight, "red emergency strips when unpowered"),
            new LightingProfileMapping("lighting.desk_lamp_green", LightFixtureKind.DeskLamp),
            new LightingProfileMapping("lighting.dirty_skylight", LightFixtureKind.WindowLight),
            new LightingProfileMapping("lighting.dirty_window_moon", LightFixtureKind.WindowLight),
            new LightingProfileMapping("lighting.electric_arc", LightFixtureKind.ElectricArc),
            new LightingProfileMapping("lighting.emergency_green_exit", LightFixtureKind.CeilingFluorescent, LightFixtureKind.EmergencyLight, "green exit lights unpowered, white light when restored"),
            new LightingProfileMapping("lighting.emergency_red", LightFixtureKind.EmergencyLight),
            new LightingProfileMapping("lighting.emergency_red_strobe", LightFixtureKind.Strobe),
            new LightingProfileMapping("lighting.exam_lamp", LightFixtureKind.ExamLamp),
            new LightingProfileMapping("lighting.exterior_floodlight_headframe", LightFixtureKind.Floodlight),
            LightingProfileMapping.Ambient("lighting.exterior_sleet_night", "moonlit ambient + dense fog volume; no local lights"),
            new LightingProfileMapping("lighting.exterior_sodium_gate", LightFixtureKind.Floodlight, note: "sodium colour from profile"),
            new LightingProfileMapping("lighting.fluorescent_cold", LightFixtureKind.CeilingFluorescent),
            new LightingProfileMapping("lighting.fluorescent_faulty", LightFixtureKind.CeilingFluorescent, LightFixtureKind.EmergencyLight, "red strips when unpowered"),
            new LightingProfileMapping("lighting.freezer_status", LightFixtureKind.EmergencyLight),
            new LightingProfileMapping("lighting.memory_fire", LightFixtureKind.FireGlow, LightFixtureKind.ScreenGlow, "flickering TV accent"),
            new LightingProfileMapping("lighting.memory_lab", LightFixtureKind.CeilingPanel),
            new LightingProfileMapping("lighting.monitor_glow", LightFixtureKind.ScreenGlow),
            new LightingProfileMapping("lighting.motion_sensor", LightFixtureKind.CeilingFluorescent, note: "sequenced on/off by world"),
            new LightingProfileMapping("lighting.night_light_blue", LightFixtureKind.Practical),
            new LightingProfileMapping("lighting.quiet_room", LightFixtureKind.CeilingPanel, note: "fog 0: no fog volume"),
            new LightingProfileMapping("lighting.resonance_pulse", LightFixtureKind.CeilingFluorescent, note: "pulse synced to heartbeat audio by world/story"),
            new LightingProfileMapping("lighting.salt_reflection", LightFixtureKind.Practical, note: "dim fill; glints come from the flashlight on WeatheredLit wet/salt materials"),
            new LightingProfileMapping("lighting.security_flood", LightFixtureKind.Floodlight),
            new LightingProfileMapping("lighting.server_led", LightFixtureKind.EmergencyLight),
            new LightingProfileMapping("lighting.sodium_industrial", LightFixtureKind.HighBay, LightFixtureKind.EmergencyLight, "red emergency lights when unpowered"),
            LightingProfileMapping.Ambient("lighting.sourceless", "ambient only; 'wrong' shadows are authored with an unshadowed directional fill per scene"),
            new LightingProfileMapping("lighting.stair_timer", LightFixtureKind.Practical, note: "90 s timer by world"),
            new LightingProfileMapping("lighting.streetlight_window", LightFixtureKind.WindowLight),
            new LightingProfileMapping("lighting.string_lights_mine", LightFixtureKind.Practical, note: "one ManagedLight per ~3 bulbs; other bulbs emissive only"),
            new LightingProfileMapping("lighting.studio_monitors", LightFixtureKind.ScreenGlow, LightFixtureKind.DeskLamp),
            new LightingProfileMapping("lighting.tungsten_warm", LightFixtureKind.Practical),
            new LightingProfileMapping("lighting.tv_static_glow", LightFixtureKind.ScreenGlow),
            new LightingProfileMapping("lighting.uv_germicidal", LightFixtureKind.CeilingFluorescent),
        };

        public static IReadOnlyList<LightingProfileMapping> All => s_All;

        public static bool TryGet(string profileId, out LightingProfileMapping mapping)
        {
            for (int i = 0; i < s_All.Length; i++)
            {
                if (string.Equals(s_All[i].ProfileId, profileId, StringComparison.Ordinal))
                {
                    mapping = s_All[i];
                    return true;
                }
            }
            mapping = default;
            return false;
        }
    }
}
