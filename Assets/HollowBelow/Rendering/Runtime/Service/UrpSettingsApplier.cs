using System.Collections.Generic;
using HollowBelow.Rendering.Core;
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
    /// <item>A private runtime copy of the URP asset is installed as the active pipeline, so
    /// runtime changes never dirty the asset on disk and every property set here is public API.</item>
    /// <item>Dynamic resolution uses <c>renderScale</c>, not <c>ScalableBufferManager</c>: URP disables
    /// TAA/STP for cameras with <c>allowDynamicResolution</c> (UniversalCameraData.IsTemporalAAEnabled),
    /// and FSR/STP upscaling only runs through renderScale. The adaptive controller changes
    /// the scale in quantised steps with hold times, so render-target reallocations stay rare.</item>
    /// <item>SSAO settings are internal in URP and the feature cannot be added twice to one renderer,
    /// so SSAO quality is selected per camera via renderer index (four renderer variants).</item>
    /// <item>Soft-shadow quality is a per-light setting (asset setter is internal) – handled by
    /// <see cref="LightBudgetManager"/>.</item>
    /// </list>
    /// </summary>
    public sealed class UrpSettingsApplier
    {
        readonly RenderingConfig m_Config;
        UniversalRenderPipelineAsset m_RuntimeAsset;
        RenderPipelineAsset m_OriginalQualityAsset;
        bool m_Installed;
        GraphicsSettingsData m_Last;

        public UrpSettingsApplier(RenderingConfig config)
        {
            m_Config = config;
        }

        public UniversalRenderPipelineAsset RuntimeAsset => m_RuntimeAsset;

        /// <summary>True when a URP asset could be installed. Without URP the applier only touches QualitySettings.</summary>
        public bool HasPipeline => m_RuntimeAsset != null;

        public void Install()
        {
            if (m_Installed) return;
            m_Installed = true;

            var template = m_Config != null ? m_Config.pipelineTemplate : null;
            if (template == null)
                template = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (template == null)
            {
                Debug.LogError("[HollowBelow.Rendering] No UniversalRenderPipelineAsset available – rendering settings limited to QualitySettings.");
                return;
            }

            m_OriginalQualityAsset = QualitySettings.renderPipeline;
            m_RuntimeAsset = Object.Instantiate(template);
            m_RuntimeAsset.name = template.name + " (Runtime)";
            m_RuntimeAsset.hideFlags = HideFlags.DontSave;
            QualitySettings.renderPipeline = m_RuntimeAsset;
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
            DecalDistanceScaler.RestoreAll();
        }

        public void Apply(GraphicsSettingsData s)
        {
            ApplyFramePacing(s);
            ApplyQualitySettings(s);
            if (m_RuntimeAsset != null) ApplyPipelineAsset(s);
            DecalDistanceScaler.Apply(s.decalDistanceScale);
            m_Last = s.Clone();
        }

        // ------------------------------------------------------------------ frame pacing

        static void ApplyFramePacing(GraphicsSettingsData s)
        {
            QualitySettings.vSyncCount = s.vSyncCount;
            // With vSync active Unity ignores targetFrameRate on desktop; set it anyway as a cap for vSync-off.
            Application.targetFrameRate = s.vSyncCount > 0 ? -1 : (s.targetFrameRate > 0 ? s.targetFrameRate : -1);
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
            QualitySettings.skinWeights = s.particles == EffectQuality.Low && s.textureMipmapLimit > 0 ? SkinWeights.TwoBones : SkinWeights.FourBones;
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
            camera.useOcclusionCulling = true;

            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.renderType != CameraRenderType.Base) return;

            data.renderPostProcessing = true;
            data.antialiasing = MapAntiAliasing(s.antiAliasing);
            data.antialiasingQuality = s.temporalQuality <= TemporalQuality.Low ? AntialiasingQuality.Low
                                     : s.temporalQuality == TemporalQuality.Medium ? AntialiasingQuality.Medium
                                     : AntialiasingQuality.High;

            ref var taa = ref data.taaSettings;
            taa.quality = (TemporalAAQuality)(int)s.temporalQuality;
            // FSR has its own sharpening; STP/TAA use contrast-adaptive sharpening.
            taa.contrastAdaptiveSharpening = s.upscaler == UpscalerMode.Fsr1 ? 0f : s.sharpness;

            if (m_Config != null && m_RuntimeAsset != null)
            {
                int index = m_Config.RendererIndexFor(s.ambientOcclusion);
                if (index >= 0 && index < m_RuntimeAsset.rendererDataList.Length && m_RuntimeAsset.rendererDataList[index] != null)
                    data.SetRenderer(index);
            }
        }

        static AntialiasingMode MapAntiAliasing(Core.AntiAliasingMode mode)
        {
            switch (mode)
            {
                case Core.AntiAliasingMode.Fxaa: return AntialiasingMode.FastApproximateAntialiasing;
                case Core.AntiAliasingMode.Smaa: return AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                case Core.AntiAliasingMode.Taa: return AntialiasingMode.TemporalAntiAliasing;
                default: return AntialiasingMode.None;
            }
        }
    }

    /// <summary>
    /// Scales every <see cref="DecalProjector"/>'s draw distance by the profile factor, remembering
    /// the authored value so repeated applies never compound.
    /// </summary>
    public static class DecalDistanceScaler
    {
        static readonly Dictionary<DecalProjector, float> s_Original = new Dictionary<DecalProjector, float>();
        static float s_Scale = 1f;

        public static void Apply(float scale)
        {
            s_Scale = scale;
            var projectors = Object.FindObjectsByType<DecalProjector>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var p in projectors)
            {
                float original;
                if (!s_Original.TryGetValue(p, out original))
                {
                    original = p.drawDistance;
                    s_Original[p] = original;
                }
                p.drawDistance = original * s_Scale;
            }
            Prune();
        }

        /// <summary>Re-applies the current scale (call after scene loads).</summary>
        public static void Reapply() => Apply(s_Scale);

        public static void RestoreAll()
        {
            foreach (var pair in s_Original)
                if (pair.Key != null) pair.Key.drawDistance = pair.Value;
            s_Original.Clear();
        }

        static readonly List<DecalProjector> s_Dead = new List<DecalProjector>();

        static void Prune()
        {
            s_Dead.Clear();
            foreach (var pair in s_Original)
                if (pair.Key == null) s_Dead.Add(pair.Key);
            foreach (var d in s_Dead) s_Original.Remove(d);
        }
    }
}
