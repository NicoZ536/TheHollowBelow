using System.Collections.Generic;
using HollowBelow.Audio.Domain;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Room acoustics presets of docs/systems/audio.md §4.3 in Unity reverb units (mB, seconds, %).
    /// Values are design starting points, tuned by ear in the vertical slice.
    /// </summary>
    public static class ReverbPresetLibrary
    {
        private static Dictionary<string, ReverbPreset> _presets;

        public const string Default = "corridor_concrete";

        public static bool TryGet(string id, out ReverbPreset preset)
        {
            if (_presets == null) Build();
            return _presets.TryGetValue(id ?? string.Empty, out preset);
        }

        public static IEnumerable<ReverbPreset> All
        {
            get
            {
                if (_presets == null) Build();
                return _presets.Values;
            }
        }

        private static void Build()
        {
            _presets = new Dictionary<string, ReverbPreset>();
            Add("studio_treated", 0.25f, 0.4f, -2600, -1800, 0.002f, -3000, 0.004f, 100f);
            Add("outdoor_snow", 0.4f, 0.2f, -2400, -2500, 0.015f, -2200, 0.02f, 30f);
            Add("lift_cage", 0.6f, 0.9f, -1400, -500, 0.005f, -1600, 0.01f, 60f);
            Add("shaft_vertical", 3.5f, 0.7f, -900, -600, 0.04f, -700, 0.05f, 40f);
            Add("corridor_concrete", 1.1f, 0.8f, -1100, -500, 0.012f, -800, 0.02f, 70f);
            Add("office_small", 0.45f, 0.5f, -1800, -1200, 0.004f, -1500, 0.008f, 90f);
            Add("canteen_tiled", 1.4f, 1.1f, -800, -200, 0.01f, -600, 0.018f, 85f);
            Add("clinical_room", 0.6f, 0.8f, -1500, -700, 0.005f, -1200, 0.01f, 80f);
            Add("quiet_room_dead", 0.1f, 0.1f, -9000, -9000, 0f, -9000, 0f, 100f);
            Add("server_hall", 0.9f, 0.8f, -1300, -600, 0.008f, -1000, 0.015f, 60f);
            Add("lab_hard", 0.8f, 1.2f, -1200, -300, 0.006f, -900, 0.012f, 70f);
            Add("archive_paper", 0.5f, 0.4f, -1900, -1500, 0.006f, -1600, 0.01f, 90f);
            Add("maintenance_tunnel", 1.6f, 0.8f, -1000, -500, 0.015f, -700, 0.025f, 55f);
            Add("salt_gallery", 2.4f, 0.5f, -900, -1100, 0.025f, -600, 0.04f, 50f);
            Add("salt_cavern_huge", 8.5f, 0.7f, -600, -700, 0.08f, -300, 0.1f, 30f);
            Add("forest_snow", 0.5f, 0.3f, -2200, -2400, 0.02f, -2000, 0.03f, 40f);
            Add("memory_soft", 1.8f, 0.4f, -1200, -1600, 0.03f, -500, 0.04f, 100f);
            Add("void_blind", 2.2f, 1.0f, -900, -300, 0.02f, -500, 0.03f, 100f);
        }

        private static void Add(string id, float decay, float hfRatio, int room, int roomHf, float reflectionsDelay, int reverbLevel, float reverbDelay, float diffusion)
        {
            var preset = new ReverbPreset
            {
                Id = id,
                DecayTime = decay,
                DecayHfRatio = hfRatio,
                Room = room,
                RoomHf = roomHf,
                Reflections = reverbLevel - 200,
                ReflectionsDelay = reflectionsDelay,
                ReverbLevel = reverbLevel,
                ReverbDelay = reverbDelay,
                Diffusion = diffusion,
                Density = 100f
            };
            _presets.Add(id, preset);
        }
    }
}
