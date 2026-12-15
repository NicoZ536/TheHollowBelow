using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Reverb preset parameters. Mirrors Unity's SFX Reverb / AudioReverbFilter parameter set.</summary>
    [Serializable]
    public sealed class ReverbPreset
    {
        public string Id = string.Empty;
        public string Description = string.Empty;
        /// <summary>Design target RT60 in seconds (decay time).</summary>
        public float DecayTime = 1f;
        /// <summary>Ratio of high-frequency to low-frequency decay (0.1..2).</summary>
        public float DecayHfRatio = 0.8f;
        /// <summary>Room level in mB (-10000..0).</summary>
        public float Room = -1000f;
        public float RoomHf = -400f;
        public float RoomLf;
        public float Reflections = -800f;
        /// <summary>Seconds.</summary>
        public float ReflectionsDelay = 0.01f;
        public float ReverbLevel = -600f;
        /// <summary>Seconds (pre-delay of the late reverb).</summary>
        public float ReverbDelay = 0.02f;
        /// <summary>0..100 %.</summary>
        public float Diffusion = 100f;
        public float Density = 100f;
        public float HfReference = 5000f;
        public float LfReference = 250f;

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(Id)) return "Reverb preset without id.";
            if (DecayTime < 0.05f || DecayTime > 20f) return $"{Id}: DecayTime out of range 0.05..20.";
            if (DecayHfRatio < 0.1f || DecayHfRatio > 2f) return $"{Id}: DecayHfRatio out of range 0.1..2.";
            if (Room < -10000f || Room > 0f) return $"{Id}: Room out of range -10000..0 mB.";
            if (Diffusion < 0f || Diffusion > 100f || Density < 0f || Density > 100f) return $"{Id}: Diffusion/Density out of range 0..100.";
            if (ReflectionsDelay < 0f || ReflectionsDelay > 0.3f) return $"{Id}: ReflectionsDelay out of range 0..0.3 s.";
            if (ReverbDelay < 0f || ReverbDelay > 0.1f) return $"{Id}: ReverbDelay out of range 0..0.1 s.";
            return null;
        }
    }

    /// <summary>Listener's relation to one zone for blending.</summary>
    public struct ZoneProximity
    {
        public string PresetId;
        /// <summary>Signed penetration depth in metres: positive inside the zone, negative outside.</summary>
        public float Penetration;
        public float BlendWidth;
        /// <summary>Tie-breaker for nested zones (higher wins).</summary>
        public int Priority;
    }

    public struct ReverbWeight
    {
        public string PresetId;
        public float Weight;
    }

    /// <summary>Blends up to three reverb presets around zone borders (AUDIO_ARCHITECTURE.md 4.3).</summary>
    public static class ReverbBlendModel
    {
        public const int MaxBlended = 3;

        public static List<ReverbWeight> Compute(IReadOnlyList<ZoneProximity> zones)
        {
            var raw = new List<ReverbWeight>();
            if (zones == null) return raw;

            int topPriority = int.MinValue;
            foreach (var z in zones) if (z.Penetration > 0f && z.Priority > topPriority) topPriority = z.Priority;

            foreach (var z in zones)
            {
                float width = Math.Max(0.01f, z.BlendWidth);
                float w = AudioMath.Clamp01((z.Penetration + width * 0.5f) / width);
                // Nested zones: a higher-priority zone the listener is inside suppresses lower ones.
                if (topPriority != int.MinValue && z.Priority < topPriority) w *= 0.25f;
                if (w <= 0.001f) continue;
                MergeMax(raw, z.PresetId, w);
            }

            raw.Sort((a, b) => b.Weight.CompareTo(a.Weight));
            if (raw.Count > MaxBlended) raw.RemoveRange(MaxBlended, raw.Count - MaxBlended);
            float sum = 0f;
            foreach (var r in raw) sum += r.Weight;
            if (sum <= 0f) return raw;
            for (int i = 0; i < raw.Count; i++) raw[i] = new ReverbWeight { PresetId = raw[i].PresetId, Weight = raw[i].Weight / sum };
            return raw;
        }

        private static void MergeMax(List<ReverbWeight> list, string id, float weight)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].PresetId != id) continue;
                if (weight > list[i].Weight) list[i] = new ReverbWeight { PresetId = id, Weight = weight };
                return;
            }
            list.Add(new ReverbWeight { PresetId = id, Weight = weight });
        }
    }
}
