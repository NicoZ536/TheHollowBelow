using System;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// Player options read from <c>ISettingsService</c> (gfx.* / a11y.* keys owned by rendering-performance).
    /// "Has…" flags distinguish "never set" (use the profile's default) from an explicit choice.
    /// </summary>
    public struct UserGraphicsOptions
    {
        public bool autoQuality;
        public bool hasManualRenderScale;
        public float manualRenderScale;
        public bool hasUpscaler;
        public int upscaler;            // 0 bilinear, 1 FSR1, 2 STP (SettingKeys.Upscaler)
        public bool hasFrameRateCap;
        public int frameRateCap;        // 0 unlimited, 30, 40, 60 (SettingKeys.FrameRateCap)
        public bool hasVSync;
        public bool vSync;
        public bool filmGrain;
        public float brightness;
        public bool reduceMotion;
        public bool motionBlur;           // gfx.motion_blur (forced off by reduceMotion)

        // Custom profile (gfx.custom_enabled): per-feature values override the tier profile.
        public bool customEnabled;
        public int shadowQuality;         // 0..3 Low..Ultra (gfx.shadow_quality)
        public int ssao;                  // 0..3 Off, Low, Medium, High (gfx.ssao)
        public int volumetrics;           // 0..3 Off, Low, Medium, High (gfx.volumetrics)
        public bool contactShadows;       // gfx.contact_shadows
        public int textureQuality;        // 0..2 (gfx.texture_quality)
        public int particles;             // 0..2 = 50 / 100 / 150 % (gfx.particles)
        /// <summary>Display refresh rate in Hz (0 = unknown, treated as 60).</summary>
        public double refreshRateHz;

        /// <summary>Defaults matching the SettingKeys declarations (Contracts 0.5.0).</summary>
        public static UserGraphicsOptions Defaults => new UserGraphicsOptions
        {
            autoQuality = true, filmGrain = true, brightness = 1f, refreshRateHz = 60,
            shadowQuality = 1, ssao = 1, volumetrics = 1, contactShadows = true, textureQuality = 1, particles = 1,
        };
    }

    /// <summary>
    /// Combines a profile with the player's options into the baseline that is applied (and from which the adaptive
    /// quality ladder is built). Pure logic, unit-tested.
    /// </summary>
    public static class GraphicsSettingsComposer
    {
        public static GraphicsSettingsData Compose(GraphicsSettingsData profile, UserGraphicsOptions o)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            var s = profile.Clone();

            // Resolution: manual render scale only when automatic quality is off.
            if (!o.autoQuality && o.hasManualRenderScale)
            {
                float scale = o.manualRenderScale < 0.5f ? 0.5f : o.manualRenderScale > 1f ? 1f : o.manualRenderScale;
                s.renderScale = scale;
                s.minRenderScale = scale;
                s.maxRenderScale = scale;
                s.dynamicResolution = false;
            }

            if (o.hasUpscaler)
                s.upscaler = o.upscaler <= 0 ? UpscalerMode.Bilinear : o.upscaler == 1 ? UpscalerMode.Fsr1 : UpscalerMode.Stp;

            ResolveFramePacing(s, profile, o);
            if (o.customEnabled) ApplyCustom(s, o);

            s.filmGrain = s.filmGrain && o.filmGrain;
            s.brightness = o.brightness <= 0f ? 1f : o.brightness;
            s.motionBlur = o.motionBlur && !o.reduceMotion;
            return SettingsValidator.Sanitize(s);
        }

        /// <summary>Tier (0..3) whose shadow settings – and pipeline template – a custom shadow quality uses.</summary>
        public static int CustomShadowTier(UserGraphicsOptions o) => Clamp(o.shadowQuality, 0, 3);

        /// <summary>
        /// Custom profile: shadows are taken as a block from the tier named by gfx.shadow_quality (they must stay
        /// consistent with that tier's pipeline template), the other features map 1:1 onto the settings.
        /// </summary>
        static void ApplyCustom(GraphicsSettingsData s, UserGraphicsOptions o)
        {
            var shadowTier = BuiltInProfiles.Create(ProfileResolver.ForTier(CustomShadowTier(o), HardwareClass.Unknown));
            s.mainLightShadowResolution = shadowTier.mainLightShadowResolution;
            s.additionalShadowAtlasResolution = shadowTier.additionalShadowAtlasResolution;
            s.heroShadowResolution = shadowTier.heroShadowResolution;
            s.additionalLightShadowResolution = shadowTier.additionalLightShadowResolution;
            s.shadowDistance = shadowTier.shadowDistance;
            s.shadowCascades = shadowTier.shadowCascades;
            s.softShadows = shadowTier.softShadows;
            s.softShadowQuality = shadowTier.softShadowQuality;
            s.maxShadowedAdditionalLights = shadowTier.maxShadowedAdditionalLights;

            s.ambientOcclusion = (EffectQuality)Clamp(o.ssao, 0, 3);
            s.volumetrics = (EffectQuality)Clamp(o.volumetrics, 0, 3);
            s.contactShadows = o.contactShadows;

            switch (Clamp(o.textureQuality, 0, 2))
            {
                case 0: s.textureMipmapLimit = 1; s.textureStreamingBudgetMB = 512; s.anisotropicFiltering = 2; break;
                case 1: s.textureMipmapLimit = 0; s.textureStreamingBudgetMB = 768; s.anisotropicFiltering = 4; break;
                default: s.textureMipmapLimit = 0; s.textureStreamingBudgetMB = 2048; s.anisotropicFiltering = 16; break;
            }

            s.particles = (EffectQuality)(Clamp(o.particles, 0, 2) + 1); // Low 50 %, Medium 100 %, High 150 %
            s.softParticles = s.particles >= EffectQuality.Medium;
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        /// <summary>
        /// Frame pacing: without an explicit choice the profile decides (MacBook Neo: VSync + 30-FPS lock).
        /// A cap that divides the refresh rate uses VSync intervals (even pacing); other caps use a frame-rate limit.
        /// The adaptive budget stays at the profile's target when the player uncaps the frame rate.
        /// </summary>
        static void ResolveFramePacing(GraphicsSettingsData s, GraphicsSettingsData profile, UserGraphicsOptions o)
        {
            double refresh = o.refreshRateHz > 1 ? o.refreshRateHz : 60.0;
            bool vsync = o.hasVSync ? o.vSync : profile.vSyncCount > 0;
            int target = o.hasFrameRateCap ? o.frameRateCap : profile.targetFrameRate;

            s.budgetFrameRate = 0;
            if (target <= 0)
            {
                // Unlimited: no cap; VSync (if on) limits to the refresh rate.
                s.targetFrameRate = 0;
                s.vSyncCount = vsync ? 1 : 0;
                s.budgetFrameRate = profile.targetFrameRate > 0 ? profile.targetFrameRate : 60;
                return;
            }

            s.targetFrameRate = target;
            if (vsync)
            {
                double interval = refresh / target;
                int rounded = (int)Math.Round(interval);
                if (rounded >= 1 && rounded <= 4 && Math.Abs(interval - rounded) < 0.05)
                {
                    s.vSyncCount = rounded;
                    return;
                }
                if (target >= refresh - 0.5)
                {
                    s.vSyncCount = 1;
                    return;
                }
            }
            // Cap that is not a divisor of the refresh rate (e.g. 40 FPS on 60 Hz): frame limiter without VSync.
            s.vSyncCount = 0;
        }
    }
}
