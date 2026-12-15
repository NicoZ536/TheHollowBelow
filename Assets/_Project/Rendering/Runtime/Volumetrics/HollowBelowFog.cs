using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Volume override for the volumetric fog (public, docs/systems/rendering.md §5). world-environment places local
    /// Volumes (box collider + blend distance) per room and sets <see cref="density"/> to the room's fog value
    /// (<c>RoomMarker.FogDensity</c> / lighting profile "fog", extinction 1/m). Parameters that are not overridden keep
    /// the values of the renderer's <see cref="VolumetricFogFeature"/>. Density 0 skips the fog passes entirely.
    /// </summary>
    [Serializable, VolumeComponentMenu("Hollow Below/Fog")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class HollowBelowFog : VolumeComponent
    {
        [Tooltip("Extinction coefficient at base height (1/m). 0 = no fog in this area.")]
        public ClampedFloatParameter density = new ClampedFloatParameter(0.035f, 0f, 0.5f);

        [Tooltip("World height where the fog density equals 'density'.")]
        public FloatParameter baseHeight = new FloatParameter(0f);

        [Tooltip("Exponential height falloff (1/m). 0 = uniform fog.")]
        public ClampedFloatParameter heightFalloff = new ClampedFloatParameter(0.12f, 0f, 2f);

        [Tooltip("Henyey-Greenstein anisotropy (>0 = bright shafts toward lights).")]
        public ClampedFloatParameter anisotropy = new ClampedFloatParameter(0.55f, -0.9f, 0.9f);

        [Tooltip("Scattering albedo (dust/moisture tint).")]
        public ColorParameter albedo = new ColorParameter(new Color(0.82f, 0.86f, 0.9f), false, false, true);

        [Tooltip("Constant in-scattered ambient (HDR). Keeps dark rooms readable instead of black.")]
        public ColorParameter ambient = new ColorParameter(new Color(0.012f, 0.014f, 0.018f), true, false, true);
    }
}
