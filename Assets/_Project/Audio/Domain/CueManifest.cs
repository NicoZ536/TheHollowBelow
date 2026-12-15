using System;
using System.Collections.Generic;
using System.Globalization;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Mixer groups of ARCHITECTURE §10.9.</summary>
    public enum MixerGroup
    {
        Music,
        SfxPlayer,
        SfxWorld,
        SfxEnemies,
        Voice,
        Ambience,
        UI
    }

    /// <summary>Procurement state of a cue's audio files (docs/systems/audio.md §12).</summary>
    public enum CueAssetStatus
    {
        Missing,
        Placeholder,
        Final,
        NotRequired
    }

    /// <summary>One row of Content/audio_cues.tsv.</summary>
    public sealed class CueManifestEntry
    {
        public string Id;
        public MixerGroup Group;
        public SpatialMode Spatial;
        public bool Loop;
        public int Variants;
        public float MinDistance;
        public float MaxDistance;
        public float VolumeDb;
        public int Priority;
        public string Purpose;
        public string Source;
        public CueAssetStatus Status;

        /// <summary>Asset file names for this cue (ASSET_PIPELINE §3): A_&lt;Group&gt;_&lt;Name&gt;_&lt;nn&gt;.wav.</summary>
        public string FileName(int variantIndex)
        {
            string name = Id.Substring(Id.IndexOf('.') + 1).Replace('.', '_');
            var parts = name.Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            }
            string category = Id.Substring(0, Id.IndexOf('.'));
            string prefix = char.ToUpperInvariant(category[0]) + category.Substring(1);
            return "A_" + prefix + "_" + string.Join(string.Empty, parts) + "_" + (variantIndex + 1).ToString("00", CultureInfo.InvariantCulture) + ".wav";
        }

        /// <summary>Default playback settings derived from the manifest row.</summary>
        public AudioCueSpec ToSpec()
        {
            return new AudioCueSpec
            {
                Id = Id,
                Category = CategoryFor(Group, Id),
                Spatial = Spatial,
                Loop = Loop,
                MinDistance = Spatial == SpatialMode.TwoD ? 1f : MinDistance,
                MaxDistance = Spatial == SpatialMode.TwoD ? 2f : MaxDistance,
                VolumeDb = VolumeDb,
                Priority = Priority,
                Selection = Variants > 2 ? SelectionMode.ShuffleBag : SelectionMode.RandomNoRepeat,
                Occludable = Spatial != SpatialMode.TwoD && Group != MixerGroup.Music && Group != MixerGroup.UI,
                MaxInstances = Loop ? 1 : 4
            };
        }

        public static AudioCategory CategoryFor(MixerGroup group, string id)
        {
            switch (group)
            {
                case MixerGroup.Music: return AudioCategory.Music;
                case MixerGroup.SfxPlayer: return id.StartsWith("sfx.footstep.", StringComparison.Ordinal) ? AudioCategory.Footsteps : AudioCategory.PlayerFoley;
                case MixerGroup.SfxEnemies: return AudioCategory.Creature;
                case MixerGroup.Voice: return AudioCategory.Dialogue;
                case MixerGroup.Ambience: return id.EndsWith(".room_tone", StringComparison.Ordinal) ? AudioCategory.RoomTone : AudioCategory.Ambience;
                case MixerGroup.UI: return AudioCategory.UI;
                default: return id.StartsWith("sfx.hor.", StringComparison.Ordinal) ? AudioCategory.HorrorEvent : AudioCategory.Environment;
            }
        }
    }

    /// <summary>Parser and validator for the cue manifest (tab separated, '#' comment lines, header row).</summary>
    public static class CueManifest
    {
        public static readonly string[] Header = { "cue_id", "group", "spatial", "loop", "variants", "min_m", "max_m", "volume_db", "priority", "purpose", "source", "status" };

        public static Dictionary<string, CueManifestEntry> Parse(string text, List<string> errors)
        {
            var result = new Dictionary<string, CueManifestEntry>(StringComparer.Ordinal);
            if (text == null) return result;
            var lines = text.Replace("\r\n", "\n").Split('\n');
            bool header = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Trim().Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var c = line.Split('\t');
                if (!header)
                {
                    if (c.Length != Header.Length || c[0] != Header[0]) errors?.Add($"line {i + 1}: header must be: {string.Join(", ", Header)}");
                    header = true;
                    continue;
                }
                if (c.Length != Header.Length) { errors?.Add($"line {i + 1}: expected {Header.Length} cells, got {c.Length}"); continue; }
                var e = new CueManifestEntry { Id = c[0], Purpose = c[9], Source = c[10] };
                string problem = null;
                if (!TryGroup(c[1], out e.Group)) problem = $"unknown group '{c[1]}'";
                else if (!TrySpatial(c[2], out e.Spatial)) problem = $"unknown spatial '{c[2]}'";
                else if (c[3] != "yes" && c[3] != "no") problem = "loop must be yes/no";
                else if (!int.TryParse(c[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out e.Variants) || e.Variants < 1) problem = "variants must be ≥ 1";
                else if (!TryFloat(c[5], out e.MinDistance) || !TryFloat(c[6], out e.MaxDistance)) problem = "min_m/max_m must be numbers";
                else if (!TryFloat(c[7], out e.VolumeDb) || e.VolumeDb > 0f) problem = "volume_db must be ≤ 0";
                else if (!int.TryParse(c[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out e.Priority)) problem = "priority must be an integer";
                else if (!TryStatus(c[11], out e.Status)) problem = $"unknown status '{c[11]}'";
                e.Loop = c[3] == "yes";
                if (problem == null)
                {
                    problem = e.ToSpec().Validate();
                }
                if (problem != null) { errors?.Add($"line {i + 1} ({c[0]}): {problem}"); continue; }
                if (result.ContainsKey(e.Id)) { errors?.Add($"line {i + 1}: duplicate cue '{e.Id}'"); continue; }
                result.Add(e.Id, e);
            }
            return result;
        }

        /// <summary>Parses finite numbers only ("NaN"/"Infinity" are rejected, issue #104).</summary>
        private static bool TryFloat(string s, out float v) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool TryGroup(string s, out MixerGroup g)
        {
            switch (s)
            {
                case "Music": g = MixerGroup.Music; return true;
                case "SFX/Player": g = MixerGroup.SfxPlayer; return true;
                case "SFX/World": g = MixerGroup.SfxWorld; return true;
                case "SFX/Enemies": g = MixerGroup.SfxEnemies; return true;
                case "Voice": g = MixerGroup.Voice; return true;
                case "Ambience": g = MixerGroup.Ambience; return true;
                case "UI": g = MixerGroup.UI; return true;
                default: g = MixerGroup.SfxWorld; return false;
            }
        }

        private static bool TrySpatial(string s, out SpatialMode m)
        {
            switch (s)
            {
                case "2D": m = SpatialMode.TwoD; return true;
                case "3D": m = SpatialMode.ThreeD; return true;
                case "3D-near": m = SpatialMode.ThreeDNearField; return true;
                default: m = SpatialMode.ThreeD; return false;
            }
        }

        private static bool TryStatus(string s, out CueAssetStatus st)
        {
            switch (s)
            {
                case "missing": st = CueAssetStatus.Missing; return true;
                case "placeholder": st = CueAssetStatus.Placeholder; return true;
                case "final": st = CueAssetStatus.Final; return true;
                case "not_required": st = CueAssetStatus.NotRequired; return true;
                default: st = CueAssetStatus.Missing; return false;
            }
        }
    }
}
