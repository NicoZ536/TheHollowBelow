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
        /// <summary>Display refresh rate in Hz (0 = unknown, treated as 60).</summary>
        public double refreshRateHz;

        public static UserGraphicsOptions Defaults => new UserGraphicsOptions { autoQuality = true, filmGrain = true, brightness = 1f, refreshRateHz = 60 };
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

            s.filmGrain = s.filmGrain && o.filmGrain;
            s.brightness = o.brightness <= 0f ? 1f : o.brightness;
            if (o.reduceMotion) s.motionBlur = false;
            return SettingsValidator.Sanitize(s);
        }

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
