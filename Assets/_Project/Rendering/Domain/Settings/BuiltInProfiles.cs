using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// The built-in graphics profiles. Values follow docs/PERFORMANCE_REQUIREMENTS.md §4 (binding tier table);
    /// where the table is silent, the value is a documented engineering choice (docs/systems/rendering.md).
    /// Every call returns a fresh copy, so callers may modify the result.
    ///
    /// None of these values has been measured on MacBook Neo hardware yet – the calibration benchmark exists
    /// to confirm or correct them on the device.
    /// </summary>
    public static class BuiltInProfiles
    {
        /// <summary>Quality ordering used by the calibration recommender (higher = better image).</summary>
        public static int QualityRank(GraphicsProfileId id)
        {
            switch (id)
            {
                case GraphicsProfileId.Low: return 0;
                case GraphicsProfileId.MacBookNeoOptimized: return 1;
                case GraphicsProfileId.Medium: return 2;
                case GraphicsProfileId.High: return 3;
                case GraphicsProfileId.Ultra: return 4;
                default: return -1;
            }
        }

        public static readonly GraphicsProfileId[] All =
        {
            GraphicsProfileId.MacBookNeoOptimized,
            GraphicsProfileId.Low,
            GraphicsProfileId.Medium,
            GraphicsProfileId.High,
            GraphicsProfileId.Ultra,
        };

        public static string DisplayName(GraphicsProfileId id)
        {
            switch (id)
            {
                case GraphicsProfileId.MacBookNeoOptimized: return "MacBook Neo Optimized";
                case GraphicsProfileId.Low: return "Low";
                case GraphicsProfileId.Medium: return "Medium";
                case GraphicsProfileId.High: return "High";
                case GraphicsProfileId.Ultra: return "Ultra";
                case GraphicsProfileId.Custom: return "Custom";
                default: return id.ToString();
            }
        }

        public static GraphicsSettingsData Create(GraphicsProfileId id)
        {
            switch (id)
            {
                case GraphicsProfileId.MacBookNeoOptimized: return MacBookNeo();
                case GraphicsProfileId.Low: return Low();
                case GraphicsProfileId.Medium: return Medium();
                case GraphicsProfileId.High: return High();
                case GraphicsProfileId.Ultra: return Ultra();
                case GraphicsProfileId.Custom:
                    throw new ArgumentException("Custom has no built-in definition; seed it from another profile.", nameof(id));
                default:
                    throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        public static IEnumerable<KeyValuePair<GraphicsProfileId, GraphicsSettingsData>> Enumerate()
        {
            foreach (var id in All)
                yield return new KeyValuePair<GraphicsProfileId, GraphicsSettingsData>(id, Create(id));
        }

        /// <summary>
        /// LOW – tier Low. Weakest hardware: FSR1 + FXAA, flashlight is the only shadow caster (512), no SSAO,
        /// no raymarched fog (light shafts only), 50 % particles, 512 MB texture streaming.
        /// </summary>
        static GraphicsSettingsData Low()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 60,
                vSyncCount = 1,

                renderScale = 0.6f,
                dynamicResolution = true,
                minRenderScale = 0.5f,
                maxRenderScale = 0.65f,
                upscaler = UpscalerMode.Fsr1,
                sharpness = 0.4f,

                antiAliasing = AntiAliasingMode.Fxaa,
                smaaQuality = EffectQuality.Low,
                temporalQuality = TemporalQuality.Low,
                msaaSamples = 1,

                mainLightShadowResolution = 512,
                additionalShadowAtlasResolution = 1024,
                heroShadowResolution = 512,
                additionalLightShadowResolution = 256,
                shadowDistance = 15f,
                shadowCascades = 1,
                softShadows = false,
                softShadowQuality = SoftShadowLevel.Low,
                maxShadowedAdditionalLights = 1,
                contactShadows = false,
                contactShadowSteps = 4,

                maxDynamicLights = 8,
                dynamicLightCullDistance = 20f,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.Off,
                volumetrics = EffectQuality.Off,
                bloom = true,
                bloomHighQuality = false,
                depthOfField = false,
                depthOfFieldHighQuality = false,
                motionBlur = false,
                motionBlurQuality = EffectQuality.Low,
                colorGradingLutSize = 16,
                filmGrain = false,
                hdr = true,
                hdr64Bit = false,

                textureMipmapLimit = 1,
                anisotropicFiltering = 2,
                textureStreaming = true,
                textureStreamingBudgetMB = 512,

                lodBias = 0.7f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = false,

                particles = EffectQuality.Low,
                softParticles = false,
                decalDistanceScale = 0.5f,
            };
        }

        /// <summary>
        /// MEDIUM – tier Medium on hardware other than the MacBook Neo (60 FPS target). Same visual tier as the
        /// Neo reference, but without contact shadows to fit a 16.7 ms frame.
        /// </summary>
        static GraphicsSettingsData Medium()
        {
            var s = MediumTierBase();
            s.targetFrameRate = 60;
            s.vSyncCount = 1;
            s.contactShadows = false;
            s.contactShadowSteps = 4;
            s.dynamicLightCullDistance = 35f;
            return s;
        }

        /// <summary>
        /// MACBOOK NEO OPTIMIZED – what tier Medium resolves to on the MacBook Neo (A18 Pro, 5-core GPU, 8 GB
        /// unified memory, 2408×1506 @ 60 Hz). VSync with a 30-FPS lock (every second refresh), dynamic render scale
        /// 0.6–0.8 reconstructed by FSR1 (or STP, user/R-02 decision), and the 33.3 ms frame is spent on the effects that
        /// make dark interiors look photographic: soft shadows, half-resolution SSAO, cheap height fog with light
        /// scattering, contact shadows for the flashlight, filmic grading. Memory-bound settings respect the 3.0 GB
        /// process footprint (768 MB texture streaming).
        /// </summary>
        static GraphicsSettingsData MacBookNeo()
        {
            var s = MediumTierBase();
            s.targetFrameRate = 30;
            s.vSyncCount = 2;
            s.contactShadows = true;
            s.contactShadowSteps = 6;
            s.dynamicLightCullDistance = 30f;
            s.sharpness = 0.35f;
            s.decalDistanceScale = 0.7f;
            return s;
        }

        /// <summary>PERFORMANCE_REQUIREMENTS §4, column "Medium (Neo)".</summary>
        static GraphicsSettingsData MediumTierBase()
        {
            return new GraphicsSettingsData
            {
                renderScale = 0.7f,
                dynamicResolution = true,
                minRenderScale = 0.6f,
                maxRenderScale = 0.8f,
                upscaler = UpscalerMode.Fsr1,
                sharpness = 0.3f,

                antiAliasing = AntiAliasingMode.Smaa,
                smaaQuality = EffectQuality.Low,
                temporalQuality = TemporalQuality.Medium,
                msaaSamples = 1,

                mainLightShadowResolution = 1024,
                additionalShadowAtlasResolution = 2048,
                heroShadowResolution = 1024,
                additionalLightShadowResolution = 512,
                shadowDistance = 30f,
                shadowCascades = 2,
                softShadows = true,
                softShadowQuality = SoftShadowLevel.Low,
                maxShadowedAdditionalLights = 2,

                maxDynamicLights = 16,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.Low,   // half resolution, 4 samples
                volumetrics = EffectQuality.Low,        // light shafts + cheap raymarched height fog
                bloom = true,
                bloomHighQuality = false,
                depthOfField = true,
                depthOfFieldHighQuality = false,
                motionBlur = false,
                motionBlurQuality = EffectQuality.Low,
                colorGradingLutSize = 32,
                filmGrain = true,
                hdr = true,
                hdr64Bit = false,

                textureMipmapLimit = 0,
                anisotropicFiltering = 4,
                textureStreaming = true,
                textureStreamingBudgetMB = 768,

                lodBias = 1f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = false,

                particles = EffectQuality.Medium,       // 100 %
                softParticles = true,
                decalDistanceScale = 0.8f,
            };
        }

        /// <summary>HIGH – tier High: render scale 0.8–1.0 with STP, SMAA High at native scale, 2 extra shadow lights.</summary>
        static GraphicsSettingsData High()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 60,
                vSyncCount = 1,

                renderScale = 1f,
                dynamicResolution = true,
                minRenderScale = 0.8f,
                maxRenderScale = 1f,
                upscaler = UpscalerMode.Stp,
                sharpness = 0.25f,

                antiAliasing = AntiAliasingMode.Smaa,
                smaaQuality = EffectQuality.High,
                temporalQuality = TemporalQuality.High,
                msaaSamples = 1,

                mainLightShadowResolution = 2048,
                additionalShadowAtlasResolution = 4096,
                heroShadowResolution = 2048,
                additionalLightShadowResolution = 1024,
                shadowDistance = 50f,
                shadowCascades = 3,
                softShadows = true,
                softShadowQuality = SoftShadowLevel.Medium,
                maxShadowedAdditionalLights = 3,
                contactShadows = true,
                contactShadowSteps = 8,

                maxDynamicLights = 32,
                dynamicLightCullDistance = 60f,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.Medium, // full resolution
                volumetrics = EffectQuality.Medium,
                bloom = true,
                bloomHighQuality = true,
                depthOfField = true,
                depthOfFieldHighQuality = false,
                motionBlur = false,
                motionBlurQuality = EffectQuality.Medium,
                colorGradingLutSize = 32,
                filmGrain = true,
                hdr = true,
                hdr64Bit = false,

                textureMipmapLimit = 0,
                anisotropicFiltering = 8,
                textureStreaming = true,
                textureStreamingBudgetMB = 1228,

                lodBias = 1.5f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = true,

                particles = EffectQuality.Medium,        // 100 %
                softParticles = true,
                decalDistanceScale = 1f,
            };
        }

        /// <summary>ULTRA – tier Ultra: native resolution (no dynamic scaling), 64-bit HDR, 4 extra shadow lights, every effect at its best.</summary>
        static GraphicsSettingsData Ultra()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 60,
                vSyncCount = 1,

                renderScale = 1f,
                dynamicResolution = false,
                minRenderScale = 1f,
                maxRenderScale = 1f,
                upscaler = UpscalerMode.Stp,
                sharpness = 0.2f,

                antiAliasing = AntiAliasingMode.Smaa,
                smaaQuality = EffectQuality.High,
                temporalQuality = TemporalQuality.VeryHigh,
                msaaSamples = 1,

                mainLightShadowResolution = 4096,
                additionalShadowAtlasResolution = 4096,
                heroShadowResolution = 2048,
                additionalLightShadowResolution = 1024,
                shadowDistance = 80f,
                shadowCascades = 4,
                softShadows = true,
                softShadowQuality = SoftShadowLevel.High,
                maxShadowedAdditionalLights = 5,
                contactShadows = true,
                contactShadowSteps = 12,

                maxDynamicLights = 48,
                dynamicLightCullDistance = 80f,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.High,
                volumetrics = EffectQuality.High,
                bloom = true,
                bloomHighQuality = true,
                depthOfField = true,
                depthOfFieldHighQuality = true,
                motionBlur = false,
                motionBlurQuality = EffectQuality.High,
                colorGradingLutSize = 64,
                filmGrain = true,
                hdr = true,
                hdr64Bit = true,

                textureMipmapLimit = 0,
                anisotropicFiltering = 16,
                textureStreaming = true,
                textureStreamingBudgetMB = 2048,

                lodBias = 2f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = true,

                particles = EffectQuality.High,          // 150 %
                softParticles = true,
                decalDistanceScale = 1.25f,
            };
        }
    }

    /// <summary>
    /// Maps between the contract's four quality tiers (int 0..3 = Low, Medium, High, Ultra; the Domain assembly
    /// cannot reference <c>HollowBelow.Contracts</c>) and the finer built-in profiles.
    /// </summary>
    public static class ProfileResolver
    {
        public const int TierLow = 0, TierMedium = 1, TierHigh = 2, TierUltra = 3;

        /// <summary>Profile for a tier on the given hardware. Tier Medium on a MacBook Neo is the dedicated Neo profile.</summary>
        public static GraphicsProfileId ForTier(int tier, HardwareClass hardware)
        {
            switch (tier)
            {
                case TierLow: return GraphicsProfileId.Low;
                case TierHigh: return GraphicsProfileId.High;
                case TierUltra: return GraphicsProfileId.Ultra;
                default:
                    return hardware == HardwareClass.MacBookNeo ? GraphicsProfileId.MacBookNeoOptimized : GraphicsProfileId.Medium;
            }
        }

        /// <summary>Tier reported to other systems for a profile.</summary>
        public static int TierOf(GraphicsProfileId profile)
        {
            switch (profile)
            {
                case GraphicsProfileId.Low: return TierLow;
                case GraphicsProfileId.High: return TierHigh;
                case GraphicsProfileId.Ultra: return TierUltra;
                default: return TierMedium; // Medium, MacBook Neo Optimized, Custom (until custom keys exist)
            }
        }

        /// <summary>Default tier on first launch, before the calibration benchmark ran.</summary>
        public static int DefaultTier(HardwareClass hardware) => TierOf(HardwareClassifier.DefaultProfile(hardware));
    }
}
