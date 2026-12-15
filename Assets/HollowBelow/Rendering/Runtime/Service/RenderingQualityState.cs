using HollowBelow.Rendering.Core;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Snapshot of the currently applied quality, readable from renderer features, shaders
    /// helpers and gameplay-side visual components without a reference to the service.
    /// Written exclusively by <see cref="GraphicsSettingsService"/>.
    /// </summary>
    public static class RenderingQualityState
    {
        static GraphicsSettingsData s_Current = BuiltInProfiles.Create(GraphicsProfileId.Medium);

        /// <summary>Effective settings (profile + adaptive adjustments). Do not modify – it is a shared instance.</summary>
        public static GraphicsSettingsData Current => s_Current;

        /// <summary>Incremented on every apply, so cached consumers can detect changes cheaply.</summary>
        public static int Version { get; private set; }

        /// <summary>The light treated as "hero" light (usually the player's flashlight): never culled, first shadow slot, contact shadows.</summary>
        public static Light HeroLight { get; private set; }

        public static event System.Action<Light> HeroLightChanged;

        internal static void Set(GraphicsSettingsData settings)
        {
            s_Current = settings;
            Version++;
        }

        /// <summary>
        /// Registers the hero light. Pass null to clear. Usually called by <see cref="HeroLight"/>
        /// components – gameplay code only needs to add that component to the flashlight.
        /// </summary>
        public static void SetHeroLight(Light light)
        {
            if (HeroLight == light) return;
            HeroLight = light;
            HeroLightChanged?.Invoke(light);
        }
    }
}
