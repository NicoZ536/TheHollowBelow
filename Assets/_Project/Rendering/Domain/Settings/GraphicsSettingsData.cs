using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// Complete, engine-independent description of every graphics setting the rendering
    /// system controls. Public fields so it serialises with UnityEngine.JsonUtility and
    /// System.Text.Json alike. All members are value types, so <see cref="Clone"/> is a
    /// full deep copy.
    ///
    /// Units: distances in metres, resolutions in pixels, memory in megabytes, time in ms.
    /// </summary>
    [Serializable]
    public sealed class GraphicsSettingsData : IEquatable<GraphicsSettingsData>
    {
        // ---------------------------------------------------------------- frame pacing
        /// <summary>Target frames per second. 0 = uncapped (only meaningful with vSync off).</summary>
        public int targetFrameRate = 60;
        /// <summary>Frame rate the adaptive controller budgets for; 0 = use <see cref="targetFrameRate"/>.
        /// Set when the player uncaps the frame rate: the budget then stays at the profile's target.</summary>
        public int budgetFrameRate = 0;
        /// <summary>0 = off, 1 = every vblank, 2 = every second vblank (30 FPS on 60 Hz).</summary>
        public int vSyncCount = 1;

        // ---------------------------------------------------------------- resolution
        /// <summary>Base internal render scale (1 = native).</summary>
        public float renderScale = 1f;
        /// <summary>Allow the adaptive controller to vary the render scale between min and max.</summary>
        public bool dynamicResolution = true;
        public float minRenderScale = 0.7f;
        public float maxRenderScale = 1f;
        public UpscalerMode upscaler = UpscalerMode.Stp;
        /// <summary>0..1. FSR1 sharpness or TAA contrast-adaptive sharpening.</summary>
        public float sharpness = 0.3f;

        // ---------------------------------------------------------------- anti-aliasing
        public AntiAliasingMode antiAliasing = AntiAliasingMode.Smaa;
        /// <summary>SMAA quality (Low/Medium/High; Off is treated as Low).</summary>
        public EffectQuality smaaQuality = EffectQuality.Medium;
        /// <summary>TAA quality; also used by STP whenever it upscales (URP then forces temporal AA).</summary>
        public TemporalQuality temporalQuality = TemporalQuality.High;
        /// <summary>1, 2, 4 or 8. Must be 1 when temporal AA / STP is used (URP restriction).</summary>
        public int msaaSamples = 1;

        // ---------------------------------------------------------------- shadows
        public int mainLightShadowResolution = 2048;
        public int additionalShadowAtlasResolution = 2048;
        /// <summary>Shadow tile of the hero light (flashlight) – URP per-light tier "High" of this profile's pipeline asset.</summary>
        public int heroShadowResolution = 1024;
        /// <summary>Shadow tile of other shadowed lights – URP per-light tier "Medium" of this profile's pipeline asset.</summary>
        public int additionalLightShadowResolution = 512;
        public float shadowDistance = 40f;
        public int shadowCascades = 2;
        public bool softShadows = true;
        public SoftShadowLevel softShadowQuality = SoftShadowLevel.Medium;
        /// <summary>Maximum number of additional (spot/point) lights that may cast realtime shadows at once.</summary>
        public int maxShadowedAdditionalLights = 4;
        /// <summary>Screen-space contact shadows (main light + hero light, see ContactShadows docs).</summary>
        public bool contactShadows = true;
        public int contactShadowSteps = 8;

        // ---------------------------------------------------------------- lighting
        /// <summary>Maximum number of simultaneously enabled dynamic (non-baked) additional lights.</summary>
        public int maxDynamicLights = 16;
        /// <summary>Dynamic lights further away than this are disabled by the light budget.</summary>
        public float dynamicLightCullDistance = 40f;
        public bool realtimeReflectionProbes = false;

        // ---------------------------------------------------------------- GPU effects
        public EffectQuality ambientOcclusion = EffectQuality.Medium;
        public EffectQuality volumetrics = EffectQuality.Medium;
        public bool bloom = true;
        public bool bloomHighQuality = false;
        public bool depthOfField = true;
        public bool depthOfFieldHighQuality = false;
        /// <summary>Player preference; off by default on every profile.</summary>
        public bool motionBlur = false;
        public EffectQuality motionBlurQuality = EffectQuality.Low;
        public int colorGradingLutSize = 32;
        public bool filmGrain = true;
        /// <summary>Display calibration (gfx.brightness, 0.5..1.5); applied as post exposure log2(brightness).</summary>
        public float brightness = 1f;
        public bool hdr = true;
        /// <summary>64-bit HDR colour buffer (better banding in dark gradients, more bandwidth).</summary>
        public bool hdr64Bit = false;

        // ---------------------------------------------------------------- textures
        /// <summary>Global mipmap limit (0 = full resolution, 1 = half, ...).</summary>
        public int textureMipmapLimit = 0;
        /// <summary>0 = off, otherwise 2..16.</summary>
        public int anisotropicFiltering = 4;
        public bool textureStreaming = true;
        public int textureStreamingBudgetMB = 1024;

        // ---------------------------------------------------------------- geometry
        public float lodBias = 1f;
        public int maximumLodLevel = 0;
        public bool gpuResidentDrawer = true;
        public bool gpuOcclusionCulling = false;

        // ---------------------------------------------------------------- particles / decals
        public EffectQuality particles = EffectQuality.Medium;
        public bool softParticles = true;
        /// <summary>Multiplier applied to every registered decal projector draw distance.</summary>
        public float decalDistanceScale = 1f;

        // ================================================================ helpers

        public GraphicsSettingsData Clone() => (GraphicsSettingsData)MemberwiseClone();

        /// <summary>Frame-time budget in milliseconds implied by the frame-rate target.</summary>
        public double FrameBudgetMs => budgetFrameRate > 0 ? 1000.0 / budgetFrameRate
                                       : targetFrameRate > 0 ? 1000.0 / targetFrameRate : 1000.0 / 60.0;

        /// <summary>
        /// True when temporal AA can be active: TAA selected, or STP selected while the image can be upscaled
        /// (URP forces TAA whenever STP upscales).
        /// </summary>
        public bool UsesTemporalAntiAliasing =>
            antiAliasing == AntiAliasingMode.Taa || (upscaler == UpscalerMode.Stp && (renderScale < 1f || (dynamicResolution && minRenderScale < 1f)));

        static FieldInfo[] s_Fields;

        static FieldInfo[] Fields
        {
            get
            {
                if (s_Fields == null)
                    s_Fields = typeof(GraphicsSettingsData).GetFields(BindingFlags.Public | BindingFlags.Instance);
                return s_Fields;
            }
        }

        public bool Equals(GraphicsSettingsData other)
        {
            if (ReferenceEquals(other, null)) return false;
            if (ReferenceEquals(this, other)) return true;
            foreach (var f in Fields)
            {
                if (!Equals(f.GetValue(this), f.GetValue(other)))
                    return false;
            }
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as GraphicsSettingsData);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                foreach (var f in Fields)
                {
                    var v = f.GetValue(this);
                    hash = hash * 31 + (v == null ? 0 : v.GetHashCode());
                }
                return hash;
            }
        }

        /// <summary>Names of all fields whose value differs between the two instances.</summary>
        public static List<string> Diff(GraphicsSettingsData a, GraphicsSettingsData b)
        {
            var result = new List<string>();
            if (a == null || b == null) return result;
            foreach (var f in Fields)
            {
                if (!Equals(f.GetValue(a), f.GetValue(b)))
                    result.Add(f.Name);
            }
            return result;
        }

        /// <summary>Human-readable multi-line dump (used in benchmark reports and logs).</summary>
        public string ToReadableString()
        {
            var sb = new StringBuilder();
            foreach (var f in Fields)
                sb.Append(f.Name).Append(" = ").Append(Convert.ToString(f.GetValue(this), System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            return sb.ToString();
        }
    }
}
