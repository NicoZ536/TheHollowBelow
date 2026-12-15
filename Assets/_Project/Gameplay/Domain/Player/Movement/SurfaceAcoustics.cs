using System.Collections.Generic;

namespace HollowBelow.Gameplay.Player
{
    /// <summary>
    /// Floor surfaces (ARCHITECTURE §11.3): physics material "PM_Metal_Grate" → surface id "surface.metal_grate".
    /// Gameplay derives the footstep noise multiplier, audio the cue "sfx.footstep.&lt;surface&gt;".
    /// </summary>
    public static class SurfaceAcoustics
    {
        public const string DefaultSurface = "surface.concrete";

        private static readonly Dictionary<string, float> Multipliers = new Dictionary<string, float>
        {
            { "surface.concrete", 1f },
            { "surface.tile", 1.1f },
            { "surface.metal_solid", 1.3f },
            { "surface.metal_grate", 1.5f },
            { "surface.wood", 1.1f },
            { "surface.carpet", 0.55f },
            { "surface.gravel", 1.35f },
            { "surface.dirt", 0.7f },
            { "surface.water_shallow", 1.4f },
            { "surface.glass_debris", 1.8f },
            { "surface.snow", 0.6f },
            { "surface.salt", 1.2f },
            { "surface.drywall", 1f },
            { "surface.glass", 1.3f },
            { "surface.shielded_wall", 1f },
            { "surface.door", 1.1f }
        };

        private static readonly Dictionary<string, string> MaterialCache = new Dictionary<string, string>();

        /// <summary>Maps a physics material name to a surface id; unknown/empty names give <see cref="DefaultSurface"/>.</summary>
        public static string SurfaceFromMaterialName(string materialName)
        {
            if (string.IsNullOrEmpty(materialName))
            {
                return DefaultSurface;
            }

            if (MaterialCache.TryGetValue(materialName, out string cached))
            {
                return cached;
            }

            string name = materialName;
            int instanceSuffix = name.IndexOf(" (Instance)", System.StringComparison.Ordinal);
            if (instanceSuffix >= 0)
            {
                name = name.Substring(0, instanceSuffix);
            }

            string surface = DefaultSurface;
            if (name.StartsWith("PM_", System.StringComparison.Ordinal) && name.Length > 3)
            {
                string candidate = "surface." + name.Substring(3).ToLowerInvariant();
                if (Multipliers.ContainsKey(candidate))
                {
                    surface = candidate;
                }
            }

            MaterialCache[materialName] = surface;
            return surface;
        }

        public static float NoiseMultiplier(string surfaceId) =>
            surfaceId != null && Multipliers.TryGetValue(surfaceId, out float m) ? m : 1f;

        /// <summary>"surface.metal_grate" → "sfx.footstep.metal_grate".</summary>
        public static string FootstepCue(string surfaceId)
        {
            string id = string.IsNullOrEmpty(surfaceId) ? DefaultSurface : surfaceId;
            return "sfx.footstep." + id.Substring(id.IndexOf('.') + 1);
        }
    }
}
