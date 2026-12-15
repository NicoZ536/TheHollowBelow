using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Maps <see cref="GraphicsSettingsData"/> onto URP 17 (Unity 6) and Unity quality settings.
    ///
    /// Design notes (all verified against the URP 17 source):
    /// <list type="bullet">
    /// <item>A private runtime copy of the profile's URP template is installed as the active pipeline, so runtime
    /// changes never dirty assets on disk and every property set here is public API.</item>
    /// <item>Dynamic resolution uses <c>renderScale</c>, not <c>ScalableBufferManager</c>: URP disables
    /// TAA/STP for cameras with <c>allowDynamicResolution</c> (UniversalCameraData.IsTemporalAAEnabled),
    /// and FSR/STP upscaling only runs through renderScale. The adaptive controller changes
    /// the scale in quantised steps with hold times, so render-target reallocations stay rare.</item>
    /// <item>SSAO settings are internal in URP and the feature cannot be added twice to one renderer,
    /// so SSAO quality is selected per camera via renderer index (four renderer variants).</item>
    /// <item>Soft-shadow quality is a per-light setting (asset setter is internal) – handled by
    /// <see cref="LightBudget"/>.</item>
    /// </list>
    /// </summary>
    public sealed class UrpSettingsApplier
    {
        readonly RenderingConfig m_Config;
        UniversalRenderPipelineAsset m_RuntimeAsset;
        UniversalRenderPipelineAsset m_InstalledTemplate;
        RenderPipelineAsset m_OriginalQualityAsset;
        bool m_Installed;
        bool m_WarnedNoPipeline;
        GraphicsSettingsData m_Last;

        public UrpSettingsApplier(RenderingConfig config)
        {
            m_Config = config;
        }

        public UniversalRenderPipelineAsset RuntimeAsset => m_RuntimeAsset;

        /// <summary>True when a URP asset could be installed. Without URP the applier only touches QualitySettings.</summary>
        public bool HasPipeline => m_RuntimeAsset != null;

        public bool HasRenderer(int index) =>
            m_RuntimeAsset != null && index >= 0 && index < m_RuntimeAsset.rendererDataList.Length && m_RuntimeAsset.rendererDataList[index] != null;

        /// <summary>
        /// Installs a private runtime copy of <paramref name="template"/> as the active pipeline (no-op if it is already
        /// the installed template). Switching templates happens on profile changes only – URP rebuilds the pipeline then.
        /// </summary>
        public void UseTemplate(UniversalRenderPipelineAsset template)
        {
            if (template == null)
                template = m_InstalledTemplate != null ? m_InstalledTemplate : GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (template == null)
            {
                if (!m_WarnedNoPipeline)
                {
                    m_WarnedNoPipeline = true;
                    HollowBelow.Core.Logging.Log.Error("Rendering", "No UniversalRenderPipelineAsset available – only QualitySettings are applied.");
                }
                return;
            }
            if (template == m_InstalledTemplate && m_RuntimeAsset != null) return;

            if (!m_Installed)
            {
                m_OriginalQualityAsset = QualitySettings.renderPipeline;
                m_Installed = true;
            }
            var previous = m_RuntimeAsset;
            m_RuntimeAsset = Object.Instantiate(template);
            m_RuntimeAsset.name = template.name + " (Runtime)";
            m_RuntimeAsset.hideFlags = HideFlags.DontSave;
            m_InstalledTemplate = template;
            QualitySettings.renderPipeline = m_RuntimeAsset;
            if (previous != null) Object.Destroy(previous);
            if (m_Last != null) ApplyPipelineAsset(m_Last);
        }

        /// <summary>Restores the original pipeline asset (important in the editor when leaving play mode).</summary>
        public void Uninstall()
        {
            if (!m_Installed) return;
            m_Installed = false;
            if (m_RuntimeAsset != null)
            {
                if (QualitySettings.renderPipeline == m_RuntimeAsset)
                    QualitySettings.renderPipeline = m_OriginalQualityAsset;
                Object.Destroy(m_RuntimeAsset);
                m_RuntimeAsset = null;
            }
            m_InstalledTemplate = null;
        }

        /// <summary>Renderer index forced on every base camera (R-02 evaluation only); -1 = choose by quality.</summary>
        public int RendererOverride { get; set; } = -1;

        public void Apply(GraphicsSettingsData s)
        {
            ApplyFramePacing(s);
            ApplyQualitySettings(s);
            m_Last = s.Clone();
            if (m_RuntimeAsset != null) ApplyPipelineAsset(m_Last);
        }

        // ------------------------------------------------------------------ frame pacing

        static void ApplyFramePacing(GraphicsSettingsData s)
        {
            QualitySettings.vSyncCount = s.vSyncCount;
            // With VSync active Unity ignores targetFrameRate on desktop; 0 = uncapped.
            Application.targetFrameRate = s.vSyncCount > 0 || s.targetFrameRate <= 0 ? -1 : s.targetFrameRate;
        }

        // ------------------------------------------------------------------ QualitySettings

        static void ApplyQualitySettings(GraphicsSettingsData s)
        {
            QualitySettings.globalTextureMipmapLimit = s.textureMipmapLimit;
            if (s.anisotropicFiltering > 0)
            {
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                Texture.SetGlobalAnisotropicFilteringLimits(s.anisotropicFiltering, s.anisotropicFiltering);
            }
            else
            {
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            }

            QualitySettings.streamingMipmapsActive = s.textureStreaming;
            QualitySettings.streamingMipmapsMemoryBudget = s.textureStreamingBudgetMB;
            QualitySettings.streamingMipmapsAddAllCameras = true;
            QualitySettings.streamingMipmapsMaxLevelReduction = 3;

            QualitySettings.lodBias = s.lodBias;
            QualitySettings.maximumLODLevel = s.maximumLodLevel;
            QualitySettings.softParticles = s.softParticles;
            QualitySettings.realtimeReflectionProbes = s.realtimeReflectionProbes;
            QualitySettings.skinWeights = SkinWeights.FourBones; // enemies are close to the camera in every tier
            QualitySettings.particleRaycastBudget = s.particles == EffectQuality.High ? 1024 : s.particles == EffectQuality.Medium ? 256 : 64;
        }

        // ------------------------------------------------------------------ URP asset

        void ApplyPipelineAsset(GraphicsSettingsData s)
        {
            var a = m_RuntimeAsset;

            a.renderScale = s.renderScale;
            a.upscalingFilter = MapUpscaler(s.upscaler);
            a.fsrOverrideSharpness = s.upscaler == UpscalerMode.Fsr1;
            a.fsrSharpness = s.sharpness;
            a.msaaSampleCount = s.msaaSamples;

            a.supportsHDR = s.hdr;
            a.hdrColorBufferPrecision = s.hdr64Bit ? HDRColorBufferPrecision._64Bits : HDRColorBufferPrecision._32Bits;
            a.colorGradingLutSize = s.colorGradingLutSize;

            a.mainLightShadowmapResolution = s.mainLightShadowResolution;
            a.additionalLightsShadowmapResolution = s.additionalShadowAtlasResolution;
            a.shadowDistance = s.shadowDistance;
            a.shadowCascadeCount = s.shadowCascades;
            switch (s.shadowCascades)
            {
                // Interior-heavy game: most shadowed geometry is close, so the first cascade is kept tight.
                case 2: a.cascade2Split = 0.25f; break;
                case 3: a.cascade3Split = new Vector2(0.12f, 0.35f); break;
                case 4: a.cascade4Split = new Vector3(0.07f, 0.2f, 0.45f); break;
            }

            // Depth texture is needed by soft particles, volumetric fog, contact shadows and decals.
            a.supportsCameraDepthTexture = true;

            var drawerMode = s.gpuResidentDrawer ? GPUResidentDrawerMode.InstancedDrawing : GPUResidentDrawerMode.Disabled;
            if (a.gpuResidentDrawerMode != drawerMode) a.gpuResidentDrawerMode = drawerMode;
            a.gpuResidentDrawerEnableOcclusionCullingInCameras = s.gpuOcclusionCulling;
        }

        static UpscalingFilterSelection MapUpscaler(UpscalerMode mode)
        {
            switch (mode)
            {
                case UpscalerMode.Fsr1: return UpscalingFilterSelection.FSR;
                case UpscalerMode.Stp: return UpscalingFilterSelection.STP;
                default: return UpscalingFilterSelection.Linear;
            }
        }

        // ------------------------------------------------------------------ cameras

        /// <summary>Applies per-camera settings (anti-aliasing, TAA quality, SSAO renderer variant).</summary>
        public void ApplyCamera(Camera camera, GraphicsSettingsData s)
        {
            if (camera == null) return;
            camera.allowDynamicResolution = false; // see class remarks – required for TAA/STP
            camera.useOcclusionCulling = true;     // baked occlusion data (world-environment bakes per zone)

            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.renderType != CameraRenderType.Base) return;

            data.renderPostProcessing = true;
            data.antialiasing = MapAntiAliasing(s.antiAliasing);
            data.antialiasingQuality = s.smaaQuality <= EffectQuality.Low ? AntialiasingQuality.Low
                                     : s.smaaQuality == EffectQuality.Medium ? AntialiasingQuality.Medium
                                     : AntialiasingQuality.High;

            ref var taa = ref data.taaSettings;
            taa.quality = (TemporalAAQuality)(int)s.temporalQuality;
            // FSR has its own sharpening; STP/TAA use contrast-adaptive sharpening.
            taa.contrastAdaptiveSharpening = s.upscaler == UpscalerMode.Fsr1 ? 0f : s.sharpness;

            if (m_Config != null && m_RuntimeAsset != null)
            {
                int index = RendererOverride >= 0 ? RendererOverride : m_Config.RendererIndexFor(s.ambientOcclusion);
                if (index >= 0 && index < m_RuntimeAsset.rendererDataList.Length && m_RuntimeAsset.rendererDataList[index] != null)
                    data.SetRenderer(index);
            }
        }

        static AntialiasingMode MapAntiAliasing(Domain.AntiAliasingMode mode)
        {
            switch (mode)
            {
                case Domain.AntiAliasingMode.Fxaa: return AntialiasingMode.FastApproximateAntialiasing;
                case Domain.AntiAliasingMode.Smaa: return AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                case Domain.AntiAliasingMode.Taa: return AntialiasingMode.TemporalAntiAliasing;
                default: return AntialiasingMode.None;
            }
        }
    }
}
