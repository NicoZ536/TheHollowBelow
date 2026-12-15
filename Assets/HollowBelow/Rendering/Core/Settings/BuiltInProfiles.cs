using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Core
{
    /// <summary>
    /// Factory for the five built-in profiles. Every call returns a fresh copy, so callers
    /// may modify the result (e.g. to seed the Custom profile).
    ///
    /// The values are engineering starting points derived from the target-hardware budget
    /// analysis in Docs/Rendering/GRAPHICS_PROFILES.md. They are NOT yet validated on real
    /// MacBook Neo hardware – the benchmark exists precisely to confirm or correct them.
    /// </summary>
    public static class BuiltInProfiles
    {
        /// <summary>Quality ordering used by the benchmark recommender (higher = better image).</summary>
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
        /// MACBOOK NEO OPTIMIZED – Apple A18 Pro, 5-core GPU, 8 GB unified memory,
        /// 2408×1506 @ 60 Hz. Locked 30 FPS (vSync every second vblank = 33.3 ms budget).
        ///
        /// Strategy: spend the doubled frame budget on the effects that create a
        /// photographic look in dark interiors (soft shadows, SSAO, volumetric light, contact
        /// shadows, filmic grading) and recover the cost through a lower internal resolution
        /// reconstructed temporally by STP. The low end of the dynamic range (0.5) still
        /// renders ~1204×753 before reconstruction.
        /// </summary>
        static GraphicsSettingsData MacBookNeo()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 30,
                vSyncCount = 2,

                renderScale = 0.67f,          // ≈1613×1009 internal
                dynamicResolution = true,
                minRenderScale = 0.5f,
                maxRenderScale = 0.77f,       // ≈1854×1160 – ceiling keeps headroom for thermal drift
                upscaler = UpscalerMode.Stp,
                sharpness = 0.35f,

                antiAliasing = AntiAliasingMode.Taa,
                temporalQuality = TemporalQuality.Medium,
                msaaSamples = 1,

                mainLightShadowResolution = 1024,      // the game is mostly underground: main light is secondary
                additionalShadowAtlasResolution = 2048, // flashlight + 2 shadowed practicals at 1024/512 tiles
                shadowDistance = 25f,
                shadowCascades = 2,
                softShadows = true,
                softShadowQuality = SoftShadowLevel.Low,
                maxShadowedAdditionalLights = 3,
                contactShadows = true,
                contactShadowSteps = 6,

                maxDynamicLights = 12,
                dynamicLightCullDistance = 30f,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.Low,  // half resolution, blue-noise SSAO
                volumetrics = EffectQuality.Low,       // quarter-res raymarch + beam meshes
                bloom = true,
                bloomHighQuality = false,
                depthOfField = true,
                depthOfFieldHighQuality = false,
                motionBlur = false,
                motionBlurQuality = EffectQuality.Low,
                colorGradingLutSize = 32,
                hdr = true,
                hdr64Bit = false,

                textureMipmapLimit = 0,                // full-res mips, bounded by the streaming budget instead
                anisotropicFiltering = 4,
                textureStreaming = true,
                textureStreamingBudgetMB = 896,        // further clamped by MemoryBudgetPlanner on 8 GB devices

                lodBias = 0.8f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = false,           // baked occlusion culling only; GPU OC costs GPU time here

                particles = EffectQuality.Medium,
                softParticles = true,
                decalDistanceScale = 0.7f,
            };
        }

        /// <summary>LOW – weak PCs / integrated graphics at 60 FPS. Cheapest path, no temporal reconstruction.</summary>
        static GraphicsSettingsData Low()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 60,
                vSyncCount = 1,

                renderScale = 0.8f,
                dynamicResolution = true,
                minRenderScale = 0.6f,
                maxRenderScale = 0.9f,
                upscaler = UpscalerMode.Fsr1,
                sharpness = 0.4f,

                antiAliasing = AntiAliasingMode.Fxaa,
                temporalQuality = TemporalQuality.Low,
                msaaSamples = 1,

                mainLightShadowResolution = 1024,
                additionalShadowAtlasResolution = 1024,
                shadowDistance = 20f,
                shadowCascades = 1,
                softShadows = false,
                softShadowQuality = SoftShadowLevel.Low,
                maxShadowedAdditionalLights = 2,
                contactShadows = false,
                contactShadowSteps = 4,

                maxDynamicLights = 8,
                dynamicLightCullDistance = 25f,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.Off,
                volumetrics = EffectQuality.Off,       // beam meshes only, no raymarched fog
                bloom = true,
                bloomHighQuality = false,
                depthOfField = false,
                depthOfFieldHighQuality = false,
                motionBlur = false,
                motionBlurQuality = EffectQuality.Low,
                colorGradingLutSize = 16,
                hdr = true,
                hdr64Bit = false,

                textureMipmapLimit = 1,
                anisotropicFiltering = 2,
                textureStreaming = true,
                textureStreamingBudgetMB = 512,

                lodBias = 0.6f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = false,

                particles = EffectQuality.Low,
                softParticles = false,
                decalDistanceScale = 0.5f,
            };
        }

        /// <summary>MEDIUM – mainstream PCs and Apple Silicon base chips at 60 FPS.</summary>
        static GraphicsSettingsData Medium()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 60,
                vSyncCount = 1,

                renderScale = 0.9f,
                dynamicResolution = true,
                minRenderScale = 0.7f,
                maxRenderScale = 1f,
                upscaler = UpscalerMode.Fsr1,
                sharpness = 0.3f,

                antiAliasing = AntiAliasingMode.Smaa,
                temporalQuality = TemporalQuality.Medium,
                msaaSamples = 1,

                mainLightShadowResolution = 2048,
                additionalShadowAtlasResolution = 2048,
                shadowDistance = 35f,
                shadowCascades = 2,
                softShadows = true,
                softShadowQuality = SoftShadowLevel.Medium,
                maxShadowedAdditionalLights = 4,
                contactShadows = true,
                contactShadowSteps = 6,

                maxDynamicLights = 16,
                dynamicLightCullDistance = 40f,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.Medium,
                volumetrics = EffectQuality.Low,
                bloom = true,
                bloomHighQuality = false,
                depthOfField = true,
                depthOfFieldHighQuality = false,
                motionBlur = false,
                motionBlurQuality = EffectQuality.Medium,
                colorGradingLutSize = 32,
                hdr = true,
                hdr64Bit = false,

                textureMipmapLimit = 0,
                anisotropicFiltering = 4,
                textureStreaming = true,
                textureStreamingBudgetMB = 1024,

                lodBias = 1f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = false,

                particles = EffectQuality.Medium,
                softParticles = true,
                decalDistanceScale = 0.8f,
            };
        }

        /// <summary>HIGH – current discrete GPUs / Apple Silicon Pro at 60 FPS.</summary>
        static GraphicsSettingsData High()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 60,
                vSyncCount = 1,

                renderScale = 1f,
                dynamicResolution = true,
                minRenderScale = 0.75f,
                maxRenderScale = 1f,
                upscaler = UpscalerMode.Stp,
                sharpness = 0.25f,

                antiAliasing = AntiAliasingMode.Taa,
                temporalQuality = TemporalQuality.High,
                msaaSamples = 1,

                mainLightShadowResolution = 2048,
                additionalShadowAtlasResolution = 4096,
                shadowDistance = 50f,
                shadowCascades = 3,
                softShadows = true,
                softShadowQuality = SoftShadowLevel.High,
                maxShadowedAdditionalLights = 6,
                contactShadows = true,
                contactShadowSteps = 8,

                maxDynamicLights = 24,
                dynamicLightCullDistance = 60f,
                realtimeReflectionProbes = false,

                ambientOcclusion = EffectQuality.High,
                volumetrics = EffectQuality.Medium,
                bloom = true,
                bloomHighQuality = true,
                depthOfField = true,
                depthOfFieldHighQuality = false,
                motionBlur = false,
                motionBlurQuality = EffectQuality.Medium,
                colorGradingLutSize = 32,
                hdr = true,
                hdr64Bit = false,

                textureMipmapLimit = 0,
                anisotropicFiltering = 8,
                textureStreaming = true,
                textureStreamingBudgetMB = 2048,

                lodBias = 1.5f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = true,

                particles = EffectQuality.High,
                softParticles = true,
                decalDistanceScale = 1f,
            };
        }

        /// <summary>ULTRA – high-end hardware. Every effect at its best setting; dynamic resolution only as a safety net.</summary>
        static GraphicsSettingsData Ultra()
        {
            return new GraphicsSettingsData
            {
                targetFrameRate = 60,
                vSyncCount = 1,

                renderScale = 1f,
                dynamicResolution = true,
                minRenderScale = 0.85f,
                maxRenderScale = 1f,
                upscaler = UpscalerMode.Stp,
                sharpness = 0.2f,

                antiAliasing = AntiAliasingMode.Taa,
                temporalQuality = TemporalQuality.VeryHigh,
                msaaSamples = 1,

                mainLightShadowResolution = 4096,
                additionalShadowAtlasResolution = 4096,
                shadowDistance = 80f,
                shadowCascades = 4,
                softShadows = true,
                softShadowQuality = SoftShadowLevel.High,
                maxShadowedAdditionalLights = 8,
                contactShadows = true,
                contactShadowSteps = 12,

                maxDynamicLights = 32,
                dynamicLightCullDistance = 80f,
                realtimeReflectionProbes = true,

                ambientOcclusion = EffectQuality.High,
                volumetrics = EffectQuality.High,
                bloom = true,
                bloomHighQuality = true,
                depthOfField = true,
                depthOfFieldHighQuality = true,
                motionBlur = false,
                motionBlurQuality = EffectQuality.High,
                colorGradingLutSize = 64,
                hdr = true,
                hdr64Bit = true,

                textureMipmapLimit = 0,
                anisotropicFiltering = 16,
                textureStreaming = true,
                textureStreamingBudgetMB = 4096,

                lodBias = 2f,
                maximumLodLevel = 0,
                gpuResidentDrawer = true,
                gpuOcclusionCulling = true,

                particles = EffectQuality.High,
                softParticles = true,
                decalDistanceScale = 1.25f,
            };
        }
    }
}
