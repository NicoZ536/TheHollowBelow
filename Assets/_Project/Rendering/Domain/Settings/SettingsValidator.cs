using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// Clamps and reconciles a <see cref="GraphicsSettingsData"/> so it can be applied to URP
    /// without exceptions or silently ignored combinations. Every correction is reported so
    /// the options menu (Custom profile) can show it to the player.
    /// </summary>
    public static class SettingsValidator
    {
        public const float MinRenderScale = 0.5f;
        public const float MaxRenderScale = 2f;
        public const int MinShadowResolution = 256;
        public const int MaxShadowResolution = 8192;
        public const int MinLutSize = 16;   // URP k_MinLutSize
        public const int MaxLutSize = 65;   // URP k_MaxLutSize

        /// <summary>Returns a corrected copy; <paramref name="warnings"/> lists every change made.</summary>
        public static GraphicsSettingsData Sanitize(GraphicsSettingsData input, List<string> warnings = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var s = input.Clone();
            warnings = warnings ?? new List<string>();

            // Frame pacing -------------------------------------------------------------
            if (s.targetFrameRate != 0 && (s.targetFrameRate < 20 || s.targetFrameRate > 360))
                Fix(warnings, "targetFrameRate", ref s.targetFrameRate, Clamp(s.targetFrameRate, 20, 360));
            Fix(warnings, "vSyncCount", ref s.vSyncCount, Clamp(s.vSyncCount, 0, 4));
            if (s.budgetFrameRate != 0 && (s.budgetFrameRate < 20 || s.budgetFrameRate > 360))
                Fix(warnings, "budgetFrameRate", ref s.budgetFrameRate, Clamp(s.budgetFrameRate, 20, 360));
            Fix(warnings, "brightness", ref s.brightness, Clamp(s.brightness, 0.5f, 1.5f));

            // Resolution ---------------------------------------------------------------
            Fix(warnings, "minRenderScale", ref s.minRenderScale, Clamp(s.minRenderScale, MinRenderScale, MaxRenderScale));
            Fix(warnings, "maxRenderScale", ref s.maxRenderScale, Clamp(s.maxRenderScale, MinRenderScale, MaxRenderScale));
            if (s.minRenderScale > s.maxRenderScale)
            {
                warnings.Add("minRenderScale > maxRenderScale: values swapped");
                var t = s.minRenderScale; s.minRenderScale = s.maxRenderScale; s.maxRenderScale = t;
            }
            Fix(warnings, "renderScale", ref s.renderScale, Clamp(s.renderScale, s.minRenderScale, s.maxRenderScale));
            Fix(warnings, "sharpness", ref s.sharpness, Clamp(s.sharpness, 0f, 1f));

            // Anti-aliasing ------------------------------------------------------------
            // Note: STP with SMAA/FXAA is valid – URP uses the camera AA at native scale and forces TAA only while STP upscales.
            if (s.smaaQuality == EffectQuality.Off)
            {
                warnings.Add("smaaQuality cannot be Off: set to Low");
                s.smaaQuality = EffectQuality.Low;
            }
            int msaa = s.msaaSamples <= 1 ? 1 : s.msaaSamples <= 2 ? 2 : s.msaaSamples <= 4 ? 4 : 8;
            Fix(warnings, "msaaSamples", ref s.msaaSamples, msaa);
            if (s.UsesTemporalAntiAliasing && s.msaaSamples != 1)
            {
                // URP disables TAA when MSAA is active (UniversalCameraData.IsTemporalAAEnabled).
                warnings.Add("Temporal AA / upscaling STP cannot be combined with MSAA: msaaSamples set to 1");
                s.msaaSamples = 1;
            }

            // Shadows ------------------------------------------------------------------
            Fix(warnings, "mainLightShadowResolution", ref s.mainLightShadowResolution, PowerOfTwo(s.mainLightShadowResolution));
            Fix(warnings, "additionalShadowAtlasResolution", ref s.additionalShadowAtlasResolution, PowerOfTwo(s.additionalShadowAtlasResolution));
            Fix(warnings, "heroShadowResolution", ref s.heroShadowResolution, Clamp(PowerOfTwo(s.heroShadowResolution), 256, 4096));
            Fix(warnings, "additionalLightShadowResolution", ref s.additionalLightShadowResolution, Clamp(PowerOfTwo(s.additionalLightShadowResolution), 256, 2048));
            if (s.heroShadowResolution > s.additionalShadowAtlasResolution)
                Fix(warnings, "heroShadowResolution", ref s.heroShadowResolution, s.additionalShadowAtlasResolution);
            Fix(warnings, "shadowDistance", ref s.shadowDistance, Clamp(s.shadowDistance, 5f, 300f));
            Fix(warnings, "shadowCascades", ref s.shadowCascades, Clamp(s.shadowCascades, 1, 4));
            Fix(warnings, "maxShadowedAdditionalLights", ref s.maxShadowedAdditionalLights, Clamp(s.maxShadowedAdditionalLights, 0, 16));
            Fix(warnings, "contactShadowSteps", ref s.contactShadowSteps, Clamp(s.contactShadowSteps, 4, 32));

            // Lighting -----------------------------------------------------------------
            Fix(warnings, "maxDynamicLights", ref s.maxDynamicLights, Clamp(s.maxDynamicLights, 1, 64));
            Fix(warnings, "dynamicLightCullDistance", ref s.dynamicLightCullDistance, Clamp(s.dynamicLightCullDistance, 5f, 250f));
            if (s.maxShadowedAdditionalLights > s.maxDynamicLights)
                Fix(warnings, "maxShadowedAdditionalLights", ref s.maxShadowedAdditionalLights, s.maxDynamicLights);

            // Post ---------------------------------------------------------------------
            Fix(warnings, "colorGradingLutSize", ref s.colorGradingLutSize, Clamp(s.colorGradingLutSize, MinLutSize, MaxLutSize));
            if (s.motionBlurQuality == EffectQuality.Off)
            {
                warnings.Add("motionBlurQuality cannot be Off (use motionBlur=false): set to Low");
                s.motionBlurQuality = EffectQuality.Low;
            }
            if (!s.hdr && s.hdr64Bit)
            {
                warnings.Add("hdr64Bit requires hdr: hdr64Bit disabled");
                s.hdr64Bit = false;
            }

            // Textures / geometry ------------------------------------------------------
            Fix(warnings, "textureMipmapLimit", ref s.textureMipmapLimit, Clamp(s.textureMipmapLimit, 0, 3));
            int aniso = s.anisotropicFiltering <= 1 ? 0 : Clamp(s.anisotropicFiltering, 2, 16);
            Fix(warnings, "anisotropicFiltering", ref s.anisotropicFiltering, aniso);
            Fix(warnings, "textureStreamingBudgetMB", ref s.textureStreamingBudgetMB, Clamp(s.textureStreamingBudgetMB, 128, 16384));
            Fix(warnings, "lodBias", ref s.lodBias, Clamp(s.lodBias, 0.25f, 4f));
            Fix(warnings, "maximumLodLevel", ref s.maximumLodLevel, Clamp(s.maximumLodLevel, 0, 3));
            Fix(warnings, "decalDistanceScale", ref s.decalDistanceScale, Clamp(s.decalDistanceScale, 0.25f, 2f));
            if (!s.gpuResidentDrawer && s.gpuOcclusionCulling)
            {
                warnings.Add("GPU occlusion culling requires the GPU Resident Drawer: gpuOcclusionCulling disabled");
                s.gpuOcclusionCulling = false;
            }

            return s;
        }

        public static int PowerOfTwo(int value)
        {
            value = Clamp(value, MinShadowResolution, MaxShadowResolution);
            int p = MinShadowResolution;
            while (p < MaxShadowResolution && p * 2 <= value) p *= 2;
            // Round to nearest power of two.
            if (p < MaxShadowResolution && value - p > p * 2 - value) p *= 2;
            return p;
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
        static float Clamp(float v, float min, float max) => float.IsNaN(v) ? min : v < min ? min : v > max ? max : v;

        static void Fix(List<string> warnings, string name, ref int field, int value)
        {
            if (field == value) return;
            warnings.Add(name + ": " + field + " -> " + value);
            field = value;
        }

        static void Fix(List<string> warnings, string name, ref float field, float value)
        {
            if (field.Equals(value)) return;
            warnings.Add(name + ": " + field.ToString(System.Globalization.CultureInfo.InvariantCulture) + " -> " + value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            field = value;
        }
    }
}
