using System;
using System.Collections.Generic;
using System.Globalization;
using HollowBelow.Core.Ids;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Acoustic settings of one audio zone id ("audiozone.*", published by world-environment via AudioZoneChanged).</summary>
    public sealed class AudioZoneSettings
    {
        public string Id;
        public string ReverbPreset;
        /// <summary>Ambience bed cue (amb.*), empty = keep the zone default.</summary>
        public string Bed;
        /// <summary>Room tone cue (amb.*), empty = keep the zone default.</summary>
        public string RoomTone;
        /// <summary>0..1 incidental detail density.</summary>
        public float Liveliness;
        /// <summary>Safe room: music silent, world recedes (docs/systems/audio.md §5.2).</summary>
        public bool SafeRoom;
    }

    /// <summary>
    /// Parser for Audio/Content/audio_zones.tsv: audiozone_id, reverb_preset, bed, room_tone, liveliness, safe_room.
    /// Unknown ids fall back to the default zone. Hum presence and quiet rooms come from IHumField (world-environment).
    /// </summary>
    public static class AudioZoneTable
    {
        public static Dictionary<string, AudioZoneSettings> Parse(string text, ICollection<string> knownPresets, ICollection<string> knownCues, List<string> errors)
        {
            var result = new Dictionary<string, AudioZoneSettings>(StringComparer.Ordinal);
            if (text == null) return result;
            var lines = text.Replace("\r\n", "\n").Split('\n');
            bool header = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0 || lines[i].StartsWith("#", StringComparison.Ordinal)) continue;
                var c = lines[i].Split('\t');
                if (!header) { header = true; continue; }
                if (c.Length != 6) { errors?.Add($"line {i + 1}: expected 6 cells, got {c.Length}"); continue; }
                var z = new AudioZoneSettings { Id = c[0], ReverbPreset = c[1], Bed = c[2], RoomTone = c[3], SafeRoom = c[5] == "yes" };
                if (!StableIds.IsValid(z.Id) || StableIds.GetCategory(z.Id) != "audiozone") errors?.Add($"line {i + 1}: '{z.Id}' is not an audiozone.* id");
                else if (knownPresets != null && !knownPresets.Contains(z.ReverbPreset)) errors?.Add($"line {i + 1}: unknown reverb preset '{z.ReverbPreset}'");
                else if (knownCues != null && z.Bed.Length > 0 && !knownCues.Contains(z.Bed)) errors?.Add($"line {i + 1}: unknown bed cue '{z.Bed}'");
                else if (knownCues != null && z.RoomTone.Length > 0 && !knownCues.Contains(z.RoomTone)) errors?.Add($"line {i + 1}: unknown room tone cue '{z.RoomTone}'");
                else if (!float.TryParse(c[4], NumberStyles.Float, CultureInfo.InvariantCulture, out z.Liveliness) || z.Liveliness < 0f || z.Liveliness > 1f) errors?.Add($"line {i + 1}: liveliness must be 0..1");
                else if (c[5] != "yes" && c[5] != "no") errors?.Add($"line {i + 1}: safe_room must be yes/no");
                else if (result.ContainsKey(z.Id)) errors?.Add($"line {i + 1}: duplicate '{z.Id}'");
                else result.Add(z.Id, z);
            }
            return result;
        }
    }
}
